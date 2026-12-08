using System.Threading.Channels;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public interface IThreatEnrichmentQueue
{
    ValueTask EnqueueAsync(int alertId, CancellationToken cancellationToken = default);
    ValueTask<int> DequeueAsync(CancellationToken cancellationToken);
}

public sealed class ThreatEnrichmentQueue : IThreatEnrichmentQueue
{
    private readonly Channel<int> _queue = Channel.CreateUnbounded<int>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ValueTask EnqueueAsync(int alertId, CancellationToken cancellationToken = default) =>
        _queue.Writer.WriteAsync(alertId, cancellationToken);

    public ValueTask<int> DequeueAsync(CancellationToken cancellationToken) =>
        _queue.Reader.ReadAsync(cancellationToken);
}
