using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Import settings for the island castle (3ds Max FBX, centimetres, very large textures).</summary>
public sealed class CastleModelImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath != CastleAndPathsTools.CastlePath)
            return;
        var importer = (ModelImporter)assetImporter;
        importer.useFileScale = true;      // cm -> m
        importer.globalScale = 1f;
        importer.addCollider = false;      // colliders are added selectively (no leaves / glass / water)
        importer.indexFormat = ModelImporterIndexFormat.UInt32;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (Array.IndexOf(imported, CastleAndPathsTools.CastlePath) >= 0)
            CastleAndPathsTools.ScheduleAutoBuild();
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(CastleAndPathsTools.CastleFolder + "/", StringComparison.Ordinal))
            return;
        var importer = (TextureImporter)assetImporter;
        if (assetPath == CastleAndPathsTools.IslandTexturePath)
        {
            // Island / terrain ground: full resolution so it stays sharp up close and at grazing angles.
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = 16;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            return;
        }
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Compressed;
    }
}

/// <summary>
/// Places the island castle at the centre of the forest inside a dug lake (bridge pointing to the robot start),
/// then carves a branching trail network (start → bridge) with junctions, loops and dead ends for wayfinding
/// experiments. Terrain data is backed up to &lt;project&gt;/Backups/TerrainData and restored before each rebuild.
/// </summary>
public static partial class CastleAndPathsTools
{
    public const string CastleFolder = "Assets/Models/Castle";
    public const string CastlePath = CastleFolder + "/castle.FBX";
    const string GeneratedFolder = "Assets/Models/Paths";
    const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string RoadLayerPath = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Terrain_Layers/Layer_Forest_Road_01.terrainlayer";
    const string WaterMaterialPath = "Assets/ForestWater/ForestStream.mat";
    const string CastleRootName = "Castle - island";
    const string LakeName = "Castle Lake";
    const string NetworkName = "Forest Path Network";
    const string AutoKey = "ICX8.CastlePaths.Built.v4"; // bump to rebuild once automatically

    const float PathHalfWidth = 1.4f;   // painted trail
    const float LevelHalfWidth = 2.2f;  // levelled ground
    const float LevelFalloff = 2.5f;
    const float TreeClearance = 3.5f;

    [InitializeOnLoadMethod]
    static void AutoBuildOnce() => ScheduleAutoBuild();

    public static void ScheduleAutoBuild()
    {
        if (EditorPrefs.GetBool(AutoKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CastlePath) == null)
                return;
            if (Build())
                EditorPrefs.SetBool(AutoKey, true);
        };
    }

    [MenuItem("Tools/Forest/Build Castle and Path Network")]
    static void BuildMenu() => Build();

    [MenuItem("Tools/Forest/Restore Terrain Backups (undo castle + paths terrain edits)")]
    static void RestoreMenu()
    {
        foreach (var terrain in AllTerrains(SceneManager.GetActiveScene()))
            RestoreBackup(terrain.terrainData);
        Debug.Log("Terrain data restored from Backups/TerrainData.");
    }

    // ------------------------------------------------------------------ main

    struct CastleInfo
    {
        public Transform root;
        public Vector3 forward;     // world, flat: island centre -> bridge end
        public Vector3 right;
        public float acrossRadius;  // lake semi-axes
        public float frontRadius;
        public float backRadius;
        public Vector3 bridgeEnd;   // world, on the deck
        public float waterLevel;
    }

    public static bool Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before building the castle and paths.");
            return false;
        }
        var castleAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CastlePath);
        if (castleAsset == null)
        {
            Debug.LogWarning("Castle model not imported yet: " + CastlePath);
            return false;
        }
        var terrains = AllTerrains(scene);
        var center = FindTerrain(terrains, "DEMO_Terrain_01");
        if (center == null)
        {
            Debug.LogWarning("DEMO_Terrain_01 not found in Scene MAIN.");
            return false;
        }
        Transform playerStart = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Player Start") playerStart = root.transform;
            if (root.name == CastleRootName || root.name == LakeName || root.name == NetworkName)
                UnityEngine.Object.DestroyImmediate(root);
        }
        if (playerStart == null)
        {
            Debug.LogWarning("Player Start missing (Tools/Forest/Place Player Start Near Hyenas).");
            return false;
        }

        try
        {
            EditorUtility.DisplayProgressBar("Castle & paths", "Backing up / restoring terrain", 0.05f);
            foreach (var terrain in terrains)
            {
                if (!RestoreBackup(terrain.terrainData))
                    CreateBackup(terrain.terrainData);
            }
            ApplyIslandLayer(center); // island ground texture on DEMO_Terrain_01 (trails are painted on top)

            EditorUtility.DisplayProgressBar("Castle & paths", "Placing castle", 0.2f);
            Vector3 forestCenter = center.transform.position + center.terrainData.size * 0.5f;
            var info = PlaceCastle(scene, castleAsset, terrains, forestCenter, playerStart.position);

            EditorUtility.DisplayProgressBar("Castle & paths", "Digging the lake and bridge ramp", 0.4f);
            ShapeLake(terrains, info);
            CreateLakeMesh(scene, info);

            EditorUtility.DisplayProgressBar("Castle & paths", "Carving trail network", 0.6f);
            s_Water = BuildWaterMask(scene);
            var network = BuildNetwork(scene, terrains, info, playerStart.position);
            var component = network.GetComponent<ForestPathNetwork>();

            EditorUtility.DisplayProgressBar("Castle & paths", "Trails across the whole forest", 0.7f);
            ExtendNetworkAcrossForest(scene, terrains, info, component);
            CreateMarkers(network.transform, component);

            EditorUtility.DisplayProgressBar("Castle & paths", "Planting trees in empty areas", 0.85f);
            int planted = ScatterTrees(scene, terrains, info, component);
            Debug.Log($"Trees planted in empty areas: {planted}.");

            EditorUtility.DisplayProgressBar("Castle & paths", "Saving", 0.9f);
            foreach (var terrain in terrains)
            {
                terrain.terrainData.SyncHeightmap();
                SnapTrees(terrain);
                EditorUtility.SetDirty(terrain.terrainData);
            }
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = network;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            GuideRobotTools.Place(); // the guide references the rebuilt network and castle
            Debug.Log($"Castle placed at forest centre (water level {info.waterLevel:F1} m, bridge end {info.bridgeEnd}); " +
                      $"trail network built: {network.GetComponent<ForestPathNetwork>().nodes.Count} nodes, " +
                      $"{network.GetComponent<ForestPathNetwork>().edges.Count} trails.");
            return true;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ------------------------------------------------------------------ castle

    static CastleInfo PlaceCastle(Scene scene, GameObject asset, List<Terrain> terrains, Vector3 forestCenter, Vector3 start)
    {
        var root = new GameObject(CastleRootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
        model.transform.localPosition = Vector3.zero;

        // Hide the original kilometre-wide water planes; keep their height as the model's water level.
        float? modelWater = null;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.StartsWith("water"))
            {
                var r = t.GetComponent<Renderer>();
                if (r != null && n.Contains("new")) modelWater = r.bounds.center.y;
                t.gameObject.SetActive(false);
            }
        }

        Bounds all = default, ground = default, bridges = default;
        bool hasAll = false, hasGround = false, hasBridges = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(false))
        {
            string n = r.name.ToLowerInvariant();
            Encapsulate(ref all, ref hasAll, r.bounds);
            if (n == "ground" || n.StartsWith("ground")) Encapsulate(ref ground, ref hasGround, r.bounds);
            if (n.StartsWith("bridge")) Encapsulate(ref bridges, ref hasBridges, r.bounds);
        }

        // Safety: a file without unit info would come in 100x too big.
        if (all.size.x > 2000f || all.size.z > 2000f)
        {
            model.transform.localScale = Vector3.one * 0.01f;
            Debug.LogWarning("Castle imported 100x too large; scaled by 0.01.");
            return PlaceCastleRescaled(root, model, scene, terrains, forestCenter, start);
        }
        return FinishCastle(root, model, terrains, forestCenter, start, all, hasGround ? ground : all,
            hasBridges ? bridges : (Bounds?)null, modelWater ?? (all.min.y + 2f));
    }

    static CastleInfo PlaceCastleRescaled(GameObject root, GameObject model, Scene scene, List<Terrain> terrains,
        Vector3 forestCenter, Vector3 start)
    {
        Bounds all = default, ground = default, bridges = default;
        bool hasAll = false, hasGround = false, hasBridges = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(false))
        {
            string n = r.name.ToLowerInvariant();
            Encapsulate(ref all, ref hasAll, r.bounds);
            if (n.StartsWith("ground")) Encapsulate(ref ground, ref hasGround, r.bounds);
            if (n.StartsWith("bridge")) Encapsulate(ref bridges, ref hasBridges, r.bounds);
        }
        return FinishCastle(root, model, terrains, forestCenter, start, all, hasGround ? ground : all,
            hasBridges ? bridges : (Bounds?)null, all.min.y + 2f);
    }

    static CastleInfo FinishCastle(GameObject root, GameObject model, List<Terrain> terrains, Vector3 forestCenter,
        Vector3 start, Bounds all, Bounds island, Bounds? bridges, float modelWater)
    {
        Vector3 islandCenter = new Vector3(island.center.x, modelWater, island.center.z);

        // Bridge axis: long side of the bridges' bounds, oriented away from the island.
        Vector3 forwardLocal = Vector3.forward;
        Vector3 bridgeEndLocal = new Vector3(island.center.x, modelWater, island.min.z);
        if (bridges.HasValue)
        {
            var b = bridges.Value;
            forwardLocal = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
            float sign = Mathf.Sign(Vector3.Dot(b.center - islandCenter, forwardLocal));
            forwardLocal *= sign == 0f ? 1f : sign;
            float half = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(forwardLocal.x), 0f, Mathf.Abs(forwardLocal.z)));
            bridgeEndLocal = new Vector3(b.center.x, b.max.y, b.center.z) + forwardLocal * half;
        }
        Vector3 rightLocal = Vector3.Cross(Vector3.up, forwardLocal);

        float across = 0f, back = 0f;
        foreach (var corner in Corners(island))
        {
            Vector3 d = corner - islandCenter;
            across = Mathf.Max(across, Mathf.Abs(Vector3.Dot(d, rightLocal)));
            back = Mathf.Max(back, -Vector3.Dot(d, forwardLocal));
        }
        float front = Vector3.Dot(bridgeEndLocal - islandCenter, forwardLocal);

        // Colliders on solid parts so the robot can drive on the bridges and island.
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>(false))
        {
            string n = filter.name.ToLowerInvariant();
            if (filter.sharedMesh == null || n.Contains("leaf") || n.Contains("leaves") || n.Contains("glass") || n.StartsWith("water"))
                continue;
            var collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
        }

        // Centre the island on the root, water level at root y = 0.
        model.transform.localPosition = -islandCenter;
        Vector3 toStart = start - forestCenter;
        toStart.y = 0f;
        float facingYaw = Vector3.SignedAngle(forwardLocal, toStart.normalized, Vector3.up);
        var obstacles = Obstacles(root.scene);

        // Choose the castle orientation: bridge as close as possible to facing the start,
        // but such that the trail network between start and bridge avoids the OC building and the lake.
        CastleInfo info = default;
        Vector3 c = default;
        float bestScore = float.MaxValue;
        for (int step = 0; step < 24; step++)
        {
            float offset = (step + 1) / 2 * 15f * (step % 2 == 0 ? 1f : -1f);
            var rotation = Quaternion.Euler(0f, facingYaw + offset, 0f);
            var candidate = new CastleInfo
            {
                root = root.transform,
                forward = rotation * forwardLocal,
                right = rotation * rightLocal,
                acrossRadius = across + 12f,
                backRadius = back + 12f,
                frontRadius = front - 4f,
            };
            // Keep the lake inside the terrains: pull the castle towards the start if needed.
            Vector3 position = new Vector3(forestCenter.x, 0f, forestCenter.z);
            for (int i = 0; i < 40 && !LakeInsideTerrains(terrains, candidate, position); i++)
                position += toStart.normalized * 5f;
            root.transform.SetPositionAndRotation(position, rotation);

            Vector3 goal = position + candidate.forward * (front + 9f);
            int collisions = Mathf.Min(
                EvaluateLayout(terrains, candidate, start, goal, obstacles, 1f, out _, out _),
                EvaluateLayout(terrains, candidate, start, goal, obstacles, -1f, out _, out _));
            float score = collisions * 1000f + Mathf.Abs(offset);
            if (score < bestScore)
            {
                bestScore = score;
                info = candidate;
                c = position;
            }
        }
        root.transform.SetPositionAndRotation(c, Quaternion.LookRotation(info.forward, Vector3.up) *
                                                 Quaternion.Inverse(Quaternion.LookRotation(forwardLocal, Vector3.up)));

        // Water level: just below the lowest point of the current shore.
        float minShore = float.MaxValue;
        var shore = new List<float>();
        for (int i = 0; i < 128; i++)
        {
            float a = i / 128f * Mathf.PI * 2f;
            Vector3 p = LakePoint(info, c, a, 1.08f);
            float h = GroundHeight(terrains, p, float.NaN);
            if (!float.IsNaN(h)) { shore.Add(h); minShore = Mathf.Min(minShore, h); }
        }
        shore.Sort();
        float lowShore = shore.Count > 0 ? shore[Mathf.Clamp(shore.Count / 10, 0, shore.Count - 1)] : 0f;
        info.waterLevel = Mathf.Max(minShore, lowShore - 4f) - 0.6f;

        root.transform.position = new Vector3(c.x, info.waterLevel, c.z);
        Physics.SyncTransforms();

        // Deck height at the bridge end (highest bridge hit on the axis).
        Vector3 endWorld = root.transform.TransformPoint(bridgeEndLocal - islandCenter);
        Vector3 probe = endWorld - info.forward * 1.5f;
        float deck = endWorld.y;
        foreach (var hit in Physics.RaycastAll(probe + Vector3.up * 80f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.transform.IsChildOf(root.transform) && hit.collider.name.ToLowerInvariant().StartsWith("bridge"))
                deck = hit.point.y;
        info.bridgeEnd = new Vector3(endWorld.x, deck, endWorld.z);
        return info;
    }

    static bool LakeInsideTerrains(List<Terrain> terrains, CastleInfo info, Vector3 c)
    {
        for (int i = 0; i < 64; i++)
            if (float.IsNaN(GroundHeight(terrains, LakePoint(info, c, i / 64f * Mathf.PI * 2f, 1.15f), float.NaN)))
                return false;
        return true;
    }

    static Vector3 LakePoint(CastleInfo info, Vector3 c, float angle, float scale)
    {
        float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
        float rz = z >= 0f ? info.frontRadius : info.backRadius;
        return c + (info.right * (x * info.acrossRadius) + info.forward * (z * rz)) * scale;
    }

    /// <summary>Normalised lake radius (1 = shore) with a little noise for a natural outline.</summary>
    static float LakeRadius(CastleInfo info, Vector3 world)
    {
        Vector3 d = world - info.root.position;
        d.y = 0f;
        float a = Vector3.Dot(d, info.right) / info.acrossRadius;
        float f = Vector3.Dot(d, info.forward);
        float b = f / (f >= 0f ? info.frontRadius : info.backRadius);
        float r = Mathf.Sqrt(a * a + b * b);
        float angle = Mathf.Atan2(b, a);
        return r * (1f + 0.04f * Mathf.Sin(angle * 5f) + 0.025f * Mathf.Sin(angle * 11f + 1.3f));
    }

    // ------------------------------------------------------------------ lake & ramp

    static void ShapeLake(List<Terrain> terrains, CastleInfo info)
    {
        float extent = Mathf.Max(info.acrossRadius, Mathf.Max(info.frontRadius, info.backRadius)) * 1.2f + 30f;
        var rect = new Rect(info.root.position.x - extent, info.root.position.z - extent, extent * 2f, extent * 2f);
        float bed = info.waterLevel - 3f;
        Vector3 rampAxisStart = info.bridgeEnd - info.forward * 6f;
        const float padRadius = 7f, rampFalloff = 18f;

        foreach (var terrain in terrains)
        {
            EditHeights(terrain, rect, (x, z, h) =>
            {
                var p = new Vector3(x, 0f, z);
                float r = LakeRadius(info, p);
                float result = h;
                if (r < 1f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, r));
                    result = Mathf.Lerp(bed, Mathf.Max(h, info.waterLevel + 0.6f), t);
                }
                // Bridge landing: flat pad at deck height, ramping into the surrounding ground.
                float d = DistanceToSegment(p, Flat(rampAxisStart), Flat(info.bridgeEnd + info.forward * 4f));
                if (r > 0.97f && d < padRadius + rampFalloff)
                {
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(padRadius, padRadius + rampFalloff, d));
                    result = Mathf.Lerp(result, info.bridgeEnd.y - 0.05f, w);
                }
                return result;
            });
            RemoveTreesAndDetails(terrain, p => LakeRadius(info, p) < 1.05f, rect);
        }
    }

    static void CreateLakeMesh(Scene scene, CastleInfo info)
    {
        const int segments = 128;
        var vertices = new Vector3[segments + 1];
        var uvs = new Vector2[segments + 1];
        var triangles = new int[segments * 3];
        vertices[0] = Vector3.zero;
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            // Find the radius where the noisy outline reaches 0.96 (just under the shore).
            Vector3 dir = LakePoint(info, Vector3.zero, a, 1f);
            float scale = 0.96f;
            for (int k = 0; k < 6; k++)
                scale *= 0.96f / Mathf.Max(0.01f, LakeRadius(info, info.root.position + dir * scale));
            vertices[i + 1] = dir * scale;
        }
        for (int i = 0; i <= segments; i++)
            uvs[i] = new Vector2(vertices[i].x, vertices[i].z) / 20f;
        for (int i = 0; i < segments; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % segments + 1;
            triangles[i * 3 + 2] = i + 1;
        }
        var mesh = new Mesh { name = "CastleLake" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EnsureFolder(GeneratedFolder);
        string path = GeneratedFolder + "/CastleLake.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        var lake = new GameObject(LakeName);
        SceneManager.MoveGameObjectToScene(lake, scene);
        lake.transform.position = new Vector3(info.root.position.x, info.waterLevel, info.root.position.z);
        lake.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = lake.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterialPath);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Fix winding if the lake faces down.
        if (Vector3.Dot(mesh.normals[0], Vector3.up) < 0f)
        {
            Array.Reverse(triangles);
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
        }
    }

    // ------------------------------------------------------------------ network

    struct NodeSpec
    {
        public string name; public ForestPathNetwork.NodeKind kind; public float u, v;
        public NodeSpec(string n, ForestPathNetwork.NodeKind k, float u, float v) { name = n; kind = k; this.u = u; this.v = v; }
    }

    // u: 0 = start → 1 = castle bridge, v: lateral (fraction of the start→goal distance).
    // Correct route S-J1-J2-J3-J4-J5-J6-G ; K1/K2 are longer loops ; D* are dead ends.
    static readonly NodeSpec[] Layout =
    {
        new NodeSpec("Départ", ForestPathNetwork.NodeKind.Start, 0f, 0f),
        new NodeSpec("J1", ForestPathNetwork.NodeKind.Junction, 0.10f, 0.08f),
        new NodeSpec("J2", ForestPathNetwork.NodeKind.Junction, 0.22f, 0.22f),
        new NodeSpec("J3", ForestPathNetwork.NodeKind.Junction, 0.36f, 0.38f),
        new NodeSpec("J4", ForestPathNetwork.NodeKind.Junction, 0.52f, 0.30f),
        new NodeSpec("J5", ForestPathNetwork.NodeKind.Junction, 0.66f, 0.18f),
        new NodeSpec("J6", ForestPathNetwork.NodeKind.Junction, 0.84f, 0.16f),
        new NodeSpec("K1", ForestPathNetwork.NodeKind.Junction, 0.20f, 0.44f),
        new NodeSpec("K2", ForestPathNetwork.NodeKind.Junction, 0.60f, 0.48f),
        new NodeSpec("Impasse A", ForestPathNetwork.NodeKind.DeadEnd, 0.18f, -0.04f),
        new NodeSpec("Impasse B", ForestPathNetwork.NodeKind.DeadEnd, 0.30f, 0.10f),
        new NodeSpec("Impasse C", ForestPathNetwork.NodeKind.DeadEnd, 0.42f, 0.56f),
        new NodeSpec("Impasse D", ForestPathNetwork.NodeKind.DeadEnd, 0.72f, 0.60f),
        new NodeSpec("Impasse E", ForestPathNetwork.NodeKind.DeadEnd, 0.74f, 0.04f),
        new NodeSpec("Impasse F", ForestPathNetwork.NodeKind.DeadEnd, 0.92f, 0.38f),
        new NodeSpec("Château", ForestPathNetwork.NodeKind.Goal, 1f, 0f),
    };

    static readonly (string, string)[] Links =
    {
        ("Départ", "J1"),
        ("J1", "J2"), ("J1", "Impasse A"), ("J1", "K1"),
        ("J2", "J3"), ("J2", "Impasse B"),
        ("K1", "J3"),
        ("J3", "J4"), ("J3", "Impasse C"),
        ("J4", "J5"), ("J4", "K2"),
        ("K2", "Impasse D"), ("K2", "J6"),
        ("J5", "J6"), ("J5", "Impasse E"),
        ("J6", "Château"), ("J6", "Impasse F"),
    };

    static GameObject BuildNetwork(Scene scene, List<Terrain> terrains, CastleInfo info, Vector3 start)
    {
        Vector3 goal = info.bridgeEnd + info.forward * 9f;
        goal.y = GroundHeight(terrains, goal, info.bridgeEnd.y);
        var obstacles = Obstacles(scene);
        List<Vector3[]> bestPolylines = null;
        Vector3[] bestNodes = null;
        int bestCollisions = int.MaxValue;
        foreach (float side in new[] { 1f, -1f })
        {
            int collisions = EvaluateLayout(terrains, info, start, goal, obstacles, side, out var nodes, out var polylines);
            if (collisions < bestCollisions)
            {
                bestCollisions = collisions;
                bestPolylines = polylines;
                bestNodes = nodes;
            }
        }
        if (bestCollisions > 0)
            Debug.LogWarning($"Trail network: {bestCollisions} trail samples cross an obstacle (OC / lake / terrain edge). " +
                             "Check the trails in the Scene view.");

        // Carve: level, paint, clear trees & grass.
        var roadLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(RoadLayerPath);
        for (int i = 0; i < bestPolylines.Count; i++)
        {
            EditorUtility.DisplayProgressBar("Castle & paths", $"Carving trail {i + 1}/{bestPolylines.Count}",
                0.6f + 0.3f * i / bestPolylines.Count);
            CarveTrail(terrains, bestPolylines[i], roadLayer);
        }
        foreach (var node in bestNodes)
            CarveClearing(terrains, node, 4.5f, roadLayer);

        // Runtime component with ground-snapped data.
        var root = new GameObject(NetworkName);
        SceneManager.MoveGameObjectToScene(root, scene);
        var network = root.AddComponent<ForestPathNetwork>();
        for (int i = 0; i < Layout.Length; i++)
        {
            Vector3 p = bestNodes[i];
            p.y = GroundHeight(terrains, p, p.y);
            network.nodes.Add(new ForestPathNetwork.Node { name = Layout[i].name, kind = Layout[i].kind, position = p });
        }
        for (int i = 0; i < Links.Length; i++)
        {
            var poly = bestPolylines[i];
            float length = 0f;
            for (int k = 0; k < poly.Length; k++)
            {
                poly[k].y = GroundHeight(terrains, poly[k], 0f);
                if (k > 0) length += Vector3.Distance(poly[k - 1], poly[k]);
            }
            network.edges.Add(new ForestPathNetwork.Edge
            {
                a = Index(Links[i].Item1), b = Index(Links[i].Item2), points = poly, length = length,
            });
        }
        return root;
    }

    static List<Bounds> Obstacles(Scene scene)
    {
        var obstacles = new List<Bounds>();
        foreach (var sceneRoot in scene.GetRootGameObjects())
            if (sceneRoot.name == "OC")
            {
                Bounds b = default; bool has = false;
                foreach (var r in sceneRoot.GetComponentsInChildren<Renderer>()) Encapsulate(ref b, ref has, r.bounds);
                if (has) { b.Expand(new Vector3(12f, 2000f, 12f)); obstacles.Add(b); }
            }
        return obstacles;
    }

    /// <summary>Lays out the network between start and goal on one side; returns the number of blocked trail samples.</summary>
    static int EvaluateLayout(List<Terrain> terrains, CastleInfo info, Vector3 start, Vector3 goal, List<Bounds> obstacles,
        float side, out Vector3[] nodes, out List<Vector3[]> polylines)
    {
        Vector3 s = Flat(start), g = Flat(goal);
        Vector3 along = g - s;
        float distance = along.magnitude;
        along /= distance;
        Vector3 left = new Vector3(-along.z, 0f, along.x);
        nodes = new Vector3[Layout.Length];
        for (int i = 0; i < Layout.Length; i++)
        {
            var spec = Layout[i];
            nodes[i] = spec.kind == ForestPathNetwork.NodeKind.Start ? s
                : spec.kind == ForestPathNetwork.NodeKind.Goal ? g
                : s + along * (spec.u * distance) + left * (spec.v * distance * side);
        }
        polylines = new List<Vector3[]>();
        int collisions = 0;
        for (int i = 0; i < Links.Length; i++)
        {
            var poly = TrailPolyline(nodes[Index(Links[i].Item1)], nodes[Index(Links[i].Item2)], i);
            polylines.Add(poly);
            foreach (var p in poly)
            {
                bool blocked = float.IsNaN(GroundHeight(terrains, p, float.NaN))
                               || (LakeRadius(info, p) < 1.1f && (p - g).magnitude > 20f);
                foreach (var o in obstacles) blocked |= o.Contains(new Vector3(p.x, o.center.y, p.z));
                if (blocked) collisions++;
            }
        }
        return collisions;
    }

    static int Index(string name) => Array.FindIndex(Layout, n => n.name == name);

    /// <summary>Winding trail between two nodes (deterministic per link).</summary>
    static Vector3[] TrailPolyline(Vector3 a, Vector3 b, int seed)
    {
        Vector3 d = b - a;
        float length = d.magnitude;
        Vector3 n = new Vector3(-d.z, 0f, d.x).normalized;
        var random = new System.Random(1000 + seed * 7919);
        float amp = Mathf.Min(6f, length * 0.09f) * (random.NextDouble() < 0.5 ? -1f : 1f);
        float amp2 = amp * 0.35f * (float)(random.NextDouble() * 2 - 1);
        float phase = (float)random.NextDouble() * Mathf.PI;
        int count = Mathf.Max(2, Mathf.CeilToInt(length / 2f)) + 1;
        var points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)(count - 1);
            float envelope = Mathf.Sin(t * Mathf.PI);
            float offset = Mathf.Sin(t * Mathf.PI) * amp + Mathf.Sin(t * Mathf.PI * 3f + phase) * amp2 * envelope;
            points[i] = a + d * t + n * offset;
        }
        return points;
    }

    static void CarveTrail(List<Terrain> terrains, Vector3[] poly, TerrainLayer roadLayer)
    {
        // Smoothed centreline height so the trail is drivable.
        var raw = new float[poly.Length];
        for (int i = 0; i < poly.Length; i++)
            raw[i] = GroundHeight(terrains, poly[i], 0f);
        var smooth = new float[poly.Length];
        for (int i = 0; i < poly.Length; i++)
        {
            float sum = 0f; int c = 0;
            for (int k = -4; k <= 4; k++)
            {
                int j = Mathf.Clamp(i + k, 0, poly.Length - 1);
                sum += raw[j]; c++;
            }
            smooth[i] = sum / c;
        }

        Rect rect = PolyRect(poly, LevelHalfWidth + LevelFalloff + 1f);
        foreach (var terrain in terrains)
        {
            EditHeights(terrain, rect, (x, z, h) =>
            {
                if (NearWater(x, z)) return h; // never reshape the stream bed
                float d = DistanceToPolyline(poly, smooth, new Vector3(x, 0f, z), out float center);
                if (d >= LevelHalfWidth + LevelFalloff) return h;
                float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LevelHalfWidth, LevelHalfWidth + LevelFalloff, d));
                return Mathf.Lerp(h, center, w);
            });
            Paint(terrain, roadLayer, rect, p =>
            {
                if (NearWater(p.x, p.z)) return 0f;
                float d = DistanceToPolyline(poly, smooth, p, out _);
                return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PathHalfWidth, PathHalfWidth + 1f, d));
            });
            RemoveTreesAndDetails(terrain, p => DistanceToPolyline(poly, smooth, p, out _) < TreeClearance,
                PolyRect(poly, TreeClearance + 1f));
        }
    }

    static void CarveClearing(List<Terrain> terrains, Vector3 center, float radius, TerrainLayer roadLayer)
    {
        var rect = new Rect(center.x - radius - 2f, center.z - radius - 2f, radius * 2f + 4f, radius * 2f + 4f);
        foreach (var terrain in terrains)
        {
            Paint(terrain, roadLayer, rect, p =>
                1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 1.5f, radius, (p - Flat(center)).magnitude)));
            RemoveTreesAndDetails(terrain, p => (p - Flat(center)).magnitude < radius + 1.5f, rect);
        }
    }

    static void CreateMarkers(Transform parent, ForestPathNetwork network)
    {
        var markers = new GameObject("Junction markers (désactiver pour une condition sans indices)").transform;
        markers.SetParent(parent, false);
        var wood = MarkerMaterial("Marker_Wood", new Color(0.36f, 0.24f, 0.14f));
        var plank = MarkerMaterial("Marker_Plank", new Color(0.62f, 0.48f, 0.3f));
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        foreach (var node in network.nodes)
        {
            if (node.kind == ForestPathNetwork.NodeKind.Start)
                continue;
            int index = network.nodes.IndexOf(node), degree = 0;
            foreach (var e in network.edges)
                if (e.a == index || e.b == index) degree++;
            if (node.kind == ForestPathNetwork.NodeKind.Junction && degree <= 2)
                continue; // a bend, not a choice
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = $"Marker {node.name}";
            UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
            post.transform.SetParent(markers, false);
            // Beside the trail, not on it.
            post.transform.position = node.position + new Vector3(2.6f, 0.8f, 2.6f);
            post.transform.localScale = new Vector3(0.14f, 0.8f, 0.14f);
            post.GetComponent<Renderer>().sharedMaterial = wood;

            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "Sign";
            UnityEngine.Object.DestroyImmediate(sign.GetComponent<Collider>());
            sign.transform.SetParent(markers, false);
            sign.transform.position = node.position + new Vector3(2.6f, 1.7f, 2.6f);
            sign.transform.localScale = new Vector3(1.3f, 0.45f, 0.06f);
            sign.GetComponent<Renderer>().sharedMaterial = plank;
            sign.transform.SetParent(post.transform, true);

            foreach (float face in new[] { 0f, 180f })
            {
                var label = new GameObject("Label");
                label.transform.SetParent(sign.transform, false);
                label.transform.localPosition = new Vector3(0f, 0f, face == 0f ? -0.6f : 0.6f);
                label.transform.localRotation = Quaternion.Euler(0f, face, 0f);
                label.transform.localScale = new Vector3(1f / 1.3f, 1f / 0.45f, 1f) * 0.05f;
                var text = label.AddComponent<TextMesh>();
                text.text = node.name;
                text.font = font;
                text.fontSize = 64;
                text.characterSize = 0.5f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = node.kind == ForestPathNetwork.NodeKind.DeadEnd ? new Color(0.5f, 0.05f, 0.05f) : Color.black;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }
    }

    static Material MarkerMaterial(string name, Color color)
    {
        EnsureFolder(GeneratedFolder);
        string path = $"{GeneratedFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    // ------------------------------------------------------------------ terrain helpers

    static void EditHeights(Terrain terrain, Rect rect, Func<float, float, float, float> f)
    {
        var data = terrain.terrainData;
        Vector3 pos = terrain.transform.position, size = data.size;
        int res = data.heightmapResolution;
        if (!Range(rect.xMin, rect.xMax, pos.x, size.x, res, out int x0, out int x1)) return;
        if (!Range(rect.yMin, rect.yMax, pos.z, size.z, res, out int z0, out int z1)) return;
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        var heights = data.GetHeights(x0, z0, w, h);
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float wx = pos.x + (x0 + x) / (float)(res - 1) * size.x;
                float wz = pos.z + (z0 + z) / (float)(res - 1) * size.z;
                float current = pos.y + heights[z, x] * size.y;
                heights[z, x] = Mathf.Clamp01((f(wx, wz, current) - pos.y) / size.y);
            }
        data.SetHeightsDelayLOD(x0, z0, heights);
    }

    static void Paint(Terrain terrain, TerrainLayer layer, Rect rect, Func<Vector3, float> weight)
    {
        if (layer == null) return;
        var data = terrain.terrainData;
        Vector3 pos = terrain.transform.position, size = data.size;
        int res = data.alphamapResolution;
        if (!Range(rect.xMin, rect.xMax, pos.x, size.x, res, out int x0, out int x1)) return;
        if (!Range(rect.yMin, rect.yMax, pos.z, size.z, res, out int z0, out int z1)) return;

        var layers = new List<TerrainLayer>(data.terrainLayers);
        int index = layers.IndexOf(layer);
        if (index < 0)
        {
            layers.Add(layer);
            data.terrainLayers = layers.ToArray();
            index = layers.Count - 1;
        }
        int w = x1 - x0 + 1, h = z1 - z0 + 1, count = data.alphamapLayers;
        var maps = data.GetAlphamaps(x0, z0, w, h);
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector3(pos.x + (x0 + x + 0.5f) / res * size.x, 0f, pos.z + (z0 + z + 0.5f) / res * size.z);
                float target = weight(p);
                if (target <= maps[z, x, index]) continue;
                float others = 1f - maps[z, x, index];
                float scale = others > 0.0001f ? (1f - target) / others : 0f;
                for (int l = 0; l < count; l++)
                    maps[z, x, l] = l == index ? target : maps[z, x, l] * scale;
            }
        data.SetAlphamaps(x0, z0, maps);
    }

    static void RemoveTreesAndDetails(Terrain terrain, Func<Vector3, bool> inside, Rect rect)
    {
        var data = terrain.terrainData;
        Vector3 pos = terrain.transform.position, size = data.size;
        var trees = data.treeInstances;
        var kept = new List<TreeInstance>(trees.Length);
        foreach (var tree in trees)
        {
            var p = new Vector3(pos.x + tree.position.x * size.x, 0f, pos.z + tree.position.z * size.z);
            if (!rect.Contains(new Vector2(p.x, p.z)) || !inside(p))
                kept.Add(tree);
        }
        if (kept.Count != trees.Length)
            data.SetTreeInstances(kept.ToArray(), true);

        int res = data.detailResolution;
        if (data.detailPrototypes.Length == 0) return;
        if (!Range(rect.xMin, rect.xMax, pos.x, size.x, res, out int x0, out int x1)) return;
        if (!Range(rect.yMin, rect.yMax, pos.z, size.z, res, out int z0, out int z1)) return;
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        var mask = new bool[h, w];
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
                mask[z, x] = inside(new Vector3(pos.x + (x0 + x + 0.5f) / res * size.x, 0f, pos.z + (z0 + z + 0.5f) / res * size.z));
        for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
        {
            var detail = data.GetDetailLayer(x0, z0, w, h, layer);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                    if (mask[z, x]) detail[z, x] = 0;
            data.SetDetailLayer(x0, z0, layer, detail);
        }
    }

    static void SnapTrees(Terrain terrain)
    {
        var data = terrain.terrainData;
        var trees = data.treeInstances;
        bool changed = false;
        for (int i = 0; i < trees.Length; i++)
        {
            float y = data.GetInterpolatedHeight(trees[i].position.x, trees[i].position.z) / data.size.y;
            if (Mathf.Abs(y - trees[i].position.y) > 0.0005f)
            {
                trees[i].position.y = y;
                changed = true;
            }
        }
        if (changed)
            data.SetTreeInstances(trees, false);
    }

    static bool Range(float min, float max, float origin, float size, int res, out int i0, out int i1)
    {
        i0 = Mathf.Clamp(Mathf.FloorToInt((min - origin) / size * (res - 1)), 0, res - 1);
        i1 = Mathf.Clamp(Mathf.CeilToInt((max - origin) / size * (res - 1)), 0, res - 1);
        return max >= origin && min <= origin + size && i1 >= i0;
    }

    static float GroundHeight(List<Terrain> terrains, Vector3 p, float fallback)
    {
        foreach (var terrain in terrains)
        {
            Vector3 pos = terrain.transform.position, size = terrain.terrainData.size;
            if (p.x >= pos.x && p.x <= pos.x + size.x && p.z >= pos.z && p.z <= pos.z + size.z)
                return terrain.SampleHeight(p) + pos.y;
        }
        return fallback;
    }

    static List<Terrain> AllTerrains(Scene scene)
    {
        var list = new List<Terrain>();
        foreach (var root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<Terrain>(true));
        return list;
    }

    static Terrain FindTerrain(List<Terrain> terrains, string name) => terrains.Find(t => t.name == name);

    // ------------------------------------------------------------------ backups

    static string BackupPath(TerrainData data)
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data));
        return Path.Combine(project, "Backups", "TerrainData", $"{data.name}_{guid}.asset");
    }

    static void CreateBackup(TerrainData data)
    {
        string asset = AssetDatabase.GetAssetPath(data);
        if (string.IsNullOrEmpty(asset)) return;
        string backup = BackupPath(data);
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        AssetDatabase.SaveAssetIfDirty(data);
        File.Copy(Path.GetFullPath(asset), backup, true);
    }

    static bool RestoreBackup(TerrainData data)
    {
        string asset = AssetDatabase.GetAssetPath(data);
        if (string.IsNullOrEmpty(asset)) return false;
        string backup = BackupPath(data);
        if (!File.Exists(backup)) return false;
        File.Copy(backup, Path.GetFullPath(asset), true);
        AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate);
        return true;
    }

    // ------------------------------------------------------------------ geometry

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static void Encapsulate(ref Bounds bounds, ref bool has, Bounds add)
    {
        if (!has) { bounds = add; has = true; }
        else bounds.Encapsulate(add);
    }

    static IEnumerable<Vector3> Corners(Bounds b)
    {
        for (int i = 0; i < 8; i++)
            yield return b.center + Vector3.Scale(b.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
    }

    static Rect PolyRect(Vector3[] poly, float margin)
    {
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var p in poly)
        {
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }
        return Rect.MinMaxRect(minX - margin, minZ - margin, maxX + margin, maxZ + margin);
    }

    static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return (a + ab * t - p).magnitude;
    }

    /// <summary>Flat distance to the polyline and the interpolated centreline height at the closest point.</summary>
    static float DistanceToPolyline(Vector3[] poly, float[] heights, Vector3 p, out float height)
    {
        float best = float.MaxValue;
        height = heights[0];
        for (int i = 0; i < poly.Length - 1; i++)
        {
            Vector3 a = poly[i], b = poly[i + 1];
            // Cheap reject.
            float minX = Mathf.Min(a.x, b.x) - 6f, maxX = Mathf.Max(a.x, b.x) + 6f;
            float minZ = Mathf.Min(a.z, b.z) - 6f, maxZ = Mathf.Max(a.z, b.z) + 6f;
            if (p.x < minX || p.x > maxX || p.z < minZ || p.z > maxZ) continue;
            Vector3 ab = new Vector3(b.x - a.x, 0f, b.z - a.z);
            Vector3 ap = new Vector3(p.x - a.x, 0f, p.z - a.z);
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
            float d = (ab * t - ap).sqrMagnitude;
            if (d < best)
            {
                best = d;
                height = Mathf.Lerp(heights[i], heights[i + 1], t);
            }
        }
        return best == float.MaxValue ? float.MaxValue : Mathf.Sqrt(best);
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
