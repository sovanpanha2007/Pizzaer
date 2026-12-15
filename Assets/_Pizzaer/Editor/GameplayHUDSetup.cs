#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds the PIZZAER gameplay HUD plus the dialogue / money / result feedback
// that the delivery loop needs. Works in Town, Town 2, and any future level.
[InitializeOnLoad]
public static class GameplayHUDSetup
{
    const string HUDRootName = "GameplayHUD_Panel";
    const string DialogueName = "Dialogue_Panel";
    const string ResultName = "Result_Panel";
    const string TimerObjectName = "ShiftTimer";

    static GameplayHUDSetup()
    {
        EditorApplication.delayCall += TryAutoBuild;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (IsGameplayScene(scene))
            EditorApplication.delayCall += TryAutoBuild;
    }

    static bool IsGameplayScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
        return scene.name == "Town" || scene.name == "Town 2";
    }

    static void TryAutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (Application.isBatchMode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!IsGameplayScene(scene)) return;
        if (FindInScene<HUDManager>(scene) != null) return;

        // Level setup creates the Canvas; don't invent a UI in arbitrary scenes.
        if (FindChild(scene, "UI/UI_Canvas/Canvas") == null) return;

        BuildForScene(scene, !scene.isDirty, false);
    }

    [MenuItem("Tools/PIZZAER/Rebuild HUD + Feedback UI")]
    public static void RebuildFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!IsGameplayScene(scene))
        {
            Debug.LogWarning("[PIZZAER] Open Town or Town 2 first.");
            return;
        }

        BuildForScene(scene, true, true);
    }

    [MenuItem("Tools/PIZZAER/Remove HUD + Feedback UI")]
    public static void RemoveFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject canvas = FindChild(scene, "UI/UI_Canvas/Canvas");

        if (canvas != null)
        {
            DestroyNamed(canvas.transform, HUDRootName, true);
            DestroyNamed(canvas.transform, DialogueName, true);
            DestroyNamed(canvas.transform, ResultName, true);

            HUDManager manager = canvas.GetComponent<HUDManager>();
            if (manager != null) Undo.DestroyObjectImmediate(manager);

            UIManager ui = canvas.GetComponent<UIManager>();
            if (ui != null) Undo.DestroyObjectImmediate(ui);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[PIZZAER] HUD and feedback UI removed from " + scene.name + ".");
    }

    // ---------------------------------------------------------------- main build

    public static void BuildForScene(Scene scene, bool saveScene, bool userRequested)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[PIZZAER] No valid scene is open.");
            return;
        }

        GameObject canvasGO = FindChild(scene, "UI/UI_Canvas/Canvas");
        if (canvasGO == null)
            canvasGO = CreateUIRoot(scene, userRequested);

        if (userRequested)
            Undo.RegisterFullObjectHierarchyUndo(canvasGO, "Build Gameplay HUD");

        ConfigureCanvas(canvasGO);
        EnsureEventSystem(scene, userRequested);

        // Generated panels are reused in place; only stale duplicates of a
        // generated name are cleaned up, so the scene file stays stable.
        RemoveDuplicateChildren(canvasGO.transform, HUDRootName);
        RemoveDuplicateChildren(canvasGO.transform, DialogueName);
        RemoveDuplicateChildren(canvasGO.transform, ResultName);

        RectTransform hudRoot = CreateRect(HUDRootName, canvasGO.transform, userRequested);
        Stretch(hudRoot, 0, 0, 0, 0);

        // ------------------------------------------------------------- Mission panel
        RectTransform mission = CreatePanel("Mission_Panel", hudRoot, RoundedPanelColor, userRequested);
        Anchor(mission, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1));
        mission.anchoredPosition = new Vector2(32, -32);
        mission.sizeDelta = new Vector2(540, 200);

        RectTransform accent = CreateImageRect("Accent_Bar", mission, MissionAccent, userRequested);
        accent.anchorMin = new Vector2(0, 0);
        accent.anchorMax = new Vector2(0, 1);
        accent.pivot = new Vector2(0, 0.5f);
        accent.offsetMin = new Vector2(0, 14);
        accent.offsetMax = new Vector2(4, -14);

        TextMeshProUGUI missionTitle = CreateText(
            "Mission_Title", mission, "CURRENT MISSION", 18, MissionAccent,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold, userRequested);
        missionTitle.characterSpacing = 5;

        TextMeshProUGUI objective = CreateText(
            "Objective_Text", mission, "Pick up pizza at Grandpa Lim's Pizza Shop", 24, Color.white,
            TextAlignmentOptions.TopLeft, FontStyles.Normal, userRequested);
        objective.enableAutoSizing = true;
        objective.fontSizeMin = 18;
        objective.fontSizeMax = 24;
        objective.lineSpacing = 4;
        objective.textWrappingMode = TextWrappingModes.Normal;

        TextMeshProUGUI counter = CreateText(
            "Delivery_Counter", mission, "Deliveries: 0 / 5", 22, Color.white,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold, userRequested);

        TextMeshProUGUI money = CreateText(
            "Money_Label", mission, "$0", 22, MissionAccent,
            TextAlignmentOptions.MidlineRight, FontStyles.Bold, userRequested);

        RectTransform titleRT = missionTitle.rectTransform;
        titleRT.anchorMin = new Vector2(0, 1);
        titleRT.anchorMax = new Vector2(1, 1);
        titleRT.pivot = new Vector2(0, 1);
        titleRT.anchoredPosition = new Vector2(24, -16);
        titleRT.sizeDelta = new Vector2(-48, 26);

        RectTransform objectiveRT = objective.rectTransform;
        objectiveRT.anchorMin = new Vector2(0, 0);
        objectiveRT.anchorMax = new Vector2(1, 1);
        objectiveRT.pivot = new Vector2(0.5f, 0.5f);
        objectiveRT.offsetMin = new Vector2(24, 50);
        objectiveRT.offsetMax = new Vector2(-24, -52);

        RectTransform counterRT = counter.rectTransform;
        counterRT.anchorMin = new Vector2(0, 0);
        counterRT.anchorMax = new Vector2(0.6f, 0);
        counterRT.pivot = new Vector2(0, 0);
        counterRT.anchoredPosition = new Vector2(24, 16);
        counterRT.sizeDelta = new Vector2(-24, 30);

        RectTransform moneyRT = money.rectTransform;
        moneyRT.anchorMin = new Vector2(1, 0);
        moneyRT.anchorMax = new Vector2(1, 0);
        moneyRT.pivot = new Vector2(1, 0);
        moneyRT.anchoredPosition = new Vector2(-24, 16);
        moneyRT.sizeDelta = new Vector2(180, 30);

        // ------------------------------------------------------------- Timer panel
        RectTransform timerPanel = CreatePanel("Timer_Panel", hudRoot, RoundedPanelColor, userRequested);
        Anchor(timerPanel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1));
        timerPanel.anchoredPosition = new Vector2(-32, -32);
        timerPanel.sizeDelta = new Vector2(320, 160);

        TextMeshProUGUI timerLabel = CreateText(
            "Timer_Label", timerPanel, "SHIFT TIME", 18, MissionAccent,
            TextAlignmentOptions.Midline, FontStyles.Bold, userRequested);
        timerLabel.characterSpacing = 5;

        TextMeshProUGUI timerValue = CreateText(
            "Timer_Value", timerPanel, "03:00", 54, Color.white,
            TextAlignmentOptions.Midline, FontStyles.Bold, userRequested);
        timerValue.enableAutoSizing = false;

        TextMeshProUGUI bonus = CreateText(
            "Bonus_Popup", timerPanel, "+15s Speed Bonus!", 20, BonusGreen,
            TextAlignmentOptions.Midline, FontStyles.Bold, userRequested);
        bonus.raycastTarget = false;

        RectTransform timerLabelRT = timerLabel.rectTransform;
        timerLabelRT.anchorMin = new Vector2(0, 1);
        timerLabelRT.anchorMax = new Vector2(1, 1);
        timerLabelRT.pivot = new Vector2(0, 1);
        timerLabelRT.anchoredPosition = new Vector2(20, -14);
        timerLabelRT.sizeDelta = new Vector2(-40, 24);

        RectTransform timerValueRT = timerValue.rectTransform;
        timerValueRT.anchorMin = new Vector2(0, 1);
        timerValueRT.anchorMax = new Vector2(1, 1);
        timerValueRT.pivot = new Vector2(0.5f, 1);
        timerValueRT.anchoredPosition = new Vector2(0, -36);
        timerValueRT.sizeDelta = new Vector2(-40, 66);

        RectTransform bonusRT = bonus.rectTransform;
        bonusRT.anchorMin = new Vector2(0, 1);
        bonusRT.anchorMax = new Vector2(1, 1);
        bonusRT.pivot = new Vector2(0.5f, 1);
        bonusRT.anchoredPosition = new Vector2(0, -108);
        bonusRT.sizeDelta = new Vector2(-20, 34);

        CanvasGroup bonusGroup = bonus.GetComponent<CanvasGroup>();
        if (bonusGroup == null) bonusGroup = bonus.gameObject.AddComponent<CanvasGroup>();
        if (bonusGroup != null)
        {
            bonusGroup.alpha = 0f;
            bonusGroup.interactable = false;
            bonusGroup.blocksRaycasts = false;
        }
        bonus.gameObject.SetActive(false);

        // ------------------------------------------------------------- Status badge
        RectTransform status = CreatePanel("Status_Badge", hudRoot, StatusPanelColor, userRequested);
        Anchor(status, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));
        status.anchoredPosition = new Vector2(0, -30);
        status.sizeDelta = new Vector2(420, 52);

        TextMeshProUGUI statusText = CreateText(
            "Status_Text", status, "STATUS: READY FOR PICKUP", 18, ReadyGrey,
            TextAlignmentOptions.Center, FontStyles.Bold, userRequested);
        Stretch(statusText.rectTransform, 18, 4, 18, 4);

        // ------------------------------------------------------------- Interaction prompt
        RectTransform prompt = CreatePanel("Interaction_Prompt", hudRoot, PromptPanelColor, userRequested);
        Anchor(prompt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
        prompt.anchoredPosition = new Vector2(0, 64);
        prompt.sizeDelta = new Vector2(400, 68);

        RectTransform keycap = CreatePanel("Keycap_Badge", prompt, MissionAccent, userRequested);
        Anchor(keycap, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f));
        keycap.anchoredPosition = new Vector2(16, 0);
        keycap.sizeDelta = new Vector2(44, 44);

        TextMeshProUGUI keycapText = CreateText(
            "Keycap_Text", keycap, "E", 22, new Color32(26, 26, 26, 255),
            TextAlignmentOptions.Center, FontStyles.Bold, userRequested);
        Stretch(keycapText.rectTransform, 0, 0, 0, 0);

        TextMeshProUGUI actionText = CreateText(
            "Action_Text", prompt, "Pick Up Pizza", 22, Color.white,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold, userRequested);
        actionText.enableAutoSizing = true;
        actionText.fontSizeMin = 14;
        actionText.fontSizeMax = 22;
        actionText.rectTransform.anchorMin = Vector2.zero;
        actionText.rectTransform.anchorMax = Vector2.one;
        actionText.rectTransform.offsetMin = new Vector2(74, 0);
        actionText.rectTransform.offsetMax = new Vector2(-16, 0);

        prompt.gameObject.SetActive(false);

        // ------------------------------------------------------------- Dialogue toast
        RectTransform dialogue = CreatePanel(DialogueName, canvasGO.transform, PromptPanelColor, userRequested);
        Anchor(dialogue, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
        dialogue.anchoredPosition = new Vector2(0, 150);
        dialogue.sizeDelta = new Vector2(760, 96);

        TextMeshProUGUI speaker = CreateText(
            "Speaker_Text", dialogue, "Chef Lim", 18, MissionAccent,
            TextAlignmentOptions.MidlineLeft, FontStyles.Bold, userRequested);
        speaker.rectTransform.anchorMin = new Vector2(0, 1);
        speaker.rectTransform.anchorMax = new Vector2(1, 1);
        speaker.rectTransform.pivot = new Vector2(0, 1);
        speaker.rectTransform.anchoredPosition = new Vector2(24, -10);
        speaker.rectTransform.sizeDelta = new Vector2(-48, 24);

        TextMeshProUGUI line = CreateText(
            "Line_Text", dialogue, "Go to the customer's house.", 21, Color.white,
            TextAlignmentOptions.TopLeft, FontStyles.Normal, userRequested);
        line.rectTransform.anchorMin = Vector2.zero;
        line.rectTransform.anchorMax = Vector2.one;
        line.rectTransform.offsetMin = new Vector2(24, 10);
        line.rectTransform.offsetMax = new Vector2(-24, -38);
        line.enableAutoSizing = true;
        line.fontSizeMin = 16;
        line.fontSizeMax = 21;

        dialogue.gameObject.SetActive(false);

        // ------------------------------------------------------------- Result panel
        RectTransform result = CreatePanel(ResultName, canvasGO.transform, new Color32(0, 0, 0, 200), userRequested);
        Stretch(result, 0, 0, 0, 0);
        Image resultDim = result.GetComponent<Image>();
        resultDim.raycastTarget = true;

        RectTransform card = CreatePanel("Result_Card", result, RoundedPanelColor, userRequested);
        Anchor(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(660, 430);

        TextMeshProUGUI resultTitle = CreateText(
            "Result_Title", card, "SHIFT COMPLETE", 38, MissionAccent,
            TextAlignmentOptions.Center, FontStyles.Bold, userRequested);
        resultTitle.rectTransform.anchorMin = new Vector2(0, 1);
        resultTitle.rectTransform.anchorMax = new Vector2(1, 1);
        resultTitle.rectTransform.pivot = new Vector2(0.5f, 1);
        resultTitle.rectTransform.anchoredPosition = new Vector2(0, -28);
        resultTitle.rectTransform.sizeDelta = new Vector2(-48, 54);

        TextMeshProUGUI resultBody = CreateText(
            "Result_Body", card, "You delivered 5 / 5 pizzas and earned $50!", 22, Color.white,
            TextAlignmentOptions.Center, FontStyles.Normal, userRequested);
        resultBody.rectTransform.anchorMin = new Vector2(0, 0);
        resultBody.rectTransform.anchorMax = new Vector2(1, 1);
        resultBody.rectTransform.offsetMin = new Vector2(48, 130);
        resultBody.rectTransform.offsetMax = new Vector2(-48, -100);
        resultBody.enableAutoSizing = true;
        resultBody.fontSizeMin = 17;
        resultBody.fontSizeMax = 22;
        resultBody.lineSpacing = 6;

        TextMeshProUGUI primaryLabel;
        Button primaryButton = CreateButton(
            "Primary_Button", card, "NEXT SHIFT", MissionAccent, new Color32(26, 26, 26, 255),
            userRequested, out primaryLabel);
        RectTransform primaryRT = primaryButton.GetComponent<RectTransform>();
        Anchor(primaryRT, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
        primaryRT.anchoredPosition = new Vector2(-135, 60);
        primaryRT.sizeDelta = new Vector2(250, 58);

        TextMeshProUGUI menuLabel;
        Button menuButton = CreateButton(
            "Menu_Button", card, "MAIN MENU", new Color32(48, 48, 48, 255), Color.white,
            userRequested, out menuLabel);
        RectTransform menuRT = menuButton.GetComponent<RectTransform>();
        Anchor(menuRT, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
        menuRT.anchoredPosition = new Vector2(135, 60);
        menuRT.sizeDelta = new Vector2(250, 58);

        result.gameObject.SetActive(false);

        // ------------------------------------------------------------- Managers
        HUDManager manager = canvasGO.GetComponent<HUDManager>();
        if (manager == null)
            manager = userRequested ? Undo.AddComponent<HUDManager>(canvasGO) : canvasGO.AddComponent<HUDManager>();

        manager.gameplayHUDRoot = hudRoot.gameObject;
        manager.missionTitleText = missionTitle;
        manager.objectiveText = objective;
        manager.deliveryCounterText = counter;
        manager.moneyText = money;
        manager.timerLabelText = timerLabel;
        manager.timerText = timerValue;
        manager.bonusText = bonus;
        manager.bonusCanvasGroup = bonusGroup;
        manager.statusText = statusText;
        manager.statusBackground = status.GetComponent<Image>();
        manager.interactionPromptRoot = prompt.gameObject;
        manager.interactionKeyText = keycapText;
        manager.interactionActionText = actionText;
        if (manager.lowTimeThreshold <= 0f) manager.lowTimeThreshold = 15f;

        // Move UIManager off legacy child objects and onto the Canvas.
        UIManager ui = canvasGO.GetComponent<UIManager>();
        if (ui == null)
        {
            foreach (UIManager old in FindAllInScene<UIManager>(scene))
            {
                if (old == null || old.gameObject == canvasGO) continue;
                if (userRequested) Undo.DestroyObjectImmediate(old);
                else UnityEngine.Object.DestroyImmediate(old);
            }

            ui = userRequested ? Undo.AddComponent<UIManager>(canvasGO) : canvasGO.AddComponent<UIManager>();
        }

        ui.moneyText = money;
        ui.orderText = null;
        ui.promptPanel = null;
        ui.dialoguePanel = dialogue.gameObject;
        ui.speakerText = speaker;
        ui.lineText = line;
        ui.dialogueSeconds = 3f;
        ui.resultPanel = result.gameObject;
        ui.resultTitleText = resultTitle;
        ui.resultBodyText = resultBody;
        ui.resultPrimaryLabel = primaryLabel;
        ui.resultPrimaryButton = primaryButton;
        ui.resultMenuButton = menuButton;
        ui.newGameSceneName = "Town";
        ui.menuSceneName = "GameMenu";

        // ------------------------------------------------------------- Shift timer
        EnsureGameplayRoot(scene, userRequested);
        EnsureShiftTimer(scene, userRequested);

        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene) EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = hudRoot.gameObject;
        EditorGUIUtility.PingObject(hudRoot.gameObject);

        Debug.Log("[PIZZAER] HUD + feedback UI built in " + scene.name +
                  (saveScene ? " and saved." : ". Scene is dirty - press Ctrl+S."));
    }

    // ---------------------------------------------------------------- scene helpers

    public static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    public static GameObject FindChild(Scene scene, string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        string[] parts = path.Split('/');
        GameObject current = FindRoot(scene, parts[0]);
        for (int i = 1; i < parts.Length && current != null; i++)
        {
            Transform child = current.transform.Find(parts[i]);
            current = child != null ? child.gameObject : null;
        }
        return current;
    }

    public static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    public static T[] FindAllInScene<T>(Scene scene) where T : Component
    {
        var list = new System.Collections.Generic.List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<T>(true));
        return list.ToArray();
    }

    static GameObject CreateUIRoot(Scene scene, bool undo)
    {
        GameObject uiRoot = FindRoot(scene, "UI");
        if (uiRoot == null)
        {
            uiRoot = new GameObject("UI");
            uiRoot.layer = 5;
            if (undo) Undo.RegisterCreatedObjectUndo(uiRoot, "Create UI");
            SceneManager.MoveGameObjectToScene(uiRoot, scene);
        }

        GameObject uiCanvas = uiRoot.transform.Find("UI_Canvas") != null
            ? uiRoot.transform.Find("UI_Canvas").gameObject
            : null;

        if (uiCanvas == null)
        {
            uiCanvas = new GameObject("UI_Canvas", typeof(RectTransform));
            uiCanvas.layer = 5;
            if (undo) Undo.RegisterCreatedObjectUndo(uiCanvas, "Create UI_Canvas");
            uiCanvas.transform.SetParent(uiRoot.transform, false);
        }

        Transform canvasTransform = uiCanvas.transform.Find("Canvas");
        GameObject canvasGO = canvasTransform != null ? canvasTransform.gameObject : null;

        if (canvasGO == null)
        {
            canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.layer = 5;
            if (undo) Undo.RegisterCreatedObjectUndo(canvasGO, "Create Canvas");
            canvasGO.transform.SetParent(uiCanvas.transform, false);
        }

        if (canvasGO.GetComponent<Canvas>() == null) canvasGO.AddComponent<Canvas>();
        if (canvasGO.GetComponent<CanvasScaler>() == null) canvasGO.AddComponent<CanvasScaler>();
        if (canvasGO.GetComponent<GraphicRaycaster>() == null) canvasGO.AddComponent<GraphicRaycaster>();

        return canvasGO;
    }

    static void EnsureEventSystem(Scene scene, bool undo)
    {
        if (FindInScene<EventSystem>(scene) != null) return;

        GameObject go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.layer = 0;
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    static void EnsureGameplayRoot(Scene scene, bool undo)
    {
        if (FindRoot(scene, "Gameplay") != null) return;

        GameObject go = new GameObject("Gameplay");
        go.layer = 0;
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Create Gameplay");
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    static void EnsureShiftTimer(Scene scene, bool undo)
    {
        ShiftTimer timer = FindInScene<ShiftTimer>(scene);
        if (timer != null) return;

        GameObject gameplay = FindRoot(scene, "Gameplay");
        GameObject go = new GameObject(TimerObjectName);
        go.layer = 0;
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Create ShiftTimer");
        go.transform.SetParent(gameplay.transform, false);

        timer = undo ? Undo.AddComponent<ShiftTimer>(go) : go.AddComponent<ShiftTimer>();
        timer.shiftDurationSeconds = 180f;
        timer.remainingSeconds = 180f;
        timer.startAutomatically = true;
        timer.resetOnStart = true;
    }

    static void DestroyNamed(Transform parent, string name, bool undo)
    {
        Transform existing = parent.Find(name);
        if (existing == null) return;

        if (undo) Undo.DestroyObjectImmediate(existing.gameObject);
        else UnityEngine.Object.DestroyImmediate(existing.gameObject);
    }

    // Unity appends " (1)", " (2)" to a name on a collision. Anything like
    // that under the Canvas is a leftover copy of a generated panel.
    static void RemoveDuplicateChildren(Transform parent, string name)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == name) continue;
            if (!child.name.StartsWith(name + " (")) continue;

            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    // ---------------------------------------------------------------- visual helpers

    static readonly Color RoundedPanelColor = new Color32(26, 26, 26, 191);   // #1A1A1A @ 75%
    static readonly Color StatusPanelColor = new Color32(26, 26, 26, 220);
    static readonly Color PromptPanelColor = new Color32(18, 18, 18, 235);
    static readonly Color MissionAccent = new Color32(230, 126, 34, 255);     // #E67E22
    static readonly Color BonusGreen = new Color32(46, 204, 113, 255);        // #2ECC71
    static readonly Color ReadyGrey = new Color32(230, 230, 230, 255);

    static TMP_FontAsset DefaultFont
    {
        get
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            return font;
        }
    }

    static Sprite RoundedSprite
    {
        get { return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"); }
    }

    static void ConfigureCanvas(GameObject canvasGO)
    {
        RectTransform rect = canvasGO.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        Canvas canvas = canvasGO.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
        }

        if (canvasGO.GetComponent<GraphicRaycaster>() == null)
            canvasGO.AddComponent<GraphicRaycaster>();
    }

    static RectTransform CreateRect(string name, Transform parent, bool undo)
    {
        // Reuse a matching child when it already exists. Rebuilding from
        // scratch every pass would change every fileID in the scene file and
        // bury real changes in diff noise.
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            RectTransform found = existing as RectTransform;
            if (found != null)
            {
                found.gameObject.layer = 5; // UI
                found.SetParent(parent, false);
                return found;
            }

            if (undo) Undo.DestroyObjectImmediate(existing.gameObject);
            else UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static RectTransform CreatePanel(string name, Transform parent, Color color, bool undo)
    {
        RectTransform rect = CreateRect(name, parent, undo);
        Image image = rect.GetComponent<Image>();
        if (image == null)
            image = undo ? Undo.AddComponent<Image>(rect.gameObject) : rect.gameObject.AddComponent<Image>();

        image.sprite = RoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    static RectTransform CreateImageRect(string name, Transform parent, Color color, bool undo)
    {
        return CreatePanel(name, parent, color, undo);
    }

    static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        float size,
        Color color,
        TextAlignmentOptions alignment,
        FontStyles style,
        bool undo)
    {
        RectTransform rect = CreateRect(name, parent, undo);
        TextMeshProUGUI text = rect.GetComponent<TextMeshProUGUI>();
        if (text == null)
            text = undo ? Undo.AddComponent<TextMeshProUGUI>(rect.gameObject)
                        : rect.gameObject.AddComponent<TextMeshProUGUI>();

        text.font = DefaultFont;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    static Button CreateButton(
        string name,
        Transform parent,
        string label,
        Color background,
        Color labelColor,
        bool undo,
        out TextMeshProUGUI labelText)
    {
        RectTransform rect = CreatePanel(name, parent, background, undo);
        Image image = rect.GetComponent<Image>();
        image.raycastTarget = true;

        Button button = rect.GetComponent<Button>();
        if (button == null)
            button = undo ? Undo.AddComponent<Button>(rect.gameObject) : rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.88f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        button.colors = colors;

        labelText = CreateText(name + "_Label", rect, label, 20, labelColor,
            TextAlignmentOptions.Center, FontStyles.Bold, undo);
        Stretch(labelText.rectTransform, 8, 4, 8, 4);
        return button;
    }

    static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
    }

    static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
#endif
