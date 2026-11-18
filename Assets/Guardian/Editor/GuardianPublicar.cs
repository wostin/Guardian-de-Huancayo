using UnityEditor;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - PREPARAR PUBLICACIÓN (editor).
///
/// Deja el proyecto listo para exportar como un juego publicado:
///  · Ícono del juego (Assets/Guardian/Imagenes/IconoJuego.png) para todas las plataformas.
///  · Logo del juego en la pantalla de carga (splash) con fondo oscuro.
///  · Versión 1.0.0 y resolución web 1280x720.
/// Se ejecuta solo una vez al abrir el proyecto y también desde el menú
/// Tools/Guardián de Huancayo/★ Preparar publicación.
/// (No cambia el nombre del producto para no perder récords guardados.)
/// </summary>
[InitializeOnLoad]
public static class GuardianPublicar
{
    private const string RUTA_ICONO = "Assets/Guardian/Imagenes/IconoJuego.png";
    private const string CLAVE = "guardian_publicar_v1";

    static GuardianPublicar()
    {
        if (EditorPrefs.GetBool(CLAVE, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (Aplicar()) EditorPrefs.SetBool(CLAVE, true);
        };
    }

    [MenuItem("Tools/Guardián de Huancayo/★ Preparar publicación")]
    public static void Menu()
    {
        if (Aplicar())
            EditorUtility.DisplayDialog("Guardián de Huancayo",
                "Listo: ícono, splash con logo, versión 1.0.0 y resolución web configurados.\n\nFile > Build Profiles para exportar.", "OK");
    }

    private static bool Aplicar()
    {
        TextureImporter ti = AssetImporter.GetAtPath(RUTA_ICONO) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[Guardián] No se encontró " + RUTA_ICONO); return false; }
        if (ti.textureType != TextureImporterType.Sprite || ti.alphaIsTransparency == false)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
        Texture2D icono = AssetDatabase.LoadAssetAtPath<Texture2D>(RUTA_ICONO);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RUTA_ICONO);
        if (icono == null) return false;

        // Ícono por defecto (vale para Windows, WebGL y Android).
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icono }, IconKind.Any);

        // Pantalla de carga con el logo del juego.
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.03f, 0.06f, 0.06f);
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        if (sprite != null)
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, sprite) };

        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        PlayerSettings.runInBackground = true;

        AssetDatabase.SaveAssets();
        Debug.Log("[Guardián] Proyecto preparado para publicar (ícono, splash, versión 1.0.0).");
        return true;
    }
}
