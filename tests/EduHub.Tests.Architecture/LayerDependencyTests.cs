using EduHub.Data;
using EduHub.Services.Abstractions;
using NetArchTest.Rules;

namespace EduHub.Tests.Architecture;

/// <summary>CLAUDE.md §Architecture: Data must not reference Services or Web; Services must not reference Web.</summary>
public class LayerDependencyTests
{
    [Fact]
    public void Data_Does_Not_Depend_On_Services_Or_Web()
    {
        var assembly = typeof(ApplicationDbContext).Assembly;
        Assert.NotEmpty(Types.InAssembly(assembly).GetTypes());

        var result = Types.InAssembly(assembly)
            .ShouldNot().HaveDependencyOnAny("EduHub.Services", "EduHub.Web")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Services_Does_Not_Depend_On_Web()
    {
        var assembly = typeof(IClock).Assembly;
        Assert.NotEmpty(Types.InAssembly(assembly).GetTypes());

        var result = Types.InAssembly(assembly)
            .ShouldNot().HaveDependencyOn("EduHub.Web")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Layer dependency violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
