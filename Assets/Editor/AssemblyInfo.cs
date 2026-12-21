using System.Runtime.CompilerServices;

// The EditMode tests reach the editor tooling's internal seams (e.g. EquipmentVisualPreviewer) directly.
// InternalsVisibleTo is preferred over reflection: a rename breaks the build instead of rotting silently.
[assembly: InternalsVisibleTo("SillyPirates.Tests.EditMode")]
