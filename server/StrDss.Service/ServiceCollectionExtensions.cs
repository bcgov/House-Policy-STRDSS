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

    /// <summary>
    /// Registers <see cref="IFieldValidatorService"/> as a Singleton. The implementation is internal to this assembly.
    /// </summary>
    public static IServiceCollection AddStrDssFieldValidator(this IServiceCollection services)
    {
        return services.AddSingleton<IFieldValidatorService, FieldValidatorService>();
    }
}
