using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The six personalities the bond talk is written for (Kenshi's default personality tags), in the matrix order that pair files follow.
/// </summary>
public enum Temper : byte
{
    /// <summary>
    /// Tag 1, HONORABLE.
    /// </summary>
    Honorable,

    /// <summary>
    /// Tag 2, TRAITOROUS.
    /// </summary>
    Traitorous,

    /// <summary>
    /// Tag 5, SMART.
    /// </summary>
    Smart,

    /// <summary>
    /// Tag 6, DUMB.
    /// </summary>
    Dumb,

    /// <summary>
    /// Tag 9, BRAVE.
    /// </summary>
    Brave,

    /// <summary>
    /// Tag 10, FEARFUL.
    /// </summary>
    Fearful,
}

/// <summary>
/// The five races the race exchanges are written for, in the matrix order that race files follow; <see cref="Other"/> for any other race.
/// </summary>
public enum Kin : byte
{
    /// <summary>
    /// The Greenlander.
    /// </summary>
    Greenlander,

    /// <summary>
    /// The Scorchlander.
    /// </summary>
    Scorchlander,

    /// <summary>
    /// The Shek.
    /// </summary>
    Shek,

    /// <summary>
    /// Any Hive race (they speak of themselves as "this one").
    /// </summary>
    Hive,

    /// <summary>
    /// Any robot race.
    /// </summary>
    Skeleton,

    /// <summary>
    /// A race the exchanges don't cover.
    /// </summary>
    Other,
}

/// <summary>
/// One spoken line: its speaker ("A" or "B": the first or second of the file's pair), the text, and the text for a Hive speaker.
/// </summary>
public sealed record BondLine([property: JsonPropertyName("s")] string Speaker, [property: JsonPropertyName("t")] string Text,
    [property: JsonPropertyName("hive")] string? Hive = null)
{
    /// <summary>
    /// The text <paramref name="hive"/> or not.
    /// </summary>
    public string For(bool hive) => hive && Hive is { Length: > 0 } h ? h : Text;
}

/// <summary>
/// What a beat waiting too long plays instead, on its trigger (Together).
/// </summary>
public sealed record BondFallback(
    [property: JsonPropertyName("trigger")] string Trigger,
    [property: JsonPropertyName("lines")] IReadOnlyList<BondLine> Lines);

/// <summary>
/// One beat of an arc: its number, the arc day it waits for, its trigger, who is down for a Downed beat, its lines and its fallback.
/// </summary>
public sealed record BondBeat(
    [property: JsonPropertyName("n")] int Number,
    [property: JsonPropertyName("day")] int Day,
    [property: JsonPropertyName("trigger")] string Trigger,
    [property: JsonPropertyName("lines")] IReadOnlyList<BondLine> Lines,
    [property: JsonPropertyName("fallback")] BondFallback? Fallback = null,
    [property: JsonPropertyName("down")] string? Down = null);

/// <summary>
/// An arc: the personality pair it is for, its id and its beats in order.
/// </summary>
public sealed record BondArc(
    [property: JsonPropertyName("pair")] IReadOnlyList<string> Pair,
    [property: JsonPropertyName("arc")] string Id,
    [property: JsonPropertyName("beats")] IReadOnlyList<BondBeat> Beats);

/// <summary>
/// A small talk or race exchange: its id, its lines and the levels it suits (null: any).
/// </summary>
public sealed record BondChat(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("lines")] IReadOnlyList<BondLine> Lines,
    [property: JsonPropertyName("minLevel")] string? MinLevel = null,
    [property: JsonPropertyName("maxLevel")] string? MaxLevel = null)
{
    /// <summary>
    /// Whether it suits a pair at <paramref name="level"/>.
    /// </summary>
    public bool Suits(BondLevel level) =>
        (MinLevel is null || !Enum.TryParse<BondLevel>(MinLevel, true, out var min) || level >= min)
        && (MaxLevel is null || !Enum.TryParse<BondLevel>(MaxLevel, true, out var max) || level <= max);
}

/// <summary>
/// A personality pair's small talk.
/// </summary>
public sealed record BondChats(
    [property: JsonPropertyName("pair")] IReadOnlyList<string> Pair,
    [property: JsonPropertyName("chats")] IReadOnlyList<BondChat> Chats);

/// <summary>
/// A race pair's exchanges.
/// </summary>
public sealed record BondRaceChats(
    [property: JsonPropertyName("races")] IReadOnlyList<string> Races,
    [property: JsonPropertyName("exchanges")] IReadOnlyList<BondChat> Exchanges);

/// <summary>
/// Everything the pairs say (docs/repopulate-the-wasteland.md "Bond talk"): the arcs, small talk and race exchanges, read from the JSON files
/// embedded under <c>Bonds/Data/</c> (<c>arcs/</c>, <c>smalltalk/</c>, <c>race/</c>, one file per pair, names in matrix order).
/// </summary>
public sealed class BondLines
{
    /// <summary>
    /// The arcs by personality pair (first in matrix order first).
    /// </summary>
    readonly Dictionary<(Temper, Temper), List<BondArc>> _arcs = [];

    /// <summary>
    /// Every arc by id.
    /// </summary>
    readonly Dictionary<string, BondArc> _byId = [];

    /// <summary>
    /// Small talk by personality pair.
    /// </summary>
    readonly Dictionary<(Temper, Temper), List<BondChat>> _chats = [];

    /// <summary>
    /// Race exchanges by race pair.
    /// </summary>
    readonly Dictionary<(Kin, Kin), List<BondChat>> _race = [];

    /// <summary>
    /// The files that did not read, with why.
    /// </summary>
    public List<string> Errors { get; } = [];

    /// <summary>
    /// No lines.
    /// </summary>
    public static BondLines Empty { get; } = new();

    /// <summary>
    /// Arcs, small talks and race exchanges read.
    /// </summary>
    public (int Arcs, int Chats, int Race) Counts => (_byId.Count, _chats.Values.Sum(c => c.Count), _race.Values.Sum(c => c.Count));

    /// <summary>
    /// Every text a line can say: each line's own and its Hive wording, in arcs (fallbacks too), small talk and race exchanges.
    /// </summary>
    public IEnumerable<string> Texts()
    {
        var said = _byId.Values.SelectMany(a => a.Beats).SelectMany(b => b.Fallback is { } f ? [.. b.Lines, .. f.Lines] : b.Lines)
            .Concat(_chats.Values.Concat(_race.Values).SelectMany(c => c).SelectMany(c => c.Lines));
        foreach (var line in said)
        {
            yield return line.Text;
            if (line.Hive is { Length: > 0 } hive) yield return hive;
        }
    }

    #region Reading

    /// <summary>
    /// The prefix of the embedded files' names.
    /// </summary>
    public const string ResourcePrefix = "bonds/";

    static readonly JsonSerializerOptions JsonOptions = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>
    /// The lines embedded in the mod's assembly.
    /// </summary>
    public static BondLines Embedded()
    {
        var assembly = typeof(BondLines).Assembly;
        var files = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => (n.Replace('\\', '/'), Read(assembly, n)));
        return From(files);
    }

    static string Read(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// The lines in <paramref name="files"/> (name under <c>arcs/</c>, <c>smalltalk/</c> or <c>race/</c>, and the JSON).
    /// </summary>
    public static BondLines From(IEnumerable<(string Name, string Json)> files)
    {
        var lines = new BondLines();
        foreach (var (name, json) in files)
        {
            try
            {
                lines.Add(name, json);
            }
            catch (Exception e) when (e is JsonException or InvalidDataException or ArgumentException)
            {
                lines.Errors.Add($"{name}: {e.Message}");
            }
        }

        return lines;
    }

    /// <summary>
    /// Reads one file by the folder in its name.
    /// </summary>
    void Add(string name, string json)
    {
        if (name.Contains("arcs/", StringComparison.Ordinal)) AddArc(Parse<BondArc>(json));
        else if (name.Contains("smalltalk/", StringComparison.Ordinal)) AddChats(Parse<BondChats>(json));
        else if (name.Contains("race/", StringComparison.Ordinal)) AddRace(Parse<BondRaceChats>(json));
    }

    static T Parse<T>(string json) => JsonSerializer.Deserialize<T>(json, JsonOptions) ?? throw new InvalidDataException("empty file");

    void AddArc(BondArc arc)
    {
        var key = Tempers(arc.Pair);
        if (!_arcs.TryGetValue(key, out var list)) _arcs[key] = list = [];
        list.Add(arc);
        _byId[arc.Id] = arc;
    }

    void AddChats(BondChats chats)
    {
        var key = Tempers(chats.Pair);
        if (!_chats.TryGetValue(key, out var list)) _chats[key] = list = [];
        list.AddRange(chats.Chats);
    }

    void AddRace(BondRaceChats race)
    {
        if (race.Races.Count != 2) throw new InvalidDataException("races must name two races");

        var key = Order(Name<Kin>(race.Races[0]), Name<Kin>(race.Races[1]));
        if (!_race.TryGetValue(key, out var list)) _race[key] = list = [];
        list.AddRange(race.Exchanges);
    }

    static (Temper, Temper) Tempers(IReadOnlyList<string> pair)
    {
        if (pair.Count != 2) throw new InvalidDataException("pair must name two personalities");

        return Order(Name<Temper>(pair[0]), Name<Temper>(pair[1]));
    }

    static T Name<T>(string name) where T : struct, Enum =>
        Enum.TryParse<T>(name, true, out var value) ? value : throw new InvalidDataException($"unknown name {name}");

    #endregion

    #region Lookups

    /// <summary>
    /// The pair in matrix order.
    /// </summary>
    public static (T, T) Order<T>(T a, T b) where T : struct, Enum => Convert.ToInt32(a) <= Convert.ToInt32(b) ? (a, b) : (b, a);

    /// <summary>
    /// The arcs of the personality pair.
    /// </summary>
    public IReadOnlyList<BondArc> ArcsFor(Temper a, Temper b) => _arcs.GetValueOrDefault(Order(a, b)) ?? [];

    /// <summary>
    /// The arc with <paramref name="id"/>, null for none.
    /// </summary>
    public BondArc? Arc(string? id) => id is null ? null : _byId.GetValueOrDefault(id);

    /// <summary>
    /// The small talk of the personality pair.
    /// </summary>
    public IReadOnlyList<BondChat> ChatsFor(Temper a, Temper b) => _chats.GetValueOrDefault(Order(a, b)) ?? [];

    /// <summary>
    /// The exchanges of the race pair; none with a race they don't cover.
    /// </summary>
    public IReadOnlyList<BondChat> RaceFor(Kin a, Kin b) => a == Kin.Other || b == Kin.Other ? [] : _race.GetValueOrDefault(Order(a, b)) ?? [];

    #endregion
}
