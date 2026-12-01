using Microsoft.Extensions.DependencyInjection;
using ServiceScan.SourceGenerator;

namespace StrDss.Service;

public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all <c>*Service</c> classes in this assembly as their implemented interfaces (Scoped).
    /// The registrations are generated at compile time by ServiceScan.SourceGenerator (no runtime assembly scanning).
    /// </summary>
    [GenerateServiceRegistrations(
        TypeNameFilter = "*Service",
        AsImplementedInterfaces = true,
        Lifetime = ServiceLifetime.Scoped)]
    public static partial IServiceCollection AddStrDssServices(this IServiceCollection services);
}
