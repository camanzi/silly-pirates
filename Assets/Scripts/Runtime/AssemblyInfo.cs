using System.Runtime.CompilerServices;

// The test assemblies reach a handful of `internal` setters on data ScriptableObjects whose fields are
// private + [SerializeField] (TurnAgentDataSO, and the event channels of TurnOrderDataSO / TurnStateSO).
// InternalsVisibleTo is preferred over reflection: a rename breaks the build instead of rotting silently.
[assembly: InternalsVisibleTo("SillyPirates.Tests.EditMode")]
[assembly: InternalsVisibleTo("SillyPirates.Tests.PlayMode")]

// The editor tooling (Assets/Editor, predefined Assembly-CSharp-Editor) reads editor-only seams that are not part
// of the game's API, e.g. ShipEquipment.GetPreviewVisual used by the edit-mode level visual preview.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
