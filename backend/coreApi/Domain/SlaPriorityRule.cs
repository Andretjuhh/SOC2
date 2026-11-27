namespace CoreApi.Domain;

public enum SlaPriority
{
    P1 = 1,
    P2 = 2,
    P3 = 3,
    P4 = 4
}

public enum SlaTargetUnit
{
    BusinessMinutes = 1,
    BusinessHours = 2,
    BusinessDays = 3
}

public sealed class SlaPriorityRule
{
    public Guid KlantID { get; set; }
    public SlaPolicy Policy { get; set; } = null!;
    public SlaPriority Priority { get; set; }
    public int ResponseTarget { get; set; }
    public SlaTargetUnit ResponseTargetUnit { get; set; }
    public int ResolutionTarget { get; set; }
    public SlaTargetUnit ResolutionTargetUnit { get; set; }
}
