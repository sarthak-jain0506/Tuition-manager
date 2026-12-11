using TuitionDesk.Api.Services;
using Xunit;

namespace TuitionDesk.Api.Tests;

public class ReplyHandlerTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);

    [Theory]
    [InlineData("agle mahine de denge", 2027, 1, 1)]
    [InlineData("15 tarik ko de denge", 2026, 12, 15)]
    [InlineData("10 तारीख को दे देंगे", 2027, 1, 10)]   // 10th has passed this month → next month
    [InlineData("२० तारीख तक", 2026, 12, 20)]          // Devanagari digits (already normalized by handler)
    [InlineData("will pay on 31st", 2026, 12, 31)]
    public void PauseUntil_reads_dates(string text, int y, int m, int d)
    {
        // The handler normalizes Devanagari digits before calling PauseUntil.
        var normalized = new string(text.ToLowerInvariant()
            .Select(c => c is >= '०' and <= '९' ? (char)('0' + (c - '०')) : c).ToArray());
        Assert.Equal(new DateOnly(y, m, d), ReplyHandler.PauseUntil(normalized, Today));
    }

    [Fact]
    public void Phone_numbers_are_normalized()
    {
        Assert.Equal("9876543210", Clock.NormalizePhone("+91 98765-43210"));
        Assert.Equal("9876543210", Clock.NormalizePhone("919876543210@s.whatsapp.net"));
    }
}
