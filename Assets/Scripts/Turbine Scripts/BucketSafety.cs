using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables; // XRI 3.x (Unity 6)

// Put this on the bucket (next to its Rigidbody and XR Grab Interactable).
// 1) Stops the bucket fighting with the spout pipe it sits around (this is what launches it).
// 2) Stops it being thrown when you let go, and makes it harder to tunnel through the floor.
// 3) Puts it back where it started if it ever falls out of the world or gets sent far away.
[RequireComponent(typeof(Rigidbody))]
public class BucketSafety : MonoBehaviour
{
    [Header("Stop physics fights")]
    [Tooltip("Spout pipe, drain bolt, engine supports... anything the bucket overlaps when it sits under the spout.")]
    [SerializeField] private Transform[] ignoreCollisionsWith;

    [Header("Grabbing")]
    [SerializeField] private bool disableThrowing = true;

    [Header("Respawn if lost")]
    [SerializeField] private float fallDistance = 2f;           // meters below its start height
    [SerializeField] private float maxDistanceFromStart = 10f;  // meters away from its start position

    private Rigidbody rb;
    private XRGrabInteractable grab;
    private Vector3 startPosition;
    private Quaternion startRotation;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();

        startPosition = transform.position;
        startRotation = transform.rotation;

        if (!rb.isKinematic)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.angularDamping = Mathf.Max(rb.angularDamping, 2f);

        if (grab != null && disableThrowing)
            grab.throwOnDetach = false;

        IgnoreCollisions();
    }

    private void IgnoreCollisions()
    {
        Collider[] mine = GetComponentsInChildren<Collider>(true);
        int pairs = 0;

        foreach (Transform root in ignoreCollisionsWith)
        {
            if (root == null) continue;

            foreach (Collider other in root.GetComponentsInChildren<Collider>(true))
            {
                // Never ignore trigger colliders: the socket zone is a trigger, and ignoring it
                // would make the socket reject the bucket.
                if (other == null || other.isTrigger) continue;

                foreach (Collider c in mine)
                {
                    if (c == null || c == other || c.isTrigger) continue;
                    Physics.IgnoreCollision(c, other, true);
                    pairs++;
                }
            }
        }

        Debug.Log("BucketSafety: ignoring " + pairs + " solid collider pairs (triggers and sockets are left alone).", this);
    }

    void Update()
    {
        if (rb.isKinematic) return;                    // held or snapped in the socket
        if (grab != null && grab.isSelected) return;

        bool fellOut = transform.position.y < startPosition.y - fallDistance;
        bool tooFar = Vector3.Distance(transform.position, startPosition) > maxDistanceFromStart;

        if (fellOut || tooFar) Respawn();
    }

    private void Respawn()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(startPosition, startRotation);
        Debug.Log("BucketSafety: bucket was lost, put it back at its start position.", this);
    }
}