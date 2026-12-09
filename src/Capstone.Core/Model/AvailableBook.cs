using Capstone.Core.Reflection;

namespace Capstone.Core.Model;

/// <summary>A copy that is in the shop, on a shelf, ready to be rented.</summary>
public sealed class AvailableBook : Book
{
    // Backing field: the property below checks a value, this stores it.
    private readonly string _shelfName = "Front desk";

    /// <summary>Where to find it. Never blank: a copy with no shelf is at the front desk.</summary>
    [Show("Shelf", Order = 4)]
    public string ShelfName
    {
        get => _shelfName;
        init => _shelfName = string.IsNullOrWhiteSpace(value) ? "Front desk" : value.Trim();
    }

    public override string Describe() => $"{Card()} · on shelf {ShelfName}";
}
