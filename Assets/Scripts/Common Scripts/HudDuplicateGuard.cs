using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class HudDuplicateGuard : MonoBehaviour
{
    private static readonly string[] hudNames = { "Timer", "Tasks", "Objective" };
    private static HudDuplicateGuard instance;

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