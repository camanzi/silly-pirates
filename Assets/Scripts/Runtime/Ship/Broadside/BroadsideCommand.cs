using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

/// <summary>
/// One wave of the Broadside as a single command: every shot starts after its own delay and they all fly
/// together. Each shot is started without being awaited and its Awaitable kept, then all of them are awaited
/// in turn — the same scheme ShootCommand uses for the projectiles of a multishot. ShootCommand/NetThrowCommand
/// keep their state per instance, so running several at once is safe.
///
/// The wave can be built lazily (<see cref="BroadsideCommand(Func{Wave}, CancellationToken)"/>): the shots are
/// then created when the wave starts, i.e. after every earlier wave has landed, so a target that died in the
/// meantime can still be replaced. With a <see cref="BroadsideImpactSequencer"/> the effects land in canonical
/// order; the sequencer is flushed when the wave ends, whatever happened to the single shots.
/// </summary>
public class BroadsideCommand : ICommand
{
    public readonly struct Shot
    {
        public readonly ICommand Command;
        public readonly float StartDelay;

        public Shot(ICommand command, float startDelay)
        {
            Command = command;
            StartDelay = startDelay;
        }
    }

    /// <summary>
    /// A wave ready to run. Shots[i] is the shooter at position i of the sequencer (a null Command keeps the
    /// position with nothing to fire). <see cref="OnLanded"/> runs after the flush, even after a failure.
    /// </summary>
    public sealed class Wave
    {
        public readonly List<Shot> Shots;
        public readonly BroadsideImpactSequencer Sequencer;
        public readonly Action OnLanded;

        public Wave(List<Shot> shots, BroadsideImpactSequencer sequencer = null, Action onLanded = null)
        {
            Shots = shots ?? new List<Shot>();
            Sequencer = sequencer;
            OnLanded = onLanded;
        }
    }

    private readonly Func<Wave> _buildWave;
    private readonly CancellationToken _token;
    private readonly List<Awaitable> _running = new();
    private Wave _wave;

    public BroadsideCommand(List<Shot> shots, CancellationToken token)
    {
        _wave = new Wave(shots);
        _token = token;
    }

    /// <param name="buildWave">Called once, when the command starts executing.</param>
    public BroadsideCommand(Func<Wave> buildWave, CancellationToken token)
    {
        _buildWave = buildWave;
        _token = token;
    }

    /// <summary>The shots of the wave; 0 for a lazy wave not yet built.</summary>
    public int ShotCount => _wave?.Shots.Count ?? 0;

    public async Awaitable ExecuteAsync()
    {
        _wave ??= _buildWave?.Invoke() ?? new Wave(null);

        try
        {
            _running.Clear();
            for (int i = 0; i < _wave.Shots.Count; i++)
                _running.Add(RunShotAsync(_wave.Shots[i], i));

            for (int i = 0; i < _running.Count; i++)
                await _running[i];
        }
        finally
        {
            _wave.Sequencer?.FlushRemaining();
            try { _wave.OnLanded?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    private async Awaitable RunShotAsync(Shot shot, int position)
    {
        try
        {
            if (shot.StartDelay > 0f)
                await Awaitable.WaitForSecondsAsync(shot.StartDelay, _token);

            if (shot.Command != null)
                await shot.Command.ExecuteAsync();
        }
        catch (OperationCanceledException)
        {
            SkipPosition(position);
            throw;
        }
        catch (Exception e)
        {
            // One broken shot must not stall the rest of the wave behind it in the canonical order.
            Debug.LogException(e);
            SkipPosition(position);
        }
    }

    private void SkipPosition(int position)
    {
        BroadsideImpactSequencer sequencer = _wave?.Sequencer;
        if (sequencer != null && position < sequencer.PositionCount) sequencer.SkipRemaining(position);
    }

    public void Undo()
    {
        if (_wave == null) return;
        for (int i = _wave.Shots.Count - 1; i >= 0; i--)
            _wave.Shots[i].Command?.Undo();
    }
}
