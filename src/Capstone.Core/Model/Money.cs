namespace Capstone.Core.Model;

/// <summary>An amount and its currency. Always decimal: double can't hold 0.10 exactly, and fees add up.</summary>
public sealed record Money(decimal Amount, string Currency = Money.DefaultCurrency)
{
    public const string DefaultCurrency = "RON";

    public override string ToString() => $"{Amount:0.00} {Currency}";
}
