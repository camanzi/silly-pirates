using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Identity and worth of an enemy part (hat, sceptre, shield...). The worth is used by the broadside's
/// satellite characters: <see cref="Evaluate"/> starts from the base Utility/Danger and runs the
/// <see cref="PartValueModifierSO"/>s in list order. Pure: it reads only the context, so the simulation can
/// re-evaluate it every wave on predicted HP. Values are not clamped.
/// </summary>
[CreateAssetMenu(fileName = "EnemyPart", menuName = "Combat/AI/Enemy Part")]
public class EnemyPartSO : ScriptableObject
{
    [Header("Presentation")]
    [Tooltip("Shown where the UI has to say \"this part\" in one picture, e.g. at the centre of an automatic equipment aiming at it. " +
             "The part's own SpriteRenderer cannot be used: its sprite is driven by the DirectionalSpriteController")]
    [SerializeField] private Sprite _icon;

    public Sprite Icon { get => _icon; internal set => _icon = value; }

    [Header("Broadside value")]
    [Tooltip("What the player gains by breaking this part (before modifiers)")]
    [SerializeField] private float _baseUtility;

    [Tooltip("How much harm this part does while it works (before modifiers)")]
    [SerializeField] private float _baseDanger;

    [Tooltip("Applied in list order on top of the base values")]
    [SerializeField] private List<PartValueModifierSO> _modifiers = new();

    public float BaseUtility { get => _baseUtility; internal set => _baseUtility = value; }
    public float BaseDanger { get => _baseDanger; internal set => _baseDanger = value; }

    /// <summary>Test seam: the list is authored in the Inspector.</summary>
    internal List<PartValueModifierSO> Modifiers => _modifiers ??= new List<PartValueModifierSO>();

    public PartValues Evaluate(in PartValueContext context)
    {
        var values = new PartValues(_baseUtility, _baseDanger);
        if (_modifiers == null) return values;

        for (int i = 0; i < _modifiers.Count; i++)
            if (_modifiers[i] != null) values = _modifiers[i].Apply(values, context);

        return values;
    }
}
