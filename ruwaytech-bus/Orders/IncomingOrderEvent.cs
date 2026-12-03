namespace RuwaytechBus.Orders;

/// <summary>Evento de pedido ya validado.</summary>
/// <param name="MessageId">Identificador único del mensaje; sirve para detectar reenvíos.</param>
/// <param name="PayloadJson">JSON completo tal como llegó del bus.</param>
public sealed record IncomingOrderEvent(
    string MessageId,
    string Type,
    string OrderCode,
    string Status,
    string PayloadJson,
    DateTimeOffset ReceivedAt);
