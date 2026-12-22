using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.UI.Data
{
    /// <summary>
    /// The interaction range gate of the menu actions. Spec (InteractionRangeUtils): in range means
    /// distance &lt;= range (inclusive); IsInRange is false whenever either side is not a GridElement or the agent has
    /// no AgentData; otherwise it measures the element's closest footprint cell to the agent's grid position
    /// against the agent's TurnAgentDataSO.InteractionRange.
    ///
    /// The positive path runs on real components with no Tilemap: an InteractableGridElement (inactive, no
    /// lifecycle) registered on a fresh GridStateDataSO, and a GridCharacter left at the origin (its gridPosition
    /// is never set, so its proximity hooks never run). Cells along row 0 are exactly k hexes from the origin.
    /// </summary>
    public class InteractionRangeUtilsTests : ScriptableObjectFixture
    {
        // ---------------------------------------------------------------- IsWithin

        [TestCase(0, 0, true)]   // same cell, zero range
        [TestCase(0, 1, true)]
        [TestCase(1, 1, true)]   // boundary: inclusive
        [TestCase(2, 1, false)]  // one past the boundary
        [TestCase(3, 3, true)]
        [TestCase(4, 3, false)]
        [TestCase(1, 0, false)]  // zero range only reaches the own cell
        public void IsWithin_DistanceAgainstRange_IsInclusiveOfTheRange(int distance, int range, bool expected)
        {
            bool result = InteractionRangeUtils.IsWithin(distance, range);

            Assert.That(result, Is.EqualTo(expected));
        }

        // ---------------------------------------------------------------- IsInRange: negative paths

        private sealed class PlainElement : IInteractableElement
        {
            public Transform Transform => null;
            public OutlinerHelper OutlinerHelper => null;
            public SelectionContextSO SelectionContext => null;
            public InteractableElementEventChannel ClickChannel => null;
            public void OnHoverEnter() { }
            public void OnHoverExit() { }
            public void OnClick() { }
        }

        [Test]
        public void IsInRange_ElementNotAGridElement_ReturnsFalse()
        {
            GridCharacter agent = NewAgent(range: 99);

            Assert.That(InteractionRangeUtils.IsInRange(new PlainElement(), agent), Is.False);
        }

        [Test]
        public void IsInRange_AgentNotAGridElement_ReturnsFalse()
        {
            InteractableGridElement element = NewElementAt(new Vector3Int(0, 0, 0));
            var agent = new FakeTurnAgent { AgentData = NewAgentData(range: 99) };

            Assert.That(InteractionRangeUtils.IsInRange(element, agent), Is.False);
        }

        [Test]
        public void IsInRange_NullAgent_ReturnsFalse()
        {
            InteractableGridElement element = NewElementAt(new Vector3Int(0, 0, 0));

            Assert.That(InteractionRangeUtils.IsInRange(element, null), Is.False);
        }

        [Test]
        public void IsInRange_NullElement_ReturnsFalse()
        {
            Assert.That(InteractionRangeUtils.IsInRange(null, NewAgent(range: 99)), Is.False);
        }

        [Test]
        public void IsInRange_GridAgentWithoutAgentData_ReturnsFalse()
        {
            InteractableGridElement element = NewElementAt(new Vector3Int(0, 0, 0));
            GridCharacter agent = NewInactiveGameObject("agent").AddComponent<GridCharacter>();

            Assert.That(InteractionRangeUtils.IsInRange(element, agent), Is.False);
        }

        // ---------------------------------------------------------------- IsInRange: on the grid

        /// <summary>Element at (x,0), agent at the origin: the distance is x.</summary>
        [TestCase(0, 1, true)]
        [TestCase(1, 1, true)]   // boundary
        [TestCase(2, 1, false)]
        [TestCase(3, 3, true)]   // boundary at a wider range
        [TestCase(4, 3, false)]
        public void IsInRange_BothOnTheGrid_ComparesTheDistanceWithTheAgentsInteractionRange(int x, int range, bool expected)
        {
            InteractableGridElement element = NewElementAt(new Vector3Int(x, 0, 0));
            GridCharacter agent = NewAgent(range);

            bool result = InteractionRangeUtils.IsInRange(element, agent);

            Assert.That(result, Is.EqualTo(expected));
        }

        // ---------------------------------------------------------------- helpers

        private TurnAgentDataSO NewAgentData(int range)
        {
            TurnAgentDataSO data = NewSO<TurnAgentDataSO>();
            var so = new SerializedObject(data);
            SerializedProperty prop = so.FindProperty("_interactionRange");
            Assert.That(prop, Is.Not.Null, "TurnAgentDataSO._interactionRange not found: was it renamed?");
            prop.intValue = range;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(data.InteractionRange, Is.EqualTo(range), "Precondition: the range was injected");
            return data;
        }

        private GridCharacter NewAgent(int range)
        {
            GridCharacter agent = NewInactiveGameObject("agent").AddComponent<GridCharacter>();
            var so = new SerializedObject(agent);
            so.FindProperty("_agentData").objectReferenceValue = NewAgentData(range);
            so.ApplyModifiedPropertiesWithoutUndo();
            return agent;
        }

        private InteractableGridElement NewElementAt(Vector3Int cell)
        {
            InteractableGridElement element = NewInactiveGameObject("element").AddComponent<InteractableGridElement>();
            var so = new SerializedObject(element);
            so.FindProperty("_gridStateData").objectReferenceValue = NewSO<GridStateDataSO>();
            so.ApplyModifiedPropertiesWithoutUndo();
            element.gridPosition = cell;
            return element;
        }
    }
}
