using Capstone.Core.Model;

namespace Capstone.Core.ViewModels;

/// <summary>One row of the "Customers" side panel: who they are, and how their rentals are going.</summary>
public sealed record CustomerLine(Customer Customer, string Contact, string Rentals)
{
    public override string ToString() => Customer.Name; // what the Rent dropdown shows
}
