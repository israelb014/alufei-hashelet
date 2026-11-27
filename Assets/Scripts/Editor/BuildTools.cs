using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Alufei.EditorTools
{
    public class ArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/") && !assetPath.StartsWith("Assets/Icons/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.alphaIsTransparency = true;
            t.mipmapEnabled = assetPath.StartsWith("Assets/Resources/Art/");
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.isReadable = assetPath.StartsWith("Assets/Icons/");
            var a = t.GetPlatformTextureSettings("Android");
            a.overridden = true; a.format = TextureImporterFormat.ASTC_4x4; a.maxTextureSize = 2048;
            t.SetPlatformTextureSettings(a);
        }
    }

    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter;
            bool music = Path.GetFileName(assetPath).StartsWith("m_");
            var s = a.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .6f;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            a.defaultSampleSettings = s;
            a.forceToMono = !music;
        }
    }

    public static class BuildTools
    {
        public const string Version = "1.0.0";
        public const int VersionCode = 1;
        const string Scene = "Assets/Scenes/Main.unity", Settings = "Assets/Settings", Mats = "Assets/Resources/Materials";
        public const string Keystore = "/home/ib/.android/alufei-hashelet.keystore";

        /// Creates the render pipeline, materials, TextMesh Pro resources, the scene and the player settings.
        public static void Setup()
        {
            Directory.CreateDirectory(Settings); Directory.CreateDirectory(Mats); Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();

            // TextMesh Pro resources are unpacked into Assets/TextMesh Pro by tools/setup.sh (batch mode cannot import packages)
            if (!Directory.Exists("Assets/TextMesh Pro")) throw new Exception("Run tools/setup.sh first: TextMesh Pro resources are missing");

            // URP with the universal (3D) renderer: soft shadows, 4x MSAA, a little bloom for the glowing stars
            string rendererPath = Settings + "/Renderer.asset", urpPath = Settings + "/URP.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, rendererPath);
                var pp = ScriptableObject.CreateInstance<PostProcessData>();
                var defaultPp = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                data.postProcessData = defaultPp;
                EditorUtility.SetDirty(data);
            }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(urp, urpPath);
            }
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 55;
            urp.shadowCascadeCount = 2;
            urp.supportsHDR = true;
            urp.renderScale = 1;
            var so = new SerializedObject(urp);
            void SetB(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            void SetI(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            SetB("m_MainLightShadowsSupported", true);
            SetB("m_SoftShadowsSupported", true);
            SetI("m_MainLightShadowmapResolution", 2048);
            SetB("m_AdditionalLightShadowsSupported", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }

            // materials that the code clones at runtime (kept here so their shader variants are in the build)
            Material Make(string name, string shader, Action<Material> setup = null)
            {
                string path = Mats + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
                setup?.Invoke(m);
                EditorUtility.SetDirty(m);
                return m;
            }
            Make("Lit", "Universal Render Pipeline/Lit", m => { m.SetFloat("_Smoothness", .35f); });
            Make("LitEmit", "Universal Render Pipeline/Lit", m => { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; });
            Make("Unlit", "Universal Render Pipeline/Unlit");
            Make("UnlitTransparent", "Universal Render Pipeline/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/glow.png"));
            });
            Make("Particle", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/confetti.png"));
            });
            Make("Sky", "Skybox/Procedural", m => { m.SetFloat("_SunSize", .03f); m.SetFloat("_AtmosphereThickness", .8f); m.SetFloat("_Exposure", 1.25f); });

            // global volume: soft bloom only
            string volPath = Settings + "/Volume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, volPath);
                var bloom = profile.Add<Bloom>(true);
                bloom.intensity.Override(.45f); bloom.threshold.Override(1f); bloom.scatter.Override(.6f);
                foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("App").AddComponent<App>();
            var vol = new GameObject("Volume").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
            EditorSceneManager.SaveScene(scene, Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };

            PlayerSettings.productName = "אלופי השלט";
            PlayerSettings.companyName = "ibfix";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.runInBackground = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(.06f, .086f, .19f);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // the runtime font assets need the SDF shaders even though no material in a scene uses them yet
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var list = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in new[] { "TextMeshPro/Mobile/Distance Field", "TextMeshPro/Distance Field" })
            {
                var sh = Shader.Find(name);
                if (sh == null) throw new Exception("Missing shader " + name);
                bool has = false;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (!has) { list.InsertArrayElementAtIndex(list.arraySize); list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh; }
            }
            gs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("SETUP OK");
        }

        /// A computer build for the self-test and screenshots; never published.
        public static void BuildLinuxTest() => Build("Builds/test-linux/Alufei.x86_64", BuildTarget.StandaloneLinux64);

        static bool Build(string path, BuildTarget target)
        {
            PlayerSettings.bundleVersion = Version;
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = path, target = target, options = BuildOptions.None });
            Debug.Log("BUILD " + r.summary.result + " size=" + r.summary.totalSize + " errors=" + r.summary.totalErrors);
            if (r.summary.result != BuildResult.Succeeded) { EditorApplication.Exit(1); return false; }
            return true;
        }

#if UNITY_ANDROID
        /// Unity writes these into the manifest with no setting to change them (the patch is the one Kfitsa Gdola uses).
        class AndroidManifestFix : UnityEditor.Android.IPostGenerateGradleAndroidProject
        {
            public int callbackOrder => 0;

            public void OnPostGenerateGradleAndroidProject(string path)
            {
                string file = Path.Combine(path, "src/main/AndroidManifest.xml");
                string xml = File.ReadAllText(file);
                string Need(string text, string from, string to)
                {
                    if (text.Contains(to)) return text;   // an incremental build keeps the patched file
                    if (!text.Contains(from)) throw new BuildFailedException("Manifest has no " + from);
                    return text.Replace(from, to);
                }
                // Predictive back would close the app without ever telling it
                xml = Need(xml, "android:enableOnBackInvokedCallback=\"true\"", "android:enableOnBackInvokedCallback=\"false\"");
                xml = Need(xml, "android:name=\"com.unity3d.player.UnityPlayerGameActivity\"", "android:name=\"com.ibfix.alufeihashelet.GameMain\"");
                xml = Need(xml, "android:name=\"unity.run-without-focus\" android:value=\"true\"", "android:name=\"unity.run-without-focus\" android:value=\"false\"");
                string extra =
                    (xml.Contains("android.permission.INTERNET") ? "" : "<uses-permission android:name=\"android.permission.INTERNET\" />\n  ") +
                    "<uses-permission android:name=\"android.permission.REQUEST_INSTALL_PACKAGES\" />\n" +
                    "  <uses-feature android:name=\"android.hardware.gamepad\" android:required=\"false\" />\n" +
                    "  <uses-feature android:name=\"android.hardware.touchscreen\" android:required=\"false\" />\n" +
                    // Android 11+ hides other apps: without this the text to speech engine cannot be found
                    "  <queries><intent><action android:name=\"android.intent.action.TTS_SERVICE\" /></intent></queries>\n  ";
                if (!xml.Contains("REQUEST_INSTALL_PACKAGES")) xml = xml.Replace("<application", extra + "<application");
                string provider = "<provider android:name=\"com.ibfix.alufeihashelet.ApkProvider\" android:authorities=\"com.ibfix.alufeihashelet.apk\" android:exported=\"false\" android:grantUriPermissions=\"true\" />\n    ";
                if (!xml.Contains("ApkProvider")) xml = xml.Replace("</application>", provider + "</application>");
                File.WriteAllText(file, xml);
            }
        }

        /// Run with -buildTarget Android. The keystore password comes only from the environment, see tools/build_android.sh.
        public static void BuildAndroid()
        {
            var id = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(id, "com.ibfix.alufeihashelet");
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.SetScriptingBackend(id, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(id, ManagedStrippingLevel.Minimal);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Android 12 brought native DualSense support
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel31;
            // 34 keeps the Back key reaching the game: from 36 the system takes it over for predictive back
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            EditorUserBuildSettings.buildAppBundle = false;
            SetIcons(id);

            string pass = Environment.GetEnvironmentVariable("ALUFEI_KEYSTORE_PASS");
            if (string.IsNullOrEmpty(pass)) { Debug.LogError("ALUFEI_KEYSTORE_PASS is not set"); EditorApplication.Exit(1); return; }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Keystore;
            PlayerSettings.Android.keyaliasName = "alufeihashelet";
            PlayerSettings.Android.keystorePass = pass;
            PlayerSettings.Android.keyaliasPass = pass;
            Directory.CreateDirectory("Builds/android");
            AssetDatabase.SaveAssets();
            Build("Builds/android/alufei-hashelet.apk", BuildTarget.Android);
            PlayerSettings.Android.keystorePass = ""; PlayerSettings.Android.keyaliasPass = "";
            AssetDatabase.SaveAssets();
        }

        static void SetIcons(NamedBuildTarget id)
        {
            Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/" + name + ".png");
            var adaptive = PlayerSettings.GetPlatformIcons(id, UnityEditor.Android.AndroidPlatformIconKind.Adaptive);
            foreach (var i in adaptive) i.SetTextures(Load("icon_bg"), Load("icon_fg"));
            PlayerSettings.SetPlatformIcons(id, UnityEditor.Android.AndroidPlatformIconKind.Adaptive, adaptive);
        }
#endif
    }
}
