using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Shows everything on screen in gameplay scenes. Lives on the Canvas.
// HUD elements are driven by HUDManager; this class owns dialogue, money,
// and the win / fail result panel.
public class UIManager : MonoBehaviour
{
    [Header("HUD")]
    public TMP_Text moneyText;
    public TMP_Text orderText;
    public GameObject promptPanel;      // legacy "Press E" fallback

    [Header("Dialogue")]
    public GameObject dialoguePanel;
    public TMP_Text speakerText;
    public TMP_Text lineText;
    public float dialogueSeconds = 3f;

    [Header("Result (win / fail)")]
    public GameObject resultPanel;
    public TMP_Text resultTitleText;
    public TMP_Text resultBodyText;
    public TMP_Text resultPrimaryLabel;
    public Button resultPrimaryButton;
    public Button resultMenuButton;

    [Header("Scenes")]
    public string newGameSceneName = "Town";
    public string menuSceneName = "GameMenu";

    enum ResultMode { None, NextLevel, Retry, Final }
    ResultMode resultMode = ResultMode.None;
    Coroutine hideRoutine;

    void Awake()
    {
        SetActiveSafe(promptPanel, false);
        SetActiveSafe(dialoguePanel, false);
        SetActiveSafe(resultPanel, false);

        if (resultPrimaryButton != null)
            resultPrimaryButton.onClick.AddListener(OnResultPrimary);
        if (resultMenuButton != null)
            resultMenuButton.onClick.AddListener(OnResultMenu);
    }

    // Until the real UI is built, missing fields only log instead of crashing.
    static void SetActiveSafe(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }

    static void SetTextSafe(TMP_Text label, string text)
    {
        if (label != null) label.text = text;
        else Debug.Log("[UI] " + text);
    }

    public void SetMoney(int amount)
    {
        if (HUDManager.Instance != null) HUDManager.Instance.UpdateMoney(amount);
        if (moneyText != null) moneyText.text = "$" + amount;
    }

    public void SetOrder(string text)
    {
        if (orderText != null) orderText.text = text;
        else if (HUDManager.Instance == null) Debug.Log("[UI] " + text);
    }

    public void ShowPrompt(bool show)
    {
        SetActiveSafe(promptPanel, show);
    }

    // Show a line of dialogue, then hide it after a few seconds.
    public void ShowDialogue(string speaker, string line)
    {
        if (speakerText != null && lineText != null)
        {
            speakerText.text = speaker;
            lineText.text = line;
        }
        else Debug.Log("[UI] " + speaker + ": " + line);

        SetActiveSafe(dialoguePanel, true);

        if (hideRoutine != null) StopCoroutine(hideRoutine);
        hideRoutine = StartCoroutine(HideDialogueLater());
    }

    IEnumerator HideDialogueLater()
    {
        yield return new WaitForSecondsRealtime(dialogueSeconds);
        SetActiveSafe(dialoguePanel, false);
    }

    // Button: Hide Dialogue
    public void HideDialogue()
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
            hideRoutine = null;
        }

        SetActiveSafe(dialoguePanel, false);
    }

    // ---------------------------------------------------------------- Result

    public void ShowWin(int totalMoney)
    {
        DeliveryManager dm = DeliveryManager.Instance;
        int delivered = dm != null ? dm.currentIndex : 0;
        int total = dm != null && dm.orders != null ? dm.orders.Count : delivered;

        bool hasNext = dm != null && !string.IsNullOrWhiteSpace(dm.nextSceneName);
        resultMode = hasNext ? ResultMode.NextLevel : ResultMode.Final;

        string body = "You delivered " + delivered + " / " + total + " pizzas and earned $" + totalMoney + "!";
        if (hasNext && dm != null) body += "\nNext stop: " + dm.nextSceneName + ".";

        ShowResult("SHIFT COMPLETE", body, hasNext ? "NEXT SHIFT" : "PLAY AGAIN");
    }

    public void ShowFail(string reason)
    {
        resultMode = ResultMode.Retry;
        ShowResult("SHIFT OVER", reason + "\nRetry the shift to try again.", "RETRY");
    }

    void ShowResult(string title, string body, string primaryLabel)
    {
        SetActiveSafe(promptPanel, false);
        SetActiveSafe(dialoguePanel, false);

        if (resultTitleText != null) resultTitleText.text = title;
        if (resultBodyText != null) resultBodyText.text = body;
        if (resultPrimaryLabel != null) resultPrimaryLabel.text = primaryLabel;

        if (resultPanel == null)
        {
            // Don't freeze the game if there is nowhere to show the result.
            Debug.Log("[UI] " + title + " - " + body);
            return;
        }

        if (HUDManager.Instance != null) HUDManager.Instance.SetHUDVisible(false);
        resultPanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None; // let the player click buttons
        Cursor.visible = true;
        Time.timeScale = 0f;                     // freeze the game
    }

    void OnResultPrimary()
    {
        DeliveryManager dm = DeliveryManager.Instance;

        switch (resultMode)
        {
            case ResultMode.NextLevel:
                if (dm != null && !string.IsNullOrWhiteSpace(dm.nextSceneName))
                    LoadGameplayScene(dm.nextSceneName);
                else
                    PlayAgain();
                break;

            case ResultMode.Retry:
                LoadGameplayScene(SceneManager.GetActiveScene().name);
                break;

            case ResultMode.Final:
            default:
                PlayAgain();
                break;
        }
    }

    void OnResultMenu()
    {
        BackToMenu();
    }

    // Button: Play Again (new game from Town)
    public void PlayAgain()
    {
        LevelProgress.ResetForNewGame();
        LoadGameplayScene(newGameSceneName);
    }

    // Button: Main Menu
    public void BackToMenu()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(menuSceneName);
    }

    static void LoadGameplayScene(string sceneName)
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.LoadScene(sceneName);
    }
}
