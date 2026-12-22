using System.Collections.Generic;
using UnityEngine;

public class OutlinerHelper : MonoBehaviour
{
    [Header("Configs")]
    [SerializeField] private OutlineLayerConfigSO _layerConfig;

    private readonly List<Renderer> _objectRenderers = new();
    private uint _currentMask;

    void OnEnable()
    {
        CollectRenderers();
    }

    /// <summary>
    /// The active renderers under this object, minus the particle systems: a VFX parented to the element (e.g.
    /// an equipment's snoring cubes) is not part of its silhouette, and the outline pass would draw a
    /// ParticleSystemRenderer's mesh as a stray shape (a cube at the origin) instead of its particles.
    /// </summary>
    private void CollectRenderers()
    {
        GetComponentsInChildren(_objectRenderers);

        for (int i = _objectRenderers.Count - 1; i >= 0; i--)
            if (_objectRenderers[i] is ParticleSystemRenderer) _objectRenderers.RemoveAt(i);
    }

    /// <summary>
    /// Collects the renderers again, for when the visual under this object has been replaced (e.g. a ship
    /// equipment swapping the visual of its level). Inactive renderers are skipped, so a visual being discarded
    /// must be deactivated first. The current outline is carried over to the new renderers.
    /// </summary>
    public void RefreshRenderers()
    {
        foreach (Renderer renderer in _objectRenderers)
            if (renderer != null) renderer.renderingLayerMask &= ~_currentMask;

        CollectRenderers();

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
