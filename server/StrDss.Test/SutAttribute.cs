using System.Reflection;
using AutoFixture;
using AutoFixture.Kernel;
using AutoFixture.Xunit3;

namespace StrDss.Test
{
    /// <summary>
    /// Marks a test parameter, declared as a service/repository interface, as the system under test.
    /// The implementing class is internal to its assembly, so test methods can't declare it as a
    /// parameter type. Instead the parameter is declared as the interface and AutoFixture is told to
    /// build the (single) concrete implementation, with its dependencies supplied by AutoMoq.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter)]
    public class SutAttribute : CustomizeAttribute
    {
        public override ICustomization GetCustomization(ParameterInfo parameter)
        {
            ArgumentNullException.ThrowIfNull(parameter);

            var interfaceType = parameter.ParameterType;
            if (!interfaceType.IsInterface)
            {
                throw new InvalidOperationException(
                    $"[Sut] must be applied to an interface-typed parameter, but '{parameter.Name}' is '{interfaceType}'.");
            }

            var implementationType = interfaceType.Assembly
                .GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && interfaceType.IsAssignableFrom(t))
                .ToList();

            if (implementationType.Count != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one implementation of '{interfaceType}' in '{interfaceType.Assembly.GetName().Name}' but found {implementationType.Count}.");
            }

            return new SutCustomization(interfaceType, implementationType[0]);
        }

        private sealed class SutCustomization(Type interfaceType, Type implementationType) : ICustomization
        {
            public void Customize(IFixture fixture)
            {
                fixture.Customizations.Add(new TypeRelay(interfaceType, implementationType));
            }
        }
    }
}
