using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Places RoboSphère (Assets/RobotSphere) as the forest guide and adds the museum lights to the castle.</summary>
public static class GuideRobotTools
{
    const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string RobotPrefab = "Assets/RobotSphere/Assets/Prefab/robotSphere.prefab";
    const string GuideName = "Guide - RoboSphère";
    const string MuseumLightsName = "Museum Lights";
    const string AutoKey = "ICX8.GuideRobot.Placed.v1";
    const float GuideHeight = 0.9f;

    [InitializeOnLoadMethod]
    static void AutoPlaceOnce()
    {
        if (EditorPrefs.GetBool(AutoKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (Place())
                EditorPrefs.SetBool(AutoKey, true);
        };
    }

    [MenuItem("Tools/Forest/Place Guide Robot (RoboSphère) and Museum Lights")]
    static void PlaceMenu() => Place();

    internal static bool Place()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before placing the guide.");
            return false;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefab);
        Transform start = null, castle = null;
        ForestPathNetwork network = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Player Start") start = root.transform;
            if (root.name == "Castle - island") castle = root.transform;
            if (network == null) network = root.GetComponentInChildren<ForestPathNetwork>();
            if (root.name == GuideName) Object.DestroyImmediate(root);
        }
        if (prefab == null || start == null || castle == null || network == null)
        {
            Debug.LogWarning("Guide needs the RobotSphere prefab, Player Start, the castle and the path network.");
            return false;
        }

        // ---- Guide robot
        var guide = new GameObject(GuideName);
        SceneManager.MoveGameObjectToScene(guide, scene);
        Vector3 position = start.position + start.right * 2.5f + start.forward * 1.5f;
        position.y = GroundHeight(position);
        guide.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-start.right, Vector3.up));

        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, guide.transform);
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Model";
        // The demo script reads the legacy Input Manager (disabled in this project): remove it.
        foreach (var script in model.GetComponentsInChildren<RobotFreeAnim>(true))
            Object.DestroyImmediate(script);
        var animator = model.GetComponent<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        ConvertToUrp(model);
        Bounds bounds = WorldBounds(model);
        if (bounds.size.y > 0.0001f)
        {
            float factor = GuideHeight / bounds.size.y;
            model.transform.localScale *= factor;
            bounds = WorldBounds(model);
            model.transform.position += new Vector3(guide.transform.position.x - bounds.center.x, guide.transform.position.y - bounds.min.y,
                guide.transform.position.z - bounds.center.z);
        }

        var eye = new GameObject("Eye Light").AddComponent<Light>();
        eye.transform.SetParent(guide.transform, false);
        eye.transform.localPosition = new Vector3(0f, GuideHeight * 0.7f, 0.35f);
        eye.type = LightType.Point;
        eye.range = 4f;
        eye.intensity = 1.2f;
        eye.color = new Color(0.3f, 0.75f, 1f);
        eye.shadows = LightShadows.None;

        var lamp = new GameObject("Flashlight").AddComponent<Light>();
        lamp.transform.SetParent(guide.transform, false);
        lamp.transform.localPosition = new Vector3(0f, GuideHeight * 0.75f, 0.3f);
        lamp.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        lamp.type = LightType.Spot;
        lamp.range = 28f;
        lamp.spotAngle = 65f;
        lamp.innerSpotAngle = 35f;
        lamp.intensity = 0f;
        lamp.color = new Color(1f, 0.93f, 0.8f);
        lamp.shadows = LightShadows.Soft;

        var voice = guide.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0.85f;
        voice.minDistance = 3f;
        voice.maxDistance = 40f;
        voice.rolloffMode = AudioRolloffMode.Linear;

        // ---- Museum lights (castle = museum)
        var museum = CreateMuseumLights(castle, network);

        // ---- Behaviour
        var behaviour = guide.AddComponent<ForestGuideRobot>();
        var so = new SerializedObject(behaviour);
        so.FindProperty("network").objectReferenceValue = network;
        so.FindProperty("museum").objectReferenceValue = museum;
        so.FindProperty("animator").objectReferenceValue = animator;
        so.FindProperty("eyeLight").objectReferenceValue = eye;
        so.FindProperty("flashlight").objectReferenceValue = lamp;
        so.FindProperty("voice").objectReferenceValue = voice;
        var discoveries = new (string clip, string text)[]
        {
            ("Animal/Owl Howling", "Écoute… une chouette hulule dans les grands arbres."),
            ("Animal/Frog Short", "Des grenouilles ! Il y a de l'eau tout près d'ici."),
            ("Animal/Cricket 1", "Les grillons chantent : ils adorent les clairières chaudes."),
            ("Forest/Branch Snap 2", "Une branche a craqué… un animal nous observe peut-être."),
            ("Forest/Breeze Long", "Le vent se lève dans les feuillages. Respire l'air de la forêt."),
        };
        var clips = so.FindProperty("discoveryClips");
        var texts = so.FindProperty("discoveryTexts");
        clips.arraySize = discoveries.Length;
        texts.arraySize = discoveries.Length;
        for (int i = 0; i < discoveries.Length; i++)
        {
            clips.GetArrayElementAtIndex(i).objectReferenceValue = Clip(discoveries[i].clip);
            texts.GetArrayElementAtIndex(i).stringValue = discoveries[i].text;
        }
        so.FindProperty("nightAmbience").objectReferenceValue = Clip("Animal/Cricket Long");
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = guide;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"RoboSphère guide placed at {position}; museum lights added to the castle.");
        return true;
    }

    static MuseumLighting CreateMuseumLights(Transform castle, ForestPathNetwork network)
    {
        var old = castle.Find(MuseumLightsName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(MuseumLightsName).transform;
        root.SetParent(castle, false);

        // Island extent from the castle buildings (walls, towers, church).
        Bounds b = default;
        bool has = false;
        foreach (var r in castle.GetComponentsInChildren<Renderer>(false))
        {
            string n = r.name.ToLowerInvariant();
            if (!(n.StartsWith("tower") || n.StartsWith("wallhouse") || n.StartsWith("church"))) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) b = new Bounds(castle.position + Vector3.up * 15f, new Vector3(80f, 30f, 80f));

        var lights = new List<Light>();
        var intensities = new List<float>();
        void Add(string name, Vector3 world, float range, float intensity, Color color)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(root, true);
            light.transform.position = world;
            light.type = LightType.Point;
            light.range = range;
            light.color = color;
            light.intensity = 0f;
            light.enabled = false;
            light.shadows = LightShadows.None;
            lights.Add(light);
            intensities.Add(intensity);
        }

        Color warm = new Color(1f, 0.78f, 0.45f);
        float radius = Mathf.Min(b.extents.x, b.extents.z) * 0.75f;
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            Add($"Museum lamp {i + 1}", b.center + new Vector3(Mathf.Cos(a) * radius, -b.extents.y * 0.3f, Mathf.Sin(a) * radius), 45f, 14f, warm);
        }
        Add("Museum courtyard", b.center + Vector3.up * 2f, 60f, 18f, warm);

        // Lanterns at the bridge entrance (goal node of the trail network).
        var goal = network.nodes.Find(n => n.kind == ForestPathNetwork.NodeKind.Goal);
        if (goal != null)
        {
            Vector3 towardCastle = new Vector3(castle.position.x - goal.position.x, 0f, castle.position.z - goal.position.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, towardCastle) * 3f;
            Add("Bridge lantern L", goal.position + towardCastle * 6f + side + Vector3.up * 2.5f, 14f, 6f, warm);
            Add("Bridge lantern R", goal.position + towardCastle * 6f - side + Vector3.up * 2.5f, 14f, 6f, warm);
        }

        var lighting = root.gameObject.AddComponent<MuseumLighting>();
        lighting.Configure(lights.ToArray(), intensities.ToArray());
        EditorUtility.SetDirty(lighting);
        return lighting;
    }

    /// <summary>The RobotSphere materials use the built-in Standard shaders (pink in URP): URP Lit copies.</summary>
    static void ConvertToUrp(GameObject model)
    {
        const string folder = "Assets/RobotSphere/URP";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/RobotSphere", "URP");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var converted = new Dictionary<Material, Material>();
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            var shared = renderer.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                var src = shared[i];
                if (src == null || src.shader == lit) continue;
                if (!converted.TryGetValue(src, out var dst))
                {
                    string path = $"{folder}/{src.name}_URP.mat";
                    dst = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (dst == null)
                    {
                        dst = new Material(lit) { name = src.name + "_URP" };
                        if (src.HasProperty("_MainTex")) dst.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                        if (src.HasProperty("_Color")) dst.SetColor("_BaseColor", src.GetColor("_Color"));
                        if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
                        {
                            dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                            dst.EnableKeyword("_NORMALMAP");
                        }
                        if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap") != null)
                        {
                            dst.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                            dst.EnableKeyword("_METALLICSPECGLOSSMAP");
                        }
                        if (src.HasProperty("_Metallic")) dst.SetFloat("_Metallic", src.GetFloat("_Metallic"));
                        if (src.HasProperty("_Glossiness")) dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
                        if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION"))
                        {
                            dst.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
                            if (src.HasProperty("_EmissionMap")) dst.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
                            dst.EnableKeyword("_EMISSION");
                            dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        }
                        // Transparent visor (Standard rendering mode Fade / Transparent).
                        if (src.HasProperty("_Mode") && src.GetFloat("_Mode") >= 2f)
                        {
                            dst.SetFloat("_Surface", 1f);
                            dst.SetFloat("_Blend", 0f);
                            dst.SetOverrideTag("RenderType", "Transparent");
                            dst.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                            dst.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                            dst.SetFloat("_ZWrite", 0f);
                            dst.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            dst.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        }
                        AssetDatabase.CreateAsset(dst, path);
                    }
                    converted[src] = dst;
                }
                shared[i] = dst;
            }
            renderer.sharedMaterials = shared;
        }
        AssetDatabase.SaveAssets();
    }

    static AudioClip Clip(string name) =>
        AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Rain Forest SFX/" + name + ".wav");

    static Bounds WorldBounds(GameObject go)
    {
        Bounds b = default;
        bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static float GroundHeight(Vector3 p)
    {
        foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            Vector3 min = terrain.transform.position, size = terrain.terrainData.size;
            if (p.x >= min.x && p.x <= min.x + size.x && p.z >= min.z && p.z <= min.z + size.z)
                return terrain.SampleHeight(p) + min.y;
        }
        return p.y;
    }
}
