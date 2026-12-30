using Module.Infrastructure.Resilience;

namespace Module.Infrastructure.Media;

public static class CloudinaryCircuits
{
    public const string Upload = "cloudinary.upload";
    public const string Destroy = "cloudinary.destroy";

    public static void Register(CircuitBreakerRegistry registry, CircuitBreakerSettings settings)
    {
        registry.Add(Upload, TimeSpan.FromMilliseconds(settings.UploadTimeoutMs));
        registry.Add(Destroy, TimeSpan.FromMilliseconds(settings.TimeoutMs));
    }
}
