using System;
using System.Collections.Generic;

namespace ECommerce.Models;

public partial class Order
{
    public Guid Id { get; set; }

    public string OrderCode { get; set; } = null!;

    public Guid UserId { get; set; }

    public Guid? VoucherId { get; set; }

    public byte Status { get; set; }

    public byte PaymentMethod { get; set; }

    public bool RequiresCallConfirm { get; set; }

    public decimal SubTotal { get; set; }

    public decimal ShippingFee { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string ShippingRecipientName { get; set; } = null!;

    public string ShippingPhone { get; set; } = null!;

    public string ShippingFullAddress { get; set; } = null!;

    public string? Note { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public virtual ICollection<Shipment> Shipments { get; set; } = new List<Shipment>();

    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public virtual ICollection<StockReservation> StockReservations { get; set; } = new List<StockReservation>();

    public virtual User User { get; set; } = null!;

    public virtual Voucher? Voucher { get; set; }

    public virtual VoucherUsage? VoucherUsage { get; set; }
}
