using Anthro.Client;

internal static class StartupChecks
{
    public static void Run(Action<bool, string> check)
    {
        var startup = new StartupTimeline();
        check(startup.Scene == 0 && !startup.Complete && startup.Opacity == 0,
            "Normal startup begins with the studio logo faded out, before the menu.");
        startup.Update(.4, false);
        check(Math.Abs(startup.Opacity - .5) < .001 && startup.Scene == 0,
            "The studio logo smoothly fades in over 0.8 seconds.");
        startup.Update(.4, false);
        startup.Update(1.6, false);
        check(startup.Opacity > .999 && startup.Scene == 0, "The studio logo remains fully visible for its hold.");
        startup.Update(.4, false);
        check(Math.Abs(startup.Opacity - .5) < .001, "The studio logo fades out rather than cutting to the title.");
        startup.Update(.41, false);
        check(startup.Scene == 1 && !startup.Complete && startup.Opacity == 0,
            "The separate Anthroprocenia title starts fully faded out after the studio logo.");
        startup.Update(.8, false);
        startup.Update(1.6, false);
        startup.Update(.81, false);
        check(startup.Complete && startup.Scene == 2, "The menu becomes available only after both startup screens finish.");
        var skipped = new StartupTimeline();
        skipped.Update(.2, false);
        float before = skipped.Opacity;
        skipped.Update(0, true);
        check(Math.Abs(skipped.Opacity - before) < .001 && !skipped.Complete,
            "Skipping during fade-in preserves brightness and fades the current screen out without a flash.");
    }
}
