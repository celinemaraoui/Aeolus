using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables; 


public class BlinkUntilUsed : MonoBehaviour
{
    public enum StopOn { FirstGrab, FirstHover, Never }

    [SerializeField] private XRBaseInteractable interactable;  
    [SerializeField] private BlinkHighlight highlight;          
    [SerializeField] private StopOn stopOn = StopOn.FirstGrab;
    [SerializeField] private bool startBlinking = true;

    private bool used;

    void Awake()
    {
        if (interactable == null) interactable = GetComponent<XRBaseInteractable>();
        if (interactable == null) interactable = GetComponentInParent<XRBaseInteractable>();

        if (highlight == null) highlight = GetComponent<BlinkHighlight>();
        if (highlight == null) highlight = gameObject.AddComponent<BlinkHighlight>();

        if (interactable == null)
            Debug.LogWarning("BlinkUntilUsed: no XR interactable found on " + name + ".", this);
    }

    void OnEnable()
    {
        if (interactable != null)
        {
            interactable.selectEntered.AddListener(OnSelected);
            interactable.hoverEntered.AddListener(OnHovered);
        }

        if (startBlinking && !used && highlight != null) highlight.SetBlinking(true);
    }

    void OnDisable()
    {
        if (interactable != null)
        {
            interactable.selectEntered.RemoveListener(OnSelected);
            interactable.hoverEntered.RemoveListener(OnHovered);
        }
    }

    private void OnSelected(SelectEnterEventArgs args)
    {
        if (stopOn == StopOn.FirstGrab) StopBlinking();
    }

    private void OnHovered(HoverEnterEventArgs args)
    {
        if (stopOn == StopOn.FirstHover) StopBlinking();
    }

    public void StopBlinking()
    {
        used = true;
        if (highlight != null) highlight.SetBlinking(false);
    }

    public void StartBlinkingAgain()
    {
        used = false;
        if (highlight != null) highlight.SetBlinking(true);
    }
}