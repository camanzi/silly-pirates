/// <summary>
/// The keyword id and display name of every <see cref="DamageType"/>: a <c>TooltipKeywordSO</c> with the same id
/// gives the damage type its color and its panel. Strings are constants, so nothing allocates.
/// </summary>
public static class DamageTypeKeywords
{
    public const string Physical = "damage_physical";
    public const string Fire = "damage_fire";
    public const string Ice = "damage_ice";
    public const string Lightning = "damage_lightning";

    public static string Id(DamageType type) => type switch
    {
        DamageType.Physical => Physical,
        DamageType.Fire => Fire,
        DamageType.Ice => Ice,
        DamageType.Lightning => Lightning,
        _ => null
    };

    public static string DisplayName(DamageType type) => type switch
    {
        DamageType.Physical => "Physical",
        DamageType.Fire => "Fire",
        DamageType.Ice => "Ice",
        DamageType.Lightning => "Lightning",
        _ => string.Empty
    };
}
