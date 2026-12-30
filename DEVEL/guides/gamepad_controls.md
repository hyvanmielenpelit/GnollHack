# Gamepad Controls

GnollHack's native gamepad controls are built for the **Steam Deck**: the Avalonia Linux
build, launched through Steam. They also work with an **Xbox controller** in the WinUI 3
build, on desktop Linux and in the Avalonia Windows build, which is for development, and with any controller
macOS supports in the Avalonia macOS build. They also work with a USB or Bluetooth controller in
the Android build, and with any controller iOS supports in the iOS build.

Contents:

- [Control scheme](#control-scheme)
- [Steam Input](#steam-input)
- [The GnollHack Steam Input layout](#the-gnollhack-steam-input-layout)
- [Eligibility and environment variables](#eligibility-and-environment-variables)
- [Diagnostics](#diagnostics)
- [Development](#development)

## Control Scheme

Button names follow the Steam Deck. On an Xbox controller L1/R1 are LB/RB, L2/R2 are LT/RT,
View is Back and Menu is Start. The on-screen hints draw the glyphs of the controller in use
(Steam Deck, Xbox, PlayStation or Nintendo), which Steam's `SteamVirtualGamepadInfo` file names.

A long press is 0.5 s. The D-pad, L1/R1 and stick directions repeat while held (0.4 s, then
every 0.09 s) where they navigate.

**Pages outside the game.** The main menu and the About, Reset, Import/Export, Vault and Version
pages work like the game menu: the D-pad or left stick moves a focus highlight over the buttons, A
presses the focused button and B goes back (on the main menu B does nothing; its in-page popups
take A and B as well). The main menu starts on Play Game, and the Reset page starts on Close.
On the main menu the focus also reaches the Classic, Casual and Wizard Mode switches, between
Exit and Play Game, and a popup's "do not show again" check box: their row is tinted while
focused, and A flips them as a tap does. A centered line above the switches says what the focused
switch does. Right on a mode switch or Play Game goes to Exit, and
Left on the buttons from Reset to Exit goes to Classic Mode. The main menu's shortcuts are X Play Game, Y About, Menu Settings and View Vault, each when its
button is available. On most pages, L2/R2 go to the first and last entry of the scrolling list
(or of the page when it has none). The game menu has no L2/R2, and on Top Scores and Replays the
list is one stop, so they go to the list and to the last button.

On pages with a scrolling list, the right stick scrolls it, faster the further it is pushed; Top
Scores and Replays, whose list moves by selection instead, and the game menu have no right stick.
When the list has been scrolled so that the focus is out of view (by the right stick, touch or the
mouse), Up/Down and the press that brings the focus back put it on the topmost visible entry
instead of scrolling back to it; with no focus, Up/Down do the same.
A picker's own dropdown list, opened with the mouse or a tap, closes at the next controller press,
which only focuses its picker.
The other pages work the same way, with these additions:

- **Settings:** the focus walks the rows in order, and the focused row is tinted. A flips a
  switch or edits a text field. On a picker, what A does depends on its list. A picker
  of commands (R2 and L2 Action, the back grips, the Quick slots, Bar Commands) opens a radial of
  its commands: eight per page, opening on the page with the current command, whose hub names it,
  with L1/R1 changing the page, a stick or the D-pad selecting, A setting and B closing. A plain
  list of two or more opens a scrolling list popup, at most eight and a half rows tall, with the
  current value in green and marked with a dot: Up/Down or the left stick walk it, the right stick
  scrolls, L1/R1 page, L2/R2 go to the ends, A sets and B closes. A tap or click on a row sets it,
  and one outside the list closes it. Left/Right step a
  picker or a volume slider (5 %, held to repeat), or move between two buttons in one row. L1/R1
  jump to the previous/next section. X shows the row's explanation, as tapping its label does.
  B saves and closes, as Escape does; if a field is invalid, the focus goes to its row. While the
  controller is the active input, the Close button is hidden and a hint strip in its place names A Select,
  X Description, B Close, L1/R1 Section and L2/R2 Top/Bottom; it hides while a list, radial, popup or
  dialog with its own controls is open.
- **Library, Oracle, Music, Snapshots, Achievements, Save Transfer:** the focus moves over the
  rows and the buttons below them; A opens a row.
- **Top Scores and Replays:** Up/Down move the list's selection, and A opens the dumplog or plays
  the replay; past the list's ends the focus moves on to the buttons. Replays in multiple
  selection mode leave the list to touch.
- **Text viewer:** the sticks and D-pad Up/Down scroll the text, L1/R1 page, and L2/R2 go to its
  start and end. The HTML view has only its buttons.
- **Wiki and other web pages:** the controller moves between the page's links; see
  [In-App Browser (Wiki)](#in-app-browser-wiki).
- **Name page:** the focus starts on the name field. Y puts a premade name in the field, Adventurer the first time.
  L2/R2 step through the premade names (Adventurer, Wanderer, Explorer, Seeker, Wayfarer, Delver, Stranger, Pilgrim,
  wrapping) and keep the number; L1/R1 lower or raise a number after the name, from none to 99, and repeat when held.
  Each of them moves the focus to OK, so A then starts the game; no keyboard is needed, in Desktop Mode either. If the
  field already holds a premade name, the buttons continue from it; any other text is replaced only when one of them
  is pressed, and an open on-screen keyboard is closed. A hint strip at the bottom of the page, above the border,
  names these buttons while the controller is in use. A name that already has a save asks Overwrite Existing Character?, as a typed one does.

**Text fields and the Steam keyboard.** When Steam started the game in Game Mode, on a Steam Deck
or in Steam's gamescope session on another Linux device, A on a text field focuses it and opens Steam's on-screen keyboard, placed away from the field; the keyboard's Enter closes
it and confirms, and B ends the edit. A getline prompt (engrave, name) opens the keyboard
as soon as it appears, and Y reopens it. A wish prompt does not open it: there X is **Suggest**, which
opens a menu of item kinds for the game to choose from, with Type the wish, Random item and No item at
its end; B in that menu returns to the prompt. B at the prompt cancels the wish, which grants a random
item, and Y opens the keyboard. Typing on it keeps controller mode: a key that arrives
while the keyboard is shown does not end it. In Desktop Mode, in a game Steam did not start, or with
`GNOLLHACK_STEAM_KEYBOARD=off`, A only focuses the field; Steam + X opens the keyboard by hand. The name
page does not open the keyboard by itself: A on the field opens it, and Y, L2/R2 and L1/R1 fill in a
premade name without it. `GNOLLHACK_STEAM_KEYBOARD=on`
allows it on any Linux session, and `GNOLLHACK_STEAM_KEYBOARD_LAUNCH` (`xdg-open`, the default,
`steam` or `launcher`) picks how the `steam://open/keyboard` link is opened. On Android, A on a
text field focuses it and opens the Android keyboard, a getline prompt other than a wish opens it as
soon as it appears, and Y reopens it; typing on it keeps controller mode, and with a hardware keyboard
connected it does not open. iOS does the same with its own keyboard. Windows has no on-screen
keyboard here. Where none is available, text is typed on a physical keyboard: A only focuses a
page's field, and in a getline prompt A is OK and submits what has been typed.

Pages that keep the keyboard adapter (the tombstone, and the developer-only editor and performance
suite) receive A as Enter, B as Escape, directions as arrow keys and L1/R1 as Page Up and Page
Down, but act only on the keys they handle: the tombstone on A or B (either dismisses it), and the
editor and the performance suite on B, which closes them.

**Message boxes.** Every page shows its message boxes (errors, confirmations such as Confirm
Deletion) as an in-page popup, which takes the controller: Left/Right move between its buttons,
A presses the focused one, and B is Cancel, or OK when there is no Cancel. On the main menu they
appear in its alert overlay.

### On the Map

Both shoulder buttons are **hold modifiers** on the map, each for the controls the other hand
uses: **L1** changes the right-side controls (A, B, X, Y, R2, Menu) and **R1** the left-side
controls (D-pad, left stick, L3, View). Neither does anything on its own. A layer is sampled when
the other button is pressed. The hint strip shows the layer while a modifier is held, with the
held modifier's badge and its outlined up arrow (see Hint badges) in gold. Holding one shoulder,
pressing the other and releasing either with nothing pressed in between opens a Quick radial: **L1
then R1** opens Right Quick and **R1 then L1** Left Quick. Any other press while both are held, such as
Y for Rest, cancels that; L2, R2 and the back grips do nothing then and do not cancel it.

| Control | Alone | L1 held | R1 held | L1 + R1 held |
|---------|-------|---------|---------|--------------|
| A | **Context command**: runs it when there is exactly one, opens the Actions radial when there are several, and opens it on its commands when there is none | Open the **commands radial** | -- | Open the Actions radial on its **context page**, running nothing |
| B | **Search**; first closes an overlay, and interrupts running and other occupations instead | Search 20 times | -- | -- |
| X | Pick up | Pick and Stash | -- | -- |
| Y | **Repeat** | Wait | -- | Rest |
| R2 | R2's **command** (default By Role: Cast Quick, Polearm or Fire) | **L1 + R2 Action** (default **Cast**, the spell list, shown as the Spells radial) | -- | -- |
| L2 | L2's **command** (default Kick) | -- | **R1 + L2 Action** (default **Throw**) | -- |
| R1 | Modifier | **Right Quick** radial, on release | | |
| L1 | Modifier | | **Left Quick** radial, on release | |
| Menu | Open the game menu (Menu again closes it) | Abilities | -- | -- |
| View | Inventory | -- | Equipment (the equipment screen, as the Equipment button opens) | -- |
| D-pad | Walk one step per press, repeating while held; two directions together walk diagonally | -- | **Zoom**: Up/Down zoom in and out, one step per press and then continuously while held, Left toggles the minimap, Right returns to normal zoom | -- |
| Left stick | Walk (8-way); with **Aim and Confirm**, aim, and A moves | -- | Run in that direction; with Aim and Confirm, aim, and A runs | -- |
| Right stick | Pan the map | Start a **far look** (see Far look) | | |
| L3 (also the left trackpad's click) | **Run**: the next direction, on the left stick or the D-pad, runs as the keyboard's `G` prefix does | -- | Center the map on the hero | -- |
| R3 | Open the Toggles radial | | | |
| L4, L5, R4, R5 (back grips) | Configurable; None by default | -- | -- | -- |
The grips are set in **Settings, Controller**. Their pickers appear only when the controller
has grips, and they work only with the GnollHack Steam Input layout or another layout that binds
them to the same keys (see below); with any other layout they do nothing or act as whatever button
they are bound to, which the game cannot detect. A grip pressed while L1 or R1 is held does nothing, as
if not pressed, so that an accidental squeeze costs nothing. In the Directional style the same holds
under B. X held leaves the grips working, so that a turn and a command need no release between them.

**Trigger commands.** R2 Action and L2 Action in **Settings, Controller** take any command the bar
buttons can hold, None, or By Role, by default By Role and Kick. By Role runs Cast Quick for Healers,
Monks, Priests and Wizards (Cast while no quick spell is set), Polearm for Knights, and Fire for the
others, from the role the game reports at its start (GUI_CMD_REPORT_ROLE_CLICK_COMMAND). They suit a
command that asks for a direction. L1 + R2 Action and R1 + L2 Action are each trigger's **secondary
command**, run with that side's own modifier held; they take the same choices, by default Cast and
Throw. Their By Role runs Cast for Healers, Monks, Priests and Wizards and Throw for the others. A
trigger's label on the hint strip names the quick spell when its command is Cast Quick (`Cast Minor
Healing`), and while R2 is Cast Quick the strip also shows L1 + R2's command.

**Quick radials.** Holding L1 and pressing R1 opens the gold **Right Quick** radial, and holding R1
and pressing L1 the gold **Left Quick** radial, when a shoulder is released (see the shoulder
paragraph above). They run the chosen action at once, with the direction radial if it asks for a
direction in the Traditional style; in the Directional style its prompt gets the facing. Pressing the second
shoulder again closes them. Their eight slots are set in **Settings, Quick Radials** (any command the
bar buttons can hold, or None). The section sits between Controller and Bar Commands,
after Behavior. The page shows Bar Commands with Use Controller off, without a controller backend, or
with Hide Command Bar off.

| Radial | Defaults, slots 1-8 |
|---|---|
| Right Quick | 2-Weapon, Swap, Chat, Throw, Cast, Cast Quick, Zap, Zap Quick |
| Left Quick | Apply, Drop Items, Drop Types, Pray, Yell, Engrave, Pick-axe, Polearm |

**Aim and Confirm.** With **Settings, Controller, Aim and Confirm** on, the left stick only aims: a gold
chevron on the edge of the hero's square points at the square next to it in that direction, a hostile
monster in view there is tinted red, and nothing moves. The square itself is never tinted. A moves there, and holding A keeps walking at the stick's repeat rate; a new aim waits the first
repeat delay. R1 + A, or L3 and then A, runs once. Releasing the stick ends the aim and a held A, and
with the stick centered A is the context button as usual. The D-pad and position and direction prompts
are unchanged. The chevron is orange while the hero is confused and red while stunned, as the facing marker is.

**Play Style.** **Settings, Controller, Play Style** is **Directional**, the default, a layout in the
manner of console roguelikes such as Shiren the Wanderer: the hero faces a direction, and A acts on
the square in front; or **Traditional**, the layout above. Aim and Confirm belongs to the Traditional style,
and its row is hidden while Directional is chosen, as the row of Grid While Turning is while Traditional is.
The Directional style changes the unmodified buttons, R1, View under L1, and A, B, X and Y under L1 and under L1 + R1;
everything it does not name works as in the table above.
In the code the styles are `GHGamepadControlStyle.Facing` (Directional) and
`GHGamepadControlStyle.Standard` (Traditional), and the setting is stored as `GamepadControlStyle`.

| Control | Directional style |
|---------|--------------|
| A | **Engage** the faced square: chat with a peaceful creature or pet seen there, otherwise attack it. While the hero is confused, stunned or hallucinating it always attacks. It acts at once and does not wait for B, so B + A and B + Y need B first |
| B held + A | **Wait** one turn. Held, it keeps waiting at the walk repeat rate |
| B held + Y | **Message history** on or off, as More Messages in the Toggles radial. B alone also closes it, and A, Y and the buttons of the next row then do nothing until B is released |
| B held + L1, L2, R2, L3 or a back grip | Nothing, as if not pressed; L1 and L3 still act while X is held too |
| Left stick or D-pad toward a creature you know is there, or a remembered unseen one | **Turns to face it**, at no cost, and stops until the stick is let go or the D-pad pressed again. A pet swaps places as usual. A peaceful creature is displaced by the next push. A hostile monster stops every push: only A attacks |
| B | Tap: **Inventory**. Hold with a direction: **run**. It first closes an overlay, and interrupts a busy game instead; a press that interrupted is no tap |
| R1 + B | Tap: **Equipment** (the equipment screen). Hold with a direction: **run** diagonally. R1 counts as it was when B went down |
| X | Hold: **turn in place**, at no cost, with the map's grid shown. Tap: the **context command**, for the hero's own square and the faced one: runs the only one, opens the Actions radial for several or for Untrap alone, and opens it on its commands when there is none |
| X held + left stick | Face a compass direction; with R1 also held, only the four diagonals |
| X held + D-pad | Face the D-pad's **compass direction**, two held together their diagonal; each press faces the directions pressed under X, and a release turns nothing |
| X held + R1 + D-pad Left, Right | **Rotate** the facing one place back or forward through north, clockwise to northwest, yourself, up, down, and around; a held button repeats |
| X held + R1 + D-pad Up, Down | Face **upward**, face **downward** |
| X held + L1 | Face the **next creature** beside you: the hostile ones clockwise from north, then the peaceful ones and pets clockwise from north, then around. L1 is then neither the L1 layer nor a Fire tap |
| X held + L3, or X held + R1 + L1 | Face **yourself** |
| X held + View | Show or hide the **facing line**; off by default, and remembered |
| View | Tap: **minimap** on or off |
| R1 + View | **Alternative zoom** on or off |
| L1 + View | Nothing |
| Y | **Pick up**, at once |
| L1 + Y | **Pick and Stash** |
| L1 + X | **Repeat** |
| L1 + R1 + X | **Rest** |
| L1 + R1 + Y | **Wait** one turn, as B held + A |
| L1 + A | The **commands radial**, as in the Traditional style |
| L1 + B | **Search**, as B alone in the Traditional style: it first closes an overlay, and interrupts a busy game instead |
| L1 + R1 + A | The Actions radial on its **context page**, as in the Traditional style |
| L1 + R1 + B | **Search 20**, as L1 + B in the Traditional style |
| L1 tap, under 0.2 s | **Fire** the way the hero faces |
| Any command that asks for a direction, from any button, trigger, radial or menu | Goes the way the hero faces, with no direction radial and no arrows |
| R1 + left stick or D-pad | **Diagonal lock**: only the four diagonals step. A stick push within 15 degrees of an axis, or one D-pad direction, does nothing. Four white arrows around the hero show the lock on the map |
| L1 + R1 + D-pad | **Zoom** and the minimap, moved from R1 + D-pad |
| R1 + A | Nothing |

A tap is a press released within the long-press time (0.5 s) during which nothing else was done; a
longer press that did nothing does nothing. L1's Fire tap has a shorter limit, 0.2 s, so that holding
L1 to look at its hints and letting go does not fire. A hold ends at its button's release in whatever context
that arrives, and a hold that a prompt or dialog interrupts is still a hold afterward.

- **The facing** is one of the eleven answers a direction prompt takes: the eight compass
  directions, yourself, up and down. It is the direction of the last step, run or attack the
  controller sent, or of the last turn with X. Yourself, up and down last until the hero next steps,
  runs, attacks or turns. A move by touch, travel, teleport or knockback leaves it as it was. It
  starts at south in each game.
- **Walking into a creature faces it**: a step or run of the stick or the D-pad toward a creature the
  hero knows is there sends nothing and turns the hero to face it, at no cost; the stick then walks
  again once it is let go, and a D-pad direction once it is pressed again. A pet is the exception and
  swaps places at once. A peaceful creature stops only the first push: the next push toward the same
  creature, by its `m_id`, goes ahead, and the game displaces it, or asks "Really attack?" for one it
  cannot displace. Any step, run or A forgets that creature. A hostile monster stops every push, and so
  does a remembered unseen `I`, so only A attacks them. The engine reports the squares around the hero
  before each command (see `GUI_CMD_REPORT_NEIGHBOR` below), so the step after any Force Fight, from the
  controller, touch or a key, goes ahead as in NetHack, and so does every step with an engine library
  older than this change, and every step while the hero hallucinates.
- **X held + L1 goes through the creatures** on the eight squares around the hero, at no cost, by the
  same report. Each X hold starts from the first in the order, and each further tap goes on from the
  creature faced then, or from the first when none is there. With no creature around, the facing stays.
  A remembered unseen `I` is skipped, since nothing may be there any more. While the hero hallucinates,
  every creature is in one clockwise order, which does not tell the hostile ones. A tap while the game is
  busy waits for it, and A or a command pressed after the tap waits for the turn.
- **Every direction prompt is answered with the facing**, from the L1 tap, a trigger, a radial or a
  menu alike, with no direction radial. The engine decides what the direction means for the command,
  as it does for a typed answer: a kick at yourself does nothing, and a missile fired upward comes
  down again. To act another way, turn first. The ordinary prompt and the direction radial appear
  only when the answer cannot reach the game, or when the controller is not the active input.
- **The context commands follow the facing.** The faced square adds Open and Close for a door, Untrap for a known
  trap that can be disarmed, Chat, and Mount. The engine lists the
  commands of all eight neighboring squares before each command, each with its direction in the style of
  `add_context_menu()` (`CONTEXT_MENU_STYLE_DIRECTIONAL_N` to `_NW`), and the GUI offers those of the faced square, so
  the engine never knows the facing. The Chat and Mount that find a creature on any neighboring square
  (`CONTEXT_MENU_STYLE_NEARBY`) are offered only when there is no facing: in the Traditional style and with touch,
  mouse or keyboard. `GHGamepadFacing.IsContextButtonOffered` has the rule, for X, the Actions radial and the
  context buttons on the map. Untrap never runs from the tap alone, because a failed attempt can set the trap off.
  While the facing answers a direction prompt, the map keeps the buttons it had, so that the prompt's own Upwards,
  Downwards and Self do not flash.
- **A engages only a compass direction**: while the hero faces itself, up or down, A does nothing,
  and the hint strip shows no A.
- **Repeat** (L1 + X) repeats the last command in the direction that command had, whatever the hero faces now.
- **A direction held when X is released** must be let go before it walks: the stick at its center,
  the D-pad by a new press. Releasing R1 walks on at once, by design.
- **L1 before X** is Repeat. X held first starts the turn hold, and L1 then faces the next creature.
  L1 before B is Search, and B held first makes L1 do nothing.
- **B held is a state of its own**: only the directions, A, Y, X, R1, R3, View and Menu act under it, so that a trigger
  or grip pressed by accident runs nothing. B must be let go before L2 or R2 works; a press before that is dropped.
- **A is the fight prefix** outside its chat: with a pick-axe or mattock wielded it digs at a wall or
  boulder, and at iron bars it hits them with the wielded weapon, which can break it. To attack a
  peaceful creature on purpose, use Force Fight and then the direction; the game asks "Really attack?".

**The facing marker** is shown in the Directional style while the controller is the active input, on the
map's command level. For a compass direction: a gold chevron on the edge of the hero's square,
pointing at the faced square; a tint on the creature on the faced square, showing what A does to it:
slightly green for a peaceful creature or pet in view, which A chats with, and red for a hostile
monster in view, or for any creature in view while the hero is confused or stunned, which A attacks;
and, while X is held with the line switched on (View while X is held; off by default and
remembered), a translucent line from the hero to the edge of the map. Facing yourself is a gold ring
around the hero's square with a small ring in its middle, and facing up or down the same large ring
with a double chevron in the middle of the square, pointing up or down, which the single chevron on
the edge for north or south cannot be taken for; these three have no tint, no line and no A Talk
label. The marker and its line are orange instead of gold while the hero is confused, when the game
replaces one direction in five with a random one, and red while the hero is stunned, also when confused
too, when it replaces every direction. Up and down are never replaced and stay gold. The square itself
is never tinted; in ASCII mode the tint is the background behind the
creature's letter. The tint breathes, easing from a trace that leaves the creature's own colors
visible to the full tint and back every 2.4 seconds, in ASCII mode too, and in Aim and Confirm. With
tiles, the chevron, the ring and the line slide with the hero's sprite while it moves from one square
to the next, as does Aim and Confirm's chevron, and the tint stays on the creature's sprite. While a
creature is tinted, its short name, as the game would call it, shows above its square (below it on
the map's top row), at the message window's size with its black outline, breathing with the tint from
white to red or green: "jackal", a pet's name, "invisible ogre" for one the hero sees invisible.
Long names wrap at spaces to 2.5 squares wide, growing upward from the line next to the square, or
downward below it on the top row; a longer word keeps a line of its own. Nothing shows while the hero
hallucinates or for a creature the display does not show as itself. The name comes from the engine's
report and shows only while that report's creature is the one drawn there.

**The diagonal lock's arrows** are shown with the facing marker while R1 is held without L1, also with X
held: four white arrows with a dark outline, across the corners of the hero's square and pointing
outward. The gold chevron takes the place of the arrow at a corner the hero faces. They show that the
lock is on, not whether a square can be entered, so all four show next to walls and doorways too. They
fade in over 100 ms, so that R1 with another button does not flash them, and go at once when the lock
ends. They are hidden while a map square is under 12 pixels wide, where they would cover the hero.

**The grid while turning.** While X is held in the Directional style, the map shows the same grid as
**Settings, Interface, Grid**, at the Grid Opacity setting, to line up a direction and count the squares to a
monster. It starts to fade in 100 ms after X goes down, slowly at first, and is fully shown at 500 ms, so that
a tap of X barely shows it. When X is released or a prompt or menu opens, it fades out over 150 ms from the
opacity it had. It is drawn only with tiles, not in ASCII mode. **Settings, Controller, Grid While Turning**,
on by default and shown only while Play Style is Directional, turns it off; the Interface section's Grid, when
on, shows the grid all the time as before.

**`#face` and `#engage`** are the engine commands behind X and A, and extended commands for keyboard
players too. `#face` asks a direction and turns the hero's sprite to its east or west side without
taking time; sent by its key it is not stored for Repeat. `#engage` asks a direction and chats or
attacks as A does. Their default keys are Alt+( (`M('(')`) and Alt+) (`M(')')`), which no movement
scheme takes as a movement key, and the controller sends them through `GHApp.MapCommand`, so a key
given to them in Key Bindings is followed. An engine without these commands answers A with an unknown
command message.

**`GUI_CMD_REPORT_NEIGHBOR`**: before `parse()` reads a command, the engine reports for each direction
what a plain step would meet, by `domove()`'s own tests, with the creature's `m_id`, a hallucination
bit, and in `cmd_str` its short name by `x_monnam`, empty where the hero would not know it: eight
calls, N clockwise to NW. GHGame publishes the set with the command wait it
belongs to, so a prefix's second key or a count's digits have none. It is not recorded in replays.

**A direction that is already typed** answers its prompt at once, for every input source: when the
direction key is already in the game's input buffer, as a command's continuation key is,
`ClientCallback_YnFunction` returns it with no question in the message history, no direction UI, no
key wait and no record, so a replay shows no prompt either.

**Spells to Favorites.** With **Settings, Adventuring, New Spells to Favorites** on, a spell learned during
play goes to the first empty slot of the Hotbar, which the Spells radial and the lists call Favorites.
**Initial Spells to Favorites** does the same for a new caster's starting spells at character creation.
Both default to on and do not depend on Use Controller. After the learn message, the game says the spell
has been added to your Favorites, or that it is in Known Spells when the Hotbar is full. Each setting
reaches the game when it starts and again whenever it changes; Initial Spells to Favorites matters only
when a new character is created. The
Hotbar is saved with the character, in the spells' hotkey field: slots 1-10 are also the spell table's
hotkeys `1`..`0` when `spell_table_format` is on. The game sends it to the GUI inside the Cast menu: each
spell row on the Hotbar carries `MENU_FLAGS_HOTBAR_SLOT` with its slot in the row's `style`, and the
spell's long-tap menu has two rows only the radial uses, Set Favorites Slot (the slot is the item's count)
and Remove from Favorites, which the touch list never shows. The list shows the Hotbar's spells as Favorites
instead: the Cast, Mix Spells, View Spells and Set Quick Spell lists put them first, under a Favorites
heading in slot order, and the rest under Spells. When the menu opens from the controller (Use Controller on
and the last input the controller's), each favorite's row ends in a half-transparent gold circle with its
radial position in small type, page and letter, 1A to 3H (drawn from `MENU_FLAGS_HOTBAR_SLOT`, which these
rows all carry); a menu opened by touch, the mouse or a key leaves out the circles and the room kept for
them. The Cast list's long tap
has Mark as Favorite (the first empty slot) or Unmark as Favorite, and for a favorite Move First (to slot
1, the favorites before it each one slot later) and Move Last (to the last used slot, the favorites after
it each one slot earlier), which replace Move to Top and Move to Bottom and use their arrows. These rows
carry `MENU_FLAGS_LIST_ONLY`, which no radial shows.

**Direction radial.** In the Directional style no direction radial opens: every direction prompt is
answered with the facing (see Play Style), unless that answer cannot reach the game, when the radial
below opens as in the Traditional style. When a command asks for a direction with the
controller active, the violet **Direction** radial opens over the prompt (see [Radials](#radials)). If a trigger's command raised it
while that trigger is still held, within a second of the press and with no menu or dialog in between,
releasing the trigger confirms. This covers L2 or R2 alone, L1 + R2, R1 + L2 and L1 + R1 + the trigger. Force Fight on a trigger opens no
radial, because it is a prefix: press a direction on the left stick or the D-pad next. Any other key,
including B, gets the core's invalid direction help.

**Far look.** Holding L1 alone and pushing the right stick past its engage threshold, while the game
waits for a command, starts the engine's quick far look (`glance`, the `'` key); a gentler push with
L1 held does nothing, and the map does not pan. The look cursor starts on the hero and leaves it in
the pushed direction. In a look started this way the right stick moves the cursor, with the left
stick's usual steps and 8-square jumps, and the D-pad moves it one square per press; the view follows
the cursor even with Auto-Center off or in Look Mode, and stays where the look left it. While the
cursor moves, the message line describes the square under it, and the same description is drawn above
the square (below it on the map's top row). A describes the square, View opens its
encyclopedia entry without asking, and B cancels; each ends the look, which uses no game time.
Pushing the **left stick** past its engage threshold ends the look as B does and walks the hero in
that direction, as on the map, once the push has been held for 0.2 seconds
(`GamepadLookWalkExitHoldMs`): a flick only ends the look, and a light touch does nothing. Releasing L1 or the stick does not end it, so L2/R2 can hop
between monsters with the stick at rest, and after a look L1 must be pressed again to start another.
An open overlay (More Messages, the Status Screen) still takes the right stick, and L1 + R1 + the
right stick still pans. Look Far started any other way (the commands radial, or a trigger, grip or
Quick slot set to Look Far) is an ordinary position prompt: the left stick moves its cursor and the
right stick pans.

**Map overlays.** While More Messages or the Status Screen (the extended status bar) is open
(both from the Toggles radial, and More Messages also with B held + Y in the Directional style), the right stick scrolls it, D-pad Up/Down also scroll More Messages, B closes
it, and the left stick still walks. While the controller is the active input, the Status Screen always shows
its condition, status and buff marks in a second column on the right, at a text size at which that column
holds about 24 characters, and it returns to its top when the input changes; touch and the mouse keep one
column in a box too narrow for two.

**Choosing a position** (getpos): the left stick moves the cursor, with 8-square jumps at full
push, and the right stick pans; in a far look the right stick started, the right stick moves the
cursor and the left stick ends the look and walks (see Far look). A selects, B cancels, L1/R1 go to the
previous/next interesting spot, L2/R2 to the previous/next monster, X to the next object, and Y puts
the cursor on the hero. In a look prompt, View shows the details: the description and the
encyclopedia entry, without asking.

**Choosing a direction** (getdir): the direction radial answers every direction prompt while the
controller is active in the Traditional style; in the Directional style the facing answers it; see
[Radials](#radials). After touch, the mouse or a key, the prompt's arrows
return; B cancels, Menu opens the game menu, and the next other press brings back the radial. With
the Status Screen or More Messages open, B in the radial cancels the command and leaves the overlay
open.

**Running with L3.** L3 on the map arms a run: the hint strip shows it, and the next direction on the
left stick or the D-pad sends the keyboard's run prefix (`G`) with that direction, once, as R1 + the left stick does. Clicking
L3 while the stick is pushed runs at once. L3 again or B cancels it, and B then does nothing else; any
other command button cancels it and does its own action. Only the direction reaches the game with the
prefix, so a cancel never brings up the core's invalid direction help.

When choosing a position, L3 opens the Actions radial without its commands pages, and R3 the Toggles radial.

**Hint badges.** The hints on the map, in menus and dialogs, and in the radials draw button
badges: A, B, X and Y as white circles with a black letter (drawn symbols on PlayStation pads),
L1/R1 as shoulder bumpers labeled with the pad's name for them (L1, LB or L), L2/R2 as triggers,
L3/R3 as stick caps, the back grips as paddles, Menu as three lines, View as two overlapping
squares, and the D-pad and sticks as a plus and a ring. An outlined up arrow after a badge means
**hold** the button. A long hint strip wraps onto two centered lines; with no modifier held,
the map strip starts its second line at L1. In the Directional style it starts at the X hold hint: the
first line has A (Attack, or Talk over a peaceful creature or pet; only while a compass direction is
faced), B + A Wait, X Act, Actions or Commands, or the name of the only command when it is for the faced
square, such as Open, Y Pick up, B Inventory, L1 Fire and the triggers,
and the second the holds X Turn, B Run, R1 Diagonal and L1 More, then R3, View Minimap and Menu. L3
Run is left out there, since B covers it. While X or B is held the strip shows that hold's layer;
under X, L1 Next creature shows only while there is a creature next to the hero.
Holding L1, or L1 and R1, shows those layers with the Directional style's commands.

**Hint size.** **Settings, Controller, Hint Size** (100% to 200%) enlarges every hint strip, the
hint bar below radial menus and their L1/R1 page chips. When a strip runs out of width, the game
page strip shrinks back toward 100%, and the one-line strips of the Wiki, the Overseer and the file
dialogs first drop their last hints. The game page strip, the Wiki's toolbar row and the Overseer's
and file dialogs' hint rows grow with it.

**Command bar.** While the controller is the active input (outside replays), the bottom command
bar's buttons and its dimmed background are hidden but keep their space, so the map, the messages
and the context buttons stay where they are, and the hint strip (with its own backing) is
centered vertically in the bar's area. Menus likewise hide their OK and Cancel buttons, keeping
the space; the hints show X OK and B Cancel. A touch (except on a button drawn on the map; see
Taps and controller mode below), the mouse or a keyboard key brings the buttons back, and so does
disconnecting the last controller, after about 2 seconds. The first touch on the bar only brings
them back. Keys typed on Steam's on-screen keyboard
do not, and neither does the first pointer move after the pointer re-enters the window, as it does
when Steam's overlay (a screenshot, for example) goes away. **Settings, Controller, Hide Command Bar**
is on by default. With it off, the bar and the menus' OK and Cancel stay while the controller is
active and work at once, ending controller mode; the hint strip sits right above them and can cover
the lowest messages, and Settings also shows Bar Commands.

**Stone buttons.** The image buttons in the game page's top-right corner (Menu, Cancel, Auto-Center,
Minimap, Look Mode and the optional ones) are hidden and come back together with the command bar,
and other buttons use their area. In landscape, the buttons below the orbs (Monster, Polearm, Effects,
Wield Last, Skills) move there, up to four of them: in two rows if at least three rows of context
buttons fit below, otherwise in one row that takes at most half the width beside the orbs but holds at
least two. The pets and the context buttons always leave them that room. In portrait, or with
**Settings, Controller, Move Left Buttons** off, those buttons stay below the orbs and the context
buttons rise to the status bar. The first touch where a hidden button was only brings the buttons
back; it does not act on the map. Menu, B and the Toggles radial (R3) do what
the buttons do, and the radial shows which toggles are on. **Settings, Controller, Hide Stone
Buttons** is on by default; with it off, the buttons stay visible while the controller is active.
Move Left Buttons, below it, is also on by default. It can be changed on any screen, but only while Hide
Stone Buttons is on, and matters only in landscape.

**Taps and controller mode.** On the game screen, a tap or click on a visible button drawn on the map canvas
(the left-side buttons, the context buttons, the orbs, the status bar, the pets, the Status Screen's
You button) does what the button does, and the controller stays the active input; so does a near miss, in
the narrow margin around a group of buttons where a tap does nothing. Any other press on the game screen ends
controller mode and does what it always does, and so does every press in a menu, a dialog, a radial, a
replay or on another page. A pointer move ends controller mode only when no press follows it within
`GamepadPointerMoveHoldMs`, because Gaming Mode on the Steam Deck reports a tap as a mouse move and then a press; a
move with a button or finger down does not count. `GHGamepadPointerGate` has the logic, and the canvas
resolves each press with `GHGamepadService.ResolvePointerPress`.

**Replays:** A pauses, L1/R1 and L2/R2 change the speed, D-pad Right steps forward, Y opens Go to
Turn, B quits. In Go to Turn, A confirms and B cancels; the number itself takes no controller input.

### Radials

The radials stay open until an item is chosen or they are closed. The exception is the direction
radial while its trigger is held, which lasts as long as the trigger.

- **Select** with whichever stick is pushed further, or step with D-pad Left/Right; D-pad
  Up/Down jump to the top and bottom slots, and with nothing selected Left/Right jump to the
  right and left ones. The direction radial uses the D-pad its own way (below).
  The center hub describes the highlighted item.
- **A** activates it, **B** closes the radial (R3 also closes the Toggles radial), **L1/R1** change page;
  in a Quick radial, the shoulder pressed second to open it closes it.
  **Menu** closes the radial and opens the game menu.
- **Toggles radial (R3):** two pages, opening on the first; L1/R1 change the page. **View**, clockwise
  from North: Status Screen, Auto-Center, Max Hit Points, Minimap, More Messages, Alternative Zoom, Max
  Mana and Center on Hero. **Map Clicks & Moving**: Travel Mode North, Look Mode East, Ignore Stopping
  South and Auto-Dig West. Max Hit Points and Max Mana show the maximum in the health and mana
  orbs, as tapping an orb does, and are unavailable while the orbs are hidden; their icons are the orbs
  themselves, with the current and maximum values. Minimap, Alternative Zoom and Travel Mode act as the
  command bar's buttons do; in the Traditional style this is the controller's way to Alternative Zoom.
  Toggling an option leaves the radial open; Center on Hero centers the map on the hero, as R1 + L3
  does, and closes it.
- **Actions radial** (A with several context commands, or L1 + A for the commands pages):
  the context buttons (eight slots per page, overflowing onto further pages), then the **commands pages**.
  The first is the **Quick Commands** page: Rest, Search 20 and Extended, then, Southeast to
  Northwest, Monster, Polearm, Effects, Wield Last/Unwield and Skills, in the order of the left-side
  buttons, each in its own slot when it applies, whether or not the others do. Every other
  command of the single commands page and of the command bar in use, which the More list leaves out,
  follows in alphabetical order, eight per page with no gaps. Back to Game, the count pad and, outside
  wizard mode, the wizard commands are left out. The hub shows the page number above the page name, and
  under the highlighted command's name what it does; Cast Quick's description names the quick spell. The
  Quick radials, the Quick Commands and the command picker in Settings describe their commands the same
  way.
  On the commands pages **X** returns to the context page; **Y** goes to the Quick Commands, **L2** to the first
  Commands page after them and **R2** to the last page; L1/R1 page. An empty context page shows Y Quick in the hub.
- **Spells radial** (the Cast menu, from any binding or the command bar, while the controller is the
  active input; after touch, the mouse or a key it shows as the usual list; the table format stays a
  list): two sets of pages, shown as two tabs above the ring, with **X** switching between them.
  - **Favorites** (the Hotbar): three pages of eight slots at fixed compass directions, filled by the
    player; slot 1 is Favorites 1A (North), slot 9 Favorites 2A, the letters A to H running clockwise from
    North. It opens on the Favorites page used last.
    An empty slot shows `+` Empty, and A or Y on it chooses a spell for it.
  - **Known Spells**: every spell known, in pages of eight ordered by school, level and name. With more
    than 16 spells the first page is a ring of the twelve schools with counts, and A opens a school's
    pages; B goes back to the ring. The last page holds the Cast menu's own commands: View Spells, Mix
    Spells, Sort Spells, Reorder Spells and Set Quick Spell.
  - A spell's tile and name use the Cast menu's state colors. The hub shows its cooldown (only when it
    has one), name, level, and success, mana and casts with the Cast menu's symbols, and the description
    shows between the ring and the hints. A gold star marks a spell on the Hotbar, and NEW one learned
    since the radial was last opened.
  - **A** selects the spell's row, so it casts; it refuses only what the Cast menu cannot select, a
    forgotten spell or one cooling down.
  - **Y** is the list's long tap: the spell's command menu shows as **Actions**, with View Information,
    Mix Reagents, Move to Top, Move to Bottom, Set as Quick Spell and Forget, then Add to Favorites (Move
    in Favorites once it is there) and Remove from Favorites. A spell on the Hotbar has no Move to Top and
    Move to Bottom. The hub shows the spell's tile and name. After View Information, Move to Top, Move to
    Bottom (for a spell not on the Hotbar), Forget and the Favorites items, the game shows the Cast menu
    again, so the radial returns on the same spell. B goes back to it.
  - **Add to / Move in Favorites** carries the spell over the Favorites pages: A places it (swapping with
    or replacing a filled slot, as the hub says), Y removes it, B cancels.
  - L1/R1 page within the current set or school only. **Menu** shows the same menu as the list, still
    waiting for an answer, instead of opening the game menu; Menu in that list brings the radial back. Touch,
    the mouse or a key while the radial shows also closes it and shows the list. Once on the list, the Cast
    menu stays there when it comes back after a command, such as Mark as Favorite, until Menu brings the
    radial back or the menu is left and the game waits for a command again.
  - A spell that cannot be cast has a grayed icon and a slice tinted with its reason's color, as in the
    Cast menu's text. With an empty Hotbar the radial opens on Known Spells.
- **Direction radial** (any direction prompt): violet and see-through,
  with no dimming of the map and slices only 8 % opaque, 16 % when selected, because it is used for
  aiming. The eight directions sit at their compass positions, in place of the map's direction arrows. The hub names the command and what it uses, such as Fire and the quivered stack, with the highlighted direction above them, or Tilt to aim. A prompt that names no command shows Direction instead. Either stick selects.
  **A** confirms the highlighted direction or center choice, **B** cancels the command and
  **L3** does nothing. The **D-pad** highlights North, South, West or East, two directions held
  together their diagonal, and opposite directions nothing. Self, Upwards and Downwards are **center
  choices**: **L1** selects Self, with or without R1, and **R1 + D-pad Up/Down** select Upwards and
  Downwards. While one is selected no arrow is, the hub shows its word above the command and its picture
  below, grows a little and takes a light tint, and has no pointer; A or the trigger's release confirms it,
  and a new stick push or a D-pad direction selects an arrow instead (a stick already pushed must first
  return to center). **R1 + D-pad Left/Right** step back or forward through North, clockwise to Northwest,
  Self, Upwards, Downwards and around, starting at East or West when nothing is selected, and repeat while
  held.
  While R1 is held, the **stick selects only the four diagonals**, as the Directional style's R1 does: a push
  within 15 degrees of an axis changes nothing. Only an R1 or L1 pressed while the radial is open counts:
  one already held when it opened, as with R1 + L2 or L1 + R1 + a trigger, counts once it is pressed again,
  and their releases do nothing. With a trigger held, up or down therefore needs R1 pressed during the
  hold; a trigger tap leaves the radial waiting for A. **Y** answers self at once. L3 is not self because
  aiming hard can click the stick. The hint bar shows R1 + D-pad Up Up, R1 + D-pad Down Down, R1 + D-pad
  Left/Right Rotate and Y Self. While a trigger is held through its own
  prompt, a stick already pushed when the radial opens counts at once, and **releasing the trigger** confirms the highlighted
  direction; with nothing highlighted, it cancels the command. Losing the window, or touch, the mouse or a key, closes the radial
  and leaves the ordinary prompt up, with its arrows.

- **Command radial** (A on a picker of commands in Settings): see Settings above. A stick still
  pushed when it closes does nothing on the page until it returns to center.

After a radial closes, both sticks stay disarmed until they return to center.

### Menus, Dialogs and Text Windows

Menus show a gold focus selector, and the y/n buttons, message boxes, text windows and the game
menu follow the same rules:

| Control | Action |
|---------|--------|
| Left stick, D-pad | Move the focus; in menus D-pad Left/Right page. Text windows: scroll, and D-pad Left/Right page |
| Right stick | Scroll |
| A | Confirm, OK, or select the focused item; hold A on a menu row for its count or actions |
| B | Cancel, close, back. Wish prompt: cancel, which grants a random item; B in the Suggest menu returns to the prompt |
| X | Menus and the count dialog: OK (accept the selection). getline: the list; at a wish, Suggest |
| Y | Menus: All / None (select or unselect every item, in menus that select several). Count dialog: All. getline: reopen the Steam keyboard; at a wish, open it |
| L1 / R1 | Menus: jump between sections, or page in a menu without section headings. Text windows: page. Count dialog: -10 / +10 |
| L2 / R2 | Menus: first or last row. Text windows: top or end. Count dialog: -100 / +100 |
| Menu | Pick up, Pick & Stash and Take out menus: stash the focused item or not (toggle its stash mark) |
| View | Pick up, Pick & Stash and Take out menus: Stash all / Unstash all (mark every selected item to be stashed, or unmark them if all are marked; with nothing selected, select and mark every item). Inventory menus: close |

A y/n prompt starts with the focus on its default answer, or on the leftmost button when it
has none; Y answers Yes and X answers No when the prompt offers them. In an inventory or
equipment menu, Menu flips between the item list and the equipment view, like the flip button;
on the equipment view B closes the menu, and no other button does anything. Touch, moving the mouse or pressing a keyboard key in a menu leaves controller mode until the
controller is used again; tapping a menu row moves the focus there.

A menu with section headings shows L1/R1 Section in its hint strip. When a menu or text window is taller than its
window, the strip also ends with the right stick's Scroll, L1/R1 Page (in menus without section headings and in
text windows) and L2/R2 Top/End. While the controller is the active input, menus and text windows scroll far
enough for their last line to clear the hint strip. Moving the focus to a menu's last item, or pressing R2 there,
scrolls on toward the menu's end, so the text after it, such as the inventory's Weight Summary, comes into view.
Moving to the first item, or pressing L2 there, scrolls toward the top. In both cases it goes only as far as the
focused item stays in view.

The press that makes the controller the active input only reveals the focus and the hints on pages,
in menus and in dialogs. On the map, in radials, getpos, getdir and replays, and through the keyboard
adapter, it already acts, and the sticks act with no press at all. While a web page's text field is
being edited, A, B, L1/R1 and L2/R2 act on that press too.

Smaller in-game states:

- **Tips:** A shows the next tip, B skips the rest.
- **The count dialog** (hold A on a menu row with a stack): D-pad Up/Down and the left stick change the count
  by 1, D-pad Left/Right and L1/R1 by 10, and L2/R2 by 100, once per pull, from 0 to the stack's size. An
  increase leaves All selected. Y selects All, A or X confirms, B cancels. The number takes no other
  controller input, and no keyboard opens.
- **The touch More Commands canvas:** L1/R1 and D-pad Left/Right page, B closes it. No command can
  be picked there; the Actions radial reaches the same commands.
- **The number pad, and waits for a key the game has no controller context for:** only B, which
  cancels.

### In-App Browser (Wiki)

On desktop, every web link GnollHack opens (the wiki, About's links, the GnollHack Account page,
Top Scores, popup links) opens in its in-app browser. The controller moves a gold focus ring
between the links and controls of the page itself; the ring is drawn by a script the browser
injects into each page. These controls exist in the Avalonia and WinUI 3 builds, and in the Android
build for the game menu's Wiki and the Overseer; on Android every other web link opens the system
browser. In the iOS build they exist for the Overseer, and for the game menu's Wiki while Use
Controller is on and a controller has been seen in the session. Without a controller the Wiki opens
the system browser, as every other web link does there; it takes touch only and holds the
controller back while it is up. The Steam Deck's right trackpad stays a mouse.

| Control | Action |
|---------|--------|
| D-pad, left stick | Move the focus to the nearest link or control in that direction: Up/Down to the next row of links, the one nearest horizontally in it, so no row is skipped. Up/Down stay in the article or in the sidebar; with nothing that way, they scroll a step, and Up at the top of the page goes to the toolbar. Left/Right also reach a link on the same line in the other column; with none, they go to the next or previous link in reading order. On a drop-down list, Left/Right change the option |
| Right stick | Scroll, both ways |
| A | Follow the link, press the button, or edit the text field |
| B | End a text edit; else close an open menu around the focus; else go back; else close the browser |
| X | Go forward, as the toolbar's forward button does |
| Y | Edit the page's search field, if it has one |
| L1 / R1 | Previous / next section heading |
| L2 / R2 | Page up / down |
| L3 | Top of the page |
| View | Cycle the page's areas: the article, the sidebar (when the page has one), then the toolbar (Close, back, forward), then the article again. Each area keeps its last focus. Down in the toolbar returns to the page |
| Menu | Close the browser |

The focus starts on the article's first link; when that is just below the window, the first press
scrolls it into view. Touch, the mouse or a key inside the page hides the ring; the next controller
press only shows it again. **Text fields:** A or Y focuses the field and, in Game Mode, as for other text fields, opens Steam's
keyboard placed away from it; its Enter submits, B ends the edit, and a direction leaves the field.
A hint strip in the toolbar row shows the controls for the current mode.

### Overseer Chat

The Overseer chat uses the same script, with the page divided into zones. L1/R1 step through them
in this order, and View cycles them: Menu, Chat controls (New Chat, Search chats), Chat list,
Messages, Write. The D-pad and left stick move physically and also cross zones; Left/Right stay on
the line. The quota buttons (chat count, pinned count, trash) are a zone of their own that L1, R1
and View pass over: only Up from the Menu links and Down from the last chat reach them. With nothing
else to do, B leaves the page, with a confirmation.

In the Write zone:

| Control | Action |
|---------|--------|
| L2 | The model selector |
| R2 | The Ask the Overseer entry |
| Up / Down | The next line up or down, entering it at the entry, else at the model selector. Up from the top line goes to Messages |
| Left / Right | Along the line: `+`, the entry and Send; the model selector, its filter and Make confidential |
| Y | Open the model selector |
| X | Write in the entry |

While typing in a field with text on this page, including Search chats:

| Control | Action |
|---------|--------|
| D-pad, left stick | Move the text cursor by a character or a displayed line |
| L2 / R2 | The start / end of the text |
| B | End the typing |
| L1 / R1 | End the typing and go to the previous / next zone |

A field with no text counts as not typing, so these keep their usual actions there. Other lines
with buttons in the Write zone, such as attachment chips, Stop or a notice, are stops of their own
for Up and Down.

### File Dialogs

Attaching, importing, sharing and saving a download use a dialog drawn inside the page (`FileDialogView`, shown by
`GHFileDialogHost`) when the system's own cannot be used with a controller: always in Game Mode, where there is no
FileChooser portal and GTK dialogs take no controller input (`WA-STEAM-0002`), and elsewhere when the last input came from
a controller. After touch or the mouse, outside Game Mode, the system's dialog opens. `GNOLLHACK_FILE_DIALOG=custom` or
`system` decides for testing. A message popup draws above the dialog and takes input first, and a second dialog opens when
the first closes. `GNOLLHACK_FILE_DIALOG_TEST=1` makes both happen once, 3 seconds into a save dialog.

On Windows the system's dialog opens after touch or the mouse, and the in-app one after a controller. On WinUI 3 a page's
file input, such as the Overseer's `+`, is intercepted through the DevTools protocol while the controller is active
(`WA-WINUI-0009`). The Avalonia Windows build does not intercept
it, so there A on `+` opens Windows' dialog, which a controller cannot drive.

| Control | Action |
|---------|--------|
| D-pad, left stick | Move between rows and the buttons |
| Right stick | Scroll |
| A | Open a place or folder; select a file; save to a place; OK on a message |
| X | Attach the selected files |
| B | Go up, then cancel; while saving, nothing |
| L2 / R2 | First / last row |
| Menu | Cancel |

**Attaching and importing** read from named places only: Pictures, Documents and Downloads, and on Linux also GnollHack
Screenshots (Steam's folder for the game, on a Steam launch) and removable media such as SD cards; importing also lists
GnollHack Exports first. Hidden files, and anything a link would
lead outside the place, are not listed. Attaching lists only the types the page accepts. The dialog cannot change a file.

**Saving** goes to a `GnollHack` folder under Documents or Downloads, or on Linux on removable media. It never overwrites: a second copy
becomes `name (2).ext`. The copy appears only when complete, and the dialog says where it went. Anything else is done in
Desktop Mode, where the system's dialog also refuses GnollHack's own folders and the file being shared.

## Steam Input

GnollHack reads **Steam Input's virtual gamepad**, not the Deck's own controller. Steam turns
the Deck's controls into a virtual Xbox 360 pad ("Microsoft X-Box 360 pad N", USB ID
`28DE:11FF`) according to the game's Steam Input layout, and GnollHack reads that pad through
evdev (`/dev/input/event*`). Two consequences:

- **The layout must output a gamepad.** Steam's default for a game without declared controller
  support sends keyboard and mouse only. With that default **no virtual pad exists, and the
  controller does nothing in GnollHack** (touch still works). If the controls do nothing, open
  the Steam button menu in game, Controller Settings, and select the **"GnollHack (Steam Deck)"**
  layout from the official layouts. Steam's template **"Gamepad with Mouse Trackpad"** also
  works, apart from the grips and the right trackpad's click, which it sends as R3. Making the
  GnollHack layout the default in Steamworks is therefore a release prerequisite.
- **The back grips need key bindings.** The virtual pad has no paddle buttons, so the GnollHack
  layout sends the grips as **F2, F3, F4 and F5** (L4, L5, R4, R5), which the game turns back
  into grips (`WA-STEAM-0001` in `DEVEL/workarounds/steam.md`). With Steam's plain Gamepad
  template everything except the grips works. A player with another layout can bind the same four
  keys in it by hand: Controller Settings, Edit Layout, back grips, keyboard keys.

**A player's selection is kept.** Steam remembers the layout each player chose for the game, so
publishing or changing the default does not reach a player who has already selected a template or
a layout of their own. They switch to the GnollHack layout in Controller Settings.

If Steam Input is turned off for the game, only the Deck's physical controller is visible
(`28DE:1205`, the hid-steam trackpad-mouse and keyboard devices). GnollHack does not read it,
and the device log says so (see [Diagnostics](#diagnostics)). Turn Steam Input on in the game's
Properties, Controller, in Steam.

**Steam recreates the virtual pad.** In Game Mode, Steam may recreate the virtual gamepad when
any app is launched ([steam-for-linux#13665](https://github.com/ValveSoftware/steam-for-linux/issues/13665)).
GnollHack watches `/dev/input` with inotify and opens the new pad automatically, so nothing
special is needed; the device log shows the old pad closed and the new one opened.

**Focus.** evdev delivers events whatever window has focus, so GnollHack ignores the pad while
its window is inactive. In Game Mode and Desktop Mode, Steam silences the pad while the Quick
Access Menu or the Steam overlay is open. In Desktop Mode the window raises no Deactivated event
for them; the silent pad is what keeps the game from reacting.

## The GnollHack Steam Input Layout

### Content

- Steam's **"Gamepad with Mouse Trackpad"** template: sticks as joysticks, analog triggers, D-pad,
  every button to the virtual pad, right trackpad as mouse.
- **Right trackpad click → left mouse button**: Soft Press, with the haptic tick of Valve's mouse
  template. The plain template sends this click as R3; R3 stays on the right stick's click.
- **Left trackpad click → L3**: the left trackpad in Single Button mode, Soft Press, with the same
  haptic tick. The plain template uses the left trackpad as a D-pad on click; L3 also stays on the left
  stick's click.
- **L4 → F2, L5 → F3, R4 → F4, R5 → F5**: Regular Press, no extra activators, no turbo.
- Gyro off.
- Title "GnollHack (Steam Deck)".

The analog sticks reach the game raw; GnollHack applies its own deadzone.

### Authoring and Exporting

The layout is authored on a Steam Deck, on the **GnollHack app installed from Steam** (app ID
3558190) or the Non-Steam development shortcut. The file holds only the controller type and the
bindings, so either one gives the same layout:

1. Launch the game, open Controller Settings, and pick the "Gamepad with Mouse Trackpad" template.
2. Set both trackpads' clicks and bind the four grips as above, and leave gyro off.
3. In Steam, Settings, System, turn on developer mode, then "Steam Input Layout Dev Mode" under
   Developer.
4. In the layout's gear menu, Export Layout, type Shareable Personal Save, with the title above.
   Share Layout with Community would publish it under the logged-in account.
5. Take the exported `.vdf` from
   `~/.local/share/Steam/userdata/<account>/ugc/referenced/<id>/<file ID>_controller_config.vdf`, or
   in Desktop Mode run `xdg-open "steam://dumpcontrollerconfig?appid=3558190"`, which writes it to
   `/tmp`. The same URL through `steam -ifrunning` over SSH in Game Mode writes nothing.
6. Delete the `creator` and `url` lines, because the repository and the depots are public: the
   first holds the author's Steam ID, and the second a local path with their account number. Valve's
   templates have neither line. Copy the file over SSH to
   `win/win32/xpl/GnollHackM/Platforms/Linux/Packaging/steam/input/controller_neptune.vdf` and
   commit it. It is both the record of the layout and the file the depot ships. A small binding
   change may be made by hand in the committed file, in the syntax of Valve's templates
   (`controller_base/templates/` in a Steam install), raising `revision` by one; anything larger is
   a new export. Its localization block remains the template's; the title it shows is the
   top-level `title`.

The Non-Steam development shortcut (see [Development](#development)) keeps its own personal layout.
Rebind it by hand from the list above, or place the exported file in the shortcut's personal
configuration folder.

### Publishing

**Active route: the bundled Action Manifest.** No Steam account is attached to the layout, the
person changing the Steamworks setting needs no Steam Deck, and the layout is versioned with the
game code. Valve also no longer recommends the Workshop for official configurations of new titles.

- `Packaging/steam/input/gnollhack_input_manifest.vdf` is the manifest; it names
  `controller_neptune.vdf` as the Steam Deck configuration.
- The Steam target of `Build-LinuxPackages.ps1` copies the `.vdf` files of that folder into the
  content root as `steam_input/`, and warns when `controller_neptune.vdf` is missing. The files
  are inert until Steamworks selects them.
- In Steamworks: Application, Steam Input, "Steam Input Template" = **"Custom Configuration
  (Bundled with game)"**, path `steam_input/gnollhack_input_manifest.vdf`. Save, then publish the
  app changes. Steam reads the manifest from the depots.
- **Select it only after every live Linux branch's depot contains both files.** A branch without
  the layout would name a missing file. Note the previous template first: to undo the change,
  select it and publish, with no new build.
- **The Windows depot does not carry the manifest.** The Steam Windows build is WinUI 3, which reads
  Xbox controllers through XInput. Whether it should carry the layout has not been decided, and
  XInput under Steam Input on Windows has not been tested.
- **Unanswered by Valve's documentation:** what happens with a depot that has no manifest, what
  happens with a controller type the manifest does not name, whether `legacy_set` works in a
  game that does not use the Steam Input API, and whether a bundled layout needs its `creator` or
  `url` line.
  The setting belongs to the whole app, so it cannot be tried on a beta branch. "Steam Input Layout
  Dev Mode" shows manifest errors.

**Fallback route: an official configuration.** Publish the layout with Share Layout with Community,
then in Steamworks choose "Custom Configuration", "Add Custom Configuration", paste the file ID and
publish the app changes. It needs no new build, but the layout is published under the logged-in
account, so that account must be fit to be public, and it must be used on a Steam Deck.

A keyboard template produces no virtual pad, so keys behave as they always did.

## Eligibility and Environment Variables

| Backend | Platform | Used when |
|---------|----------|-----------|
| evdev | Avalonia Linux | `GNOLLHACK_GAMEPAD_EVDEV` allows it (below); off a Steam Deck, available once a controller has been seen |
| Back-grip key bridge | Avalonia, any OS | `GNOLLHACK_GAMEPAD_KEYS` allows it (below) |
| XInput | Windows (WinUI 3 and Avalonia) | Always; available once a controller has been seen. Xbox controllers through `xinput1_4.dll` |
| GameController | Avalonia macOS | Always; available once a controller has been seen. Controllers macOS supports with an extended gamepad profile (Xbox, PlayStation, MFi) |
| Android | MAUI Android | Always; available once a controller has been seen. Devices with a gamepad source, or a joystick source with an X axis, that are not virtual |
| iOS | MAUI iOS | Always; available once a controller has been seen. Controllers iOS supports with an extended gamepad profile (clip-on controllers, Xbox, PlayStation, Nintendo, MFi) |

A **Steam launch** is any of `SteamGameId`, `SteamAppId` (non-empty and not `0`) or
`SteamClientLaunch=1`. Non-Steam shortcuts count too: Steam gives them a non-zero `SteamAppId`.
`SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD` is not a Steam launch, but it lets evdev use Steam's
virtual pads as a Steam launch does.

| Variable | Values | Effect |
|----------|--------|--------|
| `GNOLLHACK_GAMEPAD_EVDEV` | `auto` (default) | On a Steam Deck, evdev runs when launched by Steam and reads only Steam's virtual pads; a terminal launch never reads the pad. Elsewhere it reads physical pads (never Valve's), plus Steam's virtual pads under a Steam launch |
| | `off` | evdev does not run |
| | `any` | Also runs on a Steam Deck without a Steam launch, with physical pads (never Valve's), and reads Steam's virtual pads without a Steam launch; for testing |
| `GNOLLHACK_GAMEPAD_KEYS` | `auto` (default) | The key bridge runs on a Steam Deck launched by Steam |
| | `on` | Always: F2-F5 act as the grips, so a PC developer can press them on a keyboard |
| | `off` | Never; F2-F5 are ordinary keys |
| `GNOLLHACK_GAMEPAD_LOG` | `raw` | Writes every evdev event to standard error, capped at 5000 lines per run; stick jitter inside the deadzone is skipped |
| `GNOLLHACK_KEY_LOG` | `1` | Logs every KeyDown, KeyUp, TextInput and window activation, one line each, to standard error and the app log |

The evdev backend honors `SDL_GAMECONTROLLER_IGNORE_DEVICES` and
`SDL_GAMECONTROLLER_IGNORE_DEVICES_EXCEPT`, which Steam sets to hide the controllers it wraps.
It never grabs a device.

The bridge only takes F2-F5 without modifiers. **Settings, Controller, Use Controller** turns
the whole feature off: evdev, XInput and GameController input is discarded, Android passes controller
events on to the system unconsumed (see [Android](#android)), iOS gives the Menu and View buttons
their system gestures back (see [iOS](#ios)), and F2-F5 pass through to the game
as keys. The Controller section is shown only when a backend is available: evdev on a Steam Deck
and the key bridge from their start, evdev elsewhere, XInput, GameController, Android and iOS once a controller has
been seen in the session.

## Diagnostics

The **device log** is always on in the Avalonia Linux build. It goes to standard error, and with
debug logging on also to the app log, at startup and on every hot-plug, with lines starting
`GAMEPAD`:

| Line | Meaning |
|------|---------|
| `GAMEPAD env mode=... steamLaunch=... deck=... eligible=...` | What the evdev backend saw in the environment, and whether it runs |
| `GAMEPAD dev eventN +open ... verdict=accept:steam-virtual ... style=...` | A pad was opened, with its axes, deadzone and glyph style |
| `GAMEPAD dev eventN ... verdict=skip` | A device was skipped, with the reason; most are filtered through sysfs without being opened |
| `GAMEPAD keys bridge on (...)` / `off (...)` | Whether the back-grip bridge runs, and its keys |
| `SCREENKEYBOARD available (...)` / `not available (GNOLLHACK_STEAM_KEYBOARD=..., XDG_CURRENT_DESKTOP=..., SteamGamepadUI=..., steamLaunch=..., deck=...)` | Whether GnollHack opens Steam's keyboard for text fields, and what decided it. Written once, the first time a text field or prompt asks with the controller in use; also in the app log |
| `GAMEPAD hint: no Steam virtual gamepad (GnollHack's Steam Input layout is not a gamepad layout?)` | A Steam launch with no virtual pad: the layout outputs keyboard and mouse. Select the GnollHack layout or "Gamepad with Mouse Trackpad" |
| `GAMEPAD hint: only valve-physical device present (Steam Input off?)` | Only the Deck's physical controller is visible. Turn Steam Input on for the game |
| `GAMEPAD inactive: <cause>` | Controller mode ended, and why: `key <name>`, `key (character)` (a typed character is never named), `pointer move dx,dy`, `pointer press Mouse\|Touch\|Pen` (`Touchpad` too on WinUI) or `Use Controller off`. A pointer move is written once no press has followed it, and a tap that keeps controller mode writes nothing. On Android the cause is `key` or `touch`, and on iOS `key command`, `key press` or `touch` followed by the touch type. Every build writes it, to standard error and as a Sentry breadcrumb, and to the app log with debug logging on |
| `GAMEPAD active: <button> id=...` | Controller mode started, with the button and the controller that started it. This line and the next three are written by every build, to the same places as `GAMEPAD inactive` |
| `GAMEPAD gate closed: <reasons>` / `GAMEPAD gate open` | Controller input is discarded, and why, or is accepted again: `useControllerOff`, `windowInactive`, `suspended`, `keyboardHookOff`. On WinUI, `windowInactive` alone means another process owns the foreground window, and `windowUnfocused` is added when `GHApp.WindowFocused` is off. Written when the reasons change |
| `GAMEPAD controller added id=... backend=... style=...` | A backend registered a controller |
| `GAMEPAD controller removed id=...` | A backend dropped a controller |
| `GAMEPAD pointer re-entry ignored dx,dy` | Avalonia: the first pointer move after the pointer left the window, or the window was deactivated, landed away from the old position and was not taken as mouse use |

The hints are written once, 10 s after the backend starts. A frame that throws is
logged at most once every 10 s, and 30 failed frames in a row stop the gamepad for the session.

The XInput backend of the Windows builds writes no device lines of its own; `GAMEPAD controller added` and
`GAMEPAD controller removed` show its slots as ids 101-104.

The macOS flavor writes `GAMEPAD gc +connect id=... name=... category=... profile=... style=...`,
`GAMEPAD gc -disconnect id=...` and `GAMEPAD gc skip ...` (a controller without an extended gamepad
profile) to standard error: the Terminal it was started from, or `~/Library/Logs/GnollHack/GnollHack.log`
when started any other way. `GAMEPAD GameController backend
not started: missing selector ...` means this macOS lacks a call the backend uses.

The Android build writes its `GAMEPAD android` lines to logcat, and with debug logging on also to the
app log. Read them with `adb logcat -d`, filtered for `GAMEPAD`: `adb logcat -d | Select-String 'GAMEPAD'`.

| Line | Meaning |
|------|---------|
| `GAMEPAD android +connect id=... name="..." style=... analogTriggers=0\|1 stickClicks=0\|1 Android dev=... vid:pid=... sources=0x... layout=... axes=...` | A controller was added. `layout` is the axis layout, `Standard`, `RxRyStick` or `LinuxGamepad` (see [Android](#android)), and `axes` lists each axis the device reports as `name:min..max/flat` |
| `GAMEPAD android -disconnect id=... dev=...` | The controller was removed, or re-added because its axes changed |
| `GAMEPAD android skip "name" vid:pid=... sources=0x...` | An input device that is not a controller, such as the touch screen or the volume keys, once per device |
| `GAMEPAD android unmapped key=... device=...` | A controller key the game does not map, once per key and device; Android handles it. The Guide button is key 110 |

`GAMEPAD Android backend not started: ...` in the app log means the backend could not start.

The iOS build writes its `GAMEPAD ios` lines to standard error, which the debugger's output shows, and
with debug logging on also to the app log, which About, View App Log shows on the device.

| Line | Meaning |
|------|---------|
| `GAMEPAD ios started controllers=N` | The backend started, a second after the first frame. `N` is how many controllers iOS reported then, of any profile; later ones arrive as `+connect` lines |
| `GAMEPAD ios +connect id=... name="..." category="..." profile=... style=... analogTriggers=0\|1 stickClicks=0\|1 options=0\|1 home=0\|1 gestures=menu:0\|1,options:0\|1,home:0\|1 a="..."` | A controller was added. `profile` is its GameController profile class, `options` and `home` say whether it has those buttons, `gestures` says which of the three report a system gesture, and `a` is the symbol on the button the framework reports as A |
| `GAMEPAD ios -disconnect id=...` | The controller was removed |
| `GAMEPAD ios skip "name" category="...": no extended gamepad profile` | A controller without the standard layout, once per controller |
| `GAMEPAD ios uikit press type=...` | While a controller was connected, UIKit delivered a press that has no key: a controller button that UIKit received as well. Once per press type, at most 16 types per run. In the iPad app on a Mac, where a keyboard key can arrive without a key too, it may be one of those |

`GAMEPAD iOS backend not started: ...` in the app log means the backend could not start.

On the Deck's development shortcut, standard error goes to
`~/gnollhack-dev/logs/latest.log`.

## Development

A change to what a controller does or shows is tested on a device before it counts as verified: shared code on a Steam Deck
in Game Mode, code specific to one platform on that platform. The agent procedure is in the `client_gamepad_testing` skill
(`.agents/skills/client_gamepad_testing/SKILL.md`).

### Steam Deck

`Deploy-SteamDeck.ps1` (in `win/win32/xpl/GnollHackM/Platforms/Linux/Packaging/`) copies a
staged Linux build to `~/gnollhack-dev/` on the Deck and installs `run-gnollhack.sh`, the target
of a **Non-Steam Game shortcut** that is added once in Desktop Mode. The launcher logs each run
to `~/gnollhack-dev/logs/` with the Steam environment variables at the top, and sources
`~/gnollhack-dev/dev.env` first when it exists, exporting what it sets. For example:

```sh
GNOLLHACK_KEY_LOG=1
GNOLLHACK_GAMEPAD_LOG=raw
```

The shortcut is a Steam launch on a Steam Deck, so `auto` applies; it needs the personal layout
described above.

**Game Mode and Desktop Mode differ:**

- Game Mode (gamescope) is the real target. Test controls there.
- In Desktop Mode, Steam's desktop layout does not double the input: face buttons and sticks
  produce no key events while the game has focus. The Quick Access Menu and the overlay raise
  no Deactivated event; the pad goes silent instead.

The build itself is described in the `build_pipeline` skill (`.agents/skills/build_pipeline/SKILL.md`).

### Windows

Both Windows builds read Xbox controllers through XInput. Connected controllers are polled every
frame, empty slots one at a time, every 0.5 s. A PlayStation controller works through Steam's
XInput wrapping only.

WinUI 3 is the shipping Windows build. Run it from Visual Studio, Debug x64, with the controller
connected. There are no back grips: the key bridge is not registered, and F2-F5 stay ordinary keys.

The Avalonia Windows flavor exercises on a PC the analog paths that ship on the Deck.
This build does not ship. It tests its own code, and is a backup for an unavailable Deck and an extra check for shared code.
XInput is a different backend, with no Steam Input, Steam keyboard or Gaming Mode, so it cannot speak for those.

For the grips, set `GNOLLHACK_GAMEPAD_KEYS=on` and press F2-F5 on the keyboard.

### macOS

The macOS flavor reads controllers through Apple's GameController framework:
any controller paired in System Settings, Bluetooth or connected by USB that has an extended gamepad
profile, such as Xbox, DualShock 4 and DualSense controllers. The controller list is read every
frame, so a controller works when switched on before or during the game. The Home button keeps its
macOS action. There are no back grips (an Xbox Elite controller's paddles are not read), and a
Nintendo controller has not been tested: its face buttons may come out by label rather than by
position. It is tested on the Mac itself, with the procedure in the `client_gamepad_testing` skill.

### Linux Desktop

A controller works when plugged in, before or during the game, and the game plays with the mouse
as usual without one. Under a Steam launch the virtual pad is read if Steam Input wraps the
controller, and the controller itself if not. If nothing happens, look for `GAMEPAD dev` lines in
standard error: `open=EACCES` means this user may not read the device, which udev normally grants to the
active session. WSL has no gamepad drivers and is not a test platform. The evdev decoding is covered by unit tests whose fixtures are the capability
bitmaps of Steam's virtual pad, measured on a Deck, and raw dumps.

X and Y are swapped for Sony's vendor ID only. A Nintendo pad read directly has not been tested, and
its X and Y may come out reversed: its top button should arrive as `BTN_NORTH`, which is `BTN_X`.

### Android

The Android build reads controllers from Android's key and joystick motion events
(`Platforms/Android/GHAndroidGamepadBackend.cs`). The key and axis mapping and each controller's
state are shared files that only Android uses, `GHAndroidGamepadMapping` and `GHAndroidGamepadDevice`
in `GnollHackX/Gamepad/`, and are covered by unit tests. A controller is any device that is not
virtual and reports itself as a gamepad, or as a joystick with an X axis: a USB-C clip-on controller
such as the Backbone One, or a Bluetooth one such as an Xbox controller. Controllers can come and
go during the game. The backend starts a second after the first frame and counts as available from
its first controller, so Settings shows the Controller section once a controller has been seen in
the session. The glyph style follows the USB vendor ID, then the device name. There are no back
grips.

Android reports the right stick and the triggers on different axes for different controllers, so
each controller gets an axis layout from the axes it has:

| Layout | Right stick | Triggers |
|--------|-------------|----------|
| `Standard` | Z/Rz | The trigger axes, or gas and brake |
| `RxRyStick` | Rx/Ry | As `Standard` |
| `LinuxGamepad` | Rx/Ry | Z and Rz, rescaled to 0..1 |

A controller with analog triggers has its L2 and R2 keys ignored. Some controllers send Back and
Menu for their two small buttons; they map to View and Menu.

**What the game consumes.** With **Use Controller** on, the game consumes a controller's mapped
keys and its joystick motion, and every other input reaches Android as usual; a touch ends
controller mode, except on a button drawn on the map (Taps and controller mode, above). With Use
Controller off it consumes nothing. Android then generates fallback keys
for the controller's buttons, which the backend ignores, so the buttons work as Android's own:

| Button | With Use Controller off |
|--------|-------------------------|
| A, Start, L3, R3 | Press the focused control |
| B | Back |
| X | Delete |
| Y | Space, which reaches the game as a key |
| Select (View) | Menu |
| L1, R1, L2, R2 | Nothing |
| Guide | Home |

The Guide button is never consumed, so it goes home whatever the setting.

**Modal pages.** MAUI shows each modal page in a DialogFragment with its own window, whose events
never reach `MainActivity`. `GHAndroidWindowCallback` wraps that window's callback (`WA-MAUI-0013`),
so its key, joystick motion and touch events reach the gamepad code too.

**Interruptions.** The service's `Resync`, after a stalled frame or a change of its gate, keeps
the stored stick and trigger values and keeps a held button silent until it is released.
`InputLost`, from the activity's `OnPause` or from Android's joystick `ACTION_CANCEL` when the
window loses focus (to the notification shade, for example), reports the sticks and triggers
neutral, keeps one that was deflected neutral until it returns inside its release threshold, and
releases the hat at once.

**Text fields.** While a text field is being edited, the input method sees a hardware key before
the game does. In landscape on a phone, input methods use fullscreen extract mode, where the D-pad
moves the text cursor.

**Testing.** Install a Debug build on the phone with USB or wireless debugging on, from
`win\win32\xpl\GnollHackM`, with the Android target framework from `GnollHackM.csproj`:

```powershell
dotnet restore GnollHackM.csproj
dotnet build GnollHackM.csproj -c Debug -f net11.0-android -t:Install
```

`adb` is in the Android SDK's platform-tools. A clip-on controller takes the phone's USB-C port,
so `adb` reaches the phone over Android's Wireless debugging. The log lines are in
[Diagnostics](#diagnostics).

### iOS

The iOS build reads controllers through Apple's GameController framework
(`Platforms/iOS/GHiOSGamepadBackend.cs`), with the framework's managed binding: any controller iOS
supports that has an extended gamepad profile, such as a clip-on controller (the Backbone One), an
Xbox, DualShock 4 or DualSense controller, or a Nintendo Switch controller. Controllers can come and
go during the game. The backend starts a second after the first frame and counts as available from
its first controller, so Settings shows the Controller section once a controller has been seen in
the session. The glyph style follows the profile class, then the product category, then the vendor
name: `GHAppleGamepadMapping` in `GnollHackX/Gamepad/`, a shared file that only iOS uses, covered by
unit tests. There are no back grips: an Xbox Elite controller's paddles are not read. The Home
button and an Xbox controller's Share button keep their iOS actions. A Nintendo controller has not
been tested; the `a="..."` field of its connect line says which button the framework reports as A.

**Reading.** A controller's buttons and axes are resolved once, when it connects, and read every
frame. Connects and disconnects come from the framework's notifications and take effect at the next
frame. Y is inverted, because GameController has +Y up.

**What the game takes.** With **Use Controller** on, the game disables the system gestures of the
Menu and View (Options) buttons, which iOS would otherwise wait for before passing a press on. On
iOS 18 and later it also adds a `GCEventInteraction` to its window while a controller is connected,
so that UIKit does not act on the controller too. With Use Controller off the game ignores the
controller, gives the gestures back and removes the interaction, so iOS and UIKit treat the
controller as they would in any app. iOS 15 to 17 has no such interaction; the
`GAMEPAD ios uikit press` lines show what UIKit received.

**When the controller is held back.** Once a controller has been seen, the game counts its window
as active only while the app is active and no view controller other than its own pages is presented
on top. So Control Center, the notification shade, the app switcher, a system alert, a share sheet,
a file or photo picker and the system browser all hold the controller back, and a button held
through one of them stays silent until it is released. iOS delivers no controller input to an app
in the background.

**The Wiki.** With Use Controller on and a controller seen in the session, the game menu's Wiki
opens in the in-app browser, as on Android, so the controller can browse it. Otherwise it opens the
system browser (`WA-MAUI-0011` in `DEVEL/workarounds/maui.md`). Every other web link opens the
system browser.

**Touch and keys.** A touch in the game's window, except on a button drawn on the map (Taps and controller
mode, above), or a hardware key ends controller mode. A modifier
key or Caps Lock alone does not, and neither does typing on the iOS keyboard.

**Text fields.** A on a text field makes it first responder, which opens the iOS keyboard; with a
hardware keyboard connected the keyboard is not offered, as on Android. In a web page WebKit decides
whether a field focused by script opens the keyboard; if it does not, a tap on the field does.

**Declared support.** `Info.plist` declares controller support with
`GCSupportsControllerUserInteraction` and an `ExtendedGamepad` entry in `GCSupportedGameControllers`.
The framework delivers input without them; they give the App Store listing its controller badge and
the app its button remapping in the iOS Settings app.

**The iPad app on a Mac** runs the same code. The declared support gives it Game Control settings
in macOS, where a player can turn on Controller Emulation, which presents the keyboard and mouse as
a controller. GnollHack reads the keyboard itself there as well.

**Testing.** Build and deploy from Visual Studio, paired to the Mac, to an iPhone or iPad, then
follow "Controller on iOS" in the `client_gamepad_testing` skill. The log lines are in
[Diagnostics](#diagnostics).
