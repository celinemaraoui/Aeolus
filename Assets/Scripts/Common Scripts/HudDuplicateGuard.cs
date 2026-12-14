using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudDuplicateGuard : MonoBehaviour
{
    private static readonly string[] hudNames = { "Timer", "Tasks", "Objective" };
    private static HudDuplicateGuard instance;

    public const float HudDistance = 1.25f;
    public const float HudDrop = 0.32f;
    public const float HudScale = 0.001f;
    public const float HudFontBoost = 1.35f;
    public static readonly Vector2 HudPixelSize = new Vector2(1200f, 360f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;

        GameObject go = new GameObject("HudDuplicateGuard");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HudDuplicateGuard>();
        instance.StartCoroutine(instance.Check());
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(Check());
    }

    private IEnumerator Check()
    {
        yield return new WaitForSecondsRealtime(0.5f);

        TMP_Text[] all = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool changed = false;

        foreach (string hudName in hudNames)
        {
            List<TMP_Text> matches = new List<TMP_Text>();
            foreach (TMP_Text t in all)
            {
                if (t != null && t.gameObject.name == hudName) matches.Add(t);
            }

            if (matches.Count < 2) continue;

            Scene active = SceneManager.GetActiveScene();
            TMP_Text keep = null;

            foreach (TMP_Text t in matches)
            {
                if (t.gameObject.activeInHierarchy && t.gameObject.scene == active)
                {
                    keep = t;
                    break;
                }
            }

            if (keep == null)
            {
                foreach (TMP_Text t in matches)
                {
                    if (t.gameObject.activeInHierarchy)
                    {
                        keep = t;
                        break;
                    }
                }
            }

            if (keep == null) keep = matches[0];

            foreach (TMP_Text t in matches)
            {
                if (t == keep) continue;

                Debug.LogWarning("HudDuplicateGuard: found a second '" + hudName + "' text at " + Path(t.transform)
                    + " (scene " + t.gameObject.scene.name + "). It was switched off. Delete it from the scene to clean up.", t);
                t.gameObject.SetActive(false);
                changed = true;
            }
        }

        MakeHudWorldSpace(all);

        int silenced = 0;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas c in canvases)
        {
            if (c == null || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            if (c.name.Contains("Simulator")) continue;

            GraphicRaycaster[] raycasters = c.GetComponents<GraphicRaycaster>();
            foreach (GraphicRaycaster gr in raycasters)
            {
                if (gr.enabled)
                {
                    gr.enabled = false;
                    silenced++;
                }
            }
        }

        Debug.Log("HudDuplicateGuard: switched off " + silenced + " screen-space raycaster(s) so the HUD cannot block VR clicks.");

        if (changed && GameProgressManager.Instance != null)
            GameProgressManager.Instance.RebindHud();
    }

    private static void MakeHudWorldSpace(TMP_Text[] all)
    {
        HashSet<Canvas> done = new HashSet<Canvas>();

        foreach (TMP_Text t in all)
        {
            if (t == null || System.Array.IndexOf(hudNames, t.gameObject.name) < 0) continue;
            StyleText(t);
            if (t.canvas == null) continue;

            Canvas c = t.canvas.rootCanvas;
            if (c == null || !done.Add(c)) continue;
            if (c.renderMode == RenderMode.WorldSpace || c.name.Contains("Simulator")) continue;

            RectTransform rt = c.GetComponent<RectTransform>();
            CanvasScaler scaler = c.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;

            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = Camera.main;
            rt.sizeDelta = HudPixelSize;
            rt.localScale = Vector3.one * HudScale;

            foreach (BaseRaycaster br in c.GetComponents<BaseRaycaster>()) br.enabled = false;

            if (c.GetComponent<HudHeadFollow>() == null) c.gameObject.AddComponent<HudHeadFollow>();
            Debug.Log("HudDuplicateGuard: HUD canvas '" + c.name + "' switched to world space and follows the head.");
        }
    }

    private static readonly HashSet<int> styled = new HashSet<int>();

    private static void StyleText(TMP_Text t)
    {
        t.color = Color.black;
        if (!styled.Add(t.GetInstanceID())) return;

        t.fontStyle |= FontStyles.Bold;
        if (t.enableAutoSizing)
        {
            t.fontSizeMin *= HudFontBoost;
            t.fontSizeMax *= HudFontBoost;
        }
        else
        {
            t.fontSize *= HudFontBoost;
        }
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;

        Material m = t.fontMaterial;
        if (m != null) m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    private static string Path(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}

public class HudHeadFollow : MonoBehaviour
{
    private const float PopSeconds = 1.1f;

    private Vector3 direction = Vector3.forward;
    private bool initialised;
    private bool returnHidden;
    private float nextScan;
    private TMP_Text[] texts = new TMP_Text[0];
    private TMP_Text objective;
    private string lastObjective = "";
    private float popTimer = 99f;

    private void LateUpdate()
    {
        bool returning = BoatCutsceneController.IsReturnTrip;
        if (Time.unscaledTime >= nextScan || returning != returnHidden)
        {
            nextScan = Time.unscaledTime + 1f;
            returnHidden = returning;
            texts = GetComponentsInChildren<TMP_Text>(true);
            ApplyVisibility();
        }

        Follow();
        UpdatePop();
    }

    private static bool IsTimer(TMP_Text t)
    {
        if (t.gameObject.name.ToLower().Contains("timer")) return true;
        string s = t.text;
        return !string.IsNullOrEmpty(s) && s.TrimStart().ToLower().StartsWith("time");
    }

    private void ApplyVisibility()
    {
        foreach (TMP_Text t in texts)
        {
            if (t == null) continue;

            string n = t.gameObject.name;
            if (n == "Objective") objective = t;

            if (IsTimer(t)) t.enabled = false;
            else if (n == "Tasks") t.enabled = !returnHidden;
        }
    }

    private void Follow()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Transform head = cam.transform;
        Vector3 flat = head.forward;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) flat = direction;
        flat.Normalize();

        if (!initialised)
        {
            direction = flat;
            initialised = true;
        }

        float k = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
        direction = Vector3.Slerp(direction, flat, k);
        if (direction.sqrMagnitude < 0.01f) direction = flat;
        direction.Normalize();

        transform.position = head.position + direction * HudDuplicateGuard.HudDistance + Vector3.down * HudDuplicateGuard.HudDrop;
        transform.rotation = Quaternion.LookRotation(transform.position - head.position, Vector3.up);
    }

    private void UpdatePop()
    {
        if (objective == null) return;

        string current = objective.text;
        if (current != lastObjective)
        {
            lastObjective = current;
            if (!string.IsNullOrWhiteSpace(current)) popTimer = 0f;
        }

        if (popTimer < PopSeconds)
        {
            popTimer += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(popTimer / PopSeconds);
            float scale = 1f + 0.4f * (1f - p) * (1f - p);
            objective.rectTransform.localScale = Vector3.one * scale;
            objective.alpha = (popTimer < 0.9f && Mathf.FloorToInt(popTimer * 6f) % 2 == 1) ? 0.25f : 1f;
        }
        else if (objective.rectTransform.localScale != Vector3.one)
        {
            objective.rectTransform.localScale = Vector3.one;
            objective.alpha = 1f;
        }
    }
}