using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

public class ShootCommand : ICommand
{
    private IInteractableElement _caster;
    private List<ITargettable> _targets;
    private DamageTypeProjectileConfigSO _projectileConfig;
    private int _cooldown;

    private TrajectoryConfigsSO _trajectoryConfigData;
    private readonly int _baseDMG;
    private readonly DamageType _baseDMGType;

    private readonly SoundEventSO _fireSfx;
    private readonly SfxCueEventChannel _sfxChannel;
    private readonly VFXController _muzzleVfx;
    private readonly VfxCueEventChannel _vfxChannel;

    // Broadside only: the damage of each projectile is handed here instead of landing on impact.
    private readonly IBroadsideImpactGate _impactGate;

    private readonly List<Awaitable> _flightTasks = new();

    private static readonly Vector3 ProjectileScale = new(0.8f, 0.8f, 1.4f);

    public ShootCommand(IInteractableElement caster, List<ITargettable> targets, DamageTypeProjectileConfigSO projectileConfig, int cooldown, int baseDMG, DamageType baseDMGType, TrajectoryConfigsSO trajectoryConfigData,
        SoundEventSO fireSfx = null, SfxCueEventChannel sfxChannel = null, VFXController muzzleVfx = null, VfxCueEventChannel vfxChannel = null,
        IBroadsideImpactGate impactGate = null)
    {
        _impactGate = impactGate;
        _caster = caster;
        _targets = targets;
        _projectileConfig = projectileConfig;
        _cooldown = cooldown;
        _baseDMG = baseDMG;
        _baseDMGType = baseDMGType;
        _trajectoryConfigData = trajectoryConfigData;
        _fireSfx = fireSfx;
        _sfxChannel = sfxChannel;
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

        try
        {
            for (int i = 0; i < _targets.Count; i++)
            {
                var target = _targets[i];

                // Already aimed by the broadside preview in the usual case: the tween then ends at once.
                await EquipmentAim.AimAt(_caster, target.Transform.position);

                _flightTasks.Add(LaunchProjectile(target, i));

                if (i < _targets.Count - 1)
                    await Awaitable.WaitForSecondsAsync(0.3f);
            }

            await ManualWaitForAll(_flightTasks);
        }
        finally
        {
            // A volley cut short must not leave the broadside waiting for projectiles that will never land.
            _impactGate?.SkipRemaining();
        }
    }

    private class ProjectileState
    {
        public Transform Projectile;
        public Vector3 Start, ControlPoint, End;
        public ProjectileState(Transform p, Vector3 s, Vector3 cp, Vector3 e)
        { Projectile = p; Start = s; ControlPoint = cp; End = e; }
    }

    // Shared with ShootWithEquipmentAbility.ResolveDamageElement: the element announced to the reactors
    // before the impact has to be the same one that actually lands here.
    private DamageType ResolveDMGType() => DamageTypeResolver.Resolve(_caster, _baseDMGType);

    private async Awaitable LaunchProjectile(ITargettable target, int shotIndex)
    {
        DamageType effectiveType = ResolveDMGType();
        Transform muzzle = Muzzle;
        var projectile = GameObject.Instantiate(_projectileConfig.GetPrefab(effectiveType), muzzle.position, Quaternion.identity);
        var projectileComponent = projectile.GetComponent<Projectile>();

        Vector3 start = muzzle.position;
        Vector3 end = target.Transform.position;
        Vector3 controlPoint = (start + end) / 2 + Vector3.up * _trajectoryConfigData.Height;

        if (_caster is ShipEquipment equipment) equipment.OnCommandExecuted.Invoke();

        // The boom lands on the frame of the shot, not at the start of the ability.
        if (_fireSfx != null && _sfxChannel != null)
            _sfxChannel.RaiseEvent(SfxCue.At(_fireSfx, start));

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

        HandleImpact(projectile, projectileComponent, target, shotIndex);
    }

    private void HandleImpact(GameObject projectile, Projectile projectileComponent, ITargettable target, int shotIndex)
    {
        // Shots always land: there is no hit chance.
        if (target is IHealthOwner healthOwner)
        {
            var payload = new DamagePayload(_baseDMG, ResolveDMGType());
            if (_impactGate != null)
                _impactGate.Submit(shotIndex, () =>
                {
                    HealthController health = healthOwner.Health;
                    if (health != null) health.TakeDamage(payload);
                });
            else
                healthOwner.Health.TakeDamage(payload);
        }
        else
        {
            _impactGate?.Skip(shotIndex);
        }

        // The visual impact is immediate either way: only the damage may wait for its turn.
        projectileComponent?.PlayImpactEffect();
        GameObject.Destroy(projectile);
    }

    private async Awaitable ManualWaitForAll(List<Awaitable> awaitables)
    {
        for (int i = 0; i < awaitables.Count; i++)
            await awaitables[i];
    }

    public void Undo() { }
}
