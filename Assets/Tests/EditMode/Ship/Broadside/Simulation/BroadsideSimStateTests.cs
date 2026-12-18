using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.Ship.Broadside.Simulation
{
    /// <summary>
    /// BroadsideSimState: SendToBack mirrors TurnOrderDataSO.SendToBack on the ranks (the agents behind move up by
    /// one, it takes TurnQueueLength − 1, or the highest known rank when the length is unknown; no effect on a
    /// target that is not a turn agent); FindOwner resolves a part's OwnerId; Clone carries the T2 part fields.
    /// </summary>
    public class BroadsideSimStateTests : ScriptableObjectFixture
    {
        private BroadsideSimBuilder _sim;

        [SetUp]
        public void SetUp() => _sim = new BroadsideSimBuilder();

        // ---------------------------------------------------------------- SendToBack

        [Test]
        public void SendToBack_KnownQueueLength_TakesTheLastRankAndTheOthersMoveUp()
        {
            _sim.State.TurnQueueLength = 5; // two player agents somewhere in the queue, not in Targets
            BroadsideSimTarget a = _sim.AddTarget(10f, turnRank: 0);
            BroadsideSimTarget b = _sim.AddTarget(10f, turnRank: 1);
            BroadsideSimTarget c = _sim.AddTarget(10f, turnRank: 3);

            _sim.State.SendToBack(a);

            Assert.That(a.TurnRank, Is.EqualTo(4));
            Assert.That(b.TurnRank, Is.EqualTo(0));
            Assert.That(c.TurnRank, Is.EqualTo(2));
        }

        [Test]
        public void SendToBack_UnknownQueueLength_TakesTheHighestKnownRank()
        {
            BroadsideSimTarget a = _sim.AddTarget(10f, turnRank: 0);
            BroadsideSimTarget b = _sim.AddTarget(10f, turnRank: 1);
            BroadsideSimTarget c = _sim.AddTarget(10f, turnRank: 2);

            _sim.State.SendToBack(a);

            Assert.That(a.TurnRank, Is.EqualTo(2));
            Assert.That(b.TurnRank, Is.EqualTo(0));
            Assert.That(c.TurnRank, Is.EqualTo(1));
        }

        [Test]
        public void SendToBack_AgentAlreadyLast_NothingMoves()
        {
            _sim.State.TurnQueueLength = 3;
            BroadsideSimTarget a = _sim.AddTarget(10f, turnRank: 0);
            BroadsideSimTarget b = _sim.AddTarget(10f, turnRank: 2);

            _sim.State.SendToBack(b);

            Assert.That(a.TurnRank, Is.EqualTo(0));
            Assert.That(b.TurnRank, Is.EqualTo(2));
        }

        [Test]
        public void SendToBack_AgentsAhead_AreNotTouched()
        {
            _sim.State.TurnQueueLength = 4;
            BroadsideSimTarget ahead = _sim.AddTarget(10f, turnRank: 0);
            BroadsideSimTarget sent = _sim.AddTarget(10f, turnRank: 1);
            BroadsideSimTarget behind = _sim.AddTarget(10f, turnRank: 2);

            _sim.State.SendToBack(sent);

            Assert.That(ahead.TurnRank, Is.EqualTo(0));
            Assert.That(behind.TurnRank, Is.EqualTo(1));
            Assert.That(sent.TurnRank, Is.EqualTo(3));
        }

        [Test]
        public void SendToBack_PartsAreNotTurnAgents_TheirRankStaysMinusOne()
        {
            _sim.State.TurnQueueLength = 3;
            BroadsideSimTarget body = _sim.AddTarget(10f, turnRank: 0);
            BroadsideSimTarget part = _sim.AddPart(body, 10f);

            _sim.State.SendToBack(body);

            Assert.That(part.TurnRank, Is.EqualTo(-1));
        }

        [Test]
        public void SendToBack_NotATurnAgent_IsANoOp()
        {
            _sim.State.TurnQueueLength = 3;
            BroadsideSimTarget body = _sim.AddTarget(10f, turnRank: 1);
            BroadsideSimTarget part = _sim.AddPart(body, 10f);

            _sim.State.SendToBack(part);
            _sim.State.SendToBack(null);

            Assert.That(part.TurnRank, Is.EqualTo(-1));
            Assert.That(body.TurnRank, Is.EqualTo(1));
        }

        // ---------------------------------------------------------------- FindOwner

        [Test]
        public void FindOwner_Part_ReturnsItsOwner()
        {
            _sim.AddTarget(10f);
            BroadsideSimTarget owner = _sim.AddTarget(10f);
            BroadsideSimTarget part = _sim.AddPart(owner, 10f);

            Assert.That(_sim.State.FindOwner(part), Is.SameAs(owner));
        }

        [Test]
        public void FindOwner_BodyOwnerlessPartUnknownOwnerOrNull_ReturnsNull()
        {
            BroadsideSimTarget body = _sim.AddTarget(10f);
            BroadsideSimTarget ownerless = _sim.AddPart(null, 10f);
            BroadsideSimTarget orphan = _sim.AddPart(null, 10f);
            orphan.OwnerId = 42;

            Assert.That(_sim.State.FindOwner(body), Is.Null);
            Assert.That(_sim.State.FindOwner(ownerless), Is.Null);
            Assert.That(_sim.State.FindOwner(orphan), Is.Null);
            Assert.That(_sim.State.FindOwner(null), Is.Null);
        }

        // ---------------------------------------------------------------- Clone

        [Test]
        public void Clone_PartFields_AreCopiedAndRulesAreIndependent()
        {
            _sim.State.TurnQueueLength = 6;
            BroadsideSimTarget owner = _sim.AddTarget(10f, turnRank: 2);
            owner.Role = EnemyRole.Boss;
            EnemyPartSO data = NewSO<EnemyPartSO>();
            BroadsideBreakEffect effect = BroadsideSimBuilder.BreakEffect(new[] { 3 }, true);
            BroadsideSimTarget part = _sim.AddPart(owner, 20f, part: data, breakEffect: effect);
            part.Utility = 1.5f;
            part.Danger = 2.5f;
            part.Rules.Add(DamageRule.Multiply(DamageType.Fire, 0.5f));

            BroadsideSimState copy = _sim.State.Clone();
            BroadsideSimTarget partCopy = copy.Find(part.Id);
            partCopy.Rules.Clear();

            Assert.That(copy.TurnQueueLength, Is.EqualTo(6));
            Assert.That(partCopy, Is.Not.SameAs(part));
            Assert.That(partCopy.Kind, Is.EqualTo(BroadsideTargetKind.Part));
            Assert.That(partCopy.OwnerId, Is.EqualTo(owner.Id));
            Assert.That(partCopy.Part, Is.SameAs(data));
            Assert.That(partCopy.BreakEffect, Is.SameAs(effect));
            Assert.That(partCopy.Utility, Is.EqualTo(1.5f));
            Assert.That(partCopy.Danger, Is.EqualTo(2.5f));
            Assert.That(copy.Find(owner.Id).Role, Is.EqualTo(EnemyRole.Boss));
            Assert.That(part.Rules, Has.Count.EqualTo(1), "the original's rules must survive a change to the clone");
        }
    }
}
