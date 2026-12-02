using System.Collections.Concurrent;
using System.Diagnostics;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;
using OpenTelemetry.Trace;
using StrDss.Hangfire;
using Testcontainers.PostgreSql;
using Xunit;

namespace StrDss.Data.IntegrationTest;

public class HangfireJobTracingShould
{
    [Fact]
    public async Task CaptureJobExecutionsAndTheirChildActivities()
    {
        await using var container = new PostgreSqlBuilder("postgis/postgis:18-3.6")
            .WithDatabase("hangfire_tracing_tests")
            .WithUsername("integration_test")
            .WithPassword("integration_test")
            .Build();
        await container.StartAsync();

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = ""
        });
        builder.AddHangfireStorageTraceFilter();
        builder.AddServiceDefaults();
        builder.Services.AddHangfireJobTracing();
        using var exporter = new ActivityCollector();
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddSource(TracingJob.SourceName)
            .AddProcessor(new SimpleActivityExportProcessor(exporter)));
        builder.Services.AddHangfire(config => config.UsePostgreSqlStorage(options =>
            options.UseNpgsqlConnection(container.GetConnectionString())));
        builder.Services.AddHangfireServer(options => options.WorkerCount = 1);

        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var client = host.Services.GetRequiredService<IBackgroundJobClient>();
            client.Enqueue<TracingJob>(job => job.Succeed());
            client.Enqueue<TracingJob>(job => job.Fail());

            await exporter.JobsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(60));
            var activities = exporter.Activities.ToArray();
            var success = Assert.Single(activities, activity => activity.DisplayName == "JOB TracingJob.Succeed");
            var failed = Assert.Single(activities, activity => activity.DisplayName == "JOB TracingJob.Fail");
            var child = Assert.Single(activities, activity => activity.OperationName == "job-child");

            Assert.Equal(ActivityStatusCode.Error, failed.Status);
            Assert.NotEqual(ActivityStatusCode.Error, success.Status);
            Assert.Equal(success.TraceId, child.TraceId);
            Assert.Equal(success.SpanId, child.ParentSpanId);
            Assert.True(success.StartTimeUtc <= child.StartTimeUtc);
            Assert.True(success.StartTimeUtc + success.Duration >= child.StartTimeUtc + child.Duration);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public sealed class TracingJob
    {
        public const string SourceName = "StrDss.Tests.HangfireJob";
        private static readonly ActivitySource Source = new(SourceName);

        public async Task Succeed()
        {
            using var child = Source.StartActivity("job-child");
            await Task.Yield();
        }

        [AutomaticRetry(Attempts = 0)]
        public async Task Fail()
        {
            await Task.Yield();
            throw new InvalidOperationException("Expected test failure");
        }
    }

    private sealed class ActivityCollector : BaseExporter<Activity>
    {
        private int jobCount;
        public ConcurrentQueue<Activity> Activities { get; } = new();
        public TaskCompletionSource JobsCompleted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (var activity in batch)
            {
                Activities.Enqueue(activity);
                if (activity.DisplayName is "JOB TracingJob.Succeed" or "JOB TracingJob.Fail"
                    && Interlocked.Increment(ref jobCount) == 2)
                {
                    JobsCompleted.TrySetResult();
                }
            }

            return ExportResult.Success;
        }
    }
}
