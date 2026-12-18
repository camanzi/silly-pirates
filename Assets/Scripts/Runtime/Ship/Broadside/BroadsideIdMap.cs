using System.Collections.Generic;

/// <summary>
/// Links the numbers of one simulation snapshot back to the scene: target id → <see cref="ITargettable"/>
/// and shooter slot → <see cref="AutomaticOffensiveEquipment"/>. Ids and slots are list indices, valid only for the
/// snapshot (and the plan) they were built with.
/// </summary>
public sealed class BroadsideIdMap
{
    private readonly List<ITargettable> _targets = new();
    private readonly List<AutomaticOffensiveEquipment> _shooters = new();

    public int TargetCount => _targets.Count;
    public int ShooterCount => _shooters.Count;

    public void Clear()
    {
        _targets.Clear();
        _shooters.Clear();
    }

    /// <summary>Registers a target and returns its id (the existing one when already registered).</summary>
    public int AddTarget(ITargettable target)
    {
        int id = IdOf(target);
        if (id >= 0) return id;
        _targets.Add(target);
        return _targets.Count - 1;
    }

    /// <summary>Registers a shooter and returns its slot (the existing one when already registered).</summary>
    public int AddShooter(AutomaticOffensiveEquipment equipment)
    {
        int slot = SlotOf(equipment);
        if (slot >= 0) return slot;
        _shooters.Add(equipment);
        return _shooters.Count - 1;
    }

    /// <summary>-1 when the target is not in the snapshot.</summary>
    public int IdOf(ITargettable target)
    {
        if (target == null) return -1;
        for (int i = 0; i < _targets.Count; i++)
            if (ReferenceEquals(_targets[i], target)) return i;
        return -1;
    }

    /// <summary>-1 when the equipment is not in the snapshot.</summary>
    public int SlotOf(AutomaticOffensiveEquipment equipment)
    {
        if (ReferenceEquals(equipment, null)) return -1;
        for (int i = 0; i < _shooters.Count; i++)
            if (ReferenceEquals(_shooters[i], equipment)) return i;
        return -1;
    }

    public ITargettable GetTarget(int id) => id >= 0 && id < _targets.Count ? _targets[id] : null;
    public AutomaticOffensiveEquipment GetShooter(int slot) => slot >= 0 && slot < _shooters.Count ? _shooters[slot] : null;
}
