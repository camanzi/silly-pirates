using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One armed equipment waiting for the next Broadside, with the target it committed to. The choice starts
/// as <see cref="BroadsideChoiceSource.None"/> and is frozen by the first plan rebuild (see BroadsidePlanner),
/// on the state predicted for the equipment's own wave.
/// </summary>
public class BroadsideEntry
{
    public AutomaticOffensiveEquipment Equipment { get; }
    public BroadsideTargetChoice Choice { get; internal set; }

    public BroadsideEntry(AutomaticOffensiveEquipment equipment, BroadsideTargetChoice choice = default)
    {
        Equipment = equipment;
        Choice = choice;
    }
}

/// <summary>
/// The automatic offensive equipment armed to fire during the ship's next turn (the "Broadside"), in awakening
/// order. Manual offensive equipment never enters it: the type only accepts <see cref="AutomaticOffensiveEquipment"/>.
///
/// Direct registration, in the same shape as <see cref="ShipOccluderRegistrySO"/>: an event channel would
/// still need a listener holding the list, and would lose the registrations made before it subscribed.
/// The equipment registers itself on awakening and unregisters when it leaves the active state (cooldown
/// after firing, an undone awakening, being disabled), so the roster never needs to be drained by hand.
///
/// Runtime state: it must be listed in CombatSession._resettables.
/// </summary>
[CreateAssetMenu(fileName = "BroadsideRoster", menuName = "Ship/Broadside/Broadside Roster")]
public class BroadsideRosterSO : ScriptableObject, ICombatSessionResettable
{
    [Header("Simulation context")]
    [Tooltip("Read by the broadside planner to list the living enemies and their turn ranks")]
    [SerializeField] private TurnOrderDataSO _turnOrder;
    [Tooltip("Grid occupancy, kept for criteria that will need it")]
    [SerializeField] private GridStateDataSO _gridState;

    private readonly List<BroadsideEntry> _entries = new();
    private readonly List<AutomaticOffensiveEquipment> _resetBuffer = new();

    /// <summary>Internal setter: test seam, the field is authored in the Inspector.</summary>
    public TurnOrderDataSO TurnOrder { get => _turnOrder; internal set => _turnOrder = value; }
    public GridStateDataSO GridState => _gridState;
    public IReadOnlyList<BroadsideEntry> Entries => _entries;

    /// <summary>
    /// Raised when the set of armed equipment changes or an override target is set/cleared. Not raised by the
    /// planner freezing an automatic choice, so a rebuild never triggers another rebuild.
    /// </summary>
    public event Action OnRosterChanged;

    /// <summary>
    /// Raised when the target committed by one equipment changes: frozen by the planner, overridden, cleared,
    /// reset by a new registration, or gone with the entry. Meant for presentation (who is this equipment aiming
    /// at): it never triggers a plan rebuild, so the planner freezing a choice cannot loop.
    /// </summary>
    public event Action<AutomaticOffensiveEquipment> OnChoiceChanged;

    // A safety net for domain reloads, not the mechanism that holds scene transitions together.
    private void OnEnable() => _entries.Clear();

    public void ResetForNewCombat()
    {
        // Notified after the clear, so a listener reading the roster finds the equipment already gone.
        _resetBuffer.Clear();
        for (int i = 0; i < _entries.Count; i++) _resetBuffer.Add(_entries[i].Equipment);

        _entries.Clear();
        OnRosterChanged?.Invoke();

        for (int i = 0; i < _resetBuffer.Count; i++) OnChoiceChanged?.Invoke(_resetBuffer[i]);
        _resetBuffer.Clear();
    }

    /// <summary>
    /// Arms the equipment with no target yet. An equipment already armed keeps its place in the firing order
    /// but loses its choice: it is re-picked by the next rebuild.
    /// </summary>
    public void Register(AutomaticOffensiveEquipment equipment)
    {
        if (equipment == null) return;

        int index = IndexOf(equipment);
        if (index >= 0) _entries[index].Choice = BroadsideTargetChoice.None;
        else _entries.Add(new BroadsideEntry(equipment));

        OnRosterChanged?.Invoke();
        OnChoiceChanged?.Invoke(equipment);
    }

    public void Unregister(AutomaticOffensiveEquipment equipment)
    {
        int index = IndexOf(equipment);
        if (index < 0) return;

        _entries.RemoveAt(index);
        OnRosterChanged?.Invoke();
        OnChoiceChanged?.Invoke(equipment);
    }

    public bool Contains(AutomaticOffensiveEquipment equipment) => IndexOf(equipment) >= 0;

    public bool TryGetChoice(AutomaticOffensiveEquipment equipment, out BroadsideTargetChoice choice)
    {
        int index = IndexOf(equipment);
        choice = index >= 0 ? _entries[index].Choice : BroadsideTargetChoice.None;
        return index >= 0;
    }

    /// <summary>
    /// Freezes the target picked automatically for an equipment that had none. No OnRosterChanged (only OnChoiceChanged): it is the
    /// planner's own output, not a change it must react to. False when the equipment is not armed or
    /// already has a choice (a frozen choice never changes here).
    /// </summary>
    internal bool FreezeAutoChoice(AutomaticOffensiveEquipment equipment, ITargettable target)
    {
        int index = IndexOf(equipment);
        if (index < 0 || target == null || _entries[index].Choice.HasChoice) return false;

        _entries[index].Choice = BroadsideTargetChoice.Auto(target);
        OnChoiceChanged?.Invoke(equipment);
        return true;
    }

    /// <summary>
    /// A mechanic overwrites the automatic aim of an armed equipment (hook for the override tranche).
    /// </summary>
    public bool SetOverrideTarget(AutomaticOffensiveEquipment equipment, ITargettable target)
    {
        int index = IndexOf(equipment);
        if (index < 0 || target == null) return false;

        _entries[index].Choice = BroadsideTargetChoice.Override(target);
        OnRosterChanged?.Invoke();
        OnChoiceChanged?.Invoke(equipment);
        return true;
    }

    /// <summary>Drops an override: the equipment is re-picked by its character on the next rebuild.</summary>
    public bool ClearOverrideTarget(AutomaticOffensiveEquipment equipment)
    {
        int index = IndexOf(equipment);
        if (index < 0 || _entries[index].Choice.Source != BroadsideChoiceSource.Override) return false;

        _entries[index].Choice = BroadsideTargetChoice.None;
        OnRosterChanged?.Invoke();
        OnChoiceChanged?.Invoke(equipment);
        return true;
    }

    /// <summary>
    /// Copies the entries into <paramref name="results"/>. Firing unregisters the equipment, so whoever iterates
    /// over the roster while shots are being executed must work on a snapshot.
    /// </summary>
    public void CopyEntries(List<BroadsideEntry> results)
    {
        results.Clear();
        results.AddRange(_entries);
    }

    private int IndexOf(AutomaticOffensiveEquipment equipment)
    {
        if (equipment == null) return -1;
        for (int i = 0; i < _entries.Count; i++)
            if (_entries[i].Equipment == equipment) return i;
        return -1;
    }
}
