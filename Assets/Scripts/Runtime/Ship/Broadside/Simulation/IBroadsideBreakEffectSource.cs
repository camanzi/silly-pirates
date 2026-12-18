/// <summary>
/// Implemented by a component living on an enemy part whose break changes its owner (the elemental shield).
/// Lets the broadside snapshot describe that change as data, so the simulation applies it from the impact
/// right after the predicted break — the same moment the live, synchronous break handler runs.
///
/// Read it at snapshot time only: the description depends on the current state of the part (e.g. the ids
/// of the behaviors granted now, which change on every element switch).
/// </summary>
public interface IBroadsideBreakEffectSource
{
    /// <summary>What breaking the part right now would do to its owner. Null when it would do nothing. No side effects.</summary>
    BroadsideBreakEffect DescribeBreak();
}
