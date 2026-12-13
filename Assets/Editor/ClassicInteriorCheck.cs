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
    public static void Verify()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        CheckScene("InGame", scene =>
        {
            var game = scene.GetRootGameObjects().Single().GetComponent<InGame>();
            Require(game && game.chaseCamera && game.mainCanvas && game.mainCanvas.GetComponent<MatchScreen>(), "match presentation");
            Require(game.GetComponentsInChildren<Collider>().Length == 0, "geometry in InGame");
        });
        CheckScene("Classic_Blockout", scene =>
        {
            var arena = scene.GetRootGameObjects().Single().GetComponent<ClassicArena>();
            Require(arena && arena.interiorBounds && !arena.GetComponentInChildren<Camera>() &&
                !arena.GetComponentInChildren<Canvas>(), "map ownership");
            var targets = arena.Targets;
            var floors = arena.GetComponentsInChildren<StepSurface>().Where(s => s.roomHeight > 0).ToArray();
            Require(floors.Length == 4 && targets.OfType<NoiseBeacon>().Count() == 1, "building and beacon count");
            foreach (var floor in floors)
            {
                var building = floor.transform.parent.parent;
                var spots = building.GetComponentsInChildren<HideSpot>();
                Require(floor.step && arena.Inside(floor.transform.position) &&
                    building.GetComponentsInChildren<NetworkDoor>().Length == 2 &&
                    spots.Count(s => s.underDesk) == 1 &&
                    spots.Count(s => !s.underDesk) == (building.name == "MotorWorks" ? 0 : 1), building.name);
            }
            var hashes = new System.Collections.Generic.HashSet<long>();
            Physics.SyncTransforms();
            foreach (var target in targets)
            {
                var net = target.GetComponent<NetworkObject>();
                Require(net && target.interactPoint && target.mechanism && target.mechanism.clip, target.name);
                var hash = new SerializedObject(net).FindProperty("GlobalObjectIdHash").longValue;
                Require(hash != 0 && hashes.Add(hash), target.name + " duplicate scene ID");
                if (target is NetworkDoor door)
                {
                    Require(door.hinge && door.leaf && door.leaf.transform.IsChildOf(door.hinge), door.name + " leaf");
                    CheckSwingSpace(door);
                    var centre = door.transform.TransformPoint(.9f, 1, 0);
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
        Debug.Log("Classic interior scene ownership, references, capsules and sightlines passed.");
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
