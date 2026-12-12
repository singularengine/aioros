namespace Dispatch.Data;

public enum OrderStatus
{
    Open,
    Scheduled,
    InProgress,
    Done,
    Cancelled,
}

public enum Priority
{
    Low,
    Normal,
    High,
    Urgent,
}

public sealed record Order(int Number, string Customer, OrderStatus Status, Priority Priority, DateOnly Placed, string Address, string? TechnicianId, decimal Total);

public sealed record OrderEvent(DateTimeOffset At, string Text);

public interface IOrderSource
{
    Task<IReadOnlyList<Order>> ListAsync(CancellationToken cancellationToken);

    Task<Order?> FindAsync(int number, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderEvent>> TimelineAsync(int number, CancellationToken cancellationToken);

    Task AddNoteAsync(int number, string text, CancellationToken cancellationToken);

    Task CancelAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);
}
