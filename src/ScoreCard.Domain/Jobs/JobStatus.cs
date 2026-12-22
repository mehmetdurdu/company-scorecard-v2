namespace ScoreCard.Domain.Jobs;

/// <summary>BR-4: AKTİF → TAMAMLANDI | İPTAL; both outcomes are final.</summary>
public enum JobStatus
{
    Active = 1,
    Completed = 2,
    Cancelled = 3,
}

/// <summary>A user action on a job's status (spec 0003, Requirement 5).</summary>
public enum JobAction
{
    Complete = 1,
    Cancel = 2,
}

public static class JobStatuses
{
    public static bool IsFinal(this JobStatus status) => status is JobStatus.Completed or JobStatus.Cancelled;
}
