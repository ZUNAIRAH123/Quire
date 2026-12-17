using Quire.Web.Models;

namespace Quire.Web.Services;

/// <summary>The rules for moving an order from one status to the next, kept in one place.</summary>
public static class OrderWorkflow
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedNext = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Confirmed, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Processing, OrderStatus.Cancelled],
        [OrderStatus.Processing] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        // Cancelling after shipping covers a parcel that was refused and came back.
        [OrderStatus.Shipped] = [OrderStatus.Delivered, OrderStatus.Cancelled],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = []
    };

    public static IReadOnlyList<OrderStatus> NextStatuses(OrderStatus current) => AllowedNext[current];

    public static bool CanMove(OrderStatus from, OrderStatus to) => AllowedNext[from].Contains(to);

    /// <summary>Customers may cancel until the shop starts packing.</summary>
    public static bool CustomerCanCancel(OrderStatus status) =>
        status is OrderStatus.Pending or OrderStatus.Confirmed;
}
