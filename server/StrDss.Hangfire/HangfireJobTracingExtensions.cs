using OpenTelemetry.Trace;

namespace StrDss.Hangfire;

public static class HangfireJobTracingExtensions
{
    public static IServiceCollection AddHangfireJobTracing(this IServiceCollection services)
    {
        services.AddOpenTelemetry()
            .WithTracing(tracing => tracing.AddHangfireInstrumentation());

        return services;
    }
}
