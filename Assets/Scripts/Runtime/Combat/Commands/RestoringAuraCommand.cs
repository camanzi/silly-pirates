using UnityEngine;

public class RestoringAuraCommand : ICommand
{
    private readonly IInteractableElement _caster;
    private readonly GridCharacter _target;
    private readonly float _reviveHpPercentage;

    public RestoringAuraCommand(IInteractableElement caster, GridCharacter target, float reviveHpPercentage)
    {
        _caster = caster;
        _target = target;
        _reviveHpPercentage = reviveHpPercentage;
    }

    public async Awaitable ExecuteAsync()
    {
        // The cooldown is the one of the caster's current level.
        EquipmentCooldownUtils.ConsumeAndStartCooldown(_caster);

        _target.Health.Revive(_target.Health.MaxHp * _reviveHpPercentage);

        await Awaitable.NextFrameAsync();
    }

    public void Undo()
    {
        if (_target.Health.IsAlive)
            _target.Health.TakeDamage(new DamagePayload(_target.Health.CurrentHp));
    }
}
