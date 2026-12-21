using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Shoot With Equipment Ability", menuName = "Abilities/Equipment/Shoot With Equipment Ability")]
public class ShootWithEquipmentAbility : AbilityBase, IMultiTargetAbility, IOffensiveAbility, IBroadsideAbility
{
    [Header("Cannon ability configs")]
    [SerializeField] private int _maxTargets = 1;
    [SerializeField] private DamageTypeProjectileConfigSO _projectileConfig;
    // No cooldown here: it belongs to the equipment's level (IEquipmentCooldownSource.CooldownTurns).
    [SerializeField] private int _baseDMG;
    [SerializeField] private DamageType _baseDMGType;

    [Tooltip("Shot sound, played on the exact frame of the hit (not when the ability starts)")]
    [SerializeField] private SoundEventSO _fireSfx;

    [Tooltip("Smoke puff emitted from the cannon muzzle on the frame of the shot.")]
    [SerializeField] private VFXController _muzzleVfx;

    public int MaxTargets => _maxTargets;

    public override bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        return _selectionCtx.CurrentTargets.Count == MaxTargets;
    }

    public override bool IsValidTarget(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        return targetingData?.selectedTarget is IHealthOwner ho && ho.Health != null && ho.Health.IsAlive;
    }

    public override ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache)
        => BuildCommand(caster, _selectionCtx.CurrentTargets);

    public ICommand CreateBroadsideCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate)
        => BuildCommand(caster, targets, gate);

    // Same numbers ShootCommand lands: MaxTargets projectiles of _baseDMG, element resolved on the caster.
    public BroadsideShotProfile GetBroadsideShotProfile(IInteractableElement caster)
        => new(MaxTargets, _baseDMG, ResolveDamageElement(caster));

    private ShootCommand BuildCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate = null)
    {
        return new ShootCommand(caster, targets, _projectileConfig,
                                _baseDMG, _baseDMGType, trajectoryConfigData,
                                _fireSfx, _sfxChannel, _muzzleVfx, _vfxChannel, gate);
    }

    public override AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache)
    {
        return new AbilityPreviewData(affectedCells: new(), interactionArea: new(), freeAimTargets: _selectionCtx.CurrentTargets);
    }

    // Same rule as ShootCommand.ResolveDMGType: the real element is the one of the mounted cannon.
    public DamageType ResolveDamageElement(IInteractableElement caster)
        => DamageTypeResolver.Resolve(caster, _baseDMGType);
}
