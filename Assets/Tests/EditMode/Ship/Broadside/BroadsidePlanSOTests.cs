using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside
{
    /// <summary>
    /// The published broadside forecast. Spec (BroadsidePlanSO + plan 1.5): starts empty; Publish replaces the
    /// plan, bumps Version and raises OnPlanChanged once; TryGetShot maps an equipment through the id map to its
    /// planned shot and target (false when not armed or unplanned); TryGetPredictedFinalHp gives the final
    /// forecast HP; ResetForNewCombat empties it, bumps Version and raises.
    ///
    /// The plan is a real BroadsideSimulator output; the id map is filled in the same order as the builder's ids
    /// and slots (both are insertion indices), so id 0 ↔ the first fake target, slot 0 ↔ the first equipment.
    /// </summary>
    public class BroadsidePlanSOTests : ScriptableObjectFixture
    {
        private const float Tolerance = 1e-4f;

        private BroadsidePlanSO _planSO;
        private int _changedCount;

        [SetUp]
        public void SetUp()
        {
            _planSO = NewSO<BroadsidePlanSO>();
            _changedCount = 0;
            _planSO.OnPlanChanged += CountChange;
        }

        [TearDown]
        public void TearDown()
        {
            if (_planSO != null) _planSO.OnPlanChanged -= CountChange;
        }

        private void CountChange() => _changedCount++;

        private AutomaticOffensiveEquipment NewEquipment(string name) =>
            NewInactiveGameObject(name).AddComponent<AutomaticOffensiveEquipment>();

        /// <summary>
        /// Two targets (10 HP, 100 HP) and two equipment: "killer" shoots the 10 HP one for 20 (dies in wave 0),
        /// "idle" accepts no target and stays unplanned.
        /// </summary>
        private (BroadsidePlan plan, BroadsideIdMap map, AutomaticOffensiveEquipment killer, AutomaticOffensiveEquipment idle,
                 FakeTargettable weak, FakeTargettable tough) BuildScenario()
        {
            var sim = new BroadsideSimBuilder();
            var map = new BroadsideIdMap();
            var weak = new FakeTargettable("weak");
            var tough = new FakeTargettable("tough");
            AutomaticOffensiveEquipment killer = NewEquipment("killer");
            AutomaticOffensiveEquipment idle = NewEquipment("idle");
            AnyTargetBroadsideCharacterSO any = NewSO<AnyTargetBroadsideCharacterSO>();

            BroadsideSimTarget weakTarget = sim.AddTarget(hp: 10f);
            Assert.That(map.AddTarget(weak), Is.EqualTo(weakTarget.Id));
            BroadsideSimTarget toughTarget = sim.AddTarget(hp: 100f);
            Assert.That(map.AddTarget(tough), Is.EqualTo(toughTarget.Id));

            BroadsideSimShooter killerShooter = sim.AddShooter(0, any, 1, 20f).FrozenOn(weakTarget);
            Assert.That(map.AddShooter(killer), Is.EqualTo(killerShooter.SlotIndex));
            BroadsideSimShooter idleShooter = sim.AddShooter(0, any).Allowing();
            Assert.That(map.AddShooter(idle), Is.EqualTo(idleShooter.SlotIndex));

            return (sim.Simulate(), map, killer, idle, weak, tough);
        }

        [Test]
        public void Fresh_CurrentIsTheEmptyPlan()
        {
            Assert.That(_planSO.Current, Is.SameAs(BroadsidePlan.Empty));
            Assert.That(_planSO.TryGetShot(NewEquipment("cannon"), out _), Is.False);
        }

        [Test]
        public void Publish_NewPlan_ReplacesCurrentBumpsVersionAndRaisesOnce()
        {
            var scenario = BuildScenario();
            int versionBefore = _planSO.Version;

            _planSO.Publish(scenario.plan, scenario.map);

            Assert.That(_planSO.Current, Is.SameAs(scenario.plan));
            Assert.That(_planSO.Version, Is.EqualTo(versionBefore + 1));
            Assert.That(_changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Publish_Null_FallsBackToTheEmptyPlan()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            _planSO.Publish(null, null);

            Assert.That(_planSO.Current, Is.SameAs(BroadsidePlan.Empty));
        }

        [Test]
        public void TryGetShot_PlannedEquipment_ReturnsItsTargetShotAndDeathWave()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            bool found = _planSO.TryGetShot(scenario.killer, out BroadsideShotPreview preview);

            Assert.That(found, Is.True);
            Assert.That(preview.Equipment, Is.SameAs(scenario.killer));
            Assert.That(preview.Target, Is.SameAs(scenario.weak));
            Assert.That(preview.WaveIndex, Is.EqualTo(0));
            Assert.That(preview.TargetDeathWave, Is.EqualTo(0));
            Assert.That(preview.TargetPredictedToDie, Is.True);
            Assert.That(preview.TotalPredictedAmount, Is.EqualTo(20f).Within(Tolerance));
        }

        [Test]
        public void TryGetShot_UnplannedEquipment_ReturnsFalse()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            Assert.That(_planSO.TryGetShot(scenario.idle, out _), Is.False);
        }

        [Test]
        public void TryGetShot_EquipmentNotInTheSnapshot_ReturnsFalse()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            Assert.That(_planSO.TryGetShot(NewEquipment("stranger"), out _), Is.False);
        }

        [Test]
        public void TryGetPredictedFinalHp_TargetsInThePlan_ReturnTheirFinalForecast()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            bool weakFound = _planSO.TryGetPredictedFinalHp(scenario.weak, out float weakHp);
            bool toughFound = _planSO.TryGetPredictedFinalHp(scenario.tough, out float toughHp);

            Assert.That(weakFound, Is.True);
            Assert.That(weakHp, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(toughFound, Is.True);
            Assert.That(toughHp, Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void TryGetPredictedFinalHp_UnknownTarget_ReturnsFalse()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);

            Assert.That(_planSO.TryGetPredictedFinalHp(new FakeTargettable("stranger"), out _), Is.False);
        }

        [Test]
        public void ResetForNewCombat_AfterPublish_EmptiesBumpsVersionAndRaises()
        {
            var scenario = BuildScenario();
            _planSO.Publish(scenario.plan, scenario.map);
            int versionBefore = _planSO.Version;
            _changedCount = 0;

            _planSO.ResetForNewCombat();

            Assert.That(_planSO.Current, Is.SameAs(BroadsidePlan.Empty));
            Assert.That(_planSO.Version, Is.EqualTo(versionBefore + 1));
            Assert.That(_changedCount, Is.EqualTo(1));
            Assert.That(_planSO.TryGetShot(scenario.killer, out _), Is.False);
            Assert.That(_planSO.TryGetPredictedFinalHp(scenario.weak, out _), Is.False);
        }
    }
}
