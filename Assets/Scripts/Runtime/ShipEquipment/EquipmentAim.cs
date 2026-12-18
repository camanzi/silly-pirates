using PrimeTween;
using UnityEngine;

/// <summary>
/// Turns equipment towards a target and back to rest. Used both when the broadside plan assigns a target
/// (<see cref="EquipmentTargetAimer"/>) and when the equipment fires (<see cref="ShootCommand"/>,
/// <see cref="NetThrowCommand"/>), so the two always agree on where the barrel points.
/// </summary>
public static class EquipmentAim
{
    public const float DefaultAimDuration = 0.2f;

    /// <summary>
    /// Yaw-only rotation of the caster's aim pivot (or of its transform, for a caster that is not
    /// <see cref="IAimable"/>) towards <paramref name="targetPosition"/>. Any tween already running on the
    /// pivot is stopped first, so a new aim always wins over a previous one.
    /// </summary>
    public static Tween AimAt(IInteractableElement caster, Vector3 targetPosition, float duration = DefaultAimDuration)
    {
        if (caster == null || caster.Transform == null) return default;

        Transform root = caster.Transform;
        Transform pivot = root;
        Quaternion offset = Quaternion.identity;
        if (caster is IAimable aimable && aimable.AimPivot != null)
        {
            pivot = aimable.AimPivot;
            offset = aimable.AimOffset;
        }

        Tween.StopAll(onTarget: pivot);
        Quaternion facing = AimMath.YawTowards(pivot.position, targetPosition, root.rotation);
        return Tween.Rotation(pivot, facing * offset, duration);
    }

    /// <summary>Tweens the aim pivot back to its rest rotation, stopping any aim in progress.</summary>
    public static Tween ReturnToRest(IAimable aimable, float duration)
    {
        if (aimable == null || aimable.AimPivot == null) return default;

        Transform pivot = aimable.AimPivot;
        Tween.StopAll(onTarget: pivot);
        return Tween.LocalRotation(pivot, aimable.AimRestLocalRotation, duration);
    }
}
