using UnityEngine;
using System.Reflection;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Celulares y tabletas: lo que el juego necesita para jugarse con el dedo (ver también TouchControls).
//  - Decide si se usan los controles táctiles: AUTO (sí en celular/tableta, no en PC), SÍ o NO
//    (AJUSTES > CONTROLES TÁCTILES; PlayerPrefs "FOW_Tactil"). Con SÍ en la PC se prueban con el mouse.
//  - Guarda las opciones táctiles: tamaño de los botones, sensibilidad de la mira y disparo automático.
//  - En el celular: 60 cuadros por segundo (Android trae 30 de fábrica), la pantalla no se apaga mientras juegas,
//    solo horizontal (gira entre las dos posiciones horizontales) y ajustes de rendimiento (MobilePerformance).
public static class MobileSupport
{
    const string ModePref = "FOW_Tactil";          // 0 = automático, 1 = sí, 2 = no
    const string SizePref = "FOW_TactilTam";
    const string SensPref = "FOW_TactilSens";
    const string AutoFirePref = "FOW_AutoDisparo";
    const string HintPref = "FOW_TactilAyuda";     // cuántas veces se mostró la ayuda de los controles

    public const float MinSize = 0.75f, MaxSize = 1.35f;
    public const float MinSens = 0.4f, MaxSens = 2f;

    // ¿Es un celular o una tableta? (en el editor, el Device Simulator también cuenta)
    public static bool IsHandheld
    {
        get { return Application.isMobilePlatform || (Input.touchSupported && !Input.mousePresent); }
    }

    // 0 = automático, 1 = sí, 2 = no
    public static int ModeSetting
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(ModePref, 0), 0, 2); }
        set { PlayerPrefs.SetInt(ModePref, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
    }

    // ¿Se juega con los controles táctiles?
    public static bool TouchMode
    {
        get
        {
            int m = ModeSetting;
            return m == 1 || (m == 0 && IsHandheld);
        }
    }

    // ¿Vale la pena mostrar los ajustes táctiles? (en una PC sin pantalla táctil solo en el editor, para probarlos)
    public static bool ShowTouchSettings
    {
        get { return IsHandheld || Input.touchSupported || Application.isEditor || ModeSetting == 1; }
    }

    // Tamaño de los botones (1 = normal)
    public static float ControlSize
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(SizePref, 1f), MinSize, MaxSize); }
        set { PlayerPrefs.SetFloat(SizePref, Mathf.Clamp(value, MinSize, MaxSize)); }
    }

    // Sensibilidad de la mira al arrastrar (1 = normal)
    public static float AimSensitivity
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(SensPref, 1f), MinSens, MaxSens); }
        set { PlayerPrefs.SetFloat(SensPref, Mathf.Clamp(value, MinSens, MaxSens)); }
    }

    // Disparo automático: con un ave en la mira, dispara solo (sí de fábrica)
    public static bool AutoFire
    {
        get { return PlayerPrefs.GetInt(AutoFirePref, 1) == 1; }
        set { PlayerPrefs.SetInt(AutoFirePref, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public static int HintsShown
    {
        get { return PlayerPrefs.GetInt(HintPref, 0); }
        set { PlayerPrefs.SetInt(HintPref, value); }
    }

    public static void ResetTouchDefaults()
    {
        PlayerPrefs.SetInt(ModePref, 0);
        PlayerPrefs.SetFloat(SizePref, 1f);
        PlayerPrefs.SetFloat(SensPref, 1f);
        PlayerPrefs.SetInt(AutoFirePref, 1);
        PlayerPrefs.Save();
    }

    // Textos que nombran teclas: en modo táctil dicen el botón (ESPACIO → VOLAR...)
    public static string Keys(string text)
    {
        if (string.IsNullOrEmpty(text) || !TouchMode) return text;
        return text.Replace("[ESPACIO]", "[VOLAR]").Replace("con ESPACIO", "con VOLAR").Replace("ESPACIO", "VOLAR")
                   .Replace("clic para cambiar", "toca para cambiar").Replace("[F]", "MISIL");
    }

    // ======================= AL ARRANCAR =======================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Solo horizontal: gira entre las dos posiciones (el juego no está hecho para vertical)
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Input.multiTouchEnabled = true;
        }

        GameObject go = new GameObject("Movil");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<TouchControls>();
        if (Application.isMobilePlatform && !Application.isEditor) go.AddComponent<MobilePerformance>();
    }
}

// Rendimiento en el celular (solo en el celular de verdad: en el editor no toca nada, para no cambiar los archivos)
//  - Resolución dinámica: si el juego baja de ~48 cuadros por segundo, dibuja a menos resolución (Render Scale del
//    pipeline, hasta 0,6) y la sube otra vez cuando sobra (hasta el valor del archivo Mobile_RPAsset, 0,8).
//    El Render Scale se cambia por reflexión (renderScale del asset de URP), así este script no depende del paquete;
//    Assets/link.xml evita que la build lo quite.
//  - Terreno: menos detalle a lo lejos (pasto y árboles más cerca, menos triángulos) y sin sombra propia.
public class MobilePerformance : MonoBehaviour
{
    const float MinScale = 0.6f;
    const float DownFps = 48f, UpFps = 57f;

    float maxScale = 0.8f, scale = 0.8f;
    float frames, time, lowTime, highTime;
    RenderPipelineAsset urp;
    PropertyInfo renderScale;

    void Start()
    {
        urp = GraphicsSettings.currentRenderPipeline;
        renderScale = urp != null ? urp.GetType().GetProperty("renderScale", BindingFlags.Public | BindingFlags.Instance) : null;
        if (renderScale == null || renderScale.PropertyType != typeof(float) || !renderScale.CanWrite) renderScale = null;
        if (renderScale != null) maxScale = scale = Mathf.Clamp((float)renderScale.GetValue(urp), MinScale, 1f);
        SceneManager.sceneLoaded += OnSceneLoaded;
        TuneTerrain();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        TuneTerrain();
    }

    static void TuneTerrain()
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t == null) continue;
            t.heightmapPixelError = Mathf.Max(t.heightmapPixelError, 10f);
            t.basemapDistance = Mathf.Min(t.basemapDistance, 120f);
            t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, 45f);
            t.detailObjectDensity = Mathf.Min(t.detailObjectDensity, 0.6f);
            t.treeDistance = Mathf.Min(t.treeDistance, 350f);
            t.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void Update()
    {
        if (renderScale == null || Time.timeScale <= 0f) return;
        frames++;
        time += Time.unscaledDeltaTime;
        if (time < 1f) return;
        float fps = frames / time;
        frames = 0f;
        time = 0f;

        if (fps < DownFps) { lowTime += 1f; highTime = 0f; }
        else if (fps > UpFps) { highTime += 1f; lowTime = 0f; }
        else { lowTime = 0f; highTime = 0f; }

        if (lowTime >= 2f && scale > MinScale)
        {
            scale = Mathf.Max(MinScale, scale - 0.05f);
            renderScale.SetValue(urp, scale);
            lowTime = 0f;
        }
        else if (highTime >= 6f && scale < maxScale)
        {
            scale = Mathf.Min(maxScale, scale + 0.05f);
            renderScale.SetValue(urp, scale);
            highTime = 0f;
        }
    }
}
