namespace Capstone.Core.Reflection;

/// <summary>
/// Lab 12, part 2: marks a method as a check — this project's own <c>[Fact]</c>. <see cref="CheckRunner"/>
/// runs every public method that carries it. Like <c>[Fact(Skip = "…")]</c>, a reason in
/// <see cref="Skip"/> means "don't run this one, and say why".
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class CheckAttribute : Attribute
{
    public string? Skip { get; set; }
}
