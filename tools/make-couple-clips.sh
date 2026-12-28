#!/bin/sh
# Writes RepopulateTheWasteland/items/animations/rtw_couple_{male,female}.skeleton: docs/repopulate-the-wasteland.md "Couple animations".
# Usage: sh tools/make-couple-clips.sh <KenshiRaces clone>
#
# The labor clip comes from Kenshi Animations (KenshiRaces repo, branch beta, KenshiAnimations/items/animations). The spoons hold the pose in
# tools/spooning-pose.json (read from a Blender scene of the Double Bed) and breathe, half a breath apart (tools/pose-clips.py).
# The pose's frame is the Double Bed's mattress middle on the floor. Its use nodes lie on the floor beside it (RTW Records/BedRecords.cs),
# 7.95 and 16.35 units (0.1 m) from the mattress middle toward a lying body's front (+X), so each spoon has a variant per node moved back by
# that much; Families/OwnClips.cs picks them by which node each partner lies at. The plain spoons, for other double beds, lie where Kenshi
# Animations' spoons lay at their nodes: off the mattress top (5.3), 1.5 toward the pillows (-Z) and 1.75 behind (big) or in front (little)
# of the node, less the 0.5 the little spoon's roll swung her pelvis.
set -e
from="$1/KenshiAnimations/items/animations"
tools="$(dirname "$0")"
to="$tools/../RepopulateTheWasteland/items/animations"
for body in male female; do
  python3 -I "$tools/copy-clips.py" "$from/kenshiraces_anims_$body.skeleton" "$to/rtw_couple_$body.skeleton" kr_labor=rtw_labor
  python3 -I "$tools/pose-clips.py" "$tools/spooning-pose.json" "$to/rtw_couple_$body.skeleton" "$to/rtw_couple_$body.skeleton" \
    big=rtw_big_spoon@1.75,-5.3,1.5 little=rtw_little_spoon@-1.25,-5.3,1.5~2 \
    big=rtw_big_spoon_near@-7.95,0,0 big=rtw_big_spoon_far@-16.35,0,0 \
    little=rtw_little_spoon_near@-7.95,0,0~2 little=rtw_little_spoon_far@-16.35,0,0~2
done
