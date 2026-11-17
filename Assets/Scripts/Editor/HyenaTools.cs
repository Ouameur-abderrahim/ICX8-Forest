using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Import settings for the hyena OBJ (Z-up, centimetres).</summary>
public sealed class HyenaModelImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath != HyenaTools.ModelPath)
            return;
        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 0.01f;   // cm -> m : ~1 m tall, ~1.05 m long
        importer.useFileScale = false;
        importer.addCollider = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }

    void OnPreprocessTexture()
    {
        if (assetPath != HyenaTools.TexturePath)
            return;
        var importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Compressed;
    }
}

public static class HyenaTools
{
    public const string ModelPath = "Assets/Models/Hyena/Hyena_Pose_3.obj";
    public const string TexturePath = "Assets/Models/Hyena/hyena_diff(0).1001.tif";
    const string MaterialFolder = "Assets/Models/Hyena/Materials";
    const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string GroupName = "Hyenas - clan";
    const string AutoPlaceKey = "ICX8.Hyena.AutoPlaced";
    const int ClanSize = 3;

    // Animal placement is explicit only: the forest scenario must stay animal-free.
    static void AutoPlaceOnce()
    {
        if (EditorPrefs.GetBool(AutoPlaceKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
                return;
            if (PlaceInMain())
                EditorPrefs.SetBool(AutoPlaceKey, true);
        };
    }

    [MenuItem("Tools/Forest/Place Hyena Clan")]
    static void PlaceMenu() => PlaceInMain();

    const string StartAutoKey = "ICX8.Hyena.PlayerStartPlaced";
    const float StartDistance = 9f; // inside alert range (12 m), outside flee range (5 m)

    // Animal placement is explicit only: the forest scenario must stay animal-free.
    static void AutoPlaceStartOnce()
    {
        if (EditorPrefs.GetBool(StartAutoKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (PlacePlayerStartNearHyenas())
                EditorPrefs.SetBool(StartAutoKey, true);
        };
    }

    /// <summary>Puts the robot spawn ("Player Start") 9 m from the hyena clan, facing it.</summary>
    [MenuItem("Tools/Forest/Place Player Start Near Hyenas")]
    public static bool PlacePlayerStartNearHyenas()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before placing the player start.");
            return false;
        }

        GameObject group = null, start = null;
        Camera camera = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == GroupName) group = root;
            if (root.name == "Player Start") start = root;
            foreach (var candidate in root.GetComponentsInChildren<Camera>(true))
                if (camera == null || candidate.CompareTag("MainCamera"))
                    camera = candidate;
        }
        var hyenas = group != null ? group.GetComponentsInChildren<HyenaBehaviour>(true) : null;
        if (hyenas == null || hyenas.Length == 0)
        {
            Debug.LogWarning("No hyena clan in Scene MAIN; place it first (Tools/Forest/Place Hyena Clan).");
            return false;
        }

        Vector3 center = Vector3.zero;
        foreach (var hyena in hyenas)
            center += hyena.transform.position;
        center /= hyenas.Length;

        // Approach the clan from the side of the old spawn (the main camera).
        Vector3 from = camera != null ? camera.transform.position - center : Vector3.back;
        from.y = 0f;
        if (from.sqrMagnitude < 0.01f)
            from = Vector3.back;
        Vector3 position = center + from.normalized * StartDistance;
        position.y = GroundHeight(scene, position);
        Vector3 look = center - position;
        look.y = 0f;

        if (start == null)
        {
            start = new GameObject("Player Start");
            SceneManager.MoveGameObjectToScene(start, scene);
            Undo.RegisterCreatedObjectUndo(start, "Place player start");
        }
        else
        {
            Undo.RecordObject(start.transform, "Move player start");
        }
        start.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look.normalized, Vector3.up));

        Selection.activeGameObject = start;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Player Start placed at {position}, {StartDistance} m from the hyena clan.");
        return true;
    }

    public static bool PlaceInMain()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before placing the hyenas.");
            return false;
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogWarning("Hyena model not imported yet: " + ModelPath);
            return false;
        }

        foreach (var root in scene.GetRootGameObjects())
            if (root.name == GroupName)
                Undo.DestroyObjectImmediate(root);

        var group = new GameObject(GroupName);
        SceneManager.MoveGameObjectToScene(group, scene);
        Undo.RegisterCreatedObjectUndo(group, "Place hyena clan");

        var materials = BuildMaterials(model);
        Vector3 den = ChooseDen(scene);
        for (int i = 0; i < ClanSize; i++)
        {
            float angle = i * Mathf.PI * 2f / ClanSize + 0.4f;
            Vector3 position = den + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3.5f;
            position.y = GroundHeight(scene, position);
            var hyena = CreateHyena(model, materials, i, group.transform);
            hyena.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            // Slight size variation inside the clan (females are larger).
            hyena.transform.localScale = Vector3.one * (i == 0 ? 1.08f : Random.Range(0.92f, 1f));
        }

        Selection.activeGameObject = group;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Hyena clan ({ClanSize}) placed around {den} in Scene MAIN.");
        return true;
    }

    static GameObject CreateHyena(GameObject model, System.Collections.Generic.Dictionary<string, Material> materials,
        int index, Transform parent)
    {
        var root = new GameObject($"Hyena {index + 1}");
        root.transform.SetParent(parent, false);
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);

        var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model, body);
        mesh.name = "Hyena mesh";
        // The OBJ is Z-up with the head toward -Y: rotate it to Unity's Y-up, head toward +Z.
        mesh.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        mesh.transform.localPosition = Vector3.zero;

        foreach (var renderer in mesh.GetComponentsInChildren<Renderer>(true))
        {
            var shared = renderer.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] != null && materials.TryGetValue(shared[i].name, out var replacement))
                    shared[i] = replacement;
            renderer.sharedMaterials = shared;
        }

        // Put the feet on the root pivot and center the footprint.
        Bounds bounds = LocalBounds(mesh, root.transform);
        mesh.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        if (bounds.size.y > bounds.size.z * 1.5f)
            Debug.LogWarning($"Hyena orientation looks unusual (size {bounds.size}); check 'Hyena mesh' rotation.");

        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, bounds.size.y * 0.5f, 0f);
        collider.size = bounds.size * 0.9f;

        var behaviour = root.AddComponent<HyenaBehaviour>();
        var serialized = new SerializedObject(behaviour);
        serialized.FindProperty("body").objectReferenceValue = body;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    static Bounds LocalBounds(GameObject go, Transform space)
    {
        Bounds result = default;
        bool first = true;
        foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
                continue;
            var b = filter.sharedMesh.bounds;
            Matrix4x4 m = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    /// <summary>A den ~30 m from the player spawn (main camera), away from the OC model, inside DEMO_Terrain_01.</summary>
    static Vector3 ChooseDen(Scene scene)
    {
        Camera camera = null;
        Bounds? oc = null;
        Terrain terrain = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var candidate in root.GetComponentsInChildren<Camera>(true))
                if (camera == null || candidate.CompareTag("MainCamera"))
                    camera = candidate;
            foreach (var t in root.GetComponentsInChildren<Terrain>(true))
                if (terrain == null || t.name == "DEMO_Terrain_01")
                    terrain = t;
            if (root.name == "OC")
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (oc == null) oc = r.bounds;
                    else { var b = oc.Value; b.Encapsulate(r.bounds); oc = b; }
                }
        }

        Vector3 origin = camera != null ? camera.transform.position : Vector3.zero;
        Vector3 forward = camera != null ? camera.transform.forward : Vector3.forward;
        forward.y = 0f;
        float baseAngle = Mathf.Atan2(forward.z, forward.x);
        for (int step = 0; step < 16; step++)
        {
            // Try in front-left / front-right first, then all around.
            float angle = baseAngle + (step % 2 == 0 ? 1 : -1) * (0.6f + step / 2 * 0.4f);
            Vector3 candidate = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 30f;
            if (terrain != null)
            {
                Vector3 min = terrain.transform.position, size = terrain.terrainData.size;
                if (candidate.x < min.x + 30f || candidate.x > min.x + size.x - 30f ||
                    candidate.z < min.z + 30f || candidate.z > min.z + size.z - 30f)
                    continue;
            }
            if (oc != null)
            {
                var keepOut = oc.Value;
                keepOut.Expand(new Vector3(30f, 1000f, 30f)); // wander radius margin
                if (keepOut.Contains(candidate))
                    continue;
            }
            return candidate;
        }
        return origin + new Vector3(-30f, 0f, -10f);
    }

    static float GroundHeight(Scene scene, Vector3 position)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                Vector3 min = terrain.transform.position, size = terrain.terrainData.size;
                if (position.x >= min.x && position.x <= min.x + size.x && position.z >= min.z && position.z <= min.z + size.z)
                    return terrain.SampleHeight(position) + min.y;
            }
        return position.y;
    }

    /// <summary>URP Lit materials using the 4K diffuse texture; the eye lens becomes a glossy transparent layer.</summary>
    static System.Collections.Generic.Dictionary<string, Material> BuildMaterials(GameObject model)
    {
        var result = new System.Collections.Generic.Dictionary<string, Material>();
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
            return result;
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Models/Hyena", "Materials");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);

        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            foreach (var source in renderer.sharedMaterials)
            {
                if (source == null || result.ContainsKey(source.name))
                    continue;
                string path = $"{MaterialFolder}/{source.name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(lit) { name = source.name };
                    bool lens = source.name.Contains("lens");
                    if (lens)
                    {
                        material.SetFloat("_Surface", 1f);   // transparent
                        material.SetFloat("_Blend", 0f);
                        material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.05f));
                        material.SetFloat("_Smoothness", 0.95f);
                        material.SetOverrideTag("RenderType", "Transparent");
                        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_ZWrite", 0f);
                        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    }
                    else
                    {
                        material.SetTexture("_BaseMap", texture);
                        material.SetColor("_BaseColor", Color.white);
                        bool wet = source.name.Contains("eye") || source.name.Contains("teeth") ||
                                   source.name.Contains("tongue") || source.name.Contains("gums");
                        material.SetFloat("_Smoothness", wet ? 0.6f : 0.15f);
                    }
                    AssetDatabase.CreateAsset(material, path);
                }
                result[source.name] = material;
            }
        AssetDatabase.SaveAssets();
        return result;
    }
}
