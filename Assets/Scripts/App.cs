using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Alufei
{
    /// A screen or card of the app. Each one is built in code when shown and destroyed when left.
    public abstract class Scr : MonoBehaviour
    {
        public RectTransform r;
        public Layer layer;
        /// Screens that need the controller show the connect card by themselves when it disappears.
        public virtual bool NeedsPad => true;
        public virtual void Build() { }
        public virtual void Back() { }
    }

    [DefaultExecutionOrder(-100)]
    public class App : MonoBehaviour
    {
        public static App I;
        public RectTransform canvas, screens, overlay, safe;
        public Camera uiCam;
        public Scr current;
        public bool Busy;
        public float Width => canvas.rect.width;
        public const float Height = 1080;
        public static bool Testing;
        public static float Speed = 1;
        ConnectCard connectCard;
        float lostFor;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-selftest") >= 0 || Native.IntentFlag("selftest");
            if (Testing) Save.Folder = Application.temporaryCachePath;
            Save.Load();
            Ui.LoadFonts();

            // a camera that only clears to navy; 3D worlds add their own camera on top
            var camGo = new GameObject("UiCamera");
            uiCam = camGo.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = Ui.Navy;
            uiCam.cullingMask = 0;
            uiCam.depth = -10;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            Sound.Init(gameObject);

            var cgo = new GameObject("Canvas", typeof(RectTransform));
            var cv = cgo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            cgo.AddComponent<GraphicRaycaster>();
            canvas = (RectTransform)cgo.transform;
            screens = Ui.Fill(Ui.Node(canvas, "screens"));
            overlay = Ui.Fill(Ui.Node(canvas, "overlay"));
            Focus.Make(overlay);

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.move = null; module.submit = null; module.cancel = null;   // the controller is read by Focus
        }

        void Start()
        {
            Sound.Music("m_menu");
            if (Testing) { gameObject.AddComponent<SelfTest>(); return; }
            if (Native.IntentFlag("ttsdump")) StartCoroutine(Voice.Dump());
            Show<WhoScreen>();
            if (!Pad.Connected) OpenConnect(true);
            Updater.Check();
        }

        public T Show<T>(Action<T> setup = null) where T : Scr
        {
            // new screens build in the main scene, never in a stage scene that is about to unload
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(UnityEngine.SceneManagement.SceneManager.GetSceneAt(0));
            var old = current;
            var go = Ui.Fill(Ui.Node(screens, typeof(T).Name));
            go.gameObject.AddComponent<CanvasGroup>();
            var layer = go.gameObject.AddComponent<Layer>();
            var s = go.gameObject.AddComponent<T>();
            s.r = go; s.layer = layer;
            layer.back = s.Back;
            setup?.Invoke(s);
            s.Build();
            current = s;
            if (old != null) StartCoroutine(Swap(old, s));
            return s;
        }

        IEnumerator Swap(Scr old, Scr now)
        {
            Busy = true;
            var a = old.GetComponent<CanvasGroup>(); var b = now.GetComponent<CanvasGroup>();
            if (old.layer != null) old.layer.enabled = false;
            a.blocksRaycasts = false;
            float t = 0;
            while (t < 1)
            {
                t = Mathf.Min(1, t + Time.unscaledDeltaTime / .3f);
                if (a != null) a.alpha = 1 - t;
                b.alpha = t;
                now.r.localScale = Vector3.one * Mathf.Lerp(1.04f, 1, Ui.EaseOut(t));
                yield return null;
            }
            if (old != null) Destroy(old.gameObject);
            Busy = false;
        }

        /// A card above the current screen (pause, update, new profile). It has its own controller layer.
        public T Card<T>(Action<T> setup = null) where T : Scr
        {
            var go = Ui.Fill(Ui.Node(overlay, typeof(T).Name));
            go.gameObject.AddComponent<CanvasGroup>();
            var layer = go.gameObject.AddComponent<Layer>();
            var s = go.gameObject.AddComponent<T>();
            s.r = go; s.layer = layer;
            layer.back = s.Back;
            setup?.Invoke(s);
            s.Build();
            var g = go.GetComponent<CanvasGroup>();
            Ui.Tween(.25f, t => { if (g != null) g.alpha = t; });
            Focus.I.transform.SetAsLastSibling();
            return s;
        }

        public void Close(Scr card)
        {
            if (card == null) return;
            card.layer.enabled = false;
            var g = card.GetComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            Ui.Tween(.2f, t => { if (g != null) g.alpha = 1 - t; }, () => { if (card != null) Destroy(card.gameObject); });
        }

        public void OpenConnect(bool first)
        {
            if (connectCard != null) return;
            connectCard = Card<ConnectCard>(c => c.first = first);
        }

        public void ConnectClosed() => connectCard = null;

        /// The parent check screen must be reachable without a working controller, so it closes the connect card.
        public void OpenPadTest()
        {
            if (connectCard != null) { var c = connectCard; connectCard = null; Close(c); }
            Show<PadTestScreen>();
        }

        void Update()
        {
            Pad.Tick();
            Quality.Tick();
            Sound.Tick(Native.Speaking);
            // the controller can disappear at any moment: pause and ask for it, resume when it is back
            if (!Pad.Connected && current != null && current.NeedsPad && !Updater.Open && !AddProfileCard.Open)
            {
                lostFor += Time.unscaledDeltaTime;
                if (lostFor > .6f && connectCard == null) OpenConnect(false);
            }
            else lostFor = 0;
            Time.timeScale = connectCard != null || PauseCard.Open || Updater.Open ? 0 : Speed;
        }

        /// The Android Back key, sent by GameMain.java.
        public void OnSystemBack(string unused)
        {
            var top = Layer.Top;
            if (top != null && top.back != null) top.back();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Native.StopSpeaking();
                if (current is PlayScreen p) p.Pause();
            }
        }
    }
}
