using UnityEngine;
using System.Reflection;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Celulares y tabletas: lo que el juego necesita para jugarse con el dedo (ver también TouchControls).
//  - Decide si se usan los controles táctiles: AUTO (sí en celular/tableta, no en PC), SÍ o NO
//    (AJUSTES > CONTROLES TÁCTILES; PlayerPrefs "FOW_Tactil"). Con SÍ en la PC se prueban con el mouse.
//  - Guarda las opciones táctiles: tamaño de los botones, sensibilidad de la mira, disparo automático y si arrastrar
//    el dedo gira el pez (como un juego de disparos de celular) o mueve la mira.
//  - CALIDAD GRÁFICA del celular (AUTO / BAJA / MEDIA / ALTA): cuánta decoración se reparte, a qué distancia se apaga,
//    sombras, balanceo de las plantas, partículas de ambiente, resolución, sombras y terreno. En la PC siempre es ALTA
//    (el juego se ve y funciona igual que siempre). AUTO elige BAJA con menos de 3,5 GB de memoria y MEDIA con más.
//  - En el celular: 60 cuadros por segundo (Android trae 30 de fábrica), la pantalla no se apaga mientras juegas,
//    solo horizontal (gira entre las dos posiciones horizontales) y ajustes de rendimiento (MobilePerformance).
public static class MobileSupport
{
    const string ModePref = "FOW_Tactil";          // 0 = automático, 1 = sí, 2 = no
    const string SizePref = "FOW_TactilTam";
    const string SensPref = "FOW_TactilSens";
    const string AimFollowPref = "FOW_MiraSigue";  // 1 = con DISPARAR apretado, la mira sigue un poco al ave
    const string HintPref = "FOW_TactilAyuda";     // cuántas veces se mostró la ayuda de los controles
    const string DragTurnPref = "FOW_GiroArrastre"; // 1 = arrastrar gira el pez, 0 = mueve la mira
    const string QualityPref = "FOW_Calidad";      // 0 = automático, 1 = baja, 2 = media, 3 = alta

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

    // Mientras se mantiene DISPARAR con un ave en la mira, la mira la sigue un poco (sí de fábrica).
    // Nunca dispara sola: solo con el botón apretado.
    public static bool AimFollow
    {
        get { return PlayerPrefs.GetInt(AimFollowPref, 1) == 1; }
        set { PlayerPrefs.SetInt(AimFollowPref, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Arrastrar el dedo gira el pez (a los lados) y sube / baja la mira (sí de fábrica). Con NO, mueve la mira libre
    public static bool DragTurns
    {
        get { return PlayerPrefs.GetInt(DragTurnPref, 1) == 1; }
        set { PlayerPrefs.SetInt(DragTurnPref, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // ---- Calidad gráfica (solo celular y tableta) ----
    public const int Low = 1, Medium = 2, High = 3;

    // 0 = automático, 1 = baja, 2 = media, 3 = alta
    public static int QualitySetting
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(QualityPref, 0), 0, 3); }
        set { PlayerPrefs.SetInt(QualityPref, Mathf.Clamp(value, 0, 3)); PlayerPrefs.Save(); }
    }

    // La calidad que se usa: en la PC siempre ALTA; en el celular la elegida (AUTO según la memoria)
    public static int Quality
    {
        get
        {
            if (!IsHandheld) return High;
            int q = QualitySetting;
            if (q != 0) return q;
            // AUTO: MEDIA solo en celulares con bastante memoria (8 GB o más); en los demás, BAJA
            return SystemInfo.systemMemorySize >= 7500 ? Medium : Low;
        }
    }

    static float ByQuality(float low, float medium, float high)
    {
        int q = Quality;
        return q >= High ? high : q == Medium ? medium : low;
    }

    // Decoración del lago: plantas chicas (pasto, flores, juncos, algas...) y grandes (árboles, rocas, arbustos)
    public static float DecorSmallScale { get { return ByQuality(0.15f, 0.35f, 1f); } }
    public static float DecorLargeScale { get { return ByQuality(0.45f, 0.65f, 1f); } }
    // Multiplica el tamaño en pantalla bajo el que una planta se deja de dibujar (más alto = se apaga antes)
    public static float DecorCullScale { get { return ByQuality(2.3f, 1.6f, 1f); } }
    // Sombras de la decoración: árboles desde MEDIA, arbustos y rocas chicas solo en ALTA
    public static bool DecorTreeShadows { get { return Quality >= Medium; } }
    public static bool DecorSmallShadows { get { return Quality >= High; } }
    // Plantas que se balancean por cuadro y hasta qué distancia (en ALTA, lo del DecorationSet)
    public static int SwayBudget { get { return Mathf.RoundToInt(ByQuality(50f, 120f, 100000f)); } }
    public static float SwayDistance { get { return ByQuality(28f, 45f, 100000f); } }
    // Partículas de ambiente (hojas, polen, motas bajo el agua...) y la niebla baja (mucha transparencia encima)
    public static float EffectsScale { get { return ByQuality(0.35f, 0.6f, 1f); } }
    public static float MistScale { get { return ByQuality(0f, 0.4f, 1f); } }
    // Luces puntuales de efectos (cápsulas de munición, fogonazo...): en BAJA se apagan (el brillo queda)
    public static bool EffectLights { get { return Quality >= Medium; } }
    // Render Scale máximo, distancia de sombras (m) y detalle del terreno
    public static float MaxRenderScale { get { return ByQuality(0.6f, 0.7f, 0.85f); } }
    public static float ShadowDistance { get { return ByQuality(0f, 30f, 50f); } }

    // ---- Lo que no se ve, no se procesa ----
    // Hasta dónde dibuja la cámara del lago (m; 0 = como esté). La niebla se ajusta (MinFogDensity) para que lo lejano
    // ya esté fundido con el horizonte antes del corte: no se ve "aparecer" el terreno.
    public static float FarClip { get { return Quality >= High ? 0f : Quality == Medium ? 420f : 300f; } }
    // Niebla mínima (exponencial al cuadrado) para que en FarClip quede ~6 % visible: (d · densidad)² = 2,8
    public static float MinFogDensity { get { float f = FarClip; return f > 0f ? 1.67f / f : 0f; } }
    // Decoración por celdas: solo se prenden las celdas de alrededor de la cámara (m; 0 = todas, como en la PC)
    public static float DecorCellRadius { get { return Quality >= High ? 0f : Quality == Medium ? 200f : 150f; } }
    // Exterior recortado: no se pone decoración a más de estos metros de la orilla (0 = toda). El límite del vuelo
    // está a ~170 m de la orilla: en MEDIA queda todo lo que se alcanza; en BAJA se recorta un poco más (la niebla lo tapa)
    public static float DecorMaxShoreDistance { get { return Quality >= High ? 0f : Quality == Medium ? 170f : 130f; } }
    // Sombras del sol: en BAJA no hay (ni se dibuja el mapa de sombras)
    public static bool SunShadows { get { return Quality >= Medium; } }
    // Nubes del cielo livianas (menos ruido por píxel en toda la pantalla)
    public static bool CloudLite { get { return Quality < High; } }
    // Animaciones: las aves y peces que no se ven no mueven sus huesos
    public static bool CullAnimations { get { return Quality < High; } }
    // Física y la IA de aves y peces: pasos por segundo (en la PC, los 50 del proyecto)
    public static float FixedStep { get { return Quality >= High ? 0f : Quality == Medium ? 1f / 45f : 1f / 40f; } }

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
        PlayerPrefs.SetInt(AimFollowPref, 1);
        PlayerPrefs.SetInt(DragTurnPref, 1);
        PlayerPrefs.SetInt(QualityPref, 0);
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
        go.AddComponent<PerfMonitor>();
        if (Application.isMobilePlatform && !Application.isEditor) go.AddComponent<MobilePerformance>();
    }
}

// Rendimiento en el celular (solo en el celular de verdad: en el editor no toca nada, para no cambiar los archivos).
// Todo según la CALIDAD GRÁFICA (MobileSupport.Quality) y se vuelve a aplicar al cargar cada escena o al cambiarla:
//  - Resolución dinámica: si el juego baja de ~48 cuadros por segundo, dibuja a menos resolución (Render Scale de URP)
//    y la vuelve a subir cuando sobra. Tope: 0,65 / 0,75 / 0,85 (BAJA / MEDIA / ALTA); piso: 0,2 menos.
//  - Sombras hasta 22 / 35 / 50 m.
//  - Terreno: sin sombra propia y con menos detalle lejano (triángulos, textura de lejos, pasto y árboles).
//    (No se cambia drawInstanced: la build no trae esa variante del shader y el terreno quedaba invisible.)
//  - Post-procesado: el bloom sin filtro de alta calidad y a un cuarto de resolución (en BAJA, sin bloom); se apagan
//    motion blur, grano, destellos de lente, profundidad de campo, aberración y distorsión (caros y casi no se notan
//    en una pantalla chica). Tonemapping y viñeta quedan.
//  - Distancia de los LOD (QualitySettings.lodBias): 0,6 / 0,8 / 1.
// Lo de URP y del Volume se cambia por reflexión (por nombre), así este script no depende de esos paquetes;
// Assets/link.xml evita que la build los quite.
public class MobilePerformance : MonoBehaviour
{
    const float DownFps = 48f, UpFps = 57f;

    // Escala de dibujo actual (para el medidor); -1 si no corre (PC o editor)
    public static float CurrentScale = -1f;

    // La PRUEBA del medidor (PerfTest) lo pone en true: mientras tanto no se toca la resolución ni las sombras
    public static bool Hold;

    float maxScale = 0.8f, minScale = 0.6f, scale = 0.8f;
    float frames, time, lowTime, highTime, checkTimer;
    int applied = -1;
    RenderPipelineAsset urp;
    PropertyInfo renderScale, shadowDistance;

    void Start()
    {
        urp = GraphicsSettings.currentRenderPipeline;
        if (urp != null)
        {
            renderScale = FloatProp(urp, "renderScale");
            shadowDistance = FloatProp(urp, "shadowDistance");
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        CurrentScale = -1f;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        Apply();
        // El lago arma el terreno y los Volume al empezar: otra vez un momento después
        Invoke(nameof(Apply), 0.5f);
    }

    static PropertyInfo FloatProp(object o, string name)
    {
        PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        return p != null && p.PropertyType == typeof(float) && p.CanWrite && p.CanRead ? p : null;
    }

    void Apply()
    {
        int q = MobileSupport.Quality;
        applied = q;
        maxScale = MobileSupport.MaxRenderScale;
        minScale = Mathf.Max(0.5f, maxScale - 0.2f);
        scale = Mathf.Clamp(scale, minScale, maxScale);
        if (renderScale != null) { renderScale.SetValue(urp, scale); CurrentScale = scale; }
        if (shadowDistance != null) shadowDistance.SetValue(urp, MobileSupport.ShadowDistance);
        QualitySettings.lodBias = q >= MobileSupport.High ? 1f : q == MobileSupport.Medium ? 0.8f : 0.6f;
        TuneTerrain(q);
        TuneVolumes(q);
        // Nubes livianas (shader del cielo) y pasos de física por segundo
        Shader.SetGlobalFloat(CloudLiteId, MobileSupport.CloudLite ? 1f : 0f);
        float step = MobileSupport.FixedStep;
        Time.fixedDeltaTime = step > 0f ? step : 0.02f;
        ApplyCameraAndSun();
    }

    static readonly int CloudLiteId = Shader.PropertyToID("_FOW_CloudLite");
    Light shadowSun;
    LightShadows sunOriginalShadows;

    // Lo que no se ve no se dibuja: la cámara del lago solo hasta FarClip (la niebla ya lo fundió con el horizonte)
    // y, en BAJA, el sol sin sombras. Se repite cada segundo (la cámara de la escena puede llegar después)
    void ApplyCameraAndSun()
    {
        if (LakeVolume.Instance == null) return;   // solo en el lago (el menú y el Taller tienen sus propias tomas)
        float far = MobileSupport.FarClip;
        if (far > 0f)
        {
            ClampFar(Camera.main, far);
            PlayerController_Base p = PlayerController_Base.Local;
            if (p != null) ClampFar(p.PlayerCamera, far);
        }

        Light sun = RenderSettings.sun;
        if (sun != null && sun != shadowSun)
        {
            shadowSun = sun;
            sunOriginalShadows = sun.shadows;
        }
        if (sun != null)
        {
            LightShadows want = MobileSupport.SunShadows ? sunOriginalShadows : LightShadows.None;
            if (MobileSupport.SunShadows && want == LightShadows.Soft) want = LightShadows.Hard;   // duras: más baratas
            if (sun.shadows != want) sun.shadows = want;
        }
    }

    static void ClampFar(Camera c, float far)
    {
        if (c != null && c.farClipPlane > far) c.farClipPlane = far;
    }

    static void TuneTerrain(int q)
    {
        bool low = q <= MobileSupport.Low, high = q >= MobileSupport.High;
        // El lago está en el terreno del centro; los otros 8 (600 x 600 m cada uno) son el exterior, que solo se ve
        // de lejos y entre la niebla: en BAJA y MEDIA se dibujan con una sola textura (la "basemap": una pasada, sin
        // las 6 capas) y con muchos menos triángulos.
        Vector3 center;
        bool hasCenter = LakeCenter(out center);
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t == null) continue;
            // OJO: no prender drawInstanced aquí. La escena tiene el terreno sin instancias y la build quita esa variante
            // del shader: prendida en el celular, el terreno quedaba invisible.
            t.shadowCastingMode = ShadowCastingMode.Off;
            bool outer = !high && hasCenter && t.terrainData != null && !Contains(t, center);
            if (outer)
            {
                t.heightmapPixelError = Mathf.Max(t.heightmapPixelError, low ? 60f : 40f);
                t.basemapDistance = 0f;
                t.drawTreesAndFoliage = false;
                continue;
            }
            t.heightmapPixelError = Mathf.Max(t.heightmapPixelError, low ? 16f : high ? 6f : 10f);
            t.basemapDistance = Mathf.Min(t.basemapDistance, low ? 35f : high ? 150f : 60f);
            t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, low ? 25f : high ? 60f : 40f);
            t.detailObjectDensity = Mathf.Min(t.detailObjectDensity, low ? 0.25f : high ? 0.8f : 0.45f);
            t.treeDistance = Mathf.Min(t.treeDistance, low ? 220f : high ? 500f : 320f);
            t.treeBillboardDistance = Mathf.Min(t.treeBillboardDistance, low ? 40f : high ? 100f : 60f);
        }
    }

    static bool LakeCenter(out Vector3 center)
    {
        LakeVolume lake = LakeVolume.Instance;
        if (lake != null && lake.Radius > 0f)
        {
            center = lake.Center;
            return true;
        }
        LakeWater w = LakeWater.First;
        center = w != null ? w.transform.position : Vector3.zero;
        return w != null;
    }

    static bool Contains(Terrain t, Vector3 p)
    {
        Vector3 o = t.transform.position, s = t.terrainData.size;
        return p.x >= o.x && p.x <= o.x + s.x && p.z >= o.z && p.z <= o.z + s.z;
    }

    // ---- Post-procesado (Volume de URP), por reflexión ----
    static readonly string[] OffEffects =
        { "MotionBlur", "FilmGrain", "ScreenSpaceLensFlare", "LensFlareDataSRP", "PaniniProjection", "DepthOfField",
          "ChromaticAberration", "LensDistortion" };

    static void TuneVolumes(int q)
    {
        System.Type volumeType = System.Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
        System.Type managerType = System.Type.GetType("UnityEngine.Rendering.VolumeManager, Unity.RenderPipelines.Core.Runtime");
        if (volumeType == null || managerType == null) return;
        PropertyInfo profileProp = volumeType.GetProperty("profile", BindingFlags.Public | BindingFlags.Instance);
        PropertyInfo instProp = managerType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static);
        MethodInfo getVolumes = managerType.GetMethod("GetVolumes", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(LayerMask) }, null);
        if (profileProp == null || instProp == null || getVolumes == null) return;
        object manager = instProp.GetValue(null);
        // Los Volume ya registrados en el VolumeManager (sin recorrer la escena)
        System.Collections.IEnumerable volumes = manager != null ? getVolumes.Invoke(manager, new object[] { (LayerMask)(~0) }) as System.Collections.IEnumerable : null;
        if (volumes == null) return;
        foreach (object v in volumes)
        {
            if (v == null) continue;
            object profile = profileProp.GetValue(v);   // copia del perfil (el archivo no cambia)
            if (profile == null) continue;
            FieldInfo compField = profile.GetType().GetField("components", BindingFlags.Public | BindingFlags.Instance);
            System.Collections.IList comps = compField != null ? compField.GetValue(profile) as System.Collections.IList : null;
            if (comps == null) continue;
            foreach (object c in comps)
            {
                if (c == null) continue;
                string n = c.GetType().Name;
                if (System.Array.IndexOf(OffEffects, n) >= 0) SetActive(c, false);
                else if (n == "Bloom")
                {
                    if (q <= MobileSupport.Low) SetActive(c, false);
                    else if (q == MobileSupport.Medium)
                    {
                        SetParam(c, "highQualityFiltering", false);
                        SetParam(c, "downscale", "Quarter");
                        SetParam(c, "maxIterations", 5);
                    }
                }
            }
        }
    }

    static void SetActive(object comp, bool on)
    {
        FieldInfo f = comp.GetType().GetField("active", BindingFlags.Public | BindingFlags.Instance);
        if (f != null && f.FieldType == typeof(bool)) f.SetValue(comp, on);
    }

    static void SetParam(object comp, string field, object value)
    {
        FieldInfo f = comp.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);
        object p = f != null ? f.GetValue(comp) : null;
        if (p == null) return;
        PropertyInfo val = p.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
        if (val == null || !val.CanWrite) return;
        System.Type t = val.PropertyType;
        object v = null;
        if (t.IsEnum && value is string && System.Enum.IsDefined(t, value)) v = System.Enum.Parse(t, (string)value);
        else if (t == typeof(bool) && value is bool) v = value;
        else if (t == typeof(int) && value is int) v = Mathf.Min((int)val.GetValue(p), (int)value);
        if (v == null) return;
        PropertyInfo over = p.GetType().GetProperty("overrideState", BindingFlags.Public | BindingFlags.Instance);
        if (over != null && over.CanWrite) over.SetValue(p, true);
        val.SetValue(p, v);
    }

    void Update()
    {
        if (Hold) return;
        // Si cambiaron la calidad en AJUSTES, se vuelve a aplicar (la decoración, al cargar el próximo nivel)
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = 1f;
            if (MobileSupport.Quality != applied) Apply();
            else ApplyCameraAndSun();
        }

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

        if (lowTime >= 2f && scale > minScale)
        {
            scale = Mathf.Max(minScale, scale - 0.05f);
            { renderScale.SetValue(urp, scale); CurrentScale = scale; }
            lowTime = 0f;
        }
        else if (highTime >= 6f && scale < maxScale)
        {
            scale = Mathf.Min(maxScale, scale + 0.05f);
            { renderScale.SetValue(urp, scale); CurrentScale = scale; }
            highTime = 0f;
        }
    }
}
