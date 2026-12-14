using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;

public class LadderClimb : MonoBehaviour
{
    [SerializeField] private float reach = 0.4f;
    [SerializeField] private float climbMultiplier = 1.5f;
    [SerializeField] private BlinkHighlight ladderBlink;
    [SerializeField] private bool logGripAttempts = true;
    [SerializeField] private bool allowAssist = true;
    [SerializeField] private string assistSceneName = "InsideWindTour";
    [SerializeField] private float assistRange = 2f;
    [SerializeField] private float assistSpeed = 1.2f;
    [SerializeField] private bool allowFall = true;

    private InputAction leftGrip;
    private InputAction rightGrip;
    private InputAction leftPos;
    private InputAction rightPos;
    private InputAction assistUp;
    private InputAction assistDown;

    private XROrigin origin;
    private Collider[] colliders;
    private Behaviour[] disabledProviders;
    private CharacterController characterController;
    private bool climbing;
    private bool leftHeld;
    private bool rightHeld;
    private Vector3 prevLeft;
    private Vector3 prevRight;
    private bool legacyDisabled;
    private bool falling;
    private float fallVelocity;
    private float fallStartY;
    private float groundY;
    private bool groundSet;

    private void Awake()
    {
        leftGrip = new InputAction("LeftGrip", InputActionType.Button);
        leftGrip.AddBinding("<XRController>{LeftHand}/{GripButton}");
        rightGrip = new InputAction("RightGrip", InputActionType.Button);
        rightGrip.AddBinding("<XRController>{RightHand}/{GripButton}");
        leftPos = new InputAction("LeftPos", InputActionType.Value, expectedControlType: "Vector3");
        leftPos.AddBinding("<XRController>{LeftHand}/devicePosition");
        rightPos = new InputAction("RightPos", InputActionType.Value, expectedControlType: "Vector3");
        rightPos.AddBinding("<XRController>{RightHand}/devicePosition");
        assistUp = new InputAction("AssistUp", InputActionType.Button);
        assistUp.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        assistDown = new InputAction("AssistDown", InputActionType.Button);
        assistDown.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
    }

    private void OnEnable()
    {
        leftGrip.Enable();
        rightGrip.Enable();
        leftPos.Enable();
        rightPos.Enable();
        assistUp.Enable();
        assistDown.Enable();
        colliders = GetComponentsInChildren<Collider>();
    }

    private void OnDisable()
    {
        leftGrip.Disable();
        rightGrip.Disable();
        leftPos.Disable();
        rightPos.Disable();
        assistUp.Disable();
        assistDown.Disable();
        StopClimb();
    }

    private void OnDestroy()
    {
        leftGrip.Dispose();
        rightGrip.Dispose();
        leftPos.Dispose();
        rightPos.Dispose();
        assistUp.Dispose();
        assistDown.Dispose();
    }

    private void DisableLegacyClimb()
    {
        legacyDisabled = true;
        MonoBehaviour[] all = GetComponentsInChildren<MonoBehaviour>(true);
        foreach (MonoBehaviour mb in all)
        {
            if (mb == null || mb == this) continue;
            string n = mb.GetType().Name;
            if (n == "ClimbInteractable" || n == "XRSimpleInteractable" || n == "XRGrabInteractable")
                mb.enabled = false;
        }
    }

    private bool NearLadder(Vector3 worldPoint, out float distance)
    {
        return NearLadder(worldPoint, out distance, reach);
    }

    private bool NearLadder(Vector3 worldPoint, out float distance, float maxDistance)
    {
        distance = float.MaxValue;
        if (colliders == null) return false;

        foreach (Collider c in colliders)
        {
            if (c == null) continue;
            Vector3 closest = c.ClosestPoint(worldPoint);
            float d = Vector3.Distance(closest, worldPoint);
            if (d < distance) distance = d;
        }

        return distance <= maxDistance;
    }

    private void Update()
    {
        if (!legacyDisabled) DisableLegacyClimb();

        if (origin == null)
        {
            origin = FindFirstObjectByType<XROrigin>();
            if (origin == null) return;
        }

        if (!groundSet)
        {
            groundSet = true;
            groundY = origin.transform.position.y;
        }

        UpdateFall();

        Transform space = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;

        Vector3 lLocal = leftPos.ReadValue<Vector3>();
        Vector3 rLocal = rightPos.ReadValue<Vector3>();
        Vector3 lWorld = space.TransformPoint(lLocal);
        Vector3 rWorld = space.TransformPoint(rLocal);

        bool lPressed = leftGrip.IsPressed();
        bool rPressed = rightGrip.IsPressed();

        if (logGripAttempts)
        {
            if (leftGrip.WasPressedThisFrame())
            {
                NearLadder(lWorld, out float d);
                Debug.Log("LadderClimb: left grip pressed, distance to ladder " + d.ToString("F2") + " m (reach " + reach.ToString("F2") + ")");
            }
            if (rightGrip.WasPressedThisFrame())
            {
                NearLadder(rWorld, out float d);
                Debug.Log("LadderClimb: right grip pressed, distance to ladder " + d.ToString("F2") + " m (reach " + reach.ToString("F2") + ")");
            }
        }

        bool lOn = lPressed && (leftHeld || NearLadder(lWorld, out _));
        bool rOn = rPressed && (rightHeld || NearLadder(rWorld, out _));

        float assist = 0f;
        if (allowAssist && gameObject.scene.name == assistSceneName)
        {
            if (assistUp.IsPressed()) assist += 1f;
            if (assistDown.IsPressed()) assist -= 1f;
            if (assist != 0f && origin.Camera != null && !NearLadder(origin.Camera.transform.position, out _, assistRange)) assist = 0f;
        }

        if (!lOn && !rOn)
        {
            leftHeld = false;
            rightHeld = false;

            if (assist != 0f)
            {
                if (!climbing) StartClimb();
                MoveVertical(assist * assistSpeed * Time.deltaTime);
                return;
            }

            if (climbing) StopClimb();
            return;
        }

        if (!climbing) StartClimb();

        Vector3 move = Vector3.zero;
        int count = 0;

        if (lOn)
        {
            if (leftHeld) { move += space.TransformVector(prevLeft - lLocal); count++; }
            prevLeft = lLocal;
            leftHeld = true;
        }
        else leftHeld = false;

        if (rOn)
        {
            if (rightHeld) { move += space.TransformVector(prevRight - rLocal); count++; }
            prevRight = rLocal;
            rightHeld = true;
        }
        else rightHeld = false;

        if (count > 0)
        {
            MoveVertical((move / count).y * climbMultiplier);
        }
    }

    private void MoveVertical(float dy)
    {
        if (characterController != null && characterController.enabled)
            characterController.Move(new Vector3(0f, dy, 0f));
        else
            origin.transform.position += new Vector3(0f, dy, 0f);
    }

    private void UpdateFall()
    {
        if (!falling) return;

        if (climbing)
        {
            falling = false;
            return;
        }

        if (characterController == null) characterController = origin.GetComponent<CharacterController>();

        fallVelocity += 9.81f * Time.deltaTime;
        float dy = -fallVelocity * Time.deltaTime;
        float y = origin.transform.position.y;
        if (y + dy < groundY) dy = groundY - y;

        if (characterController != null && characterController.enabled)
            characterController.Move(new Vector3(0f, dy, 0f));
        else
            origin.transform.position += new Vector3(0f, dy, 0f);

        bool landed = origin.transform.position.y <= groundY + 0.02f
            || (characterController != null && characterController.enabled && characterController.isGrounded);

        if (!landed) return;

        falling = false;
        if (fallStartY - origin.transform.position.y > 1.5f && InstructionPanel.Instance != null)
            InstructionPanel.Instance.Say("You let go and fell. Keep holding the ladder to climb");
    }

    private void StartClimb()
    {
        falling = false;
        climbing = true;
        if (ladderBlink != null) ladderBlink.SetBlinking(false);

        characterController = origin != null ? origin.GetComponent<CharacterController>() : null;

        MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        System.Collections.Generic.List<Behaviour> list = new System.Collections.Generic.List<Behaviour>();
        foreach (MonoBehaviour mb in all)
        {
            if (mb == null || !mb.enabled) continue;
            string n = mb.GetType().Name;
            if (n == "GravityProvider")
            {
                mb.enabled = false;
                list.Add(mb);
            }
        }
        disabledProviders = list.ToArray();
    }

    private void StopClimb()
    {
        if (!climbing) return;
        climbing = false;
        leftHeld = false;
        rightHeld = false;

        if (disabledProviders != null)
        {
            foreach (Behaviour b in disabledProviders)
                if (b != null) b.enabled = true;
        }
        disabledProviders = null;

        if (allowFall && origin != null && origin.transform.position.y - groundY > 0.5f)
        {
            falling = true;
            fallVelocity = 0f;
            fallStartY = origin.transform.position.y;
        }
    }
}