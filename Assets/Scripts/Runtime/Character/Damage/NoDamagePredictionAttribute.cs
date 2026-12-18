using System;

/// <summary>
/// Marks a <see cref="HealthBehaviorSO"/> that overrides ModifyIncomingDamage without changing the damage
/// (e.g. it only records the hit), so it deliberately contributes no <see cref="DamageRule"/> to the
/// prediction. Every other override of ModifyIncomingDamage must also override AppendDamageRules: a
/// contract test enforces it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class NoDamagePredictionAttribute : Attribute
{
    public string Reason { get; }

    public NoDamagePredictionAttribute(string reason = null) => Reason = reason;
}
