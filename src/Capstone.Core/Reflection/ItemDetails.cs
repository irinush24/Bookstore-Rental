using System.Reflection;
using SharpQuest.Contracts;

namespace Capstone.Core.Reflection;

/// <summary>
/// Lab 12, part 1: the feature <see cref="ShowAttribute"/> drives. It never names a book type: it asks
/// the object what it is at run time, so it works for a class written next year — or one built while
/// the program runs — exactly as it works for <c>AvailableBook</c>.
/// </summary>
public static class ItemDetails
{
    /// <summary>
    /// One row per public instance property of <paramref name="item"/> that carries
    /// <paramref name="label"/> (default <see cref="ShowAttribute"/>), inherited properties included:
    /// the label, and the value as text ("" for null). Ordered by <see cref="ShowAttribute.Order"/>,
    /// then by where the property was declared, base class first.
    /// </summary>
    public static IReadOnlyList<DetailRow> Describe(object item, Type? label = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        label ??= typeof(ShowAttribute);

        return item.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead)
            // Attribute.GetCustomAttribute walks overridden properties when inherit is true;
            // PropertyInfo.GetCustomAttribute on its own quietly ignores that flag.
            .Select(p => (Property: p, Attribute: Attribute.GetCustomAttribute(p, label, inherit: true)))
            .Where(x => x.Attribute is not null)
            .OrderBy(x => (x.Attribute as ShowAttribute)?.Order ?? 0)
            .ThenBy(x => Depth(x.Property.DeclaringType))
            .ThenBy(x => x.Property.MetadataToken)
            .Select(x => new DetailRow(LabelOf(x.Attribute!), x.Property.GetValue(item)?.ToString() ?? ""))
            .ToList();
    }

    /// <summary>
    /// The label written on the attribute. Ours has a <c>Label</c> property; for any other attribute
    /// type the first string property it has will do, and failing that, its name.
    /// </summary>
    private static string LabelOf(Attribute attribute) => attribute switch
    {
        ShowAttribute show => show.Label,
        _ => attribute.GetType().GetProperties()
                 .Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
                 .Select(p => p.GetValue(attribute) as string)
                 .FirstOrDefault(s => !string.IsNullOrEmpty(s))
             ?? attribute.GetType().Name,
    };

    /// <summary>How far down the class hierarchy a type is: base classes' rows come first.</summary>
    private static int Depth(Type? type)
    {
        var depth = 0;
        for (var t = type; t?.BaseType is not null; t = t.BaseType) depth++;
        return depth;
    }
}
