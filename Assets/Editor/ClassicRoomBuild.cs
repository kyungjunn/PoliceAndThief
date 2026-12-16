using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class ClassicRoomBuild
{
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
