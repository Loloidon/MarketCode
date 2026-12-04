using Simulation.Engine;

var simulation = new EconomicSimulation();
using var stop = new CancellationTokenSource();
var clock = simulation.RunAsync(stop.Token);
simulation.Resume();

Console.WriteLine("MarketCode — etat, marche, pause, reprise, vitesse <1-100>, reset, quitter");

try
{
    while (Console.ReadLine() is { } line)
    {
        var command = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (command.Length == 0)
            continue;

        switch (command[0].ToLowerInvariant())
        {
            case "etat":
                ShowState(simulation.GetSnapshot());
                break;
            case "marche":
                foreach (var product in simulation.Market.Products)
                    Console.WriteLine($"{product.Id} : {product.Name}");
                foreach (var supplier in simulation.Market.Suppliers)
                    Console.WriteLine($"{supplier.Id} : {supplier.Name}");
                foreach (var offer in simulation.Market.Offers)
                    Console.WriteLine($"{offer.SupplierId}/{offer.ProductId} : {offer.UnitPrice} €/unité, port {offer.DeliveryCost} €, délai {offer.LeadTimeHours} h");
                break;
            case "pause":
                simulation.Pause();
                Console.WriteLine("En pause.");
                break;
            case "reprise":
                simulation.Resume();
                Console.WriteLine("Simulation reprise.");
                break;
            case "vitesse":
                if (command.Length == 2 && int.TryParse(command[1], out var speed)
                    && speed is >= 1 and <= EconomicSimulation.MaxSpeed)
                {
                    simulation.SetSpeed(speed);
                    Console.WriteLine($"Vitesse ×{speed}.");
                }
                else
                {
                    Console.WriteLine($"Usage : vitesse <1-{EconomicSimulation.MaxSpeed}>");
                }
                break;
            case "reset":
                simulation.Reset();
                Console.WriteLine("Simulation réinitialisée et en pause.");
                break;
            case "quitter":
                return;
            default:
                Console.WriteLine("Commande inconnue.");
                break;
        }
    }
}
finally
{
    await stop.CancelAsync();
    try
    {
        await clock;
    }
    catch (OperationCanceledException) when (stop.IsCancellationRequested)
    {
        // Arrêt normal de l'horloge.
    }
}

static void ShowState(SimulationSnapshot state)
{
    var status = state.IsPaused ? "pause" : "en cours";
    Console.WriteLine($"Heure {state.Hour} | {status} | vitesse ×{state.Speed} | caisse {state.Cash} €");

    Console.WriteLine("Stocks :");
    foreach (var (productId, quantity) in state.Stock)
        Console.WriteLine($"  {productId} : {quantity}");

    Console.WriteLine("Commandes ouvertes :");
    foreach (var order in state.OpenOrders)
        Console.WriteLine($"  {order.Id} | {order.CustomerId} | {order.Quantity} × {order.ProductId} à {order.UnitPrice} €/unité | échéance h{order.DeadlineHour} | port {order.DeliveryCost} € ({order.LeadTimeHours} h)");

    Console.WriteLine("Livraisons en cours :");
    foreach (var shipment in state.PendingShipments)
        Console.WriteLine($"  {shipment.Id} | {shipment.Direction} | {shipment.Quantity} × {shipment.ProductId} | arrivée h{shipment.ArrivalHour}");
}
