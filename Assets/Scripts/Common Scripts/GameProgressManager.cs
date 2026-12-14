using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameProgressManager : MonoBehaviour
{
    public static GameProgressManager Instance { get; private set; }

    [Header("Task Complete Sound")]
    [SerializeField] private AudioClip taskCompleteClip;
    [SerializeField, Range(0f, 1f)] private float taskCompleteVolume = 0.7f;
    private AudioSource audioSource;
    private static AudioClip generatedChime;

    private const float TargetSeconds = 300f;
    private int totalGameTasks = 13;
    private readonly System.Collections.Generic.HashSet<string> completedTaskIds = new System.Collections.Generic.HashSet<string>();
    private int tasksRemaining;
    private float initialTime;
    private float elapsedTime;

    [Header("Global Timer Settings")]
    [SerializeField] private float timeRemaining = 180f;
    [SerializeField] private bool isTimerRunning = true;

    [Header("Optional Scene HUD References (Auto-found if left empty)")]
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text tasksText;

    [Header("HUD Object Names (Used when auto-finding across scenes)")]
    [SerializeField] private string timerObjectName = "Timer";
    [SerializeField] private string tasksObjectName = "Tasks";

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        tasksRemaining = totalGameTasks;
        initialTime = TargetSeconds;
        SceneManager.sceneLoaded += OnSceneLoaded;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    void Start()
    {
        BindSceneHUDReferences();
        RefreshHUD();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindSceneHUDReferences();
        RefreshHUD();
    }

    void Update()
    {
        if (!isTimerRunning) return;

        elapsedTime += Time.deltaTime;
        DisplayTime(elapsedTime);
    }

    public void CompleteTask(int amount = 1)
    {
        if (amount <= 0) return;

        tasksRemaining = Mathf.Max(0, tasksRemaining - amount);
        UpdateTaskUI();
        PlayTaskSound();
        Debug.Log($"Global task completed! Tasks remaining across game: {tasksRemaining}");
    }

    public void CompleteTaskOnce(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!completedTaskIds.Add(id)) return;
        Debug.Log("Task counted: " + id);
        CompleteTask();
    }

    private void PlayTaskSound()
    {
        if (audioSource == null) return;

        AudioClip clip = taskCompleteClip != null ? taskCompleteClip : GetChime();
        audioSource.PlayOneShot(clip, taskCompleteVolume);
    }

    private static AudioClip GetChime()
    {
        if (generatedChime != null) return generatedChime;

        const int rate = 44100;
        int length = (int)(rate * 0.55f);
        float[] data = new float[length];

        for (int i = 0; i < length; i++)
        {
            float t = (float)i / rate;
            float first = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-6f * t);
            float tSecond = Mathf.Max(0f, t - 0.12f);
            float second = t >= 0.12f ? Mathf.Sin(2f * Mathf.PI * 1318.5f * tSecond) * Mathf.Exp(-5f * tSecond) : 0f;
            float attack = Mathf.Clamp01(t / 0.005f);
            data[i] = (first * 0.5f + second * 0.6f) * attack;
        }

        generatedChime = AudioClip.Create("TaskChime", length, 1, rate, false);
        generatedChime.SetData(data, 0);
        return generatedChime;
    }

    public void SetTotalGameTasks(int newTotal)
    {
        totalGameTasks = Mathf.Max(0, newTotal);
        tasksRemaining = totalGameTasks;
        UpdateTaskUI();
    }

    public void SetTimerRunning(bool running)
    {
        isTimerRunning = running;
    }

    public void RebindHud()
    {
        timerText = null;
        tasksText = null;
        BindSceneHUDReferences();
        RefreshHUD();
    }

    public bool IsTimerRunning => isTimerRunning;
    public int GetTotalTasks() => totalGameTasks;
    public float GetInitialTime() => initialTime;

    public void ResetProgress()
    {
        completedTaskIds.Clear();
        tasksRemaining = totalGameTasks;
        elapsedTime = 0f;
        isTimerRunning = true;
        RefreshHUD();
    }

    public int GetTasksRemaining() => tasksRemaining;
    public float GetTimeRemaining() => Mathf.Max(0f, initialTime - elapsedTime);
    public float GetElapsedTime() => elapsedTime;

    private void RefreshHUD()
    {
        DisplayTime(elapsedTime);
        UpdateTaskUI();
    }

    private void DisplayTime(float timeToDisplay)
    {
        if (timerText == null) return;

        int minutes = Mathf.FloorToInt(timeToDisplay / 60f);
        int seconds = Mathf.FloorToInt(timeToDisplay % 60f);
        timerText.text = string.Format("Time: {0:00}:{1:00}", minutes, seconds);
    }

    private void UpdateTaskUI()
    {
        if (tasksText == null) return;

        tasksText.text = "Tasks Remaining: " + tasksRemaining;
    }

    private void BindSceneHUDReferences()
    {
        if (timerText == null && !string.IsNullOrWhiteSpace(timerObjectName))
        {
            GameObject timerObj = GameObject.Find(timerObjectName);
            if (timerObj != null) timerText = timerObj.GetComponent<TMP_Text>();
        }

        if (tasksText == null && !string.IsNullOrWhiteSpace(tasksObjectName))
        {
            GameObject tasksObj = GameObject.Find(tasksObjectName);
            if (tasksObj != null) tasksText = tasksObj.GetComponent<TMP_Text>();
        }
    }
}