using Hangfire;
using Hangfire.PostgreSql;
using Hangfire.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StrDss.Hangfire;
using StrDss.Service.Hangfire;
using Testcontainers.PostgreSql;
using Xunit;

namespace StrDss.Data.IntegrationTest;

public class HangfireRecurringJobsShould
{
    [Fact]
    public async Task SwitchBetweenScheduledAndManualAndAllowManualTrigger()
    {
        await using var container = new PostgreSqlBuilder("postgis/postgis:18-3.6")
            .WithDatabase("hangfire_tests")
            .WithUsername("integration_test")
            .WithPassword("integration_test")
            .Build();
        await container.StartAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHangfire(config => config.UsePostgreSqlStorage(options => options.UseNpgsqlConnection(container.GetConnectionString())));
        using var provider = services.BuildServiceProvider();
        var manager = provider.GetRequiredService<IRecurringJobManager>();
        var storage = provider.GetRequiredService<JobStorage>();
        using var connection = storage.GetConnection();
        var scheduled = Configuration(false);
        var manual = Configuration(true);

        manager.RegisterRecurringJobs(scheduled);
        manager.AddOrUpdate<HangfireJobs>("Unrelated", job => job.ProcessUpload(), "0 * * * *");
        Assert.All(connection.GetRecurringJobs(), job => Assert.NotNull(job.NextExecution));

        manager.RegisterRecurringJobs(manual);
        var jobs = connection.GetRecurringJobs();
        Assert.Equal(4, jobs.Count);
        Assert.All(jobs.Where(job => job.Id != "Unrelated"), job =>
        {
            Assert.Equal(Cron.Never(), job.Cron);
            Assert.Null(job.NextExecution);
        });
        Assert.NotNull(Assert.Single(jobs, job => job.Id == "Unrelated").NextExecution);

        manager.Trigger("Process Uploaded Data");
        var queued = storage.GetMonitoringApi().EnqueuedJobs("default", 0, 10);
        var triggered = Assert.Single(queued);
        Assert.Equal(nameof(HangfireJobs.ProcessUpload), triggered.Value.Job.Method.Name);

        manager.RegisterRecurringJobs(scheduled);
        jobs = connection.GetRecurringJobs();
        Assert.Equal("*/5 * * * *", Assert.Single(jobs, job => job.Id == "Process Uploaded Data").Cron);
        Assert.All(jobs, job => Assert.NotNull(job.NextExecution));

        var invalid = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hangfire:RecurringJobs:ProcessUpload"] = "not a cron expression"
        }).Build();
        Assert.Throws<ArgumentException>(() => manager.RegisterRecurringJobs(invalid));
    }

    private static IConfiguration Configuration(bool manualOnly) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hangfire:RecurringJobs:ManualOnly"] = manualOnly.ToString()
        })
        .Build();
}
