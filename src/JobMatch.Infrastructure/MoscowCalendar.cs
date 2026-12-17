namespace JobMatch.Infrastructure;

public static class MoscowCalendar
{
    public static DateOnly GetDate(DateTimeOffset timestamp)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Moscow", out var moscow)
            ? moscow
            : TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, zone).DateTime);
    }
}
