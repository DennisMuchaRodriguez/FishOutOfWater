using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Ajustes de importación para el celular (Android). En la PC no cambia nada: solo se toca la pestaña Android de
// cada archivo, y si ya tenía un ajuste propio de Android se respeta.
//  - Texturas: como mucho 1024 px (la interfaz, los sprites y las viñetas, 2048), comprimidas en el formato del
//    celular (Automatic = ASTC). En una pantalla de 6 pulgadas no se nota y ocupan mucha menos memoria y ancho de banda.
//  - Música (Resources/Musica): se reproduce en streaming (no se carga entera en memoria), Vorbis.
//  - Efectos de sonido largos (más de 3 s): comprimidos en memoria en vez de descomprimirse al cargar.
// Se aplica solo cuando Unity importa cada archivo (por ejemplo al cambiar la plataforma a Android).
// Menú Herramientas > Celular > Optimizar para celular: lo aplica a todo de una vez y, además, genera los
// "Mesh LOD" de los modelos (Unity 6.2 o más nuevo): versiones con menos triángulos que se usan solas cuando el
// objeto se ve chico. De cerca el modelo es el mismo; sirve también en la PC.
public class MobileImportSettings : AssetPostprocessor
{
    const string Android = "Android";
    const int MaxTexture = 1024;
    const int MaxUiTexture = 2048;

    void OnPreprocessTexture()
    {
        TextureImporter ti = assetImporter as TextureImporter;
        if (ti != null && assetPath.StartsWith("Assets/")) ApplyTexture(ti, assetPath);
    }

    void OnPreprocessAudio()
    {
        AudioImporter ai = assetImporter as AudioImporter;
        if (ai != null && assetPath.StartsWith("Assets/")) ApplyAudio(ai, assetPath, -1f);
    }

    static bool IsUi(TextureImporter ti, string path)
    {
        return ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI ||
               path.Contains("/Comics/") || path.Contains("/Comic") || path.Contains("/UI/") || path.Contains("/Logo");
    }

    // true si cambió algo
    static bool ApplyTexture(TextureImporter ti, string path)
    {
        TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings(Android);
        if (ps.overridden) return false;   // ya tiene un ajuste de Android hecho a mano: se respeta
        int cap = IsUi(ti, path) ? MaxUiTexture : MaxTexture;
        ps.overridden = true;
        ps.maxTextureSize = Mathf.Min(ti.maxTextureSize, cap);
        ps.format = TextureImporterFormat.Automatic;
        ps.textureCompression = TextureImporterCompression.Compressed;
        ps.compressionQuality = 50;
        ti.SetPlatformTextureSettings(ps);
        return true;
    }

    static bool ApplyAudio(AudioImporter ai, string path, float length)
    {
        if (ai.ContainsSampleSettingsOverride(Android)) return false;
        AudioImporterSampleSettings s = ai.defaultSampleSettings;
        bool music = path.Contains("/Musica/");
        if (music)
        {
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.5f;
        }
        else if (length > 3f)
        {
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
        }
        else return false;   // los cortos se quedan como están (se descomprimen al cargar: suenan sin demora)
        return ai.SetOverrideSampleSettings(Android, s);
    }

    [MenuItem("Herramientas/Celular/Optimizar para celular (texturas, audio y modelos)")]
    static void OptimizeAll()
    {
        int textures = 0, audios = 0, models = 0;
        List<string> changed = new List<string>();
        try
        {
            AssetDatabase.StartAssetEditing();
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (i % 20 == 0) EditorUtility.DisplayProgressBar("Optimizar para celular", path, (float)i / guids.Length * 0.4f);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null && ApplyTexture(ti, path)) { changed.Add(path); textures++; }
            }

            guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (ai != null && ApplyAudio(ai, path, clip != null ? clip.length : -1f)) { changed.Add(path); audios++; }
            }

            // Mesh LOD (Unity 6.2+): por reflexión, así este script compila también en versiones sin esa opción
            PropertyInfo meshLods = typeof(ModelImporter).GetProperty("generateMeshLods", BindingFlags.Public | BindingFlags.Instance);
            if (meshLods != null && meshLods.PropertyType == typeof(bool) && meshLods.CanWrite)
            {
                guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (i % 10 == 0) EditorUtility.DisplayProgressBar("Optimizar para celular", path, 0.4f + (float)i / guids.Length * 0.2f);
                    ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (mi == null || (bool)meshLods.GetValue(mi)) continue;
                    meshLods.SetValue(mi, true);
                    changed.Add(path);
                    models++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        for (int i = 0; i < changed.Count; i++)
        {
            EditorUtility.DisplayProgressBar("Optimizar para celular", "Reimportando " + changed[i], 0.6f + 0.4f * i / Mathf.Max(1, changed.Count));
            AssetImporter imp = AssetImporter.GetAtPath(changed[i]);
            if (imp != null) imp.SaveAndReimport();
        }
        EditorUtility.ClearProgressBar();

        string msg = "Texturas con ajuste de Android: " + textures + "\nAudios: " + audios +
                     "\nModelos con Mesh LOD: " + models +
                     (typeof(ModelImporter).GetProperty("generateMeshLods") == null ? " (esta versión de Unity no tiene Mesh LOD)" : "") +
                     "\n\nEn la PC no cambia nada. Sube al repositorio los .meta modificados.";
        Debug.Log("Optimizar para celular\n" + msg);
        EditorUtility.DisplayDialog("Optimizar para celular", msg, "Listo");
    }
}
