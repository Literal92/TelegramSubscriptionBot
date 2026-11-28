using TelegramSubscriptionBot.Application.Services;

namespace TelegramSubscriptionBot.UnitTests.Calendar;

public class CalendarMonthCalculatorTests
{
    private readonly CalendarMonthCalculator _calc = new();
    private readonly TimeZoneInfo _utc = TimeZoneInfo.Utc;

    [Fact]
    public void January15_PlusOneMonth_IsFebruary15()
    {
        var start = new DateTimeOffset(2024, 1, 15, 10, 0, 0, TimeSpan.Zero);
        var result = _calc.AddCalendarMonths(start, 1, _utc);
        Assert.Equal(new DateTimeOffset(2024, 2, 15, 10, 0, 0, TimeSpan.Zero), result);
    }

    [Fact]
    public void January31_PlusOneMonth_IsFebruary29_InLeapYear()
    {
        var start = new DateTimeOffset(2024, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var result = _calc.AddCalendarMonths(start, 1, _utc);
        Assert.Equal(new DateTimeOffset(2024, 2, 29, 12, 0, 0, TimeSpan.Zero), result);
    }

    [Fact]
    public void January31_PlusOneMonth_IsFebruary28_InNonLeapYear()
    {
        var start = new DateTimeOffset(2025, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var result = _calc.AddCalendarMonths(start, 1, _utc);
        Assert.Equal(new DateTimeOffset(2025, 2, 28, 12, 0, 0, TimeSpan.Zero), result);
    }

    [Fact]
    public void March31_PlusOneMonth_IsApril30()
    {
        var start = new DateTimeOffset(2024, 3, 31, 8, 0, 0, TimeSpan.Zero);
        var result = _calc.AddCalendarMonths(start, 1, _utc);
        Assert.Equal(new DateTimeOffset(2024, 4, 30, 8, 0, 0, TimeSpan.Zero), result);
    }

    [Fact]
    public void DateOnly_LeapYear_Handled()
    {
        var result = _calc.AddCalendarMonths(new DateOnly(2024, 1, 31), 1);
        Assert.Equal(new DateOnly(2024, 2, 29), result);
    }

    [Fact]
    public void Timezone_StartOfLocalDay_UsesConfiguredZone()
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById("UTC");
        var moment = new DateTimeOffset(2024, 6, 15, 3, 30, 0, TimeSpan.Zero);
        var start = _calc.GetStartOfLocalDayUtc(moment, tz);
        Assert.Equal(new DateTimeOffset(2024, 6, 15, 0, 0, 0, TimeSpan.Zero), start);
    }
}
