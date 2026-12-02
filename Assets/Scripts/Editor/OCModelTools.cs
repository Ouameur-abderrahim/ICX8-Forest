using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Import settings for the OC model (3ds Max OBJ exported in centimetres).</summary>
public sealed class OCModelImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath != OCModelTools.ModelPath)
            return;
        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 0.01f;           // cm -> m (≈85 m x 16 m x 83 m)
        importer.useFileScale = false;
        importer.addCollider = true;            // the robot can collide with it
        importer.indexFormat = ModelImporterIndexFormat.UInt32;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.isReadable = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }
}

public static class OCModelTools
{
    public const string ModelPath = "Assets/Models/OC/OC.obj";
    const string MaterialFolder = "Assets/Models/OC/Materials";
    const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string InstanceName = "OC";
    const string AutoPlaceKey = "ICX8.OCModel.AutoPlaced";

    [InitializeOnLoadMethod]
    static void AutoPlaceOnce()
    {
        if (EditorPrefs.GetBool(AutoPlaceKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (SceneManager.GetActiveScene().path != MainScene)
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
                return;
            if (PlaceInMain())
                EditorPrefs.SetBool(AutoPlaceKey, true);
        };
    }

    [MenuItem("Tools/Forest/Place OC Model on Terrain")]
    static void PlaceMenu() => PlaceInMain();

    public static bool PlaceInMain()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before placing the OC model.");
            return false;
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogWarning("OC model not imported yet: " + ModelPath);
            return false;
        }

        foreach (var root in scene.GetRootGameObjects())
            if (root.name == InstanceName)
                Undo.DestroyObjectImmediate(root);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        instance.name = InstanceName;
        Undo.RegisterCreatedObjectUndo(instance, "Place OC model");
        ConvertMaterialsToURP(instance);

        var terrain = FindTerrain(scene, "DEMO_Terrain_01");
        Vector3 target = ChooseTarget(scene, terrain, instance);

        // Center the model's footprint on the target and rest its base on the terrain.
        instance.transform.position = Vector3.zero;
        Bounds bounds = WorldBounds(instance);
        Vector3 offset = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        float ground = terrain != null
            ? terrain.SampleHeight(target) + terrain.transform.position.y
            : target.y;
        instance.transform.position = new Vector3(target.x, ground, target.z) - offset;

        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"OC model placed on {(terrain != null ? terrain.name : "scene")} at {instance.transform.position}, size {bounds.size}.");
        return true;
    }

    static Terrain FindTerrain(Scene scene, string preferred)
    {
        Terrain fallback = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                if (terrain.name == preferred)
                    return terrain;
                fallback ??= terrain;
            }
        return fallback;
    }

    /// <summary>In front of the main camera (player spawn), far enough not to overlap it, clamped inside the terrain.</summary>
    static Vector3 ChooseTarget(Scene scene, Terrain terrain, GameObject instance)
    {
        Camera camera = null;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<Camera>(true))
                if (camera == null || candidate.CompareTag("MainCamera"))
                    camera = candidate;

        Bounds bounds = WorldBounds(instance);
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        Vector3 origin = camera != null ? camera.transform.position : Vector3.zero;
        Vector3 forward = camera != null ? camera.transform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.forward;
        Vector3 target = origin + forward.normalized * (radius + 15f);

        if (terrain != null)
        {
            Vector3 min = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            target.x = Mathf.Clamp(target.x, min.x + bounds.extents.x, min.x + size.x - bounds.extents.x);
            target.z = Mathf.Clamp(target.z, min.z + bounds.extents.z, min.z + size.z - bounds.extents.z);
        }
        return target;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    /// <summary>Replaces non-URP imported materials with URP Lit copies that keep the OBJ colours.</summary>
    static void ConvertMaterialsToURP(GameObject instance)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
            return;
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(MaterialFolder).Replace('\\', '/'), "Materials");

        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                if (source == null || source.shader == lit)
                    continue;
                string path = $"{MaterialFolder}/{Sanitize(source.name)}.mat";
                var converted = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (converted == null)
                {
                    converted = new Material(lit) { name = source.name };
                    Color color = source.HasProperty("_Color") ? source.color
                        : source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.gray;
                    converted.SetColor("_BaseColor", color);
                    converted.SetFloat("_Smoothness", 0.2f);
                    AssetDatabase.CreateAsset(converted, path);
                }
                materials[i] = converted;
                changed = true;
            }
            if (changed)
                renderer.sharedMaterials = materials;
        }
        AssetDatabase.SaveAssets();
    }

    static string Sanitize(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }
}
