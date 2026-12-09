using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class NacelleMaintenanceUIController : MonoBehaviour
{
    [Header("Panels (In Order)")]
    [SerializeField] private GameObject introPanel;               // STAGE 3: BASE
    [SerializeField] private GameObject safetyProtocolPanel;      // SAFETY PROTOCOL
    [SerializeField] private GameObject structureMaintenancePanel;// STRUCTURE MAINTENANCE
    [SerializeField] private GameObject maintenanceCompletedPanel;// MAINTENANCE COMPLETED

    [Header("Structure Maintenance Tasks & DONE Button")]
    [SerializeField] private GameObject doneButtonObject;
    [SerializeField] private Image[] taskCheckIndicators;
    [SerializeField] private Color incompleteTaskColor = new Color(0.85f, 0.55f, 0.15f, 1f);
    [SerializeField] private Color completedTaskColor = new Color(0.2f, 0.8f, 0.35f, 1f);
    [SerializeField] private int totalRequiredTasks = 3; // 0: Wrench bolts, 1: Flush system, 2: Refill oil

    [Header("Return Scene")]
    [SerializeField] private string windTourSceneName = "InsideWindTour";

    private bool[] taskCompleted;

    private void Awake()
    {
        taskCompleted = new bool[totalRequiredTasks];
    }

    private void Start()
    {
        ResetAllTasks();
        ShowIntroPanel();
    }

    // --- Button Hookups ---

    public void ShowIntroPanel()
    {
        SetActivePanel(introPanel);
    }

    // Hook to MAINTENANCE button on Intro Panel
    public void OnMaintenanceButtonPressed()
    {
        SetActivePanel(safetyProtocolPanel);
    }

    // Hook to GET INSTRUCTIONS button on Safety Protocol Panel
    public void OnGetInstructionsPressed()
    {
        SetActivePanel(structureMaintenancePanel);
        UpdateDoneButtonVisibility();
    }

    // Hook to DONE button on Structure Maintenance Panel
    public void OnDoneButtonPressed()
    {
        if (!AreAllTasksComplete()) return;
        SetActivePanel(maintenanceCompletedPanel);
    }

    // Hook to GO button on Maintenance Completed Panel
    public void OnGoButtonPressed()
    {
        if (!string.IsNullOrEmpty(windTourSceneName))
        {
            SceneManager.LoadScene(windTourSceneName);
        }
    }

    // --- Repair Task Progress (Call from your repair scripts) ---

    public void CompleteTask(int taskIndex)
    {
        if (taskIndex < 0 || taskIndex >= taskCompleted.Length) return;
        if (taskCompleted[taskIndex]) return;

        taskCompleted[taskIndex] = true;

        if (taskCheckIndicators != null && taskIndex < taskCheckIndicators.Length && taskCheckIndicators[taskIndex] != null)
        {
            taskCheckIndicators[taskIndex].color = completedTaskColor;
        }

        UpdateDoneButtonVisibility();
    }

    public void ResetAllTasks()
    {
        for (int i = 0; i < taskCompleted.Length; i++)
        {
            taskCompleted[i] = false;
            if (taskCheckIndicators != null && i < taskCheckIndicators.Length && taskCheckIndicators[i] != null)
            {
                taskCheckIndicators[i].color = incompleteTaskColor;
            }
        }

        UpdateDoneButtonVisibility();
    }

    public bool AreAllTasksComplete()
    {
        for (int i = 0; i < taskCompleted.Length; i++)
        {
            if (!taskCompleted[i]) return false;
        }
        return true;
    }

    private void UpdateDoneButtonVisibility()
    {
        if (doneButtonObject != null)
        {
            doneButtonObject.SetActive(AreAllTasksComplete());
        }
    }

    private void SetActivePanel(GameObject targetPanel)
    {
        if (introPanel != null) introPanel.SetActive(introPanel == targetPanel);
        if (safetyProtocolPanel != null) safetyProtocolPanel.SetActive(safetyProtocolPanel == targetPanel);
        if (structureMaintenancePanel != null) structureMaintenancePanel.SetActive(structureMaintenancePanel == targetPanel);
        if (maintenanceCompletedPanel != null) maintenanceCompletedPanel.SetActive(maintenanceCompletedPanel == targetPanel);
    }
}