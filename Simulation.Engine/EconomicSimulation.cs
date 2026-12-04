using System.Collections.ObjectModel;

namespace Simulation.Engine;

/// <summary>Simule un marché et tient les comptes d'une seule entreprise.</summary>
public sealed class EconomicSimulation(int demandSeed = 42)
{
    public const decimal InitialCash = 10_000m;
    public const int MaxSpeed = 100;

    private readonly object gate = new();
    private readonly Dictionary<string, long> stock = new();
    private readonly Dictionary<Guid, CustomerOrder> orders = new();
    private readonly List<(Shipment Shipment, decimal Revenue)> shipments = new();
    private Random demand = new(demandSeed);
    private long hour;
    private decimal cash = InitialCash;
    private int speed = 1;
    private bool paused = true;
    private bool clockRunning;

    public Market Market { get; } = new();

    /// <summary>Renvoie une copie cohérente et en lecture seule de l'état courant.</summary>
    public SimulationSnapshot GetSnapshot()
    {
        lock (gate)
        {
            return new(hour, paused, speed, cash,
                new ReadOnlyDictionary<string, long>(new Dictionary<string, long>(stock)),
                Array.AsReadOnly(orders.Values.ToArray()),
                Array.AsReadOnly(shipments.Select(entry => entry.Shipment).ToArray()));
        }
    }

    /// <summary>Gèle l'horloge sans interdire les transactions.</summary>
    public void Pause()
    {
        lock (gate) paused = true;
    }

    /// <summary>Autorise la boucle d'horloge à reprendre la progression.</summary>
    public void Resume()
    {
        lock (gate) paused = false;
    }

    /// <summary>Règle le nombre d'heures virtuelles traitées par battement réel (1 à 100).</summary>
    public void SetSpeed(int hoursPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(hoursPerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hoursPerSecond, MaxSpeed);
        lock (gate) speed = hoursPerSecond;
    }

    /// <summary>Réinitialise le scénario et remet l'horloge en pause à vitesse 1.</summary>
    public void Reset()
    {
        lock (gate)
        {
            hour = 0;
            paused = true;
            speed = 1;
            cash = InitialCash;
            stock.Clear();
            orders.Clear();
            shipments.Clear();
            demand = new Random(demandSeed);
        }
    }

    /// <summary>Avance manuellement d'un nombre positif d'heures, uniquement en pause.</summary>
    public void Advance(int hours)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(hours);
        lock (gate)
        {
            if (!paused)
                throw new InvalidOperationException("Mettez la simulation en pause avant d'avancer manuellement.");

            AdvanceHours(hours);
        }
    }

    /// <summary>Exécute l'unique horloge temps réel jusqu'à annulation.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (clockRunning)
                throw new InvalidOperationException("Une horloge est déjà active.");

            clockRunning = true;
        }

        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                lock (gate)
                {
                    if (!paused && !cancellationToken.IsCancellationRequested)
                        AdvanceHours(speed);
                }
            }
        }
        finally
        {
            lock (gate) clockRunning = false;
        }
    }

    /// <summary>Paie une offre et planifie la réception des marchandises.</summary>
    public TransactionResult Buy(string supplierId, string productId, int quantity)
    {
        lock (gate)
        {
            if (quantity <= 0)
                return Reject(TransactionError.InvalidQuantity);

            var offer = Market.Offers.FirstOrDefault(candidate =>
                candidate.SupplierId == supplierId && candidate.ProductId == productId);
            if (offer is null)
                return Reject(TransactionError.UnknownOffer);

            var cost = quantity * offer.UnitPrice + offer.DeliveryCost;
            if (cash < cost)
                return Reject(TransactionError.InsufficientFunds);

            var shipment = new Shipment(Guid.NewGuid(), ShipmentDirection.Incoming, productId,
                quantity, hour + offer.LeadTimeHours, offer.DeliveryCost, null);
            shipments.Add((shipment, 0m));
            cash -= cost;
            return new(TransactionError.None, shipment);
        }
    }

    /// <summary>Expédie une commande entière. Le client paie à la livraison.</summary>
    public TransactionResult Sell(Guid orderId)
    {
        lock (gate)
        {
            if (!orders.TryGetValue(orderId, out var order))
                return Reject(TransactionError.OrderNotOpen);

            var arrivalHour = hour + order.LeadTimeHours;
            if (arrivalHour > order.DeadlineHour)
                return Reject(TransactionError.DeliveryTooLate);

            var availableStock = stock.GetValueOrDefault(order.ProductId);
            if (availableStock < order.Quantity)
                return Reject(TransactionError.InsufficientStock);

            if (cash < order.DeliveryCost)
                return Reject(TransactionError.InsufficientFunds);

            var shipment = new Shipment(Guid.NewGuid(), ShipmentDirection.Outgoing,
                order.ProductId, order.Quantity, arrivalHour, order.DeliveryCost, orderId);
            shipments.Add((shipment, order.Quantity * order.UnitPrice));
            stock[order.ProductId] = availableStock - order.Quantity;
            cash -= order.DeliveryCost;
            orders.Remove(orderId);
            return new(TransactionError.None, shipment);
        }
    }

    private static TransactionResult Reject(TransactionError error) => new(error, null);

    private void AdvanceHours(int hours)
    {
        for (var elapsed = 0; elapsed < hours; elapsed++)
        {
            hour++;
            shipments.RemoveAll(entry =>
            {
                var (shipment, revenue) = entry;
                if (shipment.ArrivalHour > hour)
                    return false;

                if (shipment.Direction == ShipmentDirection.Incoming)
                    stock[shipment.ProductId] = stock.GetValueOrDefault(shipment.ProductId) + shipment.Quantity;
                else
                    cash += revenue;

                return true;
            });

            foreach (var order in orders.Values.Where(order => order.DeadlineHour < hour).ToArray())
                orders.Remove(order.Id);

            if (hour % 3 == 0)
            {
                var order = Market.GenerateOrder(demand, hour);
                orders.Add(order.Id, order);
            }
        }
    }
}
