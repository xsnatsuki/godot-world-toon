using System.Collections.Generic;
using UnityEngine;

// EffectItem -------------------------------------------------------------------
// One pooled expanding ring / sphere used for muzzle flashes, impacts,
// novas, waygate pops and scan pings. Fading is done by scaling + alpha on a
// unique material — no ParticleSystem allocation per cast.
public class EffectItem : MonoBehaviour
{
    private MeshFilter _mf;
    private Material _mat;
    private float _t;
    private float _life = 0.4f;
    private float _endScale = 2f;
    private float _startAlpha = 0.85f;
    private Color _color = Color.white;
    public bool Playing { get; private set; }

    private void Awake()
    {
        _mf = GetComponent<MeshFilter>();
        var mr = GetComponent<MeshRenderer>();
        if (mr != null) _mat = mr.sharedMaterial as Material;
    }

    public void Play(Vector3 pos, Color color, float endScale, float duration, bool torus, float alpha)
    {
        if (_mf == null) _mf = GetComponent<MeshFilter>();
        var mr = GetComponent<MeshRenderer>();
        if (_mat == null && mr != null) _mat = mr.sharedMaterial as Material;
        transform.position = pos;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one * 0.05f;
        _mf.sharedMesh = torus ? ProceduralFactory.TorusMesh(1f, 0.09f) : ProceduralFactory.PrimitiveMesh(PrimitiveType.Sphere);
        _color = color;
        _endScale = endScale;
        _life = Mathf.Max(0.05f, duration);
        _startAlpha = alpha;
        _t = 0f;
        Playing = true;
        gameObject.SetActive(true);
        Apply(0f);
    }

    private void Apply(float frac)
    {
        float ease = 1f - (1f - frac) * (1f - frac);
        float s = Mathf.Lerp(0.05f, _endScale, ease);
        transform.localScale = Vector3.one * s;
        if (_mat != null)
        {
            var c = new Color(_color.r, _color.g, _color.b, _startAlpha * (1f - frac));
            if (_mat.HasProperty("_Color")) _mat.color = c;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
        }
    }

    private void Update()
    {
        if (!Playing) return;
        _t += Time.deltaTime;
        float frac = _t / _life;
        if (frac >= 1f)
        {
            Playing = false;
            gameObject.SetActive(false);
            return;
        }
        Apply(frac);
    }
}

// SpellSystem ------------------------------------------------------------------
// Casting for the whole sandbox: hold to charge, release to fire, right-click
// / CANCEL to cancel. Q casts Frost Nova instantly. Every spell from the
// original skill bar is here, plus the Set 2/3 alternates (Scroll / F1-F3),
// routed through a small projectile + effect pool so casting stays cheap
// on mobile. Chi Blast element (ice/fire) comes from the R toggle.
public class SpellSystem : MonoBehaviour
{
    public PlayerController Player;
    public RoamCamera CameraRig;

    public bool IsCharging { get; private set; }
    public float Charge01 { get; private set; }

    private SpellDef _chargingDef;
    private float _chargeStart;
    private readonly Dictionary<string, float> _cooldownReady = new Dictionary<string, float>();
    private readonly List<Projectile> _projectiles = new List<Projectile>();
    private readonly List<EffectItem> _effects = new List<EffectItem>();
    private readonly List<ParticleSystem> _bursts = new List<ParticleSystem>();
    private Transform _poolRoot;
    private float _nextTrailTime;

    private void Awake()
    {
        _poolRoot = new GameObject("SpellPool").transform;
        _poolRoot.SetParent(transform, false);
        for (int i = 0; i < 28; i++) CreateProjectilePooled();
        for (int i = 0; i < 14; i++) CreateEffectPooled();
        for (int i = 0; i < 8; i++) CreateBurstPooled();
    }

    // ------------------------------------------------------------ pools
    private Projectile CreateProjectilePooled()
    {
        var go = new GameObject("Projectile");
        go.transform.SetParent(_poolRoot, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = ProceduralFactory.PrimitiveMesh(PrimitiveType.Sphere);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ProceduralFactory.UniqueMat(Color.white, true);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadow = false;
        var p = go.AddComponent<Projectile>();
        go.SetActive(false);
        _projectiles.Add(p);
        return p;
    }

    private EffectItem CreateEffectPooled()
    {
        var go = new GameObject("FxRing");
        go.transform.SetParent(_poolRoot, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = ProceduralFactory.PrimitiveMesh(PrimitiveType.Sphere);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ProceduralFactory.UniqueMat(new Color(1f, 1f, 1f, 0f), true);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadow = false;
        var fx = go.AddComponent<EffectItem>();
        go.SetActive(false);
        _effects.Add(fx);
        return fx;
    }

    private ParticleSystem CreateBurstPooled()
    {
        var go = new GameObject("FxBurst");
        go.transform.SetParent(_poolRoot, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 0.45f;
        main.startSpeed = 5f;
        main.startSize = 0.16f;
        main.gravityModifier = 0.25f;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _bursts.Add(ps);
        return ps;
    }

    // ------------------------------------------------------------ public FX API (used by boss/player/world code)
    public void SpawnEffect(Vector3 pos, Color color, float radius, float duration, bool torus)
    {
        EffectItem fx = null;
        for (int i = 0; i < _effects.Count; i++)
            if (!_effects[i].Playing) { fx = _effects[i]; break; }
        if (fx == null)
        {
            if (_effects.Count < 24) fx = CreateEffectPooled();
            else fx = _effects[0];
        }
        float endScale = torus ? Mathf.Max(0.2f, radius) : Mathf.Max(0.2f, radius * 2f);
        fx.Play(pos, color, endScale, duration, torus, 0.85f);
    }

    public void SpawnBurst(Vector3 pos, Color color, int count, float size, float speed)
    {
        ParticleSystem ps = null;
        for (int i = 0; i < _bursts.Count; i++)
        {
            if (!_bursts[i].isPlaying) { ps = _bursts[i]; break; }
        }
        if (ps == null) ps = CreateBurstPooled();
        ps.transform.position = pos;
        var main = ps.main;
        main.startColor = color;
        main.startSize = size;
        main.startSpeed = speed;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play();
        ps.Emit(count);
    }

    public void RequestTrailEffect(Vector3 pos, Color color)
    {
        if (Time.time < _nextTrailTime) return;
        _nextTrailTime = Time.time + 0.035f;
        SpawnEffect(pos, color, 0.45f, 0.28f, false);
    }

    public void SpawnProjectile(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float life, Color color, int element, SpellKind kind, bool friendly, float visualUnit)
    {
        SpawnProjectile(origin, direction, speed, damage, radius, life, color, element, kind, friendly, visualUnit, null, 1f);
    }

    public void SpawnProjectile(Vector3 origin, Vector3 direction, float speed, float damage, float radius, float life, Color color, int element, SpellKind kind, bool friendly, float visualUnit, SpellDef def, float power)
    {
        Projectile p = null;
        for (int i = 0; i < _projectiles.Count; i++)
            if (!_projectiles[i].Active) { p = _projectiles[i]; break; }
        if (p == null)
        {
            if (_projectiles.Count < 64) p = CreateProjectilePooled();
            else p = _projectiles[0];
        }
        Mesh mesh;
        switch (kind)
        {
            case SpellKind.PierceBeam: mesh = ProceduralFactory.ConeMesh(); break;
            case SpellKind.SwordWave: mesh = ProceduralFactory.PrimitiveMesh(PrimitiveType.Cube); break;
            case SpellKind.ShurikenFan: mesh = ProceduralFactory.PrimitiveMesh(PrimitiveType.Cylinder); break;
            default: mesh = ProceduralFactory.PrimitiveMesh(PrimitiveType.Sphere); break;
        }
        p.Launch(origin, direction, speed, damage, radius, life, color, element, kind, friendly, visualUnit, def, power, mesh);
    }

    // ------------------------------------------------------------ charging
    public bool BeginCharge(SpellDef def)
    {
        if (def == null || IsCharging) return false;
        var boot = SpellscapeBootstrap.Instance;
        PlayerController player = Player != null ? Player : (boot != null ? boot.Player : null);
        if (player == null || !player.IsAlive) return false;
        float ready;
        if (_cooldownReady.TryGetValue(def.Id, out ready) && Time.time < ready)
        {
            if (boot != null && boot.UI != null) boot.UI.ShowToast(SpellscapeLocalizer.Get("oncooldown", boot.Language));
            return false;
        }
        if (player.Mana < def.Mana)
        {
            if (boot != null && boot.UI != null) boot.UI.ShowToast(SpellscapeLocalizer.Get("nomana", boot.Language));
            SoundFX.Play("click");
            return false;
        }
        IsCharging = true;
        _chargingDef = def;
        _chargeStart = Time.time;
        Charge01 = 0f;
        if (boot != null && boot.UI != null) boot.UI.SetCharge(0f, true);
        return true;
    }

    public void ReleaseCast()
    {
        if (!IsCharging) return;
        var def = _chargingDef;
        float power = Charge01;
        IsCharging = false;
        _chargingDef = null;
        var boot = SpellscapeBootstrap.Instance;
        if (boot != null && boot.UI != null) boot.UI.SetCharge(0f, false);
        Cast(def, power);
    }

    public void CancelCharge()
    {
        if (!IsCharging) return;
        IsCharging = false;
        _chargingDef = null;
        Charge01 = 0f;
        var boot = SpellscapeBootstrap.Instance;
        if (boot != null && boot.UI != null)
        {
            boot.UI.SetCharge(0f, false);
            boot.UI.ShowToast(SpellscapeLocalizer.Get("cancelled", boot.Language));
        }
        SoundFX.Play("click");
    }

    public void QuickCast(SpellDef def)
    {
        if (BeginCharge(def))
        {
            Charge01 = 0.55f;
            ReleaseCast();
        }
    }

    private void Update()
    {
        if (!IsCharging) return;
        Charge01 = Mathf.Clamp01((Time.time - _chargeStart) / 0.7f);
        var boot = SpellscapeBootstrap.Instance;
        if (boot != null && boot.UI != null) boot.UI.SetCharge(Charge01, true);
    }

    // ------------------------------------------------------------ casting
    private PlayerController ResolvedPlayer()
    {
        if (Player != null) return Player;
        var boot = SpellscapeBootstrap.Instance;
        return boot != null ? boot.Player : null;
    }

    private void Cast(SpellDef def, float power01)
    {
        if (def == null) return;
        var boot = SpellscapeBootstrap.Instance;
        PlayerController player = ResolvedPlayer();
        if (boot == null || player == null || !player.IsAlive) return;
        if (!player.SpendMana(def.Mana))
        {
            if (boot.UI != null) boot.UI.ShowToast(SpellscapeLocalizer.Get("nomana", boot.Language));
            return;
        }
        _cooldownReady[def.Id] = Time.time + def.Cooldown;
        float powerScale = 0.7f + power01 * 0.7f;
        player.NotifyCast();
        SoundFX.PlayCast(def.Kind);
        var rig = CameraRig != null ? CameraRig : boot.CameraRig;
        if (rig != null) rig.AddShake(def.Kind == SpellKind.SwordWave ? 0.12f : 0.035f);

        int element = def.Element;
        Color col = def.Color;
        if (def.Id == "chi_blast")
        {
            element = boot.ChiIsIce ? 1 : 2;
            col = boot.ChiIsIce ? new Color(0.55f, 0.9f, 1f) : new Color(1f, 0.5f, 0.18f);
        }

        switch (def.Kind)
        {
            case SpellKind.Scan: DoScan(def, col, player); return;
            case SpellKind.FrostNova: DoFrostNova(def, col, powerScale, player); return;
            case SpellKind.GenesisTide: DoGenesis(def, col, player); return;
            case SpellKind.Waygate: DoWaygateDash(player, col); return;
            case SpellKind.GaleStep: DoDash(player, col, 9f); return;
            case SpellKind.EarthInvert:
                boot.ToggleGroundInvert();
                SpawnEffect(player.transform.position + Vector3.up, col, 3.5f, 0.6f, true);
                return;
        }

        Vector3 aimDir = player.AimDirection;
        if (aimDir.sqrMagnitude < 0.001f) aimDir = player.transform.forward;
        aimDir.Normalize();

        if (def.Kind == SpellKind.Starfall)
        {
            Vector3 groundPoint = AimGroundPoint(player, 70f);
            Vector3 origin = groundPoint + Vector3.up * 13f - aimDir * 2f;
            Vector3 dir = (groundPoint - origin).normalized;
            SpawnProjectile(origin, dir, def.Speed, def.Damage * powerScale, def.Radius, def.Life, col, element, def.Kind, true, def.Radius * 1.8f, def, powerScale);
            SpawnEffect(origin, col, 1.2f, 0.3f, false);
            return;
        }

        Vector3 from = player.StaffTipPos + aimDir * 0.6f;
        if (def.Kind == SpellKind.ShurikenFan)
        {
            for (int i = -1; i <= 1; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 7f, 0f) * aimDir;
                SpawnProjectile(from, dir, def.Speed, def.Damage * powerScale, def.Radius, def.Life, col, element, def.Kind, true, def.Radius * 2.2f, def, powerScale);
            }
        }
        else
        {
            float visual = def.Radius * 1.9f;
            if (def.Kind == SpellKind.Bolt) visual = 0.55f;
            SpawnProjectile(from, aimDir, def.Speed, def.Damage * powerScale, def.Radius, def.Life, col, element, def.Kind, true, visual, def, powerScale);
        }
        SpawnEffect(from, col, def.Radius * 2f + 0.5f, 0.25f, false);
        SpawnBurst(from, col, 5, 0.11f, 2.5f);

        if (def.HealsPlayer && def.HealAmount > 0f)
        {
            player.Heal(def.HealAmount * (0.6f + power01 * 0.6f));
            SpawnEffect(player.transform.position + Vector3.up * 1.2f, new Color(0.55f, 1f, 0.65f), 1.8f, 0.5f, true);
            SoundFX.Play("heal");
        }
    }

    private Vector3 AimGroundPoint(PlayerController player, float maxDist)
    {
        Vector3 origin = CameraRig != null ? CameraRig.transform.position : player.transform.position + Vector3.up * 1.5f;
        Vector3 dir = player.AimDirection;
        if (dir.sqrMagnitude < 0.001f) dir = player.transform.forward;
        RaycastHit[] hits = Physics.RaycastAll(origin, dir.normalized, maxDist, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            if (IsPlayerHit(hits[i].transform, player)) continue;
            return hits[i].point;
        }
        return player.transform.position + player.AimFlat * 24f;
    }

    private static bool IsPlayerHit(Transform t, PlayerController player)
    {
        return player != null && t != null && (t == player.transform || t.IsChildOf(player.transform));
    }

    private void DoDash(PlayerController player, Color col, float distance)
    {
        Vector3 from = player.transform.position;
        SpawnEffect(from + Vector3.up, col, 1.6f, 0.35f, false);
        Vector3 dest = from + player.AimFlat * distance;
        if (!player.Flying)
        {
            RaycastHit hit;
            if (Physics.Raycast(dest + Vector3.up * 12f, Vector3.down, out hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                dest.y = hit.point.y + 0.15f;
        }
        player.TeleportTo(dest);
        SpawnEffect(dest + Vector3.up, col, 1.8f, 0.4f, false);
        SpawnBurst(dest + Vector3.up, col, 10, 0.15f, 3.5f);
    }

    private void DoWaygateDash(PlayerController player, Color col)
    {
        DoDash(player, col, 18f);
    }

    private void DoGenesis(SpellDef def, Color col, PlayerController player)
    {
        var boot = SpellscapeBootstrap.Instance;
        Vector3 target = AimGroundPoint(player, 55f);
        int restored = 0;
        if (boot != null && boot.World != null) restored = boot.World.RestoreAround(target, def.Radius);
        SpawnEffect(target + Vector3.up * 1f, col, 6f, 0.8f, true);
        SpawnEffect(target + Vector3.up * 1f, col, 3f, 0.6f, false);
        SpawnBurst(target + Vector3.up * 1f, col, 22, 0.18f, 5f);
        player.Heal(20f);
        if (boot != null && boot.UI != null)
            boot.UI.ShowToast(SpellscapeLocalizer.Get("genesis", boot.Language) + (restored > 0 ? " (" + restored + ")" : ""));
        if (CameraRig != null) CameraRig.AddShake(0.08f);
    }

    private void DoFrostNova(SpellDef def, Color col, float powerScale, PlayerController player)
    {
        var boot = SpellscapeBootstrap.Instance;
        Vector3 centre = player.transform.position + Vector3.up * 1.1f;
        SpawnEffect(centre, col, def.Radius, 0.55f, true);
        SpawnEffect(centre, col, def.Radius * 0.7f, 0.45f, false);
        SpawnBurst(centre, col, 26, 0.18f, 6.5f);

        if (boot != null && boot.World != null)
        {
            for (int i = 0; i < boot.World.Bosses.Count; i++)
            {
                var boss = boot.World.Bosses[i];
                if (boss == null || boss.Dead) continue;
                float d = Vector3.Distance(boss.transform.position + Vector3.up * 2f, centre);
                if (d <= def.Radius + 2f)
                {
                    Vector3 away = (boss.transform.position - player.transform.position).normalized;
                    boss.Damage(def.Damage * powerScale, away, 1);
                }
            }
            for (int i = 0; i < boot.World.Buildings.Count; i++)
            {
                var b = boot.World.Buildings[i];
                if (b == null) continue;
                b.FreezeNear(centre, def.Radius + 3f, 2.5f);
                for (int j = 0; j < b.Segments.Count; j++)
                {
                    var seg = b.Segments[j];
                    if (seg.State == DestructibleState.Intact && Vector3.Distance(seg.transform.position, centre) <= def.Radius)
                        seg.ApplyDamage(10f * powerScale, (seg.transform.position - centre).normalized);
                }
            }
        }
        if (boot != null && boot.UI != null) boot.UI.ShowToast(SpellscapeLocalizer.Get("frostcast", boot.Language));
        var rig = CameraRig != null ? CameraRig : (boot != null ? boot.CameraRig : null);
        if (rig != null) rig.AddShake(0.14f);
    }

    private void DoScan(SpellDef def, Color col, PlayerController player)
    {
        var boot = SpellscapeBootstrap.Instance;
        float radius = def.ScanRadius > 0f ? def.ScanRadius : 40f;
        Vector3 origin = CameraRig != null ? CameraRig.transform.position : player.transform.position + Vector3.up * 1.5f;
        var rig = CameraRig != null ? CameraRig : (boot != null ? boot.CameraRig : null);
        if (rig != null) origin = rig.transform.position;
        Vector3 dir = player.AimDirection;
        if (dir.sqrMagnitude < 0.001f) dir = player.transform.forward;

        // Wide scans (Pulse / Deep) ping every boss in radius.
        if (def.ScanRadius >= 70f && boot != null && boot.World != null)
        {
            BossEncounter nearest = null;
            float nearestDist = float.MaxValue;
            for (int i = 0; i < boot.World.Bosses.Count; i++)
            {
                var boss = boot.World.Bosses[i];
                if (boss == null || boss.Dead) continue;
                float d = Vector3.Distance(boss.transform.position, player.transform.position);
                if (d <= radius)
                {
                    SpawnEffect(boss.transform.position + Vector3.up * 2f, col, 2.6f, 0.6f, true);
                    SpawnBurst(boss.transform.position + Vector3.up * 2f, col, 12, 0.16f, 4f);
                    if (d < nearestDist) { nearestDist = d; nearest = boss; }
                }
            }
            if (nearest != null && boot.UI != null)
            {
                boot.UI.ShowBossBar(nearest);
                boot.UI.ShowToast(string.Format(SpellscapeLocalizer.Get("scannedboss", boot.Language), nearest.BossName, Mathf.RoundToInt(nearest.Health01 * 100f)));
                return;
            }
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, dir.normalized, 160f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            var hit = hits[i];
            if (IsPlayerHit(hit.transform, player)) continue;
            SpawnEffect(hit.point, col, 1.1f, 0.45f, true);
            var boss = hit.collider.GetComponentInParent<BossEncounter>();
            if (boss != null && !boss.Dead)
            {
                SpawnEffect(boss.transform.position + Vector3.up * 2f, col, 2.6f, 0.6f, true);
                if (boot != null && boot.UI != null)
                {
                    boot.UI.ShowBossBar(boss);
                    boot.UI.ShowToast(string.Format(SpellscapeLocalizer.Get("scannedboss", boot.Language), boss.BossName, Mathf.RoundToInt(boss.Health01 * 100f)));
                }
                return;
            }
            var seg = hit.collider.GetComponentInParent<DestructibleSegment>();
            if (seg != null && seg.Group != null)
            {
                if (boot != null && boot.UI != null)
                    boot.UI.ShowToast(string.Format(SpellscapeLocalizer.Get("scannedstruct", boot.Language), Mathf.RoundToInt(seg.Group.AverageHealth01() * 100f)));
                return;
            }
            if (boot != null && boot.UI != null)
                boot.UI.ShowToast("Scan · " + hit.distance.ToString("F0") + "m");
            return;
        }
        if (boot != null && boot.UI != null) boot.UI.ShowToast(SpellscapeLocalizer.Get("nothingthere", boot.Language));
    }

    // ------------------------------------------------------------ hits
    public bool HandleHit(Projectile proj, Vector3 point, Vector3 normal, Transform hitRoot)
    {
        var boot = SpellscapeBootstrap.Instance;
        Color col = proj.ColorStored;
        SpawnBurst(point, col, proj.Kind == SpellKind.SwordWave ? 20 : 11, 0.17f, 5f);
        if (proj.Def != null && proj.Def.Radius > 0.7f)
            SpawnEffect(point, col, proj.Def.Radius * 1.5f, 0.4f, false);
        SoundFX.Play(proj.Def != null && proj.Def.Radius > 0.7f ? "boom" : "hit");

        if (!proj.Friendly) return true;
        Vector3 dir = proj.Velocity.normalized;

        var boss = hitRoot.GetComponentInParent<BossEncounter>();
        if (boss != null && !boss.Dead)
        {
            float dmg = proj.Damage;
            if (proj.Def != null && proj.Def.Id == "crimson_eye") dmg *= 1.35f;
            boss.Damage(dmg, dir, proj.Element);
            if (proj.Element == 1) boss.Slow(2.5f);
            if (proj.Def != null && proj.Def.Radius > 0.65f)
                ApplyAoE(point, proj.Def.Radius, dmg * 0.5f, dir, proj.Element, proj.Def, boss);
            return true;
        }

        var seg = hitRoot.GetComponentInParent<DestructibleSegment>();
        if (seg != null && seg.Group != null)
        {
            bool cut = proj.Def != null && proj.Def.Cleft && proj.Element != 1;
            if (cut && seg.Group.HasCleftCut) cut = false;
            seg.Group.DamageSegment(seg, proj.Damage, dir, cut);
            if (proj.Element == 1) seg.Freeze(2.5f);
            if (proj.Def != null && proj.Def.Radius > 0.65f)
                ApplyAoE(point, proj.Def.Radius, proj.Damage * 0.55f, dir, proj.Element, proj.Def, null);
            return true;
        }

        if (proj.Def != null && proj.Def.Radius > 0.65f)
            ApplyAoE(point, proj.Def.Radius, proj.Damage * 0.7f, dir, proj.Element, proj.Def, null);
        return true;
    }

    public void HandlePlayerHit(Projectile proj, Vector3 point)
    {
        var boot = SpellscapeBootstrap.Instance;
        SpawnBurst(point, proj.ColorStored, 10, 0.16f, 4f);
        SpawnEffect(point, proj.ColorStored, 1.2f, 0.35f, false);
        if (boot != null && boot.Player != null) boot.Player.Damage(proj.Damage);
    }

    public void ExpireProjectile(Projectile proj)
    {
        if (proj.Def != null && proj.Def.Radius > 0.65f)
        {
            SpawnEffect(proj.transform.position, proj.ColorStored, proj.Def.Radius * 1.4f, 0.4f, false);
            SpawnBurst(proj.transform.position, proj.ColorStored, 10, 0.15f, 4f);
            ApplyAoE(proj.transform.position, proj.Def.Radius, proj.Damage * 0.6f, proj.Velocity.normalized, proj.Element, proj.Def, null);
        }
    }

    private void ApplyAoE(Vector3 point, float radius, float damage, Vector3 dir, int element, SpellDef def, BossEncounter excludeBoss)
    {
        Collider[] cols = Physics.OverlapSphere(point, radius, ~0, QueryTriggerInteraction.Ignore);
        var hitBosses = new HashSet<BossEncounter>();
        var hitSegs = new HashSet<DestructibleSegment>();
        for (int i = 0; i < cols.Length; i++)
        {
            var boss = cols[i].GetComponentInParent<BossEncounter>();
            if (boss != null && boss != excludeBoss && !boss.Dead && hitBosses.Add(boss))
            {
                float d = Vector3.Distance(boss.transform.position + Vector3.up * 2f, point);
                float fall = Mathf.Clamp01(1f - d / (radius * 1.6f));
                boss.Damage(damage * (0.4f + fall * 0.6f), dir, element);
                if (element == 1) boss.Slow(2f);
                continue;
            }
            var seg = cols[i].GetComponentInParent<DestructibleSegment>();
            if (seg != null && seg.Group != null && hitSegs.Add(seg))
            {
                if (element == 1) seg.Freeze(2f);
                float d = Vector3.Distance(seg.transform.position, point);
                float fall = Mathf.Clamp01(1f - d / (radius * 1.6f));
                float dmg = damage * (0.35f + fall * 0.65f);
                if (def != null && def.Cleft && element != 1 && seg.State == DestructibleState.Intact && !seg.Group.HasCleftCut)
                    seg.Group.CutAt(seg.Level, dir);
                else
                    seg.ApplyDamage(dmg, dir);
            }
        }
    }
}
