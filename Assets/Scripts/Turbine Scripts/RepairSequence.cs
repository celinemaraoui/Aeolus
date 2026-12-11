using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Runs the whole repair: loosen bolt -> oil drains (bucket fills if placed under the spout) -> flush
// -> tighten bolt -> refill from the container. Feedback is audio + particles. Reports 1 task to the
// global GameProgressManager when finished. Put this on the Manager (or any empty object).
public class RepairSequence : MonoBehaviour
{
    private enum Step { Loosen, Drain, Flush, Tighten, Refill, Done }

    [Header("Parts")]
    [SerializeField] private DrainBolt drainBolt;
    [SerializeField] private OilVessel bucketOil;          // OilVessel on the bucket (liquid mesh inside it)
    [SerializeField] private OilContainer oilContainer;

    [Header("Bucket placement")]
    [SerializeField] private Transform drainSpout;         // empty at the end of the side spout
    [SerializeField] private Transform bucketMouth;        // empty at the centre of the bucket's opening (child of the bucket)
    [SerializeField] private float catchRadius = 0.15f;    // how far off-centre the bucket can be
    [SerializeField] private float maxDropBelowSpout = 1.5f;
    [SerializeField] private float maxBucketAboveSpout = 0.4f; // the pipe end can sit inside the bucket, so the rim may be above it
    [SerializeField] private bool requireBucketToDrain = false; // false: oil spills on the floor if there is no bucket

    [Header("Effects")]
    [SerializeField] private ParticleSystem drainParticles; // under the spout, pointing down, Play On Awake off
    [SerializeField] private GameObject flushEffect;        // optional, disabled
    [SerializeField] private ParticleSystem flushParticles; // clean fluid at the spout (blue / clear), Play On Awake off
    [SerializeField] private bool flushNeedsButton = false; // true: player presses a flush button, false: flushes by itself
    [SerializeField] private Key skipToRefillKey = Key.Digit9; // test shortcut: jumps straight to the refill step (set to None to disable)
    [SerializeField] private Key flushTestKey = Key.F;      // press in the simulator instead of the button (only when Flush Needs Button is on)
    [SerializeField] private GameObject flushButtonHint;    // optional glow/light on the button, shown while waiting

    [Header("Timing")]
    [SerializeField] private float drainSeconds = 8f;
    [SerializeField] private float flushSeconds = 4f;
    [SerializeField, Range(0f, 1f)] private float bucketFullLevel = 0.9f;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioSource drainLoop;         // looping oil-flow sound, Play On Awake off
    [SerializeField] private AudioSource sfx;               // plays the one-shot clips below
    [SerializeField] private AudioClip loosenedClip;
    [SerializeField] private AudioClip flushClip;
    [SerializeField] private AudioClip tightenedClip;
    [SerializeField] private AudioClip completeClip;

    [Header("Testing")]
    [SerializeField] private bool debugLogs = true;         // prints each step and why the bucket is / is not counted

    [Header("Maintenance screen (task checklist + DONE button)")]
    [SerializeField] private NacelleMaintenanceUIController maintenanceUI;
    [SerializeField] private int boltTaskIndex = 0;     // "Use the wrench to tighten the bolts"
    [SerializeField] private int flushTaskIndex = 1;    // "Flush the system"
    [SerializeField] private int refillTaskIndex = 2;   // "Refill the oil container"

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

    void Start()
    {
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
                    // waiting for the player to press the flush button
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

                    if (reportToGameProgress && GameProgressManager.Instance != null)
                        GameProgressManager.Instance.CompleteTask();
                }
                break;
        }
    }

    // Testing shortcut: pretend loosen / drain / flush / tighten are all done.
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

    private bool lastInPlace;
    private bool inPlaceLogged;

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

    // Called by the flush button's Select Entered event.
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
        SetStep(Step.Drain);
        PlayClip(loosenedClip);
        onBoltLoosened?.Invoke();
    }

    private void OnBoltTightened()
    {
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