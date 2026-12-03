using System.Threading.Channels;

namespace PeopleHub.Data.Modules.Webhooks;

/// <summary>
/// The in-memory queue between IDomainEventPublisher (producer, runs inside the request) and the
/// delivery worker (consumer, runs in the background). Bounded and drops the oldest message under
/// sustained backpressure rather than blocking a caller on an outbound HTTP call - this is not a
/// durable outbox: queued events are lost on process restart (see docs/roadmap-and-risks.md).
/// </summary>
public sealed class WebhookChannel
{
    private readonly Channel<WebhookEventMessage> _channel = Channel.CreateBounded<WebhookEventMessage>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelWriter<WebhookEventMessage> Writer => _channel.Writer;

    public ChannelReader<WebhookEventMessage> Reader => _channel.Reader;
}
