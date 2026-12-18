using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ship equipment that deals with enemies. It is never fired by the crew directly: once awakened it arms
/// itself in the <see cref="BroadsideRosterSO"/> and fires during the ship's turn together with every other
/// armed equipment (see <see cref="ShipBroadsideController"/>). Its target is picked by its
/// <see cref="BroadsideCharacterSO"/> when the broadside plan is rebuilt right after it arms, and then frozen.
/// </summary>
public class OffensiveEquipment : ShipEquipment, IDMGTypeOwner, IAutoActivatedEquipment, IAimable
{
    [Header("Broadside")]
    [Tooltip("Where this equipment arms itself when awakened, to fire during the ship's turn")]
    [SerializeField] private BroadsideRosterSO _broadsideRoster;
    [Tooltip("The criterion this equipment aims its broadside with (and its fallback chain)")]
    [SerializeField] private BroadsideCharacterSO _character;

    [Header("Aiming")]
    [Tooltip("The child that turns towards the target (mesh and muzzle). Leave empty to turn the whole equipment; " +
             "a child is preferred, because the root carries the collider that defines the grid footprint.")]
    [SerializeField] private Transform _aimPivot;

    private readonly List<IDMGTypeModifier> _dmgTypeModifiers = new();

    private Quaternion _aimOffset = Quaternion.identity;
    private Quaternion _aimRestLocalRotation = Quaternion.identity;

    public Transform AimPivot => _aimPivot != null ? _aimPivot : transform;
    public Quaternion AimOffset => _aimOffset;
    public Quaternion AimRestLocalRotation => _aimRestLocalRotation;

    public DamageType EffectiveDMGType =>
        _dmgTypeModifiers.Count > 0
            ? _dmgTypeModifiers[^1].GetDMGTypeOverride()
            : DamageType.None;

    public BroadsideCharacterSO Character => _character;

    /// <summary>The ability the broadside fires: the equipment's default one.</summary>
    public AbilityBase BroadsideAbility => AbilityController != null ? AbilityController.DefaultAbility : null;

    public void AddDMGTypeModifier(IDMGTypeModifier m) => _dmgTypeModifiers.Add(m);
    public void RemoveDMGTypeModifier(IDMGTypeModifier m) => _dmgTypeModifiers.Remove(m);

    protected override void Awake()
    {
        base.Awake();

        // Captured once, while the pivot is still at rest: the aim reference is the root's forward.
        Transform pivot = AimPivot;
        _aimRestLocalRotation = pivot.localRotation;
        _aimOffset = pivot == transform ? Quaternion.identity : Quaternion.Inverse(transform.rotation) * pivot.rotation;
    }

    // The state machine is resolved in ShipEquipment.Awake, which always runs before this OnEnable.
    protected override void OnEnable()
    {
        base.OnEnable();
        if (StateMachine != null) StateMachine.OnActiveChanged += HandleActiveChanged;

        // Re-enabled while still awake: arm again, the roster lost it in OnDisable.
        if (IsAwake) Arm();
    }

    protected override void OnDisable()
    {
        if (StateMachine != null) StateMachine.OnActiveChanged -= HandleActiveChanged;
        if (_broadsideRoster != null) _broadsideRoster.Unregister(this);
        base.OnDisable();
    }

    private void HandleActiveChanged(bool isActive)
    {
        if (isActive) Arm();
        else if (_broadsideRoster != null) _broadsideRoster.Unregister(this);
    }

    // No target here: the roster change triggers the plan rebuild, which picks and freezes it.
    private void Arm()
    {
        if (_broadsideRoster != null) _broadsideRoster.Register(this);
    }
}
