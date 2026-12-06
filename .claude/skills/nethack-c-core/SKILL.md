---
name: nethack-c-core
description: Guidance on modifying the GnollHack C core game logic, headers, and windowing callbacks. Covers the migration from NetHack 3.6.2 K&R style to C99 with ANSI C89 preferences and Allman braces, static variables and the reset_ functions that clear them between games, macro idioms, and key data structures. Read before adding or changing a static variable in C engine code. For level and dungeon data files, see game_data_files.
---

The full skill lives in this repository's tool-neutral agent directory (`.agents/`),
which is shared with other AI coding agents. This file is only a pointer.

Read `.agents/skills/nethack_c_core/SKILL.md` (path relative to the repository root) in full
before proceeding, and follow it. Any `references/` files it links are relative to that
same directory.
