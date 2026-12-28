using GutenStructure.Localisation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// Texts the family window, the character panel and the board share, in the game's language.
/// </summary>
public static class Words
{
    /// <summary>
    /// Days still to go: "1 day left" or "N days left".
    /// </summary>
    public static string DaysLeft(int days) => days == 1 ? ModText.Get("1 day left") : ModText.Format("{1} days left", days);

    /// <summary>
    /// "1 day" or "N days".
    /// </summary>
    public static string Days(int days) => days == 1 ? ModText.Get("1 day") : ModText.Format("{1} days", days);

    /// <summary>
    /// A pregnancy's stage as shown: "early stage", "middle stage" or "late stage".
    /// </summary>
    public static string StageName(Stage? stage) => stage switch
    {
        Stage.Late => ModText.Get("late stage"),
        Stage.Middle => ModText.Get("middle stage"),
        _ => ModText.Get("early stage"),
    };

    /// <summary>
    /// Yes or no.
    /// </summary>
    public static string YesNo(bool yes) => yes ? ModText.Get("yes") : ModText.Get("no");
}
