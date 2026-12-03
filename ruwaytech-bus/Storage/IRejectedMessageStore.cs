namespace RuwaytechBus.Storage;

/// <summary>Destino de los mensajes que no cumplen el contrato, para revisarlos después.</summary>
public interface IRejectedMessageStore
{
    Task RecordRejectedAsync(
        string messageId,
        string payload,
        string reason,
        CancellationToken cancellationToken = default);
}
