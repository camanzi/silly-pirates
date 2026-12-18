using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

public class NetThrowCommand : ICommand
{
    private readonly IInteractableElement _caster;
    private readonly List<ITargettable> _targets;
    private readonly GameObject _projectilePrefab;
    private readonly int _cooldown;
    private readonly SlowPassiveSO _slowPassiveSO;
    private readonly TrajectoryConfigsSO _trajectoryConfigData;
    private readonly VFXController _muzzleVfx;
    private readonly VfxCueEventChannel _vfxChannel;

    private readonly List<Awaitable> _flightTasks = new();

    private static readonly Vector3 ProjectileScale = new(0.8f, 0.8f, 1.4f);

    public NetThrowCommand(
        IInteractableElement caster,
        List<ITargettable> targets,
        GameObject projectilePrefab,
        int cooldown,
        SlowPassiveSO slowPassiveSO,
        TrajectoryConfigsSO trajectoryConfigData,
        VFXController muzzleVfx = null,
        VfxCueEventChannel vfxChannel = null)
    {
        _caster = caster;
        _targets = targets;
        _projectilePrefab = projectilePrefab;
        _cooldown = cooldown;
        _slowPassiveSO = slowPassiveSO;
        _trajectoryConfigData = trajectoryConfigData;
        _muzzleVfx = muzzleVfx;
        _vfxChannel = vfxChannel;
    }

    private Transform _muzzle;
    private Transform Muzzle => _muzzle != null ? _muzzle : (_muzzle = MuzzleUtils.Resolve(_caster));

    public async Awaitable ExecuteAsync()
    {
        if (_caster is IAwakable awakable)
            awakable.ConsumeAllAwakeningPoints();

        if (_caster is IAwakable awakableElement) awakableElement.Cooldown = _cooldown;

        _flightTasks.Clear();

        for (int i = 0; i < _targets.Count; i++)
        {
            var target = _targets[i];

            // Turns the barrel towards each target picked by the player before firing at it.
            await EquipmentAim.AimAt(_caster, target.Transform.position);

            _flightTasks.Add(LaunchProjectile(target));

            if (i < _targets.Count - 1)
                await Awaitable.WaitForSecondsAsync(0.3f);
        }

        await ManualWaitForAll(_flightTasks);
    }

    private class ProjectileState
    {
        public Transform Projectile;
        public Vector3 Start, ControlPoint, End;
        public ProjectileState(Transform p, Vector3 s, Vector3 cp, Vector3 e)
        { Projectile = p; Start = s; ControlPoint = cp; End = e; }
    }

    private async Awaitable LaunchProjectile(ITargettable target)
    {
        Transform muzzle = Muzzle;
        var projectile = GameObject.Instantiate(_projectilePrefab, muzzle.position, Quaternion.identity);
        var projectileComponent = projectile.GetComponent<Projectile>();

        Vector3 start = muzzle.position;
        Vector3 end = target.Transform.position;
        Vector3 controlPoint = (start + end) / 2 + Vector3.up * _trajectoryConfigData.Height;

        if (_caster is ShipEquipment equipment) equipment.OnCommandExecuted?.Invoke();

        if (_muzzleVfx != null && _vfxChannel != null)
            _vfxChannel.RaiseEvent(VfxCue.At(_muzzleVfx, start, muzzle.rotation));

        var state = new ProjectileState(projectile.transform, start, controlPoint, end);
        await Tween.Custom(state, 0f, 1f, duration: _trajectoryConfigData.TravelDuration, ease: Ease.Linear,
            onValueChange: static (s, t) =>
            {
                Vector3 cur = MathUtils.EvaluateBezierPoint(t, s.Start, s.ControlPoint, s.End);
                s.Projectile.LookAt(MathUtils.EvaluateBezierPoint(t + 0.01f, s.Start, s.ControlPoint, s.End));
                s.Projectile.position = cur;
                s.Projectile.localScale = ProjectileScale;
            });

        HandleImpact(projectile, projectileComponent, target);
    }

    private void HandleImpact(GameObject projectile, Projectile projectileComponent, ITargettable target)
    {
        ApplySlow(target);

        projectileComponent?.PlayImpactEffect();
        GameObject.Destroy(projectile);
    }

    private void ApplySlow(ITargettable target)
    {
        PassiveAbilityController passiveController = null;

        if (target is HostileCharacter hostile && hostile != null)
            passiveController = hostile.PassiveAbilityController;
        else if (target is GridCharacter gridCharacter && gridCharacter != null)
            passiveController = gridCharacter.PassiveAbilityController;

        if (passiveController != null)
            passiveController.AddPassive(Object.Instantiate(_slowPassiveSO));
    }

    private async Awaitable ManualWaitForAll(List<Awaitable> awaitables)
    {
        for (int i = 0; i < awaitables.Count; i++)
            await awaitables[i];
    }

    public void Undo() { }
}
