public enum DamageRuleKind { Multiply, SetAmount }

/// <summary>
/// One step of the incoming-damage pipeline, described as data instead of code: "damage of element X is
/// multiplied by V" or "damage of element X becomes exactly V".
///
/// It is the single source of truth for the element-based behaviors: <see cref="HealthBehaviorSO.ModifyIncomingDamage"/>
/// applies it on the live hit, and <see cref="HealthBehaviorSO.AppendDamageRules"/> hands the very same rule
/// to <see cref="DamagePrediction"/>, so a simulated hit can never disagree with a real one.
///
/// The element filter is an exact match, None included: this mirrors the behaviors it replaces, where a
/// rule authored on None also catches untyped payloads.
/// </summary>
public readonly struct DamageRule
{
    public readonly DamageRuleKind Kind;
    public readonly DamageType Element;
    public readonly float Value;

    /// <summary>
    /// Who contributed the rule (the instance id of the behavior). Lets a simulation strip the rules of a
    /// given source, e.g. the resistances granted by a shield that breaks mid-broadside.
    /// </summary>
    public readonly int SourceId;

    public DamageRule(DamageRuleKind kind, DamageType element, float value, int sourceId = 0)
    {
        Kind = kind;
        Element = element;
        Value = value;
        SourceId = sourceId;
    }

    public static DamageRule Multiply(DamageType element, float multiplier, int sourceId = 0)
        => new(DamageRuleKind.Multiply, element, multiplier, sourceId);

    public static DamageRule SetAmount(DamageType element, float amount, int sourceId = 0)
        => new(DamageRuleKind.SetAmount, element, amount, sourceId);

    public bool AppliesTo(DamageType type) => type == Element;

    public DamagePayload Apply(DamagePayload payload)
    {
        if (!AppliesTo(payload.Type)) return payload;

        switch (Kind)
        {
            case DamageRuleKind.Multiply:  payload.Amount *= Value; break;
            case DamageRuleKind.SetAmount: payload.Amount = Value;  break;
        }
        return payload;
    }

    public override string ToString() => $"{Kind} {Element} {Value} (source {SourceId})";
}
