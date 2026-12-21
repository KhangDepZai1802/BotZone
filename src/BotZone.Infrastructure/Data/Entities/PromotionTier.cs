using System;

namespace BotZone.Infrastructure.Data.Entities;

/// <summary>A higher step of an "order" promotion. The version row holds the first step, so a tier never repeats it.</summary>
public partial class PromotionTier
{
    public Guid Id { get; set; }

    public Guid PromotionVersionId { get; set; }

    public long MinPurchaseVnd { get; set; }

    public long Value { get; set; }

    public long? MaxDiscountVnd { get; set; }

    public virtual PromotionVersion PromotionVersion { get; set; } = null!;
}
