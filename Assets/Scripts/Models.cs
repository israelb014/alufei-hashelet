using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alufei
{
    /// The CC0 model packs (Kenney, Quaternius) in Resources/Models: spawn, size by height, tint, and cull small
    /// props in the distance.
    public static class Models
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Bounds> sizes = new Dictionary<string, Bounds>();

        public static GameObject Get(string path)
        {
            if (!cache.TryGetValue(path, out var g))
            {
                g = Resources.Load<GameObject>("Models/" + path);
                if (g == null) Debug.LogError("Missing model " + path);
                cache[path] = g;
            }
            return g;
        }

        /// Bounds of the model at scale 1, in its own space.
        public static Bounds Size(string path)
        {
            if (sizes.TryGetValue(path, out var b)) return b;
            var go = Object.Instantiate(Get(path));
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
            b = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            Object.DestroyImmediate(go);
            sizes[path] = b;
            return b;
        }

        public static Transform Spawn(string path, Transform parent, Vector3 pos, float yaw = 0, float scale = 1, bool shadows = true, float cull = 0)
        {
            var prefab = Get(path);
            if (prefab == null) return new GameObject("missing " + path).transform;
#if UNITY_EDITOR
            // while composing a scene in the editor, place real prefab instances
            var go = Application.isPlaying ? Object.Instantiate(prefab, parent) : (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
#else
            var go = Object.Instantiate(prefab, parent);
#endif
            var t = go.transform;
            t.localPosition = pos;
            // keep the root's own axis conversion and unit scale from the import (some packs use 100 or -90 degrees)
            t.localRotation = Quaternion.Euler(0, yaw, 0) * prefab.transform.localRotation;
            t.localScale = prefab.transform.localScale * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            }
            if (cull > 0)
            {
                // a single LOD that simply disappears when the prop is tiny on screen
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(cull, go.GetComponentsInChildren<Renderer>()) });
                lod.RecalculateBounds();
            }
            return t;
        }

        /// Spawns a model scaled so it stands `height` metres tall, its base on the ground.
        public static Transform Fit(string path, Transform parent, Vector3 pos, float height, float yaw = 0, bool shadows = true, float cull = 0)
        {
            var b = Size(path);
            float s = height / Mathf.Max(.001f, b.size.y);
            var t = Spawn(path, parent, pos, yaw, s, shadows, cull);
            t.localPosition = pos - Vector3.up * b.min.y * s;
            return t;
        }

        /// Scaled so its longest side on the ground is `length` metres.
        public static Transform FitLength(string path, Transform parent, Vector3 pos, float length, float yaw = 0, bool shadows = true, float cull = 0)
        {
            var b = Size(path);
            float s = length / Mathf.Max(.001f, Mathf.Max(b.size.x, b.size.z));
            var t = Spawn(path, parent, pos, yaw, s, shadows, cull);
            t.localPosition = pos - Vector3.up * b.min.y * s;
            return t;
        }

        static MaterialPropertyBlock mpb;
        public static void Tint(Transform t, Color c, float emission = 0)
        {
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", c);
                if (emission > 0) mpb.SetColor("_EmissionColor", c * emission);
                r.SetPropertyBlock(mpb);
            }
        }

        /// A stable "random" pick from a list, by position, so a world looks the same every time.
        public static T Pick<T>(T[] list, Vector3 pos) => list[Mathf.Abs(Mathf.FloorToInt(pos.x * 7.13f + pos.z * 3.71f)) % list.Length];
    }
}
