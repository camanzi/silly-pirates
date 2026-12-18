using System;
using System.Collections.Generic;

namespace SillyPirates.Tests.EditMode
{
    /// <summary>
    /// Builds the numbers the broadside simulation works on — a BroadsideSimState and its shooters — inline in
    /// the test, with no scene. Target ids are their insertion index and, unless stated, so is their
    /// StableOrder; shooter slots are their insertion index. Damage rules are added on the returned target.
    /// </summary>
    internal sealed class BroadsideSimBuilder
    {
        internal readonly BroadsideSimState State = new();
        internal readonly List<BroadsideSimShooter> Shooters = new();

        /// <param name="maxHp">0 = same as <paramref name="hp"/> (at least 1).</param>
        /// <param name="stableOrder">-1 = the target's id.</param>
        internal BroadsideSimTarget AddTarget(float hp, float maxHp = 0f, int turnRank = -1, int stableOrder = -1,
                                              BroadsideTargetKind kind = BroadsideTargetKind.Body)
        {
            int id = State.Targets.Count;
            var target = new BroadsideSimTarget
            {
                Id = id,
                Kind = kind,
                CurrentHp = hp,
                MaxHp = maxHp > 0f ? maxHp : Math.Max(hp, 1f),
                TurnRank = turnRank,
                StableOrder = stableOrder >= 0 ? stableOrder : id
            };
            State.Targets.Add(target);
            return target;
        }

        /// <summary>
        /// A part ("satellite") owned by <paramref name="owner"/> (null = no owner, OwnerId -1). Its id and
        /// StableOrder follow the same rules as <see cref="AddTarget"/>. Utility/Danger stay 0 until the
        /// simulator (or the test) evaluates <paramref name="part"/>.
        /// </summary>
        internal BroadsideSimTarget AddPart(BroadsideSimTarget owner, float hp, float maxHp = 0f,
                                            EnemyPartSO part = null, BroadsideBreakEffect breakEffect = null,
                                            int stableOrder = -1)
        {
            BroadsideSimTarget target = AddTarget(hp, maxHp, turnRank: -1, stableOrder, BroadsideTargetKind.Part);
            target.OwnerId = owner != null ? owner.Id : -1;
            target.Part = part;
            target.BreakEffect = breakEffect;
            return target;
        }

        /// <summary>An armed shooter with no choice yet (initial pick), accepting every target.</summary>
        internal BroadsideSimShooter AddShooter(int priority, BroadsideCharacterSO character, int shotCount = 1,
                                                float damagePerShot = 10f, DamageType element = DamageType.None)
        {
            var shooter = new BroadsideSimShooter
            {
                SlotIndex = Shooters.Count,
                Priority = priority,
                Character = character,
                Profile = new BroadsideShotProfile(shotCount, damagePerShot, element)
            };
            Shooters.Add(shooter);
            return shooter;
        }

        /// <summary>A break effect stated inline: the source ids it strips, whether it sends to back, the rules it appends.</summary>
        internal static BroadsideBreakEffect BreakEffect(int[] removedSourceIds, bool sendOwnerToBack, params DamageRule[] addedRules)
        {
            var effect = new BroadsideBreakEffect { SendOwnerToBack = sendOwnerToBack };
            if (removedSourceIds != null) effect.RemovedSourceIds.AddRange(removedSourceIds);
            if (addedRules != null) effect.AddedRules.AddRange(addedRules);
            return effect;
        }

        internal BroadsidePlan Simulate() => BroadsideSimulator.Simulate(State, Shooters);

        internal BroadsideScoringContext Context(BroadsideShotProfile profile) => new(profile, State);
    }

    internal static class BroadsideSimShooterTestExtensions
    {
        /// <summary>Gives the shooter a frozen choice on <paramref name="target"/>.</summary>
        internal static BroadsideSimShooter FrozenOn(this BroadsideSimShooter shooter, BroadsideSimTarget target,
                                                     BroadsideChoiceSource source = BroadsideChoiceSource.Auto)
        {
            shooter.ChoiceSource = source;
            shooter.ChoiceTargetId = target.Id;
            return shooter;
        }

        /// <summary>Restricts the targets the shooter's ability accepts.</summary>
        internal static BroadsideSimShooter Allowing(this BroadsideSimShooter shooter, params BroadsideSimTarget[] targets)
        {
            shooter.AllowedTargetIds = new List<int>();
            for (int i = 0; i < targets.Length; i++) shooter.AllowedTargetIds.Add(targets[i].Id);
            return shooter;
        }
    }
}
