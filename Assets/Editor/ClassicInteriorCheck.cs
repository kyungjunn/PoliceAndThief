using System;
using System.Linq;
using CatchMe;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ClassicInteriorCheck
{
    [MenuItem("Tools/ThiefTag/Check classic interior")]
    public static void Verify() => Verify("Classic_Blockout");

    internal static void Verify(string sceneName)
    {
        bool expanded = sceneName == ExpandedCityCheck.SceneName;
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        string other = expanded ? "Classic_Blockout" : ExpandedCityCheck.SceneName;
        if (SceneManager.GetSceneByName(other).isLoaded)
            throw new InvalidOperationException($"Close {other} first so its colliders are excluded.");
        float cameraNear = 0;
        CheckScene("InGame", scene =>
        {
            var game = scene.GetRootGameObjects().Single().GetComponent<InGame>();
            Require(game && game.chaseCamera && game.mainCanvas && game.mainCanvas.GetComponent<MatchScreen>(), "match presentation");
            cameraNear = game.chaseCamera.nearClipPlane;
            Require(game.GetComponentsInChildren<Collider>().Length == 0, "geometry in InGame");
        });
        CheckScene(sceneName, scene =>
        {
            var arena = scene.GetRootGameObjects().Single().GetComponent<ClassicArena>();
            Require(arena && arena.interiorBounds && !arena.GetComponentInChildren<Camera>() &&
                !arena.GetComponentInChildren<Canvas>(), "map ownership");
            var targets = arena.Targets;
            var floors = arena.GetComponentsInChildren<StepSurface>().Where(s => s.roomHeight > 0).ToArray();
            Require(floors.Length == (expanded ? 8 : 4) && targets.OfType<NoiseBeacon>().Count() == 1, "building and beacon count");
            foreach (var floor in floors)
            {
                var building = floor.transform.parent.parent;
                var spots = building.GetComponentsInChildren<HideSpot>();
                Require(floor.step && arena.Inside(floor.transform.position) &&
                    building.GetComponentsInChildren<NetworkDoor>().Length == 2 &&
                    spots.Count(s => s.underDesk) == 1 &&
                    spots.Count(s => !s.underDesk) == (building.name is "MotorWorks" or "Warehouse" ? 0 : 1), building.name);
            }
            var hashes = new System.Collections.Generic.HashSet<long>();
            foreach (var net in arena.GetComponentsInChildren<NetworkObject>())
            {
                Require(net.GetComponent<InteriorTarget>() || net.GetComponent<RescueTerminal>(),
                    net.name + " unexpected network object");
                var hash = new SerializedObject(net).FindProperty("GlobalObjectIdHash").longValue;
                Require(hash != 0 && hashes.Add(hash), net.name + " duplicate scene ID");
            }
            Require(hashes.Count == targets.Length + arena.terminals.Length, "network object count");
            Physics.SyncTransforms();
            var gates = arena.GetComponentsInChildren<SlideGate>();
            var windows = targets.OfType<NetworkWindow>().ToArray();
            var jumps = arena.GetComponentsInChildren<JumpLane>();
            Require(gates.Length == (expanded ? 6 : 4) && windows.Length == (expanded ? 10 : 5) && jumps.Length == 4, "city shortcuts");
            foreach (var lane in jumps) CheckJumpLane(lane);
            foreach (var gate in gates) CheckSlide(gate);
            if (!expanded)
            {
                CheckEastParking();
                CheckNorthWindows(windows);
                CheckCafeEscortLane(windows.OrderBy(w => w.transform.position.x).Last());
            }
            foreach (var target in targets)
            {
                var net = target.GetComponent<NetworkObject>();
                Require(net && target.interactPoint && target.mechanism && target.mechanism.clip, target.name);
                if (target is NetworkDoor door)
                {
                    Require(door.hinge && door.leaf && door.leaf.transform.IsChildOf(door.hinge), door.name + " leaf");
                    CheckSwingSpace(door);
                    CheckChaseView(door, arena, cameraNear);
                    var centre = door.leaf.bounds.center;
                    centre.y = door.transform.position.y + 1;
                    var axis = door.transform.forward;
                    Require(Physics.Linecast(centre - axis, centre + axis, out var hit, 1,
                        QueryTriggerInteraction.Ignore) && hit.collider == door.leaf, door.name + " closed");
                    // Exclude the closed leaf and test the clear width used by the officer and two escorts.
                    for (int i = -1; i <= 1; i++)
                    {
                        var from = centre - axis * 1.2f + door.transform.right * (.46f * i);
                        var hits = Physics.CapsuleCastAll(from - Vector3.up * .55f, from + Vector3.up * .48f,
                            .35f, axis, 2.4f, 1, QueryTriggerInteraction.Ignore);
                        Require(hits.All(h => h.collider == door.leaf), door.name + " obstructed");
                    }
                    continue;
                }
                if (target is NetworkWindow window)
                {
                    CheckWindow(window);
                    continue;
                }
                if (target is NoiseBeacon)
                {
                    Require(target.mechanism.spatialBlend == 1 && target.mechanism.maxDistance == 18 &&
                        Mathf.Abs(target.mechanism.clip.length - 3) < .05f, "beacon audio");
                    continue;
                }
                var spot = (HideSpot)target;
                Require(spot.cameraAnchor, spot.name + " presentation");
                if (!spot.underDesk)
                {
                    Require(spot.hinge && spot.rightHinge && spot.hinge != spot.rightHinge, spot.name + " hinges");
                    CheckWardrobeLeaf(spot, spot.hinge, spot.panel, -1);
                    CheckWardrobeLeaf(spot, spot.rightHinge, spot.rightPanel, 1);
                }
                foreach (var marker in new[] { spot.hideAnchor, spot.exitAnchor, spot.alternateExit })
                {
                    Require(marker, spot.name + " marker");
                    float height = spot.underDesk && marker == spot.hideAnchor ? .88f : 1.8f;
                    var feet = marker.position;
                    Require(!Physics.CheckCapsule(feet + Vector3.up * .375f, feet + Vector3.up * (height - .36f),
                        .36f, 1, QueryTriggerInteraction.Ignore), spot.name + "/" + marker.name + " blocked");
                }
                var eye = spot.transform.TransformPoint(new Vector3(0, 1, -1.5f));
                var body = spot.hideAnchor.position + Vector3.up * (spot.underDesk ? .48f : 1);
                Require(ClassicArena.Visible(eye, body) == spot.underDesk, spot.name + " arrest sightline");
            }
        });
        Debug.Log($"{sceneName} interior scene ownership, references, capsules and sightlines passed.");
    }

    static void CheckJumpLane(JumpLane lane)
    {
        var trim = lane.trim;
        var solid = lane.GetComponent<Collider>();
        Require(trim && solid && solid.bounds.max.y > .5f && solid.bounds.max.y < .9f,
            lane.name + " jump height");
        foreach (int sign in new[] { -1, 1 })
        foreach (float offset in new[] { -.35f, 0, .35f })
        {
            var axis = trim.forward * sign;
            var centre = trim.position + trim.right * offset;
            centre.y = .08f;
            var start = centre - axis * 2;
            var knee = start + Vector3.up * .42f;
            Require(Physics.Raycast(knee, axis, out var hit, 2.35f, 1, QueryTriggerInteraction.Ignore) &&
                hit.collider == solid && lane.Approaching(knee, axis), lane.name + " approach");
            Require(Physics.Raycast(start + Vector3.up * .35f, Vector3.down, .62f, 1,
                QueryTriggerInteraction.Ignore) && !Physics.CheckCapsule(start + Vector3.up * .42f,
                start + Vector3.up * 1.42f, .4f, 1, QueryTriggerInteraction.Ignore), lane.name + " landing");
            Require(!Physics.CapsuleCast(start + Vector3.up * 1.3f, start + Vector3.up * 2.4f, .35f,
                axis, 4, 1, QueryTriggerInteraction.Ignore), lane.name + " jump clearance");
        }
    }

    static void CheckEastParking()
    {
        // From S4, keep a clear approach to V4, a turn between the hedges and an outside exit.
        void Clear(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            Require(!Physics.CapsuleCast(from + Vector3.up * .52f, from + Vector3.up * 1.5f, .4f,
                delta.normalized, delta.magnitude, 1, QueryTriggerInteraction.Ignore),
                $"East parking clearance {from} to {to}");
        }

        Clear(new Vector3(26, 0, -23.5f), new Vector3(17.7f, 0, -23));
        foreach (float x in new[] { 18f, 19f, 20f })
            Clear(new Vector3(x, 0, -23), new Vector3(x, 0, -17.8f));
        Clear(new Vector3(19, 0, -17.8f), new Vector3(16, 0, -17.8f));
        Clear(new Vector3(16, 0, -17.8f), new Vector3(16, 0, -13));
        Clear(new Vector3(26, 0, -23.5f), new Vector3(27, 0, -13));
        Require(!ClassicArena.Visible(new Vector3(6, 1, -17), new Vector3(14.5f, 1, -23)),
            "East landing exposed from the police approach");
        Require(ClassicArena.Visible(new Vector3(19, 1, -18), new Vector3(19, 1, -23)),
            "East parking fork sightline");
    }

    static void CheckSlide(SlideGate gate)
    {
        var t = gate.transform;
        var bar = gate.GetComponent<BoxCollider>();
        var from = t.position - t.forward * 1.5f;
        from.y = .06f;
        var low = from + Vector3.up * .37f;
        Require(Physics.CapsuleCast(low, from + Vector3.up * 1.45f, .34f, t.forward, out var hit,
            3, 1, QueryTriggerInteraction.Ignore) && hit.collider == bar, t.parent.name + " standing clearance");
        // BeginSlide checks the entire standing capsule and exempts only the marked bar.
        Require(Physics.CapsuleCastAll(low, from + Vector3.up * 1.45f, .34f, t.forward, 3,
            1, QueryTriggerInteraction.Ignore).All(h => h.collider == bar), t.parent.name + " slide entry");
        Require(!Physics.CapsuleCast(low, from + Vector3.up * .53f, .34f, t.forward, 3,
            1, QueryTriggerInteraction.Ignore), t.parent.name + " slide clearance");
        // Include a slide started with the standing capsule already touching the crossbar.
        foreach (int side in new[] { -1, 1 })
        foreach (float start in new[] { .60f, .85f, 1.25f, 1.50f, 2f, 2.25f })
        {
            var feet = t.position + t.forward * (side * (3 - start));
            feet.y = .08f;
            Require(!Physics.CheckCapsule(feet + Vector3.up * .38f, feet + Vector3.up * 1.45f, .33f,
                1, QueryTriggerInteraction.Ignore) && Physics.Raycast(feet + Vector3.up * .38f,
                Vector3.down, .72f, 1, QueryTriggerInteraction.Ignore),
                $"{t.parent.name} slide recovery from {start}m, direction {side}");
        }
    }

    static void CheckCafeEscortLane(NetworkWindow eastWindow)
    {
        // Keep the route south of the east doorway clear for an officer and two followers.
        var wall = eastWindow.transform.position;
        foreach (float offset in new[] { .65f, 1.21f, 1.77f })
        {
            var start = wall + Vector3.right * offset + Vector3.forward * 1.9f;
            start.y = .08f;
            Require(!Physics.CapsuleCast(start + Vector3.up * .42f, start + Vector3.up * 1.42f,
                .40f, Vector3.back, 7, 1, QueryTriggerInteraction.Ignore), $"Cafe escort lane at {offset}m");
        }
    }

    static void CheckNorthWindows(NetworkWindow[] windows)
    {
        foreach (float x in new[] { -7.89f, 15.11f })
        {
            var centre = new Vector3(x, 0, 28);
            var window = windows.Single(w => Vector3.Distance(w.transform.position, centre) < .02f);
            Require(Vector3.Dot(window.transform.forward, Vector3.right) > .99f, window.name + " west wall");

            void Clear(Vector3 from, Vector3 to)
            {
                var path = to - from;
                Require(!Physics.CapsuleCast(from + Vector3.up * .52f, from + Vector3.up * 1.5f,
                    .4f, path.normalized, path.magnitude, 1, QueryTriggerInteraction.Ignore),
                    window.name + " approach or exit");
            }

            var inside = centre + Vector3.right * 1.5f;
            var outside = centre - Vector3.right * 1.5f;
            if (x < 0)
            {
                Clear(inside, new Vector3(0, 0, 28));
                Clear(outside, new Vector3(-12, 0, 28));
            }
            else
            {
                Clear(inside, new Vector3(24, 0, 28));
                // Turn north on landing, then pass the taxi on its north side.
                var turn = outside + Vector3.forward * 2;
                Clear(outside, turn);
                Clear(turn, new Vector3(9, 0, 30));
            }
        }
    }

    static void CheckWindow(NetworkWindow window)
    {
        var t = window.transform;
        Require(window.sash && window.sash.transform.IsChildOf(t), t.name + " sash");
        var start = t.position - t.forward * 1.5f;
        Require(Physics.Raycast(start + Vector3.up, t.forward, out var hit, 3, 1, QueryTriggerInteraction.Ignore)
            && hit.collider == window.sash, t.name + " closed");
        Require(Physics.Raycast(start + Vector3.up * .5f, t.forward, 3, 1, QueryTriggerInteraction.Ignore),
            t.name + " sill");
        // At the crest of the standard jump only the closed sash may obstruct a standing player.
        var hits = Physics.CapsuleCastAll(start + Vector3.up * 1.26f, start + Vector3.up * 2.36f, .35f,
            t.forward, 3, 1, QueryTriggerInteraction.Ignore);
        Require(hits.All(h => h.collider == window.sash), t.name + " jump clearance");
        foreach (int side in new[] { -1, 1 })
        foreach (float offset in new[] { -.45f, 0, .45f })
        {
            var feet = t.position + t.forward * (1.5f * side) + t.right * offset;
            feet.y = .08f;
            Require(!Physics.CheckCapsule(feet + Vector3.up * .42f, feet + Vector3.up * 1.42f, .4f,
                1, QueryTriggerInteraction.Ignore) && Physics.Raycast(feet + Vector3.up * .35f,
                Vector3.down, .62f, 1, QueryTriggerInteraction.Ignore),
                $"{t.name} landing side {side}, offset {offset}m");
        }
    }

    static void CheckChaseView(NetworkDoor door, ClassicArena arena, float normalNear)
    {
        // Back up against each side and turn the camera toward the closed leaf.
        foreach (int side in new[] { -1, 1 })
        foreach (float gap in new[] { .42f, .52f, .68f, 1f })
        foreach (int yaw in new[] { -35, 0, 35 })
        {
            var feet = door.transform.TransformPoint(door.leaf.size.x * door.leaf.transform.lossyScale.x * .5f, 0, side * gap);
            var pivot = feet + Vector3.up * 1.45f;
            var back = door.transform.rotation * Quaternion.Euler(18, side < 0 ? 180 + yaw : yaw, 0) * Vector3.back;
            bool inside = arena.Inside(feet);
            float near = inside ? Mathf.Min(.09f, normalNear) : normalNear;
            float distance = ThirdPersonControls.ChaseDistance(pivot, back, inside ? 2.65f : 4.5f, ref near);
            var camera = pivot + back * distance;
            Require(!Physics.Linecast(pivot, camera, 1, QueryTriggerInteraction.Ignore) &&
                !Physics.CheckSphere(camera, near * 1.35f, 1, QueryTriggerInteraction.Ignore),
                $"{door.transform.parent.name}/{door.name} camera crossed door at {side * gap}m, yaw {yaw}");
        }
    }

    static void CheckWardrobeLeaf(HideSpot spot, Transform hinge, BoxCollider panel, int side)
    {
        var t = spot.transform;
        Require(panel && panel.transform.IsChildOf(hinge) && hinge.localPosition.x * side > 0 &&
            panel.GetComponentInChildren<MeshRenderer>(), spot.name + " leaf");
        var from = t.TransformPoint(.4f * side, 1, -1.5f);
        Require(Physics.Raycast(from, t.forward, out var hit, 1.5f, 1, QueryTriggerInteraction.Ignore) &&
            hit.collider == panel, spot.name + " closed leaf");

        // Project the open collider without moving the user's scene objects.
        var turn = Quaternion.AngleAxis(-90 * side, t.up);
        var centre = hinge.position + turn * (panel.bounds.center - hinge.position);
        var half = Vector3.Scale(panel.size, panel.transform.lossyScale) * .5f;
        var rotation = turn * panel.transform.rotation;
        Require(Vector3.Dot(centre - hinge.position, t.forward) < 0, spot.name + " swing direction");
        foreach (var exit in new[] { spot.exitAnchor, spot.alternateExit })
        {
            var local = Quaternion.Inverse(rotation) * (exit.position + Vector3.up - centre);
            var bounds = new Bounds(Vector3.zero, half * 2);
            Require(bounds.SqrDistance(local) > .36f * .36f, spot.name + " open leaf blocks exit");
        }
    }

    static void CheckSwingSpace(NetworkDoor door)
    {
        // Leave the hinge recess out of the test. The free end must clear both sides.
        var t = door.transform;
        float width = door.leaf.size.x * door.leaf.transform.lossyScale.x;
        const float recess = .15f;
        var half = new Vector3((width - recess) * .5f, door.leaf.bounds.extents.y - .03f,
            door.leaf.size.z * door.leaf.transform.lossyScale.z * .5f);
        for (int i = -18; i <= 18; i++)
        {
            var rotation = t.rotation * Quaternion.Euler(0, door.openAngle * i / 18, 0);
            var centre = door.hinge.position + rotation * Vector3.right * (half.x + recess);
            centre.y = door.leaf.bounds.center.y;
            foreach (var hit in Physics.OverlapBox(centre, half, rotation, 1, QueryTriggerInteraction.Ignore))
                Require(hit.transform.IsChildOf(t), $"{t.parent.name}/{door.name} swing blocked by {hit.name}");
        }
    }

    static void CheckScene(string name, Action<Scene> check)
    {
        var scene = SceneManager.GetSceneByName(name);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Additive);
        try { check(scene); }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Classic interior check failed: " + label);
    }
}
