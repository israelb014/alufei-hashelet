using UnityEngine;

namespace Alufei
{
    /// Calls into GameMain.java. Everything here is safe to call on a computer, where it does nothing.
    public static class Native
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaClass j;
        static AndroidJavaClass J => j ??= new AndroidJavaClass("com.ibfix.alufeihashelet.GameMain");
        static T Call<T>(string m, params object[] a) { try { return J.CallStatic<T>(m, a); } catch (System.Exception e) { Debug.LogWarning(m + ": " + e.Message); return default; } }
        static void Call(string m, params object[] a) { try { J.CallStatic(m, a); } catch (System.Exception e) { Debug.LogWarning(m + ": " + e.Message); } }
#endif

        /// 0 starting, 1 Hebrew voice ready, 2 no Hebrew voice on this phone.
        public static int SpeechState
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Call<int>("speechState");
#else
                return 2;
#endif
            }
        }

        public static void Speak(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Call("speak", text);
#endif
            LastSpoken = text;
        }

        public static string LastSpoken = "";

        public static bool Synth(string text, string path)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Call<bool>("synth", text, path);
#else
            return false;
#endif
        }

        public static void StopSpeaking()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Call("stopSpeaking");
#endif
        }

        public static bool Speaking
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Call<bool>("speaking");
#else
                return false;
#endif
            }
        }

        public static void OpenBluetoothSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Call("openBluetoothSettings");
#endif
        }

        public static bool CanInstall
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Call<bool>("canInstall");
#else
                return true;
#endif
            }
        }

        public static void OpenInstallPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Call("openInstallPermission");
#endif
        }

        public static void Install(string fileName)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Call("install", fileName);
#endif
        }

        public static int LastKeyCode
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Call<int>("lastKeyCode");
#else
                return -1;
#endif
            }
        }

        /// True when the app was started with this extra (adb shell am start ... --ez selftest true).
        public static bool IntentFlag(string key)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Call<bool>("intentFlag", key);
#else
            return false;
#endif
        }

        public static string RawDeviceName
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Call<string>("rawDeviceName") ?? "";
#else
                return "";
#endif
            }
        }
    }
}
