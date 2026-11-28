using System.Collections.Generic;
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
            // tiling textures of the toy-tech floors repeat; the big background keeps its full width
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (file == "circuit" || file == "panel") { t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 8; }
            if (file.StartsWith("hub")) { t.mipmapEnabled = false; t.maxTextureSize = 4096; a.maxTextureSize = 4096; a.format = TextureImporterFormat.ASTC_6x6; }
            t.SetPlatformTextureSettings(a);
        }
    }

    /// The CC0 model packs: readable meshes (for static batching), no cameras or lights, legacy animation for the
    /// two animated character packs, glossy-plastic materials with instancing.
    public class ModelImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Resources/Models/")) return;
            var m = (ModelImporter)assetImporter;
            m.isReadable = true;
            m.generateSecondaryUV = true;   // lightmap coordinates for the baked scenes
            m.importCameras = false; m.importLights = false; m.importVisibility = false;
            m.meshCompression = ModelImporterMeshCompression.Medium;
            bool animated = assetPath.Contains("/quat/Character") || assetPath.Contains("/mini/character");
            m.animationType = animated ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            m.importAnimation = animated;
            m.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            if (assetPath.EndsWith("pad3d.fbx")) { m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; }
            // the robot and its car get their materials in code, by the first letter of each part's name
            if (assetPath.Contains("/robot/")) { m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; m.meshCompression = ModelImporterMeshCompression.Off; }
        }

        void OnPostprocessMaterial(Material mat)
        {
            if (!assetPath.StartsWith("Assets/Resources/Models/")) return;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", assetPath.Contains("/quat/") ? .45f : .55f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 1);
            mat.enableInstancing = true;
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/Resources/Sky/"))
            {
                var t = (TextureImporter)assetImporter;
                t.textureShape = TextureImporterShape.TextureCube;
                var st = new TextureImporterSettings();
                t.ReadTextureSettings(st);
                st.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                st.cubemapConvolution = TextureImporterCubemapConvolution.None;
                t.SetTextureSettings(st);
                t.maxTextureSize = 2048;
                t.mipmapEnabled = true;
                return;
            }
            if (!assetPath.StartsWith("Assets/Resources/Models/")) return;
            var ti = (TextureImporter)assetImporter;
            var a = ti.GetPlatformTextureSettings("Android");
            a.overridden = true; a.format = TextureImporterFormat.ASTC_6x6; a.maxTextureSize = 1024;
            ti.SetPlatformTextureSettings(a);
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
        public const string Version = "2.0.1";
        public const int VersionCode = 6;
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
            if (!data.rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion))
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, data);
                data.rendererFeatures.Add(ssao);
                var so2 = new SerializedObject(ssao);
                var st = so2.FindProperty("m_Settings");
                void F(string n, float v) { var p = st?.FindPropertyRelative(n); if (p != null) p.floatValue = v; }
                F("Intensity", 1.6f); F("Radius", .45f); F("DirectLightingStrength", .25f); F("Falloff", 60f);
                var sc = st?.FindPropertyRelative("SampleCount"); if (sc != null) sc.intValue = 1;   // medium
                var ds = st?.FindPropertyRelative("Downsample"); if (ds != null) ds.boolValue = true;
                so2.ApplyModifiedPropertiesWithoutUndo();
                var dso = new SerializedObject(data);
                var map = dso.FindProperty("m_RendererFeatureMap");
                AssetDatabase.SaveAssets();
                if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId))
                { map.InsertArrayElementAtIndex(map.arraySize); map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId; }
                dso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }
            urp.msaaSampleCount = 4;
            urp.supportsCameraDepthTexture = true;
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
            Make("SkyHDRI", "Skybox/Cubemap", m =>
            {
                m.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Resources/Sky/sky.hdr"));
                m.SetFloat("_Exposure", 1.0f); m.SetFloat("_Rotation", 120);
                m.SetColor("_Tint", new Color(.5f, .5f, .5f));
            });
            Make("LitTrans", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
                m.SetFloat("_Smoothness", .96f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/circuit.png"));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Make("LitEmitMap", "Universal Render Pipeline/Lit", m =>
            {
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white);
                m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/circuit.png"));
            });
            Make("TechSky", "Skybox/Cubemap", m =>
            {
                m.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/Resources/Sky/techsky.hdr"));
                m.SetFloat("_Exposure", 1.0f); m.SetFloat("_Rotation", 0);
                m.SetColor("_Tint", new Color(.5f, .5f, .5f));
            });
            Make("PadPlastic", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Smoothness", .93f); m.SetFloat("_Metallic", 0);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Make("PadSkin", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Smoothness", .62f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            Make("Balloon", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Smoothness", .93f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });

            // global volume: soft bloom only
            string volPath = Settings + "/Volume.asset";
            AssetDatabase.DeleteAsset(volPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, volPath);
            {
                // the warm, vivid toy look: bloom on glowing things, neutral tonemapping with richer colour,
                // a soft vignette and a gentle blur on the far background
                var bloom = profile.Add<Bloom>(true);
                bloom.intensity.Override(1.15f); bloom.threshold.Override(.9f); bloom.scatter.Override(.72f); bloom.highQualityFiltering.Override(true);
                var tm = profile.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
                var ca = profile.Add<ColorAdjustments>(true);
                ca.saturation.Override(18f); ca.contrast.Override(16f); ca.postExposure.Override(.05f);
                var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(-4f);
                var vg = profile.Add<Vignette>(true); vg.intensity.Override(.3f); vg.smoothness.Override(.5f);
                var dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(28f); dof.gaussianEnd.Override(95f); dof.gaussianMaxRadius.Override(1.2f); dof.highQualitySampling.Override(false);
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

        public static void ComposeWorlds() => WorldComposer.ComposeWorlds();

        /// Renders a composed stage scene from a given point (for checking the look without a build).
        /// -scene W22 -cam x,y,z -look x,y,z -out file.png
        public static void Snap()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string n) { int k = Array.IndexOf(args, n); return k >= 0 ? args[k + 1] : null; }
            Vector3 V(string s) { var p = s.Split(','); return new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2])); }
            EditorSceneManager.OpenScene("Assets/Worlds/" + Arg("-scene") + ".unity");
            if (Arg("-probe") != null)
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == Arg("-probe"))
                    {
                        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                            Debug.Log("PROBE " + r.name + " active=" + r.gameObject.activeInHierarchy + " en=" + r.enabled + " b=" + r.bounds + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null") + " mesh=" + (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "-") + " verts=" + (r.GetComponent<MeshFilter>()?.sharedMesh?.vertexCount ?? -1));
                        break;
                    }
            var go = new GameObject("snapCam");
            var cam = go.AddComponent<Camera>();
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.fieldOfView = 60; cam.farClipPlane = 400;
            if (Array.IndexOf(args, "-nolod") >= 0) foreach (var l in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) l.enabled = false;
            go.transform.position = V(Arg("-cam"));
            go.transform.LookAt(V(Arg("-look")));
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Settings + "/Volume.asset");
            var vol = new GameObject("vol").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes(Arg("-out"), tex.EncodeToPNG());
            Debug.Log("SHOT " + Arg("-out"));
        }
        public static void ComposeOne() => WorldComposer.ComposeOne();

        /// Prints the size, renderers and animation clips of a few models (a debugging aid).
        public static void ProbeModels()
        {
            foreach (var path in new[] { "quat/Character", "car/vehicle-suv", "mini/character-male-a", "quat/Star", "plat/flowers" })
            {
                var go = (GameObject)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Models/" + path));
                var sb = new System.Text.StringBuilder("PROBE " + path + " rot=" + go.transform.rotation.eulerAngles + " scale=" + go.transform.localScale);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) sb.Append(" | ").Append(r.GetType().Name).Append(' ').Append(r.name).Append(" b=").Append(r.bounds.size).Append(" c=").Append(r.bounds.center).Append(" mat=").Append(r.sharedMaterial ? r.sharedMaterial.shader.name : "none");
                var an = go.GetComponentInChildren<Animation>();
                if (an != null) foreach (AnimationState st in an) sb.Append(" clip=").Append(st.name);
                Debug.Log(sb.ToString());
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// A computer build for the self-test and screenshots; never published.
        public static void BuildLinuxTest() => Build("Builds/test-linux/Alufei.x86_64", BuildTarget.StandaloneLinux64);

        static bool Build(string path, BuildTarget target)
        {
            PlayerSettings.bundleVersion = Version;
            // the main scene plus every composed stage scene
            var scenes = new List<string> { Scene };
            foreach (var sc in EditorBuildSettings.scenes) if (sc.enabled && sc.path != Scene && File.Exists(sc.path)) scenes.Add(sc.path);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes.ToArray(), locationPathName = path, target = target, options = BuildOptions.None });
            Debug.Log("BUILD scenes=" + scenes.Count);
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
