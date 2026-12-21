#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off helper that fixes the pizza in Sandbox_Viseth: swaps the placeholder Sphere for the real
// Pizza prefab and moves the player's hold point to the front of the chest at normal scale.
// Run it again and it changes nothing (each step checks whether it is already done).
public static class VisethPizzaSetup
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const string PizzaPrefabPath = "Assets/_Pizzaer/Prefabs/Environment/Pizza.prefab";
    const string PlaceholderName = "Sphere";

    // Pizza.prefab has root scale 4 and its box measures about 1.38 m wide at that scale, so scale 1
    // gives about 0.35 m. The hold points of the player and of the customers have world scale 1,
    // so the same scale gives the same size in every hand.
    const float PizzaScale = 1f;

    // Hold point in the player's own space (the root is 2 m tall and faces +Z):
    // in front of the chest, about hand height. The pizza's pivot is at its base, so it sits on top of the point.
    static readonly Vector3 HoldLocalPosition = new Vector3(0f, 1.05f, 0.5f);

    [MenuItem("Pizzaer/Setup Viseth Pizza")]
    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool changed = ReplacePlaceholderPizza();
        changed |= FixPlayerHoldPoint();
        if (!changed)
        {
            Debug.Log($"[NPC] Pizza already set up in {ScenePath}; nothing changed.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[NPC] Pizza set up in {ScenePath}");
    }

    static bool ReplacePlaceholderPizza()
    {
        PizzaPickUp placeholder = null;
        foreach (PizzaPickUp p in Object.FindObjectsByType<PizzaPickUp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (PrefabUtility.GetPrefabInstanceStatus(p.gameObject) != PrefabInstanceStatus.NotAPrefab) continue;
            if (p.name == PlaceholderName) placeholder = p;
        }
        if (placeholder == null) return false;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PizzaPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[NPC] Pizza prefab not found at {PizzaPrefabPath}. Nothing was changed.");
            return false;
        }

        // Rest on whatever is under the placeholder; if nothing is, keep the placeholder's underside height.
        Vector3 spot = placeholder.transform.position;
        float bottom = spot.y - 0.5f;
        if (Physics.Raycast(spot, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore)) bottom = hit.point.y;
        spot.y = bottom;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.position = spot;
        instance.transform.localScale = Vector3.one * PizzaScale;
        var pizza = instance.GetComponent<PizzaPickUp>();

        // Every zone that pointed at the placeholder (the Shop zone, the House zones, the one inside Core_GameManager).
        foreach (InteractZone z in Object.FindObjectsByType<InteractZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (z.pizza != placeholder) continue;
            var so = new SerializedObject(z);
            so.FindProperty("pizza").objectReferenceValue = pizza;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Object.DestroyImmediate(placeholder.gameObject);
        return true;
    }

    static bool FixPlayerHoldPoint()
    {
        GameObject hold = GameObject.Find("PizaHoldPoint");
        if (hold == null)
        {
            Debug.LogWarning("[NPC] No 'PizaHoldPoint' in Sandbox_Viseth; the player's hold point was left alone.");
            return false;
        }
        Transform parent = hold.transform.parent;
        if (parent == null || parent.GetComponentInParent<PlayerMovement>() == null)
        {
            Debug.LogWarning("[NPC] 'PizaHoldPoint' is not under the player; it was left alone.");
            return false;
        }

        // Keep the WORLD scale at 1 whatever the parent's scale is.
        Vector3 ps = parent.lossyScale;
        Vector3 scale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);
        Vector3 position = new Vector3(HoldLocalPosition.x / ps.x, HoldLocalPosition.y / ps.y, HoldLocalPosition.z / ps.z);
        Transform t = hold.transform;
        if (Approximately(t.localPosition, position) && Approximately(t.localScale, scale) && t.localRotation == Quaternion.identity) return false;

        t.localPosition = position;
        t.localRotation = Quaternion.identity;
        t.localScale = scale;
        return true;
    }

    static bool Approximately(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-8f;
}
#endif
