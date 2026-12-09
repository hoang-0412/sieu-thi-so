using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class InventoryItem
{
    public Guid VariantId { get; set; }

    public int QuantityOnHand { get; set; }

    public int QuantityReserved { get; set; }

    public int? QuantityAvailable { get; set; }

    public int MinStockThreshold { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ProductVariant Variant { get; set; } = null!;
}
