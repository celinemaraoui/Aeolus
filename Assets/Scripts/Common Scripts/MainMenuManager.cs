using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string gameSceneName = "OfficeScene";

    [Header("UI References")]
    [SerializeField] private GameObject menuContentPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Settings And Credits")]
    [SerializeField] private bool useBuiltInPanels = true;
    private const string creditsText = "<size=130%><b>Project made by Aeolus</b></size>\n\n<color=#ED9B2E>Programming</color>\nCeline Maraoui\n\n<color=#ED9B2E>UI</color>\nFrancesca\n\n<color=#ED9B2E>3D Models</color>\nSergio and Gus\n\n<color=#ED9B2E>Scene Baking, Lighting, etc.</color>\nSergio";

    void Start()
    {
        if (menuContentPanel != null)
        {
            menuContentPanel.SetActive(true);
        }

        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    public void StartGame()
    {
        Debug.Log("Loading gameplay scene: " + gameSceneName);

        if (menuContentPanel != null)
        {
            menuContentPanel.SetActive(false);
        }

        SceneManager.LoadScene(gameSceneName);
    }

    public void OpenSettings()
    {
        if (menuContentPanel != null) menuContentPanel.SetActive(false);

        if (useBuiltInPanels)
        {
            PauseMenu.OpenSettingsStandalone(ReturnToMainMenu);
            return;
        }

        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void OpenCredits()
    {
        if (menuContentPanel != null) menuContentPanel.SetActive(false);
        PauseMenu.OpenCreditsStandalone(creditsText, ReturnToMainMenu);
    }

    public void ReturnToMainMenu()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (menuContentPanel != null) menuContentPanel.SetActive(true);
    }

    public void QuitGame()
    {
        Debug.Log("MainMenuManager: quit pressed");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}