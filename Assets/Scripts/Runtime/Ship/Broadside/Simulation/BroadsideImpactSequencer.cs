using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the live hits of one wave land in the canonical order the simulation assumed
/// (<see cref="BroadsideImpactOrder"/>), whatever order the projectiles actually arrive in. A projectile
/// arriving early hands its effect over (<see cref="Submit"/>) and the effect runs as soon as every impact
/// before it has run or been skipped. Nothing waits on time: at the end of the wave
/// <see cref="FlushRemaining"/> runs whatever is still pending, so a lost projectile can delay a number by a
/// few frames but never swallow a hit.
///
/// Plain C#, one instance per wave, no Unity dependency other than the error log.
/// </summary>
public sealed class BroadsideImpactSequencer
{
    private enum Status : byte { Waiting, Submitted, Done }

    private readonly List<BroadsideImpactKey> _order = new();
    private readonly int[] _shotCounts;
    private readonly int[][] _indexOf;   // [position][shotIndex] → canonical index
    private readonly Status[] _status;
    private readonly Action[] _pending;
    private readonly Gate[] _gates;

    private int _next;
    private bool _draining;

    public BroadsideImpactSequencer(IReadOnlyList<int> shotCountsByPosition)
    {
        int positions = shotCountsByPosition?.Count ?? 0;
        _shotCounts = new int[positions];
        for (int p = 0; p < positions; p++) _shotCounts[p] = Math.Max(0, shotCountsByPosition[p]);

        BroadsideImpactOrder.Build(_shotCounts, _order);

        _indexOf = new int[positions][];
        for (int p = 0; p < positions; p++) _indexOf[p] = new int[_shotCounts[p]];
        for (int c = 0; c < _order.Count; c++) _indexOf[_order[c].Position][_order[c].ShotIndex] = c;

        _status = new Status[_order.Count];
        _pending = new Action[_order.Count];
        _gates = new Gate[positions];
    }

    public int PositionCount => _shotCounts.Length;
    public int ImpactCount => _order.Count;

    /// <summary>Every expected impact has run or been skipped.</summary>
    public bool IsComplete => _next >= _order.Count;

    /// <summary>The canonical order this sequencer enforces.</summary>
    public IReadOnlyList<BroadsideImpactKey> Order => _order;

    /// <summary>The gate handed to the shooter at <paramref name="position"/> in the wave.</summary>
    public IBroadsideImpactGate GateFor(int position)
    {
        if (position < 0 || position >= _gates.Length) throw new ArgumentOutOfRangeException(nameof(position));
        return _gates[position] ??= new Gate(this, position);
    }

    /// <summary>
    /// Hands over the effect of one impact. Runs it now if it is next in line (and then every later one
    /// already waiting), otherwise holds it. An impact outside the expected set, or submitted twice, runs at once.
    /// </summary>
    public void Submit(int position, int shotIndex, Action apply)
    {
        if (!TryGetIndex(position, shotIndex, out int index) || _status[index] != Status.Waiting)
        {
            Debug.LogWarning($"[{nameof(BroadsideImpactSequencer)}] Unexpected impact {new BroadsideImpactKey(position, shotIndex)}: applied at once.");
            Run(apply);
            return;
        }

        _status[index] = Status.Submitted;
        _pending[index] = apply;
        Drain();
    }

    /// <summary>The impact will never come: stop waiting for it.</summary>
    public void Skip(int position, int shotIndex)
    {
        if (!TryGetIndex(position, shotIndex, out int index) || _status[index] != Status.Waiting) return;
        _status[index] = Status.Done;
        Drain();
    }

    /// <summary>Skips every impact of that position still not submitted.</summary>
    public void SkipRemaining(int position)
    {
        if (position < 0 || position >= _shotCounts.Length) return;
        for (int shot = 0; shot < _shotCounts[position]; shot++)
        {
            int index = _indexOf[position][shot];
            if (_status[index] == Status.Waiting) _status[index] = Status.Done;
        }
        Drain();
    }

    /// <summary>End of the wave: runs every held effect in canonical order and stops waiting for the rest.</summary>
    public void FlushRemaining()
    {
        for (int i = _next; i < _order.Count; i++)
            if (_status[i] == Status.Waiting) _status[i] = Status.Done;
        Drain();
    }

    private void Drain()
    {
        // An effect may cause another submit (a death cascading into something): the outer loop picks it up.
        if (_draining) return;
        _draining = true;
        try
        {
            while (_next < _order.Count && _status[_next] != Status.Waiting)
            {
                int index = _next++;
                if (_status[index] != Status.Submitted) continue;

                Action apply = _pending[index];
                _pending[index] = null;
                _status[index] = Status.Done;
                Run(apply);
            }
        }
        finally
        {
            _draining = false;
        }
    }

    private static void Run(Action apply)
    {
        if (apply == null) return;
        try { apply(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    private bool TryGetIndex(int position, int shotIndex, out int index)
    {
        index = -1;
        if (position < 0 || position >= _shotCounts.Length) return false;
        if (shotIndex < 0 || shotIndex >= _shotCounts[position]) return false;
        index = _indexOf[position][shotIndex];
        return true;
    }

    private sealed class Gate : IBroadsideImpactGate
    {
        private readonly BroadsideImpactSequencer _owner;
        private readonly int _position;

        public Gate(BroadsideImpactSequencer owner, int position)
        {
            _owner = owner;
            _position = position;
        }

        public void Submit(int shotIndex, Action apply) => _owner.Submit(_position, shotIndex, apply);
        public void Skip(int shotIndex) => _owner.Skip(_position, shotIndex);
        public void SkipRemaining() => _owner.SkipRemaining(_position);
    }
}
