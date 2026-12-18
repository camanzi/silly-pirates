using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ship equipment that deals with enemies, fired manually: once awakened, the crew activates it and the player
/// picks its targets through the normal targeting flow (<see cref="ActivateAbilityActionSO"/> → combat FSM).
///
/// Base of the offensive hierarchy: it owns what every offensive equipment shares, the aim pivot (turned by the
/// firing commands through <see cref="EquipmentAim"/>) and the damage-type modifiers. Equipment that aims and
/// fires by itself during the ship's turn is an <see cref="AutomaticOffensiveEquipment"/>.
/// </summary>
public class OffensiveEquipment : ShipEquipment, IDMGTypeOwner, IAimable
{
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

    // The aim pivot holds the mesh and the muzzle: it is where a level's visual goes. Null when the pivot is the
    // root, which is never cleared.
    protected override Transform DefaultVisualRoot => _aimPivot;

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
}
