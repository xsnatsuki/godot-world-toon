using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Spellscape.Input
{
    // Analog floating kiri (muncul saat ditekan, hilang saat dilepas)
    // + geser kanan untuk kamera. Dorong penuh = sprint.
    public class TouchControls : MonoBehaviour
    {
        [Tooltip("Radius analog dalam piksel layar (sudah dikali skala canvas).")]
        public float joystickRadius = 140f;
        public float lookSensitivity = 0.12f;
        [Range(0.5f, 1f)] public float sprintThreshold = 0.95f;

        public RectTransform joystickRoot; // disembunyikan saat tidak ditekan
        public RectTransform joystickKnob;

        int _moveFinger = -1;
        int _lookFinger = -1;
        Vector2 _moveOrigin;
        Vector2 _lookLast;

        void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (joystickRoot) joystickRoot.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            ReleaseMove();
        }

        void Update()
        {
            bool moveSeen = false;
            bool lookSeen = false;
            float halfW = Screen.width * 0.5f;

            foreach (var t in Touch.activeTouches)
            {
                int id = t.finger.index;
                Vector2 pos = t.screenPosition;
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(id);

                if (t.phase == TouchPhase.Began && !overUi)
                {
                    if (_moveFinger < 0 && pos.x < halfW)
                    {
                        _moveFinger = id;
                        _moveOrigin = pos;
                        if (joystickRoot)
                        {
                            joystickRoot.gameObject.SetActive(true);
                            joystickRoot.position = pos;
                        }
                    }
                    else if (_lookFinger < 0 && pos.x >= halfW)
                    {
                        _lookFinger = id;
                        _lookLast = pos;
                    }
                }

                if (id == _moveFinger)
                {
                    moveSeen = true;
                    Vector2 d = pos - _moveOrigin;
                    Vector2 v = Vector2.ClampMagnitude(d / joystickRadius, 1f);
                    VirtualControls.Move = v;
                    VirtualControls.Sprint = v.magnitude >= sprintThreshold;
                    if (joystickKnob) joystickKnob.localPosition = v * joystickRadius;
                }
                else if (id == _lookFinger)
                {
                    lookSeen = true;
                    Vector2 d = pos - _lookLast;
                    VirtualControls.LookDelta += d * lookSensitivity;
                    _lookLast = pos;
                }
            }

            if (!moveSeen && _moveFinger >= 0) ReleaseMove();
            if (!lookSeen) _lookFinger = -1;
        }

        void ReleaseMove()
        {
            _moveFinger = -1;
            VirtualControls.Move = Vector2.zero;
            VirtualControls.Sprint = false;
            if (joystickRoot) joystickRoot.gameObject.SetActive(false);
        }
    }
}
