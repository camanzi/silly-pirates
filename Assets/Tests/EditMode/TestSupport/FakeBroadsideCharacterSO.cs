using System;

namespace SillyPirates.Tests.EditMode
{
    /// <summary>
    /// A BroadsideCharacterSO whose score is stated inline by the test (a lambda over the target view and the
    /// scoring context). Counts its Score calls, so a test can prove the picker never consulted a fallback or
    /// that a looping chain visited each link once. Default: invalid on everything.
    ///
    /// A ScriptableObject in its own file of the same name, as Unity requires to create it with CreateInstance.
    /// Create it through ScriptableObjectFixture.NewSO so it is destroyed after the test.
    /// </summary>
    public sealed class FakeBroadsideCharacterSO : BroadsideCharacterSO
    {
        internal Func<BroadsideTargetView, BroadsideScoringContext, BroadsideScore> ScoreFunc =
            (_, _) => BroadsideScore.Invalid;

        internal BroadsideTargetKind Kind = BroadsideTargetKind.Body;
        internal int ScoreCalls;

        public override BroadsideTargetKind TargetKind => Kind;

        public override BroadsideScore Score(in BroadsideTargetView target, in BroadsideScoringContext context)
        {
            ScoreCalls++;
            return ScoreFunc(target, context);
        }
    }
}
