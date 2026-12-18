/// <summary>
/// How much a character wants a target. Compared by <see cref="BroadsideTargetPicker"/>: Primary first,
/// then Secondary, both higher-is-better; an invalid score means "this character would not shoot it".
/// </summary>
public readonly struct BroadsideScore
{
    public readonly bool IsValid;
    public readonly float Primary;
    public readonly float Secondary;

    private BroadsideScore(bool isValid, float primary, float secondary)
    {
        IsValid = isValid;
        Primary = primary;
        Secondary = secondary;
    }

    public static BroadsideScore Invalid => default;
    public static BroadsideScore Valid(float primary, float secondary = 0f) => new(true, primary, secondary);

    public override string ToString() => IsValid ? $"({Primary}, {Secondary})" : "invalid";
}

/// <summary>
/// Read-only face of a simulated target handed to <see cref="BroadsideCharacterSO.Score"/>: the state
/// predicted at the start of the shooter's wave, never the live one.
/// </summary>
public readonly struct BroadsideTargetView
{
    private readonly BroadsideSimTarget _target;

    public BroadsideTargetView(BroadsideSimTarget target) => _target = target;

    public int Id => _target.Id;
    public BroadsideTargetKind Kind => _target.Kind;
    public float CurrentHp => _target.CurrentHp;
    public float MaxHp => _target.MaxHp;
    public bool IsAlive => _target.IsAlive;
    public bool IsTurnAgent => _target.IsTurnAgent;
    public int TurnRank => _target.TurnRank;
    public EnemyRole Role => _target.Role;
    public int StableOrder => _target.StableOrder;
    public int OwnerId => _target.OwnerId;

    /// <summary>Parts: Utility evaluated at the start of the wave. 0 for a body.</summary>
    public float Utility => _target.Utility;

    /// <summary>Parts: Danger evaluated at the start of the wave. 0 for a body.</summary>
    public float Danger => _target.Danger;

    /// <summary>
    /// How much of this target the whole shot would take: min(1, ShotCount × predicted damage per shot /
    /// current HP). 0 when the shot would not hurt (damageless, immune, absorbed) or the target is already at 0 HP.
    /// </summary>
    public float Effectiveness(in BroadsideShotProfile profile)
    {
        if (_target.CurrentHp <= 0f || profile.ShotCount <= 0) return 0f;

        float perShot = PredictDamage(profile);
        if (perShot <= 0f) return 0f;

        float ratio = profile.ShotCount * perShot / _target.CurrentHp;
        return ratio > 1f ? 1f : ratio;
    }

    /// <summary>
    /// The Amount one hit of <paramref name="amount"/>/<paramref name="element"/> would deal after this
    /// target's rules. Negative = it would heal.
    /// </summary>
    public float PredictDamage(float amount, DamageType element)
        => DamagePrediction.Predict(new DamagePayload(amount, element), _target.Rules).Amount;

    /// <summary>The per-projectile damage of the profile against this target. Zero for a damageless shot.</summary>
    public float PredictDamage(in BroadsideShotProfile profile)
        => profile.DealsDamage ? PredictDamage(profile.DamagePerShot, profile.Element) : 0f;

    /// <summary>
    /// Predicted damage over raw damage for the profile (2 = weakness, 0.5 = resisted, 0 = immune,
    /// negative = absorbed). Neutral (1) for a damageless shot.
    /// </summary>
    public float PredictMultiplier(in BroadsideShotProfile profile)
        => profile.DealsDamage ? PredictDamage(profile) / profile.DamagePerShot : 1f;
}

/// <summary>Everything a character may look at besides the target itself.</summary>
public readonly struct BroadsideScoringContext
{
    /// <summary>The shot of the equipment being aimed.</summary>
    public readonly BroadsideShotProfile Profile;

    /// <summary>The simulated state at the start of the shooter's wave (read-only by contract).</summary>
    public readonly BroadsideSimState State;

    public BroadsideScoringContext(BroadsideShotProfile profile, BroadsideSimState state)
    {
        Profile = profile;
        State = state;
    }
}
