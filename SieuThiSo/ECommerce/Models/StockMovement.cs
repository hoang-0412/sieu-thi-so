using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class StockMovement
{
    public long Id { get; set; }

    public Guid VariantId { get; set; }

    public byte MovementType { get; set; }

    public int QuantityChange { get; set; }

    public Guid? ReferenceOrderId { get; set; }

    public string? Note { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual User? CreatedByUser { get; set; }

    public virtual Order? ReferenceOrder { get; set; }

    public virtual ProductVariant Variant { get; set; } = null!;
}
