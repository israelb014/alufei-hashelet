using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Alufei.EditorTools
{
    /// Builds every stage as a real, saved Unity scene: the static layout placed from the CC0 prefabs, the markers
    /// the gameplay reads (StageData), light probes, a baked reflection probe and baked lightmaps.
    /// Run: tools/run.sh Compose ComposeWorlds   (or ComposeOne with -stage t,i)
    public static class WorldComposer
    {
        const string Dir = "Assets/Worlds", Gen = "Assets/Worlds/Gen";

        public static string SceneName(int track, int index) => "W" + track + index;

        public static void ComposeWorlds()
        {
            var t0 = DateTime.Now;
            // every scene is made again: start from an empty folder of generated assets (no leftovers of old runs)
            AssetDatabase.DeleteAsset(Gen);
            for (int t = 0; t < 3; t++) for (int i = 0; i < 8; i++) Compose(t, i, true);
            RegisterScenes();
            Debug.Log("COMPOSE OK in " + (DateTime.Now - t0).TotalMinutes.ToString("0.0") + " min");
        }

        /// -stage 1,4 composes one stage (for trying a change).
        public static void ComposeOne()
        {
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-stage");
            var p = args[k + 1].Split(',');
            bool bake = Array.IndexOf(args, "-nobake") < 0;
            Compose(int.Parse(p[0]), int.Parse(p[1]), bake);
            RegisterScenes();
            Debug.Log("COMPOSE OK");
        }

        static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
            for (int t = 0; t < 3; t++) for (int i = 0; i < 8; i++)
                {
                    string path = Dir + "/" + SceneName(t, i) + ".unity";
                    if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
                }
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void Compose(int track, int index, bool bake)
        {
            Directory.CreateDirectory(Dir); Directory.CreateDirectory(Gen);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Layout");
            var def = Stages.Get(track, index);
            var dataGo = new GameObject("StageData");
            var data = dataGo.AddComponent<StageData>();
            Fx3D.Pending.Clear();
            switch (track)
            {
                case 0: { var w = root.AddComponent<Garden>(); w.def = def; w.Layout(); w.Export(data); UnityEngine.Object.DestroyImmediate(w); break; }
                case 1: { var w = root.AddComponent<Road>(); w.def = def; w.Layout(); w.Export(data); UnityEngine.Object.DestroyImmediate(w); break; }
                default: { var w = root.AddComponent<Fair>(); w.def = def; w.Layout(); w.Export(data); UnityEngine.Object.DestroyImmediate(w); break; }
            }
            foreach (var (at, size, c) in Fx3D.Pending) { data.glows.Add(new Vector4(at.x, at.y, at.z, size)); data.glowColors.Add(c); }
            foreach (var spot in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "glowSpot").ToArray()) UnityEngine.Object.DestroyImmediate(spot.gameObject);
            Persist(root);
            // the tinted sky of the world is a material made in code: keep it as an asset with the scene
            if (RenderSettings.skybox != null) RenderSettings.skybox = SaveMaterial(RenderSettings.skybox);
            Statics(root);
            Lighting(root, track, data);
            string path = Dir + "/" + SceneName(track, index) + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            if (bake)
            {
                var t0 = DateTime.Now;
                Lightmapping.Bake();
                EditorSceneManager.SaveScene(scene, path);
                Debug.Log("BAKED " + path + " in " + (DateTime.Now - t0).TotalSeconds.ToString("0") + " s, lightmaps=" + LightmapSettings.lightmaps.Length);
            }
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- generated assets become real assets
        static int counter;
        static string Unique(string name, string ext) => Gen + "/" + Sanitize(name) + "_" + (counter++) + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ext;
        static string Sanitize(string s) => new string((s ?? "x").Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        static bool Saved(UnityEngine.Object o) => o == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(o));

        static void Persist(GameObject root)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                // colours set by property blocks are not saved with a scene: turn them into real materials
                if (r.HasPropertyBlock())
                {
                    r.GetPropertyBlock(mpb);
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        var m = new Material(mats[i]);
                        if (m.HasProperty("_BaseColor") && mpb.HasColor("_BaseColor")) m.SetColor("_BaseColor", mpb.GetColor("_BaseColor"));
                        if (m.HasProperty("_EmissionColor") && mpb.HasColor("_EmissionColor")) { m.SetColor("_EmissionColor", mpb.GetColor("_EmissionColor")); m.EnableKeyword("_EMISSION"); }
                        mats[i] = m;
                    }
                    r.SetPropertyBlock(null);
                }
                for (int i = 0; i < mats.Length; i++) mats[i] = SaveMaterial(mats[i]);
                r.sharedMaterials = mats;
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m == null || Saved(m)) continue;
                if (m.uv2 == null || m.uv2.Length == 0) Unwrapping.GenerateSecondaryUVSet(m);
                AssetDatabase.CreateAsset(m, Unique(m.name, ".asset"));
            }
        }

        static readonly Dictionary<Material, Material> savedMats = new Dictionary<Material, Material>();
        static Material SaveMaterial(Material m)
        {
            if (m == null || Saved(m)) return m;
            if (savedMats.TryGetValue(m, out var done) && done != null) return done;
            foreach (var id in m.GetTexturePropertyNameIDs())
            {
                var tex = m.GetTexture(id);
                if (tex != null && !Saved(tex)) AssetDatabase.CreateAsset(tex, Unique(tex.name, ".asset"));
            }
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Unique(m.name, ".mat"));
            savedMats[m] = m;
            return m;
        }

        // ---------------------------------------------------------------- static flags and lightmap use
        static void Statics(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (Moves(t, root.transform)) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic);
                if (t.TryGetComponent<MeshRenderer>(out var r) && t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    // big surfaces (ground, paths, road, hedges, houses) get lightmaps; small props take light probes
                    var b = r.bounds;
                    bool big = Mathf.Max(b.size.x, b.size.z) > 5f && mf.sharedMesh.uv2 != null && mf.sharedMesh.uv2.Length > 0;
                    r.receiveGI = big ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
                    if (big)
                    {
                        float area = b.size.x * b.size.z;
                        var so = new SerializedObject(r);
                        var p = so.FindProperty("m_ScaleInLightmap");
                        if (p != null) { p.floatValue = area > 40000 ? .12f : area > 8000 ? .35f : 1f; so.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                    bool transparent = r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000;
                    if (transparent) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                }
            }
        }

        /// Anything with a script (spinning wheel, carousel, glow that faces the camera) or under one moves.
        static bool Moves(Transform t, Transform root)
        {
            for (var p = t; p != null; p = p.parent)
            {
                foreach (var c in p.GetComponents<Component>())
                    if (c is MonoBehaviour || c is Animation || c is Animator || c is ParticleSystem) return true;
                if (p == root) break;
            }
            if (t.TryGetComponent<Light>(out _)) return true;
            return false;
        }

        // ---------------------------------------------------------------- lighting
        static LightingSettings settings;
        static void Lighting(GameObject root, int track, StageData data)
        {
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional) { l.lightmapBakeType = LightmapBakeType.Mixed; l.shadows = LightShadows.Soft; }

            // light probes for everything that moves (the character, the car, balloons, stars)
            var probes = new List<Vector3>();
            if (track == 1)
            {
                var pts = data.trackPts;
                for (int i = 0; i < pts.Count; i += 14)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                    var side = Vector3.Cross(Vector3.up, (b - a).normalized);
                    foreach (float o in new[] { -data.width / 2 - 2, 0, data.width / 2 + 2 })
                        foreach (float h in new[] { .8f, 4f }) probes.Add(a + side * o + Vector3.up * h);
                }
            }
            else
            {
                var c = track == 0 ? new Vector3(0, 0, 30) : Vector3.zero;
                float half = track == 0 ? 70 : 34, step = track == 0 ? 9 : 6;
                for (float x = -half; x <= half; x += step)
                    for (float z = -half; z <= half; z += step)
                        foreach (float h in new[] { .8f, 4f }) probes.Add(c + new Vector3(x, h, z));
            }
            var pg = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            pg.probePositions = probes.ToArray();

            var rp = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.transform.position = (track == 1 && data.trackPts.Count > 0 ? data.trackPts[0] : track == 0 ? new Vector3(0, 0, 25) : Vector3.zero) + Vector3.up * 3;
            rp.size = track == 1 ? new Vector3(900, 150, 900) : new Vector3(220, 80, 220);
            rp.resolution = 128;
            rp.boxProjection = false;

            if (settings == null)
            {
                string path = Dir + "/Lighting.lighting";
                settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
                if (settings == null) { settings = new LightingSettings { name = "Lighting" }; AssetDatabase.CreateAsset(settings, path); }
                settings.bakedGI = true;
                settings.realtimeGI = false;
                settings.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
                settings.lightmapResolution = 1.6f;
                settings.lightmapPadding = 2;
                settings.lightmapMaxSize = 1024;
                settings.directSampleCount = 16;
                settings.indirectSampleCount = 96;
                settings.environmentSampleCount = 96;
                settings.maxBounces = 2;
                settings.ao = true;
                settings.aoMaxDistance = 1.6f;
                settings.aoExponentIndirect = 1.2f;
                settings.lightmapCompression = LightmapCompression.NormalQuality;
                settings.directionalityMode = LightmapsMode.NonDirectional;
                settings.filteringMode = LightingSettings.FilterMode.Auto;
                EditorUtility.SetDirty(settings);
            }
            Lightmapping.lightingSettings = settings;
        }
    }
}
