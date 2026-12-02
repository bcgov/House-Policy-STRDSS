using Hangfire;
using StrDss.Service.Hangfire;

namespace StrDss.Hangfire;

public static class RecurringJobExtensions
{
    public static WebApplication UseRecurringJobs(this WebApplication app)
    {
        app.Services.GetRequiredService<IRecurringJobManager>().RegisterRecurringJobs(app.Configuration);
        return app;
    }

    public static void RegisterRecurringJobs(this IRecurringJobManager manager, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Hangfire:RecurringJobs");
        var manualOnly = settings.GetValue<bool?>("ManualOnly") ?? false;

        string Schedule(string key, string defaultSchedule) => manualOnly
            ? Cron.Never()
            : settings[key] ?? defaultSchedule;

        manager.AddOrUpdate<HangfireJobs>("Process Uploaded Data", job => job.ProcessUpload(),
            Schedule("ProcessUpload", "*/5 * * * *"));
        
        manager.AddOrUpdate<HangfireJobs>("Process Takedown Request Batch Emails", job => job.ProcessTakedownRequestBatchEmails(),
            Schedule("ProcessTakedownRequestBatchEmails", "50 6 * * *"));
        
        manager.AddOrUpdate<HangfireJobs>("Create Rental Listing Export Files", job => job.CreateRentalListingExportFiles(),
            Schedule("CreateRentalListingExportFiles", "50 5 * * *"));
    }
}
