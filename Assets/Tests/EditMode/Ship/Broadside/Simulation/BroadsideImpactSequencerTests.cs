using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Simulation
{
    /// <summary>
    /// BroadsideImpactSequencer. Spec (XML doc): effects run in BroadsideImpactOrder whatever order they are
    /// submitted in; an effect runs as soon as every earlier impact has run or been skipped; Skip / SkipRemaining
    /// stop waiting; FlushRemaining runs every held effect in canonical order and completes the wave; an impact
    /// outside the expected set or submitted twice runs at once with a warning; a throwing effect is logged
    /// (LogException) and does not block the rest; a submit from inside an effect is picked up in order.
    ///
    /// Every effect appends its own label to a log, so the assertions read as the order the hits landed in.
    /// </summary>
    public class BroadsideImpactSequencerTests
    {
        private static readonly Regex UnexpectedWarning = new Regex("Unexpected impact");

        private List<string> _log;

        [SetUp]
        public void SetUp() => _log = new List<string>();

        private Action Hit(string label) => () => _log.Add(label);

        [Test]
        public void Constructor_UnevenVolleys_OrderMatchesBroadsideImpactOrder()
        {
            var expected = new List<BroadsideImpactKey>();
            BroadsideImpactOrder.Build(new[] { 2, 1 }, expected);

            var sequencer = new BroadsideImpactSequencer(new[] { 2, 1 });

            Assert.That(sequencer.Order, Is.EqualTo(expected));
            Assert.That(sequencer.ImpactCount, Is.EqualTo(3));
            Assert.That(sequencer.PositionCount, Is.EqualTo(2));
        }

        [Test]
        public void IsComplete_NoImpacts_IsTrueFromTheStart()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 0, 0 });

            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Submit_InCanonicalOrder_EachRunsImmediately()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });

            sequencer.Submit(0, 0, Hit("p0s0"));
            Assert.That(_log, Is.EqualTo(new[] { "p0s0" }));
            sequencer.Submit(1, 0, Hit("p1s0"));

            Assert.That(_log, Is.EqualTo(new[] { "p0s0", "p1s0" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Submit_EarlyImpact_IsHeldUntilTheEarlierOneArrives()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });

            sequencer.Submit(1, 0, Hit("p1s0"));
            Assert.That(_log, Is.Empty, "held: (0,0) has not landed yet");
            sequencer.Submit(0, 0, Hit("p0s0"));

            Assert.That(_log, Is.EqualTo(new[] { "p0s0", "p1s0" }));
        }

        [Test]
        public void Submit_ReverseArrivalOfInterleavedVolleys_RunsInCanonicalOrder()
        {
            // Canonical: (0,0) (1,0) (0,1)
            var sequencer = new BroadsideImpactSequencer(new[] { 2, 1 });

            sequencer.Submit(0, 1, Hit("p0s1"));
            sequencer.Submit(1, 0, Hit("p1s0"));
            sequencer.Submit(0, 0, Hit("p0s0"));

            Assert.That(_log, Is.EqualTo(new[] { "p0s0", "p1s0", "p0s1" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Skip_TheBlockingImpact_ReleasesTheHeldOnes()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });
            sequencer.Submit(1, 0, Hit("p1s0"));

            sequencer.Skip(0, 0);

            Assert.That(_log, Is.EqualTo(new[] { "p1s0" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void SkipRemaining_Position_SkipsOnlyItsUnsubmittedImpacts()
        {
            // Canonical: (0,0) (1,0) (0,1) (1,1)
            var sequencer = new BroadsideImpactSequencer(new[] { 2, 2 });
            sequencer.Submit(1, 1, Hit("p1s1"));
            sequencer.Submit(1, 0, Hit("p1s0"));

            sequencer.SkipRemaining(0);

            Assert.That(_log, Is.EqualTo(new[] { "p1s0", "p1s1" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void FlushRemaining_HeldEffects_RunInCanonicalOrderAndCompleteTheWave()
        {
            // Canonical: (0,0) (1,0) (2,0) (1,1); (0,0) never arrives.
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 2, 1 });
            sequencer.Submit(1, 1, Hit("p1s1"));
            sequencer.Submit(2, 0, Hit("p2s0"));
            sequencer.Submit(1, 0, Hit("p1s0"));
            Assert.That(_log, Is.Empty, "everything waits on (0,0)");

            sequencer.FlushRemaining();

            Assert.That(_log, Is.EqualTo(new[] { "p1s0", "p2s0", "p1s1" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Submit_SameImpactTwice_SecondRunsAtOnceWithWarning()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });
            sequencer.Submit(1, 0, Hit("first"));
            LogAssert.Expect(LogType.Warning, UnexpectedWarning);

            sequencer.Submit(1, 0, Hit("second"));

            Assert.That(_log, Is.EqualTo(new[] { "second" }), "the duplicate is not held, the original still is");
        }

        [TestCase(5, 0)]
        [TestCase(0, 3)]
        [TestCase(-1, 0)]
        public void Submit_OutsideTheExpectedSet_RunsAtOnceWithWarning(int position, int shotIndex)
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1 });
            LogAssert.Expect(LogType.Warning, UnexpectedWarning);

            sequencer.Submit(position, shotIndex, Hit("stray"));

            Assert.That(_log, Is.EqualTo(new[] { "stray" }));
            Assert.That(sequencer.IsComplete, Is.False, "the expected impact is still pending");
        }

        [Test]
        public void Submit_ThrowingEffect_IsLoggedAndTheNextStillRuns()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });
            sequencer.Submit(1, 0, Hit("p1s0"));
            LogAssert.Expect(LogType.Exception, new Regex("boom"));

            sequencer.Submit(0, 0, () => throw new InvalidOperationException("boom"));

            Assert.That(_log, Is.EqualTo(new[] { "p1s0" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Submit_FromInsideAnEffect_IsPickedUpInOrder()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1, 1 });
            sequencer.Submit(2, 0, Hit("p2s0"));

            sequencer.Submit(0, 0, () =>
            {
                _log.Add("p0s0");
                sequencer.Submit(1, 0, Hit("p1s0")); // a death cascading into another hit
            });

            Assert.That(_log, Is.EqualTo(new[] { "p0s0", "p1s0", "p2s0" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }

        [Test]
        public void Skip_AlreadyRunImpact_IsIgnored()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });
            sequencer.Submit(0, 0, Hit("p0s0"));

            sequencer.Skip(0, 0);

            Assert.That(sequencer.IsComplete, Is.False, "(1,0) is still expected");
            Assert.That(_log, Is.EqualTo(new[] { "p0s0" }));
        }

        // ---------------------------------------------------------------- Gates

        [Test]
        public void GateFor_SamePosition_ReturnsTheSameGate()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });

            Assert.That(sequencer.GateFor(1), Is.SameAs(sequencer.GateFor(1)));
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void GateFor_OutOfRange_Throws(int position)
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });

            Assert.That(() => sequencer.GateFor(position), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Gate_SubmitAndSkip_AreBoundToTheirPosition()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 1, 1 });
            IBroadsideImpactGate second = sequencer.GateFor(1);
            IBroadsideImpactGate first = sequencer.GateFor(0);

            second.Submit(0, Hit("p1s0"));
            Assert.That(_log, Is.Empty);
            first.Skip(0);

            Assert.That(_log, Is.EqualTo(new[] { "p1s0" }));
        }

        [Test]
        public void Gate_SkipRemaining_SkipsItsPositionOnly()
        {
            var sequencer = new BroadsideImpactSequencer(new[] { 2, 1 });
            sequencer.GateFor(1).Submit(0, Hit("p1s0"));

            sequencer.GateFor(0).SkipRemaining();

            Assert.That(_log, Is.EqualTo(new[] { "p1s0" }));
            Assert.That(sequencer.IsComplete, Is.True);
        }
    }
}
