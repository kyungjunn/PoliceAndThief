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

    internal static NavMeshData BuildWalkSurface(ClassicArena arena)
    {
        var capsule = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Players/BasePlayer.prefab").GetComponent<CharacterController>();
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = capsule.radius;
        settings.agentHeight = capsule.height;
        settings.agentClimb = capsule.stepOffset;
        settings.agentSlope = capsule.slopeLimit;
        Physics.SyncTransforms();
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(arena.transform, 1, NavMeshCollectGeometry.PhysicsColliders, 0,
            new List<NavMeshBuildMarkup>(), sources);
        var bounds = new Bounds(arena.jail.position, Vector3.zero);
        foreach (var collider in arena.GetComponentsInChildren<Collider>()) bounds.Encapsulate(collider.bounds);
        bounds.Expand(4);
        return NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
    }


    [MenuItem("Tools/ThiefTag/Bake classic release routes")]
    public static void BakeReleaseRoutes() => Bake(ArenaPath, "Assets/Data/CityPark/ClassicWalkRoutes.asset");

    [MenuItem("Tools/ThiefTag/Bake expanded release routes")]
    public static void BakeExpandedRoutes() => Bake(ExpandedCityCheck.ScenePath, ExpandedCityCheck.RoutePath);

    static void Bake(string scenePath, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            ClassicArena arena = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out arena)) break;
            if (!arena) throw new InvalidOperationException("Missing ClassicArena.");
            var data = BuildWalkSurface(arena);
            if (!data) throw new InvalidOperationException("Navigation bake failed.");
            var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (saved)
            {
                EditorUtility.CopySerialized(data, saved);
                Object.DestroyImmediate(data);
                EditorUtility.SetDirty(saved);
            }
            else
            {
                saved = data;
                AssetDatabase.CreateAsset(saved, path);
            }
            AssetDatabase.SaveAssetIfDirty(saved);
            if (arena.walkData != saved)
            {
                arena.walkData = saved;
                EditorSceneManager.MarkSceneDirty(scene);
                if (opened) EditorSceneManager.SaveScene(scene);
            }
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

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
            // Put the temporary bake away from any other loaded NavMesh.
            var offset = new Vector3(1000, 0, 1000);
            data = BuildWalkSurface(arena);
            if (!data) throw new InvalidOperationException("Navigation bake failed.");
            surface = NavMesh.AddNavMeshData(data, offset, Quaternion.identity);
            var measurements = new List<string>();
            // Start outside the locked cell. The rendered terminal origin is at chest height.
            float WalkDistance(Vector3 start, Vector3 end)
            {
                if (!ClassicArena.TryWalkDistance(start + offset, end + offset, out float meters))
                    throw new InvalidOperationException($"Unreachable walk from {start} to {end}.");
                return meters;
            }
            foreach (var terminal in arena.terminals)
            {
                float meters = WalkDistance(arena.jailIntake.position, terminal.position - Vector3.up);
                float seconds = meters / rules.thiefSpeed;
                measurements.Add(FormattableString.Invariant($"{terminal.name}: {meters:F2} m / {rules.thiefSpeed:F1} m/s = {seconds:F2} s ({(seconds >= 7 && seconds <= 12 ? "PASS" : "OUTSIDE 7-12 s")})"));
            }
            if (arena.directRescuePoints is { Length: 2 })
            {
                foreach (var terminal in arena.terminals)
                {
                    float shortest = float.PositiveInfinity;
                    foreach (var point in arena.directRescuePoints)
                        shortest = Mathf.Min(shortest, WalkDistance(terminal.position - Vector3.up, point.position - Vector3.up));
                    for (int count = 1; count <= ClassicRules.Limit(rules.maxPlayers); count++)
                    {
                        var timing = rules.RescueFor(count);
                        float margin = timing.openSeconds - shortest / rules.thiefSpeed - timing.rescueTime;
                        measurements.Add(FormattableString.Invariant($"{terminal.name} to direct rescue ({count} police): {shortest:F2} m, {margin:F2} s spare including hold"));
                        if (margin <= 0) throw new InvalidOperationException("Insufficient rescue time at " + terminal.name);
                    }
                }
                float distance = WalkDistance(arena.directRescuePoints[0].position - Vector3.up,
                    arena.directRescuePoints[1].position - Vector3.up);
                measurements.Add(FormattableString.Invariant($"Between rescue points: {distance:F2} m ({(distance >= 24 && distance <= 30 ? "PASS" : "OUTSIDE 24-30 m")})"));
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
