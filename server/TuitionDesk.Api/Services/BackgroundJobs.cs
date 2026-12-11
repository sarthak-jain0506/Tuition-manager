using Microsoft.EntityFrameworkCore;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Services;

public class ReminderOptions
{
    public int DailyLimit { get; set; } = 5;
    public int StartHour { get; set; } = 10;
    public int EndHour { get; set; } = 19;
    public int MinGapMinutes { get; set; } = 2;
    public int MaxGapMinutes { get; set; } = 5;
    public int DueDay { get; set; } = 5;              // reminders start from this day of the month
    public int RepeatEveryDays { get; set; } = 3;     // don't remind the same parent more often
    public int MaxPerFee { get; set; } = 3;           // stop after this many reminders for one month's fee
}

/// Creates each active student's fee record for the current month. Safe to run again and again.
public class FeeGenerator(IServiceScopeFactory scopes, ILogger<FeeGenerator> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await GenerateFor(Clock.TodayIst, ct); }
            catch (Exception ex) { log.LogError(ex, "Fee generation failed"); }
            await Task.Delay(TimeSpan.FromHours(1), ct);
        }
    }

    public async Task GenerateFor(DateOnly today, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var monthEnd = new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1);

        var missing = await db.Students
            .Where(s => s.IsActive && s.JoinedOn <= monthEnd)
            .Where(s => !db.FeeRecords.Any(f => f.StudentId == s.Id && f.Year == today.Year && f.Month == today.Month))
            .ToListAsync(ct);

        foreach (var s in missing)
            db.FeeRecords.Add(new FeeRecord { StudentId = s.Id, Year = today.Year, Month = today.Month, Amount = s.MonthlyFee });

        if (missing.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            log.LogInformation("Created {Count} fee records for {Month}/{Year}", missing.Count, today.Month, today.Year);
            await scope.ServiceProvider.GetRequiredService<Sync>().Changed("fees", "System", "Monthly fees created", $"{missing.Count}");
        }
    }
}

/// Sends at most DailyLimit reminders a day, one parent at a time, with a random gap,
/// only between StartHour and EndHour IST. Paused fees are skipped and resume on their date.
public class ReminderScheduler(IServiceScopeFactory scopes, IConfiguration config, ILogger<ReminderScheduler> log) : BackgroundService
{
    private DateTime _nextAtIst = DateTime.MinValue;
    private readonly Random _random = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), ct); // let the app start
        while (!ct.IsCancellationRequested)
        {
            try { await Tick(ct); }
            catch (Exception ex) { log.LogError(ex, "Reminder tick failed"); }
            await Task.Delay(TimeSpan.FromMinutes(1), ct);
        }
    }

    private async Task Tick(CancellationToken ct)
    {
        var opt = config.GetSection("Reminders").Get<ReminderOptions>() ?? new ReminderOptions();
        var now = Clock.NowIst;
        var today = DateOnly.FromDateTime(now);

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await ClearEndedPauses(db, today, ct);

        if (now.Hour < opt.StartHour || now.Hour >= opt.EndHour || now < _nextAtIst) return;

        var dayStartUtc = Clock.StartOfTodayUtc;
        var sentToday = await db.ReminderMessages
            .Where(m => m.CreatedAt >= dayStartUtc && m.FeeRecordIds != "")
            .Select(m => m.ParentPhone).ToListAsync(ct);
        if (sentToday.Count >= opt.DailyLimit) return;

        var repeatCutoff = DateTime.UtcNow.AddDays(-opt.RepeatEveryDays);
        var currentKey = today.Year * 12 + today.Month;

        var candidates = await db.FeeRecords.Include(f => f.Student)
            .Where(f => f.Status != FeeStatus.Paid
                        && f.Student!.IsActive && !f.Student.RemindersOff
                        && (f.PausedUntil == null || f.PausedUntil <= today)
                        && f.RemindersSent < opt.MaxPerFee
                        && (f.LastReminderAt == null || f.LastReminderAt <= repeatCutoff))
            .ToListAsync(ct);

        var due = candidates
            .Where(f => f.Year * 12 + f.Month < currentKey || (f.Year * 12 + f.Month == currentKey && today.Day >= opt.DueDay))
            .Where(f => !sentToday.Contains(f.Student!.ParentPhone))
            .GroupBy(f => f.Student!.ParentPhone)
            .OrderBy(g => g.Min(f => f.Year * 12 + f.Month))
            .ThenBy(g => g.Min(f => f.LastReminderAt ?? DateTime.MinValue))
            .FirstOrDefault();

        if (due is null) return;

        var fees = due.ToList();
        var first = fees[0].Student!;
        var lang = first.MessageLanguage;
        var tuitionName = config["App:TuitionName"] ?? "Tuition";

        var msg = new ReminderMessage
        {
            ParentPhone = due.Key,
            ParentName = first.ParentName,
            Text = MessageText.FeeReminder(lang, first.ParentName, fees, tuitionName),
            FeeRecordIds = string.Join(",", fees.Select(f => f.Id)),
            WantWhatsApp = fees.Any(f => f.Student!.Channel != Channel.Sms),
            WantSms = fees.Any(f => f.Student!.Channel != Channel.WhatsApp),
            CreatedAt = DateTime.UtcNow
        };
        db.ReminderMessages.Add(msg);
        foreach (var f in fees)
        {
            f.RemindersSent++;
            f.LastReminderAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        await scope.ServiceProvider.GetRequiredService<MessageDispatcher>().Dispatch(msg, ct);

        _nextAtIst = now.AddMinutes(_random.Next(opt.MinGapMinutes, opt.MaxGapMinutes + 1)).AddSeconds(_random.Next(0, 60));
        log.LogInformation("Reminder sent to {Phone}; next not before {Next}", due.Key, _nextAtIst);
    }

    private static async Task ClearEndedPauses(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var ended = await db.FeeRecords.Where(f => f.PausedUntil != null && f.PausedUntil <= today).ToListAsync(ct);
        if (ended.Count == 0) return;
        foreach (var f in ended)
        {
            f.PausedUntil = null; f.PauseReason = null; f.PausedBy = null; f.PausedByName = null; f.Version++;
        }
        await db.SaveChangesAsync(ct);
    }
}
