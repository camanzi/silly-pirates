using System.Collections.Generic;

/// <summary>
/// An equipment ability that can be fired by the ship's Broadside, with no crew member driving it.
///
/// The player-facing <see cref="AbilityBase.CreateCommand"/> reads the targets from the shared
/// SelectionContextSO; the broadside instead hands over its own list, aimed automatically through the
/// equipment's <see cref="BroadsideCharacterSO"/>. Readiness (<see cref="AbilityBase.CanExecute"/>) is
/// deliberately bypassed: it checks the player's selection, which plays no part here. Per-target legality
/// still goes through <see cref="AbilityBase.IsValidTarget"/> (see <see cref="BroadsideCandidateQuery"/>).
/// </summary>
public interface IBroadsideAbility
{
    /// <summary>What the shot does, for the broadside simulation. Must match what the command will do.</summary>
    BroadsideShotProfile GetBroadsideShotProfile(IInteractableElement caster);

    /// <param name="targets">Owned by the command from now on: pass a fresh list, never a shared one.</param>
    /// <param name="gate">Where each projectile hands its gameplay effect, in canonical order. Null applies it
    /// on impact, as for the player's abilities.</param>
    ICommand CreateBroadsideCommand(IInteractableElement caster, List<ITargettable> targets, IBroadsideImpactGate gate);
}
