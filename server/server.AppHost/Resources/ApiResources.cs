using Aspire.Hosting.Dotnet;

namespace server.AppHost.Resources;

internal sealed class ApiResources(IDistributedApplicationBuilder builder, DatabaseResources database)
{
    public IResourceBuilder<DotnetProjectResource>? Configure()
    {
        var enabled = !bool.TryParse(
            builder.Configuration["AppHost:Services:Api:Enabled"], out var configuredEnabled)
            || configuredEnabled;

        return enabled
            ? database.Configure(builder.AddDotnetProject("strdss-api", "../StrDss.Api/StrDss.Api.csproj"))
            : null;
    }
}
