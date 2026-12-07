using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Twin.EditorTools
{
    // URP "look": pipeline asset with SSAO, plus a shared post-processing profile used by every built scene.
    public static class TwinRenderSetup
    {
        const string Dir = "Assets/Twin/Rendering";

        [MenuItem("Twin/Setup URP Look")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Twin", "Rendering");

            var rendererPath = $"{Dir}/TwinRenderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                renderer.rendererFeatures.Add(ssao);
                renderer.SetDirty();
            }

            var pipePath = $"{Dir}/TwinURP.asset";
            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipePath);
            if (pipe == null)
            {
                pipe = UniversalRenderPipelineAsset.Create(renderer);
                pipe.shadowDistance = 80;
                pipe.shadowCascadeCount = 4;
                pipe.msaaSampleCount = 4;
                pipe.supportsHDR = true;
                AssetDatabase.CreateAsset(pipe, pipePath);
            }

            // Forward+: no per-object light cap, so every street lamp lights the (single-mesh) road at night.
            renderer.renderingMode = RenderingMode.ForwardPlus;
            renderer.SetDirty();
            pipe.maxAdditionalLightsCount = 8;
            EditorUtility.SetDirty(pipe);

            GraphicsSettings.defaultRenderPipeline = pipe;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipe;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);

            Profile();
            // Re-import the Kenney models so their materials are generated with URP/Lit instead of Standard (pink).
            AssetDatabase.ImportAsset("Assets/Twin/Models", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            // Old greybox materials were made with Standard; switch them to URP/Lit.
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Twin/Generated" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m.shader != lit) { var c = m.color; m.shader = lit; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.35f); EditorUtility.SetDirty(m); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Twin] URP look ready");
        }

        // Shared post-processing: ACES tonemapping, bloom (emissive devices glow), slight contrast and vignette.
        public static VolumeProfile Profile()
        {
            var path = $"{Dir}/TwinPost.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent { var c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
            Add<Tonemapping>().mode.value = TonemappingMode.ACES;
            var bloom = Add<Bloom>(); bloom.intensity.value = 0.8f; bloom.threshold.value = 1.0f; bloom.scatter.value = 0.65f;
            var ca = Add<ColorAdjustments>(); ca.postExposure.value = 0.1f; ca.contrast.value = 12f; ca.saturation.value = 8f;
            var v = Add<Vignette>(); v.intensity.value = 0.22f; v.smoothness.value = 0.5f;
            AssetDatabase.SaveAssets();
            return p;
        }
    }
}
