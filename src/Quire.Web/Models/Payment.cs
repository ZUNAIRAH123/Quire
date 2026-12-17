namespace Quire.Web.Models;

/// <summary>Cash on Delivery record. There are deliberately no card fields anywhere in the system.</summary>
public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal Amount { get; set; }
    public DateTime? PaidAtUtc { get; set; }
}
