using System.Text;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Shoot With Equipment Ability", menuName = "Abilities/Equipment/Shoot With Equipment Ability")]
public class ShootWithEquipmentAbility : AbilityBase, IOffensiveAbility, IBroadsideAbility, IDescriptionTokenSource
{
    [Header("Cannon ability configs")]
    [Tooltip("How many shots the equipment fires at its single target, each dealing Base DMG.")]
    [SerializeField, Min(1)] private int _numberOfProjectiles = 1;
    [SerializeField] private DamageTypeProjectileConfigSO _projectileConfig;
    // No cooldown here: it belongs to the equipment's level (IEquipmentCooldownSource.CooldownTurns).
    [Tooltip("Damage of EACH projectile, not of the whole volley: total = Base DMG × Number Of Projectiles.")]
    [SerializeField] private int _baseDMG;
    [SerializeField] private DamageType _baseDMGType;

    [Tooltip("Shot sound, played on the exact frame of the hit (not when the ability starts)")]
    [SerializeField] private SoundEventSO _fireSfx;

    [Tooltip("Smoke puff emitted from the cannon muzzle on the frame of the shot.")]
    [SerializeField] private VFXController _muzzleVfx;

    public int NumberOfProjectiles => _numberOfProjectiles;

    private static readonly string[] _tokenNames =
        { "damage", "projectiles", "totalDamage", "damageType", "typedDamage" };
    public IReadOnlyList<string> TokenNames => _tokenNames;

    // damage: per projectile; totalDamage: the whole volley; damageType: the resolved element as a keyword;
    // typedDamage: "1000 Fire" as one highlighted keyword, the way the ability card mockup shows it.
    public bool TryAppendToken(string token, IInteractableElement caster, StringBuilder output)
    {
        switch (token)
        {
            case "damage": output.Append(_baseDMG); return true;
            case "projectiles": output.Append(_numberOfProjectiles); return true;
            case "totalDamage": output.Append(_baseDMG * _numberOfProjectiles); return true;
            case "damageType": DescriptionFormatter.AppendDamage(output, ResolveDamageElement(caster), null); return true;
            case "typedDamage":
                DescriptionFormatter.AppendDamage(output, ResolveDamageElement(caster), _baseDMG * _numberOfProjectiles);
                return true;
            default: return false;
        }
    }

    public override bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        // The ability always has exactly one target.
        return _selectionCtx.CurrentTargets.Count == 1;
    }

    public override bool IsValidTarget(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        return targetingData?.selectedTarget is IHealthOwner ho && ho.Health != null && ho.Health.IsAlive;
    }

    // ShootCommand fires one projectile per list entry: repeat the single target once per projectile.
    public override ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache)
    {
        ITargettable target = _selectionCtx.CurrentTargets[0];
        var targets = new List<ITargettable>(_numberOfProjectiles);
        for (int i = 0; i < _numberOfProjectiles; i++)
            targets.Add(target);
        return BuildCommand(caster, targets);
    }

    public ICommand CreateBroadsideCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate)
        => BuildCommand(caster, targets, gate);

    // Same numbers ShootCommand lands: NumberOfProjectiles projectiles of _baseDMG, element resolved on the caster.
    public BroadsideShotProfile GetBroadsideShotProfile(IInteractableElement caster)
        => new(NumberOfProjectiles, _baseDMG, ResolveDamageElement(caster));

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
