namespace Dispatch.Data;

public sealed record Technician(Guid Id, string Name, string Skill, bool OnDuty, int OpenJobs, string Zone);

public sealed record Shift(Guid TechnicianId, DayOfWeek Day, TimeOnly Start, TimeOnly End);

public interface ITechnicianSource
{
    Task<IReadOnlyList<Technician>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Shift>> ShiftsAsync(CancellationToken cancellationToken);

    Task AssignAsync(Guid technician, int order, CancellationToken cancellationToken);
}
