namespace Cerebroid.Api.Configuration;

public sealed class ScheduleOptions
{
    public const string SectionName = "Schedule";

    public string DatabasePath { get; set; } = "Data/cerebroid.db";

    /// <summary>How often the background worker checks for due add/remove actions.</summary>
    public int PollIntervalSeconds { get; set; } = 30;
}
