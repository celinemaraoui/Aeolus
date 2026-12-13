using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class NacelleMaintenanceUIController : MonoBehaviour
{
    [Header("Panels (In Order)")]
    [SerializeField] private GameObject introPanel;
    [SerializeField] private GameObject safetyProtocolPanel;
    [SerializeField] private GameObject structureMaintenancePanel;
    [SerializeField] private GameObject maintenanceCompletedPanel;

    [Header("Structure Maintenance Tasks & DONE Button")]
    [SerializeField] private GameObject doneButtonObject;
    [SerializeField] private Image[] taskCheckIndicators;
    [SerializeField] private Color incompleteTaskColor = new Color(0.85f, 0.55f, 0.15f, 1f);
    [SerializeField] private Color completedTaskColor = new Color(0.2f, 0.8f, 0.35f, 1f);
    [SerializeField] private int totalRequiredTasks = 3;

    [Header("Instructions (shown in the Objective text)")]
    [SerializeField, TextArea(1, 3)] private string messageIntro = "Press MAINTENANCE on the screen to start";
    [SerializeField, TextArea(1, 3)] private string messageSafety = "Read the safety protocol on the screen then press GET INSTRUCTIONS";
    [SerializeField, TextArea(1, 3)] private string messageCompleted = "Maintenance completed. Press GO to return to the wind turbine tour";

    [Header("Buttons (optional: connects the clicks from code if the OnClick events are broken)")]
    [SerializeField] private Button maintenanceButton;
    [SerializeField] private Button getInstructionsButton;
    [SerializeField] private Button doneClickButton;
    [SerializeField] private Button goButton;

    [Header("Return Scene")]
    [SerializeField] private string windTourSceneName = "InsideWindTour";

    [Header("Keyboard Fallback")]
    [SerializeField] private Key advanceKey = Key.Enter;

    private bool[] taskCompleted;
    private int stage;

    public bool InstructionsOpened { get; private set; }

    private void Awake()
    {
        taskCompleted = new bool[totalRequiredTasks];

        if (maintenanceButton != null) maintenanceButton.onClick.AddListener(OnMaintenanceButtonPressed);
        if (getInstructionsButton != null) getInstructionsButton.onClick.AddListener(OnGetInstructionsPressed);
        if (doneClickButton != null) doneClickButton.onClick.AddListener(OnDoneButtonPressed);
        if (goButton != null) goButton.onClick.AddListener(OnGoButtonPressed);
    }

    private void Start()
    {
        stage = 0;
        InstructionsOpened = false;
        ResetAllTasks();
        ShowIntroPanel();
        Say(messageIntro);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (!Keyboard.current[advanceKey].wasPressedThisFrame) return;

        if (stage == 0) OnMaintenanceButtonPressed();
        else if (stage == 1) OnGetInstructionsPressed();
        else if (stage == 2) OnDoneButtonPressed();
        else if (stage == 3) OnGoButtonPressed();
    }

    private void Say(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        InstructionPanel panel = InstructionPanel.Instance;
        if (panel != null) panel.Say(message);
    }

    public void ShowIntroPanel()
    {
        SetActivePanel(introPanel);
    }

    public void OnMaintenanceButtonPressed()
    {
        Debug.Log("NacelleMaintenanceUIController: MAINTENANCE button pressed.", this);
        stage = 1;
        SetActivePanel(safetyProtocolPanel);
        Say(messageSafety);
    }

    public void OnGetInstructionsPressed()
    {
        Debug.Log("NacelleMaintenanceUIController: GET INSTRUCTIONS button pressed.", this);
        stage = 2;
        SetActivePanel(structureMaintenancePanel);
        UpdateDoneButtonVisibility();
        InstructionsOpened = true;
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.CompleteTaskOnce("NacelleInstructions");
    }

    public void OnDoneButtonPressed()
    {
        if (!AreAllTasksComplete()) return;
        stage = 3;
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.CompleteTaskOnce("NacelleDone");
        SetActivePanel(maintenanceCompletedPanel);
        Say(messageCompleted);
    }

    public void OnGoButtonPressed()
    {
        if (!string.IsNullOrEmpty(windTourSceneName))
        {
            TurbinePowerLever.ReturningFromMaintenance = true;
            SceneManager.LoadScene(windTourSceneName);
        }
    }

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