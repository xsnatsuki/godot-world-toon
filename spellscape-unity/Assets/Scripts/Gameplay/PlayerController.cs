using UnityEngine;
using Spellscape.Input;

namespace Spellscape.Gameplay
{
    // Gerak WASD / analog, Shift/dorong penuh = lari, Space lepas landas & terbang,
    // E turun/mendarat, C blink. Pakai CharacterController agar ringan di HP.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        public float walkSpeed = 4f;
        public float sprintSpeed = 8f;
        public float flySpeed = 9f;
        public float gravity = -20f;
        public float blinkDistance = 6f;
        public float blinkCooldown = 1.5f;
        public float turnSpeed = 12f;

        public bool IsFlying { get; private set; }
        public float BlinkCooldownLeft { get; private set; }

        CharacterController _cc;
        float _verticalVel;

        void Awake() => _cc = GetComponent<CharacterController>();

        void Update()
        {
            float dt = Time.deltaTime;
            BlinkCooldownLeft = Mathf.Max(0, BlinkCooldownLeft - dt);

            Vector3 camF = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 camR = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized : Vector3.right;
            Vector2 mv = VirtualControls.Move;
            Vector3 planar = camF * mv.y + camR * mv.x;

            if (VirtualControls.FlyPressed && !IsFlying && _cc.isGrounded) IsFlying = true;
            if (IsFlying && VirtualControls.DescendHeld && _cc.isGrounded) IsFlying = false;

            float speed = VirtualControls.Sprint ? sprintSpeed : walkSpeed;
            Vector3 velocity;

            if (IsFlying)
            {
                speed = flySpeed;
                float vy = 0f;
                if (VirtualControls.FlyHeld) vy += 1f;
                if (VirtualControls.DescendHeld) vy -= 1f;
                velocity = planar * speed + Vector3.up * vy * speed * 0.7f;
                _verticalVel = 0f;
            }
            else
            {
                if (_cc.isGrounded && _verticalVel < 0) _verticalVel = -2f;
                _verticalVel += gravity * dt;
                velocity = planar * speed + Vector3.up * _verticalVel;
            }

            if (VirtualControls.BlinkPressed && BlinkCooldownLeft <= 0f)
            {
                Vector3 dir = planar.sqrMagnitude > 0.01f ? planar.normalized : transform.forward;
                _cc.Move(dir * blinkDistance);
                BlinkCooldownLeft = blinkCooldown;
            }

            _cc.Move(velocity * dt);

            if (planar.sqrMagnitude > 0.01f)
            {
                var target = Quaternion.LookRotation(planar.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * dt);
            }
        }
    }
}
