using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class WarehouseGuide : MonoBehaviour
{
    [System.Serializable]
    public class ToolStep
    {
        public string displayName = "tool";
        public XRBaseInteractable tool;
        [System.NonSerialized] public BlinkHighlight blink;
        [System.NonSerialized] public bool collected;
    }

    [Header("Scene references (found automatically if left empty)")]
    [SerializeField] private WarehouseUIManager warehouse;
    [SerializeField] private BoxManager bag;
    [SerializeField] private InstructionPanel panel;

    [Header("Tools, in the order they should blink")]
    [SerializeField] private ToolStep[] tools;

    [Header("Messages ({0} = tool name)")]
    [SerializeField, TextArea(1, 3)] private string messageShowList = "Press SHOW TOOLS on the panel to see which tools you need.";
    [SerializeField, TextArea(1, 3)] private string messagePick = "Pick up the {0}.";
    [SerializeField, TextArea(1, 3)] private string messagePlace = "Put the {0} in the bag.";
    [SerializeField, TextArea(1, 3)] private string messageDone = "All tools are packed! Press DONE on the panel.";
    [SerializeField, TextArea(1, 3)] private string messageDeliver = "Pick up the box and take it to the drop-off zone.";
    [SerializeField, TextArea(1, 3)] private string messageCarry = "Take the box to the glowing drop-off zone.";
    [SerializeField, TextArea(1, 3)] private string messageDelivered = "Box delivered! Heading to the vessel...";

    private enum Phase { ShowList, PickTool, PlaceTool, WaitDone, DeliverBox, Finished }

    private Phase phase;
    private int current = -1;
    private BlinkHighlight bagBlink;
    private XRBaseInteractable bagInteractable;

    void Start()
    {
        if (panel == null) panel = InstructionPanel.Instance;
        if (warehouse == null) warehouse = FindFirstObjectByType<WarehouseUIManager>(FindObjectsInactive.Include);
        if (bag == null) bag = FindFirstObjectByType<BoxManager>(FindObjectsInactive.Include);

        if (bag != null)
        {
            bagBlink = EnsureBlink(bag.gameObject);
            bag.ToolPlaced += OnToolPlaced;

            bagInteractable = bag.GetComponent<XRBaseInteractable>();
            if (bagInteractable != null) bagInteractable.selectEntered.AddListener(OnBagGrabbed);
        }
        else
        {
            Debug.LogWarning("WarehouseGuide: no BoxManager (the bag) found.", this);
        }

        if (tools != null)
        {
            foreach (ToolStep t in tools)
            {
                if (t == null || t.tool == null) continue;
                t.blink = EnsureBlink(t.tool.gameObject);
                t.tool.selectEntered.AddListener(OnToolGrabbed);
                t.tool.selectExited.AddListener(OnToolReleased);
            }
        }

        if (warehouse != null)
        {
            warehouse.ToolsListShown += OnToolsListShown;
            warehouse.AllToolsCollected += OnAllToolsCollected;
            warehouse.DonePressed += OnDonePressed;
            warehouse.BoxDelivered += OnBoxDelivered;
        }
        else
        {
            Debug.LogWarning("WarehouseGuide: no WarehouseUIManager found.", this);
        }

        phase = Phase.ShowList;
        AllOff();
        Say(messageShowList);
    }

    void OnDestroy()
    {
        if (bag != null) bag.ToolPlaced -= OnToolPlaced;
        if (bagInteractable != null) bagInteractable.selectEntered.RemoveListener(OnBagGrabbed);

        if (tools != null)
        {
            foreach (ToolStep t in tools)
            {
                if (t == null || t.tool == null) continue;
                t.tool.selectEntered.RemoveListener(OnToolGrabbed);
                t.tool.selectExited.RemoveListener(OnToolReleased);
            }
        }

        if (warehouse != null)
        {
            warehouse.ToolsListShown -= OnToolsListShown;
            warehouse.AllToolsCollected -= OnAllToolsCollected;
            warehouse.DonePressed -= OnDonePressed;
            warehouse.BoxDelivered -= OnBoxDelivered;
        }
    }

    private void OnToolsListShown()
    {
        if (phase == Phase.ShowList) BeginPick();
    }

    private void OnAllToolsCollected()
    {
        phase = Phase.WaitDone;
        AllOff();
        Say(messageDone);
    }

    private void OnDonePressed()
    {
        phase = Phase.DeliverBox;
        AllOff();
        if (bagBlink != null) bagBlink.SetBlinking(true);
        Say(messageDeliver);
    }

    private void OnBoxDelivered()
    {
        phase = Phase.Finished;
        AllOff();
        Say(messageDelivered);
    }

    private void OnToolGrabbed(SelectEnterEventArgs args)
    {
        if (phase != Phase.PickTool && phase != Phase.PlaceTool) return;

        int idx = IndexOf(args.interactableObject.transform);
        if (idx < 0 || tools[idx].collected) return;

        current = idx;
        BeginPlace();
    }

    private void OnToolReleased(SelectExitEventArgs args)
    {
        if (phase != Phase.PlaceTool) return;

        int idx = IndexOf(args.interactableObject.transform);
        if (idx < 0 || idx != current) return;

        StartCoroutine(RevertIfNotPlaced(idx));
    }

    private IEnumerator RevertIfNotPlaced(int idx)
    {
        yield return null;
        yield return null;

        if (tools[idx].collected || tools[idx].tool == null) yield break;
        if (phase == Phase.PlaceTool && current == idx && !tools[idx].tool.isSelected)
            BeginPick();
    }

    private void OnToolPlaced(int count)
    {
        int idx = current;
        if (idx < 0 || idx >= tools.Length || tools[idx].collected) idx = NextUncollected();
        if (idx >= 0) tools[idx].collected = true;

        current = -1;
        AllOff();

        if (phase == Phase.PickTool || phase == Phase.PlaceTool || phase == Phase.ShowList)
            BeginPick();
    }

    private void OnBagGrabbed(SelectEnterEventArgs args)
    {
        if (phase != Phase.DeliverBox) return;

        if (bagBlink != null) bagBlink.SetBlinking(false);
        Say(messageCarry);
    }

    private void BeginPick()
    {
        int next = NextUncollected();
        if (next < 0)
        {
            phase = Phase.WaitDone;
            AllOff();
            Say(messageDone);
            return;
        }

        phase = Phase.PickTool;
        current = next;

        AllOff();
        if (tools[next].blink != null) tools[next].blink.SetBlinking(true);
        Say(string.Format(messagePick, tools[next].displayName));
    }

    private void BeginPlace()
    {
        phase = Phase.PlaceTool;

        AllOff();
        if (bagBlink != null) bagBlink.SetBlinking(true);
        Say(string.Format(messagePlace, tools[current].displayName));
    }

    private int NextUncollected()
    {
        if (tools == null) return -1;

        for (int i = 0; i < tools.Length; i++)
            if (tools[i] != null && tools[i].tool != null && !tools[i].collected) return i;

        return -1;
    }

    private int IndexOf(Transform tr)
    {
        if (tools == null) return -1;

        for (int i = 0; i < tools.Length; i++)
            if (tools[i] != null && tools[i].tool != null && tools[i].tool.transform == tr) return i;

        return -1;
    }

    private void AllOff()
    {
        if (tools != null)
            foreach (ToolStep t in tools)
                if (t != null && t.blink != null) t.blink.SetBlinking(false);

        if (bagBlink != null) bagBlink.SetBlinking(false);
    }

    private static BlinkHighlight EnsureBlink(GameObject go)
    {
        BlinkHighlight b = go.GetComponent<BlinkHighlight>();
        if (b == null) b = go.AddComponent<BlinkHighlight>();
        return b;
    }

    private void Say(string message)
    {
        if (panel == null) panel = InstructionPanel.Instance;
        if (panel != null && !string.IsNullOrEmpty(message)) panel.Say(message);
    }
}