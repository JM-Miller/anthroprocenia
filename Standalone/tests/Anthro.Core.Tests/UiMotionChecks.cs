using Anthro.Client;

internal static class UiMotionChecks
{
    internal static void Run(Action<bool, string> check)
    {
        UiMotion Start()
        {
            var motion = new UiMotion();
            motion.Reset(UiPose.Entering);
            motion.Show();
            return motion;
        }
        var opening = Start();
        opening.Advance(.06);
        check(opening.Pose.Opacity is > 0 and < 1 && opening.Pose.Scale is > .988 and < 1 &&
            opening.Pose.OffsetY is > 0 and < 7,
            "UI entrance fades, gently zooms and slides the entire surface rather than just its frame.");
        var manyFrames = Start();
        for (int i = 0; i < 6; i++) manyFrames.Advance(.01);
        check(Math.Abs(manyFrames.Pose.Opacity - opening.Pose.Opacity) < 1e-12 &&
            Math.Abs(manyFrames.Pose.Scale - opening.Pose.Scale) < 1e-12,
            "UI motion depends on elapsed time, not the number of frames.");
        var pose = opening.Pose;
        double x = 172, y = 316;
        var local = pose.ToLocal((x - 640) * pose.Scale + 640,
            (y - 450) * pose.Scale + 450 + pose.OffsetY);
        check(Math.Abs(local.X - x) < 1e-9 && Math.Abs(local.Y - y) < 1e-9,
            "Animated controls map pointer coordinates back to their exact rendered positions.");
        opening.Hide();
        check(opening.Pose == pose, "Reversing an unfinished UI transition does not flash or jump.");
        opening.Advance(.12);
        check(opening.Pose.Opacity == 0, "Closing UI finishes its fade and cannot linger indefinitely.");
        manyFrames.Advance(10);
        check(manyFrames.Pose == UiPose.Rest, "Long frames settle UI at its exact resting pose without overshoot.");
    }
}
