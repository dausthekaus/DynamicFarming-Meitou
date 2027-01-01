using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace DynamicTasks;

// Meitou 0.61 passes the worker to both operations and the world to Offers.
// Bind once before patching, so a changed signature cannot crash a trip mid-game.
internal static class ProductionCalls
{
    internal delegate bool OfferCheck(ProductionSystem system, World world, Machine source, Machine store,
        CharacterCold worker, Inventory inventory);
    internal delegate void Pickup(ProductionSystem system, World world, CharacterCold worker, Machine target,
        Machine store, string item, Inventory inventory);

    internal static OfferCheck Offers { get; private set; } = null!;
    internal static Pickup FetchAt { get; private set; } = null!;

    static T? Find<T>(string name, params Type[] parameters) where T : Delegate =>
        typeof(ProductionSystem).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            parameters)?.CreateDelegate<T>();

    internal static void Bind()
    {
        Offers = Find<OfferCheck>(nameof(Offers), typeof(World), typeof(Machine), typeof(Machine),
            typeof(CharacterCold), typeof(Inventory)) ?? LegacyOffers();
        FetchAt = Find<Pickup>(nameof(FetchAt), typeof(World), typeof(CharacterCold), typeof(Machine),
            typeof(Machine), typeof(string), typeof(Inventory)) ?? LegacyFetch();
    }

    static OfferCheck LegacyOffers()
    {
        var offers = Find<Func<ProductionSystem, Machine, Machine, Inventory, bool>>(nameof(Offers),
            typeof(Machine), typeof(Machine), typeof(Inventory))
            ?? throw new MissingMethodException(nameof(ProductionSystem), nameof(Offers));
        return (system, _, source, store, _, inventory) => offers(system, source, store, inventory);
    }

    static Pickup LegacyFetch()
    {
        var fetch = Find<Action<ProductionSystem, World, Machine, Machine, string, Inventory>>(nameof(FetchAt),
            typeof(World), typeof(Machine), typeof(Machine), typeof(string), typeof(Inventory))
            ?? throw new MissingMethodException(nameof(ProductionSystem), nameof(FetchAt));
        return (system, world, _, target, store, item, inventory) => fetch(system, world, target, store, item, inventory);
    }
}
