using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class DrainBolt : MonoBehaviour
{
    private enum Mode { None, Loosen, Tighten }

    [Header("Bolt")]
    [SerializeField] private Transform boltVisual;
    [SerializeField] private Vector3 turnAxisLocal = Vector3.up;
    [SerializeField] private float degreesToRemove = 720f;
    [SerializeField] private float travelDistance = 0.02f;
    [SerializeField] private bool invertDirection;

    [Header("Wrench")]
    [SerializeField] private ToolWheel toolWheel;
    [SerializeField] private GameObject requiredTool;
    [SerializeField] private GameObject wrenchOnBolt;
    [SerializeField] private XRBaseInteractable wrenchInteractable;
    [SerializeField] private float showRange = 1.5f;
    [SerializeField] private bool hideHeldToolWhenNear = true;

    [Header("Audio (optional)")]
    [SerializeField] private AudioSource turnAudio;

    [Header("Testing")]
    [SerializeField] private bool startInLoosenMode = true;
    [SerializeField] private bool debugLogs = true;

    [Header("Simulator fallback (no hand swinging)")]
    [SerializeField] private bool allowKeyboard = true;
    [SerializeField] private Key loosenKey = Key.J;
    [SerializeField] private Key tightenKey = Key.K;
    [SerializeField] private float keyboardDegreesPerSecond = 120f;

    public UnityEvent onFullyLoosened;
    public UnityEvent onFullyTightened;

    public bool WrenchEquipped => IsWrenchEquipped();
    public bool IsNear => wasNear;
    public ToolWheel Wheel => toolWheel;

    public float LooseProgress => degreesToRemove > 0f ? turned / degreesToRemove : 0f;

    private Mode mode = Mode.None;
    private float turned;
    private Vector3 startLocalPos;
    private Quaternion startLocalRot;
    private Vector3 lastDirection;
    private bool wasSelected;
    private bool wasNear;
    private string lastDebug;

    void Awake()
    {
        if (boltVisual == null) boltVisual = transform;

        startLocalPos = boltVisual.localPosition;
        startLocalRot = boltVisual.localRotation;

        if (wrenchOnBolt != null) wrenchOnBolt.SetActive(false);
        ApplyVisual();
    }

    void Start()
    {
        if (startInLoosenMode && mode == Mode.None && turned <= 0.5f)
            mode = Mode.Loosen;
    }

    public void SkipToTight()
    {
        turned = 0f;
        mode = Mode.None;
        ApplyVisual();
    }

    public void StartLoosening() { mode = Mode.Loosen; }
    public void StartTightening() { mode = Mode.Tighten; }

    void Update()
    {
        UpdateWrenchVisibility();

        if (mode == Mode.None)
        {
            SetLoop(turnAudio, false);
            return;
        }

        float loosenDelta = 0f;
        bool ready = IsWrenchEquipped() && wasNear;

        if (ready && wrenchInteractable != null && wrenchInteractable.isSelected)
        {
            IXRSelectInteractor interactor = wrenchInteractable.firstInteractorSelecting;
            Transform attach = interactor.GetAttachTransform(wrenchInteractable);

            Vector3 axisWorld = boltVisual.TransformDirection(turnAxisLocal.normalized);
            Vector3 direction = Vector3.ProjectOnPlane(attach.position - boltVisual.position, axisWorld);

            if (direction.sqrMagnitude > 1e-6f)
            {
                if (!wasSelected)
                {
                    lastDirection = direction;
                    wasSelected = true;
                }

                float angle = Vector3.SignedAngle(lastDirection, direction, axisWorld);
                lastDirection = direction;
                loosenDelta += invertDirection ? -angle : angle;
            }
        }
        else
        {
            wasSelected = false;
        }

        if (ready && allowKeyboard && Keyboard.current != null)
        {
            float k = 0f;
            if (Keyboard.current[loosenKey].isPressed) k += 1f;
            if (Keyboard.current[tightenKey].isPressed) k -= 1f;
            loosenDelta += k * keyboardDegreesPerSecond * Time.deltaTime;
        }

        turned = Mathf.Clamp(turned + loosenDelta, 0f, degreesToRemove);
        ApplyVisual();

        float speed = Mathf.Abs(loosenDelta) / Mathf.Max(Time.deltaTime, 0.0001f);
        SetLoop(turnAudio, speed > 15f);

        if (mode == Mode.Loosen && turned >= degreesToRemove - 0.5f)
        {
            mode = Mode.None;
            onFullyLoosened?.Invoke();
        }
        else if (mode == Mode.Tighten && turned <= 0.5f)
        {
            mode = Mode.None;
            onFullyTightened?.Invoke();
        }
    }

    private bool IsWrenchEquipped()
    {
        if (toolWheel != null && requiredTool != null)
            return toolWheel.CurrentTool == requiredTool;

        return requiredTool == null || requiredTool.activeInHierarchy;
    }

    private void UpdateWrenchVisibility()
    {
        Camera cam = Camera.main;
        float d = -1f;
        if (cam != null)
        {
            d = Vector3.Distance(cam.transform.position, boltVisual.position);
            if (!wasNear && d <= showRange) wasNear = true;
            else if (wasNear && d >= showRange + 0.4f) wasNear = false;
        }

        bool equipped = IsWrenchEquipped();
        bool showBoltWrench = mode != Mode.None && equipped && wasNear;

        if (debugLogs)
        {
            string key = mode + "|" + equipped + "|" + wasNear + "|" + (cam != null);
            if (key != lastDebug)
            {
                lastDebug = key;
                string held = toolWheel != null && toolWheel.CurrentTool != null ? toolWheel.CurrentTool.name : "none";
                Debug.Log("DrainBolt: mode=" + mode + " wrenchEquipped=" + equipped + " near=" + wasNear
                    + " distance=" + d.ToString("F2") + " toolInHand=" + held
                    + (cam == null ? " (NO Camera.main - tag your camera MainCamera)" : ""), this);
            }
        }

        if (wrenchOnBolt != null && wrenchOnBolt.activeSelf != showBoltWrench)
            wrenchOnBolt.SetActive(showBoltWrench);

        if (hideHeldToolWhenNear && requiredTool != null && equipped)
        {
            bool showHeld = !showBoltWrench;
            if (requiredTool.activeSelf != showHeld) requiredTool.SetActive(showHeld);
        }
    }

    private void ApplyVisual()
    {
        float progress = LooseProgress;
        Vector3 axis = turnAxisLocal.normalized;
        float spin = (invertDirection ? -1f : 1f) * turned;

        boltVisual.localRotation = startLocalRot * Quaternion.AngleAxis(spin, axis);
        boltVisual.localPosition = startLocalPos + startLocalRot * axis * (progress * travelDistance);
    }

    private static void SetLoop(AudioSource src, bool on)
    {
        if (src == null) return;

        if (on && !src.isPlaying) src.Play();
        else if (!on && src.isPlaying) src.Stop();
    }
}