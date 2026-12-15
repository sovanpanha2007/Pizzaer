#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-click setup for the PIZZAER levels.
// - Town: tags the player, fills in readable order text, points at Town 2,
//   and adds the shared money / dialogue / result UI.
// - Town 2: builds the delivery loop from the scene's *measured* geometry.
//
// Every position / size below is derived from renderer or collider bounds at
// run time (Tiles decide the ground plane, Buildings and props decide what is
// free space, Roads decide which side of a house is the front). Nothing is
// hard-coded to Town's scale, and the pass is idempotent: generated zones,
// blocks and markers are rebuilt in place instead of stacking up.
[InitializeOnLoad]
public static class PizzaerLevelSetup
{
    const string TownPath = "Assets/_Pizzaer/Scenes/Town.unity";
    const string Town2Path = "Assets/_Pizzaer/Scenes/Town 2.unity";
    const string MenuPath = "Assets/_Pizzaer/Scenes/GameMenu.unity";
    const string SessionKey = "Pizzaer.LevelSetup.v6";

    const string CoreManagerPrefab = "Assets/_Pizzaer/Prefabs/Core/Core_GameManager.prefab";
    const string CoreAudioPrefab = "Assets/_Pizzaer/Prefabs/Core_Audio.prefab";
    const string ShopPrefab = "Assets/_Pizzaer/Prefabs/Environment/Pizza_Shops.prefab";
    const string PizzaPrefab = "Assets/_Pizzaer/Prefabs/Environment/Pizza.prefab";

    // Authored sizes, in world units, matched to Town 2's 4-unit tile grid.
    const float ShopWidth = 4.2f;          // long side of the shop footprint
    const float ShopFrontOffset = 1.35f;   // trigger distance from the shop wall
    const float ShopZoneWidth = 3.2f;
    const float HouseFrontOffset = 1.45f;  // trigger distance from a house wall
    const float ZoneDepth = 2.2f;          // trigger height
    const float ZoneWidth = 2.4f;
    const float MarkerHeight = 2.4f;       // above the target zone, not the roof

    static PizzaerLevelSetup()
    {
        EditorApplication.delayCall += AutoRun;
    }

    static void AutoRun()
    {
        if (Application.isBatchMode) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene active = SceneManager.GetActiveScene();
        if (!active.IsValid() || string.IsNullOrEmpty(active.path)) return; // ignore prefab stages

        if (SessionState.GetBool(SessionKey, false)) return;
        SessionState.SetBool(SessionKey, true);

        try
        {
            EnsureBuildSettings();

            if (active.name == "Town")
                UpgradeTown(active);
            else
                UpgradeTownFromDisk();

            SetupTown2();

            if (active.IsValid() && active.isLoaded)
                SceneManager.SetActiveScene(active);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PIZZAER] Level setup failed: " + e);
        }
    }

    [MenuItem("Tools/PIZZAER/Setup All Levels")]
    public static void SetupAllFromMenu()
    {
        EnsureBuildSettings();

        Scene active = SceneManager.GetActiveScene();
        if (active.name == "Town") UpgradeTown(active);
        else UpgradeTownFromDisk();
        SetupTown2();

        if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
    }

    [MenuItem("Tools/PIZZAER/Upgrade Town Level")]
    public static void UpgradeTownFromMenu()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.name != "Town")
        {
            Debug.LogWarning("[PIZZAER] Open Town first.");
            return;
        }

        UpgradeTown(active);
    }

    [MenuItem("Tools/PIZZAER/Setup Town 2 Level")]
    public static void SetupTown2FromMenu()
    {
        EnsureBuildSettings();
        SetupTown2();
    }

    // ---------------------------------------------------------------- Town

    static void UpgradeTown(Scene town)
    {
        bool wasDirty = town.isDirty;

        PlayerMovement player = FindInScene<PlayerMovement>(town);
        if (player != null)
        {
            // Tag the actual controller object (not the Gameplay parent).
            player.gameObject.tag = "Player";
        }

        DeliveryManager dm = FindInScene<DeliveryManager>(town);
        if (dm != null)
        {
            dm.levelLabel = "TOWN";
            dm.shopDisplayName = "Grandpa Lim's Pizza Shop";
            dm.nextSceneName = "Town 2";
            dm.timeBonusPerDelivery = 15;

            // Give the inherited orders readable names/rewards.
            for (int i = 0; i < dm.orders.Count; i++)
            {
                DeliveryOrder order = dm.orders[i];
                if (string.IsNullOrWhiteSpace(order.locationName))
                    order.locationName = "House #" + order.houseNumber;
                if (string.IsNullOrWhiteSpace(order.pizzaName))
                    order.pizzaName = "Cheese";
                if (string.IsNullOrWhiteSpace(order.customerName))
                    order.customerName = "Customer";
                if (string.IsNullOrWhiteSpace(order.customerLine))
                    order.customerLine = "Thanks for the hot pizza!";
                if (order.reward <= 0) order.reward = 10;
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(dm);
            EditorUtility.SetDirty(dm);
        }

        GameplayHUDSetup.BuildForScene(town, false, false);

        EditorSceneManager.MarkSceneDirty(town);
        if (!wasDirty)
            EditorSceneManager.SaveScene(town);
        else
            Debug.Log("[PIZZAER] Town upgraded. It had unsaved changes, so press Ctrl+S to keep them.");

        Debug.Log("[PIZZAER] Town upgraded: player tagged, next scene = Town 2, feedback UI installed.");
    }

    // Upgrades Town even when another level is open, so the win screen there can
    // always send the player to Town 2.
    static void UpgradeTownFromDisk()
    {
        Scene activeBefore = SceneManager.GetActiveScene();

        Scene town = SceneManager.GetSceneByPath(TownPath);
        bool alreadyLoaded = town.IsValid() && town.isLoaded;

        if (!alreadyLoaded)
        {
            if (!System.IO.File.Exists(TownPath)) return;
            town = EditorSceneManager.OpenScene(TownPath, OpenSceneMode.Additive);
        }

        UpgradeTown(town);

        if (!alreadyLoaded)
            EditorSceneManager.CloseScene(town, true);

        if (activeBefore.IsValid() && activeBefore.isLoaded)
            SceneManager.SetActiveScene(activeBefore);
    }

    // ---------------------------------------------------------------- Town 2

    static void SetupTown2()
    {
        Scene town2 = SceneManager.GetSceneByPath(Town2Path);
        bool alreadyLoaded = town2.IsValid() && town2.isLoaded;

        if (!alreadyLoaded)
        {
            if (!System.IO.File.Exists(Town2Path))
            {
                Debug.LogError("[PIZZAER] " + Town2Path + " was not found.");
                return;
            }

            town2 = EditorSceneManager.OpenScene(Town2Path, OpenSceneMode.Additive);
        }

        Scene previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(town2);

        SetupTown2Contents(town2);

        EditorSceneManager.MarkSceneDirty(town2);
        EditorSceneManager.SaveScene(town2);

        if (!alreadyLoaded)
        {
            EditorSceneManager.CloseScene(town2, true);
            if (previous.IsValid() && previous.isLoaded)
                SceneManager.SetActiveScene(previous);
        }

        Debug.Log("[PIZZAER] Town 2 setup complete.");
    }

    class CustomerSpec
    {
        public string buildingName;
        public string displayName;
        public int houseNumber;
        public string pizzaName;
        public string customerName;
        public string customerLine;
        public int reward = 10;
    }

    static readonly CustomerSpec[] Town2Customers =
    {
        new CustomerSpec { buildingName = "Hospital",     displayName = "Hospital",         houseNumber = 1, pizzaName = "Cheese",      customerName = "Hospital Reception", customerLine = "Thanks! The night shift is saved." },
        new CustomerSpec { buildingName = "house 2.001",  displayName = "Riverside House",  houseNumber = 2, pizzaName = "Pepperoni",   customerName = "Maya",               customerLine = "Extra pepperoni, just how I like it!" },
        new CustomerSpec { buildingName = "house.002",    displayName = "Corner Apartment", houseNumber = 3, pizzaName = "Veggie",      customerName = "Ravi",               customerLine = "Veggie pizza? You're a lifesaver." },
        new CustomerSpec { buildingName = "house.003",    displayName = "Blue Townhouse",   houseNumber = 4, pizzaName = "Hawaiian",    customerName = "The Kims",           customerLine = "Pineapple debate settled. Thank you!" },
        new CustomerSpec { buildingName = "house 2.002",  displayName = "Hillside House",   houseNumber = 5, pizzaName = "Meat Lovers", customerName = "Grandma Rose",       customerLine = "Still warm! Bless you, dear." },
    };

    static void SetupTown2Contents(Scene scene)
    {
        GameObject gameplay = GetOrCreateRoot(scene, "Gameplay");
        GameObject environment = FindRoot(scene, "Environment");
        GameObject buildings = FindRoot(scene, "Buildings");

        if (buildings == null)
        {
            Debug.LogError("[PIZZAER] Town 2 has no Buildings root.");
            return;
        }

        PlayerMovement player = FindInScene<PlayerMovement>(scene);
        if (player == null)
        {
            Debug.LogError("[PIZZAER] Town 2 has no PlayerMovement. Add Player-with-Cam first.");
            return;
        }

        player.gameObject.tag = "Player";
        Transform holdPoint = FindChildByName(player.transform, "PizaHoldPoint");
        if (holdPoint == null)
            Debug.LogWarning("[PIZZAER] PizaHoldPoint not found under Player-with-Cam.");

        // ---- Measure the scene before changing it.
        float groundY = MeasureGroundY(scene);
        List<Bounds> roads = CollectChildBounds(FindRoot(scene, "Roads"));
        List<Bounds> obstacles = CollectObstacles(scene);

        // ---- Start from a clean slate so re-running never duplicates anything.
        RemoveGeneratedObjects(scene);

        DeliveryManager dm = EnsureDeliveryManager(scene, gameplay);
        ShiftTimer timer = EnsureShiftTimer(scene, gameplay);
        EnsureAudio(scene, gameplay);
        TargetMarker marker = EnsureTargetMarker(scene, gameplay);

        PizzaPickUp pizza = FindInScene<PizzaPickUp>(scene);
        if (pizza == null)
        {
            GameObject pizzaGO = InstantiatePrefab(PizzaPrefab, scene, null, "Pizza");
            pizza = pizzaGO != null ? pizzaGO.GetComponent<PizzaPickUp>() : null;
        }

        // ---- Shop
        InteractZone shopZone;
        GameObject shopGO;
        Bounds shopBounds;
        Vector3 shopFront;
        EnsureShop(scene, environment, player.transform.position, groundY, roads, obstacles,
                   out shopZone, out shopGO, out shopBounds, out shopFront);

        if (shopZone != null && shopGO != null)
        {
            if (holdPoint != null) shopZone.holdPoint = holdPoint;
            shopZone.pizza = pizza;
            EditorUtility.SetDirty(shopZone);

            if (pizza != null)
            {
                Vector3 pizzaPos = shopZone.transform.position;
                pizzaPos.y = groundY + 0.45f;
                pizza.transform.position = pizzaPos;
                PrefabUtility.RecordPrefabInstancePropertyModifications(pizza.transform);
                EditorUtility.SetDirty(pizza);
            }

            EnsureBlock(shopGO, shopBounds);
        }

        // ---- Customers
        LevelDefinition def = dm.GetComponent<LevelDefinition>();
        if (def == null) def = dm.gameObject.AddComponent<LevelDefinition>();

        def.levelLabel = "TOWN 2";
        def.shopDisplayName = "Grandpa Lim's Pizza Shop";
        def.nextSceneName = "";
        def.shiftDurationSeconds = 180f;
        def.timeBonusPerDelivery = 15;
        def.shopBuilding = shopGO != null ? shopGO.transform : null;
        def.customers.Clear();

        dm.orders.Clear();

        StringBuilder report = new StringBuilder();
        report.AppendLine("[PIZZAER] Town 2 layout (measured)");
        report.AppendLine("  groundY=" + F(groundY) +
                          "  player=" + F3(player.transform.position) +
                          " scale=" + F3(player.transform.lossyScale));

        if (shopGO != null)
            report.AppendLine("  shop " + shopGO.name + " center=" + F3(shopBounds.center) +
                              " size=" + F3(shopBounds.size) +
                              " lossyScale=" + F3(shopGO.transform.lossyScale) +
                              " front=" + F3(shopFront) +
                              (shopZone != null ? " zone=" + F3(shopZone.transform.position) +
                                                  " zoneSize=" + F3(shopZone.GetComponent<BoxCollider>().size) : " zone=missing"));

        for (int i = 0; i < Town2Customers.Length; i++)
        {
            CustomerSpec spec = Town2Customers[i];
            Transform building = buildings.transform.Find(spec.buildingName);
            if (building == null)
            {
                Debug.LogWarning("[PIZZAER] Building '" + spec.buildingName + "' not found in Town 2.");
                continue;
            }

            Bounds houseBounds = GetBounds(building.gameObject);
            InteractZone zone = EnsureHouseZone(scene, building, spec, pizza, groundY, roads, obstacles, houseBounds);
            if (zone == null) continue;

            EnsureBlock(building.gameObject, houseBounds);

            def.customers.Add(new LevelDefinition.CustomerBuilding
            {
                building = building,
                displayName = spec.displayName,
                houseNumber = spec.houseNumber,
                pizzaName = spec.pizzaName,
                customerLine = spec.customerLine,
                reward = spec.reward
            });

            dm.orders.Add(new DeliveryOrder
            {
                houseNumber = spec.houseNumber,
                locationName = spec.displayName,
                pizzaName = spec.pizzaName,
                customerName = spec.customerName,
                customerLine = spec.customerLine,
                reward = spec.reward
            });

            BoxCollider box = zone.GetComponent<BoxCollider>();
            report.AppendLine("  house #" + spec.houseNumber + " " + spec.buildingName +
                              " bounds=" + F3(houseBounds.size) + " @ " + F3(houseBounds.center) +
                              " front=" + F3(zone.transform.forward) +
                              " zone=" + F3(zone.transform.position) +
                              " zoneSize=" + F3(box != null ? box.size : Vector3.zero) +
                              " drop=" + (zone.dropSpot != null ? F3(zone.dropSpot.position) : "null"));
        }

        dm.levelLabel = "TOWN 2";
        dm.shopDisplayName = "Grandpa Lim's Pizza Shop";
        dm.nextSceneName = "";
        dm.timeBonusPerDelivery = 15;
        dm.money = 0;
        dm.currentIndex = 0;
        dm.hasPizza = false;
        dm.levelFinished = false;

        PrefabUtility.RecordPrefabInstancePropertyModifications(dm);
        EditorUtility.SetDirty(dm);
        EditorUtility.SetDirty(def);

        if (timer != null)
        {
            timer.shiftDurationSeconds = 180f;
            timer.remainingSeconds = 180f;
            timer.startAutomatically = true;
            timer.resetOnStart = true;
            EditorUtility.SetDirty(timer);
        }

        if (marker != null)
        {
            marker.height = MarkerHeight;
            if (shopZone != null)
                marker.transform.position = shopZone.transform.position + Vector3.up * MarkerHeight;
            marker.gameObject.SetActive(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
            EditorUtility.SetDirty(marker);
        }

        // Shared HUD + dialogue + result panel. This also creates the Canvas
        // and EventSystem if they do not exist yet.
        GameplayHUDSetup.BuildForScene(scene, false, false);

        report.AppendLine("  marker height=" + F(MarkerHeight) +
                          (marker != null ? " pos=" + F3(marker.transform.position) : ""));
        report.AppendLine("  orders=" + dm.orders.Count);

        string text = report.ToString();
        Debug.Log(text);

        try
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "pizzaer_town2_setup.txt"), text);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PIZZAER] Could not write layout report: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- shop

    static void EnsureShop(Scene scene, GameObject environment, Vector3 spawn, float groundY,
                           List<Bounds> roads, List<Bounds> obstacles,
                           out InteractZone shopZone, out GameObject shopGO, out Bounds shopBounds,
                           out Vector3 shopFront)
    {
        shopZone = null;
        shopGO = null;
        shopBounds = new Bounds(Vector3.zero, Vector3.zero);
        shopFront = Vector3.forward;

        // Reuse the existing shop instance if there is one.
        if (environment != null)
        {
            foreach (Transform child in environment.transform)
            {
                if (child.name.StartsWith("Pizza_Shops"))
                {
                    shopGO = child.gameObject;
                    break;
                }
            }
        }

        if (shopGO == null)
        {
            Transform parent = environment != null ? environment.transform : null;
            shopGO = InstantiatePrefab(ShopPrefab, scene, parent, "Pizza_Shops");
            if (shopGO == null) return;
        }

        // The prefab ships with its own (unwired) zone. Keep it disabled so it
        // never competes with the trigger we build.
        Transform prefabZone = shopGO.transform.Find("Zone_shop");
        if (prefabZone != null)
        {
            BoxCollider old = prefabZone.GetComponent<BoxCollider>();
            if (old != null) old.enabled = false;
        }

        // ---- Pick a free spot near the player, facing the way the player comes.
        Vector3 center;
        Vector3 frontDir;
        if (!FindShopSpot(spawn, groundY, roads, obstacles, out center, out frontDir))
        {
            center = new Vector3(10.5f, groundY, -11.2f);
            frontDir = Vector3.forward;
            Debug.LogWarning("[PIZZAER] No clear shop spot found. Using the fallback spot at " + F3(center) + ".");
        }

        // ---- Rotate, scale and centre the shop on its measured content.
        shopGO.transform.rotation = Quaternion.LookRotation(frontDir, Vector3.up);
        shopGO.transform.localScale = Vector3.one;

        Bounds b = GetBounds(shopGO);
        float widest = Mathf.Max(b.size.x, b.size.z);
        if (widest > 0.01f)
        {
            float factor = ShopWidth / widest;
            if (Mathf.Abs(factor - 1f) > 0.02f)
                shopGO.transform.localScale *= factor;
        }

        // Re-centre: content centre on the chosen spot, base flush with ground.
        b = GetBounds(shopGO);
        shopGO.transform.position += new Vector3(center.x - b.center.x, groundY - b.min.y, center.z - b.center.z);

        PrefabUtility.RecordPrefabInstancePropertyModifications(shopGO.transform);
        shopBounds = GetBounds(shopGO);
        shopFront = frontDir;

        // ---- Trigger on the front wall.
        float depth = Mathf.Abs(frontDir.z) > 0.5f ? shopBounds.extents.z : shopBounds.extents.x;
        Vector3 zonePos = shopBounds.center + frontDir * (depth + ShopFrontOffset);
        zonePos.y = groundY + ZoneDepth * 0.5f;

        GameObject zoneGO = new GameObject("Zone_Shop");
        zoneGO.transform.SetParent(shopGO.transform, true);
        zoneGO.transform.position = zonePos;
        zoneGO.transform.rotation = Quaternion.LookRotation(frontDir, Vector3.up);
        zoneGO.transform.localScale = Vector3.one;

        BoxCollider box = zoneGO.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(ShopZoneWidth, ZoneDepth, 2.2f);
        box.center = Vector3.zero;

        shopZone = zoneGO.AddComponent<InteractZone>();
        shopZone.zoneType = ZoneType.Shop;
    }

    static bool FindShopSpot(Vector3 spawn, float groundY, List<Bounds> roads, List<Bounds> obstacles,
                             out Vector3 center, out Vector3 frontDir)
    {
        center = Vector3.zero;
        frontDir = Vector3.forward;

        Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        float halfWidth = ShopWidth * 0.5f + 0.35f;
        float halfDepth = 1.45f;

        float bestScore = float.MaxValue;
        bool found = false;

        for (float x = -10f; x <= 10f; x += 0.5f)
        {
            for (float z = -10f; z <= 10f; z += 0.5f)
            {
                Vector3 c = new Vector3(x, groundY, z);

                foreach (Vector3 dir in directions)
                {
                    bool alongZ = Mathf.Abs(dir.z) > 0.5f;
                    float halfX = alongZ ? halfWidth : halfDepth;
                    float halfZ = alongZ ? halfDepth : halfWidth;

                    Bounds footprint = new Bounds(new Vector3(c.x, groundY + 1f, c.z),
                                                  new Vector3(halfX * 2f, 2f, halfZ * 2f));

                    if (IntersectsAny(footprint, obstacles)) continue;
                    if (IntersectsAny(footprint, roads)) continue; // don't build on the road

                    // The doorway must be reachable too.
                    float reach = (alongZ ? halfDepth : halfWidth) + 1.2f;
                    Vector3 door = c + dir * reach;
                    door.y = groundY + ZoneDepth * 0.5f;
                    Bounds doorBox = new Bounds(door, new Vector3(2.6f, ZoneDepth, 2.6f));
                    if (IntersectsAny(doorBox, obstacles)) continue;

                    float score = Vector3.Distance(c, spawn);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        center = c;
                        frontDir = dir;
                        found = true;
                    }
                }
            }
        }

        return found;
    }

    // ---------------------------------------------------------------- houses

    static InteractZone EnsureHouseZone(Scene scene, Transform building, CustomerSpec spec, PizzaPickUp pizza,
                                        float groundY, List<Bounds> roads, List<Bounds> obstacles, Bounds bounds)
    {
        Vector3 normal = Vector3.forward;
        Vector3 point = bounds.center;
        float bestScore = float.MaxValue;

        Vector3[] sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        foreach (Vector3 side in sides)
        {
            float halfExtent = Mathf.Abs(side.x) > 0.5f ? bounds.extents.x : bounds.extents.z;
            Vector3 p = bounds.center + side * (halfExtent + HouseFrontOffset);
            p.y = groundY + ZoneDepth * 0.5f;

            bool alongZ = Mathf.Abs(side.z) > 0.5f;
            Bounds trigger = new Bounds(p, new Vector3(alongZ ? ZoneWidth : 2.2f, ZoneDepth,
                                                       alongZ ? 2.2f : ZoneWidth));

            // Prefer the side that touches a road, then the side that does not
            // poke into another building or prop, then the side facing town.
            float score = 0f;
            score += DistanceToNearestRect(p, roads) * 4f;
            score += DistanceToNearestRect(p, obstacles, bounds) * 6f;
            score += Vector3.Distance(new Vector3(p.x, 0f, p.z), Vector3.zero) * 0.02f;

            if (score < bestScore)
            {
                bestScore = score;
                point = p;
                normal = side;
            }
        }

        string zoneName = "Zone_House_" + spec.houseNumber;
        GameObject zoneGO = new GameObject(zoneName);
        zoneGO.transform.SetParent(building, false);
        zoneGO.transform.position = point;
        zoneGO.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);
        zoneGO.transform.localScale = Vector3.one;

        BoxCollider box = zoneGO.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(ZoneWidth, ZoneDepth, 2.2f);
        box.center = Vector3.zero;

        InteractZone zone = zoneGO.AddComponent<InteractZone>();
        zone.zoneType = ZoneType.House;
        zone.houseNumber = spec.houseNumber;
        zone.pizza = pizza;

        GameObject dropGO = new GameObject("DropSpot");
        dropGO.transform.SetParent(zoneGO.transform, false);
        dropGO.transform.localPosition = new Vector3(0f, -ZoneDepth * 0.5f + 0.15f, 0f);
        zone.dropSpot = dropGO.transform;

        EditorUtility.SetDirty(zone);
        return zone;
    }

    // A solid, axis-aligned block that matches a building's measured bounds,
    // kept on its own child object so it can be rebuilt without touching the
    // building prefab itself.
    static void EnsureBlock(GameObject owner, Bounds worldBounds)
    {
        if (owner == null || worldBounds.size.sqrMagnitude < 0.001f) return;

        Transform existing = owner.transform.Find("Block");
        GameObject go = existing != null ? existing.gameObject : new GameObject("Block");
        if (existing == null) go.transform.SetParent(owner.transform, false);

        go.transform.localScale = Vector3.one;
        go.transform.rotation = Quaternion.identity;
        go.transform.position = worldBounds.center;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null) box = go.AddComponent<BoxCollider>();

        Vector3 lossy = go.transform.lossyScale;
        box.isTrigger = false;
        box.center = Vector3.zero;
        box.size = new Vector3(
            worldBounds.size.x / Mathf.Max(0.0001f, lossy.x),
            worldBounds.size.y / Mathf.Max(0.0001f, lossy.y),
            worldBounds.size.z / Mathf.Max(0.0001f, lossy.z));
        box.enabled = true;
    }

    // ---------------------------------------------------------------- managers

    static DeliveryManager EnsureDeliveryManager(Scene scene, GameObject gameplay)
    {
        DeliveryManager dm = FindInScene<DeliveryManager>(scene);
        if (dm != null)
        {
            ResetTransform(dm.transform);
            return dm;
        }

        GameObject go = InstantiatePrefab(CoreManagerPrefab, scene, gameplay.transform, "Core_GameManager");
        dm = go != null ? go.GetComponent<DeliveryManager>() : null;

        if (dm == null)
        {
            GameObject created = new GameObject("Core_GameManager");
            created.transform.SetParent(gameplay.transform, false);
            dm = created.AddComponent<DeliveryManager>();
        }

        ResetTransform(dm.transform);
        return dm;
    }

    static ShiftTimer EnsureShiftTimer(Scene scene, GameObject gameplay)
    {
        ShiftTimer timer = FindInScene<ShiftTimer>(scene);
        if (timer != null)
        {
            ResetTransform(timer.transform);
            return timer;
        }

        GameObject go = new GameObject("ShiftTimer");
        go.layer = 0;
        go.transform.SetParent(gameplay.transform, false);

        timer = go.AddComponent<ShiftTimer>();
        timer.shiftDurationSeconds = 180f;
        timer.remainingSeconds = 180f;
        timer.startAutomatically = true;
        timer.resetOnStart = true;
        return timer;
    }

    static void EnsureAudio(Scene scene, GameObject gameplay)
    {
        AudioManager existing = FindInScene<AudioManager>(scene);
        if (existing != null)
        {
            ResetTransform(existing.transform);
            return;
        }

        GameObject go = InstantiatePrefab(CoreAudioPrefab, scene, gameplay.transform, "Core_Audio");
        if (go != null) ResetTransform(go.transform);
    }

    static TargetMarker EnsureTargetMarker(Scene scene, GameObject gameplay)
    {
        TargetMarker marker = FindInScene<TargetMarker>(scene);
        if (marker != null)
        {
            marker.height = MarkerHeight;
            return marker;
        }

        GameObject model = LoadTargetMarkerModel();
        GameObject go = model != null
            ? InstantiatePrefab(model, scene, gameplay.transform, "Target_marker")
            : new GameObject("Target_marker");

        if (go == null) return null;

        go.transform.SetParent(gameplay.transform, false);
        ResetTransform(go.transform);

        marker = go.GetComponent<TargetMarker>();
        if (marker == null) marker = go.AddComponent<TargetMarker>();
        marker.height = MarkerHeight;
        return marker;
    }

    static void ResetTransform(Transform t)
    {
        if (t == null) return;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
    }

    // ---------------------------------------------------------------- cleanup

    // Removes everything this tool generates on top of the map, so running the
    // setup twice updates the layout instead of stacking copies of it.
    static void RemoveGeneratedObjects(Scene scene)
    {
        foreach (InteractZone zone in FindAllInScene<InteractZone>(scene))
        {
            if (zone == null || zone.gameObject == null) continue;
            string n = zone.gameObject.name;
            if (n == "Zone_Shop" || n.StartsWith("Zone_House_"))
                Object.DestroyImmediate(zone.gameObject);
        }

        GameObject buildings = FindRoot(scene, "Buildings");
        if (buildings != null)
        {
            foreach (Transform building in buildings.transform)
            {
                Transform block = building.Find("Block");
                if (block != null) Object.DestroyImmediate(block.gameObject);
            }
        }

        GameObject environment = FindRoot(scene, "Environment");
        if (environment != null)
        {
            foreach (Transform child in environment.transform)
            {
                if (!child.name.StartsWith("Pizza_Shops")) continue;
                Transform block = child.Find("Block");
                if (block != null) Object.DestroyImmediate(block.gameObject);
            }
        }
    }

    // ---------------------------------------------------------------- measurement

    // Walkable height: the tile colliders are what the player actually stands
    // on, so use their top surface (falling back to the tile meshes).
    static float MeasureGroundY(Scene scene)
    {
        GameObject tiles = FindRoot(scene, "Tiles");
        float y = 0.45f;

        if (tiles != null)
        {
            // Renderers only: the Tiles root also carries a stray 1x1 collider
            // at the origin that would drag the ground plane to y = 0.5.
            Bounds b;
            if (TryGetRendererBounds(tiles, out b))
                y = Mathf.Max(y, Mathf.Min(b.max.y + 0.03f, 0.8f));
        }

        return y;
    }

    static List<Bounds> CollectChildBounds(GameObject root)
    {
        List<Bounds> list = new List<Bounds>();
        if (root == null) return list;

        foreach (Transform child in root.transform)
        {
            Bounds b;
            if (TryGetRendererBounds(child.gameObject, out b) && b.size.sqrMagnitude > 0.001f)
                list.Add(b);
        }

        return list;
    }

    // Everything a shop or a trigger should not be placed inside.
    static List<Bounds> CollectObstacles(Scene scene)
    {
        List<Bounds> list = new List<Bounds>();

        foreach (string rootName in new[] { "Buildings", "City Props", "Vehicles", "Environment" })
        {
            GameObject root = FindRoot(scene, rootName);
            if (root == null) continue;

            foreach (Transform child in root.transform)
            {
                if (child.name.StartsWith("Pizza_Shops")) continue;

                Bounds b;
                if (TryGetRendererBounds(child.gameObject, out b) && b.size.sqrMagnitude > 0.001f)
                    list.Add(b);
            }
        }

        return list;
    }

    static bool IntersectsAny(Bounds box, List<Bounds> others)
    {
        foreach (Bounds b in others)
            if (b.Intersects(box)) return true;
        return false;
    }

    static float DistanceToNearestRect(Vector3 point, List<Bounds> rects, Bounds ignore)
    {
        float best = float.MaxValue;

        foreach (Bounds b in rects)
        {
            // Skip the building the point belongs to.
            if (b.Intersects(ignore)) continue;

            float dx = Mathf.Max(b.min.x - point.x, 0f, point.x - b.max.x);
            float dz = Mathf.Max(b.min.z - point.z, 0f, point.z - b.max.z);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < best) best = d;
        }

        return best == float.MaxValue ? 0f : best;
    }

    static float DistanceToNearestRect(Vector3 point, List<Bounds> rects)
    {
        return DistanceToNearestRect(point, rects, new Bounds(new Vector3(0f, -1000f, 0f), Vector3.zero));
    }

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

    static Bounds GetBounds(GameObject go)
    {
        Bounds b;
        if (TryGetRendererBounds(go, out b)) return b;
        return new Bounds(go.transform.position, Vector3.zero);
    }

    // ---------------------------------------------------------------- prefab / scene helpers

    static GameObject InstantiatePrefab(string path, Scene scene, Transform parent, string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError("[PIZZAER] Prefab not found: " + path);
            return null;
        }

        return InstantiatePrefab(prefab, scene, parent, name);
    }

    static GameObject InstantiatePrefab(GameObject prefab, Scene scene, Transform parent, string name)
    {
        if (prefab == null) return null;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        if (go == null) return null;

        if (parent != null) go.transform.SetParent(parent, false);
        if (!string.IsNullOrEmpty(name)) go.name = name;
        return go;
    }

    static GameObject LoadTargetMarkerModel()
    {
        string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/_Pizzaer/Models" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("/model.obj") && path.Contains("Map Marker"))
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        return null;
    }

    static GameObject GetOrCreateRoot(Scene scene, string name)
    {
        GameObject root = FindRoot(scene, name);
        if (root != null) return root;

        root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, scene);
        return root;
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
        var list = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<T>(true));
        return list;
    }

    static Transform FindChildByName(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindChildByName(child, name);
            if (found != null) return found;
        }

        return null;
    }

    // ---------------------------------------------------------------- formatting

    static string F(float f)
    {
        return f.ToString("0.###", CultureInfo.InvariantCulture);
    }

    static string F3(Vector3 v)
    {
        return "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
    }

    // ---------------------------------------------------------------- build settings

    static void EnsureBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        string[] required = { MenuPath, TownPath, Town2Path };

        foreach (string path in required)
        {
            if (!System.IO.File.Exists(path)) continue;

            bool exists = false;
            foreach (EditorBuildSettingsScene scene in scenes)
            {
                if (scene.path == path)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
                scenes.Add(new EditorBuildSettingsScene(path, true));
        }

        // Keep GameMenu, Town, Town 2 in a sensible order for the menu / next-level flow.
        scenes.Sort((a, b) =>
        {
            int Order(string p)
            {
                if (p == MenuPath) return 0;
                if (p == TownPath) return 1;
                if (p == Town2Path) return 2;
                return 3;
            }

            return Order(a.path).CompareTo(Order(b.path));
        });

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[PIZZAER] Build Settings: GameMenu, Town, Town 2 enabled.");
    }
}
#endif
