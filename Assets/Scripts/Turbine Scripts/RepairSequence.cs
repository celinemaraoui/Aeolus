using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class RepairSequence : MonoBehaviour
{
    private enum Step { Loosen, Drain, Flush, Tighten, Refill, Done }

    [Header("Parts")]
    [SerializeField] private DrainBolt drainBolt;
    [SerializeField] private OilVessel bucketOil;
    [SerializeField] private OilContainer oilContainer;
    [SerializeField] private ToolWheel toolWheel;

    [Header("Bucket placement")]
    [SerializeField] private Transform drainSpout;
    [SerializeField] private Transform bucketMouth;
    [SerializeField] private float catchRadius = 0.15f;
    [SerializeField] private float maxDropBelowSpout = 1.5f;
    [SerializeField] private float maxBucketAboveSpout = 0.4f;
    [SerializeField] private bool requireBucketToDrain = false;

    [Header("Effects")]
    [SerializeField] private ParticleSystem drainParticles;
    [SerializeField] private GameObject flushEffect;
    [SerializeField] private ParticleSystem flushParticles;
    [SerializeField] private bool flushNeedsButton = false;
    [SerializeField] private Key skipToRefillKey = Key.Digit9;
    [SerializeField] private Key flushTestKey = Key.F;
    [SerializeField] private GameObject flushButtonHint;

    [Header("Timing")]
    [SerializeField] private float drainSeconds = 8f;
    [SerializeField] private float flushSeconds = 4f;
    [SerializeField, Range(0f, 1f)] private float bucketFullLevel = 0.9f;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioSource drainLoop;
    [SerializeField] private AudioSource sfx;
    [SerializeField] private AudioClip loosenedClip;
    [SerializeField] private AudioClip flushClip;
    [SerializeField] private AudioClip tightenedClip;
    [SerializeField] private AudioClip completeClip;

    [Header("Testing")]
    [SerializeField] private bool debugLogs = true;

    [Header("Instructions and blinking (all optional)")]
    [SerializeField] private InstructionPanel instructions;
    [SerializeField, TextArea(1, 3)] private string messagePickBucket = "Pick up the bucket";
    [SerializeField, TextArea(1, 3)] private string messageBucketSpot = "Put the bucket on the blinking spot under the spout";
    [SerializeField] private BlinkHighlight bucketBlink;
    [SerializeField] private BlinkHighlight boltBlink;
    [SerializeField] private BlinkHighlight flushButtonBlink;
    [SerializeField] private BlinkHighlight funnelBlink;
    [SerializeField, TextArea(1, 3)] private string messageBucket = "Pick up the bucket and put it under the spout";
    [SerializeField, TextArea(1, 3)] private string messageTakeWrench = "Press X to open the tool wheel and take the wrench";
    [SerializeField, TextArea(1, 3)] private string messageApproachBolt = "Walk up to the red bolt";
    [SerializeField, TextArea(1, 3)] private string messageSwing = "Grab the wrench and swing it around the bolt to loosen it";
    [SerializeField, TextArea(1, 3)] private string messageDrain = "The oil is draining into the bucket";
    [SerializeField, TextArea(1, 3)] private string messageFlushButton = "Press the flush button to flush the system";
    [SerializeField, TextArea(1, 3)] private string messageFlushAuto = "Flushing the system";
    [SerializeField, TextArea(1, 3)] private string messageTakeWrenchAgain = "Press X to open the tool wheel and take the wrench again";
    [SerializeField, TextArea(1, 3)] private string messageTighten = "Use the wrench to tighten the bolt back in";
    [SerializeField, TextArea(1, 3)] private string messageTakeBidon = "Press X to open the tool wheel and take the oil container";
    [SerializeField, TextArea(1, 3)] private string messagePour = "Pour the oil into the funnel until the engine is full";
    [SerializeField, TextArea(1, 3)] private string messageDone = "Repair complete! Check the screen and press DONE";

    [Header("Maintenance screen (task checklist + DONE button)")]
    [SerializeField] private NacelleMaintenanceUIController maintenanceUI;
    [SerializeField] private int boltTaskIndex = 0;
    [SerializeField] private int flushTaskIndex = 1;
    [SerializeField] private int refillTaskIndex = 2;

    [Header("Game progress")]
    [SerializeField] private bool reportToGameProgress = true;

    [Header("Board ticks / events")]
    [SerializeField] private UnityEvent onBoltLoosened;
    [SerializeField] private UnityEvent onFlushFinished;
    [SerializeField] private UnityEvent onBoltTightened;
    [SerializeField] private UnityEvent onRefilled;
    [SerializeField] private UnityEvent onRepairComplete;

    private Step step;
    private float timer;
    private float engineLevel = 1f;
    private bool flushRunning;
    private string lastGuidance = "";
    private bool lastInPlace;
    private bool inPlaceLogged;

    private void Report(string id)
    {
        if (reportToGameProgress && GameProgressManager.Instance != null)
            GameProgressManager.Instance.CompleteTaskOnce(id);
    }

    void Start()
    {
        Report("ClimbLadder");
        if (flushEffect != null) flushEffect.SetActive(false);
        if (flushButtonHint != null) flushButtonHint.SetActive(false);
        SetFlow(false);

        if (bucketOil == null) Debug.LogWarning("RepairSequence: Bucket Oil is not assigned, so the bucket will not fill.", this);
        if (oilContainer == null) Debug.LogWarning("RepairSequence: Oil Container is not assigned, so the refill step cannot finish.", this);
        if (drainSpout == null || bucketMouth == null) Debug.LogWarning("RepairSequence: Drain Spout / Bucket Mouth not assigned, bucket position is not checked.", this);

        if (bucketOil != null) bucketOil.SetLevel(0f);
        if (oilContainer != null) oilContainer.AcceptingOil = false;

        if (drainBolt == null)
        {
            Debug.LogError("RepairSequence: Drain Bolt is not assigned.", this);
            return;
        }

        drainBolt.onFullyLoosened.AddListener(OnBoltLoosened);
        drainBolt.onFullyTightened.AddListener(OnBoltTightened);

        SetStep(Step.Loosen);
        drainBolt.StartLoosening();
    }

    void Update()
    {
        if (skipToRefillKey != Key.None && Keyboard.current != null
            && Keyboard.current[skipToRefillKey].wasPressedThisFrame
            && step != Step.Refill && step != Step.Done)
        {
            SkipToRefill();
        }

        switch (step)
        {
            case Step.Drain:
                bool inPlace = BucketInPlace(out float sideways, out float vertical);
                LogBucket(inPlace, sideways, vertical);
                if (inPlace) Report("BucketInPlace");
                bool flowing = inPlace || !requireBucketToDrain;
                SetFlow(flowing);

                if (flowing)
                {
                    float amount = Time.deltaTime / drainSeconds;
                    engineLevel -= amount;
                    if (inPlace && bucketOil != null) bucketOil.Add(amount * bucketFullLevel);

                    if (engineLevel <= 0f)
                    {
                        engineLevel = 0f;
                        SetFlow(false);
                        SetStep(Step.Flush);
                        EnterFlush();
                    }
                }
                break;

            case Step.Flush:
                if (!flushRunning)
                {
                    if (flushTestKey != Key.None && Keyboard.current != null && Keyboard.current[flushTestKey].wasPressedThisFrame)
                        BeginFlush();
                    break;
                }

                timer += Time.deltaTime;
                if (timer >= flushSeconds) EndFlush();
                break;

            case Step.Refill:
                if (oilContainer != null && oilContainer.IsPouringIntoPort)
                    engineLevel += oilContainer.PourRate * Time.deltaTime;

                if (engineLevel >= 1f)
                {
                    engineLevel = 1f;
                    if (oilContainer != null) oilContainer.AcceptingOil = false;
                    SetStep(Step.Done);

                    PlayClip(completeClip);
                    onRefilled?.Invoke();
                    onRepairComplete?.Invoke();
                    NotifyUI(refillTaskIndex);

                    Report("Refill");
                }
                break;
        }

        UpdateGuidance();
    }

    private bool loggedGuidanceInfo;

    private void LogGuidanceInfo()
    {
        loggedGuidanceInfo = true;

        if (maintenanceUI == null)
        {
            maintenanceUI = FindFirstObjectByType<NacelleMaintenanceUIController>();
        }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (MonoBehaviour mb in all)
        {
            if (mb == null) continue;
            string typeName = mb.GetType().Name;
            if (typeName.Contains("Nacelle") || typeName.Contains("Maintenance"))
                sb.Append(typeName + " on '" + mb.gameObject.name + "' | ");
        }

        Debug.Log("RepairSequence: maintenanceUI=" + (maintenanceUI == null ? "NOT ASSIGNED" : "assigned to '" + maintenanceUI.gameObject.name + "'")
            + ". Screen scripts in this scene: " + (sb.Length == 0 ? "NONE FOUND" : sb.ToString()));
    }

    private void UpdateGuidance()
    {
        if (!loggedGuidanceInfo) LogGuidanceInfo();

        bool started = maintenanceUI == null || maintenanceUI.InstructionsOpened;

        bool bucketReady = BucketInPlace();
        bool bucketHeld = BucketHeld();
        LockBucketIfPlaced(bucketReady, bucketHeld);
        bool spotOn = false;
        ToolWheel wheel = toolWheel != null ? toolWheel : (drainBolt != null ? drainBolt.Wheel : null);
        bool wrenchReady = drainBolt != null && drainBolt.WrenchEquipped;
        bool nearBolt = drainBolt != null && drainBolt.IsNear;
        bool bidonReady = wheel == null || oilContainer == null || wheel.CurrentTool == oilContainer.gameObject;

        string message = "";
        bool bucketOn = false;
        bool boltOn = false;
        bool flushOn = false;
        bool funnelOn = false;

        if (started)
        {
            switch (step)
            {
                case Step.Loosen:
                    if (!bucketReady)
                    {
                        message = bucketHeld ? messageBucketSpot : messagePickBucket;
                        bucketOn = !bucketHeld;
                        spotOn = bucketHeld;
                    }
                    else if (!wrenchReady)
                    {
                        message = messageTakeWrench;
                    }
                    else if (!nearBolt)
                    {
                        message = messageApproachBolt;
                        boltOn = true;
                    }
                    else
                    {
                        message = messageSwing;
                        boltOn = true;
                    }
                    break;

                case Step.Drain:
                    message = bucketReady ? messageDrain : (bucketHeld ? messageBucketSpot : messagePickBucket);
                    bucketOn = !bucketReady && !bucketHeld;
                    spotOn = !bucketReady && bucketHeld;
                    break;

                case Step.Flush:
                    message = flushNeedsButton ? messageFlushButton : messageFlushAuto;
                    flushOn = flushNeedsButton;
                    break;

                case Step.Tighten:
                    if (!wrenchReady)
                    {
                        message = messageTakeWrenchAgain;
                    }
                    else if (!nearBolt)
                    {
                        message = messageApproachBolt;
                        boltOn = true;
                    }
                    else
                    {
                        message = messageTighten;
                        boltOn = true;
                    }
                    break;

                case Step.Refill:
                    funnelOn = true;
                    message = bidonReady ? messagePour : messageTakeBidon;
                    break;

                case Step.Done:
                    message = messageDone;
                    break;
            }
        }

        SetSpot(spotOn);
        SetBlink(bucketBlink, bucketOn);
        SetBlink(boltBlink, boltOn);
        SetBlink(flushButtonBlink, flushOn);
        SetBlink(funnelBlink, funnelOn);

        if (!string.IsNullOrEmpty(message)) message = message.Replace("Press T ", "Press X ");

        if (!string.IsNullOrEmpty(message) && message != lastGuidance)
        {
            lastGuidance = message;
            InstructionPanel panel = instructions != null ? instructions : InstructionPanel.Instance;
            if (panel != null) panel.Say(message);
        }
    }

    private XRBaseInteractable bucketInteractable;
    private GameObject spotMarker;
    private Material spotMaterial;

    private bool bucketLocked;

    private void LockBucketIfPlaced(bool placed, bool held)
    {
        if (bucketLocked || !placed || held || bucketInteractable == null) return;

        Rigidbody rb = bucketInteractable.GetComponent<Rigidbody>();
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.04f) return;

        bucketLocked = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        bucketInteractable.enabled = false;
    }

    private bool BucketHeld()
    {
        if (bucketInteractable == null && bucketMouth != null)
            bucketInteractable = bucketMouth.GetComponentInParent<XRBaseInteractable>();

        return bucketInteractable == null || bucketInteractable.isSelected;
    }

    private void SetSpot(bool on)
    {
        if (drainSpout == null) return;

        if (spotMarker == null)
        {
            if (!on) return;

            spotMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spotMarker.name = "BucketSpotMarker";
            Collider col = spotMarker.GetComponent<Collider>();
            if (col != null) Destroy(col);

            float drop = Mathf.Min(0.25f, maxDropBelowSpout * 0.5f);
            spotMarker.transform.position = drainSpout.position + Vector3.down * drop;
            spotMarker.transform.localScale = new Vector3(catchRadius * 2f, 0.004f, catchRadius * 2f);

            spotMaterial = new Material(Shader.Find("Sprites/Default"));
            Renderer r = spotMarker.GetComponent<Renderer>();
            r.material = spotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        if (spotMarker.activeSelf != on) spotMarker.SetActive(on);

        if (on && spotMaterial != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            spotMaterial.color = new Color(1f, 0.1f, 0.1f, 0.25f + 0.55f * pulse);
        }
    }

    private void OnDestroy()
    {
        if (spotMarker != null) Destroy(spotMarker);
    }

    private static void SetBlink(BlinkHighlight blink, bool on)
    {
        if (blink != null) blink.SetBlinking(on);
    }

    private void SkipToRefill()
    {
        Debug.Log("RepairSequence: skipping to the refill step (test shortcut).", this);

        engineLevel = 0f;
        SetFlow(false);
        PlayParticles(flushParticles, false);
        if (flushEffect != null) flushEffect.SetActive(false);
        if (flushButtonHint != null) flushButtonHint.SetActive(false);
        flushRunning = false;

        if (bucketOil != null) bucketOil.SetLevel(bucketFullLevel);
        if (drainBolt != null) drainBolt.SkipToTight();

        NotifyUI(flushTaskIndex);
        NotifyUI(boltTaskIndex);

        SetStep(Step.Refill);
        if (oilContainer != null) oilContainer.AcceptingOil = true;
    }

    private void NotifyUI(int taskIndex)
    {
        if (maintenanceUI == null)
        {
            Debug.LogWarning("RepairSequence: Maintenance UI is not assigned, so task " + taskIndex
                + " is not reported and the DONE button will never appear.", this);
            return;
        }

        if (debugLogs) Debug.Log("RepairSequence: reported task " + taskIndex + " to the maintenance screen.", this);
        maintenanceUI.CompleteTask(taskIndex);
    }

    private bool BucketInPlace()
    {
        return BucketInPlace(out _, out _);
    }

    private bool BucketInPlace(out float sideways, out float vertical)
    {
        sideways = 0f;
        vertical = 0f;
        if (bucketMouth == null || drainSpout == null) return true;

        Vector3 offset = bucketMouth.position - drainSpout.position;
        sideways = new Vector2(offset.x, offset.z).magnitude;
        vertical = offset.y;
        return sideways <= catchRadius && vertical <= maxBucketAboveSpout && vertical >= -maxDropBelowSpout;
    }

    private void LogBucket(bool inPlace, float sideways, float vertical)
    {
        if (!debugLogs) return;
        if (inPlaceLogged && inPlace == lastInPlace) return;
        inPlaceLogged = true;
        lastInPlace = inPlace;
        Debug.Log("RepairSequence: bucket " + (inPlace ? "IS" : "is NOT") + " under the spout (sideways "
            + sideways.ToString("F2") + " m, limit " + catchRadius.ToString("F2") + "; height of bucket mouth vs spout "
            + vertical.ToString("F2") + " m, allowed " + (-maxDropBelowSpout).ToString("F2") + " to "
            + maxBucketAboveSpout.ToString("F2") + ")", this);
    }

    private void SetStep(Step next)
    {
        step = next;
        if (debugLogs) Debug.Log("RepairSequence: step = " + next, this);
    }

    public void PressFlushButton()
    {
        if (step == Step.Flush && !flushRunning) BeginFlush();
    }

    private void EnterFlush()
    {
        flushRunning = false;

        if (flushParticles == null)
            Debug.LogWarning("RepairSequence: Flush Particles is not assigned, so you will not see a flush effect.", this);
        if (debugLogs && flushNeedsButton)
            Debug.Log("RepairSequence: waiting for the flush button (or press " + flushTestKey + " to test).", this);

        if (flushNeedsButton)
        {
            if (flushButtonHint != null) flushButtonHint.SetActive(true);
        }
        else
        {
            BeginFlush();
        }
    }

    private void BeginFlush()
    {
        if (debugLogs) Debug.Log("RepairSequence: flush started.", this);
        flushRunning = true;
        timer = 0f;

        if (flushButtonHint != null) flushButtonHint.SetActive(false);
        if (flushEffect != null) flushEffect.SetActive(true);
        PlayParticles(flushParticles, true);
        PlayClip(flushClip);
    }

    private void EndFlush()
    {
        flushRunning = false;

        if (flushEffect != null) flushEffect.SetActive(false);
        PlayParticles(flushParticles, false);

        onFlushFinished?.Invoke();
        NotifyUI(flushTaskIndex);
        SetStep(Step.Tighten);
        drainBolt.StartTightening();
    }

    private static void PlayParticles(ParticleSystem ps, bool on)
    {
        if (ps == null) return;

        if (on && !ps.isPlaying) ps.Play();
        else if (!on && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void OnBoltLoosened()
    {
        Report("LoosenBolt");
        SetStep(Step.Drain);
        PlayClip(loosenedClip);
        onBoltLoosened?.Invoke();
    }

    private void OnBoltTightened()
    {
        Report("TightenBolt");
        SetStep(Step.Refill);
        if (oilContainer != null) oilContainer.AcceptingOil = true;
        PlayClip(tightenedClip);
        onBoltTightened?.Invoke();
        NotifyUI(boltTaskIndex);
    }

    private void SetFlow(bool on)
    {
        if (drainParticles != null)
        {
            if (on && !drainParticles.isPlaying) drainParticles.Play();
            else if (!on && drainParticles.isPlaying) drainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (drainLoop != null)
        {
            if (on && !drainLoop.isPlaying) drainLoop.Play();
            else if (!on && drainLoop.isPlaying) drainLoop.Stop();
        }
    }

    private void PlayClip(AudioClip clip)
    {
        if (sfx != null && clip != null) sfx.PlayOneShot(clip);
    }
}