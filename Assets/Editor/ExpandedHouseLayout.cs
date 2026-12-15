using System.Linq;
using CatchMe;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Author the layout once. Keeping the same prefab instances preserves the in-scene NGO IDs.
public sealed class ExpandedHouseLayout : EditorWindow
{
    [SerializeField] int seed = 4321;

    [MenuItem("Tools/ThiefTag/Expanded house layout")]
    static void Open() => GetWindow<ExpandedHouseLayout>("House layout");

    void OnGUI()
    {
        var scene = SceneManager.GetSceneByPath(ExpandedCityCheck.ScenePath);
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Open ExpandedCity_Test in Edit mode.", MessageType.Info);
            return;
        }
        seed = EditorGUILayout.IntField("Seed", seed);
        EditorGUILayout.HelpBox("Rebuilds the expanded route asset. Save the scene after checking. If you undo, bake the routes again.", MessageType.Info);
        using (new EditorGUI.DisabledScope(SceneManager.GetSceneByName("Classic_Blockout").isLoaded))
        {
            if (GUILayout.Button("Place houses, bake and check"))
            {
                Place(scene.GetRootGameObjects().Single(r => r.GetComponent<ClassicArena>()).transform, seed);
                ClassicScaleCheck.BakeExpandedRoutes();
                ExpandedCityCheck.Verify();
            }
        }
    }

    internal static void Place(Transform arena, int seed)
    {
        var random = new System.Random(seed);
        float Jitter() => random.Next(-6, 7) * .25f;
        // Keep each facade clear of the ring road, adjacent planters and window landing lanes.
        var lots = new[]
        {
            ("Residence A", Mathf.Min(-38 + Jitter(), -38.5f), Mathf.Max(35.25f + Jitter(), 35.5f), 0),
            ("Residence B", Mathf.Clamp(-12 + Jitter(), -13.25f, -12.75f), 39 + Jitter(), 90),
            ("Residence C", Mathf.Min(12 + Jitter(), 10.75f), Mathf.Max(37.25f + Jitter(), 37.5f), 180)
        };
        foreach (var (name, x, z, yaw) in lots)
        {
            var house = arena.Find("Zone_North_Residential/" + name);
            var lawn = arena.Find("Street gardens/" + name + " garden");
            Undo.RecordObjects(new Object[] { house, lawn }, "Place expanded houses");
            house.SetPositionAndRotation(new Vector3(x, house.position.y, z), Quaternion.Euler(0, yaw, 0));
            lawn.position = new Vector3(x, lawn.position.y, z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(house);
        }
        Physics.SyncTransforms();
    }
}
