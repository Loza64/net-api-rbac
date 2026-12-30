namespace Module.Application.Abstractions;

public interface ICurrentUser
{
    long? UserId { get; }
}
