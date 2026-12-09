using System.Reflection;
using Capstone.Core.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

/// <summary>Points the Lab 12 tests at the attributes, at <see cref="ItemDetails"/> and at <see cref="CheckRunner"/>.</summary>
public sealed class Lab12Wiring : ILab12Wiring
{
    private readonly Lab04Wiring _lab04 = new();

    public Type LabelAttribute => typeof(ShowAttribute);

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    public IReadOnlyList<DetailRow> Describe(object item) => ItemDetails.Describe(item);

    public Type CheckAttribute => typeof(CheckAttribute);

    public IReadOnlyList<CheckResult> Run(Type fixture, Type marker) => CheckRunner.Run(fixture, marker);

    public IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker) => CheckRunner.RunAll(assembly, marker);
}
