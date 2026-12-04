using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Batch-mode Android build:
/// Unity -batchmode -nographics -quit -projectPath . -executeMethod BuildScript.BuildAndroid -logFile -
/// Writes Builds/Android/PsyCurioShop.apk (Builds/ is git-ignored).
/// </summary>
public static class BuildScript
{
    [MenuItem("Tools/PsyCurio/Build Android APK")]
    public static void BuildAndroid()
    {
        // Enabled scenes that exist: an optional scene removed from the project is skipped, not an error.
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
        string output = Path.Combine("Builds", "Android", "PsyCurioShop.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(output));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        // BuildSummary.totalSize is not the APK size, so report the file on disk.
        string size = File.Exists(output) ? $"{new FileInfo(output).Length / (1024f * 1024f):0.0} MB" : "no file";
        Debug.Log($"[BuildScript] Android build {summary.result}: {summary.outputPath} " +
                  $"({size}, {summary.totalErrors} errors)");

        if (Application.isBatchMode)
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
