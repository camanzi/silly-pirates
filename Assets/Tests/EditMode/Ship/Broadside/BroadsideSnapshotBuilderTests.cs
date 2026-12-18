using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Key = BroadsideSnapshotBuilder.StableKey;

namespace SillyPirates.Tests.EditMode.Ship.Broadside
{
    /// <summary>
    /// The pure parts of the snapshot builder. Spec (XML docs + plan 1.3): StableOrder is positional — closer to
    /// the ship first, then lower X, then lower instance id — and a total order; AssignStableOrder returns
    /// sortedIndices[rank] = index and keeps exact ties in input order; TurnRankOf is the index in the turn queue,
    /// -1 when absent or for null inputs; Build clears every output first and skips equipment that is not active.
    /// The full Build over real HostileCharacters is not covered here (needs a live scene rig).
    /// </summary>
    public class BroadsideSnapshotBuilderTests : ScriptableObjectFixture
    {
        // ---------------------------------------------------------------- CompareStableKeys

        [Test]
        public void CompareStableKeys_CloserFirst_EvenWithHigherXAndId()
        {
            var near = new Key(1f, 50f, 99);
            var far = new Key(2f, -50f, 1);

            Assert.That(BroadsideSnapshotBuilder.CompareStableKeys(near, far), Is.LessThan(0));
            Assert.That(BroadsideSnapshotBuilder.CompareStableKeys(far, near), Is.GreaterThan(0));
        }

        [Test]
        public void CompareStableKeys_SameDistance_LowerXFirst()
        {
            var left = new Key(3f, -1f, 99);
            var right = new Key(3f, 1f, 1);

            Assert.That(BroadsideSnapshotBuilder.CompareStableKeys(left, right), Is.LessThan(0));
        }

        [Test]
        public void CompareStableKeys_SameDistanceAndX_LowerInstanceIdFirst()
        {
            var low = new Key(3f, 1f, -20);
            var high = new Key(3f, 1f, 5);

            Assert.That(BroadsideSnapshotBuilder.CompareStableKeys(low, high), Is.LessThan(0));
        }

        [Test]
        public void CompareStableKeys_IdenticalKeys_AreEqual()
        {
            var a = new Key(3f, 1f, 5);

            Assert.That(BroadsideSnapshotBuilder.CompareStableKeys(a, a), Is.EqualTo(0));
        }

        // ---------------------------------------------------------------- AssignStableOrder

        [Test]
        public void AssignStableOrder_MixedKeys_ReturnsIndicesByRank()
        {
            var keys = new List<Key>
            {
                new(5f, 0f, 1),   // index 0 → rank 3 (farthest)
                new(1f, 0f, 2),   // index 1 → rank 0 (closest)
                new(3f, 2f, 3),   // index 2 → rank 1 (beats index 3 on X)
                new(3f, 4f, 4),   // index 3 → rank 2
            };
            var sorted = new List<int> { 42 };

            BroadsideSnapshotBuilder.AssignStableOrder(keys, sorted);

            Assert.That(sorted, Is.EqualTo(new[] { 1, 2, 3, 0 }));
        }

        [Test]
        public void AssignStableOrder_ExactTies_KeepInputOrder()
        {
            var keys = new List<Key> { new(1f, 1f, 7), new(1f, 1f, 7), new(1f, 1f, 7) };
            var sorted = new List<int>();

            BroadsideSnapshotBuilder.AssignStableOrder(keys, sorted);

            Assert.That(sorted, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void AssignStableOrder_Empty_ClearsTheResult()
        {
            var sorted = new List<int> { 1, 2 };

            BroadsideSnapshotBuilder.AssignStableOrder(new List<Key>(), sorted);

            Assert.That(sorted, Is.Empty);
        }

        // ---------------------------------------------------------------- TurnRankOf

        [Test]
        public void TurnRankOf_AgentsInQueue_ReturnsTheirQueueIndex()
        {
            TurnOrderDataSO turnOrder = NewSO<TurnOrderDataSO>();
            var fast = new FakeTurnAgent { EffectiveAgility = 200 };   // AV 50
            var medium = new FakeTurnAgent { EffectiveAgility = 100 }; // AV 100
            var slow = new FakeTurnAgent { EffectiveAgility = 50 };    // AV 200
            turnOrder.AddEntity(slow);
            turnOrder.AddEntity(fast);
            turnOrder.AddEntity(medium);

            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(turnOrder, fast), Is.EqualTo(0));
            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(turnOrder, medium), Is.EqualTo(1));
            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(turnOrder, slow), Is.EqualTo(2));
        }

        [Test]
        public void TurnRankOf_AgentNotInQueue_IsMinusOne()
        {
            TurnOrderDataSO turnOrder = NewSO<TurnOrderDataSO>();
            turnOrder.AddEntity(new FakeTurnAgent());

            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(turnOrder, new FakeTurnAgent()), Is.EqualTo(-1));
        }

        [Test]
        public void TurnRankOf_NullInputs_AreMinusOne()
        {
            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(null, new FakeTurnAgent()), Is.EqualTo(-1));
            Assert.That(BroadsideSnapshotBuilder.TurnRankOf(NewSO<TurnOrderDataSO>(), null), Is.EqualTo(-1));
        }

        // ---------------------------------------------------------------- Build (degenerate)

        [Test]
        public void Build_NullRoster_ClearsEveryOutput()
        {
            var state = new BroadsideSimState();
            state.Targets.Add(new BroadsideSimTarget());
            var shooters = new List<BroadsideSimShooter> { new() };
            var map = new BroadsideIdMap();
            map.AddTarget(new FakeTargettable());

            new BroadsideSnapshotBuilder().Build(null, Vector3.zero, false, state, shooters, map);

            Assert.That(state.Targets, Is.Empty);
            Assert.That(shooters, Is.Empty);
            Assert.That(map.TargetCount, Is.EqualTo(0));
        }

        [Test]
        public void Build_ArmedEquipmentOnInactiveObject_IsSkipped()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            roster.TurnOrder = NewSO<TurnOrderDataSO>();
            roster.Register(NewInactiveGameObject("cannon").AddComponent<AutomaticOffensiveEquipment>());
            var state = new BroadsideSimState();
            var shooters = new List<BroadsideSimShooter>();
            var map = new BroadsideIdMap();

            new BroadsideSnapshotBuilder().Build(roster, Vector3.zero, false, state, shooters, map);

            Assert.That(shooters, Is.Empty);
            Assert.That(map.ShooterCount, Is.EqualTo(0));
        }
    }
}
