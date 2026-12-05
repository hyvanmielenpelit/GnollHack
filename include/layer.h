/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/*
 * Layers. Copyright (c) Janne Gustafsson, 2020
 *
 */
#ifndef LAYER_H
#define LAYER_H

#include "config.h"
#include "tradstdc.h"

enum layer_types
{
    LAYER_FLOOR = 0,
    LAYER_CARPET,
    LAYER_FLOOR_DOODAD,   /* Doodads underneath features and traps */
    LAYER_FEATURE,
    LAYER_TRAP,
    LAYER_FEATURE_DOODAD, /* Doodads above features and traps */
    LAYER_BACKGROUND_EFFECT,
    LAYER_CHAIN,
    LAYER_OBJECT,
    LAYER_MONSTER,
    LAYER_MISSILE,
    LAYER_COVER_TRAP,
    LAYER_COVER_OBJECT,
    LAYER_COVER_FEATURE,
    LAYER_LEASH,
    LAYER_ENVIRONMENT,
    LAYER_ZAP,
    LAYER_GENERAL_EFFECT,
    LAYER_MONSTER_EFFECT,
    LAYER_GENERAL_UI,
    MAX_LAYERS
};


#define MAXLEASHED 2
#define NUM_BUFF_BIT_ULONGS 8 // 1 + (MAX_PROPS - 1) / 32

struct layer_info {
    int glyph; /* For ascii compatibility */
    int bkglyph; /* For ascii compatibility */

    int layer_glyphs[MAX_LAYERS];
    int layer_gui_glyphs[MAX_LAYERS];

    uint64_t layer_flags;

    unsigned m_id;  /* check that the monster found at the square is the one that is supposed to be drawn by comparing their m_ids */
    unsigned o_id;  /* this is the o_id of the possibly moving boulder */

    struct obj* memory_objchn;     /* Pointer to the location's first memory object*/

    short damage_displayed;
    short hit_tile;

    schar special_feature_doodad_layer_height;
    schar special_monster_layer_height;
    schar monster_origin_x;
    schar monster_origin_y;
    int monster_hp;
    int monster_maxhp;
    int rider_glyph;
    int rider_gui_glyph;
    uint64_t status_bits;
    uint64_t condition_bits;
    uint64_t buff_bits[NUM_BUFF_BIT_ULONGS];
    xchar wsegdir;
    xchar reverse_prev_wsegdir;
    uint64_t monster_flags;

    short object_height;

    uchar missile_poisoned;
    uchar missile_material;
    short missile_special_quality;
    uchar missile_elemental_enchantment;
    uchar missile_exceptionality;
    uchar missile_mythic_prefix;
    uchar missile_mythic_suffix;
    uchar missile_eroded;
    uchar missile_eroded2;
    uint64_t missile_flags;
    short missile_height;
    xchar missile_origin_x;
    xchar missile_origin_y;

    xchar leash_mon_x[MAXLEASHED + 1]; /* the last coordinate is the other end of the leash, i.e., u.ux at the time */
    xchar leash_mon_y[MAXLEASHED + 1]; /* the last coordinate is the other end of the leash, i.e., u.uy at the time */
};

/* Location */
#define LFLAGS_L_LEGAL                  0x00000001UL
#define LFLAGS_L_ILLEGAL                0x00000002UL
#define LFLAGS_L_ENGRAVING              0x00000004UL /* Location has an engraving (a flag improving efficiency of locating engravings) */

/* X-ray */
#define LFLAGS_V_XRAY_VISION            0x00000010UL
#define LFLAGS_V_TARGET_AREA            0x00000020UL /* Inside the area of effect being aimed in getpos() */
#define LFLAGS_V_TARGET_AREA_CHARM      0x00000040UL /* The area being aimed charms instead of harming */

/* Environment */
#define LFLAGS_ENV_HALF_STRENGTH        0x00000100UL /* The gas cloud on the environment layer is at half strength */
#define LFLAGS_ENV_QUARTER_STRENGTH     0x00000200UL /* The gas cloud on the environment layer is at quarter strength */

/* Objects */
/* Reserved */
#define LFLAGS_O_CHAIN                  0x00002000UL
#define LFLAGS_O_PILE                   0x00004000UL
#define LFLAGS_O_IN_PIT                 0x00008000UL
#define LFLAGS_O_MASK                   0x0000F000UL

/* Effects */
/* Reserved */
#define LFLAGS_E_GEN_FADE_OUT           0x00020000UL
#define LFLAGS_E_BKG_FADE_IN            0x00040000UL
#define LFLAGS_E_BKG_FADE_OUT           0x00080000UL

/* Rays */
#define LFLAGS_ZAP_LEADING_EDGE         0x00100000UL /* First (leading) tile in a zap */
#define LFLAGS_ZAP_TRAILING_EDGE        0x00200000UL /* Last (trailing) tile in a zap */
#define LFLAGS_ZAP_MASK                 (LFLAGS_ZAP_LEADING_EDGE | LFLAGS_ZAP_TRAILING_EDGE)

/* Traps */
#define LFLAGS_T_TRAPPED                0x00400000UL

/* Cmap */
#define LFLAGS_C_DECORATION             0x00800000UL
#define LFLAGS_C_CARPET                 0x01000000UL

/* Important general flags */
#define LFLAGS_SHOWING_MEMORY           0x02000000UL /* also implies that you cannot see the location (and hence showing memory) */
#define LFLAGS_SHOWING_DETECTION        0x04000000UL /* Do not darken */
#define LFLAGS_ASCENSION_RADIANCE       0x08000000UL /* Lighten up */
#define LFLAGS_CAN_SEE                  0x10000000UL /* cansee(x, y) is true (if not, then darken etc.) */
#define LFLAGS_UXUY                     0x20000000UL /* x == u.ux && y == u.uy is true */
#define LFLAGS_APPEARS_UNLIT            0x40000000UL
#define LFLAGS_NO_WALL_END_AUTODRAW     0x80000000UL /* NO_WALL_END_AUTODRAW(x, y) is true */

/* These are standard flags replacing earlier glyph system -- To be used mostly in map_glyph for tty */
#define LMFLAGS_PET                         0x00000001UL
#define LMFLAGS_PEACEFUL                    0x00000002UL
#define LMFLAGS_DETECTED                    0x00000004UL
#define LMFLAGS_RIDDEN                      0x00000008UL
#define LMFLAGS_CANSPOTMON                  0x00000010UL /* canspotmon is true */
#define LMFLAGS_YOU                         0x00000020UL
#define LMFLAGS_BEING_HIT                   0x00000040UL
#define LMFLAGS_KILLED                      0x00000080UL
#define LMFLAGS_U_TETHERED                  0x00000100UL /* You are tethered */
#define LMFLAGS_TETHERED                    0x00000200UL /* Monster is tethered */
#define LMFLAGS_DROPPING_PIERCER            0x00000400UL
#define LMFLAGS_WORM_TAIL                   0x00000800UL
#define LMFLAGS_WORM_SEEN                   0x00001000UL
#define LMFLAGS_WORM_HEAD                   0x00002000UL
#define LMFLAGS_WORM_TAILEND                0x00004000UL
#define LMFLAGS_INVISIBLE_TRANSPARENT       0x00008000UL
#define LMFLAGS_SEMI_TRANSPARENT            0x00010000UL
#define LMFLAGS_RADIAL_TRANSPARENCY         0x00020000UL
#define LMFLAGS_GLASS_TRANSPARENCY          0x00040000UL
#define LMFLAGS_CAN_SPOT_SELF               0x00080000UL
#define LMFLAGS_LONG_WORM_WITH_TAIL         0x00100000UL
#define LMFLAGS_LONG_WORM_TAIL              0x00200000UL
#define LMFLAGS_SLIGHT_TRANSPARENCY         0x00400000UL
#define LMFLAGS_FADES_UPON_DEATH            0x00800000UL
#define LMFLAGS_FLYING                      0x01000000UL
#define LMFLAGS_LEVITATING                  0x02000000UL
#define LMFLAGS_BLOBBY_ANIMATION            0x04000000UL
#define LMFLAGS_SWIM_ANIMATION              0x08000000UL
#define LMFLAGS_SPECIAL_ANIMATION           0x10000000UL
#define LMFLAGS_HUMAN_BREATHE_ANIMATION     0x20000000UL
#define LMFLAGS_ANIMAL_BREATHE_ANIMATION    0x40000000UL
#define LMFLAGS_STONED                      0x80000000UL

/* Bits 32-47: milliseconds between the displayed steps of a run or travel; set only on printed copies, 0 when not running */
#define LMFLAGS_RUN_STEP_INTERVAL_SHIFT     32
#define LMFLAGS_RUN_STEP_INTERVAL_MAX       0xFFFF
#define LMFLAGS_RUN_STEP_INTERVAL_MASK      0x0000FFFF00000000ULL

#define MISSILE_FLAGS_CORRODEABLE   0x00000001UL
#define MISSILE_FLAGS_ROTTABLE      0x00000002UL
#define MISSILE_FLAGS_FLAMMABLE     0x00000004UL
#define MISSILE_FLAGS_RUSTPRONE     0x00000008UL
#define MISSILE_FLAGS_ERODEPROOF    0x00000010UL
#define MISSILE_FLAGS_POISONABLE    0x00000020UL
#define MISSILE_FLAGS_TETHERED      0x00000040UL /* Missile is tethered */
#define MISSILE_FLAGS_LIT           0x00000080UL

struct replacement_info {
    int signed_glyph;
    int layer;
    struct obj* object;
    struct monst* monster;
    uint64_t layer_flags;
    uint64_t monster_flags;
    uint64_t missile_flags;
    unsigned char missile_material;
    short missile_special_quality;
};

struct extended_menu_info {
    struct obj* object;
    struct monst* monster;
    char heading_for_group_accelerator;
    const char* attrs;
    const char* colors;
    int style; /* Generic style or subtype; used in menu data */
    char special_mark;
    int num_items; /* Number of items in e.g. category */
    uint64_t menu_flags;
};

struct extended_create_window_info {
    struct obj* object;
    struct monst* monster;
    uint64_t create_flags;
};

struct monst_info {
    int glyph;
    int gui_glyph;

    char name[UTF8BUFSZ];
    unsigned m_id;

    int mhp;
    int mhpmax;

    uint64_t status_bits;
    uint64_t condition_bits;
    uint64_t buff_bits[NUM_BUFF_BIT_ULONGS];

    uint64_t monster_flags;
};

struct amulet_count_result
{
    int64_t score;
    int64_t quantity;
    int64_t amulets_of_life_saving;
    int64_t other_amulets;
};

struct item_score_count_result
{
    int64_t score;
    int64_t quantity;
    int64_t quantity_nonammo;
    int64_t quantity_ammo;
};

/*
 * type nhsym: loadable symbols go into this type
 */
typedef int32_t nhsym;


#endif /* LAYER_H */
