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

    // Bump this whenever the generated layout changes, so opening the project
    // re-applies it once. Idempotent, so re-running is always safe.
    const string SetupVersion = "2026-12-15.10";
    const string AppliedVersionKey = "Pizzaer.LevelSetup.AppliedVersion";

    const string CoreManagerPrefab = "Assets/_Pizzaer/Prefabs/Core/Core_GameManager.prefab";
    const string CoreAudioPrefab = "Assets/_Pizzaer/Prefabs/Core_Audio.prefab";
    const string ShopPrefab = "Assets/_Pizzaer/Prefabs/Environment/Pizza_Shops.prefab";
    const string PizzaPrefab = "Assets/_Pizzaer/Prefabs/Environment/Pizza.prefab";

    // Authored sizes, in world units. The shop footprint is measured from the
    // prefab and then fitted to one map tile; these are only fallbacks for
    // scenes without a readable Tiles root.
    const float ShopWidth = 4.2f;          // fallback long side of the shop footprint
    const float ShopFrontOffset = 1.35f;   // trigger distance from the shop wall
    const float HouseFrontOffset = 1.45f;  // trigger distance from a house wall
    const float ZoneDepth = 2.2f;          // trigger height
    const float MarkerHeight = 2.4f;       // fallback when the marker mesh is unreadable
    const float MarkerRoofClearance = 0.75f;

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

        if (EditorPrefs.GetString(AppliedVersionKey, "") == SetupVersion) return;
        if (RunAll(active))
            EditorPrefs.SetString(AppliedVersionKey, SetupVersion);
    }

    // Each level is upgraded on its own, so a problem in one scene never stops
    // the other one from being set up. Returns false if anything failed, so a
    // failed pass is retried on the next reload instead of being remembered
    // as "already applied".
    static bool RunAll(Scene active)
    {
        bool ok = true;
        ok &= EnsureBuildSettings();

        if (active.IsValid() && active.name == "Town")
            ok &= Try("upgrade Town", () => UpgradeTown(active));
        else
            ok &= Try("upgrade Town (from disk)", UpgradeTownFromDisk);

        ok &= Try("setup Town 2", SetupTown2);

        if (active.IsValid() && active.isLoaded)
            SceneManager.SetActiveScene(active);

        return ok;
    }

    static bool Try(string what, System.Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PIZZAER] Could not " + what + ": " + e);
            return false;
        }
    }

    static bool Try(string what, System.Func<bool> action)
    {
        try
        {
            return action();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PIZZAER] Could not " + what + ": " + e);
            return false;
        }
    }

    [MenuItem("Tools/PIZZAER/Setup All Levels")]
    public static void SetupAllFromMenu()
    {
        RunAll(SceneManager.GetActiveScene());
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
        bool ok = EnsureBuildSettings();
        ok &= Try("setup Town 2", SetupTown2);
        if (ok) EditorPrefs.SetString(AppliedVersionKey, SetupVersion);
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

    // Returns false when the scene could not be set up, so the caller can retry
    // instead of recording the version as applied.
    static bool SetupTown2()
    {
        Scene town2 = SceneManager.GetSceneByPath(Town2Path);
        bool alreadyLoaded = town2.IsValid() && town2.isLoaded;

        if (!alreadyLoaded)
        {
            if (!System.IO.File.Exists(Town2Path))
            {
                Debug.LogError("[PIZZAER] " + Town2Path + " was not found.");
                return false;
            }

            town2 = EditorSceneManager.OpenScene(Town2Path, OpenSceneMode.Additive);
        }

        Scene previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(town2);

        bool ok = SetupTown2Contents(town2);

        EditorSceneManager.MarkSceneDirty(town2);
        EditorSceneManager.SaveScene(town2);

        if (!alreadyLoaded)
        {
            EditorSceneManager.CloseScene(town2, true);
            if (previous.IsValid() && previous.isLoaded)
                SceneManager.SetActiveScene(previous);
        }

        Debug.Log("[PIZZAER] Town 2 setup complete.");
        return ok;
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

    static bool SetupTown2Contents(Scene scene)
    {
        GameObject gameplay = GetOrCreateRoot(scene, "Gameplay");
        GameObject environment = FindRoot(scene, "Environment");
        GameObject buildings = FindRoot(scene, "Buildings");

        if (buildings == null)
        {
            Debug.LogError("[PIZZAER] Town 2 has no Buildings root.");
            return false;
        }

        PlayerMovement player = FindInScene<PlayerMovement>(scene);
        if (player == null)
        {
            Debug.LogError("[PIZZAER] Town 2 has no PlayerMovement. Add Player-with-Cam first.");
            return false;
        }

        player.gameObject.tag = "Player";
        Transform holdPoint = FindChildByName(player.transform, "PizaHoldPoint");
        if (holdPoint == null)
            Debug.LogWarning("[PIZZAER] PizaHoldPoint not found under Player-with-Cam.");

        // ---- Measure the scene before changing it.
        float groundY = MeasureGroundY(scene);
        float walkY = MeasureWalkSurfaceY(scene);
        float tileSize = MeasureTileSize(scene);
        Bounds tileArea = MeasureTileArea(scene);
        List<Bounds> roads = CollectChildBounds(FindRoot(scene, "Roads"));
        List<Bounds> obstacles = CollectObstacles(scene);

        // ---- Start from a clean slate so re-running never duplicates anything.
        //      Generated objects are reused in place, so this only clears leftovers.
        int removed = RemoveGeneratedObjects(scene);
        if (removed > 0)
            Debug.Log("[PIZZAER] Removed " + removed + " leftover generated object(s) in Town 2.");

        DeliveryManager dm = EnsureDeliveryManager(scene, gameplay);
        ShiftTimer timer = EnsureShiftTimer(scene, gameplay);
        EnsureAudio(scene, gameplay);
        TargetMarker marker = EnsureTargetMarker(scene, gameplay);
        MarkerMetrics markerMetrics = MeasureMarker(marker);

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
        string shopSpotNote;
        EnsureShop(scene, environment, gameplay, player.transform.position, groundY, tileSize, tileArea,
                   roads, obstacles, out shopZone, out shopGO, out shopBounds, out shopFront, out shopSpotNote);

        if (shopZone != null && shopGO != null)
        {
            if (holdPoint != null) shopZone.holdPoint = holdPoint;
            shopZone.pizza = pizza;
            shopZone.markerHeight = MarkerHeightFor(shopZone, shopBounds, markerMetrics);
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
            EnsureSingleSolidCollider(shopGO);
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
                          "  walkY=" + F(walkY) +
                          "  tileSize=" + F(tileSize) +
                          "  tileArea=" + F3(tileArea.size) + " @ " + F3(tileArea.center) +
                          "  player=" + F3(player.transform.position) +
                          " scale=" + F3(player.transform.lossyScale));

        if (shopGO != null)
            report.AppendLine("  shop " + shopGO.name + " spot=" + shopSpotNote +
                              " center=" + F3(shopBounds.center) +
                              " size=" + F3(shopBounds.size) +
                              " lossyScale=" + F3(shopGO.transform.lossyScale) +
                              " front=" + F3(shopFront) +
                              (shopZone != null ? " zone=" + F3(shopZone.transform.position) +
                                                  " zoneWorldSize=" + F3(shopZone.GetComponent<BoxCollider>().size) +
                                                  " markerHeight=" + F(shopZone.markerHeight) : " zone=missing"));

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

            zone.markerHeight = MarkerHeightFor(zone, houseBounds, markerMetrics);
            EditorUtility.SetDirty(zone);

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
                              " top=" + F(houseBounds.max.y) +
                              " front=" + F3(zone.transform.forward) +
                              " zone=" + F3(zone.transform.position) +
                              " zoneWorldSize=" + F3(box != null ? box.size : Vector3.zero) +
                              " markerHeight=" + F(zone.markerHeight) +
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

        // ---- Put the player on the walkable surface and out of any building.
        List<Bounds> playerBlockers = new List<Bounds>(obstacles);
        if (shopGO != null) playerBlockers.Add(shopBounds);
        bool playerMoved = PlacePlayer(player, walkY, tileArea, playerBlockers);

        if (marker != null)
        {
            marker.height = shopZone != null ? Mathf.Max(1.5f, shopZone.markerHeight) : MarkerHeight;
            if (shopZone != null)
                marker.transform.position = shopZone.transform.position + Vector3.up * marker.height;
            marker.gameObject.SetActive(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
            EditorUtility.SetDirty(marker);
        }

        // Shared HUD + dialogue + result panel. This also creates the Canvas
        // and EventSystem if they do not exist yet.
        GameplayHUDSetup.BuildForScene(scene, false, false);

        report.AppendLine("  player start=" + F3(player.transform.position) +
                          " feet=" + F(walkY) +
                          (playerMoved ? " (moved clear of geometry)" : ""));
        report.AppendLine("  marker height=" + F(marker != null ? marker.height : 0f) +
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

        return dm.orders.Count > 0 && shopZone != null;
    }

    // ---------------------------------------------------------------- shop

    static void EnsureShop(Scene scene, GameObject environment, GameObject gameplay, Vector3 spawn,
                           float groundY, float tileSize, Bounds tileArea,
                           List<Bounds> roads, List<Bounds> obstacles,
                           out InteractZone shopZone, out GameObject shopGO, out Bounds shopBounds,
                           out Vector3 shopFront, out string spotNote)
    {
        shopZone = null;
        shopGO = null;
        shopBounds = new Bounds(Vector3.zero, Vector3.zero);
        shopFront = Vector3.forward;
        spotNote = "unchanged";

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

        // The prefab ships with its own unwired zone. It is not used by the
        // level, so remove it instead of leaving a zero-size trigger behind.
        Transform prefabZone = shopGO.transform.Find("Zone_shop");
        if (prefabZone != null)
            Object.DestroyImmediate(prefabZone.gameObject);

        // ---- Face +Z and fit the footprint to one map tile. The size comes
        //      from the prefab's own renderer bounds, not from a guess.
        shopGO.transform.rotation = Quaternion.identity;
        shopGO.transform.localScale = Vector3.one;

        Bounds b = GetBounds(shopGO);
        float targetWidth = tileSize > 0.5f ? tileSize * 0.98f : ShopWidth;
        float widest = Mathf.Max(b.size.x, b.size.z);
        if (widest > 0.01f)
        {
            float factor = targetWidth / widest;
            if (Mathf.Abs(factor - 1f) > 0.02f)
                shopGO.transform.localScale *= factor;
        }

        b = GetBounds(shopGO);
        Vector3 halfSize = new Vector3(b.extents.x, 0f, b.extents.z);

        // ---- Pick a free spot inside the tile area, facing the way the player comes.
        Vector3 center;
        Vector3 frontDir;
        if (!FindShopSpot(halfSize, b.size.y, groundY, tileArea, roads, obstacles, spawn,
                          out center, out frontDir, out spotNote))
        {
            center = new Vector3(10.5f, groundY, -11.2f);
            frontDir = Vector3.forward;
            spotNote = "fallback (no free lot found)";
            Debug.LogWarning("[PIZZAER] No clear shop spot found. Using the fallback spot at " + F3(center) + ".");
        }

        // ---- Rotate, then centre the measured content on the chosen spot.
        shopGO.transform.rotation = Quaternion.LookRotation(frontDir, Vector3.up);
        b = GetBounds(shopGO);
        shopGO.transform.position += new Vector3(center.x - b.center.x, groundY - b.min.y, center.z - b.center.z);

        PrefabUtility.RecordPrefabInstancePropertyModifications(shopGO.transform);
        shopBounds = GetBounds(shopGO);
        shopFront = frontDir;

        // ---- Trigger on the front wall, sized from the shop's measured width.
        float depth = Mathf.Abs(frontDir.z) > 0.5f ? shopBounds.extents.z : shopBounds.extents.x;
        float wallLength = Mathf.Abs(frontDir.z) > 0.5f ? shopBounds.size.x : shopBounds.size.z;
        float zoneWidth = Mathf.Clamp(wallLength * 0.8f, 1.6f, 3.4f);

        Vector3 zonePos = shopBounds.center + frontDir * (depth + ShopFrontOffset);
        zonePos.y = groundY + ZoneDepth * 0.5f;

        // The zone lives outside the scaled shop, so its size stays in world units.
        Transform existingZone = gameplay != null ? gameplay.transform.Find("Zone_Shop") : null;
        GameObject zoneGO = existingZone != null ? existingZone.gameObject : new GameObject("Zone_Shop");
        if (existingZone == null) zoneGO.transform.SetParent(gameplay != null ? gameplay.transform : null, false);

        zoneGO.transform.position = zonePos;
        zoneGO.transform.rotation = Quaternion.LookRotation(frontDir, Vector3.up);
        zoneGO.transform.localScale = Vector3.one;

        BoxCollider box = zoneGO.GetComponent<BoxCollider>();
        if (box == null) box = zoneGO.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = new Vector3(zoneWidth, ZoneDepth, 2.2f);
        box.enabled = true;

        shopZone = zoneGO.GetComponent<InteractZone>();
        if (shopZone == null) shopZone = zoneGO.AddComponent<InteractZone>();
        shopZone.zoneType = ZoneType.Shop;
    }

    // Searches the whole tile area for a lot that fits the measured shop
    // footprint. Each pass relaxes one rule, so a packed map still gets a
    // spot that is never inside a building.
    static bool FindShopSpot(Vector3 halfSize, float height, float groundY, Bounds area,
                             List<Bounds> roads, List<Bounds> obstacles, Vector3 spawn,
                             out Vector3 center, out Vector3 frontDir, out string note)
    {
        center = Vector3.zero;
        frontDir = Vector3.forward;
        note = "";

        Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        float insetX = halfSize.x + 0.4f;
        float insetZ = halfSize.z + 0.4f;

        for (int pass = 0; pass < 4; pass++)
        {
            float bestScore = float.MaxValue;
            Vector3 best = Vector3.zero;
            Vector3 bestDir = Vector3.forward;
            bool found = false;

            for (float z = area.min.z + insetZ; z <= area.max.z - insetZ; z += 0.5f)
            {
                for (float x = area.min.x + insetX; x <= area.max.x - insetX; x += 0.5f)
                {
                    foreach (Vector3 dir in directions)
                    {
                        bool alongZ = Mathf.Abs(dir.z) > 0.5f;
                        float ex = alongZ ? halfSize.x : halfSize.z;
                        float ez = alongZ ? halfSize.z : halfSize.x;

                        Bounds footprint = new Bounds(
                            new Vector3(x, groundY + height * 0.5f, z),
                            new Vector3(ex * 2f, height, ez * 2f));

                        float solid = OverlapVolume(footprint, obstacles);
                        bool onRoad = IntersectsAny(footprint, roads);

                        // The doorway has to stay walkable, too.
                        float reach = (alongZ ? halfSize.z : halfSize.x) + 1.5f;
                        Vector3 door = new Vector3(x + dir.x * reach, groundY + ZoneDepth * 0.5f, z + dir.z * reach);
                        Bounds doorBox = new Bounds(door, new Vector3(2.6f, ZoneDepth, 2.6f));
                        bool doorBlocked = IntersectsAny(doorBox, obstacles);
                        bool doorInside = door.x >= area.min.x && door.x <= area.max.x &&
                                          door.z >= area.min.z && door.z <= area.max.z;

                        if (pass == 0 && (solid > 0.01f || onRoad || doorBlocked || !doorInside)) continue;
                        if (pass == 1 && (solid > 0.01f || doorBlocked || !doorInside)) continue;
                        if (pass == 2 && (solid > 0.01f || !doorInside)) continue;

                        float score = Vector2.Distance(new Vector2(x, z), new Vector2(spawn.x, spawn.z));
                        score += solid * 10f;
                        if (onRoad) score += 6f;
                        if (doorBlocked) score += 12f;
                        if (!doorInside) score += 30f;

                        // Face the player: the door should be on the side the
                        // player walks up from, not against the map edge.
                        Vector3 toSpawn = new Vector3(spawn.x - x, 0f, spawn.z - z);
                        if (toSpawn.sqrMagnitude > 0.001f)
                        {
                            float facing = 1f - Vector3.Dot(new Vector3(dir.x, 0f, dir.z), toSpawn.normalized);
                            score += facing * 3f;
                        }

                        float edge = Mathf.Min(Mathf.Min(door.x - area.min.x, area.max.x - door.x),
                                               Mathf.Min(door.z - area.min.z, area.max.z - door.z));
                        if (edge < 1.6f) score += (1.6f - edge) * 6f;

                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = new Vector3(x, groundY, z);
                            bestDir = dir;
                            found = true;
                        }
                    }
                }
            }

            if (!found) continue;

            center = best;
            frontDir = bestDir;
            note = pass == 0 ? "clear lot"
                 : pass == 1 ? "clear lot (road on the doorstep)"
                 : pass == 2 ? "tight lot (doorway clear)"
                 : "crowded lot (closest fit)";
            return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- houses

    // A house zone that already exists keeps its position, rotation, trigger
    // size and DropSpot: they are hand-placed on the sidewalk in front of the
    // door, and a re-run must not push them back onto the road. Placement is
    // only computed for a zone (or DropSpot) that is missing.
    static InteractZone EnsureHouseZone(Scene scene, Transform building, CustomerSpec spec, PizzaPickUp pizza,
                                        float groundY, List<Bounds> roads, List<Bounds> obstacles, Bounds bounds)
    {
        string zoneName = "Zone_House_" + spec.houseNumber;

        Transform existingZone = building.Find(zoneName);
        GameObject zoneGO = existingZone != null ? existingZone.gameObject : new GameObject(zoneName);
        if (existingZone == null)
        {
            zoneGO.transform.SetParent(building, false);
            PlaceNewHouseZone(zoneGO, bounds, groundY, roads, obstacles);
        }

        BoxCollider box = zoneGO.GetComponent<BoxCollider>();
        if (box == null)
        {
            box = zoneGO.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(2.4f, ZoneDepth, 2.2f);
            box.enabled = true;
        }

        InteractZone zone = zoneGO.GetComponent<InteractZone>();
        if (zone == null) zone = zoneGO.AddComponent<InteractZone>();
        zone.zoneType = ZoneType.House;
        zone.houseNumber = spec.houseNumber;
        zone.pizza = pizza;

        Transform existingDrop = zoneGO.transform.Find("DropSpot");
        GameObject dropGO = existingDrop != null ? existingDrop.gameObject : new GameObject("DropSpot");
        if (existingDrop == null)
        {
            dropGO.transform.SetParent(zoneGO.transform, false);
            dropGO.transform.localPosition = new Vector3(0f, -ZoneDepth * 0.5f + 0.15f, 0f);
        }
        zone.dropSpot = dropGO.transform;

        EditorUtility.SetDirty(zone);
        return zone;
    }

    // First-time placement only: picks the wall side that touches a road.
    static void PlaceNewHouseZone(GameObject zoneGO, Bounds bounds, float groundY,
                                  List<Bounds> roads, List<Bounds> obstacles)
    {
        Vector3 normal = Vector3.forward;
        Vector3 point = bounds.center;
        float bestScore = float.MaxValue;
        float zoneWidth = 2.4f;

        Vector3[] sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

        foreach (Vector3 side in sides)
        {
            bool alongZ = Mathf.Abs(side.z) > 0.5f;
            float halfExtent = alongZ ? bounds.extents.z : bounds.extents.x;
            float wallLength = alongZ ? bounds.size.x : bounds.size.z;
            float width = Mathf.Clamp(wallLength * 0.8f, 1.6f, 3.0f);
            Vector3 p = bounds.center + side * (halfExtent + HouseFrontOffset);
            p.y = groundY + ZoneDepth * 0.5f;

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
                zoneWidth = width;
            }
        }

        zoneGO.transform.position = point;
        zoneGO.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);
        zoneGO.transform.localScale = Vector3.one;

        BoxCollider box = zoneGO.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = new Vector3(zoneWidth, ZoneDepth, 2.2f);
        box.enabled = true;
    }

    // A solid, axis-aligned block that matches a building's measured bounds,
    // kept on its own child object so it never touches the building prefab
    // itself. Created only when missing.
    static void EnsureBlock(GameObject owner, Bounds worldBounds)
    {
        if (owner == null || worldBounds.size.sqrMagnitude < 0.001f) return;

        // An existing Block is kept as it is (size, centre, enabled): the Town 2
        // house Blocks were resized by hand to leave the yards walkable.
        if (owner.transform.Find("Block") != null) return;

        GameObject go = new GameObject("Block");
        go.transform.SetParent(owner.transform, false);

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

    // The prefab can carry its own collider(s). Keep exactly one solid volume
    // (the generated Block, measured from the renderers) so the shop never has
    // an invisible extra blocker next to it.
    static void EnsureSingleSolidCollider(GameObject owner)
    {
        if (owner == null) return;

        int disabled = 0;
        foreach (Collider col in owner.GetComponentsInChildren<Collider>(true))
        {
            if (col == null || !col.enabled) continue;
            if (col.isTrigger) continue;
            if (col.transform.parent != null && col.gameObject.name == "Block") continue;

            col.enabled = false;
            disabled++;
        }

        if (disabled > 0)
            Debug.Log("[PIZZAER] Disabled " + disabled + " extra collider(s) on " + owner.name +
                      "; the generated Block is the solid volume.");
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
            ResetTransformKeepScale(marker.transform);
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

    // Position/rotation only: prefab roots (Map Marker) ship with their own
    // scale, and flattening it to 1 resizes the model.
    static void ResetTransformKeepScale(Transform t)
    {
        if (t == null) return;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
    }

    // ---- Floating marker geometry, measured from the marker's own mesh so the
    //      pillar clears the roof instead of using a fixed height.
    struct MarkerMetrics
    {
        public bool valid;
        public float bottomOffset; // pivot -> lowest rendered point
        public float topOffset;    // pivot -> highest rendered point
    }

    static MarkerMetrics MeasureMarker(TargetMarker marker)
    {
        MarkerMetrics m = new MarkerMetrics();
        if (marker == null) return m;

        Transform t = marker.transform;

        // Measure in the marker's own space, so the result does not depend on
        // where the marker currently sits (or on its bob offset).
        Bounds local = new Bounds(Vector3.zero, Vector3.zero);
        bool has = false;

        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);

                Vector3 p = t.InverseTransformPoint(corner);
                if (!has) { local = new Bounds(p, Vector3.zero); has = true; }
                else local.Encapsulate(p);
            }
        }

        if (!has || local.size.y <= 0.001f) return m;

        Vector3 scale = t.lossyScale;
        m.valid = true;
        m.bottomOffset = Mathf.Abs(local.min.y * Mathf.Abs(scale.y));
        m.topOffset = Mathf.Abs(local.max.y * Mathf.Abs(scale.y));
        return m;
    }

    // Height above a zone's pivot that puts the bottom of the marker just above
    // the target's roof (plus the bob amplitude).
    static float MarkerHeightFor(InteractZone zone, Bounds targetBounds, MarkerMetrics metrics)
    {
        if (zone == null) return MarkerHeight;

        float bottomOffset = metrics.valid ? metrics.bottomOffset : 0.9f;
        float targetTop = targetBounds.size.sqrMagnitude > 0.001f
            ? targetBounds.max.y
            : zone.transform.position.y;

        return Mathf.Max(1.5f, targetTop + MarkerRoofClearance + bottomOffset - zone.transform.position.y);
    }

    // ---- Player spawn: stand on the tile colliders, never inside a wall.
    static bool PlacePlayer(PlayerMovement player, float walkY, Bounds area, List<Bounds> blockers)
    {
        if (player == null) return false;

        Transform t = player.transform;
        Vector3 authored = t.position;

        float radius = 0.4f;
        float height = 1.6f;

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            Vector3 ls = t.lossyScale;
            radius = Mathf.Max(0.1f, cc.radius * Mathf.Max(ls.x, ls.z));
            height = Mathf.Max(0.5f, cc.height * ls.y);
        }

        Vector3 start = new Vector3(authored.x, walkY + 0.02f, authored.z);
        Vector3 placed = start;

        if (!PlayerFits(placed, radius, height, blockers))
        {
            float bestDistance = float.MaxValue;
            Vector3 best = placed;
            bool found = false;

            for (float r = 0.25f; r <= 4f && !found; r += 0.25f)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    Vector3 c = new Vector3(start.x + Mathf.Cos(a) * r,
                                            start.y,
                                            start.z + Mathf.Sin(a) * r);

                    if (c.x < area.min.x + 0.6f || c.x > area.max.x - 0.6f) continue;
                    if (c.z < area.min.z + 0.6f || c.z > area.max.z - 0.6f) continue;
                    if (!PlayerFits(c, radius, height, blockers)) continue;

                    float d = Vector3.Distance(c, start);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = c;
                        found = true;
                    }
                }
            }

            if (found)
                placed = best;
            else
                Debug.LogWarning("[PIZZAER] Could not find clear ground near the player spawn at " +
                                 F3(authored) + ".");
        }

        t.position = placed;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        EditorUtility.SetDirty(player);

        return Vector3.Distance(authored, placed) > 0.001f;
    }

    static bool PlayerFits(Vector3 feet, float radius, float height, List<Bounds> blockers)
    {
        Bounds body = new Bounds(feet + Vector3.up * (height * 0.5f),
                                 new Vector3(radius * 2f, height, radius * 2f));
        return !IntersectsAny(body, blockers);
    }

    // ---------------------------------------------------------------- cleanup

    // Clean-up pass. Generated objects are reused in place (see EnsureBlock /
    // EnsureHouseZone / EnsureShop), so this only removes leftovers: duplicate
    // zones, and blocks whose owner no longer exists. Nothing is recreated with
    // a fresh fileID, which keeps the scene diff stable between runs.
    static int RemoveGeneratedObjects(Scene scene)
    {
        int removed = 0;
        Dictionary<string, InteractZone> seen = new Dictionary<string, InteractZone>();

        foreach (InteractZone zone in FindAllInScene<InteractZone>(scene))
        {
            if (zone == null || zone.gameObject == null) continue;

            string n = zone.gameObject.name;
            bool generated = n == "Zone_Shop" || n.StartsWith("Zone_House_");
            if (!generated) continue;

            // A generated zone must be a direct child of the thing it belongs to.
            bool misplaced = n == "Zone_Shop"
                ? !(zone.transform.parent != null && zone.transform.parent.name == "Gameplay")
                : !(zone.transform.parent != null && zone.transform.parent.parent != null &&
                    zone.transform.parent.parent.name == "Buildings");

            if (seen.ContainsKey(n) || misplaced)
            {
                Object.DestroyImmediate(zone.gameObject);
                removed++;
                continue;
            }

            seen[n] = zone;
        }

        // Blocks live under the building/shop they describe. Anything without a
        // parent of that name is a leftover from a renamed object.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform block in CollectBlocks(root.transform))
            {
                if (block.parent == null) continue;
                if (block.parent.name.StartsWith("Pizza_Shops")) continue;
                if (block.parent.parent != null && block.parent.parent.name == "Buildings") continue;
                if (block.parent.parent != null && block.parent.parent.parent != null &&
                    block.parent.parent.parent.name == "Buildings") continue;

                Object.DestroyImmediate(block.gameObject);
                removed++;
            }
        }

        return removed;
    }

    static List<Transform> CollectBlocks(Transform parent)
    {
        List<Transform> list = new List<Transform>();
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == "Block") list.Add(child);
            else list.AddRange(CollectBlocks(child));
        }
        return list;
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

    // The surface the player actually stands on: tile colliders (ignoring the
    // stray 1x1 box the Tiles root carries at the origin).
    static float MeasureWalkSurfaceY(Scene scene)
    {
        GameObject tiles = FindRoot(scene, "Tiles");
        float y = 0f;

        if (tiles != null)
        {
            foreach (Collider col in tiles.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || !col.enabled) continue;
                if (!(col is BoxCollider)) continue;

                Vector3 size = col.bounds.size;
                if (size.x < 1.5f && size.z < 1.5f) continue;

                y = Mathf.Max(y, col.bounds.max.y);
            }
        }

        if (y > 0.01f) return y;
        return Mathf.Max(0f, MeasureGroundY(scene) - 0.03f);
    }

    // One map tile, measured from the tile meshes (4 units in Town 2).
    static float MeasureTileSize(Scene scene)
    {
        GameObject tiles = FindRoot(scene, "Tiles");
        float size = 0f;

        if (tiles != null)
        {
            foreach (Transform child in tiles.transform)
            {
                Bounds b;
                if (!TryGetRendererBounds(child.gameObject, out b)) continue;

                float s = Mathf.Max(b.size.x, b.size.z);
                if (s < 0.5f) continue;
                if (size < 0.01f || s < size) size = s;
            }
        }

        return size > 0.01f ? size : 4f;
    }

    static Bounds MeasureTileArea(Scene scene)
    {
        GameObject tiles = FindRoot(scene, "Tiles");
        Bounds b;

        if (tiles != null && TryGetRendererBounds(tiles, out b) && b.size.sqrMagnitude > 0.01f)
            return b;

        return new Bounds(Vector3.zero, new Vector3(40f, 1f, 40f));
    }

    static float OverlapVolume(Bounds a, Bounds b)
    {
        float dx = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
        float dy = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
        float dz = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);

        if (dx <= 0f || dy <= 0f || dz <= 0f) return 0f;
        return dx * dy * dz;
    }

    static float OverlapVolume(Bounds box, List<Bounds> others)
    {
        float total = 0f;
        foreach (Bounds b in others)
            total += OverlapVolume(box, b);
        return total;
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

    static bool EnsureBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        string[] required = { MenuPath, TownPath, Town2Path };
        bool missing = false;

        foreach (string path in required)
        {
            if (!System.IO.File.Exists(path))
            {
                missing = true;
                continue;
            }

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
        return !missing;
    }
}
#endif
