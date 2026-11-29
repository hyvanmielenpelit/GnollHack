/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    you.h    $NHDT-Date: 1547514642 2019/01/15 01:10:42 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.35 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2016. */
/* GnollHack may be freely redistributed.  See license for details. */

#ifndef YOU_H
#define YOU_H

#include "config.h"
#include "attrib.h"
#include "dungeon.h"
#include "flag.h"
#include "general.h"
#include "monst.h"
#include "prop.h" /* (needed here for util/makedefs.c) */
#include "skills.h"
#include <time.h>

enum role_types
{
    ROLE_ARCHAEOLOGIST = 0,
    ROLE_BARBARIAN,
    ROLE_CAVEMAN,
    ROLE_HEALER,
    ROLE_KNIGHT,
    ROLE_MONK,
    ROLE_PRIEST,
    ROLE_ROGUE,
    ROLE_RANGER,
    ROLE_SAMURAI,
    ROLE_TOURIST,
    ROLE_VALKYRIE,
    ROLE_WIZARD,
    NUM_ROLES
};


enum race_types
{
    RACE_HUMAN = 0,
    RACE_ELF,
    RACE_DWARF,
    RACE_GNOLL,
    RACE_ORC,
    NUM_RACES
};


enum gender_types
{
    GENDER_MALE = 0,
    GENDER_FEMALE,
    GENDER_NEUTER
};

/*** Substructures ***/

struct RoleName {
    const char *m; /* name when character is male */
    const char *f; /* when female; null if same as male */
};

struct RoleAdvance {
    /* "fix" is the fixed amount, "rnd" is the random amount */
    schar infix, inrnd; /* at character initialization */
    schar lofix, lornd; /* gained per level <  urole.xlev */
    schar hifix, hirnd; /* gained per level >= urole.xlev */
};

struct u_have {
    uint64_t bitflags;
#define UHAVE_BITFLAG_NONE          0x00000000UL
#define UHAVE_BITFLAG_AMULET        0x00000001UL
#define UHAVE_BITFLAG_BELL          0x00000002UL
#define UHAVE_BITFLAG_BOOK          0x00000004UL
#define UHAVE_BITFLAG_MENORAH       0x00000008UL
#define UHAVE_BITFLAG_QUESTART      0x00000010UL
#define UHAVE_BITFLAG_PRIME_CODEX   0x00000020UL
};

#define get_flag(flags, bit) (((flags) & (bit)) != 0UL)
#define set_flag(flags, bit, value) ((value) ? ((flags) |= (bit)) : ((flags) &= ~(bit)))
#define toggle_flag(flags, bit) ((flags) ^= (bit))

#define is_uhave_amulet()                       get_flag(u.uhave.bitflags, UHAVE_BITFLAG_AMULET)
#define set_uhave_amulet(v)                     set_flag(u.uhave.bitflags, UHAVE_BITFLAG_AMULET, (v))
#define is_uhave_bell()                         get_flag(u.uhave.bitflags, UHAVE_BITFLAG_BELL)
#define set_uhave_bell(v)                       set_flag(u.uhave.bitflags, UHAVE_BITFLAG_BELL, (v))
#define is_uhave_book()                         get_flag(u.uhave.bitflags, UHAVE_BITFLAG_BOOK)
#define set_uhave_book(v)                       set_flag(u.uhave.bitflags, UHAVE_BITFLAG_BOOK, (v))
#define is_uhave_menorah()                      get_flag(u.uhave.bitflags, UHAVE_BITFLAG_MENORAH)
#define set_uhave_menorah(v)                    set_flag(u.uhave.bitflags, UHAVE_BITFLAG_MENORAH, (v))
#define is_uhave_questart()                     get_flag(u.uhave.bitflags, UHAVE_BITFLAG_QUESTART)
#define set_uhave_questart(v)                   set_flag(u.uhave.bitflags, UHAVE_BITFLAG_QUESTART, (v))
#define is_uhave_prime_codex()                  get_flag(u.uhave.bitflags, UHAVE_BITFLAG_PRIME_CODEX)
#define set_uhave_prime_codex(v)                set_flag(u.uhave.bitflags, UHAVE_BITFLAG_PRIME_CODEX, (v))

struct u_event {
    uint64_t bitflags;
#define UEVENT_BITFLAG_NONE                      0x00000000UL
#define UEVENT_BITFLAG_MINOR_ORACLE              0x00000001UL
#define UEVENT_BITFLAG_MAJOR_ORACLE              0x00000002UL
#define UEVENT_BITFLAG_READ_TRIBUTE              0x00000004UL
#define UEVENT_BITFLAG_QCALLED                   0x00000008UL
#define UEVENT_BITFLAG_QEXPELLED                 0x00000010UL
#define UEVENT_BITFLAG_QCOMPLETED                0x00000020UL
#define UEVENT_BITFLAG_UOPENED_DBRIDGE           0x00000040UL
#define UEVENT_BITFLAG_INVOKED                   0x00000080UL
#define UEVENT_BITFLAG_GEHENNOM_ENTERED          0x00000100UL
#define UEVENT_BITFLAG_MODRON_PORTAL_HINT        0x00000200UL
#define UEVENT_BITFLAG_MODRON_PLANE_ENTERED      0x00000400UL
#define UEVENT_BITFLAG_BOVINE_PORTAL_HINT        0x00000800UL
#define UEVENT_BITFLAG_HELLISH_PASTURES_ENTERED  0x00001000UL
#define UEVENT_BITFLAG_QUANTUM_PORTAL_HINT       0x00002000UL
#define UEVENT_BITFLAG_LARGE_CIRCULAR_DGN_ENT    0x00004000UL
#define UEVENT_BITFLAG_POLYMORPH_TRAP_WARNING    0x00008000UL
#define UEVENT_BITFLAG_UKILLED_WIZARD            0x00010000UL
#define UEVENT_BITFLAG_UVIBRATED                 0x00020000UL
#define UEVENT_BITFLAG_ASCENDED                  0x00040000UL
#define UEVENT_BITFLAG_ROLE_ACHIEVEMENT_1        0x00080000UL
#define UEVENT_BITFLAG_ROLE_ACHIEVEMENT_2        0x00100000UL
#define UEVENT_BITFLAG_ELBERETH_KNOWN            0x00200000UL
#define UEVENT_BITFLAG_INVOCATION_RITUAL_KNOWN   0x00400000UL
#define UEVENT_BITFLAG_HEARD_OF_INVOCATION       0x00800000UL

    uchar uheard_tune;
    uchar uhand_of_elbereth;
    unsigned ranks_attained;
};

#define is_uevent_minor_oracle()                get_flag(u.uevent.bitflags, UEVENT_BITFLAG_MINOR_ORACLE)
#define set_uevent_minor_oracle(v)              set_flag(u.uevent.bitflags, UEVENT_BITFLAG_MINOR_ORACLE, (v))
#define is_uevent_major_oracle()                get_flag(u.uevent.bitflags, UEVENT_BITFLAG_MAJOR_ORACLE)
#define set_uevent_major_oracle(v)              set_flag(u.uevent.bitflags, UEVENT_BITFLAG_MAJOR_ORACLE, (v))
#define is_uevent_read_tribute()                get_flag(u.uevent.bitflags, UEVENT_BITFLAG_READ_TRIBUTE)
#define set_uevent_read_tribute(v)              set_flag(u.uevent.bitflags, UEVENT_BITFLAG_READ_TRIBUTE, (v))
#define is_uevent_qcalled()                     get_flag(u.uevent.bitflags, UEVENT_BITFLAG_QCALLED)
#define set_uevent_qcalled(v)                   set_flag(u.uevent.bitflags, UEVENT_BITFLAG_QCALLED, (v))
#define is_uevent_qexpelled()                   get_flag(u.uevent.bitflags, UEVENT_BITFLAG_QEXPELLED)
#define set_uevent_qexpelled(v)                 set_flag(u.uevent.bitflags, UEVENT_BITFLAG_QEXPELLED, (v))
#define is_uevent_qcompleted()                  get_flag(u.uevent.bitflags, UEVENT_BITFLAG_QCOMPLETED)
#define set_uevent_qcompleted(v)                set_flag(u.uevent.bitflags, UEVENT_BITFLAG_QCOMPLETED, (v))
#define is_uevent_uopened_dbridge()             get_flag(u.uevent.bitflags, UEVENT_BITFLAG_UOPENED_DBRIDGE)
#define set_uevent_uopened_dbridge(v)           set_flag(u.uevent.bitflags, UEVENT_BITFLAG_UOPENED_DBRIDGE, (v))
#define is_uevent_invoked()                     get_flag(u.uevent.bitflags, UEVENT_BITFLAG_INVOKED)
#define set_uevent_invoked(v)                   set_flag(u.uevent.bitflags, UEVENT_BITFLAG_INVOKED, (v))
#define is_uevent_gehennom_entered()            get_flag(u.uevent.bitflags, UEVENT_BITFLAG_GEHENNOM_ENTERED)
#define set_uevent_gehennom_entered(v)          set_flag(u.uevent.bitflags, UEVENT_BITFLAG_GEHENNOM_ENTERED, (v))
#define is_uevent_modron_portal_hint()          get_flag(u.uevent.bitflags, UEVENT_BITFLAG_MODRON_PORTAL_HINT)
#define set_uevent_modron_portal_hint(v)        set_flag(u.uevent.bitflags, UEVENT_BITFLAG_MODRON_PORTAL_HINT, (v))
#define is_uevent_modron_plane_entered()        get_flag(u.uevent.bitflags, UEVENT_BITFLAG_MODRON_PLANE_ENTERED)
#define set_uevent_modron_plane_entered(v)      set_flag(u.uevent.bitflags, UEVENT_BITFLAG_MODRON_PLANE_ENTERED, (v))
#define is_uevent_bovine_portal_hint()          get_flag(u.uevent.bitflags, UEVENT_BITFLAG_BOVINE_PORTAL_HINT)
#define set_uevent_bovine_portal_hint(v)        set_flag(u.uevent.bitflags, UEVENT_BITFLAG_BOVINE_PORTAL_HINT, (v))
#define is_uevent_hellish_pastures_entered()    get_flag(u.uevent.bitflags, UEVENT_BITFLAG_HELLISH_PASTURES_ENTERED)
#define set_uevent_hellish_pastures_entered(v)  set_flag(u.uevent.bitflags, UEVENT_BITFLAG_HELLISH_PASTURES_ENTERED, (v))
#define is_uevent_quantum_portal_hint()         get_flag(u.uevent.bitflags, UEVENT_BITFLAG_QUANTUM_PORTAL_HINT)
#define set_uevent_quantum_portal_hint(v)       set_flag(u.uevent.bitflags, UEVENT_BITFLAG_QUANTUM_PORTAL_HINT, (v))
#define is_uevent_large_circular_dgn_entered()  get_flag(u.uevent.bitflags, UEVENT_BITFLAG_LARGE_CIRCULAR_DGN_ENT)
#define set_uevent_large_circular_dgn_entered(v) set_flag(u.uevent.bitflags, UEVENT_BITFLAG_LARGE_CIRCULAR_DGN_ENT, (v))
#define is_uevent_polymorph_trap_warning()      get_flag(u.uevent.bitflags, UEVENT_BITFLAG_POLYMORPH_TRAP_WARNING)
#define set_uevent_polymorph_trap_warning(v)    set_flag(u.uevent.bitflags, UEVENT_BITFLAG_POLYMORPH_TRAP_WARNING, (v))
#define is_uevent_ukilled_wizard()              get_flag(u.uevent.bitflags, UEVENT_BITFLAG_UKILLED_WIZARD)
#define set_uevent_ukilled_wizard(v)            set_flag(u.uevent.bitflags, UEVENT_BITFLAG_UKILLED_WIZARD, (v))
#define is_uevent_uvibrated()                   get_flag(u.uevent.bitflags, UEVENT_BITFLAG_UVIBRATED)
#define set_uevent_uvibrated(v)                 set_flag(u.uevent.bitflags, UEVENT_BITFLAG_UVIBRATED, (v))
#define is_uevent_ascended()                    get_flag(u.uevent.bitflags, UEVENT_BITFLAG_ASCENDED)
#define set_uevent_ascended(v)                  set_flag(u.uevent.bitflags, UEVENT_BITFLAG_ASCENDED, (v))
#define is_uevent_role_achievement_1()          get_flag(u.uevent.bitflags, UEVENT_BITFLAG_ROLE_ACHIEVEMENT_1)
#define set_uevent_role_achievement_1(v)        set_flag(u.uevent.bitflags, UEVENT_BITFLAG_ROLE_ACHIEVEMENT_1, (v))
#define is_uevent_role_achievement_2()          get_flag(u.uevent.bitflags, UEVENT_BITFLAG_ROLE_ACHIEVEMENT_2)
#define set_uevent_role_achievement_2(v)        set_flag(u.uevent.bitflags, UEVENT_BITFLAG_ROLE_ACHIEVEMENT_2, (v))
#define is_uevent_elbereth_known()              get_flag(u.uevent.bitflags, UEVENT_BITFLAG_ELBERETH_KNOWN)
#define set_uevent_elbereth_known(v)            set_flag(u.uevent.bitflags, UEVENT_BITFLAG_ELBERETH_KNOWN, (v))
#define is_uevent_invocation_ritual_known()     get_flag(u.uevent.bitflags, UEVENT_BITFLAG_INVOCATION_RITUAL_KNOWN)
#define set_uevent_invocation_ritual_known(v)   set_flag(u.uevent.bitflags, UEVENT_BITFLAG_INVOCATION_RITUAL_KNOWN, (v))
#define is_uevent_heard_of_invocation_ritual()  get_flag(u.uevent.bitflags, UEVENT_BITFLAG_HEARD_OF_INVOCATION)
#define set_uevent_heard_of_invocation_ritual(v) set_flag(u.uevent.bitflags, UEVENT_BITFLAG_HEARD_OF_INVOCATION, (v))

struct u_achieve {
    uint64_t bitflags;
#define UACHIEVE_BITFLAG_NONE                        0x00000000UL
#define UACHIEVE_BITFLAG_AMULET                      0x00000001UL
#define UACHIEVE_BITFLAG_BELL                        0x00000002UL
#define UACHIEVE_BITFLAG_BOOK                        0x00000004UL
#define UACHIEVE_BITFLAG_MENORAH                     0x00000008UL
#define UACHIEVE_BITFLAG_PRIME_CODEX                 0x00000010UL
#define UACHIEVE_BITFLAG_ENTER_GEHENNOM              0x00000020UL
#define UACHIEVE_BITFLAG_ASCENDED                    0x00000040UL
#define UACHIEVE_BITFLAG_MINES_LUCKSTONE             0x00000080UL
#define UACHIEVE_BITFLAG_FINISH_SOKOBAN              0x00000100UL
#define UACHIEVE_BITFLAG_KILLED_MEDUSA               0x00000200UL
#define UACHIEVE_BITFLAG_KILLED_YACC                 0x00000400UL
#define UACHIEVE_BITFLAG_CONSULTED_ORACLE            0x00000800UL
#define UACHIEVE_BITFLAG_READ_DISCWORLD_NOVEL        0x00001000UL
#define UACHIEVE_BITFLAG_ENTERED_GNOMISH_MINES       0x00002000UL
#define UACHIEVE_BITFLAG_ENTERED_MINE_TOWN           0x00004000UL
#define UACHIEVE_BITFLAG_ENTERED_SHOP                0x00008000UL
#define UACHIEVE_BITFLAG_ENTERED_TEMPLE              0x00010000UL
#define UACHIEVE_BITFLAG_ENTERED_SOKOBAN             0x00020000UL
#define UACHIEVE_BITFLAG_ENTERED_BIGROOM             0x00040000UL
#define UACHIEVE_BITFLAG_LEARNED_CASTLE_TUNE         0x00080000UL
#define UACHIEVE_BITFLAG_ENTERED_CIRCULAR_DGN        0x00100000UL
#define UACHIEVE_BITFLAG_ENTERED_PLANE_OF_MODRON     0x00200000UL
#define UACHIEVE_BITFLAG_ENTERED_HELLISH_PASTURES    0x00400000UL
#define UACHIEVE_BITFLAG_ENTERED_PLANES              0x00800000UL
#define UACHIEVE_BITFLAG_ENTERED_ASTRAL              0x01000000UL
#define UACHIEVE_BITFLAG_ROLE_ACHIEVEMENT            0x02000000UL
#define UACHIEVE_BITFLAG_CROWNED                     0x04000000UL
#define UACHIEVE_BITFLAG_KILLED_DEMOGORGON           0x08000000UL
};

#define is_uachieve_amulet()                    get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_AMULET)
#define set_uachieve_amulet(v)                  set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_AMULET, (v))
#define is_uachieve_bell()                      get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_BELL)
#define set_uachieve_bell(v)                    set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_BELL, (v))
#define is_uachieve_book()                      get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_BOOK)
#define set_uachieve_book(v)                    set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_BOOK, (v))
#define is_uachieve_menorah()                   get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_MENORAH)
#define set_uachieve_menorah(v)                 set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_MENORAH, (v))
#define is_uachieve_prime_codex()               get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_PRIME_CODEX)
#define set_uachieve_prime_codex(v)             set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_PRIME_CODEX, (v))
#define is_uachieve_enter_gehennom()            get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTER_GEHENNOM)
#define set_uachieve_enter_gehennom(v)          set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTER_GEHENNOM, (v))
#define is_uachieve_ascended()                  get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ASCENDED)
#define set_uachieve_ascended(v)                set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ASCENDED, (v))
#define is_uachieve_mines_luckstone()           get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_MINES_LUCKSTONE)
#define set_uachieve_mines_luckstone(v)         set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_MINES_LUCKSTONE, (v))
#define is_uachieve_finish_sokoban()            get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_FINISH_SOKOBAN)
#define set_uachieve_finish_sokoban(v)          set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_FINISH_SOKOBAN, (v))
#define is_uachieve_killed_medusa()             get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_MEDUSA)
#define set_uachieve_killed_medusa(v)           set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_MEDUSA, (v))
#define is_uachieve_killed_yacc()               get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_YACC)
#define set_uachieve_killed_yacc(v)             set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_YACC, (v))
#define is_uachieve_consulted_oracle()          get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_CONSULTED_ORACLE)
#define set_uachieve_consulted_oracle(v)        set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_CONSULTED_ORACLE, (v))
#define is_uachieve_read_discworld_novel()      get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_READ_DISCWORLD_NOVEL)
#define set_uachieve_read_discworld_novel(v)    set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_READ_DISCWORLD_NOVEL, (v))
#define is_uachieve_entered_gnomish_mines()     get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_GNOMISH_MINES)
#define set_uachieve_entered_gnomish_mines(v)   set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_GNOMISH_MINES, (v))
#define is_uachieve_entered_mine_town()         get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_MINE_TOWN)
#define set_uachieve_entered_mine_town(v)       set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_MINE_TOWN, (v))
#define is_uachieve_entered_shop()              get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_SHOP)
#define set_uachieve_entered_shop(v)            set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_SHOP, (v))
#define is_uachieve_entered_temple()            get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_TEMPLE)
#define set_uachieve_entered_temple(v)          set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_TEMPLE, (v))
#define is_uachieve_entered_sokoban()           get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_SOKOBAN)
#define set_uachieve_entered_sokoban(v)         set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_SOKOBAN, (v))
#define is_uachieve_entered_bigroom()           get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_BIGROOM)
#define set_uachieve_entered_bigroom(v)         set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_BIGROOM, (v))
#define is_uachieve_learned_castle_tune()       get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_LEARNED_CASTLE_TUNE)
#define set_uachieve_learned_castle_tune(v)     set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_LEARNED_CASTLE_TUNE, (v))
#define is_uachieve_entered_large_circular_dungeon() get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_CIRCULAR_DGN)
#define set_uachieve_entered_large_circular_dungeon(v) set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_CIRCULAR_DGN, (v))
#define is_uachieve_entered_plane_of_modron()   get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_PLANE_OF_MODRON)
#define set_uachieve_entered_plane_of_modron(v) set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_PLANE_OF_MODRON, (v))
#define is_uachieve_entered_hellish_pastures()  get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_HELLISH_PASTURES)
#define set_uachieve_entered_hellish_pastures(v) set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_HELLISH_PASTURES, (v))
#define is_uachieve_entered_elemental_planes()  get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_PLANES)
#define set_uachieve_entered_elemental_planes(v) set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_PLANES, (v))
#define is_uachieve_entered_astral_plane()      get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_ASTRAL)
#define set_uachieve_entered_astral_plane(v)    set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ENTERED_ASTRAL, (v))
#define is_uachieve_role_achievement()          get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ROLE_ACHIEVEMENT)
#define set_uachieve_role_achievement(v)        set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_ROLE_ACHIEVEMENT, (v))
#define is_uachieve_crowned()                   get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_CROWNED)
#define set_uachieve_crowned(v)                 set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_CROWNED, (v))
#define is_uachieve_killed_demogorgon()         get_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_DEMOGORGON)
#define set_uachieve_killed_demogorgon(v)       set_flag(u.uachieve.bitflags, UACHIEVE_BITFLAG_KILLED_DEMOGORGON, (v))

enum kill_hints
{
    HINT_KILLED_NO_KILLER = 0,
    HINT_KILLED_COCKATRICE,
    HINT_KILLED_TOUCHED_COCKATRICE,
    HINT_KILLED_TOUCHED_COCKATRICE_CORPSE,
    HINT_KILLED_ATE_COCKATRICE_CORPSE,
    HINT_KILLED_HIT_BY_COCKATRICE_CORPSE,
    HINT_KILLED_DROWNED,
    HINT_KILLED_DROWNED_BY_MONSTER,
    HINT_KILLED_SUFFOCATION,
    HINT_KILLED_SUFFOCATION_BY_BEING_BURIED,
    HINT_KILLED_ITEM_STRANGULATION,
    HINT_KILLED_MONSTER_STRANGULATION,
    HINT_KILLED_DISINTEGRATION_RAY,
    HINT_KILLED_PETRIFICATION_RAY,
    HINT_KILLED_MEDUSA_GAZE,
    HINT_KILLED_TOUCH_OF_DEATH,
    HINT_KILLED_DEATH_RAY,
    HINT_KILLED_MUMMY_ROT,
    HINT_KILLED_FOOD_POISONING,
    HINT_KILLED_TERMINAL_ILLNESS,
    HINT_KILLED_SLIMED,
    HINT_KILLED_PETRIFICATION,
    HINT_KILLED_OLD_CORPSE,
    HINT_KILLED_TAINTED_CORPSE,
    HINT_KILLED_SICKENING_CORPSE,
    HINT_KILLED_POTION_OF_SICKNESS,
    HINT_KILLED_MUMMY_ROTTED_CORPSE,
    HINT_KILLED_ILLNESS_FROM_CURSED_UNICORN_HORN,
    HINT_KILLED_ATE_GREEN_SLIME,
    HINT_KILLED_GENOCIDED_PLAYER,
    HINT_KILLED_STARVATION,
    HINT_KILLED_BRAINLESSNESS,
    NUM_KILL_HINTS
};

#define NUM_KILL_HINT_ULONGS 2
struct u_hint {
    uint64_t kill_hints_given[NUM_KILL_HINT_ULONGS]; //One bit per kill hint enum, now up to 128

    boolean ate_rotten_corpse; 
    boolean ate_tainted_corpse;
    boolean ate_poisonous_corpse;
    boolean ate_sickening_corpse;
    boolean ate_mummy_rotted_corpse;
    boolean ate_hallucinating_corpse;
    boolean ate_stunning_corpse;
    boolean ate_polymorphing_corpse;

    boolean ate_tainted_food;
    boolean ate_poisonous_food;
    boolean ate_sickening_food;
    boolean ate_hallucinating_food;
    boolean poisoned_by_fountain;
    boolean drank_potion_of_sickness;
    boolean drank_potion_of_poison;
    boolean drank_potion_of_paralysis_or_sleep;

    boolean drank_potion_of_hallucination;
    boolean polymorphed_by_trap;
    boolean being_drowned;
    boolean being_strangled_by_item;
    boolean being_strangled_by_monster;
    boolean paralyzed_by_thrown_potion;
    boolean fell_asleep_by_thrown_potion;
    boolean fell_asleep_by_trap;

    boolean got_level_drained;
    boolean damaged_by_passive_fire;
    boolean damaged_by_passive_electricity;
    boolean monster_revived;
    boolean got_grabbed;
    boolean stuff_got_stolen;
    boolean stuff_got_stolen_by_harpy;
    boolean paralyzed_by_floating_eye; //Passive defense

    boolean paralyzed_by_cube; //Passive defense
    boolean paralyzed_by_monster;
    boolean got_hungry;
    boolean got_weak;
    boolean got_fainting;
    boolean low_hit_points;
    boolean got_mobbed;
    boolean got_digested;

    boolean brain_got_eaten;
    boolean items_destroyed_by_shock;
    boolean items_destroyed_by_fire;
    boolean items_destroyed_by_cold;
    boolean bag_destroyed_by_cancellation;
    boolean got_burdened;
    boolean got_food_poisoning;
    boolean got_mummy_rot;

    boolean got_sliming;
    boolean got_stoning;
    boolean got_stunned;
    boolean got_terminal_illness;
    boolean pet_got_mummy_rot;
    boolean elbereth;
    boolean secret_doors_and_corridors;
    boolean closed_for_inventory;

    boolean reserved1;
    boolean reserved2;
    boolean reserved3;
    boolean reserved4;
    boolean reserved5;
    boolean reserved6;
    boolean reserved7;
    boolean reserved8;
};

struct u_realtime {
    int64_t realtime;     /* accumulated playing time in seconds */
    int64_t start_timing; /* time game was started or restored or 'realtime'
                            was last updated (savegamestate for checkpoint) */
    int64_t finish_time;  /* end of 'realtime' interval: time of save or
                            end of game; used for topten/logfile/xlogfile */
};

/* KMH, conduct --
 * These are voluntary challenges.  Each field denotes the number of
 * times a challenge has been violated.
 */
struct u_conduct {     /* number of times... */
    int64_t unvegetarian; /* eaten any animal */
    int64_t unvegan;      /* ... or any animal byproduct */
    int64_t food;         /* ... or any comestible */
    int64_t gnostic;      /* used prayer, priest, or altar */
    int64_t weaphit;      /* hit a monster with a weapon */
    int64_t killer;       /* killed a monster yourself */
    int64_t literate;     /* read something (other than BotD) */
    int64_t polypiles;    /* polymorphed an object */
    int64_t polyselfs;    /* transformed yourself */
    int64_t wishes;       /* used a wish */
    int64_t wisharti;     /* wished for an artifact */

    /* New conducts */
    int64_t genocides;     /* genocided a monster */
    int64_t elbereths;     /* wrote Elbereth */
    int64_t conflicts;     /* caused conflict */
    int64_t pets;          /* number of pets acquired */

    /* Reserved */
    int64_t reserved2;    /* reserved for new conducts */
    int64_t reserved3;    /* reserved for new conducts */
    int64_t reserved4;    /* reserved for new conducts */
    int64_t reserved5;    /* reserved for new conducts */
    int64_t reserved6;    /* reserved for new conducts */
    int64_t reserved7;    /* reserved for new conducts */
    int64_t reserved8;    /* reserved for new conducts */
};

struct u_roleplay {
    boolean blind;  /* permanently blind */
    boolean nudist; /* has not worn any armor, ever */
    int64_t numbones;  /* # of bones files loaded  */
};

#define MAX_TRAIT_DESCRIPTIONS 5
#define RANK_MIN_THRESHOLD 2
#define RANK_ADD_CONSTANT 2
#define RANK_LEVEL_INCREMENT 4
#define NUM_RANKS 9

/*** Unified structure containing role information ***/
struct Role {
    /*** Strings that name various things ***/
    struct RoleName name;    /* the role's name (from u_init.c) */
    struct RoleName rank[NUM_RANKS]; /* names for experience levels (from botl.c) */
    const char *lgod, *ngod, *cgod; /* god names (from pray.c) */
    const char *filecode;           /* abbreviation for use in file names */
    const char *homebase; /* quest leader's location (from questpgr.c) */
    const char *intermed; /* quest intermediate goal (from questpgr.c) */
    short rolenum; /* increasing id number of the role */
    const char* desciption;
    const char *trait_descriptions[MAX_TRAIT_DESCRIPTIONS]; /* Up to five descriptions of various role advantages and disadvantages */
    /*** Indices of important monsters and objects ***/
    short monsternum, /* index (PM_) (botl.c) */
        petnum,    /* PM_ of preferred pet (NON_PM == random) */
        ldrnum,    /* PM_ of quest leader (questpgr.c) */
        guardnum,  /* PM_ of quest guardians (questpgr.c) */
        neminum,   /* PM_ of quest nemesis (questpgr.c) */
        enemy1num, /* specific quest enemies (NON_PM == random) */
        enemy2num;
    char enemy1sym, /* quest enemies by class (S_) */
        enemy2sym;
    short questarti; /* index (ART_) of quest artifact (questpgr.c) */

    /*** Bitmasks ***/
    uint64_t allow;                  /* bit mask of allowed variations */
#define ROLE_ALIGNMENT_TILES  0x80000000UL     /* has alignment-specific tiles */
#define ROLE_GENDMASK         0x70000000UL     /* allowable genders */
#define ROLE_MALE             0x10000000UL
#define ROLE_FEMALE           0x20000000UL
#define ROLE_NEUTER           0x40000000UL
#define ROLE_RACEMASK         0x0ffffff8UL     /* allowable races 0x0ffffff8*/
#define ROLE_ALIGNMASK AM_MASK    /* allowable alignments */
#define ROLE_LAWFUL    AM_LAWFUL
#define ROLE_NEUTRAL   AM_NEUTRAL
#define ROLE_CHAOTIC   AM_CHAOTIC

    /*** Attributes (from attrib.c and exper.c) ***/
    xchar attrbase[A_MAX];    /* lowest initial attributes */
    xchar attrdist[A_MAX];    /* distribution of initial attributes */
    struct RoleAdvance hpadv; /* hit point advancement */
    struct RoleAdvance enadv; /* energy advancement */
    xchar xlev;               /* cutoff experience level */
    xchar initrecord;         /* initial alignment record */

    /*** Spell statistics (from spell.c) ***/
    int spelarmr; /* Except for monks, penalty for wearing metal armour */

    /*** Properties in variable-length arrays ***/
    /* intrinsics (see attrib.c) */
    /* initial inventory (see u_init.c) */
    /* skills (see u_init.c) */

    /*** Don't forget to add... ***/
    /* quest leader, guardians, nemesis (monst.c) */
    /* quest artifact (artilist.h) */
    /* quest dungeon definition (dat/Xyz.dat) */
    /* quest text (dat/quest.txt) */
    /* dictionary entries (dat/data.bas) */
    
    int skill_advance_levels[P_NUM_SKILLS][MAX_SKILL_LEVELS];
};

extern const struct Role roles[]; /* table of available roles */
extern struct Role urole;
#define Role_if(X) (urole.monsternum == (X))
#define Role_switch (urole.monsternum)

/* used during initialization for race, gender, and alignment
   as well as for character class */
#define ROLE_NONE (-1)
#define ROLE_RANDOM (-2)
/*** Unified structure specifying race information ***/

struct Race {
    /*** Strings that name various things ***/
    const char *noun;           /* noun ("human", "elf") */
    const char *adj;            /* adjective ("human", "elven") */
    const char *coll;           /* collective ("humanity", "elvenkind") */
    const char *filecode;       /* code for filenames */
    struct RoleName individual; /* individual as a noun ("man", "elf") */
    short racenum; /* increasing id number of the race */

    const char* desciption;
    const char *trait_descriptions[MAX_TRAIT_DESCRIPTIONS]; /* Up to five descriptions of various race advantages and disadvantages */

    /*** Indices of important monsters and objects ***/
    short monsternum, /* PM_ as monster */
        mummynum,  /* PM_ as a mummy */
        zombienum; /* PM_ as a zombie */

    /*** Bitmasks ***/
    uint64_t allow;    /* bit mask of allowed variations */
    uint64_t selfmask, /* your own race's bit mask */
        lovemask,   /* bit mask of always peaceful */
        hatemask;   /* bit mask of always hostile */

    /*** Attributes ***/
    xchar attrmin[A_MAX];     /* minimum allowable attribute */
    xchar attrmax[A_MAX];     /* maximum allowable attribute */
    struct RoleAdvance hpadv; /* hit point advancement */
    struct RoleAdvance enadv; /* energy advancement */
#if 0 /* DEFERRED */
    int   nv_range;           /* night vision range */
    int   xray_range;         /* X-ray vision range */
#endif

    /*** Properties in variable-length arrays ***/
    /* intrinsics (see attrib.c) */

    /*** Don't forget to add... ***/
    /* quest leader, guardians, nemesis (monst.c) */
    /* quest dungeon definition (dat/Xyz.dat) */
    /* quest text (dat/quest.txt) */
    /* dictionary entries (dat/data.bas) */
};

extern const struct Race races[]; /* Table of available races */
extern struct Race urace;
#define Race_if(X) (urace.monsternum == (X))
#define Race_switch (urace.monsternum)

/*** Unified structure specifying gender information ***/
struct Gender {
    const char *adj;      /* male/female/neuter */
    const char *he;       /* he/she/it */
    const char *him;      /* him/her/it */
    const char *his;      /* his/her/its */
    const char *filecode; /* file code */
    uint64_t allow;  /* equivalent ROLE_ mask */
    const char* desciption;
};
#define ROLE_GENDERS 2    /* number of permitted player genders
                             increment to 3 if you allow neuter roles */

extern const struct Gender genders[]; /* table of available genders */
/* pronouns for the hero */
#define uhe()      (genders[flags.female ? 1 : 0].he)
#define uhim()     (genders[flags.female ? 1 : 0].him)
#define uhis()     (genders[flags.female ? 1 : 0].his)
/* corresponding pronouns for monsters; yields "it" when mtmp can't be seen */
#define mhe(mtmp)  (genders[pronoun_gender(mtmp, FALSE)].he)
#define mhim(mtmp) (genders[pronoun_gender(mtmp, FALSE)].him)
#define mhis(mtmp) (genders[pronoun_gender(mtmp, FALSE)].his)
/* override "it" if reason is lack of visibility rather than neuter species */
#define noit_mhe(mtmp)  (genders[pronoun_gender(mtmp, TRUE)].he)
#define noit_mhim(mtmp) (genders[pronoun_gender(mtmp, TRUE)].him)
#define noit_mhis(mtmp) (genders[pronoun_gender(mtmp, TRUE)].his)

/*** Unified structure specifying alignment information ***/
struct Align {
    const char *noun;     /* law/balance/chaos */
    const char *adj;      /* lawful/neutral/chaotic */
    const char *filecode; /* file code */
    uint64_t allow;  /* equivalent ROLE_ mask */
    aligntyp value;       /* equivalent A_ value */
    const char* desciption;
};
#define ROLE_ALIGNS 3     /* number of permitted player alignments */

extern const struct Align aligns[]; /* table of available alignments */

enum utraptypes {
    TT_NONE       = 0,
    TT_BEARTRAP   = 1,
    TT_PIT        = 2,
    TT_WEB        = 3,
    TT_LAVA       = 4,
    TT_INFLOOR    = 5,
    TT_BURIEDBALL = 6
};

/*** Information about the player ***/
struct you {
    xchar ux, uy;       /* current map coordinates */
    schar dx, dy, dz;   /* direction of move (or zap or ... ) */
    schar di;           /* direction of FF */
    xchar tx, ty;       /* destination of travel */
    xchar ux0, uy0;     /* initial position FF */
    d_level uz, uz0;    /* your level on this and the previous turn */
    d_level utolev;     /* level monster teleported you to, or uz */
    short utotype;      /* bitmask of goto_level() flags for utolev */
    short ureserved_short;

    int last_str_turn;  /* 0: none, 1: half turn, 2: full turn
                           +: turn right, -: turn left */
    int ulevel;         /* 1 to MAXULEV */
    int ulevelmax;
    int uhunger;  /* refd only in eat.c and shk.c */
    unsigned uhs; /* hunger state - see eat.c */
    unsigned umconf;

    /* These ranges can never be more than MAX_RANGE (vision.h). */
    int nv_range;   /* current night vision range */
    int xray_range; /* current xray vision range */

/*
 * These variables are valid globally only when punished and blind.
 */
#define BC_BALL 0x01  /* bit mask for ball  in 'bc_felt' below */
#define BC_CHAIN 0x02 /* bit mask for chain in 'bc_felt' below */
    int bglyph;       /* glyph under the ball */
    int cglyph;       /* glyph under the chain */
    int bc_order;     /* ball & chain order [see bc_order() in ball.c] */
    int bc_felt;      /* mask for ball/chain being felt */

    int umonster;               /* hero's "real" monster num */
    int umonnum;                /* current monster number */

    int mh, mhmax, basemhmax, basemhdrain, mtimedone;   /* for polymorph-self */
    int ulycn;                  /* lycanthrope type */

    unsigned ucreamed;
    unsigned uswldtim;          /* time you have been swallowed */
    unsigned uintervene_timer;  /* how timer until next intervention by Wizard of Yendor */

    align ualign;               /* character alignment */
#define CONVERT    2
#define A_ORIGINAL 1
#define A_CURRENT  0
    aligntyp ualignbase[CONVERT]; /* for ualign conversion record */

    struct attribs macurr,      /* for monster attribs */
        mamin,       /* for monster attribs */
        mamax;       /* for monster attribs */

    char urooms[5];         /* rooms (roomno + 3) occupied now */
    char urooms0[5];        /* ditto, for previous position */
    char uentered[5];       /* rooms (roomno + 3) entered this turn */
    char ushops[5];         /* shop rooms (roomno + 3) occupied now */
    char ushops0[5];        /* ditto, for previous position */
    char ushops_entered[5]; /* ditto, shops entered this turn */
    char ushops_left[5];    /* ditto, shops exited this turn */

    boolean mfemale;       /* saved human value of flags.female (your true gender before polymorph) */

    boolean umoved;        /* changed map location (post-move) */
    boolean uswallow;      /* true if swallowed */
    boolean uinwater;      /* if you're currently in water (only
                                   underwater possible currently) */
    boolean uundetected;   /* if you're a hiding monster/piercer */
    boolean uinvulnerable; /* you're invulnerable (praying) */
    boolean uburied;       /* you're buried */
    boolean uedibility;    /* blessed food detect; sense unsafe food */

    struct attribs acurr,       /* your current attributes (eg. str)*/
                    aexe,       /* for gain/loss via "exercise" */
                    abonus,     /* your bonus attributes (eg. str) */
                    afixmin,    /* your fixed min attributes (eg. str), set by an item */
                    afixmax,    /* your fixed max attributes (eg. str), set by an item */
                    amin,       /* your max attributes (eg. str) */
                    amax,       /* your max attributes (eg. str) */
                   atemp,       /* used for temporary loss/gain */
                   atime;       /* used for loss/gain countdown */

    schar uluck;
    boolean luck_does_not_timeout, unluck_does_not_timeout;
#define LUCKADD    3  /* value of u.moreluck when carrying luck stone;
                         + when blessed or uncursed, - when cursed */
#define Luck (u.uluck + (u.moreluck > 0 ? LUCKADD : u.moreluck < 0 ? -LUCKADD : 0))
#define LUCKMAX   10  /* maximum value of u.uluck */
#define LUCKMIN (-10) /* minimum value of u.uluck */

    schar ubasehitinc;        /* permanent intrinsic values not affected by items or anything else */
    schar ubasedaminc;
    schar ubaseacbonus;
    schar uhitinc;            /* variable extrinsic values affected by items and spells */
    schar udaminc;
    schar uacbonus;
    schar umcbonus;
    schar uspellcastingbonus_unrestricted;
    schar uspellcastingbonus_all;
    schar uexperiencebonus;
    schar uarcherybonus;

    uchar utraptype;         /* defined if utrap nonzero. one of utraptypes */

    int uhp, uhpmax, ubasehpmax, ubasehpdrain;         /* hit points, aka health */
    int uen, uenmax, ubaseenmax, ubaseendrain;         /* magical energy - M. Stephenson */
    int uhp_fraction, uen_fraction, mh_fraction;
    short uac;                 /* current armor class */
    schar umc;                 /* current magic cancellation */
    xchar uhpinc[MAXULEV],   /* increases to uhpmax for each level gain */
          ueninc[MAXULEV];   /* increases to uenmax for each level gain */

    int ugangr;              /* if the gods are angry at you */
    int ugifts;              /* number of artifacts bestowed */
    int ublessed;            /* amount of permanent divine protection bestowed upon you */
    int uprayer_timeout;     /* duration from #pray */
    int uinvault;
    int ureserved_int;

    /* Int64s */
    int64_t umoney0;
    int64_t uexp, u_gamescore;
    int64_t ucleansed;          /* to record moves when player was cleansed */
    int64_t usleep;             /* sleeping; monstermove you last started */
    int64_t ugallop;            /* turns steed will run after being kicked */
    int64_t moreluck;           /* luck and luck bonus */
    int64_t uspare1;

    /* Pointers */
    struct monst* ustuck;    /* engulfer or grabber, maybe grabbee if Upolyd */
    struct monst* usteed;    /* mount when riding */

    /* Uint64s */
    uint64_t utrap;             /* trap timeout */

    /* Structs in the desceding order or alignment */
    struct prop uprops[LAST_PROP + 1];

    struct u_conduct uconduct;  /* KMH, conduct */
    struct u_roleplay uroleplay;
    struct u_hint uhint;        /* certain hints have been given */
    struct u_achieve uachieve;  /* achievements */
    struct u_event uevent;      /* certain events have happened */
    struct u_have uhave;        /* you're carrying special objects */

    int urideturns;          /* time spent riding, for skill advancement */
    int umortality;          /* how many times you died */
    int utruemortality;      /* how many times you truly died without counting life saving, just revives due to wizard, explore, and modern mode */
    int ugrave_arise;        /* you die and become something aside from a ghost */
    int carrying_capacity_level;
    int weapon_slots;        /* unused skill slots */
    int max_weapon_slots;    /* max skill slots */
    int skills_advanced;     /* # of advances made so far */
    struct skills weapon_skills[P_NUM_SKILLS];
    xchar skill_record[P_SKILL_LIMIT]; /* skill advancements */
    boolean twoweap;         /* KMH -- Using two-weapon combat */
    boolean canadvanceskill; /* Can advance skill */

    /* Data influencing what is shown in tiles */
    boolean facing_right;
    uchar action;
    uchar mmlev;             /* monster form level for grow-up tracking */

    /* A few extra bools that do not take space because of alignment padding */
    uchar uspell_effect_pauses; /* SEP_* bits of spell effects paused at will */
    boolean ureserved_bool3;
    boolean ureserved_bool4;
    /* All padding taken */
}; /* end of `struct you' */

#define Upolyd (u.umonnum != u.umonster)
#define Ufemale (Upolyd ? u.mfemale : flags.female) /* Your original true gender (before polymorph) */

#define SUM_INIT_ATTRIBUTES 75

#endif /* YOU_H */
