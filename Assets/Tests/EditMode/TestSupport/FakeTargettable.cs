using UnityEngine;

namespace SillyPirates.Tests.EditMode
{
    /// <summary>
    /// A plain-class ITargettable: an identity for BroadsideIdMap / BroadsideRosterSO / BroadsidePlanSO, which
    /// only compare targets by reference. No Transform, no GameObject to destroy.
    /// </summary>
    internal sealed class FakeTargettable : ITargettable
    {
        internal readonly string Name;

        internal FakeTargettable(string name = "target") => Name = name;

        public Transform Transform => null;

        public void OnHoverEnter() { }
        public void OnHoverExit() { }
        public void OnClick() { }

        public override string ToString() => Name;
    }
}
