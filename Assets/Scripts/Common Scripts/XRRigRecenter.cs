using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;

public class XRRigRecenter : MonoBehaviour
{
    private static XRRigRecenter instance;
    private Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;

        GameObject go = new GameObject("XRRigRecenter");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<XRRigRecenter>();
        Debug.Log("XRRigRecenter: active.");
        instance.Begin();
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
        Begin();
    }

    private void Begin()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(RecenterRoutine());
    }

    private IEnumerator RecenterRoutine()
    {
        bool simulator = SimulatorPresent();
        bool logged = false;
        float end = Time.unscaledTime + 2f;

        while (Time.unscaledTime < end)
        {
            XROrigin[] origins = FindObjectsByType<XROrigin>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (XROrigin origin in origins)
            {
                if (Recenter(origin, simulator, !logged)) logged = true;
            }

            yield return null;
        }
    }

    private static bool SimulatorPresent()
    {
        MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (MonoBehaviour mb in all)
        {
            if (mb != null && mb.GetType().Name.Contains("Simulator")) return true;
        }
        return false;
    }

    private static bool Recenter(XROrigin origin, bool simulator, bool log)
    {
        Camera cam = origin.Camera;
        GameObject offsetObject = origin.CameraFloorOffsetObject;
        if (cam == null || offsetObject == null) return false;

        Transform offset = offsetObject.transform;
        Vector3 head = offset.InverseTransformPoint(cam.transform.position);
        float standing = origin.CameraYOffset > 0.1f ? origin.CameraYOffset : 1.36f;

        float sideways = new Vector2(head.x, head.z).magnitude;
        bool abnormal = sideways > 1.5f || head.y > 2.5f || head.y < 0.2f;
        if (!simulator && !abnormal) return false;

        if (log)
        {
            Debug.Log("XRRigRecenter: head was " + head.ToString("F2") + " from the rig centre in '"
                + origin.gameObject.scene.name + "' (simulator " + simulator + "), XR Origin '" + origin.name
                + "' at " + origin.transform.position.ToString("F2") + ", parent "
                + (origin.transform.parent != null ? origin.transform.parent.name : "none") + ".");
        }

        offset.localPosition = new Vector3(-head.x, standing - head.y, -head.z);
        Physics.SyncTransforms();
        return true;
    }
}