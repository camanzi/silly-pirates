/// <summary>
/// A living enemy part found by <see cref="BroadsideCandidateQuery.CollectLivingParts"/>: the targettable
/// object, the part's data, its health and the body that owns it.
/// </summary>
public readonly struct BroadsidePartCandidate
{
    public readonly ITargettable Target;
    public readonly EnemyPartSO Part;
    public readonly HealthController Health;
    public readonly HostileCharacter Owner;

    public BroadsidePartCandidate(ITargettable target, EnemyPartSO part, HealthController health, HostileCharacter owner)
    {
        Target = target;
        Part = part;
        Health = health;
        Owner = owner;
    }
}
