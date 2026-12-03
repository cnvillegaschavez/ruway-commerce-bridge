using Microsoft.Data.Sqlite;
using RuwaytechBus.Orders;

namespace RuwaytechBus.Storage;

/// <summary>Implementación de ejemplo que guarda en un archivo SQLite local.</summary>
public sealed class SqliteEventStore : IOrderEventStore, IRejectedMessageStore, IAsyncDisposable
{
    private const string Schema = """
        PRAGMA journal_mode = WAL;
        PRAGMA synchronous = FULL;
        CREATE TABLE IF NOT EXISTS processed_events (
            message_id TEXT PRIMARY KEY,
            event_type TEXT NOT NULL,
            order_code TEXT NOT NULL,
            order_status TEXT NOT NULL,
            payload_json TEXT NOT NULL,
            received_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS rejected_events (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            message_id TEXT NOT NULL,
            payload TEXT NOT NULL,
            reason TEXT NOT NULL,
            received_at TEXT NOT NULL
        );
        """;

    private readonly SqliteConnection _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SqliteEventStore(SqliteConnection connection)
    {
        _connection = connection;
    }

    public static async Task<SqliteEventStore> OpenAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
        }.ToString());

        try
        {
            await connection.OpenAsync(cancellationToken);
            var store = new SqliteEventStore(connection);
            await store.ExecuteAsync(Schema, [], cancellationToken);
            return store;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<bool> TryRecordAsync(
        IncomingOrderEvent orderEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(orderEvent);
        var insertedRows = await ExecuteAsync(
            """
            INSERT OR IGNORE INTO processed_events
                (message_id, event_type, order_code, order_status, payload_json, received_at)
            VALUES
                ($messageId, $eventType, $orderCode, $orderStatus, $payloadJson, $receivedAt);
            """,
            [
                ("$messageId", orderEvent.MessageId),
                ("$eventType", orderEvent.Type),
                ("$orderCode", orderEvent.OrderCode),
                ("$orderStatus", orderEvent.Status),
                ("$payloadJson", orderEvent.PayloadJson),
                ("$receivedAt", orderEvent.ReceivedAt.ToString("O")),
            ],
            cancellationToken);

        return insertedRows == 1;
    }

    public Task RecordRejectedAsync(
        string messageId,
        string payload,
        string reason,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            INSERT INTO rejected_events (message_id, payload, reason, received_at)
            VALUES ($messageId, $payload, $reason, $receivedAt);
            """,
            [
                ("$messageId", messageId),
                ("$payload", payload),
                ("$reason", reason),
                ("$receivedAt", DateTimeOffset.UtcNow.ToString("O")),
            ],
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        _gate.Dispose();
    }

    private async Task<int> ExecuteAsync(
        string sql,
        (string Name, string Value)[] parameters,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
