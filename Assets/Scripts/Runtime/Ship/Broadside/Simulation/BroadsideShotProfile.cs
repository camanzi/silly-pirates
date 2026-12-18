/// <summary>
/// What one equipment's broadside shot does, reduced to the numbers the simulation needs: how many
/// projectiles (all on the same target), the raw damage of each and its element.
/// A <see cref="DamagePerShot"/> of zero means the shot never calls TakeDamage at all (the net): the
/// simulation then leaves the target's HP untouched, rather than running the damage rules on a zero hit.
/// </summary>
public readonly struct BroadsideShotProfile
{
    public readonly int ShotCount;
    public readonly float DamagePerShot;
    public readonly DamageType Element;

    public BroadsideShotProfile(int shotCount, float damagePerShot, DamageType element)
    {
        ShotCount = shotCount < 0 ? 0 : shotCount;
        DamagePerShot = damagePerShot;
        Element = element;
    }

    public bool DealsDamage => DamagePerShot > 0f;

    public DamagePayload ToPayload() => new(DamagePerShot, Element);

    public override string ToString() => $"{ShotCount}x {DamagePerShot} {Element}";
}
