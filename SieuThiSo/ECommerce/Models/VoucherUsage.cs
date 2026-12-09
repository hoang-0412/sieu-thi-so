using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class VoucherUsage
{
    public Guid Id { get; set; }

    public Guid VoucherId { get; set; }

    public Guid UserId { get; set; }

    public Guid OrderId { get; set; }

    public DateTime UsedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual User User { get; set; } = null!;

    public virtual Voucher Voucher { get; set; } = null!;
}
