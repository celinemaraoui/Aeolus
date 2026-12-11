using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Radial tool wheel for VR. Opens in front of the player's head, builds one button per tool
// in a circle, and equips the chosen tool (shows it in the hand). Click the same tool again to holster it.
public class ToolWheel : MonoBehaviour
{
    [System.Serializable]
    public class ToolEntry
    {
        public string toolName;
        public Sprite icon;          // picture shown on the wheel
        public GameObject heldTool;  // the tool object under the hand, disabled by default
    }

    [Header("Tools")]
    [SerializeField] private ToolEntry[] tools;

    [Header("Wheel")]
    [SerializeField] private GameObject wheelCanvas;   // World Space canvas (XR UI Canvas), NOT the object this script is on
    [SerializeField] private Transform head;           // Main Camera inside the XR Origin
    [SerializeField] private float distanceFromHead = 0.6f;
    [SerializeField] private float radius = 120f;      // canvas units (canvas scale 0.001 -> 120 = 12 cm)
    [SerializeField] private float buttonSize = 90f;

    [Header("Input")]
    [SerializeField] private InputActionReference toggleAction; // e.g. left controller Primary Button / Menu
    [SerializeField] private Key testKey = Key.T;               // keyboard shortcut for testing in the simulator

    private int currentIndex = -1;
    private bool isOpen;

    // The tool object currently in the hand (null if none). Other scripts can check this.
    public GameObject CurrentTool => (tools != null && currentIndex >= 0 && currentIndex < tools.Length) ? tools[currentIndex].heldTool : null;

    void Awake()
    {
        BuildWheel();
        SetOpen(false);
        HideAllTools();
    }

    void OnEnable()
    {
        if (toggleAction != null)
        {
            toggleAction.action.Enable();
            toggleAction.action.performed += OnTogglePerformed;
        }
    }

    void OnDisable()
    {
        if (toggleAction != null)
            toggleAction.action.performed -= OnTogglePerformed;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current[testKey].wasPressedThisFrame)
            ToggleWheel();
    }

    private void OnTogglePerformed(InputAction.CallbackContext ctx)
    {
        ToggleWheel();
    }

    public void ToggleWheel()
    {
        SetOpen(!isOpen);
    }

    private void SetOpen(bool open)
    {
        isOpen = open;
        if (wheelCanvas == null) return;

        if (open && head != null)
        {
            Vector3 flatForward = head.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.01f) flatForward = head.forward;
            flatForward.Normalize();

            Vector3 pos = head.position + flatForward * distanceFromHead;
            wheelCanvas.transform.position = pos;
            wheelCanvas.transform.rotation = Quaternion.LookRotation(pos - head.position);
        }

        wheelCanvas.SetActive(open);
    }

    private void BuildWheel()
    {
        if (wheelCanvas == null || tools == null) return;

        int count = tools.Length;
        for (int i = 0; i < count; i++)
        {
            int index = i; // captured for the click callback

            GameObject buttonObj = new GameObject(tools[i].toolName + " Button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObj.transform.SetParent(wheelCanvas.transform, false);

            RectTransform rt = buttonObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(buttonSize, buttonSize);

            // First tool at the top, then clockwise.
            float angle = (90f - i * 360f / count) * Mathf.Deg2Rad;
            rt.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            Image background = buttonObj.GetComponent<Image>();
            background.color = Color.white;

            Button button = buttonObj.GetComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.1f, 0.1f, 0.1f, 0.75f);
            colors.highlightedColor = new Color(0.25f, 0.55f, 1f, 0.95f);
            colors.pressedColor = new Color(0.15f, 0.4f, 0.8f, 1f);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
            button.onClick.AddListener(() => Equip(index));

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(buttonObj.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(10f, 10f);
            iconRt.offsetMax = new Vector2(-10f, -10f);

            Image icon = iconObj.GetComponent<Image>();
            icon.sprite = tools[i].icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false; // let clicks hit the button, not the icon
        }
    }

    public void Equip(int index)
    {
        if (index < 0 || index >= tools.Length) return;

        bool sameTool = currentIndex == index;
        HideAllTools();

        if (!sameTool && tools[index].heldTool != null)
        {
            tools[index].heldTool.SetActive(true);
            currentIndex = index;
        }
        else
        {
            currentIndex = -1; // clicked the equipped tool again: holster it
        }

        SetOpen(false);
    }

    private void HideAllTools()
    {
        foreach (ToolEntry entry in tools)
            if (entry.heldTool != null) entry.heldTool.SetActive(false);
    }
}