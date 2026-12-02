using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace StrDss.Hangfire;

public static class HangfireStorageTraceFilterExtensions
{
    public static TBuilder AddHangfireStorageTraceFilter<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        if (builder.Configuration.GetValue("Hangfire:Tracing:FilterStorageQueries", true))
        {
            builder.Services.AddOpenTelemetry()
                .WithTracing(tracing => tracing.AddProcessor(new HangfireStorageTraceFilter()));
        }

        return builder;
    }
}

internal sealed class HangfireStorageTraceFilter : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        if (activity.Source.Name == "Npgsql"
            && activity.Status != ActivityStatusCode.Error
            && activity.GetTagItem("db.query.text") is string query
            && query.Contains("hangfire", StringComparison.OrdinalIgnoreCase))
        {
            activity.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
        }
    }
}
