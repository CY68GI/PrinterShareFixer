using System.Net.Http;

namespace PrinterShareFixer.Core.Update;

/// <summary>The deterministic order of at most two matching transports for one trusted GitHub asset.</summary>
public sealed record UpdateTransportSelection(
    IReadOnlyList<UpdateTransport> OrderedTransports,
    IReadOnlyList<UpdateEndpointProbeResult> Probes,
    string Reason);

/// <summary>Selects the faster reachable endpoint and exposes one safe fallback.</summary>
public static class UpdateTransportSelector
{
    public static async Task<UpdateTransportSelection> SelectAsync(
        UpdateRelease release,
        UpdateAsset asset,
        HttpClient client,
        TimeSpan? probeTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(client);

        if (!UpdateTransportPolicy.TryCreateGitHubTransport(
                asset.DownloadUrl,
                UpdateChecker.Repository,
                release.TagName,
                asset.Name,
                out var github))
        {
            throw new UpdateDownloadException("GitHub Release 资产地址无效。", [], "InvalidUrl");
        }

        UpdateTransport? gitee = null;
        if (asset.GiteeTransport is not null
            && UpdateTransportPolicy.TryCreateGiteeTransport(
                asset.GiteeTransport.Uri.AbsoluteUri,
                GiteeReleaseLocator.Repository,
                asset.Name,
                out var validatedGitee))
        {
            gitee = validatedGitee;
        }

        if (gitee is null)
        {
            return new(
                [github],
                [],
                "GitHub 是唯一匹配的传输端点");
        }

        var probes = await UpdateTransportProbe.ProbeAsync(
            [github, gitee],
            UpdateChecker.Repository,
            release.TagName,
            asset.Name,
            client,
            probeTimeout ?? UpdateTransportProbe.DefaultTimeout,
            cancellationToken).ConfigureAwait(false);
        var successful = probes
            .Where(probe => probe.Succeeded && probe.Latency is not null)
            .OrderBy(probe => probe.Latency!.Value)
            .ThenBy(probe => probe.Transport.Provider == UpdateTransportProvider.Gitee ? 0 : 1)
            .ToArray();

        UpdateTransport selected;
        string reason;
        if (successful.Length > 0)
        {
            selected = successful[0].Transport;
            reason = successful.Length == 1
                ? $"{selected.DisplayName} 是唯一探测成功的端点"
                : successful[0].Transport.Provider == UpdateTransportProvider.Gitee
                    ? "Gitee 探测延迟最低"
                    : "GitHub 探测延迟最低";
        }
        else
        {
            selected = github;
            reason = "两端探测均失败，优先使用可信 GitHub 后回退 Gitee";
        }

        var other = selected.Provider == UpdateTransportProvider.GitHub ? gitee : github;
        return new([selected, other], probes, reason);
    }
}
