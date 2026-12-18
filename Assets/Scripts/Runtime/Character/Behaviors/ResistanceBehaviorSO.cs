using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ResistanceBehavior", menuName = "Combat/Health Behaviors/Resistance")]
public class ResistanceBehaviorSO : HealthBehaviorSO
{
    private const float Multiplier = 0.5f;

    [SerializeField] private DamageType _resistantTo;

    private DamageRule Rule => DamageRule.Multiply(_resistantTo, Multiplier, GetInstanceID());

    public override DamagePayload ModifyIncomingDamage(DamagePayload payload) => Rule.Apply(payload);

    public override void AppendDamageRules(List<DamageRule> rules, HealthController owner) => rules.Add(Rule);
}
