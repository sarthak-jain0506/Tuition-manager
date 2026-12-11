using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TuitionDesk.Api.Data;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Services;

/// Reads a parent's reply (WhatsApp or SMS). If it says they will pay later,
/// reminders for that parent's pending fees are paused.
public partial class ReplyHandler(AppDbContext db, Sync sync, ILogger<ReplyHandler> log)
{
    public static readonly string[] DefaultPhrases =
    [
        "next month", "agle mahine", "agle month", "agle mahene", "अगले महीने", "अगले माह", "अगले मंथ",
        "baad mein", "baad me", "बाद में", "pay later", "will pay", "salary", "सैलरी", "तनख्वाह",
        "de denge", "de dunga", "de dungi", "दे देंगे", "दे दूंगा", "दे दूंगी", "tarik ko", "tareekh ko", "तारीख को"
    ];

    public async Task HandleReply(string from, string text, string channel)
    {
        var phone = Clock.NormalizePhone(from);
        if (phone.Length != 10 || string.IsNullOrWhiteSpace(text)) return;

        var fees = await db.FeeRecords.Include(f => f.Student)
            .Where(f => f.Student!.ParentPhone == phone && f.Status != FeeStatus.Paid)
            .ToListAsync();

        var isParent = fees.Count > 0 || await db.Students.AnyAsync(s => s.ParentPhone == phone);
        if (!isParent) return; // not one of our parents: ignore

        var parentName = fees.FirstOrDefault()?.Student?.ParentName
                         ?? (await db.Students.FirstAsync(s => s.ParentPhone == phone)).ParentName;
        var names = string.Join(", ", fees.Select(f => f.Student!.Name).Distinct());

        var phrases = await db.PausePhrases.Select(p => p.Phrase).ToListAsync();
        var normalized = Normalize(text);
        var matched = phrases.FirstOrDefault(p => normalized.Contains(Normalize(p)));

        if (matched is null || fees.Count == 0)
        {
            await sync.Notify(NotificationKind.UnmatchedReply, $"Reply from {parentName}",
                $"{channel}: \"{text}\"" + (names.Length > 0 ? $" ({names})" : ""));
            return;
        }

        var until = PauseUntil(normalized, Clock.TodayIst);
        foreach (var f in fees)
        {
            f.PausedUntil = until;
            f.PauseReason = text.Length > 500 ? text[..500] : text;
            f.PausedBy = PausedBy.Auto;
            f.PausedByName = "Auto";
            f.Version++;
        }
        await db.SaveChangesAsync();
        log.LogInformation("Auto-paused {Count} fees for {Phone} until {Until}", fees.Count, phone, until);

        await sync.Notify(NotificationKind.AutoPaused, $"Reminders paused: {names}",
            $"{parentName} said \"{text}\". Paused until {until:dd MMM}.", fees[0].Id);
        await sync.Changed("fees", "Auto", "Paused from reply", $"{phone} until {until}");
    }

    /// "15 tarik ko" / "15 तारीख" / "15th" → that day (this month if still ahead, else next month).
    /// Anything else → the 1st of next month.
    public static DateOnly PauseUntil(string normalizedText, DateOnly today)
    {
        var m = DayRegex().Match(normalizedText);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var day) && day is >= 1 and <= 31)
        {
            var monthStart = new DateOnly(today.Year, today.Month, 1);
            if (day <= today.Day) monthStart = monthStart.AddMonths(1);
            var clamped = Math.Min(day, DateTime.DaysInMonth(monthStart.Year, monthStart.Month));
            return new DateOnly(monthStart.Year, monthStart.Month, clamped);
        }
        return Clock.FirstOfNextMonth(today);
    }

    private static string Normalize(string s)
    {
        var chars = s.ToLowerInvariant().Select(c => c is >= '०' and <= '९' ? (char)('0' + (c - '०')) : c);
        return MultiSpace().Replace(new string(chars.ToArray()), " ").Trim();
    }

    [GeneratedRegex(@"\b(\d{1,2})\s*(?:st|nd|rd|th|tarik|tareekh|tarikh|tareek|तारीख़|तारीख|तक|date)")]
    private static partial Regex DayRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpace();
}
