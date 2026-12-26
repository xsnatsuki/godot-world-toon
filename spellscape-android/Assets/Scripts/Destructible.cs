using System.Collections.Generic;
using UnityEngine;

// Destructible -----------------------------------------------------------------
// Buildings are stacks of segments. Spells damage segments; a segment whose
// HP reaches zero breaks loose, tumbles and settles as rubble. A "cleft"
// strike (Excalibur / Sky Cleft / fire Chi Blast) cuts the whole stack above
// the impact level so a gap opens through the building — the signature
// Spellscape move: tear a skyline open, fly through the gap.
// Everything can be brought back with Restore (hold L / Genesis Tide),
// which is the game's "rebuild it with a keystroke".
public enum DestructibleState { Intact, Falling, Settled }

public class DestructibleSegment : MonoBehaviour
{
    public DestructibleBuilding Group;
    public int Level;
    public float MaxHP = 80f;
    public float HP = 80f;
    public DestructibleState State = DestructibleState.Intact;

    private Vector3 _origLocalPos;
    private Quaternion _origLocalRot;
    private Vector3 _origLocalScale;
    private Material _ownMat;
    private Renderer _rend;
    private Vector3 _velocity;
    private Vector3 _spinAxis;
    private float _spinSpeed;
    private float _fallDelay;
    private float _halfHeight = 1f;
    private float _flashTimer;
    private float _freezeTimer;
    private bool _initialized;

    private static Material _flashMat;
    private static Material _iceMat;

    public static Material FlashMat
    {
        get { if (_flashMat == null) _flashMat = ProceduralFactory.Mat(new Color(1f, 0.95f, 0.9f), false, 1.6f); return _flashMat; }
    }

    public static Material IceMat
    {
        get { if (_iceMat == null) _iceMat = ProceduralFactory.MatAlpha(new Color(0.6f, 0.88f, 1f), 0.75f); return _iceMat; }
    }

    public void Init(DestructibleBuilding group, int level, float hp)
    {
        Group = group;
        Level = level;
        MaxHP = hp;
        HP = hp;
        _rend = GetComponent<Renderer>();
        if (_rend != null) _ownMat = _rend.sharedMaterial;
        _origLocalPos = transform.localPosition;
        _origLocalRot = transform.localRotation;
        _origLocalScale = transform.localScale;
        _halfHeight = Mathf.Max(0.2f, _origLocalScale.y * 0.5f);
        _initialized = true;
    }

    public float Health01
    {
        get { return MaxHP > 0f ? Mathf.Clamp01(HP / MaxHP) : 0f; }
    }

    public void ApplyDamage(float amount, Vector3 direction)
    {
        if (!_initialized || State != DestructibleState.Intact) return;
        HP -= amount;
        _flashTimer = 0.09f;
        if (_rend != null) _rend.sharedMaterial = FlashMat;
        if (HP <= 0f)
        {
            Vector3 flat = direction; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            flat.Normalize();
            StartFall(0f, flat * (2f + Random.Range(0f, 2.5f)) + Vector3.up * 1.2f);
        }
    }

    public void Freeze(float duration)
    {
        if (State != DestructibleState.Intact && State != DestructibleState.Settled) return;
        _freezeTimer = Mathf.Max(_freezeTimer, duration);
        if (_rend != null) _rend.sharedMaterial = IceMat;
    }

    public void StartFall(float delay, Vector3 velocity)
    {
        if (!_initialized || State == DestructibleState.Falling || State == DestructibleState.Settled) return;
        State = DestructibleState.Falling;
        _fallDelay = delay;
        _velocity = velocity;
        _spinAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.3f, 0.3f), Random.Range(-1f, 1f)).normalized;
        _spinSpeed = Random.Range(50f, 170f);
        if (_rend != null) _rend.sharedMaterial = _ownMat;
        _freezeTimer = 0f;
    }

    public void Restore()
    {
        if (!_initialized) return;
        State = DestructibleState.Intact;
        HP = MaxHP;
        _velocity = Vector3.zero;
        _fallDelay = 0f;
        _flashTimer = 0f;
        _freezeTimer = 0f;
        transform.localPosition = _origLocalPos;
        transform.localRotation = _origLocalRot;
        transform.localScale = _origLocalScale;
        if (_rend != null)
        {
            _rend.enabled = true;
            if (_ownMat != null) _rend.sharedMaterial = _ownMat;
        }
    }

    private void Update()
    {
        if (!_initialized) return;
        float dt = Time.deltaTime;

        if (_flashTimer > 0f)
        {
            _flashTimer -= dt;
            if (_flashTimer <= 0f && _rend != null && _freezeTimer <= 0f) _rend.sharedMaterial = _ownMat;
        }
        if (_freezeTimer > 0f)
        {
            _freezeTimer -= dt;
            if (_freezeTimer <= 0f && _rend != null) _rend.sharedMaterial = _ownMat;
        }

        if (State != DestructibleState.Falling) return;
        if (_fallDelay > 0f) { _fallDelay -= dt; return; }

        _velocity.y -= 18f * dt;
        transform.position += _velocity * dt;
        transform.Rotate(_spinAxis, _spinSpeed * dt, Space.World);

        if (_velocity.y < 0.5f)
        {
            Vector3 origin = transform.position + Vector3.up * (_halfHeight + 0.25f);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 bestPoint = Vector3.zero;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.transform == transform) continue;
                if (h.collider.GetComponentInParent<DestructibleSegment>() != null) continue;
                if (h.distance < best) { best = h.distance; bestPoint = h.point; found = true; }
            }
            if (found && best <= _halfHeight + 0.45f)
            {
                transform.position = new Vector3(transform.position.x, bestPoint.y + _halfHeight * 0.65f, transform.position.z);
                State = DestructibleState.Settled;
                _velocity = Vector3.zero;
            }
        }
    }
}

public class DestructibleBuilding : MonoBehaviour
{
    public readonly List<DestructibleSegment> Segments = new List<DestructibleSegment>();
    public bool HasCleftCut { get; private set; }

    public void Register(DestructibleSegment seg)
    {
        if (seg != null && !Segments.Contains(seg)) Segments.Add(seg);
        Segments.Sort((a, b) => a.Level.CompareTo(b.Level));
    }

    public float AverageHealth01()
    {
        if (Segments.Count == 0) return 1f;
        float sum = 0f; int n = 0;
        for (int i = 0; i < Segments.Count; i++)
        {
            if (Segments[i].State == DestructibleState.Intact) { sum += Segments[i].Health01; n++; }
        }
        return n == 0 ? 0f : sum / n;
    }

    public bool IsDamaged()
    {
        for (int i = 0; i < Segments.Count; i++)
            if (Segments[i].State != DestructibleState.Intact || Segments[i].HP < Segments[i].MaxHP) return true;
        return false;
    }

    /// Damage one segment — or, with cut=true, cleave every segment at/above it.
    public void DamageSegment(DestructibleSegment seg, float amount, Vector3 direction, bool cut)
    {
        if (seg == null) return;
        if (cut)
        {
            CutAt(seg.Level, direction);
            return;
        }
        seg.ApplyDamage(amount, direction);
    }

    public void CutAt(int level, Vector3 direction)
    {
        HasCleftCut = true;
        Vector3 flat = direction; flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
        flat.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, flat).normalized;
        for (int i = 0; i < Segments.Count; i++)
        {
            var seg = Segments[i];
            if (seg.Level < level) continue;
            float sideSign = (seg.Level % 2 == 0) ? 1f : -1f;
            Vector3 vel = flat * 2.5f + side * sideSign * (3.5f + seg.Level * 0.7f) + Vector3.up * 1.4f;
            seg.StartFall((seg.Level - level) * 0.09f, vel);
        }
    }

    public void FreezeNear(Vector3 point, float radius, float duration)
    {
        for (int i = 0; i < Segments.Count; i++)
        {
            var seg = Segments[i];
            if (seg.State == DestructibleState.Intact && Vector3.Distance(seg.transform.position, point) <= radius)
                seg.Freeze(duration);
        }
    }

    public void RestoreAll()
    {
        HasCleftCut = false;
        for (int i = 0; i < Segments.Count; i++) Segments[i].Restore();
    }
}
