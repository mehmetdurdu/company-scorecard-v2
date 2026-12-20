namespace ScoreCard.Domain.Quotes;

/// <summary>BR-2: TASLAK → GÖNDERİLDİ ⇄ REVİZYONDA → KAZANILDI | KAYBEDİLDİ | VAZGEÇİLDİ.</summary>
public enum QuoteStatus
{
    Draft = 1,
    Sent = 2,
    InRevision = 3,
    Won = 4,
    Lost = 5,
    Abandoned = 6,
}

/// <summary>Why a quote was lost; feeds the win-rate report (docs/domain.md, Kayıp nedeni).</summary>
public enum LossReason
{
    Price = 1,
    Competitor = 2,
    Timing = 3,
    Other = 4,
}

/// <summary>A user action on a quote's status (Requirement 5).</summary>
public enum QuoteAction
{
    Send = 1,
    StartRevision = 2,
    Win = 3,
    Lose = 4,
    Abandon = 5,
}

public static class QuoteStatuses
{
    public static bool IsOpen(this QuoteStatus status) =>
        status is QuoteStatus.Draft or QuoteStatus.Sent or QuoteStatus.InRevision;

    public static bool IsFinal(this QuoteStatus status) => !status.IsOpen();
}
