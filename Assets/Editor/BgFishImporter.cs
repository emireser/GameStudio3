using UnityEditor;
using UnityEngine;

// Frames dropped into Assets/Resources/BGFish are imported as smooth, uncompressed sprites (pivot centre).
public class BgFishImporter : AssetPostprocessor
{
    public const string Folder = "Assets/Resources/BG"; // BGFish, BGBlueFish, BGShark
    public const float PixelsPerUnit = 160f; // A frame is 160 px wide, so 1 unit at scale 1
    // The team's pixel-art fish (true pixel size, about 60 px wide): crisp pixels, about 1 unit at scale 1
    static readonly string[] PixelArtFolders = { "Assets/Resources/BGClownFish/", "Assets/Resources/BGPufferFish/" };
    public const float PixelArtPixelsPerUnit = 64f;

    public override uint GetVersion() => 2; // Bumped so existing frames are imported again with these settings

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        bool pixelArt = System.Array.Exists(PixelArtFolders, f => assetPath.StartsWith(f));
        importer.spritePixelsPerUnit = pixelArt ? PixelArtPixelsPerUnit : PixelsPerUnit;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = pixelArt ? FilterMode.Point : FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
    }
}
