namespace Simulation.Engine;

/// <summary>Catalogue et conditions du marché initial.</summary>
public sealed class Market
{
    public IReadOnlyList<Product> Products { get; } = Array.AsReadOnly(
        new Product[] { new("coffee", "Café"), new("tea", "Thé"), new("cocoa", "Cacao") });

    public IReadOnlyList<Supplier> Suppliers { get; } = Array.AsReadOnly(
        new Supplier[] { new("central", "Centrale"), new("local", "Comptoir local") });

    public IReadOnlyList<Customer> Customers { get; } = Array.AsReadOnly(
        new Customer[] { new("grocer", "Épicerie"), new("cafe", "Café du quartier") });

    public IReadOnlyList<SupplierOffer> Offers { get; } = Array.AsReadOnly(
        new SupplierOffer[]
        {
            new("central", "coffee", 13m, 24m, 5),
            new("central", "tea", 8m, 20m, 4),
            new("central", "cocoa", 10m, 22m, 6),
            new("local", "coffee", 16m, 12m, 2),
            new("local", "tea", 10m, 10m, 2),
            new("local", "cocoa", 13m, 11m, 3)
        });

    internal CustomerOrder GenerateOrder(Random random, long hour)
    {
        var product = Products[random.Next(Products.Count)];
        var customer = Customers[random.Next(Customers.Count)];
        var cheapestPrice = Offers.Where(offer => offer.ProductId == product.Id)
            .Min(offer => offer.UnitPrice);

        return new CustomerOrder(Guid.NewGuid(), customer.Id, product.Id, random.Next(3, 21),
            cheapestPrice + random.Next(4, 10), hour + random.Next(6, 15), 15m, 2);
    }
}
