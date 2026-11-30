using System.Collections.Generic;
using UnityEngine;

// Disparo del jugador (pistola de agua, cargado, burbuja) y de los peces defensores.
// OBJECT POOLING: PlayerShooting los reutiliza (un pool por tipo: normal, cargado y burbuja; las copias del
// cooperativo usan los mismos). Al chocar o al terminar su tiempo, Release() lo apaga y lo devuelve; el próximo disparo
// lo vuelve a usar con ResetForReuse() + Setup() + Launch(). Lo que se arma una sola vez (la estela, el aspecto de
// burbuja) se queda; el estado de cada disparo se reinicia. Los de los peces defensores no tienen pool: se destruyen.
public class Projectile : MonoBehaviour
{
    public int damage = 10;
    public float lifeTime = 3f;
    [Tooltip("Aves que atraviesa antes de destruirse (mejora Disparo perforante)")]
    public int pierceCount = 0;

    [Header("Efectos - NUEVO")]
    public GameObject impactEffectPrefab;
    [Tooltip("Al entrar al agua el proyectil se frena a este factor")]
    public float waterSlowdown = 0.55f;
    [Tooltip("Largo de la estela en metros (se ajusta a la velocidad de la bala)")]
    public float trailLength = 14f;

    private PlayerShooting owner;
    // Si lo disparó un pez defensor: el ave herida puede ir por él (BirdAI.ShotByDefender)
    [System.NonSerialized] public DefenderFish defenderOwner;
    // Cooperativo: copia de un disparo de otro jugador. Se ve igual, pero no hace daño (el daño lo avisa quien disparó)
    [System.NonSerialized] public bool IsReplica;
    public bool IsCharged { get { return isCharged; } }
    public bool IsBubble { get { return isBubble; } }
    public Color ShotColor { get { return color; } }
    private bool isCharged;
    private bool isBubble;
    private bool hasHit;
    private bool inWater;
    private Color color = new Color(0.35f, 0.9f, 1f, 1f);
    private Rigidbody rb;
    private Collider ownCollider;
    private Vector3 baseScale;
    private Vector3 lastVelocity;
    private ParticleSystem bubbleTrail;
    private float bubbleEmit;
    private Transform energyGlow;
    private float glowPhase;

    // ---- Pool ----
    [System.NonSerialized] public PlayerShooting pool;   // null = sin pool (se destruye)
    [System.NonSerialized] public int poolKind;
    private bool launched;
    private float age;
    private bool bubbleBuilt;
    private int baseDamage, basePierce;
    private GameObject baseImpact;
    private TrailRenderer trail;
    private WaterInteractor water;
    // Aves que atravesó (disparo perforante): al reutilizarlo vuelven a chocar con él
    private readonly List<Collider> ignored = new List<Collider>();

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        ownCollider = GetComponent<Collider>();
        trail = GetComponent<TrailRenderer>();
        baseDamage = damage;
        basePierce = pierceCount;
        baseImpact = impactEffectPrefab;
        if (rb != null)
        {
            // Desde el primer paso de física: barrido continuo (no atraviesa aves a alta velocidad) y movimiento
            // interpolado (se ve fluido entre pasos de física en vez de avanzar a saltos)
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    // Antes de reutilizarlo (lo llama el pool): todo como recién creado
    public void ResetForReuse()
    {
        owner = null;
        defenderOwner = null;
        IsReplica = false;
        isCharged = false;
        hasHit = false;
        inWater = false;
        launched = false;
        age = 0f;
        bubbleEmit = 0f;
        pierceCount = basePierce;
        damage = baseDamage;
        impactEffectPrefab = baseImpact;
        ignored.Clear();
    }

    // Las aves que atravesó vuelven a chocar con él (se hace con todo prendido: Unity no lo permite con un collider apagado)
    void RestoreCollisions()
    {
        if (ownCollider != null && ownCollider.enabled)
            foreach (Collider c in ignored)
                if (c != null && c.enabled && c.gameObject.activeInHierarchy) Physics.IgnoreCollision(ownCollider, c, false);
        ignored.Clear();
    }

    // Lo llama PlayerShooting justo después de instanciar (o de sacarlo del pool)
    public void Setup(PlayerShooting shooter, int dmg, GameObject impactPrefab,
                      Color shotColor, Material trailMaterial, bool charged)
    {
        owner = shooter;
        damage = dmg;
        if (impactPrefab != null) impactEffectPrefab = impactPrefab;
        color = shotColor;
        isCharged = charged;

        if (trailMaterial != null && trail == null)
        {
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
        }
        if (trail != null && trailMaterial != null)
        {
            // (cada vez: el color cambia según quién disparó)
            trail.Clear();
            trail.time = charged ? 0.35f : 0.18f;
            trail.minVertexDistance = 0.1f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            float w = (charged ? 0.45f : 0.18f);
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, w), new Keyframe(1f, 0f));
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(shotColor, 0.3f), new GradientColorKey(shotColor, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
        }
    }

    // Metralleta de burbujas: la bala se vuelve una burbuja chica y rápida que deja burbujitas.
    // Lo llama PlayerShooting después de Setup.
    public void MakeBubble(Material bubbleMaterial, ParticleSystem trailBubbles, Material glowMaterial = null)
    {
        isBubble = true;
        bubbleTrail = trailBubbles;
        glowPhase = Random.Range(0f, 6f);
        // El aspecto se arma una sola vez (un disparo de burbuja reutilizado ya lo tiene)
        if (bubbleBuilt)
        {
            ConfigureBubbleTrail();
            return;
        }
        bubbleBuilt = true;

        // Sin la bola de agua, la luz ni el chapoteo del prefab (salen diez por segundo)
        foreach (MeshRenderer r in GetComponents<MeshRenderer>()) r.enabled = false;
        for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(false);

        ConfigureBubbleTrail();

        // Burbuja cargada de energía: halo cian que late y un núcleo blanco dentro de la burbuja
        if (glowMaterial != null)
        {
            energyGlow = FXBillboard.Create("Energia", transform, glowMaterial, 2.8f, 0f).transform;
            FXBillboard.Create("Nucleo", transform, glowMaterial, 0.9f, 0f);
        }
        if (bubbleMaterial != null) FXBillboard.Create("Burbuja", transform, bubbleMaterial, 1.3f, 0.12f);
    }

    // Estela de energía: blanca al frente y cian atrás, más brillante que la de la pistola
    void ConfigureBubbleTrail()
    {
        if (trail != null)
        {
            trail.time = 0.09f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(1f, 0f));
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.45f, 0.95f, 1f), 0.35f), new GradientColorKey(new Color(0.2f, 0.6f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
        }
    }

    // Sin pool (peces defensores): arranca solo, como siempre
    void Start()
    {
        if (!launched) Launch();
    }

    // Arranca el disparo (ya con su velocidad). La llama el pool en cada disparo; sin pool, Start
    public void Launch()
    {
        launched = true;
        age = 0f;
        baseScale = transform.localScale;
        if (rb != null) lastVelocity = rb.linearVelocity;

        // La estela mide siempre lo mismo en metros, vaya la bala lenta o rápida
        if (trail != null) trail.Clear();
        float speed = lastVelocity.magnitude;
        if (trail != null && speed > 1f)
        {
            float length = trailLength * (isCharged ? 1.7f : (isBubble ? 0.4f : 1f));
            trail.time = Mathf.Clamp(length / speed, 0.03f, 0.4f);
        }

        // Salpica y hace anillos al cruzar la superficie (se agrega una sola vez; al reutilizarlo se reinicia solo)
        if (water == null) water = gameObject.AddComponent<WaterInteractor>();
        water.size = isCharged ? 0.7f : (isBubble ? 0.2f : 0.35f);
        water.minSpeed = 1f;
        water.wake = false;

        // Si se dispara bajo el agua no cuenta como "entrar"
        inWater = LakeWater.IsUnderwater(transform.position);

        // Cooperativo: los demás ven este disparo
        if (!IsReplica) CoopGame.NotifyProjectile(this, lastVelocity);
    }

    // Termina: vuelve a su pool (sin pool, se destruye)
    void Release()
    {
        if (pool == null)
        {
            Destroy(gameObject);
            return;
        }
        RestoreCollisions();
        pool.ReturnProjectile(this);
    }

    void Update()
    {
        // Su tiempo de vida (antes Destroy(gameObject, lifeTime))
        age += Time.deltaTime;
        if (age >= lifeTime)
        {
            Release();
            return;
        }

        // Pequeño pulso de tamaño para que el disparo cargado se vea vivo
        if (isCharged)
        {
            float s = 1f + Mathf.Sin(Time.time * 30f) * 0.08f;
            transform.localScale = baseScale * s;
        }

        // El halo de energía late rápido
        if (energyGlow != null)
        {
            glowPhase += Time.deltaTime * 38f;
            energyGlow.localScale = Vector3.one * 2.8f * (0.82f + 0.18f * Mathf.Sin(glowPhase));
        }

        // Estela de burbujitas (un solo sistema de partículas compartido por todas las balas)
        if (isBubble && bubbleTrail != null)
        {
            bubbleEmit += Time.deltaTime * 24f;
            while (bubbleEmit >= 1f)
            {
                bubbleEmit -= 1f;
                EmitBubble(transform.position + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 0.5f);
            }
        }
    }

    void EmitBubble(Vector3 position, Vector3 velocity)
    {
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        ep.position = position;
        ep.velocity = velocity;
        bubbleTrail.Emit(ep, 1);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (hasHit) return;

        ContactPoint contact = collision.GetContact(0);

        // Copia de otro jugador: solo el efecto
        if (IsReplica)
        {
            hasHit = true;
            FXFactory.SpawnOneShot(impactEffectPrefab, contact.point + contact.normal * 0.05f,
                                   Quaternion.LookRotation(contact.normal), isCharged ? 1.2f : (isBubble ? 0.3f : 0.6f), 3f);
            Release();
            return;
        }

        Damageable damageable = collision.collider.GetComponentInParent<Damageable>();

        // Disparo perforante: atraviesa el ave, sigue con su velocidad y ya no choca con ella
        if (damageable != null && pierceCount > 0)
        {
            if (!damageable.IsDead)
            {
                Damageable.PendingPush = lastVelocity.normalized * 2.5f;
                bool hitKilled = damageable.TakeDamage(damage, contact.point);
                if (owner != null) owner.NotifyHit(hitKilled);
                if (!hitKilled) NotifyDefenderHit(damageable);
                pierceCount--;
                if (collision.rigidbody != null)
                {
                    float push = 2.5f * PushScale(collision.rigidbody);
                    if (push > 0f) collision.rigidbody.AddForceAtPosition(lastVelocity.normalized * push, contact.point, ForceMode.Impulse);
                }
                FXFactory.SpawnOneShot(impactEffectPrefab, contact.point + contact.normal * 0.05f,
                                       Quaternion.LookRotation(contact.normal), 0.9f, 3f);
            }
            if (ownCollider != null)
            {
                foreach (Collider c in damageable.GetComponentsInChildren<Collider>())
                {
                    Physics.IgnoreCollision(ownCollider, c);
                    ignored.Add(c);
                }
            }
            if (rb != null && lastVelocity.sqrMagnitude > 0.01f) rb.linearVelocity = lastVelocity;
            return;
        }

        hasHit = true;

        if (damageable != null)
        {
            Vector3 travel = rb != null && rb.linearVelocity.sqrMagnitude > 0.01f ? rb.linearVelocity : lastVelocity;
            Damageable.PendingPush = travel.normalized * (isCharged ? 5f : (isBubble ? 0.3f : 1.2f));
            bool killed = damageable.TakeDamage(damage, contact.point);
            if (owner != null) owner.NotifyHit(killed);
            if (!killed) NotifyDefenderHit(damageable);
        }

        // Empuje físico al objetivo
        Rigidbody other = collision.rigidbody;
        if (other != null && rb != null)
        {
            // Empuje suave: se nota el golpe pero no los saca del lago
            float push = (isCharged ? 5f : (isBubble ? 0.3f : 1.2f)) * PushScale(other);
            if (push > 0f) other.AddForceAtPosition(rb.linearVelocity.normalized * push, contact.point, ForceMode.Impulse);
        }

        FXFactory.SpawnOneShot(impactEffectPrefab, contact.point + contact.normal * 0.05f,
                               Quaternion.LookRotation(contact.normal), isCharged ? 1.2f : (isBubble ? 0.3f : 0.6f), 3f);

        // La burbuja revienta en burbujitas
        if (isBubble && bubbleTrail != null)
        {
            for (int i = 0; i < 8; i++)
            {
                EmitBubble(contact.point + contact.normal * 0.1f, (contact.normal + Random.insideUnitSphere) * 2.5f);
            }
        }

        Release();
    }

    void NotifyDefenderHit(Damageable target)
    {
        if (defenderOwner == null || target == null) return;
        BirdAI bird = target.GetComponentInParent<BirdAI>();
        if (bird != null) bird.ShotByDefender(defenderOwner, isBubble ? 0.35f : 1f);
    }

    // Las aves livianas salen volando con el impacto; las blindadas (garza, pelícano, jefes) ni se mueven
    static float PushScale(Rigidbody target)
    {
        BirdAI bird = target.GetComponent<BirdAI>();
        return bird != null ? bird.ProjectilePushScale : 1f;
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        // Al entrar al agua desde arriba se frena
        if (!inWater && LakeWater.IsUnderwater(transform.position))
        {
            inWater = true;
            rb.linearVelocity *= waterSlowdown;
        }

        // Velocidad antes del paso de física (la usa el disparo perforante para seguir de largo)
        lastVelocity = rb.linearVelocity;
    }
}
