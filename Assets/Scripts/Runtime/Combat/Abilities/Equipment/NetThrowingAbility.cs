using System.Text;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The net thrower's ability: fired manually (the crew activates the equipment, the player picks the targets),
/// it never takes part in the Broadside.
/// </summary>
[CreateAssetMenu(fileName = "Net Throwing Ability", menuName = "Abilities/Equipment/Net Throwing Ability")]
public class NetThrowingAbility : AbilityBase, IMultiTargetAbility, IOffensiveAbility, IDescriptionTokenSource
{
    [Header("Net Throwing configs")]
    [SerializeField] private int _maxTargets = 1;
    [SerializeField] private GameObject _projectilePrefab;
    // No cooldown here: it belongs to the equipment's level (IEquipmentCooldownSource.CooldownTurns).
    [SerializeField] private SlowPassiveSO _slowPassiveSO;

    [Tooltip("Smoke puff emitted from the cannon muzzle on the frame of the shot.")]
    [SerializeField] private VFXController _muzzleVfx;

    public int MaxTargets => _maxTargets;

    private static readonly string[] _tokenNames = { "maxTargets" };
    public IReadOnlyList<string> TokenNames => _tokenNames;

    public bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output)
    {
        if (token != "maxTargets") return false;
        output.Append(_maxTargets);
        return true;
    }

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

    private NetThrowCommand BuildCommand(IInteractableElement caster, List<ITargettable> targets)
    {
        return new NetThrowCommand(caster, targets, _projectilePrefab, _slowPassiveSO, trajectoryConfigData, _muzzleVfx, _vfxChannel);
    }

    public override AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache)
    {
        return new AbilityPreviewData(affectedCells: new(), interactionArea: new(), freeAimTargets: _selectionCtx.CurrentTargets);
    }

    // Hostile but damageless: it only applies a slow, so it has no element to announce.
    public DamageType ResolveDamageElement(IInteractableElement caster) => DamageType.None;
}
