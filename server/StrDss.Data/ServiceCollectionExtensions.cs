using Microsoft.Extensions.DependencyInjection;
using ServiceScan.SourceGenerator;

namespace StrDss.Data;

public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all <c>*Repository</c> classes in this assembly as their implemented interfaces (Scoped).
    /// The registrations are generated at compile time by ServiceScan.SourceGenerator (no runtime assembly scanning).
    /// </summary>
    [GenerateServiceRegistrations(
        TypeNameFilter = "*Repository",
        AsImplementedInterfaces = true,
        Lifetime = ServiceLifetime.Scoped)]
    public static partial IServiceCollection AddStrDssRepositories(this IServiceCollection services);

    /// <summary>
    /// Registers <see cref="IUnitOfWork"/> (Scoped). The implementation is internal to this assembly.
    /// </summary>
    public static IServiceCollection AddStrDssUnitOfWork(this IServiceCollection services)
    {
        return services.AddScoped<IUnitOfWork, UnitOfWork>();
    }
}
