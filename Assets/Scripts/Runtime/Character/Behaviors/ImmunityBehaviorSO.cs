using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nullifies an element's damage entirely. The twin of <see cref="ResistanceBehaviorSO"/> and
/// <see cref="VulnerabilityBehaviorSO"/>: the same constant multiplier, only at zero.
/// </summary>
[CreateAssetMenu(fileName = "ImmunityBehavior", menuName = "Combat/Health Behaviors/Immunity")]
public class ImmunityBehaviorSO : HealthBehaviorSO
{
    private const float Multiplier = 0f;

    [SerializeField] private DamageType _immuneTo;

    public DamageType ImmuneTo => _immuneTo;

    private DamageRule Rule => DamageRule.Multiply(_immuneTo, Multiplier, GetInstanceID());

    public override DamagePayload ModifyIncomingDamage(DamagePayload payload) => Rule.Apply(payload);

    public override void AppendDamageRules(List<DamageRule> rules, HealthController owner) => rules.Add(Rule);
}
