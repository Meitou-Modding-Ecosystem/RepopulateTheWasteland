using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// One person of a family tree another mod registers (<see cref="RepopulateApi.RegisterFamily"/>, docs/depending-on-repopulate-the-wasteland.md
/// "Family trees").
/// </summary>
public sealed class TreePerson
{
    /// <summary>
    /// The person's key: <c>L:</c> and a lasting id for a character (alive, dead or out of the world), else any text of the registering mod's own
    /// for someone who was never a character (a parent nobody met).
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    /// <summary>
    /// The name shown for the person whenever the character can't be found in the world; none: "unknown".
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// The key of the parent who gave birth (a mother), none when unknown. A key no person of the tree has is a person of its own.
    /// </summary>
    [JsonPropertyName("birthParent")]
    public string? BirthParent { get; set; }

    /// <summary>
    /// The key of the other parent (a father, or a parent whose role is unknown), none when unknown.
    /// </summary>
    [JsonPropertyName("otherParent")]
    public string? OtherParent { get; set; }

    /// <summary>
    /// The share of childhood behind a growing child, 0 (a toddler) to 1 (grown); none for a grown person or one whose age is not given.
    /// </summary>
    [JsonPropertyName("childhood")]
    public double? Childhood { get; set; }

    /// <summary>
    /// A growing child's age in game days since it stood up, instead of <see cref="Childhood"/>.
    /// </summary>
    [JsonPropertyName("ageDays")]
    public double? AgeDays { get; set; }

    /// <summary>
    /// Whether the child stays at its age until the registering mod sets another (that mod drives growing up).
    /// </summary>
    [JsonPropertyName("hold")]
    public bool Hold { get; set; }
}

/// <summary>
/// A family tree as another mod sends it: its people, read from JSON (<c>{"people":[...]}</c>).
/// </summary>
public sealed class FamilyTree
{
    /// <summary>
    /// The people of the tree.
    /// </summary>
    [JsonPropertyName("people")]
    public List<TreePerson> People { get; set; } = [];

    /// <summary>
    /// The prefix of a key that names a character by its lasting id.
    /// </summary>
    public const string LastingPrefix = "L:";

    /// <summary>
    /// The tree in <paramref name="json"/>, or the reason it can't be read.
    /// </summary>
    public static (FamilyTree? Tree, string? Error) Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (null, "no family tree given");

        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var tree = JsonSerializer.Deserialize<FamilyTree>(json, options);
            return tree is null ? (null, "no family tree given") : (tree, null);
        }
        catch (JsonException e)
        {
            return (null, $"the family tree is not valid JSON: {e.Message}");
        }
    }

    /// <summary>
    /// The lasting id a key names when it is <c>L:</c> and a number, else null.
    /// </summary>
    public static ulong? Lasting(string key) =>
        key.StartsWith(LastingPrefix, StringComparison.Ordinal)
        && ulong.TryParse(key.AsSpan(LastingPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out ulong value) && value != 0
            ? value
            : null;

    /// <summary>
    /// A key with no whitespace round it; null for none.
    /// </summary>
    public static string? Key(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
