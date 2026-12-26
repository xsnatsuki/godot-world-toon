using UnityEngine;

// RoamCamera -------------------------------------------------------------------
// Third-person roam camera in the spirit of the original: drag with the
// right mouse button (or slide a finger over the right half of the screen),
// wheel / pinch to zoom. It pulls in when a wall gets in the way and gets a
// small shake on damage / big casts.
public class RoamCamera : MonoBehaviour
{
    public Transform Target;
    public float YawDeg = 180f;
    public float PitchDeg = 20f;
    public float Distance = 7f;
    public float Sensitivity = 1f;
    public bool InvertY;

    private float _shake;
    private bool _snapped;
    private int _camTouchId = -99;
    private Vector2 _camLastTouch;
    private float _pinchPrev;

    public Vector3 AimDirection { get { return transform.forward; } }

    public Vector3 AimFlat
    {
        get
        {
            Vector3 f = transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }
    }

    public void AddShake(float amount)
    {
        _shake = Mathf.Min(0.35f, _shake + amount);
    }

    public void SnapBehindPlayer()
    {
        if (Target != null)
        {
            Vector3 f = Target.forward;
            if (f.sqrMagnitude > 0.001f) YawDeg = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }
        PitchDeg = 20f;
        _snapped = false;
    }

    private void LateUpdate()
    {
        if (Target == null) return;
        float dt = Time.deltaTime;

        // Mouse: hold right button to orbit, wheel to zoom.
        if (Input.GetMouseButton(1))
        {
            YawDeg -= Input.GetAxis("Mouse X") * Sensitivity * 2.3f;
            float pitchDelta = Input.GetAxis("Mouse Y") * Sensitivity * 1.9f;
            PitchDeg += InvertY ? pitchDelta : -pitchDelta;
        }
        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) > 0.01f) Distance = Mathf.Clamp(Distance - wheel * 1.4f, 2.8f, 15f);

        HandleTouches();

        PitchDeg = Mathf.Clamp(PitchDeg, -6f, 68f);
        Distance = Mathf.Clamp(Distance, 2.8f, 15f);

        Vector3 focus = Target.position + Vector3.up * 1.55f;
        float yaw = YawDeg * Mathf.Deg2Rad;
        float pitch = PitchDeg * Mathf.Deg2Rad;
        Vector3 forwardFlat = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        Vector3 offsetDir = (-forwardFlat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)).normalized;
        float dist = Distance;

        RaycastHit hit;
        if (Physics.Raycast(focus, offsetDir, out hit, dist, ~0, QueryTriggerInteraction.Ignore))
            dist = Mathf.Clamp(hit.distance - 0.35f, 0.7f, dist);

        Vector3 desired = focus + offsetDir * dist;
        if (_shake > 0.002f)
        {
            desired += (Vector3)Random.insideUnitSphere * _shake;
            _shake *= Mathf.Exp(-6f * dt);
        }

        if (!_snapped)
        {
            transform.position = desired;
            _snapped = true;
        }
        else
        {
            float k = 1f - Mathf.Exp(-18f * dt);
            transform.position = Vector3.Lerp(transform.position, desired, k);
        }
        transform.LookAt(focus);
    }

    private void HandleTouches()
    {
        // Pinch zoom (two fingers anywhere).
        if (Input.touchCount >= 2)
        {
            Touch t0 = Input.GetTouch(0);
            Touch t1 = Input.GetTouch(1);
            float d = Vector2.Distance(t0.position, t1.position);
            if (_pinchPrev > 0f)
                Distance = Mathf.Clamp(Distance + (_pinchPrev - d) * 0.03f, 2.8f, 15f);
            _pinchPrev = d;
        }
        else _pinchPrev = 0f;

        // One-finger orbit on the right half of the screen (buttons keep their touches).
        if (Input.touchCount >= 1)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    if (_camTouchId == -99 && t.position.x > Screen.width * 0.40f && !PointerOverUI(t.fingerId))
                    {
                        _camTouchId = t.fingerId;
                        _camLastTouch = t.position;
                    }
                }
                else if (t.fingerId == _camTouchId)
                {
                    if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    {
                        Vector2 delta = t.position - _camLastTouch;
                        YawDeg -= delta.x * 0.28f * Sensitivity;
                        float pitchDelta = delta.y * 0.22f * Sensitivity;
                        PitchDeg += InvertY ? pitchDelta : -pitchDelta;
                        _camLastTouch = t.position;
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        _camTouchId = -99;
                    }
                }
            }
        }
        else _camTouchId = -99;
    }

    private static bool PointerOverUI(int fingerId)
    {
        var boot = SpellscapeBootstrap.Instance;
        return boot != null && boot.UI != null && boot.UI.PointerOverUI(fingerId);
    }
}
