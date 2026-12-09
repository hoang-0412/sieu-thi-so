using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class OrderStatusHistory
{
    public long Id { get; set; }

    public Guid OrderId { get; set; }

    public byte? FromStatus { get; set; }

    public byte ToStatus { get; set; }

    public Guid? ChangedByUserId { get; set; }

    public string? Reason { get; set; }

    public DateTime ChangedAt { get; set; }

    public virtual User? ChangedByUser { get; set; }

    public virtual Order Order { get; set; } = null!;
}
