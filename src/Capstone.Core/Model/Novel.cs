namespace Capstone.Core.Model;

/// <summary>Read once, for pleasure: two weeks.</summary>
public sealed record Novel : Book
{
    public override int RentalDays => 14;

    public override decimal DailyRate => 0.50m;

    public override string Describe() => $"{Card()} · a novel, {RentalDays} days to finish it";
}
