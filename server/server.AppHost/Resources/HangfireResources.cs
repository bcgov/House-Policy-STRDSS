using Aspire.Hosting.Dotnet;

namespace server.AppHost.Resources;

internal sealed class HangfireResources(IDistributedApplicationBuilder builder, DatabaseResources database)
{
    public IResourceBuilder<DotnetProjectResource>? Configure()
    {
        var enabled = bool.TryParse(
            builder.Configuration["AppHost:Services:Hangfire:Enabled"], out var configuredEnabled)
            && configuredEnabled;

        if (enabled)
        {
            var resource = database.Configure(builder.AddDotnetProject("strdss-hangfire", "../StrDss.Hangfire/StrDss.Hangfire.csproj"));
            resource.WithUrlForEndpoint("http", url => url.Url = "/hangfire");
            resource.WithUrlForEndpoint("https", url => url.Url = "/hangfire");

            var manualOnly = builder.Configuration["AppHost:Services:Hangfire:ManualOnly"];
            if (manualOnly is not null)
            {
                resource.WithEnvironment("Hangfire__RecurringJobs__ManualOnly", manualOnly);
            }

            return resource;
        }

        return null;
    }
}
