---
name: nethack_c_core
description: Guidance on modifying the GnollHack C core game logic, headers, and windowing callbacks. Covers the migration from NetHack 3.6.2 K&R style to C99 with ANSI C89 preferences and Allman braces, static variables and the reset_ functions that clear them between games, macro idioms, and key data structures. Read before adding or changing a static variable in C engine code. For level and dungeon data files, see game_data_files.
---

# NetHack C Core

## Critical Rules
- **Allman Brace Style**: GnollHack uses Allman brace placement — opening brace on its own line for both functions and control statements (`if`, `for`, `while`, `switch`, etc.).
- **Use ANSI Prototypes**: Always use standard ANSI C89/C99 prototypes and definitions.

### Migration state (what "legacy" means here)

GnollHack moved from NetHack 3.6.2's K&R style to **C99 with some ANSI C89
preferences** and Allman braces. Two different things are often conflated:

- **K&R function definitions are fully eliminated.** None remain anywhere in
  `src/`. The `FDECL` / `NDECL` / `VDECL` macros are still *defined* in
  `include/tradstdc.h`, but they have **zero call sites** — they are dead
  scaffolding. Finding them with grep does not mean the idiom is live. Never
  reintroduce them.
- **Legacy *formatting* still lingers** in places: K&R brace placement, older
  wrapping conventions.

All new code is Allman + C99. Convert legacy brace placement in code you are
already touching, but do not undertake unrelated reformatting passes.
- **4-space indent**, no tabs. `switch` `case` labels unindented.
- **Do NOT use standard library directly** for common operations if a NetHack wrapper exists (e.g., use `alloc()` instead of `malloc()`, `pline()` instead of `printf()`).

## Naming Conventions
- **Functions and variables**: `snake_case` (e.g., `min_npc_appearance_depth`, `signed_glyph`, `layer_flags`)
- **Struct fields**: `snake_case` (e.g., `animation_name`, `number_of_tiles`)
- **`#define` macros**: `ALL_CAPS_WITH_UNDERSCORES` (e.g., `NPC_FLAGS_NO_GENERATION`, `MAX_NPC_SUBTYPES`)
- **Enum values**: `ALL_CAPS_WITH_UNDERSCORES` (e.g., `LAYER_FLOOR`, `MAX_LAYERS`)
- **Single-statement bodies**: Both braced and unbraced are acceptable; use whichever is clearer. Do not use the comma operator to combine multiple assignments in a single-statement body.
- **Comments**: `/* */` is the preferred style for documentation and explanatory
  comments. `//` **is permitted** and is used in thousands of places in `src/`:
  for quick inline notes (`x = 5; //was 3`) and, in particular, for commenting
  out **several consecutive lines** of code, where `//` is generally better than
  `/* */` because it nests safely. `#if 0 ... #endif` is also acceptable for
  disabling a block when that reads more clearly (it appears in ~250 places
  across `src/`). **Do not "fix" existing `//` comments to `/* */`.**

## Key Data Structures
- **`struct monst`**: A monster instance. Tracked in the `fmon` linked list.
- **`struct obj`**: An item instance. Tracked in `invent` (player inventory) or `level.objects` (floor).
- **`struct you` (`u`)**: The player character state (`u.ux`, `u.uy`, `u.uhp`).
- **`dlevel_t` (`level`)**: The current dungeon level state.

## Static Variables and Repeated Runs

The engine is a library, and one process runs many games with it: a new game starts
inside the same loaded library, so nothing is reinitialized by the loader. Every
non-`const` static variable must therefore return to its initial value when a game ends,
or the next run starts with the previous game's leftovers.

- **Define such variables at file scope**, not as `static` locals inside a function: a
  function-local static cannot be reset from outside the function.
- **Reset them in the file's `reset_<name>()` function** (for example `reset_spells()` in
  `spell.c`, `reset_cmd()` in `cmd.c`), to exactly the value they are initialized with.
- **If the file has no reset function, add one**, declare it in `include/extern.h`, and
  call it from `reset_remaining_static_variables()` in `src/end.c`, which runs the reset
  functions of every file when a game ends.
- `static const` tables need nothing. A cache that is "always rewritten before it is read"
  still gets reset: the reset is what makes a second run start like the first one.
- **Exception: return buffers.** A `static char` buffer whose pointer the function returns
  (`static char buf[BUFSZ];`) may stay inside the function and needs no reset. Every call
  rewrites it before returning it, and its contents mean nothing once the caller has used
  them, so nothing carries over to the next game. Unlike a cache, it is never read back by
  the function itself. These buffers are legacy code inherited from NetHack and acceptable
  as such, but they are not a pattern new code normally uses.
- **Exception: the engine thread's own state.** The jump state in `gnhunix.c` that lets the engine
  thread return to its caller (`engine_return_buf` and its three companions) is thread-local, not
  static. Every game runs on a new thread, so it starts from its initial values in every game. It
  must not be reset from `reset_remaining_static_variables()`: `reset_game()` runs before
  `gnollhack_exit()`, which still needs it.

## Window Procs (`winprocs.h`)
- The C core does not know about MAUI or Windows. It communicates via function pointers in `window_procs`.
- `display_nhwindow`, `putstr`, `getlin`: Examples of callbacks implemented in `libshare` and forwarded to C#.

## Macros & Idioms
- **`pline(format, ...)`**: Print a message to the top message log.
- **`rn2(n)`**: Random integer `0` to `n-1`.
- **`d(n, x)`**: Roll `n` dice with `x` sides.
- **`DEADMONSTER(mtmp)`**: Check if a monster has been killed but not yet removed from the list.
- **`STR18(x)` / `STR19(x)`**: Macros used to manage strength values beyond 18 (defined in `attrib.h`).
  - `STR18(x)` equals `18 + x`. It is used for AD&D-style 18/xx percentile strengths. For example, `STR18(100)` equals `118` and is displayed as `18/**`.
  - `STR19(x)` equals `100 + x`. It is used for linear strength values from 19 to 25. For example, `STR19(25)` equals `125`.
  - Display logic (in `botl.c`) handles values > 118 by subtracting 100 (`st - 100`), which is why `STR19(x)` smoothly displays exactly as `x` (e.g., `119 - 100 = 19`).

## Spelling
- **Archaeologist**: Always prefer the spelling "Archaeologist" (with the 'a' in the middle) instead of "Archeologist" throughout the codebase, documentation, and wiki.
