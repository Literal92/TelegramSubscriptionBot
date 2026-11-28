namespace TelegramSubscriptionBot.Application.Services;

/// <summary>
/// Adds whole calendar months with end-of-month clamping (e.g. Jan 31 + 1 month = Feb 28/29).
/// </summary>
public sealed class CalendarMonthCalculator
{
    public DateTimeOffset AddCalendarMonths(DateTimeOffset value, int months, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(value, timeZone);
        var localDate = DateOnly.FromDateTime(local.DateTime);
        var resultDate = AddCalendarMonths(localDate, months);

        var localTime = local.TimeOfDay;
        var candidateLocal = resultDate.ToDateTime(TimeOnly.FromTimeSpan(localTime), DateTimeKind.Unspecified);

        // Clamp time if DST makes the exact local time invalid.
        if (timeZone.IsInvalidTime(candidateLocal))
        {
            candidateLocal = candidateLocal.AddHours(1);
        }

        var utc = TimeZoneInfo.ConvertTimeToUtc(candidateLocal, timeZone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    public DateOnly AddCalendarMonths(DateOnly date, int months)
    {
        var totalMonths = date.Year * 12 + (date.Month - 1) + months;
        var year = Math.DivRem(totalMonths, 12, out var monthIndex);
        var month = monthIndex + 1;
        var day = Math.Min(date.Day, DateTime.DaysInMonth(year, month));
        return new DateOnly(year, month, day);
    }

    public DateTimeOffset GetStartOfLocalDayUtc(DateTimeOffset utcMoment, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(utcMoment, timeZone);
        var startLocal = local.Date;
        var utc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified), timeZone);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    public DateTimeOffset GetEndOfLocalDayUtc(DateTimeOffset utcMoment, TimeZoneInfo timeZone)
    {
        var start = GetStartOfLocalDayUtc(utcMoment, timeZone);
        return start.AddDays(1).AddTicks(-1);
    }
}
