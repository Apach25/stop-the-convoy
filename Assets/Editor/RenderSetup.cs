using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StopConvoy.Editor
{
    // URP with the Universal (3D) renderer in Forward+ (the deck is lit by dozens of small lamps and flashes):
    // creates the pipeline asset + renderer data once, assigns them to Graphics and every Quality level, and
    // creates the materials the runtime loads from Resources (referencing them from assets is what keeps their
    // shaders and keywords in the build). Idempotent.
    public static class RenderSetup
    {
        const string Folder = "Assets/Settings/Rendering";
        const string RendererPath = Folder + "/StopConvoy_Renderer.asset";
        const string PipelinePath = Folder + "/StopConvoy_URP3D.asset";
        const string MatFolder = "Assets/Resources/Materials";

        [MenuItem("Stop the Convoy/Apply Render Settings")]
        public static void Apply()
        {
            var pipeline = EnsurePipeline();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);

            EnsureMaterial("SpriteLit", "Universal Render Pipeline/2D/Sprite-Lit-Default");
            EnsureMaterial("SpriteUnlit", "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            // Particle base materials (Scripts/Rendering/ExplosionFx clones them per texture).
            EnsureMaterial("ParticleAlpha", "StopConvoy/Particle Unlit", m => { m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); });
            EnsureMaterial("ParticleAdd", "StopConvoy/Particle Unlit", m => { m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 1); });
            // The deck: lit metal plating with its normal map.
            EnsureMaterial("DeckLit", "Universal Render Pipeline/Lit", m =>
            {
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Sprites/Props/floor.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Sprites/Props/Normals/floor_n.png");
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.72f));
                if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1.4f); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Metallic", 0.55f);
                m.SetFloat("_Smoothness", 0.5f);
            });
            // Spent shell casings (Juice/CasingFx).
            EnsureMaterial("Brass", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.92f, 0.66f, 0.26f));
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 0.72f);
            });
            AssetDatabase.SaveAssets();
        }

        static UniversalRenderPipelineAsset EnsurePipeline()
        {
            System.IO.Directory.CreateDirectory(Folder);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null) renderer = CreateRenderer(RendererPath);
            renderer.renderingMode = RenderingMode.ForwardPlus;
            EditorUtility.SetDirty(renderer);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, PipelinePath);
            }
            // HDR for bloom on the neon and the fire, 4x MSAA, one shadowed key light, per-pixel lamps, SRP Batcher on.
            asset.supportsHDR = true;
            asset.msaaSampleCount = 4;      // crisp hull and road edges
            asset.renderScale = 1f;
            asset.useSRPBatcher = true;
            asset.shadowDistance = 80f;
            asset.shadowCascadeCount = 1;
            var so = new SerializedObject(asset);
            Set(so, "m_MainLightShadowsSupported", true);
            Set(so, "m_MainLightShadowmapResolution", 4096);
            Set(so, "m_SoftShadowsSupported", true);
            Set(so, "m_AdditionalLightsRenderingMode", 1);   // per pixel
            Set(so, "m_AdditionalLightsPerObjectLimit", 8);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static void Set(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value; else Debug.LogWarning($"[StopConvoy] URP asset has no {name}");
        }

        static void Set(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value; else Debug.LogWarning($"[StopConvoy] URP asset has no {name}");
        }

        // UniversalRenderPipelineAsset.CreateRendererAsset is what "Create > Rendering > URP Universal Renderer" calls:
        // it also wires the default post-process data and shader resources. It is internal, so call it by reflection.
        static UniversalRendererData CreateRenderer(string path)
        {
            var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (create == null) throw new Exception("[StopConvoy] UniversalRenderPipelineAsset.CreateRendererAsset not found (URP API changed)");
            var data = create.Invoke(null, new object[] { path, RendererType.UniversalRenderer, false, "Renderer" }) as UniversalRendererData;
            if (data == null) throw new Exception("[StopConvoy] Could not create the renderer asset");
            return data;
        }

        static void EnsureMaterial(string name, string shaderName, Action<Material> setup = null)
        {
            System.IO.Directory.CreateDirectory(MatFolder);
            string path = $"{MatFolder}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception($"[StopConvoy] Shader not found: {shaderName}");
            var mat = new Material(shader);
            setup?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
        }
    }
}
