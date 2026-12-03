using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Controles táctiles para celular y tableta (se ven solo mientras juegas; en los menús se toca la interfaz normal).
//
//  IZQUIERDA  · Joystick flotante: aparece donde apoyas el pulgar (en la mitad izquierda de la pantalla).
//               Arriba / abajo = avanzar / retroceder (W / S) y a los lados = girar (A / D).
//  DERECHA    · DISPARAR (el grande): tocar = un disparo, mantener = ráfaga. Mientras lo tienes apretado puedes
//               arrastrar el dedo para mover la mira.
//             · VOLAR (propulsor, ESPACIO): mantener para subir; varado en tierra, cada toque es un coletazo.
//             · TURBO (SHIFT): mantener = turbo; en el agua, un toque = impulso de nado.
//             · CARGA (clic derecho): mantener para cargar y soltar cuando se llene.
//             · ESQUIVAR (Q / E): hacia el lado al que empujas el joystick; sin empujar, desliza el dedo sobre el
//               botón hacia un lado (o suelta: a la derecha).
//             · BUCEAR (CTRL): solo aparece en el agua.
//             · MISIL: encima de ESQUIVAR, a la izquierda de la munición (solo con la mejora; dice cuántos quedan).
//  ARRIBA     · Pausa y cámara (izquierda, en la esquina del casco) y cambiar arma (derecha, con la metralleta).
//  (El arco de munición del casco sube un poco en modo táctil: VisorAmmoHUD.TouchYOff.)
//  MIRA       · Arrastra el dedo en cualquier lugar libre de la pantalla (o sobre DISPARAR / CARGA mientras los
//               aprietas). Con "ARRASTRAR: GIRA EL PEZ" (de fábrica, AJUSTES) es como un juego de disparos de celular:
//               a los lados gira el pez y arriba / abajo sube y baja la mira; la mira vuelve sola al centro de lado.
//               Con "MUEVE LA MIRA", el dedo mueve la mira libre (como el mouse).
//               Solo dispara mientras DISPARAR está apretado (nunca sola). Con el botón apretado y un ave cerca de la
//               mira, la mira la sigue un poco (MIRA SIGUE AL AVE en AJUSTES) y la bala va asistida hacia el ave
//               (PlayerShooting). Sin tocarla un rato, vuelve al centro.
//  VUELO      · Planeo asistido (PlayerController_Base): en el aire, al soltar VOLAR el traje baja planeando en vez de
//               caer, así no hace falta mantener VOLAR todo el tiempo.
//
// Los scripts del juego leen el estado estático (FireHeld, FlyDown, MoveX...) además de sus teclas de siempre: con
// los controles apagados todo vale 0 / false y el juego funciona igual que antes. En modo táctil el mouse no dispara
// (en la PC se prueba con el mouse como si fuera un dedo: AJUSTES > CONTROLES TÁCTILES > SÍ).
// Todo se dibuja en píxeles reales: el tamaño sale del alto de la pantalla (y del tamaño físico en las tabletas) y se
// respeta la zona segura (notch y esquinas redondeadas).
[DefaultExecutionOrder(-500)]
public class TouchControls : MonoBehaviour
{
    // ---- Estado que leen los demás scripts ----
    public static bool Mode { get { return MobileSupport.TouchMode; } }   // modo táctil (menús incluidos)
    public static bool Active { get; private set; }                       // se están mostrando los controles de juego
    public static float MoveX { get; private set; }
    public static float MoveY { get; private set; }
    public static bool FireHeld { get; private set; }
    public static bool FireDown { get; private set; }
    public static bool ChargeDown { get; private set; }
    public static bool ChargeUp { get; private set; }
    public static bool FlyHeld { get; private set; }
    public static bool FlyDown { get; private set; }
    public static bool TurboHeld { get; private set; }
    public static bool TurboDown { get; private set; }
    public static bool DiveHeld { get; private set; }
    public static int DodgeDown { get; private set; }     // -1 izquierda, 1 derecha
    public static bool WeaponDown { get; private set; }
    public static bool MissileDown { get; private set; }
    public static bool CameraDown { get; private set; }
    public static bool PauseDown { get; private set; }
    public static bool TapDown { get; private set; }      // cualquier toque nuevo (saltar cinemáticas, espectador)
    public static bool AnyHeld { get; private set; }      // algún dedo en la pantalla
    // DISPARAR apretado con un ave en la mira (la mira la va siguiendo; el botón brilla un poco más)
    public static bool AimLocked { get; private set; }

    // Dónde apunta el jugador (en píxeles): la mira táctil o el mouse
    public static Vector2 PointerPosition
    {
        get { return Mode && instance != null ? instance.aim : (Vector2)Input.mousePosition; }
    }

    static TouchControls instance;

    // Giro acumulado por el dedo (grados) que el pez todavía no aplicó (lo toma en su paso de física)
    static float yawAccum;
    public static float ConsumeYaw()
    {
        float y = yawAccum;
        yawAccum = 0f;
        return y;
    }

    // Grados que gira el pez por píxel arrastrado (300 unidades de 720 de alto = unos 60°)
    static float YawPerPixel { get { return 0.2f / Mathf.Max(0.1f, Screen.height / 720f) * MobileSupport.AimSensitivity; } }

    enum Ctl { None, Stick, Aim, Fire, Charge, Fly, Turbo, Dive, Dodge, Weapon, Missile, Camera, Pause }
    enum Corner { BottomRight, TopLeft, TopRight }

    class Btn
    {
        public Ctl ctl;
        public Corner corner;
        public Vector2 offset;   // desde la esquina, en unidades (720 = alto de la pantalla)
        public float size;       // radio en unidades
        public string label;
        public Color color;
        public RectTransform rt;
        public Image glow, bg, ring, gauge;
        public RawImage icon;
        public TextMeshProUGUI text, badge;
        public Vector2 center;   // píxeles
        public float radius;     // píxeles
        public bool shown, dim;
        public float fill = -1f; // anillo de carga (-1 = no se usa)
        public float press;
    }

    class Finger
    {
        public int id;
        public Ctl ctl;
        public Vector2 start, last;
        public float startTime;
        public bool dodgePending;
    }

    struct Pointer
    {
        public int id;
        public Vector2 pos;
        public TouchPhase phase;
    }

    const float RefHeight = 720f;
    const float StickRadius = 100f, KnobRadius = 44f;
    const float StickDeadZone = 0.12f;
    const float RecenterDelay = 2.2f;

    readonly List<Btn> buttons = new List<Btn>();
    readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
    readonly List<Pointer> pointers = new List<Pointer>();
    readonly List<int> ended = new List<int>();

    Canvas canvas;
    RectTransform root, stickRoot, stickKnob;
    CanvasGroup stickGroup, rootGroup;
    Image stickRing, knobGlow;
    TextMeshProUGUI hintStick, hintAim;
    float hintTimer;
    static bool hintsDoneThisSession;

    float unit = 1f;
    Rect safe;
    Vector2 screenSize;
    float builtScale = -1f;

    Vector2 aim;
    Vector2 stickCenter, stickIdle;
    bool stickActive;
    float lastAimTouch = -10f;
    float lastFinderTime = -10f;
    bool mouseDown;

    PlayerController_Base player;
    PlayerShooting shooting;

    static Texture2D LoadIcon(string name)
    {
        return Resources.Load<Texture2D>("Tactil/" + name);
    }

    void Awake()
    {
        instance = this;
        aim = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Build();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        hintsDoneThisSession = false;
        Active = false;
        instance = null;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        ClearState();
        Active = false;
    }

    // ======================= CONSTRUCCIÓN =======================

    void Build()
    {
        GameObject cgo = new GameObject("ControlesTactiles", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        CanvasScaler scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        root = (RectTransform)cgo.transform;
        rootGroup = cgo.AddComponent<CanvasGroup>();
        rootGroup.interactable = false;
        rootGroup.blocksRaycasts = false;

        // Joystick
        stickRoot = MenuUI.Rect("Joystick", root, Vector2.zero, Vector2.zero, Vector2.one * 200f);
        stickGroup = stickRoot.gameObject.AddComponent<CanvasGroup>();
        Img("Base", stickRoot, MenuUI.Circle, MenuUI.WithAlpha(MenuUI.Ink, 0.4f), 1f);
        stickRing = Img("Aro", stickRoot, MenuUI.Ring, MenuUI.WithAlpha(MenuUI.Accent, 0.75f), 1f);
        Img("Marcas", stickRoot, MenuUI.RingTicks, MenuUI.WithAlpha(MenuUI.Accent, 0.35f), 0.82f);
        stickKnob = MenuUI.Rect("Perilla", stickRoot, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 88f);
        knobGlow = Img("Brillo", stickKnob, MenuUI.Glow, MenuUI.WithAlpha(MenuUI.Accent, 0.45f), 1.8f);
        Img("Perilla", stickKnob, MenuUI.Circle, MenuUI.WithAlpha(MenuUI.Accent, 0.6f), 1f);
        Img("Centro", stickKnob, MenuUI.Circle, MenuUI.WithAlpha(MenuUI.Cream, 0.85f), 0.42f);

        // Botones (abajo a la derecha: alrededor de DISPARAR)
        Add(Ctl.Fire, Corner.BottomRight, new Vector2(-125f, 125f), 80f, "Fuego", "", MenuUI.Orange);
        Add(Ctl.Fly, Corner.BottomRight, new Vector2(-292f, 88f), 62f, "Volar", "VOLAR", MenuUI.Accent);
        Add(Ctl.Turbo, Corner.BottomRight, new Vector2(-283f, 228f), 46f, "Turbo", "TURBO", MenuUI.Yellow);
        Add(Ctl.Charge, Corner.BottomRight, new Vector2(-125f, 262f), 42f, "Carga", "CARGA", MenuUI.Purple);
        Add(Ctl.Dodge, Corner.BottomRight, new Vector2(-432f, 78f), 46f, "Esquivar", "ESQUIVAR", MenuUI.Green);
        Add(Ctl.Dive, Corner.BottomRight, new Vector2(-418f, 200f), 44f, "Bucear", "BUCEAR", MenuUI.AccentDeep);
        Add(Ctl.Missile, Corner.BottomRight, new Vector2(-440f, 325f), 40f, "Misil", "MISIL", MenuUI.Red);
        // Arriba
        Add(Ctl.Pause, Corner.TopLeft, new Vector2(52f, -52f), 32f, "Pausa", "", MenuUI.Cream);
        Add(Ctl.Camera, Corner.TopLeft, new Vector2(52f, -130f), 32f, "Camara", "", MenuUI.Cream);
        Add(Ctl.Weapon, Corner.TopRight, new Vector2(-52f, -52f), 34f, "Arma", "", MenuUI.Accent);

        // Ayuda de las primeras partidas
        hintStick = MenuUI.Text("AyudaJoystick", root, "MUÉVETE Y GIRA", 18f, Vector2.zero, Vector2.zero, new Vector2(320f, 30f), MenuUI.Cream, true);
        hintAim = MenuUI.Text("AyudaMira", root, "ARRASTRA AQUÍ PARA APUNTAR", 18f, Vector2.zero, Vector2.zero, new Vector2(460f, 30f), MenuUI.Cream, true);
        hintStick.characterSpacing = hintAim.characterSpacing = 3f;
        hintStick.gameObject.SetActive(false);
        hintAim.gameObject.SetActive(false);

        root.gameObject.SetActive(false);
    }

    Image Img(string name, RectTransform parent, Sprite sprite, Color color, float scale)
    {
        RectTransform rt = MenuUI.Stretch(name, parent);
        float grow = (scale - 1f) * 0.5f;
        rt.anchorMin = new Vector2(-grow, -grow);
        rt.anchorMax = new Vector2(1f + grow, 1f + grow);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.canvasRenderer.cullTransparentMesh = true;   // el brillo apagado (alfa 0) no se dibuja
        return img;
    }

    void Add(Ctl ctl, Corner corner, Vector2 offset, float size, string icon, string label, Color color)
    {
        Btn b = new Btn { ctl = ctl, corner = corner, offset = offset, size = size, label = label, color = color };
        b.rt = MenuUI.Rect("Boton_" + ctl, root, Vector2.zero, Vector2.zero, Vector2.one * 100f);
        b.glow = Img("Brillo", b.rt, MenuUI.Glow, MenuUI.WithAlpha(color, 0f), 1.9f);
        b.bg = Img("Fondo", b.rt, MenuUI.Circle, MenuUI.WithAlpha(MenuUI.Ink, 0.45f), 1f);
        b.ring = Img("Aro", b.rt, MenuUI.Ring, MenuUI.WithAlpha(color, 0.8f), 1f);
        b.gauge = Img("Carga", b.rt, MenuUI.Ring, MenuUI.WithAlpha(color, 0.95f), 0.86f);
        b.gauge.type = Image.Type.Filled;
        b.gauge.fillMethod = Image.FillMethod.Radial360;
        b.gauge.fillOrigin = (int)Image.Origin360.Top;
        b.gauge.fillClockwise = true;
        b.gauge.enabled = false;

        RectTransform irt = MenuUI.Stretch("Icono", b.rt);
        irt.anchorMin = new Vector2(0.22f, 0.22f);
        irt.anchorMax = new Vector2(0.78f, 0.78f);
        b.icon = irt.gameObject.AddComponent<RawImage>();
        b.icon.texture = LoadIcon(icon);
        b.icon.color = MenuUI.Cream;
        b.icon.raycastTarget = false;

        if (!string.IsNullOrEmpty(label))
        {
            b.text = MenuUI.Text("Nombre", b.rt, label, 12f, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(160f, 20f),
                                 MenuUI.WithAlpha(MenuUI.Cream, 0.8f), true);
            b.text.characterSpacing = 2f;
            b.text.textWrappingMode = TextWrappingModes.NoWrap;
        }
        if (ctl == Ctl.Missile)
        {
            b.badge = MenuUI.Text("Cuenta", b.rt, "", 16f, new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(40f, 24f), MenuUI.Cream, true);
        }
        buttons.Add(b);
    }

    // Tamaño y posición de todo, en píxeles (cuando cambia la pantalla, la zona segura o el ajuste de tamaño)
    void Layout()
    {
        float h = Mathf.Max(1f, Screen.height);
        unit = h / RefHeight;
        // Tableta: que los botones no queden enormes (como mucho ~ los de un celular de 8 cm de alto)
        if (Screen.dpi > 1f)
        {
            float heightIn = h / Screen.dpi;
            if (heightIn > 3.2f) unit *= Mathf.Clamp(3.2f / heightIn, 0.6f, 1f);
        }
        unit *= MobileSupport.ControlSize;
        builtScale = MobileSupport.ControlSize;
        screenSize = new Vector2(Screen.width, Screen.height);
        safe = Screen.safeArea;

        foreach (Btn b in buttons)
        {
            Vector2 origin;
            switch (b.corner)
            {
                case Corner.TopLeft: origin = new Vector2(safe.xMin, safe.yMax); break;
                case Corner.TopRight: origin = new Vector2(safe.xMax, safe.yMax); break;
                default: origin = new Vector2(safe.xMax, safe.yMin); break;
            }
            b.center = origin + b.offset * unit;
            b.radius = b.size * unit;
            b.rt.anchoredPosition = b.center;
            b.rt.sizeDelta = Vector2.one * b.radius * 2f;
            if (b.text != null)
            {
                b.text.fontSize = 12f * unit;
                b.text.rectTransform.sizeDelta = new Vector2(160f, 20f) * unit;
                b.text.rectTransform.anchoredPosition = new Vector2(0f, -9f * unit);
            }
            if (b.badge != null)
            {
                b.badge.fontSize = 16f * unit;
                b.badge.rectTransform.sizeDelta = new Vector2(40f, 24f) * unit;
            }
        }

        // En reposo, un poco a la derecha del arco de la misión (que va pegado al borde izquierdo en primera persona)
        stickIdle = new Vector2(safe.xMin, safe.yMin) + new Vector2(195f, 160f) * unit;
        stickRoot.sizeDelta = Vector2.one * StickRadius * 2f * unit;
        stickKnob.sizeDelta = Vector2.one * KnobRadius * 2f * unit;
        if (!stickActive) stickRoot.anchoredPosition = stickCenter = stickIdle;

        hintStick.fontSize = hintAim.fontSize = 17f * unit;
        hintStick.rectTransform.sizeDelta = new Vector2(320f, 30f) * unit;
        hintAim.rectTransform.sizeDelta = new Vector2(460f, 30f) * unit;
        hintStick.rectTransform.anchoredPosition = stickIdle + new Vector2(0f, 135f) * unit;
        hintAim.rectTransform.anchoredPosition = new Vector2(safe.center.x + safe.width * 0.12f, safe.center.y + 40f * unit);

        aim = ClampAim(aim);
    }

    // ======================= CADA CUADRO =======================

    void Update()
    {
        ResetEdges();
        bool mode = Mode;
        // En modo táctil los toques no hacen de clic del mouse (si no, tocar el joystick dispararía)
        Input.simulateMouseWithTouches = !mode;
        if (!mode)
        {
            AnyHeld = false;
            if (Active || root.gameObject.activeSelf) Hide();
            return;
        }

        ReadPointers();
        // Cualquier toque nuevo: saltar cinemáticas, cambiar de compañero al mirar...
        foreach (Pointer p in pointers) if (p.phase == TouchPhase.Began) TapDown = true;
        AnyHeld = pointers.Count > 0;

        FindPlayer();
        bool show = player != null && player.isActiveAndEnabled && !player.isDead && !player.InputLocked &&
                    !PauseMenu.IsPaused && !PauseMenu.GameEnded && !GameDirector.InCinematic && !ComicViewer.IsShowing;
        if (!show)
        {
            if (Active || root.gameObject.activeSelf) Hide();
            return;
        }

        if (!root.gameObject.activeSelf)
        {
            root.gameObject.SetActive(true);
            ShowHints();
        }
        Active = true;
        if (screenSize.x != Screen.width || screenSize.y != Screen.height || safe != Screen.safeArea ||
            !Mathf.Approximately(builtScale, MobileSupport.ControlSize))
            Layout();

        UpdateButtonsShown();
        ProcessPointers();
        UpdateAim(Time.unscaledDeltaTime);
        UpdateVisuals(Time.unscaledDeltaTime);
    }

    void ResetEdges()
    {
        FireDown = ChargeDown = ChargeUp = FlyDown = TurboDown = false;
        WeaponDown = MissileDown = CameraDown = PauseDown = TapDown = false;
        DodgeDown = 0;
        AimLocked = false;
    }

    void Hide()
    {
        // Si se estaba cargando el disparo, se suelta (si no, quedaría cargando para siempre)
        foreach (Finger f in fingers.Values) if (f.ctl == Ctl.Charge) ChargeUp = true;
        ClearState();
        Active = false;
        root.gameObject.SetActive(false);
    }

    void ClearState()
    {
        fingers.Clear();
        yawAccum = 0f;
        MoveX = MoveY = 0f;
        FireHeld = FlyHeld = TurboHeld = DiveHeld = false;
        stickActive = false;
        mouseDown = false;
        foreach (Btn b in buttons) b.press = 0f;
    }

    void FindPlayer()
    {
        PlayerController_Base local = PlayerController_Base.Local;
        if (local == null && Time.unscaledTime - lastFinderTime > 1f)
        {
            lastFinderTime = Time.unscaledTime;
            local = PlayerController_Base.FindLocal();
        }
        if (local != player)
        {
            player = local;
            shooting = player != null ? player.GetComponent<PlayerShooting>() : null;
        }
    }

    // Los dedos de este cuadro (sin pantalla táctil, el mouse hace de dedo para probar en la PC)
    void ReadPointers()
    {
        pointers.Clear();
        int n = Input.touchCount;
        for (int i = 0; i < n; i++)
        {
            Touch t = Input.GetTouch(i);
            pointers.Add(new Pointer { id = t.fingerId, pos = t.position, phase = t.phase });
        }
        if (n == 0 && Input.mousePresent)
        {
            Vector2 mp = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) { mouseDown = true; pointers.Add(new Pointer { id = 999, pos = mp, phase = TouchPhase.Began }); }
            else if (mouseDown && Input.GetMouseButton(0)) pointers.Add(new Pointer { id = 999, pos = mp, phase = TouchPhase.Moved });
            else if (mouseDown) { mouseDown = false; pointers.Add(new Pointer { id = 999, pos = mp, phase = TouchPhase.Ended }); }
        }
    }

    void UpdateButtonsShown()
    {
        bool water = player.isInWater;
        bool canShoot = shooting != null && shooting.enabled;
        MissileLauncher ml = MissileLauncher.Instance;
        foreach (Btn b in buttons)
        {
            bool shown = true;
            switch (b.ctl)
            {
                case Ctl.Fire: case Ctl.Charge: shown = canShoot; break;
                case Ctl.Dive: shown = water; break;
                case Ctl.Weapon: shown = canShoot && shooting.HasBubbleGun; break;
                case Ctl.Missile: shown = ml != null && ml.isActiveAndEnabled && ml.Capacity > 0; break;
            }
            if (b.shown != shown)
            {
                b.shown = shown;
                b.rt.gameObject.SetActive(shown);
            }
        }
    }

    Btn HitButton(Vector2 pos)
    {
        Btn best = null;
        float bestD = float.MaxValue;
        foreach (Btn b in buttons)
        {
            if (!b.shown) continue;
            float d = (pos - b.center).magnitude;
            // Un poco más grande que el dibujo: el dedo no es preciso
            if (d <= b.radius * 1.22f && d < bestD) { best = b; bestD = d; }
        }
        return best;
    }

    bool HasFinger(Ctl c)
    {
        foreach (Finger f in fingers.Values) if (f.ctl == c) return true;
        return false;
    }

    void ProcessPointers()
    {
        float sens = 1.25f * MobileSupport.AimSensitivity;
        ended.Clear();
        foreach (Pointer p in pointers)
        {
            Finger f;
            fingers.TryGetValue(p.id, out f);
            if (p.phase == TouchPhase.Began || f == null)
            {
                if (p.phase == TouchPhase.Ended || p.phase == TouchPhase.Canceled) continue;
                f = new Finger { id = p.id, start = p.pos, last = p.pos, startTime = Time.unscaledTime };
                f.ctl = Classify(p.pos);
                fingers[p.id] = f;
                Begin(f);
                continue;
            }

            Vector2 delta = p.pos - f.last;
            f.last = p.pos;
            switch (f.ctl)
            {
                case Ctl.Stick: MoveStick(p.pos); break;
                case Ctl.Aim:
                case Ctl.Fire:
                case Ctl.Charge:
                    // El panel de la mira, y DISPARAR / CARGA mientras los aprietas: arrastrar mueve la mira
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        if (MobileSupport.DragTurns)
                        {
                            // A los lados gira el pez; arriba / abajo sube y baja la mira
                            yawAccum += delta.x * YawPerPixel;
                            aim = ClampAim(new Vector2(aim.x, aim.y + delta.y * sens));
                        }
                        else aim = ClampAim(aim + delta * sens);
                        lastAimTouch = Time.unscaledTime;
                    }
                    break;
                case Ctl.Dodge:
                    if (f.dodgePending)
                    {
                        float dx = p.pos.x - f.start.x;
                        if (Mathf.Abs(dx) > 26f * unit)
                        {
                            DodgeDown = dx > 0f ? 1 : -1;
                            f.dodgePending = false;
                        }
                    }
                    break;
            }

            if (p.phase == TouchPhase.Ended || p.phase == TouchPhase.Canceled) ended.Add(p.id);
        }

        // Dedos que ya no están (terminaron o se perdieron)
        foreach (KeyValuePair<int, Finger> kv in fingers)
        {
            bool present = false;
            foreach (Pointer p in pointers) if (p.id == kv.Key) { present = true; break; }
            if (!present && !ended.Contains(kv.Key)) ended.Add(kv.Key);
        }
        foreach (int id in ended)
        {
            Finger f;
            if (!fingers.TryGetValue(id, out f)) continue;
            End(f);
            fingers.Remove(id);
        }

        // Lo que se mantiene apretado
        FireHeld = HasFinger(Ctl.Fire);
        FlyHeld = HasFinger(Ctl.Fly);
        TurboHeld = HasFinger(Ctl.Turbo);
        DiveHeld = HasFinger(Ctl.Dive);
        if (!stickActive)
        {
            MoveX = MoveY = 0f;
        }
        foreach (Btn b in buttons)
        {
            bool held = HasFinger(b.ctl);
            b.press = Mathf.MoveTowards(b.press, held ? 1f : 0f, Time.unscaledDeltaTime * 12f);
        }
    }

    Ctl Classify(Vector2 pos)
    {
        Btn b = HitButton(pos);
        if (b != null) return b.ctl;
        bool leftZone = pos.x < safe.xMin + safe.width * 0.45f && pos.y < safe.yMin + safe.height * 0.8f;
        if (leftZone && !HasFinger(Ctl.Stick)) return Ctl.Stick;
        if (!HasFinger(Ctl.Aim)) return Ctl.Aim;
        return Ctl.None;
    }

    void Begin(Finger f)
    {
        switch (f.ctl)
        {
            case Ctl.Stick:
                stickActive = true;
                // La base aparece donde apoyaste el pulgar (sin salirse de la pantalla)
                float r = StickRadius * unit;
                stickCenter = new Vector2(Mathf.Clamp(f.start.x, safe.xMin + r, safe.xMax - r),
                                          Mathf.Clamp(f.start.y, safe.yMin + r, safe.yMax - r));
                stickRoot.anchoredPosition = stickCenter;
                MoveStick(f.start);
                break;
            case Ctl.Aim: lastAimTouch = Time.unscaledTime; break;
            case Ctl.Fire: FireDown = true; lastAimTouch = Time.unscaledTime; break;
            case Ctl.Charge: ChargeDown = true; lastAimTouch = Time.unscaledTime; break;
            case Ctl.Fly: FlyDown = true; break;
            case Ctl.Turbo: TurboDown = true; break;
            case Ctl.Weapon: WeaponDown = true; break;
            case Ctl.Missile: MissileDown = true; break;
            case Ctl.Camera: CameraDown = true; break;
            case Ctl.Pause: PauseDown = true; break;
            case Ctl.Dodge:
                // Con el joystick hacia un lado, esquiva hacia ese lado; si no, espera a que deslices el dedo
                if (Mathf.Abs(MoveX) > 0.25f) DodgeDown = MoveX > 0f ? 1 : -1;
                else f.dodgePending = true;
                break;
        }
    }

    void End(Finger f)
    {
        switch (f.ctl)
        {
            case Ctl.Stick:
                stickActive = false;
                MoveX = MoveY = 0f;
                break;
            case Ctl.Charge: ChargeUp = true; break;
            case Ctl.Dodge:
                if (f.dodgePending) DodgeDown = 1;
                break;
        }
    }

    void MoveStick(Vector2 pos)
    {
        float r = StickRadius * unit;
        Vector2 d = pos - stickCenter;
        // Si el dedo se va muy lejos, la base lo sigue (no hay que volver a buscarla)
        if (d.magnitude > r * 1.6f)
        {
            stickCenter += d.normalized * (d.magnitude - r * 1.6f);
            stickRoot.anchoredPosition = stickCenter;
            d = pos - stickCenter;
        }
        Vector2 v = Vector2.ClampMagnitude(d / r, 1f);
        stickKnob.anchoredPosition = v * r;
        float m = v.magnitude;
        if (m < StickDeadZone)
        {
            MoveX = MoveY = 0f;
            return;
        }
        Vector2 dir = v / m;
        float k = (m - StickDeadZone) / (1f - StickDeadZone);
        // Giro más fino cerca del centro (curva), avance casi directo
        float x = dir.x * k;
        MoveX = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 1.4f);
        MoveY = Mathf.Clamp(dir.y * k * 1.15f, -1f, 1f);
    }

    Vector2 ClampAim(Vector2 a)
    {
        float m = 24f * unit;
        Rect s = Screen.safeArea;
        return new Vector2(Mathf.Clamp(a.x, s.xMin + m, s.xMax - m), Mathf.Clamp(a.y, s.yMin + m, s.yMax - m));
    }

    // Ayuda de puntería: solo con DISPARAR apretado, la mira sigue un poco al ave que tiene encima (suave, no se
    // pega de golpe); sin tocarla un rato vuelve al centro. Nunca dispara sola.
    void UpdateAim(float dt)
    {
        BirdAI target = shooting != null ? shooting.AimTarget : null;
        Camera cam = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
        bool dragging = Time.unscaledTime - lastAimTouch < 0.25f;
        AimLocked = target != null && FireHeld && shooting != null && !shooting.IsCharging;
        if (AimLocked && MobileSupport.AimFollow && cam != null && !dragging)
        {
            Vector3 sp = cam.WorldToScreenPoint(target.transform.position);
            if (sp.z > 0f)
            {
                Vector2 to = new Vector2(sp.x, sp.y);
                if ((to - aim).magnitude < Screen.height * 0.12f)
                    aim = ClampAim(Vector2.Lerp(aim, to, 1f - Mathf.Exp(-3.5f * dt)));
            }
        }
        else
        {
            // Girando con el dedo, la mira vuelve enseguida al centro de lado (el pez es el que apunta)
            if (MobileSupport.DragTurns)
                aim.x = Mathf.MoveTowards(aim.x, Screen.width * 0.5f, Screen.height * 1.2f * dt);
            if (target == null && Time.unscaledTime - lastAimTouch > RecenterDelay)
            {
                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                aim = Vector2.MoveTowards(aim, center, Screen.height * 0.35f * dt);
            }
        }
    }

    void UpdateVisuals(float dt)
    {
        // Joystick: más visible cuando lo usas; en reposo vuelve a su lugar
        stickGroup.alpha = Mathf.MoveTowards(stickGroup.alpha, stickActive ? 0.95f : 0.45f, dt * 6f);
        if (!stickActive)
        {
            stickCenter = Vector2.Lerp(stickCenter, stickIdle, 1f - Mathf.Exp(-10f * dt));
            stickRoot.anchoredPosition = stickCenter;
            stickKnob.anchoredPosition = Vector2.Lerp(stickKnob.anchoredPosition, Vector2.zero, 1f - Mathf.Exp(-14f * dt));
        }
        knobGlow.color = MenuUI.WithAlpha(MenuUI.Accent, stickActive ? 0.55f : 0.2f);
        stickRing.color = MenuUI.WithAlpha(MenuUI.Accent, stickActive ? 0.9f : 0.6f);

        MissileLauncher ml = MissileLauncher.Instance;
        foreach (Btn b in buttons)
        {
            if (!b.shown) continue;
            // Estado de cada botón: carga del anillo y si está disponible
            b.fill = -1f;
            b.dim = false;
            switch (b.ctl)
            {
                case Ctl.Fire:
                    if (shooting != null)
                    {
                        b.fill = Mathf.Clamp01(shooting.HudMaxAmmo > 0 ? (float)shooting.HudAmmo / shooting.HudMaxAmmo : 0f);
                        b.dim = !shooting.CanFireSelected;
                    }
                    break;
                case Ctl.Charge:
                    if (shooting != null)
                    {
                        b.fill = shooting.IsCharging ? shooting.ChargeProgress01 : -1f;
                        b.dim = shooting.currentAmmo < shooting.chargedAmmoCost;
                    }
                    break;
                case Ctl.Fly:
                case Ctl.Turbo:
                    b.fill = player.maxJetpackEnergy > 0f ? Mathf.Clamp01(player.currentJetpackEnergy / player.maxJetpackEnergy) : -1f;
                    break;
                case Ctl.Missile:
                    if (ml != null)
                    {
                        b.dim = ml.Loaded <= 0;
                        b.fill = ml.Loaded >= ml.Capacity ? -1f : ml.Reload01;
                        if (b.badge != null) b.badge.text = ml.Loaded.ToString();
                    }
                    break;
                case Ctl.Weapon:
                    if (shooting != null) b.icon.color = shooting.IsBubbleGun ? MenuUI.AccentGlow : MenuUI.Cream;
                    break;
            }

            float p = b.press;
            b.rt.localScale = Vector3.one * (1f - 0.08f * p);
            float ringA = b.dim ? 0.3f : 0.8f;
            b.ring.color = MenuUI.WithAlpha(b.color, ringA + 0.2f * p);
            b.bg.color = MenuUI.WithAlpha(Color.Lerp(MenuUI.Ink, b.color, 0.35f * p), 0.42f + 0.2f * p);
            b.glow.color = MenuUI.WithAlpha(b.color, 0.55f * p + (b.ctl == Ctl.Fire && AimLocked ? 0.25f : 0f));
            if (b.ctl != Ctl.Weapon) b.icon.color = MenuUI.WithAlpha(MenuUI.Cream, b.dim ? 0.4f : 0.95f);
            bool gauge = b.fill >= 0f;
            if (b.gauge.enabled != gauge) b.gauge.enabled = gauge;
            if (gauge) b.gauge.fillAmount = b.fill;
        }

        // Ayuda: se desvanece sola
        if (hintTimer > 0f)
        {
            hintTimer -= dt;
            float a = Mathf.Clamp01(hintTimer / 1.2f) * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f));
            hintStick.alpha = hintAim.alpha = a;
            if (hintTimer <= 0f)
            {
                hintStick.gameObject.SetActive(false);
                hintAim.gameObject.SetActive(false);
            }
        }
    }

    // Las primeras 3 veces que se abre el juego: dónde va cada dedo (una vez por sesión, no después de cada pausa)
    void ShowHints()
    {
        if (hintsDoneThisSession || MobileSupport.HintsShown >= 3) return;
        hintsDoneThisSession = true;
        MobileSupport.HintsShown = MobileSupport.HintsShown + 1;
        PlayerPrefs.Save();
        hintTimer = 8f;
        hintStick.gameObject.SetActive(true);
        hintAim.text = MobileSupport.DragTurns ? "ARRASTRA PARA GIRAR Y APUNTAR" : "ARRASTRA AQUÍ PARA APUNTAR";
        hintAim.gameObject.SetActive(true);
    }
}
