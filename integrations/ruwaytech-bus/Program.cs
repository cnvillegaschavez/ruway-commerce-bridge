using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace RuwaytechBus;

internal static class Program
{
    private static async Task Main()
    {
        using var cancellationSource = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellationSource.Cancel();
        };

        try
        {
            var settings = BusSettings.Load();
            await using var store = await SqliteEventStore.OpenAsync(
                settings.StorePath,
                cancellationSource.Token);

            var factory = new ConnectionFactory
            {
                HostName = settings.Host,
                Port = BusSettings.Port,
                VirtualHost = BusSettings.VirtualHost,
                UserName = settings.Username,
                Password = settings.Password,
                RequestedHeartbeat = TimeSpan.FromSeconds(30),
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
                ConsumerDispatchConcurrency = 1,
            };

            Console.WriteLine(
                $"Ambiente {settings.EnvironmentName.ToUpperInvariant()} · {settings.Host}:{BusSettings.Port} · {settings.Queue}");
            await ListenAsync(factory, settings, store, cancellationSource.Token);
        }
        catch (OperationCanceledException) when (cancellationSource.IsCancellationRequested)
        {
            Console.WriteLine("Aplicación detenida.");
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"No se pudo iniciar: {exception.Message}");
            Environment.ExitCode = 1;
        }
    }

    private static async Task ListenAsync(
        ConnectionFactory factory,
        BusSettings settings,
        SqliteEventStore store,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(
                    cancellationToken: cancellationToken);
                await using var channel = await connection.CreateChannelAsync(
                    cancellationToken: cancellationToken);

                // La cuenta solo puede leer; esta comprobación no crea la cola.
                await channel.QueueDeclarePassiveAsync(
                    settings.Queue,
                    cancellationToken: cancellationToken);
                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: cancellationToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    var messageId = delivery.BasicProperties.MessageId ?? "";
                    try
                    {
                        var payload = Encoding.UTF8.GetString(delivery.Body.Span);
                        var orderEvent = IncomingOrderEvent.Parse(messageId, payload);
                        var isNew = await store.TryRecordAsync(orderEvent, cancellationToken);

                        await channel.BasicAckAsync(
                            delivery.DeliveryTag,
                            multiple: false,
                            cancellationToken: cancellationToken);

                        var label = isNew ? "Guardado" : "Duplicado ignorado";
                        Console.WriteLine(
                            $"{label}: {orderEvent.Type} · {orderEvent.OrderCode} ({orderEvent.Status}) · {messageId}");
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        // Al cerrar, el mensaje queda sin confirmar y el bus puede reenviarlo.
                    }
                    catch (Exception exception)
                    {
                        Console.Error.WriteLine(
                            $"No se procesó {DisplayMessageId(messageId)}; se devolverá a la cola: {SafeMessage(exception, settings)}");
                        try
                        {
                            await channel.BasicNackAsync(
                                delivery.DeliveryTag,
                                multiple: false,
                                requeue: true,
                                cancellationToken: cancellationToken);
                        }
                        catch (Exception nackException)
                        {
                            Console.Error.WriteLine(
                                $"No se pudo devolver el mensaje: {SafeMessage(nackException, settings)}");
                        }
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: settings.Queue,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: cancellationToken);

                Console.WriteLine($"Escuchando {settings.Queue}. Presiona Ctrl+C para salir.");
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Conexión no disponible; nuevo intento en 10 segundos: {SafeMessage(exception, settings)}");
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            }
        }
    }

    private static string DisplayMessageId(string messageId) =>
        string.IsNullOrWhiteSpace(messageId) ? "<sin messageId>" : messageId;

    private static string SafeMessage(Exception exception, BusSettings settings)
    {
        var message = exception.Message;
        if (!string.IsNullOrEmpty(settings.Password))
        {
            message = message.Replace(settings.Password, "[oculto]", StringComparison.Ordinal);
        }

        if (!string.IsNullOrEmpty(settings.Username))
        {
            message = message.Replace(settings.Username, "[oculto]", StringComparison.Ordinal);
        }

        return message;
    }
}