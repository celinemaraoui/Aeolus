using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InstructionPanel : MonoBehaviour
{
    public static InstructionPanel Instance { get; private set; }

    [SerializeField] private TMP_Text text;
    [SerializeField] private string textObjectName = "Objective";

    private readonly List<TMP_Text> targets = new List<TMP_Text>();
    private string lastMessage = "";
    private Coroutine hideRoutine;

    private void Awake()
    {
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Resolve();
    }

    private void OnEnable()
    {
        StartCoroutine(RefreshLoop());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Resolve();
        Apply();
    }

    private IEnumerator RefreshLoop()
    {
        WaitForSeconds wait = new WaitForSeconds(1f);
        while (true)
        {
            yield return wait;
            if (!string.IsNullOrEmpty(lastMessage)) Apply();
        }
    }

    private void Resolve()
    {
        targets.Clear();
        if (text != null) targets.Add(text);

        if (!string.IsNullOrWhiteSpace(textObjectName))
        {
            TMP_Text[] all = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (TMP_Text t in all)
            {
                if (t != null && t.gameObject.name == textObjectName && !targets.Contains(t))
                    targets.Add(t);
            }
        }

        if (targets.Count == 0)
            Debug.LogWarning("InstructionPanel: no text found. Add a TextMeshPro text named \"" + textObjectName + "\" to the HUD of this scene.", this);
    }

    private void Apply()
    {
        bool missing = targets.Count == 0;
        foreach (TMP_Text t in targets)
        {
            if (t == null)
            {
                missing = true;
                break;
            }
        }

        if (missing) Resolve();

        foreach (TMP_Text t in targets)
        {
            if (t != null && t.text != lastMessage) t.text = lastMessage;
        }
    }

    private static string Clean(string message)
    {
        if (string.IsNullOrEmpty(message)) return "";

        string cleaned = message.Replace("...", "");
        cleaned = cleaned.Replace(". ", "\n");
        return cleaned.TrimEnd('.', ' ');
    }

    public void Say(string message, float seconds = 0f)
    {
        lastMessage = Clean(message);
        Apply();

        if (hideRoutine != null) StopCoroutine(hideRoutine);
        if (seconds > 0f) hideRoutine = StartCoroutine(ClearAfter(seconds));
    }

    public void Clear()
    {
        lastMessage = "";
        Apply();
    }

    private IEnumerator ClearAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        Clear();
    }
}