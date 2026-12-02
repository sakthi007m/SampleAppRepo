namespace PeopleHub.Data.Interceptors;

/// <summary>
/// Identifies who is making a change so it can be recorded in the audit log. Implementations are resolved from
/// the root provider by a singleton interceptor, so they must be thread-safe and read ambient state (for example
/// IHttpContextAccessor) at call time rather than capturing scoped services.
/// </summary>
public interface ICurrentActor
{
    /// <summary>The acting employee id, or null when the change is made by the system (jobs, seeding).</summary>
    Guid? ActorId { get; }
}

/// <summary>Default actor: every change is attributed to the system (null actor).</summary>
public sealed class SystemActor : ICurrentActor
{
    public Guid? ActorId => null;
}
