using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Alufei
{
    /// Two graphics levels. "High": soft 2-cascade shadows, 4x MSAA, ambient occlusion, depth of field, full bloom.
    /// "Normal": hard single-cascade shadows, 2x MSAA, 85% render scale, no AO and no depth of field.
    /// The parent picks one in the pause card; if the average stays under 50 fps for 5 seconds the game drops to
    /// "Normal" by itself for the rest of the session.
    public static class Quality
    {
        public static bool High => (Save.Data == null || Save.Data.graphicsHigh) && !autoLowered;
        public static bool AutoLowered => autoLowered;
        public static float Fps { get; private set; } = 60;
        static bool autoLowered, applied, appliedHigh;
        static float window, slowFor;
        static int frames;
        static VolumeProfile profile;

        public static void Tick()
        {
            if (!applied || appliedHigh != High) Apply();
            frames++;
            window += Time.unscaledDeltaTime;
            if (window < 1) return;
            Fps = frames / window;
            frames = 0; window = 0;
            // only while something is being played: menus may hitch while they are built
            bool playing = App.I != null && App.I.current is PlayScreen && Time.timeScale > 0;
            if (High && playing && Fps < 50) slowFor += 1; else slowFor = 0;
            if (slowFor >= 5) { autoLowered = true; slowFor = 0; Debug.Log("QUALITY lowered automatically at " + Fps.ToString("0.0") + " fps"); }
        }

        public static void Toggle()
        {
            Save.Data.graphicsHigh = !High;
            autoLowered = false;
            Save.Write();
            Apply();
        }

        public static void Apply()
        {
            applied = true;
            appliedHigh = High;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.shadowDistance = High ? 60 : 38;
                urp.shadowCascadeCount = High ? 2 : 1;
                urp.msaaSampleCount = High ? 4 : 2;
                urp.renderScale = High ? 1f : .85f;
                var dataProp = typeof(UniversalRenderPipelineAsset).GetProperty("scriptableRendererData", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (dataProp?.GetValue(urp) is ScriptableRendererData data)
                    foreach (var f in data.rendererFeatures)
                        if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) f.SetActive(High);
            }
            if (profile == null)
            {
                var v = Object.FindAnyObjectByType<Volume>();
                if (v != null) profile = v.sharedProfile;
            }
            if (profile != null)
            {
                if (profile.TryGet<DepthOfField>(out var dof)) dof.active = High;
                if (profile.TryGet<Bloom>(out var bloom)) bloom.highQualityFiltering.Override(High);
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = High ? LightShadows.Soft : LightShadows.Hard;
        }
    }
}
