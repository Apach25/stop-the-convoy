using UnityEditor;

// Generated sprites: keep original size (no power-of-two squashing), alpha as transparency, no mipmaps.
// Compressed (ASTC on iOS/Android, BC on desktop): the 3/4 unit and prop sheets are 1-2K each and add up fast.
public class SpriteImport : AssetPostprocessor
{
    public override uint GetVersion() => 3;   // bump to reimport every sprite after changing these rules

    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Sprites/")) return;
        var ti = (TextureImporter)assetImporter;
        // Normal maps (Tools/normals.py, Tools/blender) are linear data read by URP 2D lights as secondary textures.
        bool normal = assetPath.Contains("/Normals/");
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.textureCompression = normal ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
        ti.maxTextureSize = 4096;   // turret head sheet: 32 frames x 512 px
    }
}
