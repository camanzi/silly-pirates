using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.UI.HUD.EquipmentTooltip
{
    /// <summary>
    /// The pure overloads of EquipmentTooltipUtils that classify an equipment for the ability card. Spec (plan +
    /// enum docs): auto-activated → Broadside, otherwise Manual; non-offensive → Ship; manual offensive (no automatic
    /// mode) → Enemies; automatic offensive follows its BroadsideTargetMode. The ShipEquipment overloads need a
    /// real equipment rig and are not covered here.
    /// </summary>
    public class EquipmentTooltipUtilsTests
    {
        [TestCase(true, EquipmentActivation.Broadside)]
        [TestCase(false, EquipmentActivation.Manual)]
        public void GetActivation_AutoActivatedFlag_MapsToPhase(bool isAutoActivated, EquipmentActivation expected)
        {
            EquipmentActivation result = EquipmentTooltipUtils.GetActivation(isAutoActivated);

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public void GetTargeting_NonOffensive_ReturnsShip()
        {
            EquipmentTargeting result = EquipmentTooltipUtils.GetTargeting(false, null);

            Assert.That(result, Is.EqualTo(EquipmentTargeting.Ship));
        }

        [Test]
        public void GetTargeting_NonOffensiveWithStrayMode_StillReturnsShip()
        {
            EquipmentTargeting result = EquipmentTooltipUtils.GetTargeting(false, BroadsideTargetMode.Satellite);

            Assert.That(result, Is.EqualTo(EquipmentTargeting.Ship));
        }

        [Test]
        public void GetTargeting_ManualOffensive_ReturnsEnemies()
        {
            EquipmentTargeting result = EquipmentTooltipUtils.GetTargeting(true, null);

            Assert.That(result, Is.EqualTo(EquipmentTargeting.Enemies));
        }

        [Test]
        public void GetTargeting_AutomaticEnemyMode_ReturnsEnemies()
        {
            EquipmentTargeting result = EquipmentTooltipUtils.GetTargeting(true, BroadsideTargetMode.Enemy);

            Assert.That(result, Is.EqualTo(EquipmentTargeting.Enemies));
        }

        [Test]
        public void GetTargeting_AutomaticSatelliteMode_ReturnsSatellites()
        {
            EquipmentTargeting result = EquipmentTooltipUtils.GetTargeting(true, BroadsideTargetMode.Satellite);

            Assert.That(result, Is.EqualTo(EquipmentTargeting.Satellites));
        }
    }
}
