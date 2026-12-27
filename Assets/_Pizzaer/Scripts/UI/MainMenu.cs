
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject titlePanel;
    public GameObject levelSelectionPanel;
    public GameObject storyPanel;

    // Stores which gameplay scene the player selected.
    private string selectedScene;

    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        // Check that all panels are assigned.
        if (titlePanel == null ||
            levelSelectionPanel == null ||
            storyPanel == null)
        {
            Debug.LogError("MainMenu: Please assign all three panels in the Inspector!");
            return;
        }

        // Show only the main menu at the beginning.
        ShowMainMenu();
    }

    // Show Main Menu
    private void ShowMainMenu()
    {
        titlePanel.SetActive(true);
        levelSelectionPanel.SetActive(false);
        storyPanel.SetActive(false);
    }

    // Play Button: Main Menu -> Level Selection
    public void OnPlay()
    {
        titlePanel.SetActive(false);
        levelSelectionPanel.SetActive(true);
        storyPanel.SetActive(false);
    }

    // Level 1 Button: Select Town
    public void OnSelectLevel1()
    {
        selectedScene = "Town";
        OpenStoryPanel();

        Debug.Log("Selected Level 1: Town");
    }

    // Level 2 Button: Select Town2
    public void OnSelectLevel2()
    {
        selectedScene = "Town 2";
        OpenStoryPanel();

        Debug.Log("Selected Level 2: Town2");
    }

    // Show Story Panel after selecting a level.
    private void OpenStoryPanel()
    {
        titlePanel.SetActive(false);
        levelSelectionPanel.SetActive(false);
        storyPanel.SetActive(true);
    }

    // Start Button: Story Panel -> Selected Gameplay Scene
    public void OnStartGame()
    {
        if (string.IsNullOrEmpty(selectedScene))
        {
            Debug.LogError("Please select a level first!");
            return;
        }

        Debug.Log("Loading scene: " + selectedScene);

        LevelProgress.ResetForNewGame();
        SceneManager.LoadScene(selectedScene);
    }

    // Back Button: Level Selection -> Main Menu
    public void OnBackToMainMenu()
    {
        ShowMainMenu();
    }

    // Back Button: Story Panel -> Level Selection
    public void OnBackToLevelSelection()
    {
        storyPanel.SetActive(false);
        levelSelectionPanel.SetActive(true);
    }

    // Quit Button
    public void OnQuit()
    {
        Application.Quit();
    }
}
