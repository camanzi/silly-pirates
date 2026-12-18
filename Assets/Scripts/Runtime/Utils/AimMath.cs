using UnityEngine;

/// <summary>Pure aiming maths, shared by the broadside aim preview and the firing commands.</summary>
public static class AimMath
{
    private const float MinSqrDistance = 1e-6f;

    /// <summary>
    /// The world rotation that faces <paramref name="to"/> from <paramref name="from"/> turning around the
    /// world Y axis only: the height difference is ignored, so equipment never tilts towards a target that
    /// sits higher or lower. Returns <paramref name="fallback"/> when the two points coincide on the XZ plane.
    /// </summary>
    public static Quaternion YawTowards(Vector3 from, Vector3 to, Quaternion fallback)
    {
        Vector3 flat = to - from;
        flat.y = 0f;
        return flat.sqrMagnitude < MinSqrDistance ? fallback : Quaternion.LookRotation(flat, Vector3.up);
    }
}
