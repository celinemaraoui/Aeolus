using UnityEngine;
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

    [Header("Optional: trigger from code instead of an Inspector event")]
    [SerializeField] private XRBaseInteractable leverInteractable;

    [Header("Optional Extra Actions")]
    [SerializeField] private UnityEvent onPowerTurnedOn;

    private bool isPowerOn;
    private bool targetPulledDown;
    private float currentAngle;

    void OnEnable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.AddListener(OnLeverSelected);
    }

    void OnDisable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.RemoveListener(OnLeverSelected);
    }

    void Start()
    {
        SetPowerState(false, invokeEvent: false);
    }

    void Update()
    {
        if (!targetPulledDown || leverHandle == null || pivotPoint == null) return;

        float next = Mathf.MoveTowards(currentAngle, pulledDownAngle, rotateSpeed * Time.deltaTime);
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
        if (isPowerOn) return;
        Debug.Log("Lever pulled", this);
        targetPulledDown = true;
        SetPowerState(true, invokeEvent: true);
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