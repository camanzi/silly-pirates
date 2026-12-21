using NUnit.Framework;
using UnityEngine;

namespace SillyPirates.Tests.EditMode.ShipEquipment
{
    /// <summary>
    /// Spec (MissingVisualPlaceholder.Create): a cube named <see cref="MissingVisualPlaceholder.Name"/> created under
    /// the given parent with local position and rotation zero and scale one, no collider (the grid footprint belongs
    /// to the equipment root), a MeshRenderer, and one shared material for every placeholder.
    /// Every placeholder is created under a tracked parent, so tearing the parent down destroys it too.
    /// </summary>
    public class MissingVisualPlaceholderTests : ScriptableObjectFixture
    {
        private Transform _parent;

        [SetUp]
        public void SetUp()
        {
            _parent = NewInactiveGameObject("VisualRoot").transform;
            // Offsets on the parent, so a world-space placement would not look like a local identity by accident.
            _parent.position = new Vector3(3f, -2f, 5f);
            _parent.rotation = Quaternion.Euler(10f, 45f, 0f);
            _parent.localScale = new Vector3(2f, 2f, 2f);
        }

        [Test]
        public void Create_UnderParent_IsItsOnlyChildWithThePlaceholderName()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(placeholder.transform.parent, Is.SameAs(_parent));
            Assert.That(_parent.childCount, Is.EqualTo(1));
            Assert.That(placeholder.name, Is.EqualTo("[Missing Visual]"));
        }

        [Test]
        public void Create_TransformedParent_HasZeroLocalPositionAndRotation()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(placeholder.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(Quaternion.Angle(placeholder.transform.localRotation, Quaternion.identity),
                        Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Create_ScaledParent_HasUnitLocalScale()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(placeholder.transform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void Create_HasNoCollider()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(placeholder.GetComponentInChildren<Collider>(true), Is.Null);
        }

        [Test]
        public void Create_HasAMeshRendererAndACubeMesh()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(placeholder.GetComponent<MeshRenderer>(), Is.Not.Null);
            Assert.That(placeholder.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
        }

        [Test]
        public void Create_Twice_SharesOneMaterial()
        {
            GameObject first = MissingVisualPlaceholder.Create(_parent);
            GameObject second = MissingVisualPlaceholder.Create(_parent);

            Assert.That(second.GetComponent<MeshRenderer>().sharedMaterial,
                        Is.SameAs(first.GetComponent<MeshRenderer>().sharedMaterial));
        }

        /// <summary>When Unity's error shader is available (it is in the Editor), the material uses it.</summary>
        [Test]
        public void Create_ErrorShaderAvailable_UsesItForTheMaterial()
        {
            Assume.That(Shader.Find("Hidden/InternalErrorShader"), Is.Not.Null);

            Material material = MissingVisualPlaceholder.Create(_parent).GetComponent<MeshRenderer>().sharedMaterial;

            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo("Hidden/InternalErrorShader"));
        }

        /// <summary>The placeholder is a no-collider visual: it must never count as a solid collider in validation.</summary>
        [Test]
        public void Create_PlaceholderIsNotASolidColliderVisual()
        {
            GameObject placeholder = MissingVisualPlaceholder.Create(_parent);

            Assert.That(EquipmentLevelUtils.HasSolidColliders(placeholder), Is.False);
        }
    }
}
