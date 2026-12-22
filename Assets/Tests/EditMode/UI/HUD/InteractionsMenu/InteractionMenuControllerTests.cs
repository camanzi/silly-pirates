using System;
using NUnit.Framework;

namespace SillyPirates.Tests.EditMode.UI.HUD.InteractionsMenu
{
    /// <summary>
    /// The pure rules behind the equipment status ring. Spec: Full when requested (proximity/hover) AND (the crew
    /// member can spend AP OR the equipment has progress); otherwise Compact (the bar) while the equipment has
    /// progress (at least one awakening point, or cooling down); otherwise Hidden. HasSpendableAP: player agency (per TurnAgentRoles,
    /// tag "Player") and more than 0 AP. All of it under the intro/turn gate. The controller itself (UI Toolkit,
    /// tweens) is not tested. Agents are FakeTurnAgent, whose Tag drives CompareTag.
    /// </summary>
    public class InteractionMenuControllerTests
    {
        private sealed class FakeAwakable : IAwakable
        {
            public int MaxAwakeningPoints { get; set; } = 3;
            public int CurrentAwakeningPoints { get; set; }
            public bool IsAwake { get; set; }
            public bool IsOnCooldown { get; set; }
            public int Cooldown { get; set; }
            public void AddAwakeningPoints(int count) { }
            public void RemoveAwakeningPoints(int count) { }
            public void ConsumeAllAwakeningPoints() { }
            public Action OnAwakeningCountersChanged { get; set; }
            public Action<int> OnCooldownChanged { get; set; }
            public Action<int> OnAwakeningHoverPreview { get; set; }
        }

        // The whole truth table of the ring's mode: allowed, requested, agentHasAP, hasProgress -> mode.
        // Gate closed (intro / ship's turn): always hidden.
        [TestCase(false, false, false, false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, false, false, true,  InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, false, true,  false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, false, true,  true,  InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, true,  false, false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, true,  false, true,  InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, true,  true,  false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(false, true,  true,  true,  InteractionMenuController.StatusMode.Hidden)]
        // Not requested: the bar only while there is progress; AP alone shows nothing.
        [TestCase(true,  false, false, false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(true,  false, false, true,  InteractionMenuController.StatusMode.Compact)]
        [TestCase(true,  false, true,  false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(true,  false, true,  true,  InteractionMenuController.StatusMode.Compact)]
        // Requested (proximity/hover): the full ring when there is AP or progress; at 0 AP with progress too.
        [TestCase(true,  true,  false, false, InteractionMenuController.StatusMode.Hidden)]
        [TestCase(true,  true,  false, true,  InteractionMenuController.StatusMode.Full)]
        [TestCase(true,  true,  true,  false, InteractionMenuController.StatusMode.Full)]
        [TestCase(true,  true,  true,  true,  InteractionMenuController.StatusMode.Full)]
        public void ResolveStatusMode_FollowsTheRule(bool allowed, bool requested, bool agentHasAP, bool hasProgress,
                                                     InteractionMenuController.StatusMode expected)
        {
            Assert.That(InteractionMenuController.ResolveStatusMode(allowed, requested, agentHasAP, hasProgress), Is.EqualTo(expected));
        }

        [Test]
        public void HasVisibleProgress_Null_IsFalse()
        {
            Assert.That(InteractionMenuController.HasVisibleProgress(null), Is.False);
        }

        [TestCase(0, false, false)]  // dormant, untouched
        [TestCase(1, false, true)]   // boundary: one point invested
        [TestCase(3, false, true)]   // full (awake)
        [TestCase(0, true, true)]    // cooling down with points consumed
        public void HasVisibleProgress_PointsOrCooldown(int points, bool onCooldown, bool expected)
        {
            var awakable = new FakeAwakable { CurrentAwakeningPoints = points, IsOnCooldown = onCooldown };

            Assert.That(InteractionMenuController.HasVisibleProgress(awakable), Is.EqualTo(expected));
        }
        [Test]
        public void HasSpendableAP_NullAgent_IsFalse()
        {
            Assert.That(InteractionMenuController.HasSpendableAP(null), Is.False);
        }

        [TestCase(0, false)]   // boundary: no AP left
        [TestCase(1, true)]    // boundary: one AP left
        [TestCase(5, true)]
        public void HasSpendableAP_CrewMember_IsTrueOnlyWithAPAboveZero(int remainingAP, bool expected)
        {
            var agent = new FakeTurnAgent { Tag = TurnAgentRoles.CrewTag, RemainingActionPoints = remainingAP };

            bool result = InteractionMenuController.HasSpendableAP(agent);

            Assert.That(result, Is.EqualTo(expected));
        }

        /// <summary>The ship and any untagged agent (an enemy) have no player agency, whatever their AP.</summary>
        [TestCase("Ship")]
        [TestCase("Untagged")]
        public void HasSpendableAP_NonCrewAgentWithAP_IsFalse(string tag)
        {
            var agent = new FakeTurnAgent { Tag = tag, RemainingActionPoints = 5 };

            Assert.That(InteractionMenuController.HasSpendableAP(agent), Is.False);
        }

        [Test]
        public void HasSpendableAP_CrewMemberWithNegativeAP_IsFalse()
        {
            var agent = new FakeTurnAgent { Tag = TurnAgentRoles.CrewTag, RemainingActionPoints = -1 };

            Assert.That(InteractionMenuController.HasSpendableAP(agent), Is.False);
        }
    }
}
