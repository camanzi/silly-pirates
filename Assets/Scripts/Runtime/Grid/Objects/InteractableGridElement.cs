using System;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(OutlinerHelper))]
public class InteractableGridElement : GridElement, ISelectable, IInteractableElement
{
    [Header("Dependencies")]
    [SerializeField] private SelectionContextSO _selectionContext;

    [Header("Event channels")]
    [SerializeField] protected InteractableElementEventChannel _elementClickedChannel;

    [Header("Proximity Logic")]
    [SerializeField] protected InteractableProximityEventChannel _proximityChannel;
    [Space]
    [SerializeField] private UnityEvent<bool> OnProximityChanged;
    protected AbilityController AbilityController;
    public AbilityBase DefaultCharacterAbility => AbilityController.DefaultAbility;

    public Transform Transform => transform;
    public OutlinerHelper OutlinerHelper => _outlinerHelper;

    public SelectionContextSO SelectionContext => _selectionContext;

    public InteractableElementEventChannel ClickChannel => _elementClickedChannel;

    protected OutlinerHelper _outlinerHelper;

    protected override void Awake()
    {
        base.Awake();
        AbilityController = GetComponent<AbilityController>();
        _outlinerHelper = GetComponent<OutlinerHelper>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }

    public void CheckProximity(ProximityPayload payload)
    {
        int distance = 0;
        if (!payload.Equals(ProximityPayload.Empty))
        {
            // Measured from the closest footprint cell, so a multi-cell element is reachable from any side.
            distance = DistanceTo(payload.ActiveCharacter.gridPosition);
        }

        bool isInside = distance <= payload.Range;
        
        OnProximityChanged?.Invoke(isInside);
    }

    /// <summary>Raised with true when the pointer enters the element, false when it leaves.</summary>
    public event Action<bool> OnHoverChanged;

    public void OnHoverEnter()
    {
        this.HandlePointerEnter();
        OnHoverChanged?.Invoke(true);
    }

    public void OnClick() => this.HandlePointerClick();

    public void OnHoverExit()
    {
        this.HandlePointerExit();
        OnHoverChanged?.Invoke(false);
    }
    
    public void OnSelectionCtxChange() => this.HandlePointerExit();
}
