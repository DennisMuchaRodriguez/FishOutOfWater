using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Compilar el APK del celular con un clic, o desde la línea de comandos sin abrir Unity:
//   Unity -batchmode -quit -projectPath <carpeta del proyecto> -buildTarget Android
//         -executeMethod FowBuild.AndroidMedicion -logFile Builds/build.log
// (en Windows, Unity.exe está en C:\Program Files\Unity\Hub\Editor\6000.3.1f1\Editor\)
//  - AndroidMedicion: build normal (rápida como la final) con el MEDIDOR prendido (PerfMonitor, define FOW_MEDIDOR):
//    es la que hay que medir con Herramientas/Movil/medir_celular.sh.
//  - AndroidProfiler: "Development" que se conecta al Profiler de Unity por USB (Window > Analysis > Profiler,
//    elegir el celular). Corre un poco más lenta por la medición; sirve para ver función por función.
//  - AndroidFinal: la de siempre, sin medidor.
// Los APK quedan en Builds/Android/ (Builds no se sube a git). La línea "[FOW-BUILD]" del registro dice cómo salió.
public static class FowBuild
{
    const string Dir = "Builds/Android";

    [MenuItem("Herramientas/Celular/Compilar APK de medición (medidor prendido)", false, 30)]
    public static void AndroidMedicion()
    {
        Build("FishOutOfWater-medicion.apk", BuildOptions.None, true);
    }

    [MenuItem("Herramientas/Celular/Compilar APK con Profiler (Development)", false, 31)]
    public static void AndroidProfiler()
    {
        Build("FishOutOfWater-profiler.apk", BuildOptions.Development | BuildOptions.ConnectWithProfiler, true);
    }

    [MenuItem("Herramientas/Celular/Compilar APK final", false, 32)]
    public static void AndroidFinal()
    {
        Build("FishOutOfWater.apk", BuildOptions.None, false);
    }

    static void Build(string file, BuildOptions options, bool meter)
    {
        List<string> scenes = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.enabled) scenes.Add(s.path);
        Directory.CreateDirectory(Dir);

        // APK (no .aab) para poder instalarlo con adb; se deja como estaba al terminar
        PropertyInfo aab = typeof(EditorUserBuildSettings).GetProperty("buildAppBundle", BindingFlags.Public | BindingFlags.Static);
        object oldAab = aab != null ? aab.GetValue(null) : null;
        if (aab != null) aab.SetValue(null, false);

        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = Dir + "/" + file,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = options,
            extraScriptingDefines = meter ? new[] { "FOW_MEDIDOR" } : new string[0],
        };
        BuildReport report = BuildPipeline.BuildPlayer(o);
        if (aab != null && oldAab != null) aab.SetValue(null, oldAab);

        BuildSummary sum = report.summary;
        Debug.Log("[FOW-BUILD] " + sum.result + " " + o.locationPathName + " " + (sum.totalSize / (1024 * 1024)) + " MB, " +
                  sum.totalTime.TotalSeconds.ToString("0") + " s, errores " + sum.totalErrors + ", avisos " + sum.totalWarnings);
        if (Application.isBatchMode) EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
        else if (sum.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(o.locationPathName);
    }
}
