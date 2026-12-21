using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Drives the in-game HUD for the Town scene.
// Lives on UI > UI_Canvas > Canvas. All methods are null-safe so gameplay
// scripts can call them even before the HUD has been built in a scene.
public class HUDManager : MonoBehaviour
{
    public static HUDManager Instance { get; private set; }

    [Header("Root")]
    public GameObject gameplayHUDRoot;

    [Header("Mission Panel")]
    public TMP_Text missionTitleText;
    public TMP_Text objectiveText;
    public TMP_Text deliveryCounterText;
    public TMP_Text moneyText;

    [Header("Timer Panel")]
    public TMP_Text timerLabelText;
    public TMP_Text timerText;
    public TMP_Text bonusText;
    public CanvasGroup bonusCanvasGroup;

    [Header("Status Badge")]
    public TMP_Text statusText;
    public Image statusBackground;

    [Header("Interaction Prompt")]
    public GameObject interactionPromptRoot;
    public TMP_Text interactionKeyText;
    public TMP_Text interactionActionText;

    [Header("Timer Feel")]
    [Tooltip("Timer turns red and starts pulsing below this many seconds.")]
    public float lowTimeThreshold = 15f;
    [Tooltip("How much the timer scales up/down while pulsing (0.06 = 6%).")]
    public float lowTimePulseScale = 0.06f;
    public float lowTimePulseSpeed = 8f;

    // Palette from the design brief.
    static readonly Color MissionAccentColor = new Color32(230, 126, 34, 255);  // #E67E22
    static readonly Color TimerWarningColor = new Color32(231, 76, 60, 255);   // #E74C3C
    static readonly Color BonusColor = new Color32(46, 204, 113, 255);         // #2ECC71
    static readonly Color ReadyColor = new Color32(230, 230, 230, 255);        // #E6E6E6
    static readonly Color CarryingColor = new Color32(255, 112, 67, 255);      // warm amber/red
    static readonly Color NormalTimerColor = Color.white;
    static readonly Color PenaltyColor = new Color32(231, 76, 60, 255);        // #E74C3C

    Vector2 bonusBasePosition;
    Coroutine bonusRoutine;
    bool isLowTime;
    int lastTimerSecond = -1;

    public bool IsVisible
    {
        get { return gameplayHUDRoot != null && gameplayHUDRoot.activeInHierarchy; }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[HUD] More than one HUDManager in the scene. Using " + Instance.name + ".");
        }
        Instance = this;

        if (gameplayHUDRoot == null) gameplayHUDRoot = gameObject;

        if (bonusText != null)
        {
            bonusBasePosition = bonusText.rectTransform.anchoredPosition;
            if (bonusCanvasGroup == null) bonusCanvasGroup = bonusText.GetComponent<CanvasGroup>();
            if (bonusCanvasGroup == null) bonusCanvasGroup = bonusText.gameObject.AddComponent<CanvasGroup>();
            HideBonusNow();
        }

        ApplyPalette();
        ApplyTypography();
        HideInteractionPrompt();
        UpdateCarryStatus(false);
    }

    // Keeps long objective/prompt strings inside their panels even if someone
    // edits the prefab or scene by hand later.
    void ApplyTypography()
    {
        if (objectiveText != null)
        {
            objectiveText.enableAutoSizing = true;
            objectiveText.fontSizeMin = 18f;
            objectiveText.fontSizeMax = 24f;
        }

        if (interactionActionText != null)
        {
            interactionActionText.enableAutoSizing = true;
            interactionActionText.fontSizeMin = 14f;
            interactionActionText.fontSizeMax = 22f;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // A subtle pulse so the last seconds read instantly without changing layout.
        if (timerText == null) return;

        if (isLowTime)
        {
            float pulse = Mathf.Sin(Time.unscaledTime * lowTimePulseSpeed) * lowTimePulseScale;
            timerText.rectTransform.localScale = Vector3.one * (1f + pulse);
        }
        else if (timerText.rectTransform.localScale != Vector3.one)
        {
            timerText.rectTransform.localScale = Vector3.one;
        }
    }

    void ApplyPalette()
    {
        if (missionTitleText != null) missionTitleText.color = MissionAccentColor;
        if (timerLabelText != null) timerLabelText.color = MissionAccentColor;
        if (timerText != null) timerText.color = NormalTimerColor;
        if (bonusText != null) bonusText.color = BonusColor;
        if (statusText != null) statusText.color = ReadyColor;
        if (deliveryCounterText != null) deliveryCounterText.color = Color.white;
        if (moneyText != null) moneyText.color = MissionAccentColor;
    }

    // ---------------------------------------------------------------- Mission

    // missionText: the current objective line.
    // currentDeliveries / targetDeliveries: "Deliveries: 2 / 5".
    public void UpdateMission(string missionText, int currentDeliveries, int targetDeliveries)
    {
        if (objectiveText != null)
            objectiveText.text = missionText;

        if (deliveryCounterText != null)
        {
            int target = Mathf.Max(0, targetDeliveries);
            int current = Mathf.Clamp(currentDeliveries, 0, Mathf.Max(0, target));
            deliveryCounterText.text = "Deliveries: " + current + " / " + target;
        }
    }

    public void UpdateMoney(int amount)
    {
        if (moneyText != null) moneyText.text = "$" + amount;
    }

    // ---------------------------------------------------------------- Carry state

    public void UpdateCarryStatus(bool isCarryingPizza)
    {
        if (statusText == null) return;

        statusText.text = isCarryingPizza
            ? "STATUS: DELIVERING HOT PIZZA"
            : "STATUS: READY FOR PICKUP";

        statusText.color = isCarryingPizza ? CarryingColor : ReadyColor;

        if (statusBackground != null)
        {
            statusBackground.color = isCarryingPizza
                ? new Color32(74, 35, 24, 225)
                : new Color32(26, 26, 26, 220);
        }
    }

    // ---------------------------------------------------------------- Timer

    // remainingSeconds is clamped to 0. Formats as MM:SS and turns red + pulses
    // while under lowTimeThreshold (default 15 seconds).
    public void UpdateTimer(float remainingSeconds)
    {
        if (timerText == null) return;

        float clamped = Mathf.Max(0f, remainingSeconds);
        int totalSeconds = Mathf.CeilToInt(clamped);

        if (totalSeconds != lastTimerSecond)
        {
            lastTimerSecond = totalSeconds;
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            timerText.text = string.Format("{0:00}:{1:00}", minutes, seconds);
        }

        bool low = clamped < lowTimeThreshold;
        if (low == isLowTime) return;

        isLowTime = low;
        timerText.color = low ? TimerWarningColor : NormalTimerColor;
        if (!low) timerText.rectTransform.localScale = Vector3.one;
    }

    // ---------------------------------------------------------------- Time bonus

    // Shows "+15s Speed Bonus!" and slides/fades it out over 1.5 seconds.
    public void ShowTimeBonus(int bonusSeconds)
    {
        ShowTimedPopup("+" + Mathf.Max(0, bonusSeconds) + "s Speed Bonus!", BonusColor);
    }

    // Red counterpart used by future infractions (jaywalking, wrong house, ...).
    public void ShowTimePenalty(int penaltySeconds)
    {
        ShowTimedPopup("-" + Mathf.Max(0, penaltySeconds) + "s Time Penalty!", PenaltyColor);
    }

    void ShowTimedPopup(string message, Color color)
    {
        if (bonusText == null) return;

        if (bonusCanvasGroup == null) bonusCanvasGroup = bonusText.GetComponent<CanvasGroup>();
        if (bonusCanvasGroup == null) bonusCanvasGroup = bonusText.gameObject.AddComponent<CanvasGroup>();
        bonusBasePosition = bonusText.rectTransform.anchoredPosition;

        bonusText.text = message;
        bonusText.color = color;
        bonusText.gameObject.SetActive(true);

        if (bonusRoutine != null) StopCoroutine(bonusRoutine);
        bonusRoutine = StartCoroutine(AnimateBonus());
    }

    IEnumerator AnimateBonus()
    {
        RectTransform rect = bonusText.rectTransform;
        const float rise = 14f;

        rect.anchoredPosition = bonusBasePosition + Vector2.down * (rise * 0.6f);
        bonusCanvasGroup.alpha = 0f;

        float t = 0f;
        const float fadeIn = 0.15f;
        while (t < fadeIn)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / fadeIn);
            bonusCanvasGroup.alpha = k;
            rect.anchoredPosition = Vector2.Lerp(
                bonusBasePosition + Vector2.down * (rise * 0.6f),
                bonusBasePosition + Vector2.up * rise,
                k);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(1.05f);

        t = 0f;
        const float fadeOut = 0.3f;
        while (t < fadeOut)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / fadeOut);
            bonusCanvasGroup.alpha = 1f - k;
            rect.anchoredPosition = Vector2.Lerp(
                bonusBasePosition + Vector2.up * rise,
                bonusBasePosition + Vector2.up * (rise * 1.8f),
                k);
            yield return null;
        }

        HideBonusNow();
        bonusRoutine = null;
    }

    void HideBonusNow()
    {
        if (bonusText == null) return;

        if (bonusCanvasGroup != null) bonusCanvasGroup.alpha = 0f;
        bonusText.rectTransform.anchoredPosition = bonusBasePosition;
        bonusText.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- Prompt

    // keyLabel can be "E", "[E]" or any key name; brackets are normalized.
    public void ShowInteractionPrompt(string keyLabel, string actionText)
    {
        if (interactionPromptRoot == null) return;

        if (interactionKeyText != null)
        {
            string key = string.IsNullOrWhiteSpace(keyLabel) ? "E" : keyLabel.Trim();
            if (key.StartsWith("[")) key = key.Substring(1);
            if (key.EndsWith("]")) key = key.Substring(0, key.Length - 1);
            interactionKeyText.text = key.ToUpperInvariant();
        }

        if (interactionActionText != null)
            interactionActionText.text = actionText;

        interactionPromptRoot.SetActive(true);
    }

    public void HideInteractionPrompt()
    {
        if (interactionPromptRoot != null) interactionPromptRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- Visibility

    // Used by intro, pause and win/lose screens.
    public void SetHUDVisible(bool isVisible)
    {
        if (gameplayHUDRoot != null) gameplayHUDRoot.SetActive(isVisible);
        if (!isVisible) HideInteractionPrompt();
    }
}
