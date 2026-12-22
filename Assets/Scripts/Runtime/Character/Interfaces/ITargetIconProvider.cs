using UnityEngine;

/// <summary>
/// A target that can show itself in one picture, for UI that has to say "this one" (e.g. the centre of an
/// automatic equipment aiming at it). Turn agents need not implement it: their
/// <see cref="TurnRenderingAgentDataSO.TurnAgentIcon"/> is used as the fallback.
/// </summary>
public interface ITargetIconProvider
{
    /// <summary>Null when no icon is authored.</summary>
    Sprite TargetIcon { get; }
}
