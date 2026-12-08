#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds the complete PIZZAER gameplay HUD inside UI > UI_Canvas > Canvas.
// It runs once automatically when the Town scene is open without a HUD, and
// can also be re-run from Tools > PIZZAER > Build Gameplay HUD.
[InitializeOnLoad]
public static class GameplayHUDSetup
{
    const string HUDRootName = "GameplayHUD_Panel";
    const string TimerObjectName = "ShiftTimer";

    static GameplayHUDSetup()
    {
        EditorApplication.delayCall += TryAutoBuild;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.name == "Town")
            EditorApplication.delayCall += TryAutoBuild;
    }

    static void TryAutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Town") return;
        if (Application.isBatchMode) return;
        if (UnityEngine.Object.FindFirstObjectByType<HUDManager>(FindObjectsInactive.Include) != null) return;

        // Only save over a scene that has no unsaved edits, so nothing in the
        // user's open editor session is lost. Otherwise leave it dirty.
        BuildHUD(!scene.isDirty, false);
    }

    [MenuItem("Tools/PIZZAER/Build Gameplay HUD")]
    public static void BuildFromMenu()
    {
        BuildHUD(true, true);
    }

    [MenuItem("Tools/PIZZAER/Remove Gameplay HUD")]
    public static void RemoveFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject canvas = GameObject.Find("UI/UI_Canvas/Canvas");

        if (canvas != null)
        {
            Transform existing = canvas.transform.Find(HUDRootName);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            HUDManager manager = canvas.GetComponent<HUDManager>();
            if (manager != null) Undo.DestroyObjectImmediate(manager);
        }

        GameObject gameplay = GameObject.Find("Gameplay");
        if (gameplay != null)
        {
            Transform timer = gameplay.transform.Find(TimerObjectName);
            if (timer != null) Undo.DestroyObjectImmediate(timer.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[PIZZAER] Gameplay HUD removed from Town.");
    }

    static void BuildHUD(bool saveScene, bool userRequested)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[PIZZAER] No scene is open. Open Town and run Tools > PIZZAER > Build Gameplay HUD.");
            return;
        }

        GameObject canvasGO = GameObject.Find("UI/UI_Canvas/Canvas");
        if (canvasGO == null)
        {
            Debug.LogError("[PIZZAER] Could not find UI/UI_Canvas/Canvas. HUD was not built.");
            return;
        }

        if (userRequested) Undo.RegisterFullObjectHierarchyUndo(canvasGO, "Build Gameplay HUD");

        // Remove a stale copy before rebuilding.
        Transform stale = canvasGO.transform.Find(HUDRootName);
        if (stale != null)
        {
            if (userRequested) Undo.DestroyObjectImmediate(stale.gameObject);
            else UnityEngine.Object.DestroyImmediate(stale.gameObject);
        }

        ConfigureCanvas(canvasGO);

        // ------------------------------------------------------------- Root
        RectTransform hudRoot = CreateRect(HUDRootName, canvasGO.transform, userRequested);
        Stretch(hudRoot, 0, 0, 0, 0);

        // ------------------------------------------------------------- Mission panel
        RectTransform mission = CreatePanel(
            "Mission_Panel", hudRoot, RoundedPanelColor, userRequested);
        Anchor(mission, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1));
        mission.anchoredPosition = new Vector2(32, -32);
        mission.sizeDelta = new Vector2(540, 200);

        RectTransform accent = CreateImageRect(
            "Accent_Bar", mission, MissionAccent, userRequested);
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
        counterRT.anchorMax = new Vector2(1, 0);
        counterRT.pivot = new Vector2(0, 0);
        counterRT.anchoredPosition = new Vector2(24, 16);
        counterRT.sizeDelta = new Vector2(-48, 30);

        // ------------------------------------------------------------- Timer panel
        RectTransform timerPanel = CreatePanel(
            "Timer_Panel", hudRoot, RoundedPanelColor, userRequested);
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

        CanvasGroup bonusGroup = bonus.gameObject.AddComponent<CanvasGroup>();
        bonusGroup.alpha = 0f;
        bonusGroup.interactable = false;
        bonusGroup.blocksRaycasts = false;
        bonus.gameObject.SetActive(false);

        // ------------------------------------------------------------- Status badge
        RectTransform status = CreatePanel(
            "Status_Badge", hudRoot, StatusPanelColor, userRequested);
        Anchor(status, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1));
        status.anchoredPosition = new Vector2(0, -30);
        status.sizeDelta = new Vector2(420, 52);

        TextMeshProUGUI statusText = CreateText(
            "Status_Text", status, "STATUS: READY FOR PICKUP", 18, ReadyGrey,
            TextAlignmentOptions.Center, FontStyles.Bold, userRequested);
        Stretch(statusText.rectTransform, 18, 4, 18, 4);

        // ------------------------------------------------------------- Interaction prompt
        RectTransform prompt = CreatePanel(
            "Interaction_Prompt", hudRoot, PromptPanelColor, userRequested);
        Anchor(prompt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0));
        prompt.anchoredPosition = new Vector2(0, 64);
        prompt.sizeDelta = new Vector2(400, 68);

        RectTransform keycap = CreatePanel(
            "Keycap_Badge", prompt, MissionAccent, userRequested);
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

        // ------------------------------------------------------------- Manager
        HUDManager manager = canvasGO.GetComponent<HUDManager>();
        if (manager == null)
            manager = userRequested ? Undo.AddComponent<HUDManager>(canvasGO) : canvasGO.AddComponent<HUDManager>();

        manager.gameplayHUDRoot = hudRoot.gameObject;
        manager.missionTitleText = missionTitle;
        manager.objectiveText = objective;
        manager.deliveryCounterText = counter;
        manager.timerLabelText = timerLabel;
        manager.timerText = timerValue;
        manager.bonusText = bonus;
        manager.bonusCanvasGroup = bonusGroup;
        manager.statusText = statusText;
        manager.statusBackground = status.GetComponent<Image>();
        manager.interactionPromptRoot = prompt.gameObject;
        manager.interactionKeyText = keycapText;
        manager.interactionActionText = actionText;

        // ------------------------------------------------------------- Shift timer
        GameObject gameplay = GameObject.Find("Gameplay");
        if (gameplay != null && gameplay.transform.Find(TimerObjectName) == null)
        {
            GameObject timerGO = new GameObject(TimerObjectName);
            timerGO.layer = 0;
            if (userRequested) Undo.RegisterCreatedObjectUndo(timerGO, "Create ShiftTimer");
            timerGO.transform.SetParent(gameplay.transform, false);

            ShiftTimer shiftTimer = userRequested
                ? Undo.AddComponent<ShiftTimer>(timerGO)
                : timerGO.AddComponent<ShiftTimer>();
            shiftTimer.shiftDurationSeconds = 180f;
            shiftTimer.remainingSeconds = 180f;
            shiftTimer.startAutomatically = true;
            shiftTimer.resetOnStart = true;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene) EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = hudRoot.gameObject;
        EditorGUIUtility.PingObject(hudRoot.gameObject);

        Debug.Log("[PIZZAER] Gameplay HUD built under UI/UI_Canvas/Canvas" +
                  (saveScene ? " and Town was saved." : ". The scene is dirty - press Ctrl+S to keep it."));
    }

    // ---------------------------------------------------------------- helpers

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
        // Built-in "Background" sprite: a 9-sliced rounded rectangle.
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
    }

    static RectTransform CreateRect(string name, Transform parent, bool undo)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static RectTransform CreatePanel(string name, Transform parent, Color color, bool undo)
    {
        RectTransform rect = CreateRect(name, parent, undo);
        Image image = undo ? Undo.AddComponent<Image>(rect.gameObject) : rect.gameObject.AddComponent<Image>();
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
        TextMeshProUGUI text = undo
            ? Undo.AddComponent<TextMeshProUGUI>(rect.gameObject)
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
