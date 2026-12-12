using UnityEngine;
using Unity.XR.CoreUtils;

public static class XRRigUtility
{
    public static void NormalizeHeadHeight(XROrigin origin, float maxLocalHeight = 2.5f)
    {
        if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) return;

        float localY = origin.transform.InverseTransformPoint(origin.Camera.transform.position).y;
        if (localY <= maxLocalHeight && localY >= 0.2f) return;

        float standing = origin.CameraYOffset > 0.1f ? origin.CameraYOffset : 1.36f;
        float excess = localY - standing;

        Transform offset = origin.CameraFloorOffsetObject.transform;
        Vector3 p = offset.localPosition;
        p.y -= excess;
        offset.localPosition = p;
    }
}