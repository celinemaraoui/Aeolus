using System.Collections;
using UnityEngine;
using Unity.XR.CoreUtils;

public class BoatPlayerSpawn : MonoBehaviour
{
    [SerializeField] private Transform deckSpawnPoint;
    [SerializeField] private Transform boat;
    [SerializeField] private bool followBoat = true;
    [SerializeField] private bool disableCharacterControllerOnBoat = true;
    [SerializeField] private Behaviour[] disableWhileOnBoat;

    private XROrigin origin;
    private Vector3 localOffset;
    private Vector3 lastRigPosition;
    private float lastBoatYaw;
    private bool following;

    private IEnumerator Start()
    {
        yield return null;
        AnchorPlayerToBoat();
    }

    public void AnchorPlayerToBoat()
    {
        if (origin == null) origin = FindFirstObjectByType<XROrigin>();

        if (boat == null)
        {
            BoatCutsceneController cutscene = FindFirstObjectByType<BoatCutsceneController>();
            if (cutscene != null) boat = cutscene.transform;
        }

        if (origin == null || deckSpawnPoint == null) return;

        Camera cam = origin.Camera;
        if (cam == null) return;

        Rigidbody rb = origin.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        XRRigUtility.NormalizeHeadHeight(origin);

        CharacterController cc = origin.GetComponent<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;

        if (origin.transform.parent != null) origin.transform.SetParent(null, true);
        origin.transform.localScale = Vector3.one;

        Vector3 forward = Vector3.ProjectOnPlane(deckSpawnPoint.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        origin.MatchOriginUpCameraForward(Vector3.up, forward.normalized);

        Vector3 headOffset = cam.transform.position - origin.transform.position;
        headOffset.y = 0f;
        origin.transform.position = deckSpawnPoint.position - headOffset;

        if (cc != null) cc.enabled = ccWasEnabled && !disableCharacterControllerOnBoat;

        if (disableWhileOnBoat != null)
        {
            foreach (Behaviour behaviour in disableWhileOnBoat)
            {
                if (behaviour != null) behaviour.enabled = false;
            }
        }

        Physics.SyncTransforms();

        if (boat != null)
        {
            localOffset = boat.InverseTransformPoint(origin.transform.position);
            lastRigPosition = origin.transform.position;
            lastBoatYaw = BoatYaw();
            following = followBoat;
        }
    }

    private void LateUpdate()
    {
        if (!following || origin == null || boat == null) return;

        Transform rig = origin.transform;

        Vector3 moved = rig.position - lastRigPosition;
        moved.y = 0f;
        localOffset += boat.InverseTransformVector(moved);

        float yaw = BoatYaw();
        Quaternion yawDelta = Quaternion.Euler(0f, Mathf.DeltaAngle(lastBoatYaw, yaw), 0f);
        rig.rotation = yawDelta * rig.rotation;

        Vector3 target = boat.TransformPoint(localOffset);
        rig.position = target;

        lastRigPosition = target;
        lastBoatYaw = yaw;
    }

    private float BoatYaw()
    {
        Vector3 flat = Vector3.ProjectOnPlane(boat.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) return lastBoatYaw;
        return Quaternion.LookRotation(flat.normalized, Vector3.up).eulerAngles.y;
    }
}