using RuwaytechBus.Orders;
using RuwaytechBus.Storage;

namespace RuwaytechBus.Processing;

/// <summary>Valida cada mensaje y lo guarda como pedido o como rechazado.</summary>
public sealed class OrderMessageProcessor(
    IOrderEventStore orders,
    IRejectedMessageStore rejected) : IOrderMessageProcessor
{
    public async Task<ProcessingResult> ProcessAsync(
        string messageId,
        string payload,
        CancellationToken cancellationToken = default)
    {
        IncomingOrderEvent orderEvent;
        try
        {
            orderEvent = OrderEventParser.Parse(messageId, payload);
        }
        catch (InvalidOrderMessageException exception)
        {
            await rejected.RecordRejectedAsync(messageId, payload, exception.Message, cancellationToken);
            var id = string.IsNullOrWhiteSpace(messageId) ? "<sin messageId>" : messageId;
            return new ProcessingResult(
                ProcessingOutcome.Rejected,
                $"Rechazado y guardado: {id} · {exception.Message}");
        }

        var isNew = await orders.TryRecordAsync(orderEvent, cancellationToken);
        var label = isNew ? "Guardado" : "Duplicado ignorado";
        return new ProcessingResult(
            isNew ? ProcessingOutcome.Recorded : ProcessingOutcome.Duplicate,
            $"{label}: {orderEvent.Type} · {orderEvent.OrderCode} ({orderEvent.Status}) · {messageId}");
    }
}
