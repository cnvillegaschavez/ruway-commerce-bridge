using RuwaytechBus.Orders;

namespace RuwaytechBus.Storage;

/// <summary>
/// Destino de los pedidos recibidos. Implementa esta interfaz para guardarlos en tu sistema.
/// </summary>
public interface IOrderEventStore
{
    /// <summary>
    /// Guarda el evento de forma duradera. Debe ser idempotente respecto de
    /// <see cref="IncomingOrderEvent.MessageId"/>, porque el bus puede reenviar mensajes.
    /// Si falla, lanza una excepción: el mensaje volverá a la cola.
    /// </summary>
    /// <returns><c>true</c> si es nuevo; <c>false</c> si ya estaba guardado.</returns>
    Task<bool> TryRecordAsync(IncomingOrderEvent orderEvent, CancellationToken cancellationToken = default);
}
