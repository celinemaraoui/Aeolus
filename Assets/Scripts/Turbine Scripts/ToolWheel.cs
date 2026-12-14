using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ToolWheel : MonoBehaviour
{
    [System.Serializable]
    public class ToolEntry
    {
        public string toolName;
        public Sprite icon;
        public GameObject heldTool;
    }

    [Header("Tools")]
    [SerializeField] private ToolEntry[] tools;

    [Header("Wheel")]
    [SerializeField] private GameObject wheelCanvas;
    [SerializeField] private Transform head;
    [SerializeField] private float distanceFromHead = 0.6f;
    [SerializeField] private float radius = 120f;
    [SerializeField] private float buttonSize = 90f;

    [Header("Input")]
    [SerializeField] private InputActionReference toggleAction;
    [SerializeField] private Key testKey = Key.T;

    private int currentIndex = -1;
    private bool isOpen;
    private float lastToggleTime = -10f;
    private InputAction builtInToggle;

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

        builtInToggle = new InputAction("ToolWheelToggle", InputActionType.Button);
        builtInToggle.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        builtInToggle.performed += OnTogglePerformed;
        builtInToggle.Enable();
    }

    void OnDisable()
    {
        if (toggleAction != null)
            toggleAction.action.performed -= OnTogglePerformed;

        if (builtInToggle != null)
        {
            builtInToggle.performed -= OnTogglePerformed;
            builtInToggle.Disable();
            builtInToggle.Dispose();
            builtInToggle = null;
        }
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
        if (Time.unscaledTime - lastToggleTime < 0.3f) return;
        lastToggleTime = Time.unscaledTime;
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
            int index = i;

            GameObject buttonObj = new GameObject(tools[i].toolName + " Button",
                typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObj.transform.SetParent(wheelCanvas.transform, false);

            RectTransform rt = buttonObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(buttonSize, buttonSize);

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
            icon.raycastTarget = false;

            GameObject plateObj = new GameObject("Name Plate", typeof(RectTransform), typeof(Image));
            plateObj.transform.SetParent(buttonObj.transform, false);
            RectTransform plateRt = plateObj.GetComponent<RectTransform>();
            plateRt.sizeDelta = new Vector2(buttonSize * 1.5f, buttonSize * 0.34f);
            plateRt.anchoredPosition = new Vector2(0f, buttonSize * 0.5f + buttonSize * 0.22f);
            Image plate = plateObj.GetComponent<Image>();
            plate.color = new Color(0f, 0f, 0f, 0.7f);
            plate.raycastTarget = false;

            GameObject labelObj = new GameObject("Name", typeof(RectTransform));
            labelObj.transform.SetParent(plateObj.transform, false);
            RectTransform labelRt = labelObj.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(4f, 0f);
            labelRt.offsetMax = new Vector2(-4f, 0f);
            TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = tools[i].toolName;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.enableAutoSizing = true;
            label.fontSizeMin = 8f;
            label.fontSizeMax = 24f;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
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
            currentIndex = -1;
        }

        SetOpen(false);
    }

    private void HideAllTools()
    {
        foreach (ToolEntry entry in tools)
            if (entry.heldTool != null) entry.heldTool.SetActive(false);
    }
}