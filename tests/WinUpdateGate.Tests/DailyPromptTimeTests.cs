using WinUpdateGate.Services;

namespace WinUpdateGate.Tests;

public class DailyPromptTimeTests
{
    [Theory]
    [InlineData("00:00", 12, 0, "AM")]
    [InlineData("12:00", 12, 0, "PM")]
    [InlineData("09:05", 9, 5, "AM")]
    [InlineData("23:55", 11, 55, "PM")]
    public void TwelveHourScheduleRoundTrips(string value, int hour, int minute, string period)
    {
        var time = DailyPromptTime.From24Hour(value);
        Assert.Equal(new DailyPromptTime(hour, minute, period), time);
        Assert.Equal(value, time.To24Hour());
    }

    [Fact]
    public void ExistingOddMinuteUsesPreviousFiveMinuteChoice()
    {
        Assert.Equal("23:55", DailyPromptTime.From24Hour("23:59").To24Hour());
    }
}
