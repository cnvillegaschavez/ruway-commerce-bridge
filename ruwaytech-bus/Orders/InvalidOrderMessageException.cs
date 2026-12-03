namespace RuwaytechBus.Orders;

/// <summary>El contenido del mensaje no cumple el contrato; reintentarlo no lo arregla.</summary>
public sealed class InvalidOrderMessageException(string message, Exception? innerException = null)
    : Exception(message, innerException);
