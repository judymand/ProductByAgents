namespace ProductByAgents.Api.Services;

public enum EntityStatus
{
    Ok,
    ProjectNotFound,
    NotFound,
    InvalidUserStory
}

public readonly record struct EntityResult<T>(EntityStatus Status, T? Value)
{
    public static EntityResult<T> ProjectNotFound() => new(EntityStatus.ProjectNotFound, default);

    public static EntityResult<T> NotFound() => new(EntityStatus.NotFound, default);

    public static EntityResult<T> InvalidUserStory() => new(EntityStatus.InvalidUserStory, default);

    public static EntityResult<T> Ok(T value) => new(EntityStatus.Ok, value);
}
