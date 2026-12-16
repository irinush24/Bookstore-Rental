namespace Capstone.Core.Model;

/// <summary>Read in an evening: one week, and the lowest late rate.</summary>
public sealed record Comic : Book
{
    public override int RentalDays => 7;

    public override decimal DailyRate => 0.25m;

    public override string Describe() => $"{Card()} · a comic, back within {RentalDays} days";
}
