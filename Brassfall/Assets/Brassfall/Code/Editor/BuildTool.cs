using System.Linq; using UnityEditor; using UnityEditor.Build.Reporting; using UnityEngine;
namespace Brassfall.Editor
{
    public static class BuildTool
    {
        /// <summary>Batch: -executeMethod Brassfall.Editor.BuildTool.MacDevelopment</summary>
        public static void MacDevelopment() => Build(BuildTarget.StandaloneOSX, "../Builds/Mac/Brassfall.app", BuildOptions.Development);
        public static void MacRelease() => Build(BuildTarget.StandaloneOSX, "../Builds/MacRelease/Brassfall.app", BuildOptions.None);
        static void Build(BuildTarget target, string path, BuildOptions options)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = target, options = options });
            Debug.Log($"BUILD_{report.summary.result} errors={report.summary.totalErrors} bytes={report.summary.totalSize} time={report.summary.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 4);
        }
    }
}
