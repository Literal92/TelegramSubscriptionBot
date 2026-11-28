using Microsoft.Extensions.Options;
using TelegramSubscriptionBot.Application.Options;

namespace TelegramSubscriptionBot.Application.Services;

public interface IGroupTimezoneProvider
{
    TimeZoneInfo GetTimeZone();
}

public sealed class GroupTimezoneProvider : IGroupTimezoneProvider
{
    private readonly TimeZoneInfo _timeZone;

    public GroupTimezoneProvider(IOptions<BotOptions> options)
    {
        var id = string.IsNullOrWhiteSpace(options.Value.GroupTimezone)
            ? "UTC"
            : options.Value.GroupTimezone.Trim();

        try
        {
            _timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            // IANA ids on Windows may need conversion; fall back to UTC.
            _timeZone = TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            _timeZone = TimeZoneInfo.Utc;
        }
    }

    public TimeZoneInfo GetTimeZone() => _timeZone;
}
