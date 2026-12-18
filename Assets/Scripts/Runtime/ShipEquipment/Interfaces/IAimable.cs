using UnityEngine;

/// <summary>
/// Equipment that turns a child pivot towards its target instead of its whole transform. The root carries the
/// collider (and so the grid footprint) and the interaction menu, which must not rotate with the barrel.
/// </summary>
public interface IAimable
{
    /// <summary>The transform that turns to aim. The equipment's own transform when none is configured.</summary>
    Transform AimPivot { get; }

    /// <summary>The pivot's rotation relative to the equipment root at rest: the root's forward is the aim reference.</summary>
    Quaternion AimOffset { get; }

    /// <summary>The pivot's local rotation at rest, restored once the equipment has fired or is put back to sleep.</summary>
    Quaternion AimRestLocalRotation { get; }
}
