using System.Collections.Generic;
using UnityEngine;

public abstract class AbilityBase : ScriptableObject
{
    [Header("Dependences")]
    [SerializeField] protected GridStateDataSO _gridStateData;
    [SerializeField] protected SelectionContextSO _selectionCtx;
    
    [Header("Ability Base Configs")]
    [SerializeField] protected bool showTrajectory;
    [SerializeField] protected TrajectoryConfigsSO trajectoryConfigData;

    [Header("UI Rendering")]
    [SerializeField] private Sprite _icon;
    [Tooltip("The name shown in tooltips (e.g. the equipment ability card).")]
    [SerializeField] private string _displayName;
    [Tooltip("Shown in tooltips. {token} inserts a value of this ability (see IDescriptionTokenSource), " +
             "[keyword_id] or [keyword_id|text] inserts a highlighted keyword that opens its own panel on hover. " +
             "Write {{ or [[ for a literal brace or bracket.")]
    [SerializeField, TextArea(2, 6)] private string _description;

    [Header("Camera Direction")]
    [SerializeField] private CameraCueType _cameraCue = CameraCueType.FramePair;
    [SerializeField] private CameraCueProfileSO _cameraCueProfile;

    [Header("Audio")]
    [Tooltip("Only needed by abilities that hand the channel to their own commands for precisely timed SFX")]
    [SerializeField] protected SfxCueEventChannel _sfxChannel;
    [Tooltip("Generic cast sound, played on entering the execution state")]
    [SerializeField] private SoundEventSO _castSfx;

    [Header("VFX")]
    [Tooltip("Only needed by abilities that hand the channel to their own commands for precisely timed VFX")]
    [SerializeField] protected VfxCueEventChannel _vfxChannel;

    public Sprite Icon => _icon;
    /// <summary>The authored display name, or the asset name when none was written.</summary>
    public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
    /// <summary>The raw description template: run it through <see cref="DescriptionFormatter"/> before showing it.</summary>
    public string Description => _description;
    public virtual CameraCueType CameraCue => _cameraCue;
    public virtual CameraCueProfileSO CameraCueProfile => _cameraCueProfile;
    public virtual SoundEventSO CastSfx => _castSfx;
    public SfxCueEventChannel SfxChannel => _sfxChannel;
    public VfxCueEventChannel VfxChannel => _vfxChannel;
    public bool ShowTrajectory => showTrajectory;
    public TrajectoryConfigsSO TrajectoryConfigData => trajectoryConfigData;
    public virtual int ActionPointCost => 0;
    public virtual int GetMovementPointCost(AbilityPreviewData previewData, ref object cache) => 0;

    public abstract AbilityPreviewData GetPreviewData(IInteractableElement caster, TargetingData targetingData, ref object cache);

    public abstract ICommand CreateCommand(IInteractableElement caster, TargetingData? targetingData, ref object cache);

    public abstract bool CanExecute(IInteractableElement caster, TargetingData? targetingData, ref object cache);

    public virtual bool IsValidTarget(IInteractableElement caster, TargetingData? targetingData, ref object cache) => true;

    public virtual bool IsPhaseCommand(ICommand command) => false;

    public virtual bool RequiresTargeting => true;

    public virtual void OnTargetingExit(IInteractableElement caster, ref object cache) { }

}
