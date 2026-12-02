using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace ICX8.Forest
{
    /// <summary>
    /// Non-XR player: keyboard + mouse (click to capture the cursor), physical gamepad (left stick move,
    /// right stick look, left-stick press / right trigger run, Cross/A jump, Triangle/Y recenter) and the on-screen tablet gamepad
    /// (<see cref="TouchGamepad"/>). All sources can be used together; disabled while an XR headset is active.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class ForestDesktopPlayer : MonoBehaviour
    {
        public ExperienceSettings settings;
        public Transform head;
        CharacterController body;
        TouchGamepad touch;
        float pitch, vertical;
        void Awake() => body = GetComponent<CharacterController>();
        void Start()
        {
            if (TouchGamepad.ShouldShow(settings) && !XRSettings.isDeviceActive)
            {
                touch = TouchGamepad.Create(settings);
                touch.Recentered += Recenter;
            }
        }
        void OnDestroy() { if (touch != null) Destroy(touch.gameObject); }
        void Recenter() { pitch = 0; if (head != null) head.localRotation = Quaternion.identity; }

        void Update()
        {
            if (settings == null || head == null || XRSettings.isDeviceActive) return;
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
            var input = Vector2.zero; var look = Vector2.zero; bool run = false, jump = false;

            // Keyboard + mouse (cursor captured by a click that is not on the touch controls).
            if (k != null && k.escapeKey.wasPressedThisFrame) Unlock();
            if (m != null && m.leftButton.wasPressedThisFrame && Application.isFocused && touch == null && !OverUI())
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            bool locked = Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
            if (locked && m != null) look += m.delta.ReadValue()*settings.mouseSensitivity;
            if (locked || (touch != null && Application.isFocused)) // keyboard also works next to the touch controls
            {
                if (k != null)
                {
                    input += new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0)-(k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0),
                        (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0)-(k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0));
                    run |= k.leftShiftKey.isPressed;
                    jump |= k.spaceKey.wasPressedThisFrame;
                }
            }
            // Physical gamepad.
            if (g != null)
            {
                input += Dead(g.leftStick.ReadValue());
                var rs = Dead(g.rightStick.ReadValue());
                look += new Vector2(rs.x,-rs.y)*settings.gamepadLookSpeed*Time.deltaTime;
                run |= g.leftStickButton.isPressed || g.rightTrigger.ReadValue() > .5f;
                if (g.buttonNorth.wasPressedThisFrame) Recenter();
                jump |= g.buttonSouth.wasPressedThisFrame; // PS4 Cross (X) / Xbox A
            }
            // On-screen tablet gamepad.
            if (touch != null)
            {
                input += touch.Move;
                look += touch.ConsumeLook();
                run |= touch.Run;
                jump |= touch.ConsumeJump();
            }

            transform.Rotate(0,look.x,0);
            pitch = Mathf.Clamp(pitch-look.y,-80,80);
            head.localRotation = Quaternion.Euler(pitch,0,0);

            if (body.isGrounded && vertical < 0) vertical = -2;
            if (jump && body.isGrounded && settings.jumpHeight > 0) vertical = Mathf.Sqrt(2*settings.jumpHeight*-settings.gravity);
            vertical += settings.gravity*Time.deltaTime;
            input = Vector2.ClampMagnitude(input,1);
            float speed = settings.playerSpeed*(run ? settings.runMultiplier : 1);
            body.Move((transform.TransformDirection(new Vector3(input.x,0,input.y))*speed + Vector3.up*vertical)*Time.deltaTime);
        }
        static Vector2 Dead(Vector2 v) => v.magnitude < .15f ? Vector2.zero : v;
        static bool OverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        void OnDisable() => Unlock();
        void OnApplicationFocus(bool focus) { if (!focus) Unlock(); }
        static void Unlock() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
