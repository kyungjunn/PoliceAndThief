using System;
using System.Linq;
using CatchMe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ExpandedCityCheck
{
    internal const string SceneName = "ExpandedCity_Test";
    internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";
    internal const string RoutePath = "Assets/Data/CityPark/ExpandedWalkRoutes.asset";

    [MenuItem("Tools/ThiefTag/Check expanded city")]
    public static void Verify()
    {
        ClassicInteriorCheck.Verify(SceneName);
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var arena = scene.GetRootGameObjects().Single().GetComponent<ClassicArena>();
            Physics.SyncTransforms();
            CheckLayout(arena);
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Expanded city check failed: " + message);
    }

    static void CheckLayout(ClassicArena arena)
    {
        Require(arena.thiefSpawns.Length == 7 && arena.terminals.Length == 2 && arena.directRescuePoints.Length == 2,
            "spawn or rescue anchors");
        Require(arena.SpawnError(3, 7) == null, "all team starts");
        var starts = arena.thiefSpawns.Concat(arena.policeSpawns).ToArray();
        foreach (var start in starts)
        {
            var p = start.position;
            Require(starts.Count(t => Vector3.Distance(t.position, p) < 1) == 1 &&
                !Physics.CheckCapsule(p + .4f * Vector3.up, p + 1.45f * Vector3.up, .35f, 1) &&
                Physics.Raycast(p + Vector3.up * .3f, Vector3.down, .6f, 1), start.name);
        }
        foreach (var thief in arena.thiefSpawns.Take(3))
            Require(!ClassicArena.Visible(arena.policeSpawns[0].position + Vector3.up * 1.45f,
                thief.position + Vector3.up), "exposed spawn " + thief.name);
        foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            for (int i = -59; i <= 59; i++)
            foreach (float y in new[] { .4f, 1.45f, 3.5f })
            {
                var origin = direction * 59 + Vector3.Cross(direction, Vector3.up) * i + Vector3.up * y;
                Require(Physics.Raycast(origin, direction, out var hit, 1.05f, 1) && hit.collider.name == "Boundary" &&
                    Mathf.Abs(hit.distance - 1) < .01f, "perimeter " + origin);
            }
        }
        Require(arena.walkData && AssetDatabase.GetAssetPath(arena.walkData) == RoutePath, "release bake");
        CheckRoutes(arena, arena.walkData, false);
        CheckSightlines(arena);
        var doors = arena.GetComponentsInChildren<NetworkDoor>();
        Require(doors.All(d => d.leaf.enabled), "disabled door leaf");
        NavMeshData data = null;
        try
        {
            foreach (var door in doors) door.leaf.enabled = false;
            Physics.SyncTransforms();
            data = ClassicScaleCheck.BuildWalkSurface(arena);
            CheckRoutes(arena, data, true);
        }
        finally
        {
            foreach (var door in doors) door.leaf.enabled = true;
            Physics.SyncTransforms();
            if (data) Object.DestroyImmediate(data);
        }
        Debug.Log($"Expanded city passed. {arena.Targets.Length + arena.terminals.Length} scene IDs, {doors.Length} doors, {starts.Length} starts.");
    }

    static void CheckSightlines(ClassicArena arena)
    {
        // Opening sightlines from the first four recorded patrols, after leaving spawn.
        foreach (float x in new[] { -9.72f, -9.23f })
        foreach (float officer in new[] { 2.09f, 2.30f })
            Require(!ClassicArena.Visible(new Vector3(officer, 1.08f, 6.77f),
                new Vector3(x, 1.08f, 27.4f)), "north approach exposed");

        // Preserve a view into the two rear lanes from their respective junctions.
        Require(ClassicArena.Visible(new Vector3(25, 1.08f, 26), new Vector3(30, 1.08f, 51)),
            "garage west lane");
        Require(ClassicArena.Visible(new Vector3(-35, 1.08f, -28), new Vector3(-51, 1.08f, -33)),
            "diner west lane");
        foreach (var keypad in arena.directRescuePoints)
            Require(!ClassicArena.Visible(keypad.position + 4.5f * Vector3.forward, keypad.position),
                "keypad exposed to north approach");

        int free = 0, west = 0, east = 0, both = 0, exposed = 0;
        var spawn = arena.policeSpawns[0].position + Vector3.up * 1.45f;
        for (float x = -59.875f; x < 60; x += .25f)
        for (float z = -59.875f; z < 60; z += .25f)
        {
            var eye = new Vector3(x, 1.49f, z);
            if (Physics.CheckCapsule(new Vector3(x, .5f, z), new Vector3(x, 1.59f, z),
                .35f, 1, QueryTriggerInteraction.Ignore)) continue;
            free++;
            if (ClassicArena.Visible(spawn, new Vector3(x, 1, z))) exposed++;
            bool left = ClassicArena.Visible(eye, arena.terminals[0].position);
            bool right = ClassicArena.Visible(eye, arena.terminals[1].position);
            if (left) west++;
            if (right) east++;
            if (left && right) both++;
        }
        Debug.Log($"Area samples (m²) free {free / 16f:F2}, visible from police start {exposed / 16f:F2}, " +
            $"west {west / 16f:F2}, east {east / 16f:F2}, both {both / 16f:F2}");
        Require(west > 0 && east > 0 && both == 0, "terminal sightlines");
    }

    static void CheckRoutes(ClassicArena arena, NavMeshData data, bool open)
    {
        var offset = new Vector3(1000, 0, 1000);
        var surface = NavMesh.AddNavMeshData(data, offset, Quaternion.identity);
        float Walk(Vector3 from, Vector3 to)
        {
            Require(ClassicArena.TryWalkDistance(from + offset, to + offset, out var meters), $"route {from} to {to}");
            return meters;
        }
        try
        {
            var police = arena.policeSpawns[0].position;
            if (open)
            {
                foreach (var floor in arena.GetComponentsInChildren<StepSurface>().Where(f => f.roomHeight > 0))
                {
                    var building = floor.transform.parent.parent;
                    var doors = building.GetComponentsInChildren<NetworkDoor>();
                    var points = doors.Select(door => door.transform.TransformPoint(.89f, 0, -1.3f)).ToArray();
                    float length = Walk(points[0], points[1]);
                    // A connected street outside both doors does not prove the room is traversable.
                    var route = new NavMeshPath();
                    var inside = doors.Select(d => d.transform.TransformPoint(.89f, 0, 1.3f) + offset).ToArray();
                    Require(NavMesh.CalculatePath(inside[0], inside[1], NavMesh.AllAreas, route) &&
                        route.status == NavMeshPathStatus.PathComplete &&
                        route.corners.All(corner => floor.Contains(corner - offset)), building.name + " internal route");
                    foreach (var door in doors)
                    {
                        Walk(police, door.transform.TransformPoint(.89f, 0, 1.3f));
                        Walk(police, door.transform.TransformPoint(.89f, 0, -1.3f));
                    }
                    foreach (var spot in building.GetComponentsInChildren<HideSpot>()) Walk(police, spot.exitAnchor.position);
                    Debug.Log($"{building.name} doorway route {length:F2}m");
                }
                return;
            }
            var corners = new[] { new Vector3(-55, 0, -55), new Vector3(-55, 0, 55),
                new Vector3(55, 0, 55), new Vector3(55, 0, -55) };
            for (int i = 0; i < corners.Length; i++)
                Require(Walk(corners[i], corners[(i + 1) % 4]) < 110.1f, "ring road");
            var rules = AssetDatabase.LoadAssetAtPath<RoundConfig>("Assets/Data/Classic.asset");
            foreach (var keypad in arena.directRescuePoints)
            foreach (var side in new[] { Vector3.left, Vector3.right })
            {
                var feet = keypad.position - Vector3.up + side * .85f;
                Walk(police, feet);
                Require(!Physics.CheckCapsule(feet + Vector3.up * .5f, feet + Vector3.up * 1.5f,
                        .35f, 1, QueryTriggerInteraction.Ignore) &&
                    RescueTerminal.CheckApproach(keypad.position, feet, -side, rules.rescueRange)
                        == RescueTerminal.Status.Holding, keypad.name + " side approach");
            }
            foreach (var point in arena.thiefSpawns.Concat(arena.exits).Append(arena.fallbackExit))
                Walk(police, point.position);
            foreach (var door in arena.GetComponentsInChildren<NetworkDoor>())
                Walk(police, door.transform.TransformPoint(.89f, 0, -1.3f));
            float crossing = Walk(arena.terminals[0].position - Vector3.up, arena.terminals[1].position - Vector3.up);
            Debug.Log($"Between terminals {crossing:F2}m");
            foreach (var t in arena.terminals)
            {
                var pos = t.position - Vector3.up;
                float patrol = Walk(arena.jailIntake.position, pos);
                float rescue = arena.directRescuePoints.Min(p => Walk(pos, p.position - Vector3.up));
                Require(patrol / rules.thiefSpeed is >= 7 and <= 12, t.name + " patrol timing");
                for (int count = 1; count <= ClassicRules.Limit(rules.maxPlayers); count++)
                {
                    var timing = rules.RescueFor(count);
                    float margin = timing.openSeconds - rescue / rules.thiefSpeed - timing.rescueTime;
                    Require(margin > 0, $"{t.name} timing with {count} police");
                    Debug.Log($"{t.name} ({count} police) patrol {patrol:F2}m, rescue {rescue:F2}m, margin {margin:F2}s");
                }
                foreach (var side in new[] { Vector3.forward, Vector3.back })
                {
                    Walk(police, pos + side);
                    Require(RescueTerminal.CheckApproach(t.position, pos + side, -side, rules.rescueRange)
                        == RescueTerminal.Status.Holding, t.name + " approach");
                }
            }
        }
        finally
        {
            if (surface.valid) surface.Remove();
        }
    }
}
