using Hangfire;
using Hangfire.Common;
using Microsoft.Extensions.Configuration;
using Moq;
using StrDss.Hangfire;
using StrDss.Service.Hangfire;
using Xunit;

namespace StrDss.Test;

public class RecurringJobRegistrationShould
{
    [Fact]
    public void RegisterDefaultJobsWithExistingSchedules()
    {
        var jobs = Register(new Dictionary<string, string?>());

        Assert.Equal(3, jobs.Count);
        AssertJob(jobs, "Process Uploaded Data", nameof(HangfireJobs.ProcessUpload), "*/5 * * * *");
        AssertJob(jobs, "Process Takedown Request Batch Emails", nameof(HangfireJobs.ProcessTakedownRequestBatchEmails), "50 6 * * *");
        AssertJob(jobs, "Create Rental Listing Export Files", nameof(HangfireJobs.CreateRentalListingExportFiles), "50 5 * * *");
    }

    [Fact]
    public void UseConfiguredSchedulesAndDefaultsForUnsetJobs()
    {
        var jobs = Register(new Dictionary<string, string?>
        {
            ["Hangfire:RecurringJobs:ProcessUpload"] = "15 * * * *",
            ["Hangfire:RecurringJobs:CreateRentalListingExportFiles"] = "30 8 * * 1"
        });

        AssertJob(jobs, "Process Uploaded Data", nameof(HangfireJobs.ProcessUpload), "15 * * * *");
        AssertJob(jobs, "Process Takedown Request Batch Emails", nameof(HangfireJobs.ProcessTakedownRequestBatchEmails), "50 6 * * *");
        AssertJob(jobs, "Create Rental Listing Export Files", nameof(HangfireJobs.CreateRentalListingExportFiles), "30 8 * * 1");
    }

    [Fact]
    public void RegisterManualOnlyJobsEvenWhenSchedulesAreConfigured()
    {
        var jobs = Register(new Dictionary<string, string?>
        {
            ["Hangfire:RecurringJobs:ManualOnly"] = "true",
            ["Hangfire:RecurringJobs:ProcessUpload"] = "* * * * *"
        });

        Assert.Equal(3, jobs.Count);
        AssertJob(jobs, "Process Uploaded Data", nameof(HangfireJobs.ProcessUpload), Cron.Never());
        AssertJob(jobs, "Process Takedown Request Batch Emails", nameof(HangfireJobs.ProcessTakedownRequestBatchEmails), Cron.Never());
        AssertJob(jobs, "Create Rental Listing Export Files", nameof(HangfireJobs.CreateRentalListingExportFiles), Cron.Never());
    }

    [Fact]
    public void RejectInvalidManualOnlySetting()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hangfire:RecurringJobs:ManualOnly"] = "sometimes"
        }).Build();
        var manager = new Mock<IRecurringJobManager>(MockBehavior.Strict);

        Assert.Throws<InvalidOperationException>(() => manager.Object.RegisterRecurringJobs(configuration));
    }

    private static Dictionary<string, (Job Job, string Cron)> Register(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var jobs = new Dictionary<string, (Job, string)>();
        var manager = new Mock<IRecurringJobManager>(MockBehavior.Strict);
        manager.Setup(x => x.AddOrUpdate(It.IsAny<string>(), It.IsAny<Job>(), It.IsAny<string>(), It.IsAny<RecurringJobOptions>()))
            .Callback<string, Job, string, RecurringJobOptions>((id, job, cron, _) => jobs.Add(id, (job, cron)));

        manager.Object.RegisterRecurringJobs(configuration);

        manager.Verify(x => x.AddOrUpdate(It.IsAny<string>(), It.IsAny<Job>(), It.IsAny<string>(), It.IsAny<RecurringJobOptions>()), Times.Exactly(3));
        return jobs;
    }

    private static void AssertJob(Dictionary<string, (Job Job, string Cron)> jobs, string id, string method, string cron)
    {
        Assert.True(jobs.TryGetValue(id, out var registration));
        Assert.Equal(typeof(HangfireJobs), registration.Job.Type);
        Assert.Equal(method, registration.Job.Method.Name);
        Assert.Equal(cron, registration.Cron);
    }
}
