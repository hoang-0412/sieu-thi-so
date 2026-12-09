using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class StockReservation
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public Guid VariantId { get; set; }

    public int Quantity { get; set; }

    public byte Status { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual ProductVariant Variant { get; set; } = null!;
}
