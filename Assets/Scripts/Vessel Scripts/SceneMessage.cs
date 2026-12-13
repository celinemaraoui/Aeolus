using System.Collections;
using UnityEngine;

public class SceneMessage : MonoBehaviour
{
    [SerializeField, TextArea(1, 3)] private string message = "Observe the wind turbines for any outside damage";
    [SerializeField] private float delay = 1f;
    [SerializeField] private float duration = 0f;
    [SerializeField] private bool showOnStart = true;

    private IEnumerator Start()
    {
        if (!showOnStart) yield break;

        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (BoatCutsceneController.IsReturnTrip) yield break;
        Show(message);
    }

    public void Show(string text)
    {
        InstructionPanel panel = InstructionPanel.Instance;
        if (panel == null)
        {
            Debug.LogWarning("SceneMessage: no InstructionPanel in this scene.", this);
            return;
        }

        panel.Say(text, duration);
    }

    public void Clear()
    {
        if (InstructionPanel.Instance != null) InstructionPanel.Instance.Clear();
    }
}