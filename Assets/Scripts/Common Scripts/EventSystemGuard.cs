using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class EventSystemGuard : MonoBehaviour
{
    private static EventSystemGuard instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;

        GameObject go = new GameObject("EventSystemGuard");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EventSystemGuard>();
        instance.StartCoroutine(instance.Report());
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
        StartCoroutine(Report());
    }

    private IEnumerator Report()
    {
        yield return new WaitForSecondsRealtime(0.5f);

        EventSystem[] all = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        StringBuilder list = new StringBuilder();

        foreach (EventSystem es in all)
        {
            list.Append("[" + es.name + " | scene " + es.gameObject.scene.name + " | enabled " + es.enabled + " | modules ");
            foreach (BaseInputModule module in es.GetComponents<BaseInputModule>())
            {
                list.Append(module.GetType().Name + (module.enabled ? "(on) " : "(off) "));
            }
            list.Append("] ");
        }

        Debug.Log("EventSystemGuard: " + all.Length + " event system(s): " + list);
    }
}