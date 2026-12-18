using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

/// <summary>
/// Plans and fires the Broadside: every automatic offensive equipment armed in the <see cref="BroadsideRosterSO"/>
/// shoots during the ship's turn, in waves defined by the <see cref="BroadsideZoneTile"/> it stands on.
///
/// Planning: it owns the <see cref="BroadsidePlanner"/>, which keeps <see cref="BroadsidePlanSO"/> up to date
/// — on every roster change, at the start of the ship's turn, on request (hover preview) and right before
/// firing. The whole broadside is deterministic, so the plan is exactly what will happen: each equipment's
/// target is picked by its <see cref="BroadsideCharacterSO"/> on the state predicted for its own wave and then
/// frozen; when a frozen target dies in an earlier wave the equipment retargets for that broadside only.
///
/// Firing order: all the equipment on priority-1 tiles fire together, and the next wave starts only once the
/// previous one has fully landed (one lazily-built <see cref="BroadsideCommand"/> per wave, processed in
/// sequence by the command queue). Inside a wave the hits land in the canonical order enforced by a
/// <see cref="BroadsideImpactSequencer"/>, the same order the simulation used. An equipment that does not
/// stand on a zone tile, or has nothing to shoot, is skipped and stays armed.
///
/// Lives next to <see cref="ShipTurnAgent"/>, which drives it, the way EnemyTurnDriver sits next to
/// HostileCharacter. It follows the same turn shape: one camera cue, threat cues, the command queue, and
/// the closing of both in a finally.
/// </summary>
public class ShipBroadsideController : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] private BroadsideRosterSO _roster;
    [Tooltip("Where the broadside forecast is published for the previews")]
    [SerializeField] private BroadsidePlanSO _plan;
    [SerializeField] private CommandQueueSO _commandQueue;

    [Header("Camera Direction")]
    [SerializeField] private CameraDirectorStateSO _cameraDirectorState;
    [SerializeField] private AbilityExecutionCueEventChannel _cameraCueChannel;
    [Tooltip("Profile of the single wide shot (ship + every living enemy) used for the whole broadside. " +
             "When empty the CameraDirector falls back to its default profile for FrameAll")]
    [SerializeField] private CameraCueProfileSO _broadsideCueProfile;
    [Tooltip("Empty child at the tip of the bow: frames the ship's front and gives the shot its heading")]
    [SerializeField] private Transform _bowAnchor;
    [Tooltip("Empty child at the tip of the stern: frames the ship's back")]
    [SerializeField] private Transform _sternAnchor;

    [Header("Threat")]
    [Tooltip("Announces every shot to its targets before the broadside starts, and closes them all at the end")]
    [SerializeField] private AbilityThreatEventChannel _threatChannel;

    [Header("Diagnostics")]
    [Tooltip("Editor/development builds: HP difference (live vs forecast) above which a wave logs a drift warning")]
    [SerializeField] [Min(0f)] private float _driftTolerance = 0.01f;

    private BroadsidePlanner _planner;

    public bool HasArmedEquipment => _roster != null && _roster.Entries.Count > 0;
    public BroadsidePlanSO Plan => _plan;

    private void Awake() => EnsurePlanner();

    private void OnEnable()
    {
        EnsurePlanner();
        if (_roster != null) _roster.OnRosterChanged += HandleRosterChanged;
        _planner.RequestRefresh();
    }

    private void OnDisable()
    {
        if (_roster != null) _roster.OnRosterChanged -= HandleRosterChanged;
    }

    private void EnsurePlanner() => _planner ??= new BroadsidePlanner(_roster, _plan, GetShipCenter);

    private Vector3 GetShipCenter() => transform.position;

    private void HandleRosterChanged() => _planner.RequestRefresh();

    /// <summary>
    /// Re-simulates the broadside on the current scene (unless it is firing). Called at the start of the ship's
    /// turn and by the hover preview: enemies acted since the last rebuild, so the forecast may have aged.
    /// Frozen targets never change here, only the damage and retargets derived from them.
    /// </summary>
    public void RequestRefresh()
    {
        EnsurePlanner();
        _planner.RequestRefresh();
    }

    /// <summary>
    /// Plans and fires the broadside, and returns once every shot has landed. Returns at once when nothing
    /// is armed or nothing can be shot. Never ends the turn itself: that stays with the caller.
    /// </summary>
    public async Awaitable ExecuteBroadsideAsync(CancellationToken token)
    {
        if (_roster == null || _commandQueue == null) return;
        if (_roster.Entries.Count == 0) return;

        EnsurePlanner();
        // Firing puts each equipment on cooldown, which unregisters it: no replanning until the end.
        _planner.IsSuspended = true;

        bool threatBegun = false;
        bool focusBegun = false;
        try
        {
            // A last rebuild on the live state: the plan we fire is the plan we show.
            BroadsidePlan plan = _planner.Rebuild(logWarnings: true);
            BroadsideIdMap map = _planner.LastMap;
            if (plan.ShotCount == 0) return;

            // One Begin per shot, before anything moves: each reactor only answers the shot aimed at it.
            var shotTargets = new List<ITargettable>();
            if (_threatChannel != null)
            {
                threatBegun = true;
                for (int w = 0; w < plan.Waves.Count; w++)
                {
                    IReadOnlyList<BroadsidePlannedShot> shots = plan.Waves[w].Shots;
                    for (int s = 0; s < shots.Count; s++)
                    {
                        AutomaticOffensiveEquipment equipment = map.GetShooter(shots[s].SlotIndex);
                        ITargettable target = map.GetTarget(shots[s].TargetId);
                        if (equipment == null || target == null) continue;
                        _threatChannel.RaiseEvent(AbilityThreatCue.Begin(equipment.BroadsideAbility, equipment,
                                                                         Repeat(target, shots[s].ShotCount)));
                    }
                }
            }

            CollectPlannedTargets(plan, map, shotTargets);
            if (_cameraDirectorState != null && _cameraCueChannel != null)
            {
                focusBegun = true;
                await _cameraDirectorState.RaiseCueAndWaitAsync(_cameraCueChannel, BuildCameraCue(shotTargets));
            }

            token.ThrowIfCancellationRequested();

            // One command per wave, built when the wave starts: the queue runs them in sequence, so a wave
            // starts only once the previous one has fully landed.
            for (int w = 0; w < plan.Waves.Count; w++)
            {
                BroadsidePlannedWave wave = plan.Waves[w];
                _commandQueue.AddCommand(new BroadsideCommand(() => BuildWave(plan, map, wave), token));
            }

            await _commandQueue.ProcessQueueAsync();
        }
        finally
        {
            // Null-guarded: this runs in a finally and must not throw over whatever brought us here.
            if (threatBegun) _threatChannel?.RaiseEvent(AbilityThreatCue.End);
            if (focusBegun) _cameraDirectorState?.EndFocus();

            _planner.IsSuspended = false;
            try { _planner.Rebuild(); }
            catch (Exception e) { Debug.LogException(e, this); }
        }
    }

    /// <summary>
    /// Creates the commands of one wave when it starts. A planned target already dead on the live state means
    /// the forecast drifted (it should never happen): logged as an error, and the character picks again among
    /// the living. Every shooter keeps its position in the sequencer, even when it ends up firing nothing.
    /// </summary>
    private BroadsideCommand.Wave BuildWave(BroadsidePlan plan, BroadsideIdMap map, BroadsidePlannedWave wave)
    {
        int count = wave.Shots.Count;
        var shotCounts = new List<int>(count);
        var equipments = new AutomaticOffensiveEquipment[count];
        var targets = new List<ITargettable>[count];

        for (int i = 0; i < count; i++)
        {
            BroadsidePlannedShot planned = wave.Shots[i];
            AutomaticOffensiveEquipment equipment = map.GetShooter(planned.SlotIndex);
            AbilityBase ability = equipment != null ? equipment.BroadsideAbility : null;

            if (equipment == null || !equipment.isActiveAndEnabled || ability is not IBroadsideAbility)
            {
                shotCounts.Add(0);
                continue;
            }

            ITargettable target = map.GetTarget(planned.TargetId);
            if (!BroadsideCandidateQuery.IsLegalTarget(equipment, ability, target))
            {
                Debug.LogError($"[{nameof(ShipBroadsideController)}] Broadside drift: the planned target of '{equipment.name}' " +
                               $"in wave {wave.Index} is no longer a legal target. Re-picking on the live state.", equipment);
                if (!_planner.TryRepickLive(equipment, out target))
                {
                    shotCounts.Add(0);
                    continue;
                }
            }

            equipments[i] = equipment;
            targets[i] = Repeat(target, planned.ShotCount);
            shotCounts.Add(planned.ShotCount);
        }

        var sequencer = new BroadsideImpactSequencer(shotCounts);
        var shots = new List<BroadsideCommand.Shot>(count);
        for (int i = 0; i < count; i++)
        {
            ICommand command = equipments[i] != null
                ? ((IBroadsideAbility)equipments[i].BroadsideAbility).CreateBroadsideCommand(equipments[i], targets[i], sequencer.GateFor(i))
                : null;
            shots.Add(new BroadsideCommand.Shot(command, 0f));
        }

        return new BroadsideCommand.Wave(shots, sequencer, () => CheckDrift(plan, map, wave.Index));
    }

    /// <summary>Editor/development only: the live HP at the end of a wave must match the forecast.</summary>
    private void CheckDrift(BroadsidePlan plan, BroadsideIdMap map, int waveIndex)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        IReadOnlyList<BroadsideTargetForecast> forecasts = plan.Forecasts;
        for (int i = 0; i < forecasts.Count; i++)
        {
            BroadsideTargetForecast forecast = forecasts[i];
            if (waveIndex >= forecast.HpAfterWave.Count) continue;

            ITargettable target = map.GetTarget(forecast.TargetId);
            var unityTarget = target as UnityEngine.Object;
            bool exists = unityTarget != null;   // Unity null: a destroyed target counts as 0 HP
            HealthController health = exists && target is IHealthOwner owner ? owner.Health : null;
            float liveHp = health != null ? health.CurrentHp : 0f;
            float expected = forecast.HpAfterWave[waveIndex];

            if (Mathf.Abs(liveHp - expected) > _driftTolerance)
                Debug.LogWarning($"[{nameof(ShipBroadsideController)}] Broadside drift after wave {waveIndex}: " +
                                 $"'{(exists ? unityTarget.name : "target #" + forecast.TargetId)}' " +
                                 $"has {liveHp} HP, the forecast said {expected}.", this);
        }
#endif
    }

    private static List<ITargettable> Repeat(ITargettable target, int count)
    {
        var list = new List<ITargettable>(Mathf.Max(0, count));
        for (int i = 0; i < count; i++) list.Add(target);
        return list;
    }

    private static void CollectPlannedTargets(BroadsidePlan plan, BroadsideIdMap map, List<ITargettable> results)
    {
        results.Clear();
        for (int w = 0; w < plan.Waves.Count; w++)
        {
            IReadOnlyList<BroadsidePlannedShot> shots = plan.Waves[w].Shots;
            for (int s = 0; s < shots.Count; s++)
            {
                ITargettable target = map.GetTarget(shots[s].TargetId);
                if (target != null && !results.Contains(target)) results.Add(target);
            }
        }
    }

    /// <summary>
    /// One wide shot for the whole broadside: the whole ship (bow and stern as fixed points) and every
    /// living enemy, not only the ones being shot, seen from the bow side. Caster-less: the ship is not an
    /// interactable, and the bow/stern points already put it in the frame. The heading (stern to bow) lets
    /// the profile aim the shot relative to the ship rather than to the world.
    /// When an anchor is missing the shot degrades to the ship's position and the authored angle.
    /// </summary>
    private AbilityExecutionCue BuildCameraCue(List<ITargettable> plannedTargets)
    {
        var enemies = new List<ITargettable>();
        BroadsideCandidateQuery.CollectLivingEnemies(_roster != null ? _roster.TurnOrder : null, enemies);

        // Never an empty frame: should the turn queue yield nothing, the shot targets fall back on the
        // planned targets.
        if (enemies.Count == 0) enemies.AddRange(plannedTargets);

        List<Vector3> shipPoints;
        Vector3? heading = null;
        if (_bowAnchor != null && _sternAnchor != null)
        {
            shipPoints = new List<Vector3>(2) { _bowAnchor.position, _sternAnchor.position };
            heading = _bowAnchor.position - _sternAnchor.position;
        }
        else
        {
            Debug.LogWarning($"[{nameof(ShipBroadsideController)}] Bow/stern anchors not assigned: the broadside " +
                             "shot frames the ship's pivot from the authored camera angle.", this);
            shipPoints = new List<Vector3>(1) { transform.position };
        }

        return new AbilityExecutionCue(null, null, enemies, shipPoints, null)
        {
            CueTypeOverride = CameraCueType.FrameAll,
            ProfileOverride = _broadsideCueProfile,
            ShotHeading = heading
        };
    }
}
