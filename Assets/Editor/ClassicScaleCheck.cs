using System;
using System.Collections.Generic;
using CatchMe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ClassicScaleCheck
{
    const string ArenaPath = "Assets/Scenes/Classic_Blockout.unity";

    [MenuItem("Tools/ThiefTag/Check classic map scale")]
    public static void CheckMap() => Debug.Log(MeasureRoutes());

    public static string MeasureRoutes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetSceneByPath(ArenaPath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Additive);
        NavMeshData data = null;
        NavMeshDataInstance surface = default;
        try
        {
            ClassicArena arena = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out arena)) break;
            if (!arena) throw new InvalidOperationException("Missing ClassicArena.");
            var rules = AssetDatabase.LoadAssetAtPath<RoundConfig>("Assets/Data/Classic.asset");
            var capsule = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/BasePlayer.prefab").GetComponent<CharacterController>();
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = capsule.radius;
            settings.agentHeight = capsule.height;
            settings.agentClimb = capsule.stepOffset;
            settings.agentSlope = capsule.slopeLimit;
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(arena.transform, 1, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var bounds = new Bounds(arena.jail.position, Vector3.zero);
            foreach (var c in arena.GetComponentsInChildren<Collider>()) bounds.Encapsulate(c.bounds);
            bounds.Expand(4);
            // Put the temporary bake away from any other loaded NavMesh.
            var offset = new Vector3(1000, 0, 1000);
            data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (!data) throw new InvalidOperationException("Navigation bake failed.");
            surface = NavMesh.AddNavMeshData(data, offset, Quaternion.identity);
            var measurements = new List<string>();
            foreach (var terminal in arena.terminals)
            {
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(arena.jail.position + offset, out var from, .6f, NavMesh.AllAreas) ||
                    !NavMesh.SamplePosition(terminal.position + offset, out var to, 1.5f, NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete) throw new InvalidOperationException("Unreachable: " + terminal.name);
                float meters = 0;
                var corners = path.corners;
                for (int i = 1; i < corners.Length; i++) meters += Vector3.Distance(corners[i-1], corners[i]);
                float seconds = meters / rules.thiefSpeed;
                measurements.Add(FormattableString.Invariant($"{terminal.name}: {meters:F2} m / {rules.thiefSpeed:F1} m/s = {seconds:F2} s ({(seconds >= 7 && seconds <= 12 ? "PASS" : "OUTSIDE 7-12 s")})"));
            }
            return string.Join("\n", measurements);
        }
        finally
        {
            if (surface.valid) surface.Remove();
            if (data) Object.DestroyImmediate(data);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
