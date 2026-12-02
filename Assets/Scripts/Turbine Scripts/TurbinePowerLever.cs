using UnityEngine;
using UnityEngine.Events;

public class TurbinePowerLever : MonoBehaviour
{
    [Header("Lever Visuals (Y-Axis Rotation Only)")]
    [SerializeField] private Transform leverHandle;
    [SerializeField] private float pulledDownYAngle = 45f;
    [SerializeField] private float rotateSpeed = 8f;

    [Header("Lighting Control")]
    [SerializeField] private Light directionalLight;
    [SerializeField] private Light[] smallIndicatorLights;
    [SerializeField] private GameObject[] powerOnObjects;

    [Header("Ladder Access")]
    [SerializeField] private GameObject ladderClimbZoneOrTrigger;
    [SerializeField] private Behaviour[] ladderComponentsToEnable;

    [Header("Optional Extra Actions")]
    [SerializeField] private UnityEvent onPowerTurnedOn;

    private bool isPowerOn;
    private bool targetPulledDown;
    private Vector3 initialLocalEuler;
    private float currentYAngle;

    void Awake()
    {
        if (leverHandle != null)
        {
            initialLocalEuler = leverHandle.localEulerAngles;
            currentYAngle = initialLocalEuler.y;
        }
    }

    void Start()
    {
        SetPowerState(false, invokeEvent: false);
    }

    void Update()
    {
        if (leverHandle == null || !targetPulledDown) return;

        currentYAngle = Mathf.LerpAngle(currentYAngle, pulledDownYAngle, rotateSpeed * Time.deltaTime);
        leverHandle.localEulerAngles = new Vector3(initialLocalEuler.x, currentYAngle, initialLocalEuler.z);
    }

    public void PullLeverDown()
    {
        if (isPowerOn) return;
        targetPulledDown = true;
        SetPowerState(true, invokeEvent: true);
    }

    public void SetPowerState(bool powerActive, bool invokeEvent = true)
    {
        isPowerOn = powerActive;

        if (directionalLight != null)
        {
            directionalLight.enabled = !powerActive;
        }

        if (smallIndicatorLights != null)
        {
            foreach (Light lightObj in smallIndicatorLights)
            {
                if (lightObj != null)
                {
                    lightObj.enabled = powerActive;
                }
            }
        }

        if (powerOnObjects != null)
        {
            foreach (GameObject obj in powerOnObjects)
            {
                if (obj != null)
                {
                    obj.SetActive(powerActive);
                }
            }
        }

        if (ladderClimbZoneOrTrigger != null)
        {
            ladderClimbZoneOrTrigger.SetActive(powerActive);
        }

        if (ladderComponentsToEnable != null)
        {
            foreach (Behaviour comp in ladderComponentsToEnable)
            {
                if (comp != null)
                {
                    comp.enabled = powerActive;
                }
            }
        }

        if (powerActive && invokeEvent)
        {
            onPowerTurnedOn?.Invoke();
        }
    }
}