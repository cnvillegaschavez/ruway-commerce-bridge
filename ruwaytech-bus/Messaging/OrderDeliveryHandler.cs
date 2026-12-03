using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RuwaytechBus.Configuration;
using RuwaytechBus.Processing;

namespace RuwaytechBus.Messaging;

/// <summary>Aplica la regla de confirmación: ack solo después de guardar.</summary>
public sealed class OrderDeliveryHandler(IOrderMessageProcessor processor, BusSettings settings)
{
    private static readonly TimeSpan RequeueDelay = TimeSpan.FromSeconds(10);

    public async Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        var messageId = delivery.BasicProperties.MessageId ?? "";
        try
        {
            // El cuerpo solo es válido durante esta llamada: se copia antes del primer await.
            var payload = Encoding.UTF8.GetString(delivery.Body.Span);
            var result = await processor.ProcessAsync(messageId, payload, cancellationToken);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
            Console.WriteLine(result.Description);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Al cerrar, el mensaje queda sin confirmar y el bus puede reenviarlo.
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(
                $"No se procesó {messageId}; se devolverá a la cola en {RequeueDelay.TotalSeconds} segundos: {settings.Redact(exception.Message)}");
            await RequeueAsync(channel, delivery.DeliveryTag, cancellationToken);
        }
    }

    private async Task RequeueAsync(IChannel channel, ulong deliveryTag, CancellationToken cancellationToken)
    {
        try
        {
            // La espera evita reintentar sin pausa mientras el almacenamiento sigue fallando.
            await Task.Delay(RequeueDelay, cancellationToken);
            await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"No se pudo devolver el mensaje: {settings.Redact(exception.Message)}");
        }
    }
}
