namespace Capstone.Core.Reflection;

/// <summary>
/// Lab 12: "a person should see this property, and here is what to call it". <c>[Show("Title")]</c>.
/// The label is required, so it is the constructor's argument; <see cref="Order"/> is optional, so it is
/// a named property: <c>[Show("Shelf", Order = 4)]</c>.
/// <para>
/// <c>AttributeUsage</c> says it goes on properties and nowhere else, so a label on a class or a method
/// is a compile error instead of a label nobody reads. <c>Inherited = true</c> lets a property that
/// overrides a labelled one keep the label.
/// </para>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ShowAttribute : Attribute
{
    public ShowAttribute(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Label = label;
    }

    /// <summary>What to call the value, for a person.</summary>
    public string Label { get; }

    /// <summary>Where the row goes: smaller first. Rows with the same order keep declaration order.</summary>
    public int Order { get; set; }
}
