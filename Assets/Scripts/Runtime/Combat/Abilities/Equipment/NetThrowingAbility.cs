using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Net Throwing Ability", menuName = "Abilities/Equipment/Net Throwing Ability")]
public class NetThrowingAbility : AbilityBase, IMultiTargetAbility, IOffensiveAbility, IBroadsideAbility
{
    [Header("Net Throwing configs")]
    [SerializeField] private int _maxTargets = 1;
    [SerializeField] private GameObject _projectilePrefab;
    [SerializeField] private int _cooldown = 2;
    [SerializeField] private SlowPassiveSO _slowPassiveSO;

    [Tooltip("Smoke puff emitted from the cannon muzzle on the frame of the shot.")]
    [SerializeField] private VFXController _muzzleVfx;

    public int MaxTargets => _maxTargets;

    public override bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        return _selectionCtx.CurrentTargets.Count == MaxTargets;
    }

    public override bool IsValidTarget(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        if (targetingData?.selectedTarget is not IHealthOwner ho || ho.Health == null || !ho.Health.IsAlive) return false;
        return targetingData.Value.selectedTarget is ITurnAgent;
    }

    public override ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache)
        => BuildCommand(caster, _selectionCtx.CurrentTargets);

    public ICommand CreateBroadsideCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate)
        => BuildCommand(caster, targets, gate);

    // Damageless: the slow it applies is not simulated, the net only picks (and keeps) its targets.
    public BroadsideShotProfile GetBroadsideShotProfile(IInteractableElement caster)
        => new(MaxTargets, 0f, DamageType.None);

    private NetThrowCommand BuildCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate = null)
    {
        return new NetThrowCommand(caster, targets, _projectilePrefab, _cooldown, _slowPassiveSO, trajectoryConfigData, _muzzleVfx, _vfxChannel, gate);
    }

    public override AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache)
    {
        return new AbilityPreviewData(affectedCells: new(), interactionArea: new(), freeAimTargets: _selectionCtx.CurrentTargets);
    }

    // Hostile but damageless: it only applies a slow, so it has no element to announce.
    public DamageType ResolveDamageElement(IInteractableElement caster) => DamageType.None;
}
