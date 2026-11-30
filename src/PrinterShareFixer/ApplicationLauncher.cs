using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer;

internal static class ApplicationLauncher
{
    public static int Run(
        string[] args,
        Func<UpdaterRequest, int> runUpdate,
        Func<string[], int> runCli,
        Func<int> runGui)
    {
        var decision = ApplicationEntryPoint.Classify(args);
        return decision.Mode switch
        {
            ApplicationLaunchMode.Update => runUpdate(decision.UpdateRequest!),
            ApplicationLaunchMode.Cli => runCli(args),
            _ => runGui(),
        };
    }
}
