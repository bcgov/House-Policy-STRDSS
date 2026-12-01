using System.Reflection;
using StrDss.Data.Repositories;
using Xunit;

namespace StrDss.Data.IntegrationTest;

/// <summary>
/// Fails when a repository has no integration test, so a new repository cannot be added without one.
/// These checks only inspect types, so they do not start PostgreSQL.
/// </summary>
public class RepositoryCoverageShould
{
    private const string TestClassSuffix = "Should";

    /// <summary>
    /// Every concrete type in <c>StrDss.Data.Repositories</c> that implements its own <c>I{Name}</c> interface.
    /// </summary>
    public static IEnumerable<object[]> RepositoryTypes() =>
        typeof(IRepositoryBase<>).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                && type.Namespace == typeof(IRepositoryBase<>).Namespace
                && type.Name.EndsWith("Repository", StringComparison.Ordinal)
                && type.GetInterfaces().Any(i => i.Name == $"I{type.Name}"))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .Select(type => new object[] { type });

    [Fact]
    public void FindTheRepositoriesInTheDataAssembly()
    {
        var names = RepositoryTypes().Select(x => ((Type)x[0]).Name).ToList();

        Assert.Contains(nameof(UserRepository), names);
        Assert.Contains(nameof(RentalListingLatestReportRepository), names);
        Assert.DoesNotContain("RepositoryBase`1", names);
    }

    [Theory]
    [MemberData(nameof(RepositoryTypes))]
    public void HaveAnIntegrationTestClass(Type repository)
    {
        var expectedName = $"{repository.Name}{TestClassSuffix}";
        var testClass = typeof(RepositoryCoverageShould).Assembly.GetTypes()
            .SingleOrDefault(type => type.Name == expectedName);

        Assert.True(testClass != null,
            $"{repository.Name} has no integration test. Add {expectedName} to StrDss.Data.IntegrationTest " +
            $"(derive from {nameof(DatabaseTestBase)}).");
        Assert.True(testClass.IsAssignableTo(typeof(DatabaseTestBase)),
            $"{expectedName} must derive from {nameof(DatabaseTestBase)} so it runs against PostgreSQL.");
        Assert.True(testClass.GetCustomAttributesData().Any(IsPostgresCollection),
            $"{expectedName} must be in the [{nameof(CollectionAttribute)}({nameof(PostgresCollection)}.{nameof(PostgresCollection.Name)})] collection.");
        Assert.True(testClass.GetCustomAttributesData().Any(IsIntegrationTrait),
            $"{expectedName} must have [Trait(\"Category\", \"Integration\")].");
        Assert.True(
            testClass.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Any(method => method.GetCustomAttributes<FactAttribute>(inherit: true).Any()),
            $"{expectedName} has no [Fact] or [Theory] methods.");
    }

    private static bool IsPostgresCollection(CustomAttributeData attribute) =>
        attribute.AttributeType == typeof(CollectionAttribute)
        && attribute.ConstructorArguments.Select(x => x.Value as string).SequenceEqual(new[] { PostgresCollection.Name });

    private static bool IsIntegrationTrait(CustomAttributeData attribute) =>
        attribute.AttributeType == typeof(TraitAttribute)
        && attribute.ConstructorArguments.Select(x => x.Value as string).SequenceEqual(new[] { "Category", "Integration" });
}
