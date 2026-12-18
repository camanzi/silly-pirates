using System;
using UnityEngine;

/// <summary>What one armed equipment is predicted to do in the next broadside, in scene terms.</summary>
public readonly struct BroadsideShotPreview
{
    public readonly AutomaticOffensiveEquipment Equipment;
    public readonly ITargettable Target;
    public readonly BroadsidePlannedShot Shot;

    /// <summary>The wave in which the target dies, -1 when it survives the broadside.</summary>
    public readonly int TargetDeathWave;

    public BroadsideShotPreview(AutomaticOffensiveEquipment equipment, ITargettable target, BroadsidePlannedShot shot, int targetDeathWave)
    {
        Equipment = equipment;
        Target = target;
        Shot = shot;
        TargetDeathWave = targetDeathWave;
    }

    public int WaveIndex => Shot.WaveIndex;
    public int ShotCount => Shot.ShotCount;
    public bool Retargeted => Shot.Retargeted;
    public BroadsideChoiceSource ChoiceSource => Shot.ChoiceSource;
    public float TotalPredictedAmount => Shot.TotalAmount;
    public bool TargetPredictedToDie => TargetDeathWave >= 0;
}

/// <summary>
/// The latest broadside forecast, shared with whoever shows it (trajectory preview, HUD). Written only by
/// the BroadsidePlanner owned by <see cref="ShipBroadsideController"/>; everyone else reads and listens to
/// <see cref="OnPlanChanged"/>.
///
/// Runtime state: it must be listed in CombatSession._resettables.
/// </summary>
[CreateAssetMenu(fileName = "BroadsidePlan", menuName = "Ship/Broadside/Broadside Plan")]
public class BroadsidePlanSO : ScriptableObject, ICombatSessionResettable
{
    private BroadsideIdMap _map = new();

    public BroadsidePlan Current { get; private set; } = BroadsidePlan.Empty;

    /// <summary>Bumped on every publish or reset: a cheap "has it changed since I last looked" check.</summary>
    public int Version { get; private set; }

    public event Action OnPlanChanged;

    // A safety net for domain reloads, not the mechanism that holds scene transitions together.
    private void OnEnable() => Clear();

    public void ResetForNewCombat()
    {
        Clear();
        Version++;
        OnPlanChanged?.Invoke();
    }

    /// <summary>Replaces the plan. The SO takes ownership of both objects: never mutate them afterwards.</summary>
    internal void Publish(BroadsidePlan plan, BroadsideIdMap map)
    {
        Current = plan ?? BroadsidePlan.Empty;
        _map = map ?? new BroadsideIdMap();
        Version++;
        OnPlanChanged?.Invoke();
    }

    /// <summary>The planned shot of an armed equipment. False when it is not armed or has nothing to shoot.</summary>
    public bool TryGetShot(AutomaticOffensiveEquipment equipment, out BroadsideShotPreview preview)
    {
        preview = default;
        int slot = _map.SlotOf(equipment);
        if (slot < 0 || !Current.TryGetShot(slot, out BroadsidePlannedShot shot)) return false;

        BroadsideTargetForecast forecast = Current.FindForecast(shot.TargetId);
        preview = new BroadsideShotPreview(equipment, _map.GetTarget(shot.TargetId), shot,
                                           forecast != null ? forecast.PredictedDeathWave : -1);
        return true;
    }

    /// <summary>The HP a target is predicted to have once the whole broadside has landed. False when it is not in the plan.</summary>
    public bool TryGetPredictedFinalHp(ITargettable target, out float hp)
    {
        hp = 0f;
        int id = _map.IdOf(target);
        BroadsideTargetForecast forecast = id >= 0 ? Current.FindForecast(id) : null;
        if (forecast == null) return false;

        hp = forecast.FinalHp;
        return true;
    }

    public bool TryGetForecast(ITargettable target, out BroadsideTargetForecast forecast)
    {
        int id = _map.IdOf(target);
        forecast = id >= 0 ? Current.FindForecast(id) : null;
        return forecast != null;
    }

    private void Clear()
    {
        Current = BroadsidePlan.Empty;
        _map = new BroadsideIdMap();
    }
}
