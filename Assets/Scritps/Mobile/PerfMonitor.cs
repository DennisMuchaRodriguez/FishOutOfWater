using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// MEDIDOR DE RENDIMIENTO: para medir en el celular de verdad, no a ojo.
// Se prende y se apaga con F3 (PC) o con un toque rápido de TRES dedos a la vez (celular); queda guardado.
// En el APK de medición (Herramientas/Celular/Compilar APK de medición, define FOW_MEDIDOR) o en una build
// "Development" arranca siempre prendido.
// Arriba a la izquierda, cada medio segundo:
//   FPS, ms por cuadro, 1 % bajo y peor cuadro (los tirones de los últimos 5 s),
//   CPU (hilo principal, sin la espera del vsync), hilo de dibujo y GPU (FrameTimingManager) y dónde está el límite,
//   draw calls, SetPass, lotes, triángulos, sombras, basura por cuadro (GC, solo en Development),
//   resolución de dibujo (la dinámica de MobilePerformance), calidad, aves, peces y celdas de decoración prendidas.
// Registro (adb logcat, etiqueta Unity):
//   [FOW-INFO]  una vez al prender: celular, GPU, API gráfica, memoria, pantalla.
//   [FOW-PERF]  cada 5 s: promedio de esa ventana.
//   [FOW-PRUEBA] con F4 / toque de CUATRO dedos (en el APK de medición, sola una vez a los 25 s en el lago): PerfTest
//               apaga una por una las partes del juego y mide cuántos FPS se ganan sin cada una (tabla en pantalla).
//   [FOW-CENSO] 10 s después de cargar cada escena (y al empezar la PRUEBA): qué hay prendido y visible,
//               agrupado por objeto (triángulos, dibujos, sombras), luces, animadores, física, partículas y los
//               scripts más repetidos. Recorre la escena una sola vez a pedido: un tirón chico, solo al medir.
// Herramientas/Movil/medir_celular.sh junta esas líneas, la temperatura y capturas de pantalla por USB.
// Apagado no mide ni dibuja nada (solo mira F3/F4 y los toques).
[DefaultExecutionOrder(-400)]
public class PerfMonitor : MonoBehaviour
{
    const string PrefKey = "FOW_Medidor";
    const float UiInterval = 0.5f, LogInterval = 5f, CensusDelay = 10f;
    const int MaxFrames = 2048;

    public static PerfMonitor Instance { get; private set; }
    public static bool Shown { get; private set; }

    // Tiempos del último cuadro (FrameTimingManager), para la PRUEBA (PerfTest)
    public static double FrameCpu { get; private set; }
    public static double FrameRender { get; private set; }
    public static double FrameGpu { get; private set; }
    public static bool FrameTimed { get; private set; }

    public Canvas OwnCanvas { get { return canvas; } }

    // Siempre prendido al arrancar en las builds de medición
    static bool Forced
    {
        get
        {
#if FOW_MEDIDOR
            return true;
#else
            return Debug.isDebugBuild && !Application.isEditor;
#endif
        }
    }

    struct Acc
    {
        public int frames, timed;
        public double time, cpu, render, gpu, dc, setPass, batches, tris, shadows, gc;
    }

    Acc ui, log;
    readonly float[] frameMs = new float[MaxFrames];
    readonly float[] sortBuf = new float[MaxFrames];
    int windowFrames;
    float uiTimer, logTimer, censusTimer = -1f;
    float lastLow = -1f, lastWorst = -1f;
    readonly FrameTiming[] timing = new FrameTiming[1];

    ProfilerRecorder recDraw, recSetPass, recBatches, recTris, recShadows, recGc, recMem;
    bool recording;

    Canvas canvas;
    TextMeshProUGUI text, resultText;
    Image resultBg;
    int dismissedResult = -1, shownResult = -1;
#if FOW_MEDIDOR
    float lakeTime;
    static bool autoTestDone;
#endif
    readonly StringBuilder sb = new StringBuilder(1024);
    string censusSummary = "";

    // Gesto de varios dedos
    bool tracking;
    int maxTouches, prevTouches;
    float gestureStart;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        bool on = Forced || PlayerPrefs.GetInt(PrefKey, 0) == 1;
        if (on) SetShown(true, false);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopRecorders();
        if (Instance == this) Instance = null;
        Shown = false;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (Shown) censusTimer = CensusDelay;
        ResetWindow();
    }

    public void SetShown(bool on, bool save = true)
    {
        Shown = on;
        if (save)
        {
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }
        if (on)
        {
            if (canvas == null) BuildUi();
            canvas.enabled = true;
            StartRecorders();
            ResetWindow();
            ui = default(Acc);
            uiTimer = 0f;
            censusTimer = CensusDelay;
            LogInfo();
        }
        else
        {
            if (canvas != null) canvas.enabled = false;
            StopRecorders();
            censusTimer = -1f;
            // Cerrar el medidor también cierra la tabla de la prueba
            dismissedResult = PerfTest.ResultVersion;
        }
    }

    public void CensusNow()
    {
        Census();
    }

    // La PRUEBA: apaga una por una las partes del juego y mide (PerfTest)
    public void RequestTest()
    {
        if (!Shown) SetShown(true);
        PerfTest test = GetComponent<PerfTest>();
        if (test == null) test = gameObject.AddComponent<PerfTest>();
        test.Begin();
    }

    // APK de medición: la prueba corre sola una vez, después de 25 s jugando en el lago
    void AutoTest(float dt)
    {
#if FOW_MEDIDOR
        if (autoTestDone || PerfTest.Running) return;
        bool playing = LakeVolume.Instance != null && !GameDirector.InCinematic && !PauseMenu.IsPaused && !PauseMenu.GameEnded &&
                       PlayerController_Base.Local != null && !PlayerController_Base.Local.isDead;
        if (!playing) return;
        lakeTime += dt;
        if (lakeTime < 25f) return;
        autoTestDone = true;
        RequestTest();
#endif
    }

    // ======================= CADA CUADRO =======================

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F3)) SetShown(!Shown);
        if (Input.GetKeyDown(KeyCode.F4)) RequestTest();
        DetectGesture();
        if (!Shown) return;

        float dt = Time.unscaledDeltaTime;
        double cpu = 0.0, render = 0.0, gpu = 0.0;
        FrameTimingManager.CaptureFrameTimings();
        bool timed = FrameTimingManager.GetLatestTimings(1, timing) > 0;
        if (timed)
        {
            FrameTiming t = timing[0];
            cpu = System.Math.Max(0.0, t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime);
            render = t.cpuRenderThreadFrameTime;
            gpu = t.gpuFrameTime;
            timed = cpu > 0.0 || gpu > 0.0;
        }
        FrameTimed = timed;
        FrameCpu = cpu;
        FrameRender = render;
        FrameGpu = gpu;
        AutoTest(dt);
        Add(ref ui, dt, timed, cpu, render, gpu);
        Add(ref log, dt, timed, cpu, render, gpu);
        if (windowFrames < MaxFrames) frameMs[windowFrames++] = dt * 1000f;

        logTimer += dt;
        if (logTimer >= LogInterval)
        {
            ComputeLows();
            LogWindow();
            ResetWindow();
        }

        uiTimer += dt;
        if (uiTimer >= UiInterval)
        {
            uiTimer = 0f;
            RefreshText();
            ui = default(Acc);
        }

        if (censusTimer > 0f && !PerfTest.Running)
        {
            censusTimer -= dt;
            if (censusTimer <= 0f)
            {
                censusTimer = -1f;
                Census();
                // El tirón del censo no cuenta en la ventana
                ResetWindow();
            }
        }
    }

    void Add(ref Acc a, float dt, bool timed, double cpu, double render, double gpu)
    {
        a.frames++;
        a.time += dt;
        if (timed)
        {
            a.timed++;
            a.cpu += cpu;
            a.render += render;
            a.gpu += gpu;
        }
        if (recording)
        {
            a.dc += recDraw.LastValue;
            a.setPass += recSetPass.LastValue;
            a.batches += recBatches.LastValue;
            a.tris += recTris.LastValue;
            a.shadows += recShadows.LastValue;
            a.gc += recGc.LastValue;
        }
    }

    void ResetWindow()
    {
        log = default(Acc);
        windowFrames = 0;
        logTimer = 0f;
    }

    // 1 % bajo: los FPS del 1 % de cuadros más lentos de la ventana; peor: el cuadro más largo
    void ComputeLows()
    {
        int n = windowFrames;
        if (n < 10) return;
        System.Array.Copy(frameMs, sortBuf, n);
        System.Array.Sort(sortBuf, 0, n);
        int count = Mathf.Max(1, n / 100);
        float sum = 0f;
        for (int i = n - count; i < n; i++) sum += sortBuf[i];
        float slow = sum / count;
        lastLow = slow > 0f ? 1000f / slow : 0f;
        lastWorst = sortBuf[n - 1];
    }

    // ======================= MEDICIONES DEL MOTOR =======================

    void StartRecorders()
    {
        if (recording) return;
        recDraw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        recSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        recBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        recTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        recShadows = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
        recGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        recMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        recording = true;
    }

    void StopRecorders()
    {
        if (!recording) return;
        recDraw.Dispose();
        recSetPass.Dispose();
        recBatches.Dispose();
        recTris.Dispose();
        recShadows.Dispose();
        recGc.Dispose();
        recMem.Dispose();
        recording = false;
    }

    static bool GcAvailable { get { return Debug.isDebugBuild; } }

    // Dónde se va el tiempo del cuadro
    static string Limit(float fps, double cpu, double render, double gpu, int timed)
    {
        if (fps >= 57f) return "OK";
        if (timed == 0) return "?";
        double worst = System.Math.Max(cpu, System.Math.Max(render, gpu));
        if (worst < 13.0) return "ESPERA (vsync o calor)";
        if (gpu >= cpu && gpu >= render) return "GPU (pantalla, sombras, efectos)";
        if (render > cpu) return "CPU-DIBUJO (objetos, draw calls)";
        return "CPU-CODIGO (scripts, física, IA)";
    }

    static string QualityName()
    {
        switch (MobileSupport.Quality)
        {
            case MobileSupport.Low: return "BAJA";
            case MobileSupport.Medium: return "MEDIA";
            default: return "ALTA";
        }
    }

    static string Count(double v)
    {
        if (v >= 1000000.0) return (v / 1000000.0).ToString("0.00") + "M";
        if (v >= 10000.0) return (v / 1000.0).ToString("0") + "k";
        return v.ToString("0");
    }

    // ======================= PANTALLA =======================

    void BuildUi()
    {
        GameObject go = new GameObject("Medidor", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;
        // Sin GraphicRaycaster: nunca tapa los toques ni los clics

        Vector2 topLeft = new Vector2(0f, 1f);
        Image bg = MenuUI.Img("Fondo", go.transform, MenuUI.Pixel, new Color(0f, 0.02f, 0.05f, 0.62f), topLeft,
                              Vector2.zero, new Vector2(520f, 150f));
        bg.rectTransform.pivot = topLeft;
        bg.rectTransform.anchoredPosition = new Vector2(100f, -6f);
        bg.canvasRenderer.cullTransparentMesh = true;

        text = MenuUI.Text("Texto", bg.transform, "", 14f, topLeft, Vector2.zero, new Vector2(504f, 140f), Color.white);
        text.rectTransform.pivot = topLeft;
        text.rectTransform.anchoredPosition = new Vector2(8f, -5f);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.richText = true;
        text.lineSpacing = -8f;

        // Tabla de la PRUEBA (debajo del medidor)
        resultBg = MenuUI.Img("FondoPrueba", go.transform, MenuUI.Pixel, new Color(0.03f, 0.01f, 0.06f, 0.78f), topLeft,
                              Vector2.zero, new Vector2(620f, 330f));
        resultBg.rectTransform.pivot = topLeft;
        resultBg.rectTransform.anchoredPosition = new Vector2(100f, -162f);
        resultBg.canvasRenderer.cullTransparentMesh = true;
        resultText = MenuUI.Text("TextoPrueba", resultBg.transform, "", 14f, topLeft, Vector2.zero, new Vector2(604f, 320f), Color.white);
        resultText.rectTransform.pivot = topLeft;
        resultText.rectTransform.anchoredPosition = new Vector2(8f, -5f);
        resultText.alignment = TextAlignmentOptions.TopLeft;
        resultText.textWrappingMode = TextWrappingModes.NoWrap;
        resultText.overflowMode = TextOverflowModes.Overflow;
        resultText.richText = true;
        resultText.lineSpacing = -6f;
        resultBg.gameObject.SetActive(false);
    }

    void RefreshResult()
    {
        if (resultBg == null) return;
        bool want = PerfTest.Result.Length > 0 && PerfTest.ResultVersion != dismissedResult;
        if (want && shownResult != PerfTest.ResultVersion)
        {
            resultText.text = PerfTest.Result;
            shownResult = PerfTest.ResultVersion;
        }
        if (resultBg.gameObject.activeSelf != want) resultBg.gameObject.SetActive(want);
    }

    void RefreshText()
    {
        if (text == null || ui.frames == 0) return;
        float fps = ui.time > 0.0 ? (float)(ui.frames / ui.time) : 0f;
        float ms = fps > 0f ? 1000f / fps : 0f;
        string col = fps >= 55f ? "#7CFF8A" : fps >= 40f ? "#FFE066" : "#FF6B6B";
        double cpu = ui.timed > 0 ? ui.cpu / ui.timed : 0.0;
        double render = ui.timed > 0 ? ui.render / ui.timed : 0.0;
        double gpu = ui.timed > 0 ? ui.gpu / ui.timed : 0.0;
        double f = ui.frames;

        sb.Length = 0;
        sb.Append("<b><color=").Append(col).Append('>').Append(fps.ToString("0")).Append(" FPS</color></b>  ")
          .Append(ms.ToString("0.0")).Append(" ms   1% bajo ")
          .Append(lastLow >= 0f ? lastLow.ToString("0") : "-").Append("   peor ")
          .Append(lastWorst >= 0f ? lastWorst.ToString("0") : "-").Append(" ms\n");
        if (ui.timed > 0)
        {
            sb.Append("CPU ").Append(cpu.ToString("0.0")).Append("  dibujo ").Append(render.ToString("0.0"))
              .Append("  GPU ").Append(gpu > 0.0 ? gpu.ToString("0.0") : "-").Append(" ms  ");
        }
        else sb.Append("CPU/GPU: sin datos  ");
        sb.Append("<color=#9AD8FF>").Append(Limit(fps, cpu, render, gpu, ui.timed)).Append("</color>\n");
        if (recording)
        {
            sb.Append("Draw ").Append(Count(ui.dc / f)).Append("  SetPass ").Append(Count(ui.setPass / f))
              .Append("  Lotes ").Append(Count(ui.batches / f)).Append("  Tri ").Append(Count(ui.tris / f))
              .Append("  Sombras ").Append(Count(ui.shadows / f)).Append('\n');
        }
        float scale = MobilePerformance.CurrentScale;
        sb.Append("Res ");
        if (scale > 0f)
        {
            sb.Append(scale.ToString("0.00")).Append(" (").Append(Mathf.RoundToInt(Screen.width * scale)).Append('x')
              .Append(Mathf.RoundToInt(Screen.height * scale)).Append(")  ");
        }
        else sb.Append(Screen.width).Append('x').Append(Screen.height).Append("  ");
        sb.Append("Calidad ").Append(QualityName());
        if (recording && GcAvailable) sb.Append("  GC ").Append((ui.gc / f / 1024.0).ToString("0.0")).Append(" KB/c");
        if (recording && recMem.LastValue > 0) sb.Append("  Mem ").Append(recMem.LastValue / (1024 * 1024)).Append(" MB");
        sb.Append('\n');
        int cellsOn, cellsTotal;
        DecorationCells.CountAll(out cellsOn, out cellsTotal);
        sb.Append("Aves ").Append(BirdAI.All.Count).Append("  Peces ").Append(FishAI.All.Count);
        if (cellsTotal > 0) sb.Append("  Celdas ").Append(cellsOn).Append('/').Append(cellsTotal);
        sb.Append("  ").Append(SceneManager.GetActiveScene().name);
        if (censusSummary.Length > 0) sb.Append('\n').Append(censusSummary);
        if (PerfTest.Running) sb.Append("\n<b><color=#FFB86B>").Append(PerfTest.Progress).Append("</color></b>");
        text.SetText(sb);
        RefreshResult();
    }

    // ======================= REGISTRO =======================

    static void Line(string s)
    {
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", s);
    }

    void LogInfo()
    {
        Resolution r = Screen.currentResolution;
        Line("[FOW-INFO] modelo=" + SystemInfo.deviceModel + " gpu=" + SystemInfo.graphicsDeviceName +
             " api=" + SystemInfo.graphicsDeviceType + " ram=" + SystemInfo.systemMemorySize + "MB vram=" +
             SystemInfo.graphicsMemorySize + "MB cpu=" + SystemInfo.processorType + "x" + SystemInfo.processorCount +
             " pantalla=" + Screen.width + "x" + Screen.height + "@" + r.refreshRateRatio.value.ToString("0") +
             "Hz calidad=" + QualityName() + " objetivo=" + Application.targetFrameRate + " vsync=" +
             QualitySettings.vSyncCount + " frameTiming=" + FrameTimingManager.IsFeatureEnabled() +
             " version=" + Application.version + " unity=" + Application.unityVersion);
    }

    void LogWindow()
    {
        if (log.frames == 0) return;
        double f = log.frames;
        float fps = log.time > 0.0 ? (float)(log.frames / log.time) : 0f;
        double cpu = log.timed > 0 ? log.cpu / log.timed : 0.0;
        double render = log.timed > 0 ? log.render / log.timed : 0.0;
        double gpu = log.timed > 0 ? log.gpu / log.timed : 0.0;
        int cellsOn, cellsTotal;
        DecorationCells.CountAll(out cellsOn, out cellsTotal);
        string limit = Limit(fps, cpu, render, gpu, log.timed);
        int space = limit.IndexOf(' ');
        if (space > 0) limit = limit.Substring(0, space);
        sb.Length = 0;
        sb.Append("[FOW-PERF] t=").Append(Time.realtimeSinceStartup.ToString("0"))
          .Append(" escena=").Append(SceneManager.GetActiveScene().name)
          .Append(" fps=").Append(fps.ToString("0.0"))
          .Append(" bajo1=").Append(lastLow.ToString("0.0"))
          .Append(" peor=").Append(lastWorst.ToString("0.0"))
          .Append(" cpu=").Append(cpu.ToString("0.0"))
          .Append(" dibujo=").Append(render.ToString("0.0"))
          .Append(" gpu=").Append(gpu.ToString("0.0"))
          .Append(" limite=").Append(limit);
        if (recording)
        {
            sb.Append(" dc=").Append((log.dc / f).ToString("0"))
              .Append(" setpass=").Append((log.setPass / f).ToString("0"))
              .Append(" lotes=").Append((log.batches / f).ToString("0"))
              .Append(" tris=").Append((log.tris / f).ToString("0"))
              .Append(" sombras=").Append((log.shadows / f).ToString("0"));
            if (GcAvailable) sb.Append(" gcKB=").Append((log.gc / f / 1024.0).ToString("0.00"));
            sb.Append(" memMB=").Append(recMem.LastValue / (1024 * 1024));
        }
        sb.Append(" res=").Append(MobilePerformance.CurrentScale.ToString("0.00"))
          .Append(" q=").Append(QualityName())
          .Append(" aves=").Append(BirdAI.All.Count)
          .Append(" peces=").Append(FishAI.All.Count)
          .Append(" celdas=").Append(cellsOn).Append('/').Append(cellsTotal);
        Line(sb.ToString());
    }

    // ======================= CENSO DE LA ESCENA =======================

    class Group
    {
        public string name;
        public int visible, active, draws, shadows, particles;
        public long tris;
    }

    readonly List<GameObject> roots = new List<GameObject>();
    readonly List<GameObject> rootBuf = new List<GameObject>();
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Material> mats = new List<Material>();
    readonly List<Light> lights = new List<Light>();
    readonly List<Animator> animators = new List<Animator>();
    readonly List<Rigidbody> bodies = new List<Rigidbody>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<ParticleSystem> systems = new List<ParticleSystem>();
    readonly List<AudioSource> audios = new List<AudioSource>();
    readonly List<MonoBehaviour> behaviours = new List<MonoBehaviour>();
    readonly Dictionary<Mesh, int> meshTris = new Dictionary<Mesh, int>();

    int MeshTris(Mesh m)
    {
        if (m == null) return 0;
        int t;
        if (meshTris.TryGetValue(m, out t)) return t;
        long idx = 0;
        for (int i = 0; i < m.subMeshCount; i++)
            if (m.GetTopology(i) == MeshTopology.Triangles) idx += m.GetIndexCount(i);
        t = (int)(idx / 3);
        meshTris[m] = t;
        return t;
    }

    // Raíz/hijo: por ejemplo "Lago/Decoracion" (agrupar solo por la raíz junta todo el nivel)
    static string GroupName(Transform t)
    {
        Transform child = t;
        while (child.parent != null && child.parent.parent != null) child = child.parent;
        return child.parent == null ? child.name : child.parent.name + "/" + child.name;
    }

    void Census()
    {
        float start = Time.realtimeSinceStartup;
        roots.Clear();
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene sc = SceneManager.GetSceneAt(s);
            if (!sc.isLoaded) continue;
            sc.GetRootGameObjects(rootBuf);
            roots.AddRange(rootBuf);
        }
        // Lo que vive entre escenas (DontDestroyOnLoad)
        Scene own = gameObject.scene;
        if (own.IsValid() && own.isLoaded)
        {
            own.GetRootGameObjects(rootBuf);
            roots.AddRange(rootBuf);
        }

        Dictionary<string, Group> groups = new Dictionary<string, Group>();
        Dictionary<string, int> scripts = new Dictionary<string, int>();
        int active = 0, visible = 0, shadowVis = 0, skinnedVis = 0, draws = 0;
        long tris = 0;
        int lightCount = 0, lightShadows = 0, animOn = 0, animAlways = 0, rbCount = 0, rbAwake = 0, colCount = 0;
        int psPlaying = 0, particleCount = 0, audioPlaying = 0, scriptCount = 0;

        foreach (GameObject root in roots)
        {
            if (root == null || !root.activeInHierarchy) continue;

            root.GetComponentsInChildren(false, renderers);
            foreach (Renderer r in renderers)
            {
                if (!r.enabled) continue;
                active++;
                string key = GroupName(r.transform);
                Group g;
                if (!groups.TryGetValue(key, out g))
                {
                    g = new Group { name = key };
                    groups.Add(key, g);
                }
                g.active++;
                if (!r.isVisible) continue;
                visible++;
                g.visible++;
                r.GetSharedMaterials(mats);
                int d = mats.Count;
                int t = 0;
                if (r is MeshRenderer)
                {
                    MeshFilter mf;
                    if (r.TryGetComponent(out mf)) t = MeshTris(mf.sharedMesh);
                }
                else if (r is SkinnedMeshRenderer)
                {
                    t = MeshTris(((SkinnedMeshRenderer)r).sharedMesh);
                    skinnedVis++;
                }
                else if (r is ParticleSystemRenderer) g.particles++;
                draws += d;
                g.draws += d;
                tris += t;
                g.tris += t;
                if (r.shadowCastingMode != ShadowCastingMode.Off)
                {
                    shadowVis++;
                    g.shadows++;
                }
            }

            root.GetComponentsInChildren(false, lights);
            foreach (Light l in lights)
            {
                if (!l.enabled) continue;
                lightCount++;
                if (l.shadows != LightShadows.None) lightShadows++;
            }

            root.GetComponentsInChildren(false, animators);
            foreach (Animator a in animators)
            {
                if (!a.enabled) continue;
                animOn++;
                if (a.cullingMode == AnimatorCullingMode.AlwaysAnimate) animAlways++;
            }

            root.GetComponentsInChildren(false, bodies);
            foreach (Rigidbody rb in bodies)
            {
                rbCount++;
                if (!rb.isKinematic && !rb.IsSleeping()) rbAwake++;
            }

            root.GetComponentsInChildren(false, colliders);
            foreach (Collider c in colliders) if (c.enabled) colCount++;

            root.GetComponentsInChildren(false, systems);
            foreach (ParticleSystem ps in systems)
            {
                if (!ps.isPlaying) continue;
                psPlaying++;
                particleCount += ps.particleCount;
            }

            root.GetComponentsInChildren(false, audios);
            foreach (AudioSource au in audios) if (au.enabled && au.isPlaying) audioPlaying++;

            root.GetComponentsInChildren(false, behaviours);
            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb == null || !mb.enabled) continue;
                scriptCount++;
                string n = mb.GetType().Name;
                int c;
                scripts.TryGetValue(n, out c);
                scripts[n] = c + 1;
            }
        }

        float took = (Time.realtimeSinceStartup - start) * 1000f;
        string scene = SceneManager.GetActiveScene().name;
        Line("[FOW-CENSO] escena=" + scene + " renderers=" + active + " visibles=" + visible + " dibujos=" + draws +
             " tris=" + tris + " sombrasVisibles=" + shadowVis + " animadosVisibles=" + skinnedVis + " luces=" + lightCount +
             " lucesConSombra=" + lightShadows + " animadores=" + animOn + " animSiempre=" + animAlways +
             " rigidbodies=" + rbCount + " despiertos=" + rbAwake + " colliders=" + colCount +
             " particulasSistemas=" + psPlaying + " particulas=" + particleCount + " sonando=" + audioPlaying +
             " scripts=" + scriptCount + " censoMs=" + took.ToString("0"));

        // Los grupos que más dibujan (por triángulos visibles)
        List<Group> list = new List<Group>(groups.Values);
        list.Sort((a, b) => b.tris != a.tris ? b.tris.CompareTo(a.tris) : b.visible.CompareTo(a.visible));
        for (int i = 0; i < list.Count && i < 12; i++)
        {
            Group g = list[i];
            Line("[FOW-CENSO] grupo=\"" + g.name + "\" visibles=" + g.visible + "/" + g.active + " tris=" + g.tris +
                 " dibujos=" + g.draws + " sombras=" + g.shadows + " particulas=" + g.particles);
        }

        // Los scripts más repetidos (cada Update cuesta, aunque sea poco)
        List<KeyValuePair<string, int>> top = new List<KeyValuePair<string, int>>(scripts);
        top.Sort((a, b) => b.Value.CompareTo(a.Value));
        StringBuilder s2 = new StringBuilder("[FOW-CENSO] scripts:");
        for (int i = 0; i < top.Count && i < 15; i++) s2.Append(' ').Append(top[i].Key).Append('=').Append(top[i].Value);
        Line(s2.ToString());

        // Cámara, niebla y terreno
        Camera cam = Camera.main;
        if (cam == null && PlayerController_Base.Local != null) cam = PlayerController_Base.Local.PlayerCamera;
        StringBuilder e = new StringBuilder("[FOW-CENSO] camara=");
        if (cam != null) e.Append(cam.name).Append(" lejos=").Append(cam.farClipPlane.ToString("0"));
        else e.Append("ninguna");
        e.Append(" niebla=").Append(RenderSettings.fog ? RenderSettings.fogDensity.ToString("0.0000") : "no")
         .Append(" lodBias=").Append(QualitySettings.lodBias.ToString("0.00"));
        foreach (Terrain tr in Terrain.activeTerrains)
        {
            if (tr == null) continue;
            e.Append(" terreno=").Append(tr.name).Append("(error=").Append(tr.heightmapPixelError.ToString("0"))
             .Append(" base=").Append(tr.basemapDistance.ToString("0"))
             .Append(" pasto=").Append(tr.drawTreesAndFoliage ? tr.detailObjectDistance.ToString("0") : "no")
             .Append(" arboles=").Append(tr.drawTreesAndFoliage ? tr.treeDistance.ToString("0") : "no")
             .Append(" sombra=").Append(tr.shadowCastingMode).Append(')');
        }
        Line(e.ToString());

        censusSummary = "<color=#C9B6FF>Censo: " + visible + " visibles, " + Count(tris) + " tri, " + draws +
                        " dibujos, " + shadowVis + " con sombra, luces " + lightCount + ", anim " + animOn +
                        ", física " + rbAwake + "/" + rbCount + "</color>";
        meshTris.Clear();
    }

    // ======================= GESTO DE VARIOS DEDOS =======================
    // Todos los dedos apoyados en menos de 0,35 s y levantados antes de 0,8 s: 3 dedos = prender/apagar,
    // 4 dedos = PRUEBA (con censo). Jugando no pasa: el joystick queda apoyado mucho más tiempo.

    void DetectGesture()
    {
        int n = Input.touchCount;
        float now = Time.unscaledTime;
        if (n == 0)
        {
            if (tracking && now - gestureStart < 0.8f)
            {
                if (maxTouches == 3) SetShown(!Shown);
                else if (maxTouches == 4) RequestTest();
            }
            tracking = false;
            maxTouches = 0;
            prevTouches = 0;
            return;
        }
        if (prevTouches == 0)
        {
            tracking = true;
            gestureStart = now;
            maxTouches = 0;
        }
        prevTouches = n;
        if (!tracking) return;
        if (now - gestureStart > 0.8f)
        {
            tracking = false;
            return;
        }
        if (n > maxTouches)
        {
            if (now - gestureStart > 0.35f) tracking = false;
            else maxTouches = n;
        }
    }
}
