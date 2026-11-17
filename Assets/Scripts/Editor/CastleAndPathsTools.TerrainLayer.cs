using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives DEMO_Terrain_01 the same ground as the castle island: its green grass layers are merged into
/// one terrain layer using the island texture (ground_d.jpg). Road layers (trails) are kept.
/// </summary>
public static partial class CastleAndPathsTools
{
    const string IslandLayerPath = CastleFolder + "/Layer_Island_Ground.terrainlayer";
    public const string IslandTexturePath = CastleFolder + "/ground_d.jpg";
    const string SharpGroundKey = "ICX8.IslandGround.Sharp.v1";
    const string IslandLayerAutoKey = "ICX8.Terrain01.IslandLayer.v1";
    const string IslandLayerTerrain = "DEMO_Terrain_01";

    [InitializeOnLoadMethod]
    static void AutoIslandLayerOnce()
    {
        if (EditorPrefs.GetBool(IslandLayerAutoKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (ApplyIslandLayerInScene())
                EditorPrefs.SetBool(IslandLayerAutoKey, true);
        };
    }

    [InitializeOnLoadMethod]
    static void SharpenGroundOnce()
    {
        if (EditorPrefs.GetBool(SharpGroundKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // Reimport so the full-resolution / anisotropic settings from the preprocessor apply.
            AssetDatabase.ImportAsset(IslandTexturePath, ImportAssetOptions.ForceUpdate);
            EditorPrefs.SetBool(SharpGroundKey, true);
            Debug.Log("Island ground texture reimported at 8192 px with 16x anisotropic filtering.");
        };
    }

    [MenuItem("Tools/Forest/Terrain 01: Island Ground Texture")]
    static void IslandLayerMenu() => ApplyIslandLayerInScene();

    static bool ApplyIslandLayerInScene()
    {
        var terrain = FindTerrain(AllTerrains(SceneManager.GetActiveScene()), IslandLayerTerrain);
        if (terrain == null) return false;
        ApplyIslandLayer(terrain);
        EditorUtility.SetDirty(terrain.terrainData);
        AssetDatabase.SaveAssets();
        Debug.Log($"{IslandLayerTerrain}: green layers replaced by the island ground texture.");
        return true;
    }

    static TerrainLayer EnsureIslandLayer()
    {
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(IslandLayerPath);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, IslandLayerPath);
        }
        // Seamless tile built from the atlas content (the raw atlas shows blurry padding when tiled).
        var tile = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTilePath);
        layer.diffuseTexture = tile != null ? tile : AssetDatabase.LoadAssetAtPath<Texture2D>(IslandTexturePath);
        layer.tileSize = tile != null ? new Vector2(GroundTileMeters, GroundTileMeters) : new Vector2(24f, 24f);
        layer.tileOffset = Vector2.zero;
        layer.smoothness = 0f;
        layer.metallic = 0f;
        layer.diffuseRemapMin = Vector4.zero;
        layer.diffuseRemapMax = Vector4.one;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    static bool IsGreenLayer(TerrainLayer layer) =>
        layer != null && (layer.name.Contains("Grass") || layer.name.Contains("Forest_Ground"));

    /// <summary>Merges every green layer's weights into the island layer (slot 0) and keeps the other layers.</summary>
    static void ApplyIslandLayer(Terrain terrain)
    {
        var data = terrain.terrainData;
        var island = EnsureIslandLayer();
        var layers = data.terrainLayers;
        if (System.Array.IndexOf(layers, island) >= 0) return; // already done

        var keep = new List<int>();
        var green = new List<int>();
        for (int i = 0; i < layers.Length; i++)
            (IsGreenLayer(layers[i]) ? green : keep).Add(i);
        if (green.Count == 0) return;

        int res = data.alphamapResolution;
        var old = data.GetAlphamaps(0, 0, res, res);
        var merged = new float[res, res, keep.Count + 1];
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float g = 0f;
                foreach (int i in green) g += old[z, x, i];
                merged[z, x, 0] = g;
                for (int k = 0; k < keep.Count; k++)
                    merged[z, x, k + 1] = old[z, x, keep[k]];
            }

        var newLayers = new TerrainLayer[keep.Count + 1];
        newLayers[0] = island;
        for (int k = 0; k < keep.Count; k++) newLayers[k + 1] = layers[keep[k]];
        data.terrainLayers = newLayers;
        data.SetAlphamaps(0, 0, merged);
    }
}
