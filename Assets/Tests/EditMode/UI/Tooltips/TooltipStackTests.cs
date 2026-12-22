using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
// Unity's Is derives from NUnit's, so Is.EqualTo & co. keep working and Is.AllocatingGCMemory is added.
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SillyPirates.Tests.EditMode.UI.Tooltips
{
    /// <summary>
    /// TooltipStack: depth 0 is the base tooltip, depth d is the keyword panel opened from inside depth d - 1.
    /// Spec from the class docs: opening from depth d replaces anything above d; refused (-1, no change) when
    /// fromDepth is not open, when the new depth exceeds MaxDepth, or when the id is already open at or below
    /// fromDepth (a cycle), or when it would replace a pinned depth. Re-opening the same id at the same depth
    /// reports changed = false. Pinned depths survive CloseAbove; only Clear releases them.
    /// </summary>
    public class TooltipStackTests
    {
        // ---------------------------------------------------------------- construction

        [TestCase(0)]
        [TestCase(-3)]
        public void Constructor_MaxDepthBelowOne_ClampsToOne(int maxDepth)
        {
            var stack = new TooltipStack(maxDepth);

            Assert.That(stack.MaxDepth, Is.EqualTo(1));
        }

        [Test]
        public void Constructor_Always_StartsEmpty()
        {
            var stack = new TooltipStack(3);

            Assert.That(stack.Count, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- TryOpen

        [Test]
        public void TryOpen_FromBaseTooltip_OpensDepthOne()
        {
            var stack = new TooltipStack(3);

            int depth = stack.TryOpen(0, "fire", out bool changed);

            Assert.That(depth, Is.EqualTo(1));
            Assert.That(changed, Is.True);
            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.GetId(1), Is.EqualTo("fire"));
        }

        [Test]
        public void TryOpen_FromOpenDepth_OpensOneDeeper()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            int depth = stack.TryOpen(1, "b", out bool changed);

            Assert.That(depth, Is.EqualTo(2));
            Assert.That(changed, Is.True);
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
        }

        [Test]
        public void TryOpen_FromShallowerDepth_ReplacesDeeperPanels()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.TryOpen(2, "c", out _);

            int depth = stack.TryOpen(1, "x", out bool changed);

            Assert.That(depth, Is.EqualTo(2));
            Assert.That(changed, Is.True);
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.EqualTo("x"));
            Assert.That(stack.GetId(3), Is.Null);
        }

        [Test]
        public void TryOpen_SameIdAtSameDepth_ReturnsDepthWithChangedFalse()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            int depth = stack.TryOpen(0, "a", out bool changed);

            Assert.That(depth, Is.EqualTo(1));
            Assert.That(changed, Is.False);
        }

        [Test]
        public void TryOpen_SameIdAtSameDepthWithDeeperOpen_ClosesDeeperPanels()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            stack.TryOpen(0, "a", out bool changed);

            Assert.That(changed, Is.False);
            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.GetId(2), Is.Null);
        }

        [Test]
        public void TryOpen_SameIdAfterItWasClosed_ReportsChanged()
        {
            // The id slot is nulled by CloseAbove, so reopening is a real change even with the same id.
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.Clear();

            stack.TryOpen(0, "a", out bool changed);

            Assert.That(changed, Is.True);
        }

        [Test]
        public void TryOpen_FromDepthNotOpen_IsRefusedAndChangesNothing()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            int depth = stack.TryOpen(2, "b", out bool changed);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(changed, Is.False);
            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
        }

        [Test]
        public void TryOpen_NegativeFromDepth_IsRefused()
        {
            var stack = new TooltipStack(3);

            int depth = stack.TryOpen(-1, "a", out _);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void TryOpen_BeyondMaxDepth_IsRefusedAndChangesNothing()
        {
            var stack = new TooltipStack(2);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            int depth = stack.TryOpen(2, "c", out bool changed);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(changed, Is.False);
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
        }

        [Test]
        public void TryOpen_IdAlreadyOpenBelow_IsRefusedAsCycle()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            int depth = stack.TryOpen(2, "a", out bool changed);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(changed, Is.False);
            Assert.That(stack.Count, Is.EqualTo(2));
        }

        [Test]
        public void TryOpen_IdOpenAtFromDepth_IsRefusedAsCycle()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);

            int depth = stack.TryOpen(1, "a", out _);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(stack.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryOpen_IdOpenOnlyAboveFromDepth_IsAllowed()
        {
            // "at or below fromDepth" is the cycle rule: an id deeper than fromDepth is about to be closed anyway.
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.TryOpen(2, "c", out _);

            int depth = stack.TryOpen(1, "c", out _);

            Assert.That(depth, Is.EqualTo(2));
            Assert.That(stack.GetId(2), Is.EqualTo("c"));
            Assert.That(stack.Count, Is.EqualTo(2));
        }

        [TestCase(null)]
        [TestCase("")]
        public void TryOpen_NullOrEmptyId_IsRefused(string id)
        {
            var stack = new TooltipStack(3);

            int depth = stack.TryOpen(0, id, out _);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(stack.Count, Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- CloseAbove / Clear / GetId

        [Test]
        public void CloseAbove_Depth_KeepsPanelsUpToThatDepth()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.TryOpen(2, "c", out _);

            stack.CloseAbove(1);

            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.Null);
        }

        [Test]
        public void CloseAbove_DepthAtOrAboveCount_ChangesNothing()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            stack.CloseAbove(3);

            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
        }

        [Test]
        public void CloseAbove_NegativeDepth_ClosesEverything()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            stack.CloseAbove(-5);

            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void Clear_WithPanelsOpen_ClosesEverything()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            stack.Clear();

            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.GetId(1), Is.Null);
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(-1)]
        [TestCase(99)]
        public void GetId_OutOfRange_ReturnsNull(int depth)
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            Assert.That(stack.GetId(depth), Is.Null);
        }

        // ---------------------------------------------------------------- Pin
        // Spec: depths up to PinnedDepth are pinned; only Clear closes or replaces them. Pin clamps to Count,
        // never lowers an existing pin and returns true only when the pin grew.

        [Test]
        public void Constructor_Always_StartsNotPinned()
        {
            var stack = new TooltipStack(3);

            Assert.That(stack.PinnedDepth, Is.EqualTo(TooltipStack.NotPinned));
            Assert.That(stack.IsPinned, Is.False);
        }

        [Test]
        public void Pin_Zero_PinsOnlyTheBaseTooltip()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            bool grew = stack.Pin(0);

            Assert.That(grew, Is.True);
            Assert.That(stack.PinnedDepth, Is.EqualTo(0));
            Assert.That(stack.IsPinned, Is.True);
        }

        [Test]
        public void Pin_Zero_LeavesKeywordPanelsClosable()
        {
            // Pinning the base alone does not protect depth 1: CloseAbove(0) still closes it.
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.Pin(0);

            stack.CloseAbove(0);

            Assert.That(stack.Count, Is.EqualTo(0));
        }

        [Test]
        public void Pin_BeyondCount_ClampsToCount()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);

            bool grew = stack.Pin(99);

            Assert.That(grew, Is.True);
            Assert.That(stack.PinnedDepth, Is.EqualTo(2));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Pin_AtOrBelowCurrentPin_ReturnsFalseAndKeepsPin(int depth)
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.Pin(2);

            bool grew = stack.Pin(depth);

            Assert.That(grew, Is.False);
            Assert.That(stack.PinnedDepth, Is.EqualTo(2));
        }

        [Test]
        public void Pin_BeyondCountWhenAlreadyPinnedAtCount_ReturnsFalse()
        {
            // The clamp brings 99 down to Count == PinnedDepth: the pin did not grow.
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);

            bool grew = stack.Pin(99);

            Assert.That(grew, Is.False);
            Assert.That(stack.PinnedDepth, Is.EqualTo(1));
        }

        [Test]
        public void Pin_DeeperAfterOpeningAbovePin_GrowsThePin()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);
            stack.TryOpen(1, "b", out _);

            bool grew = stack.Pin(2);

            Assert.That(grew, Is.True);
            Assert.That(stack.PinnedDepth, Is.EqualTo(2));
        }

        [TestCase(-1)]
        [TestCase(-5)]
        public void Pin_Negative_ReturnsFalseAndStaysNotPinned(int depth)
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);

            bool grew = stack.Pin(depth);

            Assert.That(grew, Is.False);
            Assert.That(stack.PinnedDepth, Is.EqualTo(TooltipStack.NotPinned));
            Assert.That(stack.IsPinned, Is.False);
        }

        [Test]
        public void TryOpen_ReplacingPinnedDepth_IsRefusedAndChangesNothing()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.Pin(2);

            int depth = stack.TryOpen(1, "x", out bool changed);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(changed, Is.False);
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
            Assert.That(stack.PinnedDepth, Is.EqualTo(2));
        }

        [Test]
        public void TryOpen_FromBaseWhenDepthOnePinned_IsRefused()
        {
            // Boundary of fromDepth + 1 <= PinnedDepth: fromDepth 0 targets depth 1, which is pinned.
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);

            int depth = stack.TryOpen(0, "x", out _);

            Assert.That(depth, Is.EqualTo(-1));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
        }

        [Test]
        public void TryOpen_FromPinnedDepth_OpensAboveIt()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);

            int depth = stack.TryOpen(1, "b", out bool changed);

            Assert.That(depth, Is.EqualTo(2));
            Assert.That(changed, Is.True);
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
        }

        [Test]
        public void TryOpen_FromPinnedDepth_ReplacesUnpinnedPanelAbove()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);
            stack.TryOpen(1, "b", out _);

            int depth = stack.TryOpen(1, "c", out bool changed);

            Assert.That(depth, Is.EqualTo(2));
            Assert.That(changed, Is.True);
            Assert.That(stack.GetId(2), Is.EqualTo("c"));
        }

        [Test]
        public void CloseAbove_Zero_KeepsPinnedPanels()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.Pin(2);

            stack.CloseAbove(0);

            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.EqualTo("b"));
        }

        [Test]
        public void CloseAbove_BelowPin_ClosesOnlyPanelsAboveThePin()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);
            stack.TryOpen(1, "b", out _);
            stack.TryOpen(2, "c", out _);

            stack.CloseAbove(0);

            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(stack.GetId(1), Is.EqualTo("a"));
            Assert.That(stack.GetId(2), Is.Null);
            Assert.That(stack.GetId(3), Is.Null);
        }

        [Test]
        public void Clear_WhenPinned_ResetsPinAndClosesEverything()
        {
            var stack = new TooltipStack(4);
            stack.TryOpen(0, "a", out _);
            stack.TryOpen(1, "b", out _);
            stack.Pin(2);

            stack.Clear();

            Assert.That(stack.PinnedDepth, Is.EqualTo(TooltipStack.NotPinned));
            Assert.That(stack.IsPinned, Is.False);
            Assert.That(stack.Count, Is.EqualTo(0));
            Assert.That(stack.GetId(1), Is.Null);
        }

        [Test]
        public void TryOpen_AfterClearingPinnedStack_ReplacesFreely()
        {
            var stack = new TooltipStack(3);
            stack.TryOpen(0, "a", out _);
            stack.Pin(1);
            stack.Clear();
            stack.TryOpen(0, "a", out _);

            int depth = stack.TryOpen(0, "x", out _);

            Assert.That(depth, Is.EqualTo(1));
            Assert.That(stack.GetId(1), Is.EqualTo("x"));
        }

        // ---------------------------------------------------------------- allocations

        [Test]
        public void TryOpenCloseAbovePinAndClear_AfterConstruction_AllocateNothing()
        {
            // GC.GetAllocatedBytesForCurrentThread always reports 0 on Unity's Mono (verified: the probe below went
            // Inconclusive with it), so this uses the Test Framework's profiler-backed GC.Alloc constraint instead.
            var stack = new TooltipStack(3);
            const string a = "a", b = "b", c = "c";
            TestDelegate probe = () => GC.KeepAlive(new object[16]);
            TestDelegate exercise = () =>
            {
                for (int i = 0; i < 100; i++) Exercise(stack, a, b, c);
            };

            // Sanity: the constraint must see an allocation, or a pass below would prove nothing.
            Assume.That(probe, Is.AllocatingGCMemory());

            // Warm up: JIT every path before measuring.
            exercise();

            Assert.That(exercise, Is.Not.AllocatingGCMemory());
        }

        private static void Exercise(TooltipStack stack, string a, string b, string c)
        {
            stack.TryOpen(0, a, out _);
            stack.TryOpen(1, b, out _);
            stack.TryOpen(2, c, out _);
            stack.TryOpen(2, a, out _); // refused cycle
            stack.TryOpen(1, c, out _); // replace deeper
            stack.CloseAbove(1);
            stack.Pin(1);
            stack.TryOpen(0, b, out _); // refused: depth 1 is pinned
            stack.TryOpen(1, b, out _);
            stack.Pin(99);              // clamps to Count
            stack.Pin(0);               // refused: never lowers
            stack.Pin(-1);              // refused: negative
            stack.CloseAbove(0);        // stops at the pin
            stack.Clear();
        }
    }
}
