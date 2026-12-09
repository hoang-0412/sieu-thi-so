using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class Shipment
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public string? CarrierName { get; set; }

    public string? TrackingNumber { get; set; }

    public string? ShippingRegion { get; set; }

    public int TotalWeightGram { get; set; }

    public decimal ShippingFee { get; set; }

    public byte Status { get; set; }

    public DateTime? ShippedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public virtual Order Order { get; set; } = null!;
}
