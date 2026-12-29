namespace PracticumEventManagement.Application;

public static class EventTime
{
    // Даты без указания часового пояса считаем временем UTC.
    public static DateTime NormalizeToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(
                value, DateTimeKind.Utc),
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        };
    }
}
