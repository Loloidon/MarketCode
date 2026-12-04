namespace Simulation.Engine;

public sealed record Product(string Id, string Name);
public sealed record Supplier(string Id, string Name);
public sealed record Customer(string Id, string Name);

public sealed record SupplierOffer(string SupplierId, string ProductId, decimal UnitPrice,
    decimal DeliveryCost, int LeadTimeHours);

public sealed record CustomerOrder(Guid Id, string CustomerId, string ProductId, int Quantity,
    decimal UnitPrice, long DeadlineHour, decimal DeliveryCost, int LeadTimeHours);

public enum ShipmentDirection { Incoming, Outgoing }

public sealed record Shipment(Guid Id, ShipmentDirection Direction, string ProductId,
    int Quantity, long ArrivalHour, decimal DeliveryCost, Guid? OrderId);

public enum TransactionError
{
    None,
    InvalidQuantity,
    UnknownOffer,
    OrderNotOpen,
    DeliveryTooLate,
    InsufficientFunds,
    InsufficientStock
}

public sealed record TransactionResult(TransactionError Error, Shipment? Shipment)
{
    public bool Succeeded => Error == TransactionError.None;
}

public sealed record SimulationSnapshot(long Hour, bool IsPaused, int Speed, decimal Cash,
    IReadOnlyDictionary<string, long> Stock, IReadOnlyList<CustomerOrder> OpenOrders,
    IReadOnlyList<Shipment> PendingShipments);
