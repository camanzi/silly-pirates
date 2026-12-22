using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.UI.HUD.ShipEquipment
{
    /// <summary>
    /// Pins the ring-to-bar geometry of <see cref="EquipmentStatusElement.SegmentPoint"/>.
    /// Spec (class constants): SegmentGapDeg = 6, BarWidth = 110, BarGap = 6. UI space: y grows downwards,
    /// so angle -90 deg is the top of the ring and increasing angle runs clockwise on screen.
    /// The center and radius are deliberately not the HUD defaults (55) so a bar that secretly depends on the
    /// radius, or a ring that ignores the center, is caught.
    /// </summary>
    public class EquipmentStatusElementTests
    {
        private const float Tolerance = 1e-3f;
        private const float BarWidth = 110f;
        private const float BarGap = 6f;
        private const float SegmentGapDeg = 6f;

        private static readonly Vector2 Center = new Vector2(200f, 150f);
        private const float Radius = 40f;

        private static Vector2 Point(int index, int count, float along, float morph) =>
            EquipmentStatusElement.SegmentPoint(index, count, along, morph, Center, Radius);

        private static void AssertPoint(Vector2 actual, Vector2 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
        }

        // ---------- morph = 0: the ring ----------

        [TestCase(1, 0, 0.3f)]
        [TestCase(3, 1, 0.5f)]
        [TestCase(4, 2, 0.9f)]
        [TestCase(5, 4, 1f)]
        [TestCase(7, 3, 0f)]
        public void SegmentPoint_MorphZero_LiesOnCircleOfRadius(int count, int index, float along)
        {
            Vector2 p = Point(index, count, along, 0f);

            float distance = Vector2.Distance(p, Center);

            Assert.That(distance, Is.EqualTo(Radius).Within(Tolerance));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphZeroFirstSegmentStart_IsTopOfRing(int count)
        {
            Vector2 p = Point(0, count, 0f, 0f);

            AssertPoint(p, new Vector2(Center.x, Center.y - Radius));
        }

        [Test]
        public void SegmentPoint_MorphZeroFourSegments_SegmentStartsAdvanceClockwise()
        {
            // Each segment plus its gap spans 360/4 = 90 deg, so starts sit at top, right, bottom, left.
            Vector2 s1 = Point(1, 4, 0f, 0f);
            Vector2 s2 = Point(2, 4, 0f, 0f);
            Vector2 s3 = Point(3, 4, 0f, 0f);

            AssertPoint(s1, new Vector2(Center.x + Radius, Center.y));
            AssertPoint(s2, new Vector2(Center.x, Center.y + Radius));
            AssertPoint(s3, new Vector2(Center.x - Radius, Center.y));
        }

        [Test]
        public void SegmentPoint_MorphZeroAlongIncreasing_MovesClockwiseFromTop()
        {
            // Clockwise from the top on a y-down screen means moving right first.
            Vector2 p = Point(0, 3, 0.1f, 0f);

            Assert.That(p.x, Is.GreaterThan(Center.x));
            Assert.That(p.y, Is.LessThan(Center.y));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphZeroConsecutiveSegments_SeparatedBySixDegrees(int count)
        {
            for (int i = 0; i < count - 1; i++)
            {
                Vector2 end = Point(i, count, 1f, 0f);
                Vector2 nextStart = Point(i + 1, count, 0f, 0f);

                float gapDeg = Vector2.Angle(end - Center, nextStart - Center);

                Assert.That(gapDeg, Is.EqualTo(SegmentGapDeg).Within(Tolerance), $"gap after segment {i}");
            }
        }

        [Test]
        public void SegmentPoint_MorphZeroSingleSegment_EndMeetsStartWithNoGap()
        {
            Vector2 start = Point(0, 1, 0f, 0f);
            Vector2 end = Point(0, 1, 1f, 0f);

            AssertPoint(end, start);
        }

        [Test]
        public void SegmentPoint_MorphZeroSingleSegmentHalfway_IsBottomOfRing()
        {
            Vector2 p = Point(0, 1, 0.5f, 0f);

            AssertPoint(p, new Vector2(Center.x, Center.y + Radius));
        }

        // ---------- morph = 1: the bar ----------

        [TestCase(1, 0, 0f)]
        [TestCase(3, 1, 0.4f)]
        [TestCase(5, 4, 1f)]
        public void SegmentPoint_MorphOne_LiesOnHorizontalLineThroughCenter(int count, int index, float along)
        {
            Vector2 p = Point(index, count, along, 1f);

            Assert.That(p.y, Is.EqualTo(Center.y).Within(Tolerance));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphOneFirstSegmentStart_IsHalfBarWidthLeftOfCenter(int count)
        {
            Vector2 p = Point(0, count, 0f, 1f);

            Assert.That(p.x, Is.EqualTo(Center.x - BarWidth * 0.5f).Within(Tolerance));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphOneLastSegmentEnd_IsHalfBarWidthRightOfCenter(int count)
        {
            Vector2 p = Point(count - 1, count, 1f, 1f);

            Assert.That(p.x, Is.EqualTo(Center.x + BarWidth * 0.5f).Within(Tolerance));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphOneConsecutiveSegments_SeparatedBySixPixels(int count)
        {
            for (int i = 0; i < count - 1; i++)
            {
                float end = Point(i, count, 1f, 1f).x;
                float nextStart = Point(i + 1, count, 0f, 1f).x;

                Assert.That(nextStart - end, Is.EqualTo(BarGap).Within(Tolerance), $"gap after segment {i}");
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void SegmentPoint_MorphOneDashes_HaveEqualLength(int count)
        {
            // Total bar = count dashes + (count - 1) gaps.
            float expectedDash = (BarWidth - BarGap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                float length = Point(i, count, 1f, 1f).x - Point(i, count, 0f, 1f).x;

                Assert.That(length, Is.EqualTo(expectedDash).Within(Tolerance), $"dash {i}");
            }
        }

        [Test]
        public void SegmentPoint_MorphOneSingleSegment_SpansFullBarWidth()
        {
            float length = Point(0, 1, 1f, 1f).x - Point(0, 1, 0f, 1f).x;

            Assert.That(length, Is.EqualTo(BarWidth).Within(Tolerance));
        }

        // ---------- morph = 0.5: halfway ----------

        [TestCase(1, 0, 0.25f)]
        [TestCase(3, 0, 0f)]
        [TestCase(3, 2, 1f)]
        [TestCase(5, 2, 0.6f)]
        public void SegmentPoint_MorphHalf_IsMidpointOfRingAndBarPoints(int count, int index, float along)
        {
            Vector2 ring = Point(index, count, along, 0f);
            Vector2 bar = Point(index, count, along, 1f);

            Vector2 half = Point(index, count, along, 0.5f);

            AssertPoint(half, (ring + bar) * 0.5f);
        }
    }
}
