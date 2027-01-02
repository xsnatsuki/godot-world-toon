using System.Collections.Generic;
using UnityEngine;

// WorldBuilder ---------------------------------------------------------------
// Builds (and tears down) the current world procedurally: the seven menu
// worlds of the original — Seaside City, Ring World, Mars, Greyhaven,
// The Vale, Night Stones, Aureole — plus their signature landmarks:
//   Waygate (fly-through portal), Genesis Tide pool, Trial rings,
//   GrassSea fields, the StormWall, and the CityCleft wall you can tear open.
// Buildings near the plaza are destructible segment stacks; the skyline
// behind them is single static boxes (one draw call each, static-batched).
// Object counts scale down automatically on low-RAM devices.
// Theme builders live in WorldBuilderWorlds.cs (partial class).
public partial class WorldBuilder : MonoBehaviour
{
    public readonly List<DestructibleBuilding> Buildings = new List<DestructibleBuilding>();
    public readonly List<BossEncounter> Bosses = new List<BossEncounter>();
    public WorldDef Current { get; private set; }
    public bool GroundInverted { get; private set; }
    public Vector3 SpawnPosition { get; private set; }

    private Transform _root;
    private Transform _groundRoot;
    private Material _genesisMat;
    private Material _stormMat;
    private readonly Color _genesisBase = new Color(0.3f, 0.75f, 1f);
    private readonly List<Transform> _spinners = new List<Transform>();

    private Vector3 _waygatePos;
    private float _waygateCooldownEnd;

    private class TrialRing
    {
        public Transform T;
        public Material Mat;
        public Vector3 Pos;
    }
    private readonly List<TrialRing> _trials = new List<TrialRing>();
    private int _trialNext;
    private float _trialCheckT;

    private float PerfScale
    {
        get { var b = SpellscapeBootstrap.Instance; return b != null ? b.PerfScale : 1f; }
    }

    private int Scaled(float count)
    {
        return Mathf.Max(1, Mathf.RoundToInt(count * PerfScale));
    }

    public float LocalFloorY(float x)
    {
        if (Current != null && Current.IsRing) return RingFloorY(x);
        return 0f;
    }

    public static float RingFloorY(float x)
    {
        float r = 120f;
        x = Mathf.Clamp(x, -110f, 110f);
        return r - Mathf.Sqrt(Mathf.Max(1f, r * r - x * x));
    }

    // ------------------------------------------------------------ build entry
    public void Build(int worldIndex)
    {
        var e = BuildAsync(worldIndex, null);
        while (e.MoveNext()) { }
    }

    /// Chunked build for the loading screen: each phase is a real sub-step
    /// (sky -> theme -> landmarks -> spawn) reported via onSubstep(0..3) so
    /// the loading bar reflects honest progress instead of one long hitch.
    public System.Collections.IEnumerator BuildAsync(int worldIndex, System.Action<int> onSubstep)
    {
        if (_root != null)
        {
            _root.gameObject.SetActive(false);
            Destroy(_root.gameObject);
            _root = null;
        }
        Buildings.Clear();
        Bosses.Clear();
        _trials.Clear();
        _spinners.Clear();
        _genesisMat = null;
        _stormMat = null;
        _trialNext = 0;
        GroundInverted = false;

        var def = WorldDef.Worlds[Mathf.Clamp(worldIndex, 0, WorldDef.Worlds.Length - 1)];
        Current = def;
        var rnd = new System.Random(90210 + def.Index * 7717);

        _root = new GameObject("World_" + def.NameEn).transform;
        _root.SetParent(transform, false);

        ApplyEnvironment(def);
        _groundRoot = new GameObject("GroundRoot").transform;
        _groundRoot.SetParent(_root, false);
        if (onSubstep != null) onSubstep(0);
        yield return null;

        switch (def.Index)
        {
            case 0: BuildCity(def, rnd, true, false); break;   // Seaside City
            case 1: BuildRingWorld(def, rnd); break;
            case 2: BuildMars(def, rnd); break;
            case 3: BuildCity(def, rnd, false, true); break;  // Greyhaven
            case 4: BuildVale(def, rnd); break;
            case 5: BuildNightStones(def, rnd); break;
            case 6: BuildAureole(def, rnd); break;
            default: BuildCity(def, rnd, true, false); break;
        }
        if (!def.IsRing) BuildBoundaryMountains(def, rnd);
        if (onSubstep != null) onSubstep(1);
        yield return null;

        BuildLandmarks(def);
        if (onSubstep != null) onSubstep(2);
        yield return null;

        SpawnPosition = new Vector3(0f, LocalFloorY(0f) + 0.2f, 16f);
        if (onSubstep != null) onSubstep(3);
    }

    private void ApplyEnvironment(WorldDef def)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = def.Fog;
        RenderSettings.fogStartDistance = def.FogStart;
        RenderSettings.fogEndDistance = def.FogEnd;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.Lerp(def.Sky, Color.white, 0.35f);

        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader == null) skyShader = Shader.Find("Skybox/Panoramic");
        if (skyShader != null)
        {
            var skyMat = new Material(skyShader) { name = "Sky_" + def.NameEn };
            try
            {
                if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", def.Sky);
                if (skyMat.HasProperty("_GroundColor")) skyMat.SetColor("_GroundColor", def.Ground);
                if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", def.IsNight ? 0.45f : 1f);
                if (skyMat.HasProperty("_SunSize")) skyMat.SetFloat("_SunSize", 0.06f);
                if (skyMat.HasProperty("_SunDisk")) skyMat.SetFloat("_SunDisk", 1f);
            }
            catch (System.Exception) { }
            RenderSettings.skybox = skyMat;
        }

        var boot = SpellscapeBootstrap.Instance;
        if (boot != null)
        {
            if (boot.SunLight != null)
            {
                boot.SunLight.color = def.SunColor;
                boot.SunLight.intensity = def.SunIntensity;
                boot.SunLight.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
                RenderSettings.sun = boot.SunLight;
            }
            if (boot.MainCameraComp != null)
                boot.MainCameraComp.farClipPlane = def.IsRing ? 800f : 500f;
        }
    }

    // ------------------------------------------------------------ shared bits
    private void CommonGround(WorldDef def)
    {
        Material groundMat = ProceduralFactory.MatWithTexture(
            ProceduralFactory.GroundTexture(def.Ground, 100 + def.Index), Color.white, 26f);
        ProceduralFactory.Box(_groundRoot, "GroundSlab", new Vector3(0f, -0.5f, 0f),
            new Vector3(210f, 1f, 210f), groundMat, collide: true, castShadow: false, isStatic: true);
    }

    private DestructibleBuilding CreateBuilding(Vector3 basePos, float w, float d, int levels, Material[] mats, bool destructible, float segHp, System.Random rnd, float yawDeg = 0f)
    {
        const float segH = 3.1f;
        var root = new GameObject("Building");
        root.transform.SetParent(_root, false);
        root.transform.localPosition = basePos;
        root.transform.localEulerAngles = new Vector3(0f, yawDeg, 0f);

        Material roofMat = ProceduralFactory.Mat(new Color(0.22f, 0.24f, 0.3f));
        if (!destructible)
        {
            Material m = mats[rnd.Next(mats.Length)];
            float totalH = levels * segH;
            ProceduralFactory.Box(root.transform, "Block", new Vector3(0f, totalH * 0.5f, 0f),
                new Vector3(w, totalH, d), m, collide: true, isStatic: true);
            ProceduralFactory.Box(root.transform, "Roof", new Vector3(0f, totalH + 0.15f, 0f),
                new Vector3(w + 0.5f, 0.3f, d + 0.5f), roofMat, collide: true, isStatic: true);
            return null;
        }

        var group = root.AddComponent<DestructibleBuilding>();
        Buildings.Add(group);
        for (int lv = 0; lv < levels; lv++)
        {
            Material m = mats[rnd.Next(mats.Length)];
            var seg = ProceduralFactory.Box(root.transform, "Seg" + lv, new Vector3(0f, segH * (lv + 0.5f), 0f),
                new Vector3(w, segH, d), m, collide: true);
            var comp = seg.AddComponent<DestructibleSegment>();
            comp.Init(group, lv, segHp + lv * 18f);
            group.Register(comp);
            if (lv == levels - 1)
            {
                // Roof rides on the top segment (compensating for its scale).
                ProceduralFactory.Box(seg.transform, "Roof", new Vector3(0f, 0.5f + 0.12f / segH, 0f),
                    new Vector3((w + 0.5f) / w, 0.3f / segH, (d + 0.5f) / d), roofMat, collide: true);
            }
        }
        return group;
    }

    private DestructibleSegment CreateDestructibleBlock(Transform parent, Vector3 pos, Vector3 size, Material mat, float hp, Vector3 rot)
    {
        var root = new GameObject("DestructibleBlock");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        root.transform.localEulerAngles = rot;
        var group = root.AddComponent<DestructibleBuilding>();
        Buildings.Add(group);
        var seg = ProceduralFactory.Box(root.transform, "Chunk", Vector3.zero, size, mat, collide: true);
        var comp = seg.AddComponent<DestructibleSegment>();
        comp.Init(group, 0, hp);
        group.Register(comp);
        return comp;
    }

    private void CreateTree(Vector3 pos, float scale, Material trunkMat, Material leafMat, System.Random rnd)
    {
        ProceduralFactory.Cylinder(_root, "Trunk", pos + new Vector3(0f, 0.9f * scale, 0f),
            new Vector3(0.28f * scale, 1.8f * scale, 0.28f * scale), trunkMat, collide: false, isStatic: true);
        int blobs = 2 + rnd.Next(2);
        for (int i = 0; i < blobs; i++)
        {
            float s = (1.6f + (float)rnd.NextDouble() * 0.9f) * scale;
            var off = new Vector3((float)(rnd.NextDouble() - 0.5) * 0.9f * scale,
                (2.1f + i * 0.55f) * scale, (float)(rnd.NextDouble() - 0.5) * 0.9f * scale);
            ProceduralFactory.Sphere(_root, "Canopy", pos + off, new Vector3(s, s * 0.85f, s), leafMat, collide: false, isStatic: true);
        }
    }

    private void CreateLamp(Vector3 pos, Material poleMat, Material lampMat)
    {
        ProceduralFactory.Cylinder(_root, "LampPole", pos + new Vector3(0f, 1.6f, 0f),
            new Vector3(0.14f, 3.2f, 0.14f), poleMat, collide: false, isStatic: true);
        ProceduralFactory.Sphere(_root, "LampHead", pos + new Vector3(0f, 3.35f, 0f),
            new Vector3(0.42f, 0.42f, 0.42f), lampMat, collide: false, castShadow: false, isStatic: true);
    }

    private Material[] BuildingMaterials(WorldDef def)
    {
        var mats = new Material[4];
        for (int i = 0; i < 4; i++)
        {
            Color tint = Color.Lerp(def.BuildingTint, Color.white, i * 0.07f);
            tint = new Color(tint.r * (0.92f + i * 0.04f), tint.g * (0.92f + i * 0.04f), tint.b, 1f);
            mats[i] = ProceduralFactory.MatWithTexture(ProceduralFactory.WindowTexture(500 + def.Index * 31 + i * 7), tint);
        }
        return mats;
    }

    private void BuildBoundaryMountains(WorldDef def, System.Random rnd)
    {
        Material mMat = ProceduralFactory.Mat(new Color(def.Ground.r * 0.72f, def.Ground.g * 0.72f, def.Ground.b * 0.78f));
        int n = 24;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            float r = 102f;
            float w = 19f + (float)rnd.NextDouble() * 9f;
            float h = 15f + (float)rnd.NextDouble() * 11f;
            ProceduralFactory.Cone(_root, "Peak", new Vector3(Mathf.Sin(a) * r, h * 0.5f - 1.5f, Mathf.Cos(a) * r),
                new Vector3(w, h, w), mMat, new Vector3(0f, (float)(rnd.NextDouble() * 360), 0f),
                collide: false, castShadow: false, isStatic: true);
        }
    }

    // ------------------------------------------------------------ landmarks + bosses
    private void BuildLandmarks(WorldDef def)
    {
        float wy = LocalFloorY(0f);
        Material stoneMat = ProceduralFactory.Mat(new Color(0.55f, 0.58f, 0.64f));
        Material wayMat = ProceduralFactory.Mat(new Color(0.45f, 0.85f, 1f), false, 1.3f);

        // Waygate: fly / walk through the ring to pop out the other side.
        _waygatePos = new Vector3(0f, wy + 2.8f, -40f);
        var ring = ProceduralFactory.Torus(_root, "WaygateRing", _waygatePos, 3f, 0.28f, wayMat);
        _spinners.Add(ring.transform);
        Material discMat = ProceduralFactory.MatAlpha(new Color(0.45f, 0.85f, 1f), 0.26f, true);
        ProceduralFactory.Cylinder(_root, "WaygateDisc", _waygatePos, new Vector3(5.4f, 0.12f, 5.4f), discMat,
            new Vector3(90f, 0f, 0f), collide: false, castShadow: false, isStatic: true);
        ProceduralFactory.Box(_root, "WaygatePylonL", new Vector3(-3.6f, wy + 2.4f, -40f), new Vector3(0.9f, 4.8f, 0.9f), stoneMat, collide: true, isStatic: true);
        ProceduralFactory.Box(_root, "WaygatePylonR", new Vector3(3.6f, wy + 2.4f, -40f), new Vector3(0.9f, 4.8f, 0.9f), stoneMat, collide: true, isStatic: true);

        // Genesis Tide pool.
        float gx = 13f, gz = 7f;
        float gy = def.IsRing ? RingFloorY(gx) : 0f;
        _genesisMat = ProceduralFactory.UniqueMat(new Color(_genesisBase.r, _genesisBase.g, _genesisBase.b, 0.7f), true);
        ProceduralFactory.Cylinder(_root, "GenesisPool", new Vector3(gx, gy + 0.08f, gz), new Vector3(10f, 0.16f, 10f), _genesisMat, collide: false, castShadow: false, isStatic: true);
        ProceduralFactory.Torus(_root, "GenesisRim", new Vector3(gx, gy + 0.14f, gz), 5f, 0.2f, stoneMat, new Vector3(90f, 0f, 0f), isStatic: true);

        // Trial rings (fly through them in order).
        var trialSpots = new[]
        {
            new Vector3(-24f, 5.5f, -12f),
            new Vector3(24f, 9f, -30f),
            new Vector3(0f, 13f, 24f),
        };
        for (int i = 0; i < trialSpots.Length; i++)
        {
            var p = trialSpots[i];
            if (def.IsRing) p.y += RingFloorY(p.x);
            var mat = ProceduralFactory.UniqueLitMat(new Color(1f, 0.8f, 0.3f));
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.3f) * 0.9f);
            }
            var t = ProceduralFactory.Torus(_root, "TrialRing" + i, p, 2.3f, 0.2f, mat, new Vector3(0f, i * 40f, 0f));
            _trials.Add(new TrialRing { T = t.transform, Mat = mat, Pos = p });
        }

        // Bosses on the plaza: Metras, Nineteen, Helion.
        float by1 = LocalFloorY(-11f), by2 = LocalFloorY(11f), by3 = LocalFloorY(0f);
        Bosses.Add(BossEncounter.Create("Metras", new Vector3(-11f, by1, -25f), 1.32f,
            new Color(0.32f, 0.22f, 0.55f), new Color(0.7f, 0.4f, 1f), new Color(0.75f, 0.78f, 0.86f), 0, 340f));
        Bosses.Add(BossEncounter.Create("Nineteen", new Vector3(11f, by2, -25f), 1.22f,
            new Color(0.62f, 0.12f, 0.18f), new Color(1f, 0.32f, 0.25f), new Color(0.95f, 0.75f, 0.3f), 1, 300f));
        Bosses.Add(BossEncounter.Create("Helion", new Vector3(0f, by3, -32f), 1.45f,
            new Color(0.92f, 0.88f, 0.78f), new Color(1f, 0.8f, 0.25f), new Color(1f, 0.65f, 0.2f), 2, 420f));
        for (int i = 0; i < Bosses.Count; i++) Bosses[i].transform.SetParent(_root, false);
    }

    // ------------------------------------------------------------ runtime behaviour
    private void Update()
    {
        if (_root == null) return;
        float t = Time.time;

        if (_genesisMat != null && _genesisMat.HasProperty("_Color"))
        {
            float pulse = 0.5f + Mathf.Sin(t * 1.6f) * 0.5f;
            _genesisMat.color = new Color(_genesisBase.r, _genesisBase.g, _genesisBase.b, 0.45f + pulse * 0.3f);
        }
        if (_stormMat != null && _stormMat.mainTexture != null)
            _stormMat.mainTextureOffset = new Vector2((t * 0.05f) % 1f, 0f);

        for (int i = 0; i < _spinners.Count; i++)
            if (_spinners[i] != null) _spinners[i].Rotate(0f, 0f, 9f * Time.deltaTime, Space.Self);
        for (int i = 0; i < _trials.Count; i++)
            if (_trials[i].T != null) _trials[i].T.Rotate(0f, 0f, 18f * Time.deltaTime, Space.Self);

        _trialCheckT -= Time.deltaTime;
        if (_trialCheckT > 0f) return;
        _trialCheckT = 0.15f;

        var boot = SpellscapeBootstrap.Instance;
        if (boot == null || boot.Player == null || !boot.Player.IsAlive) return;
        Vector3 chest = boot.Player.transform.position + Vector3.up * 1.2f;

        // Waygate pass-through.
        if (Time.time >= _waygateCooldownEnd && Vector3.Distance(chest, _waygatePos) < 2.1f)
        {
            _waygateCooldownEnd = Time.time + 2f;
            float side = Vector3.Dot(chest - _waygatePos, Vector3.forward) >= 0f ? 1f : -1f;
            var dest = _waygatePos - Vector3.forward * side * 6.5f;
            dest.y = boot.Player.Flying ? boot.Player.transform.position.y : LocalFloorY(dest.x) + 0.2f;
            if (boot.Spells != null) boot.Spells.SpawnEffect(_waygatePos, new Color(0.45f, 0.85f, 1f), 3.4f, 0.5f, false);
            boot.Player.TeleportTo(dest);
            if (boot.Spells != null) boot.Spells.SpawnEffect(dest + Vector3.up, new Color(0.45f, 0.85f, 1f), 2.6f, 0.5f, false);
            SoundFX.Play("waygate");
        }

        // Trial rings in order.
        if (_trialNext < _trials.Count)
        {
            var ring = _trials[_trialNext];
            if (Vector3.Distance(chest, ring.Pos) < 2.7f)
            {
                SetTrialColor(ring, new Color(0.35f, 1f, 0.5f));
                _trialNext++;
                if (boot.Spells != null) boot.Spells.SpawnEffect(ring.Pos, new Color(1f, 0.85f, 0.35f), 3f, 0.5f, false);
                SoundFX.Play("scan");
                if (boot.UI != null)
                {
                    if (_trialNext >= _trials.Count)
                    {
                        boot.Player.Heal(100f);
                        boot.Player.AddMana(100f);
                        boot.UI.ShowToast(SpellscapeLocalizer.Get("trialdone", boot.Language));
                        for (int i = 0; i < _trials.Count; i++) SetTrialColor(_trials[i], new Color(1f, 0.8f, 0.3f));
                        _trialNext = 0;
                    }
                    else
                    {
                        boot.UI.ShowToast(string.Format(SpellscapeLocalizer.Get("trialnext", boot.Language), _trialNext, _trials.Count));
                    }
                }
            }
        }
    }

    private static void SetTrialColor(TrialRing ring, Color c)
    {
        if (ring.Mat == null) return;
        if (ring.Mat.HasProperty("_Color")) ring.Mat.color = c;
        if (ring.Mat.HasProperty("_BaseColor")) ring.Mat.SetColor("_BaseColor", c);
        if (ring.Mat.HasProperty("_EmissionColor")) ring.Mat.SetColor("_EmissionColor", c * 0.9f);
    }

    // ------------------------------------------------------------ restore / invert
    public void SetGroundInverted(bool inverted)
    {
        GroundInverted = inverted;
        if (_groundRoot == null) return;
        _groundRoot.localRotation = Quaternion.Euler(inverted ? 180f : 0f, 0f, 0f);
        _groundRoot.localPosition = new Vector3(0f, inverted ? -1f : 0f, 0f);
    }

    public void RestoreAll()
    {
        for (int i = 0; i < Buildings.Count; i++)
            if (Buildings[i] != null) Buildings[i].RestoreAll();
        for (int i = 0; i < Bosses.Count; i++)
            if (Bosses[i] != null) Bosses[i].RestoreBoss();
        if (GroundInverted) SetGroundInverted(false);
        for (int i = 0; i < _trials.Count; i++) SetTrialColor(_trials[i], new Color(1f, 0.8f, 0.3f));
        _trialNext = 0;
    }

    public int RestoreAround(Vector3 point, float radius)
    {
        int count = 0;
        for (int i = 0; i < Buildings.Count; i++)
        {
            var b = Buildings[i];
            if (b == null || !b.IsDamaged()) continue;
            if (Vector3.Distance(b.transform.position, point) <= radius)
            {
                b.RestoreAll();
                count++;
            }
        }
        for (int i = 0; i < Bosses.Count; i++)
        {
            if (Bosses[i] != null && Bosses[i].Dead && Vector3.Distance(Bosses[i].transform.position, point) <= radius)
                Bosses[i].RestoreBoss();
        }
        return count;
    }
}
