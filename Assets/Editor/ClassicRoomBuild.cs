using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class ClassicRoomBuild
{
    public static void VerifyAndBuild()
    {
        if (UnityEngine.Application.isBatchMode)
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Bootstrap.unity");
        ClassicRoomCheck.Verify();
        foreach (string name in new[] { "ExpandedCity_Test", "Classic_Blockout" })
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity",
                UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try { ClassicRoomCheck.CheckArena(scene.GetRootGameObjects().Single().GetComponent<CatchMe.ClassicArena>()); }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
        ExpandedCityCheck.Verify();
        ClassicInteriorCheck.Verify();
        ClassicScaleCheck.CheckMap();
        CatchMe.Editor.RescueInputCheck.Verify();
        Build("/private/tmp/PatRoomQA/Classic.app");
    }

    public static void Build(string path)
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development,
            extraScriptingDefines = new[] { "CLASSIC_ROOM_QA" }
        });
        UnityEngine.Debug.Log($"[RoomBuild] {report.summary.result} errors={report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Room build failed");
    }
}
