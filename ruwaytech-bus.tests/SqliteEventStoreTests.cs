using RuwaytechBus.Orders;
using RuwaytechBus.Storage;
using Xunit;

namespace RuwaytechBus.Tests;

public sealed class SqliteEventStoreTests
{
    [Fact]
    public async Task MessageIdIsRecordedOnlyOnceEvenAfterReopeningTheStore()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"ruwaytech-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "events.db");
        var orderEvent = new IncomingOrderEvent(
            "ABC-2026-000001",
            "order.to_prepare",
            "ABC-2026-000001",
            "PaymentSettled",
            "{\"type\":\"order.to_prepare\"}",
            DateTimeOffset.UtcNow);

        try
        {
            await using (var store = await SqliteEventStore.OpenAsync(databasePath))
            {
                Assert.True(await store.TryRecordAsync(orderEvent));
                Assert.False(await store.TryRecordAsync(orderEvent));
            }

            await using var reopenedStore = await SqliteEventStore.OpenAsync(databasePath);
            Assert.False(await reopenedStore.TryRecordAsync(orderEvent));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}