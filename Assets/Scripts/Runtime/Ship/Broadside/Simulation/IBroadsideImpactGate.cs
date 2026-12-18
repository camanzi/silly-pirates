using System;

/// <summary>
/// Where a broadside shot hands the gameplay effect of one projectile (damage, slow...) instead of applying
/// it on the spot. The visual impact stays immediate; the effect runs when every earlier impact of the wave,
/// in the canonical order, has run — so live execution lands the hits in the same order the simulation
/// assumed. One gate per shooter in the wave: see <see cref="BroadsideImpactSequencer.GateFor"/>.
/// </summary>
public interface IBroadsideImpactGate
{
    /// <param name="shotIndex">Index of the projectile within this shooter's volley (0-based).</param>
    void Submit(int shotIndex, Action apply);

    /// <summary>The projectile will never land (it failed or was cancelled): stop waiting for it.</summary>
    void Skip(int shotIndex);

    /// <summary>Skips every projectile of this shooter not yet submitted.</summary>
    void SkipRemaining();
}
