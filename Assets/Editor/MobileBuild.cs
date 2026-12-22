using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Phone builds. Android produces an installable APK. iOS produces an Xcode project, which has to be opened on a
/// Mac to sign it and put it on an iPhone or iPad.
/// </summary>
public static class MobileBuild
{
    [MenuItem("Rampart Rumble/Build/Android APK")]
    public static void Android()
    {
        // 64-bit phones need the IL2CPP backend
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        Build(BuildTarget.Android, BuildTargetGroup.Android, "Builds/Android/Witswall.apk");
    }

    [MenuItem("Rampart Rumble/Build/iOS Xcode Project")]
    public static void IOS()
    {
        Build(BuildTarget.iOS, BuildTargetGroup.iOS, "Builds/iOS");
    }

    static void Build(BuildTarget target, BuildTargetGroup group, string path)
    {
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
        {
            Fail(target + " Build Support is not installed. Add it in Unity Hub: Installs > this version > Add modules.");
            return;
        }
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            targetGroup = group
        });
        if (report.summary.result == BuildResult.Succeeded) Debug.Log("Rampart Rumble: " + target + " build written to " + path);
        else Fail(target + " build " + report.summary.result + " with " + report.summary.totalErrors + " errors.");
    }

    static void Fail(string message)
    {
        Debug.LogError("Rampart Rumble: " + message);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}
