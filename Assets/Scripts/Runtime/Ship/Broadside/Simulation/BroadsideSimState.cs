using System.Collections.Generic;

/// <summary>What a broadside target is: an enemy body (turn agent) or one of its parts ("satellites", T2).</summary>
public enum BroadsideTargetKind { Body, Part }

/// <summary>
/// One possible broadside target as the simulation sees it: plain numbers and the damage rules it had when
/// the snapshot was taken. Mutable on purpose: the simulator works on a clone and lowers its HP wave by wave.
/// </summary>
public sealed class BroadsideSimTarget
{
    public int Id;
    public BroadsideTargetKind Kind;
    public float CurrentHp;
    public float MaxHp;

    /// <summary>Deterministic tie-break rank (0 first), computed by the snapshot from the positions.</summary>
    public int StableOrder;

    /// <summary>Index in the turn queue (0 = acting now), -1 when the target is not a turn agent.</summary>
    public int TurnRank = -1;

    public EnemyRole Role;

    /// <summary>Id of the body owning this target (parts), -1 for a body.</summary>
    public int OwnerId = -1;

    /// <summary>The incoming-damage pipeline, in order (see <see cref="DamagePrediction"/>).</summary>
    public readonly List<DamageRule> Rules = new();

    /// <summary>Parts: the part's data (worth evaluation). Null for a body.</summary>
    public EnemyPartSO Part;

    /// <summary>Parts: what breaking it does to the owner, applied by the simulator on the killing impact. Null when nothing. Shared, read-only.</summary>
    public BroadsideBreakEffect BreakEffect;

    /// <summary>Parts: Utility evaluated on the state at the start of the current wave (see <see cref="BroadsideSimulator.RefreshPartValues"/>).</summary>
    public float Utility;

    /// <summary>Parts: Danger evaluated on the state at the start of the current wave.</summary>
    public float Danger;

    public bool IsAlive => CurrentHp > 0f;
    public bool IsTurnAgent => TurnRank >= 0;

    public BroadsideSimTarget Clone()
    {
        var copy = new BroadsideSimTarget
        {
            Id = Id,
            Kind = Kind,
            CurrentHp = CurrentHp,
            MaxHp = MaxHp,
            StableOrder = StableOrder,
            TurnRank = TurnRank,
            Role = Role,
            OwnerId = OwnerId,
            Part = Part,
            BreakEffect = BreakEffect,
            Utility = Utility,
            Danger = Danger
        };
        copy.Rules.AddRange(Rules);
        return copy;
    }

    public override string ToString() => $"#{Id} {Kind} {CurrentHp}/{MaxHp}";
}

/// <summary>The whole battlefield as the broadside simulation sees it. Lists only, never dictionaries: iteration order is part of determinism.</summary>
public sealed class BroadsideSimState
{
    public readonly List<BroadsideSimTarget> Targets = new();

    /// <summary>
    /// Length of the whole turn queue (players and ship included) at snapshot time; 0 when unknown. Used by
    /// <see cref="SendToBack"/> to give the last rank.
    /// </summary>
    public int TurnQueueLength;

    public BroadsideSimState Clone()
    {
        var copy = new BroadsideSimState { TurnQueueLength = TurnQueueLength };
        for (int i = 0; i < Targets.Count; i++) copy.Targets.Add(Targets[i].Clone());
        return copy;
    }

    /// <summary>The target with that id, or null.</summary>
    public BroadsideSimTarget Find(int id)
    {
        for (int i = 0; i < Targets.Count; i++)
            if (Targets[i].Id == id) return Targets[i];
        return null;
    }

    /// <summary>
    /// The owner of a part, or null for a body / an unknown owner.
    /// </summary>
    public BroadsideSimTarget FindOwner(BroadsideSimTarget part)
        => part != null && part.OwnerId >= 0 ? Find(part.OwnerId) : null;

    /// <summary>
    /// Mirrors <c>TurnOrderDataSO.SendToBack</c> on the ranks: the agent behind it move up by one and it takes
    /// the last rank (<see cref="TurnQueueLength"/> − 1, or the highest known rank when the length is unknown).
    /// No effect on a target that is not a turn agent.
    /// </summary>
    public void SendToBack(BroadsideSimTarget agent)
    {
        if (agent == null || agent.TurnRank < 0) return;

        int old = agent.TurnRank;
        int last = TurnQueueLength - 1;
        for (int i = 0; i < Targets.Count; i++)
            if (Targets[i].TurnRank > last) last = Targets[i].TurnRank;

        for (int i = 0; i < Targets.Count; i++)
        {
            BroadsideSimTarget other = Targets[i];
            if (other != agent && other.TurnRank > old) other.TurnRank--;
        }

        agent.TurnRank = last;
    }
}
