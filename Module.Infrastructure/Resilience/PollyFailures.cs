using Module.Application.Common;

namespace Module.Infrastructure.Resilience;

public static class PollyFailures
{
    public static bool CountsAsFailure(Exception? exception) => exception switch
    {
        null => false,
        OperationCanceledException => false,
        AppException { StatusCode: < 500 } => false,
        _ => true
    };
}
