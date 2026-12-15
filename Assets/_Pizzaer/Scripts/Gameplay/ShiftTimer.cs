using UnityEngine;
using UnityEngine.Events;

// Counts down the current shift and pushes the remaining time to the HUD.
// DeliveryManager calls AddTime() when a delivery succeeds and AddPenalty()
// for future infractions (jaywalking, restricted areas, etc.).
public class ShiftTimer : MonoBehaviour
{
    public static ShiftTimer Instance { get; private set; }

    [Header("Shift")]
    [Tooltip("Length of one shift in seconds. 180 = 03:00.")]
    public float shiftDurationSeconds = 180f;
    public bool startAutomatically = true;
    public bool resetOnStart = true;

    [Header("Runtime (read only)")]
    public float remainingSeconds = 180f;
    public bool isRunning;
    public bool isPaused;
    public bool hasEnded;

    [Header("Events")]
    public UnityEvent onShiftEnded;

    int lastHudSecond = -1;

    void Awake()
    {
        if (Instance != null && Instance != this)
            Debug.LogWarning("[ShiftTimer] More than one ShiftTimer in the scene. Using " + Instance.name + ".");
        Instance = this;
    }

    void Start()
    {
        if (resetOnStart) remainingSeconds = Mathf.Max(0f, shiftDurationSeconds);
        isRunning = startAutomatically;
        isPaused = false;
        hasEnded = false;

        if (HUDManager.Instance != null) HUDManager.Instance.UpdateTimer(remainingSeconds);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!isRunning || isPaused || hasEnded) return;

        remainingSeconds -= Time.deltaTime;

        if (remainingSeconds <= 0f)
        {
            Expire();
            return;
        }

        int second = Mathf.CeilToInt(remainingSeconds);
        if (second != lastHudSecond)
        {
            lastHudSecond = second;
            PushToHUD();
        }
    }

    // Adds seconds and shows the green bonus popup.
    public void AddTime(int seconds)
    {
        if (seconds <= 0 || hasEnded) return;

        remainingSeconds += seconds;
        lastHudSecond = -1;
        isRunning = true;
        isPaused = false;

        PushToHUD();
        if (HUDManager.Instance != null) HUDManager.Instance.ShowTimeBonus(seconds);
    }

    // Subtracts seconds and shows the red penalty popup.
    public void AddPenalty(int seconds)
    {
        if (seconds <= 0 || hasEnded) return;

        remainingSeconds = Mathf.Max(0f, remainingSeconds - seconds);
        lastHudSecond = -1;

        PushToHUD();
        if (HUDManager.Instance != null) HUDManager.Instance.ShowTimePenalty(seconds);

        if (remainingSeconds <= 0f && isRunning) Expire();
    }

    // Hard-set the clock (e.g. start/stop a shift from a menu).
    public void SetTime(float seconds, bool run)
    {
        remainingSeconds = Mathf.Max(0f, seconds);
        isRunning = run;
        hasEnded = false;
        lastHudSecond = -1;
        PushToHUD();
    }

    public void Pause() { isPaused = true; }
    public void Resume() { isPaused = false; }

    public void StartShift()
    {
        ResetTimer(shiftDurationSeconds);
        isRunning = true;
    }

    public void StopShift()
    {
        isRunning = false;
        isPaused = false;
    }

    public void ResetTimer(float seconds = -1f)
    {
        if (seconds < 0f) seconds = shiftDurationSeconds;
        remainingSeconds = Mathf.Max(0f, seconds);
        isPaused = false;
        hasEnded = false;
        lastHudSecond = -1;
        PushToHUD();
    }

    void Expire()
    {
        if (hasEnded) return;

        hasEnded = true;
        isRunning = false;
        remainingSeconds = 0f;
        lastHudSecond = 0;
        PushToHUD();

        if (onShiftEnded != null) onShiftEnded.Invoke();
    }

    void PushToHUD()
    {
        if (HUDManager.Instance != null) HUDManager.Instance.UpdateTimer(remainingSeconds);
    }
}
