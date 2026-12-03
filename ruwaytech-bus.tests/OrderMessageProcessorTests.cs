using RuwaytechBus.Orders;
using RuwaytechBus.Processing;
using RuwaytechBus.Storage;
using Xunit;

namespace RuwaytechBus.Tests;

public sealed class OrderMessageProcessorTests
{
    private const string ValidPayload =
        """{"type":"order.to_prepare","order":{"code":"ABC-1","status":"PaymentSettled"}}""";

    private readonly FakeStore _store = new();

    private Task<ProcessingResult> ProcessAsync(string messageId, string payload) =>
        new OrderMessageProcessor(_store, _store).ProcessAsync(messageId, payload);

    [Fact]
    public async Task ValidMessageIsRecorded()
    {
        var result = await ProcessAsync("ABC-1", ValidPayload);

        Assert.Equal(ProcessingOutcome.Recorded, result.Outcome);
        Assert.Equal("ABC-1", Assert.Single(_store.Orders).OrderCode);
    }

    [Fact]
    public async Task RepeatedMessageIsReportedAsDuplicate()
    {
        await ProcessAsync("ABC-1", ValidPayload);

        var result = await ProcessAsync("ABC-1", ValidPayload);

        Assert.Equal(ProcessingOutcome.Duplicate, result.Outcome);
        Assert.Single(_store.Orders);
    }

    [Theory]
    [InlineData("", ValidPayload)]
    [InlineData("id", "esto no es json")]
    [InlineData("id", "[]")]
    [InlineData("id", """{"type":"order.unknown","order":{"code":"A","status":"B"}}""")]
    [InlineData("id", """{"type":"order.cancelled"}""")]
    [InlineData("id", """{"type":"order.cancelled","order":{"code":"","status":"B"}}""")]
    public async Task InvalidMessageIsRejected(string messageId, string payload)
    {
        var result = await ProcessAsync(messageId, payload);

        Assert.Equal(ProcessingOutcome.Rejected, result.Outcome);
        Assert.Empty(_store.Orders);
        Assert.Equal(payload, Assert.Single(_store.Rejected));
    }

    [Fact]
    public async Task StorageFailureIsPropagatedSoTheMessageIsNotAcknowledged()
    {
        _store.Failure = new IOException("disco lleno");

        await Assert.ThrowsAsync<IOException>(() => ProcessAsync("ABC-1", ValidPayload));
        Assert.Empty(_store.Rejected);
    }

    private sealed class FakeStore : IOrderEventStore, IRejectedMessageStore
    {
        public List<IncomingOrderEvent> Orders { get; } = [];
        public List<string> Rejected { get; } = [];
        public Exception? Failure { get; set; }

        public Task<bool> TryRecordAsync(IncomingOrderEvent orderEvent, CancellationToken cancellationToken = default)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            if (Orders.Any(order => order.MessageId == orderEvent.MessageId))
            {
                return Task.FromResult(false);
            }

            Orders.Add(orderEvent);
            return Task.FromResult(true);
        }

        public Task RecordRejectedAsync(
            string messageId,
            string payload,
            string reason,
            CancellationToken cancellationToken = default)
        {
            Rejected.Add(payload);
            return Task.CompletedTask;
        }
    }
}
