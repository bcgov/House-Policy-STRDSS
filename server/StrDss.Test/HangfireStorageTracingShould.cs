using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Trace;
using StrDss.Hangfire;
using Xunit;

namespace StrDss.Test;

public class HangfireStorageTracingShould
{
    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FilterOnlySuccessfulMatchingNpgsqlSpansWhenEnabled(bool? filterEnabled)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hangfire:Tracing:FilterStorageQueries"] = filterEnabled?.ToString(),
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = ""
        });

        builder.AddHangfireStorageTraceFilter();
        builder.AddServiceDefaults();
        using var exporter = new ActivityCollector();
        builder.Services.AddOpenTelemetry().WithTracing(tracing =>
            tracing.AddProcessor(new BatchActivityExportProcessor(exporter)));

        using var host = builder.Build();
        await host.StartAsync();
        using var npgsql = new ActivitySource("Npgsql");
        using var other = new ActivitySource(builder.Environment.ApplicationName);

        Emit(npgsql, "poll", "SELECT * FROM \"HangFire\".job");
        Emit(npgsql, "failed", "SELECT * FROM hangfire.job", ActivityStatusCode.Error);
        Emit(npgsql, "application", "SELECT * FROM public.dss_user");
        Emit(npgsql, "missing-text", null);
        Emit(other, "other-source", "SELECT * FROM hangfire.job");

        Assert.True(host.Services.GetRequiredService<TracerProvider>().ForceFlush());
        Assert.Equal(
            filterEnabled != false
                ? ["application", "failed", "missing-text", "other-source"]
                : ["application", "failed", "missing-text", "other-source", "poll"],
            exporter.Names.OrderBy(name => name).ToArray());
        await host.StopAsync();
    }

    private static void Emit(ActivitySource source, string name, string? sql, ActivityStatusCode status = ActivityStatusCode.Unset)
    {
        using var activity = source.StartActivity(name, ActivityKind.Client);
        Assert.NotNull(activity);
        if (sql is not null)
        {
            activity.SetTag("db.query.text", sql);
        }

        activity.SetStatus(status);
    }

    private sealed class ActivityCollector : BaseExporter<Activity>
    {
        public List<string> Names { get; } = [];

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (var activity in batch)
            {
                Names.Add(activity.OperationName);
            }

            return ExportResult.Success;
        }
    }
}
