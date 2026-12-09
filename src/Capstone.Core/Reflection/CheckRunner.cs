using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Reflection;

/// <summary>
/// Lab 12, part 2: a test runner. It does what xUnit does with <c>[Fact]</c>, for any marker it is given:
/// find the public methods that carry it, make a fresh instance for each, call it, and record how it ended.
/// It never knows the marker's type at compile time — <c>Skip</c> is found by name, as xUnit finds it.
/// </summary>
public static class CheckRunner
{
    private const BindingFlags Checks = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

    /// <summary>Every check in <paramref name="fixture"/>. Throws only for bad arguments, never because a check did.</summary>
    public static IReadOnlyList<CheckResult> Run(Type fixture, Type marker)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(marker);
        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException($"{marker.Name} isn't an attribute, so no method can carry it.", nameof(marker));

        var results = new List<CheckResult>();

        // GetMethods without NonPublic: a private method is never a check, marked or not.
        // Inherited public methods are included, which is how a base class passes its checks down.
        foreach (var method in MarkedMethods(fixture, marker))
        {
            // The try/catch is per check, inside the loop: one failure never stops the rest.
            var (outcome, message) = RunOne(fixture, method, marker);
            results.Add(new CheckResult(fixture.Name, method.Name, outcome, message));
        }

        return results;
    }

    /// <summary>
    /// Every check in the assembly: <see cref="Run"/> for each class that can be created and has at least
    /// one marked public method, its own or inherited. Abstract classes are not run by themselves.
    /// </summary>
    public static IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(marker);
        if (!typeof(Attribute).IsAssignableFrom(marker))
            throw new ArgumentException($"{marker.Name} isn't an attribute, so no method can carry it.", nameof(marker));

        return LoadableTypes(assembly)
            .Where(t => t.IsClass && !t.IsAbstract && !t.ContainsGenericParameters)
            .Where(t => MarkedMethods(t, marker).Any())
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .SelectMany(t => Run(t, marker))
            .ToList();
    }

    private static IEnumerable<MethodInfo> MarkedMethods(Type fixture, Type marker) =>
        fixture.GetMethods(Checks)
            .Where(m => m.IsDefined(marker, inherit: true))
            .OrderBy(m => m.MetadataToken);

    private static (CheckOutcome Outcome, string? Message) RunOne(Type fixture, MethodInfo method, Type marker)
    {
        if (SkipReason(method, marker) is { } reason)
            return (CheckOutcome.Skipped, reason);

        if (method.GetParameters().Length > 0)
            return (CheckOutcome.Failed,
                $"{method.Name} takes {method.GetParameters().Length} argument(s), and a check is run with none.");

        if (method.ContainsGenericParameters)
            return (CheckOutcome.Failed, $"{method.Name} is generic, so there is nothing to call it with.");

        try
        {
            // A fresh instance for every check, so one can never leave a mess for the next.
            var instance = method.IsStatic ? null : Activator.CreateInstance(fixture);
            var returned = method.Invoke(instance, null);

            // An async check hasn't passed when Invoke returns: it has handed back a Task that
            // finishes — or fails — later. GetResult rethrows the check's own exception, not an AggregateException.
            switch (returned)
            {
                case Task task: task.GetAwaiter().GetResult(); break;
                case ValueTask valueTask: valueTask.AsTask().GetAwaiter().GetResult(); break;
            }

            return (CheckOutcome.Passed, null);
        }
        catch (Exception ex)
        {
            return (CheckOutcome.Failed, Unwrap(ex).Message);
        }
    }

    /// <summary>
    /// The reason in the marker's <c>Skip</c> property, if it has one and it is set. The marker's type
    /// isn't known when this is compiled, so the property is looked up by name.
    /// </summary>
    private static string? SkipReason(MethodInfo method, Type marker)
    {
        var attribute = method.GetCustomAttribute(marker, inherit: true);
        var skip = marker.GetProperty("Skip", BindingFlags.Public | BindingFlags.Instance);
        if (attribute is null || skip is null || skip.PropertyType != typeof(string) || skip.GetIndexParameters().Length > 0)
            return null;

        return skip.GetValue(attribute) is string { Length: > 0 } reason ? reason : null;
    }

    /// <summary>
    /// Invoke and CreateInstance wrap whatever the code threw in a TargetInvocationException
    /// ("Exception has been thrown by the target of an invocation"). The real one is inside.
    /// </summary>
    private static Exception Unwrap(Exception ex)
    {
        while (ex is TargetInvocationException { InnerException: { } inner })
            ex = inner;
        return ex;
    }

    /// <summary>All the types an assembly can hand over, even if some of them can't be loaded.</summary>
    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }
}
