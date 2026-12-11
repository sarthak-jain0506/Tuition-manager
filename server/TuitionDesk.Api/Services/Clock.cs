namespace TuitionDesk.Api.Services;

/// All business dates and times are in India Standard Time.
public static class Clock
{
    private static readonly TimeZoneInfo Ist = FindIst();

    private static TimeZoneInfo FindIst()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"); }
    }

    public static DateTime NowIst => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Ist);
    public static DateOnly TodayIst => DateOnly.FromDateTime(NowIst);

    /// Midnight IST today, as a UTC DateTime (for comparing with stored UTC timestamps).
    public static DateTime StartOfTodayUtc =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(NowIst.Date, DateTimeKind.Unspecified), Ist);

    public static DateOnly FirstOfNextMonth(DateOnly d) => new DateOnly(d.Year, d.Month, 1).AddMonths(1);

    /// Keeps the last 10 digits so "+91 98765-43210" and "9876543210" match.
    public static string NormalizePhone(string? raw)
    {
        var digits = new string((raw ?? "").Where(char.IsDigit).ToArray());
        return digits.Length > 10 ? digits[^10..] : digits;
    }
}
