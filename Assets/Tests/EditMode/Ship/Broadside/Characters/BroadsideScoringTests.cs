using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// The read-only target view handed to characters. Spec (BroadsideScoring.cs): PredictDamage runs the target's
    /// rules; for a profile it is 0 for a damageless shot; PredictMultiplier = predicted / raw, neutral (1) for a
    /// damageless shot. BroadsideScore.Invalid is the default (not valid).
    /// </summary>
    public class BroadsideScoringTests
    {
        private const float Tolerance = 1e-4f;

        private static BroadsideTargetView ViewWith(params DamageRule[] rules)
        {
            var target = new BroadsideSimTarget { Id = 3, CurrentHp = 40f, MaxHp = 80f, TurnRank = 2, StableOrder = 1 };
            target.Rules.AddRange(rules);
            return new BroadsideTargetView(target);
        }

        [Test]
        public void View_ExposesTheTargetNumbers()
        {
            BroadsideTargetView view = ViewWith();

            Assert.That(view.Id, Is.EqualTo(3));
            Assert.That(view.CurrentHp, Is.EqualTo(40f).Within(Tolerance));
            Assert.That(view.MaxHp, Is.EqualTo(80f).Within(Tolerance));
            Assert.That(view.TurnRank, Is.EqualTo(2));
            Assert.That(view.IsTurnAgent, Is.True);
            Assert.That(view.StableOrder, Is.EqualTo(1));
            Assert.That(view.IsAlive, Is.True);
        }

        [Test]
        public void PredictDamage_AmountAndElement_RunsTheTargetRules()
        {
            BroadsideTargetView view = ViewWith(DamageRule.Multiply(DamageType.Fire, 2f));

            Assert.That(view.PredictDamage(10f, DamageType.Fire), Is.EqualTo(20f).Within(Tolerance));
            Assert.That(view.PredictDamage(10f, DamageType.Ice), Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void PredictDamage_DamagelessProfile_IsZeroEvenWithASetAmountRule()
        {
            // A SetAmount on None would turn a zero hit into a real one: the profile must not run the rules at all.
            BroadsideTargetView view = ViewWith(DamageRule.SetAmount(DamageType.None, 50f));

            float damage = view.PredictDamage(new BroadsideShotProfile(1, 0f, DamageType.None));

            Assert.That(damage, Is.EqualTo(0f).Within(Tolerance));
        }

        [TestCase(2f, 2f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(0f, 0f)]
        [TestCase(-1f, -1f)]
        public void PredictMultiplier_DamagingProfile_IsPredictedOverRaw(float ruleMultiplier, float expected)
        {
            BroadsideTargetView view = ViewWith(DamageRule.Multiply(DamageType.Lightning, ruleMultiplier));

            float multiplier = view.PredictMultiplier(new BroadsideShotProfile(2, 8f, DamageType.Lightning));

            Assert.That(multiplier, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void PredictMultiplier_DamagelessProfile_IsNeutral()
        {
            BroadsideTargetView view = ViewWith(DamageRule.Multiply(DamageType.None, 0f));

            float multiplier = view.PredictMultiplier(new BroadsideShotProfile(1, 0f, DamageType.None));

            Assert.That(multiplier, Is.EqualTo(1f).Within(Tolerance));
        }

        // ---------------------------------------------------------------- Effectiveness (T2)
        // Spec: min(1, ShotCount × predicted damage per shot / CurrentHp); 0 when the shot would not hurt or the
        // target is at 0 HP. The view built by ViewWith has 40 HP.

        [TestCase(1, 10f, 0.25f)]
        [TestCase(3, 10f, 0.75f)]   // every projectile counts
        [TestCase(5, 10f, 1f)]      // 50/40: capped
        [TestCase(0, 10f, 0f)]      // no projectile
        public void Effectiveness_PlainTarget_IsShotDamageOverHpCappedAtOne(int shots, float damage, float expected)
        {
            BroadsideTargetView view = ViewWith();

            float effectiveness = view.Effectiveness(new BroadsideShotProfile(shots, damage, DamageType.Physical));

            Assert.That(effectiveness, Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0.5f, 0.125f)]   // resisted
        [TestCase(2f, 0.5f)]       // vulnerable
        [TestCase(0f, 0f)]         // immune
        [TestCase(-1f, 0f)]        // absorbed: would heal, so 0, never negative
        public void Effectiveness_RulesOnTheElement_UsePredictedDamage(float multiplier, float expected)
        {
            BroadsideTargetView view = ViewWith(DamageRule.Multiply(DamageType.Fire, multiplier));

            float effectiveness = view.Effectiveness(new BroadsideShotProfile(1, 10f, DamageType.Fire));

            Assert.That(effectiveness, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Effectiveness_DamagelessShot_IsZero()
        {
            BroadsideTargetView view = ViewWith(DamageRule.SetAmount(DamageType.None, 50f));

            float effectiveness = view.Effectiveness(new BroadsideShotProfile(1, 0f, DamageType.None));

            Assert.That(effectiveness, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Effectiveness_TargetAtZeroHp_IsZero()
        {
            var target = new BroadsideSimTarget { CurrentHp = 0f, MaxHp = 10f };

            float effectiveness = new BroadsideTargetView(target).Effectiveness(new BroadsideShotProfile(1, 10f, DamageType.Physical));

            Assert.That(effectiveness, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void View_Part_ExposesUtilityDangerAndOwner()
        {
            var target = new BroadsideSimTarget { Kind = BroadsideTargetKind.Part, CurrentHp = 5f, OwnerId = 2, Utility = 3f, Danger = 1.5f };

            var view = new BroadsideTargetView(target);

            Assert.That(view.Kind, Is.EqualTo(BroadsideTargetKind.Part));
            Assert.That(view.OwnerId, Is.EqualTo(2));
            Assert.That(view.Utility, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(view.Danger, Is.EqualTo(1.5f).Within(Tolerance));
        }

        [Test]
        public void Invalid_Default_IsNotValid()
        {
            Assert.That(BroadsideScore.Invalid.IsValid, Is.False);
            Assert.That(default(BroadsideScore).IsValid, Is.False);
        }
    }
}
