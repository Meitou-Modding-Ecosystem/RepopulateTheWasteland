# Repopulate The Wasteland

Pregnancy, children and families. Design and decisions: the design doc linked in the repo's project notes; this file holds what is built.
Placed buildings and towns: [level data](level-data.md).

## Family Planning research

- Research **Family Planning** (`10-RepopulateTheWasteland.mod`, category Families, level 1 so any research bench, 2 hours, no books;
  `Records/FamilyResearch.cs`) teaches everything the mod adds to build or cook: the Double Bed, the Family Planning Boards, every crib, the
  RTW Cooking Fire and the baby food jars (at the fire and the kitchens). Nothing is taught by `_Default Start` or `_Low Start`, so a start
  another mod changed still gets it all. It keeps the id of the boards' research before 0.42.0, so a game that finished that knows it all.
- The Baby Carrier stays with the game's Clothing Manufacture (Babies).

## Guide

- An in-game guide (`Ui/GuideWindow.cs`, text `Guide/guide.json` read by `Guide/GuideText.cs`): seven pages (getting started, bonds, the
  planning window, couples and pregnancy, babies, growing up, settings), listed on the left, the open one's text on the right with Previous
  and Next. The settings page names each setting by its label and says what changing it does; `GuideTests` fails on a label the settings
  no longer have. Drawn 980 by 600 design units at the board's zoom (`WindowZoom`, setting **Family planning window size (%)**), rows wrapped
  by the text's measured width (between words, and between Chinese or Japanese characters).
- Opens from the Family planning window's **Guide** button (on the page for the tab shown), the setting **Guide** (Open the guide), and the
  key action "Families: guide" (no default key). It opens once by itself in the first world the player runs with it, about 90 frames after
  the world is ready and only while no What's new window holds the shared slot (`meitou.whats-new.open`), then the hidden setting
  `GuideShown` keeps it from opening again. While open it holds that slot, so no What's new window opens over it. Esc or × closes it.
- In the game's Tutorials window (F1) where the engine has mod tutorials (`ModContext.AddTutorial`, MeitouClient docs/modding.md
  "Tutorials", found by reflection in `Guide/GuideTutorials.cs`): a row per guide page titled "Families: <page>", its paragraphs as pages,
  then its settings four to a page. Every way of opening the guide then opens F1 on that page's row; the guide's own window opens only on an
  older game or when F1 can't open (a modal screen).
- Translations: `Guide/Locale/<code>.json` (English text to translation, embedded as `guide-locale/<code>.json`), one per language, every
  text of the guide and nothing else, no dashes or semicolons (`GuideTests`). After changing `guide.json`, update all ten.

## Double bed

- Build menu `INTERIOR`, taught by Family Planning, inside or outside. Costs and heals as the game's Bed (it copies the Bed's functionality,
  `construction`, `build materials` and `output rate`).
- Holds two (`max operators` 2), each on their own half: two use nodes copied from the game Bed's -Z node at the same height (`LieRaise` 0), moved
  `SideOffset` either way across the bed (`Records/BedRecords.cs`).
- Look: `Structures/double-bed.glb` (block 0, `900000-RepopulateTheWasteland.mod`), converted from the Meshy OBJ with flat normals and a JPEG
  texture. The model's head end is its -Z; `double-bed.json` turns it 90° so the head lies at -X, as the game's Bed lies.
- With no deployed look (a build without the structure import) or no game Bed, the data phase adds nothing and logs why.
- Every double bed is registered as shared furniture (`ModContext.SetFurnitureUse`, Meitou after 0.35.0, by reflection in
  `Families/SharedBeds.cs`), so each sleeper takes a use node of their own. On an older Meitou each takes the node nearest itself, so two can
  end up on one half.

## Family Planning Board

- Taught by Family Planning: three buildings with one function: Family Planning Board (Wasteland), (Independent) and (Spring), 2 building materials each, inside or outside (`Records/BoardRecords.cs`).
  Looks: `Structures/wasteland-board.glb` (block 1), `Structures/independent-board.glb` (block 2) and `Structures/spring-board.glb`
  (block 3, an easel 2.56 m wide), textures shrunk to 1024, all 1.9 m tall.
  The three share the build menu group Family Planning Board: one entry whose left and right arrows cycle the looks.
- Its panel button **Family planning** opens the board's window (Esc closes), 40 design units from the top of the screen (less on a screen too
  short for it) so its bottom row stays clear of the game's message strip, with six tabs (`Ui/BoardWindow.cs`). It is drawn 1120 by 660
  design units, scaled with the player's text (the engine draws text at the screen's size) and by the setting **Family planning window size
  (%)**, which its **−** and **+** buttons beside the close button also change (50 to 300%, never past the screen; `Ui/WindowZoom.cs`, the
  same rule as the Storage mod's window). A search (any part, ignoring case) stays while the window is closed; typing in a box sends no game hotkeys.

  | Tab | Shows | Actions |
  | --- | --- | --- |
  | People | every grown player character: race, sire and birth roles, partners | cycle **Sire** / **Birth**: the race's default, yes, no; **Search** right of the tabs keeps those whose name, race or partner holds the text |
  | Bonds | a squad picker, a **Search** box and its people on each side (each with their level with the person picked across; the search keeps those whose name or race holds the text, and an open squad list the squads named so or holding such a person; picking a squad clears its side's search); between them the picked pair: personalities and races and how each takes to the other, level, bond days, days to courting, what last raised it, any partner, any encouragement | **Encourage them** / **Stop encouraging**; **Pair as a couple**, once courting (any level with the setting) |
  | Couples | each couple once: trying, bed animation; a couple's animations beside the furniture panel | switch trying, open the couple's animations (On/Off, Swap parts), **Unpair** |
  | Family | pregnancies, growing children and their parents | **Name** opens the character editor on the child |
  | Animations | every couple animation, the mod it comes from, its clips by part, beside the furniture panel | **On/Off** and **Swap parts** for everyone (Settings) |
  | Races | every race the Races tab lists (Races below), by name, the mod that adds it (Kenshi for the base game) | cycle **Children**, **Men sire**, **Men carry**, **Women sire**, **Women carry**: default (shown with what it comes to), yes, no |

- A character can be in several couples at once: pairing someone already paired keeps their other couples, and **Unpair** ends only that
  couple. A growing child, a parent and child, or siblings (sharing a parent) can't pair;
  cousins can. A couple from a save made before bonds keeps its pairing and starts its arc.
- The title bar's **Guide** button opens the guide (Guide above) on the page for the tab shown.
- The character panel keeps a read-only Partner line (every partner) and a Family line that opens the family window (also a key action, "Families: window",
  no default key).

## My Lineage

- The board's panel button **My Lineage** (under **Family planning**) opens the family tree of the selected player character (the first
  selected one) in a window the size of the board's, scaled by the same setting (`Ui/LineageWindow.cs`). Esc closes a title menu, then the
  window.
- The tree is everyone joined to that character through any line of the family book, the dead and relatives other mods registered without a
  character included, and babies not yet aged up (a card named Baby under both parents showing its Baby item's inventory icon, id `LineageGraph.BabyId`) (`Families/LineageGraph.cs`). Founders (people with no parents in the tree) head it, the viewer's ancestors first.
  Each person's children hang below them in one group per other parent, oldest first. A partner with no parents in the tree who is not placed
  elsewhere stands beside the person, joined to them by a couple line; siblings are never joined side by side. One partner stands on the
  right; several alternate outward from the left (the first left, the second right, the third further left). A partner next to the person is
  joined straight across at the portraits' middle and their children's line drops from its middle; one further out by a line over the cards,
  higher for each step out (so no lines cross), their children's line dropping through the gap beside them. Each partner stands as near over
  their own children as that allows, the person over the children they have with no partner beside them. With several partners each bar names
  its partner ("with ..."). A child's other parent placed elsewhere is joined by a couple line too when their cards stand next to each other in
  one row, the children dropping from its middle, and the line stays when either branch is hidden (unjoined, they read as siblings); further
  off, the children's bar names them. Everyone appears once
  (`Families/LineageLayout.cs`).
- A card: the first title, the portrait (`UiNode.PortraitOf`, Meitou 0.42.0, set by reflection; initials on older Meitou and for people with no
  character), the name, and a row of buttons. The viewer's card is blue (#243D56). The dead (the game's dead mark, not only a body gone) and people not in the world are greyed. Clicking a
  portrait shows that person's tree. The row's **+** / **−** shows or hides the branch below; the row has room for more buttons.
- The tree pans by dragging and scrolls with the wheel; **+**, **−** and **Fit** zoom (30 to 160%). On opening and after a branch is shown or
  hidden it zooms to fit the whole tree, width and height (never over 100%) and centres on the viewer or the card clicked.
- Titles (`Families/LineageTitles.cs`, both read by reflection, nothing is required): Unintrusive Character Titles' own title
  (`UnintrusiveCharacterTitles.TitlesSystem.View.Rules`) first, then The Wasteland Remembers' titles best first
  (`LivingWasteland.MeitouMod.WastelandApi.TitlesOf`). The tooltip lists them all; clicking opens a menu to pick which shows first.
- Hidden branches are kept per viewing character, the picked first title per person (`Families/LineageSystem.cs`). Clicks made while the game
  is paused reach the world only once it runs; until then the window keeps showing them, also when opened again.

## Bonds

- A pair gains at most one bond day a game day. Bonds never fade (`Bonds/BondSystem.cs`, `BondPace`, `BondRules`).
- Paced triggers: each character is ready to bond on a game day with the setting's chance (2 in 3, rolled per character and day), and a ready
  character bonds once that day, on the first trigger, using up the day for both of the pair. Within the together distance (setting, 300 m):
  - paired: first aid, either way, bonds those two;
  - group: a shared fight (both in it 10 game seconds, or 200 damage dealt and taken, then while it lasts), training at dummies within 20 m,
    resting or sleeping within talking distance, arriving in a town where the other is. The owner picks one of the others at random, only
    among those it already has 3 or more bond days with when there are any.

  Paired triggers go before group ones in a check. Nobody bonds twice a day.
- Not paced, once a day per pair: a soak together in the Bathhouse mod's tubs (its goal 4401) and a meal together within talking distance at
  Tin-Fist's House of Pancakes (its goal 5305), both read by number.
- Levels: Strangers, Friendly at a third of Courting's days, Close at two thirds, Courting at the setting (10 days), Partners while a couple. A
  notice tells the player of Friendly, Close and Courting.
- Only player characters bond; not animals or growing children. Skeletons and Hive bond like anyone.

## Bond talk

- Lines live in `Bonds/Data/` as JSON, embedded in the DLL (`Bonds/BondLines.cs`): `arcs/<a>-<b>[-<n>].json` (five arcs of ten
  beats per personality pair), `smalltalk/<a>-<b>.json`, `race/<a>-<b>.json`, names in matrix order (Honorable, Traitorous, Smart, Dumb, Brave, Fearful; Greenlander,
  Scorchlander, Shek, Hive, Skeleton). Speaker `A` is the first of the pair; for two alike, a side rolled per pair and kept. A line's `hive`
  text is said by a Hive speaker. A chat's `minLevel` / `maxLevel` limit it to those levels. A file that does not read is logged and skipped.
- Personality: Kenshi's hidden personality tag; a tag outside the six defaults takes one of the six by lasting id. Race: robots are Skeletons,
  restricted races Hive, Greenlander, Scorchlander and Shek by name; other races have no race exchanges (`Bonds/BondCast.cs`).
- A new couple starts one arc of its pair (`BondRules.PickArc`): one neither partner has played, then one no other couple is playing, then
  one rolled per couple. A couple plays its arc: beat N waits for arc day N (day 1 is the pairing) and the beat before, then plays on its trigger:

  | Trigger | When |
  | --- | --- |
  | Paired | both near, conscious, awake and out of combat |
  | Bed | both asleep within talking distance (a shared Double Bed or beds side by side) |
  | Together, Bond | both awake, out of combat and within talking distance for 20 game seconds, whatever their orders |
  | Town | Paired's conditions inside a town |
  | Fight | Paired's conditions within a game hour after a shared fight that counted |
  | Downed | the beat's `down` speaker came round, or was treated by the other, within a game hour, the other beside them |

  A Fight, Downed or Town beat still waiting 48 game hours after it could start plays its fallback on the next Together.
- Small talk and race exchanges play on Together, at least the setting's hours apart (12), drawn without repeats per pair until all that suit
  have played. Before a pair is a couple only Close or Courting pairs talk, one chat a day each (race exchange on odd days, small talk on
  even ones), and the squad has at most the setting's chats a day before pairing (3; 0 = none), so most lines wait for couples. A couple has
  two small talks a day; race exchanges daily for a race pair the matrix marks (liked or distrusted either way), every third day otherwise.
- Lines play as speech chains in the dialogue log, each speaker facing the other; one chain at a time per character.

## Encouragement

- The board's **Encourage them** marks two characters as encouraged (`Bonds/Encouragement.cs`); a character is encouraged with one other at
  most, so encouraging a new pair ends either one's old one. **Stop encouraging** ends it.
- Chat slots are whole spans of the setting's hours between chats (12) since the game's start. In each slot each encouraged character holds
  the slot for the partner with a 1 in 2 roll, fixed per world, character and slot. While held they chat (small talk or race exchange) with no
  one but the partner, waiting for a moment with them, and the slot goes unused when none comes. A couple's arc beats are never held.
- An encouraged pair not yet a couple may chat at any level, one chat a day, outside the squad's chats a day before pairing; lines still suit
  their level.

## Couples

- Pair, trying and unpairing are on the board (above), each couple on its own: trying, animations and its nightly roll are the couple's.
- A character may lie with any partner in a shared double bed and play that couple's animation, whoever they are encouraged with, and move from
  bed to bed between partners. Each partner is drawn once at a bed: with the one sharing their bed, else the first couple.

## Partners courting someone else

- A character whose partner is courting a third (encouraged with them, or at Courting with them and not yet their couple) may say so once a
  game day, at the couple's first moment together (a while near, calm and awake, in bed together, or at a shared meal), with a 1 in 2 roll fixed per world, pair and day (`Bonds/CloseRemarks.cs`): "I see you and
  <third> have gotten close." (the Hive's "This one sees you..."). The third must be in the squad and not the speaker's partner or child. Each
  direction of a couple remarks at most once in a full game day: after a remark that partner waits 24 game hours, so one late in a day and
  another just after midnight can't both come (`CloseRemarks.Gap`, saved).
- A character who could have remarked for 3 game days and had no such moment says aloud, awake and calm with the partner out of talking
  distance: "I hope <partner> and <third> are getting along okay." (the Hive's "This one hopes..."). That counts as the remark: the full day
  and the 3 days start again (`CloseRemarks.AwayHours`, saved). The wait is forgotten once the partner courts no one.
- Other mods add remarks with `AddCloseRemark` (docs/depending-on-repopulate-the-wasteland.md, "Close remarks"); one is picked per remark.

## Double beds

- A bed counts as a double bed when its BUILDING sets `rtw double bed` (the mod's own Double Bed does) or a code mod adds it
  (`IRepopulateApi.AddDoubleBed`); how: docs/depending-on-repopulate-the-wasteland.md "Beds" (`Families/CoupleAnimations.cs` `BedBook`).

## Bed clothes

- Every double bed a player's clan owns has two buttons: Bed clothes opens its window and Underwear in bed switches the bed's setting
  (`Ui/BedClothesUi.cs`, `Ui/BedClothesWindow.cs`).
- The window holds one slot per partner (sire left, birth giver right) for each worn place: hat, shirt, body armour, pants, boots, belt,
  backpack, and the weapon on the back and on the hip. Each slot is as large as the largest item the game's data has for that place
  (`BedClothes.Sizes`; any weapon or crossbow for the weapon slots) and takes one item worn there.
  Each slot's name is centred above it, as wide as its text measures (`Ui/BedClothesLayout.cs`); the slot is placed from its caption widget
  (`UiItemSlot.Anchor`), because a slot's own coordinates count from the window's outer corner and a caption's from its inside.
  The bed is a mod container (`BedClothesSystem`, key `rtw.bedclothes:<site id>`, owned by the bed's clan): items move in and out by hand
  only with the selected character within the engine's trading range of the bed ("Out of trading range." otherwise).
- Who wears which half follows the couple animation's roles (`Conception.BirthClipFirst`). Only couples of two grown partners change;
  growing children and toddlers never do.
- A partner lying in the double bed swaps each worn place the bed has clothes for: their own item goes into the bed's slot and the bed's item
  is worn. With Underwear in bed on, they also take off what the bed has no clothes for (weapons too), into its empty slot. Items locked on
  (shackles) never move. Clothes laid in the bed or the switch changed while they sleep apply at the next check (`Refit`): new clothes and
  the switch turned on change the places not changed yet, the switch turned off puts back on what only came off for it. A weapon goes back to the place it was taken
  from (`BedClothes.WearWeapon`), not the first free one.
- Once out of the bed (up, knocked out, carried, dead, in another bed) they change back at the next check; their own gear that can't go back
  on goes into their inventory, else on the ground at their feet. A sleeper no longer in the world leaves their gear in the bed.
- A bed taken down or destroyed first changes its sleepers back, then drops what is left on the ground where it stood.
- Saved in the mod's own save data (`BedClothesSystem`, layout 2 with each item's crafter, which the container text leaves out; layout 1 read):
  each bed's clothes and switch, and who is changed into which bed.

## Couple animations

- Other mods add pairs of clips (`IRepopulateApi.AddCoupleAnimation`); the player can turn each off or swap its parts for everyone (Settings
  below). Once any is added, each couple's button on the board's Couples tab opens that couple's list: each animation with On/Off and Swap
  parts for them alone (`Couple.Off`, `Couple.Swapped`, saved). A new couple has every animation on. One off in the settings stays off.
  A couple's swap and the settings' swap each trade the parts (both: back again).
- Only grown characters take part in pairing, couple animations and sounds, conception and birth. A child can't be paired; registering one
  ends its couple and is refused for either parent of a pregnancy (`ChildRegistry.Register`); a couple a save still holds with a child in it
  plays no animation or sounds and tries for no child (`FamilyBook.BothGrown`), and such a save's pregnancy with a child parent ends with no
  birth, as the save loads and at every check after. A growing child in bed only sleeps.
- While a couple animation or labor plays, the weapons worn on the back (a crossbow too) and at the hip are left out of the drawn look so they
  don't stick through a partner or the bed (`Families/Sheaths.cs`): they stay worn, and the player's own hidden slots stay hidden. Set at each
  family check, built again when the engine rebuilds the look (gear changed), given back at the first check after the clip; not saved. Needs
  Meitou 0.38.0 (the engine's look builder, by reflection); older games show the weapons.
- Every pregnancy starts through one door, `FamilyBook.Conceive`, which refuses a child as either parent (and a missing parent or one
  character twice); a debug row's move of a pregnancy (`FamilyBook.Reschedule`) refuses one too. Just before the night's roll and the debug
  row's conception, both partners are looked at again for the signs below.
- Children of other mods count too, unregistered, whenever any sign says a character may be one (`Families/OutsideChildren.cs`, found again
  at every family check for each living player character and each partner and parent-to-be the book holds, not saved): Children of Kenshi's
  own answer when it runs (`MeitouChildrenOfKenshi.ChildrenApi.IsChild`, by reflection); the growth marks Children of Kenshi's original scripts
  left in a look (`CKBloodlinesActive`, a `GrowthRaceKey`, or `CKBloodlinesReleased` without `GrowthMature`); a Happy Families child template
  (`HF_Random...`, for good: that mod keeps its children's age to itself); a race, race id or body mesh naming a child ("child", "infant",
  "baby", "toddler", "juvenile", "youngling", "adolescent" anywhere, or the words "kid", "teen", "youth", "minor", "young"), unless the look
  is marked `GrowthMature`; a body more than 10 Height points under the lowest its race's character editor lets a grown one of its sex be
  (`OutsideChildren.SmallBodyMargin`, the race's `editor limits` read from the install, `Families/AdultHeights.cs`; RTW's toddlers start at
  55). Such a character is a child of the book (`FamilyBook.Outside`) like any other, and the log names it once.
- Children of Kenshi for Meitou (`MeitouChildrenOfKenshi`) lists RTW as `incompatible` in its releases so far, so the engine refuses whichever
  of the two loads second: RTW runs when it is above Children of Kenshi in the mod list. The two load together once Children of Kenshi ships a
  release that no longer lists RTW. Neither starts a second pregnancy: RTW refuses a night for a woman Children of Kenshi says is pregnant
  (its `ChildrenApi.IsPregnant`, version 2, by reflection; an older version has none and RTW goes on without it), and answers the same for its
  own (`RepopulateApi.IsPregnant`).
- A pair may carry sounds (`CoupleAnimation.Sounds`, or its placement's `CouplePlay.Sounds`): one clip repeated, or several in order or at
  random, played between the partners or at one of them from the first check they play the pair until they get up
  (`Families/AnimationSounds.cs`, the family system's step each tick; docs/depending-on-repopulate-the-wasteland.md "Sounds").
- Each night (noon to noon) a couple lies together with one of their animations that are on and fit the bed (below), picked by the couple
  and the night (`AnimationBook.Tonight`); with none they sleep as the game has them. The button shows tonight's, or the last.

### Furniture for each animation

- Beside the animation list (the Animations tab and a couple's animations) a panel lists the furniture couples lie on: every BUILDING counted
  as a double bed, by name, with the surface its bed frame names (mattress without one). Clicking an animation's name shows its furniture.
- Each piece shows what the animation does there: **Works** where it is made for that surface (or for any), **Not made for it** where not,
  and the player's own pick as **On (your pick)** or **Off (your pick)**. Clicking the state flips it; a pick that matches the surface's rule
  is dropped. A piece whose record the game did not load is listed as not loaded and can't be picked. Picks are for everyone, kept with the
  other choices in the hidden setting Couple animation choices (`fon=` and `foff=`, `AnimationChoices.Furniture`).
- So furniture from one mod and animations from another can be tried together. A pick decides the nightly roll on that BUILDING
  (`AnimationBook.Fits`); an animation turned on for furniture it is not made for (`AnimationBook.Forced`) asks its placement with the bed's
  frame marked as the surface it is made for, and where that declines or fails, plays its own two clips at the partners' use nodes, however
  that looks (`CoupleStaging.Resolve`). Only grown couples lie together whatever the picks.
- The mod ships **Spooning** (`rtw_big_spoon` for the one who sires, `rtw_little_spoon` for the one who births) and the labor clip
  `rtw_labor`, in `items/animations/rtw_couple_male.skeleton` and `_female`, both roles on each skeleton (`tools/make-couple-clips.sh`;
  `Families/OwnClips.cs`, `Records/CoupleClipRecords.cs`). Labor is Kenshi Animations' Inkol clip copied under its RTW name
  (`tools/copy-clips.py`). The spoons hold a pose set by hand on the Double Bed (`tools/spooning-pose.json`, read from a Blender scene posed
  on the female skeleton) and breathe: one 4 second breath, looped, moving only the spine, collarbones and neck, the little spoon half a breath
  behind the big one (`tools/pose-clips.py`). Each skeleton keeps its own bone lengths. Its file is marked like an
  extension's (below), so every race on the human skeletons plays it without Kenshi Animations. Spooning keeps the id `rtw.spooning`. On the
  Double Bed it plays one variant per role and node, moved from that use node (on the floor beside the bed) to the pose's place on the
  mattress, picked by which node each partner lies at (`OwnClips.Place`); on other double beds the spoons play at the nodes.
- An ANIMATION_FILE marked `rtw couple clips` is linked to every race on the game's human skeletons in the late data phase, each body
  getting the file of the skeleton its mesh uses, so its clips play on every such race whatever the load order (`Records/CoupleClipLinks.cs`;
  docs/depending-on-repopulate-the-wasteland.md "Animation files").
- A character holds a clip only by an ANIMATION record of its name; Kenshi Animations names its clips by disabled techniques only, so the late
  data phase adds an ANIMATION record for each such clip that has none (whole body, looped, never an idle or movement pick:
  `Records/HeldClipRecords.cs`).
- While both lie in the same double bed, the one who births (the pregnant one, else by roles) plays the pair's birth clip and the other its
  sire clip; with roles both ways the couple's first partner sires (`Conception.BirthClipFirst`; `ModClip`, renewed every check, so it ends
  soon after they get up). A pair with a placement chooses its clips per bed and pair from both partners' spots in the bed's mattress frame;
  a missing clip, a clip either body can't play or a declined placement leaves both sleeping, and the board's "In bed" shows
  "(unavailable)" with why (`Families/CoupleStaging.cs`). A body can play a clip when its skeleton and linked animation files have it, as the
  engine checks (`AnimationSystem.Rigs`, `Families/BodyClips.cs`): the engine drops a clip the body lacks, which would leave it standing in
  the bed, and an older animation file of the same name in another mod can hide the one with the clip. On a Meitou with the mod clip's shared clock and drawn pose, both clips start together and a placement
  may anchor each clip's root to the mattress (`CouplePlay.SireRoot`/`BirthRoot`/`Rate`, `Families/ModClips.cs`, by reflection).

## Races

- A race can have children once registered. Every playable race (one the character editor offers) of any mod is registered by default in the
  late data pass (`RaceRecords.RegisterDefaults`), except robots (`is robot`), child races and animals' races (named by an ANIMAL_CHARACTER).
  The base game's Skeleton is registered as before and waits for the setting below.
- A child race (its name or id names a child, as "Children of other mods count too" reads it) never has children, whatever its keys, a code
  mod or a setting say.
- The keys, for any mod's RACE record in its data phase (`Families/Offspring.cs`); `rtw offspring` set either way overrides the default:

  | Bool / string key | Default | Meaning |
  | --- | --- | --- |
  | `rtw offspring` | true for a playable race, else false | the race is registered (false: never) |
  | `rtw male sires` / `rtw male births` | true / false | men can sire / carry |
  | `rtw female sires` / `rtw female births` | false / true | women can sire / carry |
  | `rtw restricted` | false | children only with the Skeletons and Hive setting on |
  | `rtw child` | `rtw.child.<race>` | CHARACTER record a child of this race spawns from |

- Skeletons and Hive have children only with the setting **Skeletons and Hive can have children** (off by default).
  A robot RACE (the game's `is robot`: the Skeleton and races copied from it, such as Kenshi Races' beepbot, Kat-Lon, chibot and cat lady)
  or one with `rtw restricted` counts. This mod sets `rtw restricted` on the base game's Hive races (the `42901-rebirth.mod` group and
  `RaceRecords.OtherHiveRaces`, so a recruited South Hiver counts too).
- Each registered or listed race without `rtw child` gets a CHARACTER `rtw.child.<race id>` in the late data pass: that race, half girls.
- Code mods: `IRepopulateApi.RegisterRace` (docs/depending-on-repopulate-the-wasteland.md).
- The player's choices sit on top of all of that, for every save (the board's Races tab, setting **Races**): it lists every playable race that
  isn't an animal's and every registered race. A race turned on has children with its registered roles, or men siring and women carrying,
  even a robot or Hive race with the setting off; turned off, none; each role cycles on its own. A child race shows **never** and can't be
  changed. Every listed race that isn't a child race gets its child record in the late data pass, so one turned on has children at once.
  The choices are kept in the hidden setting `RaceChoices` (`<race id>=<children><men sire><men carry><women sire><women carry>`, each `d`
  default, `y` or `n`, races split by `;`; `Families/RaceChoices.cs`).
- A per-character override sits on top of the race's flags, set on the board's People tab or in the character editor: it shows **Can sire** and **Can birth** right of its name panel
  for a living player character, each cycling the race's default, yes and no. The boxes follow the editor's character on Meitou with the
  editor screen-control fix (Meitou after 0.35.0) and on the newborn the birth pop-up opened it on; on an older Meitou they
  follow the selected character otherwise.

## Conception

- Once a game day per couple, while both lie in the same double bed and are trying: the rules, room for a child, then the chance
  (setting, 10%). With "Any bed in the same building" (off) any two beds of one building count too: beds whose fixture floor names the
  same house (`Conception.SameBuilding`); beds outside any building count only when shared. Only a shared double bed plays the couple animation. The carrier is whoever can birth while the other sires; if both ways work, a coin picks.
- Refused (a notice in game and a line in the log every night, also when the chance misses): not trying or conception off, a race not
  registered, nobody can birth for a siring partner, a growing child, close kin, the carrier already pregnant (one who sires may father several pregnancies at once, a carrier carries one), either in the wait after a birth (setting, 6 days), or no room in the carrier's squad.
- A couple lying together on a day already rolled is told once per lying down that the next chance comes after midnight.

## Pregnancy

- 18 days (setting). Status effect "Pregnant" for the first third; from a third, athletics and strength ×0.8; from two thirds ×0.6
  (setting "Pregnancy penalties" turns the drops off). The character's status line shows the days left.

- **Belly** (setting "Show the belly", on): hidden for the first sixth, then grows in 8 steps to full size at the end, taken off at the birth.
  Two look bulges from `Bip01 Spine` (`Families/Belly.cs`), fitted so the side view is one smooth curve from under the breasts to the groin:
  centre 1.15 up and 0.43 back, reach 4.1, full push 1.84; centre 0.83 up and 0.54 forward, reach 4.5, full push 2.02 (model units). At full
  term the belly comes about 1.5 units forward, the chest and groin about 0.1, measured on the base game's female body. Two more, centred 0.7 inside each breast (0.9 / -0.92 right, 3.85 up, 0.84 forward;
  reach 1.8, full push 0.8), enlarge the breasts slightly with the belly: up to about 0.23 units. They push the body and worn clothes and armour together, keeping each layer in front of the one under it (a coarse piece of armour can still clip). Needs the engine's look bulges
  (Meitou 0.34.0), found by reflection: the mod's own layer (`ModContext.AddLookBulges`), set once at full term and grown by the layer's
  strength in eighths (`Steps` 8), so other mods' bulges add to it; on an older Meitou no belly shows.

## Birth

- Labor comes first (setting "Labor (seconds)", 60 game seconds; 0 skips it): the carrier lies on the
  ground while
  "<name> is going into labor!" flashes in gold across the top of the screen (`Families/Labor.cs`, `Ui/FamilyUi.cs`). With `rtw_labor` (a 7.5 s loop) she is stopped where she stands (a move order to her own spot, which ends a follow order) and plays
  it until the labor ends; without it (or when her body can't play it), a knock-out lasting the labor and 3 seconds shows the engine's knocked-out pose (`sleeponfloor`). Not
  saved: a labor cut by a load starts again.
- The baby is a Baby item (see Babies): into an empty Baby Carrier worn on the carrier's back, else their inventory (the main grid), else on
  the ground at their feet. A birth gives no carrier. Only when the data has no Baby item is the child born as a character
  at once, as at an age up, waiting (with one notice) until the carrier's squad
  and faction have room (the engine's caps for a player squad, server caps included; a squad a code mod keeps out of the faction count has
  only the squad cap).
- Both parents wait 6 days (setting) before another conception.

## Babies

- `Families/Nursery.cs`, `Families/Babies.cs`, `Records/ChildhoodRecords.cs`, `Ui/CribUi.cs`, `Ui/CribDrawing.cs`. The Baby is
  one item in three looks, the same in all else: basket (`32-RepopulateTheWasteland.mod`), tengu (`34-`) and ninja (`35-`), from
  `ItemModels/baby-*.glb` (blocks 0 to 2, 0.6 m long, laid on their backs by `pitch`) with their own inventory pictures
  (`items/icons/rtw_baby_*.png`, `auto icon image` off). A birth picks the look evenly from a hash of the baby's key and its birth parent
  (`Babies.ItemOf`), so a baby made again keeps it. Each is 3 x 3 in an inventory, no food, worth 0, one to a stack, with the game Bread's
  physics and weight (`1946-gamedata.base`); without the imported models (a data without the mod's import, the tests) it keeps the Bread's
  look. The Baby Carrier (`30-RepopulateTheWasteland.mod`) is the game's Scavenger's Basket (`45554-changes_otto.mod`,
  rebirth.mod) worth 0 cats, worn as its own model (a basket on a frame, `items/carrier/rtw_baby_carrier_male.mesh` and `_female.mesh`
  with `_d.dds` and `_n.dds`, material `46-RepopulateTheWasteland.mod`; on the ground too, its picture drawn from it), its storage 7 x 5 (one baby and five jars of baby food). The Crib (`31-RepopulateTheWasteland.mod`) is the look `Structures/crib.glb`
  (block 4, `900400-RepopulateTheWasteland.mod`, 1.1 m tall) with the game Bed's build cost, taught by Family Planning; without the look it is
  the game Bed. The Bone Crib (`43-`, `Structures/crib-bone.glb`, block 5, 0.76 m tall), Hiver Crib (`44-`, `crib-hiver.glb`, block 6,
  0.69 m) and Skeleton Crib (`45-`, `crib-skeleton.glb`, block 7, 0.81 m) are the same crib in another look (`Ids.Cribs`), each about 1.16 m
  long as the Crib is: one build menu entry with four variants (`building group` Crib), and every crib rule (storage, Age up, the bars, Feed
  babies, the baby drawn on its mattress at that look's height) holds in each. Nobody sleeps in it: its work (`33-RepopulateTheWasteland.mod`, the game's General storage made a resource storage, function 2)
  gives it an inventory whose `limit inventory` is the Baby's three looks, so it takes one baby and nothing else (the grid is 3 x 3: the
  game takes the grid from `storage size` when the list has more than one item).
- The carrier is made at the Clothing Bench (`backpack crafts` of `2931-gamedata.base`) once Clothing Manufacture (`2932-gamedata.base`,
  `enable backpack`) is researched, from the bench's own fabric. It holds one baby and up to five jars of baby food (`Babies.CarrierFood`) and
  nothing else: the engine has no per-bag filter and a worn bag has one grid, so at each check anything else in a carrier a player character
  has (a second baby, a sixth jar, any other item) goes to their main grid, else their feet, with a notice (`Nursery.Extra`).
- Cradling (`Families/Cradling.cs`): a grown player character carrying a baby in their own inventory (not a Baby Carrier) who stands idle raises their
  arms, rocks the baby and lowers their arms once it leaves them: Kenshi Animations' `kr_cradling_in` (0.8 s), `kr_cradling_hold` (a loop)
  and `kr_cradling_out` (0.8 s), each played as a mod clip. The baby shows in their arms only while they rock it, as the engine's bone mesh
  of its look's held import (`<mesh>_held.mesh`, 0.43 m, `held` in `ItemModels/baby-*.json`) on `Bip01 L Forearm`, placed from the
  Blender scene of the clip. Any order, a fight, being carried or another clip ends it at once. Without the three clips (Kenshi Animations
  missing or older than 0.23.0) or for a body that can't play them, nobody cradles. Nothing of it is saved.
- A worn Baby Carrier with a baby in it shows that baby's own look in the basket (`Families/CarrierBaby.cs`): the same held import as a bone
  mesh on `Bip01 Spine2`, seated where the carrier's Blender file seats its baby (one fit for men and women: the carrier is bound to that bone
  alone). An empty carrier shows none. Display only, found at each check.
- Where a baby may be (`Families/BabyPlaces.cs`): a character's own inventory (the main grid), a Baby Carrier, or a crib. The engine lets a mod
  refuse a move only into its own containers, so at each check a baby anywhere else is taken out with a notice that says why, where it went and
  to use a Baby Carrier or a crib instead (`BabyPlaces.HeldNotice`, `LaidNotice`): from a character's other bag into
  their main grid, else their empty worn carrier, else their feet; from a container, a building's storage that is no crib or a bag lying on the
  ground, onto the ground beside it. The ground stays the last resort, so nothing is lost. The game's own stashing, ditching and hauling never
  pick a storage but a crib for a baby (`BabyStores`, the engine's storage filter). A birth puts the baby in an empty worn carrier, else the
  main grid, else the ground.
- A baby in a character's own inventory costs them 10 melee attack and 10 melee defence (status effect Baby in arms, `BabyPlaces.InArms`,
  however many babies); one in a carrier costs nothing.
- A baby has no character until it is aged up: it is an entry in the family book (parents, birth time, the birth parent's race) and a Baby
  item whose mod tag is `rtw.baby:<key>`, carried anywhere in a player character's inventory or lying on the ground. The tooltip names the
  parents and the days until the baby is ready to age up. A baby in a crib is the Baby item in the crib's inventory.
- Games saved before 0.31.0 have the carrier itself tagged as the baby: at the next check its tag is cleared and the baby becomes a Baby item,
  in the emptied carrier when it is worn (else as at a birth), or on the ground beside a carrier lying there.
- Ready to age up after 4 game days (setting "Baby in the carrier (days)"), carried or in a crib, with a notice. Time spent hungry does not
  count (Baby food).
- The baby goes in and out of a crib through the crib's inventory window, as with any storage, ready or not; the game's haulers may also
  bring a baby lying on the ground to a crib. A character puts a baby it carries into a crib on its own (stashing, with Jobs on) only once
  every baby it carries is ready to age up. A finished crib with a baby has one right-click row, **Age up the baby** (greyed with the days
  left until ready): the character walks to the crib first (within 4 m) and the row is done on arrival; a walk not finished in 5 game
  minutes is dropped.
- A crib with a baby shows bars under its Condition: whose baby it is, the race it will grow up as, its age in days and whether it is ready
  to age up (both filling as it gets ready), each text in the bar's name. The baby is drawn lying on the crib's mattress (the mesh of the
  Baby item in that crib), except in a crib on a floor above the one the interior view shows.
- A crib taken down drops its baby on the ground where it stood, as the game drops any building's storage.
- Games saved before 0.35.0 kept a baby in a crib as the book's entry alone: at the next check it becomes a Baby item in that crib's
  inventory, or on the ground where the crib stood when it is gone, with a notice.
- Age up: the child stands up beside the crib in the squad of the character who chose the row, of the baby's race, from the race's child
  record. It takes the first open ground in `Babies.SpotsAround`: in front of the crib (its +Z, then its back), further out in front, rings all
  round at 2, 4 and 6 m, then where that character stands. With no room in the squad, or no open ground, it stays in the crib with a notice
  saying which. Then growing up starts.
- The crib has two interaction points (use nodes, `Babies.CribNodes`), one in front of each long side; a carer sent to it walks to the nearer.

## Babies on the ground

`Families/GroundBabies.cs`, run at each family check; the numbers are its constants.

- A baby has 100 health. A predator near a baby lying on the ground goes to it, and one within 3 m eats it for 10 health a game second, so
  a baby is gone in about 10 seconds: its item leaves the ground and its entry the book. Nothing graphic is shown.
- A predator is a conscious animal that is not the player's and either eats bodies (its look has a `mouth` point) or belongs to a faction
  hostile to the player. It notices a baby within 50 m and is sent to it with a move order, again every 5 game seconds while it is on its way.
- A baby the mod itself lays on the ground (a birth with no room to carry it, one taken out of where it may not be, an old save's baby with
  its crib gone) is safe for 1 game hour. One the player drops is not.
- A baby in a crib, or one that eats a jar of baby food, is back at full health.
- Three warnings go up, each once while the danger lasts: a wild animal is near the baby, it is eating the baby, the baby has been devoured.
  Each is a notice and a big red line across the upper screen for 5 s, fading over 1 s (`Ui/DangerBanner.cs`, a mod window in the game's
  banner font that takes no clicks).

## Baby food

- `Families/BabyFood.cs`, `Families/FeedJob.cs`, `Records/FoodRecords.cs`. A jar of baby food for each base: Greenfruit
  (`36-RepopulateTheWasteland.mod`), Riceweed (`37-`), Cactus (`38-`), Wheatstraw (`39-`) and Dried Meat (`40-`), never raw meat. Each is
  2 x 2 in an inventory, holds 40 portions (its charges) and has no item function, so no grown character or animal eats it; its picture is
  `items/icons/rtw_baby_food.png`, on the ground it looks like its base. One of its base cooks one jar in 1 game hour (the game reads an
  item's production time as whole hours); a bench holds 5 of each finished.
- Cooked at the RTW Cooking Fire (`41-`, the game Campfire `16848-nodes_otto1.mod` with a crafting work `42-` listing the jars and then every
  food of the kitchens below that the data has, free, taught by Family Planning), and at the game Cooking Stove (`item crafts` of
  `43954-rebirth.mod`) and Universal Wasteland Expansion's
  `5065306-Universal Wasteland Expansion.mod` and `2758416-Farming Crops Enhanced.mod` when loaded. Family Planning teaches the jars (and the fire).
- A baby eats 30 portions a game day: one portion keeps it fed 0.8 game hours, and its belly holds 8 game hours, so it eats a meal at a time
  as its belly empties, an open jar before a full one, an empty jar gone. While its belly is empty it is hungry: a notice says so once, the
  crib's bar and the Baby's tooltip show "hungry, not growing", and that time does not count toward being ready to age up
  (`Baby.GrowsFrom`).
- A carried baby (its item anywhere in a player character's inventory or bags) eats from that inventory, then from each squad mate's within
  20 m (the game's own reach for sharing food, `FeedSystem.ShareReach`). A baby in a crib eats from whoever of the player's characters stands
  at it (within the crib's reach). A baby on the ground does not eat.
- **Feed babies** (job type 5600, the crib's right-click row **Work as: Feed babies**): once the crib's baby has eaten half its belly, the
  worker takes a jar from the nearest store of the crib's outpost (within 125 m of a crib in none) when they carry none, walks to the crib
  and feeds the baby. A stop counts as reached within its reach on its floor (1.5 m up or down, the engine's reach of a
  machine in a building) while the worker is still walking: a store's centre lies inside its mesh.
- A worker with Feed babies among their jobs keeps the baby food they carry: the game's carry-off of carried goods (Ditch all resources)
  leaves it with them (`Families/JarKeeper.cs`, the engine's ditch item filter, made by reflection), so an opened jar feeds the next meal
  instead of going back to the store. Needs Meitou 0.54.0; on older games the jar goes back as before.
- Babies of games saved before 0.40.0 start with a full belly.

## Standing up

- When a child stands up (at an age up, or at the birth without the carrier):
- Skills: 20% of each parent's stored level (a parent gone counts 0). Athletics is never inherited: it starts at 0, so the first steps
  last until they run out or the child earns Athletics 10.
- Looks (`Families/Inheritance.cs`): the child favours one parent, rolled evenly. Half its sliders and colours (picked per child) sit 80% of
  the way toward that parent, the rest between 40% and 60%; the one parent's value where only one has it. Hair hue blends the short way round
  the colour wheel. Head and hair style are the favoured parent's, else the other's, when the engine's look check keeps them for the child's
  race and sex (an unset one is passed over); else the child's own roll. A child has no beard while it grows (each growth step clears one);
  grown, it may be given one in the editor. Applied as the editor would, so the race's limits hold.
- The child stands up with a random name from the game's name lists for its sex, as a named recruit gets. A growing child from an older
  save still bearing its child record's name ("Shek child") gets one at the next check. Without the lists, a grown child still bearing that
  name takes its race's name ("Shek"). A name the player gave stays.
- A pop-up, **A child stands up**, shows the child's name in a box to keep or change (**Done** renames it, a rename only; **Later** keeps the
  random name). It does not open the character editor: the editor knows only grown bodies. When the child has grown up, a pop-up
  **<name> has grown up** offers **Edit looks**, which opens the character editor on it, now within the grown limits (`Ui/FamilyUi.cs`).
- Its body-part health starts at 50% of an adult's (setting "Newborn health") and rises to full while it grows. Each check lowers the
  maximum through the part filter and scales each part's health with it (`Growing.FleshAfter`), so a part keeps its share of the maximum and
  a wound stays a wound; after a load each part is first held to its maximum.

## Postpartum

- The birth parent has the Postpartum effect (`rtw.postpartum`, Bad) for 24 game hours after the birth (setting "Postpartum (hours)"; 0: none),
  counted from the birth in the family book (a baby's birth, or a child's delivery time, kept apart from its age up), so it needs no save
  data of its own (`Families/Postpartum.cs`).
- Speed: a fifth of the top speed. Out of a fight a speed cap (`SpeedCaps`, key `repopulate.the.wasteland.postpartum`) holds walks at 0.2 of the
  character's top speed, set again each check; in a fight the effect multiplies the race's combat move speed by 0.2.
- Work: half speed at machines (production, crafting, research, farming), building, repairing doors and dismantling. The engine has no work
  speed for mods, so Harmony prefixes on `ProductionSystem.WorkStep` and `ConstructionSystem.BuildStep`/`DoorStep`/`DismantleStep` halve the
  frame they are handed (`Families/PostpartumWork.cs`); a game without one logs it and that work goes at the usual speed.
- Fights: half the attack, block and reload rate (`ICombatSpeedFilter`); a bolt's flight is unchanged.
- A bathhouse soak or massage clears every Bad effect; the family check puts Postpartum back with the hours left unless the setting "Baths clear
  postpartum" (off) allows it.

## Growing up

- 30 days (setting) from standing up. The child stands up with a toddler's body and face (`Families/ToddlerBody.cs`; decided: variant 5e
  of the child look experiments) and grows each of its sliders evenly to its blended adult look in twentieths: Height 55, Leg length 88,
  Frame 72, Shoulders 68, Arm bulk 92, Legs bulk 98, Stomach 118, Waist 105, Hands 70, Feet 70, Neck length 70, Head size 120, Chest 80,
  Hips 92, Breast size 40, Breast height 100, Breast spacing 100 (100 neutral; the bust sliders only on a look that has them; a bust of 0
  squeezes the breast bones flat and draws a point). Its face poses start moved from the adult's: big_eyes +0.9, long_nose -0.9,
  tiltup_nose +0.6, high_nose -0.45, wide_cheeks +0.75, narrow_jaw +0.75. Its horn length sliders (a Shek's top, bottom and body length, the editor's `bone_horns_*_short` poses) start at the end of the race's editor
  limits with the shortest horns and grow to the adult's. Look bulges of its own on `Bip01 Head` (`Families/ChildHead.cs`,
  a layer apart from the belly's, Meitou 0.34+) give high round cheeks, a fuller forehead and a smaller chin and jaw, at full strength for a
  toddler and none once grown, in 20 steps; they are not saved and are set again at every check. A child growing from the older Chubby
  body moves onto this one at its next check, keeping the adult look it grows to. Muscle drawn from stats is the engine's and still shows.
  Colours are the adult look's from the start. Head and hair are too, unless the head has paint, a tattoo, makeup or scars in its
  texture or the hair is longer than short (`Families/ChildLooks.cs`, lists in `Families/ChildLookData/`: 368 painted heads of the base game
  and common face mods, 63 short and shaved styles, judged from each texture and how far each hair mesh reaches below the head). Then it shows
  a plain head or short style its race offers its sex, picked by a roll of its own (no short style: none), and gets what it inherited back
  once grown (saved, layout 8). A child of an older save is changed at its next growth step. Several are below the races' editor limits, so while it grows the look is
  built past them through the engine's internal look builder (`CharacterAssembly.ApplyLook`, found by reflection); on an engine without it,
  or once grown, it is an edit within the limits. The character editor knows only the grown limits, so it shows a growing child at full
  size (Randomize and Reset too); the mod no longer opens it on a growing child, but a surgeon or the debug menu still can. At the first check after the edit is confirmed, the child is back at its size for how far it has grown
  (`Families/ToddlerEdits.cs`). Each growing slider the player moved becomes the look it grows up to, and a slider left as the editor showed it
  keeps its grown target. Size never makes a character grown: only its growing up does. A child that stood up before 0.36.0 keeps growing only in height, from its race's least.
- Until grown: +50% experience in every skill while a living parent stands within 400 m; it can't pair.
- Another mod may register a character as a growing child of a given age, set the age of one born here, or register a whole family tree with
  relatives who are not in the world (docs/depending-on-repopulate-the-wasteland.md "Children from other mods"). Such a child follows every rule
  here from that age, except that its look is never changed unless it was born here, and its parents' births give no postpartum.
- Until grown it has the Toddler effect (`rtw.toddler`, plain) and works at 20% of the usual speed (setting "Toddler work speed (%)") at machines,
  building, repairing doors and dismantling, through the postpartum prefixes (`Families/PostpartumWork.cs`; with Postpartum too, both apply).
- First steps (`Families/Toddler.cs`), counted from standing up, with the First steps effect (`rtw.first.steps`, plain) while either lasts:
  - Speed: a speed cap (key `repopulate.the.wasteland.first.steps`) starting at 3 of the game's mph and rising evenly to the child's own top
    speed over 5 game days (setting "Walking up to speed (days)"; 0: none); never above its own top speed. "Its own" is the running value its
    race's record and its Athletics give (unhurt, fed, unladen). The engine's speed caps hold only out of a fight, so the same cap is also put on
    its race's running speed range (character modifier, same key, `BodyNumber.RunSpeed` Cap), which holds its top speed running at a foe too
    and shows in the stats panel once the engine recomputes it.
  - Stumbles: every 10 to 30 seconds while it walks on its own feet (not in a bed, cage or seat, carried or trading blows; running at a foe
    counts as walking, near it (`CombatRunning`) or on a path chase from afar (`Steer.ChaseTarget`)), for 2 game days (setting "First steps (days)"; 0: none) or until its Athletics reaches 10, whichever comes first. A
    stumble is the engine's hit reaction from behind (`CombatSystem.StumbleChooser`, side 1), which throws the body forwards: a big one for a
    leg ("back blow low", about 2 m forwards), else a light one for any part ("back blow light"), from a part rolled per stumble; played as a
    mod clip for its length while the cap stops it, and in a fight a fixed speed of 0.01 (`SpeedOverride`, given back after; the engine plays a
    held clip only on a character standing still, and its speed caps do not hold in a fight). The front reactions knock the body backwards, so they are not used.
    A stumble due while it stands still waits until it walks. The stumble clock is not saved: a load rolls it again.

## Settings

Guide (opens the guide), Conception, Skeletons and Hive can have children, pregnancy length, baby in the carrier, growing up, toddler work speed, first steps, walking up to speed, chance per night, any bed in the same building (off), wait after a birth, pregnancy penalties, newborn health, labor, postpartum hours,
baths clear postpartum, bond days to court, pair at any bond level (off), daily bond chance, together distance, bond talk, talking distance, hours between chats, chats a day before pairing, Family planning window size (`Families/FamilySettings.cs`).
"Races" opens the board's Races tab in a game (Races above).
"Couple animations" opens the board's Animations tab in a game: every registered couple animation with the mod it comes from (its
`Source`, else the registering assembly's title, else its sire clip record's mod file) and buttons to turn it on or off and to swap its
parts. Text too long for its cell is cut with "..."; hovering any cell of a row shows the whole name, the mod, the id and each part's clip. The choices are
kept in the hidden setting `AnimationChoices` (`off=id,id;swap=id;fon=id>building;foff=id>building`, `Families/CoupleAnimations.cs`
`AnimationChoices`; furniture picks: "Furniture for each animation" above). An animation that is
off is never picked for any couple.
A swapped pair gives its sire clip to the partner who births and its birth clip to the one who sires, its placement's clips too.

## Debug rows

F10 rows for testing (`Families/DebugRows.cs`). Each acts on the selected characters and posts what happened.

| Row | Does |
| --- | --- |
| Families: couples and pregnancies | lists couples, pregnancies and growing children |
| Families: bed clothes | lists each bed's clothes and switch and who is changed into which bed, as of the last check |
| Families: make pregnant | starts a pregnancy for the selected character's couple now: no bed, chance, trying or wait after a birth; who carries follows the usual rules (roles, race, kin, children) |
| Families: new night now | gives the selected character's couple today's chance again: they roll at the next check in bed (the engine's time of day row only sets the hour, never a new day) |
| Families: advance pregnancy (days) | moves the pregnancy of the selected character or their partner on by the field's days (empty: 1); due ones give birth at the next check |
| Families: give birth now | makes that pregnancy due: labor starts at the next check, then the birth |
| Families: baby ready for a crib | the selected character's babies (as either parent) are ready for a crib now |
| Families: grow child (days) | moves a selected growing child on by the field's days (empty: 1) |
| Families: end wait after birth | the selected character's couple can conceive again |
| Families: show full belly (test) | shows a full-term belly on the selected character to check the engine draws it; a pregnancy sets its own size again at the next check |
| Bonds: add points (points name) | adds the points as bond days between the selected character and the first squadmate by squad order with that name ("3 Ana" or "Ana 3"; negative takes away), posting a new level as usual |
| Bonds: tee up (trigger name) | arms the selected character and the named squadmate (as above) for one trigger: `fight`, `first aid`, `training`, `sleep` (or `rest`), `town`, `bath`, `meal` or `any` ("fight Ana" or "Ana first aid"), or `close` for a couple. The next time it really happens between them they get its bond day whatever the pace, then talk as soon as both are near and calm: a couple's next beat if its trigger matches (fight: Fight, first aid: Downed, sleep: Bed, town: Town), without waiting for its arc day, else small talk or a race exchange that suits their level, skipping the hours between chats, the day's counts and encouragement's held slots. Nothing fakes the trigger. `close` readies the close remark instead: at the couple's next Together moment one of them remarks on the other courting someone, skipping the daily chance and counting as that partner's remark for the next full day; it waits while neither courts anyone. The row's answer names whom a partner courts (or says it waits), and the log says why a teed-up remark still waits (`close remark ... waits:`) each time the reason changes, and every remark said, teed up or by the day's chance, logs its speaker, its third and the game day and hour (`close remark ...: said by`). Not saved (`Bonds/BondTeeUp.cs`) |
| Bonds: clear tee-ups | forgets every tee-up, fired or not |

## Languages

The mod shows its text in every language Kenshi ships (de_DE, es_ES, fr_FR, it_IT, ja_JP, ko_KR, pt_BR, ru_RU, zh_CN;
[GutenStructure docs/translations.md](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/translations.md)):
`RepopulateTheWasteland/Locale/<code>.json` maps each English menu, setting, notice and record text to its translation (`ModText`), checked
by the shared `ModTextTests`. Notices and the staging notes the board shows are made on the host, in its language. Translations have no
dashes or semicolons.

The bond talk has its own catalogues, `RepopulateTheWasteland/Bonds/Locale/<code>.json` (English line to translation, `Bonds/BondText.cs`);
a line without one is said in English. After writing or changing lines, fill them with Claude's Message Batches API (Python 3.10+,
`pip install anthropic`, signed in with `ant auth login` or with `ANTHROPIC_API_KEY` set):

```powershell
python tools\translate-bond-lines.py estimate
python tools\translate-bond-lines.py run
```

`estimate` counts the lines each language lacks and a rough cost; `run` sends only those, waits for the batch (usually under an hour) and
writes the files, dropping translations of lines the mod no longer has. If `run` is stopped while it waits, `collect` finishes that batch.
Then commit the files. `BondTextTests` checks every key is a shipped line and no translation has a dash or semicolon.

## Saving

Couples (with their animation choices), pregnancies, babies (with their crib), children, waits and overrides save with the game in the mod's own
save data (`FamilyBook`, version 9 with each baby's health and the hour it is safe on the ground until; version 7 added each baby's food and time hungry; version 6 added what other mods registered: each line's mod and held age, and the names and keys of relatives not in the world; versions 1 to 6 read); bonds, what
each pair has said and each character's arcs and last paced bond day in the bond system's (`BondBook`, version 6 with since when each side has waited to remark; version 5 with the game hour of each couple's last remarks; version 4 kept their days, read as the day's start; version 3 added the encouraged pairs; versions 1 to 4 read). Each character's hidden lineage branches and each person's picked first title save in the lineage system's (`LineageSystem`, version 1). Fights under way, walks to a crib, Feed babies errands and the talk's timers are not
saved. The status effects save with the character and are put right on load.

## What's new

Once a world runs, when the mod is newer than the version the player last saw, the shared What's new window (GutenStructure
docs/whats-new.md) lists each release since from `RepopulateTheWasteland/changes.json` (newest first). Its X, Esc or a click outside it closes it and keeps
the version in the hidden setting `SeenVersion`. Each player-facing version bump adds an entry at the top. The guide (Guide above) waits for it.
