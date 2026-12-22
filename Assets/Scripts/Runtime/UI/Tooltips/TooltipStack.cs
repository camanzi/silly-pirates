/// <summary>
/// Which keyword panels are open on top of a tooltip, as a stack of depths: depth 0 is the base tooltip itself,
/// depth d (1..<see cref="MaxDepth"/>) is the keyword panel opened from something inside depth d - 1.
/// Opening from depth d replaces whatever was open above d. Pure logic, no UI: the view maps depths to panels.
///
/// Depths up to <see cref="PinnedDepth"/> are pinned: nothing but <see cref="Clear"/> closes or replaces them.
/// </summary>
public sealed class TooltipStack
{
    public const int NotPinned = -1;

    private readonly string[] _ids; // _ids[d] = keyword open at depth d; index 0 unused (the base tooltip)

    public TooltipStack(int maxDepth)
    {
        MaxDepth = maxDepth < 1 ? 1 : maxDepth;
        _ids = new string[MaxDepth + 1];
    }

    public int MaxDepth { get; }

    /// <summary>How many keyword panels are open: the deepest open depth.</summary>
    public int Count { get; private set; }

    /// <summary>The deepest pinned depth (0 = only the base tooltip), or <see cref="NotPinned"/>.</summary>
    public int PinnedDepth { get; private set; } = NotPinned;

    public bool IsPinned => PinnedDepth != NotPinned;

    /// <summary>The keyword open at <paramref name="depth"/> (1..Count), or null.</summary>
    public string GetId(int depth) => depth >= 1 && depth <= Count ? _ids[depth] : null;

    /// <summary>
    /// Opens <paramref name="id"/> from something inside <paramref name="fromDepth"/>, at depth fromDepth + 1,
    /// closing anything deeper. Refused (-1, nothing changes) when fromDepth is not open, when the new depth would
    /// exceed <see cref="MaxDepth"/>, when it would replace a pinned depth, or when the id is already open at or
    /// below fromDepth (a cycle A → B → A).
    /// </summary>
    /// <param name="changed">False when that same id was already open at that depth: the panel can stay as it is.</param>
    /// <returns>The depth the keyword now sits at, or -1.</returns>
    public int TryOpen(int fromDepth, string id, out bool changed)
    {
        changed = false;
        if (string.IsNullOrEmpty(id) || fromDepth < 0 || fromDepth > Count || fromDepth + 1 > MaxDepth) return -1;

        int depth = fromDepth + 1;
        if (depth <= PinnedDepth) return -1;

        for (int d = 1; d <= fromDepth; d++)
            if (_ids[d] == id) return -1;

        changed = Count < depth || _ids[depth] != id;
        _ids[depth] = id;
        CloseAbove(depth);
        Count = depth;
        return depth;
    }

    /// <summary>
    /// Closes every panel deeper than <paramref name="depth"/> (0 closes them all), but never a pinned one:
    /// the depth is raised to <see cref="PinnedDepth"/> when lower.
    /// </summary>
    public void CloseAbove(int depth)
    {
        if (depth < 0) depth = 0;
        if (depth < PinnedDepth) depth = PinnedDepth;
        for (int d = depth + 1; d <= Count; d++) _ids[d] = null;
        if (Count > depth) Count = depth;
    }

    /// <summary>
    /// Pins every depth up to <paramref name="depth"/>, clamped to what is open. Pinning never lowers an existing pin.
    /// </summary>
    /// <returns>True when the pinned depth grew.</returns>
    public bool Pin(int depth)
    {
        if (depth > Count) depth = Count;
        if (depth < 0 || depth <= PinnedDepth) return false;
        PinnedDepth = depth;
        return true;
    }

    /// <summary>Closes everything, pinned depths included.</summary>
    public void Clear()
    {
        PinnedDepth = NotPinned;
        CloseAbove(0);
    }
}
