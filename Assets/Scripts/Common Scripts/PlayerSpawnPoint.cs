using System.Collections;
using System.Text;
using UnityEngine;
using Unity.XR.CoreUtils;

public class PlayerSpawnPoint : MonoBehaviour
{
    [SerializeField] private bool placeOnStart = true;
    [SerializeField] private bool useSceneRigPose = false;
    [SerializeField] private float keepPlacingForSeconds = 1.5f;
    [SerializeField] private bool respawnIfFalling = true;
    [SerializeField] private float fallDistance = 10f;
    [SerializeField] private bool logs = true;
    [SerializeField] private float rigScale = 0f;
    public enum TurnStyle { Snap, Smooth, Leave }
    [SerializeField] private TurnStyle turnStyle = TurnStyle.Snap;
    [SerializeField] private float snapAngle = 30f;
    [SerializeField] private float smoothTurnSpeed = 40f;

    [SerializeField] private Transform snapReference;
    [SerializeField] private Vector3 snapOffset = Vector3.zero;

    private readonly System.Collections.Generic.Dictionary<CharacterController, bool> controllerStates = new System.Collections.Generic.Dictionary<CharacterController, bool>();
    private XROrigin activeOrigin;
    private bool loggedPlacement;
    private Vector3 scenePosition;
    private Quaternion sceneRotation;
    private bool hasScenePose;

    private void Awake()
    {
        if (!useSceneRigPose) return;

        XROrigin[] origins = FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (XROrigin o in origins)
        {
            if (o.gameObject.scene != gameObject.scene) continue;

            scenePosition = o.transform.position;
            sceneRotation = o.transform.rotation;
            hasScenePose = true;
            if (logs) Debug.Log("PlayerSpawnPoint: using the pose of this scene's own XR Origin " + scenePosition + ".", this);
            break;
        }
    }

    private Vector3 TargetPosition => hasScenePose ? scenePosition : transform.position;
    private Vector3 TargetForward => hasScenePose ? sceneRotation * Vector3.forward : transform.forward;

    private IEnumerator Start()
    {
        if (logs) Debug.Log("PlayerSpawnPoint: started on '" + name + "' at " + transform.position + ".", this);

        XRRigUtility.ConfigureTurning((int)turnStyle, snapAngle, smoothTurnSpeed);

        if (!placeOnStart) yield break;

        float end = Time.unscaledTime + Mathf.Max(0.1f, keepPlacingForSeconds);
        int frames = 0;

        while (Time.unscaledTime < end || frames < 3)
        {
            yield return null;
            Place();
            frames++;
        }

        LogState("after placing");
        Vector3 placedAt = activeOrigin != null ? activeOrigin.transform.position : Vector3.zero;

        yield return new WaitForSecondsRealtime(2f);

        LogState("2 seconds later");
        if (activeOrigin != null && (activeOrigin.transform.position - placedAt).magnitude > 0.5f)
            Debug.LogWarning("PlayerSpawnPoint: something moved the XR Origin after it was placed (moved " + (activeOrigin.transform.position - placedAt).magnitude.ToString("F2") + " m).", this);
    }

    private void LogState(string label)
    {
        if (!logs || activeOrigin == null || activeOrigin.Camera == null) return;

        Transform rig = activeOrigin.transform;
        Transform cam = activeOrigin.Camera.transform;
        Debug.Log("PlayerSpawnPoint (" + label + "): XR Origin '" + rig.name + "' at " + rig.position
            + ", parent " + (rig.parent != null ? rig.parent.name : "none")
            + ", camera world " + cam.position
            + ", camera relative to origin " + rig.InverseTransformPoint(cam.position)
            + ", target " + TargetPosition + ".", this);
    }

    private void Update()
    {
        if (!respawnIfFalling || activeOrigin == null || activeOrigin.Camera == null) return;

        if (activeOrigin.Camera.transform.position.y < TargetPosition.y - fallDistance)
        {
            if (logs) Debug.Log("PlayerSpawnPoint: player fell below the spawn height, placing them back.", this);
            Place();
        }
    }

    public void Place()
    {
        XROrigin[] origins = FindObjectsByType<XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (origins.Length == 0)
        {
            Debug.LogWarning("PlayerSpawnPoint: no XR Origin found in any loaded scene.", this);
            return;
        }

        if (!loggedPlacement && logs)
        {
            StringBuilder list = new StringBuilder();
            foreach (XROrigin o in origins)
            {
                list.Append("[" + o.name + " | scene " + o.gameObject.scene.name + " | active " + o.gameObject.activeInHierarchy + "] ");
            }
            Debug.Log("PlayerSpawnPoint: found " + origins.Length + " XR Origin(s): " + list, this);
        }

        foreach (XROrigin origin in origins)
        {
            PlaceOne(origin);

            if (activeOrigin == null && origin.gameObject.activeInHierarchy && origin.Camera != null && origin.Camera.isActiveAndEnabled)
                activeOrigin = origin;
        }

        if (!loggedPlacement && logs)
        {
            loggedPlacement = true;
            Debug.Log("PlayerSpawnPoint: placed the XR Origin at " + TargetPosition + " facing " + TargetForward + ".", this);
        }
    }

    private void PlaceOne(XROrigin origin)
    {
        Camera cam = origin.Camera;
        if (cam == null) return;

        if (rigScale > 0.05f) origin.transform.localScale = Vector3.one * rigScale;

        XRRigUtility.UseFloorOnRealHeadset(origin);
        XRRigUtility.NormalizeHeadHeight(origin);

        CharacterController cc = origin.GetComponent<CharacterController>();
        bool ccWasEnabled = false;
        if (cc != null)
        {
            if (!controllerStates.TryGetValue(cc, out ccWasEnabled))
            {
                ccWasEnabled = cc.enabled;
                controllerStates[cc] = ccWasEnabled;
            }
        }
        if (cc != null) cc.enabled = false;

        Vector3 flatForward = TargetForward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        origin.MatchOriginUpCameraForward(Vector3.up, flatForward);

        Vector3 headOffset = cam.transform.position - origin.transform.position;
        headOffset.y = 0f;
        origin.transform.position = TargetPosition - headOffset;

        if (cc != null)
        {
            float scaledHeight = cc.height * Mathf.Abs(cc.transform.lossyScale.y);
            float scaledRadius = cc.radius * Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x), Mathf.Abs(cc.transform.lossyScale.z));
            float maxStep = (scaledHeight + scaledRadius * 2f) * 0.9f;
            if (cc.stepOffset > maxStep) cc.stepOffset = Mathf.Max(0.01f, maxStep);
            cc.enabled = ccWasEnabled;
        }
        Physics.SyncTransforms();
    }

    [ContextMenu("Snap Next To Reference")]
    private void SnapNextToReference()
    {
        if (snapReference == null) return;

        float floorY = snapReference.position.y;
        Renderer[] renderers = snapReference.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            floorY = bounds.min.y;
        }

        Vector3 p = snapReference.position + snapOffset;
        p.y = floorY;
        transform.position = p;

        Vector3 look = snapReference.position - p;
        look.y = 0f;
        if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
    }

    [ContextMenu("Snap To XR Origin")]
    private void SnapToOrigin()
    {
        XROrigin origin = FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include);
        if (origin == null) return;

        transform.position = origin.transform.position;
        transform.rotation = Quaternion.Euler(0f, origin.transform.eulerAngles.y, 0f);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.3f);
        Gizmos.DrawLine(transform.position + Vector3.up * 0.05f, transform.position + Vector3.up * 0.05f + transform.forward * 0.8f);
    }
}