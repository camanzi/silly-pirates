using UnityEngine;

/// <summary>
/// The magenta cube shown in place of a level visual that cannot be resolved (the requested level does not exist,
/// or it has no visual prefab). Meant to be impossible to miss, in the editor preview and in Play alike.
/// It has no collider (the grid footprint is the equipment root's business) and no <see cref="MuzzleAnchor"/>.
/// </summary>
public static class MissingVisualPlaceholder
{
    public const string Name = "[Missing Visual]";

    // Unity's own error shader: magenta under any pipeline (its pass has no LightMode tag, which URP draws as
    // SRPDefaultUnlit) and, unlike a null material, also in non-development builds.
    private const string ErrorShaderName = "Hidden/InternalErrorShader";

    private static Material _material;

    /// <summary>
    /// Creates the placeholder under <paramref name="parent"/> (local position and rotation zero, scale one).
    /// The collider of the primitive is removed immediately, so no footprint probe can ever see it.
    /// </summary>
    public static GameObject Create(Transform parent)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = Name;

        // Immediate even in Play: Destroy is deferred to the end of the frame and the footprint is probed in
        // OnEnable, right after the level is applied.
        if (cube.TryGetComponent(out Collider collider)) Object.DestroyImmediate(collider);

        Transform transform = cube.transform;
        transform.SetParent(parent, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        cube.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial();
        return cube;
    }

    /// <summary>The shared error material, or null (Unity's missing-material magenta) when the shader is unavailable.</summary>
    private static Material GetMaterial()
    {
        if (_material != null) return _material;

        Shader shader = Shader.Find(ErrorShaderName);
        if (shader == null) return null;

        _material = new Material(shader) { name = "MissingVisualPlaceholder", hideFlags = HideFlags.HideAndDontSave };
        return _material;
    }
}
