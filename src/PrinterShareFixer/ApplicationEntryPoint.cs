using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer;

internal enum ApplicationLaunchMode
{
    Gui,
    Cli,
    Update,
}

internal sealed record ApplicationLaunchDecision(ApplicationLaunchMode Mode, UpdaterRequest? UpdateRequest = null);

internal static class ApplicationEntryPoint
{
    public static ApplicationLaunchDecision Classify(IReadOnlyList<string> args)
    {
        var argumentArray = args as string[] ?? [.. args];
        if (UpdateApplier.TryParse(argumentArray, out var request) && request is not null)
        {
            return new ApplicationLaunchDecision(ApplicationLaunchMode.Update, request);
        }

        return args.Count == 0
            ? new ApplicationLaunchDecision(ApplicationLaunchMode.Gui)
            : new ApplicationLaunchDecision(ApplicationLaunchMode.Cli);
    }
}
