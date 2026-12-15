#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Measurement pass for Town 2.
// Writes real world-space numbers (transforms, lossyScale, renderer / collider
// bounds) for every map root and for the objects the level setup generated,
// so placements can be derived from the scene instead of guessed.
[InitializeOnLoad]
public static class Town2Audit
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Town 2.unity";
    const string TownPath = "Assets/_Pizzaer/Scenes/Town.unity";

    static Town2Audit()
    {
        EditorApplication.delayCall += AutoRun;
    }

    static void AutoRun()
    {
        if (Application.isBatchMode) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != ScenePath) return;

        Audit();
    }

    [MenuItem("Tools/PIZZAER/Audit Town 2")]
    public static void Audit()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != ScenePath)
        {
            Debug.LogWarning("[PIZZAER] Open Town 2 before auditing it.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== TOWN 2 AUDIT ===");
        sb.AppendLine("unity=" + Application.unityVersion);
        sb.AppendLine();

        WriteRoots(scene, sb);
        WritePlayer(scene, sb);
        WriteMapRoot(scene, "Tiles", sb);
        WriteMapRoot(scene, "Roads", sb);
        WriteMapRoot(scene, "City Props", sb);
        WriteMapRoot(scene, "Vehicles", sb);
        WriteMapRoot(scene, "Environment", sb);
        WriteBuildings(scene, sb);
        WriteGenerated(scene, sb);
        WriteTownReference(sb);

        string path = Path.Combine(Path.GetTempPath(), "pizzaer_town2_audit.txt");
        try
        {
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[PIZZAER] Town 2 audit written to " + path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PIZZAER] Could not write audit file: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- sections

    static void WriteRoots(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("--- ROOTS ---");
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds b;
            bool has = TryGetRendererBounds(root, out b);

            sb.AppendLine(root.name +
                          " | active=" + root.activeSelf +
                          " | scale=" + V(root.transform.lossyScale) +
                          " | renderers=" + renderers.Length +
                          (has ? " | bounds=" + Box(b) : " | bounds=none"));
        }
        sb.AppendLine();
    }

    static void WritePlayer(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("--- PLAYER ---");

        PlayerMovement player = FindInScene<PlayerMovement>(scene);
        if (player == null)
        {
            sb.AppendLine("PlayerMovement: NOT FOUND");
            sb.AppendLine();
            return;
        }

        Transform t = player.transform;
        sb.AppendLine("PlayerMovement on: " + FullPath(t));
        sb.AppendLine("  worldPos=" + V(t.position) + " | lossyScale=" + V(t.lossyScale) +
                      " | euler=" + V(t.eulerAngles));

        Transform root = t;
        while (root.parent != null && root.parent.GetComponentInParent<Canvas>() == null && root.parent.name != "Gameplay")
        {
            // walk up to the top of the player hierarchy (usually Player-with-Cam)
            if (root.parent.GetComponent<PlayerMovement>() != null) break;
            root = root.parent;
            if (root.parent == null) break;
        }

        sb.AppendLine("  hierarchy root guess: " + FullPath(root) + " pos=" + V(root.position));

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc == null) cc = player.GetComponentInParent<CharacterController>();
        if (cc != null)
        {
            sb.AppendLine("  CharacterController: center=" + V(cc.center) + " radius=" + cc.radius +
                          " height=" + cc.height + " stepOffset=" + cc.stepOffset +
                          " | worldBounds=" + ColliderBox(cc));
        }
        else
        {
            sb.AppendLine("  CharacterController: none");
            Collider c = player.GetComponentInChildren<Collider>(true);
            sb.AppendLine("  fallback collider: " + (c != null ? c.GetType().Name + " " + ColliderBox(c) : "none"));
        }

        Camera cam = player.GetComponentInChildren<Camera>(true);
        if (cam == null) cam = FindInScene<Camera>(scene);
        if (cam != null)
        {
            sb.AppendLine("  Camera: " + FullPath(cam.transform) + " worldPos=" + V(cam.transform.position) +
                          " euler=" + V(cam.transform.eulerAngles) + " fov=" + cam.fieldOfView +
                          " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane);
        }

        Bounds pb;
        if (TryGetRendererBounds(player.gameObject, out pb))
            sb.AppendLine("  player renderer bounds=" + Box(pb));

        sb.AppendLine("  children:");
        foreach (Transform child in player.transform)
            sb.AppendLine("    - " + child.name + " pos=" + V(child.position) +
                          " local=" + V(child.localPosition) + " scale=" + V(child.lossyScale));
        sb.AppendLine();
    }

    static void WriteMapRoot(Scene scene, string rootName, StringBuilder sb)
    {
        sb.AppendLine("--- " + rootName + " ---");

        GameObject root = FindRoot(scene, rootName);
        if (root == null)
        {
            sb.AppendLine("missing");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("root scale=" + V(root.transform.lossyScale) + " pos=" + V(root.transform.position));

        Bounds all;
        if (TryGetRendererBounds(root, out all))
            sb.AppendLine("renderer bounds=" + Box(all));

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        sb.AppendLine("renderers=" + renderers.Length + " colliders=" + colliders.Length);

        Bounds colBounds;
        bool hasCol = TryGetColliderBounds(root, out colBounds);
        if (hasCol)
            sb.AppendLine("collider bounds=" + Box(colBounds));

        int shown = 0;
        foreach (Collider c in colliders)
        {
            if (shown++ >= 8) { sb.AppendLine("  ... " + (colliders.Length - 8) + " more colliders"); break; }
            sb.AppendLine("  col " + FullPath(c.transform) + " " + c.GetType().Name +
                          " trigger=" + c.isTrigger + " bounds=" + ColliderBox(c));
        }

        shown = 0;
        foreach (Transform child in root.transform)
        {
            if (shown++ >= 20) { sb.AppendLine("  ... " + (root.transform.childCount - 20) + " more children"); break; }
            Bounds b;
            bool has = TryGetRendererBounds(child.gameObject, out b);
            sb.AppendLine("  - " + child.name + " pos=" + V(child.position) +
                          " scale=" + V(child.lossyScale) +
                          (has ? " bounds=" + Box(b) : " bounds=none"));
        }

        sb.AppendLine();
    }

    static void WriteBuildings(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("--- BUILDINGS ---");

        GameObject root = FindRoot(scene, "Buildings");
        if (root == null)
        {
            sb.AppendLine("missing");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("root scale=" + V(root.transform.lossyScale) + " pos=" + V(root.transform.position));

        Bounds all;
        bool hasAll = false;
        all = new Bounds(root.transform.position, Vector3.zero);

        foreach (Transform child in root.transform)
        {
            Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
            Bounds b;
            bool has = TryGetRendererBounds(child.gameObject, out b);
            if (has)
            {
                if (!hasAll) { all = b; hasAll = true; }
                else all.Encapsulate(b);
            }

            Collider col = child.GetComponent<Collider>();
            Collider[] childCols = child.GetComponentsInChildren<Collider>(true);

            sb.AppendLine(child.name +
                          " | pos=" + V(child.position) +
                          " | lossyScale=" + V(child.lossyScale) +
                          " | euler=" + V(child.eulerAngles) +
                          " | renderers=" + renderers.Length +
                          " | colliders=" + childCols.Length +
                          (col != null ? " (self)" : "") +
                          (has ? " | bounds min=" + V(b.min) + " max=" + V(b.max) + " size=" + V(b.size) : " | bounds=none")
                          );

            string[] childNames = new string[Mathf.Min(6, child.childCount)];
            for (int i = 0; i < childNames.Length; i++)
                childNames[i] = child.GetChild(i).name;
            if (childNames.Length > 0)
                sb.AppendLine("    children: " + string.Join(", ", childNames) +
                              (child.childCount > childNames.Length ? " (+" + (child.childCount - childNames.Length) + ")" : ""));
        }

        if (hasAll)
            sb.AppendLine("ALL BUILDINGS: min=" + V(all.min) + " max=" + V(all.max) + " size=" + V(all.size));

        sb.AppendLine();
    }

    static void WriteGenerated(Scene scene, StringBuilder sb)
    {
        sb.AppendLine("--- GENERATED ---");

        GameObject gameplay = FindRoot(scene, "Gameplay");
        if (gameplay != null)
        {
            sb.AppendLine("Gameplay children:");
            foreach (Transform child in gameplay.transform)
            {
                sb.AppendLine("  - " + child.name + " pos=" + V(child.position) +
                              " scale=" + V(child.lossyScale) + " components=" + Components(child.gameObject));
            }
        }
        else sb.AppendLine("Gameplay: missing");

        // Everything that interacts with the delivery loop.
        foreach (InteractZone zone in FindAllInScene<InteractZone>(scene))
        {
            BoxCollider box = zone.GetComponent<BoxCollider>();
            sb.AppendLine("ZONE " + FullPath(zone.transform) + " type=" + zone.zoneType +
                          " house=" + zone.houseNumber +
                          " pos=" + V(zone.transform.position) +
                          " lossyScale=" + V(zone.transform.lossyScale) +
                          (box != null ? " boxSize=" + V(box.size) + " center=" + V(box.center) +
                                         " worldSize=" + V(Vector3.Scale(box.size, zone.transform.lossyScale)) +
                                         " isTrigger=" + box.isTrigger : " box=missing") +
                          " hold=" + (zone.holdPoint != null ? FullPath(zone.holdPoint) : "null") +
                          " drop=" + (zone.dropSpot != null ? FullPath(zone.dropSpot) + " " + V(zone.dropSpot.position) : "null") +
                          " pizza=" + (zone.pizza != null ? zone.pizza.name : "null"));
        }

        foreach (TargetMarker marker in FindAllInScene<TargetMarker>(scene))
        {
            sb.AppendLine("MARKER " + FullPath(marker.transform) + " pos=" + V(marker.transform.position) +
                          " scale=" + V(marker.transform.lossyScale) + " height=" + marker.height);

            Bounds b;
            if (TryGetRendererBounds(marker.gameObject, out b))
                sb.AppendLine("  marker renderer bounds min=" + V(b.min) + " max=" + V(b.max) + " size=" + V(b.size));
        }

        foreach (PizzaPickUp pizza in FindAllInScene<PizzaPickUp>(scene))
        {
            Bounds b;
            bool has = TryGetRendererBounds(pizza.gameObject, out b);
            sb.AppendLine("PIZZA " + FullPath(pizza.transform) + " pos=" + V(pizza.transform.position) +
                          " scale=" + V(pizza.transform.lossyScale) + " held=" + pizza.IsHeld +
                          (has ? " bounds size=" + V(b.size) : ""));
        }

        foreach (ShiftTimer timer in FindAllInScene<ShiftTimer>(scene))
            sb.AppendLine("TIMER " + FullPath(timer.transform) + " duration=" + timer.shiftDurationSeconds +
                          " remaining=" + timer.remainingSeconds + " auto=" + timer.startAutomatically);

        foreach (DeliveryManager dm in FindAllInScene<DeliveryManager>(scene))
        {
            sb.AppendLine("DELIVERY " + FullPath(dm.transform) + " level=" + dm.levelLabel +
                          " shop=" + dm.shopDisplayName + " next=" + dm.nextSceneName +
                          " orders=" + (dm.orders != null ? dm.orders.Count : 0));
            if (dm.orders != null)
                foreach (DeliveryOrder o in dm.orders)
                    sb.AppendLine("  order #" + o.houseNumber + " " + o.DisplayName + " " + o.pizzaName);
        }

        // Solid blocks generated for the shop and the customer buildings.
        foreach (string rootName in new[] { "Buildings", "Environment" })
        {
            GameObject root = FindRoot(scene, rootName);
            if (root == null) continue;

            foreach (Transform child in root.transform)
            {
                Transform block = child.Find("Block");
                if (block == null) continue;

                BoxCollider bc = block.GetComponent<BoxCollider>();
                sb.AppendLine("BLOCK " + child.name + " -> " +
                              (bc != null
                                  ? "world=" + Box(bc.bounds) + " trigger=" + bc.isTrigger +
                                    " localSize=" + V(bc.size)
                                  : "missing BoxCollider"));
            }
        }

        GameObject environment = FindRoot(scene, "Environment");
        if (environment != null)
        {
            foreach (Transform child in environment.transform)
            {
                if (!child.name.StartsWith("Pizza_Shops")) continue;
                Bounds b;
                bool has = TryGetRendererBounds(child.gameObject, out b);
                sb.AppendLine("SHOP " + child.name + " pos=" + V(child.position) +
                              " lossyScale=" + V(child.lossyScale) +
                              (has ? " bounds=" + Box(b) : " bounds=none"));
            }
        }

        sb.AppendLine();
    }

    static void WriteTownReference(StringBuilder sb)
    {
        sb.AppendLine("--- TOWN REFERENCE ---");

        Scene town = SceneManager.GetSceneByPath(TownPath);
        bool loaded = town.IsValid() && town.isLoaded;
        if (!loaded)
        {
            sb.AppendLine("Town is not loaded. Open it additively to compare.");
            return;
        }

        GameObject root = FindRoot(town, "Buildings");
        if (root != null)
        {
            Bounds b;
            if (TryGetRendererBounds(root, out b))
                sb.AppendLine("Town buildings bounds min=" + V(b.min) + " max=" + V(b.max) + " size=" + V(b.size));
        }

        PlayerMovement player = FindInScene<PlayerMovement>(town);
        if (player != null)
        {
            sb.AppendLine("Town player pos=" + V(player.transform.position) +
                          " lossyScale=" + V(player.transform.lossyScale));
            CharacterController cc = player.GetComponentInParent<CharacterController>();
            if (cc != null) sb.AppendLine("Town CharacterController worldBounds=" + ColliderBox(cc));
        }
    }

    // ---------------------------------------------------------------- helpers

    static bool TryGetRendererBounds(GameObject go, out Bounds bounds)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        bounds = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }

        return has;
    }

    static bool TryGetColliderBounds(GameObject go, out Bounds bounds)
    {
        Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
        bounds = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;

        foreach (Collider c in colliders)
        {
            if (c == null || !c.enabled) continue;
            if (!has) { bounds = c.bounds; has = true; }
            else bounds.Encapsulate(c.bounds);
        }

        return has;
    }

    static string Components(GameObject go)
    {
        List<string> names = new List<string>();
        foreach (Component c in go.GetComponents<Component>())
            if (c != null) names.Add(c.GetType().Name);
        return string.Join(",", names.ToArray());
    }

    static string FullPath(Transform t)
    {
        if (t == null) return "null";
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    static string V(Vector3 v)
    {
        return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    }

    static string F(float f)
    {
        return f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }

    static string Box(Bounds b)
    {
        return "center=" + V(b.center) + " size=" + V(b.size) + " min=" + V(b.min) + " max=" + V(b.max);
    }

    static string ColliderBox(Collider c)
    {
        return Box(c.bounds);
    }

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    static List<T> FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> list = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<T>(true));
        return list;
    }
}
#endif

