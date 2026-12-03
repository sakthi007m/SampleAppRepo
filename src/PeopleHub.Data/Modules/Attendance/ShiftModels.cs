using PeopleHub.Data.Services;

namespace PeopleHub.Data.Modules.Attendance;

public sealed record ShiftPatternDto(Guid Id, string Name, TimeOnly StartTime, TimeOnly EndTime, int GraceMinutes);

public sealed record ShiftPatternInput(string Name, TimeOnly StartTime, TimeOnly EndTime, int GraceMinutes);

public sealed record ShiftAssignmentDto(
    Guid Id, Guid EmployeeId, Guid ShiftPatternId, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

public sealed record ShiftAssignmentInput(Guid EmployeeId, Guid ShiftPatternId, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

/// <summary>Another shift pattern already uses the name (maps to 409).</summary>
public class DuplicateShiftPatternNameException : InvalidStateTransitionException
{
    public DuplicateShiftPatternNameException(string name) : base($"A shift pattern named '{name}' already exists.") { }
}
