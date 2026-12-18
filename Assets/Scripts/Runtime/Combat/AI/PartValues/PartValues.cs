/// <summary>
/// How much an enemy part is worth to the player: <see cref="Utility"/> (what the player gains by breaking it)
/// and <see cref="Danger"/> (how much harm it does while it works). Computed by <see cref="EnemyPartSO.Evaluate"/>.
/// </summary>
public readonly struct PartValues
{
    public readonly float Utility;
    public readonly float Danger;

    public PartValues(float utility, float danger)
    {
        Utility = utility;
        Danger = danger;
    }

    public override string ToString() => $"(U {Utility}, D {Danger})";
}

/// <summary>
/// What a part value is evaluated from: plain numbers describing the part and its owner, taken from the
/// simulated state (the broadside recomputes them every wave from the predicted HP). Never a live object,
/// so <see cref="EnemyPartSO.Evaluate"/> and the <see cref="PartValueModifierSO"/>s stay pure.
/// </summary>
public readonly struct PartValueContext
{
    public readonly float PartCurrentHp;
    public readonly float PartMaxHp;
    public readonly float OwnerCurrentHp;
    public readonly float OwnerMaxHp;
    public readonly EnemyRole OwnerRole;

    /// <summary>Owner's index in the turn queue (0 = acting now), -1 when unknown.</summary>
    public readonly int OwnerTurnRank;

    public PartValueContext(float partCurrentHp, float partMaxHp, float ownerCurrentHp, float ownerMaxHp,
                            EnemyRole ownerRole, int ownerTurnRank = -1)
    {
        PartCurrentHp = partCurrentHp;
        PartMaxHp = partMaxHp;
        OwnerCurrentHp = ownerCurrentHp;
        OwnerMaxHp = ownerMaxHp;
        OwnerRole = ownerRole;
        OwnerTurnRank = ownerTurnRank;
    }

    /// <summary>Part HP over max HP, clamped to [0, 1]; 0 when the max is not positive.</summary>
    public float PartHpRatio => Ratio(PartCurrentHp, PartMaxHp);

    /// <summary>Owner HP over max HP, clamped to [0, 1]; 0 when the max is not positive.</summary>
    public float OwnerHpRatio => Ratio(OwnerCurrentHp, OwnerMaxHp);

    private static float Ratio(float current, float max)
    {
        if (max <= 0f) return 0f;
        float ratio = current / max;
        return ratio < 0f ? 0f : ratio > 1f ? 1f : ratio;
    }
}
