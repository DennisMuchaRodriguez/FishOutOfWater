using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Ficha CONTROLES TÁCTILES (AJUSTES del menú principal y la pausa), con el estilo de la ficha de SONIDO:
//   ACTIVAR            AUTO / SÍ / NO   (AUTO = sí en celular y tableta, no en la PC)
//   ARRASTRAR EL DEDO  GIRA EL PEZ / MUEVE LA MIRA
//   MIRA SIGUE AL AVE  SÍ / NO          (con DISPARAR apretado, la mira sigue un poco al ave; nunca dispara sola)
//   TAMAÑO DE LOS BOTONES               75 % – 135 %
//   SENSIBILIDAD                        40 % – 200 % (cuánto gira el pez o se mueve la mira al arrastrar)
//   CALIDAD GRÁFICA    AUTO / BAJA / MEDIA / ALTA (solo en celular y tableta; la decoración cambia al cargar el nivel)
// Los cambios se aplican al momento y se guardan solos (MobileSupport, PlayerPrefs).
public static class TouchSettingsUI
{
    public class Panel
    {
        public RectTransform root;
        readonly List<System.Action> refresh = new List<System.Action>();
        public void Refresh() { foreach (System.Action a in refresh) a(); }
        public void Add(System.Action a) { refresh.Add(a); }
    }

    static readonly Color Tint = MenuUI.Green;

    // La ficha entera: cristal, ícono, título y las cuatro filas
    public static Panel BuildCard(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Panel p = new Panel();
        RectTransform card = MenuUI.HoloPanel("Tactil", parent, anchor, pos, size,
                                              MenuUI.WithAlpha(Color.Lerp(MenuUI.Ink, Tint, 0.1f), 0.9f), MenuUI.WithAlpha(Tint, 0.85f),
                                              MenuUI.WithAlpha(Tint, 0.16f), MenuUI.WithAlpha(Tint, 0.22f), 0.05f);
        p.root = card;
        Vector2 top = new Vector2(0.5f, 1f);
        float w = size.x;
        float left = -w * 0.5f + 34f;
        MenuUI.Img("HaloIcono", card, MenuUI.Glow, MenuUI.WithAlpha(Tint, 0.35f), top, new Vector2(left + 12f, -40f), new Vector2(46f, 46f));
        RectTransform irt = MenuUI.Rect("Icono", card, top, new Vector2(left + 12f, -40f), new Vector2(28f, 28f));
        RawImage icon = irt.gameObject.AddComponent<RawImage>();
        icon.texture = Resources.Load<Texture2D>("Tactil/Joystick");
        icon.color = MenuUI.Cream;
        icon.raycastTarget = false;
        TextMeshProUGUI title = MenuUI.Text("Titulo", card, "CONTROLES TÁCTILES", 24f, top, new Vector2(left + 36f + (w - 110f) * 0.5f, -40f),
                                            new Vector2(w - 110f, 32f), MenuUI.Cream, true);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.characterSpacing = 3f;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.enableAutoSizing = true;
        title.fontSizeMin = 16f;
        title.fontSizeMax = 24f;
        MenuUI.Img("Linea", card, MenuUI.Pixel, MenuUI.WithAlpha(Tint, 0.45f), top, new Vector2(0f, -66f), new Vector2(w - 60f, 1.5f));
        MenuUI.Img("Rombo", card, MenuUI.Diamond, Tint, top, new Vector2(left, -66f), new Vector2(8f, 8f));

        float rowW = w - 70f;
        float step = Mathf.Clamp((size.y - 96f) / 6f, 58f, 80f);
        float y = -86f - step * 0.5f;

        Choice(p, card, new Vector2(0f, y), rowW, "ACTIVAR", new[] { "AUTO", "SÍ", "NO" },
               () => MobileSupport.ModeSetting, v => MobileSupport.ModeSetting = v);
        y -= step;
        Choice(p, card, new Vector2(0f, y), rowW, "ARRASTRAR EL DEDO", new[] { "GIRA EL PEZ", "MUEVE LA MIRA" },
               () => MobileSupport.DragTurns ? 0 : 1, v => MobileSupport.DragTurns = v == 0);
        y -= step;
        Choice(p, card, new Vector2(0f, y), rowW, "MIRA SIGUE AL AVE", new[] { "SÍ", "NO" },
               () => MobileSupport.AimFollow ? 0 : 1, v => MobileSupport.AimFollow = v == 0);
        y -= step;
        Slide(p, card, new Vector2(0f, y), rowW, "TAMAÑO DE LOS BOTONES", MobileSupport.MinSize, MobileSupport.MaxSize,
              () => MobileSupport.ControlSize, v => MobileSupport.ControlSize = v);
        y -= step;
        Slide(p, card, new Vector2(0f, y), rowW, "SENSIBILIDAD", MobileSupport.MinSens, MobileSupport.MaxSens,
              () => MobileSupport.AimSensitivity, v => MobileSupport.AimSensitivity = v);
        y -= step;
        Choice(p, card, new Vector2(0f, y), rowW, "CALIDAD GRÁFICA", new[] { "AUTO", "BAJA", "MEDIA", "ALTA" },
               () => MobileSupport.QualitySetting, v => MobileSupport.QualitySetting = v);
        return p;
    }

    public static void ResetDefaults(Panel p)
    {
        MobileSupport.ResetTouchDefaults();
        if (p != null) p.Refresh();
    }

    static TextMeshProUGUI Label(RectTransform row, string text, float width)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        TextMeshProUGUI t = MenuUI.Text("Etiqueta", row, text, 16f, mid, new Vector2(-width * 0.5f + (width - 90f) * 0.5f, 14f),
                                        new Vector2(width - 90f, 24f), MenuUI.Cream, true);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.characterSpacing = 2f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMin = 11f;
        t.fontSizeMax = 16f;
        return t;
    }

    // Deslizador con su valor en % (100 % = normal)
    static void Slide(Panel p, RectTransform card, Vector2 pos, float width, string label, float min, float max,
                      System.Func<float> get, System.Action<float> set)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform row = MenuUI.Rect("Fila_" + label, card, new Vector2(0.5f, 1f), pos, new Vector2(width, 60f));
        Label(row, label, width);
        TextMeshProUGUI val = MenuUI.Text("Valor", row, "", 16f, mid, new Vector2(width * 0.5f - 42f, 14f), new Vector2(84f, 24f),
                                          Color.Lerp(Tint, Color.white, 0.25f), true);
        val.alignment = TextAlignmentOptions.MidlineRight;

        Slider s = AudioSettingsUI.MakeSlider(row, new Vector2(0f, -14f), width - 10f, Tint);
        s.minValue = min;
        s.maxValue = max;
        s.SetValueWithoutNotify(get());
        val.text = Percent(get());
        s.onValueChanged.AddListener(v =>
        {
            set(v);
            val.text = Percent(v);
        });
        p.Add(() =>
        {
            s.SetValueWithoutNotify(get());
            val.text = Percent(get());
        });
    }

    // Botones de opción (uno encendido)
    static void Choice(Panel p, RectTransform card, Vector2 pos, float width, string label, string[] options,
                       System.Func<int> get, System.Action<int> set)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform row = MenuUI.Rect("Fila_" + label, card, new Vector2(0.5f, 1f), pos, new Vector2(width, 60f));
        Label(row, label, width);

        int n = options.Length;
        const float gap = 8f;
        float bw = Mathf.Min(120f, (width - gap * (n - 1)) / n);
        float total = bw * n + gap * (n - 1);
        Image[] fills = new Image[n];
        TextMeshProUGUI[] texts = new TextMeshProUGUI[n];
        System.Action paint = () =>
        {
            int sel = get();
            for (int i = 0; i < n; i++)
            {
                bool on = i == sel;
                fills[i].color = on ? MenuUI.WithAlpha(Tint, 0.85f) : MenuUI.WithAlpha(MenuUI.Ink, 0.85f);
                texts[i].color = on ? MenuUI.Ink : MenuUI.WithAlpha(MenuUI.Cream, 0.85f);
            }
        };
        for (int i = 0; i < n; i++)
        {
            int idx = i;
            float x = -total * 0.5f + bw * 0.5f + i * (bw + gap);
            RectTransform b = MenuUI.Rect("Opcion_" + options[i], row, mid, new Vector2(x, -14f), new Vector2(bw, 30f));
            Image edge = MenuUI.Img("Borde", b, MenuUI.RoundedSmall, MenuUI.WithAlpha(Tint, 0.7f), mid, Vector2.zero, new Vector2(bw, 30f));
            edge.type = Image.Type.Sliced;
            fills[i] = MenuUI.Img("Relleno", b, MenuUI.RoundedSmall, MenuUI.Ink, mid, Vector2.zero, new Vector2(bw - 3f, 27f));
            fills[i].type = Image.Type.Sliced;
            fills[i].raycastTarget = true;
            texts[i] = MenuUI.Text("Texto", b, options[i], 15f, mid, Vector2.zero, new Vector2(bw - 8f, 26f), MenuUI.Cream, true);
            texts[i].characterSpacing = 2f;
            Button btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = fills[i];
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                set(idx);
                paint();
                Sfx.Play2D(Sonido.UIClick, 0.8f);
            });
        }
        paint();
        p.Add(paint);
    }

    static string Percent(float v)
    {
        return Mathf.RoundToInt(v * 100f) + " %";
    }
}
