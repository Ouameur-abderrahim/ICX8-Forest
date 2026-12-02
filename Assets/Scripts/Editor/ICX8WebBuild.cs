using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Reproducible browser export of the forest scene.</summary>
public static class ICX8WebBuild
{
    [MenuItem("Tools/Forest Scenario/Build Web Version")]
    public static void Build()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            throw new BuildFailedException("Install Web Build Support for this Unity version in Unity Hub.");

        var compression = PlayerSettings.WebGL.compressionFormat;
        var fallback = PlayerSettings.WebGL.decompressionFallback;
        var memory = PlayerSettings.WebGL.initialMemorySize;
        try
        {
            // Unity decompresses .unityweb files itself, including when a CDN serves them in chunks.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.initialMemorySize = 256;
            var output = Environment.GetEnvironmentVariable("ICX8_WEB_OUTPUT") ?? "Build/WebGL";
            Directory.CreateDirectory(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ForestScenarioTools.MainScene },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Web export failed: " + report.summary.result);
            Debug.Log("[ICX8 Web] Export ready in " + Path.GetFullPath(output));
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = compression;
            PlayerSettings.WebGL.decompressionFallback = fallback;
            PlayerSettings.WebGL.initialMemorySize = memory;
        }
    }
}
