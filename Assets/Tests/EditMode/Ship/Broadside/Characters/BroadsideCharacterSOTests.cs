using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// BroadsideCharacterSO's own logic: the cycle detector its OnValidate relies on (true when following Fallback
    /// from the start revisits any character, including loops that do not pass through the start) and the
    /// default target kind of base characters (Body).
    /// </summary>
    public class BroadsideCharacterSOTests : ScriptableObjectFixture
    {
        private FakeBroadsideCharacterSO NewCharacter() => NewSO<FakeBroadsideCharacterSO>();

        [Test]
        public void HasCycle_NoFallback_IsFalse()
        {
            FakeBroadsideCharacterSO a = NewCharacter();

            Assert.That(BroadsideCharacterSO.HasCycle(a), Is.False);
        }

        [Test]
        public void HasCycle_LinearChain_IsFalse()
        {
            FakeBroadsideCharacterSO a = NewCharacter();
            FakeBroadsideCharacterSO b = NewCharacter();
            FakeBroadsideCharacterSO c = NewCharacter();
            a.Fallback = b;
            b.Fallback = c;

            Assert.That(BroadsideCharacterSO.HasCycle(a), Is.False);
        }

        [Test]
        public void HasCycle_SelfLoop_IsTrue()
        {
            FakeBroadsideCharacterSO a = NewCharacter();
            a.Fallback = a;

            Assert.That(BroadsideCharacterSO.HasCycle(a), Is.True);
        }

        [Test]
        public void HasCycle_TwoLinkLoop_IsTrue()
        {
            FakeBroadsideCharacterSO a = NewCharacter();
            FakeBroadsideCharacterSO b = NewCharacter();
            a.Fallback = b;
            b.Fallback = a;

            Assert.That(BroadsideCharacterSO.HasCycle(a), Is.True);
        }

        [Test]
        public void HasCycle_LoopFurtherDownTheChain_IsTrue()
        {
            FakeBroadsideCharacterSO a = NewCharacter();
            FakeBroadsideCharacterSO b = NewCharacter();
            FakeBroadsideCharacterSO c = NewCharacter();
            FakeBroadsideCharacterSO d = NewCharacter();
            a.Fallback = b;
            b.Fallback = c;
            c.Fallback = d;
            d.Fallback = b;

            Assert.That(BroadsideCharacterSO.HasCycle(a), Is.True);
        }

        [Test]
        public void HasCycle_NullStart_IsFalse()
        {
            Assert.That(BroadsideCharacterSO.HasCycle(null), Is.False);
        }

        [Test]
        public void TargetKind_BaseCharacters_AimAtBodies()
        {
            Assert.That(NewSO<LowestHpBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Body));
            Assert.That(NewSO<ElementalWeaknessBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Body));
            Assert.That(NewSO<NextToActBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Body));
            Assert.That(NewSO<AnyTargetBroadsideCharacterSO>().TargetKind, Is.EqualTo(BroadsideTargetKind.Body));
        }
    }
}
