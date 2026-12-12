using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables; 
using UnityEngine.XR.Interaction.Toolkit.Interactors;   


public class ObjectiveSequence : MonoBehaviour
{
    [Serializable]
    public class Step
    {
        public string name = "Step";
        [TextArea(2, 4)] public string instruction;
        public BlinkHighlight[] blinkWhileActive;

        [Header("Finishes when... (use one)")]
        public XRBaseInteractable grabbed;
        public Transform item;
        public Collider zone;
        public bool itemMustBeLetGo = true;
        public float afterSeconds = 0f;

        public UnityEvent onStart;
        public UnityEvent onComplete;
    }

    [SerializeField] private Step[] steps;
    [SerializeField] private bool autoStart = true;
    [SerializeField] private InstructionPanel panel;         
    [SerializeField, TextArea(1, 3)] private string allDoneMessage = "";
    [SerializeField] private UnityEvent onAllStepsDone;
    [SerializeField] private bool logs = true;

    private int index = -1;
    private float stepTimer;
    private XRBaseInteractable listening;

    void Start()
    {
        if (panel == null) panel = InstructionPanel.Instance;
        if (autoStart) StartSequence();
    }

    public void StartSequence()
    {
        if (steps == null || steps.Length == 0) return;
        GoTo(0);
    }

    public void CompleteCurrentStep()
    {
        if (steps == null || index < 0 || index >= steps.Length) return;

        Step s = steps[index];
        StopListening();
        SetBlink(s, false);
        s.onComplete?.Invoke();

        GoTo(index + 1);
    }

    private void GoTo(int next)
    {
        index = next;
        stepTimer = 0f;

        if (index >= steps.Length)
        {
            if (!string.IsNullOrEmpty(allDoneMessage)) Say(allDoneMessage);
            if (logs) Debug.Log("ObjectiveSequence: all steps done.", this);
            onAllStepsDone?.Invoke();
            return;
        }

        Step s = steps[index];
        SetBlink(s, true);
        if (!string.IsNullOrEmpty(s.instruction)) Say(s.instruction);

        if (s.grabbed != null)
        {
            s.grabbed.selectEntered.AddListener(OnGrabbed);
            listening = s.grabbed;
        }

        if (logs) Debug.Log("ObjectiveSequence: step " + (index + 1) + "/" + steps.Length + " - " + s.name, this);
        s.onStart?.Invoke();
    }

    void Update()
    {
        if (steps == null || index < 0 || index >= steps.Length) return;

        Step s = steps[index];

        if (s.afterSeconds > 0f)
        {
            stepTimer += Time.deltaTime;
            if (stepTimer >= s.afterSeconds)
            {
                CompleteCurrentStep();
                return;
            }
        }

        if (s.item != null && s.zone != null && s.zone.bounds.Contains(s.item.position))
        {
            if (!s.itemMustBeLetGo || !IsHeldByHand(s.item))
                CompleteCurrentStep();
        }
    }

    private void OnGrabbed(SelectEnterEventArgs args)
    {
        CompleteCurrentStep();
    }

    private void StopListening()
    {
        if (listening != null) listening.selectEntered.RemoveListener(OnGrabbed);
        listening = null;
    }

    private static bool IsHeldByHand(Transform item)
    {
        XRBaseInteractable interactable = item.GetComponentInParent<XRBaseInteractable>();
        return interactable != null
            && interactable.isSelected
            && !(interactable.firstInteractorSelecting is XRSocketInteractor);
    }

    private static void SetBlink(Step s, bool on)
    {
        if (s.blinkWhileActive == null) return;

        foreach (BlinkHighlight b in s.blinkWhileActive)
            if (b != null) b.SetBlinking(on);
    }

    private void Say(string message)
    {
        if (panel == null) panel = InstructionPanel.Instance;
        if (panel != null) panel.Say(message);
    }
}