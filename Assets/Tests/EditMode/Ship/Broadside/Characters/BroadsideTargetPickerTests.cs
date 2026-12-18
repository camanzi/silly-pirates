using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Characters
{
    /// <summary>
    /// BroadsideTargetPicker, from its XML doc and the plan (1.3): dead candidates and candidates of another kind
    /// are ignored; best = Primary↓ → Secondary↓ → StableOrder↑; the fallback chain is walked until a character
    /// finds a valid target; a loop or MaxChainDepth stops the walk; an exhausted chain (or no character) shoots the
    /// living candidate with the lowest StableOrder, logs a warning and reports no used character; false only when
    /// nothing is alive.
    /// Characters are FakeBroadsideCharacterSO with inline scores, so only the picker's rules are under test.
    /// </summary>
    public class BroadsideTargetPickerTests : ScriptableObjectFixture
    {
        private static readonly Regex ExhaustedWarning = new Regex("found no valid target");
        private static readonly BroadsideShotProfile Cannon = new(1, 10f, DamageType.Physical);

        private BroadsideSimBuilder _sim;

        [SetUp]
        public void SetUp() => _sim = new BroadsideSimBuilder();

        private FakeBroadsideCharacterSO Character(System.Func<BroadsideTargetView, BroadsideScore> score = null)
        {
            FakeBroadsideCharacterSO character = NewSO<FakeBroadsideCharacterSO>();
            if (score != null) character.ScoreFunc = (view, _) => score(view);
            return character;
        }

        private bool Pick(BroadsideCharacterSO character, out int targetId, out BroadsideCharacterSO used) =>
            BroadsideTargetPicker.TryPick(character, _sim.State.Targets, _sim.Context(Cannon), out targetId, out used);

        // ---------------------------------------------------------------- Degenerate input

        [Test]
        public void TryPick_NullCandidates_ReturnsFalse()
        {
            FakeBroadsideCharacterSO any = Character(_ => BroadsideScore.Valid(0f));

            bool picked = BroadsideTargetPicker.TryPick(any, null, _sim.Context(Cannon), out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.False);
            Assert.That(id, Is.EqualTo(-1));
            Assert.That(used, Is.Null);
        }

        [Test]
        public void TryPick_EmptyCandidates_ReturnsFalse()
        {
            bool picked = Pick(Character(_ => BroadsideScore.Valid(0f)), out int id, out _);

            Assert.That(picked, Is.False);
            Assert.That(id, Is.EqualTo(-1));
        }

        [Test]
        public void TryPick_AllCandidatesDead_ReturnsFalseWithoutWarning()
        {
            _sim.AddTarget(hp: 0f, maxHp: 10f);
            _sim.AddTarget(hp: 0f, maxHp: 10f);

            bool picked = Pick(Character(), out int id, out _);

            Assert.That(picked, Is.False);
            Assert.That(id, Is.EqualTo(-1));
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------------------------------------------------------- Best candidate

        [Test]
        public void TryPick_DifferentPrimary_HighestPrimaryWins()
        {
            _sim.AddTarget(hp: 10f);
            BroadsideSimTarget best = _sim.AddTarget(hp: 30f);
            _sim.AddTarget(hp: 20f);
            FakeBroadsideCharacterSO byHp = Character(v => BroadsideScore.Valid(v.CurrentHp));

            Pick(byHp, out int id, out BroadsideCharacterSO used);

            Assert.That(id, Is.EqualTo(best.Id));
            Assert.That(used, Is.SameAs(byHp));
        }

        [Test]
        public void TryPick_EqualPrimary_HighestSecondaryWins()
        {
            _sim.AddTarget(hp: 10f, maxHp: 50f);
            BroadsideSimTarget best = _sim.AddTarget(hp: 10f, maxHp: 90f);
            _sim.AddTarget(hp: 10f, maxHp: 70f);
            FakeBroadsideCharacterSO character = Character(v => BroadsideScore.Valid(1f, v.MaxHp));

            Pick(character, out int id, out _);

            Assert.That(id, Is.EqualTo(best.Id));
        }

        [Test]
        public void TryPick_FullTie_LowestStableOrderWinsWhateverTheListOrder()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 5);
            BroadsideSimTarget best = _sim.AddTarget(hp: 10f, stableOrder: 1);
            _sim.AddTarget(hp: 10f, stableOrder: 3);

            Pick(Character(_ => BroadsideScore.Valid(1f, 1f)), out int id, out _);

            Assert.That(id, Is.EqualTo(best.Id));
        }

        [Test]
        public void TryPick_DeadCandidateWithBestScore_IsIgnored()
        {
            _sim.AddTarget(hp: 0f, maxHp: 1000f);
            BroadsideSimTarget alive = _sim.AddTarget(hp: 5f);
            FakeBroadsideCharacterSO byMaxHp = Character(v => BroadsideScore.Valid(v.MaxHp));

            Pick(byMaxHp, out int id, out _);

            Assert.That(id, Is.EqualTo(alive.Id));
        }

        [Test]
        public void TryPick_CandidateOfAnotherKind_IsNeverScored()
        {
            _sim.AddTarget(hp: 10f, kind: BroadsideTargetKind.Part);
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f);
            var scoredIds = new List<int>();
            FakeBroadsideCharacterSO bodies = Character(v => { scoredIds.Add(v.Id); return BroadsideScore.Valid(0f); });

            Pick(bodies, out int id, out _);

            Assert.That(id, Is.EqualTo(body.Id));
            Assert.That(scoredIds, Is.EqualTo(new[] { body.Id }));
        }

        [Test]
        public void TryPick_InvalidScores_AreSkipped()
        {
            _sim.AddTarget(hp: 100f);
            BroadsideSimTarget onlyValid = _sim.AddTarget(hp: 1f);
            FakeBroadsideCharacterSO character =
                Character(v => v.CurrentHp < 50f ? BroadsideScore.Valid(0f) : BroadsideScore.Invalid);

            Pick(character, out int id, out _);

            Assert.That(id, Is.EqualTo(onlyValid.Id));
        }

        // ---------------------------------------------------------------- Fallback chain

        [Test]
        public void TryPick_FirstCharacterFindsNothing_FallbackPicksAndIsReported()
        {
            BroadsideSimTarget target = _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO picky = Character();
            FakeBroadsideCharacterSO fallback = Character(_ => BroadsideScore.Valid(0f));
            picky.Fallback = fallback;

            bool picked = Pick(picky, out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(target.Id));
            Assert.That(used, Is.SameAs(fallback));
        }

        [Test]
        public void TryPick_FirstCharacterFindsATarget_FallbackIsNeverConsulted()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO first = Character(_ => BroadsideScore.Valid(0f));
            FakeBroadsideCharacterSO fallback = Character(_ => BroadsideScore.Valid(0f));
            first.Fallback = fallback;

            Pick(first, out _, out BroadsideCharacterSO used);

            Assert.That(used, Is.SameAs(first));
            Assert.That(fallback.ScoreCalls, Is.EqualTo(0));
        }

        [Test]
        public void TryPick_ChainCrossesTargetKinds_PartCharacterFallsBackToBodies()
        {
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO parts = Character(_ => BroadsideScore.Valid(0f));
            parts.Kind = BroadsideTargetKind.Part;
            FakeBroadsideCharacterSO bodies = Character(_ => BroadsideScore.Valid(0f));
            parts.Fallback = bodies;

            Pick(parts, out int id, out BroadsideCharacterSO used);

            Assert.That(id, Is.EqualTo(body.Id));
            Assert.That(used, Is.SameAs(bodies));
        }

        [Test]
        public void TryPick_ChainExhausted_ShootsLowestStableOrderAndWarns()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 2);
            BroadsideSimTarget first = _sim.AddTarget(hp: 10f, stableOrder: 0);
            _sim.AddTarget(hp: 10f, stableOrder: 1);
            FakeBroadsideCharacterSO picky = Character();
            picky.Fallback = Character();
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            bool picked = Pick(picky, out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(first.Id));
            Assert.That(used, Is.Null);
        }

        [Test]
        public void TryPick_ChainExhausted_DeadTargetWithLowerStableOrderIsSkipped()
        {
            _sim.AddTarget(hp: 0f, maxHp: 10f, stableOrder: 0);
            BroadsideSimTarget alive = _sim.AddTarget(hp: 10f, stableOrder: 1);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(Character(), out int id, out _);

            Assert.That(id, Is.EqualTo(alive.Id));
        }

        [Test]
        public void TryPick_NullCharacter_ShootsLowestStableOrderAndWarns()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 1);
            BroadsideSimTarget first = _sim.AddTarget(hp: 10f, stableOrder: 0);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            bool picked = Pick(null, out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(first.Id));
            Assert.That(used, Is.Null);
        }

        [Test]
        public void TryPick_TwoLinkCycle_EachCharacterIsConsultedOnceThenStableFallback()
        {
            _sim.AddTarget(hp: 10f);
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO a = Character();
            FakeBroadsideCharacterSO b = Character();
            a.Fallback = b;
            b.Fallback = a;
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            bool picked = Pick(a, out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(0));
            Assert.That(used, Is.Null);
            Assert.That(a.ScoreCalls, Is.EqualTo(2), "a scored once per candidate");
            Assert.That(b.ScoreCalls, Is.EqualTo(2), "b scored once per candidate");
        }

        [Test]
        public void TryPick_SelfCycle_IsConsultedOnce()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO self = Character();
            self.Fallback = self;
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(self, out _, out _);

            Assert.That(self.ScoreCalls, Is.EqualTo(1));
        }

        [Test]
        public void TryPick_CycleNotThroughTheStart_StopsAtTheLoop()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO start = Character();
            FakeBroadsideCharacterSO b = Character();
            FakeBroadsideCharacterSO c = Character();
            start.Fallback = b;
            b.Fallback = c;
            c.Fallback = b;
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(start, out _, out _);

            Assert.That(start.ScoreCalls, Is.EqualTo(1));
            Assert.That(b.ScoreCalls, Is.EqualTo(1));
            Assert.That(c.ScoreCalls, Is.EqualTo(1));
        }

        // ---------------------------------------------------------------- Exhausted chain: kind of the fallback (T2)
        // Spec (TryPick doc + plan "Fix"): the final fallback prefers the starting character's kind, then bodies
        // (Body when the character is null); a body character never falls back on a part.

        private FakeBroadsideCharacterSO PartCharacter()
        {
            FakeBroadsideCharacterSO character = Character();
            character.Kind = BroadsideTargetKind.Part;
            return character;
        }

        [Test]
        public void TryPick_BodyCharacterExhausted_SkipsAPartWithLowerStableOrder()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 0, kind: BroadsideTargetKind.Part);
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f, stableOrder: 1);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(Character(), out int id, out _);

            Assert.That(id, Is.EqualTo(body.Id));
        }

        [Test]
        public void TryPick_BodyCharacterExhaustedOnlyPartsAlive_ReturnsFalseWithoutWarning()
        {
            _sim.AddTarget(hp: 10f, kind: BroadsideTargetKind.Part);
            _sim.AddTarget(hp: 0f, maxHp: 10f);

            bool picked = Pick(Character(), out int id, out BroadsideCharacterSO used);

            Assert.That(picked, Is.False);
            Assert.That(id, Is.EqualTo(-1));
            Assert.That(used, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TryPick_NullCharacterOnlyPartsAlive_ReturnsFalse()
        {
            _sim.AddTarget(hp: 10f, kind: BroadsideTargetKind.Part);

            bool picked = Pick(null, out _, out _);

            Assert.That(picked, Is.False);
        }

        [Test]
        public void TryPick_PartCharacterExhausted_PrefersAPartOverABodyWithLowerStableOrder()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 0);
            BroadsideSimTarget part = _sim.AddTarget(hp: 10f, stableOrder: 2, kind: BroadsideTargetKind.Part);
            _sim.AddTarget(hp: 10f, stableOrder: 3, kind: BroadsideTargetKind.Part);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(PartCharacter(), out int id, out BroadsideCharacterSO used);

            Assert.That(id, Is.EqualTo(part.Id));
            Assert.That(used, Is.Null);
        }

        [Test]
        public void TryPick_PartCharacterExhaustedNoLivingPart_FallsBackOnABody()
        {
            _sim.AddTarget(hp: 0f, maxHp: 10f, stableOrder: 0, kind: BroadsideTargetKind.Part);
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f, stableOrder: 1);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            bool picked = Pick(PartCharacter(), out int id, out _);

            Assert.That(picked, Is.True);
            Assert.That(id, Is.EqualTo(body.Id));
        }

        [Test]
        public void TryPick_BodyChainEndingOnAPartCharacter_FallsBackOnTheStartingKind()
        {
            // The chain crosses kinds but the final fallback reads the STARTING character's kind (Body).
            _sim.AddTarget(hp: 10f, stableOrder: 0, kind: BroadsideTargetKind.Part);
            BroadsideSimTarget body = _sim.AddTarget(hp: 10f, stableOrder: 1);
            FakeBroadsideCharacterSO bodies = Character();
            bodies.Fallback = PartCharacter();
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(bodies, out int id, out _);

            Assert.That(id, Is.EqualTo(body.Id));
        }

        [Test]
        public void FirstAliveInStableOrder_MixedKinds_FiltersByKind()
        {
            _sim.AddTarget(hp: 10f, stableOrder: 0);
            _sim.AddTarget(hp: 0f, maxHp: 10f, stableOrder: 1, kind: BroadsideTargetKind.Part);
            BroadsideSimTarget part = _sim.AddTarget(hp: 10f, stableOrder: 3, kind: BroadsideTargetKind.Part);
            _sim.AddTarget(hp: 10f, stableOrder: 4, kind: BroadsideTargetKind.Part);

            BroadsideSimTarget first = BroadsideTargetPicker.FirstAliveInStableOrder(_sim.State.Targets, BroadsideTargetKind.Part);

            Assert.That(first, Is.SameAs(part));
        }

        [Test]
        public void FirstAliveInStableOrder_NoneOfThatKind_ReturnsNull()
        {
            _sim.AddTarget(hp: 10f);

            BroadsideSimTarget first = BroadsideTargetPicker.FirstAliveInStableOrder(_sim.State.Targets, BroadsideTargetKind.Part);

            Assert.That(first, Is.Null);
        }

        private FakeBroadsideCharacterSO Chain(int length, int validAt)
        {
            var links = new List<FakeBroadsideCharacterSO>();
            for (int i = 0; i < length; i++)
                links.Add(i == validAt ? Character(_ => BroadsideScore.Valid(0f)) : Character());
            for (int i = 0; i < length - 1; i++) links[i].Fallback = links[i + 1];
            return links[0];
        }

        [Test]
        public void TryPick_ValidLinkAtLastAllowedDepth_IsReached()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO start = Chain(BroadsideTargetPicker.MaxChainDepth + 2, validAt: BroadsideTargetPicker.MaxChainDepth - 1);

            Pick(start, out _, out BroadsideCharacterSO used);

            Assert.That(used, Is.Not.Null);
        }

        [Test]
        public void TryPick_ValidLinkBeyondMaxChainDepth_IsNotReached()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO start = Chain(BroadsideTargetPicker.MaxChainDepth + 2, validAt: BroadsideTargetPicker.MaxChainDepth);
            LogAssert.Expect(LogType.Warning, ExhaustedWarning);

            Pick(start, out _, out BroadsideCharacterSO used);

            Assert.That(used, Is.Null);
        }

        // ---------------------------------------------------------------- TryPickWith

        [Test]
        public void TryPickWith_IgnoresFallback()
        {
            _sim.AddTarget(hp: 10f);
            FakeBroadsideCharacterSO picky = Character();
            picky.Fallback = Character(_ => BroadsideScore.Valid(0f));

            bool picked = BroadsideTargetPicker.TryPickWith(picky, _sim.State.Targets, _sim.Context(Cannon), out int id);

            Assert.That(picked, Is.False);
            Assert.That(id, Is.EqualTo(-1));
        }

        [Test]
        public void TryPickWith_NullCharacter_ReturnsFalse()
        {
            _sim.AddTarget(hp: 10f);

            bool picked = BroadsideTargetPicker.TryPickWith(null, _sim.State.Targets, _sim.Context(Cannon), out _);

            Assert.That(picked, Is.False);
        }

        // ---------------------------------------------------------------- IsBetter

        [TestCase(2f, 0f, 5, 1f, 0f, 0, true)]   // higher Primary beats lower StableOrder
        [TestCase(1f, 0f, 0, 2f, 0f, 5, false)]
        [TestCase(1f, 3f, 5, 1f, 2f, 0, true)]   // equal Primary: higher Secondary
        [TestCase(1f, 2f, 0, 1f, 3f, 5, false)]
        [TestCase(1f, 1f, 0, 1f, 1f, 1, true)]   // full tie: lower StableOrder
        [TestCase(1f, 1f, 1, 1f, 1f, 0, false)]
        [TestCase(1f, 1f, 1, 1f, 1f, 1, false)]  // identical: not better
        public void IsBetter_Table_PrimaryThenSecondaryThenStableOrder(float p, float s, int order, float otherP, float otherS, int otherOrder, bool expected)
        {
            bool result = BroadsideTargetPicker.IsBetter(BroadsideScore.Valid(p, s), order, BroadsideScore.Valid(otherP, otherS), otherOrder);

            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
