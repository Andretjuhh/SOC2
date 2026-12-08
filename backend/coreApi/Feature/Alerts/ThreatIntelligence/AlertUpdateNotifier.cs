using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace CoreApi.Features.Alerts.ThreatIntelligence;

public sealed record AlertUpdate(Guid CustomerId, int AlertId);

public sealed class AlertUpdateNotifier
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, Channel<AlertUpdate>>> _subscribers = new();
    private readonly ConcurrentDictionary<Guid, Channel<AlertUpdate>> _allCustomerSubscribers = new();

    public async IAsyncEnumerable<AlertUpdate> Subscribe(
        Guid? customerId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var subscriptionId = Guid.NewGuid();
        var channel = Channel.CreateBounded<AlertUpdate>(new BoundedChannelOptions(32)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });
        var customerSubscribers = customerId is Guid id
            ? _subscribers.GetOrAdd(id, _ => new())
            : _allCustomerSubscribers;
        customerSubscribers[subscriptionId] = channel;

        try
        {
            await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken))
                yield return update;
        }
        finally
        {
            customerSubscribers.TryRemove(subscriptionId, out _);
            if (customerId is Guid customer && customerSubscribers.IsEmpty)
                _subscribers.TryRemove(customer, out _);
        }
    }

    public void Publish(Guid customerId, int alertId)
    {
        if (!_subscribers.TryGetValue(customerId, out var subscribers))
            return;
        var update = new AlertUpdate(customerId, alertId);
        foreach (var channel in subscribers.Values)
            channel.Writer.TryWrite(update);
        foreach (var channel in _allCustomerSubscribers.Values)
            channel.Writer.TryWrite(update);
    }
}
