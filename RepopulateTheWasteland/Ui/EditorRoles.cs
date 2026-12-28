using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The character editor's "Can sire" and "Can birth" boxes (docs/repopulate-the-wasteland.md "Races"): beside the editor's name panel, each
/// cycles the character's override through the race's default, yes and no.
/// </summary>
public sealed class EditorRoles(Func<FamilySystem?> system)
{
    /// <summary>
    /// The editor's screen id and the panel the boxes sit right of (the install's <c>Kenshi_CharacterEditor.layout</c>).
    /// </summary>
    public const string Screen = "editor", Anchor = "NamePanel";

    /// <summary>
    /// The boxes' size and gap in pixels.
    /// </summary>
    const float Width = 230, Height = 28, Gap = 6, Margin = 12;

    /// <summary>
    /// The registered style and action names.
    /// </summary>
    string _style = "", _cycle = "";

    /// <summary>
    /// The character the mod opened the editor on (the newborn), which the editor shows rather than the selection; none otherwise.
    /// </summary>
    public CharacterId Opened { get; set; } = CharacterId.None;

    /// <summary>
    /// The latest screen context's command queue and tick, for the boxes' clicks.
    /// </summary>
    Action<SimCommand>? _enqueue;

    /// <summary>
    /// The latest screen context's tick.
    /// </summary>
    long _tick;

    /// <summary>
    /// The character the boxes were last built for.
    /// </summary>
    CharacterId _target = CharacterId.None;

    /// <summary>
    /// Registers the boxes on the editor.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        _style = registration.RegisterStyle("families-role", new UiStyle
        {
            Background = new Vector4(0.12f, 0.11f, 0.09f, 0.9f),
            Hover = new Vector4(0.3f, 0.26f, 0.19f, 1),
            Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
            TextAlign = "Left VCenter",
        });
        _cycle = registration.RegisterAction("families-role-cycle", action => Cycle(action.Argument));
        registration.AddScreenControls(Screen, Anchor, UiAnchorPlacement.Right, Build);
    }

    /// <summary>
    /// The two boxes for the character the editor shows; nothing for one the family view doesn't list (not a living player character).
    /// </summary>
    UiNode? Build(UiScreenContext context)
    {
        var who = Opened.IsNone ? context.Character?.Id ?? CharacterId.None : Opened;
        if (who.IsNone || system()?.View.Of(who) is not { } person) return null;

        _target = who;
        _enqueue = context.Enqueue;
        _tick = context.Tick;
        var root = new UiNode("families-roles") { Pickable = false };
        root.Children.Add(Box("families-sire", Caption(ModText.Get("Can sire"), person.Override.Sire, person.Role, OffspringRole.Sire), 0, "sire"));
        root.Children.Add(Box("families-birth", Caption(ModText.Get("Can birth"), person.Override.Birth, person.Role, OffspringRole.Birth), 1, "birth"));
        return root;
    }

    /// <summary>
    /// One box in row <paramref name="row"/>.
    /// </summary>
    UiNode Box(string id, string text, int row, string argument) => new(id, UiNodeKind.Button)
    {
        Placement = new UiPlacement(Width, Height, Left: Margin, Top: Margin + row * (Height + Gap)),
        Text = text,
        Style = _style,
        Action = _cycle,
        Argument = argument,
        Tooltip = ModText.Get("Click to cycle: the race's default, yes, no."),
    };

    /// <summary>
    /// A box's caption: the override, or the race's answer marked as the default.
    /// </summary>
    public static string Caption(string label, bool? over, OffspringRole? role, OffspringRole flag) => over switch
    {
        true => ModText.Format("{1}: yes", label),
        false => ModText.Format("{1}: no", label),
        null => role is not { } r ? ModText.Format("{1}: race not registered", label)
            : r.HasFlag(flag) ? ModText.Format("{1}: yes (race)", label) : ModText.Format("{1}: no (race)", label),
    };

    /// <summary>
    /// The next override in the cycle: default, yes, no, default.
    /// </summary>
    public static bool? Next(bool? over) => over switch { null => true, true => false, false => null };

    /// <summary>
    /// Moves one box on and sends both roles.
    /// </summary>
    void Cycle(string which)
    {
        if (_enqueue is null || _target.IsNone || system()?.View.Of(_target) is not { } person) return;

        var over = person.Override;
        bool? sire = which == "sire" ? Next(over.Sire) : over.Sire;
        bool? birth = which == "birth" ? Next(over.Birth) : over.Birth;
        _enqueue(new RolesCommand(_target, sire, birth) { Tick = _tick });
    }
}
