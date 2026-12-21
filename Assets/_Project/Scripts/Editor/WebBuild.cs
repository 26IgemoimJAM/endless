using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Endless.EditorTools
{
    /// <summary>
    /// Builds the game for the browser into Builds/WebGL. It uses the page in Assets/WebGLTemplates/Endless,
    /// which fills the window and on a phone asks for (and, where it can, locks) the sideways view.
    /// Gzip with the fallback decompressor runs from any static host, whatever headers it sends.
    /// </summary>
    public static class WebBuild
    {
        public const string Output = "Builds/WebGL";
        static readonly string[] Scenes = { "Assets/_Project/Scenes/Intro.unity" };

        [MenuItem("Endless/Build for Web")]
        public static void BuildMenu()
        {
            var report = Build();
            if (report.summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Path.Combine(Output, "index.html"));
        }

        public static BuildReport Build()
        {
            PlayerSettings.WebGL.template = "PROJECT:Endless";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.runInBackground = true;
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"Web build {s.result}: {s.totalSize / (1024f * 1024f):0.0} MB in {s.totalTime.TotalSeconds:0} s, {s.totalErrors} errors, {s.totalWarnings} warnings -> {Output}");
            return report;
        }
    }
}
