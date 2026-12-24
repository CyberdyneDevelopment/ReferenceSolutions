using System.Reflection;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Guard rail 4: the vendor's types stay inside the implementation. Nothing a consumer can reach names one.</summary>
public sealed class AnthropicVendorBoundaryTests
{
    private static bool IsVendorType(Type type)
    {
        if (type.IsGenericType && type.GetGenericArguments().Any(IsVendorType))
            return true;

        if (type.HasElementType && type.GetElementType() is { } element && IsVendorType(element))
            return true;

        return type.Namespace is { } ns && (ns.Equals("Anthropic", StringComparison.Ordinal) || ns.StartsWith("Anthropic.", StringComparison.Ordinal));
    }

    private static IEnumerable<Type> Signature(MethodBase method)
        => method.GetParameters().Select(parameter => parameter.ParameterType)
            .Concat(method is MethodInfo info ? [info.ReturnType] : []);

    private static IEnumerable<string> LeaksOf(Type type)
    {
        const BindingFlags reachable = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(reachable).Cast<MethodBase>().Concat(type.GetConstructors(reachable)))
        {
            if ((method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly) && Signature(method).Any(IsVendorType))
                yield return $"{type.FullName}.{method.Name}";
        }

        foreach (var field in type.GetFields(reachable))
        {
            if ((field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly) && IsVendorType(field.FieldType))
                yield return $"{type.FullName}.{field.Name}";
        }
    }

    [Fact]
    public void NoPublicOrProtectedMemberOfTheImplementationOrItsRegistrationNamesAVendorType()
    {
        var assemblies = new[] { typeof(AnthropicLanguageModelFactory).Assembly, typeof(Registration.AnthropicLanguageModelType).Assembly };

        var leaks = assemblies.SelectMany(assembly => assembly.GetExportedTypes()).SelectMany(LeaksOf).ToList();

        leaks.ShouldBeEmpty();
    }

    [Fact]
    public void TheFactoryIsPublicAndTheServiceItBuildsIsReachedThroughTheDomainContract()
    {
        typeof(AnthropicLanguageModelFactory).IsPublic.ShouldBeTrue();
        typeof(Fdw.Services.LanguageModels.Abstractions.ILanguageModel).IsAssignableFrom(typeof(AnthropicLanguageModel)).ShouldBeTrue();
    }
}
