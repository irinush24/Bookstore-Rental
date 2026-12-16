namespace Capstone.Core.Model;

/// <summary>Needed for longer, and by the whole class: four weeks, and the highest late rate.</summary>
public sealed record Textbook : Book
{
    public override int RentalDays => 28;

    public override decimal DailyRate => 0.75m;

    public override string Describe() => $"{Card()} · a textbook, lent for {RentalDays} days of study";
}
