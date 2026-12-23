#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off helper that adds the Customer test content to Sandbox_Viseth: one Customer NPC beside each
// house, so the right house, the wrong house and a second order can all be tried in Play mode.
// Skips if the content is already there, so running it twice changes nothing.
public static class VisethCustomerSetup
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const string PrefabFolder = "Assets/_Pizzaer/Prefabs/Gameplay";
    public const string RootName = "CustomerTest";

    // Beside the drop spot, on the side away from where the player comes from, so the customer never blocks the way in.
    static readonly Vector3 OffsetFromDropSpot = new Vector3(-1f, 0f, 0.3f);

    [MenuItem("Pizzaer/Setup Viseth Customer Test")]
    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (GameObject.Find(RootName) != null)
        {
            Debug.Log($"[NPC] {RootName} already exists in {ScenePath}; nothing changed.");
            return;
        }

        InteractZone house1 = FindHouse(1);
        InteractZone house2 = FindHouse(2);
        if (house1 == null || house2 == null)
        {
            Debug.LogError("[NPC] Sandbox_Viseth needs House zones with house numbers 1 and 2. Nothing was added.");
            return;
        }

        var root = new GameObject(RootName);
        AddCustomer(root.transform, "NPC_Suit", "Customer_House1", house1);
        AddCustomer(root.transform, "NPC_Casual_2", "Customer_House2", house2);
        WireShopHoldPoint();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[NPC] Added {RootName} to {ScenePath}");
    }

    static InteractZone FindHouse(int number)
    {
        foreach (InteractZone z in Object.FindObjectsByType<InteractZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (z.zoneType == ZoneType.House && z.houseNumber == number) return z;
        return null;
    }

    static void AddCustomer(Transform parent, string prefabName, string instanceName, InteractZone house)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{prefabName}.prefab");
        if (prefab == null)
        {
            Debug.LogError($"[NPC] Prefab not found: {prefabName}. Run Pizzaer/Build NPC Prefabs first.");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = instanceName;
        Vector3 spot = house.dropSpot != null ? house.dropSpot.position : house.transform.position;
        instance.transform.position = new Vector3(spot.x + OffsetFromDropSpot.x, 0f, spot.z + OffsetFromDropSpot.z);
        FacePlayerStart(instance.transform);

        var role = new SerializedObject(instance.GetComponent<NPC>()).FindProperty("role");
        role.serializedObject.Update();
        role.enumValueIndex = (int)NPCRole.Customer;
        role.serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    // The player walks in from where it starts, so that is the most likely direction to be looking at.
    static void FacePlayerStart(Transform npc)
    {
        var player = Object.FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;
        Vector3 toPlayer = player.transform.position - npc.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.01f) npc.rotation = Quaternion.LookRotation(toPlayer, Vector3.up);
    }

    // The sandbox's Shop zone has no hold point, so pressing E at the shop would only log a warning.
    // The loop needs the pickup to work, so the player's existing hold point is wired in.
    static void WireShopHoldPoint()
    {
        GameObject hold = GameObject.Find("PizaHoldPoint");
        if (hold == null)
        {
            Debug.LogWarning("[NPC] No 'PizaHoldPoint' in Sandbox_Viseth; the Shop zone's Hold Point was left empty.");
            return;
        }
        foreach (InteractZone z in Object.FindObjectsByType<InteractZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (z.zoneType != ZoneType.Shop || z.holdPoint != null) continue;
            z.holdPoint = hold.transform;
            EditorUtility.SetDirty(z);
        }
    }
}
#endif
