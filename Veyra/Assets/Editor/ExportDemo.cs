using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class ExportDemo {
    public static void Build() {
        Setup.Create();
        PlayerSettings.productName="Airlock 07";
        PlayerSettings.companyName="Veyra";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280;
        PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.SetArchitecture(UnityEditor.Build.NamedBuildTarget.Standalone,1);
        var result = BuildPipeline.BuildPlayer(new[]{System.IO.File.Exists("Assets/Look.unity")?"Assets/Look.unity":"Assets/Corridor.unity"},"../Airlock 07.app",BuildTarget.StandaloneOSX,BuildOptions.None);
        if (result.summary.result!=BuildResult.Succeeded) throw new System.Exception(result.summary.result.ToString());
    }
}
