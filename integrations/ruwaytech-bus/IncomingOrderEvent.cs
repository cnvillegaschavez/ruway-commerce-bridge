using System.Text.Json;

namespace RuwaytechBus;

public sealed record IncomingOrderEvent(
    string MessageId,
    string Type,
    string OrderCode,
    string Status,
    string PayloadJson,
    DateTimeOffset ReceivedAt)
{
    public static IncomingOrderEvent Parse(string messageId, string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            throw new InvalidDataException("El mensaje no contiene messageId.");
        }

        using var document = JsonDocument.Parse(payloadJson);
        var root = document.RootElement;
        var type = ReadRequiredString(root, "type");
        if (type is not "order.to_prepare" and not "order.cancelled")
        {
            throw new InvalidDataException($"Tipo de evento no reconocido: {type}.");
        }

        if (!root.TryGetProperty("order", out var order) || order.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("El evento no contiene un objeto order válido.");
        }

        return new IncomingOrderEvent(
            messageId,
            type,
            ReadRequiredString(order, "code"),
            ReadRequiredString(order, "status"),
            payloadJson,
            DateTimeOffset.UtcNow);
    }

    private static string ReadRequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"El campo '{propertyName}' falta o no es texto.");
        }

        var value = property.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"El campo '{propertyName}' está vacío.");
        }

        return value;
    }
}