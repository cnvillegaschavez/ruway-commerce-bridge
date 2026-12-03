using System.Text.Json;

namespace RuwaytechBus.Orders;

/// <summary>Convierte un mensaje del bus en un <see cref="IncomingOrderEvent"/> válido.</summary>
public static class OrderEventParser
{
    /// <exception cref="InvalidOrderMessageException">El mensaje no cumple el contrato.</exception>
    public static IncomingOrderEvent Parse(string messageId, string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            throw new InvalidOrderMessageException("El mensaje no contiene messageId.");
        }

        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;

            var type = ReadRequiredString(root, "type");
            if (!OrderEventTypes.IsSupported(type))
            {
                throw new InvalidOrderMessageException($"Tipo de evento no reconocido: {type}.");
            }

            if (!root.TryGetProperty("order", out var order) || order.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOrderMessageException("El evento no contiene un objeto order válido.");
            }

            return new IncomingOrderEvent(
                messageId,
                type,
                ReadRequiredString(order, "code"),
                ReadRequiredString(order, "status"),
                payloadJson,
                DateTimeOffset.UtcNow);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new InvalidOrderMessageException($"El JSON no es válido: {exception.Message}", exception);
        }
    }

    private static string ReadRequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOrderMessageException($"El campo '{propertyName}' falta o no es texto.");
        }

        var value = property.GetString();
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOrderMessageException($"El campo '{propertyName}' está vacío.")
            : value;
    }
}
