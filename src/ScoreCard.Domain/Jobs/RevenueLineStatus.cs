namespace ScoreCard.Domain.Jobs;

/// <summary>BR-5: BEKLİYOR → TAHSİL_EDİLDİ (spec 0005). GECİKTİ is computed, never stored; "kısmi" is no status (BR-10).</summary>
public enum RevenueLineStatus
{
    Pending,
    Collected,
}
