using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Collider))]
public class LoadSceneTrigger : MonoBehaviour
{
    [SerializeField] private string sceneName = "NacelleScene";
    [SerializeField] private float delayBeforeLoad = 0.5f;
    [SerializeField] private float graceSecondsAfterSceneStart = 3f;
    [SerializeField] private Transform playerHead;

    private Collider zone;
    private bool loading;

    void Awake()
    {
        zone = GetComponent<Collider>();
    }

    void Update()
    {
        if (loading) return;
        if (Time.timeSinceLevelLoad < graceSecondsAfterSceneStart) return;

        Transform head = playerHead != null ? playerHead : (Camera.main != null ? Camera.main.transform : null);
        if (head == null) return;

        if (zone.bounds.Contains(head.position))
        {
            Debug.Log("Player entered scene trigger, loading " + sceneName + ". Head at " + head.position + ", zone " + zone.bounds, this);
            loading = true;
            StartCoroutine(LoadRoutine());
        }
    }

    private IEnumerator LoadRoutine()
    {
        yield return new WaitForSeconds(delayBeforeLoad);
        SceneManager.LoadScene(sceneName);
    }
}