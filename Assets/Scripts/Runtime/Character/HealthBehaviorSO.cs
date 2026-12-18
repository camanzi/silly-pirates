using System.Collections.Generic;
using UnityEngine;

public abstract class HealthBehaviorSO : ScriptableObject
{
    public virtual void OnEquip(HealthController controller) { }
    public virtual void OnUnequip(HealthController controller) { }
    public virtual DamagePayload ModifyIncomingDamage(DamagePayload payload) => payload;

    /// <summary>
    /// Describes, as <see cref="DamageRule"/>s, what <see cref="ModifyIncomingDamage"/> would do to a hit right
    /// now, for <see cref="DamagePrediction"/>. Must have no side effects. Any subclass overriding
    /// ModifyIncomingDamage overrides this too, or is marked <see cref="NoDamagePredictionAttribute"/>.
    /// </summary>
    public virtual void AppendDamageRules(List<DamageRule> rules, HealthController owner) { }

    public virtual void OnDamageTaken(HealthController controller, DamagePayload payload) { }
    public virtual float ModifyHeal(float amount) => amount;
    public virtual void OnHealReceived(HealthController controller, float amount) { }
    public virtual void OnDeath(HealthController controller) { }
}
