using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Pantalla de carga entre escenas (jugar un nivel, repetir, el siguiente nivel, volver al mapa o al menú, ir al
// Taller). Así nunca se ve la escena "a medio armar" ni el tirón de los primeros cuadros:
//  1. Un fundido tapa la pantalla.
//  2. La escena nueva se carga en segundo plano (la barra avanza).
//  3. Al entrar, se queda tapada hasta que la escena terminó de armarse (vegetación del lago, peces, aves, casco...):
//     espera a que los cuadros vuelvan a ser rápidos. Mientras tanto el juego está en pausa (no corre la cuenta atrás).
//  4. Se destapa con un fundido.
// La crea sola GameSession / WorkshopFlow; no hace falta ponerla en ninguna escena.
public class LoadingScreen : MonoBehaviour
{
    static LoadingScreen instance;

    // True mientras la pantalla de carga tapa el juego
    public static bool IsLoading { get { return instance != null && instance.busy; } }

    [Tooltip("Segundos mínimos que se ve la pantalla (para que no parpadee)")]
    public float minimumTime = 0.8f;
    [Tooltip("Tiempo máximo esperando a que la escena se estabilice")]
    public float maxSettleTime = 8f;

    static readonly string[] Tips =
    {
        "El agua recarga el propulsor del traje. Sin agua, arrástrate con ESPACIO.",
        "Esquiva con Q (izquierda) y E (derecha): el pez sale disparado de lado dando una vuelta.",
        "La metralleta de burbujas se recarga sola dentro del agua.",
        "Si un ave atrapa un pez, dispárale: lo soltará.",
        "Los peces defensores disparan a las aves, pero su traje no aguanta para siempre.",
        "La R cambia de cámara: primera persona, tercera y mirando hacia atrás (para dispararle a quien te persigue).",
        "Con la F lanzas los misiles teledirigidos.",
        "Las cápsulas de munición flotan en el lago (y algunas están bajo el agua).",
        "Cuidado con los choques a toda velocidad: el traje pierde armadura.",
        "Supervivencia: cada 5 oleadas, el Taller: una mejora, el traje reparado y un pez defensor más.",
        "Supervivencia: el traje solo se repara en el Taller. Cuida la armadura hasta entonces.",
        "Supervivencia: cada 5 oleadas llega un jefe, y más adelante llegan dos o tres a la vez.",
        "Supervivencia: a veces las aves llegan en grupos por distintos lados. Escucha el aviso del casco.",
        "Cooperativo: si tu traje se destruye, miras a tus compañeros y vuelves reparado en el próximo Taller.",
        "Cooperativo: crea la sala y pásale el código a tus amigos (hasta 4 peces)."
    };

    // Los mismos consejos para el celular (botones en vez de teclas)
    static readonly string[] TouchTips =
    {
        "El agua recarga el propulsor del traje. Sin agua, arrástrate tocando VOLAR.",
        "ESQUIVAR: empuja el joystick hacia un lado y toca el botón (o desliza el dedo sobre él hacia un lado).",
        "Arrastra el dedo por la pantalla: a los lados gira el pez y arriba o abajo sube y baja la mira. Si un ave queda cerca, la mira se le pega.",
        "En el aire, al soltar VOLAR el traje planea despacio: no hace falta mantenerlo apretado todo el tiempo.",
        "¿Va lento? En AJUSTES > CONTROLES TÁCTILES baja la CALIDAD GRÁFICA (se nota al cargar el nivel).",
        "Con DISPARO AUTOMÁTICO (en AJUSTES) el traje dispara solo cuando hay un ave en la mira.",
        "Mientras aprietas DISPARAR también puedes arrastrar el dedo para apuntar.",
        "La metralleta de burbujas se recarga sola dentro del agua. Cámbiala con el botón de arriba a la derecha.",
        "Si un ave atrapa un pez, dispárale: lo soltará.",
        "El botón de la cámara (arriba a la izquierda) cambia a primera persona, tercera y mirando hacia atrás.",
        "TURBO: mantenlo para ir más rápido; en el agua, un toque es un impulso de nado.",
        "El tamaño de los botones y la sensibilidad de la mira se cambian en AJUSTES.",
        "Las cápsulas de munición flotan en el lago (y algunas están bajo el agua).",
        "Supervivencia: cada 5 oleadas, el Taller: una mejora, el traje reparado y un pez defensor más.",
        "Cooperativo: crea la sala y pásale el código a tus amigos (hasta 4 peces)."
    };

    bool busy;
    Canvas canvas;
    CanvasGroup group;
    RectTransform barFill;
    RawImage ring;
    TextMeshProUGUI percent, tip;
    float progress, shown;

    public static void Load(string sceneName)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("PantallaDeCarga");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.Build();
        }
        if (instance.busy) return;
        instance.StartCoroutine(instance.Run(sceneName));
    }

    // Por si el proyecto entra a Play sin recargar el dominio
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    void Build()
    {
        canvas = MenuUI.CreateCanvas("CanvasCarga", 5000);
        canvas.transform.SetParent(transform, false);
        RectTransform root = (RectTransform)canvas.transform;
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        MenuUI.Panel("Fondo", root, MenuUI.Ink);

        MenuUI.Title("Titulo", root, "CARGANDO", 54f, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(700f, 70f), MenuUI.Cream);

        // Aro que gira (como el del casco)
        RectTransform ringRt = MenuUI.Rect("Aro", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(64f, 64f));
        ring = ringRt.gameObject.AddComponent<RawImage>();
        ring.texture = FXFactory.Ring;
        ring.color = MenuUI.Accent;
        ring.raycastTarget = false;

        // Barra de progreso
        RectTransform bar = MenuUI.Rect("Barra", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(460f, 8f));
        RawImage bg = bar.gameObject.AddComponent<RawImage>();
        bg.texture = FXFactory.White;
        bg.color = new Color(MenuUI.Accent.r, MenuUI.Accent.g, MenuUI.Accent.b, 0.18f);
        bg.raycastTarget = false;
        barFill = MenuUI.Rect("Relleno", bar, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
        barFill.pivot = new Vector2(0f, 0.5f);
        RawImage fill = barFill.gameObject.AddComponent<RawImage>();
        fill.texture = FXFactory.White;
        fill.color = MenuUI.Accent;
        fill.raycastTarget = false;

        percent = MenuUI.Text("Porcentaje", root, "0%", 16f, new Vector2(0.5f, 0.5f), new Vector2(0f, -94f), new Vector2(200f, 24f), MenuUI.TextDim);
        tip = MenuUI.Text("Consejo", root, "", 18f, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1000f, 60f), MenuUI.Cream);
        canvas.enabled = false;
    }

    IEnumerator Run(string sceneName)
    {
        busy = true;
        canvas.enabled = true;
        group.blocksRaycasts = true;
        string[] tips = TouchControls.Mode ? TouchTips : Tips;
        tip.text = tips[Random.Range(0, tips.Length)];
        progress = 0f;
        shown = 0f;
        float start = Time.unscaledTime;

        // Música de carga (si la escena que viene usa la misma pista que suena, sigue sin cortarse)
        Music.OnLoading(sceneName);
        yield return Fade(1f, 0.25f);

        // Carga en segundo plano (hasta el 70% de la barra)
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Debug.LogError("Pantalla de carga: no se encontró la escena " + sceneName);
            yield return Fade(0f, 0.25f);
            Finish();
            yield break;
        }
        op.allowSceneActivation = false;
        while (op.progress < 0.9f)
        {
            progress = op.progress / 0.9f * 0.7f;
            yield return null;
        }
        progress = 0.7f;
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // La escena ya está: el juego en pausa mientras se arma (los primeros cuadros son lentos)
        Time.timeScale = 0f;
        float settleStart = Time.unscaledTime;
        int fastFrames = 0;
        int frames = 0;
        while (Time.unscaledTime - settleStart < maxSettleTime)
        {
            yield return null;
            frames++;
            // Algunas escenas vuelven a poner la escala de tiempo al empezar: se mantiene en pausa hasta el final
            Time.timeScale = 0f;
            fastFrames = Time.unscaledDeltaTime < 1f / 25f ? fastFrames + 1 : 0;
            progress = Mathf.Max(progress, 0.7f + 0.3f * Mathf.Clamp01(fastFrames / 8f));
            if (frames >= 3 && fastFrames >= 8 && Time.unscaledTime - start >= minimumTime) break;
        }
        progress = 1f;
        yield return new WaitForSecondsRealtime(0.15f);

        if (!PauseMenu.IsPaused) Time.timeScale = 1f;
        yield return Fade(0f, 0.4f);
        Finish();
    }

    void Finish()
    {
        busy = false;
        group.blocksRaycasts = false;
        canvas.enabled = false;
        if (!PauseMenu.IsPaused) Time.timeScale = 1f;
    }

    IEnumerator Fade(float target, float duration)
    {
        float from = group.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, target, t / duration);
            yield return null;
        }
        group.alpha = target;
    }

    void Update()
    {
        if (!busy) return;
        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, progress, dt * 1.5f);
        if (barFill != null) barFill.sizeDelta = new Vector2(460f * shown, 8f);
        if (percent != null) percent.text = Mathf.RoundToInt(shown * 100f) + "%";
        if (ring != null)
        {
            ring.rectTransform.localEulerAngles = new Vector3(0f, 0f, -Time.unscaledTime * 220f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            ring.color = new Color(MenuUI.Accent.r, MenuUI.Accent.g, MenuUI.Accent.b, pulse);
        }
    }
}
