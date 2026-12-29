namespace Module.Application.Abstractions;

public record RefreshTokenData(string Raw, string Hash, DateTime ExpiresAt);
