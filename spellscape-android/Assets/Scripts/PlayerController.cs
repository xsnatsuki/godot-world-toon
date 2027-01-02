using UnityEngine;

// PlayerController -------------------------------------------------------------
// HeroMotion + HeroVitals from the original, rebuilt procedurally:
//   WASD move · Shift sprint · Space take off / ascend · E descend / land
//   C blink · hold-to-fly with a little procedural run/fly animation
// (limbs swing, robe/staff follow, body leans into flight, staff raises to
// cast). Mobile: floating joystick (push fully = sprint), FLY/LAND hold
// buttons feed the same ascend/descend flags.
public class PlayerController : MonoBehaviour
{
    public RoamCamera CameraRig;

    public float MaxHP = 100f;
    public float HP = 100f;
    public float MaxMana = 100f;
    public float Mana = 100f;
    public float MaxStamina = 100f;
    public float Stamina = 100f;
    public bool Flying { get; private set; }
    public bool IsAlive { get { return HP > 0f; } }
    public float PlanarSpeed { get { return _horizontalVel.magnitude; } }
    public bool Sprinting { get; private set; }

    private CharacterController _cc;
    private Transform _modelRoot;
    private Transform _armL, _armR, _legL, _legR;
    private Transform _staffTip;
    private Material _bodyMat, _hairMat, _accentMat, _skinMat, _staffTipMat;
    private Vector3 _horizontalVel;
    private float _vy;
    private float _walkPhase;
    private float _castPoseTimer;
    private float _nextBlinkTime;
    private float _lastDamageTime = -10f;
    private Vector3 _spawnPoint = new Vector3(0f, 0.5f, 16f);
    private float _bobT;

    public Vector3 StaffTipPos
    {
        get { return _staffTip != null ? _staffTip.position : transform.position + Vector3.up * 1.5f + transform.forward * 0.6f; }
    }

    public Vector3 AimDirection
    {
        get { return CameraRig != null ? CameraRig.AimDirection : transform.forward; }
    }

    public Vector3 AimFlat
    {
        get
        {
            Vector3 f = AimDirection;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : transform.forward;
        }
    }

    public float Health01 { get { return Mathf.Clamp01(HP / MaxHP); } }
    public float Mana01 { get { return Mathf.Clamp01(Mana / MaxMana); } }
    public float Stamina01 { get { return Mathf.Clamp01(Stamina / MaxStamina); } }

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (_cc == null) _cc = gameObject.AddComponent<CharacterController>();
        _cc.height = 1.75f;
        _cc.radius = 0.38f;
        _cc.center = new Vector3(0f, 0.9f, 0f);
        _cc.stepOffset = 0.55f;
        _cc.slopeLimit = 55f;
        _cc.minMoveDistance = 0f;
        _cc.skinWidth = 0.03f;
        BuildModel();
        ApplyCharacter(0);
        HP = MaxHP; Mana = MaxMana; Stamina = MaxStamina;
    }

    // ------------------------------------------------------------ model
    private Transform LimbPivot(string name, Vector3 pos, Vector3 meshSize, Material mat, float meshOffsetY, Transform parent)
    {
        var pivot = new GameObject(name);
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = pos;
        ProceduralFactory.Box(pivot.transform, name + "Mesh", new Vector3(0f, meshOffsetY, 0f), meshSize, mat, collide: false);
        return pivot.transform;
    }

    private void BuildModel()
    {
        var def = CharacterDef.Characters[0];
        _bodyMat = ProceduralFactory.UniqueLitMat(def.Body);
        _hairMat = ProceduralFactory.UniqueLitMat(def.Hair);
        _accentMat = ProceduralFactory.UniqueLitMat(def.Accent);
        _skinMat = ProceduralFactory.UniqueLitMat(def.Skin);
        _staffTipMat = ProceduralFactory.UniqueLitMat(def.Accent);
        if (_staffTipMat.HasProperty("_EmissionColor"))
        {
            _staffTipMat.EnableKeyword("_EMISSION");
            _staffTipMat.SetColor("_EmissionColor", def.Accent * 1.4f);
        }
        Material darkMat = ProceduralFactory.UniqueLitMat(new Color(0.16f, 0.15f, 0.2f));
        Material woodMat = ProceduralFactory.UniqueLitMat(new Color(0.35f, 0.22f, 0.12f));

        var root = new GameObject("HeroModel");
        root.transform.SetParent(transform, false);
        _modelRoot = root.transform;

        // Legs (swing from the hip), with shoes.
        _legL = LimbPivot("LegL", new Vector3(-0.14f, 0.82f, 0f), new Vector3(0.16f, 0.78f, 0.17f), darkMat, -0.38f, _modelRoot);
        _legR = LimbPivot("LegR", new Vector3(0.14f, 0.82f, 0f), new Vector3(0.16f, 0.78f, 0.17f), darkMat, -0.38f, _modelRoot);
        ProceduralFactory.Box(_legL, "ShoeL", new Vector3(0f, -0.76f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), darkMat, collide: false);
        ProceduralFactory.Box(_legR, "ShoeR", new Vector3(0f, -0.76f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), darkMat, collide: false);

        // Robe skirt, torso, chest, scarf, belt.
        ProceduralFactory.Cone(_modelRoot, "Robe", new Vector3(0f, 0.8f, 0f), new Vector3(0.68f, 0.58f, 0.6f), _bodyMat, collide: false);
        ProceduralFactory.Cylinder(_modelRoot, "Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.52f, 0.72f, 0.42f), _bodyMat, collide: false);
        ProceduralFactory.Sphere(_modelRoot, "Chest", new Vector3(0f, 1.38f, 0f), new Vector3(0.56f, 0.46f, 0.44f), _bodyMat, collide: false);
        ProceduralFactory.Box(_modelRoot, "Scarf", new Vector3(0f, 1.56f, 0f), new Vector3(0.44f, 0.13f, 0.44f), _accentMat, collide: false, castShadow: false);
        ProceduralFactory.Box(_modelRoot, "Belt", new Vector3(0f, 0.98f, 0f), new Vector3(0.5f, 0.12f, 0.42f), darkMat, collide: false, castShadow: false);

        // Head, hair, ponytail, eyes.
        ProceduralFactory.Sphere(_modelRoot, "Head", new Vector3(0f, 1.74f, 0f), new Vector3(0.44f, 0.48f, 0.44f), _skinMat, collide: false);
        ProceduralFactory.Sphere(_modelRoot, "Hair", new Vector3(0f, 1.82f, -0.05f), new Vector3(0.48f, 0.4f, 0.48f), _hairMat, collide: false);
        ProceduralFactory.Cylinder(_modelRoot, "Ponytail", new Vector3(0f, 1.58f, -0.26f), new Vector3(0.16f, 0.6f, 0.16f), _hairMat, new Vector3(32f, 0f, 0f), collide: false);
        ProceduralFactory.Box(_modelRoot, "EyeL", new Vector3(-0.09f, 1.74f, 0.2f), new Vector3(0.07f, 0.09f, 0.03f), darkMat, collide: false, castShadow: false);
        ProceduralFactory.Box(_modelRoot, "EyeR", new Vector3(0.09f, 1.74f, 0.2f), new Vector3(0.07f, 0.09f, 0.03f), darkMat, collide: false, castShadow: false);

        // Arms (swing from the shoulder); staff in the right hand.
        _armL = LimbPivot("ArmL", new Vector3(-0.34f, 1.44f, 0f), new Vector3(0.13f, 0.62f, 0.14f), _bodyMat, -0.28f, _modelRoot);
        _armR = LimbPivot("ArmR", new Vector3(0.34f, 1.44f, 0f), new Vector3(0.13f, 0.62f, 0.14f), _bodyMat, -0.28f, _modelRoot);

        var staff = new GameObject("Staff");
        staff.transform.SetParent(_armR, false);
        staff.transform.localPosition = new Vector3(0f, -0.55f, 0.06f);
        staff.transform.localEulerAngles = new Vector3(18f, 0f, 0f);
        ProceduralFactory.Cylinder(staff.transform, "StaffShaft", new Vector3(0f, 0.25f, 0f), new Vector3(0.05f, 1.3f, 0.05f), woodMat, collide: false, castShadow: false);
        var tip = ProceduralFactory.Sphere(staff.transform, "StaffTip", new Vector3(0f, 0.95f, 0f), new Vector3(0.17f, 0.17f, 0.17f), _staffTipMat, collide: false, castShadow: false);
        _staffTip = tip.transform;

        ProceduralFactory.SetCollidersEnabled(_modelRoot.gameObject, false);
    }

    public void ApplyCharacter(int index)
    {
        if (index < 0 || index >= CharacterDef.Characters.Length) index = 0;
        var def = CharacterDef.Characters[index];
        if (_modelRoot != null) _modelRoot.localScale = Vector3.one * def.Scale;
        SetMatColor(_bodyMat, def.Body);
        SetMatColor(_hairMat, def.Hair);
        SetMatColor(_accentMat, def.Accent);
        SetMatColor(_skinMat, def.Skin);
        SetMatColor(_staffTipMat, def.Accent);
        if (_staffTipMat != null && _staffTipMat.HasProperty("_EmissionColor"))
            _staffTipMat.SetColor("_EmissionColor", def.Accent * 1.4f);
    }

    private static void SetMatColor(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_Color")) m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    // ------------------------------------------------------------ vitals
    public void Damage(float amount)
    {
        if (!IsAlive) return;
        if (Time.time - _lastDamageTime < 0.1f) return;
        _lastDamageTime = Time.time;
        HP = Mathf.Max(0f, HP - amount);
        if (CameraRig != null) CameraRig.AddShake(0.1f);
        SoundFX.Play("hit");
        if (HP <= 0f)
        {
            Respawn();
            var boot = SpellscapeBootstrap.Instance;
            if (boot != null && boot.UI != null)
                boot.UI.ShowToast(SpellscapeLocalizer.Get("respawned", boot.Language));
        }
    }

    public void Heal(float amount)
    {
        HP = Mathf.Min(MaxHP, HP + amount);
    }

    public bool SpendMana(float amount)
    {
        if (Mana < amount) return false;
        Mana -= amount;
        return true;
    }

    public void AddMana(float amount)
    {
        Mana = Mathf.Min(MaxMana, Mana + amount);
    }

    public void SetSpawnPoint(Vector3 p)
    {
        _spawnPoint = p;
    }

    public void Respawn()
    {
        TeleportTo(_spawnPoint + Vector3.up * 0.2f);
        HP = MaxHP; Mana = MaxMana; Stamina = MaxStamina;
        Flying = false;
        _vy = 0f; _horizontalVel = Vector3.zero;
    }

    public void TeleportTo(Vector3 pos)
    {
        bool wasEnabled = _cc != null && _cc.enabled;
        if (_cc != null) _cc.enabled = false;
        transform.position = pos;
        Physics.SyncTransforms();
        if (_cc != null && wasEnabled) _cc.enabled = true;
        _vy = 0f;
    }

    // ------------------------------------------------------------ flight / blink
    public void StartFly()
    {
        if (Flying) return;
        Flying = true;
        _vy = Mathf.Max(_vy, 6f);
        var boot = SpellscapeBootstrap.Instance;
        if (boot != null && boot.Spells != null)
        {
            boot.Spells.SpawnEffect(transform.position + Vector3.up * 0.4f, new Color(0.6f, 0.9f, 1f), 1.6f, 0.4f, false);
            boot.Spells.SpawnBurst(transform.position + Vector3.up * 0.5f, new Color(0.6f, 0.9f, 1f), 10, 0.16f, 3f);
        }
        SoundFX.Play("takeoff");
    }

    public void StopFly()
    {
        Flying = false;
        _vy = 0f;
    }

    /// Mobile FLY button: take off when grounded; while flying, holding it ascends (UI sets FlyHeld).
    public void ToggleFlyFromButton()
    {
        if (!Flying) StartFly();
    }

    public void Blink()
    {
        if (Time.time < _nextBlinkTime) return;
        if (!SpendMana(15f))
        {
            var b = SpellscapeBootstrap.Instance;
            if (b != null && b.UI != null) b.UI.ShowToast(SpellscapeLocalizer.Get("nomana", b.Language));
            return;
        }
        _nextBlinkTime = Time.time + 0.8f;
        var boot = SpellscapeBootstrap.Instance;
        Vector3 from = transform.position;
        if (boot != null && boot.Spells != null) boot.Spells.SpawnEffect(from + Vector3.up * 1f, new Color(0.5f, 0.9f, 1f), 1.4f, 0.35f, false);
        Vector3 dir = AimFlat;
        Vector3 dest = from + dir * 12f;
        if (!Flying)
        {
            RaycastHit hit;
            if (Physics.Raycast(dest + Vector3.up * 12f, Vector3.down, out hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                dest.y = hit.point.y + 0.15f;
        }
        TeleportTo(dest);
        if (boot != null && boot.Spells != null)
        {
            boot.Spells.SpawnEffect(dest + Vector3.up * 1f, new Color(0.5f, 0.9f, 1f), 1.8f, 0.45f, false);
            boot.Spells.SpawnBurst(dest + Vector3.up * 1f, new Color(0.5f, 0.9f, 1f), 14, 0.18f, 4f);
        }
        SoundFX.Play("blink");
    }

    public void NotifyCast()
    {
        _castPoseTimer = 0.3f;
    }

    // ------------------------------------------------------------ update
    private void Update()
    {
        if (_cc == null) return;
        float dt = Time.deltaTime;
        _bobT += dt;
        if (_castPoseTimer > 0f) _castPoseTimer -= dt;

        var boot = SpellscapeBootstrap.Instance;
        MobileUI ui = boot != null ? boot.UI : null;

        // --- takeoff
        if (Input.GetKeyDown(KeyCode.Space) && !Flying && _cc.isGrounded) StartFly();

        // --- move input: keyboard + floating joystick
        float fwd = 0f, strafe = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) fwd += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) fwd -= 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) strafe -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) strafe += 1f;

        bool joySprint = false;
        if (ui != null && ui.JoyVector.sqrMagnitude > 0.001f)
        {
            strafe += ui.JoyVector.x;
            fwd += ui.JoyVector.y;
            joySprint = ui.JoyMagnitude > 0.92f;
        }
        Vector2 input = new Vector2(strafe, fwd);
        if (input.sqrMagnitude > 1f) input.Normalize();

        bool wantSprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || joySprint;
        bool moving = input.sqrMagnitude > 0.05f;
        Sprinting = wantSprint && moving && Stamina > 1f;
        if (Sprinting && !Flying) Stamina = Mathf.Max(0f, Stamina - 26f * dt);
        else Stamina = Mathf.Min(MaxStamina, Stamina + (moving ? 12f : 22f) * dt);

        float speed = Flying ? (Sprinting ? 21f : 13.5f) : (Sprinting ? 10.5f : 5.8f);
        bool grounded = _cc.isGrounded;

        float camYaw = CameraRig != null ? CameraRig.YawDeg * Mathf.Deg2Rad : transform.eulerAngles.y * Mathf.Deg2Rad;
        Vector3 camForward = new Vector3(Mathf.Sin(camYaw), 0f, Mathf.Cos(camYaw));
        Vector3 camRight = new Vector3(camForward.z, 0f, -camForward.x);
        Vector3 desired = (camForward * input.y + camRight * input.x) * speed;
        if (input.sqrMagnitude > 0.001f) desired = desired.normalized * speed * Mathf.Min(1f, input.magnitude);

        float accel = Flying ? 4.5f : (grounded ? 11f : 3f);
        _horizontalVel = Vector3.Lerp(_horizontalVel, desired, 1f - Mathf.Exp(-accel * dt));

        // --- vertical
        bool ascendHeld = Input.GetKey(KeyCode.Space) || (ui != null && ui.FlyHeld);
        bool descendHeld = Input.GetKey(KeyCode.E) || (ui != null && ui.DescendHeld);
        if (Flying)
        {
            float targetVy = 0f;
            if (ascendHeld) targetVy += 8.5f;
            if (descendHeld) targetVy -= 8.5f;
            _vy = Mathf.Lerp(_vy, targetVy, 1f - Mathf.Exp(-8f * dt));
            if (descendHeld && grounded)
            {
                StopFly();
                grounded = true;
            }
        }
        else
        {
            _vy -= 24f * dt;
            if (_vy < -32f) _vy = -32f;
            if (grounded && _vy < 0f) _vy = -2f;
        }

        Vector3 motion = _horizontalVel * dt + Vector3.up * (_vy * dt);
        _cc.Move(motion);

        // Soft world bound (the island / valley edge).
        Vector3 p = transform.position;
        float r2 = p.x * p.x + p.z * p.z;
        if (r2 > 88f * 88f)
        {
            float s = 88f / Mathf.Sqrt(r2);
            transform.position = new Vector3(p.x * s, p.y, p.z * s);
        }
        if (transform.position.y < -30f) Respawn();

        // --- facing + procedural animation
        float planar = PlanarSpeed;
        if (planar > 0.6f)
        {
            float targetYaw = Mathf.Atan2(_horizontalVel.x, _horizontalVel.z) * Mathf.Rad2Deg;
            float cur = transform.eulerAngles.y;
            float yaw = Mathf.LerpAngle(cur, targetYaw, 1f - Mathf.Exp(-10f * dt));
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
        AnimateModel(dt, planar, grounded);

        // --- regen (sandbox: gentle)
        Mana = Mathf.Min(MaxMana, Mana + 7f * dt);
        if (Time.time - _lastDamageTime > 5f) HP = Mathf.Min(MaxHP, HP + 0.6f * dt);
    }

    private void AnimateModel(float dt, float planar, bool grounded)
    {
        if (_modelRoot == null) return;
        _walkPhase += dt * (2f + planar * 1.35f);
        float swingAmt = Mathf.Clamp01(planar / 6f);
        float swing = Mathf.Sin(_walkPhase) * 42f * swingAmt;

        if (_legL != null) _legL.localEulerAngles = new Vector3(swing, 0f, 0f);
        if (_legR != null) _legR.localEulerAngles = new Vector3(-swing, 0f, 0f);

        if (_armL != null && _armR != null)
        {
            if (_castPoseTimer > 0f)
            {
                _armR.localEulerAngles = new Vector3(-82f, 0f, -8f);
                _armL.localEulerAngles = new Vector3(-18f, 0f, 14f);
            }
            else if (Flying)
            {
                _armL.localEulerAngles = new Vector3(-16f, 0f, -30f);
                _armR.localEulerAngles = new Vector3(-16f, 0f, 30f);
            }
            else
            {
                _armR.localEulerAngles = new Vector3(-swing * 0.8f, 0f, 7f);
                _armL.localEulerAngles = new Vector3(swing * 0.8f, 0f, -7f);
            }
        }

        float bob = Flying
            ? Mathf.Sin(_bobT * 3f) * 0.045f
            : Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f * swingAmt + Mathf.Sin(_bobT * 1.8f) * 0.012f;
        _modelRoot.localPosition = new Vector3(0f, bob, 0f);

        float targetTilt = Flying && planar > 1f ? 12f : (Sprinting ? 7f : 0f);
        Vector3 e = _modelRoot.localEulerAngles;
        float tilt = Mathf.LerpAngle(e.x > 180f ? e.x - 360f : e.x, targetTilt, 1f - Mathf.Exp(-6f * dt));
        _modelRoot.localEulerAngles = new Vector3(tilt, 0f, 0f);
    }
}
