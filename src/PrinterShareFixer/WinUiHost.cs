using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace PrinterShareFixer;

internal static class WinUiHost
{
    public static int Run()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = p;
            new App.App();
        });

        return 0;
    }
}
