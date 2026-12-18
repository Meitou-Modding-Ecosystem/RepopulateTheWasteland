using System.Reflection;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Registers every double bed as shared furniture (<c>ModContext.SetFurnitureUse</c>, Meitou after 0.35.0), so each of its two sleepers lies at a
/// use node of its own. Found by reflection, so older Meitou releases still load the mod: there both sleepers lie at the node nearest each, as
/// the game does, and can share one.
/// </summary>
public static class SharedBeds
{
    /// <summary>
    /// Registers each of <paramref name="beds"/> through <paramref name="context"/>'s <c>SetFurnitureUse</c> with the defaults (every node open to
    /// anyone, nearest free node first, the bed's own clip) and returns how many took; 0 on a game without the call. A bed the game refuses is
    /// logged through <paramref name="log"/> and left as the game has it.
    /// </summary>
    public static int Register(object context, IEnumerable<string> beds, Action<string> log)
    {
        if (Call(context) is not var (set, make, nodeType)) return 0;

        int count = 0;
        foreach (string bed in beds)
        {
            try
            {
                set.Invoke(context, [make.Invoke([bed, Array.CreateInstance(nodeType, 0)])]);
                count++;
            }
            catch (TargetInvocationException e)
            {
                log($"double bed {bed} not shared: {e.InnerException?.Message}");
            }
        }

        return count;
    }

    /// <summary>
    /// <c>SetFurnitureUse</c>, the <c>FurnitureUse(string building, IReadOnlyList&lt;FurnitureNode&gt; nodes)</c> constructor and the node type;
    /// null when <paramref name="context"/> lacks any of them.
    /// </summary>
    static (MethodInfo Set, ConstructorInfo Make, Type Node)? Call(object context)
    {
        var set = context.GetType().GetMethods().FirstOrDefault(m => m.Name == "SetFurnitureUse" && m.GetParameters().Length == 1);
        var make = set?.GetParameters()[0].ParameterType.GetConstructors().FirstOrDefault(TakesBuildingAndNodes);
        if (set is null || make is null) return null;

        return (set, make, make.GetParameters()[1].ParameterType.GetGenericArguments()[0]);
    }

    /// <summary>
    /// A <paramref name="useType"/> (the engine's <c>FurnitureUse</c>) for <paramref name="bed"/> with the default nodes; null when the type lacks
    /// the constructor.
    /// </summary>
    internal static object? Use(Type useType, string bed)
    {
        var make = useType.GetConstructors().FirstOrDefault(TakesBuildingAndNodes);
        return make?.Invoke([bed, Array.CreateInstance(make.GetParameters()[1].ParameterType.GetGenericArguments()[0], 0)]);
    }

    /// <summary>
    /// Whether <paramref name="constructor"/> takes a building id and a read-only list of nodes.
    /// </summary>
    static bool TakesBuildingAndNodes(ConstructorInfo constructor) =>
        constructor.GetParameters() is [{ ParameterType: var id }, { ParameterType: { IsGenericType: true } nodes }]
        && id == typeof(string)
        && nodes.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);
}
