using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;

public static class XRRigUtility
{
    public static bool SimulatorPresent()
    {
        MonoBehaviour[] all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (MonoBehaviour mb in all)
        {
            if (mb != null && mb.GetType().Name.Contains("Simulator")) return true;
        }
        return false;
    }

    public static bool RealHeadsetActive()
    {
        return XRSettings.isDeviceActive && !SimulatorPresent();
    }

    public static void ConfigureTurning(int style, float snapAngle, float smoothSpeed)
    {
        if (style == 2 || !RealHeadsetActive()) return;

        MonoBehaviour[] all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        MonoBehaviour snap = null;
        System.Collections.Generic.List<MonoBehaviour> continuous = new System.Collections.Generic.List<MonoBehaviour>();

        foreach (MonoBehaviour mb in all)
        {
            if (mb == null) continue;
            string n = mb.GetType().Name;
            if (n == "SnapTurnProvider") snap = mb;
            else if (n == "ContinuousTurnProvider") continuous.Add(mb);
        }

        if (style == 0)
        {
            if (snap == null) return;
            foreach (MonoBehaviour c in continuous) c.enabled = false;
            snap.enabled = true;
            SetMember(snap, "turnAmount", snapAngle);
            SetMember(snap, "debounceTime", 0.4f);
            SetMember(snap, "enableTurnAround", false);
        }
        else
        {
            if (continuous.Count == 0) return;
            if (snap != null) snap.enabled = false;
            foreach (MonoBehaviour c in continuous)
            {
                c.enabled = true;
                SetMember(c, "turnSpeed", smoothSpeed);
            }
        }
    }

    private static void SetMember(object target, string name, object value)
    {
        System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        System.Type type = target.GetType();

        System.Reflection.PropertyInfo prop = type.GetProperty(name, flags);
        if (prop != null && prop.CanWrite && prop.PropertyType == value.GetType())
        {
            prop.SetValue(target, value);
            return;
        }

        System.Reflection.FieldInfo field = type.GetField(name, flags);
        if (field != null && field.FieldType == value.GetType()) field.SetValue(target, value);
    }

    public static void UseFloorOnRealHeadset(XROrigin origin)
    {
        if (origin == null || !RealHeadsetActive()) return;
        if (origin.RequestedTrackingOriginMode != XROrigin.TrackingOriginMode.Floor)
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
    }

    public static void NormalizeHeadHeight(XROrigin origin, float maxLocalHeight = 2.5f)
    {
        if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) return;
        if (RealHeadsetActive()) return;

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