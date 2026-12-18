using System;
using System.Collections.Generic;

/// <summary>One projectile of a wave: the shooter's position in the wave and the projectile's index in its volley.</summary>
public readonly struct BroadsideImpactKey : IEquatable<BroadsideImpactKey>
{
    public readonly int Position;
    public readonly int ShotIndex;

    public BroadsideImpactKey(int position, int shotIndex)
    {
        Position = position;
        ShotIndex = shotIndex;
    }

    public bool Equals(BroadsideImpactKey other) => Position == other.Position && ShotIndex == other.ShotIndex;
    public override bool Equals(object obj) => obj is BroadsideImpactKey other && Equals(other);
    public override int GetHashCode() => (Position * 397) ^ ShotIndex;
    public override string ToString() => $"(pos {Position}, shot {ShotIndex})";
}

/// <summary>
/// The canonical order of the impacts inside one wave, the single definition shared by the simulator and by
/// <see cref="BroadsideImpactSequencer"/>: by projectile index first (every shooter's first projectile, then
/// every second one...), then by position in the wave. It matches the real timing — inside a wave every
/// shooter starts together and fires its volley one projectile at a time.
/// </summary>
public static class BroadsideImpactOrder
{
    /// <summary>
    /// Fills <paramref name="result"/> (cleared first) with every impact of a wave whose shooters fire
    /// <paramref name="shotCounts"/>[position] projectiles each. Negative counts count as zero.
    /// </summary>
    public static void Build(IReadOnlyList<int> shotCounts, List<BroadsideImpactKey> result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));
        result.Clear();
        if (shotCounts == null) return;

        int maxShots = 0;
        for (int p = 0; p < shotCounts.Count; p++)
            if (shotCounts[p] > maxShots) maxShots = shotCounts[p];

        for (int shot = 0; shot < maxShots; shot++)
            for (int p = 0; p < shotCounts.Count; p++)
                if (shot < shotCounts[p]) result.Add(new BroadsideImpactKey(p, shot));
    }
}
