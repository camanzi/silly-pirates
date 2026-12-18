using System.Collections.Generic;
using UnityEngine;

public class OutlinerHelper : MonoBehaviour
{
    [Header("Configs")]
    [SerializeField] private OutlineLayerConfigSO _layerConfig;

    private Renderer[] _objectRenderers;
    private uint _currentMask;

    void OnEnable()
    {
        _objectRenderers = GetComponentsInChildren<Renderer>();
    }

    /// <summary>
    /// Collects the renderers again, for when the visual under this object has been replaced (e.g. a ship
    /// equipment swapping the visual of its level). Inactive renderers are skipped, so a visual being discarded
    /// must be deactivated first. The current outline is carried over to the new renderers.
    /// </summary>
    public void RefreshRenderers()
    {
        if (_objectRenderers != null)
        {
            foreach (Renderer renderer in _objectRenderers)
                if (renderer != null) renderer.renderingLayerMask &= ~_currentMask;
        }

        _objectRenderers = GetComponentsInChildren<Renderer>();

        foreach (Renderer renderer in _objectRenderers)
            renderer.renderingLayerMask |= _currentMask;
    }

    public void SetOutline(OutlineState state)
    {
        uint newMask = _layerConfig.GetLayer(state).value;
        if (newMask == _currentMask) return;

        foreach (Renderer renderer in _objectRenderers)
        {
            renderer.renderingLayerMask &= ~_currentMask;
            renderer.renderingLayerMask |= newMask;
        }

        _currentMask = newMask;
    }

    public void ClearOutline()
    {
        foreach (Renderer renderer in _objectRenderers)
        {
            renderer.renderingLayerMask &= ~_currentMask;
        }

        _currentMask = 0;
    }
}
