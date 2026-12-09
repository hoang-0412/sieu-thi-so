using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class Payment
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public byte PaymentMethod { get; set; }

    public decimal Amount { get; set; }

    public byte Status { get; set; }

    public string? TransactionCode { get; set; }

    public string IdempotencyKey { get; set; } = null!;

    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Order Order { get; set; } = null!;
}
