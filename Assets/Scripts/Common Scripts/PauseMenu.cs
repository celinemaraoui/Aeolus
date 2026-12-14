using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

public class PauseMenu : MonoBehaviour
{
    private const string MenuScene = "MainMenu";
    private const string VolumeKey = "MasterVolume";
    private const float MenuDistance = 1.3f;

    private static readonly Color Orange = new Color32(0xED, 0x9B, 0x2E, 255);
    private static readonly Color Tint = new Color(0.04f, 0.06f, 0.09f, 0.72f);

    private static PauseMenu instance;

    public static bool IsPaused
    {
        get { return instance != null && instance.paused; }
    }

    private InputAction menuAction;
    private GameObject root;
    private GameObject mainPanel;
    private GameObject settingsPanel;
    private GameObject creditsPanel;
    private TextMeshProUGUI volumeLabel;
    private bool paused;
    private UnityAction backAction;
    private bool timerWasRunning;
    private float volume = 1f;
    private float lastToggleTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        EnsureInstance();
    }

    private static PauseMenu EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject go = new GameObject("PauseMenu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PauseMenu>();
        return instance;
    }

    public static void OpenSettingsStandalone(UnityAction onBack)
    {
        EnsureInstance().OpenStandalone(false, null, onBack);
    }

    public static void OpenCreditsStandalone(string credits, UnityAction onBack)
    {
        EnsureInstance().OpenStandalone(true, credits, onBack);
    }

    private void Awake()
    {
        volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
        AudioListener.volume = volume;

        menuAction = new InputAction("Pause", InputActionType.Button);
        menuAction.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        menuAction.performed += OnMenuPerformed;
        menuAction.Enable();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (menuAction != null)
        {
            menuAction.performed -= OnMenuPerformed;
            menuAction.Disable();
            menuAction.Dispose();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (paused) Close();
        if (root != null) Destroy(root);
    }

    private void OnMenuPerformed(InputAction.CallbackContext ctx)
    {
        Toggle();
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame) Toggle();

        if (!paused || root == null) return;

        if (mainPanel != null && mainPanel.activeSelf)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) Close();
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) ShowSettings();
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) GoToMainMenu();
        }
        else if (settingsPanel != null && settingsPanel.activeSelf && backAction != null)
        {
            if (Keyboard.current.backspaceKey.wasPressedThisFrame) backAction();
        }
    }

    private void Toggle()
    {
        if (Time.unscaledTime - lastToggleTime < 0.3f) return;
        lastToggleTime = Time.unscaledTime;

        if (paused)
        {
            Close();
            return;
        }

        if (SceneManager.GetActiveScene().name == MenuScene) return;
        Open();
    }

    private void Open()
    {
        paused = true;
        timerWasRunning = false;
        if (GameProgressManager.Instance != null)
        {
            timerWasRunning = GameProgressManager.Instance.IsTimerRunning;
            GameProgressManager.Instance.SetTimerRunning(false);
        }
        AudioListener.pause = true;
        Build(false, null, null);
        ShowMain();
        LogUiState();
    }

    private void LogUiState()
    {
        EventSystem es = EventSystem.current;
        string module = es != null && es.currentInputModule != null ? es.currentInputModule.GetType().Name : "none";
        XRRayInteractor[] rays = FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None);
        string rayInfo = "";
        foreach (XRRayInteractor r in rays)
            rayInfo += r.name + "(active=" + r.isActiveAndEnabled + ",ui=" + r.enableUIInteraction + ") ";
        Debug.Log("PauseMenu: eventSystem=" + (es != null ? es.name : "none") + " module=" + module + " rays=" + rayInfo);
    }

    private void Close()
    {
        paused = false;
        AudioListener.pause = false;
        if (timerWasRunning && GameProgressManager.Instance != null) GameProgressManager.Instance.SetTimerRunning(true);
        timerWasRunning = false;
        if (root != null) Destroy(root);
    }

    private void OpenStandalone(bool credits, string text, UnityAction onBack)
    {
        if (root != null) Destroy(root);

        Build(true, text, onBack);
        if (credits)
        {
            settingsPanel.SetActive(false);
            creditsPanel.SetActive(true);
        }
        else
        {
            UpdateVolumeLabel();
        }
    }

    private void GoToMainMenu()
    {
        Close();
        BoatCutsceneController.IsReturnTrip = false;
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.ResetProgress();
        SceneManager.LoadScene(MenuScene);
    }

    private void SetVolume(float value)
    {
        volume = Mathf.Clamp01(Mathf.Round(value * 10f) / 10f);
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat(VolumeKey, volume);
        UpdateVolumeLabel();
    }

    private void UpdateVolumeLabel()
    {
        if (volumeLabel != null) volumeLabel.text = "Master volume: " + Mathf.RoundToInt(volume * 100f) + "%";
    }

    private void ShowMain()
    {
        mainPanel.SetActive(true);
        settingsPanel.SetActive(false);
    }

    private void ShowSettings()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        settingsPanel.SetActive(true);
        UpdateVolumeLabel();
    }

    private void Build(bool standalone, string creditsText, UnityAction onBack)
    {
        Camera cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();

        root = new GameObject("PauseMenuCanvas", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 5000;
        root.AddComponent<TrackedDeviceGraphicRaycaster>();

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(800f, 900f);
        root.transform.localScale = Vector3.one * 0.001f;

        Vector3 forward = Vector3.forward;
        Vector3 origin = Vector3.zero;
        if (cam != null)
        {
            forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            origin = cam.transform.position;
        }

        root.transform.position = origin + forward * MenuDistance;
        root.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        GameObject bg = NewRect("Background", root.transform);
        Stretch(bg.GetComponent<RectTransform>());
        Image bgImage = bg.AddComponent<Image>();
        bgImage.color = Tint;
        bgImage.raycastTarget = false;
        MakeFrame(root.transform, 8f);

        UnityAction settingsBack = standalone ? (UnityAction)(() => { Destroy(root); if (onBack != null) onBack(); }) : ShowMain;
        backAction = settingsBack;

        if (!standalone)
        {
            mainPanel = NewRect("Main", root.transform);
            Stretch(mainPanel.GetComponent<RectTransform>());
            MakeText(mainPanel.transform, "PAUSED", new Vector2(0f, 300f), new Vector2(700f, 120f), 80f, Color.white);
            MakeButton(mainPanel.transform, "Resume", new Vector2(0f, 120f), new Vector2(520f, 120f), Close);
            MakeButton(mainPanel.transform, "Settings", new Vector2(0f, -40f), new Vector2(520f, 120f), ShowSettings);
            MakeButton(mainPanel.transform, "Main Menu", new Vector2(0f, -200f), new Vector2(520f, 120f), GoToMainMenu);
        }

        settingsPanel = NewRect("Settings", root.transform);
        Stretch(settingsPanel.GetComponent<RectTransform>());
        MakeText(settingsPanel.transform, "SETTINGS", new Vector2(0f, 300f), new Vector2(700f, 120f), 80f, Color.white);
        volumeLabel = MakeText(settingsPanel.transform, "", new Vector2(0f, 130f), new Vector2(700f, 100f), 52f, Color.white);
        MakeButton(settingsPanel.transform, "-", new Vector2(-170f, -10f), new Vector2(200f, 120f), () => SetVolume(volume - 0.1f));
        MakeButton(settingsPanel.transform, "+", new Vector2(170f, -10f), new Vector2(200f, 120f), () => SetVolume(volume + 0.1f));
        MakeButton(settingsPanel.transform, "Back", new Vector2(0f, -200f), new Vector2(520f, 120f), settingsBack);

        if (standalone)
        {
            creditsPanel = NewRect("Credits", root.transform);
            Stretch(creditsPanel.GetComponent<RectTransform>());
            MakeText(creditsPanel.transform, "CREDITS", new Vector2(0f, 340f), new Vector2(700f, 120f), 80f, Color.white);
            TextMeshProUGUI body = MakeText(creditsPanel.transform, creditsText, new Vector2(0f, 30f), new Vector2(700f, 620f), 38f, Color.white);
            body.enableWordWrapping = true;
            MakeButton(creditsPanel.transform, "Back", new Vector2(0f, -330f), new Vector2(520f, 120f), settingsBack);
            creditsPanel.SetActive(false);
        }
    }

    private static GameObject NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void MakeFrame(Transform parent, float thickness)
    {
        MakeEdge(parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
        MakeEdge(parent, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
        MakeEdge(parent, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
        MakeEdge(parent, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);
    }

    private static void MakeEdge(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = NewRect("Edge", parent);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = offsetMin;
        r.offsetMax = offsetMax;
        Image img = go.AddComponent<Image>();
        img.color = Orange;
        img.raycastTarget = false;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI MakeText(Transform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        GameObject go = NewRect("Text", parent);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = pos;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityAction onClick)
    {
        GameObject go = NewRect(label + " Button", parent);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = pos;

        Image img = go.AddComponent<Image>();
        img.color = Orange;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.white;
        outline.effectDistance = new Vector2(4f, -4f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = img;
        button.transition = Selectable.Transition.None;

        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;

        TextMeshProUGUI tmp = MakeText(go.transform, label, Vector2.zero, size, 56f, Color.white);
        RectTransform tr = tmp.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;

        PauseMenuButtonStyle style = go.AddComponent<PauseMenuButtonStyle>();
        style.Setup(img, tmp, Orange, () => { Debug.Log("PauseMenu: clicked " + label); onClick(); });
    }
}

public class PauseMenuButtonStyle : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Image background;
    private TextMeshProUGUI label;
    private Color normalColor;
    private bool hovered;
    private bool pressed;
    private UnityAction onClick;
    private static InputAction clickAction;

    private static void EnsureClickAction()
    {
        if (clickAction != null) return;
        clickAction = new InputAction("PauseMenuClick", InputActionType.Button);
        clickAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        clickAction.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        clickAction.AddBinding("<Mouse>/leftButton");
        clickAction.Enable();
    }

    private void Update()
    {
        if (!hovered || onClick == null) return;
        EnsureClickAction();
        if (clickAction.WasPressedThisFrame()) onClick();
    }

    public void Setup(Image bg, TextMeshProUGUI text, Color normal, UnityAction click)
    {
        onClick = click;
        background = bg;
        label = text;
        normalColor = normal;
        Refresh();
    }

    private void OnDisable()
    {
        hovered = false;
        pressed = false;
        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Refresh();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
        Refresh();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressed = true;
        Refresh();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        Refresh();
    }

    private void Refresh()
    {
        bool active = hovered || pressed;
        if (background != null) background.color = active ? Color.white : normalColor;
        if (label != null) label.color = active ? Color.black : Color.white;
    }
}