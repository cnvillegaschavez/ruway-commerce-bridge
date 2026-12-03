using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RuwaytechBus.Configuration;

namespace RuwaytechBus.Messaging;

/// <summary>Mantiene la suscripción a la cola: conecta, escucha y vuelve a intentar.</summary>
public sealed class RabbitMqOrderListener(BusSettings settings, OrderDeliveryHandler deliveryHandler)
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(10);

    /// <summary>Escucha hasta que se cancele <paramref name="cancellationToken"/>.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var factory = CreateConnectionFactory();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await ListenUntilSubscriptionIsLostAsync(factory, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(
                    $"Conexión no disponible; nuevo intento en {ReconnectDelay.TotalSeconds} segundos: {settings.Redact(exception.Message)}");
                await Task.Delay(ReconnectDelay, cancellationToken);
            }
        }
    }

    private ConnectionFactory CreateConnectionFactory() => new()
    {
        HostName = settings.Host,
        Port = BusSettings.Port,
        VirtualHost = BusSettings.VirtualHost,
        UserName = settings.Username,
        Password = settings.Password,
        RequestedHeartbeat = TimeSpan.FromSeconds(30),
        // La reconexión la maneja RunAsync, que además cubre canal y suscripción.
        AutomaticRecoveryEnabled = false,
        ConsumerDispatchConcurrency = 1,
    };

    private async Task ListenUntilSubscriptionIsLostAsync(
        ConnectionFactory factory,
        CancellationToken cancellationToken)
    {
        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        // Modo pasivo: comprueba que la cola existe, sin crearla.
        await channel.QueueDeclarePassiveAsync(settings.Queue, cancellationToken);
        // Un mensaje a la vez: no llega el siguiente hasta confirmar el actual.
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken);

        var subscriptionLost = new TaskCompletionSource<string>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, reason) =>
        {
            subscriptionLost.TrySetResult($"canal cerrado ({reason.ReplyCode} {reason.ReplyText})");
            return Task.CompletedTask;
        };

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) =>
        {
            subscriptionLost.TrySetResult("el servidor canceló la suscripción");
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += (_, delivery) =>
            deliveryHandler.HandleAsync(channel, delivery, cancellationToken);

        await channel.BasicConsumeAsync(settings.Queue, autoAck: false, consumer, cancellationToken);
        Console.WriteLine($"Escuchando {settings.Queue}. Presiona Ctrl+C para salir.");

        var lossReason = await subscriptionLost.Task.WaitAsync(cancellationToken);
        throw new InvalidOperationException($"Se perdió la suscripción: {lossReason}.");
    }
}
