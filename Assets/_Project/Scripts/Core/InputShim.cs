using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MutuallyAssured
{
    public enum K { W, A, S, D, Space, Shift, C, E, F, Q, R, One, Two, Three, Tab, Escape, Enter }

    /// <summary>
    /// Works with either the new Input System or the legacy Input Manager, whichever
    /// "Active Input Handling" is set to, so the project compiles and runs either way.
    /// </summary>
    public static class InputShim
    {
#if ENABLE_INPUT_SYSTEM
        private static Key Map(K k)
        {
            switch (k)
            {
                case K.W: return Key.W;
                case K.A: return Key.A;
                case K.S: return Key.S;
                case K.D: return Key.D;
                case K.Space: return Key.Space;
                case K.Shift: return Key.LeftShift;
                case K.C: return Key.C;
                case K.E: return Key.E;
                case K.F: return Key.F;
                case K.Q: return Key.Q;
                case K.R: return Key.R;
                case K.One: return Key.Digit1;
                case K.Two: return Key.Digit2;
                case K.Three: return Key.Digit3;
                case K.Tab: return Key.Tab;
                case K.Escape: return Key.Escape;
                default: return Key.Enter;
            }
        }

        public static bool Held(K k) => Keyboard.current != null && Keyboard.current[Map(k)].isPressed;
        public static bool Down(K k) => Keyboard.current != null && Keyboard.current[Map(k)].wasPressedThisFrame;
        public static bool Up(K k) => Keyboard.current != null && Keyboard.current[Map(k)].wasReleasedThisFrame;
        public static bool MouseHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool MouseDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool MouseUp => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
        public static bool RightMouseHeld => Mouse.current != null && Mouse.current.rightButton.isPressed;
        /// <summary>Mouse movement this frame, roughly in "legacy axis" units.</summary>
        public static Vector2 Look => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f : Vector2.zero;
#else
        private static KeyCode Map(K k)
        {
            switch (k)
            {
                case K.W: return KeyCode.W;
                case K.A: return KeyCode.A;
                case K.S: return KeyCode.S;
                case K.D: return KeyCode.D;
                case K.Space: return KeyCode.Space;
                case K.Shift: return KeyCode.LeftShift;
                case K.C: return KeyCode.C;
                case K.E: return KeyCode.E;
                case K.F: return KeyCode.F;
                case K.Q: return KeyCode.Q;
                case K.R: return KeyCode.R;
                case K.One: return KeyCode.Alpha1;
                case K.Two: return KeyCode.Alpha2;
                case K.Three: return KeyCode.Alpha3;
                case K.Tab: return KeyCode.Tab;
                case K.Escape: return KeyCode.Escape;
                default: return KeyCode.Return;
            }
        }

        public static bool Held(K k) => Input.GetKey(Map(k));
        public static bool Down(K k) => Input.GetKeyDown(Map(k));
        public static bool Up(K k) => Input.GetKeyUp(Map(k));
        public static bool MouseHeld => Input.GetMouseButton(0);
        public static bool MouseDown => Input.GetMouseButtonDown(0);
        public static bool MouseUp => Input.GetMouseButtonUp(0);
        public static bool RightMouseHeld => Input.GetMouseButton(1);
        public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif

        public static Vector2 Move
        {
            get
            {
                float x = (Held(K.D) ? 1f : 0f) - (Held(K.A) ? 1f : 0f);
                float y = (Held(K.W) ? 1f : 0f) - (Held(K.S) ? 1f : 0f);
                Vector2 v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }
    }
}
