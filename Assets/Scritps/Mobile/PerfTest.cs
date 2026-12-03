using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// PRUEBA DE RENDIMIENTO (parte del MEDIDOR, PerfMonitor): apaga UNA POR UNA las partes del juego unos segundos y
// mide cuántos FPS se ganan sin cada una. Así se sabe qué es lo que de verdad frena en ESE celular, sin adivinar.
// Se arranca con un toque de CUATRO dedos (o F4); en el APK de medición corre sola una vez, 25 s después de entrar al
// lago. Dura ~1 minuto: el juego se ve raro mientras tanto (sin terreno, sin agua, quieto...). Es normal.
// Al terminar queda una tabla en pantalla (ordenada: lo que más cuesta arriba) y líneas "[FOW-PRUEBA]" en el registro.
// Cada paso: se apaga una cosa, se esperan 1,2 s, se mide 3 s y se vuelve a prender (todo queda como estaba).
// Si cambia la escena en medio, la prueba se corta y se restaura lo que quede.
public class PerfTest : MonoBehaviour
{
    public static bool Running { get; private set; }
    public static string Progress { get; private set; } = "";
    public static string Result { get; private set; } = "";
    public static int ResultVersion { get; private set; }

    const float Settle = 1.2f, Measure = 3f;

    class Step
    {
        public string name;
        public System.Action apply, restore;
        public float fps;
        public double cpu, render, gpu;
    }

    readonly List<Step> steps = new List<Step>();
    Step current;
    Coroutine routine;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Abort("");
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (Running) Abort("Prueba cortada: cambió la escena. Vuelve a probar con 4 dedos.");
    }

    public void Begin()
    {
        if (Running) return;
        routine = StartCoroutine(Run());
    }

    void Abort(string message)
    {
        if (!Running) return;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        SafeRestore(current);
        current = null;
        Running = false;
        MobilePerformance.Hold = false;
        Progress = "";
        if (message.Length > 0)
        {
            Result = message;
            ResultVersion++;
        }
    }

    static void SafeRestore(Step s)
    {
        if (s == null || s.restore == null) return;
        try { s.restore(); }
        catch (System.Exception e) { Debug.LogWarning("[FOW-PRUEBA] no se pudo restaurar " + s.name + ": " + e.Message); }
    }

    IEnumerator Run()
    {
        Running = true;
        MobilePerformance.Hold = true;   // que la resolución dinámica y las sombras no cambien en medio
        Result = "";
        ResultVersion++;
        string failed = null;
        try
        {
            if (PerfMonitor.Instance != null) PerfMonitor.Instance.CensusNow();
            BuildSteps();
        }
        catch (System.Exception e)
        {
            failed = e.Message;
        }
        if (failed != null)
        {
            // Nunca queda trabada: se suelta la resolución y se avisa
            Running = false;
            MobilePerformance.Hold = false;
            Progress = "";
            routine = null;
            Result = "La prueba no pudo empezar: " + failed;
            ResultVersion++;
            Debug.LogWarning("[FOW-PRUEBA] no pudo empezar: " + failed);
            yield break;
        }

        for (int i = 0; i < steps.Count; i++)
        {
            Step s = steps[i];
            current = s;
            Progress = "PRUEBA " + (i + 1) + "/" + steps.Count + ": " + s.name + "  (no toques nada)";
            bool applied = true;
            try { if (s.apply != null) s.apply(); }
            catch (System.Exception e)
            {
                applied = false;
                Debug.LogWarning("[FOW-PRUEBA] no se pudo aplicar " + s.name + ": " + e.Message);
            }

            float t = 0f;
            while (t < Settle) { t += Time.unscaledDeltaTime; yield return null; }

            int frames = 0, timed = 0;
            double time = 0.0, cpu = 0.0, render = 0.0, gpu = 0.0;
            while (time < Measure)
            {
                yield return null;
                time += Time.unscaledDeltaTime;
                frames++;
                if (PerfMonitor.FrameTimed)
                {
                    timed++;
                    cpu += PerfMonitor.FrameCpu;
                    render += PerfMonitor.FrameRender;
                    gpu += PerfMonitor.FrameGpu;
                }
            }
            s.fps = applied && time > 0.0 ? (float)(frames / time) : -1f;
            s.cpu = timed > 0 ? cpu / timed : 0.0;
            s.render = timed > 0 ? render / timed : 0.0;
            s.gpu = timed > 0 ? gpu / timed : 0.0;

            SafeRestore(s);
            current = null;
            t = 0f;
            while (t < 0.5f) { t += Time.unscaledDeltaTime; yield return null; }
        }

        Running = false;
        MobilePerformance.Hold = false;
        Progress = "";
        routine = null;
        Report();
    }

    void Report()
    {
        Step first = steps[0], last = steps[steps.Count - 1];
        float baseFps = (first.fps + last.fps) * 0.5f;
        List<Step> parts = new List<Step>();
        for (int i = 1; i < steps.Count - 1; i++) if (steps[i].fps > 0f) parts.Add(steps[i]);
        parts.Sort((a, b) => b.fps.CompareTo(a.fps));

        StringBuilder sb = new StringBuilder(1024);
        sb.Append("<b>PRUEBA: FPS SIN CADA COSA</b>  (normal ").Append(first.fps.ToString("0")).Append(" → ")
          .Append(last.fps.ToString("0")).Append(" al final)\n");
        sb.Append("<size=85%>CPU ").Append(first.cpu.ToString("0.0")).Append(" ms · dibujo ").Append(first.render.ToString("0.0"))
          .Append(" · GPU ").Append(first.gpu.ToString("0.0")).Append(" ms en el juego normal</size>\n");
        foreach (Step s in parts)
        {
            float gain = s.fps - baseFps;
            string col = gain >= 8f ? "#FF6B6B" : gain >= 3f ? "#FFE066" : "#9AA8B8";
            sb.Append("<color=").Append(col).Append('>').Append(gain >= 0f ? "+" : "").Append(gain.ToString("0"))
              .Append("</color>  ").Append(s.name).Append("  <size=80%>(").Append(s.fps.ToString("0")).Append(" fps · CPU ")
              .Append(s.cpu.ToString("0")).Append(" · dib ").Append(s.render.ToString("0")).Append(" · GPU ")
              .Append(s.gpu.ToString("0")).Append(")</size>\n");
        }
        sb.Append("<size=80%>Saca una captura de esta tabla. Se cierra con 3 dedos.</size>");
        Result = sb.ToString();
        ResultVersion++;

        foreach (Step s in steps)
        {
            float gain = s.fps - baseFps;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}",
                "[FOW-PRUEBA] paso=\"" + s.name + "\" fps=" + s.fps.ToString("0.0") + " cpu=" + s.cpu.ToString("0.0") +
                " dibujo=" + s.render.ToString("0.0") + " gpu=" + s.gpu.ToString("0.0") + " dif=" + gain.ToString("+0.0;-0.0") +
                " escena=" + SceneManager.GetActiveScene().name + " q=" + MobileSupport.Quality);
        }
    }

    // ======================= LOS PASOS =======================

    void BuildSteps()
    {
        steps.Clear();
        steps.Add(new Step { name = "Normal (todo prendido)" });

        Camera cam = Camera.main;
        if (cam == null && PlayerController_Base.Local != null) cam = PlayerController_Base.Local.PlayerCamera;

        // Resolución a la mitad: si sube mucho, la GPU está llena de píxeles (pantalla, transparencias, efectos)
        RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
        PropertyInfo scaleProp = rp != null ? rp.GetType().GetProperty("renderScale", BindingFlags.Public | BindingFlags.Instance) : null;
        if (scaleProp != null && scaleProp.PropertyType == typeof(float) && scaleProp.CanWrite)
        {
            float old = 1f;
            steps.Add(new Step
            {
                name = "Resolución a la mitad",
                apply = () => { old = (float)scaleProp.GetValue(rp); scaleProp.SetValue(rp, Mathf.Max(0.25f, old * 0.5f)); },
                restore = () => scaleProp.SetValue(rp, old),
            });
        }

        // Post-procesado (bloom, color)
        Component camData = cam != null ? cam.GetComponent("UniversalAdditionalCameraData") : null;
        PropertyInfo postProp = camData != null ? camData.GetType().GetProperty("renderPostProcessing", BindingFlags.Public | BindingFlags.Instance) : null;
        if (postProp != null && postProp.PropertyType == typeof(bool) && postProp.CanWrite)
        {
            bool old = true;
            steps.Add(new Step
            {
                name = "Sin post-procesado",
                apply = () => { old = (bool)postProp.GetValue(camData); postProp.SetValue(camData, false); },
                restore = () => { if (camData != null) postProp.SetValue(camData, old); },
            });
        }

        // Sombras del sol
        List<Light> suns = new List<Light>();
        List<LightShadows> sunShadows = new List<LightShadows>();
        steps.Add(new Step
        {
            name = "Sin sombras",
            apply = () =>
            {
                suns.Clear();
                sunShadows.Clear();
                foreach (Light l in Light.GetLights(LightType.Directional, 0))
                {
                    suns.Add(l);
                    sunShadows.Add(l.shadows);
                    l.shadows = LightShadows.None;
                }
            },
            restore = () => { for (int i = 0; i < suns.Count; i++) if (suns[i] != null) suns[i].shadows = sunShadows[i]; },
        });

        // Luces chicas (disparos, propulsor, pickups, peces defensores)
        List<Light> smalls = new List<Light>();
        steps.Add(new Step
        {
            name = "Sin luces de efectos",
            apply = () =>
            {
                smalls.Clear();
                foreach (Light l in Light.GetLights(LightType.Point, 0)) if (l.enabled) { smalls.Add(l); l.enabled = false; }
                foreach (Light l in Light.GetLights(LightType.Spot, 0)) if (l.enabled) { smalls.Add(l); l.enabled = false; }
            },
            restore = () => { foreach (Light l in smalls) if (l != null) l.enabled = true; },
        });

        // Cielo (el shader de nubes cubre media pantalla)
        if (cam != null)
        {
            CameraClearFlags oldFlags = cam.clearFlags;
            Color oldBg = cam.backgroundColor;
            steps.Add(new Step
            {
                name = "Sin cielo",
                apply = () => { oldFlags = cam.clearFlags; oldBg = cam.backgroundColor; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; },
                restore = () => { if (cam != null) { cam.clearFlags = oldFlags; cam.backgroundColor = oldBg; } },
            });
        }

        // Terreno
        List<Terrain> terrains = new List<Terrain>();
        List<bool> terrainDraw = new List<bool>(), terrainFoliage = new List<bool>();
        steps.Add(new Step
        {
            name = "Sin terreno",
            apply = () =>
            {
                terrains.Clear();
                terrainDraw.Clear();
                terrainFoliage.Clear();
                foreach (Terrain t in Terrain.activeTerrains)
                {
                    if (t == null) continue;
                    terrains.Add(t);
                    terrainDraw.Add(t.drawHeightmap);
                    terrainFoliage.Add(t.drawTreesAndFoliage);
                    t.drawHeightmap = false;
                    t.drawTreesAndFoliage = false;
                }
            },
            restore = () =>
            {
                for (int i = 0; i < terrains.Count; i++)
                {
                    if (terrains[i] == null) continue;
                    terrains[i].drawHeightmap = terrainDraw[i];
                    terrains[i].drawTreesAndFoliage = terrainFoliage[i];
                }
            },
        });

        // Decoración (árboles, plantas, rocas)
        List<GameObject> decoGroups = new List<GameObject>();
        steps.Add(new Step
        {
            name = "Sin decoración (árboles, plantas, rocas)",
            apply = () =>
            {
                decoGroups.Clear();
                foreach (LakeDecorator d in LakeDecorator.All)
                {
                    if (d == null) continue;
                    Transform tr = d.transform;
                    for (int i = 0; i < tr.childCount; i++)
                    {
                        GameObject g = tr.GetChild(i).gameObject;
                        if (!g.activeSelf) continue;
                        decoGroups.Add(g);
                        g.SetActive(false);
                    }
                }
            },
            restore = () => { foreach (GameObject g in decoGroups) if (g != null) g.SetActive(true); },
        });

        // Agua
        List<Renderer> water = new List<Renderer>();
        steps.Add(new Step
        {
            name = "Sin agua",
            apply = () =>
            {
                water.Clear();
                foreach (LakeWater w in LakeWater.All) if (w != null) Disable(w.GetComponentsInChildren<Renderer>(), water);
            },
            restore = () => Enable(water),
        });

        // Partículas (ambiente, niebla, hojas, efectos)
        List<Renderer> particles = new List<Renderer>();
        steps.Add(new Step
        {
            name = "Sin partículas (niebla, hojas, efectos)",
            apply = () =>
            {
                particles.Clear();
                foreach (GameObject root in Roots()) Disable(root.GetComponentsInChildren<ParticleSystemRenderer>(), particles);
            },
            restore = () => Enable(particles),
        });

        // Aves y peces (solo el dibujo: la IA sigue)
        List<Renderer> actors = new List<Renderer>();
        steps.Add(new Step
        {
            name = "Sin dibujar aves ni peces",
            apply = () =>
            {
                actors.Clear();
                foreach (BirdAI b in BirdAI.All) if (b != null) Disable(b.GetComponentsInChildren<Renderer>(), actors);
                foreach (FishAI f in FishAI.All) if (f != null) Disable(f.GetComponentsInChildren<Renderer>(), actors);
            },
            restore = () => Enable(actors),
        });

        // Interfaz: el casco, la munición, los botones táctiles (todo menos el medidor)
        List<Canvas> canvases = new List<Canvas>();
        steps.Add(new Step
        {
            name = "Sin interfaz (casco y botones)",
            apply = () =>
            {
                canvases.Clear();
                Canvas mine = PerfMonitor.Instance != null ? PerfMonitor.Instance.OwnCanvas : null;
                foreach (GameObject root in Roots())
                {
                    foreach (Canvas c in root.GetComponentsInChildren<Canvas>())
                    {
                        if (c == mine || !c.enabled || !c.isRootCanvas) continue;
                        canvases.Add(c);
                        c.enabled = false;
                    }
                }
            },
            restore = () => { foreach (Canvas c in canvases) if (c != null) c.enabled = true; },
        });

        // Juego quieto: sin IA, física ni animaciones (lo que cuesta el código del juego)
        float oldScale = 1f;
        steps.Add(new Step
        {
            name = "Juego quieto (sin IA, física ni animación)",
            apply = () => { oldScale = Time.timeScale; Time.timeScale = 0f; },
            restore = () => { if (Time.timeScale == 0f) Time.timeScale = oldScale; },
        });

        // Cámara corta: lo lejano (terreno, decoración)
        if (cam != null)
        {
            float oldFar = cam.farClipPlane;
            steps.Add(new Step
            {
                name = "Cámara corta (150 m)",
                apply = () => { oldFar = cam.farClipPlane; cam.farClipPlane = Mathf.Min(oldFar, 150f); },
                restore = () => { if (cam != null) cam.farClipPlane = oldFar; },
            });
        }

        steps.Add(new Step { name = "Normal otra vez" });
    }

    static void Disable(Renderer[] list, List<Renderer> store)
    {
        foreach (Renderer r in list)
        {
            if (r == null || !r.enabled) continue;
            store.Add(r);
            r.enabled = false;
        }
    }

    static void Enable(List<Renderer> store)
    {
        foreach (Renderer r in store) if (r != null) r.enabled = true;
    }

    // Raíces de las escenas cargadas y de lo que vive entre escenas (una sola vez por paso, a pedido)
    List<GameObject> Roots()
    {
        List<GameObject> roots = new List<GameObject>();
        List<GameObject> buf = new List<GameObject>();
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene sc = SceneManager.GetSceneAt(s);
            if (!sc.isLoaded) continue;
            sc.GetRootGameObjects(buf);
            roots.AddRange(buf);
        }
        Scene own = gameObject.scene;
        if (own.IsValid() && own.isLoaded)
        {
            own.GetRootGameObjects(buf);
            roots.AddRange(buf);
        }
        return roots;
    }
}
