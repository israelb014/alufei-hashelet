using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Alufei
{
    /// One reading of the controller. Sticks are -1..1 with y up, triggers 0..1.
    public struct PadState
    {
        public Vector2 ls, rs, dpad;
        /// The sticks exactly as the controller reports them (only a tiny noise floor), for the mirror gamepad.
        public Vector2 lsRaw, rsRaw;
        public float l2, r2;
        public bool south, east, north, west, l1, r1, l3, r3, options, create, home, touchpad;

        public bool AnyButton => south || east || north || west || l1 || r1 || l3 || r3 || options || create || home || touchpad || dpad.sqrMagnitude > .25f;
    }

    /// Every part of the controller the game can point at.
    [Flags]
    public enum Part
    {
        None = 0, LS = 1, RS = 2, L2 = 4, R2 = 8, L1 = 16, R1 = 32, South = 64, East = 128, North = 256, West = 512,
        Dpad = 1024, Options = 2048, Create = 4096, Home = 8192, Touchpad = 16384,
    }

    /// The controller, read once per frame in Update. Works whether Android delivers the DualSense triggers as
    /// trigger axes, as brake/gas, as generic axes resting at -1, or only as digital buttons: on Android the raw
    /// state recorded by GameMain.java is the main source, and the Input System gamepad fills in everything else.
    public static class Pad
    {
        public const float Dead = .2f, TriggerOn = .3f;

        public static PadState Now, Prev;
        public static bool Connected { get; private set; }
        public static string Name { get; private set; } = "";
        /// Set by the self-test bot: replaces the real controller completely.
        public static PadState? Virtual;
        public static bool VirtualConnected = true;
        /// Raw Android state of the last frame, for the parent check screen.
        public static float[] Raw;
        public static string RightStickSource = "", TriggerSource = "";

        // Android axis numbers (MotionEvent.AXIS_*)
        public const int AX = 0, AY = 1, AZ = 11, ARX = 12, ARY = 13, ARZ = 14, HATX = 15, HATY = 16, LTRIG = 17, RTRIG = 18, GAS = 22, BRAKE = 23;
        const int AXES = 48;

        static float connectPoll = -1;
        static bool javaConnected;
        static string javaNames = "";
        static readonly float[] restLow = new float[AXES];      // how often the axis sat near -1
        static readonly float[] restZero = new float[AXES];     // how often it sat near 0
        static readonly bool[] moved = new bool[AXES];

        public static void Tick()
        {
            Prev = Now;
            if (Virtual.HasValue)
            {
                Now = Virtual.Value;
                if (Now.lsRaw == Vector2.zero) Now.lsRaw = Now.ls;
                if (Now.rsRaw == Vector2.zero) Now.rsRaw = Now.rs;
                Connected = VirtualConnected;
                Name = "bot";
                return;
            }
            var s = new PadState();
            bool any = false;

            // Input System gamepad (desktop, editor, and on Android whatever it maps)
            Gamepad g = Gamepad.current;
            foreach (var gp in Gamepad.all) if (gp.wasUpdatedThisFrame) { g = gp; break; }
            if (g != null)
            {
                any = true;
                Name = g.displayName;
                s.lsRaw = Noise(g.leftStick.ReadValue()); s.rsRaw = Noise(g.rightStick.ReadValue());
                s.ls = DeadZone(g.leftStick.ReadValue());
                s.rs = DeadZone(g.rightStick.ReadValue());
                s.dpad = g.dpad.ReadValue();
                s.l2 = g.leftTrigger.ReadValue();
                s.r2 = g.rightTrigger.ReadValue();
                s.south = g.buttonSouth.isPressed; s.east = g.buttonEast.isPressed; s.north = g.buttonNorth.isPressed; s.west = g.buttonWest.isPressed;
                s.l1 = g.leftShoulder.isPressed; s.r1 = g.rightShoulder.isPressed;
                s.l3 = g.leftStickButton.isPressed; s.r3 = g.rightStickButton.isPressed;
                s.options = g.startButton.isPressed; s.create = g.selectButton.isPressed;
                var home = g.TryGetChildControl<ButtonControl>("systemButton") ?? g.TryGetChildControl<ButtonControl>("homeButton");
                if (home != null) s.home = home.isPressed;
                var touch = g.TryGetChildControl<ButtonControl>("touchpadButton");
                if (touch != null) s.touchpad = touch.isPressed;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            ReadAndroid(ref s, ref any);
#endif
#if UNITY_EDITOR || UNITY_STANDALONE
            Keys(ref s, ref any);
#endif
            if (s.lsRaw == Vector2.zero && s.ls != Vector2.zero) s.lsRaw = s.ls;
            if (s.rsRaw == Vector2.zero && s.rs != Vector2.zero) s.rsRaw = s.rs;
            Now = s;
            Connected = any;
        }

        static Vector2 DeadZone(Vector2 v)
        {
            float m = v.magnitude;
            if (m < Dead) return Vector2.zero;
            return v / m * Mathf.Min(1, (m - Dead) / (1 - Dead));
        }

        static float Clean(float v) => float.IsNaN(v) ? 0 : v;
        static Vector2 Noise(Vector2 v) => v.sqrMagnitude < .04f * .04f ? Vector2.zero : Vector2.ClampMagnitude(v, 1);

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaClass java;
        static bool rawKeys;

        static void ReadAndroid(ref PadState s, ref bool any)
        {
            try
            {
                java ??= new AndroidJavaClass("com.ibfix.alufeihashelet.GameMain");
                if (Time.unscaledTime >= connectPoll)
                {
                    connectPoll = Time.unscaledTime + .5f;
                    javaNames = java.CallStatic<string>("controllers") ?? "";
                    javaConnected = javaNames.Length > 0;
                }
                if (javaConnected) { any = true; if (string.IsNullOrEmpty(Name) || Gamepad.all.Count == 0) Name = javaNames; }
                var r = java.CallStatic<float[]>("rawState");
                if (r == null) return;
                Raw = r;
                bool motion = r[r.Length - 1] > .5f;
                bool K(int code) => r[AXES + code] > .5f;
                if (!rawKeys) for (int c = 0; c < 320; c++) if (K(c)) { rawKeys = true; break; }
                if (rawKeys)
                {
                    // Android's own key codes are the truth; a layout guessed by the Input System might swap buttons
                    s.south = s.east = s.west = s.north = s.l1 = s.r1 = s.l3 = s.r3 = s.options = s.create = false;
                    s.dpad = Vector2.zero;
                }

                // keys: the Android key codes for a gamepad are the same on every phone
                s.south |= K(96); s.east |= K(97); s.west |= K(99); s.north |= K(100);
                s.l1 |= K(102); s.r1 |= K(103); s.l3 |= K(106); s.r3 |= K(107);
                s.options |= K(108); s.create |= K(109); s.home |= K(110);
                bool touch = K(98) || K(101);
                for (int c = 188; c <= 203; c++) touch |= K(c);
                s.touchpad |= touch;
                var d = new Vector2((K(22) ? 1 : 0) - (K(21) ? 1 : 0), (K(19) ? 1 : 0) - (K(20) ? 1 : 0));
                if (d != Vector2.zero) s.dpad = d;
                if (!motion)
                {
                    if (K(104)) s.l2 = Mathf.Max(s.l2, 1);
                    if (K(105)) s.r2 = Mathf.Max(s.r2, 1);
                    return;
                }

                for (int a = 0; a < AXES; a++)
                {
                    float v = r[a];
                    if (float.IsNaN(v)) continue;
                    if (v < -.92f) restLow[a] += Time.unscaledDeltaTime;
                    else if (Mathf.Abs(v) < .08f) restZero[a] += Time.unscaledDeltaTime;
                    else moved[a] = true;
                }
                bool TriggerLike(int a) => !float.IsNaN(r[a]) && restLow[a] > restZero[a] + .5f;

                // left stick and hat
                // Android reports Y growing downwards: up on the stick is negative, so flip it once here
                s.lsRaw = Noise(new Vector2(Clean(r[AX]), -Clean(r[AY])));
                s.ls = DeadZone(s.lsRaw);
                var hat = new Vector2(Clean(r[HATX]), -Clean(r[HATY]));
                if (hat.sqrMagnitude > .25f) s.dpad = new Vector2(Mathf.Round(hat.x), Mathf.Round(hat.y));

                // right stick: Z/RZ on Android 12+ (and most pads); generic HID pads use RX/RY instead
                bool zIsStick = !TriggerLike(AZ) && !TriggerLike(ARZ) && !float.IsNaN(r[AZ]);
                if (zIsStick) { s.rsRaw = Noise(new Vector2(Clean(r[AZ]), -Clean(r[ARZ]))); s.rs = DeadZone(s.rsRaw); RightStickSource = "Z/RZ"; }
                else if (!TriggerLike(ARX) && !float.IsNaN(r[ARX])) { s.rsRaw = Noise(new Vector2(Clean(r[ARX]), -Clean(r[ARY]))); s.rs = DeadZone(s.rsRaw); RightStickSource = "RX/RY"; }

                // triggers: dedicated axes first, then axes resting at -1, then the digital buttons
                float l = Mathf.Max(Clean(r[LTRIG]), Clean(r[BRAKE]));
                float rr = Mathf.Max(Clean(r[RTRIG]), Clean(r[GAS]));
                TriggerSource = "LTRIGGER/RTRIGGER";
                if (!moved[LTRIG] && !moved[BRAKE] && !moved[RTRIG] && !moved[GAS])
                {
                    if (zIsStick && (TriggerLike(ARX) || TriggerLike(ARY)))
                    { l = (Clean(r[ARX]) + 1) / 2; rr = (Clean(r[ARY]) + 1) / 2; TriggerSource = "RX/RY"; }
                    else if (!zIsStick && (TriggerLike(AZ) || TriggerLike(ARZ)))
                    { l = (Clean(r[AZ]) + 1) / 2; rr = (Clean(r[ARZ]) + 1) / 2; TriggerSource = "Z/RZ"; }
                }
                if (l < .05f && K(104)) { l = 1; TriggerSource += "+digital"; }
                if (rr < .05f && K(105)) { rr = 1; TriggerSource += "+digital"; }
                s.l2 = Mathf.Clamp01(l);
                s.r2 = Mathf.Clamp01(rr);
            }
            catch (Exception e)
            {
                Debug.LogWarning("raw pad: " + e.Message);
            }
        }
#endif

#if UNITY_EDITOR || UNITY_STANDALONE
        /// Keyboard stands in for a controller when trying the game on a computer: WASD, arrows, space, shift.
        static void Keys(ref PadState s, ref bool any)
        {
            var k = Keyboard.current;
            if (k == null) return;
            any = true;
            Vector2 Axis(KeyControl l, KeyControl r, KeyControl d, KeyControl u) => new Vector2((r.isPressed ? 1 : 0) - (l.isPressed ? 1 : 0), (u.isPressed ? 1 : 0) - (d.isPressed ? 1 : 0));
            var ls = Axis(k.aKey, k.dKey, k.sKey, k.wKey);
            if (ls != Vector2.zero) s.ls = ls.normalized;
            var rs = Axis(k.leftArrowKey, k.rightArrowKey, k.downArrowKey, k.upArrowKey);
            if (rs != Vector2.zero) s.rs = rs.normalized;
            if (k.spaceKey.isPressed) s.r2 = 1;
            if (k.leftShiftKey.isPressed) s.l2 = 1;
            s.south |= k.enterKey.isPressed || k.jKey.isPressed;
            s.east |= k.backspaceKey.isPressed || k.kKey.isPressed;
            s.north |= k.iKey.isPressed; s.west |= k.uKey.isPressed;
            s.options |= k.escapeKey.isPressed || k.pKey.isPressed;
            s.touchpad |= k.tKey.isPressed;
        }
#endif

        // ---------------------------------------------------------------- edges
        public static bool Down(Func<PadState, bool> f) => f(Now) && !f(Prev);
        public static bool SouthDown => Now.south && !Prev.south;
        public static bool EastDown => Now.east && !Prev.east;
        public static bool OptionsDown => Now.options && !Prev.options;
        public static bool R2Down => Now.r2 >= TriggerOn && Prev.r2 < TriggerOn;
        public static bool L2Down => Now.l2 >= TriggerOn && Prev.l2 < TriggerOn;

        /// True while this part is being used.
        public static bool Using(Part p, PadState s)
        {
            switch (p)
            {
                case Part.LS: return s.ls.sqrMagnitude > .01f || s.l3;
                case Part.RS: return s.rs.sqrMagnitude > .01f || s.r3;
                case Part.L2: return s.l2 >= TriggerOn;
                case Part.R2: return s.r2 >= TriggerOn;
                case Part.L1: return s.l1;
                case Part.R1: return s.r1;
                case Part.South: return s.south;
                case Part.East: return s.east;
                case Part.North: return s.north;
                case Part.West: return s.west;
                case Part.Dpad: return s.dpad.sqrMagnitude > .25f;
                case Part.Options: return s.options;
                case Part.Create: return s.create;
                case Part.Home: return s.home;
                case Part.Touchpad: return s.touchpad;
            }
            return false;
        }

        // ---------------------------------------------------------------- menu navigation
        static float nextRepeat;
        static Vector2Int held;

        /// One step per push of the left stick or d-pad, repeating while held.
        public static Vector2Int MenuMove()
        {
            var v = Now.ls + Now.dpad;
            var d = new Vector2Int(Mathf.Abs(v.x) > .5f ? (int)Mathf.Sign(v.x) : 0, Mathf.Abs(v.y) > .5f ? (int)Mathf.Sign(v.y) : 0);
            if (Mathf.Abs(v.x) > .5f && Mathf.Abs(v.y) > .5f) { if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) d.y = 0; else d.x = 0; }
            float now = Time.unscaledTime;
            if (d != held) { held = d; nextRepeat = now + .4f; return d; }
            if (d != Vector2Int.zero && now >= nextRepeat) { nextRepeat = now + .18f; return d; }
            return Vector2Int.zero;
        }
    }
}
