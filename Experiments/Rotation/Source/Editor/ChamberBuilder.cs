using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

public static class ChamberBuilder
{
    public static void Prepare()
    {
        var dir = new DirectoryInfo(Application.dataPath).Parent;
        if (dir.Name != "Chamber" || !Guid.TryParseExact(dir.Parent.Name, "N", out _)
            || PlayerSettings.companyName != "GreedLastPrototypeChecks"
            || PlayerSettings.productName != "GreedChamber-" + dir.Parent.Name)
            throw new Exception("Expected an isolated rotation experiment");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!EditorSceneManager.SaveScene(scene, "Assets/Chamber.unity")) throw new Exception("Scene save failed");
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.usePlayerLog = true;
        PlayerSettings.SplashScreen.show = false;
    }

    public static void Build()
    {
        Prepare();
        string folder = new DirectoryInfo(Application.dataPath).Parent.Parent.FullName;
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/Chamber.unity" },
            Path.Combine(folder, "Windows", "GreedChamber.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed");
    }
}
