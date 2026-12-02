using Microsoft.Data.Sqlite;

namespace RuwaytechBus;

public sealed class SqliteEventStore : IAsyncDisposable
{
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
            await using var command = connection.CreateCommand();
            command.CommandText = """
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
                """;
            await command.ExecuteNonQueryAsync(cancellationToken);
            return new SqliteEventStore(connection);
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
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = """
                INSERT OR IGNORE INTO processed_events
                    (message_id, event_type, order_code, order_status, payload_json, received_at)
                VALUES
                    ($messageId, $eventType, $orderCode, $orderStatus, $payloadJson, $receivedAt);
                """;
            command.Parameters.AddWithValue("$messageId", orderEvent.MessageId);
            command.Parameters.AddWithValue("$eventType", orderEvent.Type);
            command.Parameters.AddWithValue("$orderCode", orderEvent.OrderCode);
            command.Parameters.AddWithValue("$orderStatus", orderEvent.Status);
            command.Parameters.AddWithValue("$payloadJson", orderEvent.PayloadJson);
            command.Parameters.AddWithValue("$receivedAt", orderEvent.ReceivedAt.ToString("O"));

            var insertedRows = await command.ExecuteNonQueryAsync(cancellationToken);
            return insertedRows == 1;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        _gate.Dispose();
    }
}