using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Rollback of the stone-paving experiment: restores the castle island ground's original materials.</summary>
public static partial class CastleAndPathsTools
{
    const string GroundRestoreKey = "ICX8.CastleGround.Restore.v1";

    [InitializeOnLoadMethod]
    static void AutoRestoreGroundOnce()
    {
        if (EditorPrefs.GetBool(GroundRestoreKey, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (UnityEngine.Object.FindAnyObjectByType<ICX8.Forest.ForestExperienceManager>() != null) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != MainScene)
                return;
            if (RestoreOriginalGround())
                EditorPrefs.SetBool(GroundRestoreKey, true);
        };
    }

    [MenuItem("Tools/Forest/Castle Ground: Restore Original")]
    static void RestoreGroundMenu() => RestoreOriginalGround();

    static bool RestoreOriginalGround()
    {
        var scene = SceneManager.GetActiveScene();
        GameObject castle = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == CastleRootName) castle = root;
        if (castle == null)
            return false;

        int restored = 0;
        foreach (var renderer in castle.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.name.ToLowerInvariant().StartsWith("ground")) continue;
            var property = new SerializedObject(renderer).FindProperty("m_Materials");
            if (property != null && property.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
                restored++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.DeleteAsset(CastleFolder + "/Generated");
        Debug.Log($"Castle ground restored to its original materials ({restored} renderer(s)).");
        return true;
    }
}
