namespace WinUpdateGate.Services;

public sealed record DailyPromptTime(int Hour, int Minute, string Period)
{
    public static DailyPromptTime From24Hour(string value)
    {
        var time = TimeOnly.ParseExact(value, "HH:mm");
        return new(time.Hour % 12 == 0 ? 12 : time.Hour % 12, time.Minute / 5 * 5, time.Hour < 12 ? "AM" : "PM");
    }

    public string To24Hour()
    {
        if (Hour is < 1 or > 12 || Minute is < 0 or > 55 || Minute % 5 != 0 || Period is not ("AM" or "PM"))
            throw new ArgumentException("Choose an hour, a five-minute interval, and AM or PM.");
        return new TimeOnly(Hour % 12 + (Period == "PM" ? 12 : 0), Minute).ToString("HH:mm");
    }
}
