using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.XR.CoreUtils;

public class SimulationReport : MonoBehaviour
{
    private const string MenuScene = "MainMenu";
    private const float FadeInSeconds = 1.5f;
    private const float ReportSeconds = 7f;
    private const float PanelDistance = 1.9f;
    private const float PanelWidth = 1100f;
    private const float PanelHeight = 800f;
    private const float PanelScale = 0.0016f;
    private const float FrameThickness = 6f;

    private static SimulationReport instance;

    private CanvasGroup panelGroup;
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
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 1000;

        RectTransform rootRt = gameObject.GetComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        transform.localScale = Vector3.one * PanelScale;

        panelGroup = gameObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;
        panelGroup.interactable = false;
        panelGroup.blocksRaycasts = false;

        if (cam != null)
        {
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            if (look.sqrMagnitude < 0.001f) look = Vector3.forward;
            look.Normalize();
            transform.position = cam.transform.position + look * PanelDistance;
            transform.rotation = Quaternion.LookRotation(look, Vector3.up);
        }

        XROrigin origin = FindFirstObjectByType<XROrigin>();
        if (origin != null) transform.SetParent(origin.transform, true);

        GameObject bg = new GameObject("Tint", typeof(RectTransform));
        bg.transform.SetParent(transform, false);
        Stretch(bg.GetComponent<RectTransform>());
        Image bgImage = bg.AddComponent<Image>();
        bgImage.color = new Color(0.04f, 0.06f, 0.09f, 0.78f);
        bgImage.raycastTarget = false;

        Edge(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -FrameThickness), Vector2.zero);
        Edge(new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, FrameThickness));
        Edge(new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(FrameThickness, 0f));
        Edge(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-FrameThickness, 0f), Vector2.zero);

        GameObject textObj = new GameObject("Report", typeof(RectTransform));
        textObj.transform.SetParent(transform, false);
        RectTransform tRt = textObj.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.06f, 0.06f);
        tRt.anchorMax = new Vector2(0.94f, 0.94f);
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;
        reportText = textObj.AddComponent<TextMeshProUGUI>();
        reportText.text = BuildReport();
        reportText.fontSize = 44f;
        reportText.alignment = TextAlignmentOptions.Center;
        reportText.color = Color.white;
        reportText.raycastTarget = false;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private void Edge(Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject("Edge", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = offsetMin;
        r.offsetMax = offsetMax;
        Image img = go.AddComponent<Image>();
        img.color = new Color32(0xED, 0x9B, 0x2E, 255);
        img.raycastTarget = false;
    }

    private string BuildReport()
    {
        int total = 5;
        int done = 0;
        float initial = 180f;
        float remaining = 0f;
        float used = 0f;

        GameProgressManager gpm = GameProgressManager.Instance;
        if (gpm != null)
        {
            total = Mathf.Max(1, gpm.GetTotalTasks());
            done = total - gpm.GetTasksRemaining();
            initial = Mathf.Max(1f, gpm.GetInitialTime());
            remaining = gpm.GetTimeRemaining();
            used = gpm.GetElapsedTime();
        }

        float taskScore = (float)done / total * 70f;
        float timeScore = used <= initial ? 30f : 30f * Mathf.Clamp01(1f - (used - initial) / initial);
        int score = Mathf.RoundToInt(taskScore + timeScore);

        string grade;
        string feedback;
        if (score >= 90) { grade = "A"; feedback = "Excellent work. Every task was done quickly and correctly."; }
        else if (score >= 75) { grade = "B"; feedback = "Good job. The maintenance was completed with only small delays."; }
        else if (score >= 55) { grade = "C"; feedback = "Acceptable. Some tasks took too long or were missed."; }
        else { grade = "D"; feedback = "Needs improvement. Review the procedure and try again."; }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<size=64><b>SIMULATION COMPLETE</b></size>");
        sb.AppendLine();
        sb.AppendLine("Tasks completed: " + done + " / " + total);
        sb.AppendLine("Time taken: " + Format(used));
        sb.AppendLine();
        sb.AppendLine("<size=84><b>Grade " + grade + "</b></size>");
        sb.AppendLine("Score " + score + " / 100");
        sb.AppendLine();
        sb.AppendLine(feedback);
        return sb.ToString();
    }

    private IEnumerator Run()
    {
        float t = 0f;
        while (t < FadeInSeconds)
        {
            t += Time.deltaTime;
            panelGroup.alpha = Mathf.Clamp01(t / FadeInSeconds);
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

        BoatCutsceneController.IsReturnTrip = false;
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.ResetProgress();
        SceneManager.LoadScene(MenuScene);
    }

    private static string Format(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }
}