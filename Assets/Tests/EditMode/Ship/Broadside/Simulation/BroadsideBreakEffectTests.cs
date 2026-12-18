using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Simulation
{
    /// <summary>
    /// BroadsideBreakEffect.ApplyTo. Spec (its XML doc): strip every owner rule whose SourceId is listed, append
    /// AddedRules at the end in order, and send the owner to the back only when it is a living turn agent and a
    /// state is given. Null owner = no-op. The effect is shared read-only across clones, so applying it never
    /// changes it.
    /// </summary>
    public class BroadsideBreakEffectTests
    {
        private const float Tolerance = 1e-5f;

        private static string Describe(System.Collections.Generic.List<DamageRule> rules)
        {
            var parts = new string[rules.Count];
            for (int i = 0; i < rules.Count; i++) parts[i] = $"{rules[i].Kind} {rules[i].Element} {rules[i].Value} #{rules[i].SourceId}";
            return string.Join(" | ", parts);
        }

        [Test]
        public void ApplyTo_RemovedIds_StripsThoseRulesKeepsTheOthersThenAppendsInOrder()
        {
            var owner = new BroadsideSimTarget { CurrentHp = 10f };
            owner.Rules.Add(DamageRule.Multiply(DamageType.Fire, 0.5f, 11));
            owner.Rules.Add(DamageRule.Multiply(DamageType.Physical, 0f, 99)); // the character's own immunity
            owner.Rules.Add(DamageRule.Multiply(DamageType.Ice, -1f, 12));
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(new[] { 11, 12 }, false,
                DamageRule.Multiply(DamageType.Fire, 2f, 21), DamageRule.Multiply(DamageType.Ice, 2f, 22));

            effect.ApplyTo(owner, new BroadsideSimState());

            Assert.That(Describe(owner.Rules), Is.EqualTo(
                "Multiply Physical 0 #99 | Multiply Fire 2 #21 | Multiply Ice 2 #22"));
        }

        [Test]
        public void ApplyTo_SourceIdOnSeveralRules_RemovesEveryOne()
        {
            var owner = new BroadsideSimTarget { CurrentHp = 10f };
            owner.Rules.Add(DamageRule.Multiply(DamageType.Fire, 0.5f, 7));
            owner.Rules.Add(DamageRule.SetAmount(DamageType.Ice, 3f, 7));
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(new[] { 7 }, false);

            effect.ApplyTo(owner, null);

            Assert.That(owner.Rules, Is.Empty);
        }

        [Test]
        public void ApplyTo_AppliedToTwoOwners_EffectItselfIsUnchanged()
        {
            var first = new BroadsideSimTarget { CurrentHp = 10f };
            var second = new BroadsideSimTarget { CurrentHp = 10f };
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(new[] { 1 }, false, DamageRule.Multiply(DamageType.Fire, 2f));

            effect.ApplyTo(first, null);
            effect.ApplyTo(second, null);

            Assert.That(effect.RemovedSourceIds, Is.EqualTo(new[] { 1 }));
            Assert.That(effect.AddedRules, Has.Count.EqualTo(1));
            Assert.That(second.Rules, Has.Count.EqualTo(1));
        }

        [Test]
        public void ApplyTo_NullOwner_DoesNothing()
        {
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(new[] { 1 }, true, DamageRule.Multiply(DamageType.Fire, 2f));

            Assert.DoesNotThrow(() => effect.ApplyTo(null, new BroadsideSimState()));
        }

        [Test]
        public void ApplyTo_SendToBackOnLivingTurnAgent_MovesItLast()
        {
            var sim = new BroadsideSimBuilder();
            sim.State.TurnQueueLength = 4;
            BroadsideSimTarget owner = sim.AddTarget(hp: 10f, turnRank: 0);
            BroadsideSimTarget other = sim.AddTarget(hp: 10f, turnRank: 1);
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(null, true);

            effect.ApplyTo(owner, sim.State);

            Assert.That(owner.TurnRank, Is.EqualTo(3));
            Assert.That(other.TurnRank, Is.EqualTo(0));
        }

        [Test]
        public void ApplyTo_SendToBackOnDeadOwner_LeavesTheRanksButStillChangesTheRules()
        {
            var sim = new BroadsideSimBuilder();
            sim.State.TurnQueueLength = 4;
            BroadsideSimTarget owner = sim.AddTarget(hp: 0f, maxHp: 10f, turnRank: 0);
            BroadsideSimTarget other = sim.AddTarget(hp: 10f, turnRank: 1);
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(null, true, DamageRule.Multiply(DamageType.Fire, 2f));

            effect.ApplyTo(owner, sim.State);

            Assert.That(owner.TurnRank, Is.EqualTo(0));
            Assert.That(other.TurnRank, Is.EqualTo(1));
            Assert.That(owner.Rules, Has.Count.EqualTo(1));
        }

        [Test]
        public void ApplyTo_SendToBackWithoutState_ChangesRulesOnly()
        {
            var owner = new BroadsideSimTarget { CurrentHp = 10f, TurnRank = 0 };
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(null, true, DamageRule.Multiply(DamageType.Fire, 2f));

            effect.ApplyTo(owner, null);

            Assert.That(owner.TurnRank, Is.EqualTo(0));
            Assert.That(owner.Rules[0].Value, Is.EqualTo(2f).Within(Tolerance));
        }

        [TestCase(false, false, false, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, false, false)]
        [TestCase(false, false, true, false)]
        public void IsEmpty_Table_TrueOnlyWithNothingToDo(bool removes, bool adds, bool toBack, bool expected)
        {
            var effect = new BroadsideBreakEffect { SendOwnerToBack = toBack };
            if (removes) effect.RemovedSourceIds.Add(1);
            if (adds) effect.AddedRules.Add(DamageRule.Multiply(DamageType.Fire, 2f));

            Assert.That(effect.IsEmpty, Is.EqualTo(expected));
        }
    }
}
