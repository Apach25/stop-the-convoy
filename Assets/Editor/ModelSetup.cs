using System.IO;
using UnityEditor;
using UnityEngine;

namespace StopConvoy.Editor
{
    // Generated 3D models (Tools/tripo.sh -> Tools/blender/glb_to_fbx.py) land in Assets/Resources/Models as
    // <name>.fbx + <name>_c.png (base colour) + <name>_n.png (normal map). This builds one URP Lit material per
    // model in Resources/Models/Materials; the runtime (Rendering/Models.cs) puts it on the spawned instance.
    public static class ModelSetup
    {
        const string Folder = "Assets/Resources/Models";
        const string MatFolder = Folder + "/Materials";

        [MenuItem("Stop the Convoy/Build Model Materials")]
        public static void Ensure()
        {
            if (!Directory.Exists(Folder)) return;
            Directory.CreateDirectory(MatFolder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var file in Directory.GetFiles(Folder, "*_c.png"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                name = name.Substring(0, name.Length - 2);
                string path = $"{MatFolder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_c.png"));
                mat.SetColor("_BaseColor", Color.white);
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_n.png");
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", name == "deck" ? 0.45f : 1f);   // the deck's relief is subtle, or its gloss turns to glitter
                    mat.EnableKeyword("_NORMALMAP");
                }
                // the deck is glossier than the hulls: lamps, headlights and explosions leave streaks of light on it
                bool deck = name == "deck";
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}_m.png");
                if (mask != null)
                {
                    // metallic in R, smoothness in A (Tools/blender/glb_to_fbx.py): armour reads as metal, paint and rubber do not
                    mat.SetTexture("_MetallicGlossMap", mask);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", 1f);
                    EditorUtility.SetDirty(mat);
                    continue;
                }
                mat.SetFloat("_Metallic", deck ? 0.7f : 0.45f);
                mat.SetFloat("_Smoothness", deck ? 0.68f : 0.42f);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }
    }

    // Model textures at 2K; *_n.png are normal maps, *_m.png are linear metallic (R) + smoothness (A) masks.
    public class ModelTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Models/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = assetPath.EndsWith("_n.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.anisoLevel = 16;            // the deck and the road are seen at a grazing angle: without this they blur with distance
            ti.filterMode = FilterMode.Trilinear;
            if (assetPath.EndsWith("_m.png")) { ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false; }
            ti.mipmapEnabled = true;
        }
    }
}
