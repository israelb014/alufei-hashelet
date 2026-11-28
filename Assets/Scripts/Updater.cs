using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Alufei
{
    /// In-app updates: on launch, asks GitHub for the latest release. When it is newer, offers it, downloads the
    /// signed APK inside the app with a progress ring and hands it to the Android installer. The first time,
    /// guides the parent to allow installing from this app.
    public static class Updater
    {
        public const string Repo = "israelb014/alufei-hashelet";
        public const string FileName = "update.apk";
        public static bool Open => card != null;
        static UpdateCard card;

        [Serializable] class Asset { public string name; public string browser_download_url; public long size; }
        [Serializable] class Release { public string tag_name; public Asset[] assets; }

        public static void Check()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            App.I.StartCoroutine(Run());
#endif
        }

        static IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2);
            if (Application.internetReachability == NetworkReachability.NotReachable) yield break;
            using (var r = UnityWebRequest.Get("https://api.github.com/repos/" + Repo + "/releases/latest"))
            {
                r.SetRequestHeader("User-Agent", "alufei-hashelet-app");
                r.SetRequestHeader("Accept", "application/vnd.github+json");
                r.timeout = 10;
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) yield break;
                Release rel;
                try { rel = JsonUtility.FromJson<Release>(r.downloadHandler.text); } catch { yield break; }
                if (rel == null || !Newer(rel.tag_name, Application.version) || rel.assets == null) yield break;
                foreach (var a in rel.assets)
                    if (a.name.EndsWith(".apk"))
                    {
                        card = App.I.Card<UpdateCard>(c => { c.url = a.browser_download_url; c.version = rel.tag_name.TrimStart('v'); c.size = a.size; });
                        yield break;
                    }
            }
        }

        public static bool Newer(string tag, string current)
        {
            int[] P(string v)
            {
                var parts = v.TrimStart('v', 'V').Split('.');
                var n = new int[3];
                for (int i = 0; i < 3 && i < parts.Length; i++) int.TryParse(parts[i], out n[i]);
                return n;
            }
            var a = P(tag ?? ""); var b = P(current ?? "");
            for (int i = 0; i < 3; i++) if (a[i] != b[i]) return a[i] > b[i];
            return false;
        }

        public static void Closed() => card = null;
    }

    public class UpdateCard : Scr
    {
        public string url, version;
        public long size;
        public override bool NeedsPad => false;
        RectTransform box;
        UnityEngine.UI.Image ring;
        TMPro.TextMeshProUGUI pct;
        UnityWebRequest req;
        bool waitingPermission;

        public override void Build()
        {
            Ui.Fill(Ui.Img(r, null, new Color(0, 0, 0, .65f), Vector2.zero, Vector2.zero, true).rectTransform);
            Offer();
        }

        RectTransform NewBox(float h = 720)
        {
            if (box != null) Destroy(box.gameObject);
            box = Ui.Node(r, "box", Vector2.zero, new Vector2(1240, h));
            Ui.ShadowCard(box, Vector2.zero, new Vector2(1240, h), Ui.Navy2);
            Ui.Img(box, "card_outline", Color.white.A(.15f), Vector2.zero, new Vector2(1240, h));
            layer.buttons.Clear();
            layer.current = null;
            return box;
        }

        void Offer()
        {
            var b = NewBox(640);
            Ui.Img(b, "disc", Ui.Green, new Vector2(0, 210), new Vector2(150, 150));
            Ui.Icon(b, "ic_download", Color.white, new Vector2(0, 210), 90);
            Ui.Text(b, "יש גרסה חדשה!", 96, Ui.Cream, new Vector2(0, 60), new Vector2(1100, 130));
            Ui.Text(b, "גרסה " + version + ". כל הכוכבים והמדבקות נשארים.", 46, Ui.Cream.A(.8f), new Vector2(0, -40), new Vector2(1100, 70), TMPro.TextAlignmentOptions.Center, false);
            layer.first = Ui.Button(b, "לעדכן עכשיו", Ui.Green, new Vector2(250, -200), new Vector2(460, 130), Begin);
            Ui.Button(b, "אחר כך", Ui.Purple, new Vector2(-250, -200), new Vector2(420, 130), Back);
            Ui.PopIn(b, 0, .35f);
        }

        void Begin()
        {
            if (!Native.CanInstall) { Permission(); return; }
            Download();
        }

        void Permission()
        {
            waitingPermission = true;
            var b = NewBox(820);
            Ui.Text(b, "צריך לאשר את זה רק פעם אחת", 76, Ui.Cream, new Vector2(0, 300), new Vector2(1150, 110));
            string[] steps = {
                "1. לחצו על 'פתחו הגדרות' למטה.",
                "2. הדליקו את המתג 'אפשר מהמקור הזה'.",
                "3. חזרו למשחק עם כפתור החזרה של הטלפון.",
            };
            for (int i = 0; i < steps.Length; i++)
                Ui.Text(b, steps[i], 50, Ui.Cream.A(.9f), new Vector2(0, 160 - i * 95), new Vector2(1100, 80), TMPro.TextAlignmentOptions.Right, false);
            layer.first = Ui.Button(b, "פתחו הגדרות", Ui.Hex("#3D7BFF"), new Vector2(250, -290), new Vector2(460, 130), Native.OpenInstallPermission, "ic_gear", 56);
            Ui.Button(b, "אחר כך", Ui.Purple, new Vector2(-250, -290), new Vector2(420, 130), Back);
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && waitingPermission && Native.CanInstall) { waitingPermission = false; Download(); }
        }

        void Download()
        {
            waitingPermission = false;
            var b = NewBox(640);
            Ui.Text(b, "מורידים את הגרסה החדשה...", 70, Ui.Cream, new Vector2(0, 220), new Vector2(1100, 100));
            Ui.Img(b, "disc", Ui.Navy, new Vector2(0, -20), new Vector2(260, 260));
            ring = Ui.Ring(b, new Vector2(0, -20), 260, Ui.Green, Color.white.A(.15f));
            pct = Ui.Text(b, "0%", 64, Color.white, new Vector2(0, -16), new Vector2(220, 90));
            StartCoroutine(Get());
        }

        IEnumerator Get()
        {
            string path = Path.Combine(Application.temporaryCachePath, Updater.FileName);
            if (File.Exists(path)) File.Delete(path);
            req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET) { downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true } };
            req.SetRequestHeader("User-Agent", "alufei-hashelet-app");
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                float p = req.downloadProgress;
                if (size > 0 && req.downloadedBytes > 0) p = req.downloadedBytes / (float)size;
                ring.fillAmount = Mathf.Clamp01(p);
                pct.text = Mathf.RoundToInt(Mathf.Clamp01(p) * 100) + "%";
                yield return null;
            }
            bool ok = req.result == UnityWebRequest.Result.Success && File.Exists(path) && new FileInfo(path).Length > 1000000;
            req.Dispose(); req = null;
            if (!ok) { Failed(); yield break; }
            ring.fillAmount = 1; pct.text = "100%";
            Native.Install(Updater.FileName);
            var b = NewBox(560);
            Ui.Img(b, "disc", Ui.Green, new Vector2(0, 160), new Vector2(130, 130));
            Ui.Icon(b, "ic_check", Color.white, new Vector2(0, 160), 80);
            Ui.Text(b, "לחצו 'התקנה' בחלון שנפתח", 70, Ui.Cream, new Vector2(0, 10), new Vector2(1100, 100));
            layer.first = Ui.Button(b, "להתקין שוב", Ui.Green, new Vector2(230, -170), new Vector2(420, 120), () => Native.Install(Updater.FileName));
            Ui.Button(b, "סגירה", Ui.Purple, new Vector2(-230, -170), new Vector2(380, 120), Back);
        }

        void Failed()
        {
            var b = NewBox(560);
            Ui.Text(b, "ההורדה לא הצליחה", 80, Ui.Cream, new Vector2(0, 130), new Vector2(1100, 110));
            Ui.Text(b, "בדקו שיש אינטרנט ונסו שוב.", 50, Ui.Cream.A(.85f), new Vector2(0, 30), new Vector2(1100, 80), TMPro.TextAlignmentOptions.Center, false);
            layer.first = Ui.Button(b, "לנסות שוב", Ui.Green, new Vector2(230, -160), new Vector2(420, 120), Download);
            Ui.Button(b, "אחר כך", Ui.Purple, new Vector2(-230, -160), new Vector2(380, 120), Back);
        }

        public override void Back()
        {
            if (req != null) { req.Abort(); }
            Updater.Closed();
            App.I.Close(this);
        }

        void OnDestroy() => Updater.Closed();
    }
}
