namespace Simulation.Engine.Tests;

public sealed class EconomicSimulationTests
{
    private readonly EconomicSimulation simulation = new();

    [Fact]
    public void StartsPausedWithInitialCapitalAndEmptyStock()
    {
        var state = simulation.GetSnapshot();
        Assert.True(state.IsPaused);
        Assert.Equal(0, state.Hour);
        Assert.Equal(10_000m, state.Cash);
        Assert.Empty(state.Stock);
        Assert.Empty(state.OpenOrders);
        Assert.Empty(state.PendingShipments);
    }

    [Fact]
    public void PurchaseChargesImmediatelyAndAddsStockOnArrival()
    {
        var result = simulation.Buy("local", "coffee", 5);
        Assert.True(result.Succeeded);
        Assert.Equal(9_908m, simulation.GetSnapshot().Cash);
        Assert.Equal(2, result.Shipment!.ArrivalHour);
        simulation.Advance(1);
        var beforeDelivery = simulation.GetSnapshot();
        Assert.Empty(beforeDelivery.Stock);
        Assert.Single(beforeDelivery.PendingShipments);
        simulation.Advance(1);
        Assert.Equal(5, simulation.GetSnapshot().Stock["coffee"]);
        Assert.Empty(simulation.GetSnapshot().PendingShipments);
        Assert.Empty(beforeDelivery.Stock);
    }

    [Theory]
    [InlineData("local", 0, TransactionError.InvalidQuantity)]
    [InlineData("local", -1, TransactionError.InvalidQuantity)]
    [InlineData("unknown", 1, TransactionError.UnknownOffer)]
    [InlineData("local", int.MaxValue, TransactionError.InsufficientFunds)]
    public void RejectedPurchaseDoesNotChangeState(string supplier, int quantity, TransactionError error)
    {
        var result = simulation.Buy(supplier, "coffee", quantity);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Shipment);
        Assert.Equal(10_000m, simulation.GetSnapshot().Cash);
        Assert.Empty(simulation.GetSnapshot().PendingShipments);
    }

    [Fact]
    public void SaleRemovesStockImmediatelyAndPaysOnArrivalAtDeadline()
    {
        simulation.Advance(3);
        var order = Assert.Single(simulation.GetSnapshot().OpenOrders);
        Assert.Equal(TransactionError.InsufficientStock, simulation.Sell(order.Id).Error);
        Assert.True(simulation.Buy("local", order.ProductId, order.Quantity).Succeeded);

        simulation.Advance((int)order.DeadlineHour - order.LeadTimeHours - 3);
        var cashBeforeSale = simulation.GetSnapshot().Cash;
        var result = simulation.Sell(order.Id);
        Assert.True(result.Succeeded);
        Assert.Equal(order.DeadlineHour, result.Shipment!.ArrivalHour);
        Assert.Equal(TransactionError.OrderNotOpen, simulation.Sell(order.Id).Error);
        Assert.Equal(0, simulation.GetSnapshot().Stock[order.ProductId]);
        simulation.Advance(order.LeadTimeHours - 1);
        Assert.Equal(cashBeforeSale - order.DeliveryCost, simulation.GetSnapshot().Cash);
        simulation.Advance(1);
        Assert.Equal(cashBeforeSale - order.DeliveryCost + order.Quantity * order.UnitPrice,
            simulation.GetSnapshot().Cash);
        Assert.Empty(simulation.GetSnapshot().PendingShipments);
    }

    [Fact]
    public void LateSaleIsRejectedAndOrderExpiresAfterDeadline()
    {
        simulation.Advance(3);
        var order = Assert.Single(simulation.GetSnapshot().OpenOrders);
        simulation.Advance((int)order.DeadlineHour - 3);
        Assert.Equal(TransactionError.DeliveryTooLate, simulation.Sell(order.Id).Error);
        simulation.Advance(1);
        Assert.Equal(TransactionError.OrderNotOpen, simulation.Sell(order.Id).Error);
        Assert.Equal(10_000m, simulation.GetSnapshot().Cash);
    }

    [Fact]
    public void ResetClearsShipmentsAndRestartsDemandWithNewIds()
    {
        simulation.Advance(3);
        var order = Assert.Single(simulation.GetSnapshot().OpenOrders);
        Assert.True(simulation.Buy("central", order.ProductId, 5).Succeeded);
        simulation.SetSpeed(10);
        simulation.Resume();
        Assert.Throws<InvalidOperationException>(() => simulation.Advance(1));
        simulation.Reset();

        var state = simulation.GetSnapshot();
        Assert.True(state.IsPaused);
        Assert.Equal(1, state.Speed);
        Assert.Equal(0, state.Hour);
        Assert.Equal(10_000m, state.Cash);
        Assert.Empty(state.OpenOrders);
        Assert.Empty(state.PendingShipments);
        Assert.Empty(state.Stock);

        simulation.Advance(3);
        var next = Assert.Single(simulation.GetSnapshot().OpenOrders);
        Assert.NotEqual(order.Id, next.Id);
        Assert.Equal(order with { Id = next.Id }, next);
        Assert.Equal(TransactionError.OrderNotOpen, simulation.Sell(order.Id).Error);
    }

    [Fact]
    public async Task OnlyOneRealtimeClockCanRunAndCancellationReleasesIt()
    {
        using var cancellation = new CancellationTokenSource();
        var clock = simulation.RunAsync(cancellation.Token);
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => simulation.RunAsync(cancellation.Token));
        }
        finally
        {
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => clock);
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => simulation.RunAsync(cancellation.Token));
    }
}
