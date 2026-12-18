using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Simulation
{
    /// <summary>
    /// The canonical impact order shared by the simulator and the live sequencer. Spec (XML doc): by projectile
    /// index first, then by position in the wave; negative counts count as zero; the result list is cleared
    /// first; a null result throws.
    /// </summary>
    public class BroadsideImpactOrderTests
    {
        private static BroadsideImpactKey K(int position, int shot) => new(position, shot);

        [Test]
        public void Build_UnevenVolleys_ProjectileIndexMajorThenPosition()
        {
            var result = new List<BroadsideImpactKey>();

            BroadsideImpactOrder.Build(new[] { 2, 1, 3 }, result);

            Assert.That(result, Is.EqualTo(new[]
            {
                K(0, 0), K(1, 0), K(2, 0),
                K(0, 1), K(2, 1),
                K(2, 2)
            }));
        }

        [Test]
        public void Build_NegativeAndZeroCounts_ContributeNothing()
        {
            var result = new List<BroadsideImpactKey>();

            BroadsideImpactOrder.Build(new[] { -2, 1, 0 }, result);

            Assert.That(result, Is.EqualTo(new[] { K(1, 0) }));
        }

        [Test]
        public void Build_ExistingResult_IsClearedFirst()
        {
            var result = new List<BroadsideImpactKey> { K(9, 9) };

            BroadsideImpactOrder.Build(new[] { 1 }, result);

            Assert.That(result, Is.EqualTo(new[] { K(0, 0) }));
        }

        [Test]
        public void Build_NullCounts_YieldsEmpty()
        {
            var result = new List<BroadsideImpactKey> { K(9, 9) };

            BroadsideImpactOrder.Build(null, result);

            Assert.That(result, Is.Empty);
        }

        [Test]
        public void Build_NullResult_Throws()
        {
            Assert.That(() => BroadsideImpactOrder.Build(new[] { 1 }, null), Throws.TypeOf<ArgumentNullException>());
        }
    }
}
