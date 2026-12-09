using Capstone.Core.Services;
using Capstone.Core.Storage;

namespace Capstone.Api;

/// <summary>
/// Once a day (first run at startup): re-reads the saved library, so it sees what the window changed,
/// and emails every borrower whose copy is due back in the next few days.
/// </summary>
public sealed class DueDateReminderWorker(ILogger<DueDateReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reminders = new DueDateReminderService(new EmailNotificationService(line => logger.LogInformation("{Email}", line)));
        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                var library = await new LibraryFile().LoadAsync(LibraryFile.DefaultPath);
                var sent = reminders.SendReminders(library, DateTime.Today);
                logger.LogInformation("Due-date check done: {Count} reminder(s) sent.", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A bad day (file locked, unreadable) must not stop tomorrow's run.
                logger.LogError(ex, "Due-date check failed; trying again in {Interval}.", Interval);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
