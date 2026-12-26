namespace ScoreCard.Domain.Jobs;

/// <summary>
/// How a job's contract amount is spread over months (docs/domain.md, Dağıtım şablonu; spec 0004, Requirement 2).
/// v1: one-time, N equal installments, manual. Open-ended monthly is B-21.
/// </summary>
public enum AllocationTemplate
{
    OneTime,
    EqualInstallments,
    Manual,
}
