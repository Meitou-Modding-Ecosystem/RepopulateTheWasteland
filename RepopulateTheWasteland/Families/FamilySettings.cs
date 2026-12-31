using Meitou.Modding;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The player's settings (docs/repopulate-the-wasteland.md "Settings"), on the mod's row of the Settings screen. Defaults are the decided
/// numbers; systems read <see cref="Current"/>.
/// </summary>
public sealed class FamilySettings
{
    /// <summary>
    /// The settings in force: the registered object once the mod has loaded, defaults before (and in tests).
    /// </summary>
    public static FamilySettings Current { get; internal set; } = new();

    /// <summary>
    /// Whether couples conceive at all; pregnancies and children already under way go on either way.
    /// </summary>
    [Setting("Conception", Hint = "Off: no new pregnancies. Pregnancies and children already under way go on.")]
    public bool Conception { get; set; } = true;

    /// <summary>
    /// Opens the in-game guide (<see cref="Ui.GuideWindow"/>; in a game only).
    /// </summary>
    [Setting("Guide", Button = "Open the guide",
        Hint = "How families work: research, bonds, the planning board, babies and these settings. Opens in a game.")]
    public Action OpenGuide => () => OpenGuideWindow?.Invoke();

    /// <summary>
    /// What <see cref="OpenGuide"/> does: set by the guide once it is registered.
    /// </summary>
    internal static Action? OpenGuideWindow { get; set; }

    /// <summary>
    /// Whether the guide has opened by itself once (<see cref="Ui.GuideWindow"/>). Never shown in the menu.
    /// </summary>
    [Setting("Guide shown", VisibleWhen = nameof(HideSeenVersion))]
    public bool GuideShown { get; set; }

    /// <summary>
    /// Keeps the guide as shown: through the settings group once registered (so it is saved), else on this object.
    /// </summary>
    internal static Action? SaveGuideShown { get; set; }

    /// <summary>
    /// Whether Skeleton and Hive characters can have children (off by default).
    /// </summary>
    [Setting("Skeletons and Hive can have children", Hint = "Off: robots and hivers never have children.")]
    public bool SkeletonsAndHive { get; set; }

    /// <summary>
    /// Game days from conception to birth.
    /// </summary>
    [Setting("Pregnancy length (days)", Min = 1, Max = 90, Step = 1)]
    public int PregnancyDays { get; set; } = 18;

    /// <summary>
    /// Game days a baby stays a baby (carried or in a crib) before it is ready to age up (4 by default: longer weighs on the game's balance).
    /// </summary>
    [Setting("Baby in the carrier (days)", Hint = "A newborn is carried or kept in a crib this long before it is ready to age up.", Min = 0, Max = 180, Step = 1)]
    public int CarrierDays { get; set; } = 4;

    /// <summary>
    /// Game days from standing up (the age up at a crib, or the birth without the carrier) to grown.
    /// </summary>
    [Setting("Growing up (days)", Min = 1, Max = 180, Step = 1)]
    public int GrowthDays { get; set; } = 30;

    /// <summary>
    /// What a growing child keeps of the usual work speed, per cent (decided: 20).
    /// </summary>
    [Setting("Toddler work speed (%)", Hint = "While growing up, a child works at this share of the usual speed.", Min = 0, Max = 100, Step = 5)]
    public int ToddlerWorkPercent { get; set; } = 20;

    /// <summary>
    /// Game days after standing up that a child stumbles every 10 to 30 seconds, unless its Athletics reaches 10 first (decided: 2; 0: none).
    /// </summary>
    [Setting("First steps (days)", Hint = "After standing up, a child stumbles every 10 to 30 seconds for this long, or until its Athletics reaches 10.",
        Min = 0, Max = 30, Step = 1)]
    public int FirstStepsDays { get; set; } = 2;

    /// <summary>
    /// Game days after standing up over which a child's top speed rises from 3 mph to its own (decided: 5; 0: its own at once).
    /// </summary>
    [Setting("Walking up to speed (days)", Hint = "After standing up, a child's top speed rises from 3 mph to its usual speed over this long.",
        Min = 0, Max = 30, Step = 1)]
    public int WalkUpDays { get; set; } = 5;

    /// <summary>
    /// Chance, in percent, that a trying couple conceives on a night they share a double bed.
    /// </summary>
    [Setting("Conception chance per night (%)", Min = 0, Max = 100, Step = 1)]
    public int ConceptionPercent { get; set; } = 10;

    /// <summary>
    /// Whether a trying couple can conceive from any two beds or sleeping spots of one building, not only together in a double bed (off by
    /// default). Only a shared double bed plays the couple's animation.
    /// </summary>
    [Setting("Any bed in the same building", Hint = "On: a trying couple can conceive while both sleep in the same building, in any beds.")]
    public bool AnyBedInBuilding { get; set; }

    /// <summary>
    /// Game days after a birth before either parent can conceive again.
    /// </summary>
    [Setting("Wait after a birth (days)", Min = 0, Max = 60, Step = 1)]
    public int WaitDays { get; set; } = 6;

    /// <summary>
    /// Whether pregnancy lowers athletics and strength (<see cref="Pregnancy"/> stages).
    /// </summary>
    [Setting("Pregnancy penalties", Hint = "Athletics and strength drop 20% from a third of the way in and 40% from two thirds.")]
    public bool Penalties { get; set; } = true;

    /// <summary>
    /// Whether a pregnant character shows a growing belly (<see cref="Families.Belly"/>).
    /// </summary>
    [Setting("Show the belly", Hint = "A growing belly from a sixth of the way in. Needs a Meitou with look bulges; otherwise nothing shows.")]
    public bool ShowBelly { get; set; } = true;

    /// <summary>
    /// A newborn's body-part health, in percent of an adult's, rising to full as it grows (decided: 50).
    /// </summary>
    [Setting("Newborn health (%)", Hint = "Body-part health of a newborn, rising to full as the child grows.", Min = 10, Max = 100, Step = 5)]
    public int NewbornHealthPercent { get; set; } = 50;

    /// <summary>
    /// Game seconds of labor before a birth, the carrier lying down meanwhile (0: the child comes at once).
    /// </summary>
    [Setting("Labor (seconds)", Hint = "The carrier lies down this long before the birth, with a notice on screen.", Min = 0, Max = 600, Step = 10)]
    public int LaborSeconds { get; set; } = 60;

    /// <summary>
    /// Game hours the birth parent has the Postpartum effect after giving birth (decided: 24; 0: none).
    /// </summary>
    [Setting("Postpartum (hours)", Hint = "After giving birth: a fifth of the usual speed, and half speed at work and in a fight.", Min = 0,
        Max = 168, Step = 1)]
    public int PostpartumHours { get; set; } = 24;

    /// <summary>
    /// Whether a bath or a massage at a bathhouse may clear the Postpartum effect early (decided: off).
    /// </summary>
    [Setting("Baths clear postpartum", Hint = "Off: Postpartum lasts its hours even through a bath or a massage.")]
    public bool BathsClearPostpartum { get; set; }

    /// <summary>
    /// Bond days (game days with something shared) a pair needs to reach Courting, when the board lets them pair (decided: at least 10). Friendly
    /// comes at a third of it and Close at two thirds (<see cref="Bonds.BondRules"/>).
    /// </summary>
    [Setting("Bond days to court", Hint = "Days with a shared fight, first aid, training or a bath before a pair can be paired on the board.",
        Min = 1, Max = 60, Step = 1)]
    public int CourtingDays { get; set; } = 10;

    /// <summary>
    /// Whether the board pairs any two people whatever their bond (off: only Courting pairs). Bonding and talk run as before.
    /// </summary>
    [Setting("Pair at any bond level", Hint = "On: the board can pair any two people, even strangers. Off: only pairs who are courting.")]
    public bool PairAnyLevel { get; set; }

    /// <summary>
    /// The chance, percent, that a character is ready to bond on a game day (decided: 2 in 3); a ready character bonds once that day, on the first
    /// thing shared (<see cref="Bonds.BondPace"/>). Bathing or a meal together is not paced.
    /// </summary>
    [Setting("Daily bond chance (%)", Hint = "Each day a character bonds with this chance, once, on the first thing they share with someone. Bathing or a meal together always counts.",
        Min = 0, Max = 100, Step = 1)]
    public int BondChance { get; set; } = 67;

    /// <summary>
    /// Metres within which two characters share a fight or a bath (decided: 300).
    /// </summary>
    [Setting("Together distance (m)", Hint = "How near two characters must be for a fight or a bath to count for their bond.", Min = 10, Max = 1000,
        Step = 10)]
    public int TogetherMetres { get; set; } = 300;

    /// <summary>
    /// Whether bonded pairs talk (arc beats, small talk and race exchanges).
    /// </summary>
    [Setting("Bond talk", Hint = "Off: pairs still bond, but say nothing about it.")]
    public bool BondTalk { get; set; } = true;

    /// <summary>
    /// Chats a game day, across the whole squad, between pairs who are Close or Courting but not yet a couple (0: none before pairing).
    /// </summary>
    [Setting("Chats a day before pairing", Hint = "Across the squad, between pairs who are close but not a couple yet. 0: nobody talks before pairing.",
        Min = 0, Max = 20, Step = 1)]
    public int ChatsBeforePairing { get; set; } = 3;

    /// <summary>
    /// Metres within which two characters can talk (decided: 8).
    /// </summary>
    [Setting("Talking distance (m)", Hint = "How near two characters must stand to talk.", Min = 2, Max = 30, Step = 1)]
    public int TalkMetres { get; set; } = 8;

    /// <summary>
    /// Game hours between two chats of one pair (decided: 12).
    /// </summary>
    [Setting("Hours between chats", Hint = "Least game hours between two chats of the same pair.", Min = 1, Max = 48, Step = 1)]
    public int SmallTalkGapHours { get; set; } = 12;

    /// <summary>
    /// Opens the list of couple animations (the Family Planning Board's Animations tab; in a game only).
    /// </summary>
    [Setting("Couple animations", Button = "Show the list",
        Hint = "Every couple animation from every mod: turn each on or off, or swap which partner plays which part. Opens in a game.")]
    public Action OpenAnimations => () => OpenAnimationsList?.Invoke();

    /// <summary>
    /// What <see cref="OpenAnimations"/> does: set by the board once it is registered.
    /// </summary>
    internal static Action? OpenAnimationsList { get; set; }

    /// <summary>
    /// The player's choices for couple animations as text (<see cref="Families.AnimationChoices"/>); set from the list, never shown.
    /// </summary>
    [Setting("Couple animation choices", VisibleWhen = nameof(HideSeenVersion), MaxLength = 4096)]
    public string AnimationChoices
    {
        get => _choicesText;
        set => (_choicesText, _choices) = (value ?? "", Families.AnimationChoices.Parse(value));
    }

    /// <summary>
    /// <see cref="AnimationChoices"/>'s text and what it says.
    /// </summary>
    string _choicesText = "";

    /// <summary>
    /// What <see cref="AnimationChoices"/> says.
    /// </summary>
    Families.AnimationChoices _choices = Families.AnimationChoices.None;

    /// <summary>
    /// The player's choices for couple animations.
    /// </summary>
    public Families.AnimationChoices Choices => _choices;

    /// <summary>
    /// Keeps new choices: through the settings group once registered (so they are saved), else on this object.
    /// </summary>
    internal static Action<string>? SaveChoices { get; set; }

    /// <summary>
    /// Opens the list of races (the Family Planning Board's Races tab; in a game only).
    /// </summary>
    [Setting("Races", Button = "Show the list",
        Hint = "Every race from every mod: choose which have children and who can sire or carry. Your choices count in every save. Opens in a game.")]
    public Action OpenRaces => () => OpenRacesList?.Invoke();

    /// <summary>
    /// What <see cref="OpenRaces"/> does: set by the board once it is registered.
    /// </summary>
    internal static Action? OpenRacesList { get; set; }

    /// <summary>
    /// The player's choices for races as text (<see cref="Families.RaceChoices"/>); set from the list, never shown.
    /// </summary>
    [Setting("Race choices", VisibleWhen = nameof(HideSeenVersion), MaxLength = 4096)]
    public string RaceChoices
    {
        get => _raceText;
        set => (_raceText, _races) = (value ?? "", Families.RaceChoices.Parse(value));
    }

    /// <summary>
    /// <see cref="RaceChoices"/>'s text.
    /// </summary>
    string _raceText = "";

    /// <summary>
    /// What <see cref="RaceChoices"/> says.
    /// </summary>
    Families.RaceChoices _races = Families.RaceChoices.None;

    /// <summary>
    /// The player's choices for races.
    /// </summary>
    public Families.RaceChoices Races => _races;

    /// <summary>
    /// Keeps new race choices: through the settings group once registered (so they are saved), else on this object.
    /// </summary>
    internal static Action<string>? SaveRaceChoices { get; set; }

    /// <summary>
    /// How large the Family Planning Board is drawn, percent, on top of the size that fits the player's text (its − and + buttons set it, up to
    /// what fills the screen; <see cref="Ui.WindowZoom"/>).
    /// </summary>
    [Setting("Family planning window size (%)", Hint = "How large the Family planning window is, on top of the size that fits your text. Its − and + buttons change it too.",
        Min = Ui.WindowZoom.MinSize, Max = Ui.WindowZoom.MaxSize, Step = Ui.WindowZoom.Step)]
    public int WindowSize { get; set; } = Ui.WindowZoom.DefaultSize;

    /// <summary>
    /// Keeps a new window size: through the settings group once registered (so it is saved), else on this object.
    /// </summary>
    internal static Action<int>? SaveWindowSize { get; set; }

    /// <summary>
    /// The mod version whose What's new window the player closed ("" for none; GutenStructure docs/whats-new.md). Never shown in the menu.
    /// </summary>
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    /// <summary>
    /// Always false: hides <see cref="SeenVersion"/> from the settings page.
    /// </summary>
    public bool HideSeenVersion => false;
}
