#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off helper that adds the Walker test content (two Walker NPCs and a few obstacles) to
// Sandbox_Viseth. Skips if the content is already there, so running it twice changes nothing.
public static class VisethWalkerSetup
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const string PrefabFolder = "Assets/_Pizzaer/Prefabs/Gameplay";
    public const string RootName = "WalkerTest";

    [MenuItem("Pizzaer/Setup Viseth Walker Test")]
    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (GameObject.Find(RootName) != null)
        {
            Debug.Log($"[NPC] {RootName} already exists in {ScenePath}; nothing changed.");
            return;
        }

        var root = new GameObject(RootName);
        AddWalker(root.transform, "NPC_Beach", new Vector3(-12f, 0f, 0f));
        AddWalker(root.transform, "NPC_Punk", new Vector3(0f, 0f, 0f));

        // The ground strip is 10 m deep, so a 6 m roaming radius also reaches its edges.
        AddBlock(root.transform, "Box_A", PrimitiveType.Cube, new Vector3(-10.5f, 0.5f, 1.5f), new Vector3(1.5f, 1f, 1.5f));
        AddBlock(root.transform, "Wall_A", PrimitiveType.Cube, new Vector3(-1.5f, 0.75f, -1f), new Vector3(0.3f, 1.5f, 4f));
        AddBlock(root.transform, "Pillar_A", PrimitiveType.Cylinder, new Vector3(2f, 1f, 1.5f), new Vector3(0.8f, 1f, 0.8f));
        AddBlock(root.transform, "Box_B", PrimitiveType.Cube, new Vector3(-14f, 0.5f, -2f), new Vector3(1f, 1f, 3f));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[NPC] Added {RootName} to {ScenePath}");
    }

    static void AddWalker(Transform parent, string prefabName, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{prefabName}.prefab");
        if (prefab == null)
        {
            Debug.LogError($"[NPC] Prefab not found: {prefabName}. Run Pizzaer/Build NPC Prefabs first.");
            return;
        }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.position = position; // role stays at the prefab default, Walker
    }

    static void AddBlock(Transform parent, string blockName, PrimitiveType type, Vector3 position, Vector3 scale)
    {
        GameObject block = GameObject.CreatePrimitive(type);
        block.name = blockName;
        block.transform.SetParent(parent, false);
        block.transform.position = position;
        block.transform.localScale = scale;
    }
}
#endif
