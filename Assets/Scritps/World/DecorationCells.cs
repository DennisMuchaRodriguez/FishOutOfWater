using System.Collections.Generic;
using UnityEngine;

// Celdas de la decoración del lago (solo en el celular, calidad MEDIA o BAJA: MobileSupport.DecorCellRadius).
// LakeDecorator reparte cada árbol, planta y roca en una celda de 40 x 40 m; aquí, cada 0,25 s, se prenden las celdas
// cerca de la cámara y se apagan las lejanas. Una celda apagada no cuesta nada: ni recorte, ni LOD, ni colisiones, ni
// dibujo. Lo lejano igual queda tapado por la niebla y por el límite de la cámara (MobileSupport.FarClip).
public class DecorationCells : MonoBehaviour
{
    struct CellInfo
    {
        public GameObject go;
        public Vector2 center;
        public bool on;
    }

    readonly List<CellInfo> cells = new List<CellInfo>();
    float radius, halfDiagonal, timer, camTimer;
    Camera cam;

    public int Count { get { return cells.Count; } }

    // Para el medidor (PerfMonitor): cuántas celdas hay y cuántas están prendidas, sumando todas las decoraciones
    static readonly List<DecorationCells> all = new List<DecorationCells>();
    int activeCount;

    public static void CountAll(out int active, out int total)
    {
        active = 0;
        total = 0;
        for (int i = 0; i < all.Count; i++)
        {
            active += all[i].activeCount;
            total += all[i].cells.Count;
        }
    }

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    public void Init(IEnumerable<Transform> roots, float cellSize, float visibleRadius)
    {
        cells.Clear();
        radius = visibleRadius;
        halfDiagonal = cellSize * 0.7072f;
        foreach (Transform t in roots)
        {
            if (t == null) continue;
            // Centro de la celda: el promedio de lo que tiene (las celdas están en el origen)
            Vector3 sum = Vector3.zero;
            int n = t.childCount;
            for (int i = 0; i < n; i++) sum += t.GetChild(i).position;
            Vector2 center = n > 0 ? new Vector2(sum.x / n, sum.z / n) : Vector2.zero;
            cells.Add(new CellInfo { go = t.gameObject, center = center, on = true });
        }
        activeCount = cells.Count;
        timer = 0f;
        Refresh();
    }

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.25f;
        Refresh();
    }

    void Refresh()
    {
        camTimer -= 0.25f;
        if (cam == null || camTimer <= 0f)
        {
            cam = Camera.main;
            if (cam == null && PlayerController_Base.Local != null) cam = PlayerController_Base.Local.PlayerCamera;
            camTimer = 1f;
        }
        if (cam == null || radius <= 0f) return;
        Vector3 p = cam.transform.position;
        float r = radius + halfDiagonal;
        float r2 = r * r;
        for (int i = 0; i < cells.Count; i++)
        {
            CellInfo ci = cells[i];
            if (ci.go == null) continue;
            float dx = ci.center.x - p.x, dz = ci.center.y - p.z;
            bool want = dx * dx + dz * dz < r2;
            if (want == ci.on) continue;
            ci.go.SetActive(want);
            ci.on = want;
            activeCount += want ? 1 : -1;
            cells[i] = ci;
        }
    }
}
