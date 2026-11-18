#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Compila la versión Web (WebGL) del demo en la carpeta
/// Builds/ del proyecto, lista para subir a Unity Play. Deja el resultado en
/// Logs/build.txt (si salió bien, cuánto pesa y cuánto tardó).
/// </summary>
public static class GuardianBuildDemo
{
    [MenuItem("Tools/Guardián de Huancayo/🌐 Compilar demo Web (Unity Play)")]
    public static void CompilarWeb()
    {
        EditorSceneManager.SaveOpenScenes();
        string escena = EditorSceneManager.GetActiveScene().path;
        string[] escenas = { escena };

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;      // Unity Play abre el build aunque el servidor no mande la cabecera
        PlayerSettings.WebGL.dataCaching = true;

        BuildPlayerOptions op = new BuildPlayerOptions
        {
            scenes = escenas,
            locationPathName = "Builds",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        System.DateTime ini = System.DateTime.Now;
        BuildReport rep = BuildPipeline.BuildPlayer(op);
        BuildSummary s = rep.summary;

        string txt = "Build WebGL " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n" +
                     "Resultado: " + s.result + "\n" +
                     "Errores: " + s.totalErrors + "  Avisos: " + s.totalWarnings + "\n" +
                     "Tamaño: " + (s.totalSize / (1024f * 1024f)).ToString("0.0") + " MB\n" +
                     "Tiempo: " + (System.DateTime.Now - ini).TotalMinutes.ToString("0.0") + " min\n" +
                     "Escena: " + escena + "\n";
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/build.txt", txt);
        Debug.Log("[BuildDemo] " + txt);
    }
}
#endif
