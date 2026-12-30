using System.Reflection;
using System.Reflection.Emit;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Keeps baby food with a Feed babies worker (docs/repopulate-the-wasteland.md "Feeding"): the game's automatic carry-off of carried goods
/// (Ditch all resources) took the opened jar back to a store after every meal. Through the engine's ditch item filter (Meitou 0.54.0), which
/// is newer than the mod's floor, so the filter is made at load by reflection and left out on an older engine (the jar goes back as before).
/// </summary>
public static class JarKeeper
{
    /// <summary>
    /// The engine's ditch item filter interface; null on an engine without one.
    /// </summary>
    static readonly Type? FilterType = typeof(World).Assembly.GetType("Meitou.Simulation.Items.IDitchItemFilter");

    /// <summary>
    /// What the filter is asked; null on an engine without one.
    /// </summary>
    static readonly Type? AskType = typeof(World).Assembly.GetType("Meitou.Simulation.Items.DitchItemAsk");

    /// <summary>
    /// Whether the game's carry-off leaves <paramref name="item"/> with <paramref name="carrier"/>: baby food on someone with Feed babies among
    /// their jobs, for the collection of resources (<paramref name="kind"/> 0; any other kind takes it). Any thread: a pure read.
    /// </summary>
    public static bool Keeps(World world, CharacterId carrier, ItemInstance item, int kind) =>
        kind == 0 && Babies.IsFood(item.Record) && Feeds(world, carrier);

    /// <summary>
    /// Whether <paramref name="who"/> has Feed babies among their jobs.
    /// </summary>
    public static bool Feeds(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot)?.Jobs is { } jobs && jobs.Any(j => j?.Type == FeedJob.Type);

    /// <summary>
    /// A tick system answering the engine's ditch item filter with <see cref="Keeps"/>; null on an engine without the filter.
    /// </summary>
    public static ITickSystem? Filter() => Made.Value is { } type ? (ITickSystem?)Activator.CreateInstance(type) : null;

    /// <summary>
    /// The filter's type, made once.
    /// </summary>
    static readonly Lazy<Type?> Made = new(Make);

    /// <summary>
    /// Emits a type implementing only the filter's <c>Keeps(World, in DitchItemAsk)</c>, calling <see cref="Keeps"/> with the ask's carrier, item
    /// and kind; null when the engine has no filter or its shape changed.
    /// </summary>
    static Type? Make()
    {
        if (FilterType?.GetMethod("Keeps") is not { ReturnType: var returns } target || returns != typeof(bool) || AskType is null) return null;

        var parameters = target.GetParameters();
        if (parameters.Length != 2 || parameters[0].ParameterType != typeof(World) || parameters[1].ParameterType != AskType.MakeByRefType())
            return null;
        if (AskType.GetProperty("Character")?.GetMethod is not { } character || AskType.GetProperty("Item")?.GetMethod is not { } item
            || AskType.GetProperty("Kind")?.GetMethod is not { } kind) return null;

        var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("RepopulateTheWasteland.JarKeeper"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("JarKeeper");
        var type = module.DefineType("RepopulateTheWasteland.JarKeeperFilter", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object),
            [FilterType]);
        var keeps = type.DefineMethod("Keeps",
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
            CallingConventions.HasThis, typeof(bool), null, null, [.. parameters.Select(p => p.ParameterType)],
            [.. parameters.Select(p => p.GetRequiredCustomModifiers())], [.. parameters.Select(p => p.GetOptionalCustomModifiers())]);

        var il = keeps.GetILGenerator();
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Call, character);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Call, item);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Call, kind);
        il.Emit(OpCodes.Call, typeof(JarKeeper).GetMethod(nameof(Keeps))!);
        il.Emit(OpCodes.Ret);
        type.DefineMethodOverride(keeps, target);
        type.DefineDefaultConstructor(MethodAttributes.Public);
        return type.CreateType();
    }
}
