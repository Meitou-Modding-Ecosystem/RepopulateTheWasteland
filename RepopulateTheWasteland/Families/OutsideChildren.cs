using System.Reflection;
using Meitou.Data.Fcs;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Children this mod neither bore nor had registered (<see cref="RepopulateApi"/>): another mod's, or ones a save still carries after that mod
/// was switched off. Only grown characters pair, play couple animations and sounds, or have children, so whenever a character might be such a
/// child it counts as one (<see cref="FamilyBook.OutsideChildren"/>): a grown character wrongly taken for a child only can't pair.
/// </summary>
public static class OutsideChildren
{
    /// <summary>
    /// Why a character counts as a child from outside, for the log.
    /// </summary>
    public enum Reason
    {
        /// <summary>Grown, as far as anything tells.</summary>
        None,

        /// <summary>Children of Kenshi, running, says it is a child.</summary>
        ChildrenOfKenshi,

        /// <summary>Its look still holds the growing marks Children of Kenshi's original scripts wrote.</summary>
        GrowthMarks,

        /// <summary>Its race, race id or body mesh names a child.</summary>
        ChildRace,

        /// <summary>It was made from one of Happy Families' child templates.</summary>
        HappyFamilies,

        /// <summary>Its body is far smaller than its race's character editor lets a grown one be.</summary>
        SmallBody,
    }

    /// <summary>
    /// How far under its race's lowest editor Height a body must be to count as a child's: a few points under is a rounding or another mod's
    /// tweak, this mod's toddlers start far lower (<see cref="ToddlerBody"/>).
    /// </summary>
    public const float SmallBodyMargin = 10;

    /// <summary>
    /// The full name of Children of Kenshi's API for other mods, asked by reflection.
    /// </summary>
    public const string ChildrenOfKenshiApi = "MeitouChildrenOfKenshi.ChildrenApi";

    /// <summary>
    /// What the names of Happy Families' child templates begin with.
    /// </summary>
    public const string HappyFamiliesTemplate = "HF_Random";

    /// <summary>
    /// Parts of a name that make it a child's wherever they stand in it ("ShekChild", "Greenlander Infant").
    /// </summary>
    static readonly string[] ChildParts = ["child", "infant", "baby", "toddler", "juvenile", "youngling", "adolescent"];

    /// <summary>
    /// Words that make a name a child's only as whole words ("Kid", not "Kidney").
    /// </summary>
    static readonly string[] ChildWords = ["kid", "kids", "teen", "teens", "teenager", "youth", "minor", "young"];

    static Func<World, CharacterId, bool>? s_cok;
    static bool s_cokLooked;

    /// <summary>
    /// Children of Kenshi's <c>IsPregnant</c>, once looked up (null: not loaded, or a version without it).
    /// </summary>
    static Func<World, CharacterId, bool>? s_cokPregnant;

    /// <summary>
    /// Whether <see cref="s_cokPregnant"/> was looked up.
    /// </summary>
    static bool s_cokPregnantLooked;

    /// <summary>
    /// Whether <paramref name="who"/> may be a child by any sign another mod leaves. <paramref name="templateName"/> gives a CHARACTER record's
    /// name from its id (null when unknown).
    /// </summary>
    public static Reason Of(World world, CharacterId who, Func<string, string?> templateName) => Of(world, who, templateName, (_, _) => null);

    /// <summary>
    /// <see cref="Of(World, CharacterId, Func{string, string?})"/>, also counting a body far under its race's lowest adult Height
    /// (<paramref name="adultMinHeight"/>: by race id and whether female; null when unknown).
    /// </summary>
    public static Reason Of(World world, CharacterId who, Func<string, string?> templateName, Func<string, bool, float?> adultMinHeight)
    {
        if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold) return Reason.None;
        if (ChildrenOfKenshiSays(world, who)) return Reason.ChildrenOfKenshi;

        var look = cold.Appearance?.Loadout?.Appearance.Record ?? cold.Appearance?.Body?.Record;
        var race = cold.Race;
        string? raceId = race?.StringId ?? cold.Appearance?.Race.StringId;
        var reason = Of(look, race?.Name ?? cold.Appearance?.Race.Name, raceId, cold.Appearance?.BodyMesh, templateName(cold.RecordId));
        if (reason != Reason.None || look is null || string.IsNullOrEmpty(raceId)) return reason;

        return IsSmallBody(look, adultMinHeight(raceId, Flag(look, "sex female"))) ? Reason.SmallBody : Reason.None;
    }

    /// <summary>
    /// Whether a look's Height lies more than <see cref="SmallBodyMargin"/> under <paramref name="adultMin"/> (none known: no).
    /// </summary>
    public static bool IsSmallBody(FcsRecord look, float? adultMin) =>
        adultMin is { } min && look.Floats.TryGetValue(Inheritance.HeightSlider, out float height) && float.IsFinite(height)
        && height < min - SmallBodyMargin;

    /// <summary>
    /// The signs a character's look record, race, body mesh and template give, without asking another mod.
    /// </summary>
    public static Reason Of(FcsRecord? look, string? raceName, string? raceId, string? bodyMesh, string? templateName)
    {
        if (look is not null && GrowthMarks(look)) return Reason.GrowthMarks;
        if (IsHappyFamiliesChild(templateName)) return Reason.HappyFamilies;

        bool grown = look is not null && Flag(look, "GrowthMature");
        if (!grown && (NamesAChild(raceName) || NamesAChild(raceId) || NamesAChild(bodyMesh))) return Reason.ChildRace;
        return Reason.None;
    }

    /// <summary>
    /// The marks Children of Kenshi's original scripts left in a look: a carried infant, a child tagged to grow, or a child let go to grow
    /// and not marked grown since.
    /// </summary>
    public static bool GrowthMarks(FcsRecord look) =>
        Flag(look, "CKBloodlinesActive")
        || look.Strings.TryGetValue("GrowthRaceKey", out string? key) && !string.IsNullOrEmpty(key)
        || Flag(look, "CKBloodlinesReleased") && !Flag(look, "GrowthMature");

    /// <summary>
    /// Whether a template's name is one of Happy Families' child templates. Happy Families keeps how old its children are to itself, so one
    /// made from them counts as a child for good.
    /// </summary>
    public static bool IsHappyFamiliesChild(string? templateName) =>
        templateName?.StartsWith(HappyFamiliesTemplate, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// Whether a race's name or id, or a body mesh, names a child.
    /// </summary>
    public static bool NamesAChild(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        foreach (string part in ChildParts)
        {
            if (name.Contains(part, StringComparison.OrdinalIgnoreCase)) return true;
        }

        foreach (string word in Words(name))
        {
            if (ChildWords.Contains(word, StringComparer.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether Children of Kenshi runs in this world and says <paramref name="who"/> is a child (its <c>ChildrenApi.IsChild</c>).
    /// </summary>
    public static bool ChildrenOfKenshiSays(World world, CharacterId who) => Ask(ref s_cok, ref s_cokLooked, "IsChild", world, who);

    /// <summary>
    /// Whether Children of Kenshi runs in this world and has <paramref name="who"/> pregnant (its <c>ChildrenApi.IsPregnant</c>, new in its API
    /// version 2): false when it isn't loaded or is older, so this mod goes on as without it.
    /// </summary>
    public static bool ChildrenOfKenshiPregnant(World world, CharacterId who) =>
        Ask(ref s_cokPregnant, ref s_cokPregnantLooked, "IsPregnant", world, who);

    /// <summary>
    /// Asks Children of Kenshi's <paramref name="method"/>, looked up once into <paramref name="found"/>.
    /// </summary>
    static bool Ask(ref Func<World, CharacterId, bool>? found, ref bool looked, string method, World world, CharacterId who)
    {
        if (!looked)
        {
            found = FindChildrenOfKenshi(method);
            looked = true;
        }

        if (found is null) return false;

        try
        {
            return found(world, who);
        }
        catch (Exception)
        {
            // A changed API answers nothing; the other signs still count.
            return false;
        }
    }

    /// <summary>
    /// Children of Kenshi's static <c>bool <paramref name="method"/>(World, CharacterId)</c> from the loaded assemblies, null when it isn't loaded
    /// or has no such method.
    /// </summary>
    static Func<World, CharacterId, bool>? FindChildrenOfKenshi(string method)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetType(ChildrenOfKenshiApi, throwOnError: false) is not { } type) continue;

            var found = type.GetMethod(method, BindingFlags.Public | BindingFlags.Static, [typeof(World), typeof(CharacterId)]);
            if (found?.ReturnType == typeof(bool)) return found.CreateDelegate<Func<World, CharacterId, bool>>();
        }

        return null;
    }

    static bool Flag(FcsRecord look, string key) => look.Bools.TryGetValue(key, out bool on) && on;

    /// <summary>
    /// The words of a name, split at anything but letters and where a small letter meets a capital ("ShekKid" is "Shek", "Kid").
    /// </summary>
    static IEnumerable<string> Words(string name)
    {
        int start = -1;
        for (int i = 0; i <= name.Length; i++)
        {
            bool letter = i < name.Length && char.IsLetter(name[i]);
            bool capital = letter && i > 0 && char.IsUpper(name[i]) && char.IsLower(name[i - 1]);
            if (start >= 0 && (!letter || capital))
            {
                yield return name[start..i];
                start = -1;
            }

            if (letter && start < 0) start = i;
        }
    }
}
