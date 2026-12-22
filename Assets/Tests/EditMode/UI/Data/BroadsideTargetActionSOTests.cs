using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.UI.Data
{
    /// <summary>
    /// The centre of an awake automatic equipment's menu: WHO it is aiming at. Spec (BroadsideTargetActionSO):
    /// the icon is the committed target's own ITargetIconProvider icon, else its turn icon
    /// (TurnRenderingAgentDataSO.TurnAgentIcon); null for no target, a dead target (IHealthOwner not alive) or one
    /// with no icon, in which case GetIcon falls back to the authored action Icon. It never shows among the radial
    /// buttons (CanShow is always false).
    ///
    /// Targets are plain fakes; health is a real HealthController on an inactive GameObject (no Awake: hp 0 =
    /// dead, Revive for alive). Sprites are built in memory and destroyed after each test.
    /// </summary>
    public class BroadsideTargetActionSOTests : ScriptableObjectFixture
    {
        private BroadsideTargetActionSO _action;
        private Sprite _actionIcon;

        [SetUp]
        public void SetUp()
        {
            _action = NewSO<BroadsideTargetActionSO>();
            _actionIcon = NewSprite("action icon");
            SetSerialized(_action, "_icon", p => p.objectReferenceValue = _actionIcon);
        }

        // ---------------------------------------------------------------- fakes

        /// <summary>A target that is an IHealthOwner and a turn agent, but provides no icon of its own.</summary>
        private class AgentTarget : ITargettable, IHealthOwner, ITurnAgent
        {
            public HealthController Health { get; set; }
            public TurnRenderingAgentDataSO RenderingData { get; set; }

            public Transform Transform => null;
            public void OnHoverEnter() { }
            public void OnHoverExit() { }
            public void OnClick() { }

            public TurnAgentDataSO AgentData => null;
            public TurnAgentEventChannel OnAgentJoin => null;
            public TurnAgentEventChannel OnAgentLeave => null;
            public IntEventChannel OnAPChanged => null;
            public InteractableProximityEventChannel ProximityChannel => null;
            public int RemainingActionPoints { get; set; }
            public int EffectiveAgility => 100;
            public string DisplayName => "AgentTarget";
            public void OnCombatJoin() { }
            public void OnCombatLeave() { }
            public void OnStartingTurn() { }
            public void OnContinuingTurn() { }
            public void OnEndingTurn() { }
            public bool CompareTag(string tag) => false;
        }

        /// <summary>A turn agent that also provides its own icon.</summary>
        private sealed class ProviderAgentTarget : AgentTarget, ITargetIconProvider
        {
            public Sprite TargetIcon { get; set; }
        }

        /// <summary>A non-agent target (an enemy part) that provides its own icon.</summary>
        private sealed class ProviderTarget : ITargettable, IHealthOwner, ITargetIconProvider
        {
            public HealthController Health { get; set; }
            public Sprite TargetIcon { get; set; }

            public Transform Transform => null;
            public void OnHoverEnter() { }
            public void OnHoverExit() { }
            public void OnClick() { }
        }

        // ---------------------------------------------------------------- ResolveTargetIcon

        [Test]
        public void ResolveTargetIcon_NullTarget_ReturnsNull()
        {
            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(null), Is.Null);
        }

        [Test]
        public void ResolveTargetIcon_DeadTargetWithAnIcon_ReturnsNull()
        {
            var target = new ProviderTarget { Health = NewHealth(alive: false), TargetIcon = NewSprite("part") };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.Null);
        }

        [Test]
        public void ResolveTargetIcon_DeadTurnAgentWithATurnIcon_ReturnsNull()
        {
            var target = new AgentTarget { Health = NewHealth(alive: false), RenderingData = NewRenderingData(NewSprite("turn")) };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.Null);
        }

        [Test]
        public void ResolveTargetIcon_LiveIconProvider_ReturnsItsTargetIcon()
        {
            Sprite partIcon = NewSprite("part");
            var target = new ProviderTarget { Health = NewHealth(alive: true), TargetIcon = partIcon };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.SameAs(partIcon));
        }

        [Test]
        public void ResolveTargetIcon_ProviderAndTurnAgentWithBothIcons_PrefersTheProviderIcon()
        {
            Sprite ownIcon = NewSprite("own");
            var target = new ProviderAgentTarget
            {
                Health = NewHealth(alive: true),
                TargetIcon = ownIcon,
                RenderingData = NewRenderingData(NewSprite("turn")),
            };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.SameAs(ownIcon));
        }

        [Test]
        public void ResolveTargetIcon_ProviderWithNoIconButATurnIcon_FallsBackToTheTurnIcon()
        {
            Sprite turnIcon = NewSprite("turn");
            var target = new ProviderAgentTarget
            {
                Health = NewHealth(alive: true),
                TargetIcon = null,
                RenderingData = NewRenderingData(turnIcon),
            };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.SameAs(turnIcon));
        }

        [Test]
        public void ResolveTargetIcon_LiveTurnAgentWithoutProvider_ReturnsItsTurnIcon()
        {
            Sprite turnIcon = NewSprite("turn");
            var target = new AgentTarget { Health = NewHealth(alive: true), RenderingData = NewRenderingData(turnIcon) };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.SameAs(turnIcon));
        }

        [Test]
        public void ResolveTargetIcon_TurnAgentWithNoRenderingData_ReturnsNull()
        {
            var target = new AgentTarget { Health = NewHealth(alive: true), RenderingData = null };

            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(target), Is.Null);
        }

        [Test]
        public void ResolveTargetIcon_PlainTargetWithNoIconSource_ReturnsNull()
        {
            Assert.That(BroadsideTargetActionSO.ResolveTargetIcon(new FakeTargettable()), Is.Null);
        }

        // ---------------------------------------------------------------- GetIcon

        [Test]
        public void GetIcon_ElementIsNotAnAutomaticEquipment_ReturnsTheActionIcon()
        {
            OffensiveEquipment manual = NewInactiveGameObject("net").AddComponent<OffensiveEquipment>();

            Assert.That(_action.GetIcon(manual, new FakeTurnAgent()), Is.SameAs(_actionIcon));
        }

        [Test]
        public void GetIcon_EquipmentNotArmed_ReturnsTheActionIcon()
        {
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(NewSO<BroadsideRosterSO>());

            Assert.That(_action.GetIcon(equipment, new FakeTurnAgent()), Is.SameAs(_actionIcon));
        }

        [Test]
        public void GetIcon_ArmedWithNoTargetPickedYet_ReturnsTheActionIcon()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            roster.Register(equipment);

            Assert.That(_action.GetIcon(equipment, new FakeTurnAgent()), Is.SameAs(_actionIcon));
        }

        [Test]
        public void GetIcon_FrozenLiveTargetWithAnIcon_ReturnsTheTargetIcon()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            Sprite turnIcon = NewSprite("turn");
            roster.Register(equipment);
            roster.FreezeAutoChoice(equipment,
                new AgentTarget { Health = NewHealth(alive: true), RenderingData = NewRenderingData(turnIcon) });

            Assert.That(_action.GetIcon(equipment, new FakeTurnAgent()), Is.SameAs(turnIcon));
        }

        [Test]
        public void GetIcon_FrozenTargetAlreadyDead_ReturnsTheActionIcon()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            roster.Register(equipment);
            roster.FreezeAutoChoice(equipment,
                new AgentTarget { Health = NewHealth(alive: false), RenderingData = NewRenderingData(NewSprite("turn")) });

            Assert.That(_action.GetIcon(equipment, new FakeTurnAgent()), Is.SameAs(_actionIcon));
        }

        // ---------------------------------------------------------------- CanShow / ExecuteAction

        [Test]
        public void CanShow_AutomaticEquipment_IsAlwaysFalse()
        {
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(NewSO<BroadsideRosterSO>());

            Assert.That(_action.CanShow(equipment, new FakeTurnAgent { Tag = TurnAgentRoles.CrewTag }), Is.False);
        }

        [Test]
        public void CanShow_NullArguments_IsFalse()
        {
            Assert.That(_action.CanShow(null, null), Is.False);
        }

        [Test]
        public void ExecuteAction_AutomaticEquipment_DoesNothingAndReturnsFalse()
        {
            BroadsideRosterSO roster = NewSO<BroadsideRosterSO>();
            AutomaticOffensiveEquipment equipment = NewEquipmentOn(roster);
            var frozen = new FakeTargettable("frozen");
            roster.Register(equipment);
            roster.FreezeAutoChoice(equipment, frozen);

            bool executed = _action.ExecuteAction(equipment, new FakeTurnAgent());

            Assert.That(executed, Is.False);
            Assert.That(equipment.TryGetBroadsideTarget(out ITargettable target) && target == frozen, Is.True,
                "the committed target must be untouched");
        }

        // ---------------------------------------------------------------- helpers

        private static void SetSerialized(Object target, string fieldName, System.Action<SerializedProperty> write)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            Assert.That(prop, Is.Not.Null, $"{target.GetType().Name}.{fieldName} not found: was it renamed?");
            write(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private Sprite NewSprite(string name)
        {
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite sprite = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            sprite.name = name;
            return sprite;
        }

        private TurnRenderingAgentDataSO NewRenderingData(Sprite turnIcon)
        {
            TurnRenderingAgentDataSO data = NewSO<TurnRenderingAgentDataSO>();
            SetSerialized(data, "_turnAgentIcon", p => p.objectReferenceValue = turnIcon);
            return data;
        }

        /// <summary>No Awake runs, so hp starts at 0 (dead); alive = standalone max HP + Revive.</summary>
        private HealthController NewHealth(bool alive)
        {
            HealthController health = NewInactiveGameObject("health").AddComponent<HealthController>();
            if (alive)
            {
                SetSerialized(health, "_standaloneMaxHp", p => p.floatValue = 10f);
                health.Revive(10f);
            }
            Assert.That(health.IsAlive, Is.EqualTo(alive), "Precondition: health state");
            return health;
        }

        private AutomaticOffensiveEquipment NewEquipmentOn(BroadsideRosterSO roster)
        {
            AutomaticOffensiveEquipment equipment =
                NewInactiveGameObject("cannon").AddComponent<AutomaticOffensiveEquipment>();
            SetSerialized(equipment, "_broadsideRoster", p => p.objectReferenceValue = roster);
            return equipment;
        }
    }
}
