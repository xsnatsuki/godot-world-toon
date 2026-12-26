using UnityEngine;

// Projectile -------------------------------------------------------------------
// One pooled projectile. Friendly shots sphere-cast against the world so
// they can hit destructible segments and bosses; hostile boss orbs instead
// test their path against the player (cheap, no physics cost). Pierce shots
// pass through up to three targets. Expensive-looking spells (orbs, sword
// waves) explode with AoE on impact or at end of life.
public class Projectile : MonoBehaviour
{
    public bool Active { get; private set; }
    public bool Friendly = true;
    public SpellKind Kind = SpellKind.Bolt;
    public SpellDef Def;
    public float Damage;
    public float Radius = 0.3f;
    public int Element;
    public Vector3 Velocity;
    public Color ColorStored = Color.white;
    public float Power = 1f;

    private MeshFilter _mf;
    private MeshRenderer _mr;
    private Material _mat;
    private float _remaining;
    private int _hitsLeft = 1;
    private Vector3 _baseScale = Vector3.one;
    private float _trailT;
    private float _age;

    private void Awake()
    {
        _mf = GetComponent<MeshFilter>();
        _mr = GetComponent<MeshRenderer>();
        if (_mr != null) _mat = _mr.sharedMaterial as Material;
        Active = false;
    }

    public void Launch(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float life,
        Color color, int element, SpellKind kind, bool friendly, float visualUnit, SpellDef def, float power, Mesh mesh)
    {
        if (_mf == null) _mf = GetComponent<MeshFilter>();
        if (_mr == null) _mr = GetComponent<MeshRenderer>();
        if (_mat == null && _mr != null) _mat = _mr.sharedMaterial as Material;

        Friendly = friendly;
        Kind = kind;
        Def = def;
        Damage = damage;
        Radius = radius;
        Element = element;
        Power = power;
        ColorStored = color;
        _remaining = life;
        _age = 0f;
        _trailT = 0f;
        _hitsLeft = (def != null && def.Pierce) ? 3 : 1;

        Vector3 dir = direction;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        dir.Normalize();
        Velocity = dir * speed;

        transform.position = origin;
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        if (kind == SpellKind.PierceBeam) transform.Rotate(90f, 0f, 0f, Space.Self); // cone apex forward

        float u = Mathf.Max(0.05f, visualUnit);
        switch (kind)
        {
            case SpellKind.Bolt: _baseScale = new Vector3(u * 0.45f, u * 0.45f, u * 1.9f); break;
            case SpellKind.PierceBeam: _baseScale = new Vector3(u * 0.6f, u * 2.1f, u * 0.6f); break;
            case SpellKind.SwordWave: _baseScale = new Vector3(u * 2.3f, u * 1.05f, u * 0.45f); break;
            case SpellKind.ShurikenFan: _baseScale = new Vector3(u * 1.7f, u * 0.4f, u * 1.7f); break;
            default: _baseScale = new Vector3(u * 1.6f, u * 1.6f, u * 1.6f); break;
        }
        transform.localScale = _baseScale;

        if (_mf != null && mesh != null) _mf.sharedMesh = mesh;
        if (_mat != null)
        {
            if (_mat.HasProperty("_Color")) _mat.color = color;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", color);
            if (_mat.HasProperty("_EmissionColor"))
            {
                _mat.EnableKeyword("_EMISSION");
                _mat.SetColor("_EmissionColor", new Color(color.r * 1.3f, color.g * 1.3f, color.b * 1.3f, 1f));
            }
        }
        Active = true;
        gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        Active = false;
        gameObject.SetActive(false);
    }

    private static bool IsPlayerTransform(Transform t, PlayerController player)
    {
        return player != null && t != null && (t == player.transform || t.IsChildOf(player.transform));
    }

    private static float ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    private void Update()
    {
        if (!Active) return;
        float dt = Time.deltaTime;
        _remaining -= dt;
        _age += dt;
        if (_remaining <= 0f)
        {
            var b0 = SpellscapeBootstrap.Instance;
            if (Friendly && b0 != null && b0.Spells != null) b0.Spells.ExpireProjectile(this);
            Deactivate();
            return;
        }

        if (Kind == SpellKind.Starfall) Velocity.y -= 7f * dt;

        // Visual life: spin shuriken / sword waves, pulse bloom & orbs.
        if (Kind == SpellKind.ShurikenFan) transform.Rotate(0f, 720f * dt, 0f, Space.Self);
        else if (Kind == SpellKind.SwordWave) transform.Rotate(0f, 0f, 160f * dt, Space.Self);
        else if (Kind == SpellKind.BloomArc || Kind == SpellKind.Orb)
        {
            float s = 1f + Mathf.Sin(_age * 11f) * 0.14f;
            transform.localScale = _baseScale * s;
        }
        if (_baseScale == Vector3.zero) _baseScale = transform.localScale;

        // Short-lived trail puffs for the bigger spells (pooled, throttled centrally).
        if (Kind == SpellKind.Orb || Kind == SpellKind.PierceBeam || Kind == SpellKind.SwordWave)
        {
            _trailT -= dt;
            if (_trailT <= 0f)
            {
                _trailT = 0.045f;
                var b1 = SpellscapeBootstrap.Instance;
                if (b1 != null && b1.Spells != null) b1.Spells.RequestTrailEffect(transform.position, ColorStored);
            }
        }

        var boot = SpellscapeBootstrap.Instance;
        if (boot == null) { Deactivate(); return; }
        PlayerController player = boot.Player;

        Vector3 prev = transform.position;
        Vector3 next = prev + Velocity * dt;

        if (!Friendly)
        {
            // Hostile orb: distance-to-path test against the player, then world impact.
            if (player != null && player.IsAlive)
            {
                Vector3 chest = player.transform.position + Vector3.up * 1.2f;
                if (ClosestOnSegment(prev, next, chest) < 0.95f + Radius)
                {
                    boot.Spells.HandlePlayerHit(this, chest);
                    Deactivate();
                    return;
                }
            }
            transform.position = next;
            return;
        }

        // Friendly shot: sphere-cast this step against the world.
        float stepLen = Velocity.magnitude * dt;
        if (stepLen > 0.0001f)
        {
            RaycastHit hit;
            if (Physics.SphereCast(prev, Mathf.Max(0.12f, Radius), Velocity.normalized, out hit, stepLen, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsPlayerTransform(hit.transform, player))
                {
                    transform.position = next; // spawned at the staff tip: ignore our own hero
                    return;
                }
                bool consumed = boot.Spells.HandleHit(this, hit.point, hit.normal, hit.transform);
                if (consumed)
                {
                    _hitsLeft--;
                    if (_hitsLeft <= 0)
                    {
                        Deactivate();
                        return;
                    }
                }
            }
        }
        transform.position = next;
    }
}
