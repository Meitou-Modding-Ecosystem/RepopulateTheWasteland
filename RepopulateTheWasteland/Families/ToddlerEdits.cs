using Meitou.Data.Characters;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A growing child's look after the character editor (a recruit's edit, Randomize, Reset): the editor knows only the races' grown limits, so
/// it hands back a full size body. The child keeps its toddler size for how far it has grown; what the player changed in the growing sliders
/// becomes the look it grows up to (docs/repopulate-the-wasteland.md "Growing up").
/// </summary>
public static class ToddlerEdits
{
    /// <summary>
    /// A slider counts as changed in the editor when it moved more than this from where the editor showed it.
    /// </summary>
    const float Moved = 0.01f;

    /// <summary>
    /// <paramref name="look"/> (a copy) with the growing sliders where <paramref name="line"/> has them at its last growth step.
    /// </summary>
    public static FcsRecord Now(Lineage line, FcsRecord look)
    {
        var now = CharacterDraft.Copy(look);
        if (!float.IsNaN(line.StartHeight) && !float.IsNaN(line.AdultHeight))
            now.Floats[Inheritance.HeightSlider] = Inheritance.Height(line.StartHeight, line.AdultHeight, line.Shown);
        foreach (var (slider, (start, adult)) in line.Body) now.Floats[slider] = ToddlerBody.At(start, adult, line.Shown);
        return now;
    }

    /// <summary>
    /// Takes the growing sliders the player moved in the editor as the look <paramref name="line"/> grows up to: each slider of
    /// <paramref name="edited"/> that differs from <paramref name="shown"/> (the child's look as the editor showed it, within the races' limits).
    /// Sliders left alone keep their grown target. With no <paramref name="shown"/> (no install's limits to compare with) nothing changes.
    /// </summary>
    public static void Retarget(Lineage line, FcsRecord edited, FcsRecord? shown)
    {
        if (shown is null) return;

        if (!float.IsNaN(line.AdultHeight) && Changed(edited, shown, Inheritance.HeightSlider) is { } height) line.AdultHeight = height;
        foreach (var (slider, (start, _)) in line.Body.ToArray())
            if (Changed(edited, shown, slider) is { } adult) line.Body[slider] = (start, adult);
    }

    /// <summary>
    /// The edited value of <paramref name="slider"/> when it moved from the shown one; null when it did not or either look lacks it.
    /// </summary>
    static float? Changed(FcsRecord edited, FcsRecord shown, string slider) =>
        edited.Floats.TryGetValue(slider, out float to) && shown.Floats.TryGetValue(slider, out float from) && Math.Abs(to - from) > Moved
            ? to
            : null;
}
