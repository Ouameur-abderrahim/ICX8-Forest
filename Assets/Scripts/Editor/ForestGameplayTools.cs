using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ForestGameplayTools
{
    const string MainScene = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";

    [MenuItem("Tools/Forest/Configure Main Gameplay")]
    public static void ConfigureMain()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != MainScene)
        {
            Debug.LogWarning("Open Scene MAIN in edit mode before configuring forest gameplay.");
            return;
        }
        ForestGameSetup setup = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            setup = root.GetComponentInChildren<ForestGameSetup>(true);
            if (setup != null)
                break;
        }
        if (setup == null)
        {
            var root = new GameObject("Forest Gameplay - Robot and Rain Forest SFX");
            Undo.RegisterCreatedObjectUndo(root, "Add forest gameplay");
            setup = Undo.AddComponent<ForestGameSetup>(root);
        }
        var serialized = new SerializedObject(setup);
        serialized.FindProperty("breeze").objectReferenceValue = Clip("Forest/Breeze Long");
        serialized.FindProperty("crickets").objectReferenceValue = Clip("Animal/Cricket Long");
        AssignClips(serialized, "wildlife", "Animal/Frog Short", "Animal/Owl Howling", "Animal/Cricket 1");
        AssignClips(serialized, "grass", "Footstep/Grass Footstep Short 1", "Footstep/Grass Footstep Short 2",
            "Footstep/Grass Footstep Short 3", "Footstep/Grass Footstep Short 4");
        AssignClips(serialized, "branches", "Forest/Branch Snap Short 1", "Forest/Branch Snap 2", "Forest/Branch Snap 3");
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Forest gameplay configured: terrestrial robot and 12 Rain Forest SFX references saved in Main.");
    }

    static AudioClip Clip(string name)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Rain Forest SFX/" + name + ".wav");
        if (clip == null)
            throw new System.InvalidOperationException("Missing Rain Forest clip: " + name);
        return clip;
    }

    static void AssignClips(SerializedObject serialized, string name, params string[] paths)
    {
        var property = serialized.FindProperty(name);
        property.arraySize = paths.Length;
        for (int i = 0; i < paths.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = Clip(paths[i]);
    }
}
