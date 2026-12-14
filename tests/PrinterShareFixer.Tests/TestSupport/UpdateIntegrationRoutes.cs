using System.Collections.Concurrent;
using PrinterShareFixer.Core.Update;

namespace PrinterShareFixer.Tests.TestSupport;

internal static class UpdateIntegrationRoutes
{
    public static string CanonicalAssetUrl(TestPackage package) =>
        $"https://github.com/{UpdateDeliveryTestKit.Repository}/releases/download/v1.7.0/{package.Name}";

    public static void MapPackage(
        LoopbackHttpServer server,
        string path,
        TestPackage package,
        ConcurrentQueue<string>? actualDownloads = null,
        int actualStatus = 200,
        bool dropActualConnection = false)
    {
        server.Map(path, (request, _) =>
        {
            actualDownloads?.Enqueue(request.Path);
            if (dropActualConnection)
            {
                return Task.FromResult(new LoopbackHttpResponse(200, [], DropConnection: true));
            }

            return Task.FromResult(new LoopbackHttpResponse(
                actualStatus,
                actualStatus == 200 ? package.Bytes : []));
        });
    }
}
