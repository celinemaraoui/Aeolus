using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TurbinePowerLever : MonoBehaviour
{
    [Header("Lever Visuals")]
    [SerializeField] private Transform leverHandle;
    [SerializeField] private Transform pivotPoint;
    [SerializeField] private Vector3 pivotAxis = Vector3.right;
    [SerializeField] private float pulledDownAngle = 45f;
    [SerializeField] private float rotateSpeed = 90f;

    [Header("Lighting Control")]
    [SerializeField] private Light directionalLight;
    [SerializeField] private Light[] smallIndicatorLights;
    [SerializeField] private GameObject[] powerOnObjects;

    [Header("Ladder Access")]
    [SerializeField] private GameObject ladderClimbZoneOrTrigger;
    [SerializeField] private Behaviour[] ladderComponentsToEnable;

    [Header("Guidance")]
    [SerializeField] private BlinkHighlight leverBlink;
    [SerializeField] private BlinkHighlight ladderBlink;
    [SerializeField, TextArea(1, 3)] private string startMessage = "Pull down the handle to unlock the ladder";
    [SerializeField, TextArea(1, 3)] private string pulledMessage = "Climb the ladder";

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip pullDownClip;
    [SerializeField] private AudioClip pullUpClip;
    [SerializeField, Range(0f, 1f)] private float audioVolume = 1f;

    [Header("Return Visit (after the Nacelle repair)")]
    [SerializeField] private string nacelleSceneName = "NacelleScene";
    [SerializeField] private bool forceReturnVisit;
    [SerializeField, TextArea(1, 3)] private string returnMessage = "Maintenance done. Pull the handle up to restart the turbine";
    [SerializeField, TextArea(1, 3)] private string finishedMessage = "Turbine restarted. Time to head back";
    [SerializeField] private string nextSceneName = "VesselScene";
    [SerializeField] private float delayBeforeLoad = 2f;
    [SerializeField] private float fadeSeconds = 1.5f;

    [Header("Optional: trigger from code instead of an Inspector event")]
    [SerializeField] private XRBaseInteractable leverInteractable;

    [Header("Optional Extra Actions")]
    [SerializeField] private UnityEvent onPowerTurnedOn;

    public static bool ReturningFromMaintenance;

    private const float MinRotateSpeed = 270f;

    private XRBaseInteractable ladderInteractable;
    private bool isPowerOn;
    private bool returnMode;
    private bool finished;
    private float currentAngle;
    private float targetAngle;

    private static string lastUnloadedScene = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        ReturningFromMaintenance = false;
        lastUnloadedScene = "";
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        lastUnloadedScene = scene.name;
    }

    void OnEnable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.AddListener(OnLeverSelected);
    }

    void OnDisable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.RemoveListener(OnLeverSelected);

        if (ladderInteractable != null)
            ladderInteractable.selectEntered.RemoveListener(OnLadderGrabbed);
    }

    void Start()
    {
        returnMode = forceReturnVisit || ReturningFromMaintenance || lastUnloadedScene == nacelleSceneName;
        ReturningFromMaintenance = false;
        lastUnloadedScene = "";
        Debug.Log("TurbinePowerLever: return visit = " + returnMode, this);

        if (returnMode)
        {
            StartReturnVisit();
            return;
        }

        SetPowerState(false, invokeEvent: false);

        if (leverBlink != null) leverBlink.SetBlinking(true);
        if (ladderBlink != null) ladderBlink.SetBlinking(false);
        FindLadderInteractable();
        Say(startMessage);
    }

    private void StartReturnVisit()
    {
        SetPowerState(true, invokeEvent: false);

        LoadSceneTrigger[] triggers = FindObjectsByType<LoadSceneTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (LoadSceneTrigger trigger in triggers)
            trigger.enabled = false;

        if (ladderComponentsToEnable != null)
        {
            foreach (Behaviour comp in ladderComponentsToEnable)
                if (comp != null) comp.enabled = false;
        }

        if (leverHandle != null && pivotPoint != null)
            leverHandle.RotateAround(pivotPoint.position, pivotAxis.normalized, pulledDownAngle);

        currentAngle = pulledDownAngle;
        targetAngle = pulledDownAngle;

        if (leverBlink != null) leverBlink.SetBlinking(true);
        if (ladderBlink != null) ladderBlink.SetBlinking(false);
        Say(returnMessage);
    }

    private void FindLadderInteractable()
    {
        if (ladderComponentsToEnable == null) return;

        foreach (Behaviour comp in ladderComponentsToEnable)
        {
            if (comp is XRBaseInteractable found)
            {
                ladderInteractable = found;
                return;
            }
        }
    }

    private void OnLadderGrabbed(SelectEnterEventArgs args)
    {
        if (ladderBlink != null) ladderBlink.SetBlinking(false);
        if (ladderInteractable != null) ladderInteractable.selectEntered.RemoveListener(OnLadderGrabbed);
    }

    void Update()
    {
        if (leverHandle == null || pivotPoint == null) return;

        float next = Mathf.MoveTowards(currentAngle, targetAngle, Mathf.Max(rotateSpeed, MinRotateSpeed) * Time.deltaTime);
        float step = next - currentAngle;
        if (Mathf.Approximately(step, 0f)) return;

        leverHandle.RotateAround(pivotPoint.position, pivotAxis.normalized, step);
        currentAngle = next;
    }

    private void OnLeverSelected(SelectEnterEventArgs args)
    {
        PullLeverDown();
    }

    public void PullLeverDown()
    {
        if (returnMode)
        {
            PullLeverUp();
            return;
        }

        if (isPowerOn) return;
        Debug.Log("Lever pulled", this);
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.CompleteTaskOnce("LeverDown");

        if (leverBlink != null) leverBlink.SetBlinking(false);

        if (ladderBlink != null)
        {
            ladderBlink.SetBlinking(true);
            if (ladderInteractable != null)
            {
                ladderInteractable.selectEntered.RemoveListener(OnLadderGrabbed);
                ladderInteractable.selectEntered.AddListener(OnLadderGrabbed);
            }
        }

        Say(pulledMessage);

        targetAngle = pulledDownAngle;
        PlaySound(pullDownClip);
        SetPowerState(true, invokeEvent: true);
        DisableLeverInteraction();
    }

    private void DisableLeverInteraction()
    {
        if (leverInteractable != null && leverInteractable != ladderInteractable) leverInteractable.enabled = false;
        if (leverHandle == null) return;

        foreach (XRBaseInteractable i in leverHandle.GetComponentsInChildren<XRBaseInteractable>(true))
        {
            if (i != ladderInteractable) i.enabled = false;
        }

        XRBaseInteractable parent = leverHandle.GetComponentInParent<XRBaseInteractable>();
        if (parent != null && parent != ladderInteractable && !parent.gameObject.name.ToLower().Contains("ladder"))
            parent.enabled = false;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;

        if (audioSource != null)
        {
            audioSource.PlayOneShot(clip, audioVolume);
            return;
        }

        Vector3 position = leverHandle != null ? leverHandle.position : transform.position;
        AudioSource.PlayClipAtPoint(clip, position, audioVolume);
    }

    public void PullLeverUp()
    {
        if (finished) return;
        finished = true;
        Debug.Log("Lever pulled up", this);
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.CompleteTaskOnce("LeverUp");

        if (leverBlink != null) leverBlink.SetBlinking(false);

        targetAngle = 0f;
        DisableLeverInteraction();
        PlaySound(pullUpClip);
        Say(finishedMessage);

        if (GameProgressManager.Instance != null)
            GameProgressManager.Instance.SetTimerRunning(false);
        StartCoroutine(FadeAndLoad());
    }

    private IEnumerator FadeAndLoad()
    {
        yield return new WaitForSeconds(delayBeforeLoad);

        Material fadeMaterial = null;
        Camera cam = Camera.main;

        if (cam != null)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(cam.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            quad.transform.localScale = new Vector3(4f, 4f, 1f);

            fadeMaterial = new Material(Shader.Find("Sprites/Default"));
            fadeMaterial.color = new Color(0f, 0f, 0f, 0f);
            fadeMaterial.renderQueue = 4000;

            Renderer r = quad.GetComponent<Renderer>();
            r.material = fadeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        float t = 0f;
        while (t < fadeSeconds)
        {
            t += Time.deltaTime;
            if (fadeMaterial != null)
                fadeMaterial.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / fadeSeconds));
            yield return null;
        }

        BoatCutsceneController.ReturningToHarbor = true;

        if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
    }

    private void Say(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        InstructionPanel panel = InstructionPanel.Instance;
        if (panel != null) panel.Say(message);
    }

    public void SetPowerState(bool powerActive, bool invokeEvent = true)
    {
        isPowerOn = powerActive;

        if (directionalLight != null)
            directionalLight.enabled = !powerActive;

        if (smallIndicatorLights != null)
        {
            foreach (Light lightObj in smallIndicatorLights)
                if (lightObj != null) lightObj.enabled = powerActive;
        }

        if (powerOnObjects != null)
        {
            foreach (GameObject obj in powerOnObjects)
                if (obj != null) obj.SetActive(powerActive);
        }

        if (ladderClimbZoneOrTrigger != null)
            ladderClimbZoneOrTrigger.SetActive(powerActive);

        if (ladderComponentsToEnable != null)
        {
            foreach (Behaviour comp in ladderComponentsToEnable)
                if (comp != null) comp.enabled = powerActive;
        }

        if (powerActive && invokeEvent)
            onPowerTurnedOn?.Invoke();
    }
}