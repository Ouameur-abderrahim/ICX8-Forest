using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ground_d.jpg is a UV atlas (grass/dirt islands separated by flat padding). Tiled on a terrain the padding
/// shows as smooth blurry khaki areas. This builds a seamless tile from the atlas content only:
/// patches taken from clean regions, stamped with wrap-around and sharp (not averaged) transitions.
/// </summary>
public static partial class CastleAndPathsTools
{
    const string GroundTileFolder = "Assets/Models/Terrain";
    const string GroundTilePath = GroundTileFolder + "/IslandGround_Tile.png";
    const string GroundTileSource = "Library/ICX8_ground_4096.png"; // ground_d.jpg downscaled to 4096
    const string GroundTileKey = "ICX8.IslandGround.Tile.v2";
    const float GroundTileMeters = 12f;

    // Clean content squares of ground_d (top-left x, y, size) measured on a 1024 px version.
    static readonly int[,] CleanRegions =
    {
        // (regions with bark / rock strips excluded)
        { 152, 808, 160 }, { 784, 776, 152 }, { 576, 776, 152 }, { 568, 136, 136 },
    };

    [InitializeOnLoadMethod]
    static void GroundTileOnce()
    {
        if (EditorPrefs.GetBool(GroundTileKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (!File.Exists(GroundTileSource))
                return;
            BuildGroundTile();
            var layer = EnsureIslandLayer();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(GroundTileKey, true);
            Debug.Log($"Seamless island ground tile generated and assigned to {layer.name}.");
        };
    }

    [MenuItem("Tools/Forest/Terrain 01: Rebuild Seamless Island Ground Tile")]
    static void GroundTileMenu()
    {
        BuildGroundTile();
        EnsureIslandLayer();
        AssetDatabase.SaveAssets();
    }

    static void BuildGroundTile()
    {
        const int size = 2048, stamp = 512, step = 256, feather = 120;
        var source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(GroundTileSource));
        int sw = source.width, sh = source.height;
        var src = source.GetPixels32();
        float scale = sw / 1024f;

        var regions = new RectInt[CleanRegions.GetLength(0)];
        for (int i = 0; i < regions.Length; i++)
        {
            int inset = Mathf.RoundToInt(6 * scale); // stay clear of the atlas padding
            int s = Mathf.RoundToInt(CleanRegions[i, 2] * scale) - inset * 2;
            int x = Mathf.RoundToInt(CleanRegions[i, 0] * scale) + inset;
            int yTop = Mathf.RoundToInt(CleanRegions[i, 1] * scale) + inset;
            regions[i] = new RectInt(x, sh - yTop - s, s, s); // texture origin is bottom-left
        }

        var accum = new Vector3[size * size];
        var best = new float[size * size];
        var weights = new float[size * size];
        var random = new System.Random(2024);
        int cells = size / step;
        for (int cy = 0; cy < cells; cy++)
            for (int cx = 0; cx < cells; cx++)
            {
                var region = regions[random.Next(regions.Length)];
                int maxOff = Mathf.Max(1, region.width - stamp);
                int ox = region.x + random.Next(maxOff), oy = region.y + random.Next(maxOff);
                int rotation = random.Next(4);
                bool flip = random.Next(2) == 1;
                int px = cx * step + random.Next(step / 3) - stamp / 2;
                int py = cy * step + random.Next(step / 3) - stamp / 2;
                float n1 = (float)random.NextDouble() * 10f, n2 = (float)random.NextDouble() * 10f;
                float strength = 0.75f + 0.5f * (float)random.NextDouble();

                for (int y = 0; y < stamp; y++)
                    for (int x = 0; x < stamp; x++)
                    {
                        // Irregular soft border so patches interlock naturally.
                        int edge = Mathf.Min(Mathf.Min(x, stamp - 1 - x), Mathf.Min(y, stamp - 1 - y));
                        float wobble = Mathf.PerlinNoise(n1 + x * 0.012f, n2 + y * 0.012f) * 90f;
                        float w = Mathf.Clamp01((edge - wobble * 0.5f) / feather) * strength;
                        if (w <= 0f) continue;

                        int u = x, v = y;
                        for (int r = 0; r < rotation; r++) { int t = u; u = stamp - 1 - v; v = t; }
                        if (flip) u = stamp - 1 - u;
                        var c = src[(oy + v) * sw + (ox + u)];

                        int tx = ((px + x) % size + size) % size;
                        int ty = ((py + y) % size + size) % size;
                        int i = ty * size + tx;
                        // Sharp transitions: high power weights → one patch dominates, no mushy averaging.
                        float wp = Mathf.Pow(w, 10f);
                        accum[i] += new Vector3(c.r, c.g, c.b) * wp;
                        weights[i] += wp;
                        best[i] = Mathf.Max(best[i], w);
                    }
            }

        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            Vector3 c = weights[i] > 0f ? accum[i] / weights[i] : new Vector3(110, 105, 90);
            pixels[i] = new Color32((byte)Mathf.Clamp(c.x, 0, 255), (byte)Mathf.Clamp(c.y, 0, 255), (byte)Mathf.Clamp(c.z, 0, 255), 255);
        }
        Object.DestroyImmediate(source);

        EnsureFolder(GroundTileFolder);
        var tile = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tile.SetPixels32(pixels);
        tile.Apply();
        File.WriteAllBytes(Path.GetFullPath(GroundTilePath), tile.EncodeToPNG());
        Object.DestroyImmediate(tile);

        AssetDatabase.ImportAsset(GroundTilePath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(GroundTilePath);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.maxTextureSize = 2048;
        importer.anisoLevel = 16;
        importer.filterMode = FilterMode.Trilinear;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
