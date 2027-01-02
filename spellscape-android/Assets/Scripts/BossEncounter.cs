using System.Collections.Generic;
using UnityEngine;

// BossEncounter ----------------------------------------------------------------
// The three named bosses of the original sandbox — Metras, Nineteen and
// Helion — rebuilt as cheap low-poly figures (capsules, cones, tori) so they
// cost almost nothing on mobile. They hover, face the player, lob slow orbs,
// flash when hit, can be frozen/slowed, fall when defeated and come back on
// scene restore. Scan Shot / Crimson Eye reveal them properly.
public class BossEncounter : MonoBehaviour
{
    public string BossName = "Boss";
    public float MaxHP = 320f;
    public float HP = 320f;
    public float AttackDamage = 9f;
    public Color Accent = Color.magenta;
    public bool Dead { get; private set; }
    public bool Aggro { get; private set; }

    private Vector3 _origPos;
    private Transform _hover;
    private Transform _halo;
    private Transform _core;
    private readonly List<Transform> _shards = new List<Transform>();
    private readonly List<Renderer> _flashRends = new List<Renderer>();
    private readonly List<Material> _flashOwnMats = new List<Material>();
    private float _flashTimer;
    private float _slowTimer;
    private float _attackTimer;
    private float _bobSeed;
    private float _deathTimer;
    private float _hoverBaseY = 1.6f;
    private bool _built;

    public float Health01 { get { return MaxHP > 0f ? Mathf.Clamp01(HP / MaxHP) : 0f; } }

    public static BossEncounter Create(string bossName, Vector3 pos, float scale, Color bodyColor, Color accent, Color trimColor, int kind, float hp)
    {
        var go = new GameObject("Boss_" + bossName);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        var boss = go.AddComponent<BossEncounter>();
        boss.BossName = bossName;
        boss.Accent = accent;
        boss.MaxHP = hp;
        boss.HP = hp;
        boss._origPos = pos;
        boss.BuildVisuals(bodyColor, accent, trimColor, kind);
        return boss;
    }

    private void TrackFlash(Renderer r)
    {
        if (r == null) return;
        _flashRends.Add(r);
        _flashOwnMats.Add(r.sharedMaterial);
    }

    private void BuildVisuals(Color bodyColor, Color accent, Color trimColor, int kind)
    {
        _built = true;
        _bobSeed = Random.Range(0f, 10f);
        _attackTimer = Random.Range(2.5f, 5f);
        _hoverBaseY = 1.5f;

        var hover = new GameObject("Hover");
        hover.transform.SetParent(transform, false);
        hover.transform.localPosition = new Vector3(0f, _hoverBaseY, 0f);
        _hover = hover.transform;

        Material bodyMat = ProceduralFactory.Mat(bodyColor);
        Material trimMat = ProceduralFactory.Mat(trimColor, false, 0.35f);
        Material accentMat = ProceduralFactory.Mat(accent, false, 1.4f);
        Material darkMat = ProceduralFactory.Mat(new Color(0.12f, 0.12f, 0.16f));

        // Torso (the hittable body) + skirt cone + head.
        var torso = ProceduralFactory.Cylinder(_hover, "Torso", new Vector3(0f, 0.9f, 0f), new Vector3(1.15f, 1.9f, 0.8f), bodyMat, collide: true);
        TrackFlash(torso.GetComponent<Renderer>());
        var skirt = ProceduralFactory.Cone(_hover, "Skirt", new Vector3(0f, -0.15f, 0f), new Vector3(1.7f, 1.1f, 1.4f), trimMat, new Vector3(180f, 0f, 0f), collide: false);
        TrackFlash(skirt.GetComponent<Renderer>());
        var head = ProceduralFactory.Sphere(_hover, "Head", new Vector3(0f, 2.15f, 0f), new Vector3(0.62f, 0.68f, 0.62f), ProceduralFactory.Mat(new Color(0.92f, 0.8f, 0.7f)), collide: false);
        TrackFlash(head.GetComponent<Renderer>());
        // Glowing eyes.
        ProceduralFactory.Box(_hover, "EyeL", new Vector3(-0.13f, 2.18f, 0.29f), new Vector3(0.12f, 0.06f, 0.04f), accentMat, collide: false, castShadow: false);
        ProceduralFactory.Box(_hover, "EyeR", new Vector3(0.13f, 2.18f, 0.29f), new Vector3(0.12f, 0.06f, 0.04f), accentMat, collide: false, castShadow: false);
        // Chest core (projectile origin).
        var core = ProceduralFactory.Sphere(_hover, "Core", new Vector3(0f, 1.25f, 0.42f), new Vector3(0.34f, 0.34f, 0.2f), accentMat, collide: false, castShadow: false);
        _core = core.transform;
        // Shoulders + arms.
        ProceduralFactory.Box(_hover, "ShoulderL", new Vector3(-0.72f, 1.62f, 0f), new Vector3(0.5f, 0.32f, 0.55f), trimMat, new Vector3(0f, 0f, 18f), collide: false);
        ProceduralFactory.Box(_hover, "ShoulderR", new Vector3(0.72f, 1.62f, 0f), new Vector3(0.5f, 0.32f, 0.55f), trimMat, new Vector3(0f, 0f, -18f), collide: false);
        ProceduralFactory.Box(_hover, "ArmL", new Vector3(-0.85f, 0.9f, 0.05f), new Vector3(0.22f, 1.2f, 0.22f), bodyMat, new Vector3(8f, 0f, 10f), collide: false);
        ProceduralFactory.Box(_hover, "ArmR", new Vector3(0.85f, 0.9f, 0.05f), new Vector3(0.22f, 1.2f, 0.22f), bodyMat, new Vector3(8f, 0f, -10f), collide: false);

        if (kind == 0)
        {
            // Metras: tall violet knight, horned helm, big violet halo.
            ProceduralFactory.Cone(_hover, "HornL", new Vector3(-0.34f, 2.55f, 0f), new Vector3(0.3f, 0.85f, 0.3f), trimMat, new Vector3(0f, 0f, 32f), collide: false);
            ProceduralFactory.Cone(_hover, "HornR", new Vector3(0.34f, 2.55f, 0f), new Vector3(0.3f, 0.85f, 0.3f), trimMat, new Vector3(0f, 0f, -32f), collide: false);
            _halo = ProceduralFactory.Torus(_hover, "Halo", new Vector3(0f, 2.15f, -0.42f), 0.72f, 0.07f, accentMat).transform;
        }
        else if (kind == 1)
        {
            // Nineteen: crimson duelist, twin gold ear-rings, short dark halo.
            ProceduralFactory.Torus(_hover, "EarRingL", new Vector3(-0.4f, 1.95f, 0f), 0.18f, 0.045f, trimMat, new Vector3(0f, 90f, 0f));
            ProceduralFactory.Torus(_hover, "EarRingR", new Vector3(0.4f, 1.95f, 0f), 0.18f, 0.045f, trimMat, new Vector3(0f, 90f, 0f));
            ProceduralFactory.Box(_hover, "Crest", new Vector3(0f, 2.52f, -0.05f), new Vector3(0.1f, 0.42f, 0.45f), darkMat, new Vector3(-18f, 0f, 0f), collide: false);
            _halo = ProceduralFactory.Torus(_hover, "Halo", new Vector3(0f, 2.2f, -0.4f), 0.55f, 0.06f, accentMat).transform;
        }
        else
        {
            // Helion: solar sovereign, great gold disc with rays.
            _halo = ProceduralFactory.Torus(_hover, "Halo", new Vector3(0f, 2.15f, -0.45f), 0.95f, 0.09f, accentMat).transform;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var rayPos = new Vector3(Mathf.Cos(a) * 1.18f, 2.15f + Mathf.Sin(a) * 1.18f, -0.45f);
                ProceduralFactory.Cone(_hover, "Ray" + i, rayPos, new Vector3(0.22f, 0.55f, 0.22f), trimMat, new Vector3(0f, 0f, a * Mathf.Rad2Deg - 90f), collide: false, castShadow: false);
            }
        }

        // Orbiting shards.
        for (int i = 0; i < 3; i++)
        {
            var shard = ProceduralFactory.Cone(_hover, "Shard" + i, Vector3.zero, new Vector3(0.22f, 0.5f, 0.22f), accentMat, collide: false, castShadow: false);
            _shards.Add(shard.transform);
        }
    }

    public void Damage(float amount, Vector3 direction, int element)
    {
        if (Dead || !_built) return;
        HP -= amount;
        Aggro = true;
        _flashTimer = 0.1f;
        var flash = DestructibleSegment.FlashMat;
        for (int i = 0; i < _flashRends.Count; i++) _flashRends[i].sharedMaterial = flash;
        if (element == 1) _slowTimer = Mathf.Max(_slowTimer, 3f);

        var boot = SpellscapeBootstrap.Instance;
        if (boot != null && boot.UI != null) boot.UI.ShowBossBar(this);

        if (HP <= 0f) Die(direction);
    }

    public void Slow(float duration)
    {
        _slowTimer = Mathf.Max(_slowTimer, duration);
        Aggro = true;
    }

    private void Die(Vector3 direction)
    {
        Dead = true;
        HP = 0f;
        _deathTimer = 0f;
        var boot = SpellscapeBootstrap.Instance;
        if (boot != null)
        {
            if (boot.UI != null) boot.UI.ShowToast(string.Format(SpellscapeLocalizer.Get("bossdefeated", boot.Language), BossName));
            if (boot.Player != null) boot.Player.Heal(25f);
            Vector3 at = transform.position + Vector3.up * 2f;
            boot.Spells.SpawnEffect(at, Accent, 4.5f, 0.7f, false);
            boot.Spells.SpawnBurst(at, Accent, 26, 0.22f, 6f);
        }
        SoundFX.Play("die");
    }

    public void RestoreBoss()
    {
        if (!_built) return;
        Dead = false;
        Aggro = false;
        HP = MaxHP;
        _deathTimer = 0f;
        _slowTimer = 0f;
        _flashTimer = 0f;
        gameObject.SetActive(true);
        transform.position = _origPos;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one * Mathf.Max(0.1f, transform.localScale.x);
        if (_hover != null)
        {
            _hover.localPosition = new Vector3(0f, _hoverBaseY, 0f);
            _hover.localRotation = Quaternion.identity;
        }
        for (int i = 0; i < _flashRends.Count; i++) _flashRends[i].sharedMaterial = _flashOwnMats[i];
    }

    private void Update()
    {
        if (!_built) return;
        float dt = Time.deltaTime;

        if (_flashTimer > 0f)
        {
            _flashTimer -= dt;
            if (_flashTimer <= 0f)
                for (int i = 0; i < _flashRends.Count; i++) _flashRends[i].sharedMaterial = _flashOwnMats[i];
        }
        if (_slowTimer > 0f) _slowTimer -= dt;

        if (Dead)
        {
            _deathTimer += dt;
            if (_hover != null)
            {
                float y = Mathf.Max(-2.2f, _hoverBaseY - _deathTimer * _deathTimer * 0.7f);
                _hover.localPosition = new Vector3(0f, y, 0f);
                _hover.localRotation = Quaternion.Euler(Mathf.Min(65f, _deathTimer * 55f), 0f, 0f);
            }
            if (_deathTimer > 3.2f) gameObject.SetActive(false);
            return;
        }

        float speedFactor = _slowTimer > 0f ? 0.35f : 1f;
        if (_hover != null)
        {
            float bob = _hoverBaseY + Mathf.Sin(Time.time * 1.4f * speedFactor + _bobSeed) * 0.18f;
            _hover.localPosition = new Vector3(0f, bob, 0f);
        }
        if (_halo != null) _halo.Rotate(0f, 0f, 40f * dt * speedFactor, Space.Self);
        for (int i = 0; i < _shards.Count; i++)
        {
            float a = Time.time * 1.1f * speedFactor + i * (Mathf.PI * 2f / 3f) + _bobSeed;
            _shards[i].localPosition = new Vector3(Mathf.Cos(a) * 1.25f, 1.1f + Mathf.Sin(Time.time * 2f + i) * 0.15f, Mathf.Sin(a) * 1.25f);
            _shards[i].Rotate(120f * dt, 80f * dt, 0f, Space.Self);
        }

        var boot = SpellscapeBootstrap.Instance;
        if (boot == null || boot.Player == null || boot.Spells == null) return;
        Vector3 toPlayer = boot.Player.transform.position - transform.position;
        float dist = toPlayer.magnitude;
        if (dist < 48f && dist > 0.5f)
        {
            Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
            if (flat.sqrMagnitude > 0.01f)
            {
                float targetYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                Vector3 e = transform.eulerAngles;
                float yaw = Mathf.LerpAngle(e.y, targetYaw, 1f - Mathf.Exp(-3f * dt));
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        // Lobbed orb attack when the player is in range.
        _attackTimer -= dt * speedFactor;
        if (_attackTimer <= 0f)
        {
            _attackTimer = Random.Range(3.5f, 6.5f);
            if (dist > 6f && dist < 38f && boot.Player.IsAlive)
            {
                Vector3 from = _core != null ? _core.position : transform.position + Vector3.up * 2.5f;
                Vector3 aim = boot.Player.transform.position + Vector3.up * 1.3f;
                Vector3 dir = (aim - from).normalized;
                boot.Spells.SpawnProjectile(from, dir, 15f, AttackDamage, 0.4f, 4f, Accent, 0, SpellKind.Orb, false, 0.4f);
                SoundFX.Play("boss");
            }
        }
    }
}
