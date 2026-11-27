namespace CoreApi.Domain;

public sealed class SlaPolicy
{
    public Guid KlantID { get; set; }
    public Klant Klant { get; set; } = null!;

    public string TimeZoneId { get; set; } = "UTC";
    public int WorkingDaysMask { get; set; } = 31;
    public TimeOnly BusinessDayStart { get; set; } = new(9, 0);
    public TimeOnly BusinessDayEnd { get; set; } = new(17, 0);

    public ICollection<SlaPriorityRule> Rules { get; set; } = new List<SlaPriorityRule>();
}
