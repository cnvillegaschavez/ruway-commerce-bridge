namespace RuwaytechBus.Orders;

/// <summary>Tipos de evento que este consumidor entiende.</summary>
public static class OrderEventTypes
{
    public const string ToPrepare = "order.to_prepare";
    public const string Cancelled = "order.cancelled";

    public static bool IsSupported(string type) => type is ToPrepare or Cancelled;
}
