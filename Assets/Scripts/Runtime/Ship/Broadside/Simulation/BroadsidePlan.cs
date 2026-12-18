using System.Collections.Generic;

/// <summary>One simulated projectile hit.</summary>
public readonly struct BroadsidePlannedImpact
{
    public readonly int ShotIndex;

    /// <summary>Position of this impact in the wave's canonical order (see <see cref="BroadsideImpactOrder"/>).</summary>
    public readonly int CanonicalIndex;

    /// <summary>Predicted Amount after the target's rules (negative = heal). Zero for a damageless shot.</summary>
    public readonly float Amount;

    public readonly float TargetHpBefore;
    public readonly float TargetHpAfter;

    public BroadsidePlannedImpact(int shotIndex, int canonicalIndex, float amount, float targetHpBefore, float targetHpAfter)
    {
        ShotIndex = shotIndex;
        CanonicalIndex = canonicalIndex;
        Amount = amount;
        TargetHpBefore = targetHpBefore;
        TargetHpAfter = targetHpAfter;
    }

    /// <summary>This hit is the one that takes the target from alive to dead.</summary>
    public bool Kills => TargetHpBefore > 0f && TargetHpAfter <= 0f;
}

/// <summary>What one equipment will do during the broadside.</summary>
public sealed class BroadsidePlannedShot
{
    public readonly int SlotIndex;
    public readonly int WaveIndex;
    public readonly int PositionInWave;
    public readonly int TargetId;
    public readonly BroadsideShotProfile Profile;

    /// <summary>The frozen target is dead (or no longer legal) by this wave: shooting another one, the choice stays.</summary>
    public readonly bool Retargeted;

    /// <summary>The equipment had no choice yet: <see cref="TargetId"/> is to be frozen as its Auto choice.</summary>
    public readonly bool IsInitialPick;

    /// <summary>The choice it had going in.</summary>
    public readonly BroadsideChoiceSource ChoiceSource;

    /// <summary>The character of the chain that found the target; null when the frozen choice was kept or the chain was exhausted.</summary>
    public readonly BroadsideCharacterSO UsedCharacter;

    internal readonly List<BroadsidePlannedImpact> ImpactList = new();
    public IReadOnlyList<BroadsidePlannedImpact> Impacts => ImpactList;

    public int ShotCount => Profile.ShotCount;

    public BroadsidePlannedShot(int slotIndex, int waveIndex, int positionInWave, int targetId, BroadsideShotProfile profile,
                                bool retargeted, bool isInitialPick, BroadsideChoiceSource choiceSource,
                                BroadsideCharacterSO usedCharacter)
    {
        SlotIndex = slotIndex;
        WaveIndex = waveIndex;
        PositionInWave = positionInWave;
        TargetId = targetId;
        Profile = profile;
        Retargeted = retargeted;
        IsInitialPick = isInitialPick;
        ChoiceSource = choiceSource;
        UsedCharacter = usedCharacter;
    }

    public float TotalAmount
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < ImpactList.Count; i++) total += ImpactList[i].Amount;
            return total;
        }
    }

    public override string ToString() => $"slot {SlotIndex} → #{TargetId} wave {WaveIndex} ({Profile})" +
                                         (Retargeted ? " retargeted" : "") + (IsInitialPick ? " initial" : "");
}

public sealed class BroadsidePlannedWave
{
    public readonly int Index;
    public readonly int Priority;

    internal readonly List<BroadsidePlannedShot> ShotList = new();
    public IReadOnlyList<BroadsidePlannedShot> Shots => ShotList;

    public BroadsidePlannedWave(int index, int priority)
    {
        Index = index;
        Priority = priority;
    }
}

/// <summary>The predicted HP track of one target across the waves.</summary>
public sealed class BroadsideTargetForecast
{
    public readonly int TargetId;
    public readonly float StartHp;
    public readonly float MaxHp;

    internal readonly List<float> HpAfterWaveList = new();

    /// <summary>HP at the end of each planned wave (same index as <see cref="BroadsidePlan.Waves"/>).</summary>
    public IReadOnlyList<float> HpAfterWave => HpAfterWaveList;

    /// <summary>The wave in which it dies, -1 when it survives the broadside.</summary>
    public int PredictedDeathWave { get; internal set; } = -1;

    public BroadsideTargetForecast(int targetId, float startHp, float maxHp)
    {
        TargetId = targetId;
        StartHp = startHp;
        MaxHp = maxHp;
    }

    public float FinalHp => HpAfterWaveList.Count > 0 ? HpAfterWaveList[^1] : StartHp;
    public bool IsPredictedToDie => PredictedDeathWave >= 0;
}

/// <summary>
/// The outcome of <see cref="BroadsideSimulator.Simulate"/>: every wave with its shots and impacts, and the
/// HP track of every target. Ids and slots refer to the snapshot that produced it (see <see cref="BroadsideIdMap"/>).
/// </summary>
public sealed class BroadsidePlan
{
    public static readonly BroadsidePlan Empty = new();

    internal readonly List<BroadsidePlannedWave> WaveList = new();
    internal readonly List<BroadsideTargetForecast> ForecastList = new();
    internal readonly List<int> UnplannedSlotList = new();

    public IReadOnlyList<BroadsidePlannedWave> Waves => WaveList;
    public IReadOnlyList<BroadsideTargetForecast> Forecasts => ForecastList;

    /// <summary>Shooters left out because they had nothing to shoot: they fire nothing and stay armed.</summary>
    public IReadOnlyList<int> UnplannedSlots => UnplannedSlotList;

    public int ShotCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < WaveList.Count; i++) count += WaveList[i].ShotList.Count;
            return count;
        }
    }

    public bool TryGetShot(int slotIndex, out BroadsidePlannedShot shot)
    {
        for (int w = 0; w < WaveList.Count; w++)
        {
            List<BroadsidePlannedShot> shots = WaveList[w].ShotList;
            for (int i = 0; i < shots.Count; i++)
            {
                if (shots[i].SlotIndex != slotIndex) continue;
                shot = shots[i];
                return true;
            }
        }
        shot = null;
        return false;
    }

    /// <summary>The forecast of a target, or null when it is not in the plan's snapshot.</summary>
    public BroadsideTargetForecast FindForecast(int targetId)
    {
        for (int i = 0; i < ForecastList.Count; i++)
            if (ForecastList[i].TargetId == targetId) return ForecastList[i];
        return null;
    }
}
