using UnityEngine;

/// <summary>
/// Shows the player where an armed equipment is going to fire: as soon as the broadside plan gives it a
/// target, its aim pivot turns towards that target, and it goes back to rest once it leaves the plan (it fired
/// and went on cooldown, or it was put back to sleep).
///
/// It follows the PLANNED target, not the frozen choice: when the frozen target is predicted to die in an
/// earlier wave the equipment already faces its fallback, which is the one it will actually shoot.
/// The plan is not republished while the broadside fires (the planner is suspended), so this never fights
/// the firing commands over the pivot; the return to rest comes with the rebuild that closes the broadside.
/// </summary>
[RequireComponent(typeof(AutomaticOffensiveEquipment))]
public class EquipmentTargetAimer : MonoBehaviour
{
    [Tooltip("The broadside forecast this equipment reads its target from")]
    [SerializeField] private BroadsidePlanSO _plan;
    [Tooltip("Seconds to turn towards a newly acquired target")]
    [SerializeField] [Min(0f)] private float _aimDuration = EquipmentAim.DefaultAimDuration;
    [Tooltip("Seconds to turn back to rest once the equipment leaves the broadside")]
    [SerializeField] [Min(0f)] private float _restDuration = 0.35f;

    private AutomaticOffensiveEquipment _equipment;
    private ITargettable _aimedTarget;
    private bool _isAiming;

    private void Awake() => _equipment = GetComponent<AutomaticOffensiveEquipment>();

    private void OnEnable()
    {
        if (_plan == null)
        {
            Debug.LogWarning($"[EquipmentTargetAimer] '{name}': no BroadsidePlanSO assigned, the equipment will not aim before firing.", this);
            return;
        }

        _plan.OnPlanChanged += Refresh;
        // The plan may already hold this equipment (published before this component was enabled).
        Refresh();
    }

    private void OnDisable()
    {
        if (_plan != null) _plan.OnPlanChanged -= Refresh;
        _aimedTarget = null;
        _isAiming = false;
    }

    private void Refresh()
    {
        if (_plan.TryGetShot(_equipment, out BroadsideShotPreview shot) && IsAlive(shot.Target))
        {
            if (_isAiming && ReferenceEquals(shot.Target, _aimedTarget)) return;

            // The target was already frozen: a change now means the plan predicts the frozen one dies in an
            // earlier wave, so this equipment will shoot its fallback instead.
            if (_isAiming && IsAlive(_aimedTarget))
                Debug.Log($"[Broadside] '{name}' retargeted: '{_aimedTarget.Transform.name}' -> '{shot.Target.Transform.name}' " +
                          $"(wave {shot.WaveIndex + 1}, retargeted from frozen choice: {shot.Retargeted})", this);

            _aimedTarget = shot.Target;
            _isAiming = true;
            EquipmentAim.AimAt(_equipment, shot.Target.Transform.position, _aimDuration);
            return;
        }

        if (!_isAiming) return;

        _aimedTarget = null;
        _isAiming = false;
        EquipmentAim.ReturnToRest(_equipment, _restDuration);
    }

    // A destroyed Unity object still compares non-null through the interface.
    private static bool IsAlive(ITargettable target) =>
        target != null && !(target is Object unityObject && unityObject == null) && target.Transform != null;
}
