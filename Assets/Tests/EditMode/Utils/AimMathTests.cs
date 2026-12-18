using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.Utils
{
    public class AimMathTests
    {
        private const float Tolerance = 0.01f;

        [TestCase(0f, 0f, 1f, 0f)]
        [TestCase(1f, 0f, 0f, 90f)]
        [TestCase(0f, 0f, -1f, 180f)]
        [TestCase(-1f, 0f, 0f, 270f)]
        public void YawTowards_FacesTheTargetDirection(float x, float y, float z, float expectedYaw)
        {
            Quaternion rotation = AimMath.YawTowards(Vector3.zero, new Vector3(x, y, z), Quaternion.identity);

            Assert.That(Mathf.DeltaAngle(rotation.eulerAngles.y, expectedYaw), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void YawTowards_IgnoresHeightDifference_NeverTilts()
        {
            Quaternion rotation = AimMath.YawTowards(new Vector3(0f, 5f, 0f), new Vector3(3f, -10f, 3f), Quaternion.identity);

            Assert.That(Mathf.DeltaAngle(rotation.eulerAngles.x, 0f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Mathf.DeltaAngle(rotation.eulerAngles.z, 0f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(Mathf.DeltaAngle(rotation.eulerAngles.y, 45f), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void YawTowards_TargetStraightAboveOrBelow_ReturnsFallback()
        {
            Quaternion fallback = Quaternion.Euler(0f, 37f, 0f);

            Quaternion rotation = AimMath.YawTowards(new Vector3(2f, 0f, 2f), new Vector3(2f, 8f, 2f), fallback);

            Assert.That(Quaternion.Angle(rotation, fallback), Is.EqualTo(0f).Within(Tolerance));
        }
    }
}
