namespace RuwaytechBus.Processing;

/// <summary>Decide qué hacer con un mensaje, sin depender de RabbitMQ.</summary>
public interface IOrderMessageProcessor
{
    /// <summary>
    /// Si termina sin excepción, el mensaje puede confirmarse (ack).
    /// Si lanza una excepción, debe devolverse a la cola.
    /// </summary>
    Task<ProcessingResult> ProcessAsync(
        string messageId,
        string payload,
        CancellationToken cancellationToken = default);
}
