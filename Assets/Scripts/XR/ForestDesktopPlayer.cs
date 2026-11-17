using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace ICX8.Forest
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ForestDesktopPlayer : MonoBehaviour
    {
        public ExperienceSettings settings;
        public Transform head;
        CharacterController body;
        float pitch, vertical;
        void Awake() => body = GetComponent<CharacterController>();
        void Update()
        {
            if (settings == null || head == null || XRSettings.isDeviceActive) return;
            var k = Keyboard.current; var m = Mouse.current;
            if (k == null || m == null) return;
            if (k.escapeKey.wasPressedThisFrame) Unlock();
            if (m.leftButton.wasPressedThisFrame && Application.isFocused)
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            var input = Vector2.zero;
            if (Cursor.lockState == CursorLockMode.Locked && Application.isFocused)
            {
                var look = m.delta.ReadValue()*settings.mouseSensitivity;
                transform.Rotate(0,look.x,0);
                pitch = Mathf.Clamp(pitch-look.y,-80,80);
                head.localRotation = Quaternion.Euler(pitch,0,0);
                input = new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0)-(k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0),
                    (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0)-(k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0));
            }
            if (body.isGrounded && vertical < 0) vertical = -2;
            vertical += settings.gravity*Time.deltaTime;
            input = Vector2.ClampMagnitude(input,1);
            body.Move((transform.TransformDirection(new Vector3(input.x,0,input.y))*settings.playerSpeed + Vector3.up*vertical)*Time.deltaTime);
        }
        void OnDisable() => Unlock();
        void OnApplicationFocus(bool focus) { if (!focus) Unlock(); }
        static void Unlock() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
