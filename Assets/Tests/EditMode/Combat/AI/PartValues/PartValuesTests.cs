using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Combat.AI.PartValues
{
    /// <summary>
    /// PartValueContext (PartValues.cs). Spec (its XML doc): PartHpRatio / OwnerHpRatio = current / max clamped
    /// to [0, 1], and 0 when max is not positive; OwnerTurnRank defaults to -1 (unknown).
    /// </summary>
    public class PartValuesTests
    {
        private const float Tolerance = 1e-5f;

        [TestCase(50f, 100f, 0.5f)]
        [TestCase(100f, 100f, 1f)]
        [TestCase(150f, 100f, 1f)]   // above max: clamped
        [TestCase(-5f, 100f, 0f)]    // below zero: clamped
        [TestCase(0f, 100f, 0f)]
        [TestCase(10f, 0f, 0f)]      // max 0: 0, never a division by zero
        [TestCase(10f, -5f, 0f)]     // negative max: 0
        public void PartHpRatio_Table_IsClampedCurrentOverMax(float current, float max, float expected)
        {
            var context = new PartValueContext(current, max, 1f, 1f, EnemyRole.PartyMember);

            Assert.That(context.PartHpRatio, Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(25f, 100f, 0.25f)]
        [TestCase(150f, 100f, 1f)]
        [TestCase(-5f, 100f, 0f)]
        [TestCase(10f, 0f, 0f)]
        public void OwnerHpRatio_Table_IsClampedCurrentOverMax(float current, float max, float expected)
        {
            var context = new PartValueContext(1f, 1f, current, max, EnemyRole.PartyMember);

            Assert.That(context.OwnerHpRatio, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void Constructor_NoTurnRank_DefaultsToMinusOne()
        {
            var context = new PartValueContext(1f, 1f, 1f, 1f, EnemyRole.Boss);

            Assert.That(context.OwnerTurnRank, Is.EqualTo(-1));
        }

        [Test]
        public void Constructor_PartAndOwnerNumbers_AreKeptSeparately()
        {
            var context = new PartValueContext(10f, 20f, 30f, 120f, EnemyRole.Healer, 3);

            Assert.That(context.PartHpRatio, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(context.OwnerHpRatio, Is.EqualTo(0.25f).Within(Tolerance));
            Assert.That(context.OwnerRole, Is.EqualTo(EnemyRole.Healer));
            Assert.That(context.OwnerTurnRank, Is.EqualTo(3));
        }
    }
}
