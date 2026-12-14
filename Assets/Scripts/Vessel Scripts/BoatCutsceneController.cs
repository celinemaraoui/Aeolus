using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class BoatCutsceneController : MonoBehaviour
{
    [Header("Movement Toward Turbine")]
    [SerializeField] private Transform targetDestination;
    [SerializeField] private float boatSpeed = 4f;
    [SerializeField] private float turnSpeed = 2f;
    [SerializeField] private float arrivalDistance = 3f;
    [SerializeField] private float slowDownRange = 30f;
    [SerializeField, Range(0.05f, 1f)] private float minSpeedFactor = 0.12f;
    [SerializeField] private float deceleration = 0.8f;
    [SerializeField] private float settleSeconds = 5f;

    [Header("Realistic Wave Bobbing (Up/Down + Pitch/Roll)")]
    [SerializeField] private bool enableWaveMotion = true;
    [SerializeField] private float bobHeight = 0.45f;
    [SerializeField] private float bobFrequency = 1.5f;
    [SerializeField] private float pitchAngle = 3f;
    [SerializeField] private float rollAngle = 4f;

    [Header("Ride The Ocean Waves")]
    [SerializeField] private OceanWaves oceanWaves;
    [SerializeField] private float oceanBowOffset = 6f;
    [SerializeField] private float oceanHalfWidth = 2f;
    [SerializeField, Range(0f, 1.5f)] private float oceanRideStrength = 0.5f;
    [SerializeField] private float oceanMaxHeave = 0.3f;
    [SerializeField] private float oceanMaxTilt = 1.5f;
    [SerializeField] private float oceanSmoothTime = 1.2f;

    [Header("Water Splash on Dip")]
    [SerializeField] private ParticleSystem[] splashParticles;
    [SerializeField] private float dipThreshold = -0.25f;
    [SerializeField] private float splashCooldown = 0.75f;

    [Header("Player & Movement Settings")]
    [SerializeField] private Transform playerRig;
    [SerializeField] private Transform seatOrDeckAnchor;
    [SerializeField] private bool keepPlayerParentedToBoat = true;
    [SerializeField] private bool lockMovementDuringCutscene = false;
    [SerializeField] private GameObject[] locomotionObjectsToDisable;
    [SerializeField] private Behaviour[] locomotionComponentsToDisable;
    [SerializeField] private bool disableAllXRLocomotionProviders = false;

    [Header("Skip Cutscene")]
    [SerializeField] private bool allowSkipWithO = true;
    [SerializeField] private bool snapBoatToTargetOnSkip = true;

    [Header("Return Trip (after the repair)")]
    [SerializeField] private Transform returnDestination;
    [SerializeField, TextArea(1, 3)] private string returnMessage = "Heading back to the harbour";
    [SerializeField, Range(0.1f, 0.95f)] private float reportAtProgress = 0.5f;

    [Header("Optional Scene Transition")]
    [SerializeField] private bool loadSceneOnArrival = true;
    [SerializeField] private string nextSceneName = "InsideWindTour";
    [SerializeField] private float sceneLoadDelaySeconds = 5f;

    public static bool ReturningToHarbor;
    public static bool IsReturnTrip;

    private bool returnTrip;
    private bool reportShown;
    private float returnTotalDistance;
    private bool isCutsceneRunning;
    private bool skipRequested;
    private float baseY;
    private float lastSplashTime = -99f;
    private bool wasBelowDipThreshold;
    private Coroutine delayedSceneLoadCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ReturningToHarbor = false;
        IsReturnTrip = false;
    }

    void Start()
    {
        returnTrip = ReturningToHarbor;
        IsReturnTrip = returnTrip;
        ReturningToHarbor = false;

        if (returnTrip) SetupReturnTrip();

        baseY = transform.position.y;
        StartBoatCutscene();
    }

    private void SetupReturnTrip()
    {
        Vector3 home = returnDestination != null ? returnDestination.position : transform.position;
        Vector3 turbine = targetDestination != null ? targetDestination.position : transform.position;

        GameObject marker = new GameObject("ReturnTarget");
        marker.transform.position = home;

        Vector3 away = home - turbine;
        away.y = 0f;

        transform.position = new Vector3(turbine.x, transform.position.y, turbine.z);
        if (away.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        returnTotalDistance = Mathf.Max(1f, (new Vector3(home.x, 0f, home.z) - new Vector3(turbine.x, 0f, turbine.z)).magnitude);
        targetDestination = marker.transform;
        loadSceneOnArrival = false;

        if (InstructionPanel.Instance != null && !string.IsNullOrEmpty(returnMessage))
            InstructionPanel.Instance.Say(returnMessage);
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame)
        {
            PlaySplashes();
            Debug.Log("BoatCutsceneController: test splash played on " + (splashParticles != null ? splashParticles.Length : 0) + " particle systems.");
        }
#endif

        if (!isCutsceneRunning || !allowSkipWithO) return;

        if (PressedSkipKey())
        {
            skipRequested = true;
        }
    }

    private bool PressedSkipKey()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_SYSTEM
        if (Input.GetKeyDown(KeyCode.O))
        {
            return true;
        }
#endif
        return false;
    }

    public void StartBoatCutscene()
    {
        if (isCutsceneRunning) return;
        isCutsceneRunning = true;
        skipRequested = false;
        baseY = transform.position.y;

        if (delayedSceneLoadCoroutine != null)
        {
            StopCoroutine(delayedSceneLoadCoroutine);
            delayedSceneLoadCoroutine = null;
        }

        if (keepPlayerParentedToBoat && playerRig != null && seatOrDeckAnchor != null)
        {
            playerRig.SetParent(seatOrDeckAnchor);
            playerRig.localPosition = Vector3.zero;
            playerRig.localRotation = Quaternion.identity;
        }

        SetMovementLocked(lockMovementDuringCutscene);
        StartCoroutine(MoveBoatRoutine());
    }

    public void SkipCutscene()
    {
        if (!isCutsceneRunning) return;
        skipRequested = true;
    }

    private void SetMovementLocked(bool locked)
    {
        if (locomotionObjectsToDisable != null)
        {
            foreach (GameObject obj in locomotionObjectsToDisable)
            {
                if (obj != null)
                {
                    obj.SetActive(!locked);
                }
            }
        }

        if (locomotionComponentsToDisable != null)
        {
            foreach (Behaviour comp in locomotionComponentsToDisable)
            {
                if (comp != null)
                {
                    comp.enabled = !locked;
                }
            }
        }

        if (disableAllXRLocomotionProviders && playerRig != null)
        {
            LocomotionProvider[] providers = playerRig.GetComponentsInChildren<LocomotionProvider>(true);
            foreach (LocomotionProvider provider in providers)
            {
                if (provider != null)
                {
                    provider.enabled = !locked;
                }
            }
        }
    }

    private void TriggerSplashIfDipped(float yOffset)
    {
        bool isBelowThreshold = yOffset <= dipThreshold;

        if (isBelowThreshold && !wasBelowDipThreshold && Time.time - lastSplashTime >= splashCooldown)
        {
            lastSplashTime = Time.time;

            PlaySplashes();
            Debug.Log("BoatCutsceneController: splash triggered, height offset " + yOffset.ToString("F2"));
        }

        wasBelowDipThreshold = isBelowThreshold;
    }

    private void PlaySplashes()
    {
        if (splashParticles == null) return;

        foreach (ParticleSystem ps in splashParticles)
        {
            if (ps != null) ps.Play();
        }
    }

    private void SampleOcean(Quaternion heading, out float yOffset, out float pitch, out float roll)
    {
        Vector3 p = transform.position;
        Vector3 forward = heading * Vector3.forward;
        Vector3 right = heading * Vector3.right;

        float centre = oceanWaves.SampleHeight(p);
        float bow = oceanWaves.SampleHeight(p + forward * oceanBowOffset);
        float stern = oceanWaves.SampleHeight(p - forward * oceanBowOffset);
        float left = oceanWaves.SampleHeight(p - right * oceanHalfWidth);
        float rightSide = oceanWaves.SampleHeight(p + right * oceanHalfWidth);

        float rawHeave = (centre - oceanWaves.transform.position.y) * oceanRideStrength;
        float rawPitch = -Mathf.Atan2(bow - stern, oceanBowOffset * 2f) * Mathf.Rad2Deg * oceanRideStrength;
        float rawRoll = Mathf.Atan2(rightSide - left, oceanHalfWidth * 2f) * Mathf.Rad2Deg * oceanRideStrength;

        rawHeave = Mathf.Clamp(rawHeave, -oceanMaxHeave, oceanMaxHeave);
        rawPitch = Mathf.Clamp(rawPitch, -oceanMaxTilt, oceanMaxTilt);
        rawRoll = Mathf.Clamp(rawRoll, -oceanMaxTilt, oceanMaxTilt);

        smoothHeave = Mathf.SmoothDamp(smoothHeave, rawHeave, ref heaveVelocity, oceanSmoothTime);
        smoothPitch = Mathf.SmoothDamp(smoothPitch, rawPitch, ref pitchVelocity, oceanSmoothTime);
        smoothRoll = Mathf.SmoothDamp(smoothRoll, rawRoll, ref rollVelocity, oceanSmoothTime);

        yOffset = smoothHeave;
        pitch = smoothPitch;
        roll = smoothRoll;
    }

    private float smoothHeave;
    private float smoothPitch;
    private float smoothRoll;
    private float heaveVelocity;
    private float pitchVelocity;
    private float rollVelocity;

    private IEnumerator MoveBoatRoutine()
    {
        float waveTime = 0f;
        Quaternion currentHeadingRot = transform.rotation;

        float currentSpeed = boatSpeed;
        bool arrived = false;
        float settleTimer = 0f;

        while (targetDestination != null && !skipRequested)
        {
            if (PauseMenu.IsPaused)
            {
                yield return null;
                continue;
            }

            Vector3 toTarget = targetDestination.position - transform.position;
            toTarget.y = 0f;

            if (returnTrip && !reportShown && toTarget.magnitude <= returnTotalDistance * (1f - reportAtProgress))
            {
                reportShown = true;
                SimulationReport.Show();
            }

            float dist = toTarget.magnitude;
            if (!arrived && dist <= arrivalDistance)
            {
                arrived = true;
                settleTimer = 0f;
            }

            if (arrived)
            {
                settleTimer += Time.deltaTime;
                if (settleTimer >= settleSeconds) break;
            }

            if (!arrived && toTarget.sqrMagnitude > 0.001f)
            {
                Quaternion desiredHeading = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                currentHeadingRot = Quaternion.Slerp(currentHeadingRot, desiredHeading, turnSpeed * Time.deltaTime);
            }

            float slow = Mathf.SmoothStep(0f, 1f, (dist - arrivalDistance) / Mathf.Max(0.1f, slowDownRange));
            float targetSpeed = arrived ? 0f : boatSpeed * Mathf.Lerp(minSpeedFactor, 1f, slow);
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, deceleration * Time.deltaTime);

            Vector3 forwardStep = (currentHeadingRot * Vector3.forward) * (currentSpeed * Time.deltaTime);
            transform.position += forwardStep;
            baseY += forwardStep.y;

            if (enableWaveMotion)
            {
                waveTime += Time.deltaTime * bobFrequency;
                float yOffset;
                float pitch;
                float roll;

                if (oceanWaves != null)
                {
                    SampleOcean(currentHeadingRot, out yOffset, out pitch, out roll);
                }
                else
                {
                    yOffset = Mathf.Sin(waveTime) * bobHeight;
                    pitch = Mathf.Sin(waveTime * 0.85f) * pitchAngle;
                    roll = Mathf.Cos(waveTime * 0.7f) * rollAngle;
                }

                Vector3 pos = transform.position;
                pos.y = baseY + yOffset;
                transform.position = pos;

                transform.rotation = currentHeadingRot * Quaternion.Euler(pitch, 0f, roll);

                TriggerSplashIfDipped(yOffset);
            }
            else
            {
                transform.rotation = currentHeadingRot;
            }

            yield return null;
        }

        if (skipRequested && snapBoatToTargetOnSkip && targetDestination != null)
        {
            transform.position = new Vector3(targetDestination.position.x, baseY, targetDestination.position.z);
            transform.rotation = currentHeadingRot;
        }

        FinishCutscene();
    }

    private void FinishCutscene()
    {
        SetMovementLocked(false);

        if (playerRig != null)
        {
            playerRig.SetParent(null);
        }

        isCutsceneRunning = false;

        if (returnTrip)
        {
            if (!reportShown)
            {
                reportShown = true;
                SimulationReport.Show();
            }
            return;
        }

        if (loadSceneOnArrival && !string.IsNullOrEmpty(nextSceneName))
        {
            delayedSceneLoadCoroutine = StartCoroutine(LoadNextSceneAfterDelay());
        }
    }

    private IEnumerator LoadNextSceneAfterDelay()
    {
        if (sceneLoadDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(sceneLoadDelaySeconds);
        }

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }
    }
}