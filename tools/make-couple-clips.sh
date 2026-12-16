#!/bin/sh
# Writes RepopulateTheWasteland/items/animations/rtw_couple_{male,female}.skeleton from Kenshi Animations (KenshiRaces repo, branch beta,
# KenshiAnimations/items/animations): docs/repopulate-the-wasteland.md "Couple animations".
# Usage: sh tools/make-couple-clips.sh <KenshiRaces clone>
#
# The Double Bed's use nodes lie on the floor beside it (RTW Records/BedRecords.cs), 7.95 and 16.35 units (0.1 m) from the mattress middle
# toward a lying body's front (+X of the model). The Double Bed variants lift each clip onto the mattress top (+5.3), 1.5 toward the pillows
# (-Z) and across to its spot: the big spoon 1.75 behind the mattress middle, the little spoon 1.75 in front, from the near node (7.95) or
# the far one (16.35). Families/OwnClips.cs picks the variant by which node each partner lies at. The little spoon is turned 10 degrees
# counterclockwise seen from above and rolled 15 degrees onto her side (clockwise seen from the foot of the bed), about her chest, which
# swings her pelvis 0.5 forward: her offsets take it back.
set -e
from="$1/KenshiAnimations/items/animations"
to="$(dirname "$0")/../RepopulateTheWasteland/items/animations"
lift=5.3
pillows=-1.5
side=10,-15
for body in male female; do
  python3 -I "$(dirname "$0")/copy-clips.py" "$from/kenshiraces_anims_$body.skeleton" "$to/rtw_couple_$body.skeleton" \
    kr_big_spoon=rtw_big_spoon "kr_little_spoon=rtw_little_spoon^$side" kr_labor=rtw_labor \
    "kr_big_spoon=rtw_big_spoon_near@-9.7,$lift,$pillows" "kr_big_spoon=rtw_big_spoon_far@-18.1,$lift,$pillows" \
    "kr_little_spoon=rtw_little_spoon_near@-6.7,$lift,$pillows^$side" "kr_little_spoon=rtw_little_spoon_far@-15.1,$lift,$pillows^$side"
done
