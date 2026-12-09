using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RadialToolWheel : MonoBehaviour
{
    [Serializable]
    public class ToolSlot
    {
        public string toolName;             
        public Image wedgeBackground;        
        public Image toolIcon;              
        public GameObject handToolModel;     
    }

    [Header("Wheel UI")]
    [SerializeField] private GameObject wheelRoot;
    [SerializeField] private TextMeshProUGUI selectedToolLabel;
    [SerializeField] private ToolSlot[] tools;

    [Header("Highlight Styling")]
    [SerializeField] private Color normalWedgeColor = new Color(0.15f, 0.18f, 0.22f, 0.85f);
    [SerializeField] private Color highlightedWedgeColor = new Color(0.2f, 0.78f, 0.45f, 0.95f);
    [SerializeField] private float normalIconScale = 1f;
    [SerializeField] private float highlightedIconScale = 1.2f;

    [Header("VR Input Actions (Optional - Works with Tab + Mouse Automatically)")]
#if ENABLE_INPUT_SYSTEM
    [SerializeField] private InputActionReference holdWheelAction; 
    [SerializeField] private InputActionReference radialStickAction; 
#endif
    [SerializeField] private float stickDeadzone = 0.25f;

    private int currentToolIndex = -1;
    private int hoveredIndex = -1;
    private bool isWheelOpen;

    public int CurrentToolIndex => currentToolIndex;
    public string CurrentToolName =>
        (currentToolIndex >= 0 && currentToolIndex < tools.Length) ? tools[currentToolIndex].toolName : "None";

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        if (holdWheelAction != null && holdWheelAction.action != null) holdWheelAction.action.Enable();
        if (radialStickAction != null && radialStickAction.action != null) radialStickAction.action.Enable();
#endif
    }

    private void Start()
    {
        if (wheelRoot != null) wheelRoot.SetActive(false);
        EquipTool(-1); 
    }

    private void Update()
    {
        bool holdPressed = IsWheelHoldActive();

        if (holdPressed && !isWheelOpen)
        {
            OpenWheel();
        }
        else if (!holdPressed && isWheelOpen)
        {
            CloseWheelAndEquip();
        }

        if (isWheelOpen)
        {
            UpdateSelectionFromInput();
        }
    }

    private bool IsWheelHoldActive()
    {
#if ENABLE_INPUT_SYSTEM
        if (holdWheelAction != null && holdWheelAction.action != null && holdWheelAction.action.IsPressed())
        {
            return true;
        }
        if (Keyboard.current != null && Keyboard.current.tabKey.isPressed)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_SYSTEM
        if (Input.GetKey(KeyCode.Tab))
        {
            return true;
        }
#endif
        return false;
    }

    private void OpenWheel()
    {
        isWheelOpen = true;
        if (wheelRoot != null) wheelRoot.SetActive(true);
        hoveredIndex = currentToolIndex >= 0 ? currentToolIndex : 0;
        RefreshVisuals(hoveredIndex);
    }

    private void CloseWheelAndEquip()
    {
        isWheelOpen = false;
        if (wheelRoot != null) wheelRoot.SetActive(false);

        if (hoveredIndex >= 0 && hoveredIndex < tools.Length)
        {
            EquipTool(hoveredIndex);
        }
    }

    private void UpdateSelectionFromInput()
    {
        if (tools == null || tools.Length == 0) return;

        Vector2 dir = GetSelectionVector();
        if (dir.sqrMagnitude < stickDeadzone * stickDeadzone) return;

        float angle = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;

        float sliceAngle = 360f / tools.Length;
        int index = Mathf.FloorToInt(((angle + sliceAngle * 0.5f) % 360f) / sliceAngle);

        if (index != hoveredIndex)
        {
            hoveredIndex = index;
            RefreshVisuals(hoveredIndex);
        }
    }

    private Vector2 GetSelectionVector()
    {
#if ENABLE_INPUT_SYSTEM
        if (radialStickAction != null && radialStickAction.action != null)
        {
            Vector2 stick = radialStickAction.action.ReadValue<Vector2>();
            if (stick.sqrMagnitude >= stickDeadzone * stickDeadzone)
            {
                return stick;
            }
        }

        if (Mouse.current != null)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 delta = mousePos - screenCenter;
            if (delta.sqrMagnitude > 400f) 
            {
                return delta.normalized;
            }
        }
#endif
        return Vector2.zero;
    }

    private void RefreshVisuals(int activeSlot)
    {
        for (int i = 0; i < tools.Length; i++)
        {
            bool isSelected = (i == activeSlot);

            if (tools[i].wedgeBackground != null)
            {
                tools[i].wedgeBackground.color = isSelected ? highlightedWedgeColor : normalWedgeColor;
            }

            if (tools[i].toolIcon != null)
            {
                float scale = isSelected ? highlightedIconScale : normalIconScale;
                tools[i].toolIcon.transform.localScale = Vector3.one * scale;
            }
        }

        if (selectedToolLabel != null && activeSlot >= 0 && activeSlot < tools.Length)
        {
            selectedToolLabel.text = tools[activeSlot].toolName;
        }
    }

    public void EquipTool(int index)
    {
        currentToolIndex = index;

        if (tools == null) return;

        for (int i = 0; i < tools.Length; i++)
        {
            if (tools[i].handToolModel != null)
            {
                tools[i].handToolModel.SetActive(i == index);
            }
        }
    }
}