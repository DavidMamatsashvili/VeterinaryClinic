using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

/// <summary>
/// The rules in .claude/rules/backend.md that the compiler cannot enforce within one project. Only
/// signatures are checked, not what method bodies resolve for themselves.
/// </summary>
public sealed class ArchitectureTests
{
    private const string Root = "VeterinaryClinic.Api";
    private const string RepositoryInterfaces = Root + ".Application.Interfaces.Repositories";
    private const string ServiceInterfaces = Root + ".Application.Interfaces.Services";

    private static readonly Type[] Types = typeof(Program).Assembly.GetTypes();

    [Fact]
    public void Controllers_DependOnServiceInterfaces()
    {
        var controllers = Types.Where(t => t.IsSubclassOf(typeof(ControllerBase))).ToList();

        Assert.NotEmpty(controllers);
        Assert.All(
            controllers.SelectMany(ConstructorParameters).Where(IsOurs),
            dependency => Assert.Equal(ServiceInterfaces, dependency.Namespace));
    }

    [Fact]
    public void Services_DependOnRepositoryInterfaces()
    {
        var services = InNamespace(Root + ".Application.Services").Where(t => t.IsClass && !t.IsNested).ToList();

        Assert.NotEmpty(services);
        Assert.All(
            services.SelectMany(ConstructorParameters).Where(IsOurs),
            dependency => Assert.Equal(RepositoryInterfaces, dependency.Namespace));
    }

    [Fact]
    public void OnlyInfrastructureSeesTheDatabaseTechnology()
    {
        var outside = Types.Where(t => t.Namespace is { } n
            && (n.StartsWith(Root + ".Application") || n.StartsWith(Root + ".Domain")
                || n.StartsWith(Root + ".Presentation")));

        var used = outside.SelectMany(SignatureTypes).Distinct();

        Assert.DoesNotContain(used, t => t.Namespace is { } n
            && (n.StartsWith("Microsoft.EntityFrameworkCore") || n.StartsWith("Microsoft.Data.SqlClient")
                || n.StartsWith(Root + ".Infrastructure")));
    }

    [Fact]
    public void RepositoryInterfaces_DoNotExposeQueryables()
    {
        var results = InNamespace(RepositoryInterfaces)
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => Unwrap(m.ReturnType));

        Assert.DoesNotContain(results, t => typeof(IQueryable).IsAssignableFrom(t));
    }

    [Fact]
    public void EveryRepositoryAndServiceInterface_IsRegisteredAsScoped()
    {
        List<ServiceDescriptor> registrations = [];
        // A database that is never created: only the registrations are of interest here.
        using var factory = new ClinicApiFactory(new TestDatabase().ConnectionString);
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => registrations = [.. services]));
        _ = configured.Services;

        var interfaces = InNamespace(RepositoryInterfaces).Concat(InNamespace(ServiceInterfaces))
            // A transaction is returned by the unit of work, not injected.
            .Where(t => t.IsInterface && t.Name != "ITransaction")
            .ToList();

        Assert.NotEmpty(interfaces);
        Assert.All(interfaces, contract =>
        {
            var registration = Assert.Single(registrations, r => r.ServiceType == contract);
            Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
        });
    }

    private static IEnumerable<Type> InNamespace(string name) => Types.Where(t => t.Namespace == name);

    private static bool IsOurs(Type type) => type.Assembly == typeof(Program).Assembly;

    private static IEnumerable<Type> ConstructorParameters(Type type) =>
        type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType);

    private static IEnumerable<Type> SignatureTypes(Type type)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        return type.GetConstructors(All).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType)
            .Concat(type.GetFields(All).Select(f => f.FieldType))
            .Concat(type.GetMethods(All).SelectMany(m =>
                m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)))
            .SelectMany(Unwrap);
    }

    /// <summary>The type and, for a generic such as Task&lt;T&gt;, everything inside it.</summary>
    private static IEnumerable<Type> Unwrap(Type type) =>
        type.IsGenericType ? type.GetGenericArguments().SelectMany(Unwrap).Prepend(type) : [type];
}
