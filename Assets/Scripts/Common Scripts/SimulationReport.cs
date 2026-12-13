using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SimulationReport : MonoBehaviour
{
    private const string MenuScene = "MainMenu";
    private const float FadeToBlackSeconds = 1.5f;
    private const float TextFadeSeconds = 0.8f;
    private const float ReportSeconds = 7f;

    private static SimulationReport instance;

    private Image blackImage;
    private TextMeshProUGUI reportText;
    private bool leaving;

    public static void Show()
    {
        if (instance != null) return;

        GameObject root = new GameObject("SimulationReport");
        instance = root.AddComponent<SimulationReport>();
        instance.Build();
        instance.StartCoroutine(instance.Run());
    }

    private void Build()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 0.4f;
        canvas.sortingOrder = 1000;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bg = new GameObject("Black", typeof(RectTransform));
        bg.transform.SetParent(transform, false);
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        blackImage = bg.AddComponent<Image>();
        blackImage.color = new Color(0f, 0f, 0f, 0f);
        blackImage.raycastTarget = false;

        GameObject textObj = new GameObject("Report", typeof(RectTransform));
        textObj.transform.SetParent(transform, false);
        RectTransform tRt = textObj.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.15f, 0.1f);
        tRt.anchorMax = new Vector2(0.85f, 0.9f);
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;
        reportText = textObj.AddComponent<TextMeshProUGUI>();
        reportText.text = BuildReport();
        reportText.fontSize = 52f;
        reportText.alignment = TextAlignmentOptions.Center;
        reportText.color = new Color(1f, 1f, 1f, 0f);
        reportText.raycastTarget = false;
    }

    private string BuildReport()
    {
        int total = 5;
        int done = 0;
        float initial = 180f;
        float remaining = 0f;

        GameProgressManager gpm = GameProgressManager.Instance;
        if (gpm != null)
        {
            total = Mathf.Max(1, gpm.GetTotalTasks());
            done = total - gpm.GetTasksRemaining();
            initial = Mathf.Max(1f, gpm.GetInitialTime());
            remaining = gpm.GetTimeRemaining();
        }

        float taskScore = (float)done / total * 70f;
        float timeScore = Mathf.Clamp01(remaining / initial) * 30f;
        int score = Mathf.RoundToInt(taskScore + timeScore);

        string grade;
        string feedback;
        if (score >= 90) { grade = "A"; feedback = "Excellent work. Every task was done quickly and correctly."; }
        else if (score >= 75) { grade = "B"; feedback = "Good job. The maintenance was completed with only small delays."; }
        else if (score >= 55) { grade = "C"; feedback = "Acceptable. Some tasks took too long or were missed."; }
        else { grade = "D"; feedback = "Needs improvement. Review the procedure and try again."; }

        float used = initial - remaining;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<size=90><b>SIMULATION COMPLETE</b></size>");
        sb.AppendLine();
        sb.AppendLine("Tasks completed: " + done + " / " + total);
        sb.AppendLine("Time used: " + Format(used) + " of " + Format(initial));
        sb.AppendLine("Time left: " + Format(remaining));
        sb.AppendLine();
        sb.AppendLine("<size=120><b>Grade " + grade + "</b></size>");
        sb.AppendLine("Score " + score + " / 100");
        sb.AppendLine();
        sb.AppendLine(feedback);
        return sb.ToString();
    }

    private IEnumerator Run()
    {
        float t = 0f;
        while (t < FadeToBlackSeconds)
        {
            t += Time.deltaTime;
            blackImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / FadeToBlackSeconds));
            yield return null;
        }

        t = 0f;
        while (t < TextFadeSeconds)
        {
            t += Time.deltaTime;
            reportText.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / TextFadeSeconds));
            yield return null;
        }

        yield return new WaitForSeconds(ReportSeconds);
        GoToMenu();
    }

    private void Update()
    {
        if (leaving || Keyboard.current == null) return;
        if (Keyboard.current.enterKey.wasPressedThisFrame) GoToMenu();
    }

    private void GoToMenu()
    {
        if (leaving) return;
        leaving = true;

        if (GameProgressManager.Instance != null) GameProgressManager.Instance.ResetProgress();
        SceneManager.LoadScene(MenuScene);
    }

    private static string Format(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }
}