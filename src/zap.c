/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    zap.c    $NHDT-Date: 1551395521 2019/02/28 23:12:01 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.307 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2013. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"
#include <math.h>

/* Disintegration rays have special treatment; corpses are never left.
 * But the routine which calculates the damage is separate from the routine
 * which kills the monster.  The damage routine returns this cookie to
 * indicate that the monster should be disintegrated.
 */
#define DISINTEGRATION_DUMMY_DAMAGE 5000

static NEARDATA boolean obj_zapped;
static NEARDATA boolean corpse_animation_hit_corpse;
static NEARDATA int poly_zapped;

extern boolean notonhead; /* for long worms */

/* kludge to use mondied instead of killed */
extern boolean m_using;

static void polyuse(struct obj *, int, int);
static void create_polymon(struct obj *, int);
static boolean zap_updown(struct obj *);
static void zhitu(int, struct obj*, struct monst*, int, int, int, const char *);
static void revive_egg(struct obj *);
static boolean zap_steed(struct obj *);
static void skiprange(int, int *, int *);
static int zap_hit(int, int, struct obj*, struct monst*);
static void backfire(struct obj *);
static int m_spell_hit_skill_bonus(struct monst*, int);
static int m_spell_hit_dex_bonus(struct monst*, int);
static int m_wand_hit_skill_bonus(struct monst*, int);
static void wishcmdassist(int);
static int get_summon_monster_type(int);
static int dozapcore(struct obj*, boolean*);
static boolean mon_extrinsic_source_known(struct monst*, int);
static void wish_suggest_dummy(int, struct obj *);
static struct obj *wish_suggest_next_owned(struct obj *);
static int wish_suggest_count_owned(int);
static boolean wish_suggest_caster(void);
static boolean wish_suggest_confers(int, int);
static boolean wish_suggest_has_prop(int, struct obj *);
static const struct wish_suggest_prop_value *wish_suggest_prop_entry(int);
static const struct wish_suggest_prop_family *wish_suggest_prop_family(int, int *);
static int wish_suggest_prop_gain(int, struct obj *);
static boolean wish_suggest_prop_held(int, struct obj *);
static int wish_suggest_power(int, int);
static boolean wish_suggest_power_applies(int, int);
static boolean wish_suggest_harmful(int);
static int wish_suggest_weapon_kind(int);
static int wish_suggest_enchantment(int);
static int wish_suggest_spell_chance(int);
static int wish_suggest_bonus_points(int64_t, boolean);
static boolean wish_suggest_too_heavy(int, struct obj *);
static boolean wish_suggest_archer(void);
static int wish_suggest_mythic_power_worth(int, int64_t, int, struct obj *);
static int wish_suggest_mythic_worth(struct obj *, struct obj *);
static int wish_suggest_skill_level(int);
static int wish_suggest_weapon_to_hit(int, int);
static int wish_suggest_weapon_permitted(int);
static int wish_suggest_target_ac(void);
static int wish_suggest_weapon_combat(int, int, int, int *, int *);
static int wish_suggest_value(int, int, int, int, int, struct obj *);
static int wish_suggest_obj_value(struct obj *);
static int wish_suggest_required_gain(int);
static boolean wish_suggest_competes(struct obj *, char, uint64_t);
static struct obj *wish_suggest_rival(int, int *);
static struct obj *wish_suggest_worn_in_slot(int);
static boolean wish_suggest_superior(struct obj *);
static boolean wish_suggest_slot_blocked(int);
static int wish_suggest_need_percent(int);
static boolean wish_suggest_alignment_school(int);
static int wish_suggest_spell_purpose(int);
static boolean wish_suggest_knows_spell(int);
static int wish_suggest_spell_standing(int);
static int wish_suggest_spell_castings(int);
static boolean wish_suggest_rare_book(int);
static int wish_suggest_spell_result(int);
static boolean wish_suggest_basic_eligible(int, int);
static boolean wish_suggest_weapon_competes(struct obj *);
static struct obj *wish_suggest_weapon_rival(int *);
static boolean wish_suggest_wielded_blocks(struct obj *);
static boolean wish_suggest_weapons_hidden(int);
static boolean wish_suggest_weapon_quality_ok(int, int);
static int wish_suggest_weapon_required_gain(int);
static int wish_suggest_weapon_quality(struct obj *);
static int wish_suggest_weapon_row_result(int, int, struct obj *, int, int *);
static int wish_suggest_weapon_compare(int, int, int, int);
static int wish_suggest_wielded_skill(void);
static boolean wish_suggest_weapon_choice(int, int *, struct obj **, int *, int *);
static int wish_suggest_weapon_pick(int, int *);
static boolean wish_suggest_category_has_rival(int);
static int wish_suggest_list_row(int, int);
static int wish_suggest_key_bonus(int, struct obj *);
static int wish_suggest_row_result(int, int *);
static int wish_suggest_row_order(int);
static int wish_suggest_best_rows(int, int *, int *);
static int wish_suggest_priority_pick(void);
static int wish_suggest_pick(int, boolean, int *);
static boolean wish_suggest_category_offered(int);
static void wish_suggest_text(int, int, char *);
static char *wish_suggest_tenths(int, char *);
static void wish_suggest_list_weapons(winid, int);
static void wish_suggest_list_scores(void);
static void wish_suggest_self_test(void);
static int wish_suggest_menu(void);
static int wish_suggest(char *, int *);

#define ZT_MAGIC_MISSILE (AD_MAGM - 1)
#define ZT_FIRE (AD_FIRE - 1)
#define ZT_COLD (AD_COLD - 1)
#define ZT_SLEEP (AD_SLEE - 1)
#define ZT_DISINTEGRATION (AD_DISN - 1) /* or disintegration */
#define ZT_LIGHTNING (AD_ELEC - 1)
#define ZT_POISON_GAS (AD_DRST - 1)
#define ZT_ACID (AD_ACID - 1)
#define ZT_DEATH (AD_DRAY - 1)
#define ZT_PETRIFICATION (AD_STON - 1)
/* 9 is currently unassigned */

#define ZT_WAND(x) (x)
#define ZT_SPELL(x) (10 + (x))
#define ZT_BREATH(x) (20 + (x))
#define ZT_EYESTALK(x) (30 + (x))

#define is_hero_spell(type) ((type) >= 10 && (type) < 20)

#define M_IN_WATER(ptr) \
    ((ptr)->mlet == S_EEL || amphibious(ptr) || is_swimmer(ptr))

static const char are_blinded_by_the_flash[] =
    "are blinded by the flash!";

const char *const flash_types[] =       /* also used in buzzmu(mcastu.c) */
    {
        "magic missile", /* Wands must be 0-9 */
        "bolt of fire", "bolt of cold", "sleep ray", "disintegration ray",
        "bolt of lightning", "", "", "death ray", "petrification ray",

        "magic missile", /* Spell equivalents must be 10-19 */
        "fire bolt", "cone of cold", "sleep", "disintegrate",
        "lightning bolt", /* there is no spell, used for retribution */
        "", "", "finger of death", "stone to flesh",

        "blast of missiles", /* Dragon breath equivalents 20-29*/
        "blast of fire", "blast of frost", "blast of sleep gas",
        "blast of disintegration", "blast of lightning",
        "blast of poison gas", "blast of acid", "blast of death magic", "blast of petrififying vapors",

        "magic missile", /* Eyestalk equivalents must be 30-39 */
        "bolt of fire", "bolt of cold", "sleep ray", "disintegration ray",
        "bolt of lightning", "", "", "death ray", "petrification ray"

};

/* flash_types[] entry for ray type zt; null for none or an empty name */
static const char *
get_flash_type_name(int zt)
{
    if (zt < 0 || zt >= SIZE(flash_types) || !*flash_types[zt])
        return (const char *) 0;
    return flash_types[zt];
}

/* Name of a breath weapon of damage type adtyp, such as "blast of fire"; null if it has none */
const char *
get_breath_weapon_flash_name(int adtyp)
{
    if (adtyp < AD_MAGM || adtyp > AD_STON)
        return (const char *) 0;
    return get_flash_type_name(ZT_BREATH(adtyp - 1));
}

/* Name of an eyestalk ray of damage type adtyp, such as "sleep ray"; null if it has none */
const char *
get_eyestalk_flash_name(int adtyp)
{
    if (adtyp < AD_MAGM || adtyp > AD_STON)
        return (const char *) 0;
    return get_flash_type_name(ZT_EYESTALK(adtyp - 1));
}

int
get_maximum_applicable_spell_damage_level(int otyp, struct monst *origmonst)
{
    if (otyp <= STRANGE_OBJECT || otyp >= NUM_OBJECTS)
        return 0;

    int skill_type = objects[otyp].oc_skill;
    int skill_level = (int)(origmonst == &youmonst ? P_SKILL_LEVEL(skill_type) : is_prince(origmonst->data) ? P_GRAND_MASTER : is_lord(origmonst->data) ? P_EXPERT : P_BASIC);
    int max_level =  10 * max(0, skill_level - 1);
    return max_level;
}

int
get_spell_skill_level(int otyp, struct monst *origmonst, struct monst *targetmonst)
{
    if (otyp <= STRANGE_OBJECT || otyp >= NUM_OBJECTS)
        return P_ISRESTRICTED;

    int skill_level = P_UNSKILLED;

    boolean same_side = (origmonst && targetmonst && ((origmonst == targetmonst) || ((origmonst == &youmonst) && is_tame(targetmonst)) || ((origmonst != &youmonst && !is_peaceful(origmonst) && !is_peaceful(targetmonst)))));
    if (origmonst)
    {
        int skill_type = P_NONE;

        if (objects[otyp].oc_class == WAND_CLASS || (objects[otyp].oc_class == TOOL_CLASS && objects[otyp].oc_skill == P_WAND))
        {
            skill_type = P_WAND;
        }
        else if (objects[otyp].oc_class == SPBOOK_CLASS)
        {
            skill_type = objects[otyp].oc_skill;
        }

        if (same_side)
        {
            /* Use unskilled */
        }
        else if (origmonst == &youmonst)
            skill_level = P_SKILL_LEVEL(skill_type);
        else
            skill_level = is_prince(origmonst->data) ? P_SKILLED : is_lord(origmonst->data) || is_wizard(origmonst->data) ? P_BASIC : P_UNSKILLED;

    }

    return skill_level;
}

int
get_spell_damage(int otyp, uchar exceptionality, struct monst *origmonst, struct monst *targetmonst)
{
    if (otyp <= STRANGE_OBJECT || otyp >= NUM_OBJECTS)
        return 0;

    /* Skill bonus from using wand -- affects only non-tame monsters for the player */
    double dicemult = 1.0;
    boolean same_side = (origmonst && targetmonst && ((origmonst == targetmonst) || ((origmonst == &youmonst) && is_tame(targetmonst)) || ((origmonst != &youmonst && !is_peaceful(origmonst) && !is_peaceful(targetmonst)))));
    if (objects[otyp].oc_class == WAND_CLASS || (objects[otyp].oc_class == TOOL_CLASS && objects[otyp].oc_skill == P_WAND))
    {
        if (origmonst)
        {
            int skill_level = P_UNSKILLED;
            if (same_side)
            {
                /* Use unskilled */
            }
            else if (origmonst == &youmonst)
                skill_level = P_SKILL_LEVEL(P_WAND);
            else
                skill_level = is_prince(origmonst->data) ? P_SKILLED : is_lord(origmonst->data) || is_wizard(origmonst->data) ? P_BASIC : P_UNSKILLED; /* No increase in wand damage for monsters to avoid unnecessary instadeaths */

            dicemult *= get_wand_skill_damage_multiplier(skill_level);
        }
        dicemult *= get_wand_exceptionality_damage_multiplier(exceptionality);
    }

    int dmg = d(max(1, (int)((double)objects[otyp].oc_spell_dmg_dice * dicemult)), objects[otyp].oc_spell_dmg_diesize) + objects[otyp].oc_spell_dmg_plus;
    if (has_spell_otyp_per_level_bonus(otyp) && origmonst)
    {
        int max_level = get_maximum_applicable_spell_damage_level(otyp, origmonst);

        int applied_level = min(max_level, origmonst == &youmonst ? u.ulevel : origmonst->m_lev);
        int applied_bonuses = applied_level / (int)objects[otyp].oc_spell_per_level_step;
        for(int i = 0; i < applied_bonuses; i++)
            dmg += (d(max(1, (int)((double)objects[otyp].oc_spell_per_level_dice * dicemult)), objects[otyp].oc_spell_per_level_diesize) + objects[otyp].oc_spell_per_level_plus);
    }


    if (dmg < 0)
        dmg = 0;

    return dmg;
}

int
get_obj_spell_duration(struct obj *obj)
{
    if (!obj)
        return 0;

    int otyp = obj->otyp;
    int durdice = objects[otyp].oc_spell_dur_dice + (obj->speflags & SPEFLAGS_BEING_BROKEN ? obj->charges : 0);
    int duration = d(durdice, objects[otyp].oc_spell_dur_diesize) + objects[otyp].oc_spell_dur_plus + bcsign(obj) * objects[otyp].oc_spell_dur_buc_plus;
    return max(0, duration);
}

int
get_obj_spell_max_duration(struct obj* obj)
{
    if (!obj)
        return 0;

    int otyp = obj->otyp;
    int durdice = objects[otyp].oc_spell_dur_dice + (obj->speflags & SPEFLAGS_BEING_BROKEN ? obj->charges : 0);
    int max_duration = durdice * objects[otyp].oc_spell_dur_diesize + MAX_DURATION_CONSTANT_MULTIPLIER * max(0, objects[otyp].oc_spell_dur_plus + bcsign(obj) * objects[otyp].oc_spell_dur_buc_plus);
    return max(0, max_duration);
}

int
get_otyp_spell_duration(int otyp)
{
    if (otyp < 0 || otyp >= NUM_OBJECTS)
        return 0;

    struct obj tempobj = { 0 };
    tempobj.otyp = otyp;
    tempobj.oclass = objects[tempobj.otyp].oc_class;
    return get_obj_spell_duration(&tempobj);
}

int
get_otyp_spell_max_duration(int otyp)
{
    if (otyp < 0 || otyp >= NUM_OBJECTS)
        return 0;

    struct obj tempobj = { 0 };
    tempobj.otyp = otyp;
    tempobj.oclass = objects[tempobj.otyp].oc_class;
    return get_obj_spell_max_duration(&tempobj);
}

/*
 * Recognizing unseen wands by zapping:  in 3.4.3 and earlier, zapping
 * most wand types while blind would add that type to the discoveries
 * list even if it had never been seen (ie, picked up while blinded
 * and shown in inventory as simply "a wand").  This behavior has been
 * changed; now such wands won't be discovered.  But if the type is
 * already discovered, then the individual wand whose effect was just
 * observed will be flagged as if seen.  [You already know wands of
 * striking; you zap "a wand" and observe striking effect (presumably
 * by sound or touch); it'll become shown in inventory as "a wand of
 * striking".]
 *
 * Unfortunately, the new behavior isn't really correct either.  There
 * should be an `eknown' bit for "effect known" added for wands (and
 * for potions since quaffing one of a stack is similar) so that the
 * particular wand which has been zapped would have its type become
 * known (it would change from "a wand" to "a wand of striking", for
 * example) without the type becoming discovered or other unknown wands
 * of that type showing additional information.  When blindness ends,
 * all objects in inventory with the eknown bit set would be discovered
 * and other items of the same type would become known as such.
 */

/* wand discovery gets special handling when hero is blinded */
void
learnwand(struct obj *obj)
{
    /* For a wand (or wand-like tool) zapped by the player, if the
       effect was observable (determined by caller; usually seen, but
       possibly heard or felt if the hero is blinded) then discover the
       object type provided that the object itself is known (as more
       than just "a wand").  If object type is already discovered and
       we observed the effect, mark the individual wand as having been
       seen.  Suppress spells (which use fake spellbook object for `obj')
       so that casting a spell won't re-discover its forgotten book. */
    if (obj->oclass != SPBOOK_CLASS) {
        /* if type already discovered, treat this item has having been seen
           even if hero is currently blinded (skips redundant makeknown) */
        if (objects[obj->otyp].oc_name_known) {
            set_obj_dknown(obj, 1); /* will usually be set already */

        /* otherwise discover it if item itself has been or can be seen */
        } else {
            /* in case it was picked up while blind and then zapped without
               examining inventory after regaining sight (bypassing xname) */
            if (!Blind)
                set_obj_dknown(obj, 1);
            /* make the discovery iff we know what we're manipulating */
            if (is_obj_dknown(obj))
                makeknown(obj->otyp);
        }
    }
}

int
get_saving_throw_adjustment(struct obj *otmp, struct monst *targetmonst, struct monst *origmonst)
{
    if (!otmp)
        return 0;
    
    int otyp = otmp->otyp;

    int res = 0;
    res += objects[otyp].oc_spell_saving_throw_adjustment;

    /* Adjustment for blessed and cursed objects */
    if (is_obj_blessed(otmp))
        res -= 5;
    else if (is_obj_cursed(otmp))
        res += 5;

    /* Extra penalties from negate/etc. magic resistance */
    if (targetmonst)
    {
        if (targetmonst == &youmonst)
        {
            if (No_magic_resistance)
                res -= NO_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (One_fourth_magic_resistance)
                res -= ONE_FOURTH_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (Half_magic_resistance)
                res -= HALVED_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (Three_fourths_magic_resistance)
                res -= THREE_FOURTHS_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
        }
        else
        {
            if (targetmonst->mprops[NO_MAGIC_RESISTANCE])
                res -= NO_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (targetmonst->mprops[ONE_FOURTH_MAGIC_RESISTANCE])
                res -= ONE_FOURTH_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (targetmonst->mprops[HALVED_MAGIC_RESISTANCE])
                res -= HALVED_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
            else if (targetmonst->mprops[THREE_FOURTHS_MAGIC_RESISTANCE])
                res -= THREE_FOURTHS_MAGIC_RESISTANCE_SAVING_THROW_PENALTY;
        }
    }

    if (!origmonst)
        return res;

    int skill = P_NONE;
    if (otmp->oclass == SPBOOK_CLASS || otmp->oclass == WAND_CLASS || otmp->oclass == TOOL_CLASS)
    {
        skill = objects[otyp].oc_skill;

        int skill_level = P_UNSKILLED;
        if (origmonst == &youmonst)
        {
            skill_level = P_SKILL_LEVEL(skill);
        }
        else
        {
            if (is_prince(origmonst->data))
                skill_level = P_GRAND_MASTER;
            else if (is_lord(origmonst->data))
                skill_level = P_EXPERT;
            else
                skill_level = P_BASIC;
        }
        if(skill == P_WAND)
            res += get_wand_skill_level_saving_throw_adjustment(skill_level);
        else
            res += get_spell_skill_level_saving_throw_adjustment(skill_level);
    }

    return res;
}

int
get_spell_skill_level_saving_throw_adjustment(int skill_level)
{
    return -3 * (max(0, skill_level - 1) - 1);
}

int
get_wand_skill_level_saving_throw_adjustment(int skill_level)
{
    return -2 * (max(0, skill_level - 1) - 0);
}

/* Routines for IMMEDIATE wands and spells. */
/* bhitm: monster mtmp was hit by the effect of wand or spell otmp */
int
bhitm(struct monst *mtmp, struct obj *otmp, struct monst *origmonst)
{
    int res = 0;
    boolean wake = TRUE; /* Most 'zaps' should wake monster */
    boolean reveal_invis = FALSE, learn_it = FALSE;
    boolean helpful_gesture = FALSE;
    int otyp = otmp ? otmp->otyp : STRANGE_OBJECT;
    const char *zap_type_text = otmp && OBJ_CONTENT_NAME(otmp->otyp) ? OBJ_CONTENT_NAME(otmp->otyp) : otmp && otmp->oclass == SPBOOK_CLASS ? OBJ_NAME(objects[otmp->otyp]) : "spell";
    struct obj *obj;
    boolean disguised_mimic = (is_mimic(mtmp->data) && M_AP_TYPE(mtmp) != M_AP_NOTHING);
    int duration = get_obj_spell_duration(otmp);
    int max_duration = get_obj_spell_max_duration(otmp);
    int dmg = get_spell_damage(otyp, otmp ? otmp->exceptionality : 0, origmonst, mtmp);
    int save_adj = get_saving_throw_adjustment(otmp, mtmp, origmonst);
    boolean surpress_noeffect_message = FALSE;
    //boolean magic_resistance_success = check_magic_resistance_and_inflict_damage(mtmp, otmp, 0, 0, 0, NOTELL);
    boolean magic_cancellation_success = check_magic_cancellation_success(mtmp, save_adj);
    boolean iswand = objects[otyp].oc_class == WAND_CLASS;
    boolean zapped_by_u = origmonst == &youmonst;
    boolean gainwandskill = iswand && zapped_by_u && (otmp->speflags & SPEFLAGS_BEING_BROKEN) == 0;
    int wandskilladded = 0;
    
    if (u.uswallow && mtmp == u.ustuck)
        reveal_invis = FALSE;

    notonhead = (mtmp->mx != bhitpos.x || mtmp->my != bhitpos.y);
    int trackid = add_to_obj_tracking(otmp);

    switch (otyp) {
    case WAN_STRIKING:
        zap_type_text = "wand";
    /*FALLTHRU*/
    case SPE_FORCE_BOLT:
    case SPE_FORCE_STRIKE:
    case SPE_MAGIC_ARROW:
    case SPE_ARROW_OF_DIANA:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);
        if (is_mon_immune_to_magic_missile(mtmp) || Invulnerable)
        { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_REFLECTS, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Boing!");
            break; /* skip makeknown */
        }
        else // if (u.uswallow || rnd(20) < 10 + find_mac(mtmp))
        {
            /* resist deals the damage and displays the damage dealt */
            play_sfx_sound_at_location(SFX_MAGIC_ARROW_HIT, mtmp->mx, mtmp->my);
            hit_with_hit_tile(zap_type_text, mtmp, exclam(dmg), -1, "", HIT_GENERAL, FALSE);
            (void) inflict_spell_damage(mtmp, otmp, origmonst, dmg, AD_MAGM, TELL);
        }
        if (gainwandskill)
            wandskilladded = 1;
        learn_it = TRUE;
        break;
    case SPE_SHOCKING_TOUCH:
    case SPE_ELECTROCUTE:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);

        if (is_mon_immune_to_elec(mtmp))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your electric touch!", Monnam(mtmp));
            break;
        }
        /* resist deals the damage and displays the damage dealt */
        play_sfx_sound(SFX_MONSTER_GETS_ZAPPED);
        Your_ex(ATR_NONE, CLR_MSG_SPELL, "touch jolts %s with electricity!", mon_nam(mtmp));
        display_m_being_hit(mtmp, HIT_ELECTROCUTED, dmg, 0UL, FALSE);
        (void)check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_ELEC, TELL);
        learn_it = TRUE;
        break;
    case SPE_HEAVENLY_TOUCH:
    case SPE_TOUCH_OF_DIVINITY:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);

        if (!(is_demon(mtmp->data) || is_undead(mtmp->data) || is_were(mtmp->data) || is_vampshifter(mtmp)))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your %s!", Monnam(mtmp), OBJ_NAME(objects[otyp]));
            break;
        }
        /* resist deals the damage and displays the damage dealt */
        play_sfx_sound(SFX_MONSTER_IS_HIT_WITH_CELESTIAL_MAGIC);
        Your_ex(ATR_NONE, CLR_MSG_SPELL, "%s sears %s!", OBJ_NAME(objects[otyp]), mon_nam(mtmp));
        display_m_being_hit(mtmp, HIT_GENERAL, dmg, 0UL, FALSE);
        (void)check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_CLRC, TELL);
        learn_it = TRUE;
        break;
    case SPE_BURNING_HANDS:
    case SPE_INCINERATE:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);

        mburn_away_slime(mtmp, canseemon(mtmp));
        if (is_mon_immune_to_fire(mtmp))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your fiery touch!", Monnam(mtmp));
            break;
        }
        /* resist deals the damage and displays the damage dealt */
        play_sfx_sound(SFX_MONSTER_ON_FIRE);
        Your_ex(ATR_NONE, CLR_MSG_SPELL, "fiery touch burns %s!", mon_nam(mtmp));
        display_m_being_hit(mtmp, HIT_ON_FIRE, dmg, 0UL, FALSE);
        (void)check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_FIRE, TELL);
        learn_it = TRUE;
        break;
    case SPE_FREEZING_TOUCH:
    case SPE_GLACIAL_GRASP:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);

        if (is_mon_immune_to_cold(mtmp))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your freezing touch!", Monnam(mtmp));
            break;
        }
        /* resist deals the damage and displays the damage dealt */
        play_sfx_sound(SFX_MONSTER_COVERED_IN_FROST);
        Your_ex(ATR_NONE, CLR_MSG_SPELL, "freezing touch sears %s!", mon_nam(mtmp));
        display_m_being_hit(mtmp, HIT_FROZEN, dmg, 0UL, FALSE);
        (void)check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_COLD, TELL);
        learn_it = TRUE;
        break;
    case SPE_RAY_OF_RADIANCE:
    case SPE_SUNLIGHT_BEAM:
        res = 1;
        reveal_invis = TRUE;
        if (disguised_mimic)
            seemimic(mtmp);

        if (is_undead(mtmp->data) || is_demon(mtmp->data) || is_were(mtmp->data) || is_vampshifter(mtmp) || hates_light(mtmp->data))
        {
            /* resist deals the damage and displays the damage dealt */
            play_sfx_sound(SFX_MONSTER_IS_HIT_WITH_CELESTIAL_MAGIC);
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "The %s sears %s!", OBJ_NAME(objects[otyp]),  mon_nam(mtmp));
            display_m_being_hit(mtmp, HIT_GENERAL, dmg, 0UL, FALSE);
            (void)inflict_spell_damage(mtmp, otmp, origmonst, dmg, AD_CLRC, TELL);
            learn_it = TRUE;
        }
        else
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by the %s!", Monnam(mtmp), OBJ_NAME(objects[otyp]));
        }
        break;
    case SPE_TOUCH_OF_DEATH:
        res = 1;
        reveal_invis = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "reach out with your deadly touch...");
        if (check_rider_death_absorption(mtmp, (const char*)0))
        {
            /* no further action */
            break;
        }
        else if (resists_death(mtmp))
        { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your touch!", Monnam(mtmp));
            break; /* skip makeknown */
        } 
        else if (magic_cancellation_success)
        {
            play_sfx_sound_at_location(SFX_UNLUCKILY_YOUR_TOUCH_DID_NOT_WORK, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Luckily for %s, it didn't work!", mon_nam(mtmp));
            break; /* skip makeknown */
        }
        else
        { //Otherwise dead
            play_sfx_sound_at_location(SFX_MONSTER_IS_HIT_WITH_DEATH_MAGIC, mtmp->mx, mtmp->my);
            display_m_being_hit(mtmp, HIT_DEATH, 1000, 0UL, FALSE);
            mtmp->mhp = 0;
            if (DEADMONSTER(mtmp)) {
                killed(mtmp);
            }
        }
        break;
    case SPE_OBLITERATE:
        res = 1;
        reveal_invis = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "reach out with your obliterating touch...");
        if (check_rider_disintegration(mtmp, (const char*)0))
        {
            /* no further action */
            break;
        }
        else if (resists_disint(mtmp) || is_peaceful(mtmp))
        { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by your touch!", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if (magic_cancellation_success)
        {
            play_sfx_sound_at_location(SFX_UNLUCKILY_YOUR_TOUCH_DID_NOT_WORK, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Luckily for %s, it didn't work!", mon_nam(mtmp));
            break; /* skip makeknown */
        }
        else
        { //Otherwise dead
            play_sfx_sound(SFX_DISINTEGRATE);
            display_m_being_hit(mtmp, HIT_DISINTEGRATED, 1000, 0UL, FALSE);
            disintegrate_mon(mtmp, 1, "obliteration spell");
        }
        break;
    case SPE_FLESH_TO_STONE:
        res = 1;
        if (resists_ston(mtmp))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
        else if (check_ability_resistance_success(mtmp, A_DEX, save_adj))
        {
            play_sfx_sound_at_location(SFX_ENEMY_RESISTANCE_SUCCESS_DEX, mtmp->mx, mtmp->my);
            pline("%s dodges your spell.", Monnam(mtmp));
        }
        else
            start_delayed_petrification(mtmp, TRUE);
        break;
    case SPE_TOUCH_OF_PETRIFICATION:
        res = 1;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "reach out with your petrifying touch...");
        if (resists_ston(mtmp))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
        else if (magic_cancellation_success)
        {
            play_sfx_sound_at_location(SFX_UNLUCKILY_YOUR_TOUCH_DID_NOT_WORK, mtmp->mx, mtmp->my);
            pline("Luckily for %s, it didn't work!", mon_nam(mtmp));
        }
        else
            start_delayed_petrification(mtmp, TRUE);
        break;

    case SPE_GAZE_OF_PETRIFICATION:
        res = 1;
        if (!m_canseeu(mtmp))
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s couldn't see your gaze.", Monnam(mtmp));
        else if (mon_reflects(mtmp, (char*)0))
        {
            if (canseemon(mtmp))
            {
                play_sfx_sound_at_location(SFX_GENERAL_REFLECTS, mtmp->mx, mtmp->my);
                (void)mon_reflects(mtmp, "Your gaze is reflected by %s.");
            }

            if (!Blind) 
            {
                if (Reflecting) 
                {
                    play_sfx_sound(SFX_GENERAL_REFLECTS);
                    (void)ureflects("Your reflected gaze is reflected away by your %s%s.", "");
                }
                if (canseemon(mtmp) && couldsee(mtmp->mx, mtmp->my)
                    && !Stone_resistance)
                {
                    You_ex(ATR_NONE, CLR_MSG_WARNING, "meet your own reflected gaze.");
                    stop_occupation();
                    if (poly_when_stoned(youmonst.data) && polymon(PM_STONE_GOLEM))
                        break;
                    play_sfx_sound(SFX_PETRIFY);
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "turn to stone...");
                    killer.format = KILLED_BY;
                    Strcpy(killer.name, mon_monster_name(mtmp));
                    done(STONING);
                }
            }
        }
        else if (resists_ston(mtmp) || !mon_can_see(mtmp) || !haseyes(mtmp->data))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
#if 0
        else if (check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, FALSE, 0, 0, TELL))
        {
            /* nothing else */
        }
#endif
        else /* You cannot dodge the gaze of Medusa! */
            minstapetrify(mtmp, TRUE);

        break;
    case SPE_POWER_WORD_KILL:
        res = 1;
        reveal_invis = TRUE;
        if (check_rider_death_absorption(mtmp, (const char*)0))
        {
            /* no further action */
            break;
        }
        else if (resists_death(mtmp))
        { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by the power word!", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if(!check_ability_resistance_success(mtmp, A_CON, save_adj)) // if (!check_magic_resistance_and_inflict_damage(mtmp, otmp, FALSE, 0, 0, TELL))
        { //Otherwise dead
            play_sfx_sound_at_location(SFX_MONSTER_IS_HIT_WITH_DEATH_MAGIC, mtmp->mx, mtmp->my);
            display_m_being_hit(mtmp, HIT_DEATH, 1000, 0UL, FALSE);
            mtmp->mhp = 0;
            if (DEADMONSTER(mtmp)) {
                killed(mtmp);
            }
        }
        else
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case SPE_POWER_WORD_STUN:
        res = 1;
        reveal_invis = TRUE;
        if (mindless(mtmp->data)) { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by the power word!", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if (is_stunned(mtmp)) { /* match effect on player */
            pline("%s does not seem more stunned than before.", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if (!check_ability_resistance_success(mtmp, A_CON, save_adj))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            play_sfx_sound_at_location(SFX_ACQUIRE_STUN, mtmp->mx, mtmp->my);
            /* Games saved by older versions have no duration in this spell's entry */
            if (max_duration <= 0)
                increase_mon_property_verbosely(mtmp, STUNNED, 10 + rnd(10));
            else
                increase_mon_property_verbosely_limited(mtmp, STUNNED, duration, max_duration);
            special_effect_wait_until_end(0);
        }
        else
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case SPE_POWER_WORD_BLIND:
        res = 1;
        reveal_invis = TRUE;
        if (!haseyes(mtmp->data) || mindless(mtmp->data))
        { /* match effect on player */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected by the power word!", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if (is_blinded(mtmp) && ((duration > 0 && get_mon_property(mtmp, BLINDED) > duration) || (mtmp->mprops[BLINDED] & ~M_TIMEOUT)))
        { /* match effect on player */
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s does not seem more blind than before.", Monnam(mtmp));
            break; /* skip makeknown */
        }
        else if (!check_ability_resistance_success(mtmp, A_CON, save_adj))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            play_sfx_sound_at_location(SFX_ACQUIRE_BLINDNESS, mtmp->mx, mtmp->my);
            increase_mon_property_verbosely_limited(mtmp, BLINDED, duration, max_duration);
            special_effect_wait_until_end(0);
        }
        else
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case WAN_SLOW_MONSTER:
    case SPE_SLOW_MONSTER:
    case SPE_MASS_SLOW:
        res = 1;
        if (origmonst)
        {
            int skill_level = get_spell_skill_level(otyp, origmonst, mtmp);
            if (skill_level > P_UNSKILLED)
                save_adj -= 2 * (skill_level - P_UNSKILLED);
        }
        if (!check_ability_resistance_success(mtmp, A_WIS, save_adj)) 
        {
            if (disguised_mimic)
                seemimic(mtmp);

            play_sfx_sound_at_location(SFX_ACQUIRE_SLOW, mtmp->mx, mtmp->my);
            increase_mon_property_verbosely_limited(mtmp, SLOWED, duration, max_duration);
            m_dowear(mtmp, FALSE, FALSE); /* might want speed boots */
            if (u.uswallow && (mtmp == u.ustuck) && is_whirly(mtmp->data)) {
                You_ex(ATR_NONE, CLR_MSG_SPELL, "disrupt %s!", mon_nam(mtmp));
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "A huge hole opens up...");
                expels(mtmp, mtmp->data, TRUE);
            }
            else
            {
                play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
                special_effect_wait_until_action(0);
                special_effect_wait_until_end(0);
            }
        }
        else
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the %s due to a successful saving throw.", Monnam(mtmp), objects[otyp].oc_class == SPBOOK_CLASS ? "spell" : "effect");
        }
        if (gainwandskill)
            wandskilladded = 3;
        break;
    case SPE_HASTE_MONSTER:
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        play_sfx_sound_at_location(SFX_ACQUIRE_HASTE, mtmp->mx, mtmp->my);
        increase_mon_property_verbosely_limited(mtmp, VERY_FAST, otmp->oclass == WAND_CLASS ? rn1(10, 100 + 60 * bcsign(otmp)) : duration, otmp->oclass == WAND_CLASS ? 10 * (100 + 60 * bcsign(otmp)) : max_duration);
        special_effect_wait_until_end(0);
        break;
    case SPE_HOLD_MONSTER:
    case SPE_MASS_HOLD:
        res = 1;
        if (origmonst)
        {
            int skill_level = get_spell_skill_level(otyp, origmonst, mtmp);
            if (skill_level > P_UNSKILLED)
                save_adj -= 2 * (skill_level - P_UNSKILLED);
        }
        if (!check_ability_resistance_success(mtmp, A_WIS, save_adj))
        {
            if (disguised_mimic)
                seemimic(mtmp);

            play_sfx_sound_at_location(SFX_ACQUIRE_PARALYSIS, mtmp->mx, mtmp->my);
            increase_mon_property_verbosely_limited(mtmp, PARALYZED, duration, max_duration);
            if (u.uswallow && (mtmp == u.ustuck) && is_whirly(mtmp->data)) 
            {
                You_ex(ATR_NONE, CLR_MSG_SPELL, "disrupt %s!", mon_nam(mtmp));
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "A huge hole opens up...");
                expels(mtmp, mtmp->data, TRUE);
            }
            else
            {
                play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
                special_effect_wait_until_action(0);
                special_effect_wait_until_end(0);
            }
        }
        else
        {
            play_sfx_sound_at_location(SFX_GENERAL_RESISTS, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case SPE_HOLD_UNDEAD:
        res = 1;
        if (origmonst)
        {
            int skill_level = get_spell_skill_level(otyp, origmonst, mtmp);
            if (skill_level > P_UNSKILLED)
                save_adj -= 2 * (skill_level - P_UNSKILLED);
        }
        if (!(is_undead(mtmp->data) || is_vampshifter(mtmp)))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
        else if (!check_ability_resistance_success(mtmp, A_WIS, save_adj))
        {
            if (disguised_mimic)
                seemimic(mtmp);

            play_sfx_sound_at_location(SFX_ACQUIRE_PARALYSIS, mtmp->mx, mtmp->my);
            increase_mon_property_verbosely_limited(mtmp, UNDEAD_IMMOBILITY, duration, max_duration);
            if (u.uswallow && (mtmp == u.ustuck) && (is_undead(mtmp->data) || is_vampshifter(mtmp)) && is_whirly(mtmp->data))
            {
                You_ex(ATR_NONE, CLR_MSG_SPELL, "disrupt %s!", mon_nam(mtmp));
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "A huge hole opens up...");
                expels(mtmp, mtmp->data, TRUE);
            }
            else
            {
                play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
                special_effect_wait_until_action(0);
                special_effect_wait_until_end(0);
            }
        }
        else
        {
            play_sfx_sound_at_location(SFX_GENERAL_RESISTS, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case WAN_SPEED_MONSTER:
    {
        res = 1;
        if (disguised_mimic)
            seemimic(mtmp);
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        play_sfx_sound_at_location(SFX_ACQUIRE_HASTE, mtmp->mx, mtmp->my);
        special_effect_wait_until_action(0);
        boolean visible_effect = increase_mon_property_verbosely_limited(mtmp, VERY_FAST, duration, max_duration);
        if (visible_effect)
            makeknown(WAN_SPEED_MONSTER);
        m_dowear(mtmp, FALSE, FALSE); /* might want speed boots */
        if (is_tame(mtmp))
            helpful_gesture = TRUE;
        special_effect_wait_until_end(0);
        if (gainwandskill)
            wandskilladded = 3;
        break;
    }
    case SPE_SILENCE:
        res = 1;
        if (!check_ability_resistance_success(mtmp, A_CHA, save_adj))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            increase_mon_property_verbosely_limited(mtmp, SILENCED, duration, max_duration);
            special_effect_wait_until_end(0);
        }
        else
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
        }
        break;
    case WAN_UNDEAD_TURNING:
    case SPE_TURN_UNDEAD:
        res = 1;
        wake = FALSE;
        if (is_undead(mtmp->data) || is_vampshifter(mtmp) || (is_demon(mtmp->data) && !is_dlord(mtmp->data) && !is_dprince(mtmp->data))) 
        {
            reveal_invis = TRUE;
            wake = TRUE;
            context.bypasses = TRUE; /* for make_corpse() */
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            int chance = 5 * (15 + (otyp == WAN_UNDEAD_TURNING ? 12 : u.ulevel) - mtmp->m_lev + (!otmp ? 0 : is_obj_blessed(otmp) ? 4 : 0) - (is_demon(mtmp->data) ? 5 : 0) - ((mtmp->data->geno & G_UNIQ) ? 10 : 0));
            int dmgdice = max(0, (chance - 100) / 15);
            dmg = dmgdice > 0 ? d(dmgdice, 6) : 0;
            (void)turn_undead_success_effect(mtmp, chance, dmg, duration);
            //(void)inflict_spell_damage(mtmp, otmp, origmonst, dmg, AD_CLRC, TELL);
            //if (!DEADMONSTER(mtmp))
            //{
            //    play_sfx_sound_at_location(SFX_ACQUIRE_FEAR, mtmp->mx, mtmp->my);
            //    monflee(mtmp, duration, FALSE, TRUE);
            //}
            special_effect_wait_until_end(0);
            if (gainwandskill)
                wandskilladded = 3;
        }
        break;
    case SPE_FEAR:
        res = 1;
        if (origmonst)
        {
            int skill_level = get_spell_skill_level(otyp, origmonst, mtmp);
            if (skill_level > P_UNSKILLED)
                save_adj -= 2 * (skill_level - P_UNSKILLED);
        }
        if (!DEADMONSTER(mtmp))
        {
            if(resists_fear(mtmp))
            {
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mtmp));
            }
            else if (check_ability_resistance_success(mtmp, A_WIS, save_adj))
            {
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists the spell due to a successful saving throw!", Monnam(mtmp));
            }
            else
            {
                play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
                special_effect_wait_until_action(0);
                make_mon_fearful(mtmp, duration);
                special_effect_wait_until_end(0);
            }
        }
        break;
    case WAN_RESURRECTION:
    case SPE_RESURRECTION:
        wake = FALSE;
        if (revive_from_inventory(mtmp))
        {
            res = 1;
            wake = TRUE;
            if (gainwandskill)
                wandskilladded = 3;
        }
        break;
    case SPE_NEGATE_UNDEATH:
        wake = FALSE;
        if (is_undead(mtmp->data) || is_vampshifter(mtmp)) {
            res = 1;
            reveal_invis = TRUE;
            wake = TRUE;
            dmg = max(mtmp->mhp, dmg);
            context.bypasses = TRUE; /* for make_corpse() */
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            if (!check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_CLRC, TELL_LETHAL_STYLE))
            {
                if (!DEADMONSTER(mtmp))
                {
                    play_sfx_sound_at_location(SFX_ACQUIRE_FEAR, mtmp->mx, mtmp->my);
                    monflee(mtmp, duration, FALSE, TRUE);
                }
            }
            special_effect_wait_until_end(0);
        }
        break;
    case SPE_BANISH_DEMON:
        wake = FALSE;
        if (is_demon(mtmp->data))
        {
            res = 1;
            reveal_invis = TRUE;
            wake = TRUE;
            dmg = max(mtmp->mhp, dmg);
            context.bypasses = TRUE; /* for make_corpse() */
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            if (!check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE, dmg, AD_CLRC, TELL_LETHAL_STYLE))
            {
                if (!DEADMONSTER(mtmp))
                {
                    play_sfx_sound_at_location(SFX_ACQUIRE_FEAR, mtmp->mx, mtmp->my);
                    monflee(mtmp, duration, FALSE, TRUE);
                }
            }
            special_effect_wait_until_end(0);
        }
        break;
    case SPE_CHARM_MONSTER:
    case SPE_DOMINATE_MONSTER:
    {
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        debugprint("dominate/charm monster before: otyp=%d, mnum=%d, mx=%d, my=%d, tame=%d", otyp, mtmp->mnum, mtmp->mx, mtmp->my, is_tame(mtmp));
        helpful_gesture = (maybe_tame(mtmp, otmp, &youmonst, otyp == SPE_DOMINATE_MONSTER ? "permanently charmed" : "charmed") == 1 || is_tame(mtmp));
        debugprint("dominate/charm monster after: otyp=%d, mnum=%d, mx=%d, my=%d, tame=%d, res=%d", otyp, mtmp->mnum, mtmp->mx, mtmp->my, is_tame(mtmp), (int)helpful_gesture);
        special_effect_wait_until_end(0);
        break;
    }
    case SPE_CONTROL_UNDEAD:
    case SPE_DOMINATE_UNDEAD:
    {
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        debugprint("control undead before: otyp=%d, mnum=%d, mx=%d, my=%d, tame=%d", otyp, mtmp->mnum, mtmp->mx, mtmp->my, is_tame(mtmp));
        helpful_gesture = (maybe_controlled(mtmp, otmp, &youmonst, otyp == SPE_DOMINATE_UNDEAD ? "permanently controlled" : "controlled") == 1 || is_tame(mtmp));
        debugprint("control undead after: otyp=%d, mnum=%d, mx=%d, my=%d, tame=%d, res=%d", otyp, mtmp->mnum, mtmp->mx, mtmp->my, is_tame(mtmp), (int)helpful_gesture);
        special_effect_wait_until_end(0);
        break;
    }
    case WAN_POLYMORPH:
    case SPE_POLYMORPH_OTHER:
    case POT_POLYMORPH:
        res = 1;
        if (is_tailed_long_worm(mtmp->data) && has_mcorpsenm(mtmp)) 
        {
            /* if a long worm has mcorpsenm set, it was polymophed by
               the current zap and shouldn't be affected if hit again */
            ;
        } 
        else if (resists_magic(mtmp) || resists_polymorph(mtmp))
        {
            /* magic missile resistance protects from polymorph traps, so make
               it guard against involuntary polymorph attacks too... */
            play_sfx_sound_at_location(SFX_POLYMORPH_FAIL, mtmp->mx, mtmp->my);
            m_shieldeff(mtmp);
        }
        else if (!check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, FALSE, 0, 0, NOTELL))
        {
            boolean polyspot = (otyp != POT_POLYMORPH),
                    give_msg = (!Hallucination
                                && (canseemon(mtmp)
                                    || (u.uswallow && mtmp == u.ustuck)));

            /* dropped inventory (due to death by system shock,
               or loss of wielded weapon and/or worn armor due to
               limitations of new shape) won't be hit by this zap */
            if (polyspot)
                for (obj = mtmp->minvent; obj; obj = obj->nobj)
                    bypass_obj(obj);

            /* natural shapechangers aren't affected by system shock
               (unless protection from shapechangers is interfering
               with their metabolism...) */
            if (mtmp->cham == NON_PM && !rn2(25))
            {
                if (canseemon(mtmp)) 
                {
                    play_simple_monster_sound(mtmp, MONSTER_SOUND_TYPE_SHUDDER);
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s shudders!", Monnam(mtmp));
                    learn_it = TRUE;
                }
                /* context.bypasses = TRUE; ## for make_corpse() */
                /* no corpse after system shock */
                xkilled(mtmp, XKILL_GIVEMSG | XKILL_NOCORPSE);
            } 
            else if (newcham_ex(mtmp, (struct permonst *) 0, 0, polyspot, give_msg, get_obj_polymorph_duration(otmp), FALSE, FALSE, FALSE, FALSE) != 0
                       /* if shapechange failed because there aren't
                          enough eligible candidates (most likely for
                          vampshifter), try reverting to original form */
                       || (mtmp->cham >= LOW_PM && newcham(mtmp, &mons[mtmp->cham], mtmp->cham_subtype, polyspot, give_msg) != 0)) 
            {
                if (give_msg && (canspotmon(mtmp)
                    || (u.uswallow && mtmp == u.ustuck)))
                {
                    learn_it = TRUE;
                    if (!(u.uswallow && mtmp == u.ustuck))
                    {
                        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
                        special_effect_wait_until_action(0);
                        special_effect_wait_until_end(0);
                    }
                }
            }

            /* do this even if polymorphed failed (otherwise using
               flags.mon_polycontrol prompting to force mtmp to remain
               'long worm' would prompt again if zap hit another segment) */
            if (!DEADMONSTER(mtmp) && is_tailed_long_worm(mtmp->data)) 
            {
                int mnum = mtmp->mnum;
                if (!has_mcorpsenm(mtmp))
                    newmcorpsenm(mtmp);
                /* flag to indicate that mtmp became a long worm
                   on current zap, so further hits (on mtmp's new
                   tail) don't do further transforms */
                MCORPSENM(mtmp) = mnum; // PM_LONG_WORM;
                /* flag to indicate that cleanup is needed; object
                   bypass cleanup also clears mon->mextra->mcorpsenm
                   for all long worms on the level */
                context.bypasses = TRUE;
            }
        }
        else
        {
            play_sfx_sound_at_location(SFX_POLYMORPH_FAIL, mtmp->mx, mtmp->my);
        }
        if (gainwandskill)
            wandskilladded = 3;
        break;
    case WAN_CANCELLATION:
    case SPE_CANCELLATION:
        res = 1;
        if (disguised_mimic)
            seemimic(mtmp);
        if ((mtmp->cham != NON_PM || has_mmonst(mtmp)) && !has_unchanging(mtmp))
            revert_mon_polymorph(mtmp, FALSE, TRUE, TRUE, TRUE);
        if (!has_cancellation_resistance(mtmp))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            special_effect_wait_until_action(0);
            (void)cancel_monst(mtmp, otmp, TRUE, TRUE, FALSE, duration, max_duration);
            (void)nonadditive_increase_mon_property_verbosely(mtmp, CANCELLATION_RESISTANCE, 10);
            special_effect_wait_until_end(0);
        }
        if (gainwandskill)
            wandskilladded = 3;
        break;
    case WAN_DISJUNCTION:
    case SPE_DISJUNCTION:
        res = 1;
        if (disguised_mimic)
            seemimic(mtmp);
        if ((mtmp->cham != NON_PM || has_mmonst(mtmp)) && !has_unchanging(mtmp))
            revert_mon_polymorph(mtmp, FALSE, TRUE, TRUE, TRUE);
        /* Unaffected by cancellation resistance */
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        (void)cancel_monst(mtmp, otmp, TRUE, TRUE, FALSE, duration, max_duration);
        special_effect_wait_until_end(0);
        if (gainwandskill)
            wandskilladded = 3;
        break;
    case SPE_LOWER_MAGIC_RESISTANCE:
    case SPE_DIMINISH_MAGIC_RESISTANCE:
    case SPE_ABOLISH_MAGIC_RESISTANCE:
    case SPE_NEGATE_MAGIC_RESISTANCE:
    case SPE_FORBID_SUMMONING:
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        (void)add_temporary_property(mtmp, otmp, TRUE, TRUE, FALSE, d(objects[otmp->otyp].oc_spell_dur_dice, objects[otmp->otyp].oc_spell_dur_diesize) + objects[otmp->otyp].oc_spell_dur_plus, objects[otmp->otyp].oc_spell_dur_dice * objects[otmp->otyp].oc_spell_dur_diesize + objects[otmp->otyp].oc_spell_dur_plus);
        special_effect_wait_until_end(0);
        break;
    case WAN_TELEPORTATION:
    case SPE_TELEPORT_MONSTER:
        res = 1;
        debugprint("bhitm teleport: mnum=%d, isshk=%d", mtmp->mnum, (int)is_mon_isshk(mtmp));
        if (disguised_mimic)
            seemimic(mtmp);
        reveal_invis = !u_teleport_mon(mtmp, TRUE);
        if (gainwandskill)
            wandskilladded = 3;
        break;
    case WAN_MAKE_INVISIBLE: {
        res = 1;
        int oldinvis = is_invisible(mtmp);

        if (disguised_mimic)
            seemimic(mtmp);
        
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        increase_mon_property_verbosely_limited(mtmp, INVISIBILITY, duration, max_duration);
        special_effect_wait_until_end(0);
        newsym(mtmp->mx, mtmp->my);
        flush_screen(1);
        if (gainwandskill)
            wandskilladded = 3;
        if (!oldinvis && knowninvisible(mtmp)) {
            reveal_invis = TRUE;
            learn_it = TRUE;
        }
        break;
    }
    case WAN_LOCKING:
    case SPE_WIZARD_LOCK:
        wake = closeholdingtrap(mtmp, &learn_it);
        if (wake)
        {
            if (gainwandskill)
                wandskilladded = 3;
            res = 1;
        }
        break;
    case SPE_PROBE:
    case WAN_PROBING:
        issue_achievement(GUI_ACHIEVEMENT_USED_WAND_OF_PROBING);
        res = 1;
        wake = FALSE;
        reveal_invis = TRUE;
        probe_monster(mtmp);
        if (gainwandskill)
            wandskilladded = 1;
        learn_it = TRUE;
        break;
    case WAN_OPENING:
    case SPE_KNOCK:
        wake = FALSE; /* don't want immediate counterattack */
        if (u.uswallow && mtmp == u.ustuck) {
            res = 1;
            if (is_animal(mtmp->data)) {
                if (Blind)
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "a sudden rush of air!");
                else
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s opens its mouth!", Monnam(mtmp));
            }
            expels(mtmp, mtmp->data, TRUE);
            /* zap which hits steed will only release saddle if it
               doesn't hit a holding or falling trap; playability
               here overrides the more logical target ordering */
            if (gainwandskill)
                wandskilladded = 3;
        } else if (openholdingtrap(mtmp, &learn_it)) {
            res = 1;
            if (gainwandskill)
                wandskilladded = 3;
            break;
        } else if (openfallingtrap(mtmp, TRUE, &learn_it)) {
            /* mtmp might now be on the migrating monsters list */
            res = 1;
            if (gainwandskill)
                wandskilladded = 3;
            break;
        } else if ((obj = which_armor(mtmp, W_SADDLE)) != 0) {
            res = 1;
            char buf[BUFSZ];

            Strcpy(buf, Monnam_possessive_ex(mtmp, distant_name(obj, xname), "on"));
            if (cansee(mtmp->mx, mtmp->my)) {
                if (!canspotmon(mtmp))
                    Strcpy(buf, An(distant_name(obj, xname)));
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s falls to the %s.", buf,
                      surface(mtmp->mx, mtmp->my));
            } else if (canspotmon(mtmp)) {
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s falls off.", buf);
            }
            debugprint("bhitm");
            obj_extract_self(obj);
            mdrop_obj(mtmp, obj, FALSE, TRUE);
            if (gainwandskill)
                wandskilladded = 3;
        }
        break;
    case JAR_OF_MEDICINAL_SALVE:
    case SPE_CURE_SICKNESS:
    {
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        play_sfx_sound_at_location(SFX_CURE_AILMENT, mtmp->mx, mtmp->my);
        special_effect_wait_until_action(0);

    cure_sickness_here:
        {
            boolean was_sick = is_sick(mtmp);
            boolean had_sick = !!mtmp->mprops[SICK];
            mtmp->mprops[SICK] &= ~(M_INTRINSIC_ACQUIRED | M_TIMEOUT);

            boolean was_food_poisoned = is_food_poisoned(mtmp);
            boolean had_food_poisoned = !!mtmp->mprops[FOOD_POISONED];
            mtmp->mprops[FOOD_POISONED] &= ~(M_INTRINSIC_ACQUIRED | M_TIMEOUT);

            boolean was_turning_into_slime = is_turning_into_slime(mtmp);
            boolean had_slimed = !!mtmp->mprops[SLIMED];
            mcuresliming(mtmp, FALSE);

            boolean was_mummy_rotted = is_mummy_rotted(mtmp);
            boolean had_mummy_rot = !!mtmp->mprops[MUMMY_ROT];
            mtmp->mprops[MUMMY_ROT] &= ~(M_INTRINSIC_ACQUIRED | M_TIMEOUT);

            if (!is_sick(mtmp) && !is_food_poisoned(mtmp) && !is_turning_into_slime(mtmp) && !is_mummy_rotted(mtmp) && (was_sick || was_food_poisoned || was_turning_into_slime || was_mummy_rotted))
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s looks much better!", Monnam(mtmp));
            else if (!has_sick(mtmp) && had_sick)
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its terminal illness!", Monnam(mtmp));
            else if (!has_food_poisoned(mtmp) && had_food_poisoned)
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its food poisoning!", Monnam(mtmp));
            else if (!has_mummy_rot(mtmp) && had_mummy_rot)
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its mummy rot!", Monnam(mtmp));
            else if (!has_slimed(mtmp) && had_slimed)
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its sliming!", Monnam(mtmp));
            else if (!surpress_noeffect_message)
                pline("Nothing much seems to happen to %s.", mon_nam(mtmp));
        }
        special_effect_wait_until_end(0);
        newsym(mtmp->mx, mtmp->my);
        flush_screen(1);
        break;
    }
    case SPE_CURE_BLINDNESS:
    {
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        play_sfx_sound_at_location(SFX_CURE_AILMENT, mtmp->mx, mtmp->my);
        special_effect_wait_until_action(0);
        boolean was_blinded = is_blinded(mtmp);
        boolean had_blinded = !!mtmp->mprops[BLINDED];
        mtmp->mprops[BLINDED] &= ~(M_INTRINSIC_ACQUIRED | M_TIMEOUT);
        if (!is_blinded(mtmp) && was_blinded)
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s can see again!", Monnam(mtmp));
        else if (!mtmp->mprops[BLINDED] && had_blinded)
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its underlying blindness!", Monnam(mtmp));
        else
            pline("Nothing much seems to happen to %s.", mon_nam(mtmp));

        special_effect_wait_until_end(0);
        newsym(mtmp->mx, mtmp->my);
        flush_screen(1);
        break;
    }
    case SPE_CURE_PETRIFICATION:
cure_petrification_here:
    {
        res = 1;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        play_sfx_sound_at_location(SFX_CURE_AILMENT, mtmp->mx, mtmp->my);
        special_effect_wait_until_action(0);
        boolean was_stoning = is_stoning(mtmp);
        boolean had_stoned = !!mtmp->mprops[STONED];
        mtmp->mprops[STONED] &= ~(M_INTRINSIC_ACQUIRED | M_TIMEOUT);
        if (!is_stoning(mtmp) && was_stoning)
        {
            learn_it = TRUE;
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s stops solidifying!", Monnam(mtmp));
        }
        else if (!mtmp->mprops[STONED] && had_stoned)
        {
            learn_it = TRUE;
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s is cured of its petrification!", Monnam(mtmp));
        }
        else
            pline("Nothing much seems to happen to %s.", mon_nam(mtmp));
        special_effect_wait_until_end(0);
        newsym(mtmp->mx, mtmp->my);
        flush_screen(1);
        break;
    }
    case SPE_RESTORE_ABILITY:
    {
        res = 1;
        reveal_invis = TRUE;
        wake = FALSE; /* wakeup() makes the target angry */
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        play_sfx_sound_at_location(SFX_RESTORE_ABILITY, mtmp->mx, mtmp->my);
        special_effect_wait_until_action(0);
        if (m_restore_ability(mtmp, FALSE, FALSE))
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s seems to feel good!", Monnam(mtmp));
        else
            pline("Nothing much seems to happen to %s.", mon_nam(mtmp));
        special_effect_wait_until_end(0);
        newsym(mtmp->mx, mtmp->my);
        flush_screen(1);
        break;
    }
    case JAR_OF_EXTRA_HEALING_SALVE:
    case JAR_OF_GREATER_HEALING_SALVE:
    case JAR_OF_PRODIGIOUS_HEALING_SALVE:
    case GRAIL_OF_HEALING:
    case SPE_MINOR_HEALING:
    case SPE_HEALING:
    case SPE_EXTRA_HEALING:
    case SPE_GREATER_HEALING:
    case SPE_PRODIGIOUS_HEALING:
    case SPE_FULL_HEALING:
        res = 1;
        reveal_invis = TRUE;
        if (otyp == GRAIL_OF_HEALING && (is_undead(mtmp->data) || is_demon(mtmp->data) || is_vampshifter(mtmp)))
        {
            dmg = d(48, 6);
            context.bypasses = TRUE; /* for make_corpse() */
            int hp_before = mtmp->mhp;
            deduct_monster_hp(mtmp, adjust_damage(dmg, &youmonst, mtmp, AD_CLRC, ADFLAGS_SPELL_DAMAGE));
            int hp_after = mtmp->mhp;

            int damagedealt = hp_before - hp_after;
            if (damagedealt > 0)
            {
                pline_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_orange2, "%s sustains %d damage!", Monnam(mtmp), damagedealt);
                display_m_being_hit(mtmp, HIT_GENERAL, damagedealt, 0UL, FALSE);
            }
            if (DEADMONSTER(mtmp))
            {
                if (m_using)
                    monkilled(mtmp, "", AD_CLRC, 0);
                else
                    killed(mtmp);
            }
        }
        else if (mtmp->data != &mons[PM_PESTILENCE] && is_living(mtmp->data))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            wake = FALSE; /* wakeup() makes the target angry */

            play_sfx_sound_at_location(SFX_HEALING, mtmp->mx, mtmp->my);
            special_effect_wait_until_action(0);
            deduct_monster_hp(mtmp, -(d(objects[otyp].oc_wsdice, objects[otyp].oc_wsdam) + objects[otyp].oc_wsdmgplus));

            if (canseemon(mtmp)) {
                if (disguised_mimic) {
                    if (is_obj_mappear(mtmp,STRANGE_OBJECT)) {
                        /* it can do better now */
                        set_mimic_sym(mtmp);
                        newsym(mtmp->mx, mtmp->my);
                    } else
                        mimic_hit_msg(mtmp, otyp);
                } else
                    pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s looks %s.", Monnam(mtmp),
                          otyp == SPE_PRODIGIOUS_HEALING || otyp == JAR_OF_PRODIGIOUS_HEALING_SALVE || otyp == GRAIL_OF_HEALING ? "vastly better" :
                        otyp == SPE_GREATER_HEALING || otyp == JAR_OF_GREATER_HEALING_SALVE ? "much, much better" :
                        otyp == SPE_EXTRA_HEALING || otyp == JAR_OF_EXTRA_HEALING_SALVE ? "much better" : 
                        otyp == SPE_FULL_HEALING ? "completely healed" : 
                        "better");
            }

            if (otyp == GRAIL_OF_HEALING)
            {
                if (has_stoned(mtmp))
                {
                    (void)set_mon_property_b(mtmp, STONED, 0, canseemon(mtmp));
                    if (canseemon(mtmp))
                        pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s looks limber!", Monnam(mtmp));
                }

                if (has_slimed(mtmp))
                    mcuresliming(mtmp, canseemon(mtmp));

                if (is_tame(mtmp))
                {
                    if (EDOG(mtmp)->hungrytime < monstermoves + 500)
                        EDOG(mtmp)->hungrytime = monstermoves + 500;
                }
            }

            if (is_tame(mtmp) || is_peaceful(mtmp)) {
                adjalign(Role_if(PM_HEALER) ? 1 : sgn(u.ualign.type));
            }

            if (otyp == GRAIL_OF_HEALING)
            {
                surpress_noeffect_message = TRUE;
                goto cure_sickness_here;
            }

            special_effect_wait_until_end(0);
        }
        else if (mtmp->data == &mons[PM_PESTILENCE])
        { /* Pestilence */
            /* Pestilence will always resist; damage is half of 3d{4,8,12} */
            (void) check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, TRUE,
                          d(3, otyp == SPE_FULL_HEALING ? 12 : otyp == SPE_EXTRA_HEALING ? 8 : 4), AD_CLRC, TELL);
        }
        else
        { /* Undead and other nonliving such as golems */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
        break;
    case SPE_REPLENISH_UNDEATH:
    case SPE_GREATER_UNDEATH_REPLENISHMENT:
        res = 1;
        reveal_invis = TRUE;
        if (is_undead(mtmp->data))
        {
            wake = FALSE; /* wakeup() makes the target angry */

            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
            play_sfx_sound_at_location(SFX_HEALING, mtmp->mx, mtmp->my);
            special_effect_wait_until_action(0);
            mtmp->mhp += dmg;

            if (mtmp->mhp > mtmp->mhpmax)
                mtmp->mhp = mtmp->mhpmax;

            if (canseemon(mtmp))
            {
                if (disguised_mimic) 
                {
                    if (is_obj_mappear(mtmp, STRANGE_OBJECT))
                    {
                        /* it can do better now */
                        set_mimic_sym(mtmp);
                        newsym(mtmp->mx, mtmp->my);
                    }
                    else
                        mimic_hit_msg(mtmp, otyp);
                }
                else
                    pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s looks %s.", Monnam(mtmp),
                        otyp == SPE_GREATER_UNDEATH_REPLENISHMENT ? "much better" : "better");
            }
            special_effect_wait_until_end(0);
        }
        else
        { /* Non-undead */
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mtmp->mx, mtmp->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected.", Monnam(mtmp));
        }
        break;
    case WAN_LIGHT: /* (broken wand) */
        res = 1;
        if (flash_hits_mon(mtmp, otmp)) {
            learn_it = TRUE;
            reveal_invis = TRUE;
        }
        break;
    case WAN_SLEEP: /* (broken wand) */
        res = 1;
        /* [wakeup() doesn't rouse victims of temporary sleep,
           so it's okay to leave `wake' set to TRUE here] */
        reveal_invis = TRUE;
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, mtmp->mx, mtmp->my, FALSE);
        special_effect_wait_until_action(0);
        if (sleep_monst(mtmp, otmp, origmonst, duration, 0, TRUE))
            slept_monst(mtmp);
        special_effect_wait_until_end(0);
        if (!Blind)
            learn_it = TRUE;
        break;
    case JAR_OF_BASILISK_BLOOD:
    case SPE_STONE_TO_FLESH:
        res = 1;
        if (mtmp->mnum == PM_STONE_GOLEM) {
            char *name = Monnam(mtmp);

            /* turn into flesh golem */
            if (newcham(mtmp, &mons[PM_FLESH_GOLEM], 0, FALSE, FALSE)) {
                if (canseemon(mtmp))
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s turns to flesh!", name);
            } else {
                if (canseemon(mtmp))
                    pline("%s looks rather fleshy for a moment.", name);
            }
        } else
            wake = FALSE;
        if (otyp == JAR_OF_BASILISK_BLOOD)
            goto cure_petrification_here;
        break;
    case SPE_DRAIN_LEVEL:
    {
        res = 1;
        if (disguised_mimic)
            seemimic(mtmp);

        int basedmg = monbasehp_per_lvl(mtmp);
        dmg = basedmg + (int)monhpadj_per_lvl(mtmp);

        if (resists_drli(mtmp))
        {
            m_shieldeff(mtmp);
        }
        else if (!check_magic_resistance_and_inflict_damage(mtmp, otmp, origmonst, FALSE, dmg, AD_DRLI, NOTELL) && !DEADMONSTER(mtmp))
        {
            double damage = adjust_damage(dmg, origmonst, mtmp, AD_DRLI, ADFLAGS_SPELL_DAMAGE);
            double bdamage = adjust_damage(basedmg, origmonst, mtmp, AD_DRLI, ADFLAGS_SPELL_DAMAGE);

            deduct_monster_hp(mtmp, damage);
            mtmp->mbasehpdrain -= (int)floor(bdamage);
            mtmp->mhpmax -= (int)floor(damage);

            /* die if already level 0, regardless of hit points */
            if (DEADMONSTER(mtmp) || mtmp->mhpmax <= 0 || mtmp->m_lev < 1)
            {
                killed(mtmp);
            }
            else
            {
                mtmp->m_lev--;
                if (canseemon(mtmp))
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s suddenly seems weaker!", Monnam(mtmp));
            }
            update_mon_maxhp(mtmp);
        }
        break;
    }
    case SPE_RAISE_MINOR_ZOMBIE:
    case SPE_RAISE_MINOR_MUMMY:
    case SPE_RAISE_GIANT_ZOMBIE:
    case SPE_RAISE_GIANT_MUMMY:
    case SPE_RAISE_DRACOLICH:
    case SPE_RAISE_ELDER_DRACOLICH:
        wake = FALSE; /* these spells act only on corpses */
        break;
    case WAN_NOTHING:
        wake = FALSE;
        break;
    default:
        //impossible("What an interesting effect (%d)", otyp);
        break;
    }

    if (wake)
    {
        if (!DEADMONSTER(mtmp))
        {
            wakeup(mtmp, helpful_gesture ? FALSE : TRUE);
            if(!is_peaceful(mtmp))
            {
               m_respond(mtmp);
                if (is_mon_isshk(mtmp) && !*u.ushops)
                    hot_pursuit(mtmp);
            }
        }
        else if (M_AP_TYPE(mtmp))
            seemimic(mtmp); /* might unblock if mimicing a boulder/door */
    }

    /* note: bhitpos won't be set if swallowed, but that's okay since
     * reveal_invis will be false.  We can't use mtmp->mx, my since it
     * might be an invisible worm hit on the tail.
     */
    if (reveal_invis) 
    {
        if (!DEADMONSTER(mtmp) && cansee(bhitpos.x, bhitpos.y)
            && !canspotmon(mtmp))
            map_invisible(bhitpos.x, bhitpos.y);
    }

    if (wandskilladded > 0)
        use_skill(P_WAND, wandskilladded);
    /* if effect was observable then discover the wand type provided
       that the wand itself has been seen */
    boolean obj_gone = finish_obj_tracking(trackid);
    if (learn_it)
    {
        if (obj_gone)
            makeknown(otyp);
        else
            learnwand(otmp);
    }
    return res;
}

void
probe_monster(struct monst *mtmp)
{
    mstatusline(mtmp);
    if (!notonhead)
    {
        issue_breadcrumb("probe_monster");
        monsterdescription_ex(mtmp, TRUE);
        //display_monster_information(mtmp);
        display_monster_inventory(mtmp, TRUE);
    }
}

int probe_object(struct obj *obj)
{
    int res = !is_obj_dknown(obj);
    /* target object has now been "seen (up close)" */
    set_obj_dknown(obj, 1);
    if (Is_container(obj) || obj->otyp == STATUE)
    {
        set_obj_cknown(obj, 1);
        set_obj_lknown(obj, 1);
        set_obj_tknown(obj, 1);
        if (!obj->cobj)
        {
            pline("%s empty.", Tobjnam(obj, "are"));
        }
        else if (SchroedingersBox(obj))
        {
            /* we don't want to force alive vs dead
               determination for Schroedinger's Cat here,
               so just make probing be inconclusive for it */
            You("aren't sure whether %s has %s or its corpse inside.",
                the(xname(obj)),
                /* unfortunately, we can't tell whether rndmonnam()
                   picks a form which can't leave a corpse */
                an(Hallucination ? rndmonnam((char*)0) : "cat"));
            set_obj_cknown(obj, 0);
        }
        else
        {
            struct obj* o;
            /* view contents (not recursively) */
            for (o = obj->cobj; o; o = o->nobj)
                set_obj_dknown(o, 1); /* "seen", even if blind */
            (void)display_cinventory(obj);
        }
        res = 1;
    }
    else if (is_obj_rotting_corpse(obj))
    {
        res = corpsedescription(obj);
    }
    return res;
}

void display_monster_information(struct monst *mtmp)
{
    if (!mtmp)
        return;

    winid datawin = WIN_ERR;

    datawin = create_nhwindow(NHW_MENU);

    print_monster_intrinsics(datawin, mtmp, mtmp->data, FALSE);
    print_monster_statistics(datawin, mtmp, mtmp->data);

    display_nhwindow(datawin, FALSE);
    destroy_nhwindow(datawin), datawin = WIN_ERR;

}

/* TRUE if an item the player has identified conveys prop_index to mon */
static boolean
mon_extrinsic_source_known(struct monst *mon, int prop_index)
{
    struct obj *otmp;

    for (otmp = mon->minvent; otmp; otmp = otmp->nobj)
    {
        if (item_is_giving_monster_power(mon, otmp, prop_index, TRUE))
            return TRUE;
    }
    return FALSE;
}

void print_monster_intrinsics(winid datawin, struct monst *mtmp, struct permonst *ptr, boolean probing)
{
    if (!ptr)
        return;

    if (datawin == WIN_ERR)
        return;

    boolean is_you = (mtmp == &youmonst);
    char buf[BUFSZ];

    /* Abilities */
    Sprintf(buf, "%s abilities:", !mtmp || is_you ? "Innate" : "Current");
    putstr(datawin, ATR_HEADING, buf);

    int abilcnt = 0;

    for (int i = 1; i <= LAST_PROP; i++)
    {
        boolean has_innate = FALSE;
        boolean has_innate2 = FALSE;
        boolean has_extrinsic = FALSE;
        boolean has_instrinsic_acquired = FALSE;
        boolean has_temporary = FALSE;
        boolean has_recurring = FALSE;
        unsigned short temp_dur = 0;

        uint64_t ibit = prop_to_innate(i);
        uint64_t ibit2 = prop_to_innate2(i);

        if (ptr->mresists & ibit)
            has_innate = TRUE;

        if (ptr->mresists2 & ibit2)
            has_innate2 = TRUE;

        if (mtmp && (mtmp->mprops[i] & M_EXTRINSIC) != 0
            && (is_you || probing || mon_extrinsic_source_known(mtmp, i)))
            has_extrinsic = TRUE;

        if (mtmp && (mtmp->mprops[i] & M_INTRINSIC_ACQUIRED) != 0)
            has_instrinsic_acquired = TRUE;
        
        temp_dur = mtmp  ? (mtmp->mprops[i] & M_TIMEOUT) : 0;
        if (temp_dur)
        {
            if(property_definitions[i].recurring)
                has_recurring = TRUE;
            else
                has_temporary = TRUE;
        }
        boolean has_property = has_innate || has_innate2 || has_extrinsic || has_instrinsic_acquired || has_temporary || has_recurring;

        if (has_property)
        {
            char endbuf[BUFSZ];
            char endbuf2[BUFSZ];
            Strcpy(endbuf, "");
            Strcpy(endbuf2, "");

#if 0
            if (has_innate || has_innate2)
            {
                if (strcmp(endbuf, ""))
                    Strcat(endbuf, ", ");

                Strcat(endbuf, "innate");
            }
#endif

            if (has_extrinsic)
            {
                if (strcmp(endbuf, ""))
                    Strcat(endbuf, ", ");

                Strcat(endbuf, "extrinsic");
            }

            if (has_instrinsic_acquired)
            {
                if (strcmp(endbuf, ""))
                    Strcat(endbuf, ", ");

                Strcat(endbuf, "acquired");
            }

            if (has_temporary)
            {
                if (strcmp(endbuf, ""))
                    Strcat(endbuf, ", ");

                Sprintf(eos(endbuf), "temporary for %d turn%s", temp_dur, plur(temp_dur));
            }

            if (strcmp(endbuf, ""))
            {
                *endbuf = highc(*endbuf);
                Sprintf(endbuf2, " (%s)", endbuf);
            }

            char namebuf[BUFSZ] = "";
            Strcpy(namebuf, get_property_name(i));
            *namebuf = highc(*namebuf);

            abilcnt++;
            Sprintf(buf, " %2d - %s%s", abilcnt, namebuf, endbuf2);            
            putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
        }
    }

    if (!abilcnt)
    {
        Strcpy(buf, " (None)");        
        putstr(datawin, 0, buf);
    }

    /* Classifications */
    Strcpy(buf, "Classifications:");
    putstr(datawin, ATR_HEADING, buf);

    abilcnt = 0;

    for (int j = 1; j <= NUM_MFLAGS; j++)
    {
        for (int i = 0; i < NUM_UNSIGNED_LONG_BITS; i++)
        {
            uint64_t bit = 0x00000001UL;
            if (i > 0)
                bit = bit << i;

            uint64_t mflags = 
                j == 1 ? ptr->mflags1 : j == 2 ? ptr->mflags2 : j == 3 ? ptr->mflags3 : j == 4 ? ptr->mflags4 :
                j == 5 ? ptr->mflags5 : j == 6 ? ptr->mflags6 : j == 7 ? ptr->mflags7 : j == 8 ? ptr->mflags8 :
                ptr->mflags1; /* Fall back case*/

            if (mflags & bit)
            {
                char descbuf[BUFSZ] = "";
                Strcpy(descbuf, get_mflag_description(bit, FALSE, j));
                if (strcmp(descbuf, ""))
                {
                    *descbuf = highc(*descbuf);
                    abilcnt++;
                    Sprintf(buf, " %2d - %s", abilcnt, descbuf);                    
                    putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
                }
            }
        }
    }

    /* Heads */
    if (!(ptr->heads == 1 && (!mtmp || mtmp->heads_left == 1)))
    {
        char headbuf[BUFSZ];
        switch (ptr->heads)
        {
        case 0:
            Strcpy(headbuf, "Headless");
            break;
        case 1:
            Strcpy(headbuf, "Single-headed");
            break;
        case 2:
            Strcpy(headbuf, "Two-headed");
            break;
        case 3:
            Strcpy(headbuf, "Three-headed");
            break;
        default:
            Sprintf(headbuf, "%d-headed", ptr->heads);
            break;
        }

        if (mtmp && (mtmp->heads_left != ptr->heads || mtmp->heads_tamed > 0))
        {
            Strcat(headbuf, " (");
            if(mtmp->heads_left != ptr->heads)
                Sprintf(eos(headbuf), "%d head%s left", mtmp->heads_left, plur(mtmp->heads_left));
            if (mtmp->heads_tamed > 0)
            {
                if (mtmp->heads_left != ptr->heads)
                    Sprintf(eos(headbuf), ", %d tamed", mtmp->heads_tamed);
                else
                    Sprintf(eos(headbuf), "%d head%s tamed", mtmp->heads_tamed, plur(mtmp->heads_tamed));
            }
            Strcat(headbuf, ")");
        }
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, headbuf);        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (!abilcnt)
    {
        Strcpy(buf, " (None)");        
        putstr(datawin, 0, buf);
    }

    /* Resistances implied by abilities and classifications */
    Strcpy(buf, "Implied resistances:");
    putstr(datawin, ATR_HEADING, buf);

    abilcnt = 0;

    if (mtmp && resists_bisection(mtmp))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists bisection");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_charm(mtmp) : pm_resists_charm(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists charm");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_death(mtmp) : pm_resists_death(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists death effects");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_disint(mtmp) : pm_resists_disint(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists disintegration");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_fear(mtmp) : pm_resists_fear(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists fear");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_drain(mtmp) : pm_resists_drain(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists level drain");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_lycanthropy(mtmp) : pm_resists_lycanthropy(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists lycanthropy");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_magic(mtmp) : pm_resists_magic(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists magic");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_polymorph(mtmp) : pm_resists_polymorph(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists polymorph");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_paralysis(mtmp) : pm_resists_paralysis(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists paralysis");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_ston(mtmp) : pm_resists_ston(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists petrification");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_poison(mtmp) : pm_resists_poison(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists poison");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_sickness(mtmp) : pm_resists_sickness(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists sickness");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_sleep(mtmp) : pm_resists_sleep(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists sleep");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_slime(mtmp) : slimeproof(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists sliming");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_stun(mtmp) : pm_resists_stun(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists stun");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? resists_wounding(mtmp) : pm_resists_wounding(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Resists wounding");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (!abilcnt)
    {
        Strcpy(buf, " (None)");
        putstr(datawin, 0, buf);
    }

    /* Other notable */
    Strcpy(buf, "Notable:");
    putstr(datawin, ATR_HEADING, buf);

    abilcnt = 0;

    if (mtmp ? mon_hates_silver(mtmp) : hates_silver(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Vulnerable to silver weapons");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? mon_hates_blessed(mtmp) : hates_blessed(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Vulnerable to blessed weapons");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? mon_hates_cursed(mtmp) : hates_cursed(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Vulnerable to cursed weapons");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? mon_hates_light(mtmp) : hates_light(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Vulnerable to lit weapons");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    abilcnt++;
    Sprintf(buf, " %2d - %s", abilcnt, (mtmp ? mon_eschews_cursed(mtmp) : eschews_cursed(ptr) || hates_cursed(ptr)) ? "Eschews cursed items" : "Does not eschew cursed items");    
    putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);

    if (mtmp ? mon_eschews_silver(mtmp) : eschews_silver(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Eschews silver items");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? mon_eschews_blessed(mtmp) : eschews_blessed(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Eschews blessed items");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (mtmp ? mon_eschews_light(mtmp) : hates_light(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Eschews lit items");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (is_hell_hound(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Loves cursed food");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (is_non_eater(ptr))
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, "Does not eat");        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    int zombietype = mon_to_zombie((int)(ptr - &mons[0]));
    int mummytype = mon_to_mummy((int)(ptr - &mons[0]));

    if (zombietype > NON_PM || mummytype > NON_PM)
    {
        abilcnt++;
        Sprintf(buf, " %2d - %s", abilcnt, 
            zombietype > NON_PM && mummytype > NON_PM ? "Zombifiable and mummifiable corpse" : 
            zombietype > NON_PM ? "Zombifiable corpse" : "Mummifiable corpse");
        
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }


    if (!abilcnt)
    {
        Strcpy(buf, " (None)");        
        putstr(datawin, 0, buf);
    }

}

void print_monster_wearables(winid datawin, struct monst *mtmp UNUSED, struct permonst *ptr)
{
    if (!ptr)
        return;

    if (datawin == WIN_ERR)
        return;

    int type_count = 0;
    char buf[BUFSZ];
    Strcpy(buf, "Wearable item types:");
    putstr(datawin, ATR_HEADING, buf);

    boolean wears_objects = can_wear_objects(ptr);
    if (!wears_objects)
    {
        type_count++;
        Sprintf(buf, " %2d - %s", type_count, can_wear_saddle(ptr) ? "Saddles" : "None");
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }
    else
    {
        boolean wears_suit = can_wear_suit(ptr);
        boolean wears_robe = can_wear_robe(ptr);
        boolean wears_cloak = can_wear_cloak(ptr);
        boolean wears_shirt = can_wear_shirt(ptr);
        boolean wears_helmet = can_wear_helmet(ptr);
        boolean wears_gloves = can_wear_gloves(ptr);
        boolean wears_bracers = can_wear_bracers(ptr);
        boolean wears_boots = can_wear_boots(ptr);
        boolean wears_amulet = can_wear_amulet(ptr);
        boolean wears_rings = can_wear_rings(ptr);
        boolean wears_blindfold = can_wear_blindfold(ptr);
        boolean wears_shield = can_wear_shield(ptr);
        boolean wields_weapons = can_wield_weapons(ptr);

        boolean all_types = wears_suit && wears_robe && wears_cloak && wears_shirt && wears_helmet && wears_gloves && wears_bracers && wears_boots && wears_amulet && wears_rings 
            && wears_blindfold && wears_shield && wields_weapons;

        if (all_types)
        {
            type_count++;
            Sprintf(buf, " %2d - %s", type_count, can_wear_saddle(ptr) ? "All types including saddles" : "All types");
            putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
        }
        else
        {
            if (wears_amulet)
            {
                type_count++;
                Sprintf(buf, " %2d - Amulets", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_blindfold)
            {
                type_count++;
                Sprintf(buf, " %2d - Blindfolds", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_boots)
            {
                type_count++;
                Sprintf(buf, " %2d - Boots", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_bracers)
            {
                type_count++;
                Sprintf(buf, " %2d - Bracers", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_cloak)
            {
                type_count++;
                Sprintf(buf, " %2d - Cloaks", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_gloves)
            {
                type_count++;
                Sprintf(buf, " %2d - Gloves", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_helmet)
            {
                type_count++;
                Sprintf(buf, " %2d - %s", type_count, has_horns(ptr) ? "Helmets, flimsy suitable with horns" : "Helmets");
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST,  buf);
            }
            type_count++;
            Sprintf(buf, " %2d - Miscellaneous items", type_count);
            putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            if (wears_rings)
            {
                type_count++;
                Sprintf(buf, " %2d - Rings", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_robe)
            {
                type_count++;
                Sprintf(buf, " %2d - Robes", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (can_wear_saddle(ptr))
            {
                type_count++;
                Sprintf(buf, " %2d - Saddles", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_shield)
            {
                type_count++;
                Sprintf(buf, " %2d - Shields", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_shirt)
            {
                type_count++;
                Sprintf(buf, " %2d - Shirts", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wears_suit)
            {
                type_count++;
                Sprintf(buf, " %2d - Suits of armor", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
            if (wields_weapons)
            {
                type_count++;
                Sprintf(buf, " %2d - Weapons", type_count);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
        }
    }
}

void print_monster_status(winid datawin, struct monst *mtmp)
{
    if (!mtmp || datawin == WIN_ERR || !iflags.using_gui_tiles)
        return;

    xchar sx = mtmp == &youmonst ? u.ux : mtmp->mx;
    xchar sy = mtmp == &youmonst ? u.uy : mtmp->my;
    struct layer_info li = isok(sx, sy) ? layers_at(sx, sy) : zerolayerinfo;
    //uint64_t layerflags = li.layer_flags;
    uint64_t layermflags = li.monster_flags;
    boolean loc_is_you = mtmp == &youmonst; // (layerflags & LFLAGS_UXUY) != 0; //So you can separately see your steed stats properly
    boolean ispeaceful = appears_peaceful(mtmp) && !is_tame(mtmp);
    boolean ispet = is_tame(mtmp);
    boolean isdetected = (layermflags & LMFLAGS_DETECTED) != 0;
    int condition_count = 0;

    char buf[BUFSZ];
    char sbuf[BUFSZ] = "";
    Strcpy(buf, "Status marks:");
    putstr(datawin, ATR_HEADING, buf);
    
    /* Petmark and other status marks */
    uint64_t m_status_bits = get_m_status_bits(mtmp, loc_is_you, ispeaceful, ispet, isdetected);
    for (int statusorder_idx = 0; statusorder_idx < SIZE(statusmarkorder); statusorder_idx++)
    {
        int status_mark = (int)statusmarkorder[statusorder_idx];
        const char* statusname = 0;
        if (status_mark < MAX_STATUS_MARKS && (statusname = get_status_name(mtmp, status_mark)) != 0)
        {
            uint64_t status_bit = (uint64_t)1 << status_mark;
            if(m_status_bits & status_bit)
            {
                condition_count++;
                if ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0)
                    Sprintf(sbuf, " &status-%d;", status_mark);
                else
                    *sbuf = 0;

                Sprintf(buf, " %2d - %s%s", condition_count, statusname, sbuf);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
        }
    }

    /* Conditions */
    uint64_t m_conditions = get_m_condition_bits(mtmp);
    for (int cond = 0; cond < NUM_BL_CONDITIONS; cond++)
    {
        uint64_t condition_bit = (uint64_t)1 << cond;
        if (m_conditions & condition_bit)
        {
            if (condition_names[cond])
            {
                condition_count++;
                if ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0)
                    Sprintf(sbuf, " &cond-%d;", cond);
                else
                    *sbuf = 0;
                Sprintf(buf, " %2d - %s%s", condition_count, condition_names[cond], sbuf);
                putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
            }
        }
    }

    /* Buffs */
    for (int propidx = 1; propidx <= LAST_PROP; propidx++)
    {
        if (!property_definitions[propidx].show_buff)
            continue;

        int64_t duration = loc_is_you ? (u.uprops[propidx].intrinsic & TIMEOUT) : (int64_t)(mtmp->mprops[propidx] & M_TIMEOUT);
        if (duration == 0L)
            continue;

        condition_count++;
        if ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0)
            Sprintf(sbuf, " &buff-%d;", propidx);
        else
            *sbuf = 0;

        char pbuf[BUFSZ];
        Strcpy(pbuf, get_property_name(propidx));
        *pbuf = highc(*pbuf);
        Sprintf(buf, " %2d - %s%s", condition_count, pbuf, sbuf);
        putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
    }

    if (!condition_count)
    {
        putstr(datawin, ATR_NONE, " (None)");
    }
    
}

static void
print_monster_cooldown_row(winid datawin, int* rownum, int labelwidth, const char* label, const char* value)
{
    char buf[BUFSZ];
    char labelbuf[BUFSZ];

    (*rownum)++;
    /* labelwidth is the longest label in the section, so all values start in one column */
    Sprintf(labelbuf, "%s:", label);
    Sprintf(buf, " %2d - %-*s %s", *rownum, labelwidth + 1, labelbuf, value);
    putstr(datawin, ATR_INDENT_AT_DASH | ATR_ORDERED_LIST, buf);
}

static void
print_monster_cooldown_line(winid datawin, int* rownum, int labelwidth, const char* label, unsigned short timer, int divisor)
{
    char valbuf[BUFSZ];
    int turns_left = divisor > 1 ? ((int)timer + divisor - 1) / divisor : (int)timer;

    if (turns_left <= 0)
        Strcpy(valbuf, "Ready");
    else
        Sprintf(valbuf, "%d turn%s", turns_left, plur(turns_left));
    print_monster_cooldown_row(datawin, rownum, labelwidth, label, valbuf);
}

/* Spell and special ability timers of a monster; turns left use the per-turn decrement
   of monster_regeneration_and_timeout().  Each ability kind matches code that reads
   mspec_used. */
void
print_monster_cooldowns(winid datawin, struct monst* mtmp)
{
    struct permonst* ptr;
    boolean has_magc = FALSE, has_mage = FALSE, has_cleric = FALSE, has_caster_level = FALSE;
    boolean has_brea = FALSE, has_gaze = FALSE, has_conf = FALSE, has_engl = FALSE;
    boolean has_ssex = FALSE, has_services, casting_blocked;
    const char* general_label = "Special abilities";
    int i, kinds, divisor, labelwidth, rownum = 0;

    if (!mtmp || mtmp == &youmonst || datawin == WIN_ERR || !mtmp->data)
        return;

    ptr = mtmp->data;
    for (i = 0; i < NATTK; i++)
    {
        uchar aatyp = ptr->mattk[i].aatyp;
        uchar adtyp = ptr->mattk[i].adtyp;

        if (aatyp == AT_MAGC)
        {
            has_magc = TRUE;
            if (adtyp == AD_SPEL)
                has_mage = TRUE;
            else if (adtyp == AD_CLRC)
                has_cleric = TRUE;
            /* caster level as castmu() computes it */
            if (ptr->mattk[i].mlevel > 0 || mtmp->m_lev > 0)
                has_caster_level = TRUE;
        }
        else if (aatyp == AT_BREA)
            has_brea = TRUE;
        else if (aatyp == AT_GAZE)
        {
            if (adtyp == AD_CONF || adtyp == AD_STUN || adtyp == AD_FIRE)
                has_gaze = TRUE;
        }
        else if (aatyp == AT_ENGL)
            has_engl = TRUE;

        if (aatyp != AT_GAZE && adtyp == AD_CONF)
            has_conf = TRUE;
        if (adtyp == AD_SSEX)
            has_ssex = TRUE;
    }
    has_services = (ptr->msound == MS_QUANTUM);

    kinds = (int)has_brea + (int)has_gaze + (int)has_conf + (int)has_engl
        + (int)has_ssex + (int)has_services;
    if (!has_magc && !kinds)
        return;

    if (!has_magc && kinds == 1)
    {
        general_label = has_brea ? "Breath weapon"
            : has_gaze ? "Gaze"
            : has_conf ? "Confusion"
            : has_engl ? "Engulfing"
            : has_ssex ? "Seduction"
            : "Services";
    }

    divisor = mon_spec_cooldown_divisor(mtmp);
    casting_blocked = has_magc && (is_cancelled(mtmp) || is_silenced(mtmp) || !has_caster_level);

    /* longest label shown; the "Intermediate" labels are the longest of each school */
    labelwidth = (int)strlen(general_label);
    if (casting_blocked)
        labelwidth = max(labelwidth, (int)strlen("Spellcasting"));
    if (has_mage)
        labelwidth = max(labelwidth, (int)strlen("Intermediate mage"));
    if (has_cleric)
        labelwidth = max(labelwidth, (int)strlen("Intermediate cleric"));

    putstr(datawin, ATR_HEADING, "Ability cooldowns:");

    if (casting_blocked)
    {
        print_monster_cooldown_row(datawin, &rownum, labelwidth, "Spellcasting",
                                   is_cancelled(mtmp) ? "Cancelled"
                                   : is_silenced(mtmp) ? "Silenced"
                                   : "Prevented");
    }

    print_monster_cooldown_line(datawin, &rownum, labelwidth, general_label, mtmp->mspec_used, divisor);

    if (has_mage)
    {
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Mage spells", mtmp->mmagespell_used, divisor);
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Intermediate mage", mtmp->mmageintermediate_used, divisor);
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Ultimate mage", mtmp->mmageultimate_used, divisor);
    }
    if (has_cleric)
    {
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Cleric spells", mtmp->mclericspell_used, divisor);
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Intermediate cleric", mtmp->mclericintermediate_used, divisor);
        print_monster_cooldown_line(datawin, &rownum, labelwidth, "Ultimate cleric", mtmp->mclericultimate_used, divisor);
    }
}

void print_monster_statistics(winid datawin, struct monst *mtmp, struct permonst *ptr)
{
    if (!ptr)
        return;

    if (datawin == WIN_ERR)
        return;

    char buf[BUFSZ];

    boolean are_the_same = !mtmp ? TRUE : (
        ptr->str == M_ACURR(mtmp, A_STR) &&
        ptr->dex == M_ACURR(mtmp, A_DEX) &&
        ptr->con == M_ACURR(mtmp, A_CON) &&
        ptr->intl == M_ACURR(mtmp, A_INT) &&
        ptr->wis == M_ACURR(mtmp, A_WIS) &&
        ptr->cha == M_ACURR(mtmp, A_CHA)
        );

    if(are_the_same)
        Sprintf(buf, "Attribute scores:");
    else
        Sprintf(buf, "Base attribute scores:");

    
    putstr(datawin, ATR_HEADING, buf);

    Sprintf(buf, " St:%s Dx:%d Co:%d In:%d Wi:%d Ch:%d",
        get_strength_string(ptr->str),
        ptr->dex,
        ptr->con,
        ptr->intl,
        ptr->wis,
        ptr->cha
    );
    
    putstr(datawin, 0, buf);

    if (!are_the_same && mtmp)
    {
        Sprintf(buf, "Current attribute scores:");
        
        putstr(datawin, ATR_HEADING, buf);

        Sprintf(buf, " St:%s Dx:%d Co:%d In:%d Wi:%d Ch:%d",
            get_strength_string(M_ACURR(mtmp, A_STR)),
            M_ACURR(mtmp, A_DEX),
            M_ACURR(mtmp, A_CON),
            M_ACURR(mtmp, A_INT),
            M_ACURR(mtmp, A_WIS),
            M_ACURR(mtmp, A_CHA)
        );

        
        putstr(datawin, 0, buf);
    }
}


void
display_monster_inventory(struct monst *mtmp, boolean probing)
{
    struct obj* otmp;

    if (mtmp->minvent) 
    {
        for (otmp = mtmp->minvent; otmp; otmp = otmp->nobj) 
        {
            set_obj_dknown(otmp, 1); /* treat as "seen" */
            if (probing && (Is_container(otmp) || otmp->otyp == STATUE)) 
            {
                set_obj_lknown(otmp, 1);
                set_obj_tknown(otmp, 1);
                if (!SchroedingersBox(otmp))
                    set_obj_cknown(otmp, 1);
            }
        }
        (void)display_minventory(mtmp, MINV_ALL | MINV_NOLET | PICK_NONE,
            (char*)0);
    }
    else 
    {
        pline("%s is not carrying anything%s.", noit_Monnam(mtmp),
            (u.uswallow && mtmp == u.ustuck) ? " besides you" : "");
    }

}

/*
 * Return the object's physical location.  This only makes sense for
 * objects that are currently on the level (i.e. migrating objects
 * are nowhere).  By default, only things that can be seen (in hero's
 * inventory, monster's inventory, or on the ground) are reported.
 * By adding BURIED_TOO and/or CONTAINED_TOO flags, you can also get
 * the location of buried and contained objects.  Note that if an
 * object is carried by a monster, its reported position may change
 * from turn to turn.  This function returns FALSE if the position
 * is not available or subject to the constraints above.
 */
boolean
get_obj_location(struct obj *obj, xchar *xp, xchar *yp, int locflags)
{
    switch (obj->where) {
    case OBJ_INVENT:
        *xp = u.ux;
        *yp = u.uy;
        return TRUE;
    case OBJ_FLOOR:
        *xp = obj->ox;
        *yp = obj->oy;
        return TRUE;
    case OBJ_MINVENT:
        if (obj->ocarry->mx) {
            *xp = obj->ocarry->mx;
            *yp = obj->ocarry->my;
            return TRUE;
        }
        break; /* !mx => migrating monster */
    case OBJ_BURIED:
        if (locflags & BURIED_TOO) {
            *xp = obj->ox;
            *yp = obj->oy;
            return TRUE;
        }
        break;
    case OBJ_CONTAINED:
        if (locflags & CONTAINED_TOO)
            return get_obj_location(obj->ocontainer, xp, yp, locflags);
        break;
    case OBJ_MEMORY:
        if (locflags & MEMORY_TOO)
        {
            *xp = obj->ox;
            *yp = obj->oy;
            return TRUE;
        }
        break;
    case OBJ_MAGIC:
    {
        struct obj* otmp;
        for (otmp = invent; otmp; otmp = otmp->nobj)
            if (Is_magic_chest(otmp))
            {
                *xp = u.ux;
                *yp = u.uy;
                return TRUE;
            }

        for (otmp = fobj; otmp; otmp = otmp->nobj)
            if (Is_magic_chest(otmp))
                return get_obj_location(otmp, xp, yp, locflags);

        if (locflags & BURIED_TOO) {
            for (otmp = level.buriedobjlist; otmp; otmp = otmp->nobj)
                if (Is_magic_chest(otmp))
                    return get_obj_location(otmp, xp, yp, locflags);
        }

        struct monst* mtmp;
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
            for (otmp = mtmp->minvent; otmp; otmp = otmp->nobj)
                if (Is_magic_chest(otmp))
                {
                    *xp = mtmp->mx;
                    *yp = mtmp->my;
                    return TRUE;
                }
    }
    }
    *xp = *yp = 0;
    return FALSE;
}

/*
 * Parameters:
 *   locflags: non-zero means get location even if monster is buried
 */
boolean
get_mon_location(struct monst *mon, xchar *xp, xchar *yp, int locflags)
{
    if (mon == &youmonst) {
        *xp = u.ux;
        *yp = u.uy;
        return TRUE;
    } else if (mon->mx > 0 && (!is_mon_mburied(mon) || locflags)) {
        *xp = mon->mx;
        *yp = mon->my;
        return TRUE;
    } else { /* migrating or buried */
        *xp = *yp = 0;
        return FALSE;
    }
}


/*
 * Parameters:
 *   locflags: Unused
 */
boolean
get_region_location(struct nhregion *reg, xchar *xp, xchar *yp, int locflags)
{
    if (!reg)
        return FALSE;

    if (locflags)
    {
        /* Unused */
    }

    if (hero_inside(reg))
    {
        *xp = u.ux;
        *yp = u.uy;
        return TRUE;
    }

    float hearvalue = 0.0f;
    xchar fx = 0, fy = 0;
    for (int i = 0; i < reg->nrects; i++)
    {
        if (isok(reg->rects[i].lx, reg->rects[i].ly) && isok(reg->rects[i].hx, reg->rects[i].hy))
        {
            for (int x = reg->rects[i].lx; x <= reg->rects[i].hx; x++)
            {
                for (int y = reg->rects[i].ly; y <= reg->rects[i].hy; y++)
                {
                    float h = hearing_array[x][y];
                    if (h > hearvalue || i == 0)
                    {
                        hearvalue = h;
                        fx = (xchar)x;
                        fy = (xchar)y;
                        if (hearvalue == 1.0f)
                        {
                            /* Stop immediately */
                            *xp = fx;
                            *yp = fy;
                            return TRUE;
                        }
                    }
                }
            }
        }
    }

    *xp = fx;
    *yp = fy;
    if (fx == 0 && fy == 0)
        return FALSE;
    else
        return TRUE;
}

/*
 * Parameters:
 *   adjacentok: False: at obj's spot only, True: nearby is allowed
 *   mnum_override, mnum_replaceundead: Use this mnum instead
 */
/* used by revive() and animate_statue() */
struct monst *
montraits(struct obj *obj, coord *cc, boolean adjacentok, int mnum_override, int mnum_replaceundead, uint64_t mmflags)
{
    struct monst *mtmp = (struct monst *) 0;
    struct monst *mtmp2 = (struct monst *) 0;

    if (has_omonst(obj))
        mtmp2 = get_mtraits(obj, TRUE);

    if (mtmp2) 
    {
        /* save_mtraits() validated mtmp2->mnum */
        if (mnum_override >= LOW_PM || (mnum_replaceundead >= LOW_PM && is_undead(&mons[mnum_replaceundead])) || !mtmp2->data)
        {
            int used_mnum = mnum_override >= LOW_PM ? mnum_override : (mnum_replaceundead >= LOW_PM && is_undead(&mons[mnum_replaceundead])) ? mnum_replaceundead : mtmp2->mnum;
            mtmp2->mnum = used_mnum;
            mtmp2->subtype = 0;
            mtmp2->data = &mons[used_mnum];
        }

        if (mtmp2->mhpmax <= 0 && !is_rider(mtmp2->data))
            return (struct monst *) 0;
        
        mtmp = makemon2(mtmp2->data, cc->x, cc->y,
                       (mmflags | MM_NO_MONSTER_INVENTORY | MM_NOWAIT | MM_NOCOUNTBIRTH
                        | (adjacentok ? MM_ADJACENTOK : 0)), MM2_REVIVING);
        if (!mtmp)
            return mtmp;

        /* Get these ones from mtmp */
        mtmp2->minvent = mtmp->minvent; /*redundant*/
        
        /* monster ID is available if the monster died in the current
           game, but will be zero if the corpse was in a bones level
           (we cleared it when loading bones) */
        if (mtmp->m_id) {
            mtmp2->m_id = mtmp->m_id;
            /* might be bringing quest leader back to life */
            if (is_qstatus_leader_is_dead()
                /* leader_is_dead implies leader_m_id is valid */
                && mtmp2->m_id == quest_status.leader_m_id)
                set_qstatus_leader_is_dead(FALSE);
        }
        mtmp2->mx = mtmp->mx;
        mtmp2->my = mtmp->my;
        mtmp2->mux = mtmp->mux;
        mtmp2->muy = mtmp->muy;
        mtmp2->mw = mtmp->mw;
        mtmp2->wormno = mtmp->wormno;
        mtmp2->worn_item_flags = mtmp->worn_item_flags;
        mtmp2->weapon_strategy = mtmp->weapon_strategy;
        mtmp2->mtrapseen = mtmp->mtrapseen;
        set_mon_mflee(mtmp2, is_mon_mflee(mtmp));
        set_mon_mburied(mtmp2, is_mon_mburied(mtmp));
        set_mon_mundetected(mtmp2, is_mon_mundetected(mtmp));
        mtmp2->mflee_timer = mtmp->mflee_timer;
        mtmp2->mlstmv = mtmp->mlstmv;
        mtmp2->m_ap_type = mtmp->m_ap_type;
        set_mon_leaves_no_corpse(mtmp2, is_mon_leaves_no_corpse(mtmp));
        set_mon_delayed_killer_by_you(mtmp2, is_mon_delayed_killer_by_you(mtmp));
        /* set these ones explicitly */
        mtmp2->mrevived = mtmp2->mrevived + (mtmp->mrevived < MAX_MONST_REVIVALS ? 1 : 0);
        set_mon_mavenge(mtmp2, 0);
        mtmp2->meating = 0;
        set_mon_mleashed(mtmp2, 0);
        set_mon_mtrapped(mtmp2, 0);
        set_mon_msleeping(mtmp2, 0);
        mtmp2->mfrozen = 0;
        set_mon_mcanmove(mtmp2, 1);
        /* most cancelled monsters return to normal,
           but some need to stay cancelled */
        if (!dmgtype(mtmp2->data, AD_SEDU)
            && (!SYSOPT_SEDUCE || !dmgtype(mtmp2->data, AD_SSEX)))
        {
            mtmp2->mprops[CANCELLED] = 0;
        }
        mtmp2->mprops[NO_MAGIC_RESISTANCE] = 0;
        mtmp2->mprops[ONE_FOURTH_MAGIC_RESISTANCE] = 0;
        mtmp2->mprops[HALVED_MAGIC_RESISTANCE] = 0;
        mtmp2->mprops[THREE_FOURTHS_MAGIC_RESISTANCE] = 0;
        mtmp2->mprops[SUMMON_FORBIDDEN] = 0;
        mtmp2->mprops[TITAN_STRENGTH] = 0;
        mtmp2->mprops[DIVINE_DEXTERITY] = 0;
        mtmp2->mprops[DIVINE_ENDURANCE] = 0;
        mtmp2->mprops[DIVINE_INTELLECT] = 0;
        mtmp2->mprops[DIVINE_WISDOM] = 0;
        mtmp2->mprops[DIVINE_CHARISMA] = 0;
        mtmp2->mprops[BLINDED] = 0;
        mtmp2->mprops[STUNNED] = 0;
        mtmp2->mprops[CONFUSION] = 0;
        mtmp2->mprops[PARALYZED] = 0;
        mtmp2->mprops[UNDEAD_IMMOBILITY] = 0;
        mtmp2->mprops[FEARFUL] = 0;
        mtmp2->mprops[CHARMED] = 0;
        mtmp2->mprops[UNDEAD_CONTROL] = 0;
        mtmp2->mprops[CRAZED] = 0;
        mtmp2->mprops[SLOWED] = 0;

        if (is_mon_isshk(mtmp2))
        {
            neweshk(mtmp);
            *ESHK(mtmp) = *ESHK(mtmp2);
            if (ESHK(mtmp2)->bill_p != 0
                && ESHK(mtmp2)->bill_p != (struct bill_x *) -1000)
                ESHK(mtmp)->bill_p = &(ESHK(mtmp)->bill[0]);
            set_mon_isshk(mtmp, 1);
        }

        /* grow the heads back */
        if (mtmp2->data->heads > 0 && mtmp->heads_left == 0)
            mtmp->heads_left = mtmp2->data->heads;

        /* heal the monster */
        if (mtmp->mbasehpmax > mtmp2->mbasehpmax && is_rider(mtmp2->data))
            mtmp2->mbasehpmax = mtmp->mbasehpmax;

        update_mon_maxhp(mtmp);
        update_mon_maxhp(mtmp2);
        mtmp2->mhp = mtmp2->mhpmax;

        replmon(mtmp, mtmp2);
        newsym(mtmp2->mx, mtmp2->my); /* Might now be invisible */

        /* in case Protection_from_shape_changers is different
           now than it was when the traits were stored */
        restore_cham(mtmp2);
    }
    return mtmp2;
}

/*
 * get_container_location() returns the following information
 * about the outermost container:
 * loc argument gets set to:
 *      OBJ_INVENT      if in hero's inventory; return 0.
 *      OBJ_FLOOR       if on the floor; return 0.
 *      OBJ_BURIED      if buried; return 0.
 *      OBJ_MINVENT     if in monster's inventory; return monster.
 * container_nesting is updated with the nesting depth of the containers
 * if applicable.
 */
struct monst *
get_container_location(struct obj *obj, int *loc, int *container_nesting)
{
    if (!obj || !loc)
        return 0;

    if (container_nesting)
        *container_nesting = 0;
    while (obj && obj->where == OBJ_CONTAINED) {
        if (container_nesting)
            *container_nesting += 1;
        obj = obj->ocontainer;
    }
    if (obj) {
        *loc = obj->where; /* outermost container's location */
        if (obj->where == OBJ_MINVENT)
            return obj->ocarry;
    }
    return (struct monst *) 0;
}

/*
 * Attempt to revive the given corpse, return the revived monster if
 * successful.  Note: this does NOT use up the corpse if it fails.
 * If corpse->quan is more than 1, only one corpse will be affected
 * and only one monster will be resurrected.
 */
struct monst *
revive(struct obj *corpse, boolean by_hero, int animateintomon, boolean replaceundead)
{
    if (!corpse)
        return (struct monst*)0;

    struct monst *mtmp = 0;
    struct permonst *mptr = 0;
    struct obj *container;
    coord xy;
    xchar x, y;
    boolean one_of;
    int montype, container_nesting = 0;

    if (corpse->otyp != CORPSE) 
    {
        impossible("Attempting to revive %s?", xname(corpse));
        return (struct monst *) 0;
    }

    x = y = 0;
    boolean can_leave_burial = corpse->corpsenm >= LOW_PM && revives_from_burial(&mons[corpse->corpsenm]);

    if (corpse->where != OBJ_CONTAINED)
    {
        /* only for invent, minvent, floor, or buried if the monster can revive from there */
        container = 0;
        (void) get_obj_location(corpse, &x, &y, corpse->where == OBJ_BURIED && can_leave_burial ? BURIED_TOO : 0);
    }
    else 
    {
        /* deal with corpses in [possibly nested] containers */
        struct monst *carrier;
        int holder = OBJ_FREE;

        container = corpse->ocontainer;
        carrier =
            get_container_location(container, &holder, &container_nesting);
        switch (holder) 
        {
        case OBJ_MINVENT:
            x = carrier->mx, y = carrier->my;
            break;
        case OBJ_INVENT:
            x = u.ux, y = u.uy;
            break;
        case OBJ_MAGIC:
        case OBJ_FLOOR:
            (void) get_obj_location(corpse, &x, &y, CONTAINED_TOO);
            break;
        case OBJ_BURIED:
            if (can_leave_burial)
                (void) get_obj_location(corpse, &x, &y, CONTAINED_TOO | BURIED_TOO);
            break;
        default:
            break; /* x,y are 0 */
        }
    }
    
    if (!x || !y
        /* Rules for revival from containers:
         *  - the container cannot be locked
         *  - the container cannot be heavily nested (>2 is arbitrary)
         *  - the container cannot be a statue or bag of holding
         *    (except in very rare cases for the latter)
         */
        || (container && (is_obj_olocked(container) || container_nesting > 2
                          || container->otyp == STATUE
                          || (container->otyp == BAG_OF_HOLDING && rn2(40))
                          || (container->otyp == BAG_OF_WIZARDRY && rn2(2))
                          || (container->otyp == BAG_OF_TREASURE_HAULING && rn2(2))
                          || (container->otyp == BAG_OF_THE_GLUTTON && rn2(80))
            )))
        return (struct monst *) 0;

    /* record the object's location now that we're sure where it is */
    corpse->ox = x, corpse->oy = y;

    /* prepare for the monster */
    if(animateintomon < 0)
    {
        montype = corpse->corpsenm;
        if (montype >= LOW_PM && is_undead(&mons[montype]) && replaceundead)
        {
            /* Human and dwarf corpses etc. but others need to be replaced here are ok */
            if (mons[montype].mlet == S_WRAITH)
                montype = PM_HUMAN;
            else if (montype == PM_VAMPIRE_MAGE)
                montype = PM_WIZARD;
            else if (montype == PM_SKELETON)
                montype = PM_HUMAN;
            else if (montype == PM_SKELETON_LORD)
                montype = PM_HUMAN;
            else if (montype == PM_SKELETON_KING)
                montype = PM_HUMAN;
            else if (montype == PM_GIANT_SKELETON)
                montype = PM_GIANT;
            else if (mons[montype].mlet == S_VAMPIRE)
                montype = PM_HUMAN;
        }
    }
    else
    {
        montype = animateintomon;
    }

    if(montype >= LOW_PM)
        mptr = &mons[montype];
    /* [should probably handle recorporealization first; if corpse and
       ghost are at same location, revived creature shouldn't be bumped
       to an adjacent spot by ghost which joins with it] */
    if (MON_AT(x, y)) 
    {
        if (enexto(&xy, x, y, mptr))
            x = xy.x, y = xy.y;
    }

    if ((mons[montype].mlet == S_EEL && !IS_POOL(levl[x][y].typ)) 
        || item_prevents_revival(montype)) 
    {
        if (by_hero && cansee(x, y))
            pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches feebly.",
                upstart(corpse_xname(corpse, (const char *) 0, CXN_PFX_THE)));
        return (struct monst *) 0;
    }

    boolean notrevivable = cant_revive(&montype, TRUE, corpse);
    if (notrevivable)
    {
        /* make a zombie or doppelganger instead */
        /* note: montype has changed; mptr keeps old value for newcham() */
        mtmp = makemon(montype < LOW_PM ? 0 : &mons[montype], x, y, MM_NO_MONSTER_INVENTORY | MM_NOWAIT | MM_PLAY_SUMMON_ANIMATION | MM_ANIMATE_DEAD_ANIMATION | MM_PLAY_SUMMON_SOUND);
        if (mtmp)
        {
            int subtype = 0;
            /* skip ghost handling */
            if (has_omid(corpse))
                free_omid(corpse);
            if (has_omonst(corpse))
            {
                struct monst* omon = OMONST(corpse);
                subtype = omon->subtype;
                free_omonst(corpse);
            }
            if (mtmp->cham == PM_DOPPELGANGER) {
                /* change shape to match the corpse */
                (void) newcham(mtmp, mptr, subtype, FALSE, FALSE);
            } else if (mtmp->data->mlet == S_LESSER_UNDEAD) 
            {
                mtmp->mhp = mtmp->mhpmax = 100;
                mtmp->mprops[VERY_FAST] |= M_INTRINSIC_ACQUIRED;
            }
        }
    } 
    else if (has_omonst(corpse))
    {
        /* use saved traits */
        xy.x = x, xy.y = y;
        mtmp = montraits(corpse, &xy, FALSE, animateintomon >= 0 ? montype : NON_PM, animateintomon < 0 && replaceundead ? montype : NON_PM, MM_PLAY_SUMMON_ANIMATION | MM_ANIMATE_DEAD_ANIMATION | MM_PLAY_SUMMON_SOUND);
        if (mtmp && has_edog(mtmp))
            EDOG(mtmp)->hungrytime = monstermoves + 500L;
        if (mtmp && mtmp->mtame && !is_mon_isminion(mtmp) && !is_mon_isfaithful(mtmp))
            wary_dog(mtmp, TRUE);
    }
    else 
    {
        /* make a new monster */
        mtmp = makemon2(mptr, x, y, MM_NO_MONSTER_INVENTORY | MM_NOWAIT | MM_NOCOUNTBIRTH | MM_PLAY_SUMMON_ANIMATION | MM_ANIMATE_DEAD_ANIMATION | MM_PLAY_SUMMON_SOUND, MM2_REVIVING);
        if (mtmp)
        {
            if ((corpse->speflags & SPEFLAGS_SCHROEDINGERS_BOX) != 0) /* Dead cat straight from the box */
                mtmp->mon_flags |= MON_FLAGS_SCHROEDINGERS_CAT;
            if (has_oname(corpse))
            {
                (void) christen_monst(mtmp, ONAME(corpse));
                if (is_obj_nknown(corpse)) /* If you know corpse name, then you will know revived monster's name */
                    set_mon_u_know_mname(mtmp, 1);
            }
        }
    }

    if (!mtmp)
        return (struct monst *) 0;

    /* hiders shouldn't already be re-hidden when they revive */
    if (is_mon_mundetected(mtmp)) 
    {
        set_mon_mundetected(mtmp, 0);
        newsym(mtmp->mx, mtmp->my);
    }

    if (M_AP_TYPE(mtmp))
        seemimic(mtmp);

    one_of = (corpse->quan > 1L);
    if (one_of)
        corpse = splitobj(corpse, 1L);

    /* if this is caused by the hero there might be a shop charge */
    if (by_hero)
    {
        struct monst *shkp = 0;

        debugprint_pos();
        x = corpse->ox, y = corpse->oy;
        if (costly_spot(x, y)
            && (carried(corpse) ? is_obj_unpaid(corpse) : !is_obj_no_charge(corpse)))
            shkp = shop_keeper(*in_rooms(x, y, SHOPBASE));

        if (cansee(x, y))
        {
            char buf[BUFSZ];

            Strcpy(buf, one_of ? "one of " : "");
            /* shk_your: "the " or "your " or "<mon>'s " or "<Shk>'s ".
               If the result is "Shk's " then it will be ambiguous:
               is Shk the mon carrying it, or does Shk's shop own it?
               Let's not worry about that... */
            (void) shk_your(eos(buf), corpse);
            if (one_of)
                corpse->quan++; /* force plural */
            Strcat(buf, corpse_xname(corpse, (const char *) 0, CXN_NO_PFX));
            if (one_of) /* could be simplified to ''corpse->quan = 1L;'' */
                corpse->quan--;
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s glows iridescently.", upstart(buf));
        } 
        else if (shkp)
        {
            /* need some prior description of the corpse since
               stolen_value() will refer to the object as "it" */
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "A corpse is resuscitated.");
        }

        /* don't charge for shopkeeper's own corpse if we just revived him */
        if (shkp && mtmp != shkp)
            (void) stolen_value(corpse, x, y, is_peaceful(shkp),
                                FALSE);

        /* [we don't give any comparable message about the corpse for
           the !by_hero case because caller might have already done so] */
    }

    /* handle recorporealization of an active ghost */
    if (has_omid(corpse))
    {
        unsigned m_id;
        struct monst *ghost;
        struct obj *otmp;

        (void) memcpy((genericptr_t) &m_id, (genericptr_t) OMID(corpse),
                      sizeof m_id);
        ghost = find_mid(m_id, FM_FMON);
        if (ghost && ghost->data == &mons[PM_GHOST]) 
        {
            if (canseemon(ghost))
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is suddenly drawn into its former body!",
                      Monnam(ghost));
            /* transfer the ghost's inventory along with it */
            while ((otmp = ghost->minvent) != 0) 
            {
                debugprint("revive1: %d", otmp->otyp);
                obj_extract_self(otmp);
                (void)add_to_minv(mtmp, otmp);
            }

            /* tame the revived monster if its ghost was tame */
            if (ghost->mtame && !mtmp->mtame)
            {
                if (tamedog(mtmp, (struct obj *) 0, TAMEDOG_NO_FORCED_TAMING, FALSE, 0, FALSE, FALSE, "")) {
                    /* ghost's edog data is ignored */
                    mtmp->mtame = ghost->mtame;
                }
            }

            /* was ghost, now alive, it's all very confusing */
            mtmp->mprops[CONFUSION] |= M_INTRINSIC_ACQUIRED;
            /* separate ghost monster no longer exists */
            mongone(ghost);
        }
        free_omid(corpse);
    }

    /* monster retains its name */
    /* //This should come from OMONST -- JG
    if (has_oname(corpse) && !unique_corpstat(mtmp->data))
    {
        mtmp = christen_monst(mtmp, ONAME(corpse));
        if(is_obj_nknown(corpse))
            set_mon_u_know_mname(mtmp, 1);
    }
    if (has_uoname(corpse) && !unique_corpstat(mtmp->data))
    {
        mtmp = u_name_monst(mtmp, UONAME(corpse));
    }
    */
    /* partially eaten corpse yields wounded monster */
    if (corpse->oeaten)
        mtmp->mhp = eaten_stat(mtmp->mhp, corpse);
    /* track that this monster was revived at least once */
    mtmp->mrevived = 1;

    if (by_hero && animateintomon < 0 && !notrevivable 
        && ((mtmp->data->msound == MS_GUARDIAN && mtmp->mnum == quest_info(MS_GUARDIAN)) || is_mon_quest_companion(mtmp)) 
        && context.quest_guardians_and_companions_killed > 0)
        context.quest_guardians_and_companions_killed--;

    if (animateintomon >= 0)
    {
        //Animated are tamed
        tamedog(mtmp, (struct obj*) 0, TAMEDOG_FORCE_NON_UNIQUE, FALSE, 0, FALSE, FALSE, "");
        set_mon_disregards_enemy_strength(mtmp, TRUE);
        set_mon_disregards_own_health(mtmp, TRUE);
    }

    /* finally, get rid of the corpse--it's gone now */
    switch (corpse->where) {
    case OBJ_INVENT:
        debugprint("revive4: %d", corpse->otyp);
        useup(corpse);
        break;
    case OBJ_FLOOR:
        /* in case MON_AT+enexto for invisible mon */
        x = corpse->ox, y = corpse->oy;
        /* not useupf(), which charges */
        if (corpse->quan > 1L)
            corpse = splitobj(corpse, 1L);
        debugprint("revive5: %d", corpse->otyp);
        delobj(corpse);
        newsym(x, y);
        break;
    case OBJ_MINVENT:
        m_useup(corpse->ocarry, corpse);
        break;
    case OBJ_CONTAINED:
        debugprint("revive2: %d", corpse->otyp);
        obj_extract_self(corpse);
        obfree(corpse, (struct obj *) 0);
        break;
    case OBJ_BURIED:
        debugprint("revive6: %d", corpse->otyp);
        obj_extract_self(corpse);
        obfree(corpse, (struct obj *) 0);
        break;
    case OBJ_MAGIC:
        debugprint("revive3: %d", corpse->otyp);
        obj_extract_self(corpse);
        obfree(corpse, (struct obj*)0);
        break;
    default:
        panic("revive");
    }

    flush_screen(1);
    special_effect_wait_until_end(context.makemon_spef_idx);

    return mtmp;
}


boolean
item_prevents_revival(int montype)
{
    struct obj* uitem;

    //Add then extrinsics from all carried items
    for (uitem = invent; uitem; uitem = uitem->nobj)
    {
        if (uitem->oartifact && artifact_has_flag(uitem, AF_PREVENTS_REVIVAL_OF_MON))
        {
            if (artifact_has_flag(uitem, AF_DFLAG1))
            {
                if (mons[montype].mflags1 & artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DFLAG2))
            {
                if (mons[montype].mflags2 & artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DMONS))
            {
                if ((uint64_t)montype == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DCLAS))
            {
                if ((uint64_t)mons[montype].mlet == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DALIGN))
            {
                if (sgn((int)mons[montype].maligntyp) != artilist[uitem->oartifact].alignment)
                    return TRUE;
            }
            else
            {
                if ((uint64_t)montype == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
        }

        if (!object_uses_spellbook_wand_flags_and_properties(uitem))
        {
            int otyp = uitem->otyp;
            boolean inappr = inappropriate_character_type(uitem);
            boolean worn = is_obj_worn(uitem);

            if ((worn || (!worn && (objects[otyp].oc_flags & O1_OFLAG_POWERS_APPLY_WHEN_CARRIED)))
                && ((!inappr && !(objects[otyp].oc_flags & (O1_OFLAG_POWERS_APPLY_TO_INAPPROPRIATE_CHARACTERS_ONLY)))
                    || (objects[otyp].oc_flags & O1_OFLAG_POWERS_APPLY_TO_ALL_CHARACTERS)
                    || (inappr && (objects[otyp].oc_flags & (O1_OFLAG_POWERS_APPLY_TO_INAPPROPRIATE_CHARACTERS_ONLY)))
                    )
                )
            {
                if (objects[otyp].oc_flags3 & O3_PREVENTS_REVIVAL_OF_PERMITTED_TARGETS)
                {
                    if (objects[otyp].oc_target_permissions == ALL_TARGETS)
                        return TRUE;

                    if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M1_FLAG)
                    {
                        if (mons[montype].mflags1 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M2_FLAG)
                    {
                        if (mons[montype].mflags2 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M3_FLAG)
                    {
                        if (mons[montype].mflags3 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M4_FLAG)
                    {
                        if (mons[montype].mflags4 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M5_FLAG)
                    {
                        if (mons[montype].mflags5 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else
                    {
                        if ((uint64_t)mons[montype].mlet == objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                }
            }

        }

        /* Mythic */
        for (uchar j = 0; j <= 1; j++)
        {
            uchar mythic_quality = (j == 0 ? uitem->mythic_prefix : uitem->mythic_suffix);
            if (mythic_quality == 0)
                continue;

            const struct mythic_power_definition* mythic_powers = (j == 0 ? mythic_prefix_powers : mythic_suffix_powers);
            const struct mythic_definition* mythic_definitions = (j == 0 ? mythic_prefix_qualities : mythic_suffix_qualities);
            uchar max_mythic_powers = (j == 0 ? (uchar)MAX_MYTHIC_PREFIX_POWERS : (uchar)MAX_MYTHIC_SUFFIX_POWERS);

            for (uchar i = 0; i < max_mythic_powers; i++)
            {
                if (!mythic_powers[i].name)
                    break;

                uint64_t mythic_power_bit = (uint64_t)1 << ((uint64_t)i);

                if ((mythic_definitions[mythic_quality].mythic_powers & mythic_power_bit) && mythic_power_applies_to_obj(uitem, mythic_powers[i].power_flags))
                {
                    if (mythic_powers[i].power_type == MYTHIC_POWER_TYPE_PREVENTS_REVIVAL && (mythic_powers[i].parameter3 == mons[montype].mlet || (mythic_powers[i].parameter4 & mons[montype].mflags2)))
                    {
                        return TRUE;
                    }
                }
            }
        }
    }

    return FALSE;
}


boolean
item_prevents_summoning(int montype)
{
    struct obj* uitem;

    //Add then extrinsics from all carried items
    for (uitem = invent; uitem; uitem = uitem->nobj)
    {
        if (uitem->oartifact && artifact_has_flag(uitem, AF_PREVENTS_SUMMONING_OF_MON))
        {
            if (artifact_has_flag(uitem, AF_DFLAG1))
            {
                if (mons[montype].mflags1 & artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DFLAG2))
            {
                if (mons[montype].mflags2 & artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DMONS))
            {
                if ((uint64_t)montype == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DCLAS))
            {
                if ((uint64_t)mons[montype].mlet == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
            else if (artifact_has_flag(uitem, AF_DALIGN))
            {
                if (sgn(mons[montype].maligntyp) != artilist[uitem->oartifact].alignment)
                    return TRUE;
            }
            else
            {
                if ((uint64_t)montype == artilist[uitem->oartifact].mtype)
                    return TRUE;
            }
        }

        if (!object_uses_spellbook_wand_flags_and_properties(uitem))
        {
            int otyp = uitem->otyp;
            boolean inappr = inappropriate_character_type(uitem);
            boolean worn = is_obj_worn(uitem);

            if ((worn || (!worn && (objects[otyp].oc_flags & O1_OFLAG_POWERS_APPLY_WHEN_CARRIED)))
                && ((!inappr && !(objects[otyp].oc_flags & (O1_OFLAG_POWERS_APPLY_TO_INAPPROPRIATE_CHARACTERS_ONLY)))
                    || (objects[otyp].oc_flags & O1_OFLAG_POWERS_APPLY_TO_ALL_CHARACTERS)
                    || (inappr && (objects[otyp].oc_flags & (O1_OFLAG_POWERS_APPLY_TO_INAPPROPRIATE_CHARACTERS_ONLY)))
                    )
                )
            {

                if (objects[otyp].oc_flags3 & O3_PREVENTS_SUMMONING_BY_PERMITTED_TARGETS)
                {
                    if (objects[otyp].oc_target_permissions == ALL_TARGETS)
                        return TRUE;

                    if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M1_FLAG)
                    {
                        if (mons[montype].mflags1 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M2_FLAG)
                    {
                        if (mons[montype].mflags2 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M3_FLAG)
                    {
                        if (mons[montype].mflags3 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M4_FLAG)
                    {
                        if (mons[montype].mflags4 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else if (objects[otyp].oc_flags3 & O3_TARGET_PERMISSION_IS_M5_FLAG)
                    {
                        if (mons[montype].mflags5 & objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                    else
                    {
                        if ((uint64_t)mons[montype].mlet == objects[otyp].oc_target_permissions)
                            return TRUE;
                    }
                }
            }
        }
    }

    return FALSE;
}

static void
revive_egg(struct obj *obj)
{
    /*
     * Note: generic eggs with corpsenm set to NON_PM will never hatch.
     */
    if (obj->otyp != EGG)
        return;
    if (obj->corpsenm != NON_PM && !dead_species(obj->corpsenm, TRUE))
        attach_egg_hatch_timeout(obj, 0L);
}

/* try to revive all corpses and eggs carried by `mon' */
int
revive_from_inventory(struct monst *mon)
{
    struct obj *otmp, *otmp2;
    struct monst *mtmp2;
    char owner[BUFSZ], corpse[BUFSZ];
    boolean youseeit;
    int res = 0;

    youseeit = (mon == &youmonst) ? TRUE : canseemon(mon);
    otmp2 = (mon == &youmonst) ? invent : mon->minvent;
    owner[0] = corpse[0] = '\0'; /* lint suppression */

    while ((otmp = otmp2) != 0) {
        otmp2 = otmp->nobj;
        if (otmp->otyp == EGG)
            revive_egg(otmp);
        if (otmp->otyp != CORPSE)
            continue;
        /* save the name; the object is liable to go away */
        if (youseeit) {
            Strcpy(corpse,
                   corpse_xname(otmp, (const char *) 0, CXN_SINGULAR));
            Shk_Your(owner, otmp); /* includes a trailing space */
        }

        /* for a stack, only one is revived */
        if ((mtmp2 = revive(otmp, !context.mon_moving, -1, FALSE)) != 0) {
            ++res;
            if (youseeit)
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s%s suddenly comes alive!", owner, corpse);
            else if (canseemon(mtmp2))
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s suddenly appears!", Amonnam(mtmp2));
        }
    }
    return res;
}

/* cancel obj, possibly carried by you or a monster */
void
cancel_item(struct obj *obj, boolean update_inv)
{
    int otyp = obj->otyp;

    if (!(objects[otyp].oc_flags5 & O5_NOT_CANCELLABLE) && (objects[otyp].oc_magic
        || (obj->charges && objects[otyp].oc_charged)
        || (obj->enchantment && (obj->oclass == ARMOR_CLASS
                         || obj->oclass == WEAPON_CLASS || is_weptool(obj) || objects[otyp].oc_enchantable))
        || otyp == POT_ACID
        || otyp == POT_SICKNESS
        || otyp == POT_POISON
        || (otyp == POT_WATER && (is_obj_blessed(obj) || is_obj_cursed(obj)))))
    {
        
//        if (otyp != WAN_CANCELLATION && otyp != WAN_DISJUNCTION /* can't cancel cancellation */)
//        {
            costly_alteration(obj, COST_CANCEL);
            obj->charges = (obj->oclass == WAND_CLASS) ? -1 : 0;
            obj->enchantment = 0;
//        }
        switch (obj->oclass) {
        case SCROLL_CLASS:
            costly_alteration(obj, COST_CANCEL);
            obj->otyp = SCR_BLANK_PAPER;
            obj->material = objects[obj->otyp].oc_material;
            obj->enchantment = 0;
            obj->special_quality = 0;
            break;
        case SPBOOK_CLASS:
            if (objects[otyp].oc_subtyp == BOOKTYPE_SPELLBOOK && otyp != SPE_BOOK_OF_THE_DEAD && objects[otyp].oc_magic
                && !objects[otyp].oc_unique && !(objects[otyp].oc_flags & O1_INDESTRUCTIBLE) && obj->oartifact == 0)
            {
                costly_alteration(obj, COST_CANCEL);
                obj->otyp = SPE_BLANK_PAPER;
                obj->material = objects[obj->otyp].oc_material;
                obj->owt = weight(obj);
            }
            break;
        case POTION_CLASS:
            costly_alteration(obj,
                              (otyp != POT_WATER)
                                  ? COST_CANCEL
                                  : is_obj_cursed(obj) ? COST_UNCURS : COST_UNBLSS);
            
            if (otyp == POT_SICKNESS || otyp == POT_SEE_INVISIBLE) 
            {
                /* sickness is "biologically contaminated" fruit juice;
                   cancel it and it just becomes fruit juice...
                   whereas see invisible tastes like "enchanted" fruit
                   juice, it similarly cancels */
                obj->otyp = POT_FRUIT_JUICE;
            } 
            else 
            {
                obj->otyp = POT_WATER;
                obj->odiluted = 0; /* same as any other water */
            }
            break;
        }
    }
    unbless(obj);
    uncurse(obj);
    obj->elemental_enchantment = 0;
    updateabon();
    updatemaxen();
    updatemaxhp();

    if (update_inv && obj->where == OBJ_INVENT)
        update_inventory();

    return;
}

/* Remove a positive enchantment or charge from obj,
 * possibly carried by you or a monster
 */
boolean
drain_item(struct obj *obj, boolean by_you)
{
    //boolean u_ring;

    /* Is this a charged/enchanted object? */
    if (!obj
        || !(objects[obj->otyp].oc_charged || objects[obj->otyp].oc_enchantable || obj->oclass == WEAPON_CLASS
            || obj->oclass == ARMOR_CLASS || is_weptool(obj))
        || (obj->enchantment <= 0 && obj->charges <= 0))
        return FALSE;
    
    if (obj_resists(obj, 10, 90))
        return FALSE;

    /* Charge for the cost of the object */
    if (by_you)
        costly_alteration(obj, COST_DRAIN);

    /* Drain the object and any implied effects */
    if(objects[obj->otyp].oc_enchantable && obj->enchantment > 0)
        obj->enchantment--;

    if (objects[obj->otyp].oc_charged && obj->charges > 0)
        obj->charges--;

    context.botl = 1;

    updateabon();
    updatemaxen();
    updatemaxhp();

    if (context.botl)
        bot();
    if (carried(obj))
        update_inventory();
    return TRUE;
}

/*
 * Parameters:
 *   ochance, achance: percent chance for ordinary objects, artifacts
 */
boolean
obj_resists(struct obj *obj, int ochance, int achance)
{
    if (!obj || is_obj_unremovable_from_the_game(obj) || is_obj_indestructible(obj))
    {
        return TRUE;
    }
    else 
    {
        int roll = rn2(100);
        return (boolean) (roll < (obj->oartifact ? achance : ochance));
    }
}

boolean
obj_shudders(struct obj *obj)
{
    int zap_odds;

    if (context.bypasses && is_obj_bypass(obj))
        return FALSE;

    if (obj->oclass == WAND_CLASS)
        zap_odds = 3; /* half-life = 2 zaps */
    else if (is_obj_cursed(obj))
        zap_odds = 3; /* half-life = 2 zaps */
    else if (is_obj_blessed(obj))
        zap_odds = 12; /* half-life = 8 zaps */
    else
        zap_odds = 8; /* half-life = 6 zaps */

    /* adjust for "large" quantities of identical things */
    if (obj->quan > 4L)
        zap_odds /= 2;

    return (boolean) !rn2(zap_odds);
}

/* Use up at least minwt number of things made of material mat.
 * There's also a chance that other stuff will be used up.  Finally,
 * there's a random factor here to keep from always using the stuff
 * at the top of the pile.
 */
static void
polyuse(struct obj *objhdr, int mat, int minwt)
{
    struct obj *otmp, *otmp2;

    for (otmp = objhdr; minwt > 0 && otmp; otmp = otmp2) {
        otmp2 = otmp->nexthere;
        if (context.bypasses && is_obj_bypass(otmp))
            continue;
        if (otmp == uball || otmp == uchain)
            continue;
        if (obj_resists(otmp, 0, 0))
            continue; /* preserve unique objects */
        if (otmp->otyp == SCR_MAIL)
            continue;

        if (((int)otmp->material == mat)
            == (rn2(minwt + 1) != 0)) {
            /* appropriately add damage to bill */
            if (costly_spot(otmp->ox, otmp->oy)) {
                if (*u.ushops)
                    addtobill(otmp, FALSE, FALSE, FALSE);
                else
                    (void) stolen_value(otmp, otmp->ox, otmp->oy, FALSE,
                                        FALSE);
            }
            if (otmp->quan < LARGEST_INT)
                minwt -= (int) otmp->quan;
            else
                minwt = 0;
            debugprint("polyuse: %d", otmp->otyp);
            delobj(otmp);
        }
    }
}

/*
 * Polymorph some of the stuff in this pile into a monster, preferably
 * a golem of the kind okind.
 */
static void
create_polymon(struct obj *obj, int okind)
{
    struct permonst *mdat = (struct permonst *) 0;
    struct monst *mtmp;
    const char *material;
    int pm_index;

    if (context.bypasses) {
        /* this is approximate because the "no golems" !obj->nexthere
           check below doesn't understand bypassed objects; but it
           should suffice since bypassed objects always end up as a
           consecutive group at the top of their pile */
        while (obj && is_obj_bypass(obj))
            obj = obj->nexthere;
    }

    /* no golems if you zap only one object -- not enough stuff */
    if (!obj || (!obj->nexthere && obj->quan == 1L))
        return;

    /* some of these choices are arbitrary */
    switch (okind) {
    case MAT_IRON:
    case MAT_STEEL:
    case MAT_METAL:
    case MAT_COPPER:
    case MAT_BRASS:
    case MAT_BRONZE:
    case MAT_PLATINUM:
    case MAT_ORICHALCUM:
    case MAT_ADAMANTIUM:
    case MAT_MITHRIL:
        pm_index = PM_IRON_GOLEM;
        material = "metal ";
        break;
    case MAT_SILVER:
        pm_index = PM_SILVER_GOLEM;
        material = "silver ";
        break;
    case MAT_MINERAL:
        pm_index = rn2(2) ? PM_STONE_GOLEM : PM_CLAY_GOLEM;
        material = "lithic ";
        break;
    case 0:
    case MAT_FLESH:
        /* there is no flesh type, but all food is type 0, so we use it */
        pm_index = PM_FLESH_GOLEM;
        material = "organic ";
        break;
    case MAT_WOOD:
        pm_index = PM_WOOD_GOLEM;
        material = "wood ";
        break;
    case MAT_LEATHER:
        pm_index = PM_LEATHER_GOLEM;
        material = "leather ";
        break;
    case MAT_CLOTH:
        pm_index = PM_ROPE_GOLEM;
        material = "cloth ";
        break;
    case MAT_TOOTH:
    case MAT_CHITIN:
    case MAT_BONE:
        pm_index = PM_BONE_GOLEM;
        material = "bony ";
        break;
    case MAT_PLANARRIFT:
        pm_index = PM_BLACK_LIGHT; /* nearest thing to "planar rift golem" */
        material = "void ";
        break;
    case MAT_GOLD:
        pm_index = PM_GOLD_GOLEM;
        material = "gold ";
        break;
    case MAT_GLASS:
        pm_index = PM_GLASS_GOLEM;
        material = "glassy ";
        break;
    case MAT_CRYSTAL:
        pm_index = PM_GLASS_GOLEM;
        material = "crystal ";
        break;
    case MAT_PAPER:
        pm_index = PM_PAPER_GOLEM;
        material = "paper ";
        break;
    case MAT_GEMSTONE:
        pm_index = PM_GEMSTONE_GOLEM;
        material = "gemstone ";
        break;
    case MAT_HARD_CRYSTAL:
        pm_index = PM_GEMSTONE_GOLEM;
        material = "crystal ";
        break;
    case MAT_MODRONITE:
        pm_index = PM_MODRON_PENTADRONE;
        material = "modronite ";
        break;
    default:
        /* if all else fails... */
        pm_index = PM_STRAW_GOLEM;
        material = "";
        break;
    }

    if (!(mvitals[pm_index].mvflags & MV_GENOCIDED))
        mdat = &mons[pm_index];

    mtmp = makemon(mdat, obj->ox, obj->oy, MM_PLAY_SUMMON_ANIMATION | MM_ANIMATE_DEAD_ANIMATION | MM_PLAY_SUMMON_SOUND | MM_ANIMATION_WAIT_UNTIL_END);
    polyuse(obj, okind, (int) mons[pm_index].cwt);

    if (mtmp && cansee(mtmp->mx, mtmp->my)) {
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Some %sobjects meld, and %s arises from the pile!", material,
              a_monnam(mtmp));
    }
}

/* Assumes obj is on the floor. */
void
do_osshock(struct obj *obj)
{
    int64_t i;

    if (obj->otyp == SCR_MAIL)
        return;

    obj_zapped = TRUE;

    if (poly_zapped < 0) {
        /* some may metamorphosize */
        for (i = obj->quan; i; i--)
            if (!rn2(Luck + 45)) {
                poly_zapped = obj->material;
                break;
            }
    }

    /* if quan > 1 then some will survive intact */
    if (obj->quan > 1L) {
        if (obj->quan > LARGEST_INT)
            obj = splitobj(obj, (int64_t) rnd(30000));
        else
            obj = splitobj(obj, (int64_t) rnd((int) obj->quan - 1));
    }

    /* appropriately add damage to bill */
    if (costly_spot(obj->ox, obj->oy)) {
        if (*u.ushops)
            addtobill(obj, FALSE, FALSE, FALSE);
        else
            (void) stolen_value(obj, obj->ox, obj->oy, FALSE, FALSE);
    }

    /* zap the object */
    debugprint("do_osshock: %d", obj->otyp);
    delobj(obj);
}

/*
 * Polymorph the object to the given object ID.  If the ID is STRANGE_OBJECT
 * then pick random object from the source's class (this is the standard
 * "polymorph" case).  If ID is set to a specific object, inhibit fusing
 * n objects into 1.  This could have been added as a flag, but currently
 * it is tied to not being the standard polymorph case. The new polymorphed
 * object replaces obj in its link chains.  Return value is a pointer to
 * the new object.
 *
 * This should be safe to call for an object anywhere.
 */
struct obj *
poly_obj(struct obj *obj, int id)
{
    struct obj *otmp;
    xchar ox = 0, oy = 0;
    int64_t old_wornmask, new_wornmask = 0L;
    boolean can_merge = (id == STRANGE_OBJECT);
    int obj_location = obj->where;

    if (obj->otyp == BOULDER)
        sokoban_guilt();
    if (id == STRANGE_OBJECT) 
    { /* preserve symbol */
        int try_limit = 3;
        unsigned magic_obj = objects[obj->otyp].oc_magic;

        if (obj->otyp == UNICORN_HORN && is_obj_degraded_horn(obj))
            magic_obj = 0;

        /* Try up to 3 times to make the magic-or-not status of
           the new item be the same as it was for the old one. */
        debugprint("poly_obj");
        otmp = (struct obj *) 0;
        do 
        {
            if (otmp)
                delobj(otmp);
            otmp = mkobj(obj->oclass, FALSE, FALSE);
        } while (--try_limit > 0
                 && (!otmp || objects[otmp->otyp].oc_magic != magic_obj));
    }
    else 
    {
        /* literally replace obj with this new thing */
        otmp = mksobj(id, FALSE, FALSE, FALSE);
/* Actually more things use corpsenm but they polymorph differently */
#define USES_CORPSENM(typ) \
    ((typ) == CORPSE || (typ) == STATUE || (typ) == FIGURINE)

        if (USES_CORPSENM(obj->otyp) && USES_CORPSENM(id))
            set_corpsenm(otmp, obj->corpsenm);
#undef USES_CORPSENM
    }

    if (!otmp)
        return obj;

    /* preserve quantity */
    otmp->quan = obj->quan;
    /* preserve the shopkeepers (lack of) interest */
    set_obj_no_charge(otmp, is_obj_no_charge(obj));
    /* preserve inventory letter if in inventory */
    if (obj_location == OBJ_INVENT)
        otmp->invlet = obj->invlet;

    /* You can't send yourself 100 mail messages and then
     * polymorph them into useful scrolls
     */
    if (obj->otyp == SCR_MAIL) 
    {
        otmp->otyp = SCR_MAIL;
        otmp->special_quality = SPEQUAL_MAIL_FROM_POLYMORPH;
    }

    /* avoid abusing eggs laid by you */
    if (obj->otyp == EGG && (obj->speflags & SPEFLAGS_YOURS))
    {
        int mnum, tryct = 100;

        /* first, turn into a generic egg */
        if (otmp->otyp == EGG)
            kill_egg(otmp);
        else 
        {
            otmp->otyp = EGG;
            otmp->owt = weight(otmp);
        }
        otmp->corpsenm = NON_PM;
        otmp->speflags &= ~SPEFLAGS_YOURS;

        /* now change it into something laid by the hero */
        while (tryct--) 
        {
            mnum = can_be_hatched(random_monster(rn2));
            if (mnum != NON_PM && !dead_species(mnum, TRUE))
            {
                otmp->speflags |= SPEFLAGS_YOURS;            /* laid by hero */
                set_corpsenm(otmp, mnum); /* also sets hatch timer */
                break;
            }
        }
    }

    /* keep special fields (including charges on wands) */
    if (objects[otmp->otyp].oc_charged && objects[obj->otyp].oc_charged) //index(charged_objs, otmp->oclass))
    {
        otmp->charges = obj->charges;

        int maxcharges = get_obj_max_charge(otmp);
        if (otmp->charges > maxcharges)
            otmp->charges = maxcharges;
    }
    if (objects[otmp->otyp].oc_enchantable && objects[obj->otyp].oc_enchantable)
    {
        otmp->enchantment = obj->enchantment;

        int maxench = get_obj_max_enchantment(otmp);
        if (otmp->enchantment > maxench)
            otmp->enchantment = maxench;
    }
    otmp->recharged = obj->recharged;

    set_obj_cursed(otmp, is_obj_cursed(obj));
    set_obj_blessed(otmp, is_obj_blessed(obj));

    if (erosion_matters(otmp)) 
    {
        if (is_flammable(otmp) || is_rustprone(otmp))
            otmp->oeroded = obj->oeroded;

        if (is_corrodeable(otmp) || is_rottable(otmp))
            otmp->oeroded2 = obj->oeroded2;

        if (is_damageable(otmp))
            set_obj_oerodeproof(otmp, is_obj_oerodeproof(obj));
    }

    /* Keep chest/box traps and poisoned ammo if we may */
    if (is_obj_otrapped(obj) && Is_box(otmp))
        set_obj_otrapped(otmp, TRUE);

    if (is_obj_opoisoned(obj) && is_poisonable(otmp))
        set_obj_opoisoned(otmp, TRUE);

    boolean multigendif = objects[obj->otyp].oc_multigen_type > MULTIGEN_SINGLE && objects[otmp->otyp].oc_multigen_type == MULTIGEN_SINGLE;
    if (obj->elemental_enchantment > 0 && is_elemental_enchantable(otmp))
    {
        if (obj->elemental_enchantment < DEATH_ENCHANTMENT || (obj->elemental_enchantment == DEATH_ENCHANTMENT && is_death_enchantable(otmp)))
        {
            if(!multigendif || !rn2(3))
                otmp->elemental_enchantment = obj->elemental_enchantment;
        }
    }

    if (obj->exceptionality > 0 && can_have_exceptionality(otmp) && otmp->oartifact == 0 && !is_normally_non_exceptional(otmp))
    {
        if (!multigendif || !rn2(3))
        {
            otmp->exceptionality = obj->exceptionality;
            exceptionality_checks(otmp);
        }
    }
    
    if ((obj->mythic_prefix > 0 || obj->mythic_suffix > 0) && can_obj_have_mythic(otmp) && otmp->oartifact == 0)
    {
        if (!multigendif || !rn2(3))
            randomize_mythic_quality(otmp, obj->mythic_prefix > 0 && obj->mythic_suffix > 0 ? 2 : 1, &otmp->mythic_prefix, &otmp->mythic_suffix);
    }

    if (id == STRANGE_OBJECT && obj->otyp == CORPSE)
    {
        /* turn crocodile corpses into shoes */
        if (obj->corpsenm == PM_CROCODILE) 
        {
            otmp->otyp = LOW_BOOTS;
            otmp->material = objects[otmp->otyp].oc_material;
            otmp->oclass = ARMOR_CLASS;
            otmp->enchantment = 0;
            otmp->charges = 0;
            otmp->oeroded = 0;
            set_obj_oerodeproof(otmp, TRUE);
            otmp->quan = 1L;
            set_obj_cursed(otmp, FALSE);
        }
    }

    /* no box contents --KAA */
    if (Has_contents(otmp))
        delete_contents(otmp);

    /* 'n' merged objects may be fused into 1 object */
    if (otmp->quan > 1L && (!objects[otmp->otyp].oc_merge
                            || (can_merge && otmp->quan > (int64_t) rn2(1000))))
        otmp->quan = 1L;

    switch (otmp->oclass) 
    {
    case TOOL_CLASS:
        if (otmp->otyp == MAGIC_LAMP) 
        {
            otmp->otyp = OIL_LAMP;
            otmp->age = 1500L; /* "best" oil lamp possible */
        }
        else if (otmp->otyp == MAGIC_MARKER) 
        {
            otmp->recharged = 1; /* degraded quality */
        }
        /* don't care about the recharge count of other tools */
        break;

    case WAND_CLASS:
        while (otmp->otyp == WAN_WISHING || otmp->otyp == WAN_POLYMORPH)
        {
            otmp->otyp = rnd_class(WAN_LIGHT, WAN_LIGHTNING);
            otmp->material = objects[otmp->otyp].oc_material;
        }
        /* altering the object tends to degrade its quality
           (analogous to spellbook `read count' handling) */
        if ((int) otmp->recharged < rn2(RECHARGE_LIMIT)) /* recharge_limit */
            otmp->recharged++;
        break;

    case POTION_CLASS:
        while (otmp->otyp == POT_POLYMORPH)
            otmp->otyp = rnd_class(POT_GAIN_ABILITY, POT_WATER);
        break;

    case SPBOOK_CLASS:
        while (otmp->otyp == SPE_POLYMORPH_OTHER)
        {
            otmp->otyp = rnd_class(SPE_DIG, SPE_BLANK_PAPER);
            otmp->material = objects[otmp->otyp].oc_material;
            otmp->owt = weight(otmp);
        }
        /* reduce spellbook abuse; non-blank books degrade */
        if (otmp->otyp != SPE_BLANK_PAPER) 
        {
            otmp->spestudied = obj->spestudied + 1;
            if (otmp->spestudied > MAX_SPELL_STUDY) 
            {
                otmp->otyp = SPE_BLANK_PAPER;
                otmp->material = objects[otmp->otyp].oc_material;
                otmp->owt = weight(otmp);
                /* writing a new book over it will yield an unstudied
                   one; re-polymorphing this one as-is may or may not
                   get something non-blank */
                otmp->spestudied = rn2(otmp->spestudied);
            }
        }
        break;

    case GEM_CLASS:
        if (otmp->quan > (int64_t) rnd(4)
            && obj->material == MAT_MINERAL
            && otmp->material != MAT_MINERAL)
        {
            otmp->otyp = ROCK; /* transmutation backfired */
            otmp->material = objects[otmp->otyp].oc_material;
            otmp->quan /= 2L;  /* some material has been lost */
        }
        break;
    }

    /* update the weight */
    otmp->owt = weight(otmp);

    /*
     * ** we are now done adjusting the object (except possibly wearing it) **
     */

    (void) get_obj_location(obj, &ox, &oy, BURIED_TOO | CONTAINED_TOO);
    old_wornmask = obj->owornmask & ~(W_ARTIFACT_CARRIED | W_ARTIFACT_INVOKED);
    /* swap otmp for obj */
    replace_object(obj, otmp);
    if (obj_location == OBJ_INVENT) 
    {
        /*
         * We may need to do extra adjustments for the hero if we're
         * messing with the hero's inventory.  The following calls are
         * equivalent to calling freeinv on obj and addinv on otmp,
         * while doing an in-place swap of the actual objects.
         */
        freeinv_core(obj);/* replace_object did extraction to free, so this remains to be done */
        addinv_core1(otmp);
        addinv_core2(otmp);
        /*
         * Handle polymorph of worn item.  Stone-to-flesh cast on self can
         * affect multiple objects at once, but their new forms won't
         * produce any side-effects.  A single worn item dipped into potion
         * of polymorph can produce side-effects but those won't yield out
         * of sequence messages because current polymorph is finished.
         */
        if (old_wornmask) 
        {
            boolean was_twohanded = bimanual(obj);

            /* wearslot() returns a mask which might have multiple bits set;
               narrow that down to the bit(s) currently in use */
            new_wornmask = wearslot(otmp) & old_wornmask;
            int save_idx = add_to_obj_tracking(otmp);
            (void)remove_worn_item(obj, TRUE); /* Note that obj is now free; so it should not be destroyed */
            boolean ogone = finish_obj_tracking(save_idx);
            if (!ogone)
            {
                /* if the new form can be worn in the same slot, make it so */
                if ((new_wornmask & W_WEP) != 0L)
                {
                    if (was_twohanded || !bimanual(otmp) || !uarms)
                        setuwep(otmp, W_WEP);
                }
                else if ((new_wornmask & W_WEP2) != 0L)
                {
                    if (was_twohanded || !bimanual(otmp) || !uwep)
                        setuwep(otmp, W_WEP2);
                }
                else if ((new_wornmask & W_SWAPWEP) != 0L)
                {
                    if (was_twohanded || !bimanual(otmp) || !uswapwep2)
                        setuswapwep(otmp, W_SWAPWEP);
                }
                else if ((new_wornmask & W_SWAPWEP2) != 0L)
                {
                    if (was_twohanded || !bimanual(otmp) || !uswapwep)
                        setuswapwep(otmp, W_SWAPWEP2);
                }
                else if ((new_wornmask & W_QUIVER) != 0L)
                {
                    setuqwep(otmp);
                }
                else if (new_wornmask)
                {
                    setworn(otmp, new_wornmask);
                    /* set_wear() might result in otmp being destroyed if
                       worn amulet has been turned into an amulet of change */
                    set_wear(otmp);
                    otmp = wearmask_to_obj(new_wornmask); /* might be Null */
                }
            }
        } /* old_wornmask */
    } 
    else if (obj_location == OBJ_FLOOR) 
    {
        if (obj->otyp == BOULDER && otmp->otyp != BOULDER
            && !does_block(ox, oy, &levl[ox][oy]))
            unblock_vision_and_hearing_at_point(ox, oy);
        else if (obj->otyp != BOULDER && otmp->otyp == BOULDER)
            /* (checking does_block() here would be redundant) */
            block_vision_and_hearing_at_point(ox, oy);
    }

    /* note: if otmp is gone, billing for it was handled by useup() */
    if (((otmp && !carried(otmp)) || is_obj_unpaid(obj)) && costly_spot(ox, oy)) 
    {
        debugprint_pos();
        struct monst *shkp = shop_keeper(*in_rooms(ox, oy, SHOPBASE));

        if ((!is_obj_no_charge(obj)
             || (Has_contents(obj)
                 && (contained_cost(obj, shkp, 0L, FALSE, FALSE) != 0L)))
            && inhishop(shkp))
        {
            if (is_peaceful(shkp)) 
            {
                if (*u.ushops
                    && (*in_rooms(u.ux, u.uy, 0)
                        == *in_rooms(shkp->mx, shkp->my, 0))
                    && !costly_spot(u.ux, u.uy))
                {
                    make_angry_shk(shkp, ox, oy);
                } 
                else 
                {
                    play_simple_monster_sound(shkp, MONSTER_SOUND_TYPE_GET_ANGRY);
                    pline_ex(ATR_NONE, CLR_MSG_WARNING, "%s gets angry!", Monnam(shkp));
                    hot_pursuit(shkp);
                }
            } 
            else
                Norep_ex(ATR_NONE, CLR_MSG_WARNING, "%s is furious!", Monnam(shkp));
        }
    }
    if (obj->oclass == WAND_CLASS && context.quick_zap_wand_oid && context.quick_zap_wand_oid == obj->o_id)
    {
        if (otmp->oclass == WAND_CLASS)
        {
            context.quick_zap_wand_oid = otmp->o_id;
            if (otmp->where == OBJ_INVENT)
                issue_gui_command(GUI_CMD_TOGGLE_QUICK_ZAP_WAND, (int)obj_to_glyph(otmp, rn2_on_display_rng), Hallucination ? 0 : (int)otmp->exceptionality, cxname(otmp));
        }
        else
        {
            context.quick_zap_wand_oid = 0;
            if (otmp->where == OBJ_INVENT)
                issue_gui_command(GUI_CMD_TOGGLE_QUICK_ZAP_WAND, NO_GLYPH, 0, "");
        }
    }

    debugprint("poly_obj2: %d", obj->otyp);
    delobj(obj);
    return otmp;
}

/* stone-to-flesh spell hits and maybe transforms or animates obj */
int
stone_to_flesh_obj(struct obj *obj)
{
    int res = 1; /* affected object by default */
    struct permonst *ptr;
    struct monst *mon, *shkp;
    struct obj *item;
    xchar oox, ooy;
    boolean smell = FALSE, golem_xform = FALSE;

    if (obj->material != MAT_MINERAL && obj->material != MAT_GEMSTONE)
        return 0;
    /* Heart of Ahriman usually resists; ordinary items rarely do */
    if (obj_resists(obj, 2, 98))
        return 0;

    (void) get_obj_location(obj, &oox, &ooy, 0);
    /* add more if stone objects are added.. */
    switch (objects[obj->otyp].oc_class) {
    case ROCK_CLASS: /* boulders and statues */
    case TOOL_CLASS: /* figurines */
        if (obj->otyp == BOULDER)
        {
            obj = poly_obj(obj, HUGE_CHUNK_OF_MEAT);
            smell = TRUE;
        }
        else if (obj->otyp == STATUE || obj->otyp == FIGURINE) 
        {
            ptr = obj->corpsenm >= LOW_PM ? &mons[obj->corpsenm] : 0;
            if (ptr && is_golem(ptr))
            {
                golem_xform = (ptr != &mons[PM_FLESH_GOLEM]);
            }
            else if (ptr && vegetarian(ptr))
            {
                /* Don't animate monsters that aren't flesh */
                obj = poly_obj(obj, MEATBALL);
                smell = TRUE;
                break;
            }
            if (obj->otyp == STATUE) 
            {
                /* animate_statue() forces all golems to become flesh golems */
                mon = animate_statue(obj, oox, ooy, ANIMATE_SPELL, (int *) 0);
            }
            else 
            { /* (obj->otyp == FIGURINE) */
                if (golem_xform)
                    ptr = &mons[PM_FLESH_GOLEM];
                mon = ptr ? makemon(ptr, oox, ooy, MM_NO_MONSTER_INVENTORY) : 0;
                if (mon) 
                {
                    if (costly_spot(oox, ooy)
                        && (carried(obj) ? is_obj_unpaid(obj) : !is_obj_no_charge(obj))) {
                        debugprint_pos();
                        shkp = shop_keeper(*in_rooms(oox, ooy, SHOPBASE));
                        stolen_value(obj, oox, ooy,
                                     (shkp && is_peaceful(shkp)), FALSE);
                    }
                    if (obj->timed)
                        obj_stop_timers(obj);
                    debugprint("stone_to_flesh_obj: %d", obj->otyp);
                    if (carried(obj))
                        useup(obj);
                    else
                        delobj(obj);
                    if (cansee(mon->mx, mon->my))
                        pline_The("figurine %sanimates!",
                                  golem_xform ? "turns to flesh and " : "");
                }
            }
            if (mon) 
            {
                ptr = mon->data;
                /* this golem handling is redundant... */
                if (is_golem(ptr) && ptr != &mons[PM_FLESH_GOLEM])
                    (void) newcham(mon, &mons[PM_FLESH_GOLEM], 0, TRUE, FALSE);
            }
            else if (ptr && (ptr->geno & (G_NOCORPSE | G_UNIQ)) != 0)
            {
                /* didn't revive but can't leave corpse either */
                res = 0;
            }
            else 
            {
                /* unlikely to get here since genociding monsters also
                   sets the G_NOCORPSE flag; drop statue's contents */
                debugprint("flesh_to_stone_obj");
                while ((item = obj->cobj) != 0)
                {
                    bypass_obj(item); /* make stone-to-flesh miss it */
                    obj_extract_self(item);
                    place_object(item, oox, ooy);
                }
                obj = poly_obj(obj, CORPSE);
            }
        } 
        else 
        { /* miscellaneous tool or unexpected rock... */
            res = 0;
        }
        break;
    /* maybe add weird things to become? */
    case RING_CLASS: /* some of the rings are stone */
        obj = poly_obj(obj, MEAT_RING);
        smell = TRUE;
        break;
    case WAND_CLASS: /* marble wand */
        obj = poly_obj(obj, MEAT_STICK);
        smell = TRUE;
        break;
    case GEM_CLASS: /* stones & gems */
        obj = poly_obj(obj, MEATBALL);
        smell = TRUE;
        break;
    case WEAPON_CLASS: /* crysknife */
        /*FALLTHRU*/
    default:
        res = 0;
        break;
    }

    if (smell) {
        /* non-meat eaters smell meat, meat eaters smell its flavor;
           monks are considered non-meat eaters regardless of behavior;
           other roles are non-meat eaters if they haven't broken
           vegetarian conduct yet (or if poly'd into non-carnivorous/
           non-omnivorous form, regardless of whether it's herbivorous,
           non-eating, or something stranger) */
        if (Role_if(PM_MONK) || !u.uconduct.unvegetarian
            || !carnivorous(youmonst.data))
            Norep("You smell the odor of meat.");
        else
            Norep("You smell a delicious smell.");
    }
    newsym(oox, ooy);
    return res;
}

/*
 * Object obj was hit by the effect of the wand/spell otmp.  Return
 * non-zero if the wand/spell had any effect.
 */
int
bhito(struct obj *obj, struct obj *otmp, struct monst *origmonst)
{
    int res = 0; /* affected object by default */
    boolean learn_it = FALSE, maybelearnit;
    int wandtyp = otmp ? otmp->otyp : STRANGE_OBJECT;

    if (!origmonst)
    {
        /* Do nothing, this is ok */
    }

    /* fundamental: a wand effect hitting itself doesn't do anything;
       otherwise we need to guard against accessing otmp after something
       strange has happened to it (along the lines of polymorph or
       stone-to-flesh [which aren't good examples since polymorph wands
       aren't affected by polymorph zaps and stone-to-flesh isn't
       available in wand form, but the concept still applies...]) */
    if (obj == otmp)
        return 0;

    if (is_obj_bypass(obj))
    {
        /* The bypass bit is currently only used as follows:
         *
         * POLYMORPH - When a monster being polymorphed drops something
         *             from its inventory as a result of the change.
         *             If the items fall to the floor, they are not
         *             subject to direct subsequent polymorphing
         *             themselves on that same zap.  This makes it
         *             consistent with items that remain in the monster's
         *             inventory.  They are not polymorphed either.
         * UNDEAD_TURNING - When an undead creature gets killed via
         *             undead turning, prevent its corpse from being
         *             immediately revived by the same effect.
         * STONE_TO_FLESH - If a statue can't be revived, its
         *             contents get dropped before turning it into
         *             meat; prevent those contents from being hit.
         * retouch_equipment() - bypass flag is used to track which
         *             items have been handled (bhito isn't involved).
         * menu_drop(), askchain() - inventory traversal where multiple
         *             Drop can alter the invent chain while traversal
         *             is in progress (bhito isn't involved).
         * destroy_item(), destroy_mitem() - inventory traversal where
         *             item destruction can trigger drop or destruction of
         *             other item(s) and alter the invent or mon->minvent
         *             chain, possibly recursively.
         *
         * The bypass bit on all objects is reset each turn, whenever
         * context.bypasses is set.
         *
         * We check the is_obj_bypass(obj) bit above AND context.bypasses
         * as a safeguard against any stray occurrence left in an obj
         * struct someplace, although that should never happen.
         */
        if (context.bypasses)
        {
            return 0;
        } 
        else 
        {
            debugpline1("%s for a moment.", Tobjnam(obj, "pulsate"));
            set_obj_bypass(obj, 0);
        }
    }

    /*
     * Some parts of this function expect the object to be on the floor
     * obj->{ox,oy} to be valid.  The exception to this (so far) is
     * for the STONE_TO_FLESH spell.
     */
    if (!(obj->where == OBJ_FLOOR || wandtyp == SPE_STONE_TO_FLESH))
        impossible("bhito: obj is not floor or Stone To Flesh spell");

    int wandtrackid = add_to_obj_tracking(otmp);
    if (obj == uball)
    {
        res = 0;
    } 
    else if (obj == uchain)
    {
        if (wandtyp == WAN_OPENING || wandtyp == SPE_KNOCK)
        {
            learn_it = TRUE;
            unpunish();
        } else
            res = 0;
    } 
    else
        switch (wandtyp) 
        {
        case WAN_POLYMORPH:
        case SPE_POLYMORPH_OTHER:
            res = 1;
            if (!is_polymorphable(obj) || obj_resists(obj, 5, 95))
            {
                res = 0;
                break;
            }
            /* KMH, conduct */
            if ((wandtyp != WAN_POLYMORPH || otmp->where == OBJ_INVENT) && (!u.uconduct.polypiles++))
                livelog_printf(LL_CONDUCT, "polymorphed %s first object", uhis());

            /* any saved lock context will be dangerously obsolete */
            if (Is_box(obj))
                (void) boxlock(obj, otmp);

            if (obj_shudders(obj))
            {
                boolean cover =
                    ((obj == level.objects[u.ux][u.uy]) && u.uundetected
                     && hides_under(youmonst.data));

                if (cansee(obj->ox, obj->oy))
                    learn_it = TRUE;
                do_osshock(obj);
                /* eek - your cover might have been blown */
                if (cover)
                    (void) hideunder(&youmonst);
                break;
            }
            obj = poly_obj(obj, STRANGE_OBJECT);
            newsym(obj->ox, obj->oy);
            break;
        case SPE_PROBE:
        case WAN_PROBING:
            issue_achievement(GUI_ACHIEVEMENT_USED_WAND_OF_PROBING);
            res = probe_object(obj);
            if (res)
                learn_it = TRUE;
            break;
        case WAN_STRIKING:
        case SPE_FORCE_BOLT:
        case SPE_FORCE_STRIKE:
            /* learn the type if you see or hear something break
               (the sound could be implicit) */
            maybelearnit = cansee(obj->ox, obj->oy) || !Deaf;
            if (obj->otyp == BOULDER) 
            {
                res = 1;
                if (cansee(obj->ox, obj->oy))
                    pline_The("boulder falls apart.");
                else
                    You_hear("a crumbling sound.");
                (void)fracture_rock(obj, TRUE);
            } 
            else if (obj->otyp == STATUE) 
            {
                res = 1;
                int oox = obj->ox;
                int ooy = obj->oy;
                if (break_statue(obj)) 
                {
                    if (cansee(oox, ooy))
                    {
                        if (Hallucination)
                            pline_The("%s shatters.", rndmonnam(NULL));
                        else
                            pline_The("statue shatters.");
                    } 
                    else
                        You_hear("a crumbling sound.");
                }
            } 
            else
            {
                int oox = obj->ox;
                int ooy = obj->oy;
                if (context.mon_moving
                        ? !breaks(obj, obj->ox, obj->oy)
                        : !hero_breaks(obj, obj->ox, obj->oy, FALSE))
                    maybelearnit = FALSE; /* nothing broke */
                else
                {
                    newsym_force(oox, ooy);
                }
                res = 0;
            }
            if (maybelearnit)
                learn_it = TRUE;
            break;
        case WAN_CANCELLATION:
        case SPE_CANCELLATION:
        case WAN_DISJUNCTION:
        case SPE_DISJUNCTION:
            res = 1;
            cancel_item(obj, TRUE);
#ifdef TEXTCOLOR
            newsym(obj->ox, obj->oy); /* might change color */
#endif
            break;
        case SPE_DRAIN_LEVEL:
            res = 1;
            (void) drain_item(obj, TRUE);
            break;
        case WAN_TELEPORTATION:
        case SPE_TELEPORT_MONSTER:
            res = 1;
            debugprint("bhito teleport: otyp=%d, wandtyp=%d", obj->otyp, wandtyp);
            if(!is_levflag_noteleport(&level.flags))
            {
                xchar tox = obj->ox, toy = obj->oy;

                (void) rloco(obj);
                maybe_unhide_at(tox, toy);
            }
            break;
        case WAN_MAKE_INVISIBLE:
            break;
        case SPE_LOWER_MAGIC_RESISTANCE:
        case SPE_DIMINISH_MAGIC_RESISTANCE:
        case SPE_ABOLISH_MAGIC_RESISTANCE:
        case SPE_NEGATE_MAGIC_RESISTANCE:
        case SPE_FORBID_SUMMONING:
        case WAN_UNDEAD_TURNING:
        case SPE_TURN_UNDEAD:
        case SPE_FEAR:
        case SPE_BANISH_DEMON:
        case SPE_NEGATE_UNDEATH:
        case SPE_POWER_WORD_KILL:
        case SPE_POWER_WORD_STUN:
        case SPE_POWER_WORD_BLIND:
        case SPE_SUNLIGHT_BEAM:
        case SPE_RAY_OF_RADIANCE:
            break;
        case WAN_RESURRECTION:
        case SPE_RESURRECTION:
            if (obj->otyp == EGG) 
            {
                res = 1;
                revive_egg(obj);
            }
            else if (obj->otyp == CORPSE) 
            {
                res = 1;
                struct monst* mtmp;
                xchar ox, oy;
                int corpsenm = corpse_revive_type(obj);
                char* corpsname = cxname_singular(obj);

                /* get corpse's location before revive() uses it up */
                if (!get_obj_location(obj, &ox, &oy, 0))
                    ox = obj->ox, oy = obj->oy; /* won't happen */

                mtmp = revive(obj, TRUE, -1, TRUE);

                if (!mtmp) 
                {
                    res = 0; /* no monster implies corpse was left intact */
                }
                else
                {
                    int newmnum = mtmp->mnum;

                    if (cansee(ox, oy))
                    {
                        if (canspotmon(mtmp)) 
                        {
                            boolean newcorpsetype = (corpsenm != newmnum && corpsenm > NON_PM);
                            char cbuf[BUFSZ] = "";
                            if (newcorpsetype && corpsname && strcmp(corpsname, ""))
                                Sprintf(cbuf, " from %s", the(corpsname));

                            pline_ex(ATR_NONE, CLR_MSG_SUCCESS, "%s is resurrected%s!",
                                upstart(noname_monnam(mtmp, newcorpsetype ? ARTICLE_A : ARTICLE_THE)),
                                cbuf);

                            learn_it = TRUE;
                        }
                        else 
                        {
                            /* saw corpse but don't see monster: maybe
                               mtmp is invisible, or has been placed at
                               a different spot than <ox,oy> */
                            if (!is_mname_proper_name(&mons[corpsenm]))
                                corpsname = The(corpsname);
                            pline("%s disappears.", corpsname);
                        }
                    }
                    else 
                    {
                        /* couldn't see corpse's location */
                        if (Role_if(PM_HEALER) && !Deaf
                            && !is_not_living(&mons[corpsenm]))
                        {
                            if (!is_mname_proper_name(&mons[corpsenm]))
                                corpsname = an(corpsname);
                            if (!Hallucination)
                                You_hear("%s reviving.", corpsname);
                            else
                                You_hear("a defibrillator.");
                            learn_it = TRUE;
                        }
                        if (canspotmon(mtmp))
                            /* didn't see corpse but do see monster: it
                               has been placed somewhere other than <ox,oy>
                               or blind hero spots it with ESP */
                            pline("%s appears.", Monnam(mtmp));
                    }
                    if (learn_it)
                        exercise(A_WIS, TRUE);
                }
            }
            break;
        case SPE_RAISE_MINOR_ZOMBIE:
            if (obj->otyp == CORPSE && obj->corpsenm > NON_PM)
            {
                int zombietype = mon_to_zombie(obj->corpsenm);

                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is not zombifiable.",
                        The(cxname(obj)));
                }
                else if (zombietype == PM_GIANT_ZOMBIE || zombietype == PM_ETTIN_ZOMBIE)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is too large to be zombified by the spell.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype))
                {
                    /* success */
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case SPE_RAISE_GIANT_ZOMBIE:
            if (obj->otyp == CORPSE && obj->corpsenm > NON_PM)
            {
                int zombietype = mon_to_zombie(obj->corpsenm);

                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is not zombifiable.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype)) /* Raise giant zombie alternatively works also for smaller zombies as an added benefit */
                {
                    /* success */
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case SPE_RAISE_MINOR_MUMMY:
            if (obj->otyp == CORPSE && obj->corpsenm >= LOW_PM)
            {
                int zombietype = mon_to_mummy(obj->corpsenm);
                
                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is not mummifiable.",
                        The(cxname(obj)));
                }
                else if (zombietype == PM_ETTIN_MUMMY || zombietype == PM_GIANT_MUMMY)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is too large to be mummified by the spell.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype))
                {
                    /* success */
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case SPE_RAISE_GIANT_MUMMY:
            if (obj->otyp == CORPSE && obj->corpsenm >= LOW_PM)
            {
                int zombietype = mon_to_mummy(obj->corpsenm);

                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but it is not mummifiable.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype))
                { /* Works for smaller mummies as an added benefit */
                    /* success */
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case SPE_RAISE_DRACOLICH:
            if (obj->otyp == CORPSE && obj->corpsenm >= LOW_PM)
            {
                int zombietype = NON_PM;
                if ((obj->corpsenm >= PM_GRAY_DRAGON && obj->corpsenm <= PM_ANCIENT_YELLOW_DRAGON)
                    || obj->corpsenm == PM_GOLD_DRAGON ||  obj->corpsenm == PM_ANCIENT_GOLD_DRAGON
                    || obj->corpsenm == PM_BAHAMUT || obj->corpsenm == PM_TIAMAT
                    )
                {
                    if ((mons[obj->corpsenm].geno & G_UNIQ))
                        zombietype = PM_ELDER_DRACOLICH;
                    else
                        zombietype = PM_DRACOLICH;
                }

                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but the spell needs an adult or ancient dragon corpse.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype))
                {
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case SPE_RAISE_ELDER_DRACOLICH:
            if (obj->otyp == CORPSE && obj->corpsenm >= LOW_PM)
            {
                int zombietype = NON_PM;
                if ((obj->corpsenm >= PM_ANCIENT_GRAY_DRAGON && obj->corpsenm <= PM_ANCIENT_YELLOW_DRAGON)
                    || obj->corpsenm == PM_ANCIENT_GOLD_DRAGON
                    || obj->corpsenm == PM_BAHAMUT || obj->corpsenm == PM_TIAMAT
                    )
                {
                    zombietype = PM_ELDER_DRACOLICH;
                }

                corpse_animation_hit_corpse = TRUE;
                if (zombietype <= NON_PM)
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but the spell needs an ancient dragon corpse.",
                        The(cxname(obj)));
                }
                else if (animate_corpse(obj, zombietype))
                {
                    res = 1;
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s twitches for a moment, but nothing else happens.", The(cxname(obj)));
                }
            }
            break;
        case WAN_OPENING:
        case SPE_KNOCK:
        case WAN_LOCKING:
        case SPE_WIZARD_LOCK:
            if (Is_box(obj))
                res = boxlock(obj, otmp);
            else
                res = 0;
            if (res)
                learn_it = TRUE;
            break;
        case WAN_SLOW_MONSTER: /* no effect on objects */
        case SPE_SLOW_MONSTER:
        case SPE_MASS_SLOW:
        case SPE_HASTE_MONSTER:
        case SPE_HOLD_MONSTER:
        case SPE_MASS_HOLD:
        case SPE_HOLD_UNDEAD:
        case WAN_SPEED_MONSTER:
        case SPE_SILENCE:
        case SPE_MAGIC_ARROW:
        case SPE_ARROW_OF_DIANA:
        case WAN_NOTHING:
        case SPE_CHARM_MONSTER:
        case SPE_CONTROL_UNDEAD:
        case SPE_CURE_BLINDNESS:
        case SPE_CURE_SICKNESS:
        case SPE_RESTORE_ABILITY:
        case SPE_CURE_PETRIFICATION:
        case SPE_MINOR_HEALING:
        case JAR_OF_MEDICINAL_SALVE:
        case JAR_OF_EXTRA_HEALING_SALVE:
        case JAR_OF_GREATER_HEALING_SALVE:
        case JAR_OF_PRODIGIOUS_HEALING_SALVE:
        case GRAIL_OF_HEALING:
        case SPE_HEALING:
        case SPE_EXTRA_HEALING:
        case SPE_GREATER_HEALING:
        case SPE_PRODIGIOUS_HEALING:
        case SPE_FULL_HEALING:
        case SPE_REPLENISH_UNDEATH:
        case SPE_GREATER_UNDEATH_REPLENISHMENT:
        case SPE_SHOCKING_TOUCH:
        case SPE_BURNING_HANDS:
        case SPE_FREEZING_TOUCH:
        case SPE_INCINERATE:
        case SPE_ELECTROCUTE:
        case SPE_GLACIAL_GRASP:
        case SPE_HEAVENLY_TOUCH:
        case SPE_TOUCH_OF_DIVINITY:
        case SPE_TOUCH_OF_DEATH:
        case SPE_TOUCH_OF_PETRIFICATION:
        case SPE_FLESH_TO_STONE:
        case SPE_GAZE_OF_PETRIFICATION:
            res = 0;
            break;
        case JAR_OF_BASILISK_BLOOD:
        case SPE_STONE_TO_FLESH:
            learn_it = TRUE;
            res = stone_to_flesh_obj(obj);
            break;
        default:
            //impossible("What an interesting effect (%d)", otmp->otyp);
            break;
        }
    /* if effect was observable then discover the wand type provided
       that the wand itself has been seen */
    boolean wandgone = finish_obj_tracking(wandtrackid);
    if (learn_it)
    {
        if (wandgone)
            makeknown(wandtyp);
        else
            learnwand(otmp);
    }
    return res;
}

/* returns nonzero if something was hit */
int
bhitpile(struct obj *obj, struct monst *origmonst, int (*fhito)(struct obj*, struct obj*, struct monst*), int tx, int ty, schar zz, uchar hit_only_one, boolean stop_at_first_hit_object)
{
    int hitanything = 0;
    struct obj *otmp, *next_obj;
    int bucstatus = !obj || is_obj_cursed(obj) ? -1 : is_obj_blessed(obj) ? 1 : 0;
    int bhitlimit = hit_only_one == 1 ? 1 : 
        hit_only_one == 2 ? (bucstatus == -1 ? 1 : bucstatus == 0 ? 2 : 3) : 
        hit_only_one == 3 ? (bucstatus == -1 ? 1 : bucstatus == 0 ? 4 : 7) :
        hit_only_one == 4 ? (bucstatus == -1 ? 2 : bucstatus == 0 ? 4 : 6) :
        0;
    int hitores;

    if (obj->otyp == SPE_FORCE_BOLT || obj->otyp == SPE_FORCE_STRIKE || obj->otyp == WAN_STRIKING)
    {
        struct trap *t = t_at(tx, ty);

        /* We can't settle for the default calling sequence of
           bhito(otmp) -> break_statue(otmp) -> activate_statue_trap(ox,oy)
           because that last call might end up operating on our `next_obj'
           (below), rather than on the current object, if it happens to
           encounter a statue which mustn't become animated. */
        if (t && t->ttyp == STATUE_TRAP
            && activate_statue_trap(t, tx, ty, TRUE))
            learnwand(obj);
    }

    poly_zapped = -1;
    for (otmp = level.objects[tx][ty]; otmp; otmp = next_obj) 
    {
        if (hit_only_one && context.bhitcount >= bhitlimit)
            break;

        next_obj = otmp->nexthere;
        /* for zap downwards, don't hit object poly'd hero is hiding under */
        if (zz > 0 && u.uundetected && otmp == level.objects[u.ux][u.uy]
            && hides_under(youmonst.data))
            continue;

        hitores = (*fhito)(otmp, obj, origmonst);
        hitanything += hitores;
        context.bhitcount += hitores;

        if (hitanything && stop_at_first_hit_object)
            break;
    }
    if (poly_zapped >= 0)
        create_polymon(level.objects[tx][ty], poly_zapped);

    maybe_unhide_at(tx, ty);

    return hitanything;
}


/*
 * Trap t was hit by the effect of the wand/spell otmp.  Return
 * non-zero if the wand/spell had any effect.
 */
int
bhitt(struct trap *t, struct obj *otmp, struct monst *origmonst)
{
    if (!otmp || !t)
        return 0;

    int res = 0;
    boolean learn_it = FALSE;
    int otyp = otmp->otyp;
    int ttyp = t->ttyp;
    boolean iswand = objects[otyp].oc_class == WAND_CLASS;
    boolean zapped_by_u = origmonst == &youmonst;
    boolean gainwandskill = iswand && zapped_by_u && (otmp->speflags & SPEFLAGS_BEING_BROKEN) == 0;
    int wandskilladded = 0;
    int tx = t->tx, ty = t->ty;
    int trackid = add_to_obj_tracking(otmp);

    switch (otyp) 
    {
    case WAN_DISJUNCTION:
    case WAN_CANCELLATION:
        switch (ttyp)
        {
        case TELEP_TRAP:
        case LEVEL_TELEP:
        case MAGIC_TRAP:
        case ANTI_MAGIC_TRAP:
        case POLY_TRAP:
            if (cansee(tx, ty))
            {
                play_special_effect_at(SPECIAL_EFFECT_PUFF_OF_SMOKE, 0, tx, ty, FALSE);
                play_sfx_sound_at_location(SFX_VANISHES_IN_PUFF_OF_SMOKE, tx, ty);
                special_effect_wait_until_action(0);
                if (t->tseen)
                {
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "The %s vanishes in a puff of smoke!", trap_type_definitions[ttyp].name);
                    learn_it = TRUE;
                }
                else
                    You_ex(ATR_NONE, CLR_MSG_ATTENTION, "see a puff of smoke!");
            }
            deltrap(t);
            res = 1;
            if (cansee(tx, ty))
            {
                special_effect_wait_until_end(0);
                newsym(tx, ty);
            }
            break;
        case MAGIC_PORTAL:
        case MODRON_PORTAL:
            if (cansee(tx, ty))
            {
                play_sfx_sound_at_location(SFX_ITEM_APPEARS, tx, ty);
                learn_it = TRUE;
                if (t->tseen)
                {
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "The %s scintillates for a moment, but the effect then subsides.", trap_type_definitions[ttyp].name);
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "A scintillating %s suddenly appears.  The scintillation then stops.", trap_type_definitions[ttyp].name);
                }
            }
            t->tseen = 1;
            res = 1;
            newsym(tx, ty);
            break;
        default:
            break;
        }

        if (res)
        {
            if (gainwandskill)
                wandskilladded = 1;
            learn_it = TRUE;
        }
        break;
    default:
        break;
    }

    if (wandskilladded > 0)
        use_skill(P_WAND, wandskilladded);
    /* if effect was observable then discover the wand type provided
       that the wand itself has been seen */
    boolean obj_gone = finish_obj_tracking(trackid);
    if (learn_it)
    {
        if (obj_gone)
            makeknown(otyp);
        else
            learnwand(otmp);
    }
    return res;
}

/*
 * zappable - returns 1 if zap is available, 0 otherwise.
 *            it removes a charge from the wand if zappable.
 * added by GAN 11/03/86
 */
int
zappable(struct obj *wand)
{
    if (wand->charges < 0 || (wand->charges == 0 && rn2(121)))
        return 0;
    if (wand->charges == 0)
        You_ex(ATR_NONE, CLR_MSG_SUCCESS, "wrest one last charge from the worn-out wand.");
    wand->charges--;
    return 1;
}

/*
 * zapnodir - zaps a NODIR wand/spell.
 * added by GAN 11/03/86
 */
void
zapnodir(struct obj *obj)
{
    boolean known = FALSE;
    int monstid = 0;
    int archoncount = 0;
    int angelcount = 0;
    int aleaxcount = 0;
    char buf[BUFSZ];
    char aleaxbuf[BUFSZ];
    char angelbuf[BUFSZ];
    char archonbuf[BUFSZ];
    struct monst* mtmp = (struct monst*)0;
    struct obj* otmp = (struct obj*)0;
    int duration = get_obj_spell_duration(obj);
    int max_duration = get_obj_spell_max_duration(obj);
    int otyp = obj->otyp;
    int trackid = add_to_obj_tracking(obj);

    switch (otyp)
    {
    case WAN_LIGHT:
    case SPE_LIGHT:
        litroom(TRUE, obj);
        if (!Blind)
            known = TRUE;
        if (lightdamage(obj, TRUE, 5) > 0)
            known = TRUE;
        break;
    case SPE_BLACK_BLADE_OF_DISASTER:
        known = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "chant an invocation:");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Sword of Cold and Darkness, free thyself from the heaven's bonds.");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Become one with my power, one with my body.");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "And let us walk the path of destruction together!");
        play_sfx_sound(SFX_ITEM_APPEARS);
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "A sword-shaped planar rift forms before you!");
        summonblackblade(obj);
        break;
    case SPE_MAGE_ARMOR:
        known = TRUE;
        play_sfx_sound(SFX_ITEM_APPEARS);
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "An armor-shaped force field forms before you!");
        summonmagearmor(obj);
        break;
    case SPE_CREATE_FOOD:
    {
        known = TRUE;
        otmp = mksobj(FOOD_RATION, FALSE, FALSE, FALSE);
        if (otmp)
        {
            play_sfx_sound(SFX_ITEM_APPEARS);
            (void)hold_another_object(otmp, "You drop %s!",
                doname(otmp), "A delicious food ration forms before you!", TRUE);
        }
        break;
    }
    case SPE_CREATE_FRUITS:
    {
        known = TRUE;
        int roll = rnd(7);
        int fruittype = APPLE;
        int fruitnum = 6;

        switch (roll)
        {
        case 1:
            fruittype = CLOUDBERRY;
            fruitnum = rnd(2);
            break;
        case 2:
            fruittype = DRAGON_FRUIT;
            fruitnum = rnd(2);
            break;
        case 3:
            fruittype = FIG;
            fruitnum = rnd(2);
            break;
        case 4:
            fruittype = APPLE;
            fruitnum = rnd(3) + 4;
            break;
        case 5:
            fruittype = PEAR;
            fruitnum = rnd(3) + 4;
            break;
        case 6:
            fruittype = ORANGE;
            fruitnum = rnd(3) + 4;
            break;
        case 7:
            fruittype = MELON;
            fruitnum = rnd(2);
            break;
        default:
            break;
        }

        otmp = mksobj(fruittype, FALSE, FALSE, FALSE);
        if (otmp)
        {
            play_sfx_sound(SFX_ITEM_APPEARS);
            otmp->quan = fruitnum;
            otmp->owt = weight(otmp);
            (void)hold_another_object(otmp, "You drop %s!",
                doname(otmp), fruitnum == 1 ? "A delicious fruit appears out of nowhere!" : "Delicious fruits appear out of nowhere!", TRUE);
        }
        break;
    }
    case SPE_CREATE_WATER:
    {
        known = TRUE;
        otmp = mksobj(POT_WATER, FALSE, FALSE, FALSE);
        if (otmp)
        {
            play_sfx_sound(SFX_ITEM_APPEARS);
            (void)hold_another_object(otmp, "You drop %s!",
                doname(otmp), "A potion appears out of thin air!", TRUE);
        }
        break;
    }
    case SPE_ARMAGEDDON:
        known = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "chant an invocation:");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Vas Kal An Mani...");
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "The air begins to take an odd dull color.");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "...In Corp Hur Tym!");
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "Suddenly an eerie silence fills the air!");
        armageddon();
        break;
    case SPE_WISH:
        known = TRUE;
        makewish(FALSE, TRUE);
        break;
    case SPE_TIME_STOP:
        known = TRUE;
        timestop(duration, max_duration);
        break;
    case SPE_ANIMATE_AIR:
        known = TRUE;
        if (Is_waterlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_AIR_ELEMENTAL, "The air around you starts to swirl and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);

        break;
    case SPE_ANIMATE_EARTH:
        known = TRUE;
        if (Is_waterlevel(&u.uz) || Is_airlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_EARTH_ELEMENTAL, "The earth near you starts to swirl and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_ANIMATE_FIRE:
        known = TRUE;
        if (Is_waterlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_FIRE_ELEMENTAL, "A flickering flame appears out of thin air and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH); 
        break;
    case SPE_ANIMATE_WATER:
        known = TRUE;
        if (Is_firelevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_WATER_ELEMENTAL, "Water condensates from thin air and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);

        break;
    case SPE_GREATER_ANIMATE_AIR:
        known = TRUE;
        if (Is_waterlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_ELDER_AIR_ELEMENTAL, "The air around you starts to swirl and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_GREATER_ANIMATE_EARTH:
        known = TRUE;
        if (Is_waterlevel(&u.uz) || Is_airlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_ELDER_EARTH_ELEMENTAL, "The earth near you starts to swirl and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_GREATER_ANIMATE_FIRE:
        known = TRUE;
        if (Is_waterlevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_ELDER_FIRE_ELEMENTAL, "A flickering flame appears out of thin air and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_GREATER_ANIMATE_WATER:
        known = TRUE;
        if (Is_firelevel(&u.uz))
            pline("Unfortunately, nothing happens.");
        else
            (void)summoncreature(obj->otyp, PM_ELDER_WATER_ELEMENTAL, "Water condensates from thin air and forms into %s.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_SUMMON_DRAGON:
        mtmp = summoncreature(obj->otyp, PM_GRAY_DRAGON + rn2(PM_YELLOW_DRAGON - PM_GRAY_DRAGON + 1), "%s appears in a puff of smoke.", MM_SUMMON_IN_SMOKE_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_SUMMON_ANCIENT_DRAGON:
        mtmp = summoncreature(obj->otyp, PM_ANCIENT_GRAY_DRAGON + rn2(PM_ANCIENT_YELLOW_DRAGON - PM_ANCIENT_GRAY_DRAGON + 1), "%s appears in a puff of smoke.", MM_SUMMON_IN_SMOKE_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_CREATE_GOLD_GOLEM:
    case SPE_CREATE_GLASS_GOLEM:
    case SPE_CREATE_GEMSTONE_GOLEM:
    case SPE_CREATE_SILVER_GOLEM:
    case SPE_CREATE_CLAY_GOLEM:
    case SPE_CREATE_STONE_GOLEM:
    case SPE_CREATE_IRON_GOLEM:
    case SPE_CREATE_WOOD_GOLEM:
    case SPE_CREATE_PAPER_GOLEM:
        switch (obj->otyp)
        {
        case SPE_CREATE_GOLD_GOLEM:
            monstid = PM_GOLD_GOLEM;
            break;
        case SPE_CREATE_GLASS_GOLEM:
            monstid = PM_GLASS_GOLEM;
            break;
        case SPE_CREATE_GEMSTONE_GOLEM:
            monstid = PM_GEMSTONE_GOLEM;
            break;
        case SPE_CREATE_SILVER_GOLEM:
            monstid = PM_SILVER_GOLEM;
            break;
        case SPE_CREATE_CLAY_GOLEM:
            monstid = PM_CLAY_GOLEM;
            break;
        case SPE_CREATE_STONE_GOLEM:
            monstid = PM_STONE_GOLEM;
            break;
        case SPE_CREATE_IRON_GOLEM:
            monstid = PM_IRON_GOLEM;
            break;
        case SPE_CREATE_WOOD_GOLEM:
            monstid = PM_WOOD_GOLEM;
            break;
        case SPE_CREATE_PAPER_GOLEM:
            monstid = PM_PAPER_GOLEM;
            break;
        default:
            monstid = PM_STRAW_GOLEM;
            break;
        }
        (void)summoncreature(obj->otyp, monstid, "%s forms before you.", MM_SUMMON_IN_SMOKE_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_SUMMON_DEMON:
        known = TRUE;
        summondemon(obj->otyp);
        break;
    case SPE_CALL_DEMOGORGON:
        known = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "chant an invocation:");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Lord of the Abyss, Prince of Demons,");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "I call to thee, and I pledge myself to thee!");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "By the deluge of this blood sacrifice,");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Come forth and walk this plane once more!");
        summondemogorgon(obj->otyp);
        break;
    case SPE_FAITHFUL_HOUND:
        mtmp = summoncreature(obj->otyp, PM_LARGE_DOG, "%s appears out of nowhere.", MM_SUMMON_IN_SMOKE_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CALL_HIERARCH_MODRON:
        (void)summoncreature(obj->otyp, (rn2(100) < (u.ulevel - 1) * 1) ? PM_MODRON_TERTIAN : (rn2(100) < (u.ulevel - 1) * 5) ? PM_MODRON_QUARTON : PM_MODRON_QUINTON, "%s appears in a cloud of smoke.", MM_SUMMON_IN_SMOKE_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
        break;
    case SPE_STICK_TO_SNAKE:
        mtmp = summoncreature(obj->otyp, PM_SNAKE, "You throw the stick you prepared in the front of you. It turns into %s!", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_STICK_TO_COBRA:
        mtmp = summoncreature(obj->otyp, PM_COBRA, "You throw the stick you prepared in the front of you. It turns into %s!", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_STICK_TO_PYTHON:
        mtmp = summoncreature(obj->otyp, PM_PYTHON, "You throw the stick you prepared in the front of you. It turns into %s!", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_STICK_TO_BOA:
        mtmp = summoncreature(obj->otyp, PM_BOA_CONSTRICTOR, "You throw the stick you prepared in the front of you. It turns into %s!", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_STICK_TO_GIANT_ANACONDA:
        mtmp = summoncreature(obj->otyp, PM_GIANT_ANACONDA, "You throw the stick you prepared in the front of you. It turns into %s!", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_CELESTIAL_DOVE:
        mtmp = summoncreature(obj->otyp, PM_CELESTIAL_DOVE, "%s descends from the heavens.", MM_LAWFUL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_CELESTIAL_EAGLE:
        mtmp = summoncreature(obj->otyp, PM_CELESTIAL_EAGLE, "%s descends from the heavens.", MM_LAWFUL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_PHOENIX:
        mtmp = summoncreature(obj->otyp, PM_PHOENIX, "%s descends from the heavens.", MM_LAWFUL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_GOLD_DRAGON:
        mtmp = summoncreature(obj->otyp, PM_GOLD_DRAGON, "%s descends from the heavens.", MM_LAWFUL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_ANCIENT_GOLD_DRAGON:
        mtmp = summoncreature(obj->otyp, PM_ANCIENT_GOLD_DRAGON, "%s descends from the heavens.", MM_LAWFUL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CALL_BAHAMUT:
        known = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "chant an invocation:");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "O Platinum Dragon, King of Good Dragons,");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "I call to thee, and I pledge myself to thee!");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "By this meagre offering, please hear this call!");
        summonbahamut(obj->otyp);
        break;
    case SPE_SUMMON_TREANT:
        mtmp = summoncreature(obj->otyp, PM_TREANT, "%s appears before you.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_ELDER_TREANT:
        mtmp = summoncreature(obj->otyp, PM_ELDER_TREANT, "%s appears before you.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_GIANT_ANT:
    case SPE_SUMMON_SOLDIER_ANT:
    case SPE_SUMMON_DIREWOLF:
    case SPE_SUMMON_BISON:
    case SPE_SUMMON_PEGASUS:
    case SPE_SUMMON_ROC:
    case SPE_SUMMON_GRIZZLY_BEAR:
    case SPE_SUMMON_OWLBEAR:
    case SPE_SUMMON_OWLBEAR_PATRIARCH:
    case SPE_SUMMON_COCKATRICE:
    case SPE_SUMMON_GIANT_COCKATRICE:
    case SPE_SUMMON_GARGANTUAN_COCKATRICE:
    case SPE_SUMMON_GIANT_SPIDER:
    case SPE_SUMMON_PHASE_SPIDER:
    case SPE_SUMMON_PURPLE_WORM:
    case SPE_SUMMON_GARGANTUAN_BEETLE:
    case SPE_SUMMON_RAVEN:
    case SPE_SUMMON_WINTER_WOLF:
        mtmp = summoncreature(obj->otyp, get_summon_monster_type(obj->otyp), "%s appears before you.", MM_NEUTRAL_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_GUARDIAN_ANGEL:
        You_ex(ATR_NONE, CLR_MSG_SPELL, "recite an ancient prayer to %s.", u_gname());
        //gain_guardian_angel(TRUE);
        mtmp = summoncreature(obj->otyp, PM_ANGEL, "%s descends from the heavens.", MM_EMIN_COALIGNED | MM_LAWFUL_SUMMON_ANIMATION,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_SUMMON_ARCHON:
        mtmp = summoncreature(obj->otyp, PM_ARCHON, "%s descends from the heavens.", MM_EMIN_COALIGNED | MM_LAWFUL_SUMMON_ANIMATION,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_HEAVENLY_SERPENT:
        mtmp = summoncreature(obj->otyp, PM_COUATL, "%s descends from the heavens.", MM_EMIN_COALIGNED | MM_LAWFUL_SUMMON_ANIMATION, 
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_DIVINE_MOUNT:
        mtmp = summoncreature(obj->otyp, PM_KI_RIN, "%s appears before you.", MM_EMIN_COALIGNED | MM_LAWFUL_SUMMON_ANIMATION, 
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
        if (mtmp)
        {
            otmp = mksobj(SADDLE, TRUE, FALSE, FALSE);
            if (otmp)
            {
                set_obj_dknown(otmp, 1);
                set_obj_bknown(otmp, 1);
                set_obj_rknown(otmp, 1);
                set_obj_nknown(otmp, 1);
                put_saddle_on_mon(otmp, mtmp);
            }
        }
        break;
    case SPE_UNHOLY_MOUNT:
        mtmp = summoncreature(obj->otyp, PM_NIGHTMARE, "%s appears before you.", MM_EMIN_COALIGNED | MM_CHAOTIC_SUMMON_ANIMATION,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        if (mtmp)
        {
            otmp = mksobj(SADDLE, TRUE, FALSE, FALSE);
            if (otmp)
            {
                set_obj_dknown(otmp, 1);
                set_obj_bknown(otmp, 1);
                set_obj_rknown(otmp, 1);
                set_obj_nknown(otmp, 1);
                put_saddle_on_mon(otmp, mtmp);
            }
        }
        break;
    case SPE_HEAVENLY_ARMY:
        You_ex(ATR_NONE, CLR_MSG_SPELL, "recite an old prayer to %s...", u_gname());
        for (int n = d(HEAVENLY_ARMY_NUMBER_DICE, HEAVENLY_ARMY_NUMBER_DIESIZE); n > 0; n--)
        {
            int roll = rn2(3);
            switch (roll)
            {
            case 0:
                monstid = PM_KI_RIN;
                break;
            case 1:
                monstid = PM_ANGEL;
                break;
            case 2:
                monstid = PM_ARCHON;
                break;
            default:
                monstid = PM_COUATL;
                break;
            }
            mtmp = summoncreature(obj->otyp, monstid, "", MM_EMIN_COALIGNED | MM_LAWFUL_SUMMON_ANIMATION, 
                SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_PACIFIST | SUMMONCREATURE_FLAGS_FAITHFUL);
            if (mtmp)
            {
                if (monstid == PM_ARCHON)
                    archoncount++;
                else if (monstid == PM_ANGEL)
                    angelcount++;
                else
                    aleaxcount++;
            }
        }

        if (archoncount > 0 || angelcount > 0 || aleaxcount > 0)
        {
            if (archoncount == 0)
                Strcpy(archonbuf, "");
            else if (archoncount == 1)
                Strcpy(archonbuf, "an Archon");
            else
                Sprintf(archonbuf, "%d Archons", archoncount);

            if (angelcount == 0)
                Strcpy(angelbuf, "");
            else if (angelcount == 1)
                Strcpy(angelbuf, "an Angel");
            else
                Sprintf(angelbuf, "%d Angels", angelcount);

            if (aleaxcount == 0)
                Strcpy(aleaxbuf, "");
            else if (aleaxcount == 1)
                Strcpy(aleaxbuf, "an Aleax");
            else
                Sprintf(aleaxbuf, "%d Aleaxes", aleaxcount);

            if (archoncount == 1)
                *archonbuf = highc(*archonbuf);
            else if (archoncount == 0 && angelcount == 1)
                *angelbuf = highc(*angelbuf);
            else if (archoncount == 0 && angelcount == 0 && aleaxcount == 1)
                *aleaxbuf = highc(*aleaxbuf);

            if (archoncount > 0 && angelcount > 0 && aleaxcount > 0)
            {
                Sprintf(buf, "%s, %s, and %s", archonbuf, angelbuf, aleaxbuf);
            }
            else if(archoncount > 0 && angelcount > 0) // No Aleax
            {
                Sprintf(buf, "%s and %s", archonbuf, angelbuf);
            }
            else if (archoncount > 0 && aleaxcount > 0) // No Angels
            {
                Sprintf(buf, "%s and %s", archonbuf, aleaxbuf);
            }
            else if (angelcount > 0 && aleaxcount > 0) // No Archon
            {
                Sprintf(buf, "%s and %s", angelbuf, aleaxbuf);
            }
            else if (archoncount > 0) // Only Archon
            {
                Sprintf(buf, "%s", archonbuf);
            }
            else if (angelcount > 0) // Only Angel
            {
                Sprintf(buf, "%s", angelbuf);
            }
            else if (aleaxcount > 0) // No Aleax
            {
                Sprintf(buf, "%s", aleaxbuf);
            }
            if (aleaxcount + angelcount + archoncount == 1)
            {
                pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s descends from the heavens.", buf);
            }
            else
            {
                pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s descend from the heavens!", buf);
            }
        }

        break;
    case SPE_GREAT_YENDORIAN_SUMMONING: 
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "successfully cast Great Yendorian Summoning.");
        int monstcount = 0;
        int vismonstcount = 0;
        struct monst* lastseenmon = (struct monst*)0;

        for (int n = d(GREAT_YENDORIAN_SUMMONING_NUMBER_DICE, GREAT_YENDORIAN_SUMMONING_NUMBER_DIESIZE); n > 0; n--)
        {
            monstid = pick_nasty(u.ulevel, MONRNDTYPE_TAME);
            mtmp = summoncreature(obj->otyp, monstid, "", MM_SUMMON_NASTY_ANIMATION, 
                SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_BLOODLUST);
            if (mtmp)
            {
                monstcount++;
                if (canseemon(mtmp))
                {
                    lastseenmon = mtmp;
                    vismonstcount++;
                }
            }
        }
        if (monstcount == 0)
            pline("However, nothing happens.");
        else if (vismonstcount == 0)
            pline("However, nothing seems to happen.");
        else if (vismonstcount == 1) {
            if (lastseenmon)
                pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s appears in a cloud of smoke!", Amonnam(lastseenmon));
        }
        else
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Monsters appear in a cloud of smoke!");

        break;
    }
    case SPE_CREATE_SKELETON:
        mtmp = summoncreature(obj->otyp, PM_SKELETON, "%s rises before you and is ready to serve you.", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CREATE_SKELETON_WARRIOR:
        mtmp = summoncreature(obj->otyp, PM_SKELETON_WARRIOR, "%s rises before you and is ready to serve you.", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CREATE_SKELETON_LORD:
        mtmp = summoncreature(obj->otyp, PM_SKELETON_LORD, "%s rises before you.", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CREATE_SKELETON_KING:
        mtmp = summoncreature(obj->otyp, PM_SKELETON_KING, "%s rises before you.", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CREATE_GIANT_SKELETON:
        mtmp = summoncreature(obj->otyp, PM_GIANT_SKELETON, "%s rises before you and is ready to serve you.", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
            SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH | SUMMONCREATURE_FLAGS_FAITHFUL);
        break;
    case SPE_CALL_GHOUL:
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "call out for nearby ghouls in the dungeon.");
        int monstcount = 0;
        int vismonstcount = 0;
        struct monst* lastseenmon = (struct monst*)0;

        for (int n = d(CALL_GHOUL_NUMBER_DICE, CALL_GHOUL_NUMBER_DIESIZE); n > 0; n--)
        {
            monstid = PM_GHOUL;
            mtmp = summoncreature(obj->otyp, monstid, "", MM_UNDEAD_SUMMON_ANIMATION | MM_NO_MONSTER_INVENTORY,
                SUMMONCREATURE_FLAGS_CAPITALIZE | SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED | SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
            if (mtmp)
            {
                monstcount++;
                if (canseemon(mtmp))
                {
                    lastseenmon = mtmp;
                    vismonstcount++;
                }
            }
        }
        if (monstcount == 0)
            pline("However, nothing happens.");
        else if (vismonstcount == 0)
            pline("However, nothing seems to happen.");
        else if (vismonstcount == 1)
        {
            if (lastseenmon)
                pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s crawls out of nowhere!", Amonnam(lastseenmon));
        }
        else if (vismonstcount == 2)
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Two ghouls crawl out of nowhere!");
        else
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Several ghouls crawl out of nowhere!");


        break;
    }
    case SPE_MASS_RAISE_ZOMBIE:
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "successfully cast the voodoo animation spell.");
        int zombietype;
        int monstcount = 0;
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        struct obj* sobj;
        sobj = fobj;

        while(sobj)
        {
            zombietype = NON_PM;
            if ((radius < 0 || dist2(u.ux, u.uy, sobj->ox, sobj->oy) <= radius * (radius + 1)) //+1 to make a bit larger and square-like
                && cansee(sobj->ox, sobj->oy)
                && !IS_STWALL(levl[sobj->ox][sobj->oy].typ))
            {
                if (sobj->otyp == CORPSE && sobj->corpsenm > NON_PM)
                {
                    zombietype = mon_to_zombie(sobj->corpsenm);
                    if (zombietype > NON_PM)
                    {
                        if (animate_corpse(sobj, zombietype))
                        {
                            monstcount++;
                            sobj = fobj; //The corpse got deleted, so move to beginning
                            continue;
                        }
                    }
                }
            }
            sobj = sobj->nobj;
        }
        if (monstcount == 0)
            pline("However, nothing happens.");
        break;
    }
    case SPE_MASS_RAISE_MUMMY:
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "successfully performed the embalming magic.");
        int zombietype;
        int monstcount = 0;
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        struct obj* sobj;
        sobj = fobj;

        while (sobj)
        {
            zombietype = -1;
            if ((radius < 0 || dist2(u.ux, u.uy, sobj->ox, sobj->oy) <= radius * (radius + 1)) //+1 to make a bit larger and square-like
                && cansee(sobj->ox, sobj->oy)
                && !IS_STWALL(levl[sobj->ox][sobj->oy].typ))
            {
                if (sobj->otyp == CORPSE && sobj->corpsenm > NON_PM)
                {
                    zombietype = mon_to_mummy(sobj->corpsenm);
                    if (zombietype > NON_PM)
                    {
                        if (animate_corpse(sobj, zombietype))
                        {
                            monstcount++;
                            sobj = fobj; //The corpse got deleted, so move to beginning
                            continue;
                        }
                    }
                }
            }
            sobj = sobj->nobj;
        }
        if(monstcount == 0)
            pline("However, nothing happens.");

        break;
    }
    case SPE_MASS_RAISE_DRACOLICH:
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "successfully performed the necromantic magic.");
        int zombietype;
        int monstcount = 0;
        int hatchlingcount = 0;
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        struct obj* corpse;
        corpse = fobj;

        while (corpse)
        {
            zombietype = -1;
            if ((radius < 0 || dist2(u.ux, u.uy, corpse->ox, corpse->oy) <= radius * (radius + 1)) //+1 to make a bit larger and square-like
                && cansee(corpse->ox, corpse->oy)
                && !IS_STWALL(levl[corpse->ox][corpse->oy].typ))
            {
                if (corpse->otyp == CORPSE && corpse->corpsenm >= LOW_PM)
                {
                    if ((corpse->corpsenm >= PM_GRAY_DRAGON && corpse->corpsenm <= PM_ANCIENT_YELLOW_DRAGON)
                        || corpse->corpsenm == PM_GOLD_DRAGON || corpse->corpsenm == PM_ANCIENT_GOLD_DRAGON
                        || corpse->corpsenm == PM_BAHAMUT || corpse->corpsenm == PM_TIAMAT
                        )
                    {
                        if ((mons[corpse->corpsenm].geno & G_UNIQ) || (corpse->corpsenm >= PM_ANCIENT_GRAY_DRAGON && corpse->corpsenm <= PM_ANCIENT_YELLOW_DRAGON) || corpse->corpsenm == PM_ANCIENT_GOLD_DRAGON)
                            zombietype = PM_ELDER_DRACOLICH;
                        else
                            zombietype = PM_DRACOLICH;

                        if (animate_corpse(corpse, zombietype))
                        {
                            monstcount++;
                            corpse = fobj; //The corpse got deleted, so move to the beginning
                            continue;
                        }
                    }
                    else if (corpse->corpsenm >= PM_GRAY_DRAGON_HATCHLING && corpse->corpsenm <= PM_YELLOW_DRAGON_HATCHLING)
                    {
                        hatchlingcount++;
                        pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s twitches for a moment, but nothing else happens.", The(cxname(corpse)));
                    }
                }
            }
            corpse = corpse->nobj;
        }

        if (monstcount == 0)
        {
            if(hatchlingcount == 0)
                pline("However, nothing happens.");
            else
                You_feel_ex(ATR_NONE, CLR_MSG_HINT, "the corpse%s might not be sufficiently large for the spell.", hatchlingcount > 1 ? "s" : "");
        }
        break;
    }    
    case SPE_SPHERE_OF_ANNIHILATION:
    {
        You_ex(ATR_NONE, CLR_MSG_SPELL, "chant an invocation:");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Thou who art darker than the blackest pitch, deeper than the deepest night.");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "I call upon thee, and swear myself to thee.");
        verbalize_ex(ATR_NONE, CLR_MSG_GOD, "Let the fools who stand before me be destroyed by the power you and I possess!");
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "Air begins to shine with strange golden color...");
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "Suddenly immense power blasts all around you!");

        int radius = (int)objects[obj->otyp].oc_spell_radius;

        boolean showmon = FALSE;
        for (int i = 0; i < 10; i++)
        {
            for (int x = u.ux - radius; x <= u.ux + radius; x++)
            {
                for (int y = u.uy - radius; y <= u.uy + radius; y++)
                {
                    if (isok(x, y))
                    {
                        if (i < 9)
                        {
                            if (cansee(x, y)) { /* Don't see anything if can't see the location */
                                if (showmon)
                                    newsym(x, y); /* restore the old information */
                                else
                                    show_glyph(x, y, cmap_to_glyph(S_unexplored));
                            }
                        }
                        else
                            newsym(x, y); /* restore the old information */
                    }
                }
            }
            flush_screen(1); /* make sure the glyph shows up */
            adjusted_delay_output();
            adjusted_delay_output();
            showmon = !showmon;
        }

        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (radius <= 0 || dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if (is_peaceful(mon))
                    setmangry(mon, FALSE);

                /* No other saving throw */
                //boolean magic_resistance_success = check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, origmonst,  u.ulevel, 0, 0, NOTELL);

                if (resists_disint(mon))
                {
                    if (canspotmon(mon))
                    {
                        play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
                        m_shieldeff(mon);
                        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
                    }
                }
                else if (!DEADMONSTER(mon) && mon != u.usteed)
                {
                    maybe_disintegrate_mon(mon, 1, "sphere of annihilation");
                }
            }
        }

        break;
    }
    case SPE_CIRCLE_OF_SUNLIGHT:
    case SPE_CIRCLE_OF_RADIANCE:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        play_explosion_animation_at(u.ux, u.uy, EXPL_CIRCLE_OF_RADIANCE);
        play_sfx_sound(SFX_CIRCLE_OF_RADIANCE);
        explosion_wait_until_action();
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                int dmg = get_spell_damage(obj->otyp, 0, &youmonst, mon);
                if (is_undead(mon->data) || is_demon(mon->data) || is_were(mon->data) || is_vampshifter(mon) || hates_light(mon->data))
                {
                    if (is_peaceful(mon))
                        setmangry(mon, FALSE);

                    if (!DEADMONSTER(mon) && mon != u.usteed)
                    {
                        (void)check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, &youmonst, TRUE, dmg, AD_CLRC, canspotmon(mon) ? TELL : NOTELL);
                    }
                }
            }
        }
        explosion_wait_until_end();
        break;
    }
    case SPE_CIRCLE_OF_FIRE:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        play_explosion_animation_at(u.ux, u.uy, EXPL_CIRCLE_OF_FIRE);
        play_sfx_sound(SFX_CIRCLE_OF_FIRE);
        explosion_wait_until_action();
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if (is_peaceful(mon))
                    setmangry(mon, FALSE);

                int dmg = get_spell_damage(obj->otyp, 0, &youmonst, mon);
                mburn_away_slime(mon, canseemon(mon));
                if (is_mon_immune_to_fire(mon))
                {
                    if (canspotmon(mon))
                    {
                        play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
                        m_shieldeff(mon);
                        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
                    }
                }
                else if (!DEADMONSTER(mon) && mon != u.usteed)
                {
                    (void)check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, &youmonst, TRUE, dmg, AD_FIRE, canspotmon(mon) ? TELL : NOTELL);
                }
            }
        }
        explosion_wait_until_end();
        break;
    }
    case SPE_CIRCLE_OF_FROST:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        play_explosion_animation_at(u.ux, u.uy, EXPL_CIRCLE_OF_FROST);
        play_sfx_sound(SFX_CIRCLE_OF_FROST);
        explosion_wait_until_action();
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if (is_peaceful(mon))
                    setmangry(mon, FALSE);

                int dmg = get_spell_damage(obj->otyp, 0, &youmonst, mon);
                if (is_mon_immune_to_cold(mon))
                {
                    if (canspotmon(mon))
                    {
                        play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
                        m_shieldeff(mon);
                        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
                    }
                }
                else if (!DEADMONSTER(mon) && mon != u.usteed)
                {
                    (void)check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, &youmonst, TRUE, dmg, AD_COLD, canspotmon(mon) ? TELL : NOTELL);
                }
            }
        }
        explosion_wait_until_end();
        break;
    }
    case SPE_CIRCLE_OF_LIGHTNING:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        play_explosion_animation_at(u.ux, u.uy, EXPL_CIRCLE_OF_LIGHTNING);
        play_sfx_sound(SFX_CIRCLE_OF_LIGHTNING);
        explosion_wait_until_action();
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if (is_peaceful(mon))
                    setmangry(mon, FALSE);

                int dmg = get_spell_damage(obj->otyp, 0, &youmonst, mon);
                if (is_mon_immune_to_elec(mon))
                {
                    if (canspotmon(mon))
                    {
                        play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
                        m_shieldeff(mon);
                        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
                    }
                }
                else if (!DEADMONSTER(mon) && mon != u.usteed)
                {
                    (void)check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, &youmonst, TRUE, dmg, AD_ELEC, canspotmon(mon) ? TELL : NOTELL);
                }
            }
        }
        explosion_wait_until_end();
        break;
    }    
    case SPE_CIRCLE_OF_MAGIC:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        play_explosion_animation_at(u.ux, u.uy, EXPL_CIRCLE_OF_MAGIC);
        play_sfx_sound(SFX_CIRCLE_OF_MAGIC);
        explosion_wait_until_action();
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if(is_peaceful(mon))
                    setmangry(mon, FALSE);

                int dmg = get_spell_damage(obj->otyp, 0, &youmonst, mon);
                if (resists_magic(mon))
                {
                    if (canspotmon(mon))
                    {
                        play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
                        m_shieldeff(mon);
                        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
                    }
                }
                else if (!DEADMONSTER(mon) && mon != u.usteed)
                {
                    (void)check_magic_resistance_and_inflict_damage(mon, (struct obj*)0, &youmonst, FALSE, dmg, AD_MAGM, canspotmon(mon) ? TELL : NOTELL);
                }
            }
        }
        explosion_wait_until_end();
        break;
    }
    case SPE_CIRCLE_OF_TELEPORTATION:
    {
        int radius = (int)objects[obj->otyp].oc_spell_radius;
        for (struct monst* mon = fmon; mon; mon = mon->nmon)
        {
            if (dist2(u.ux, u.uy, mon->mx, mon->my) <= radius * (radius + 1))
            {
                if (!DEADMONSTER(mon) && mon != u.usteed && mon != &youmonst)
                {
                    (void)u_teleport_mon(mon, TRUE);

                    if (is_peaceful(mon))
                        setmangry(mon, FALSE);
                }
            }
        }

        break;
    }
    case SPE_DETECT_UNSEEN:
    {
        int msg = Invisib && !Blind;
        incr_itimeout_limited(&HSee_invisible, duration, max_duration);
        set_mimic_blocking(); /* do special mimic handling */
        see_monsters();       /* see invisible monsters */
        newsym(u.ux, u.uy);   /* see yourself! */
        if (msg && !Blind) {  /* Blind possible if polymorphed */
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "can see through yourself, but you are visible!");
        }
    }
    /* FALLTHRU */
    case WAN_SECRET_DOOR_DETECTION:
        if (!findit())
            return;
        if (!Blind)
            known = TRUE;
        break;
    case WAN_TRAP_DETECTION:
        if (is_levflag_nommap(&level.flags))
        {
            Your_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s spins as %s blocks the magic!", body_part(HEAD),
                something);
            play_sfx_sound(SFX_ACQUIRE_CONFUSION);
            make_confused(itimeout_incr(HConfusion, rnd(30)), FALSE);
            break;
        }
        if (trap_detect(obj))
        {
            if (objects[WAN_TRAP_DETECTION].oc_name_known)
                play_simple_object_sound(obj, OBJECT_SOUND_TYPE_GENERAL_EFFECT2);
            return; /* nothing detected */
        }
        You_ex(ATR_NONE, CLR_MSG_SPELL, "become aware of the location of nearby traps!");
        known = TRUE;
        break;
    case WAN_ORE_DETECTION:
        if (object_detect(obj, GEM_CLASS))
        {
            if (objects[WAN_ORE_DETECTION].oc_name_known)
                play_simple_object_sound(obj, OBJECT_SOUND_TYPE_GENERAL_EFFECT2);
            return; /* nothing detected */
        }
        known = TRUE;
        break;
    case WAN_TOWN_PORTAL:
    {
        int number = is_obj_cursed(obj) ? 4 : is_obj_blessed(obj) ? 2 : 3;
        boolean hostilemonfound = FALSE;
        struct monst* hostilemon;
        for (hostilemon = fmon; hostilemon; hostilemon = hostilemon->nmon)
        {
            if (!is_peaceful(hostilemon) && couldsee(hostilemon->mx, hostilemon->my) && distu(hostilemon->mx, hostilemon->my) < number * number)
            {
                hostilemonfound = TRUE;
                break;
            }
        }
        if (hostilemonfound 
            || (context.last_turn_when_took_damage > 0 && moves >= context.last_turn_when_took_damage && moves <= context.last_turn_when_took_damage + number)
            || (is_obj_cursed(obj) && !rn2(3)))
        {
            pline_ex(ATR_NONE, CLR_MSG_WARNING, "The wand sparkles for a while, but nothing else happens.");
            break;
        }

        if (is_uhave_amulet())
        {
            /* Amulet of Yendor prevents any town portal */
            play_sfx_sound(SFX_MYSTERIOUS_FORCE_PREVENTS);
            pline_ex(ATR_NONE, CLR_MSG_WARNING, "A mysterious force prevents you from teleporting!");
            break;
        }

#define NUM_WAYPOINTS 4
        d_level* waypointlist[NUM_WAYPOINTS] = { &minetown_level, &sokoend_level, &stronghold_level, &orcus_level };

        boolean onwaypointlevel = FALSE;
        int wpidx;
        for (wpidx = 0; wpidx < NUM_WAYPOINTS; wpidx++)
        {
            if (on_level(&u.uz, waypointlist[wpidx]))
            {
                onwaypointlevel = TRUE;
                break;
            }
        }

        int wpcnt = 0;
        d_level* last_wp = 0;
        for (wpidx = 0; wpidx < NUM_WAYPOINTS; wpidx++)
        {
            mapseen* wpmapseen = find_mapseen(waypointlist[wpidx]);
            if (wpidx == 0 || wpmapseen != 0)
            {
                wpcnt++;
                if (wpmapseen != 0)
                    last_wp = waypointlist[wpidx];
            }
        }

        if (onwaypointlevel)
        {
            int wpcnt_others = wpcnt - 1;

            if (wpcnt_others == 0)
            {
                if (context.town_portal_return_level_set && !(is_obj_cursed(obj) && !rn2(3)))
                {
                    level_tele(0, 2, context.town_portal_return_level, context.town_portal_return_flags);
                }
                else
                {
                    level_tele(0, 0, zerodlevel, 0);
                }
            }
            else
            {
                winid menuwin;
                menu_item* selected = (menu_item*)0;
                int n = 0;

                menuwin = create_nhwindow(NHW_MENU);
                start_menu_style(menuwin, GHMENU_STYLE_CHOOSE_SIMPLE);
                anything any = zeroany;

                for (wpidx = 0; wpidx < NUM_WAYPOINTS; wpidx++)
                {
                    if ((wpidx == 0 || find_mapseen(waypointlist[wpidx]) != 0) && !on_level(&u.uz, waypointlist[wpidx]))
                    {
                        any = zeroany;
                        any.a_int = wpidx + 1;
                        char wpbuf[BUFSZ] = "";
                        s_level* slev = Is_special(waypointlist[wpidx]);
                        if (slev)
                        {
                            const char* dname = dungeons[waypointlist[wpidx]->dnum].dname;
                            if (dname && !strncmp(dname, "The ", 4))
                                dname += 4;
                            if (dname)
                                Sprintf(wpbuf, "%s - %s", dname, slev->name);
                            else
                                Sprintf(wpbuf, "%s", slev->name);
                            add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                                wpbuf, MENU_UNSELECTED);
                        }
                    }
                }

                any = zeroany;
                any.a_int = NUM_WAYPOINTS + 1;
                add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                    "Last town portal level", MENU_UNSELECTED);

                end_menu(menuwin, "Pick a level to teleport to");
                n = select_menu(menuwin, PICK_ONE, &selected);
                if (n > 0)
                {
                    int selidx = selected->item.a_int;
                    if (selidx > 0 && selidx <= NUM_WAYPOINTS)
                        level_tele(0, 2, *waypointlist[selidx - 1], 0);
                    else if (selidx > NUM_WAYPOINTS)
                    {
                        if (context.town_portal_return_level_set && !(is_obj_cursed(obj) && !rn2(3)))
                        {
                            level_tele(0, 2, context.town_portal_return_level, context.town_portal_return_flags);
                        }
                        else
                        {
                            level_tele(0, 0, zerodlevel, 0);
                        }
                    }
                    free((genericptr_t)selected);
                }
                else
                {
                    pline_ex(ATR_NONE, CLR_MSG_WARNING, "The wand sparkles for a while, but nothing else happens.");
                }

                destroy_nhwindow(menuwin);
            }
        }
        else
        {
            if(is_obj_cursed(obj) && !rn2(3))
            {
                level_tele(0, 0, zerodlevel, 0);
            }
            else
            {
                context.town_portal_return_level = u.uz;
                context.town_portal_return_level_set = TRUE;
                context.town_portal_return_flags = In_W_tower(u.ux, u.uy, &u.uz);

                if (wpcnt <= 1)
                {
                    level_tele(0, 2, last_wp ? *last_wp : minetown_level, 0);
                }
                else
                {
                    winid menuwin;
                    menu_item* selected = (menu_item*)0;
                    int n = 0;

                    menuwin = create_nhwindow(NHW_MENU);
                    start_menu_style(menuwin, GHMENU_STYLE_CHOOSE_SIMPLE);
                    anything any = zeroany;

                    for (wpidx = 0; wpidx < NUM_WAYPOINTS; wpidx++)
                    {
                        if (wpidx == 0 || find_mapseen(waypointlist[wpidx]) != 0)
                        {
                            any = zeroany;
                            any.a_int = wpidx + 1;
                            char wpbuf[BUFSZ] = "";
                            s_level* slev = Is_special(waypointlist[wpidx]);
                            if (slev)
                            {
                                const char* dname = dungeons[waypointlist[wpidx]->dnum].dname;
                                if (dname && !strncmp(dname, "The ", 4))
                                    dname += 4;
                                if(dname)
                                    Sprintf(wpbuf, "%s - %s", dname, slev->name);
                                else
                                    Sprintf(wpbuf, "%s", slev->name);

                                add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                                    wpbuf, MENU_UNSELECTED);
                            }
                        }
                    }

                    end_menu(menuwin, "Pick a waypoint to teleport to");
                    n = select_menu(menuwin, PICK_ONE, &selected);
                    if (n > 0)
                    {
                        int selidx = selected->item.a_int;
                        if(selidx > 0)
                            level_tele(0, 2, *waypointlist[selidx - 1], 0);
                        free((genericptr_t)selected);
                    }
                    else
                    {
                        pline_ex(ATR_NONE, CLR_MSG_WARNING, "The wand sparkles for a while, but nothing else happens.");
                    }

                    destroy_nhwindow(menuwin);
                }
                makeknown(obj->otyp);
            }
        }
        break;
    }
    case WAN_CREATE_MONSTER:
        known = create_critters(rn2(23) ? 1 : rn1(7, 2),
                                (struct permonst *) 0, TRUE);
        break;
    case WAN_WISHING:
        known = TRUE;
        if (Luck + rn2(5) < 0) {
            pline("Unfortunately, nothing happens.");
            break;
        }
        makewish(FALSE, TRUE);
        break;
    case WAN_IDENTIFY:
        if (invent)
        {
            if(!objects[obj->otyp].oc_name_known)
                pline("This is a wand of identify.");

            known = TRUE;
            (void)identify_pack(1, FALSE);
            update_inventory();
        }
        else
        {
            pline("Nothing seems to happens.");
        }
        break;
    case SPE_TELEPORT_SELF:
        tele();
        break;
    case SPE_CONTROLLED_TELEPORT:
        controlled_teleportation();
        break;
    case SPE_LEVEL_TELEPORT:
        level_tele(2, FALSE, zerodlevel, 0);
        break;
    case SPE_CONTROLLED_LEVEL_TELEPORT:
        level_tele(2, TRUE, zerodlevel, 0);
        break;
    case SPE_PORTAL:
        create_portal();
        break;
    case SPE_ENLIGHTENMENT:
    case WAN_ENLIGHTENMENT:
        known = TRUE;
        You_feel("self-knowledgeable...");
        display_nhwindow(WIN_MESSAGE, FALSE);
        enlightenment(MAGICENLIGHTENMENT, ENL_GAMEINPROGRESS);
        pline_The("feeling subsides.");
        exercise(A_WIS, TRUE);
        break;
    case SPE_COMMUNE:
        known = TRUE;
        You_ex(ATR_NONE, CLR_MSG_SPELL, "commune with %s...", u_gname());
        display_nhwindow(WIN_MESSAGE, FALSE);

        if (can_pray(FALSE))
            You_feel("that you can safely pray.");
        else
        {
            You_feel("that you cannot safely pray.");

            if (u.ugangr)
                You("also feel that %s is %sangry with you.", u_gname(), u.ugangr > 6 ? "extremely " : u.ugangr > 3 ? "very " : "");

            if (u.uprayer_timeout > 0)
            {
                You("query about your prayer conduct. The number %d appears before you.", u.uprayer_timeout / 10 + 1);

                if (u.uprayer_timeout > 300)
                    You_feel("that %s is quite tired of your constant whining.", u_gname());

                pline("It feels that %s wait %sbefore bothering %s again.",
                    u.uprayer_timeout >= 50 ? "it would be wise to" : "you must",
                    u.uprayer_timeout < 50 ? "a little longer " : u.uprayer_timeout > 200 ? "a long time " : "",
                    u_gname());
            }
        }

        You("query about your fortune.");

        if (Luck < 0)
            You("see a number of %d. You feel that it is %s unlucky number.",
                abs(Luck), abs(Luck) >= 10 ? "an extremely" : abs(Luck) >= 5 ? "a very" : "an");
        else if (Luck > 0)
            You("see a number of %d. You feel that it is %s lucky number.",
                Luck, Luck >= 10 ? "an extremely" : Luck >= 5 ? "a very" : "a");
        else
            Your("vision is neutral.");

        You("finish communing with %s.", u_gname());
        break;
    case SPE_PRAYER:
    {
        int orig_uprayer_timeout = u.uprayer_timeout;
        u.uprayer_timeout = 0;
        context.spellpray = TRUE;
        (void)dopray();
        context.spellpray = FALSE;
        u.uprayer_timeout = orig_uprayer_timeout;
        break;
    }
    case SPE_ABSOLUTION:
        You_ex(ATR_NONE, CLR_MSG_SPELL, "recite an aeon-old prayer to %s.", u_gname());
        (void)absolution_spell();
        break;
    }
    boolean obj_gone = finish_obj_tracking(trackid);

    if (known)
    {
//        if (!objects[obj->otyp].oc_name_known)
//            more_experienced(0, 10);
        /* effect was observable; discover the wand type provided
           that the wand itself has been seen */
        if (obj_gone)
            makeknown(otyp);
        else
            learnwand(obj);
    }
}

boolean
get_wand_explosion_damage(struct obj *otmp, int *dmg_n_ptr, int *dmg_d_ptr, int *expltype_ptr, short *dmg_type_ptr, boolean is_backfire)
{
    if (!otmp || !dmg_n_ptr || !dmg_d_ptr)
        return FALSE;

    if (objects[otmp->otyp].oc_charged == CHARGED_NOT_CHARGED)
    {
        *dmg_n_ptr = 0;
        *dmg_d_ptr = 0;
        return FALSE;
    }

    int adj_max_charge = max(1, get_obj_max_charge(otmp) + 1);
    int adj_charge = max(0, otmp->charges + 1);
    int dmg_n_calc = 1 + ((is_backfire ? 5 : 10) * (min(EXCEPTIONALITY_ELITE, otmp->exceptionality) + 1) * adj_charge) / adj_max_charge;
    int dmg_d_calc = 3;
    int expltype_calc = EXPL_MAGICAL;
    short dmg_type_calc = AD_MAGM;

    switch (otmp->otyp) {
    case WAN_NOTHING:
    case WAN_LOCKING:
    case WAN_OPENING:
    case WAN_ORE_DETECTION:
    case WAN_TOWN_PORTAL:
    case WAN_PROBING:
    case WAN_SECRET_DOOR_DETECTION:
    case WAN_ENLIGHTENMENT:
        if (!is_backfire)
        {
            *dmg_n_ptr = 0;
            *dmg_d_ptr = 0;
            return FALSE;
        }
        break;
    case WAN_DISJUNCTION:
    case WAN_WISHING:
        dmg_d_calc = 12;
        break;
    case WAN_IDENTIFY:
        dmg_d_calc = 8;
        break;
    case WAN_UNDEAD_TURNING:
    case WAN_TRAP_DETECTION:
        break;
    case WAN_DEATH:
    case WAN_DISINTEGRATION:
    case WAN_PETRIFICATION:
        dmg_d_calc = 10;
        break;
    case WAN_LIGHTNING:
        expltype_calc = EXPL_MAGICAL;
        dmg_type_calc = AD_ELEC;
        dmg_d_calc = 7;
        break;
    case WAN_FIRE:
        expltype_calc = EXPL_FIERY;
        dmg_type_calc = AD_FIRE;
        dmg_d_calc = 6;
        break;
    case WAN_COLD:
        expltype_calc = EXPL_FROSTY;
        dmg_type_calc = AD_COLD;
        dmg_d_calc = 8;
        break;
    case WAN_MAGIC_MISSILE:
        dmg_d_calc = 5;
        break;
    case WAN_STRIKING:
        dmg_d_calc = 4;
        break;
    case WAN_CANCELLATION:
    case WAN_POLYMORPH:
    case WAN_TELEPORTATION:
    case WAN_RESURRECTION:
        dmg_d_calc = 6;
        break;
    default:
        break;
    }

    *dmg_n_ptr = dmg_n_calc;
    *dmg_d_ptr = dmg_d_calc;
    if (expltype_ptr)
        *expltype_ptr = expltype_calc;
    if (dmg_type_ptr)
        *dmg_type_ptr = dmg_type_calc;

    return TRUE;
}

double
get_wand_skill_explosion_damage_adjustment(int skill_level)
{
    return 1.0 / (1.0 + 0.5 * max(0, skill_level - 1));
}

static void
backfire(struct obj *otmp)
{
    int dmg;

    set_obj_in_use(otmp, TRUE); /* in case losehp() is fatal */
    play_sfx_sound(SFX_EXPLOSION_MAGICAL);
    pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s suddenly explodes!", The(xname(otmp)));
    play_special_effect_at(SPECIAL_EFFECT_SMALL_FIERY_EXPLOSION, 0, u.ux, u.uy, FALSE);
    special_effect_wait_until_action(0);
    int dmg_n = 1, dmg_d = 6;
    short dmg_type = AD_MAGM;
    if (get_wand_explosion_damage(otmp, &dmg_n, &dmg_d, (int*)0, &dmg_type, TRUE) && dmg_n > 0 && dmg_d > 0)
    {
        dmg = d(dmg_n, dmg_d);
        double damage = adjust_damage(dmg, (struct monst*)0, &youmonst, dmg_type, ADFLAGS_NONE);
        double adj = get_wand_skill_explosion_damage_adjustment(P_SKILL_LEVEL(P_WAND));
        damage *= adj;
        if (damage > 0)
            losehp_core(damage, "exploding wand", KILLED_BY_AN, TRUE);
        else
            pline_ex1(ATR_NONE, CLR_MSG_WARNING, "Luckily, the explosion does not harm you.");
    }
    else
    {
        pline_ex1(ATR_NONE, CLR_MSG_WARNING, "Luckily, the explosion does not harm you.");
    }
    debugprint("backfire2: %d", otmp->otyp);
    useup(otmp);
    special_effect_wait_until_end(0);
}

static NEARDATA const char zap_syms[] = { WAND_CLASS, 0 };

/* 'z' command (or 'y' if numbed_pad==-1) */
int
dozap(void)
{
    struct obj *obj;
    if (check_capacity((char *) 0))
        return 0;
    obj = getobj(zap_syms, "zap", 0, "");
    return dozapcore(obj, (boolean*)0);
}

int
dozapquick(void)
{
    return dozapquick_core((boolean*)0);
}

int
dozapquick_core(boolean *stop_readchar_ptr)
{
    struct obj* obj;
    if (check_capacity((char*)0))
    {
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }

    if (!context.quick_zap_wand_oid)
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "Your quick zap wand is not set.");
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }
    obj = o_on_open_inventory(context.quick_zap_wand_oid);
    if (!obj)
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "Your quick zap wand is not in your inventory.");
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }
    return dozapcore(obj, stop_readchar_ptr);
}

/* return value should be zero for zapquick if direction should not be given; for normal zap, it indicates if a turn should be taken */
static int
dozapcore(struct obj *obj, boolean *stop_readchar_ptr)
{
    double damage;
    boolean taketurn = TRUE;

    if (!obj)
    {
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }

    if (obj->otyp == WAN_PROBING)
        taketurn = FALSE;

    if (obj->cooldownleft > 0)
    {
        play_sfx_sound(SFX_NOT_READY_YET);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "cannot zap %s before its cooldown has expired.", the(cxname(obj)));
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }
    else if (Cancelled)
    {
        play_sfx_sound(SFX_CANCELLATION_IN_FORCE);
        Your_ex(ATR_NONE, CLR_MSG_FAIL, "magic is not flowing properly to allow for using a wand.");
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return 0;
    }

    wish_insurance_check(obj->otyp == WAN_WISHING);
    check_unpaid(obj);

    debugprint_pos();
    /* zappable addition done by GAN 11/03/86 */
    if (!zappable(obj))
    {
        play_sfx_sound(SFX_GENERAL_OUT_OF_CHARGES);
        pline_ex1(ATR_NONE, CLR_MSG_FAIL, nothing_happens);
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;

        //Mark empty query
        if ((obj->speflags & SPEFLAGS_EMPTY_NOTICED) == 0 && obj->charges >= 0)
        {
            obj->speflags |= SPEFLAGS_EMPTY_NOTICED;
            boolean canstash = can_stash_objs();
            boolean markempty = TRUE;
            char markbuf[BUFSZ];
            char querybuf[BUFSZ];
            if (is_obj_dknown(obj) && is_obj_known(obj))
            {
                Sprintf(markbuf, "%s empty. ", Tobjnam(obj, "are"));
                markempty = FALSE;
            }
            else if (has_uoname(obj) && strstri(UONAME(obj), "empty"))
            {
                Sprintf(markbuf, "%s marked empty. ", Tobjnam(obj, "are"));
                markempty = FALSE;
            }
            else
                Sprintf(markbuf, "Mark %s empty and then ", the(cxname(obj)));

            Sprintf(querybuf, "%s%sDrop it?", markbuf, canstash ? "Stash or " : "");
            char ans = yn_function_es(YN_STYLE_GENERAL, ATR_NONE, NO_COLOR,
                markempty ? "Mark Empty" : obj->oclass == WAND_CLASS ? "Wand Empty" : "Item Empty",
                querybuf, markempty ? (!canstash ? "dmq" : "sdmq") : (!canstash ? "dq" : "sdq"), 'q',
                markempty ? (!canstash ? "Drop\nMark Only\nQuit" : "Stash\nDrop\nMark Only\nQuit") : (!canstash ? "Drop\nQuit" : "Stash\nDrop\nQuit"),
                (const char*)0);

            if (ans != 'q' && markempty && !(has_uoname(obj) && strstri(UONAME(obj), "empty")))
            {
                //Name it empty
                if (has_uoname(obj))
                {
                    char emptybuf[PL_PSIZ + 10];
                    Sprintf(emptybuf, "%s empty", UONAME(obj));
                    (void)uoname(obj, emptybuf);
                }
                else
                    (void)uoname(obj, "empty");

                if (ans == 'm')
                {
                    prinvc("Marked empty:", obj, 0L);
                    update_inventory();
                }
            }

            switch (ans)
            {
            case 'd':
                taketurn = TRUE;
                getobj_autoselect_obj = obj;
                (void)dodrop();
                getobj_autoselect_obj = (struct obj*)0;
                break;
            case 's':
                taketurn = TRUE;
                getobj_autoselect_obj = obj;
                (void)dostash();
                getobj_autoselect_obj = (struct obj*)0;
                break;
            case 'q':
            default:
                break;
            }
            return taketurn; /* obj may be gone in dostash etc. */
        }
    }
    else if (is_obj_cursed(obj) && !rn2(WAND_BACKFIRE_CHANCE))
    {
        backfire(obj); /* the wand blows up in your face! */
        exercise(A_STR, FALSE);
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
        return taketurn;
    }
    else if (!(objects[obj->otyp].oc_dir == NODIR) && !getdir((char*)0, "Zap", getdir_objname(obj)))
    {
        play_sfx_sound(SFX_WALL_GLOWS_THEN_FADES);
        if (!Blind)
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s glows and fades.", The(xname(obj)));
        /* make him pay for knowing !NODIR */
    }
    else if (!u.dx && !u.dy && !u.dz
        && !(objects[obj->otyp].oc_dir == NODIR))
    {

        play_simple_object_sound(obj, OBJECT_SOUND_TYPE_ZAP);
        
        int trackidx = add_to_obj_tracking(obj);
        if ((damage = zapyourself(obj, TRUE)) != 0)
        {
            char buf[BUFSZ];

            Sprintf(buf, "zapped %sself with a wand", uhim());
            losehp(damage, buf, NO_KILLER_PREFIX);
        }
        if (finish_obj_tracking(trackidx))
            obj = 0;
    }
    else
    {
        /*      Are we having fun yet?
         * weffects -> buzz(obj->otyp) -> zhitm (temple priest) ->
         * attack -> hitum -> known_hitum -> ghod_hitsu ->
         * buzz(AD_ELEC) -> destroy_item(WAND_CLASS) ->
         * useup -> obfree -> dealloc_obj -> free(obj)
         */
        update_u_facing(TRUE);
        play_simple_object_sound(obj, OBJECT_SOUND_TYPE_ZAP);

        current_wand = obj;
        int trackidx = add_to_obj_tracking(obj);
        weffects(obj);
        boolean wandgone = finish_obj_tracking(trackidx);
        if (wandgone)
            obj = 0, current_wand = 0;
        obj = current_wand;
        current_wand = 0;
    }
    if (obj && obj->charges < 0)
    {
        /* a change of form can make the hero drop a wielded wand; it crumbles wherever it is,
           and is seen and heard only while carried */
        if (carried(obj))
        {
            play_sfx_sound(SFX_ITEM_CRUMBLES_TO_DUST);
            pline("%s to dust.", Tobjnam(obj, "turn"));
        }
        debugprint("dozapcore: %d", obj->otyp);
        if (carried(obj))
            useup(obj);
        else if (obj->where == OBJ_FLOOR)
            useupf(obj, obj->quan);
        else
            delobj(obj);
        if (stop_readchar_ptr)
            *stop_readchar_ptr = TRUE;
    }
    update_inventory(); /* maybe used a charge */
    return taketurn;
}

int
dosetquickwand(void)
{
    struct obj* obj;
    obj = getobj(zap_syms, "set as quick wand", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }
    if (obj == &naughtobj)
    {
        context.quick_zap_wand_oid = 0;
        issue_gui_command(GUI_CMD_TOGGLE_QUICK_ZAP_WAND, NO_GLYPH, 0, "");
        pline_ex(ATR_NONE, CLR_MSG_HINT, "Your quick zap wand selection has been cleared.");
        return 0;
    }
    if (obj->oclass != WAND_CLASS)
    {
        pline_ex(ATR_NONE, CLR_MSG_HINT, "You cannot set that as a quick wand; it is not a wand!.");
        return 0;
    }

    context.quick_zap_wand_oid = obj->o_id;
    issue_gui_command(GUI_CMD_TOGGLE_QUICK_ZAP_WAND, (int)obj_to_glyph(obj, rn2_on_display_rng), Hallucination ? 0 : (int)obj->exceptionality, cxname(obj));
    pline_ex(ATR_NONE, CLR_MSG_HINT, "Your quick zap wand is now set to \'%s\'.", cxname(obj));
    return 0;
}

int
dounsetquickwand(void)
{
    struct obj* obj;
    obj = getobj(zap_syms, "unset as quick wand", 0, "");
    if (!obj)
        return 0;

    context.quick_zap_wand_oid = 0;
    issue_gui_command(GUI_CMD_TOGGLE_QUICK_ZAP_WAND, 0, NO_GLYPH, "");
    pline_ex(ATR_NONE, CLR_MSG_HINT, "Your quick zap wand selection has been cleared.");
    return 0;
}


double
zapyourself(struct obj *obj, boolean ordinary)
{
    if (!obj)
        return 0.0;

    boolean learn_it = FALSE;
    int otyp = obj->otyp;
    int basedmg = get_spell_damage(obj->otyp, obj->exceptionality, &youmonst, &youmonst);
    int duration = get_obj_spell_duration(obj);
    int max_duration = get_obj_spell_max_duration(obj);
    double damage = 0;
    //boolean magic_resistance_success = check_magic_resistance_and_inflict_damage(&youmonst, obj, FALSE, 0, 0, NOTELL);
    int save_adj = get_saving_throw_adjustment(obj, &youmonst, obj->oclass == SPBOOK_CLASS && !(obj->speflags & SPEFLAGS_SERVICED_SPELL) ? &youmonst : (struct monst*)0);
    int trackid = add_to_obj_tracking(obj);
    switch (otyp) {
    case WAN_STRIKING:
    case SPE_FORCE_BOLT:
    case SPE_FORCE_STRIKE:
        learn_it = TRUE;
        if (Magic_missile_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_REFLECTS);
            u_shieldeff();
            damage = 0;
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Boing!");
        }
        else
        {
            if (ordinary)
            {
                play_sfx_sound(SFX_MAGIC_ARROW_HIT);
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "bash yourself!");
            } 
            else
                basedmg = d(1 + obj->charges, 6);

            damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_PHYS, ADFLAGS_SPELL_DAMAGE);
            exercise(A_STR, FALSE);
        }
        break;

    case SPE_MAGIC_ARROW:
    case SPE_ARROW_OF_DIANA:
        learn_it = TRUE;
        if (Magic_missile_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_REFLECTS);
            u_shieldeff();
            damage = 0;
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "Boing!");
        }
        else
        {
            if (ordinary)
            {
                play_sfx_sound(SFX_MAGIC_ARROW_HIT);
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "shoot yourself with a magical arrow!");
            }
            else
                basedmg = d(1 + obj->charges, 3);

            damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_PHYS, ADFLAGS_SPELL_DAMAGE);
            exercise(A_STR, FALSE);
        }
        break;
    case SPE_SHOCKING_TOUCH:
    case SPE_ELECTROCUTE:
        learn_it = TRUE;
        if (!Shock_immunity && !Invulnerable)
        {
            play_sfx_sound(SFX_MONSTER_GETS_ZAPPED);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "shock yourself!");
            exercise(A_CON, FALSE);
            damage = adjust_damage(d(1, 4), &youmonst, &youmonst, AD_ELEC, ADFLAGS_SPELL_DAMAGE);
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "shock yourself, but seem unharmed.");
            ugolemeffects(AD_ELEC, damage);
            damage = 0;
        }
        break;
    case SPE_BURNING_HANDS:
    case SPE_INCINERATE:
        learn_it = TRUE;
        burn_away_slime();
        if (!Fire_immunity && !Invulnerable)
        {
            play_sfx_sound(SFX_MONSTER_ON_FIRE);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "burn yourself!");
            exercise(A_CON, FALSE);
            damage = adjust_damage(d(1, 4), &youmonst, &youmonst, AD_FIRE, ADFLAGS_SPELL_DAMAGE);
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "burn yourself, but seem unharmed.");
            ugolemeffects(AD_FIRE, damage);
            damage = 0;
        }
        break;
    case SPE_HEAVENLY_TOUCH:
    case SPE_TOUCH_OF_DIVINITY:
        learn_it = TRUE;
        if ((is_demon(youmonst.data) || is_undead(youmonst.data) || is_were(youmonst.data)) && !Invulnerable)
        {
            play_sfx_sound(SFX_MONSTER_IS_HIT_WITH_CELESTIAL_MAGIC);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "sear yourself!");
            exercise(A_CON, FALSE);
            damage = adjust_damage(d(1, 4), &youmonst, &youmonst, AD_FIRE, ADFLAGS_SPELL_DAMAGE);
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "burn yourself, but seem unharmed.");
            ugolemeffects(AD_FIRE, damage);
            damage = 0;
        }
        break;
    case SPE_FREEZING_TOUCH:
    case SPE_GLACIAL_GRASP:
        learn_it = TRUE;
        if (!Cold_immunity && !Invulnerable) 
        {
            play_sfx_sound(SFX_MONSTER_COVERED_IN_FROST);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "freeze yourself!");
            exercise(A_CON, FALSE);
            damage = adjust_damage(d(1, 4), &youmonst, &youmonst, AD_COLD, ADFLAGS_SPELL_DAMAGE);
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "freeze yourself, but seem unharmed.");
            ugolemeffects(AD_COLD, damage);
            damage = 0;
        }
        break;    
    case SPE_THUNDERSTRIKE:
    case SPE_LIGHTNING_BOLT:
    case WAN_LIGHTNING:
        learn_it = TRUE;
        damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_ELEC, ADFLAGS_SPELL_DAMAGE);
        if (!Shock_immunity && !Invulnerable)
        {
            play_sfx_sound(SFX_MONSTER_GETS_ZAPPED);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "shock yourself!");
            display_u_being_hit(HIT_ELECTROCUTED, 0, 0UL);
            exercise(A_CON, FALSE);
        } 
        else 
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "zap yourself, but seem unharmed.");
            ugolemeffects(AD_ELEC, damage);
            damage = 0;
        }
        destroy_item(WAND_CLASS, AD_ELEC);
        destroy_item(RING_CLASS, AD_ELEC);
        (void) flashburn((int64_t) rnd(100));
        item_destruction_hint(AD_ELEC, TRUE);
        break;
    case SPE_FIREBALL:
    case SPE_FIRE_STORM:
    case SPE_METEOR_SWARM:
    case SPE_ICE_STORM:
    case SPE_MAGICAL_IMPLOSION:
    case SPE_MAGIC_STORM:
    case SPE_THUNDERSTORM:
    case SPE_CELESTIAL_STORM:
    case SPE_WRATH_OF_GOD:
    case SPE_DEATHSPELL:
    {
        int expl_type = obj->otyp == SPE_METEOR_SWARM ? EXPL_METEOR_SWARM : objects[obj->otyp].oc_damagetype == AD_FIRE ? EXPL_FIERY : objects[obj->otyp].oc_damagetype == AD_COLD ? EXPL_FROSTY : EXPL_MAGICAL;
        You_ex(ATR_NONE, CLR_MSG_WARNING, "conjure %s on top of yourself!", OBJ_CONTENT_NAME(obj->otyp) ? an(OBJ_CONTENT_NAME(obj->otyp)) : an(OBJ_NAME(objects[obj->otyp])));
        explode(u.ux, u.uy, objects[obj->otyp].oc_dir_subtype, &youmonst, objects[obj->otyp].oc_spell_dmg_dice, objects[obj->otyp].oc_spell_dmg_diesize, objects[obj->otyp].oc_spell_dmg_plus, obj->otyp, obj->oclass, expl_type);
        break;
    }
    case SPE_FLAME_BURST:
    case SPE_FIRE_BOLT:
    case WAN_FIRE:
    case FIRE_HORN:
        learn_it = TRUE;
        damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_FIRE, ADFLAGS_SPELL_DAMAGE);
        if (Fire_immunity || Invulnerable) 
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_feel_ex(ATR_NONE, CLR_MSG_SUCCESS, "rather warm.");
            ugolemeffects(AD_FIRE, damage);
            damage = 0;
        }
        else 
        {
            play_sfx_sound(SFX_MONSTER_ON_FIRE);
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "You've set yourself afire!");
            display_u_being_hit(HIT_ON_FIRE, 0, 0UL);
        }
        burn_away_slime();
        (void) burnarmor(&youmonst);
        destroy_item(SCROLL_CLASS, AD_FIRE);
        destroy_item(POTION_CLASS, AD_FIRE);
        destroy_item(SPBOOK_CLASS, AD_FIRE);
        destroy_item(FOOD_CLASS, AD_FIRE); /* only slime for now */
        item_destruction_hint(AD_FIRE, TRUE);
        break;

    case SPE_LOWER_WATER:
    case WAN_EVAPORATION:
        if (is_watery(youmonst.data))
        {
            if (!Upolyd || Unchanging)
            {
                learn_it = TRUE;
                Sprintf(killer.name, "shot %sself with an evaporation ray", uhim());
                killer.format = NO_KILLER_PREFIX;
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "irradiate yourself with evaporating energy!");
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die.");
                /* They might survive with an amulet of life saving */
                done(DIED);
            }
            else
                rehumanize();
        }
        destroy_item(POTION_CLASS, AD_FIRE);
        destroy_item(POTION_CLASS, AD_FIRE);
        break;
    case SPE_GREATER_FROST_RAY:
    case WAN_COLD:
    case SPE_CONE_OF_COLD:
    case FROST_HORN:
        learn_it = TRUE;
        damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_COLD, ADFLAGS_SPELL_DAMAGE);
        if (Cold_immunity || Invulnerable) 
        {
            u_shieldeff();
            You_feel_ex(ATR_NONE, CLR_MSG_SUCCESS, "a little chill.");
            ugolemeffects(AD_COLD, damage);
            damage = 0;
        } else {
            play_sfx_sound(SFX_MONSTER_COVERED_IN_FROST);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "imitate a popsicle!");
            display_u_being_hit(HIT_FROZEN, 0, 0UL);
        }
        destroy_item(POTION_CLASS, AD_COLD);
        item_destruction_hint(AD_COLD, TRUE);
        break;

    case WAN_MAGIC_MISSILE:
    case SPE_MAGIC_MISSILE:
    case SPE_GREATER_MAGIC_MISSILE:
        learn_it = TRUE;
        damage = adjust_damage(basedmg, &youmonst, &youmonst, AD_MAGM, ADFLAGS_SPELL_DAMAGE);
        if (Magic_missile_immunity || Invulnerable) 
        {
            play_sfx_sound(SFX_GENERAL_REFLECTS);
            u_shieldeff();
            pline_The_ex(ATR_NONE, CLR_MSG_SUCCESS, "missiles bounce!");
            damage = 0;
        } else {
            play_sfx_sound(SFX_MAGIC_ARROW_HIT);
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Idiot!  You've shot yourself!");
            display_u_being_hit(HIT_GENERAL, 0, 0UL);
        }
        break;

    case WAN_POLYMORPH:
    case SPE_POLYMORPH_OTHER:
        damage = 0;
        if (!Unchanging && !Polymorph_resistance) {
            learn_it = TRUE;
            polyself(0);
        }
        break;

    case WAN_CANCELLATION:
    case SPE_CANCELLATION:
    case WAN_DISJUNCTION:
    case SPE_DISJUNCTION:
        damage = 0;
        if (Upolyd)
            rehumanize();
        (void) cancel_monst(&youmonst, obj, TRUE, TRUE, TRUE, duration, max_duration);
        if (obj->otyp != SPE_DISJUNCTION && obj->otyp != WAN_DISJUNCTION)
        {
            set_itimeout(&HCancellation_resistance, max(HCancellation_resistance & TIMEOUT, 10));
            refresh_u_tile_gui_info(TRUE);
        }
        break;

    case SPE_LOWER_MAGIC_RESISTANCE:
    case SPE_DIMINISH_MAGIC_RESISTANCE:
    case SPE_ABOLISH_MAGIC_RESISTANCE:
    case SPE_NEGATE_MAGIC_RESISTANCE:
    case SPE_FORBID_SUMMONING:
        (void)add_temporary_property(&youmonst, obj, TRUE, TRUE, TRUE, d(objects[obj->otyp].oc_spell_dur_dice, objects[obj->otyp].oc_spell_dur_diesize) + objects[obj->otyp].oc_spell_dur_plus, objects[obj->otyp].oc_spell_dur_dice * objects[obj->otyp].oc_spell_dur_diesize + objects[obj->otyp].oc_spell_dur_plus);
        break;
    
    case SPE_DRAIN_LEVEL:
        if (!Drain_resistance) {
            learn_it = TRUE; /* (no effect for spells...) */
            losexp("life drainage");
            display_u_being_hit(HIT_DRAIN_LEVEL, 0, 0UL);
        }
        damage = 0; /* No additional damage */
        break;

    case WAN_MAKE_INVISIBLE: 
    {
        damage = 0;
        /* have to test before changing HInvisibility but must change
         * HInvisibility before doing newsym().
         */
        int msg = !Invis && !Blind && !Blocks_Invisibility;

        struct obj* block_otmp = what_gives_monster(&youmonst, BLOCKS_INVISIBILITY);

        if (block_otmp && block_otmp->oclass == ARMOR_CLASS) 
        {
            /* A mummy wrapping absorbs it and protects you */
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "rather itchy under %s.", yname(uarmo));
        }

        incr_itimeout_limited(&HInvisibility, duration, max_duration);
        refresh_u_tile_gui_info(TRUE);

#if 0
        if (ordinary || !rn2(10))
        { /* permanent */
            HInvisibility |= FROM_ACQUIRED;
        } else { /* temporary */
            incr_itimeout(&HInvisibility, d(obj->charges, 250));
            refresh_u_tile_gui_info(TRUE);
        }
#endif

        if (msg) {
            learn_it = TRUE;
            newsym(u.ux, u.uy);
            self_invis_message();
        }
        break;
    }

    case WAN_SPEED_MONSTER:
    {
        damage = 0;
        //boolean was_fast = Fast;
        boolean was_very_fast = Very_fast;
        incr_itimeout_limited(&HVery_fast, duration, max_duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        if (Very_fast && !was_very_fast && !Ultra_fast && !Super_fast && !Lightning_fast)
        {
            learn_it = TRUE;
            play_sfx_sound(SFX_ACQUIRE_HASTE);
            You_ex(ATR_NONE, CLR_MSG_POSITIVE, "speed up.");
            exercise(A_DEX, TRUE);
        }
        break;
    }
    case WAN_SLEEP:
    case SPE_SLEEP:
        damage = 0;
        learn_it = TRUE;
        if (Sleep_resistance) 
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "don't feel sleepy!");
        }
        else 
        {
            play_sfx_sound(SFX_ACQUIRE_SLEEP);
            pline_The_ex(ATR_NONE, CLR_MSG_NEGATIVE, "sleep ray hits you!");
            fall_asleep(-duration, TRUE);
        }
        break;

    case WAN_SLOW_MONSTER:
    case SPE_SLOW_MONSTER:
    case SPE_MASS_SLOW:
        damage = 0;
        boolean was_slowed = Slowed;
        incr_itimeout_limited(&HSlowed, duration, max_duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        if (Slowed && !was_slowed)
        {
            learn_it = TRUE;
            play_sfx_sound(SFX_ACQUIRE_SLOW);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "slow down.");
        }
        //u_slow_down();
        break;
    case SPE_HASTE_MONSTER:
        damage = 0;
        boolean was_very_fast = Very_fast;
        incr_itimeout_limited(&HVery_fast, obj->oclass == WAND_CLASS ? rn1(10, 100 + 60 * bcsign(obj)) : duration, obj->oclass == WAND_CLASS ? 10 * (100 + 60 * bcsign(obj)) : max_duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        if (Very_fast && !was_very_fast && !Ultra_fast && !Super_fast && !Lightning_fast)
        {
            learn_it = TRUE;
            play_sfx_sound(SFX_ACQUIRE_HASTE);
            You_ex(ATR_NONE, CLR_MSG_POSITIVE, "speed up.");
        }
        break;
    case SPE_HOLD_MONSTER:
    case SPE_MASS_HOLD:
        damage = 0;
        if (!check_ability_resistance_success(&youmonst, A_WIS, save_adj))
        {
            boolean was_paralyzed = Paralyzed_or_immobile;
            incr_itimeout_limited(&HParalyzed, duration, max_duration);
            context.botl = context.botlx = TRUE;
            refresh_u_tile_gui_info(TRUE);
            if (Paralyzed_or_immobile && !was_paralyzed)
            {
                learn_it = TRUE;
                play_sfx_sound(SFX_ACQUIRE_PARALYSIS);
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "are paralyzed!");
            }
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "resist!");
        }
        break;
    case SPE_HOLD_UNDEAD:
        damage = 0;
        if (!check_ability_resistance_success(&youmonst, A_WIS, save_adj))
        {
            boolean was_paralyzed = Paralyzed_or_immobile;
            incr_itimeout_limited(&HUndead_immobility, duration, max_duration);
            context.botl = context.botlx = TRUE;
            refresh_u_tile_gui_info(TRUE);
            if (Paralyzed_or_immobile && !was_paralyzed)
            {
                learn_it = TRUE;
                play_sfx_sound(SFX_ACQUIRE_PARALYSIS);
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "are paralyzed!");
            }
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_RESISTS);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "resist!");
        }
        break;
    case SPE_SILENCE:
        damage = 0;
        boolean was_silenced = Silenced;
        incr_itimeout_limited(&HSilenced, duration, max_duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        if (Silenced && !was_silenced)
        {
            learn_it = TRUE;
            play_sfx_sound(SFX_ACQUIRE_SILENCE);
            Your_ex(ATR_NONE, CLR_MSG_NEGATIVE, "voice disappears.");
        }
        break;
    case WAN_TELEPORTATION:
    case SPE_TELEPORT_MONSTER:
        damage = 0;
        debugprint("zapyourself: otyp=%d", obj->otyp);
        tele();
        /* same criteria as when mounted (zap_steed) */
        if ((Teleport_control && !Stunned) || !couldsee(u.ux0, u.uy0)
            || distu(u.ux0, u.uy0) >= 16)
            learn_it = TRUE;
        break;

    case WAN_DEATH:
    case SPE_FINGER_OF_DEATH:
    case SPE_TOUCH_OF_DEATH:
    case SPE_POWER_WORD_KILL:
        damage = 0;
        if (is_not_living(youmonst.data) || is_demon(youmonst.data) || Death_resistance || Invulnerable) // || magic_resistance_success
        {
            pline_ex(ATR_NONE, CLR_MSG_SPELL, (obj->otyp == WAN_DEATH)
                      ? "The wand shoots an apparently harmless beam at you."
                      : "You seem no deader than before.");
            break;
        }
        play_sfx_sound(SFX_MONSTER_IS_HIT_WITH_DEATH_MAGIC);
        learn_it = TRUE;
        Sprintf(killer.name, "shot %sself with a death ray", uhim());
        killer.format = NO_KILLER_PREFIX;
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "irradiate yourself with pure energy!");
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die.");
        /* They might survive with an amulet of life saving */
        done(DIED);
        break;
    case SPE_TOUCH_OF_PETRIFICATION:
    case SPE_FLESH_TO_STONE:
    case WAN_PETRIFICATION:
        if (!Stoned && !Stone_resistance
            && !(poly_when_stoned(youmonst.data)
                && polymon(PM_STONE_GOLEM))) {
            int kformat = NO_KILLER_PREFIX;
            char kname[BUFSZ] = "";
            Sprintf(kname, "casting a petrification spell on %sself", uhim());
            make_stoned((long)DELAYED_PETRIFICATION_TURNS, (char*)0, kformat, kname, HINT_KILLED_PETRIFICATION);
        }
        break;
    case SPE_GAZE_OF_PETRIFICATION:
        You_ex(ATR_NONE, CLR_MSG_FAIL, "try to gaze at yourself but cannot!");
        break;
    case SPE_POWER_WORD_STUN:
    {
        if (!Stunned)
            play_sfx_sound(SFX_ACQUIRE_STUN);
        make_stunned((HStun & TIMEOUT) + duration, TRUE);
        break;
    }
    case SPE_POWER_WORD_BLIND:
    {
        if (!Blinded)
            play_sfx_sound(SFX_ACQUIRE_BLINDNESS);
        make_blinded((Blinded & TIMEOUT) + duration, (boolean)!Blind);
        break;
    }
    case SPE_SUNLIGHT_BEAM:
    case SPE_RAY_OF_RADIANCE:
        learn_it = TRUE;
        damage = adjust_damage(basedmg, &youmonst, &youmonst, objects[obj->otyp].oc_damagetype, ADFLAGS_SPELL_DAMAGE);
        if (is_undead(youmonst.data) || is_demon(youmonst.data) || hates_light(youmonst.data)) {
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Idiot!  You've shot yourself with a %s!", OBJ_NAME(objects[obj->otyp]));
        }
        else {
            pline_The_ex(ATR_NONE, CLR_MSG_SUCCESS, "%s has no effect on you.", OBJ_NAME(objects[obj->otyp]));
            damage = 0;
        }
        break;
    case SPE_DISINTEGRATE:
    case WAN_DISINTEGRATION:
        damage = 0;
        if (Disint_resistance || is_incorporeal(youmonst.data) || Invulnerable)
        {
            pline_ex(ATR_NONE, CLR_MSG_SPELL, (obj->otyp == WAN_DISINTEGRATION)
                ? "The wand shoots an apparently harmless beam at you."
                : "You seem to exist as you did before.");
            break;
        }
        else if (uarms) {
            /* destroy shield; other possessions are safe */
            (void)destroy_arm(uarms);
            break;
        }
        else if (uarm) {
            /* destroy suit; if present, cloak and robe go too */
            if (uarmc)
                (void)destroy_arm(uarmc);
            if (uarmo)
                (void)destroy_arm(uarmo);
            (void)destroy_arm(uarm);
            break;
        }
        /* no shield or suit, you're dead; wipe out cloak
            and/or shirt in case of life-saving or bones */
        if (uarmc)
            (void)destroy_arm(uarmc);
        if (uarmo)
            (void)destroy_arm(uarmo);
        if (uarmu)
            (void)destroy_arm(uarmu);
        
        learn_it = TRUE;
        Sprintf(killer.name, "shot %sself with a disintegration ray", uhim());
        killer.format = NO_KILLER_PREFIX;
        play_sfx_sound(SFX_DISINTEGRATE);
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "irradiate yourself with disintegration field!");
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "are disintegrated.");
        display_u_being_hit(HIT_DISINTEGRATED, 0, 0UL);
        /* when killed by disintegration breath, don't leave corpse */
        u.ugrave_arise = 3;
        done(DISINTEGRATION);
        break;
    case WAN_UNDEAD_TURNING:
    case SPE_TURN_UNDEAD:
        damage = 0;
        learn_it = TRUE;
        if (is_undead(youmonst.data)) {
            You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s%sstunned.", Fear_resistance ? "" : "frightened and ",
                     Stunned ? "even more " : "");
            make_stunned((HStun & TIMEOUT) + (int64_t) rnd(30), FALSE); //Not strictly the same effect, so keep hard coding for the time being
        } else
            You_ex(ATR_NONE, CLR_MSG_SPELL, "don't feel much different than you did before.");
        break;
    case SPE_FEAR:
        if(!Fear_resistance)
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "shudder in dread.");
        break;
    case WAN_RESURRECTION:
    case SPE_RESURRECTION:
        damage = 0;
        learn_it = TRUE;
        (void)revive_from_inventory(&youmonst);
        break;
    case JAR_OF_EXTRA_HEALING_SALVE:
    case JAR_OF_GREATER_HEALING_SALVE:
    case JAR_OF_PRODIGIOUS_HEALING_SALVE:
    case SPE_MINOR_HEALING:
    case SPE_HEALING:
    case SPE_EXTRA_HEALING:
    case SPE_GREATER_HEALING:
    case SPE_PRODIGIOUS_HEALING:
        if(is_living(youmonst.data))
        {
            //learn_it = TRUE; /* (no effect for spells...) */
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            play_sfx_sound(SFX_HEALING);
            special_effect_wait_until_action(0);
            healup(basedmg, 0,
                FALSE,
                (is_obj_blessed(obj) || (obj->otyp != SPE_EXTRA_HEALING && obj->otyp != SPE_HEALING && obj->otyp != SPE_MINOR_HEALING)),
                (is_obj_blessed(obj) || (obj->otyp != SPE_HEALING && obj->otyp != SPE_MINOR_HEALING)), 
                FALSE,
                FALSE);
            
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "%sbetter.",
                obj->otyp == SPE_PRODIGIOUS_HEALING || obj->otyp == JAR_OF_PRODIGIOUS_HEALING_SALVE ? "vastly " :
                obj->otyp == SPE_GREATER_HEALING || obj->otyp == JAR_OF_GREATER_HEALING_SALVE ? "much, much " :
                obj->otyp == SPE_EXTRA_HEALING || obj->otyp == JAR_OF_EXTRA_HEALING_SALVE ? "much " :
                "");

            special_effect_wait_until_end(0);

        }
        else
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "no different than before.");
        damage = 0;
        break;
    case SPE_FULL_HEALING:
        if (is_living(youmonst.data))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            play_sfx_sound(SFX_FULL_HEALING);
            special_effect_wait_until_action(0);
            learn_it = TRUE; /* (no effect for spells...) */
            healup(1000, 0, TRUE, TRUE, TRUE, TRUE, TRUE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "completely healed.");
            special_effect_wait_until_end(0);
        }
        else
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "no different than before.");

        damage = 0;
        break;
    case GRAIL_OF_HEALING:
        if (is_undead(youmonst.data) || is_demon(youmonst.data))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            special_effect_wait_until_action(0);
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "The liquid burns inside you!");
            u.uen = 0;
            losehp(adjust_damage(d(48, 6), (struct monst*)0, &youmonst, AD_CLRC, ADFLAGS_NONE), "drinking from Holy Grail", KILLED_BY_AN);
            context.botl = 1;
            special_effect_wait_until_end(0);
        }
        else if (is_living(youmonst.data))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            play_sfx_sound(SFX_FULL_HEALING);
            special_effect_wait_until_action(0);
            learn_it = TRUE;
            healup(basedmg, 0, TRUE, TRUE, TRUE, TRUE, TRUE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "truly completely healed.");

            if (u.ulycn >= LOW_PM || is_were(youmonst.data))
                you_unwere(TRUE);

            if(Stoned)
                fix_petrification();

            if (Slimed)
                make_slimed(0L, "The slime disappears!", 0, (char*)0, 0);

            if (u.uhunger < 500)
            {
                int nut = 500 - u.uhunger;
                lesshungry(nut);
            }

            u.uen += basedmg / 2;
            if (u.uen > u.uenmax)
                u.uen = u.uenmax;
            else if (u.uen <= 0)
                u.uen = 0;
            context.botl = 1;
            special_effect_wait_until_end(0);
        }
        else
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "no different than before.");

        damage = 0;
        break;
    case SPE_CURE_BLINDNESS:
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
        play_sfx_sound(SFX_CURE_AILMENT);
        special_effect_wait_until_action(0);
        healup(0, 0, FALSE, TRUE, FALSE, FALSE, FALSE);
        special_effect_wait_until_end(0);
        break;
    case JAR_OF_MEDICINAL_SALVE:
    case SPE_CURE_SICKNESS:
        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
        play_sfx_sound(SFX_CURE_DISEASE);
        special_effect_wait_until_action(0);
        if (Sick || FoodPoisoned || MummyRot)
            You_ex(ATR_NONE, CLR_MSG_POSITIVE, "are no longer ill.");
        if (Slimed)
            make_slimed(0L, "The slime disappears!", 0, (char*)0, 0);
        healup(0, 0, TRUE, FALSE, FALSE, FALSE, FALSE);
        special_effect_wait_until_end(0);
        break;
    case SPE_CURE_PETRIFICATION:
        if (Stoned)
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            special_effect_wait_until_action(0);
            fix_petrification();
            special_effect_wait_until_end(0);
        }
        break;
    case SPE_RESTORE_ABILITY:
        (void) peffects(obj);
        damage = 0;
        break;
    case SPE_REPLENISH_UNDEATH:
    case SPE_GREATER_UNDEATH_REPLENISHMENT:
        if (is_undead(youmonst.data))
        {
            play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
            play_sfx_sound(SFX_HEALING);
            special_effect_wait_until_action(0);
            learn_it = TRUE; /* (no effect for spells...) */
            healup(basedmg, 0, FALSE, (is_obj_blessed(obj) || obj->otyp == SPE_GREATER_UNDEATH_REPLENISHMENT), (is_obj_blessed(obj) || obj->otyp == SPE_GREATER_UNDEATH_REPLENISHMENT), FALSE, FALSE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "%sbetter.", obj->otyp == SPE_GREATER_UNDEATH_REPLENISHMENT ? "much " : "");
            special_effect_wait_until_end(0);
        }
        else
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "no different than before.");
        damage = 0;
        break;
    case WAN_LIGHT: /* (broken wand) */
        /* assert( !ordinary ); */
        damage = adjust_damage(d(obj->charges, 25), &youmonst, &youmonst, AD_ELEC, ADFLAGS_SPELL_DAMAGE);
        /*FALLTHRU*/
    case EXPENSIVE_CAMERA:
        if (basedmg == 0)
            basedmg = 5;
        damage = lightdamage(obj, ordinary, basedmg);
        damage += adjust_damage(rnd(25), &youmonst, &youmonst, AD_PHYS, ADFLAGS_NONE);
        if (flashburn((int64_t)ceil(damage)))
            learn_it = TRUE;
        damage = 0; /* reset */
        break;
    case WAN_OPENING:
    case SPE_KNOCK:
        damage = 0;
        if (Punished) 
        {
            learn_it = TRUE;
            unpunish();
        }

        if (u.utrap)
        { /* escape web or bear trap */
            (void) openholdingtrap(&youmonst, &learn_it);
        } 
        else 
        {
            struct obj *otmp;
            /* unlock carried boxes */
            for (otmp = invent; otmp; otmp = otmp->nobj)
                if (Is_box(otmp))
                    (void) boxlock(otmp, obj);
            /* trigger previously escaped trapdoor */
            (void) openfallingtrap(&youmonst, TRUE, &learn_it);
        }

        break;
    case WAN_LOCKING:
    case SPE_WIZARD_LOCK:
        damage = 0;
        if (!u.utrap) 
        {
            (void) closeholdingtrap(&youmonst, &learn_it);
        }
        break;
    case WAN_DIGGING:
    case SPE_DIG:
    case SPE_DETECT_UNSEEN:
    case WAN_NOTHING:
        damage = 0;
        break;
    case SPE_PROBE:
    case WAN_PROBING: 
    {
        if (obj->otyp == WAN_PROBING && !objects[obj->otyp].oc_name_known)
            pline("This is a wand of probing.");

        damage = 0;
        struct obj *otmp = level.objects[u.ux][u.uy];
        int cnt = 0;
        for (otmp = level.objects[u.ux][u.uy]; otmp; otmp = otmp->nexthere)
            cnt++;

        learn_it = TRUE;
        otmp = level.objects[u.ux][u.uy];
        boolean effectfinished = FALSE;
        while(otmp)
        {
            char qbuf[BUFSZ];
            Sprintf(qbuf, "There is %s here. Probe it?", acxname(otmp));
            int ans = cnt > 1 ? ynq(qbuf) : yn_query(qbuf);
            switch (ans)
            {
            case 'y':
                issue_achievement(GUI_ACHIEVEMENT_USED_WAND_OF_PROBING);
                probe_object(otmp);
                effectfinished = TRUE;
                otmp = 0;
                break;
            case 'q':
                otmp = 0;
                break;
            default:
            case 'n':
                otmp = otmp->nexthere;
                break;
            }
        }

        if (effectfinished)
            break;

        for (otmp = invent; otmp; otmp = otmp->nobj) 
        {
            set_obj_dknown(otmp, 1);
            if (Is_container(otmp) || otmp->otyp == STATUE) 
            {
                set_obj_lknown(otmp, 1);
                set_obj_tknown(otmp, 1);
                if (!SchroedingersBox(otmp))
                    set_obj_cknown(otmp, 1);
            }
        }
        ustatusline();
        enlightenment(MAGICENLIGHTENMENT, ENL_GAMEINPROGRESS);
        break;
    }
    case JAR_OF_BASILISK_BLOOD:
    case SPE_STONE_TO_FLESH: 
    {
        damage = 0;
        //struct obj *otmp, *onxt;
        //boolean didmerge;

        play_special_effect_at(SPECIAL_EFFECT_GENERIC_SPELL, 0, u.ux, u.uy, FALSE);
        special_effect_wait_until_action(0);

        if (u.umonnum == PM_STONE_GOLEM) 
        {
            learn_it = TRUE;
            (void) polymon(PM_FLESH_GOLEM);
        }

        if (Stoned)
        {
            learn_it = TRUE;
            fix_petrification(); /* saved! */
        }
#if 0
        /* but at a cost.. */
        for (otmp = invent; otmp; otmp = onxt) 
        {
            onxt = otmp->nobj;
            if (bhito(otmp, obj, &youmonst))
                learn_it = TRUE;
        }
        /*
         * It is possible that we can now merge some inventory.
         * Do a highly paranoid merge.  Restart from the beginning
         * until no merges.
         */
        do
        {
            didmerge = FALSE;
            for (otmp = invent; !didmerge && otmp; otmp = otmp->nobj)
                for (onxt = otmp->nobj; onxt; onxt = onxt->nobj)
                    if (merged(&otmp, &onxt))
                    {
                        didmerge = TRUE;
                        break;
                    }
        } while (didmerge);
#endif

        special_effect_wait_until_end(0);

        break;
    }
    default:
        /* All other spells do not do anything */
        //impossible("zapyourself: object %d used?", obj->otyp);
        break;
    }
    /* if effect was observable then discover the wand type provided
       that the wand itself has been seen */
    boolean obj_gone = finish_obj_tracking(trackid);
    if (learn_it)
    {
        if (obj_gone)
            makeknown(otyp);
        else
            learnwand(obj);
    }
    return damage;
}

/* called when poly'd hero uses breath attack against self */
void
ubreatheu(struct attack *mattk)
{
    uchar adtyp = mattk->adtyp;
    int typ = get_ray_adtyp_choose(adtyp, "breath weapon", &youmonst);
    if (typ == -1)
        return;

    int dtyp = 20 + typ - 1;      /* breath by hero */
    const char *fltxt = flash_types[dtyp]; /* blast of <something> */

    zhitu(dtyp, (struct obj*)0, &youmonst, mattk->damn, mattk->damd, mattk->damp, fltxt);
}

/*
 * Parameters:
 *   obj: item making light (fake book if spell)
 *   ordinary: wand/camera zap vs wand destruction
 *   amt: pseudo-damage used to determine blindness duration
 */
/* light damages hero in gremlin form */
double
lightdamage(struct obj *obj, boolean ordinary, int amt)
{
    char buf[BUFSZ];
    const char *how;
    int dmg = amt;
    double damage = 0;

    if (dmg && youmonst.data == &mons[PM_GREMLIN]) 
    {
        /* reduce high values (from destruction of wand with many charges) */
        dmg = rnd(dmg);
        if (dmg > 10)
            dmg = 10 + rnd(dmg - 10);
        if (dmg > 20)
            dmg = 20;
        pline("Ow, that light hurts%c", (dmg > 2 || u.mh <= 5) ? '!' : '.');
        /* [composing killer/reason is superfluous here; if fatal, cause
           of death will always be "killed while stuck in creature form"] */
        if (obj->oclass == SCROLL_CLASS || obj->oclass == SPBOOK_CLASS)
            ordinary = FALSE; /* say blasted rather than zapped */
        how = (obj->oclass != SPBOOK_CLASS)
                  ? (const char *) ansimpleoname(obj)
                  : "spell of light";
        Sprintf(buf, "%s %sself with %s", ordinary ? "zapped" : "blasted",
                uhim(), how);
        /* might rehumanize(); could be fatal, but only for Unchanging */
        damage = adjust_damage(dmg, (struct monst*)0, &youmonst, AD_PHYS, ADFLAGS_NONE);
        losehp(damage, buf, NO_KILLER_PREFIX);
    }
    return damage;
}

/* light[ning] causes blindness */
boolean
flashburn(int64_t duration)
{
    if (!resists_blnd(&youmonst) && !Flash_resistance) {
        if (!Blinded)
            play_sfx_sound(SFX_ACQUIRE_BLINDNESS);
        You(are_blinded_by_the_flash);
        make_blinded(duration, FALSE);
        if (!Blind)
            Your1(vision_clears);
        return TRUE;
    }
    return FALSE;
}

/*
 * Parameters:
 *   obj: wand or spell
 */
/* you've zapped a wand downwards while riding
 * Return TRUE if the steed was hit by the wand.
 * Return FALSE if the steed was not hit by the wand.
 */
static boolean
zap_steed(struct obj *obj)
{
    if (!obj)
        return FALSE;

    int steedhit = FALSE;
    int otyp = obj->otyp;

    bhitpos.x = u.usteed->mx, bhitpos.y = u.usteed->my;
    notonhead = FALSE;
    switch (obj->otyp) {
    /*
     * Wands that are allowed to hit the steed
     * Carefully test the results of any that are
     * moved here from the bottom section.
     */
    case WAN_PROBING:
    case SPE_PROBE:
        issue_achievement(GUI_ACHIEVEMENT_USED_WAND_OF_PROBING);
        probe_monster(u.usteed);
        learnwand(obj);
        steedhit = TRUE;
        break;
    case WAN_TELEPORTATION:
    case SPE_TELEPORT_MONSTER:
    {
        /* you go together */
        debugprint("zap_steed: otyp=%d", obj->otyp);
        int trackid = add_to_obj_tracking(obj);
        tele();
        boolean obj_gone = finish_obj_tracking(trackid);
        /* same criteria as when unmounted (zapyourself) */
        if ((Teleport_control && !Stunned) || !couldsee(u.ux0, u.uy0) || distu(u.ux0, u.uy0) >= 16)
        {
            if (obj_gone)
                makeknown(otyp);
            else
                learnwand(obj);
        }
        steedhit = TRUE;
        break;
    }

    /* Default processing via bhitm() for these */
    case WAN_MAKE_INVISIBLE:
    case WAN_CANCELLATION:
    case SPE_CANCELLATION:
    case WAN_DISJUNCTION:
    case SPE_DISJUNCTION:
    case SPE_LOWER_MAGIC_RESISTANCE:
    case SPE_DIMINISH_MAGIC_RESISTANCE:
    case SPE_ABOLISH_MAGIC_RESISTANCE:
    case SPE_NEGATE_MAGIC_RESISTANCE:
    case SPE_FORBID_SUMMONING:
    case WAN_POLYMORPH:
    case SPE_POLYMORPH_OTHER:
    case WAN_STRIKING:
    case SPE_FORCE_BOLT:
    case SPE_FORCE_STRIKE:
    case SPE_SHOCKING_TOUCH:
    case SPE_BURNING_HANDS:
    case SPE_FREEZING_TOUCH:
    case SPE_INCINERATE:
    case SPE_ELECTROCUTE:
    case SPE_GLACIAL_GRASP:
    case SPE_HEAVENLY_TOUCH:
    case SPE_TOUCH_OF_DIVINITY:
    case SPE_TOUCH_OF_DEATH:
    case SPE_TOUCH_OF_PETRIFICATION:
    case SPE_FLESH_TO_STONE:
    case SPE_GAZE_OF_PETRIFICATION:
    case SPE_POWER_WORD_KILL:
    case SPE_POWER_WORD_STUN:
    case SPE_POWER_WORD_BLIND:
    case SPE_SUNLIGHT_BEAM:
    case SPE_RAY_OF_RADIANCE:
    case SPE_MAGIC_ARROW:
    case SPE_ARROW_OF_DIANA:
    case WAN_SLOW_MONSTER:
    case SPE_SLOW_MONSTER:
    case SPE_MASS_SLOW:
    case SPE_HASTE_MONSTER:
    case SPE_HOLD_MONSTER:
    case SPE_MASS_HOLD:
    case SPE_HOLD_UNDEAD:
    case WAN_SPEED_MONSTER:
    case SPE_SILENCE:
    case SPE_CURE_BLINDNESS:
    case SPE_CURE_SICKNESS:
    case SPE_RESTORE_ABILITY:
    case SPE_CURE_PETRIFICATION:
    case SPE_MINOR_HEALING:
    case JAR_OF_MEDICINAL_SALVE:
    case JAR_OF_EXTRA_HEALING_SALVE:
    case JAR_OF_GREATER_HEALING_SALVE:
    case JAR_OF_PRODIGIOUS_HEALING_SALVE:
    case JAR_OF_BASILISK_BLOOD:
    case GRAIL_OF_HEALING:
    case SPE_HEALING:
    case SPE_EXTRA_HEALING:
    case SPE_GREATER_HEALING:
    case SPE_PRODIGIOUS_HEALING:
    case SPE_FULL_HEALING:
    case SPE_REPLENISH_UNDEATH:
    case SPE_GREATER_UNDEATH_REPLENISHMENT:
    case SPE_DRAIN_LEVEL:
    case WAN_OPENING:
    case SPE_KNOCK:
        (void) bhitm(u.usteed, obj, &youmonst);
        steedhit = TRUE;
        break;

    default:
        steedhit = FALSE;
        break;
    }
    return steedhit;
}

/*
 * cancel a monster (possibly the hero).  inventory is cancelled only
 * if the monster is zapping itself directly, since otherwise the
 * effect is too strong.  currently non-hero monsters do not zap
 * themselves with cancellation.
 */
boolean
cancel_monst(struct monst *mdef, struct obj *obj, boolean youattack, boolean allow_cancel_kill, boolean self_cancel, int duration, int max_duration)
{
    boolean youdefend = (mdef == &youmonst);
    static const char writing_vanishes[] =
        "Some writing vanishes from %s %s!";
    static const char your[] = "your"; /* should be extern */

    if (youdefend ? (!youattack && Antimagic_or_resistance)
                  : check_magic_resistance_and_inflict_damage(mdef, obj, youattack ? &youmonst : (struct monst*)0, FALSE, 0, 0, NOTELL))
        return FALSE; /* resisted cancellation */

    if (self_cancel || (youattack && !youdefend && is_tame(mdef)) || (!youattack && !youdefend && !is_peaceful(mdef)))
    {
        /* 1st cancel inventory */
        struct obj* otmp;
        for (otmp = (youdefend ? invent : mdef->minvent); otmp;
             otmp = otmp->nobj)
            cancel_item(otmp, FALSE);
        if (youdefend) {
            context.botl = 1; /* potential AC change */
            find_ac();
            find_mc();
            update_inventory();
        }
    }

    /* now handle special cases */
    if (youdefend) 
    {
        play_sfx_sound(SFX_ACQUIRE_CANCELLATION);
        You_feel_ex(ATR_NONE, CLR_MSG_WARNING, "your magic is not flowing properly.");

        /* Remove all buffs */
        boolean was_flying = !!Flying;
        note_spell_effect_states();
        for (int i = 1; i < MAX_PROPS; i++)
        {
            if ((u.uprops[i].intrinsic & TIMEOUT) && (property_definitions[i].pflags & PROPFLAGS_BUFF_CANCELLABLE))
            {
                u.uprops[i].intrinsic &= ~TIMEOUT;
                property_expiry_message(i, was_flying);
            }
        }
        update_all_character_properties((struct obj*)0, TRUE);


        /* Add cancellation debuff */
        incr_itimeout_limited(&HCancelled, duration, max_duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);

        if (Upolyd) { /* includes lycanthrope in creature form */
            /*
             * Return to normal form unless Unchanging.
             * Hero in clay golem form dies if Unchanging.
             * Does not cure lycanthropy or stop timed random polymorph.
             */
            if (u.umonnum == PM_CLAY_GOLEM) {
                if (!Blind)
                    pline(writing_vanishes, your, body_part(HEAD));
                else /* note: "dark" rather than "heavy" is intentional... */
                    You_feel("%s headed.", Hallucination ? "dark" : "light");
                u.mh = 0; /* fatal; death handled by rehumanize() */
            }
            if (Unchanging && u.mh > 0)
                Your("amulet grows hot for a moment, then cools.");
            else
                rehumanize();
        }
    } 
    else 
    {
        boolean viseffect = increase_mon_property_b_limited(mdef, CANCELLED, duration, max_duration, TRUE);
        break_charm(mdef, TRUE);
        for (int i = 1; i < MAX_PROPS; i++)
        {
            if((mdef->mprops[i] & M_TIMEOUT) && (property_definitions[i].pflags & PROPFLAGS_BUFF_CANCELLABLE))
                set_mon_property_verbosely(mdef, i, 0);
        }

        if (viseffect && obj && obj->oclass == WAND_CLASS)
            makeknown(obj->otyp);

        /* force shapeshifter into its base form */
        if (M_AP_TYPE(mdef) != M_AP_NOTHING)
            seemimic(mdef);
        /* [not 'else if'; chameleon might have been hiding as a mimic] */
        if (mdef->cham >= LOW_PM) {
            /* note: newcham() uncancels shapechangers (resets m->mcancelled
               to 0), but only for shapechangers whose m->cham is already
               to 0), but only for shapechangers whose m->cham is already
               NON_PM and we just verified that it's LOW_PM or higher */
            newcham(mdef, &mons[mdef->cham], mdef->cham_subtype, FALSE, FALSE);
            mdef->cham = NON_PM; /* cancelled shapeshifter can't shift */
            mdef->cham_subtype = 0;
        }
        if (is_were(mdef->data) && !is_human(mdef->data))
            were_change(mdef);

        if (mdef->data == &mons[PM_CLAY_GOLEM]) {
            if (canseemon(mdef))
                pline("Some writing vanishes from %s!", mon_nam_possessive(mdef, mbodypart(mdef, HEAD)));
            /* !allow_cancel_kill is for Magicbane, where clay golem
               will be killed somewhere back up the call/return chain... */
            if (allow_cancel_kill) {
                if (youattack)
                    killed(mdef);
                else
                    monkilled(mdef, "", AD_SPEL, 0);
            }
        }
    }
    return TRUE;
}

boolean
add_temporary_property(struct monst *mdef, struct obj *obj, boolean youattack, boolean allow_cancel_kill, boolean self_cancel, int duration, int max_duration)
{
    boolean youdefend = (mdef == &youmonst);

    if (!obj)
        return FALSE;

    if (allow_cancel_kill || self_cancel)
    {
        /* Do nothing, these seem obsolete */
    }

    if (youdefend)
    {
        if (objects[obj->otyp].oc_spell_flags & S1_SPELL_BYPASSES_MAGIC_RESISTANCE)
            ; //OK;
        else if (!youattack && Antimagic_or_resistance)
            return FALSE; /* resisted cancellation */
            
        pline("A dim shimmer surrounds you.");
    }
    else
    {
        if (objects[obj->otyp].oc_spell_flags & S1_SPELL_BYPASSES_MAGIC_RESISTANCE)
            ; //OK;
        else if (check_magic_resistance_and_inflict_damage(mdef, obj, youattack ? &youmonst : (struct monst*)0, FALSE, 0, 0, TELL))
            return FALSE;

        pline("A dim shimmer surrounds %s.", mon_nam(mdef));
    }

    int prop = 0;
    switch (obj->otyp)
    {
    case SPE_LOWER_MAGIC_RESISTANCE:
        prop = THREE_FOURTHS_MAGIC_RESISTANCE;
        break;
    case SPE_DIMINISH_MAGIC_RESISTANCE:
        prop = HALVED_MAGIC_RESISTANCE;
        break;
    case SPE_ABOLISH_MAGIC_RESISTANCE:
        prop = ONE_FOURTH_MAGIC_RESISTANCE;
        break;
    case SPE_NEGATE_MAGIC_RESISTANCE:
        prop = NO_MAGIC_RESISTANCE;
        break;
    case SPE_FORBID_SUMMONING:
        prop = SUMMON_FORBIDDEN;
        break;
    default:
        break;
    }

    if (prop > 0)
    {
        increase_mon_property_limited(mdef, prop, duration, max_duration);
    }
        
    return TRUE;
}

/*
 * Parameters:
 *   obj: wand or spell
 */
/* you've zapped an immediate type wand up or down */
static boolean
zap_updown(struct obj *obj)
{
    boolean striking = FALSE, disclose = FALSE;
    int x, y, xx, yy, ptmp;
    struct obj *otmp;
    struct engr *e;
    struct trap *ttmp;
    char buf[BUFSZ];
    context.bhitcount = 0;
    uchar hit_only_one = 1;
    if (objects[obj->otyp].oc_dir == IMMEDIATE_MULTIPLE_TARGETS)
        hit_only_one = 0;
    else if (objects[obj->otyp].oc_dir == IMMEDIATE_ONE_TO_THREE_TARGETS)
        hit_only_one = 2; /* 1- 3 targets based on BUC status */
    else if (objects[obj->otyp].oc_dir == IMMEDIATE_ONE_TO_SEVEN_TARGETS)
        hit_only_one = 3; /* 1- 7 targets based on BUC status */
    else if (objects[obj->otyp].oc_dir == IMMEDIATE_TWO_TO_SIX_TARGETS)
        hit_only_one = 4; /* 2- 6 targets based on BUC status */

    /* some wands have special effects other than normal bhitpile */
    /* drawbridge might change <u.ux,u.uy> */
    x = xx = u.ux;     /* <x,y> is zap location */
    y = yy = u.uy;     /* <xx,yy> is drawbridge (portcullis) position */
    ttmp = t_at(x, y); /* trap if there is one */

    switch (obj->otyp) {
    case WAN_PROBING:
    case SPE_PROBE:
        issue_achievement(GUI_ACHIEVEMENT_USED_WAND_OF_PROBING);
        ptmp = 0;
        if (u.dz < 0) {
            You("probe towards the %s.", ceiling(x, y));
        } else {
            ptmp += bhitpile(obj, &youmonst, bhito, x, y, u.dz, hit_only_one, TRUE);
            You("probe beneath the %s.", surface(x, y));
            ptmp += display_binventory(x, y, TRUE);
        }
        if (!ptmp)
            Your("probe reveals nothing.");
        return TRUE; /* we've done our own bhitpile */
    case WAN_OPENING:
    case SPE_KNOCK:
        /* up or down, but at closed portcullis only */
        if (is_db_wall(x, y) && find_drawbridge(&xx, &yy)) {
            open_drawbridge(xx, yy, TRUE);
            disclose = TRUE;
        } else if (u.dz > 0 && (x == xdnstair && y == ydnstair)
                   /* can't use the stairs down to quest level 2 until
                      leader "unlocks" them; give feedback if you try */
                   && on_level(&u.uz, &qstart_level) && !ok_to_quest()) {
            pline_The("stairs seem to ripple momentarily.");
            disclose = TRUE;
        }
        /* down will release you from bear trap or web */
        if (u.dz > 0 && u.utrap) {
            (void) openholdingtrap(&youmonst, &disclose);
            /* down will trigger trapdoor, hole, or [spiked-] pit */
        } else if (u.dz > 0 && !u.utrap) {
            (void) openfallingtrap(&youmonst, FALSE, &disclose);
        }
        break;
    case WAN_STRIKING:
    case SPE_FORCE_BOLT:
    case SPE_FORCE_STRIKE:
        striking = TRUE;
        /*FALLTHRU*/
    case WAN_LOCKING:
    case SPE_WIZARD_LOCK:
        /* down at open bridge or up or down at open portcullis */
        if (((levl[x][y].typ == DRAWBRIDGE_DOWN)
                 ? (u.dz > 0)
                 : (is_drawbridge_wall(x, y) >= 0 && !is_db_wall(x, y)))
            && find_drawbridge(&xx, &yy)) 
        {
            if (!striking)
                maybe_close_drawbridge(xx, yy, TRUE);
            else
                destroy_drawbridge(xx, yy, FALSE);
            disclose = TRUE;
        } 
        else if (striking && u.dz < 0 && rn2(3) && !Is_airlevel(&u.uz)
                   && !Is_waterlevel(&u.uz) && !Underwater
                   && !Is_qstart(&u.uz)) {
            int dmg;
            /* similar to zap_dig() */
            pline("A rock is dislodged from the %s and falls on your %s.",
                  ceiling(x, y), body_part(HEAD));
            dmg = rnd((uarmh && is_hard_helmet(uarmh)) ? 2 : 6);
            losehp(adjust_damage(dmg, (struct monst*)0, &youmonst, AD_PHYS, ADFLAGS_NONE), "falling rock", KILLED_BY_AN);
            if ((otmp = mksobj_at(ROCK, x, y, FALSE, FALSE)) != 0) {
                (void) xname(otmp); /* set dknown, maybe bknown */
                stackobj(otmp);
            }
            newsym(x, y);
        } else if (u.dz > 0 && ttmp) {
            if (!striking && closeholdingtrap(&youmonst, &disclose)) {
                ; /* now stuck in web or bear trap */
            } else if (striking && ttmp->ttyp == TRAPDOOR) {
                /* striking transforms trapdoor into hole */
                if (Blind && !ttmp->tseen) {
                    pline("%s beneath you shatters.", Something);
                } else if (!ttmp->tseen) { /* => !Blind */
                    pline("There's a trapdoor beneath you; it shatters.");
                } else {
                    pline("The trapdoor beneath you shatters.");
                    disclose = TRUE;
                }
                ttmp->ttyp = HOLE;
                ttmp->tsubtyp = 0;
                ttmp->tflags = 0;
                ttmp->activation_count = 0;
                ttmp->tseen = 1;
                newsym(x, y);
                /* might fall down hole */
                dotrap(ttmp, 0);
            } else if (!striking && ttmp->ttyp == HOLE) {
                /* locking transforms hole into trapdoor */
                ttmp->ttyp = TRAPDOOR;
                ttmp->tsubtyp = 0;
                ttmp->tflags = 0;
                ttmp->activation_count = 0;
                if (Blind || !ttmp->tseen) {
                    pline("Some %s swirls beneath you.",
                          is_ice(x, y) ? "frost" : "dust");
                } else {
                    ttmp->tseen = 1;
                    newsym(x, y);
                    pline("A trapdoor appears beneath you.");
                    disclose = TRUE;
                }
                /* hadn't fallen down hole; won't fall now */
            }
        }
        break;
    case SPE_STONE_TO_FLESH:
        if (Is_airlevel(&u.uz) || Is_waterlevel(&u.uz) || Underwater
            || (Is_qstart(&u.uz) && u.dz < 0)) {
            pline1(nothing_happens);
        } else if (u.dz < 0) { /* we should do more... */
            pline("Blood drips on your %s.", body_part(FACE));
        } else if (u.dz > 0 && !OBJ_AT(u.ux, u.uy)) {
            /*
            Print this message only if there wasn't an engraving
            affected here.  If water or ice, act like waterlevel case.
            */
            e = engr_at(u.ux, u.uy);
            if (!(e && e->engr_type == ENGRAVE)) {
                if (is_pool(u.ux, u.uy) || is_ice(u.ux, u.uy))
                    pline1(nothing_happens);
                else
                    pline("Blood %ss %s your %s.",
                          is_lava(u.ux, u.uy) ? "boil" : "pool",
                          Levitating ? "beneath" : "at",
                          makeplural(body_part(FOOT)));
            }
        }
        break;
    default:
        break;
    }

    if (u.dz > 0) {
        /* zapping downward */
        context.bhitcount = 0;
        (void)bhitpile(obj, &youmonst, bhito, x, y, u.dz, hit_only_one, (objects[obj->otyp].oc_spell_flags& S1_SPELL_STOPS_AT_FIRST_HIT_OBJECT));

        /* subset of engraving effects; none sets `disclose' */
        if ((e = engr_at(x, y)) != 0 && e->engr_type != ENGR_HEADSTONE && e->engr_type != ENGR_SIGNPOST) {
            switch (obj->otyp) {
            case WAN_POLYMORPH:
            case SPE_POLYMORPH_OTHER:
                del_engr(e);
                make_engr_at(x, y, random_engraving(buf), moves, (xchar) 0, ENGR_FLAGS_NONE);
                break;
            case WAN_CANCELLATION:
            case SPE_CANCELLATION:
            case WAN_DISJUNCTION:
            case SPE_DISJUNCTION:
            case WAN_MAKE_INVISIBLE:
                del_engr(e);
                break;
            case WAN_TELEPORTATION:
            case SPE_TELEPORT_MONSTER:
                debugprint("zap_updown: otyp=%d", obj->otyp);
                if(!is_levflag_noteleport(&level.flags))
                    rloc_engr(e);
                break;
            case SPE_STONE_TO_FLESH:
                if (e->engr_type == ENGRAVE) {
                    /* only affects things in stone */
                    pline_The(Hallucination
                                  ? "floor runs like butter!"
                                  : "edges on the floor get smoother.");
                    wipe_engr_at(x, y, d(2, 4), TRUE);
                }
                break;
            case WAN_STRIKING:
            case SPE_FORCE_BOLT:
            case SPE_FORCE_STRIKE:
                wipe_engr_at(x, y, d(2, 4), TRUE);
                break;
            default:
                break;
            }
        }
    } else if (u.dz < 0) {
        /* zapping upward */

        /* game flavor: if you're hiding under "something"
         * a zap upward should hit that "something".
         */
        if (u.uundetected && hides_under(youmonst.data)) {
            int hitit = 0;
            otmp = level.objects[u.ux][u.uy];

            if (otmp)
                hitit = bhito(otmp, obj, &youmonst);
            if (hitit) {
                (void) hideunder(&youmonst);
                disclose = TRUE;
            }
        }
    }

    return disclose;
}

/* used by do_break_wand() was well as by weffects() */
void
zapsetup(void)
{
    obj_zapped = FALSE;
    corpse_animation_hit_corpse = FALSE;
}

void
zapwrapup(void)
{
    /* if do_osshock() set obj_zapped while polying, give a message now */
    if (obj_zapped)
        You_feel("shuddering vibrations.");
    obj_zapped = FALSE;
}

/* called for various wand and spell effects - M. Stephenson */
void
weffects(struct obj *obj)
{
    if (!obj)
        return;

    int otyp = obj->otyp;
    boolean disclose = FALSE;
    //boolean was_unkn = !objects[otyp].oc_name_known;
    int trackidx = add_to_obj_tracking(obj);

    exercise(A_WIS, TRUE);
    if (u.usteed && (objects[otyp].oc_dir != NODIR) && !u.dx && !u.dy
        && (u.dz > 0) && zap_steed(obj)) 
    {
        disclose = TRUE;
    } 
    else if (objects[otyp].oc_dir == IMMEDIATE || objects[otyp].oc_dir == IMMEDIATE_MULTIPLE_TARGETS
        || objects[otyp].oc_dir == IMMEDIATE_ONE_TO_THREE_TARGETS || objects[otyp].oc_dir == IMMEDIATE_ONE_TO_SEVEN_TARGETS || objects[otyp].oc_dir == IMMEDIATE_TWO_TO_SIX_TARGETS
        || objects[otyp].oc_dir == TOUCH)
    {
        zapsetup(); /* reset obj_zapped */
        if (u.uswallow) 
        {
            (void) bhitm(u.ustuck, obj, &youmonst);
            /* [how about `bhitpile(u.ustuck->minvent)' effect?] */
        }
        else if (u.dz) 
        {
            disclose = zap_updown(obj);
        } 
        else
        {
            int range = 1, radius = 0;

            if (objects[otyp].oc_dir == TOUCH)
                range = 1;
            else if (objects[otyp].oc_spell_range > 0)
                range = (int)objects[otyp].oc_spell_range;
            else
                range = rn1(8, 6);

            if (objects[otyp].oc_spell_radius > 0)
                radius = (int)objects[otyp].oc_spell_radius;

            uchar hit_only_one = 1;
            if (objects[otyp].oc_dir == IMMEDIATE_MULTIPLE_TARGETS)
                hit_only_one = 0;
            else if (objects[otyp].oc_dir == IMMEDIATE_ONE_TO_THREE_TARGETS)
                hit_only_one = 2; /* 1- 3 targets based on BUC status */
            else if (objects[otyp].oc_dir == IMMEDIATE_ONE_TO_SEVEN_TARGETS)
                hit_only_one = 3; /* 1- 7 targets based on BUC status */
            else if (objects[otyp].oc_dir == IMMEDIATE_TWO_TO_SIX_TARGETS)
                hit_only_one = 4; /* 2- 6 targets based on BUC status */

            (void) bhit(u.dx, u.dy, range, radius, ZAPPED_WAND, bhitm, bhito, bhitt, &obj, &youmonst, hit_only_one, !!(objects[otyp].oc_spell_flags & S1_SPELL_STOPS_AT_FIRST_HIT_OBJECT));
        }
        zapwrapup(); /* give feedback for obj_zapped */

    } 
    else if (objects[otyp].oc_dir == NODIR) 
    {
        zapnodir(obj);

    } 
    else if (objects[otyp].oc_dir == RAY)
    {
        /* neither immediate nor directionless */
        int osubtype = objects[otyp].oc_dir_subtype;

        switch (osubtype)
        {
        case RAY_DIGGING:
        case RAY_WND_DIGGING:
            zap_dig(obj);
            break;
        case RAY_EVAPORATION:
        case RAY_WND_EVAPORATION:
            zap_evaporation(obj);
            break;
        case RAY_WND_MAGIC_MISSILE:
        case RAY_WND_FIRE:
        case RAY_WND_COLD:
        case RAY_WND_SLEEP:
        case RAY_WND_LIGHTNING:
        case RAY_WND_POISON_GAS:
        case RAY_WND_ACID:
        case RAY_WND_DEATH:
        case RAY_WND_DISINTEGRATION:
        case RAY_WND_PETRIFICATION:
        case RAY_MAGIC_MISSILE:
        case RAY_FIRE:
        case RAY_COLD:
        case RAY_LIGHTNING:
        case RAY_SLEEP:
        case RAY_POISON_GAS:
        case RAY_ACID:
        case RAY_DEATH:
        case RAY_DISINTEGRATION:
        case RAY_PETRIFICATION:
            buzz(osubtype, obj, &youmonst, 0, 0, 0, u.ux, u.uy, u.dx, u.dy);
            break;
        default:
            impossible("weffects: unexpected spell or wand");
            break;
        }

        /* Give skill points for wand use */
        if (objects[otyp].oc_class == WAND_CLASS)
            use_skill(P_WAND, osubtype == RAY_WND_MAGIC_MISSILE || osubtype == RAY_MAGIC_MISSILE ? 1 : 2);

        disclose = TRUE;
    }
    boolean wandgone = finish_obj_tracking(trackidx);
    if (disclose) 
    {
        if (wandgone)
        {
            if (!Blind)
                makeknown(otyp);
        }
        else
        {
            learnwand(obj);
        }
//        if (was_unkn)
//            more_experienced(0, 10);
    }
    return;
}

/* Note: this is needed, because objects cannot have self-references */
int 
get_displayed_object_type_from_subdir_type(int subdir)
{
    int displayedobjtype = STRANGE_OBJECT;
    switch (subdir)
    {
    case IMMEDIATE_ITEM_ARROW:
        displayedobjtype = ENCHANTED_ARROW;
        break;
    default:
        break;
    }

    return displayedobjtype;
}

/*
 * Generate the to hit bonus for a spell.  Based on the hero's skill in
 * spell class and dexterity.
 */
static int
m_spell_hit_skill_bonus(struct monst *mtmp, int otyp)
{
    if (!mtmp)
        return 0;

    int hit_bon = 0;
    int skill_level = P_ISRESTRICTED;

    if(mtmp == &youmonst)
        skill_level = P_SKILL_LEVEL(spell_skilltype(otyp));
    else
    {
        if(is_prince(mtmp->data))
            skill_level = P_GRAND_MASTER;
        else if (is_lord(mtmp->data))
            skill_level = P_EXPERT;
        else
            skill_level = P_BASIC;
    }

    switch (skill_level) {
    case P_ISRESTRICTED:
    case P_UNSKILLED:
        hit_bon = 0;
        break;
    case P_BASIC:
        hit_bon = 3;
        break;
    case P_SKILLED:
        hit_bon = 6;
        break;
    case P_EXPERT:
        hit_bon = 9;
        break;
    case P_MASTER:
        hit_bon = 12;
        break;
    case P_GRAND_MASTER:
        hit_bon = 15;
        break;
    }

    return hit_bon;
}

static int
m_spell_hit_dex_bonus(struct monst *mtmp, int otyp)
{
    if (!mtmp)
        return 0;

    if (otyp == STRANGE_OBJECT)
    {
        /* Do nothing for the time being */
    }

    int hit_bon = 0;
    int dex = M_ACURR(mtmp, A_DEX);

    if (dex < 4)
        hit_bon -= 3;
    else if (dex < 6)
        hit_bon -= 2;
    else if (dex < 8)
        hit_bon -= 1;
    else if (dex < 14)
        /* Will change when print stuff below removed */
        hit_bon -= 0;
    else
        /* Even increment for dextrous heroes (see weapon.c u_strdex_to_hit_bonus) */
        hit_bon += dex - 14;

    return hit_bon;
}

static int
m_wand_hit_skill_bonus(struct monst *mtmp, int otyp)
{
    if (!mtmp || objects[otyp].oc_class != WAND_CLASS)
        return 0;

    int skill_level = P_ISRESTRICTED;

    if (mtmp == &youmonst)
        skill_level = P_SKILL_LEVEL(P_WAND);
    else
    {
        if (is_prince(mtmp->data))
            skill_level = P_GRAND_MASTER;
        else if (is_lord(mtmp->data))
            skill_level = P_EXPERT;
        else
            skill_level = P_BASIC;
    }

    return wand_skill_hit_bonus(skill_level);
}

const char *
exclam(int force)
{
    /* force == 0 occurs e.g. with sleep ray */
    /* note that large force is usual with wands so that !! would
            require information about hand/weapon/wand */
    return (const char *) ((force < 0) ? "?" : (force <= 4) ? "." : "!");
}

/*
 * Parameters:
 *   force: usually either "." or "!"
 *   adjective: usually either "" or " critically"
 */
void
hit(const char *str, struct monst *mtmp, const char *force, int damage, const char *adjective)
{
    hit_with_hit_tile(str, mtmp, force, damage, adjective, HIT_GENERAL, FALSE);
}

/*
 * Parameters:
 *   force: usually either "." or "!"
 *   adjective: usually either "" or " critically"
 */
void
hit_with_hit_tile(const char *str, struct monst *mtmp, const char *force, int damage, const char *adjective, enum hit_tile_types hit_tile, boolean show_hit_tile_always)
{
    if ((!cansee(bhitpos.x, bhitpos.y) && !canspotmon(mtmp)
         && !(u.uswallow && mtmp == u.ustuck)) || !flags.verbose)
        if (damage > 0)
        {
            int multicolors[5] = { NO_COLOR, NO_COLOR, NO_COLOR, CLR_ORANGE, NO_COLOR };
            pline_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolors, "%s %s it%s for %d damage%s", The(str), vtense(str, "hit"), adjective, damage, force);
        }
        else
            pline("%s %s it%s%s", The(str), vtense(str, "hit"), adjective, force);
    else
        if (damage > 0)
        {
            int multicolors[6] = { NO_COLOR, NO_COLOR, NO_COLOR, NO_COLOR, CLR_ORANGE, NO_COLOR };
            pline_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolors, "%s %s %s%s for %d damage%s", The(str), vtense(str, "hit"), mon_nam(mtmp), adjective, damage, force);
        }
        else
            pline("%s %s %s%s%s", The(str), vtense(str, "hit"), mon_nam(mtmp), adjective, force);

    if(damage > 0 || show_hit_tile_always)
        display_m_being_hit(mtmp, hit_tile, damage, 0UL, TRUE);

}

void
miss(const char *str, struct monst *mtmp)
{
    pline(
        "%s %s %s.", The(str), vtense(str, "miss"),
        ((cansee(bhitpos.x, bhitpos.y) || canspotmon(mtmp)) && flags.verbose)
            ? mon_nam(mtmp)
            : "it");
}

static void
skiprange(int range, int *skipstart, int *skipend)
{
    int tr = (range / 4);
    int tmp = range - ((tr > 0) ? rnd(tr) : 0);

    *skipstart = tmp;
    *skipend = tmp - ((tmp / 4) * rnd(3));
    if (*skipend >= tmp)
        *skipend = tmp - 1;
}

/*
 * Parameters:
 *   ddx, ddy, range, radius: direction, range, and effect radius
 *   weapon: defined in hack.h
 *   fhitm: fns called when mon/obj hit
 */
/*
 *  Called for the following distance effects:
 *      when a weapon is thrown (weapon == THROWN_WEAPON)
 *      when an object is kicked (KICKED_WEAPON)
 *      when an IMMEDIATE wand is zapped (ZAPPED_WAND)
 *      when a light beam is flashed (FLASHED_LIGHT)
 *      when a mirror is applied (INVIS_BEAM)
 *  A thrown/kicked object falls down at end of its range or when a monster
 *  is hit.  The variable 'bhitpos' is set to the final position of the weapon
 *  thrown/zapped.  The ray of a wand may affect (by calling a provided
 *  function) several objects and monsters on its path.  The return value
 *  is the monster hit (weapon != ZAPPED_WAND), or a null monster pointer.
 *
 * Thrown and kicked objects (THROWN_WEAPON or KICKED_WEAPON) may be
 * destroyed and *pobj set to NULL to indicate this.
 *
 *  Check !u.uswallow before calling bhit().
 *  This function reveals the absence of a remembered invisible monster in
 *  necessary cases (throwing or kicking weapons).  The presence of a real
 *  one is revealed for a weapon, but if not a weapon is left up to fhitm().
 */
struct monst *
bhit(int ddx, int ddy, int range, int radius, enum bhit_call_types weapon, int (*fhitm)(struct monst*, struct obj*, struct monst*), int (*fhito)(struct obj*, struct obj*, struct monst*), int (*fhitt)(struct trap*, struct obj*, struct monst*), struct obj **pobj, struct monst *origmonst, uchar hit_only_one, boolean stop_at_first_hit_object)
{
    struct monst *mtmp;
    struct obj *obj = *pobj;
    uchar typ;
    boolean shopdoor = FALSE, point_blank = TRUE;
    boolean in_skip = FALSE, allow_skip = FALSE;
    boolean tethered_weapon = FALSE;
    int skiprange_start = 0, skiprange_end = 0, skipcount = 0;
    context.bhitcount = 0;
    int bucstatus = !obj || is_obj_cursed(obj) ? -1 : is_obj_blessed(obj) ? 1 : 0;
    int bhitlimit = hit_only_one == 1 ? 1 : 
        hit_only_one == 2 ? (bucstatus == -1 ? 1 : bucstatus == 0 ? 2 : 3) :
        hit_only_one == 3 ? (bucstatus == -1 ? 1 : bucstatus == 0 ? 4 : 7) :
        hit_only_one == 4 ? (bucstatus == -1 ? 2 : bucstatus == 0 ? 4 : 6) :
        0;

    if (weapon == ZAPPED_WAND || weapon == FLASHED_LIGHT || weapon == INVIS_BEAM)
        if(obj)
            play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_CREATE, u.ux, u.uy);

    if (weapon == KICKED_WEAPON || weapon == GOLF_SWING)
    {
        /* object starts one square in front of player */
        bhitpos.x = u.ux + ddx;
        bhitpos.y = u.uy + ddy;
        range--;
    }
    else
    {
        bhitpos.x = u.ux;
        bhitpos.y = u.uy;
    }

    if (weapon == THROWN_WEAPON && obj && is_rock(obj)) {
        skiprange(range, &skiprange_start, &skiprange_end);
        allow_skip = !rn2(3);
    }

    int displayedobjtype = STRANGE_OBJECT;
    struct obj dispobj = zeroobj;
    if (weapon == ZAPPED_WAND && obj)
    {
        if (objects[obj->otyp].oc_dir_subtype > 0)
        {
            displayedobjtype = get_displayed_object_type_from_subdir_type(objects[obj->otyp].oc_dir_subtype);
            dispobj.otyp = displayedobjtype;
            dispobj.oclass = objects[dispobj.otyp].oc_class;
        }
        else if (objects[obj->otyp].oc_dir_subtype < 0)
        {
            displayedobjtype = objects[obj->otyp].oc_dir_subtype;
        }
    }

    boolean zapped_wand_obj_displayed = FALSE;
    boolean zapped_wand_beam = FALSE;

    if (weapon == FLASHED_LIGHT) 
    {
        tmp_at(DISP_BEAM, zapdir_to_glyph(ddx, ddy, ZAP_SPECIAL_FLASHED_LIGHT));
    } 
    else if (weapon == THROWN_TETHERED_WEAPON && obj) 
    {
        tethered_weapon = TRUE;
        weapon = THROWN_WEAPON;     /* simplify if's that follow below */
        tmp_at(DISP_TETHER, obj_to_missile_glyph(obj, get_missile_index(ddx, ddy), rn2_on_display_rng));
    }
    else if (weapon != ZAPPED_WAND && weapon != INVIS_BEAM)
    {
        tmp_at_with_missile_flags(DISP_FLASH, obj_to_missile_glyph(obj, get_missile_index(ddx, ddy), rn2_on_display_rng), get_missile_flags(obj, FALSE), obj ? obj->material : MAT_NONE, obj ? obj->special_quality : 0);
    }
    else if (weapon == ZAPPED_WAND && displayedobjtype != STRANGE_OBJECT)
    {
        zapped_wand_obj_displayed = TRUE;
        if (displayedobjtype > STRANGE_OBJECT)
        {
            tmp_at(DISP_FLASH, obj_to_missile_glyph(&dispobj, get_missile_index(ddx, ddy), rn2_on_display_rng));
        }
        else if (displayedobjtype == IMMEDIATE_FLASHED_LIGHT)
        {
            tmp_at(DISP_BEAM, zapdir_to_glyph(ddx, ddy, ZAP_SPECIAL_FLASHED_LIGHT));
            zapped_wand_beam = TRUE;
        }
        else if (displayedobjtype <= IMMEDIATE_MAGIC_MISSILE_BEAM)
        {
            tmp_at(DISP_BEAM, zapdir_to_glyph(ddx, ddy, -displayedobjtype - 11));
            zapped_wand_beam = TRUE;
        }
        else if (displayedobjtype < STRANGE_OBJECT)
        {
            tmp_at(DISP_FLASH, zapdir_to_glyph(ddx, ddy, -displayedobjtype - 1));
        }
    }

    if(obj)
        start_ambient_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, bhitpos.x, bhitpos.y);

    boolean beam_cleared_off = FALSE;
    boolean drawbridge_hit = FALSE;
    boolean tree_hit = FALSE;

    while (range-- > 0)
    {
        int x, y;

        if(isok(bhitpos.x, bhitpos.y))
            show_missile_info(bhitpos.x, bhitpos.y, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0UL, 0, 0, 0); /* Clear missile info out in the previous location */

        bhitpos.x += ddx;
        bhitpos.y += ddy;
        x = bhitpos.x;
        y = bhitpos.y;

        if (obj)
            update_ambient_ray_sound_to_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, bhitpos.x, bhitpos.y);

        if (!isok(x, y))
        {
            bhitpos.x -= ddx;
            bhitpos.y -= ddy;
            break;
        }

        if (is_pick(obj) && inside_shop(x, y)
            && (mtmp = shkcatch(obj, x, y)) != 0) 
        {
            tmp_at(DISP_END, 0);
            if (obj)
                stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);
            return mtmp;
        }

        typ = levl[bhitpos.x][bhitpos.y].typ;

        /* iron bars will block anything big enough */
        if ((weapon == THROWN_WEAPON || weapon == KICKED_WEAPON || weapon == GOLF_SWING)
            && typ == IRONBARS
            && hits_bars(pobj, x - ddx, y - ddy, bhitpos.x, bhitpos.y,
                         point_blank ? 0 : !rn2(5), 1)) 
        {
            /* caveat: obj might now be null... */
            obj = *pobj;
            bhitpos.x -= ddx;
            bhitpos.y -= ddy;
            break;
        }

        /* Drawbridges */
        int otyp = !obj ? STRANGE_OBJECT : obj->otyp;
        if (weapon == ZAPPED_WAND && !drawbridge_hit && find_drawbridge(&x, &y))
        {
            boolean learn_it = FALSE;
            int trackid = add_to_obj_tracking(obj);
            switch (otyp)
            {
            case WAN_OPENING:
            case SPE_KNOCK:
                if (is_db_wall(bhitpos.x, bhitpos.y))
                {
                    if (cansee(x, y) || cansee(bhitpos.x, bhitpos.y))
                        learn_it = TRUE;
                    open_drawbridge(x, y, TRUE);
                    drawbridge_hit = TRUE;
                }
                break;
            case WAN_LOCKING:
            case SPE_WIZARD_LOCK:
                if ((cansee(x, y) || cansee(bhitpos.x, bhitpos.y))
                    && levl[x][y].typ == DRAWBRIDGE_DOWN)
                    learn_it = TRUE;
                maybe_close_drawbridge(x, y, TRUE);
                drawbridge_hit = TRUE;
                break;
            case WAN_STRIKING:
            case SPE_FORCE_BOLT:
            case SPE_FORCE_STRIKE:
                if (typ == DBWALL)
                {
                    destroy_drawbridge(x, y, FALSE);
                    drawbridge_hit = TRUE;
                }
                learn_it = TRUE;
                break;
            }
            boolean obj_gone = finish_obj_tracking(trackid);
            if (learn_it)
            {
                if (obj_gone)
                    makeknown(otyp);
                else
                    learnwand(obj);
            }
        }

        /* Trees */
        if (weapon == ZAPPED_WAND && !tree_hit && IS_TREE(typ))
        {
            boolean learn_it = FALSE;
            int trackid = add_to_obj_tracking(obj);
            switch (otyp)
            {
            case WAN_STRIKING:
            case SPE_FORCE_BOLT:
            case SPE_FORCE_STRIKE:
                zap_try_destroy_tree(x, y);
                tree_hit = TRUE;
                learn_it = TRUE;
                break;
            default:
                break;
            }
            boolean obj_gone = finish_obj_tracking(trackid);
            if (learn_it)
            {
                if (obj_gone)
                    makeknown(otyp);
                else
                    learnwand(obj);
            }
        }

        /* Monsters */
        mtmp = m_at(bhitpos.x, bhitpos.y);

        /*
         * skipping rocks
         *
         * skiprange_start is only set if this is a thrown rock
         */
        if (skiprange_start && (range == skiprange_start) && allow_skip)
        {
            if (is_pool(bhitpos.x, bhitpos.y) && !mtmp) 
            {
                in_skip = TRUE;
                if (!Blind)
                    pline("%s %s%s.", Yname2(obj), otense(obj, "skip"),
                          skipcount ? " again" : "");
                else
                    You_hear("%s skip.", yname(obj));
                skipcount++;
            } else if (skiprange_start > skiprange_end + 1)
            {
                --skiprange_start;
            }
        }

        if (in_skip)
        {
            if (range <= skiprange_end)
            {
                in_skip = FALSE;
                if (range > 3) /* another bounce? */
                    skiprange(range, &skiprange_start, &skiprange_end);
            }
            else if (mtmp && M_IN_WATER(mtmp->data)) 
            {
                if ((!Blind && canseemon(mtmp)) || sensemon(mtmp))
                    pline("%s %s over %s.", Yname2(obj), otense(obj, "pass"),
                          mon_nam(mtmp));
            }
        }

        if (mtmp && !(in_skip && M_IN_WATER(mtmp->data)))
        {
            notonhead = (bhitpos.x != mtmp->mx || bhitpos.y != mtmp->my);

            if (obj && (weapon == ZAPPED_WAND || weapon == FLASHED_LIGHT || weapon == INVIS_BEAM))
                play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_HIT_MONSTER, bhitpos.x, bhitpos.y);

            if (weapon == FLASHED_LIGHT) 
            {
                /* FLASHED_LIGHT hitting invisible monster should
                   pass through instead of stop so we call
                   flash_hits_mon() directly rather than returning
                   mtmp back to caller.  That allows the flash to
                   keep on going.  Note that we use mtmp->minvis
                   not canspotmon() because it makes no difference
                   whether the hero can see the monster or not. */
                if (is_invisible(mtmp))
                {
                    obj->ox = u.ux, obj->oy = u.uy;
                    (void) flash_hits_mon(mtmp, obj);
                }
                else 
                {
                    tmp_at(DISP_END, 0);
                    if (obj)
                    {
                        play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_DESTROY, bhitpos.x, bhitpos.y);
                        stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);
                    }
                    return mtmp; /* caller will call flash_hits_mon */
                }
            } 
            else if (weapon == INVIS_BEAM) 
            {
                /* Like FLASHED_LIGHT, INVIS_BEAM should continue
                   through invisible targets; unlike it, we aren't
                   prepared for multiple hits so just get first one
                   that's either visible or could see its invisible
                   self.  [No tmp_at() cleanup is needed here.] */
                if (!is_invisible(mtmp) || can_mon_see_invisible(mtmp))
                {
                    if (obj)
                    {
                        play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_DESTROY, bhitpos.x, bhitpos.y);
                            stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);
                    }
                    return mtmp;
                }
            } 
            else if (weapon != ZAPPED_WAND)
            {

                /* THROWN_WEAPON, KICKED_WEAPON */
                if (!tethered_weapon)
                {
                    tmp_at(DISP_END, 0);
                }
                if (cansee(bhitpos.x, bhitpos.y) && !canspotmon(mtmp))
                    map_invisible(bhitpos.x, bhitpos.y);

                if (obj)
                    stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);
                return mtmp;
            }
            else 
            {
                boolean bhitadded = FALSE;
                /* ZAPPED_WAND */
                if (weapon == ZAPPED_WAND && zapped_wand_obj_displayed && !zapped_wand_beam)
                {
                    bhitadded = TRUE;
                    context.bhitcount++;
                    if (hit_only_one && context.bhitcount >= bhitlimit)
                    {
                        tmp_at(DISP_END, 0);
                        if (obj)
                            play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_DESTROY, bhitpos.x, bhitpos.y);
                        beam_cleared_off = TRUE;
                    }
                    else
                        tmp_at(bhitpos.x, bhitpos.y);
                }
                
                int had_effect = (*fhitm)(mtmp, obj, origmonst);
                //int more_effect_num = 0;

                if (had_effect && obj)
                    play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_HIT_MONSTER, bhitpos.x, bhitpos.y);

                if (had_effect && !bhitadded)
                    context.bhitcount++;

                /* Make radius if it is specified */
                if (radius > 0)
                {
                    for (int rx = -radius; rx <= radius; rx++)
                    {
                        for (int ry = -radius; ry <= radius; ry++)
                        {
                            int px = bhitpos.x + rx;
                            int py = bhitpos.y + ry;

                            if (isok(px, py) && dist2(px, py, bhitpos.x, bhitpos.y) <= (radius + 1) * radius)
                            {
                                struct monst* mtmp2 = m_at(px, py);
                                if (mtmp2 && mtmp2 != mtmp && mtmp2 != &youmonst)
                                {
                                    //int had_more_effect = 0;
                                    /*had_more_effect = */(void)(*fhitm)(mtmp2, obj, origmonst);
                                    //more_effect_num += had_more_effect;
                                }
                            }
                        }
                    }
                }
                if (had_effect)
                {
                    if (hit_only_one && context.bhitcount >= bhitlimit)
                        break;
                    else
                        range -= 3;
                }
            }
        } 
        else 
        {
            if (weapon == ZAPPED_WAND && (obj->otyp == WAN_PROBING || obj->otyp == SPE_PROBE)
                && glyph_is_invisible(levl[bhitpos.x][bhitpos.y].hero_memory_layers.glyph))
            {
                unmap_object(bhitpos.x, bhitpos.y);
                newsym(x, y);
            }
        }

        /* Objects */
        if (fhito)
        {
            if (bhitpile(obj, origmonst, fhito, bhitpos.x, bhitpos.y, 0, hit_only_one, stop_at_first_hit_object))
            {
                if(weapon == ZAPPED_WAND || weapon == FLASHED_LIGHT || weapon == INVIS_BEAM)
                    if(obj)
                        play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_HIT_OBJECT, bhitpos.x, bhitpos.y);

                if (stop_at_first_hit_object)
                    break;
                else
                    range--;
            }
        } 
        else 
        {
            boolean obj_gone = FALSE;
            if ((weapon == KICKED_WEAPON || weapon == GOLF_SWING)
                && ((obj->oclass == COIN_CLASS
                     && OBJ_AT(bhitpos.x, bhitpos.y))
                    || (obj_gone = ship_object(obj, bhitpos.x, bhitpos.y, costly_spot(bhitpos.x, bhitpos.y))) != 0))
            {
                tmp_at(DISP_END, 0);
                if (!obj_gone && obj)
                    stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);
                return (struct monst *) 0;
            }
        }

        /* Traps */
        if (fhitt)
        {
            struct trap* t = t_at(bhitpos.x, bhitpos.y);
            if (t)
            {
                int had_effect = (*fhitt)(t, obj, origmonst);
                if (had_effect)
                {
                    if (obj && (weapon == ZAPPED_WAND || weapon == FLASHED_LIGHT || weapon == INVIS_BEAM))
                        play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_HIT_OBJECT, bhitpos.x, bhitpos.y);

                    range--;
                }
            }
        }

        /* Doors */
        if (weapon == ZAPPED_WAND && (IS_DOOR(typ) || typ == SDOOR))
        {
            switch (obj->otyp) 
            {
            case WAN_OPENING:
            case WAN_LOCKING:
            case WAN_STRIKING:
            case SPE_KNOCK:
            case SPE_WIZARD_LOCK:
            case SPE_FORCE_BOLT:
            case SPE_FORCE_STRIKE:
                if (doorlock(obj, bhitpos.x, bhitpos.y))
                {
                    if (cansee(bhitpos.x, bhitpos.y)
                        || (obj->otyp == WAN_STRIKING && !Deaf))
                        learnwand(obj);
                    if ((levl[bhitpos.x][bhitpos.y].doormask & D_MASK) == D_BROKEN
                        && *in_rooms(bhitpos.x, bhitpos.y, SHOPBASE))
                    {
                        shopdoor = TRUE;
                        add_damage(bhitpos.x, bhitpos.y, SHOP_DOOR_COST);
                    }
                }
                break;
            }
        }
        if (!ZAP_POS(typ) || closed_door(bhitpos.x, bhitpos.y))
        {
            bhitpos.x -= ddx;
            bhitpos.y -= ddy;
            break;
        }
        if ((weapon != ZAPPED_WAND || (weapon == ZAPPED_WAND && displayedobjtype != STRANGE_OBJECT)) && weapon != INVIS_BEAM)
        {
            /* 'I' present but no monster: erase */
            /* do this before the tmp_at() */
            if (glyph_is_invisible(levl[bhitpos.x][bhitpos.y].hero_memory_layers.glyph)
                && cansee(x, y)) 
            {
                unmap_object(bhitpos.x, bhitpos.y);
                newsym(x, y);
            }
            tmp_at(bhitpos.x, bhitpos.y);
            if (obj && ((is_poisonable(obj) && is_obj_opoisoned(obj)) || obj->material != objects[obj->otyp].oc_material || obj->special_quality != 0 || obj->elemental_enchantment || obj->exceptionality || obj->mythic_prefix || obj->mythic_suffix || obj->oeroded || obj->oeroded2 || tethered_weapon || get_obj_height(obj) > 0 || is_obj_lamplit(obj)))
            {                
                show_missile_info(bhitpos.x, bhitpos.y, is_obj_opoisoned(obj), obj->material, obj->special_quality, obj->elemental_enchantment, obj->exceptionality, obj->mythic_prefix, obj->mythic_suffix, obj->oeroded, obj->oeroded2, get_missile_flags(obj, tethered_weapon), get_obj_height(obj), 0, 0);
                if (tethered_weapon)
                    show_leash_info(bhitpos.x, bhitpos.y, 0, 0, u.ux, u.uy);
                flush_screen(1);
            }

            adjusted_delay_output();
            /* kicked objects fall in pools */
            if ((weapon == KICKED_WEAPON || weapon == GOLF_SWING)
                && (is_pool(bhitpos.x, bhitpos.y)
                    || is_lava(bhitpos.x, bhitpos.y)))
                break;

            if (IS_SINK(typ) && weapon != FLASHED_LIGHT)
                break; /* physical objects fall onto sink */

        }

        /* limit range of ball so hero won't make an invalid move */
        if (weapon == THROWN_WEAPON && range > 0
            && obj->otyp == HEAVY_IRON_BALL)
        {
            struct obj *bobj;
            struct trap *t;

            if ((bobj = sobj_at(BOULDER, x, y)) != 0)
            {
                if (cansee(x, y))
                    pline("%s hits %s.", The(distant_name(obj, xname)),
                          an(xname(bobj)));
                range = 0;
            } 
            else if (obj == uball)
            {
                if (!test_move(x - ddx, y - ddy, ddx, ddy, TEST_MOVE))
                {
                    /* nb: it didn't hit anything directly */
                    if (cansee(x, y))
                        pline("%s jerks to an abrupt halt.",
                              The(distant_name(obj, xname))); /* lame */
                    range = 0;
                } 
                else if (Sokoban && (t = t_at(x, y)) != 0
                           && (is_pit(t->ttyp) || is_hole(t->ttyp))) 
                {
                    /* hero falls into the trap, so ball stops */
                    range = 0;
                }
            }
        }

        /* thrown/kicked missile has moved away from its starting spot */
        point_blank = FALSE; /* affects passing through iron bars */
    }

    if ((
        weapon != ZAPPED_WAND
        || (weapon == ZAPPED_WAND && zapped_wand_obj_displayed && !beam_cleared_off)
        )
        && weapon != INVIS_BEAM && !tethered_weapon)
    {
        tmp_at(DISP_END, 0);
        if (weapon == ZAPPED_WAND || weapon == FLASHED_LIGHT || weapon == INVIS_BEAM)
            if(obj)
               play_immediate_ray_sound_at_location(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset, RAY_SOUND_TYPE_DESTROY, u.ux, u.uy);
    }
    if (shopdoor)
        pay_for_damage("destroy", FALSE);

    if (obj)
        stop_ambient_ray_sound(object_soundsets[objects[obj->otyp].oc_soundset].ray_soundset);

    return (struct monst *) 0;
}

/* process thrown boomerang, which travels a curving path...
 * A multi-shot volley ought to have all missiles in flight at once,
 * but we're called separately for each one.  We terminate the volley
 * early on a failed catch since continuing to throw after being hit
 * is too obviously silly.
 */
struct monst *
boomhit(struct obj *obj, int dx, int dy)
{
    int i, ct;
    int boom; /* showsym[] index  */
    struct monst *mtmp;
    boolean counterclockwise = TRUE; /* right-handed throw */

    /* counterclockwise traversal patterns:
     *  ..........................54.................................
     *  ..................43.....6..3....765.........................
     *  ..........32.....5..2...7...2...8...4....87..................
     *  .........4..1....6..1...8..1....9...3...9..6.....98..........
     *  ..21@....5...@...7..@....9@......@12....@...5...@..7.....@9..
     *  .3...9....6..9....89.....................1..4...1..6....1..8.
     *  .4...8.....78.............................23....2..5...2...7.
     *  ..567............................................34....3..6..
     *  ........................................................45...
     * (invert rows for corresponding clockwise patterns)
     */

    bhitpos.x = u.ux;
    bhitpos.y = u.uy;
    int boomstart = counterclockwise ? S_boom_ml - S_boom_tl : S_boom_mr - S_boom_tl;
    boom = S_boom_tl + boomstart;
    for (i = 0; i < 8; i++)
        if (xdir[i] == dx && ydir[i] == dy)
            break;
    tmp_at(DISP_FLASH, cmap_to_glyph(boom));
    for (ct = 0; ct < 10; ct++) {
        i = (i + 8) % 8;                          /* 0..7 (8 -> 0, -1 -> 7) */
        boom = S_boom_tl + (counterclockwise ? ((8 + boomstart - i) % 8) : ((boomstart + i) % 8)); /* toggle */
        tmp_at(DISP_CHANGE, cmap_to_glyph(boom)); /* change glyph */
        dx = xdir[i];
        dy = ydir[i];
        bhitpos.x += dx;
        bhitpos.y += dy;
        if ((mtmp = m_at(bhitpos.x, bhitpos.y)) != 0) {
            m_respond(mtmp);
            tmp_at(DISP_END, 0);
            return mtmp;
        }
        if (!ZAP_POS(levl[bhitpos.x][bhitpos.y].typ)
            || closed_door(bhitpos.x, bhitpos.y)) {
            bhitpos.x -= dx;
            bhitpos.y -= dy;
            break;
        }
        if (bhitpos.x == u.ux && bhitpos.y == u.uy) { /* ct == 9 */
            if (Fumbling || rn2(20) >= ACURR(A_DEX)) {
                /* we hit ourselves */
                int dmg = weapon_dmg_value(obj, &youmonst, (struct monst*)0, 1);
                int extradmg = weapon_extra_dmg_value(obj, &youmonst, (struct monst*)0, dmg);
                (void) thitu(10 + obj->enchantment, dmg + extradmg, &obj,
                             "boomerang", &youmonst, "thrown");
                endmultishot(TRUE);
                break;
            } else { /* we catch it */
                tmp_at(DISP_END, 0);
                You("skillfully catch the boomerang.");
                return &youmonst;
            }
        }
        tmp_at(bhitpos.x, bhitpos.y);
        adjusted_delay_output();
        if (IS_SINK(levl[bhitpos.x][bhitpos.y].typ))
        {
            play_sfx_sound_at_location(SFX_SINK_KLUNK, bhitpos.x, bhitpos.y);
            if (!Deaf)
                pline("Klonk!");
            break; /* boomerang falls on sink */
        }
        /* ct==0, initial position, we want next delta to be same;
           ct==5, opposite position, repeat delta undoes first one */
        if (ct % 5 != 0)
            i += (counterclockwise ? -1 : 1);
    }
    tmp_at(DISP_END, 0); /* do not leave last symbol */
    return (struct monst *) 0;
}

/*
 * Parameters:
 *   ootmp: to return worn armor for caller to disintegrate
 */
/* used by buzz(); also used by munslime(muse.c); returns damage applied
   to mon; note: caller is responsible for killing mon if damage is fatal */
double
zhitm(struct monst *mon, int type, struct obj *origobj, struct monst *origmonst, int dmgdice, int dicesize, int dmgplus, struct obj **ootmp, uchar *out_flags_ptr)
{
    double damage = 0;
    int dmg = 0;
    int abstype = abs(type) % NUM_ZAP;
    boolean sho_shieldeff = FALSE;
    boolean sho_hit_eff = TRUE;
    boolean sleep_eff = FALSE;
    //boolean spellcaster = is_hero_spell(type); /* maybe get a bonus! */
    int duration = 0;
    //boolean magic_resistance_success = check_magic_resistance_and_inflict_damage(mon, origobj, type < ZT_SPELL(0) ? 12 : u.ulevel, 0, 0, NOTELL);

    *ootmp = (struct obj *) 0;
    struct obj* otmp2;

    //Base damage here, set to zero, if not needed
    if (origobj)
    {
        dmg = get_spell_damage(origobj->otyp, origobj->exceptionality, origmonst, mon);
    }
    else
        dmg = d(dmgdice, dicesize) + dmgplus;

    if(origobj)
        duration = d(objects[origobj->otyp].oc_spell_dur_dice, objects[origobj->otyp].oc_spell_dur_diesize) + objects[origobj->otyp].oc_spell_dur_plus; //Same for smal and big

    damage = adjust_damage(dmg, origmonst, mon, abstype + 1, (abs(type) >= 20 && abs(type) <=29) ? ADFLAGS_NONE : ADFLAGS_SPELL_DAMAGE);

    if (out_flags_ptr)
        *out_flags_ptr = 0;

    //boolean allow_critical_strike = FALSE;
    switch (abstype)
    {
    case ZT_MAGIC_MISSILE:
        if (is_mon_immune_to_magic_missile(mon))
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        //allow_critical_strike = TRUE;
        /*
        tmp = d(nd, 6);
        if (spellcaster)
            tmp = spell_damage_bonus(tmp);
        */
        break;
    case ZT_FIRE:
        mburn_away_slime(mon, canseemon(mon));
        if (is_mon_immune_to_fire(mon))
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        //allow_critical_strike = TRUE;
        /*
        tmp = d(nd, 6);
        if (is_mon_immune_to_cold(mon))
            tmp += 7;
        if (spellcaster)
            tmp = spell_damage_bonus(tmp);
        */
        if (burnarmor(mon)) 
        {
            if (!rn2(3))
                (void) destroy_mitem(mon, POTION_CLASS, AD_FIRE);
            if (!rn2(3))
                (void) destroy_mitem(mon, SCROLL_CLASS, AD_FIRE);
            if (!rn2(5))
                (void) destroy_mitem(mon, SPBOOK_CLASS, AD_FIRE);
            destroy_mitem(mon, FOOD_CLASS, AD_FIRE); /* carried slime */
        }
        break;
    case ZT_COLD:
        if (is_mon_immune_to_cold(mon)) 
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        //allow_critical_strike = TRUE;
        /*
        tmp = d(nd, 6);
        if (is_mon_immune_to_fire(mon))
            tmp += d(nd, 3);
        if (spellcaster)
            tmp = spell_damage_bonus(tmp);
        */
        if (!rn2(3))
            (void) destroy_mitem(mon, POTION_CLASS, AD_COLD);
        break;
    case ZT_SLEEP:
        damage = 0;
        //allow_critical_strike = TRUE;
        /* moved after critical strike */
        break;
    case ZT_DISINTEGRATION:  /* disintegration */
        damage = 0;
        if (resists_disint(mon)) // || (magic_resistance_success && !(abs(type) >= 20 && abs(type) <= 39)))
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
        }
        else if (mon->worn_item_flags & W_ARMS)
        {
            /* destroy shield; victim survives */
            *ootmp = which_armor(mon, W_ARMS);
        } else if (mon->worn_item_flags & W_ARM) {
            /* destroy body armor, also cloak if present */
            *ootmp = which_armor(mon, W_ARM);
            if ((otmp2 = which_armor(mon, W_ARMC)) != 0)
                m_useup(mon, otmp2);
        }
        else 
        {
            /* no body armor, victim dies; destroy cloak
                and shirt now in case target gets life-saved */
            if (out_flags_ptr)
                *out_flags_ptr |= ZHITM_FLAGS_DISINTEGRATION;
            if ((otmp2 = which_armor(mon, W_ARMC)) != 0)
                m_useup(mon, otmp2);
            if ((otmp2 = which_armor(mon, W_ARMU)) != 0)
                m_useup(mon, otmp2);
        }
        type = -1; /* no saving throw wanted */
        break;     /* not ordinary damage */
    case ZT_DEATH:                              /* death */
        if (mon->data == &mons[PM_DEATH]) 
        {
            mon->mbasehpmax += mon->mbasehpmax / 2;
            if (mon->mbasehpmax > DEATH_MAX_HP_FROM_DEATH_RAY)
                mon->mbasehpmax = DEATH_MAX_HP_FROM_DEATH_RAY;
            update_mon_maxhp(mon);
            mon->mhp = mon->mhpmax;
            damage = 0;
            break;
        }
        if (resists_death(mon))
        {
            /* similar to player */
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        type = -1; /* so they don't get saving throws */
        damage = (double)mon->mhp + 1;
        if (out_flags_ptr)
            *out_flags_ptr |= (ZHITM_FLAGS_DEATH | ZHITM_FLAGS_HIDE_DAMAGE);
        break;
    case ZT_PETRIFICATION: 
        if (resists_ston(mon))
        {
            /* similar to player */
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        else
        {
            if (out_flags_ptr)
                *out_flags_ptr |= ZHITM_FLAGS_PETRIFICATION;
            damage = 0;  //PETRIFICATION_DUMMY_DAMAGE;
        }
        type = -1; /* so they don't get saving throws */
        break;
    case ZT_LIGHTNING:
        if (is_mon_immune_to_elec(mon)) 
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            /* can still blind the monster */
        }
        //allow_critical_strike = TRUE;
        /*
        tmp = d(nd, 6);
        if (spellcaster)
            tmp = spell_damage_bonus(tmp);
            
        */
        if (!resists_blnd(mon)
            && !(type > 0 && u.uswallow && mon == u.ustuck)) 
        {
            unsigned rnd_tmp = rnd(50);
            nonadditive_increase_mon_property(mon, BLINDED, rnd_tmp);
        }
        if (!rn2(3))
            (void) destroy_mitem(mon, WAND_CLASS, AD_ELEC);
        /* not actually possible yet */
        if (!rn2(3))
            (void) destroy_mitem(mon, RING_CLASS, AD_ELEC);
        break;
    case ZT_POISON_GAS:
        if (resists_poison(mon)) 
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        //allow_critical_strike = TRUE;
        //tmp = d(nd, 6);
        break;
    case ZT_ACID:
        if (is_mon_immune_to_acid(mon)) 
        {
            sho_shieldeff = TRUE;
            sho_hit_eff = FALSE;
            damage = 0;
            break;
        }
        //allow_critical_strike = TRUE;
        //tmp = d(nd, 6);
        if (!rn2(6))
            acid_damage(MON_WEP(mon));
        if (!rn2(6))
            erode_armor(mon, ERODE_CORRODE);
        break;
    }
    if (sho_shieldeff)
        m_shieldeff(mon);
    
#if 0
    if (origobj && objects[origobj->otyp].oc_class == WAND_CLASS && allow_critical_strike)
    {
        int skill_crit_chance = get_skill_critical_strike_chance(P_WAND, FALSE, FALSE, 0, TRUE, TRUE);
        if (skill_crit_chance > 0 && rn2(100) < skill_crit_chance)
        {
            if (out_flags_ptr)
                *out_flags_ptr |= ZHITM_FLAGS_CRITICAL_STRIKE;
            if (damage >= 0.0)
                damage *= 2.0;
            if (duration >= 0)
                duration *= 2;
        }
    }
#endif

    if (abstype == ZT_SLEEP)
    {
        int save_adj = 0;
        if (out_flags_ptr && (*out_flags_ptr & ZHITM_FLAGS_CRITICAL_STRIKE))
        {
            save_adj = -4;
        }
        sleep_eff = sleep_monst(mon, origobj, origmonst, !origobj ? rn1(5, 8) : duration, save_adj, NOTELL); // Duration 0 = permanent sleep
        sho_hit_eff = sleep_eff;
        if (out_flags_ptr && sleep_eff)
            *out_flags_ptr |= ZHITM_FLAGS_SLEEP;
    }

    if (out_flags_ptr && (*out_flags_ptr & ZHITM_FLAGS_PETRIFICATION)) /* caller starts delayed petrification */
        return damage;

    if (damage < 0)
        damage = 0; /* don't allow negative damage */

    debugpline3("zapped monster hp = %d (= %d - %d)", mon->mhp - (int)damage, mon->mhp, (int)damage);
    if(damage > 0)
        deduct_monster_hp(mon, damage);

    if (out_flags_ptr && !sho_hit_eff)
        *out_flags_ptr |= ZHITM_FLAGS_DO_NOT_SHOW_HIT_TILE;

    return damage;
}

static void
zhitu(int type, struct obj *origobj, struct monst *origmonst, int dmgdice, int dicesize, int dmgplus, const char *fltxt)
{
    int dam = 0, abstyp = abs(type);
    enum hit_tile_types hit_tile = HIT_GENERAL;
    char killername[BUFSZ * 2] = "";

    //Base damage here, set to zero, if not needed
    if (origobj)
    {
        dam = get_spell_damage(origobj->otyp, origobj->exceptionality, origmonst, &youmonst);
    }
    else
        dam = d(dmgdice, dicesize) + dmgplus;

    double damage = adjust_damage(dam, origmonst, &youmonst, (abstyp % 10) + 1, !(abstyp >= 20 && abstyp <= 39) ? ADFLAGS_SPELL_DAMAGE : ADFLAGS_NONE);
    if (origmonst && !origobj && is_buzztype_breath_weapon(type) && 
        ((abstyp % 10) == ZT_DISINTEGRATION || (abstyp % 10) == ZT_PETRIFICATION)
        )
    {
        /* Special case: Omit fltxt to avoid repetition: disintegrated/petrified by a black dragon's / gorgon's breath weapon */
        if (origmonst == &youmonst)
            Sprintf(killername, "%s own breath weapon", uhis());
        else
            Strcpy(killername, name_possessive(mon_monster_name(origmonst), "breath weapon"));
    }
    else if (fltxt)
    {
        if (origmonst)
        {
            const char* monst_name = x_monnam(origmonst, ARTICLE_A, (char*)0,
                (has_mname(origmonst) ? SUPPRESS_SADDLE : 0) | SUPPRESS_IT | SUPPRESS_HALLUCINATION | ADD_HALLUCINATION_DISTORTED,
                FALSE);

            if (origobj)
            {
                if (origmonst == &youmonst)
                    Sprintf(killername, "%s from %s own %s", fltxt, uhis(), killer_xname_flags(origobj, KXNFLAGS_NO_ARTICLE | KXNFLAGS_SPELL));
                else
                    Sprintf(killername, "%s from %s", fltxt, name_possessive_ex(monst_name, killer_xname_flags(origobj, KXNFLAGS_NO_ARTICLE | KXNFLAGS_SPELL), FALSE, 
                        origobj->oclass == WAND_CLASS ? "zapped by" : origobj->oclass == TOOL_CLASS && objects[origobj->otyp].oc_subtyp == TOOLTYPE_HORN ? "blown by" : "of"));
            }
            else
            {
                const char *noun = (const char *)0;
                boolean has_from = FALSE;

                if (is_buzztype_breath_weapon(type)) 
                {
                    noun = "breath weapon";
                    has_from = TRUE;
                } 
                else if (is_buzztype_eyestalk(type)) 
                {
                    noun = "eyestalk";
                    has_from = TRUE;
                } 
                else 
                {
                    noun = fltxt;
                }

                if (origmonst == &youmonst) 
                {
                    if (has_from)
                        Sprintf(killername, "%s from %s own %s", fltxt, uhis(), noun);
                    else
                        Sprintf(killername, "%s own %s", uhis(), noun);
                }
                else 
                {
                    if (has_from)
                        Sprintf(killername, "%s from %s", fltxt, name_possessive(monst_name, noun));
                    else
                        Sprintf(killername, "%s cast by %s", noun, monst_name);
                }
            }
        }
        else
        {
            Strcpy(killername, fltxt);
        }
    }
    else
    {
        if (origmonst)
        {
            Strcpy(killername, mon_monster_name(origmonst));
        }
        else
            Strcpy(killername, "");
    }

    switch (abstyp % 10) 
    {
    case ZT_MAGIC_MISSILE:
        if (Magic_missile_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_REFLECTS);
            u_shieldeff(); // shieldeff(sx, sy);
            damage = 0;
            pline_The_ex(ATR_NONE, CLR_MSG_SUCCESS, "missiles bounce off!");
        } 
        else 
        {
            //dam = d(nd, 6);
            exercise(A_STR, FALSE);
        }
        break;
    case ZT_FIRE:
        hit_tile = HIT_ON_FIRE;
        if (Fire_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff(); // shieldeff(sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "don't feel hot!");
            ugolemeffects(AD_FIRE, damage);
            damage = 0;
        }
        else 
        {
            //dam = d(nd, 6);
        }
        burn_away_slime();
        if (burnarmor(&youmonst))
        { /* "body hit" */
            if (!rn2(3))
                destroy_item(POTION_CLASS, AD_FIRE);
            if (!rn2(3))
                destroy_item(SCROLL_CLASS, AD_FIRE);
            if (!rn2(5))
                destroy_item(SPBOOK_CLASS, AD_FIRE);
            destroy_item(FOOD_CLASS, AD_FIRE);
            item_destruction_hint(AD_FIRE, TRUE);
        }
        break;
    case ZT_COLD:
        hit_tile = HIT_FROZEN;
        if (Cold_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff(); // shieldeff(sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "don't feel cold.");
            ugolemeffects(AD_COLD, damage);
            damage = 0;
        } 
        else 
        {
            //dam = d(nd, 6);
        }
        if (!rn2(3))
        {
            destroy_item(POTION_CLASS, AD_COLD);
            item_destruction_hint(AD_COLD, TRUE);
        }
        break;
    case ZT_SLEEP:
        damage = 0;
        if (Sleep_resistance)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff();
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "don't feel sleepy.");
        }
        else 
        {
            display_u_being_hit(HIT_SLEEP, 0, 0UL);
            fall_asleep(-rn1(5, 8), TRUE); /* sleep ray */
            newsym_with_flags(u.ux, u.uy, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS_AND_FLAGS);
        }
        break;
    case ZT_DISINTEGRATION:
        damage = 0;
        if (Disint_resistance || is_incorporeal(youmonst.data) || Invulnerable) // || (magic_resistance_success && !(abstyp >= 20 && abstyp <= 39))
        {                    // if (abstyp == ZT_BREATH(ZT_DISINTEGRATION)) {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "are not disintegrated.");
            break;
        }
        else if (uarms)
        {
            /* destroy shield; other possessions are safe */
            (void) destroy_arm(uarms);
            break;
        } 
        else if (uarm) 
        {
            /* destroy suit; if present, cloak and robe go too */
            if (uarmc)
                (void) destroy_arm(uarmc);
            if (uarmo)
                (void)destroy_arm(uarmo);
            (void) destroy_arm(uarm);
            break;
        }
        /* no shield or suit, you're dead; wipe out cloak
            and/or shirt in case of life-saving or bones */
        if (uarmc)
            (void) destroy_arm(uarmc);
        if (uarmo)
            (void)destroy_arm(uarmo);
        if (uarmu)
            (void) destroy_arm(uarmu);
        killer.hint_idx = HINT_KILLED_DISINTEGRATION_RAY;
        killer.format = KILLED_BY_AN;
        Strcpy(killer.name, killername);
        /* when killed by disintegration attack, don't leave corpse */
        u.ugrave_arise = (abstyp % 10 == ZT_DISINTEGRATION) ? -3 : NON_PM;
        display_u_being_hit(HIT_DISINTEGRATED, 0, 0UL);
        done(DISINTEGRATION);
        return; /* lifesaved */
    case ZT_DEATH:
        damage = 0;
        if (resists_death(&youmonst) || Death_resistance || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff(); // (sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "seem unaffected.");
            break;
        }
#if 0
        else if ((Antimagic || check_magic_resistance_and_inflict_damage(&youmonst, origobj, 12, 0, 0, NOTELL)) 
            && !(abstyp >= 20 && abstyp <= 39)) /* Antimagic does not work breath weapons and eyestalks, just spells and wands */
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            shieldeff(sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "aren't affected.");
            break;
        }
#endif
        killer.format = KILLED_BY_AN;
        Strcpy(killer.name, killername);
        killer.hint_idx = HINT_KILLED_DEATH_RAY;
        display_u_being_hit(HIT_DEATH, 0, 0UL);
        done(DIED);
        return; /* lifesaved */
    case ZT_PETRIFICATION:
        damage = 0;
        if (Stoned || Stone_resistance)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff(); // shieldeff(sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "aren't affected.");
        }
        else
        {
            display_u_being_hit(HIT_PETRIFIED, 0, 0UL);
            if (Stoned)
            {
                if ((Stoned & TIMEOUT) > 1)
                {
                    Stoned = Stoned - 1;
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "feel a bit more stiff.");
                }
                else
                {
                    play_sfx_sound(SFX_GENERAL_UNAFFECTED);
                    You_ex(ATR_NONE, CLR_MSG_SUCCESS, "aren't affected.");
                }
            }
            else if (poly_when_stoned(youmonst.data) && polymon(PM_STONE_GOLEM))
            {
                //Nothing more
            }
            else
            {
                int kformat = KILLED_BY_AN;
                char kname[BUFSZ];
                Strcpy(kname, killername);
                make_stoned((long)DELAYED_PETRIFICATION_TURNS, (char*)0, kformat, kname, HINT_KILLED_PETRIFICATION_RAY);
            }
        }
        return;
    case ZT_LIGHTNING:
        hit_tile = HIT_ELECTROCUTED;
        if (Shock_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            u_shieldeff(); // shieldeff(sx, sy);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "aren't affected.");
            ugolemeffects(AD_ELEC, damage);
            damage = 0;
        } 
        else 
        {
            //dam = d(nd, 6);
            exercise(A_CON, FALSE);
        }
        if (!rn2(3))
            destroy_item(WAND_CLASS, AD_ELEC);
        if (!rn2(3))
            destroy_item(RING_CLASS, AD_ELEC);
        item_destruction_hint(AD_ELEC, TRUE);
        clear_bypasses();
        break;
    case ZT_POISON_GAS:
        damage = 0;
        poisoned("blast", A_DEX, "poisoned blast", 15, FALSE, dmgdice ? dmgdice : 4, origmonst);
        break;
    case ZT_ACID:
        hit_tile = HIT_SPLASHED_ACID;
        if (Acid_immunity || Invulnerable)
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            pline_The_ex(ATR_NONE, CLR_MSG_SUCCESS, "%s doesn't hurt.", hliquid("acid"));
            damage = 0;
        }
        else 
        {
            pline_The("%s burns!", hliquid("acid"));
            //dam = d(nd, 6);
            exercise(A_STR, FALSE);
        }
        /* using two weapons at once makes both of them more vulnerable */
        if (!rn2(u.twoweap ? 3 : 6))
            acid_damage(uwep);
        if (u.twoweap && uarms && !rn2(3))
            acid_damage(uarms);
        if (!rn2(6))
            erode_armor(&youmonst, ERODE_CORRODE);
        break;
    }

    /* Half_spell_damage protection yields half-damage for wands & spells,
       including hero's own ricochets; breath attacks do full damage */
    //if (dam && Half_spell_damage && !(abstyp >= 20 && abstyp <= 29))
    //    dam = (dam + 1) / 2;
    if (damage > 0)
    {
        int hpbefore = Upolyd ? u.mh : u.uhp;
        losehp(damage, killername, KILLED_BY_AN);
        int hpafter = Upolyd ? u.mh : u.uhp;
        int damagedealt = hpbefore - hpafter;
        if (damagedealt > 0)
        {
            You_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_red1, "sustain %d damage!", damagedealt);
            display_u_being_hit(hit_tile, damagedealt, 0UL);
        }
    }
    return;
}

/*
 * Parameters:
 *   give_feedback: caller needs to decide about visibility checks
 */
/*
 * burn objects (such as scrolls and spellbooks) on floor
 * at position x,y; return the number of objects burned
 */
int
burn_floor_objects(int x, int y, boolean give_feedback, boolean u_caused)
{
    struct obj *obj, *obj2;
    int64_t i, scrquan, delquan;
    char buf1[BUFSZ], buf2[BUFSZ];
    int64_t cnt = 0;

    for (obj = level.objects[x][y]; obj; obj = obj2) 
    {
        obj2 = obj->nexthere;
        if (obj->oclass == SCROLL_CLASS || obj->oclass == SPBOOK_CLASS
            || (obj->oclass == FOOD_CLASS
                && obj->otyp == GLOB_OF_GREEN_SLIME))
        {
            if (oresist_fire(obj) || obj_resists(obj, 2, 100))
                continue;
            scrquan = obj->quan; /* number present */
            delquan = 0L;        /* number to destroy */
            for (i = scrquan; i > 0L; i--)
                if (!rn2(3))
                    delquan++;

            if (delquan) 
            {
                /* save name before potential delobj() */
                if (give_feedback) 
                {
                    obj->quan = 1L;
                    Strcpy(buf1, (x == u.ux && y == u.uy)
                                     ? xname(obj)
                                     : distant_name(obj, xname));
                    obj->quan = 2L;
                    Strcpy(buf2, (x == u.ux && y == u.uy)
                                     ? xname(obj)
                                     : distant_name(obj, xname));
                    obj->quan = scrquan;
                }
                /* useupf(), which charges, only if hero caused damage */
                debugprint("burn_floor_objects: %d", obj->otyp);
                if (u_caused)
                    useupf_with_flags(obj, delquan, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                else if (delquan < scrquan)
                    obj->quan -= delquan;
                else
                    delobj_with_flags(obj, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                cnt += delquan;
                if (give_feedback)
                {
                    if (delquan > 1L)
                        pline("%lld %s burn.", (long long)delquan, buf2);
                    else
                        pline("%s burns.", An(buf1));
                }
            }
        }
    }
    return (int)cnt;
}

/* will zap/spell/breath attack score a hit against armor class `ac'? */
static int
zap_hit(int ac, int type, struct obj *origobj, struct monst *origmonst)
{
    int chance = rn2(20);
    int dex_bonus = origobj ? m_spell_hit_dex_bonus(origmonst, origobj->otyp) : 0;
    int spell_bonus = origobj && origobj->oclass == SPBOOK_CLASS ? m_spell_hit_skill_bonus(origmonst, origobj->otyp) : 0;
    int wand_bonus = origobj && origobj->oclass == WAND_CLASS ? m_wand_hit_skill_bonus(origmonst, origobj->otyp) : 0;
    int accuracy_bonus = type >=0 ? u.uhitinc : 0;

    /* small chance for naked target to avoid being hit */
    if (!chance)
        return 4 + rnd(10) < ac + spell_bonus + wand_bonus + accuracy_bonus;

    /* very high armor protection does not achieve invulnerability */
    ac = AC_VALUE(ac);

    return (7 - chance < ac + dex_bonus + spell_bonus + wand_bonus + accuracy_bonus);
}

boolean
check_rider_disintegration(struct monst *mon, const char *fltxt)
{
    /* Rider non-disintegration */
    if (mon && is_rider(mon->data))
    {
        if (canseemon(mon))
        {
            if(fltxt && strcmp(fltxt, ""))
                hit(fltxt, mon, ".", -1, "");

            play_sfx_sound_at_location(SFX_DISINTEGRATE, mon->mx, mon->my);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s disintegrates.", Monnam(mon));
            pline_ex(ATR_NONE, CLR_MSG_MYSTICAL, "%s reintegrates before your %s!",
                Monnam_possessive(mon, "body"),
                (eyecount(youmonst.data) == 1)
                ? body_part(EYE)
                : makeplural(body_part(EYE)));
            pline_ex(ATR_NONE, CLR_MSG_MYSTICAL, "%s resurrects!", Monnam(mon));
        }
        mon->mhp = mon->mhpmax;
        return TRUE;
    }
    return FALSE;
}


boolean
check_rider_death_absorption(struct monst *mon, const char *fltxt)
{
    /* Death gets stronger */
    if (mon && mon->data == &mons[PM_DEATH])
    {
        if (canseemon(mon)) 
        {
            if (fltxt && strcmp(fltxt, ""))
                hit(fltxt, mon, ".", -1, "");

            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s absorbs the deadly magics!", Monnam(mon));
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "It seems even stronger than before.");
        }
        mon->mbasehpmax += mon->mbasehpmax / 2;
        if (mon->mbasehpmax > DEATH_MAX_HP_FROM_DEATH_RAY)
            mon->mbasehpmax = DEATH_MAX_HP_FROM_DEATH_RAY;
        update_mon_maxhp(mon);
        mon->mhp = mon->mhpmax;
        return TRUE;
    }
    return FALSE;
}


/*
 * Parameters:
 *   type: hero vs other
 */
void
maybe_disintegrate_mon(struct monst *mon, int type, const char *fltxt)
{
    if (!mon || DEADMONSTER(mon))
        return;

    /* Rider non-disintegration */
    if (check_rider_disintegration(mon, fltxt))
    {
        /* No further action */
    }
    else if (resists_disint(mon))
    {
        /* should never get here if the resistance and magic resistance are properly checked earlier */
        if (canspotmon(mon))
        {
            play_sfx_sound_at_location(SFX_GENERAL_UNAFFECTED, mon->mx, mon->my);
            m_shieldeff(mon);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is unaffected!", Monnam(mon));
        }
    }
    else
    {
        disintegrate_mon(mon, type, fltxt);
    }

}

/*
 * Parameters:
 *   type: hero vs other
 */
void
disintegrate_mon(struct monst *mon, int type, const char *fltxt)
{
    if (!mon)
        return;

    struct obj *otmp, *otmp2, *m_amulet = mlifesaver(mon);

    play_sfx_sound_at_location(SFX_DISINTEGRATE, mon->mx, mon->my);

    if (canseemon(mon)) 
    {
        if (!m_amulet)
        {
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is disintegrated!", Monnam(mon));
            display_m_being_hit(mon, HIT_DISINTEGRATED, 0, 0UL, FALSE);
        }
        else
            hit(fltxt, mon, "!", -1, "");
    }
    
    for (otmp = mon->minvent; otmp; otmp = otmp2) 
    {
        otmp2 = otmp->nobj;
        /* note: worn amulet of life saving must be preserved in order to operate */
        if (!oresist_disintegration(otmp) && otmp != m_amulet) 
        {
            if (otmp->owornmask) 
            {
                /* in case monster's life gets saved */
                mon->worn_item_flags &= ~otmp->owornmask;
                if (otmp->owornmask & W_WEP)
                    setmnotwielded(mon, otmp);
                /* also dismounts hero if this object is steed's saddle */
                otmp->owornmask = 0L;
                update_all_mon_statistics(mon, TRUE);
                if (mon == u.usteed && otmp->otyp == SADDLE)
                    dismount_steed(DISMOUNT_FELL);
            }
            debugprint("disintegrate_mon: %d", otmp->otyp);
            obj_extract_self(otmp);
            obfree(otmp, (struct obj *) 0);
        }
    }

    if (type < 0)
        monkilled(mon, (char*)0, abs(type) + 1, XKILL_NOCORPSE | XKILL_DISINTEGRATED);
    else
        xkilled(mon, XKILL_NOMSG | XKILL_NOCORPSE | XKILL_DISINTEGRATED);
}

/*
 * Parameters:
 *   origobj: Originating item or spell, null if breath weapon
 *   origmonst: Originating monst, null if god, trap, etc.
 *   dmgdice, dicesize, dmgplus: Damage ndd+p, used only for breath weapons
 */
void
buzz(int type, struct obj *origobj, struct monst *origmonst, int dmgdice, int dicesize, int dmgplus, xchar sx, xchar sy, int dx, int dy)
{
    dobuzz(type, origobj, origmonst, dmgdice, dicesize, dmgplus, sx, sy, dx, dy, TRUE);
}

boolean
is_buzztype_breath_weapon(int type)
{
    if (abs(type) >= 20 && abs(type) < 30)
        return TRUE;

    return FALSE;
}

boolean
is_buzztype_eyestalk(int type)
{
    if (abs(type) >= 30 && abs(type) < 40)
        return TRUE;

    return FALSE;
}

/*
 * Parameters:
 *   origobj: Originating item or spell, null if breath weapon
 *   origmonst: Originating monst, null if god, trap, etc.
 *   dmgdice, dicesize, dmgplus: Damage ndd+p, used only for breath weapons
 *   say: Announce out of sight hit/miss events if true
 */
/*
 * type ==   0 to   9 : you shooting a wand
 * type ==  10 to  19 : you casting a spell
 * type ==  20 to  29 : you breathing as a monster
 * type ==  30 to  39 : you firing an eyestalk as a monster
 * type == -10 to -19 : monster casting spell
 * type == -20 to -29 : monster breathing at you
 * type == -30 to -39 : monster firing an eyestalk
 * type == -40 to -49 : monster shooting a wand
 * called with dx = dy = 0 with vertical bolts
 */
void
dobuzz(int type, struct obj *origobj, struct monst *origmonst, int dmgdice, int dicesize, int dmgplus, xchar sx, xchar sy, int dx, int dy, boolean say)
{
    int i, range, abstype = abs(type) % NUM_ZAP;
    xchar lsx = 0, lsy = 0;
    struct monst *mon;
    coord save_bhitpos;
    boolean shopdamage = FALSE;
    const char *fltxt;
    struct obj *otmp;
    uchar zhitm_out_flags = 0;
    int zaptype = 0;
    struct obj origobj_copy = origobj ? *origobj : zeroobj; /* Informatin copied here in the case origobj gets destroyed during buzz */

    zaptype = abstype + (abs(type) >= 20 && abs(type) < 30 ? NUM_ZAP : 0); /* Breathing has a different glyph */

    //Define if explosion effect
    boolean isexplosioneffect = FALSE;
    if (origobj && objects[origobj->otyp].oc_aflags & S1_SPELL_EXPLOSION_EFFECT) // (type == ZT_SPELL(ZT_FIRE));
        isexplosioneffect = TRUE;
    int soundset_id = zaptype;
    fltxt = origobj && object_uses_spellbook_wand_flags_and_properties(origobj) && (OBJ_CONTENT_NAME(origobj->otyp) || origobj->oclass == SPBOOK_CLASS) ?
        (OBJ_CONTENT_NAME(origobj->otyp) && strcmp(OBJ_CONTENT_NAME(origobj->otyp), "") ? OBJ_CONTENT_NAME(origobj->otyp) : OBJ_NAME(objects[origobj->otyp])) 
        : flash_types[(type <= -40) ? abstype : abs(type)];

    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_CREATE, sx, sy);
    
    if (u.uswallow)
    {
        double damage = 0;

        if (type < 0)
            return;
        damage = zhitm(u.ustuck, type, origobj ? &origobj_copy : 0, origmonst, dmgdice, dicesize, dmgplus, &otmp, &zhitm_out_flags);

        if (!u.ustuck)
            u.uswallow = 0;
        else
            pline("%s rips into %s%s", The(fltxt), mon_nam(u.ustuck),
                  exclam((int)damage));

        /* Using disintegration from the inside only makes a hole... */
        if (zhitm_out_flags & ZHITM_FLAGS_DISINTEGRATION)
        {
            u.ustuck->mhp = 0;
        }
        else if (zhitm_out_flags & ZHITM_FLAGS_PETRIFICATION)
        {
            start_delayed_petrification(u.ustuck, TRUE);
            damage = 0;
        }
        if (DEADMONSTER(u.ustuck))
            killed(u.ustuck);
        return;
    }
    if (type < 0)
        newsym(u.ux, u.uy);
    range = (!origobj || objects[origobj_copy.otyp].oc_spell_range <= 0) ? rn1(7, 7) : (int)objects[origobj_copy.otyp].oc_spell_range;
    if (dx == 0 && dy == 0)
        range = 1;
    save_bhitpos = bhitpos;

    /* Start the zap */
    int framenum = 1;
    int anim_intervals = 0;
    context.zap_aggregate_intervals_to_wait_until_end = 0UL;
    context.zap_aggregate_intervals_to_wait_until_action = 0UL;
    for (i = 0; i < MAX_PLAYED_ZAP_ANIMATIONS; i++)
    {
        toggle_animation_timer(ANIMATION_TIMER_ZAP, i, FALSE, 0, 0, 0, 0UL);
        context.zap_animation_counter_on[i] = FALSE;
        //context.zap_animation_counter[i] = 0L;
        context.zap_animation_x[i] = 0;
        context.zap_animation_y[i] = 0;
    }
    enum animation_types anim = zap_type_definitions[zaptype].animation;
    boolean playing_anim = (iflags.using_gui_tiles && anim > 0 && animations[anim].play_type == ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY);
    if (playing_anim)
    {
        framenum = animations[anim].number_of_frames + (animations[anim].main_tile_use_style != ANIMATION_MAIN_TILE_IGNORE ? 1 : 0);
        anim_intervals = framenum * animations[anim].intervals_between_frames;
    }
    int zap_tile_count = 0;
    boolean first_tile_found = FALSE;
    //int prev_anim_counter_idx = -1;

    start_ambient_ray_sound_at_location(soundset_id, sx, sy);
    tmp_at(DISP_BEAM, zapdir_to_glyph(dx, dy, zaptype)); //abstype => zaptype

    while (range-- > 0)
    {
        lsx = sx;
        sx += dx;
        lsy = sy;
        sy += dy;

        if (!isok(sx, sy) || levl[sx][sy].typ == STONE)
            goto make_bounce;

        mon = m_at(sx, sy);
        if (cansee(sx, sy))
        {
            /* reveal/unreveal invisible monsters before tmp_at() */
            if (mon && !canspotmon(mon))
                map_invisible(sx, sy);
            else if (!mon)
                (void) unmap_invisible(sx, sy);

            if (ZAP_POS(levl[sx][sy].typ)
                || (isok(lsx, lsy) && cansee(lsx, lsy)))
            {
                if (playing_anim)
                {
                    int used_count = min(zap_tile_count, MAX_PLAYED_ZAP_ANIMATIONS);
                    int idx = 0;
                    boolean use_old = FALSE;
                    for (idx = 0; idx < used_count; idx++)
                    {
                        if (context.zap_animation_counter_on[idx] == TRUE && context.zap_animation_x[idx] == sx && context.zap_animation_y[idx] == sy)
                        {
                            use_old = TRUE;
                            break;
                        }
                    }

                    context.zap_animation_x[idx] = sx;
                    context.zap_animation_y[idx] = sy;
                    //context.zap_animation_counter[idx] = 0L;
                    context.zap_animation_counter_on[idx] = TRUE;
                    context.zap_aggregate_intervals_to_wait_until_action = 0UL;
                    context.zap_aggregate_intervals_to_wait_until_end = anim_intervals;
                    toggle_animation_timer(ANIMATION_TIMER_ZAP, idx, TRUE, sx, sy, 0, 0UL);

                    if (animations[anim].action_execution_frame > 0)
                    {
                        int64_t intervals_to_execution = (int64_t)(animations[anim].action_execution_frame * animations[anim].intervals_between_frames);
#if 0
                        if (prev_anim_counter_idx > -1 && context.zap_animation_counter_on[prev_anim_counter_idx])
                        {
                            int64_t diff = context.zap_animation_counter[prev_anim_counter_idx] - intervals_to_execution -1; // -1;
                            if (abs((int)diff) <= 3) /* Extra check that something else is not going on */
                            {
                                context.zap_animation_counter[prev_anim_counter_idx] -= diff;
                            }
                        }
#endif
                        context.zap_aggregate_intervals_to_wait_until_action = (uint64_t)intervals_to_execution;
                    }

                    //prev_anim_counter_idx = idx;

                    if(!use_old)
                        zap_tile_count++;
                }
                remove_glyph_buffer_layer_flags(sx, sy, LFLAGS_ZAP_TRAILING_EDGE, 0UL);
                if (!first_tile_found)
                {
                    add_glyph_buffer_layer_flags(sx, sy, LFLAGS_ZAP_TRAILING_EDGE, 0UL);
                    first_tile_found = TRUE;
                }
                remove_glyph_buffer_layer_flags(lsx, lsy, LFLAGS_ZAP_LEADING_EDGE, 0UL);
                add_glyph_buffer_layer_flags(sx, sy, LFLAGS_ZAP_LEADING_EDGE, 0UL);
                tmp_at(sx, sy);
                force_redraw_at(sx, sy);
                if (animations[anim].sound_play_frame > 0)
                {
                    delay_output_intervals((int)animations[anim].sound_play_frame * animations[anim].intervals_between_frames);
                }
                update_ambient_ray_sound_to_location(soundset_id, sx, sy);
            }
        }
        else
        {
            if (playing_anim)
            {
                /* Wait as though the zap would be going forward */
                if (animations[anim].action_execution_frame > 0)
                {
                    int64_t intervals_to_execution = (int64_t)(animations[anim].action_execution_frame * animations[anim].intervals_between_frames);
#if 0
                    if (prev_anim_counter_idx > -1 && context.zap_animation_counter_on[prev_anim_counter_idx])
                    {
                        int64_t diff = context.zap_animation_counter[prev_anim_counter_idx] - intervals_to_execution - 1;
                        if (abs((int)diff) <= 3) /* Extra check that something else is not going on */
                        {
                            context.zap_animation_counter[prev_anim_counter_idx] -= diff;
                        }
                    }
#endif
                    context.zap_aggregate_intervals_to_wait_until_action = (uint64_t)intervals_to_execution;
                }
                if (animations[anim].sound_play_frame > 0)
                {
                    delay_output_intervals((int)animations[anim].sound_play_frame * animations[anim].intervals_between_frames);
                }
            }
            update_ambient_ray_sound_to_location(soundset_id, sx, sy);
        }

        /* hit() and miss() need bhitpos to match the target */
        bhitpos.x = sx, bhitpos.y = sy;
        /* Fireballs only damage when they explode */
        if (!isexplosioneffect) //type != ZT_SPELL(ZT_FIRE)) {
        {
            context.global_newsym_flags = NEWSYM_FLAGS_KEEP_OLD_ZAP_GLYPH;
            range += zap_over_floor(sx, sy, type, &shopdamage, 0);
            context.global_newsym_flags = 0UL;
            /* zap with fire -> melt ice -> drown monster, so monster
               found and cached above might not be here any more */
            mon = m_at(sx, sy);
        }

        if (mon)
        {
            /* Ray hits a monster */
            
            if (isexplosioneffect) //type == ZT_SPELL(ZT_FIRE))
                break;
            
            if (type >= 0)
                mon->mstrategy &= ~STRAT_WAITMASK;

        buzzmonst:
            
            notonhead = (mon->mx != bhitpos.x || mon->my != bhitpos.y);
            context.global_newsym_flags = NEWSYM_FLAGS_KEEP_OLD_ZAP_GLYPH;
            if (zap_hit(find_mac(mon), type, origobj ? &origobj_copy : 0, origmonst))
            {
                if (mon_reflects(mon, (char *) 0))
                {
                    /* Ray is reflected */
                    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_BOUNCE, mon->mx, mon->my);
                    tmp_at(DISP_CHANGE, zapbounce_to_glyph(dx, dy, -dx, -dy, zaptype));
                    tmp_at(sx, sy);
                    if (cansee(mon->mx, mon->my))
                    {
                        hit(fltxt, mon, exclam(0), -1, "");
                        play_sfx_sound_at_location(SFX_GENERAL_REFLECTS, mon->mx, mon->my);
                        m_shieldeff(mon);
                        (void) mon_reflects(mon, "But it reflects from %s!");
                    }
                    dx = -dx;
                    dy = -dy;
                    tmp_at(DISP_CHANGE, zapdir_to_glyph(dx, dy, zaptype));
                }
                else 
                {
                    /* Ray is not reflected */
                    //boolean mon_could_move = mon_can_move(mon);
                    
                    /* Ray does damage and actually reduces mon's hit points */
                    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_HIT_MONSTER, mon->mx, mon->my);
                    double damage = zhitm(mon, type, origobj ? &origobj_copy : 0, origmonst, dmgdice, dicesize, dmgplus, &otmp, &zhitm_out_flags);
                    boolean show_hit_tile = TRUE;
                    if (zhitm_out_flags & ZHITM_FLAGS_DO_NOT_SHOW_HIT_TILE)
                    {
                        show_hit_tile = FALSE;
                    }

                    /* Normal hit text */
                    if (say || canseemon(mon))
                    {
                        boolean hide_damage = !!(zhitm_out_flags & ZHITM_FLAGS_HIDE_DAMAGE);
                        boolean is_crit = !!(zhitm_out_flags & ZHITM_FLAGS_CRITICAL_STRIKE);
                        enum hit_tile_types htile = get_hit_tile_by_adtyp(abstype + 1);
                        if (htile == HIT_GENERAL && is_crit)
                            htile = HIT_CRITICAL;

                        hit_with_hit_tile(fltxt, mon, exclam((int)ceil(damage)), hide_damage ? 0 : (int)ceil(damage), is_crit ? " critically" : "", htile, show_hit_tile);
                    }

                    /* Rider non-disintegration */
                    if (abstype == ZT_DISINTEGRATION && check_rider_disintegration(mon, fltxt))
                    {
                        break; /* Out of while loop */
                    }

                    /* Death grows stronger */
                    if (abstype == ZT_DEATH && mon->mnum == PM_DEATH)
                    {
                        if (canseemon(mon)) 
                        {
                            hit(fltxt, mon, ".", -1, "");
                            pline("%s absorbs the deadly %s!", Monnam(mon),
                                type == ZT_BREATH(ZT_DEATH) ? "blast"
                                : "ray");
                            pline("It seems even stronger than before.");
                        }
                    }

                    /* Disintegrate */
                    if (zhitm_out_flags & ZHITM_FLAGS_DISINTEGRATION)
                    { /* disintegration */
                        disintegrate_mon(mon, type, fltxt);
                    }
                    else if (DEADMONSTER(mon)) 
                    {
                        /* Already dead monsters */
                        if (type < 0)
                        {
                            /* mon has just been killed by another monster */
                            monkilled(mon, fltxt, abstype + 1, 0);
                        } 
                        else 
                        {
                            int xkflags = XKILL_GIVEMSG; /* killed(mon); */

                            /* killed by hero; we know 'type' isn't negative;
                               if it's fire, highly flammable monsters leave
                               no corpse; don't bother reporting that they
                               "burn completely" -- unnecessary verbosity */
                            if ((abstype == ZT_FIRE)
                                /* paper golem or straw golem */
                                && completelyburns(mon->data))
                                xkflags |= XKILL_NOCORPSE;
                            xkilled(mon, xkflags);
                        }
                    }
                    else
                    {
                        /* Disintegration ray hit a piece of armor, otmp */
                        if (otmp)
                        {
                            /* some armor was destroyed; no damage done */
                            play_sfx_sound_at_location(SFX_DISINTEGRATE, mon->mx, mon->my);
                            if (canseemon(mon))
                                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is disintegrated!",
                                      Monnam_possessive_ex(mon, distant_name(otmp, xname), "worn by"));
                            m_useup(mon, otmp);
                        }
                        if (zhitm_out_flags & ZHITM_FLAGS_SLEEP) // (mon_could_move && !mon_can_move(mon)) /* ZT_SLEEP */
                            slept_monst(mon);
                        if (zhitm_out_flags & ZHITM_FLAGS_PETRIFICATION)
                            start_delayed_petrification(mon, TRUE);
                    }
                    tmp_at(sx, sy);
                    force_redraw_at(sx, sy);
                    flush_screen(1);
                }
                range -= 2;
            } 
            else 
            {
                if (say || canseemon(mon))
                    miss(fltxt, mon);
            }
            context.global_newsym_flags = 0UL;
        } 
        else if (sx == u.ux && sy == u.uy && range >= 0) 
        {
            /* Ray hits you or your steed */
            nomul(0);
            context.global_newsym_flags = NEWSYM_FLAGS_KEEP_OLD_ZAP_GLYPH;
            if (u.usteed && !rn2(3) && !mon_reflects(u.usteed, (char *) 0))
            {
                mon = u.usteed;
                context.global_newsym_flags = 0UL;
                goto buzzmonst;
            } 
            else if (zap_hit((int) u.uac, -1, (struct obj*)0, origmonst)) /* No accuracy or skill bonus for hitting yourself */
            {
                range -= 2;
                pline("%s hits you!", The(fltxt));
                if (Reflecting) 
                {
                    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_BOUNCE, sx, sy);
                    tmp_at(DISP_CHANGE, zapbounce_to_glyph(dx, dy, -dx, -dy, zaptype));
                    tmp_at(sx, sy);
                    play_sfx_sound(SFX_GENERAL_REFLECTS);
                    if (!Blind)
                    {
                        (void) ureflects("But %s reflects from your %s!", "it");
                    } else
                        pline_ex(ATR_NONE, CLR_MSG_SUCCESS, "For some reason you are not affected.");
                    dx = -dx;
                    dy = -dy;
                    u_shieldeff(); // shieldeff(sx, sy);
                    tmp_at(DISP_CHANGE, zapdir_to_glyph(dx, dy, zaptype));
                }
                else 
                {
                    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_HIT_MONSTER, sx, sy);
                    zhitu(type, origobj ? &origobj_copy : 0, origmonst, dmgdice, dicesize, dmgplus, fltxt);
                }
            } 
            else if (!Blind) 
            {
                play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_WHIZZES_BY_YOU, sx, sy);
                pline("%s whizzes by you!", The(fltxt));
            }
            else if (abstype == ZT_LIGHTNING)
            {
                play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_WHIZZES_BY_YOU, sx, sy);
                Your("%s tingles.", body_part(ARM));
            }

            /* Special effects */
            if (abstype == ZT_LIGHTNING)
            {
                if (origobj)
                {
                    int64_t dam = (int64_t)get_spell_damage(origobj_copy.otyp, origobj_copy.exceptionality, origmonst, &youmonst);
                    (void)flashburn(dam);
                }
                else
                    (void)flashburn((int64_t)d(dmgdice, dicesize) + dmgplus);
            }

            stop_occupation();
            nomul(0);
            context.global_newsym_flags = 0UL;
        }

        if (!ZAP_POS(levl[sx][sy].typ)
            || (closed_door(sx, sy) && range >= 0)) 
        {
            uchar rmn;
            boolean fireball = FALSE;
            int bchance = 0;
            int bounce = 0;

        make_bounce:
            bchance = (!isok(sx, sy) || levl[sx][sy].typ == STONE) ? 10
                : (In_mines(&u.uz) && IS_WALL(levl[sx][sy].typ)) ? 20
                : 75;

            bounce = 0;

            fireball = isexplosioneffect;

            if ((--range > 0 && isok(lsx, lsy) && cansee(lsx, lsy))
                || fireball)
            {
                if (Is_airlevel(&u.uz))
                { /* nothing to bounce off of */
                    pline_The("%s vanishes into the aether!", fltxt);
                    if (fireball)
                        isexplosioneffect = FALSE; /* the pending explosion goes with it */
                    break;
                }
                else if (fireball) 
                {
                    sx = lsx;
                    sy = lsy;
                    break; /* fireballs explode before the obstacle */
                }
                else
                {
                    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_BOUNCE, lsx, lsy);
                    pline_The("%s bounces!", fltxt);
                }
            }

            if (!dx || !dy || !rn2(bchance))
            {
                dx = -dx;
                dy = -dy;
                tmp_at(DISP_CHANGE, zapbounce_to_glyph(-dx, -dy, dx, dy, zaptype));
                tmp_at(sx, sy);
                tmp_at(DISP_CHANGE, zapdir_to_glyph(dx, dy, zaptype));
            } 
            else 
            {
                int orig_dx = dx, orig_dy = dy;
                if (isok(sx, lsy) && ZAP_POS(rmn = levl[sx][lsy].typ)
                    && !closed_door(sx, lsy)
                    && (IS_ROOM(rmn) || (isok(sx + dx, lsy)
                                         && ZAP_POS(levl[sx + dx][lsy].typ))))
                    bounce = 1;
                if (isok(lsx, sy) && ZAP_POS(rmn = levl[lsx][sy].typ)
                    && !closed_door(lsx, sy)
                    && (IS_ROOM(rmn) || (isok(lsx, sy + dy)
                                         && ZAP_POS(levl[lsx][sy + dy].typ))))
                    if (!bounce || rn2(2))
                        bounce = 2;

                switch (bounce)
                {
                case 0:
                    dx = -dx;
                    /*FALLTHRU*/
                case 1:
                    dy = -dy;
                    break;
                case 2:
                    dx = -dx;
                    break;
                }

                if (bounce >= 0)
                {
                    tmp_at(DISP_CHANGE, zapbounce_to_glyph(orig_dx, orig_dy, dx, dy, zaptype));
                    tmp_at(sx, sy);
                }
                tmp_at(DISP_CHANGE, zapdir_to_glyph(dx, dy, zaptype));  //abstype changed to zaptype
            }
        }

        if (iflags.using_gui_tiles)
        {
            if (playing_anim)
            {
                delay_output_intervals((int)context.zap_aggregate_intervals_to_wait_until_action);
                context.zap_aggregate_intervals_to_wait_until_action = 0UL;
            }
            else
                adjusted_delay_output();
        }
        else
        {
            if(isok(sx, sy) && cansee(sx, sy))
                adjusted_delay_output(); /* wait a little */
        }

    }
    if (!isexplosioneffect && context.zap_aggregate_intervals_to_wait_until_end > 0)
    {
        delay_output_intervals((int)context.zap_aggregate_intervals_to_wait_until_end);
    }
    context.zap_aggregate_intervals_to_wait_until_end = 0UL;

    tmp_at(DISP_END, 0);
    stop_ambient_ray_sound(soundset_id);
    play_immediate_ray_sound_at_location(soundset_id, RAY_SOUND_TYPE_DESTROY, lsx, lsy);
    for (i = 0; i < MAX_PLAYED_ZAP_ANIMATIONS; i++)
    {
        toggle_animation_timer(ANIMATION_TIMER_ZAP, i, FALSE, 0, 0, 0, 0UL);
        context.zap_animation_counter_on[i] = FALSE;
        //context.zap_animation_counter[i] = 0L;
        context.zap_animation_x[i] = 0;
        context.zap_animation_y[i] = 0;
    }

    if (isexplosioneffect) //type == ZT_SPELL(ZT_FIRE))
    {
        int expltype = 0;
        switch (abstype)
        {
        case ZT_COLD:
            expltype = EXPL_FROSTY;
            break;
        case ZT_FIRE:
            expltype = EXPL_FIERY;
            break;
        case ZT_POISON_GAS:
        case ZT_ACID:
            expltype = EXPL_NOXIOUS;
            break;
        case ZT_MAGIC_MISSILE:
        case ZT_SLEEP:
        case ZT_DEATH:
        case ZT_PETRIFICATION:
        case ZT_DISINTEGRATION:
        default:
            expltype = EXPL_MAGICAL;
            break;
        }

        if(origobj && origobj->otyp == SPE_METEOR_SWARM)
            expltype = EXPL_METEOR_SWARM;

        int otyp = 0;
        int oclass = 0;
        if (origobj)
        {
            otyp = origobj_copy.otyp;
            oclass = origobj_copy.oclass;
        }

        if (origobj)
            explode(sx, sy, type, origmonst, objects[origobj_copy.otyp].oc_wsdice, objects[origobj_copy.otyp].oc_wsdam, objects[origobj_copy.otyp].oc_wsdmgplus, otyp, oclass, expltype);
        else
            explode(sx, sy, type, origmonst, dmgdice, dicesize, dmgplus, otyp, oclass, expltype);
    }
    if (shopdamage)
        pay_for_damage(abstype == ZT_FIRE
                          ? "burn away"
                          : abstype == ZT_COLD
                             ? "shatter"
                             /* "damage" indicates wall rather than door */
                             : abstype == ZT_ACID
                                ? "damage"
                                : abstype == ZT_DISINTEGRATION
                                   ? "disintegrate"
                                  : abstype == ZT_PETRIFICATION
                                     ? "shatter"
                                    : abstype == ZT_DEATH
                                        ? "destroy" : "destroy",
                                                   FALSE);
    bhitpos = save_bhitpos;
}

void
melt_ice(xchar x, xchar y, const char *msg)
{
    struct rm *lev = &levl[x][y];
    struct obj *otmp;
    struct monst *mtmp;

    if (!msg)
        msg = "The ice crackles and melts.";
    if (lev->typ == DRAWBRIDGE_UP || lev->typ == DRAWBRIDGE_DOWN)
    {
        lev->drawbridgemask &= ~DB_ICE; /* revert to DB_MOAT */
    } 
    else 
    { /* lev->typ == ICE */
#ifdef STUPID
        if (lev->icedpool == ICED_POOL)
            lev->typ = POOL;
        else
            lev->typ = MOAT;
#else
        lev->typ = (lev->icedpool == ICED_POOL ? POOL : MOAT);
#endif
        lev->icedpool = 0;
    }
    spot_stop_timers(x, y, MELT_ICE_AWAY); /* no more ice to melt away */
    obj_ice_effects(x, y, FALSE);
    unearth_objs(&youmonst, x, y, FALSE, FALSE);
    debugprint_pos();
    if (Underwater)
        vision_recalc(1);
    newsym(x, y);
    if (cansee(x, y))
        Norep("%s", msg);
    if ((otmp = sobj_at(BOULDER, x, y)) != 0) 
    {
        if (cansee(x, y))
            pline("%s settles...", An(xname(otmp)));

        do 
        {
            debugprint("melt_ice");
            obj_extract_self(otmp); /* boulder isn't being pushed */
            if (!boulder_hits_pool(otmp, x, y, FALSE))
                impossible("melt_ice: no pool?");
            /* try again if there's another boulder and pool didn't fill */
        } while (is_pool(x, y) && (otmp = sobj_at(BOULDER, x, y)) != 0);
        newsym(x, y);
    }

    if (x == u.ux && y == u.uy)
        spoteffects(TRUE); /* possibly drown, notice objects */
    else if (is_pool(x, y) && (mtmp = m_at(x, y)) != 0)
        (void) minliquid(mtmp);
}

#define MIN_ICE_TIME 50
#define MAX_ICE_TIME 2000
/*
 * Parameters:
 *   min_time: <x,y>'s old melt timeout (deleted by time we get here)
 */
/*
 * Usually start a melt_ice timer; sometimes the ice will become
 * permanent instead.
 */
void
start_melt_ice_timeout(xchar x, xchar y, int64_t min_time)
{
    int when;
    long where;

    when = (int) min_time;
    if (when < MIN_ICE_TIME - 1)
        when = MIN_ICE_TIME - 1;

    /* random timeout; surrounding ice locations ought to be a factor... */
    while (++when <= MAX_ICE_TIME)
        if (!rn2((MAX_ICE_TIME - when) + MIN_ICE_TIME))
            break;

    /* if we're within MAX_ICE_TIME, install a melt timer;
       otherwise, omit it to leave this ice permanent */
    if (when <= MAX_ICE_TIME) 
    {
        where = ((long) x << 16) | (long) y;
        (void) start_timer((int64_t) when, TIMER_LEVEL, MELT_ICE_AWAY,
                           long_to_any(where));
    }
}
#undef MIN_ICE_TIME
#undef MAX_ICE_TIME

/*
 * Called when ice has melted completely away.
 */
int
melt_ice_away(anything *arg, int64_t timeout UNUSED)
{
    xchar x, y;
    long where = arg->a_long;
    boolean save_mon_moving = context.mon_moving; /* will be False */

    /* melt_ice -> minliquid -> mondead|xkilled shouldn't credit/blame hero */
    context.mon_moving = TRUE; /* hero isn't causing this ice to melt */
    y = (xchar) (where & 0xFFFF);
    x = (xchar) ((where >> 16) & 0xFFFF);
    /* melt_ice does newsym when appropriate */
    melt_ice(x, y, "Some ice melts away.");
    context.mon_moving = save_mon_moving;
    return FALSE;
}

/* Burn floor scrolls, evaporate pools, etc... in a single square.
 * Used both for normal bolts of fire, cold, etc... and for fireballs.
 * Sets shopdamage to TRUE if a shop door is destroyed, and returns the
 * amount by which range is reduced (the latter is just ignored by fireballs)
 */
int
zap_over_floor(xchar x, xchar y, int type, boolean *shopdamage, short exploding_wand_typ)
{
    const char *zapverb;
    struct monst *mon;
    struct trap *t;
    struct rm *lev = &levl[x][y];
    boolean see_it = cansee(x, y), yourzap;
    int rangemod = 0, abstype = abs(type) % 10;

    switch (abstype)
    {
    case ZT_FIRE:
        t = t_at(x, y);
        if (t && t->ttyp == WEB) 
        {
            /* a burning web is too flimsy to notice if you can't see it */
            if (see_it)
                Norep("A web bursts into flames!");
            (void) delfloortrap(t);
            if (see_it)
                newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_MISSILE_GLYPH | NEWSYM_FLAGS_KEEP_OLD_ZAP_GLYPH | NEWSYM_FLAGS_KEEP_OLD_EFFECT_GLYPHS);
        }

        if (is_ice(x, y)) 
        {
            play_simple_location_sound(x, y, LOCATION_SOUND_TYPE_BURNT);
            melt_ice(x, y, (char *) 0);
        } 
        else if (is_pool(x, y))
        {
            const char *msgtxt = "You hear hissing gas.";

            if (lev->typ != POOL)
            { /* MOAT or DRAWBRIDGE_UP */
                play_simple_location_sound(x, y, LOCATION_SOUND_TYPE_LITTLE_BURNT);
                if (see_it)
                    msgtxt = "Some water evaporates.";
            } 
            else
            {
                rangemod -= 3;
                play_simple_location_sound(x, y, LOCATION_SOUND_TYPE_BURNT);
                create_basic_floor_location(x, y, lev->floortyp ? lev->floortyp : GROUND, lev->floorsubtyp ? lev->floorsubtyp : 0, 0, FALSE);
                /* Wand of fire leaves pits */
                t = maketrap(x, y, PIT, NON_PM, MKTRAP_NO_FLAGS);
                if (t)
                    t->tseen = 1;
                if (see_it)
                    msgtxt = "The water evaporates.";
            }
            Norep("%s", msgtxt);
            if (lev->typ == ROOM)
                newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
        }
        else if (IS_FOUNTAIN(lev->typ))
        {
            play_simple_location_sound(x, y, LOCATION_SOUND_TYPE_BURNT);
            if (see_it)
                pline("Steam billows from the fountain.");
            rangemod -= 1;
            dryup(x, y, type > 0);
        }
        break; /* ZT_FIRE */

    case ZT_COLD:
        if (is_pool(x, y) || is_lava(x, y)) 
        {
            boolean lava = is_lava(x, y),
                    moat = is_moat(x, y);

            if (lev->typ == WATER) 
            {
                /* For now, don't let WATER freeze. */
                if (see_it)
                    pline_The("%s freezes for a moment.", hliquid("water"));
                else
                    You_hear("a soft crackling.");
                rangemod -= 1000; /* stop */
            } 
            else 
            {
                char buf[BUFSZ];
                play_simple_location_sound(x, y, LOCATION_SOUND_TYPE_FROZEN);
                Strcpy(buf, waterbody_name(x, y)); /* for MOAT */
                rangemod -= 3;
                if (lev->typ == DRAWBRIDGE_UP) 
                {
                    lev->drawbridgemask &= ~DB_UNDER; /* clear lava */
                    lev->drawbridgemask |= (lava ? DB_GROUND : DB_ICE);
                } 
                else 
                {
                    lev->icedpool = lava ? 0
                                         : (lev->typ == POOL) ? ICED_POOL
                                                              : ICED_MOAT;
                    lev->typ = lava ? GROUND : ICE;
                    lev->subtyp = 0;
                }

                bury_objs(x, y);

                if (see_it) 
                {
                    if (lava)
                        Norep("The %s cools and solidifies.", hliquid("lava"));
                    else if (moat)
                        Norep("The %s is bridged with ice!", buf);
                    else
                        Norep("The %s freezes.", hliquid("water"));
                    newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                } else if (!lava)
                    You_hear("a crackling sound.");

                if (x == u.ux && y == u.uy) 
                {
                    if (u.uinwater) 
                    { /* not just `if (Underwater)' */
                        /* leave the no longer existent water */
                        u.uinwater = 0;
                        u.uundetected = 0;
                        debugprint_pos();
                        docrt();
                        vision_full_recalc = 1;
                        play_environment_ambient_sounds();
                    }
                    else if (u.utrap && u.utraptype == TT_LAVA)
                    {
                        if (Passwall)
                        {
                            You("pass through the now-solid rock.");
                            reset_utrap(TRUE);
                        }
                        else 
                        {
                            set_utrap(rn1(50, 20), TT_INFLOOR);
                            You("are firmly stuck in the cooling rock.");
                        }
                    }
                } 
                else if ((mon = m_at(x, y)) != 0) 
                {
                    /* probably ought to do some hefty damage to any
                       non-ice creature caught in freezing water;
                       at a minimum, eels are forced out of hiding */
                    if (is_swimmer(mon->data) && is_mon_mundetected(mon)) 
                    {
                        set_mon_mundetected(mon, 0);
                        newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                    }
                }
                if (!lava)
                {
                    start_melt_ice_timeout(x, y, 0L);
                    obj_ice_effects(x, y, TRUE);
                }
            } /* ?WATER */

        }
        else if (is_ice(x, y))
        {
            int64_t melt_time;

            /* Already ice here, so just firm it up. */
            /* Now ensure that only ice that is already timed is affected */
            if ((melt_time = spot_time_left(x, y, MELT_ICE_AWAY)) != 0L) 
            {
                spot_stop_timers(x, y, MELT_ICE_AWAY);
                start_melt_ice_timeout(x, y, melt_time);
            }
        }
        break; /* ZT_COLD */

    case ZT_POISON_GAS:
        (void) create_gas_cloud(x, y, REGION_POISON_GAS, 1, 0, 0, 0, 1, 8, 5);
        break;

    case ZT_ACID:
        if (lev->typ == IRONBARS) 
        {
            if ((lev->wall_info & W_NONDIGGABLE) != 0) 
            {
                if (see_it)
                    Norep("The %s corrode somewhat but remain intact.",
                          defsyms[S_bars].explanation);
                /* but nothing actually happens... */
            }
            else
            {
                rangemod -= 3;
                if (see_it)
                    Norep("The %s melt.", defsyms[S_bars].explanation);
                if (*in_rooms(x, y, SHOPBASE)) 
                {
                    /* in case we ever have a shop bounded by bars */
                    create_current_floor_location(x, y, 0, NO_GLYPH, FALSE);
                    if (see_it)
                        newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                    add_damage(x, y, (type >= 0) ? SHOP_BARS_COST : 0L);
                    if (type >= 0)
                        *shopdamage = TRUE;
                }
                else 
                {
                    transform_location_type_and_flags(x, y, DOOR, 0, D_NODOOR);
                    //lev->typ = DOOR, lev->doormask = D_NODOOR;
                    if (see_it)
                        newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
                }
            }
        }
        break; /* ZT_ACID */

    default:
        break;
    }

    /* set up zap text for possible door feedback; for exploding wand, we
       want "the blast" rather than "your blast" even if hero caused it */
    yourzap = (type >= 0 && !exploding_wand_typ);
    zapverb = "blast"; /* breath attack or wand explosion */
    if (!exploding_wand_typ)
    {
        if (abs(type) < ZT_SPELL(0))
            zapverb = "bolt"; /* wand zap */
        else if (abs(type) < ZT_BREATH(0))
            zapverb = "spell";
    }

    /* secret door gets revealed, converted into regular door */
    if (levl[x][y].typ == SDOOR) 
    {
        if (yourzap)
            issue_achievement(GUI_ACHIEVEMENT_FOUND_SECRET_DOOR_OR_PASSAGE);
        cvt_sdoor_to_door(x, y); /* .typ = DOOR */
        /* target spot will now pass closed_door() test below
           (except on rogue level) */
        newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
        if (see_it)
            pline("%s %s reveals a secret door.",
                  yourzap ? "Your" : "The", zapverb);
        else if (Is_really_rogue_level(&u.uz))
            draft_message(FALSE); /* "You feel a draft." (open doorway) */
    }

    /* regular door absorbs remaining zap range, possibly gets destroyed */
    if (closed_door(x, y)) 
    {
        int new_doormask = -1;
        int new_door_subtype = -1;
        boolean block_point = FALSE;
        boolean unblock_point = FALSE;
        enum sfx_sound_types sfx_sound = 0;
        enum location_sound_types break_sound = LOCATION_SOUND_TYPE_BREAK;
        boolean createsplinters = FALSE;
        const char *see_txt = 0, *sense_txt = 0, *hear_txt = 0;

        rangemod = -1000;
        switch (abstype) 
        {
        case ZT_FIRE:
            if (door_subtype_definitions[lev->subtyp].material == MAT_WOOD && !is_door_indestructible_at_ptr(lev))
            {
                new_doormask = D_NODOOR;
                see_txt = "The door is consumed in flames!";
                sense_txt = "smell smoke.";
                break_sound = LOCATION_SOUND_TYPE_BURNT;
            }
            break;
        case ZT_COLD:
            if (door_subtype_definitions[lev->subtyp].material == MAT_WOOD && !is_door_indestructible_at_ptr(lev))
            {
                new_doormask = D_NODOOR;
                see_txt = "The door freezes and shatters!";
                sense_txt = "feel cold.";
                break_sound = LOCATION_SOUND_TYPE_FROZEN;
            }
            break;
        case ZT_DISINTEGRATION:
            if (!is_door_indestructible_at_ptr(lev))
            {
                new_doormask = D_NODOOR;
                see_txt = "The door disintegrates!";
                hear_txt = "crashing wood.";
                sfx_sound = SFX_DISINTEGRATE;
            }
            break;
        case ZT_DEATH:
            if (door_subtype_definitions[lev->subtyp].material == MAT_WOOD && !is_door_indestructible_at_ptr(lev))
            {
                new_doormask = D_BROKEN;
                see_txt = "The door withers away!";
                sense_txt = "feel death lurking nearby.";
            }
            break;
        case ZT_PETRIFICATION:
            if (door_subtype_definitions[lev->subtyp].material == MAT_WOOD && !is_door_indestructible_at_ptr(lev))
            {
                see_txt = "The door petrifies!";
                sense_txt = "hear stone cracking.";
                new_door_subtype = DOOR_SUBTYPE_STONE;
                sfx_sound = SFX_PETRIFY;
            }
            break;
        case ZT_LIGHTNING:
            if (door_subtype_definitions[lev->subtyp].material == MAT_WOOD && !is_door_indestructible_at_ptr(lev))
            {
                new_doormask = D_BROKEN;
                see_txt = "The door splinters!";
                hear_txt = "crackling.";
                createsplinters = TRUE;
                break_sound = LOCATION_SOUND_TYPE_ELECTROCUTED;
            }
            break;
        default:
//        def_case:
            if (exploding_wand_typ > 0) 
            {
                /* Magical explosion from misc exploding wand */
                if (exploding_wand_typ == WAN_STRIKING && !is_door_destroyed_by_striking_at_ptr(lev)) {
                    new_doormask = D_BROKEN;
                    see_txt = "The door crashes open!";
                    sense_txt = "feel a burst of cool air.";
                    break;
                }
            }
            if (see_it) 
            {
                /* "the door absorbs the blast" would be
                   inaccurate for an exploding wand since
                   other adjacent locations still get hit */
                if (exploding_wand_typ)
                    pline_The("door remains intact.");
                else
                    pline_The("door absorbs %s %s!", yourzap ? "your" : "the",
                              zapverb);
            }
            else
                You_feel("vibrations.");
            break;
        }

        if (new_doormask >= 0 || new_door_subtype >= 0)
        { /* door gets broken */
            if (sfx_sound > 0)
                play_sfx_sound_at_location(sfx_sound, x, y);
            
            if (sfx_sound == 0)
                play_simple_location_sound(x, y, break_sound);

            if (new_doormask >= 0  && *in_rooms(x, y, SHOPBASE))
            {
                if (type >= 0) 
                {
                    add_damage(x, y, SHOP_DOOR_COST);
                    *shopdamage = TRUE;
                } else /* caused by monster */
                    add_damage(x, y, 0L);
            }

            if (new_doormask >= 0)
            {
                lev->doormask &= ~D_MASK;
                lev->doormask |= new_doormask;
                if(new_doormask == D_NODOOR)
                    lev->subtyp = 0;
            }

            if (new_door_subtype >= 0)
            {
                if ((door_subtype_definitions[lev->subtyp].flags & DSTFLAGS_BLOCKS_VISION_AND_SOUND) == 0 && (door_subtype_definitions[new_door_subtype].flags & DSTFLAGS_BLOCKS_VISION_AND_SOUND) != 0)
                    block_point = TRUE;
                if ((door_subtype_definitions[lev->subtyp].flags & DSTFLAGS_BLOCKS_VISION_AND_SOUND) != 0 && (door_subtype_definitions[new_door_subtype].flags & DSTFLAGS_BLOCKS_VISION_AND_SOUND) == 0)
                    unblock_point = TRUE;

                lev->subtyp = new_door_subtype;
            }

            if(new_doormask >= 0 || unblock_point)
                unblock_vision_and_hearing_at_point(x, y); /* vision */
            
            if (block_point)
                block_vision_and_hearing_at_point(x, y); /* vision */

            if (see_it)
            {
                pline_ex1(ATR_NONE, CLR_MSG_ATTENTION, see_txt);
                newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
            }
            else if (sense_txt) 
            {
                You_ex1(ATR_NONE, CLR_MSG_ATTENTION, sense_txt);
            } 
            else if (hear_txt)
                You_hear_ex1(ATR_NONE, CLR_MSG_ATTENTION, hear_txt);

            if (createsplinters)
            {
                struct obj* otmp = mksobj_at(PIECE_OF_WOOD, x, y, FALSE, FALSE);
                otmp->quan = d(1, 2);
                otmp->owt = weight(otmp);
            }

            if (picking_at(x, y)) 
            {
                stop_occupation();
                reset_pick();
            }
        }
    }

    if (abstype == ZT_DISINTEGRATION)
    {
        int x2 = x;
        int y2 = y;
    
        if (levl[x][y].typ == TREE)
        {
            rangemod = -1000;
            struct mkroom* r = which_room(x, y);
            int ltype = 0, lsubtype = 0, lvartype = 0;
            if (levl[x][y].floortyp)
                ltype = levl[x][y].floortyp, lsubtype = levl[x][y].floorsubtyp;
            else
            {
                if (r && r->orig_rtype == GARDEN)
                    ltype = GRASS;
                else
                    ltype = ROOM;

                lsubtype = get_initial_location_subtype(ltype);
                lvartype = get_initial_location_vartype(ltype, lsubtype);
            }
            play_sfx_sound_at_location(SFX_DISINTEGRATE, x, y);
            create_simple_location(x, y, ltype, lsubtype, lvartype, 0, 0, 0, 0, 0, FALSE); /* The tree is not broken, since it is disintegrated */
            unblock_vision_and_hearing_at_point(x, y); /* vision */
            newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
            if (cansee(x, y))
            {
                play_special_effect_at(SPECIAL_EFFECT_DISINTEGRATED, 0, x, y, FALSE);
                play_sfx_sound_at_location(SFX_DISINTEGRATE, x, y);
                pline_The_ex(ATR_NONE, CLR_MSG_ATTENTION, "tree disintegrates!");
                special_effect_wait_until_action(0);
                special_effect_wait_until_end(0);
            }
        }
        else if (find_drawbridge(&x2, &y2) && levl[x2][y2].typ == DRAWBRIDGE_UP)
        {
            rangemod = -1000;
            destroy_drawbridge(x2, y2, TRUE);
        }
    }

    if (OBJ_AT(x, y) && abstype == ZT_FIRE)
        if (burn_floor_objects(x, y, FALSE, type > 0) && couldsee(x, y)) 
        {
            newsym_with_flags(x, y, NEWSYM_FLAGS_KEEP_OLD_EFFECT_MISSILE_ZAP_GLYPHS);
            play_special_effect_at(SPECIAL_EFFECT_PUFF_OF_SMOKE, 0, x, y, FALSE);
            play_sfx_sound_at_location(SFX_VANISHES_IN_PUFF_OF_SMOKE, x, y);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s of smoke.", !Blind ? "see a puff" : "smell a whiff");
            special_effect_wait_until_action(0);
            special_effect_wait_until_end(0);
        }

    if ((mon = m_at(x, y)) != 0) 
    {
        wakeup(mon, FALSE);
        if (type >= 0) 
        {
            setmangry(mon, TRUE);
            if (is_mon_ispriest(mon) && *in_rooms(mon->mx, mon->my, TEMPLE))
                ghod_hitsu(mon);
            if (is_mon_isshk(mon) && !*u.ushops)
                hot_pursuit(mon);
        }
    }
    return rangemod;
}

/*
 * Parameters:
 *   obj: no texts here!
 */
/* fractured by pick-axe or wand of striking */
/* returns TRUE if obj is gone (should not happen normally) */
boolean
fracture_rock(struct obj *obj, boolean verbose)
{
    if (!obj)
        return TRUE;

    xchar x, y;
    boolean by_you = !context.mon_moving;

    if (by_you && get_obj_location(obj, &x, &y, 0) && costly_spot(x, y))
    {
        struct monst *shkp = 0;
        char objroom = *in_rooms(x, y, SHOPBASE);

        if (billable(&shkp, obj, objroom, FALSE)) 
        {
            /* shop message says "you owe <shk> <$> for it!" so we need
               to precede that with a message explaining what "it" is */
            if(verbose)
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "fracture %s %s.", s_suffix(shkname(shkp)), xname(obj));
            if (breakobj(obj, x, y, TRUE, FALSE)) /* charges for shop goods */
                obj = 0;
        }
    }

    if (!obj) /* is gone */
        return TRUE;

    if (by_you && obj->otyp == BOULDER)
        sokoban_guilt();

    if(verbose)
        play_simple_object_sound(obj, OBJECT_SOUND_TYPE_BREAK);

    obj->otyp = ROCK;
    obj->material = objects[obj->otyp].oc_material;
    obj->oclass = GEM_CLASS;
    obj->quan = (int64_t) rn1(60, 7);
    obj->owt = weight(obj);
    set_obj_dknown(obj, 0);
    set_obj_bknown(obj, 0);
    set_obj_rknown(obj, 0);
    set_obj_nknown(obj, 0);
    set_obj_known(obj, objects[obj->otyp].oc_uses_known ? 0 : 1);
    dealloc_oextra(obj);

    if (obj->where == OBJ_FLOOR) 
    {
        debugprint("fracture_rock");
        obj_extract_self(obj); /* move rocks back on top */
        obj_set_found(obj);
        place_object(obj, obj->ox, obj->oy);
        if (!does_block(obj->ox, obj->oy, &levl[obj->ox][obj->oy]))
            unblock_vision_and_hearing_at_point(obj->ox, obj->oy);
        if (cansee(obj->ox, obj->oy))
            newsym(obj->ox, obj->oy);
    }

    return FALSE;
}

/* handle statue hit by striking/force bolt/pick-axe */
boolean
pre_break_statue(struct obj *obj)
{
    /* [obj is assumed to be on floor, so no get_obj_location() needed] */
    struct trap* trap = t_at(obj->ox, obj->oy);
    struct obj* item;
    boolean by_you = !context.mon_moving;

    if (trap && trap->ttyp == STATUE_TRAP
        && activate_statue_trap(trap, obj->ox, obj->oy, TRUE))
        return FALSE;
    /* drop any objects contained inside the statue */
    debugprint("pre_break_statue");
    while ((item = obj->cobj) != 0) {
        obj_extract_self(item);
        obj_set_found(item);
        place_object(item, obj->ox, obj->oy);
    }
    if (by_you && Role_if(PM_ARCHAEOLOGIST) && obj->special_quality == SPEQUAL_STATUE_HISTORIC)
    {
        play_sfx_sound(SFX_GUILTY);
        You_feel_ex(ATR_NONE, CLR_MSG_WARNING, "guilty about damaging such a historic statue.");
        adjalign(-1);
    }
    obj->special_quality = 0;
    return TRUE;
}

/* handle statue hit by striking/force bolt/pick-axe */
boolean
break_statue(struct obj *obj)
{
    if (pre_break_statue(obj))
    {
        (void)fracture_rock(obj, TRUE); /* Make it into a rubble */
        return TRUE;
    }
    else
        return FALSE;
}

/*
 * destroy_strings[dindx][0:singular,1:plural,2:killer_reason]
 *      [0] freezing potion
 *      [1] boiling potion other than oil
 *      [2] boiling potion of oil
 *      [3] burning scroll
 *      [4] burning spellbook
 *      [5] shocked ring
 *      [6] shocked wand
 * (books, rings, and wands don't stack so don't need plural form;
 *  crumbling ring doesn't do damage so doesn't need killer reason)
 */
const char *const destroy_strings[][3] = {
    /* also used in trap.c */
    { "freezes and shatters", "freeze and shatter", "shattered potion" },
    { "boils and explodes", "boil and explode", "boiling potion" },
    { "ignites and explodes", "ignite and explode", "exploding potion" },
    { "catches fire and burns", "catch fire and burn", "burning scroll" },
    { "catches fire and burns", "", "burning book" },
    { "turns to dust and vanishes", "", "" },
    { "breaks apart and explodes", "", "exploding wand" },
};

/* guts of destroy_item(), which ought to be called maybe_destroy_items();
   caller must decide whether obj is eligible */
void
destroy_one_item(struct obj *obj, int osym, int dmgtyp, boolean forcedestroy)
{
    int64_t i, cnt, quan;
    int dmg, xresist, skip, dindx;
    const char *mult;
    boolean physical_damage;
    int obj_sound_type = OBJECT_SOUND_TYPE_BREAK;

    physical_damage = FALSE;
    xresist = skip = 0;
    /* lint suppression */
    dmg = dindx = 0;
    quan = 0L;

    switch (dmgtyp) 
    {
    case AD_COLD:
        if (osym == POTION_CLASS && obj->otyp != POT_OIL && !oresist_cold(obj) && !is_obj_protected_by_property(obj, &youmonst, dmgtyp))
        {
            obj_sound_type = OBJECT_SOUND_TYPE_FROZEN;
            quan = obj->quan;
            dindx = 0;
            dmg = rnd(4);
        } else
            skip++;
        break;
    case AD_FIRE:
        xresist = (Fire_immunity && obj->oclass != POTION_CLASS
                   && obj->otyp != GLOB_OF_GREEN_SLIME);
        if (obj->otyp == SPE_BOOK_OF_THE_DEAD) 
        {
            skip++;
            if (!Blind)
            {
                const char* hclr = hcolor_multi_buf2(NH_DARK_RED);
                multicolor_buffer[1] = multicolor_buffer[3] = multicolor_buffer[2];
                pline_multi_ex(ATR_NONE, CLR_MSG_ATTENTION, no_multiattrs, multicolor_buffer, "%s glows a %s%s%s, but remains intact.",
                    The(xname(obj)), "strange ", hclr, " light");
            }
        }
        else if (oresist_fire(obj) || is_obj_protected_by_property(obj, &youmonst, dmgtyp))
            skip++;

        quan = obj->quan;
        obj_sound_type = OBJECT_SOUND_TYPE_BURNT;
        switch (osym) 
        {
        case POTION_CLASS:
            dindx = (obj->otyp != POT_OIL) ? 1 : 2;
            dmg = rnd(6);
            break;
        case SCROLL_CLASS:
            dindx = 3;
            dmg = 1;
            break;
        case SPBOOK_CLASS:
            dindx = 4;
            dmg = 1;
            break;
        case FOOD_CLASS:
            if (obj->otyp == GLOB_OF_GREEN_SLIME) 
            {
                dindx = 1; /* boil and explode */
                dmg = (obj->owt + 19) / 20;
            }
            else 
            {
                skip++;
            }
            break;
        default:
            skip++;
            break;
        }
        break;
    case AD_ELEC:
        xresist = (Shock_immunity && obj->oclass != RING_CLASS);
        obj_sound_type = OBJECT_SOUND_TYPE_ELECTROCUTED;
        quan = obj->quan;
        switch (osym) 
        {
        case RING_CLASS:
            if (oresist_elec(obj) || is_obj_protected_by_property(obj, &youmonst, dmgtyp))
            {
                skip++;
                break;
            }
            dindx = 5;
            dmg = 0;
            break;
        case WAND_CLASS:
            if (oresist_elec(obj) || is_obj_protected_by_property(obj, &youmonst, dmgtyp))
            {
                skip++;
                break;
            }
#if 0
            if (obj == current_wand) {  skip++;  break;  }
#endif
            dindx = 6;
            dmg = rnd(10);
            break;
        default:
            skip++;
            break;
        }
        break;
    default:
        skip++;
        break;
    }

    if (!skip) 
    {
        if (is_obj_in_use(obj))
            --quan; /* one will be used up elsewhere */
        for (i = cnt = 0L; i < quan; i++)
            if (forcedestroy || !rn2(3))
                cnt++;

        if (!cnt)
            return;

        mult = (cnt == 1L)
                ? ((quan == 1L) ? "Your"                         /* 1 of 1 */
                                : "One of your")                 /* 1 of N */
                : ((cnt < quan) ? "Some of your"                 /* n of N */
                                : (quan == 2L) ? "Both of your"  /* 2 of 2 */
                                               : "All of your"); /* N of N */

        play_simple_object_sound(obj, obj_sound_type);
        char dcbuf[IBUFSZ] = "";
        Sprintf(dcbuf, "%s %s %s!", mult, xname(obj),
              destroy_strings[dindx][(cnt > 1L)]);
        pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, dcbuf);

        if (osym == POTION_CLASS && dmgtyp != AD_COLD) 
        {
            if (!has_innate_breathless(youmonst.data) || haseyes(youmonst.data))
                potionbreathe(obj, dcbuf);
        }

        int trackidx = add_to_obj_tracking(obj);
        if (obj->owornmask) 
        {
            if (obj->owornmask & W_RING) /* ring being worn */
                Ring_gone(obj);
            else
                (void)setnotworn(obj);
        }
        boolean ogone = finish_obj_tracking(trackidx);

        if (obj == current_wand)
            current_wand = 0; /* destroyed */

        if (!ogone)
        {
            debugprint("destroy_one_item: %d", obj->otyp);
            for (i = 0; i < cnt; i++)
                useup(obj);
        }

        if (dmg) 
        {
            if (xresist || Invulnerable) 
            {
                You("aren't hurt!");
            } 
            else 
            {
                const char *how = destroy_strings[dindx][2];
                boolean one = (cnt == 1L);

                if (dmgtyp == AD_FIRE && osym == FOOD_CLASS)
                    how = "exploding glob of slime";
                if (physical_damage)
                    dmg = Maybe_Half_Phys(dmg);
                losehp(adjust_damage(dmg, (struct monst*)0, &youmonst, AD_PHYS, ADFLAGS_NONE), one ? how : (const char *) makeplural(how),
                       one ? KILLED_BY_AN : KILLED_BY);
                exercise(A_STR, FALSE);
            }
        }
    }
}

/* target items of specified class for possible destruction */
void
destroy_item(int osym, int dmgtyp)
{
    struct obj *obj;
    int i, deferral_indx = 0;
    /* 1+52+1: try to handle a full inventory; it doesn't matter if
      inventory actually has more, even if everything should be deferred */
    unsigned short deferrals[1 + 52 + 1]; /* +1: gold, overflow */

    (void) memset((genericptr_t) deferrals, 0, sizeof deferrals);
    /*
     * Sometimes destroying an item can change inventory aside from
     * the item itself (cited case was a potion of unholy water; when
     * boiled, potionbreathe() caused hero to transform into were-beast
     * form and that resulted in dropping or destroying some worn armor).
     *
     * Unlike other uses of the object bybass mechanism, destroy_item()
     * can be called multiple times for the same event.  So we have to
     * explicitly clear it before each use and hope no other section of
     * code expects it to retain previous value.
     *
     * Destruction of a ring of levitation or form change which pushes
     * off levitation boots could drop hero onto a fire trap that
     * could destroy other items and we'll get called recursively.  Or
     * onto a trap which transports hero elsewhere, which won't disrupt
     * traversal but could yield message sequencing issues.  So we
     * defer handling such things until after rest of inventory has
     * been processed.  If some other combination of items and events
     * triggers a recursive call, rest of inventory after the triggering
     * item will be skipped by the outer call since the inner one will
     * have set the bypass bits of the whole list.
     *
     * [Unfortunately, death while poly'd into flyer and subsequent
     * rehumanization could also drop hero onto a trap, and there's no
     * straightforward way to defer that.  Things could be improved by
     * redoing this to use two passes, first to collect a list or array
     * of o_id and quantity of what is targetted for destruction,
     * second pass to handle the destruction.]
     */
    bypass_objlist(invent, FALSE); /* clear bypass bit for invent */

    while ((obj = nxt_unbypassed_obj(invent)) != 0) 
    {
        if (obj->oclass != osym)
            continue; /* test only objs of type osym */
        if (obj->oartifact)
            continue; /* don't destroy artifacts */
        if (is_obj_in_use(obj) && obj->quan == 1L)
            continue; /* not available */

        /* if loss of this item might dump us onto a trap, hold off
           until later because potential recursive destroy_item() will
           result in setting bypass bits on whole chain--we would skip
           the rest as already processed once control returns here */
        if (deferral_indx < SIZE(deferrals)
            && ((obj->owornmask != 0L
                 && (objects[obj->otyp].oc_oprop == LEVITATION || objects[obj->otyp].oc_oprop2 == LEVITATION || objects[obj->otyp].oc_oprop3 == LEVITATION
                     || objects[obj->otyp].oc_oprop == FLYING || objects[obj->otyp].oc_oprop2 == FLYING || objects[obj->otyp].oc_oprop3 == FLYING))
                /* destroyed wands and potions of polymorph don't trigger
                   polymorph so don't need to be deferred */
                || (obj->otyp == POT_WATER && u.ulycn >= LOW_PM
                    && (Upolyd ? is_obj_blessed(obj) : is_obj_cursed(obj))))) 
        {
            deferrals[deferral_indx++] = obj->o_id;
            continue;
        }
        /* obj is eligible; maybe destroy it */
        destroy_one_item(obj, osym, dmgtyp, FALSE);
    }
    /* if we saved some items for later (most likely just a worn ring
       of levitation) and they're still in inventory, handle them now */
    for (i = 0; i < deferral_indx; ++i) 
    {
        /* note: obj->nobj is only referenced when obj is skipped;
           having obj be dropped or destroyed won't affect traversal */
        for (obj = invent; obj; obj = obj->nobj)
            if (obj->o_id == deferrals[i]) 
            {
                destroy_one_item(obj, osym, dmgtyp, FALSE);
                break;
            }
    }
    return;
}

int
destroy_mitem(struct monst *mtmp, int osym, int dmgtyp)
{
    struct obj *obj;
    int skip, tmp = 0;
    int64_t i, cnt, quan;
    int dindx;
    boolean vis;
    int obj_sound_type = OBJECT_SOUND_TYPE_BREAK;

    if (mtmp == &youmonst) 
    { /* this simplifies artifact_hit() */
        destroy_item(osym, dmgtyp);
        return 0; /* arbitrary; value doesn't matter to artifact_hit() */
    }

    vis = canseemon(mtmp);

    /* see destroy_item(); object destruction could disrupt inventory list */
    bypass_objlist(mtmp->minvent, FALSE); /* clear bypass bit for minvent */

    while ((obj = nxt_unbypassed_obj(mtmp->minvent)) != 0)
    {
        if (obj->oclass != osym)
            continue; /* test only objs of type osym */
        skip = 0;
        quan = 0L;
        dindx = 0;
        obj_sound_type = OBJECT_SOUND_TYPE_BREAK;

        switch (dmgtyp) 
        {
        case AD_COLD:
            obj_sound_type = OBJECT_SOUND_TYPE_FROZEN;
            if (oresist_cold(obj) || is_obj_protected_by_property(obj, mtmp, dmgtyp))
            {
                skip++;
                break;
            }
            if (osym == POTION_CLASS && obj->otyp != POT_OIL)
            {
                quan = obj->quan;
                dindx = 0;
                tmp++;
            } else
                skip++;
            break;
        case AD_FIRE:
            obj_sound_type = OBJECT_SOUND_TYPE_BURNT;
            if (obj->otyp == SPE_BOOK_OF_THE_DEAD)
            {
                skip++;
                if (vis)
                {
                    const char* hclr = hcolor_multi_buf2(NH_DARK_RED);
                    multicolor_buffer[1] = multicolor_buffer[3] = multicolor_buffer[2];
                    pline_multi_ex(ATR_NONE, CLR_MSG_ATTENTION, no_multiattrs, multicolor_buffer, "%s glows a %s%s%s, but remains intact.",
                        The(distant_name(obj, xname)), "strange ", hclr, " light");
                }
            }
            if (oresist_fire(obj) || is_obj_protected_by_property(obj, mtmp, dmgtyp))
            {
                skip++;
                break;
            }
            quan = obj->quan;
            switch (osym) 
            {
            case POTION_CLASS:
                dindx = (obj->otyp != POT_OIL) ? 1 : 2;
                tmp++;
                break;
            case SCROLL_CLASS:
                dindx = 3;
                tmp++;
                break;
            case SPBOOK_CLASS:
                dindx = 4;
                tmp++;
                break;
            case FOOD_CLASS:
                if (obj->otyp == GLOB_OF_GREEN_SLIME) 
                {
                    dindx = 1; /* boil and explode */
                    tmp += (obj->owt + 19) / 20;
                } else 
                {
                    skip++;
                }
                break;
            default:
                skip++;
                break;
            }
            break;
        case AD_ELEC:
            obj_sound_type = OBJECT_SOUND_TYPE_ELECTROCUTED;
            quan = obj->quan;
            if(oresist_elec(obj) || is_obj_protected_by_property(obj, mtmp, dmgtyp))
            {
                skip++;
                break;
            }

            switch (osym)
            {
            case RING_CLASS:
                dindx = 5;
                break;
            case WAND_CLASS:
                dindx = 6;
                tmp++;
                break;
            default:
                skip++;
                break;
            }
            break;
        default:
            skip++;
            break;
        }
        if (!skip) 
        {
            for (i = cnt = 0L; i < quan; i++)
                if (!rn2(3))
                    cnt++;

            if (!cnt)
                continue;
            if (vis)
            {
                play_simple_object_sound(obj, obj_sound_type);
                pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s%s %s!",
                    (cnt == obj->quan) ? "" : (cnt > 1L) ? "Some of "
                    : "One of ",
                    (cnt == obj->quan) ? Yname2(obj) : yname(obj),
                    destroy_strings[dindx][(cnt > 1L)]);
            }

            for (i = 0; i < cnt; i++)
                m_useup(mtmp, obj);
        }
    }
    return tmp;
}

/*
 * Parameters:
 *   otmp: Can be null
 */
boolean
is_obj_protected_by_property(struct obj *otmp, struct monst *mtmp, int adtyp)
{
    if (!mtmp)
        return FALSE;

    ///* Worn items only, but including any wielded items (even if improperly like wielded rings and potions) */
    //if (otmp && (otmp->owornmask & ~(W_SWAP_WEAPON | W_QUIVER)) == 0L)
    //    return FALSE;
    
    boolean isyou = (mtmp == &youmonst);

    //Check that mtmp is carrying the item
    if (otmp)
    {
        if (isyou && !carried(otmp))
            return FALSE;
        else if (mcarried(otmp) && mtmp != otmp->ocarry)
            return FALSE;
    }

    switch (adtyp)
    {
    case AD_FIRE:
        if (isyou ? Fire_immunity : is_mon_immune_to_fire(mtmp))
            return TRUE;
        else if (isyou ? Improved_fire_resistance : mon_resists_fire_strongly(mtmp))
        {
            if (rn2(4))
                return TRUE;
        }
        else if (isyou ? Fire_resistance : mon_resists_fire_weakly(mtmp))
        {
            if (rn2(2))
                return TRUE;
        }
        break;
    case AD_COLD:
        if (isyou ? Cold_immunity : is_mon_immune_to_cold(mtmp))
            return TRUE;
        else if (isyou ? Improved_cold_resistance : mon_resists_cold_strongly(mtmp))
        {
            if (rn2(4))
                return TRUE;
        }
        else if (isyou ? Cold_resistance : mon_resists_cold_weakly(mtmp))
        {
            if (rn2(2))
                return TRUE;
        }
        break;
    case AD_ELEC:
        if (isyou ? Shock_immunity : is_mon_immune_to_elec(mtmp))
            return TRUE;
        else if (isyou ? Improved_shock_resistance : mon_resists_elec_strongly(mtmp))
        {
            if (rn2(4))
                return TRUE;
        }
        else if (isyou ? Shock_resistance : mon_resists_elec_weakly(mtmp))
        {
            if (rn2(2))
                return TRUE;
        }
        break;
    case AD_ACID:
        if (isyou ? Acid_immunity : is_mon_immune_to_acid(mtmp))
            return TRUE;
        else if (isyou ? Improved_acid_resistance : mon_resists_acid_strongly(mtmp))
        {
            if (rn2(4))
                return TRUE;
        }
        else if (isyou ? Acid_resistance : mon_resists_acid_weakly(mtmp))
        {
            if (rn2(2))
                return TRUE;
        }
        break;
    case AD_MAGM:
        if (isyou ? Magic_missile_immunity : is_mon_immune_to_magic_missile(mtmp))
            return TRUE;
        else if (isyou ? Improved_magic_missile_resistance : mon_resists_magic_missile_strongly(mtmp))
        {
            if (rn2(4))
                return TRUE;
        }
        else if (isyou ? Magic_missile_resistance : mon_resists_magic_missile_weakly(mtmp))
        {
            if (rn2(2))
                return TRUE;
        }
        break;
    default:
        break;
    }
    return FALSE;
}


boolean
check_magic_resistance_and_inflict_damage(struct monst *mtmp, struct obj *otmp, struct monst *origmonst, boolean resisting_halves_damage, int dmg, int adtyp, int tell)
{
    if (!mtmp)
        return FALSE;

    boolean resisted;
    //int alev, dlev;
    char oclass = ILLOBJ_CLASS;
    boolean is_you = (mtmp == &youmonst);

    if (otmp)
        oclass = otmp->oclass;

    /* fake players always pass resistance test against Conflict
       (this doesn't guarantee that they're never affected by it) */
    
    if (oclass == RING_CLASS && !dmg && !tell && is_mplayer(mtmp->data))
        return 1;

    if (otmp && (oclass == SPBOOK_CLASS || oclass == WAND_CLASS) 
        && (objects[otmp->otyp].oc_aflags & S1_SPELL_BYPASSES_MAGIC_RESISTANCE) 
        && (!(mtmp->data->geno & G_UNIQ) || (objects[otmp->otyp].oc_aflags & S1_SPELL_BYPASSES_UNIQUE_MONSTER_MAGIC_RESISTANCE)))
        resisted = FALSE;
    else
    {
        boolean nomr = is_you ? No_magic_resistance : has_no_magic_resistance(mtmp);
        boolean quartermr = is_you ? One_fourth_magic_resistance : has_one_fourth_magic_resistance(mtmp);
        boolean halfmr = is_you ? Half_magic_resistance : has_half_magic_resistance(mtmp);
        boolean threequartersmr = is_you ? Three_fourths_magic_resistance : has_three_fourths_magic_resistance(mtmp);

        int applicable_mr = mtmp->data->mr;

        if (resists_magic(mtmp) && applicable_mr < 100)
            applicable_mr = 100;

        if (is_you && Antimagic && applicable_mr < 100)
            applicable_mr = 100;

        if (nomr)
            applicable_mr = 0;
        else if(quartermr)
            applicable_mr = max(0, mtmp->data->mr - ONE_FOURTH_MAGIC_RESISTANCE_REDUCTION);
        else if (halfmr)
            applicable_mr = max(0, mtmp->data->mr - HALVED_MAGIC_RESISTANCE_REDUCTION);
        else if (threequartersmr)
            applicable_mr = max(0, mtmp->data->mr - THREE_FOURTHS_MAGIC_RESISTANCE_REDUCTION);

        if (applicable_mr <= 0)
            resisted = FALSE;
        else
            resisted = (rn2(100) < applicable_mr);  //(rn2(100 + alev - dlev) < applicable_mr);
    }

    /* No need to go any further */
    if (dmg == 0 && tell == NOTELL)
        return resisted;

    double damage = dmg == 0 ? 0 : adjust_damage(dmg, origmonst, mtmp, adtyp, ADFLAGS_SPELL_DAMAGE);

    if (resisted)
    {
        if(damage > 0)
            damage = resisting_halves_damage ? damage / 2 : 0;

        if (tell) 
        {
            if (is_you)
            {
                play_sfx_sound(SFX_GENERAL_RESISTS);
                u_shieldeff();
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "resist!");
            }
            else
            {
                play_sfx_sound_at_location(SFX_GENERAL_RESISTS, mtmp->mx, mtmp->my);
                m_shieldeff(mtmp);
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s resists!", Monnam(mtmp));
            }
        }
    }

    if (damage > 0) 
    {
        enum hit_tile_types hit_tile = get_hit_tile_by_adtyp(adtyp);
        int hp_before = 0, hp_after = 0;
        if (is_you)
        {
            boolean was_polyd = Upolyd;
            hp_before = Upolyd ? u.mh : u.uhp;
            losehp(damage, otmp ? cxname(otmp) : "damage source", KILLED_BY);
            hp_after = Upolyd ? u.mh : u.uhp;
            boolean polyd_same = (Upolyd && was_polyd) || (!Upolyd && !was_polyd);

            int damagedealt = hp_before - hp_after;
            if (tell && damagedealt > 0 && polyd_same && !(tell == TELL_LETHAL_STYLE && !resisted))
            {//Lethal damage not shown, resisted though yes
                You_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_red1, "sustain %d damage!", damagedealt);
                display_u_being_hit(hit_tile, damagedealt, 0UL);
            }
        }
        else
        {
            hp_before = mtmp->mhp;
            deduct_monster_hp(mtmp, damage);
            hp_after = mtmp->mhp;

            int damagedealt = hp_before - hp_after;
            if (tell && damagedealt > 0 && !(tell == TELL_LETHAL_STYLE && !resisted))
            {//Lethal damage not shown, resisted though yes
                pline_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_orange2, "%s sustains %d damage!", Monnam(mtmp), damagedealt);
                display_m_being_hit(mtmp, hit_tile, damagedealt, 0UL, FALSE);
            }

            if (DEADMONSTER(mtmp))
            {
                if (m_using)
                    monkilled(mtmp, "", adtyp, 0);
                else
                    killed(mtmp);
            }
        }

    }
    return resisted;
}

boolean
inflict_spell_damage(struct monst *mtmp, struct obj *otmp, struct monst *origmonst, int dmg, int adtyp, int tell)
{
    boolean is_you = (mtmp == &youmonst);

    double damage = dmg == 0 ? 0 : adjust_damage(dmg, origmonst, mtmp, adtyp, ADFLAGS_SPELL_DAMAGE);

    if (damage > 0)
    {
        enum hit_tile_types hit_tile = get_hit_tile_by_adtyp(adtyp);
        int hp_before = 0, hp_after = 0;
        if (is_you)
        {
            boolean was_polyd = Upolyd;
            hp_before = Upolyd ? u.mh : u.uhp;
            losehp(damage, otmp ? cxname(otmp) : "damage source", KILLED_BY);
            hp_after = Upolyd ? u.mh : u.uhp;
            boolean polyd_same = (Upolyd && was_polyd) || (!Upolyd && !was_polyd);

            int damagedealt = hp_before - hp_after;
            if (tell == TELL && damagedealt > 0 && polyd_same)
            {//Lethal damage not shown
                You_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_red1, "sustain %d damage!", damagedealt);
                display_u_being_hit(hit_tile, damagedealt, 0UL);
            }
        }
        else
        {
            hp_before = mtmp->mhp;
            deduct_monster_hp(mtmp, damage);
            hp_after = mtmp->mhp;

            int damagedealt = hp_before - hp_after;
            if (tell == TELL && damagedealt > 0)
            {//Lethal damage not shown
                pline_multi_ex(ATR_NONE, NO_COLOR, no_multiattrs, multicolor_orange2, "%s sustains %d damage!", Monnam(mtmp), damagedealt);
                display_m_being_hit(mtmp, hit_tile, damagedealt, 0UL, FALSE);
            }

            if (DEADMONSTER(mtmp))
            {
                if (m_using)
                    monkilled(mtmp, "", adtyp, 0);
                else
                    killed(mtmp);
            }
        }
    }

    return 0;
}


#define MAXWISHTRY 5

static void
wishcmdassist(int triesleft)
{
    static NEARDATA const char *
        wishinfo[] = {
  "Wish details:",
  "",
  "Enter the name of an object, such as \"potion of monster detection\",",
  "\"scroll labeled README\", \"elven mithril-coat\", or \"Grimtooth\"",
  "(without the quotes).",
  "",
  "For object types which come in stacks, you may specify a plural name",
  "such as \"potions of healing\", or specify a count, such as \"1000 gold",
  "pieces\", although that aspect of your wish might not be granted.",
  "",
  "You may also specify various prefix values which might be used to",
  "modify the item, such as \"uncursed\" or \"rustproof\" or \"+1\".",
  "Most modifiers shown when viewing your inventory can be specified.",
  "",
  "Enter '?' (Suggest) to let the game choose an item for you, or to take",
  "a random item or none instead. Cancel this prompt to take a random item.",
  "",
  "You may specify 'nothing' to explicitly decline this wish.",
  0,
    },
        preserve_wishless[] = "Doing so will preserve 'wishless' conduct.",
        retry_info[] =
                    "If you specify an unrecognized object name %s%s time%s,",
        retry_too[] = "a randomly chosen item will be granted.",
        suppress_cmdassist[] =
            "(Suppress this assistance with !cmdassist in your config file.)",
        *cardinals[] = { "zero",  "one",  "two", "three", "four", "five" },
        too_many[] = "too many";
    int i;
    winid win;
    char buf[BUFSZ];

    win = create_nhwindow(NHW_TEXT);
    if (!win)
        return;
    for (i = 0; i < SIZE(wishinfo) - 1; ++i)
        putstr(win, 0, wishinfo[i]);
    if (!u.uconduct.wishes)
        putstr(win, 0, preserve_wishless);
    putstr(win, 0, "");
    Sprintf(buf, retry_info,
            (triesleft >= 0 && triesleft < SIZE(cardinals))
               ? cardinals[triesleft]
               : too_many,
            (triesleft < MAXWISHTRY) ? " more" : "",
            plur(triesleft));
    putstr(win, 0, buf);
    putstr(win, 0, retry_too);
    putstr(win, 0, "");
    if (iflags.cmdassist)
        putstr(win, 0, suppress_cmdassist);
    display_nhwindow(win, FALSE);
    destroy_nhwindow(win);
}

#define WISH_SUGGEST_MIN_SPELL_CHANCE 80      /* Lowest success chance of a suggested spell */
#define WISH_SUGGEST_MIN_SPELL_LEVEL 4        /* Lowest level of a spell on the list */
#define WISH_SUGGEST_MIN_SPELL_CASTINGS 5     /* Fewest castings a book gives, outside the alignment schools */
#define WISH_SUGGEST_MIN_SPELL_LEVEL_GAIN 2   /* Levels a spell is above what the hero has for its purpose */
#define WISH_SUGGEST_NO_SPELL_STANDING (-10)  /* Standing of a hero who has nothing for a purpose */
#define WISH_SUGGEST_STACK_SIZE 2             /* Count asked for when the type stacks */
#define WISH_SUGGEST_ENOUGH_STACK 2           /* Owned potions or scrolls of a type that make more no improvement */
#define WISH_SUGGEST_MIN_GAIN 3               /* Least value a suggestion adds to what it replaces */
#define WISH_SUGGEST_MIN_GAIN_PERCENT 30      /* The same, as a share of the value of what it replaces */
#define WISH_SUGGEST_HARDEST_TARGET_AC (-10)  /* Hardest armor class a weapon's hit chance is judged against */
#define WISH_SUGGEST_TARGET_AC_STEP 5         /* Step toward AC 0 when no weapon hits the harder target enough */
#define WISH_SUGGEST_MIN_TARGET_HITS 5        /* Hits in 20 the best weapon needs against a target */
#define WISH_SUGGEST_WEAPON_SCALE 10          /* Weapon values are counted in tenths */
#define WISH_SUGGEST_NEAR_TIE_PERCENT 10      /* A weapon this close to the best value counts as a near tie */
#define WISH_SUGGEST_WAND_RECHARGES 2         /* Most recharges of an attack wand worth charging */
#define WISH_SUGGEST_ENOUGH_STRENGTH STR18(75) /* Strength from which gauntlets of ogre power add too little */
#define WISH_SUGGEST_FAMILY_SIZE 5            /* Most members of a property family */
#define WISH_SUGGEST_NUM_CATEGORIES 16
#define WISH_SUGGEST_ANY_CATEGORY (-1)        /* "Whatever helps me most" */

/* Categories, in menu order */
#define WISH_CATEGORY_ONE_HANDED 0
#define WISH_CATEGORY_TWO_HANDED 1
#define WISH_CATEGORY_BODY_ARMOR 2
#define WISH_CATEGORY_CLOAK 3
#define WISH_CATEGORY_ROBE 4
#define WISH_CATEGORY_HELMET 5
#define WISH_CATEGORY_GLOVES 6
#define WISH_CATEGORY_BOOTS 7
#define WISH_CATEGORY_SHIELD 8
#define WISH_CATEGORY_RING 9
#define WISH_CATEGORY_AMULET 10
#define WISH_CATEGORY_SPELLBOOK 11
#define WISH_CATEGORY_WAND 12
#define WISH_CATEGORY_TOOL 13
#define WISH_CATEGORY_POTIONS 14
#define WISH_CATEGORY_SCROLLS 15

/* Quality a weapon wish asks for; readobjnam() grants each of them without a roll */
#define WISH_QUALITY_NORMAL 0
#define WISH_QUALITY_EXCEPTIONAL 1
#define WISH_QUALITY_EXCEPTIONAL_MYTHIC 2     /* Exceptional and Cyclopean */

/* Results of wish_suggest() */
#define WISH_SUGGEST_RETYPE 0             /* Back to the wish prompt */
#define WISH_SUGGEST_GRANT 1              /* buf holds the composed wish text */
#define WISH_SUGGEST_RANDOM 2             /* buf is empty: a random item, as Escape at the prompt gives */
#define WISH_SUGGEST_NOTHING 3            /* buf is "nothing" */

/* Menu row identifiers; 0 marks a heading */
#define WISH_SUGGEST_ROW_CATEGORY 1       /* Category c is row WISH_SUGGEST_ROW_CATEGORY + c */
#define WISH_SUGGEST_ROW_ANY 100          /* "Whatever helps me most" */
#define WISH_SUGGEST_ROW_TYPE 101         /* "Type the wish" */
#define WISH_SUGGEST_ROW_RANDOM 102       /* "Random item" */
#define WISH_SUGGEST_ROW_NOTHING 103      /* "No item" */
#define WISH_SUGGEST_ROW_DEBUG_SCORES 104
#define WISH_SUGGEST_ROW_DEBUG_TEST 105

/* The wish giver knows what the hero owns: the suggestions judge every owned object by its true type,
   enchantment, quality, artifact identity and curse status, whatever the player has identified. The
   granted object is no better known to the player than one from a typed wish */

/* Non-zero when the object is worn or wielded */
#define WISH_SUGGEST_WEAR_MASK(o) ((o)->owornmask & (W_ARMOR | W_ACCESSORY | W_WEP))

struct wish_suggest_category
{
    const char *name;          /* Menu row */
    const char *phrase;        /* Used in the confirmation */
    const char *better_phrase; /* Used in the confirmation when the hero owns an item to compare with; may be null */
    char oclass;
    uint64_t subtype_mask;     /* Bits (1 << oc_subtyp) accepted; 0 accepts the whole class */
    uchar weapon_kind;         /* 0 none, 1 one-handed, 2 two-handed */
};

static const struct wish_suggest_category wish_suggest_categories[WISH_SUGGEST_NUM_CATEGORIES] =
{
    { "One-handed weapon", "a powerful one-handed weapon", "a better one-handed weapon", WEAPON_CLASS, 0, 1 },
    { "Two-handed weapon", "a powerful two-handed weapon", "a better two-handed weapon", WEAPON_CLASS, 0, 2 },
    { "Body armor", "formidable body armor", "better body armor", ARMOR_CLASS, ((uint64_t) 1 << ARM_SUIT), 0 },
    { "Cloak", "an exquisite cloak", "a better cloak", ARMOR_CLASS, ((uint64_t) 1 << ARM_CLOAK), 0 },
    { "Robe", "an exquisite robe", "a better robe", ARMOR_CLASS, ((uint64_t) 1 << ARM_ROBE), 0 },
    { "Helmet", "a mighty helmet", "a better helmet", ARMOR_CLASS, ((uint64_t) 1 << ARM_HELM), 0 },
    { "Gloves", "exquisite gloves", "better gloves", ARMOR_CLASS, ((uint64_t) 1 << ARM_GLOVES), 0 },
    { "Boots", "exquisite boots", "better boots", ARMOR_CLASS, ((uint64_t) 1 << ARM_BOOTS), 0 },
    { "Shield", "a formidable shield", "a better shield", ARMOR_CLASS, ((uint64_t) 1 << ARM_SHIELD), 0 },
    { "Ring", "a magical ring", "a better ring", RING_CLASS, 0, 0 },
    { "Amulet", "a magical amulet", "a better amulet", AMULET_CLASS, 0, 0 },
    { "Spellbook", "a powerful spellbook", (const char *) 0, SPBOOK_CLASS, 0, 0 },
    { "Wand", "a powerful wand", (const char *) 0, WAND_CLASS, 0, 0 },
    { "Tool", "a useful tool", (const char *) 0, TOOL_CLASS, 0, 0 },
    { "Potions", "powerful potions", (const char *) 0, POTION_CLASS, 0, 0 },
    { "Scrolls", "powerful scrolls", (const char *) 0, SCROLL_CLASS, 0, 0 },
};

/* Menu headings and the categories listed under each */
struct wish_suggest_group
{
    const char *heading;
    int first_category;
    int last_category;
};

static const struct wish_suggest_group wish_suggest_groups[] =
{
    { "Weapons", WISH_CATEGORY_ONE_HANDED, WISH_CATEGORY_TWO_HANDED },
    { "Armor", WISH_CATEGORY_BODY_ARMOR, WISH_CATEGORY_SHIELD },
    { "Accessories", WISH_CATEGORY_RING, WISH_CATEGORY_AMULET },
    { "Other Magic Items", WISH_CATEGORY_SPELLBOOK, WISH_CATEGORY_TOOL },
    { "Consumables", WISH_CATEGORY_POTIONS, WISH_CATEGORY_SCROLLS },
};

/* What a property is worth to the hero; a property not listed is worth 0 */
struct wish_suggest_prop_value
{
    uchar prop;          /* enum prop_types */
    schar points;        /* Negative: an item conferring it is never suggested */
    boolean caster_only; /* Counts only for a hero who knows a spell */
};

static const struct wish_suggest_prop_value wish_suggest_prop_values[] =
{
    /* Resistance */
    { ANTIMAGIC, 10, FALSE }, { REFLECTING, 10, FALSE }, { FREE_ACTION, 9, FALSE },
    { HALF_SPELL_DAMAGE, 8, FALSE }, { DEATH_RESISTANCE, 7, FALSE }, { FIRE_IMMUNITY, 6, FALSE },
    { COLD_IMMUNITY, 6, FALSE }, { SHOCK_IMMUNITY, 6, FALSE }, { DISINTEGRATION_RESISTANCE, 6, FALSE },
    { POISON_RESISTANCE, 6, FALSE }, { STONE_RESISTANCE, 6, FALSE }, { DRAIN_RESISTANCE, 6, FALSE },
    { ACID_IMMUNITY, 5, FALSE }, { MAGIC_MISSILE_IMMUNITY, 5, FALSE }, { SLEEP_RESISTANCE, 5, FALSE },
    { SICK_RESISTANCE, 5, FALSE }, { CURSE_RESISTANCE, 5, FALSE }, { IMPROVED_FIRE_RESISTANCE, 5, FALSE },
    { IMPROVED_COLD_RESISTANCE, 5, FALSE }, { IMPROVED_SHOCK_RESISTANCE, 5, FALSE },
    { IMPROVED_MAGIC_MISSILE_RESISTANCE, 4, FALSE }, { IMPROVED_ACID_RESISTANCE, 4, FALSE },
    { FIRE_RESISTANCE, 4, FALSE }, { COLD_RESISTANCE, 4, FALSE }, { SHOCK_RESISTANCE, 4, FALSE },
    { CHARM_RESISTANCE, 4, FALSE }, { MIND_SHIELDING, 4, FALSE }, { STUN_RESISTANCE, 4, FALSE },
    { BISECTION_RESISTANCE, 4, FALSE }, { BRAIN_PROTECTION, 4, FALSE }, { MAGIC_MISSILE_RESISTANCE, 3, FALSE },
    { ACID_RESISTANCE, 3, FALSE }, { FEAR_RESISTANCE, 3, FALSE }, { LYCANTHROPY_RESISTANCE, 3, FALSE },
    { SLIME_RESISTANCE, 3, FALSE }, { POLYMORPH_RESISTANCE, 3, FALSE }, { CANCELLATION_RESISTANCE, 3, FALSE },
    { WOUNDING_RESISTANCE, 3, FALSE }, { PROTECTION_FROM_ARMOR_DESTRUCTION, 3, FALSE }, { HALLUC_RES, 2, FALSE },
    { FLASH_RESISTANCE, 2, FALSE }, { EYE_PROTECTION, 2, FALSE },
    /* Defense */
    { HALF_PHYSICAL_DAMAGE, 9, FALSE }, { DISPLACED, 6, FALSE }, { MAGICAL_STONESKIN, 6, FALSE },
    { MAGICAL_PROTECTION, 5, FALSE }, { MAGICAL_SHIELDING, 5, FALSE }, { INVISIBILITY, 5, FALSE },
    { MAGICAL_BARKSKIN, 4, FALSE }, { STEALTH, 4, FALSE },
    { HALF_PHYSICAL_DAMAGE_AGAINST_UNDEAD_AND_DEMONS, 4, FALSE }, { PROT_FROM_SHAPE_CHANGERS, 2, FALSE },
    /* Movement */
    { SUPER_FAST, 10, FALSE }, { LIGHTNING_FAST, 10, FALSE }, { ULTRA_FAST, 9, FALSE }, { PASSES_WALLS, 9, FALSE },
    { VERY_FAST, 8, FALSE }, { FLYING, 7, FALSE }, { FAST, 6, FALSE }, { TELEPORT_CONTROL, 5, FALSE },
    { MAGICAL_BREATHING, 5, FALSE }, { JUMPING, 3, FALSE }, { KNIGHT_JUMPING, 3, FALSE },
    { WATER_WALKING, 3, FALSE }, { SWIMMING, 3, FALSE }, { LEVITATION_CONTROL, 3, FALSE },
    { LEVITATION, 2, FALSE },
    /* Senses */
    { TELEPAT, 7, FALSE }, { DETECT_MONSTERS, 6, FALSE }, { XRAY_VISION, 6, FALSE }, { SEE_INVISIBLE, 5, FALSE },
    { BLIND_TELEPATHY, 5, FALSE }, { TRUE_SEEING, 5, FALSE }, { SEE_BLESSEDNESS, 5, FALSE }, { WARNING, 4, FALSE },
    { ASTRAL_VISION, 4, FALSE }, { SEARCHING, 3, FALSE }, { CLAIRVOYANT, 3, FALSE }, { ENHANCED_VISION, 3, FALSE },
    { INFRAVISION, 2, FALSE }, { WARN_UNDEAD, 2, FALSE }, { WARN_DEMON, 2, FALSE }, { ENHANCED_UNTRAP, 2, FALSE },
    { EDIBILITY_APPRAISAL, 2, FALSE }, { CORPSE_PROPERTY_APPRAISAL, 2, FALSE },
    { WARN_ORC, 1, FALSE }, { WARN_TROLL, 1, FALSE }, { WARN_GIANT, 1, FALSE }, { WARN_DRAGON, 1, FALSE },
    { WARN_ELF, 1, FALSE }, { WARN_DWARF, 1, FALSE }, { WARN_GNOLL, 1, FALSE }, { WARN_HUMAN, 1, FALSE },
    { WARN_LYCANTHROPE, 1, FALSE }, { WARN_ANGEL, 1, FALSE }, { WARN_OGRE, 1, FALSE }, { WARN_GNOME, 1, FALSE },
    /* Survival */
    { LIFESAVED, 10, FALSE }, { DIVINE_REGENERATION, 10, FALSE }, { RAPIDEST_REGENERATION, 9, FALSE },
    { RAPIDER_REGENERATION, 8, FALSE }, { RAPID_REGENERATION, 7, FALSE }, { REGENERATION, 6, FALSE },
    { POLYMORPH_CONTROL, 5, FALSE }, { DIVINE_ENDURANCE, 5, FALSE }, { SLOW_DIGESTION, 4, FALSE },
    { UNCHANGING, 3, FALSE }, { HALF_SLOW_DIGESTION, 2, FALSE }, { FIXED_ABIL, 2, FALSE },
    /* Magic */
    { RAPIDEST_ENERGY_REGENERATION, 9, TRUE }, { RAPIDER_ENERGY_REGENERATION, 8, TRUE },
    { RAPID_ENERGY_REGENERATION, 7, TRUE }, { ENERGY_REGENERATION, 6, TRUE }, { DIVINE_INTELLECT, 5, TRUE },
    { DIVINE_WISDOM, 5, TRUE }, { UNDEAD_CONTROL, 3, TRUE },
    /* Offense */
    { TITAN_STRENGTH, 8, FALSE }, { SUPER_HEROISM, 7, FALSE }, { MARTIAL_PROWESS, 6, FALSE }, { CONFLICT, 6, FALSE },
    { HEROISM, 5, FALSE }, { DIVINE_DEXTERITY, 5, FALSE }, { MAGICAL_KICKING, 3, FALSE },
    { DIVINE_CHARISMA, 2, FALSE }, { ADORNED, 1, FALSE },
    /* Harmful */
    { STUNNED, -1, FALSE }, { CONFUSION, -1, FALSE }, { BLINDED, -1, FALSE }, { DEAF, -1, FALSE },
    { SICK, -1, FALSE }, { STONED, -1, FALSE }, { STRANGLED, -1, FALSE }, { VOMITING, -1, FALSE },
    { GLIB, -1, FALSE }, { SLIMED, -1, FALSE }, { HALLUC, -1, FALSE }, { FUMBLING, -1, FALSE },
    { WOUNDED_LEGS, -1, FALSE }, { SLEEPY, -1, FALSE }, { HUNGER, -1, FALSE }, { AGGRAVATE_MONSTER, -1, FALSE },
    { TELEPORT, -1, FALSE }, { POLYMORPH, -1, FALSE }, { ODD_IDEAS, -1, FALSE }, { AIRLESS_ENVIRONMENT, -1, FALSE },
    { BLOCKS_CLAIRVOYANCE, -1, FALSE }, { SLOWED, -1, FALSE }, { CANCELLED, -1, FALSE },
    { HALVED_MAGIC_RESISTANCE, -1, FALSE }, { NO_MAGIC_RESISTANCE, -1, FALSE },
    { ONE_FOURTH_MAGIC_RESISTANCE, -1, FALSE }, { THREE_FOURTHS_MAGIC_RESISTANCE, -1, FALSE },
    { CHARMED, -1, FALSE }, { PARALYZED, -1, FALSE }, { FEARFUL, -1, FALSE }, { SLEEPING, -1, FALSE },
    { SUMMON_FORBIDDEN, -1, FALSE }, { SILENCED, -1, FALSE }, { FIRE_VULNERABILITY, -1, FALSE },
    { COLD_VULNERABILITY, -1, FALSE }, { SHOCK_VULNERABILITY, -1, FALSE }, { MAGIC_MISSILE_VULNERABILITY, -1, FALSE },
    { DOUBLE_PHYSICAL_DAMAGE, -1, FALSE }, { DOUBLE_SPELL_DAMAGE, -1, FALSE }, { BLOCKS_LEVITATION, -1, FALSE },
    { BLOCKS_FLYING, -1, FALSE }, { BLINDFOLDED, -1, FALSE }, { FOOD_POISONED, -1, FALSE },
    { MUMMY_ROT, -1, FALSE }, { CRAZED, -1, FALSE }, { UNDEAD_IMMOBILITY, -1, FALSE }, { LAUGHING, -1, FALSE },
    { TOTTERING, -1, FALSE },
};

/* Properties of which a stronger one makes a weaker one worthless */
struct wish_suggest_prop_family
{
    boolean weaker_counts;                   /* Holding any member counts as holding every member */
    uchar members[WISH_SUGGEST_FAMILY_SIZE]; /* Weakest first; NO_POWER fills the rest */
};

static const struct wish_suggest_prop_family wish_suggest_prop_families[] =
{
    { FALSE, { FAST, VERY_FAST, ULTRA_FAST, SUPER_FAST, LIGHTNING_FAST } },
    { FALSE, { REGENERATION, RAPID_REGENERATION, RAPIDER_REGENERATION, RAPIDEST_REGENERATION,
               DIVINE_REGENERATION } },
    { FALSE, { ENERGY_REGENERATION, RAPID_ENERGY_REGENERATION, RAPIDER_ENERGY_REGENERATION,
               RAPIDEST_ENERGY_REGENERATION, NO_POWER } },
    { FALSE, { HALF_SLOW_DIGESTION, SLOW_DIGESTION, NO_POWER, NO_POWER, NO_POWER } },
    { FALSE, { BLIND_TELEPATHY, TELEPAT, NO_POWER, NO_POWER, NO_POWER } },
    { FALSE, { HEROISM, SUPER_HEROISM, NO_POWER, NO_POWER, NO_POWER } },
    { TRUE, { FIRE_RESISTANCE, IMPROVED_FIRE_RESISTANCE, FIRE_IMMUNITY, NO_POWER, NO_POWER } },
    { TRUE, { COLD_RESISTANCE, IMPROVED_COLD_RESISTANCE, COLD_IMMUNITY, NO_POWER, NO_POWER } },
    { TRUE, { SHOCK_RESISTANCE, IMPROVED_SHOCK_RESISTANCE, SHOCK_IMMUNITY, NO_POWER, NO_POWER } },
    { TRUE, { MAGIC_MISSILE_RESISTANCE, IMPROVED_MAGIC_MISSILE_RESISTANCE, MAGIC_MISSILE_IMMUNITY, NO_POWER,
              NO_POWER } },
    { TRUE, { ACID_RESISTANCE, IMPROVED_ACID_RESISTANCE, ACID_IMMUNITY, NO_POWER, NO_POWER } },
};

/* Worth of a general mythic prefix power, by enum mythic_prefix_power_types. Negative: that much for a
   hero who knows a spell. 0: valued elsewhere, as a conferred property or as damage rounds */
static const schar wish_suggest_mythic_prefix_worth[MAX_MYTHIC_PREFIX_POWERS] =
{
    4,  /* Level drain */
    -4, /* Armor mana gain */
    4,  /* Armor hit point gain */
    4,  /* Life draining */
    1,  /* Shines light */
    0,  /* Armor death resistance */
    0,  /* Armor drain resistance */
    0,  /* Armor regeneration */
    0,  /* Armor mana regeneration */
    0,  /* Armor curse resistance */
    0,  /* Triple base damage */
    1,  /* Added enchantability */
    1,  /* Uncurseable */
    4,  /* Great strength */
    -4, /* Sorcery */
    4,  /* Great constitution */
    0,  /* Double base damage */
    1,  /* Counts as silver */
    -4, /* Spell casting */
    4,  /* Great accuracy */
    4,  /* Great damage */
    0,  /* Knight jumping */
    0,  /* See blessedness */
};

/* The same for suffix powers, by enum mythic_suffix_power_types */
static const schar wish_suggest_mythic_suffix_worth[MAX_MYTHIC_SUFFIX_POWERS] =
{
    2,  /* Lightness */
    -4, /* Sorcery */
    0,  /* Troll slaying */
    0,  /* Troll revival prevention */
    0,  /* Were slaying */
    0,  /* Lycanthropy resistance */
    0,  /* Giant slaying */
    0,  /* Demon slaying */
    0,  /* Angel slaying */
    0,  /* Ogre slaying */
    0,  /* Orc slaying */
    0,  /* Elf slaying */
    0,  /* Dragon slaying */
    0,  /* Undead destruction */
    0,  /* Speed */
    4,  /* Wounding */
    4,  /* Defense */
    4,  /* Sharpness */
    2,  /* Reach */
    4,  /* Luck */
    0,  /* Free action */
    0,  /* Fire resistance */
    0,  /* Cold resistance */
    0,  /* Shock resistance */
    0,  /* Cockatrice slaying */
    0,  /* Stone resistance */
    0,  /* Searching */
    0,  /* See invisible */
    1,  /* Returns to hand */
    0,  /* Stealth */
    0,  /* Warning */
};

/* Situations in which a listed item is worth suggesting */
enum wish_suggest_needs
{
    WISH_NEED_NONE = 0,
    WISH_NEED_CASTER,        /* The hero relies on spells: wish_suggest_caster() */
    WISH_NEED_LEVEL,         /* The hero is below the experience level cap */
    WISH_NEED_ILLNESS,       /* The hero has an illness a unicorn horn cures */
    WISH_NEED_STRENGTH,      /* The hero's strength is below WISH_SUGGEST_ENOUGH_STRENGTH */
    WISH_NEED_CHARGEABLE_WAND,     /* The hero owns a wand worth charging and no blessed scroll of charging */
    WISH_NEED_DEATH_SAFE,          /* The hero has reflection or death resistance, so a bounced ray is harmless */
    WISH_NEED_DISINTEGRATION_SAFE, /* The hero has reflection or disintegration resistance */
    WISH_NEED_STONING_SAFE,        /* The hero has reflection or stoning resistance */
    WISH_NEED_SAMURAI,             /* The hero is a Samurai, for Japanese items */
    WISH_NEED_WIZARD               /* The hero is a Wizard */
};

/* What a spell is for; spells of one purpose are compared by level */
enum wish_suggest_spell_purposes
{
    WISH_SPELL_NONE = 0,
    WISH_SPELL_ATTACK,     /* Damage from a distance to anything */
    WISH_SPELL_SMITE,      /* Damage from a distance to the unholy */
    WISH_SPELL_HEALING,
    WISH_SPELL_PROTECTION, /* A skin; the skins add up, so they are not compared */
    WISH_SPELL_KILL,
    WISH_SPELL_ALLY,
    WISH_SPELL_AREA
};

/* Why a list row is not suggested */
enum wish_suggest_row_results
{
    WISH_ROW_OK = 0,
    WISH_ROW_NOT_PERMITTED,
    WISH_ROW_NEED,
    WISH_ROW_OWNED,
    WISH_ROW_HAS_PROPERTY,
    WISH_ROW_SLOT_BLOCKED,
    WISH_ROW_NOT_BETTER,
    WISH_ROW_RESTRICTED_SCHOOL,
    WISH_ROW_KNOWN,
    WISH_ROW_CANNOT_CAST,
    WISH_ROW_TOO_MUCH_MANA
};

static const char *const wish_suggest_row_result_texts[] =
{
    "offered", "not permitted", "need", "owned", "has the property", "slot blocked", "not better",
    "restricted school", "known", "cannot cast", "too much mana",
};

/* The only items a suggestion gives. Rows of one category are tried in rank order, the lowest first;
   spellbooks have no rank and are tried by spell level, the highest first */
struct wish_suggest_item
{
    short otyp;
    uchar category;
    uchar rank;
    uchar key_prop; /* The property the item is wished for, or NO_POWER */
    uchar need;     /* enum wish_suggest_needs */
};

static const struct wish_suggest_item wish_suggest_items[] =
{
    /* One-handed weapons; a rank breaks a tie of value and skill cap */
    { KATANA, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_SAMURAI },
    { LONG_SWORD, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { ELVEN_DAGGER, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { DAGGER, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { AXE, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { MACE, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { WAR_HAMMER, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { MORNING_STAR, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { FLAIL, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { DWARVISH_SPEAR, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { SPEAR, WISH_CATEGORY_ONE_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { SILVER_SABER, WISH_CATEGORY_ONE_HANDED, 2, NO_POWER, WISH_NEED_NONE },
    { BROADSWORD, WISH_CATEGORY_ONE_HANDED, 2, NO_POWER, WISH_NEED_NONE },
    { SCIMITAR, WISH_CATEGORY_ONE_HANDED, 2, NO_POWER, WISH_NEED_NONE },
    { CLUB, WISH_CATEGORY_ONE_HANDED, 2, NO_POWER, WISH_NEED_NONE },
    { SHORT_SWORD, WISH_CATEGORY_ONE_HANDED, 3, NO_POWER, WISH_NEED_NONE },
    /* Two-handed weapons */
    { STAFF_OF_THE_MAGI, WISH_CATEGORY_TWO_HANDED, 1, NO_POWER, WISH_NEED_WIZARD },
    { TWO_HANDED_SWORD, WISH_CATEGORY_TWO_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { BATTLE_AXE, WISH_CATEGORY_TWO_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { DWARVISH_MATTOCK, WISH_CATEGORY_TWO_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    { QUARTERSTAFF, WISH_CATEGORY_TWO_HANDED, 1, NO_POWER, WISH_NEED_NONE },
    /* Body armor */
    { GRAY_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 1, ANTIMAGIC, WISH_NEED_NONE },
    { SILVER_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 2, REFLECTING, WISH_NEED_NONE },
    { RED_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, FIRE_IMMUNITY, WISH_NEED_NONE },
    { WHITE_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, COLD_IMMUNITY, WISH_NEED_NONE },
    { ORANGE_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, SLEEP_RESISTANCE, WISH_NEED_NONE },
    { BLACK_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, DISINTEGRATION_RESISTANCE, WISH_NEED_NONE },
    { BLUE_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, SHOCK_IMMUNITY, WISH_NEED_NONE },
    { GREEN_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, POISON_RESISTANCE, WISH_NEED_NONE },
    { YELLOW_DRAGON_SCALE_MAIL, WISH_CATEGORY_BODY_ARMOR, 3, ACID_IMMUNITY, WISH_NEED_NONE },
    /* Other armor */
    { CLOAK_OF_MAGIC_RESISTANCE, WISH_CATEGORY_CLOAK, 1, ANTIMAGIC, WISH_NEED_NONE },
    { ROBE_OF_THE_ARCHMAGI, WISH_CATEGORY_ROBE, 1, NO_POWER, WISH_NEED_WIZARD },
    { HELM_OF_TELEPATHY, WISH_CATEGORY_HELMET, 1, TELEPAT, WISH_NEED_NONE },
    { HELM_OF_BRILLIANCE, WISH_CATEGORY_HELMET, 1, NO_POWER, WISH_NEED_CASTER },
    { GAUNTLETS_OF_OGRE_POWER, WISH_CATEGORY_GLOVES, 1, NO_POWER, WISH_NEED_STRENGTH },
    { SPEED_BOOTS, WISH_CATEGORY_BOOTS, 1, VERY_FAST, WISH_NEED_NONE },
    { SHIELD_OF_REFLECTION, WISH_CATEGORY_SHIELD, 1, REFLECTING, WISH_NEED_NONE },
    /* Accessories */
    { RIN_FREE_ACTION, WISH_CATEGORY_RING, 1, FREE_ACTION, WISH_NEED_NONE },
    { AMULET_OF_REFLECTION, WISH_CATEGORY_AMULET, 1, REFLECTING, WISH_NEED_NONE },
    { AMULET_OF_LIFE_SAVING, WISH_CATEGORY_AMULET, 2, LIFESAVED, WISH_NEED_NONE },
    /* Spellbooks: arcane attacks */
    { SPE_CONE_OF_COLD, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_ICE_STORM, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_FIRE_STORM, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_GREATER_MAGIC_MISSILE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_FLAME_BURST, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_FORCE_STRIKE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_MAGIC_STORM, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_THUNDERSTRIKE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_GREATER_FROST_RAY, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    /* Spellbooks: clerical and healing */
    { SPE_FLAME_STRIKE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_GREATER_HEALING, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_PRODIGIOUS_HEALING, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    /* Spellbooks: celestial */
    { SPE_CELESTIAL_STORM, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_RAY_OF_RADIANCE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_WRATH_OF_GOD, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_HOLY_WORD, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_OBLITERATE, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_GUARDIAN_ANGEL, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_DIVINE_MOUNT, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_GOLD_DRAGON, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_ARCHON, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_ANCIENT_GOLD_DRAGON, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    /* Spellbooks: nature */
    { SPE_BARKSKIN, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_STONESKIN, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_ARROW_OF_DIANA, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_ROC, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_PHOENIX, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_SUMMON_OWLBEAR_PATRIARCH, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    /* Spellbooks: necromancy */
    { SPE_CREATE_SKELETON_LORD, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_CREATE_SKELETON_KING, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_TOUCH_OF_DEATH, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_FINGER_OF_DEATH, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    { SPE_POWER_WORD_KILL, WISH_CATEGORY_SPELLBOOK, 0, NO_POWER, WISH_NEED_NONE },
    /* Wands */
    { WAN_DEATH, WISH_CATEGORY_WAND, 1, NO_POWER, WISH_NEED_DEATH_SAFE },
    { WAN_DISINTEGRATION, WISH_CATEGORY_WAND, 2, NO_POWER, WISH_NEED_DISINTEGRATION_SAFE },
    { WAN_PETRIFICATION, WISH_CATEGORY_WAND, 3, NO_POWER, WISH_NEED_STONING_SAFE },
    /* Tools */
    { UNICORN_HORN, WISH_CATEGORY_TOOL, 1, NO_POWER, WISH_NEED_ILLNESS },
    { BAG_OF_HOLDING, WISH_CATEGORY_TOOL, 2, NO_POWER, WISH_NEED_NONE },
    /* Potions and scrolls */
    { POT_FULL_HEALING, WISH_CATEGORY_POTIONS, 1, NO_POWER, WISH_NEED_NONE },
    { POT_GAIN_LEVEL, WISH_CATEGORY_POTIONS, 2, NO_POWER, WISH_NEED_LEVEL },
    { SCR_GENOCIDE, WISH_CATEGORY_SCROLLS, 1, NO_POWER, WISH_NEED_NONE },
    { SCR_CONFLICT, WISH_CATEGORY_SCROLLS, 2, NO_POWER, WISH_NEED_NONE },
    { SCR_CHARGING, WISH_CATEGORY_SCROLLS, 3, NO_POWER, WISH_NEED_CHARGEABLE_WAND },
};

/* The order in which "Whatever helps me most" tries items */
static const short wish_suggest_priorities[] =
{
    UNICORN_HORN, GRAY_DRAGON_SCALE_MAIL, CLOAK_OF_MAGIC_RESISTANCE, SILVER_DRAGON_SCALE_MAIL,
    AMULET_OF_REFLECTION, SPEED_BOOTS, RIN_FREE_ACTION, AMULET_OF_LIFE_SAVING, BAG_OF_HOLDING, SCR_GENOCIDE,
    POT_FULL_HEALING,
};

/* An object of this type with no other state, for the helpers that take an object */
static void
wish_suggest_dummy(int otyp, struct obj *odummy)
{
    *odummy = zeroobj;
    odummy->otyp = (short) otyp;
    odummy->oclass = objects[otyp].oc_class;
    odummy->material = objects[otyp].oc_material;
    odummy->quan = 1L;
    set_obj_dknown(odummy, TRUE);
}

/* The next owned object after obj: the inventory and the contents of carried containers, at every depth */
static struct obj *
wish_suggest_next_owned(struct obj *obj)
{
    if (Has_contents(obj))
        return obj->cobj;
    while (obj)
    {
        if (obj->nobj)
            return obj->nobj;
        obj = (obj->where == OBJ_CONTAINED) ? obj->ocontainer : (struct obj *) 0;
    }
    return (struct obj *) 0;
}

/* How many objects of the type the hero owns */
static int
wish_suggest_count_owned(int otyp)
{
    struct obj *otmp;
    int64_t count = 0;

    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (otmp->otyp == otyp)
            count += (int64_t) otmp->quan;
    }
    return (count > 1000) ? 1000 : (int) count;
}

/* The hero relies on spells: a Healer, Priest or Wizard, or a hero with a spell school at Skilled or higher.
   Only for such a hero do spellcasting penalties and mana and casting bonuses count */
static boolean
wish_suggest_caster(void)
{
    int skill;

    if (Role_if(PM_HEALER) || Role_if(PM_PRIEST) || Role_if(PM_WIZARD))
        return TRUE;
    for (skill = P_FIRST_SPELL; skill <= P_LAST_SPELL; skill++)
    {
        if (P_SKILL_LEVEL(skill) >= P_SKILLED)
            return TRUE;
    }
    return FALSE;
}

/* One of the powers of the type that apply to the hero is the property */
static boolean
wish_suggest_confers(int otyp, int prop)
{
    int n;

    for (n = 1; n <= 3; n++)
    {
        if (wish_suggest_power(otyp, n) == prop && wish_suggest_power_applies(otyp, n))
            return TRUE;
    }
    return FALSE;
}

/* The hero has the property: from a permanent intrinsic, from an owned object other than apart that gives
   it now, or from an owned piece of armor, ring, amulet or artifact that would give it when worn */
static boolean
wish_suggest_has_prop(int prop, struct obj *apart)
{
    struct obj *otmp;

    if (prop <= 0 || prop > LAST_PROP)
        return FALSE;
    if ((u.uprops[prop].intrinsic & INTRINSIC) != 0)
        return TRUE;
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (otmp == apart)
            continue;
        if (otmp->where == OBJ_INVENT && item_is_giving_power(otmp, prop))
            return TRUE;
        if (WISH_SUGGEST_WEAR_MASK(otmp))
            continue;
        if ((otmp->oclass == ARMOR_CLASS || otmp->oclass == RING_CLASS || otmp->oclass == AMULET_CLASS)
            && wish_suggest_confers(otmp->otyp, prop))
            return TRUE;
        if (otmp->oartifact
            && ((int) artilist[otmp->oartifact].worn_prop == prop
                || (artilist[otmp->oartifact].spfx & prop_to_spfx(prop)) != 0))
            return TRUE;
    }
    return FALSE;
}

static const struct wish_suggest_prop_value *
wish_suggest_prop_entry(int prop)
{
    int i;

    if (prop == NO_POWER)
        return (const struct wish_suggest_prop_value *) 0;
    for (i = 0; i < SIZE(wish_suggest_prop_values); i++)
    {
        if ((int) wish_suggest_prop_values[i].prop == prop)
            return &wish_suggest_prop_values[i];
    }
    return (const struct wish_suggest_prop_value *) 0;
}

/* The family of the property and its place in it; null when it has none */
static const struct wish_suggest_prop_family *
wish_suggest_prop_family(int prop, int *index_ptr)
{
    int f, i;

    *index_ptr = 0;
    if (prop == NO_POWER)
        return (const struct wish_suggest_prop_family *) 0;
    for (f = 0; f < SIZE(wish_suggest_prop_families); f++)
    {
        for (i = 0; i < WISH_SUGGEST_FAMILY_SIZE; i++)
        {
            if ((int) wish_suggest_prop_families[f].members[i] == prop)
            {
                *index_ptr = i;
                return &wish_suggest_prop_families[f];
            }
        }
    }
    return (const struct wish_suggest_prop_family *) 0;
}

/* What gaining the property is worth to the hero: nothing when the hero has it or a stronger one of its
   family apart from the object apart, and less when a weaker one */
static int
wish_suggest_prop_gain(int prop, struct obj *apart)
{
    const struct wish_suggest_prop_value *pv = wish_suggest_prop_entry(prop);
    const struct wish_suggest_prop_family *family;
    int index, i, gain, member;

    if (!pv || pv->points <= 0 || (pv->caster_only && !wish_suggest_caster())
        || wish_suggest_has_prop(prop, apart))
        return 0;
    gain = (int) pv->points;
    family = wish_suggest_prop_family(prop, &index);
    if (family)
    {
        for (i = index + 1; i < WISH_SUGGEST_FAMILY_SIZE; i++)
        {
            member = (int) family->members[i];
            if (member != NO_POWER && wish_suggest_has_prop(member, apart))
                return 0;
        }
        for (i = index - 1; i >= 0; i--)
        {
            member = (int) family->members[i];
            if (wish_suggest_has_prop(member, apart))
            {
                pv = wish_suggest_prop_entry(member);
                if (pv && pv->points > 0)
                    gain -= (int) pv->points;
                break;
            }
        }
    }
    return (gain > 0) ? gain : 0;
}

/* The hero has the property a list row is wished for, a stronger one of its family, or, in a family where
   the weaker ones count, any member, apart from the object apart */
static boolean
wish_suggest_prop_held(int prop, struct obj *apart)
{
    const struct wish_suggest_prop_family *family;
    int index, i, member;

    if (wish_suggest_has_prop(prop, apart))
        return TRUE;
    family = wish_suggest_prop_family(prop, &index);
    if (!family)
        return FALSE;
    for (i = 0; i < WISH_SUGGEST_FAMILY_SIZE; i++)
    {
        member = (int) family->members[i];
        if (member == NO_POWER || i == index || (i < index && !family->weaker_counts))
            continue;
        if (wish_suggest_has_prop(member, apart))
            return TRUE;
    }
    return FALSE;
}

/* Power n (1 to 3) of the type */
static int
wish_suggest_power(int otyp, int n)
{
    switch (n)
    {
    case 1:
        return (int) objects[otyp].oc_oprop;
    case 2:
        return (int) objects[otyp].oc_oprop2;
    case 3:
        return (int) objects[otyp].oc_oprop3;
    default:
        break;
    }
    return NO_POWER;
}

/* Power n (1 to 3) of the type applies to the hero */
static boolean
wish_suggest_power_applies(int otyp, int n)
{
    uint64_t pflags = objects[otyp].oc_pflags;

    if (wish_suggest_power(otyp, n) == NO_POWER)
        return FALSE;
    switch (n)
    {
    case 1:
        return (boolean) ((pflags & P1_POWER_1_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY) == 0);
    case 2:
        return (boolean) ((pflags & P1_POWER_2_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY) == 0);
    case 3:
        return (boolean) ((pflags & P1_POWER_3_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY) == 0);
    default:
        break;
    }
    return FALSE;
}

/* A power of the type that applies to the hero is harmful, or its attribute bonus is a penalty */
static boolean
wish_suggest_harmful(int otyp)
{
    const struct wish_suggest_prop_value *pv;
    int n;

    for (n = 1; n <= 3; n++)
    {
        if (!wish_suggest_power_applies(otyp, n))
            continue;
        pv = wish_suggest_prop_entry(wish_suggest_power(otyp, n));
        if (pv && pv->points < 0)
            return TRUE;
    }
    /* For a spellbook, this field is the spell's radius */
    return (boolean) (objects[otyp].oc_class != SPBOOK_CLASS && objects[otyp].oc_attribute_bonus < 0);
}

/* 1 one-handed, 2 two-handed, 3 launcher, for a weapon or weapon-tool; 0 for anything else, including
   ammunition and missiles */
static int
wish_suggest_weapon_kind(int otyp)
{
    if ((objects[otyp].oc_class != WEAPON_CLASS && !is_otyp_weptool(otyp)) || is_otyp_ammo(otyp)
        || is_otyp_missile(otyp))
        return 0;
    if (is_otyp_launcher(otyp))
        return 3;
    if (is_otyp_bimanual(otyp))
        return 2;
    return 1;
}

/* The lowest enchantment get_init_enchantment() gives the type, which readobjnam() always honors */
static int
wish_suggest_enchantment(int otyp)
{
    switch (objects[otyp].oc_enchantable)
    {
    case ENCHTYPE_NO_ENCHANTMENT:
    case ENCHTYPE_GENERAL_WEAPON_ALWAYS_START_0:
    case ENCHTYPE_GENERAL_ARMOR_ALWAYS_START_0:
    case ENCHTYPE_PROJECTILE_ALWAYS_START_0:
        return 0;
    case ENCHTYPE_ALWAYS_2:
        return 2;
    case ENCHTYPE_ALWAYS_3:
        return 3;
    case ENCHTYPE_ALWAYS_4:
        return 4;
    case ENCHTYPE_ALWAYS_5:
        return 5;
    default:
        break;
    }
    return 1;
}

static int
wish_suggest_spell_chance(int otyp)
{
    return percent_success_for_type(otyp, (int) objects[otyp].oc_spell_level, TRUE);
}

/* Points of a hit point or mana bonus */
static int
wish_suggest_bonus_points(int64_t bonus, boolean percentage)
{
    int points = (int) (percentage ? bonus / 10 : bonus / 5);

    if (bonus > 0 && points < 1)
        points = 1;
    return points;
}

/* Carrying an item of the type in place of replaced, which may be null, would worsen the hero's encumbrance */
static boolean
wish_suggest_too_heavy(int otyp, struct obj *replaced)
{
    int weight = (int) objects[otyp].oc_weight - (replaced ? (int) replaced->owt : 0);

    return (boolean) (weight > 0 && calc_capacity(weight) > near_capacity());
}

/* The hero uses a launcher: one is owned, or a launcher skill is at least Basic */
static boolean
wish_suggest_archer(void)
{
    struct obj *otmp;

    if (P_SKILL_LEVEL(P_BOW) >= P_BASIC || P_SKILL_LEVEL(P_CROSSBOW) >= P_BASIC || P_SKILL_LEVEL(P_SLING) >= P_BASIC)
        return TRUE;
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (is_launcher(otmp))
            return TRUE;
    }
    return FALSE;
}

/* What one mythic power is worth */
static int
wish_suggest_mythic_power_worth(int power_type, int64_t parameter1, int general_worth, struct obj *apart)
{
    switch (power_type)
    {
    case MYTHIC_POWER_TYPE_CONFERS_PROPERTY:
        return wish_suggest_prop_gain((int) parameter1, apart);
    case MYTHIC_POWER_TYPE_SLAYING:
        return 2;
    case MYTHIC_POWER_TYPE_PREVENTS_REVIVAL:
        return 1;
    default:
        break;
    }
    if (general_worth < 0)
        return wish_suggest_caster() ? -general_worth : 0;
    return general_worth;
}

/* What the mythic qualities of the object are worth, apart from more base damage */
static int
wish_suggest_mythic_worth(struct obj *otmp, struct obj *apart)
{
    uint64_t powers;
    int worth = 0, i;

    powers = mythic_prefix_qualities[otmp->mythic_prefix].mythic_powers;
    for (i = 0; i < MAX_MYTHIC_PREFIX_POWERS; i++)
    {
        if ((powers & ((uint64_t) 1 << i)) != 0
            && mythic_power_applies_to_obj(otmp, mythic_prefix_powers[i].power_flags))
            worth += wish_suggest_mythic_power_worth((int) mythic_prefix_powers[i].power_type,
                                                     mythic_prefix_powers[i].parameter1,
                                                     (int) wish_suggest_mythic_prefix_worth[i], apart);
    }
    powers = mythic_suffix_qualities[otmp->mythic_suffix].mythic_powers;
    for (i = 0; i < MAX_MYTHIC_SUFFIX_POWERS; i++)
    {
        if ((powers & ((uint64_t) 1 << i)) != 0
            && mythic_power_applies_to_obj(otmp, mythic_suffix_powers[i].power_flags))
            worth += wish_suggest_mythic_power_worth((int) mythic_suffix_powers[i].power_type,
                                                     mythic_suffix_powers[i].parameter1,
                                                     (int) wish_suggest_mythic_suffix_worth[i], apart);
    }
    return worth;
}

/* The level a weapon skill is judged at: the current one, one higher when the skill can be advanced now */
static int
wish_suggest_skill_level(int skill)
{
    int skill_lvl;

    if (skill <= P_NONE || skill >= P_NUM_SKILLS || P_RESTRICTED(skill))
        return P_UNSKILLED;
    skill_lvl = (int) P_SKILL_LEVEL(skill);
    if (can_advance(skill, FALSE))
        skill_lvl++;
    return max(P_UNSKILLED, min(skill_lvl, (int) P_MAX_SKILL_LEVEL(skill)));
}

/* The to-hit of a wielded weapon of the type against a target of AC 0, as find_roll_to_hit() gives it outside
   two-weapon combat and riding, with the weapon's skill and, for a two-handed type, the two-handed skill */
static int
wish_suggest_weapon_to_hit(int otyp, int ench)
{
    const struct objclass *oc = &objects[otyp];
    int skill = (int) oc->oc_skill, skill_hit = 0;

    if (skill > P_NONE && skill < P_NUM_SKILLS)
        skill_hit = weapon_skill_hit_bonus((struct obj *) 0, skill, FALSE, FALSE, 0, wish_suggest_skill_level(skill),
                                           FALSE, FALSE, FALSE, FALSE);
    /* The two-handed skill is judged at its own level */
    if (is_otyp_bimanual(otyp))
        skill_hit += weapon_skill_hit_bonus((struct obj *) 0, P_TWO_HANDED_WEAPON, FALSE, FALSE, 0, 0, FALSE, FALSE,
                                            FALSE, FALSE);

    /* The average of the strength bonus; the plain one rolls for 18/xx strength */
    return 1 + Luck + (int) strength_tohit_bonus_core(ACURR(A_STR), TRUE) + dexterity_tohit_bonus(ACURR(A_DEX))
           + u.ubasehitinc + u.uhitinc + (int) (TO_HIT_LEVEL_MULTIPLIER * (double) u.ulevel)
           + (int) oc->oc_hitbonus + ench + skill_hit;
}

/* Why the weapon row cannot be suggested to this hero at all, or WISH_ROW_OK: the rules that do not depend on
   what the hero owns, at exceptional quality */
static int
wish_suggest_weapon_permitted(int row)
{
    int otyp = (int) wish_suggest_items[row].otyp, skill;
    const struct objclass *oc = &objects[otyp];

    skill = (int) oc->oc_skill;
    if (!wish_suggest_basic_eligible(otyp, (int) wish_suggest_items[row].category) || wish_suggest_harmful(otyp)
        || skill <= P_NONE || skill >= P_NUM_SKILLS || P_RESTRICTED(skill)
        || (Hate_silver && oc->oc_material == MAT_SILVER)
        || (oc->oc_aflags & A1_ITEM_VANISHES_ON_HIT) || (oc->oc_aflags2 & A2_REQUIRES_AND_EXPENDS_A_CHARGE)
        || !wish_suggest_weapon_quality_ok(otyp, WISH_QUALITY_EXCEPTIONAL))
        return WISH_ROW_NOT_PERMITTED;
    if (wish_suggest_need_percent((int) wish_suggest_items[row].need) < 100)
        return WISH_ROW_NEED;
    return WISH_ROW_OK;
}

/* The armor class weapons are judged against: WISH_SUGGEST_HARDEST_TARGET_AC, or the next step toward 0 while
   no weapon row the hero can be given hits it WISH_SUGGEST_MIN_TARGET_HITS times in 20. Depends only on the
   hero, so every weapon in one menu is judged against the same target. Draws no random number */
static int
wish_suggest_target_ac(void)
{
    int ac, row, otyp, cat;

    for (ac = WISH_SUGGEST_HARDEST_TARGET_AC; ac < 0; ac += WISH_SUGGEST_TARGET_AC_STEP)
    {
        for (row = 0; row < SIZE(wish_suggest_items); row++)
        {
            cat = (int) wish_suggest_items[row].category;
            if (cat != WISH_CATEGORY_ONE_HANDED && cat != WISH_CATEGORY_TWO_HANDED)
                continue;
            if (wish_suggest_weapon_permitted(row) != WISH_ROW_OK)
                continue;
            otyp = (int) wish_suggest_items[row].otyp;
            /* The swing hits when the to-hit exceeds d20 */
            if (wish_suggest_weapon_to_hit(otyp, objects[otyp].oc_enchantable ? wish_suggest_enchantment(otyp) : 0)
                + ac - 1 >= WISH_SUGGEST_MIN_TARGET_HITS)
                return ac;
        }
    }
    return 0;
}

/* Combat points of a wielded weapon of the type, in tenths (WISH_SUGGEST_WEAPON_SCALE): twice its chance to hit a
   target of wish_suggest_target_ac() times its average damage per swing, as find_roll_to_hit() and
   weapon_dmg_value() give them outside two-weapon combat and riding. A weapon that cannot hit the target is worth
   0, except against AC 0, where it counts one hit in 20. rounds is the number of times the base dice are rolled.
   hits_ptr gets the hits out of 20 and dmg4_ptr four times the damage; either may be null. Draws no random
   number */
static int
wish_suggest_weapon_combat(int otyp, int ench, int rounds, int *hits_ptr, int *dmg4_ptr)
{
    const struct objclass *oc = &objects[otyp];
    int skill = (int) oc->oc_skill, target_ac, hits, dmg4, skill_dmg = 0;
    int str = ACURR(A_STR);

    if (skill > P_NONE && skill < P_NUM_SKILLS)
        skill_dmg = weapon_skill_dmg_bonus((struct obj *) 0, skill, FALSE, FALSE, 0, wish_suggest_skill_level(skill),
                                           FALSE, FALSE, FALSE, FALSE);
    /* The two-handed skill is judged at its own level */
    if (is_otyp_bimanual(otyp))
        skill_dmg += weapon_skill_dmg_bonus((struct obj *) 0, P_TWO_HANDED_WEAPON, FALSE, FALSE, 0, 0, FALSE, FALSE,
                                            FALSE, FALSE);

    /* The swing hits when the to-hit exceeds d20 */
    target_ac = wish_suggest_target_ac();
    hits = max((target_ac == 0) ? 1 : 0, min(20, wish_suggest_weapon_to_hit(otyp, ench) + target_ac - 1));

    /* Four times the average of the small and large damage */
    dmg4 = rounds * ((int) oc->oc_wsdice * ((int) oc->oc_wsdam + 1) + 2 * (int) oc->oc_wsdmgplus
                     + (int) oc->oc_wldice * ((int) oc->oc_wldam + 1) + 2 * (int) oc->oc_wldmgplus);
    if (oc->oc_wedice > 0)
        dmg4 += 2 * (int) oc->oc_wedice * ((int) oc->oc_wedam + 1) + 4 * (int) oc->oc_wedmgplus;
    dmg4 += 4 * (ench + skill_dmg + (int) strength_damage_bonus_core(str, TRUE));
    if (dmg4 < 4)
        dmg4 = 4;

    if (hits_ptr)
        *hits_ptr = hits;
    if (dmg4_ptr)
        *dmg4_ptr = dmg4;
    return hits * dmg4 * WISH_SUGGEST_WEAPON_SCALE / 40;
}

/* What a weapon, weapon-tool, armor piece, ring or amulet of this type, enchantment and quality is worth to
   the hero, judging the properties the hero has apart from the object apart. A weapon's value is in tenths
   (WISH_SUGGEST_WEAPON_SCALE) and its fighting power comes from wish_suggest_weapon_combat(). Blessed, uncursed
   and cursed do not enter into it */
static int
wish_suggest_value(int otyp, int ench, int exceptionality, int mythic_prefix, int mythic_suffix, struct obj *apart)
{
    const struct objclass *oc = &objects[otyp];
    struct obj odummy;
    boolean caster = wish_suggest_caster();
    boolean weapon = (boolean) (oc->oc_class == WEAPON_CLASS || is_otyp_weptool(otyp));
    int64_t battrs;
    uint64_t aflags;
    int value = 0, n, m, rounds;

    if (!weapon && oc->oc_class != ARMOR_CLASS && oc->oc_class != RING_CLASS && oc->oc_class != AMULET_CLASS)
        return 0;

    wish_suggest_dummy(otyp, &odummy);
    odummy.exceptionality = (uchar) exceptionality;
    odummy.mythic_prefix = (uchar) mythic_prefix;
    odummy.mythic_suffix = (uchar) mythic_suffix;

    for (n = 1; n <= 3; n++)
    {
        if (wish_suggest_power_applies(otyp, n))
            value += wish_suggest_prop_gain(wish_suggest_power(otyp, n), apart);
    }
    if (mythic_prefix != 0 || mythic_suffix != 0)
        value += wish_suggest_mythic_worth(&odummy, apart);

    if (oc->oc_class == ARMOR_CLASS)
        value += (int) oc->oc_armor_class + ench;
    else if (weapon)
        value += (int) oc->oc_armor_class;
    if (oc->oc_class == ARMOR_CLASS || weapon)
        value += 2 * (int) oc->oc_magic_cancellation;

    if (caster && oc->oc_mana_bonus != 0
        && !(oc->oc_pflags & P1_MANA_BONUS_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY))
        value += wish_suggest_bonus_points(oc->oc_mana_bonus,
                                           (boolean) ((oc->oc_pflags & P1_MANA_PERCENTAGE_BONUS) != 0));
    if (oc->oc_hp_bonus != 0 && !(oc->oc_pflags & P1_HP_BONUS_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY))
        value += wish_suggest_bonus_points(oc->oc_hp_bonus,
                                           (boolean) ((oc->oc_pflags & P1_HP_PERCENTAGE_BONUS) != 0));
    if (oc->oc_pflags & P1_CONFERS_LUCK)
        value += 4;

    battrs = oc->oc_bonus_attributes;
    if (battrs != 0 && !(oc->oc_pflags & P1_ATTRIBUTE_BONUS_APPLIES_TO_INAPPROPRIATE_CHARACTERS_ONLY))
    {
        if (battrs & SETS_FIXED_ATTRIBUTE)
            m = 3;
        else if (oc->oc_attribute_bonus > 0)
            m = (oc->oc_attribute_bonus > 5) ? 5 : (int) oc->oc_attribute_bonus;
        else
            m = ench;
        if (m < 1)
            m = 1;
        if (m > 5)
            m = 5;

        if (battrs & BONUS_TO_STR)
            value += 2 * m;
        if (battrs & BONUS_TO_DEX)
            value += 2 * m;
        if (battrs & BONUS_TO_DAMAGE)
            value += 2 * m;
        if (battrs & BONUS_TO_HIT)
            value += 2 * m;
        if (battrs & BONUS_TO_CON)
            value += 2 * m;
        if ((battrs & BONUS_TO_ARCHERY) && wish_suggest_archer())
            value += 2 * m;
        if (caster)
        {
            if (battrs & BONUS_TO_INT)
                value += 2 * m;
            if (battrs & BONUS_TO_WIS)
                value += 2 * m;
            if (battrs & BONUS_TO_UNRESTRICTED_SPELL_CASTING)
                value += 2 * m;
            if (battrs & BONUS_TO_ALL_SPELL_CASTING)
                value += 2 * m;
        }
        /* Without FULL_MC_BONUS the engine gives a third of the bonus */
        if (battrs & BONUS_TO_MC)
            value += 2 * ((battrs & FULL_MC_BONUS) ? m : m / 3);
        if (battrs & BONUS_TO_AC)
            value += m;
        if (battrs & BONUS_TO_EXPERIENCE)
            value += m;
    }

    if (caster)
        value -= (int) (get_object_spell_casting_penalty(&odummy) / 5);

    if (weapon)
    {
        aflags = oc->oc_aflags;
        if (aflags & A1_CRITICAL_STRIKE)
            value += 4;
        if (aflags & A1_WOUNDING)
            value += 4;
        if (aflags & A1_LIFE_LEECH)
            value += 4;
        if (aflags & A1_SHARPNESS)
            value += 4;
        if (aflags & A1_VORPAL)
            value += 4;
        if (aflags & A1_LEVEL_DRAIN)
            value += 4;
        if (aflags & A1_DEALS_DOUBLE_DAMAGE_TO_PERMITTED_TARGETS)
            value += 4;
        if (oc->oc_aflags2 & A2_HITS_ADJACENT_SQUARES)
            value += 4;

        /* The base dice are rolled once per round, as in weapon_dmg_value() */
        rounds = get_exceptionality_multiplier((uchar) exceptionality);
        if (has_obj_mythic_triple_base_damage(&odummy))
            rounds += 2;
        else if (has_obj_mythic_double_base_damage(&odummy))
            rounds += 1;
        value = value * WISH_SUGGEST_WEAPON_SCALE
                + wish_suggest_weapon_combat(otyp, ench, rounds, (int *) 0, (int *) 0);
    }

    return value;
}

/* What an owned object is worth, by its true enchantment, quality and mythic qualities; armor of better than
   normal quality counts its extra armor class */
static int
wish_suggest_obj_value(struct obj *otmp)
{
    int value = wish_suggest_value(otmp->otyp, (int) otmp->enchantment, (int) otmp->exceptionality,
                                   (int) otmp->mythic_prefix, (int) otmp->mythic_suffix, otmp);

    if (otmp->oclass == ARMOR_CLASS)
        value += get_obj_exceptionality_ac_bonus(otmp);
    return value;
}

/* By how much a suggestion has to beat an item of this value to count as an improvement */
static int
wish_suggest_required_gain(int rival_value)
{
    /* The share is rounded up */
    int share = (rival_value * WISH_SUGGEST_MIN_GAIN_PERCENT + 99) / 100;

    return max(WISH_SUGGEST_MIN_GAIN, share);
}

/* The owned object competes for the slot of an armor piece in a category of armor_mask, or of any amulet or
   ring. Unworn cursed ones do not */
static boolean
wish_suggest_competes(struct obj *otmp, char oclass, uint64_t armor_mask)
{
    int sub;

    if (otmp->oclass != oclass)
        return FALSE;
    if (!WISH_SUGGEST_WEAR_MASK(otmp) && is_obj_cursed(otmp))
        return FALSE;
    switch (oclass)
    {
    case ARMOR_CLASS:
        sub = (int) objects[otmp->otyp].oc_subtyp;
        return (boolean) (sub >= 0 && sub < 64 && (armor_mask & ((uint64_t) 1 << sub)) != 0);
    case AMULET_CLASS:
    case RING_CLASS:
        return TRUE;
    default:
        break;
    }
    return FALSE;
}

/* The owned object that an armor piece, ring or amulet of type otyp would replace, and its value. A ring
   replaces a worn ring only when both hands have one: the weaker of those that can come off */
static struct obj *
wish_suggest_rival(int otyp, int *rival_value)
{
    struct obj *otmp, *best = (struct obj *) 0;
    int best_value = 0, value, sub;
    char oclass = objects[otyp].oc_class;
    uint64_t armor_mask = 0;

    *rival_value = 0;
    if (oclass == RING_CLASS)
    {
        if (!uleft || !uright)
            return (struct obj *) 0;
        for (otmp = uleft; otmp; otmp = (otmp == uleft) ? uright : (struct obj *) 0)
        {
            if (is_obj_cursed(otmp) || wish_suggest_superior(otmp))
                continue;
            value = wish_suggest_obj_value(otmp);
            if (!best || value < best_value)
            {
                best = otmp;
                best_value = value;
            }
        }
        *rival_value = best_value;
        return best;
    }

    sub = (int) objects[otyp].oc_subtyp;
    if (oclass == ARMOR_CLASS && sub >= 0 && sub < 64)
        armor_mask = (uint64_t) 1 << sub;
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (!wish_suggest_competes(otmp, oclass, armor_mask))
            continue;
        value = wish_suggest_obj_value(otmp);
        if (!best || value > best_value)
        {
            best = otmp;
            best_value = value;
        }
    }
    *rival_value = best_value;
    return best;
}

/* The object worn where an armor piece or amulet of the type would go */
static struct obj *
wish_suggest_worn_in_slot(int otyp)
{
    if (objects[otyp].oc_class == AMULET_CLASS)
        return uamul;
    if (objects[otyp].oc_class != ARMOR_CLASS)
        return (struct obj *) 0;
    switch (objects[otyp].oc_armor_category)
    {
    case ARM_SUIT:
        return uarm;
    case ARM_CLOAK:
        return uarmc;
    case ARM_HELM:
        return uarmh;
    case ARM_GLOVES:
        return uarmg;
    case ARM_BOOTS:
        return uarmf;
    case ARM_SHIELD:
        return (uarms && is_shield(uarms)) ? uarms : (struct obj *) 0;
    case ARM_ROBE:
        return uarmo;
    case ARM_BRACERS:
        return uarmb;
    default:
        break;
    }
    return (struct obj *) 0;
}

/* A worn object that nothing suggested should replace: an artifact, or armor of better than normal quality */
static boolean
wish_suggest_superior(struct obj *otmp)
{
    return (boolean) (otmp->oartifact != 0
                      || (otmp->oclass == ARMOR_CLASS && otmp->exceptionality > EXCEPTIONALITY_NORMAL));
}

/* No armor piece, ring or amulet of the type may be suggested: what is worn in its slot is superior or
   cursed. A ring needs both hands taken that way. An unworn owned object never blocks; it is compared */
static boolean
wish_suggest_slot_blocked(int otyp)
{
    struct obj *worn;
    boolean left, right;

    if (objects[otyp].oc_class == RING_CLASS)
    {
        left = (boolean) (uleft && (wish_suggest_superior(uleft) || is_obj_cursed(uleft)));
        right = (boolean) (uright && (wish_suggest_superior(uright) || is_obj_cursed(uright)));
        return (boolean) (left && right);
    }
    worn = wish_suggest_worn_in_slot(otyp);
    return (boolean) (worn && (wish_suggest_superior(worn) || (is_obj_bknown(worn) && is_obj_cursed(worn))));
}

/* 100 when the need of a list row is present, 0 when it is not */
static int
wish_suggest_need_percent(int need)
{
    struct obj *otmp;

    switch (need)
    {
    case WISH_NEED_CASTER:
        return wish_suggest_caster() ? 100 : 0;
    case WISH_NEED_LEVEL:
        return (u.ulevel < MAXULEV) ? 100 : 0;
    case WISH_NEED_ILLNESS:
        /* The illnesses in use_unicorn_horn()'s trouble list */
        return (Sick || FoodPoisoned || MummyRot) ? 100 : 0;
    case WISH_NEED_STRENGTH:
        return (ACURR(A_STR) < WISH_SUGGEST_ENOUGH_STRENGTH) ? 100 : 0;
    case WISH_NEED_CHARGEABLE_WAND:
    {
        boolean chargeable = FALSE;

        for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
        {
            if (otmp->otyp == SCR_CHARGING && is_obj_blessed(otmp))
                return 0;
            /* A wand of wishing explodes on its second recharge; an attack wand risks more with each one */
            if ((otmp->otyp == WAN_WISHING && otmp->recharged == 0)
                || ((otmp->otyp == WAN_DEATH || otmp->otyp == WAN_DISINTEGRATION || otmp->otyp == WAN_PETRIFICATION)
                    && (int) otmp->recharged <= WISH_SUGGEST_WAND_RECHARGES))
                chargeable = TRUE;
        }
        return chargeable ? 100 : 0;
    }
    case WISH_NEED_DEATH_SAFE:
        return (wish_suggest_has_prop(REFLECTING, (struct obj *) 0)
                || wish_suggest_has_prop(DEATH_RESISTANCE, (struct obj *) 0)) ? 100 : 0;
    case WISH_NEED_DISINTEGRATION_SAFE:
        return (wish_suggest_has_prop(REFLECTING, (struct obj *) 0)
                || wish_suggest_has_prop(DISINTEGRATION_RESISTANCE, (struct obj *) 0)) ? 100 : 0;
    case WISH_NEED_STONING_SAFE:
        return (wish_suggest_has_prop(REFLECTING, (struct obj *) 0)
                || wish_suggest_has_prop(STONE_RESISTANCE, (struct obj *) 0)) ? 100 : 0;
    case WISH_NEED_SAMURAI:
        return Role_if(PM_SAMURAI) ? 100 : 0;
    case WISH_NEED_WIZARD:
        return Role_if(PM_WIZARD) ? 100 : 0;
    case WISH_NEED_NONE:
    default:
        break;
    }
    return 100;
}

/* The school is one of the three a Priest's deity grants */
static boolean
wish_suggest_alignment_school(int skill)
{
    return (boolean) (skill == P_CELESTIAL_SPELL || skill == P_NATURE_SPELL || skill == P_NECROMANCY_SPELL);
}

/* The purpose of any spell type, listed or not */
static int
wish_suggest_spell_purpose(int otyp)
{
    const struct objclass *oc = &objects[otyp];
    int skill = (int) oc->oc_skill;

    switch (otyp)
    {
    case SPE_BARKSKIN:
    case SPE_STONESKIN:
        return WISH_SPELL_PROTECTION;
    case SPE_HOLY_WORD:
        return WISH_SPELL_AREA;
    case SPE_TOUCH_OF_DEATH:
    case SPE_FINGER_OF_DEATH:
    case SPE_DEATHSPELL:
    case SPE_POWER_WORD_KILL:
    case SPE_OBLITERATE:
    case SPE_GAZE_OF_PETRIFICATION:
    case SPE_DISINTEGRATE:
    case SPE_FLESH_TO_STONE:
    case SPE_TOUCH_OF_PETRIFICATION:
        return WISH_SPELL_KILL;
    case SPE_FLAME_STRIKE:
    case SPE_ARROW_OF_DIANA:
        return WISH_SPELL_ATTACK;
    default:
        break;
    }
    if (skill == P_HEALING_SPELL && (oc->oc_spell_dmg_dice > 0 || oc->oc_spell_dmg_plus > 0))
        return WISH_SPELL_HEALING;
    if (skill == P_ARCANE_SPELL && oc->oc_spell_range >= 2)
        return WISH_SPELL_ATTACK;
    if (skill == P_CELESTIAL_SPELL && oc->oc_spell_dmg_dice > 0 && oc->oc_spell_range >= 2)
        return WISH_SPELL_SMITE;
    /* In the alignment schools, the spells cast without a direction that have no radius and confer no property
       are the summons and creations */
    if (wish_suggest_alignment_school(skill) && oc->oc_dir == NODIR && oc->oc_spell_radius == 0
        && oc->oc_dir_subtype == 0)
        return WISH_SPELL_ALLY;
    return WISH_SPELL_NONE;
}

/* The spell is in the hero's list and not forgotten */
static boolean
wish_suggest_knows_spell(int otyp)
{
    int i;

    for (i = 0; i < MAXSPELL && spellid(i) != NO_SPELL; i++)
    {
        if (spellid(i) == otyp)
            return (boolean) (spellknow(i) > 0);
    }
    return FALSE;
}

/* The highest level among the spells of the purpose that the hero knows, or owns as a book */
static int
wish_suggest_spell_standing(int purpose)
{
    struct obj *otmp;
    int standing = WISH_SUGGEST_NO_SPELL_STANDING, i, spell_lvl;

    for (i = 0; i < MAXSPELL && spellid(i) != NO_SPELL; i++)
    {
        if (spellknow(i) <= 0 || wish_suggest_spell_purpose(spellid(i)) != purpose)
            continue;
        spell_lvl = (int) objects[spellid(i)].oc_spell_level;
        if (spell_lvl > standing)
            standing = spell_lvl;
    }
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (otmp->oclass != SPBOOK_CLASS || wish_suggest_spell_purpose(otmp->otyp) != purpose)
            continue;
        spell_lvl = (int) objects[otmp->otyp].oc_spell_level;
        if (spell_lvl > standing)
            standing = spell_lvl;
    }
    return standing;
}

/* How many castings learning the book gives; 999 for a spell that needs none prepared */
static int
wish_suggest_spell_castings(int otyp)
{
    int mc = objects[otyp].oc_material_components;

    if (mc <= 0)
        return 999;
    if (!learning_spellbook_yields_castings(otyp))
        return 0;
    return matlists[mc].spellsgained;
}

/* The book is ancient, very rare or gives few castings, which only a Priest's deity schools may suggest */
static boolean
wish_suggest_rare_book(int otyp)
{
    const struct objclass *oc = &objects[otyp];

    return (boolean) ((oc->oc_spell_flags & S1_SPELLBOOK_MUST_BE_READ_TO_IDENTIFY) != 0
                      || (oc->oc_flags4 & O4_VERY_RARE) != 0
                      || wish_suggest_spell_castings(otyp) < WISH_SUGGEST_MIN_SPELL_CASTINGS);
}

/* Why the listed spell is not suggested to this hero, or WISH_ROW_OK */
static int
wish_suggest_spell_result(int otyp)
{
    const struct objclass *oc = &objects[otyp];
    int skill = (int) oc->oc_skill, purpose;

    if (skill <= P_NONE || skill >= P_NUM_SKILLS || P_RESTRICTED(skill)
        || (!Role_if(PM_PRIEST) && wish_suggest_rare_book(otyp)))
        return WISH_ROW_RESTRICTED_SCHOOL;
    if (wish_suggest_knows_spell(otyp))
        return WISH_ROW_KNOWN;
    if (wish_suggest_spell_chance(otyp) < WISH_SUGGEST_MIN_SPELL_CHANCE)
        return WISH_ROW_CANNOT_CAST;
    if (get_spellbook_adjusted_mana_cost(otyp) > (double) u.uenmax)
        return WISH_ROW_TOO_MUCH_MANA;
    purpose = wish_suggest_spell_purpose(otyp);
    if (purpose != WISH_SPELL_PROTECTION
        && (int) oc->oc_spell_level < wish_suggest_spell_standing(purpose) + WISH_SUGGEST_MIN_SPELL_LEVEL_GAIN)
        return WISH_ROW_NOT_BETTER;
    return WISH_ROW_OK;
}

/* Rules that do not depend on what the hero owns: the type fits the category, this hero can wish for it as
   itself, and a spellbook keeps the rules of the list */
static boolean
wish_suggest_basic_eligible(int otyp, int cat)
{
    const struct wish_suggest_category *category = &wish_suggest_categories[cat];
    const struct objclass *oc;
    struct obj odummy;

    if (otyp <= STRANGE_OBJECT || otyp >= NUM_OBJECTS)
        return FALSE;
    oc = &objects[otyp];
    if (oc->oc_class != category->oclass)
        return FALSE;
    if (category->subtype_mask != 0
        && (oc->oc_subtyp < 0 || oc->oc_subtyp >= 64
            || (category->subtype_mask & ((uint64_t) 1 << oc->oc_subtyp)) == 0))
        return FALSE;
    if (category->weapon_kind != 0 && wish_suggest_weapon_kind(otyp) != (int) category->weapon_kind)
        return FALSE;
    if (!OBJ_NAME(*oc) || !*OBJ_NAME(*oc))
        return FALSE;
    if (is_otyp_nowish(otyp) || is_otyp_unique(otyp) || is_otyp_removed_from_the_game(otyp))
        return FALSE;
    /* A wish for a type with a special wishing chance may be downgraded */
    if ((oc->oc_flags3 & O3_NO_GENERATION) || (oc->oc_flags6 & O6_SPECIAL_WISHING_CHANCE))
        return FALSE;
    if ((oc->oc_flags2 & (O2_CURSED_MAGIC_ITEM | O2_GENERATED_CURSED))
        || (oc->oc_flags & (O1_BECOMES_CURSED_WHEN_WORN | O1_BECOMES_CURSED_WHEN_PICKED_UP_AND_DROPPED))
        || (oc->oc_pflags & P1_CONFERS_UNLUCK))
        return FALSE;
    /* Types readobjnam() substitutes */
    if (otyp == AMULET_OF_YENDOR || otyp == FAKE_AMULET_OF_YENDOR || otyp == CANDELABRUM_OF_INVOCATION
        || otyp == BELL_OF_OPENING || otyp == MAGIC_LAMP || otyp == SPE_BOOK_OF_THE_DEAD
        || otyp == SPE_BOOK_OF_MODRON || otyp == SPE_BLANK_PAPER)
        return FALSE;
    if (oc->oc_class == SPBOOK_CLASS)
    {
        if (!is_castable_spell_otyp(otyp) || (int) oc->oc_spell_level < WISH_SUGGEST_MIN_SPELL_LEVEL
            || wish_suggest_spell_castings(otyp) < 1 || wish_suggest_spell_purpose(otyp) == WISH_SPELL_NONE)
            return FALSE;
        /* A deity's school keeps its ancient, very rare and few-casting spells, for Priests only
           (wish_suggest_spell_result()) */
        if (!wish_suggest_alignment_school((int) oc->oc_skill) && wish_suggest_rare_book(otyp))
            return FALSE;
    }
    wish_suggest_dummy(otyp, &odummy);
    if (inappropriate_character_type(&odummy))
        return FALSE;
    /* No elven or dwarven gear for an orc, and no orcish gear for an elf or a dwarf */
    if (Race_if(PM_ORC) && (oc->oc_flags2 & (O2_ELVEN_ITEM | O2_DWARVEN_ITEM)))
        return FALSE;
    if ((Race_if(PM_ELF) || Race_if(PM_DWARF)) && (oc->oc_flags2 & O2_ORCISH_ITEM))
        return FALSE;
    return TRUE;
}

/* The owned object is a melee weapon or weapon-tool the hero could fight with instead of a suggested one;
   an unwielded cursed one does not count */
static boolean
wish_suggest_weapon_competes(struct obj *otmp)
{
    int kind;

    if (otmp->oclass != WEAPON_CLASS && !is_weptool(otmp))
        return FALSE;
    kind = wish_suggest_weapon_kind(otmp->otyp);
    if (kind != 1 && kind != 2)
        return FALSE;
    return (boolean) (WISH_SUGGEST_WEAR_MASK(otmp) || !is_obj_cursed(otmp));
}

/* The best competing weapon, of either handedness, and its value */
static struct obj *
wish_suggest_weapon_rival(int *rival_value)
{
    struct obj *otmp, *best = (struct obj *) 0;
    int value;

    *rival_value = 0;
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (!wish_suggest_weapon_competes(otmp))
            continue;
        value = wish_suggest_obj_value(otmp);
        if (!best || value > *rival_value)
        {
            best = otmp;
            *rival_value = value;
        }
    }
    return best;
}

/* A wielded object that rules out a weapon suggestion: an artifact, or a cursed weapon or weapon-tool */
static boolean
wish_suggest_wielded_blocks(struct obj *otmp)
{
    return (boolean) (otmp->oartifact != 0
                      || ((otmp->oclass == WEAPON_CLASS || is_weptool(otmp)) && is_obj_cursed(otmp)));
}

/* No weapon of the category is suggested, whatever the hero owns besides */
static boolean
wish_suggest_weapons_hidden(int cat)
{
    /* A Monk fights bare-handed */
    if (Role_if(PM_MONK))
        return TRUE;
    if (uwep && wish_suggest_wielded_blocks(uwep))
        return TRUE;
    if (uarms && uarms->oclass == WEAPON_CLASS && wish_suggest_wielded_blocks(uarms))
        return TRUE;
    return (boolean) (cat == WISH_CATEGORY_TWO_HANDED && uarms && is_shield(uarms) && is_obj_cursed(uarms));
}

/* The weapon type can be wished for at the quality without a roll */
static boolean
wish_suggest_weapon_quality_ok(int otyp, int quality)
{
    struct obj odummy;

    if (!can_otyp_have_exceptionality(otyp) || is_otyp_normally_non_exceptional(otyp))
        return FALSE;
    if (quality != WISH_QUALITY_EXCEPTIONAL_MYTHIC)
        return TRUE;
    wish_suggest_dummy(otyp, &odummy);
    odummy.exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
    return (boolean) ((mythic_prefix_qualities[MYTHIC_PREFIX_CYCLOPEAN].mythic_flags
                       & MYTHIC_FLAG_DIRECTLY_WISHABLE) != 0
                      && is_mythic_affix_ok(0, MYTHIC_PREFIX_CYCLOPEAN, &odummy, 1));
}

/* The least a weapon has to add, in tenths, to a weapon of this value it would replace */
static int
wish_suggest_weapon_required_gain(int rival_value)
{
    /* The share is rounded up */
    int share = (rival_value * WISH_SUGGEST_MIN_GAIN_PERCENT + 99) / 100;

    return max(WISH_SUGGEST_MIN_GAIN * WISH_SUGGEST_WEAPON_SCALE, share);
}

/* The quality an owned weapon has, as a WISH_QUALITY_* value */
static int
wish_suggest_weapon_quality(struct obj *otmp)
{
    if (otmp->exceptionality < EXCEPTIONALITY_EXCEPTIONAL)
        return WISH_QUALITY_NORMAL;
    return (otmp->mythic_prefix == MYTHIC_PREFIX_CYCLOPEAN) ? WISH_QUALITY_EXCEPTIONAL_MYTHIC
                                                           : WISH_QUALITY_EXCEPTIONAL;
}

/* Why the weapon row is not suggested at the quality, or WISH_ROW_OK; *value_ptr gets its value. A better quality
   of the rival's own type is an improvement whenever it is worth more; anything else has to beat the rival by the
   required gain. A two-handed weapon also has to make up for the worn shield it would take off */
static int
wish_suggest_weapon_row_result(int row, int quality, struct obj *rival, int rival_value, int *value_ptr)
{
    int otyp = (int) wish_suggest_items[row].otyp, value, shield_value, result;
    const struct objclass *oc = &objects[otyp];
    boolean compared = (boolean) (rival != 0);

    *value_ptr = 0;
    result = wish_suggest_weapon_permitted(row);
    if (result != WISH_ROW_OK)
        return result;
    if (!wish_suggest_weapon_quality_ok(otyp, quality))
        return WISH_ROW_NOT_PERMITTED;

    value = wish_suggest_value(otyp, oc->oc_enchantable ? wish_suggest_enchantment(otyp) : 0,
                               EXCEPTIONALITY_EXCEPTIONAL,
                               (quality == WISH_QUALITY_EXCEPTIONAL_MYTHIC) ? MYTHIC_PREFIX_CYCLOPEAN : 0, 0,
                               rival);
    if (value > 0 && wish_suggest_too_heavy(otyp, (uwep && wish_suggest_weapon_competes(uwep)) ? uwep
                                                                                               : (struct obj *) 0))
        value /= 2;
    *value_ptr = value;
    if (value < WISH_SUGGEST_WEAPON_SCALE)
        return WISH_ROW_NOT_BETTER;
    if (rival && rival->otyp == otyp && quality > wish_suggest_weapon_quality(rival))
        return (value > rival_value) ? WISH_ROW_OK : WISH_ROW_NOT_BETTER;
    if (wish_suggest_weapon_kind(otyp) == 2 && uarms && is_shield(uarms))
    {
        shield_value = wish_suggest_obj_value(uarms);
        if (shield_value > 0)
        {
            rival_value += shield_value * WISH_SUGGEST_WEAPON_SCALE;
            compared = TRUE;
        }
    }
    if (!compared)
        return (quality == WISH_QUALITY_EXCEPTIONAL) ? WISH_ROW_OK : WISH_ROW_NOT_BETTER;
    return (value - rival_value >= wish_suggest_weapon_required_gain(rival_value)) ? WISH_ROW_OK
                                                                                   : WISH_ROW_NOT_BETTER;
}

/* Row a ranks before row b among weapon rows that pass with values value_a and value_b: the higher value, then
   the skill with the higher maximum level, then the lower rank, then the row first in the list. Returns 1 when a
   comes first, -1 when b does and 0 only for the same row */
static int
wish_suggest_weapon_compare(int row_a, int value_a, int row_b, int value_b)
{
    int cap_a = (int) P_MAX_SKILL_LEVEL(objects[wish_suggest_items[row_a].otyp].oc_skill);
    int cap_b = (int) P_MAX_SKILL_LEVEL(objects[wish_suggest_items[row_b].otyp].oc_skill);

    if (value_a != value_b)
        return (value_a > value_b) ? 1 : -1;
    if (cap_a != cap_b)
        return (cap_a > cap_b) ? 1 : -1;
    if (wish_suggest_items[row_a].rank != wish_suggest_items[row_b].rank)
        return (wish_suggest_items[row_a].rank < wish_suggest_items[row_b].rank) ? 1 : -1;
    if (row_a != row_b)
        return (row_a < row_b) ? 1 : -1;
    return 0;
}

/* The skill of the weapon the hero wields, or P_NONE */
static int
wish_suggest_wielded_skill(void)
{
    return (uwep && wish_suggest_weapon_competes(uwep)) ? (int) objects[uwep->otyp].oc_skill : P_NONE;
}

/* Works out what the weapon category offers: at the lowest quality at which some row passes, the row that ranks
   first by wish_suggest_weapon_compare(), unless a row of the wielded weapon's skill comes within
   WISH_SUGGEST_NEAR_TIE_PERCENT of its value, which is then chosen. Returns TRUE when a row is chosen; the
   pointers get the quality asked for, the rival and its value, and the row, or -1. Draws no random number */
static boolean
wish_suggest_weapon_choice(int cat, int *quality_ptr, struct obj **rival_ptr, int *rival_value_ptr, int *best_row_ptr)
{
    int quality, row, value, best_value = 0, near_row, near_value = 0, wielded_skill;

    *quality_ptr = WISH_QUALITY_NORMAL;
    *rival_ptr = (struct obj *) 0;
    *rival_value_ptr = 0;
    *best_row_ptr = -1;
    if (wish_suggest_weapons_hidden(cat))
        return FALSE;
    *rival_ptr = wish_suggest_weapon_rival(rival_value_ptr);
    wielded_skill = wish_suggest_wielded_skill();

    for (quality = WISH_QUALITY_EXCEPTIONAL; quality <= WISH_QUALITY_EXCEPTIONAL_MYTHIC; quality++)
    {
        for (row = 0; row < SIZE(wish_suggest_items); row++)
        {
            if ((int) wish_suggest_items[row].category != cat
                || wish_suggest_weapon_row_result(row, quality, *rival_ptr, *rival_value_ptr, &value) != WISH_ROW_OK)
                continue;
            if (*best_row_ptr < 0 || wish_suggest_weapon_compare(row, value, *best_row_ptr, best_value) > 0)
            {
                *best_row_ptr = row;
                best_value = value;
            }
        }
        if (*best_row_ptr < 0)
            continue;

        /* A near tie goes to the skill the hero fights with */
        if (wielded_skill != P_NONE
            && (int) objects[wish_suggest_items[*best_row_ptr].otyp].oc_skill != wielded_skill)
        {
            near_row = -1;
            for (row = 0; row < SIZE(wish_suggest_items); row++)
            {
                if ((int) wish_suggest_items[row].category != cat
                    || (int) objects[wish_suggest_items[row].otyp].oc_skill != wielded_skill
                    || wish_suggest_weapon_row_result(row, quality, *rival_ptr, *rival_value_ptr, &value)
                           != WISH_ROW_OK
                    || value * 100 < best_value * (100 - WISH_SUGGEST_NEAR_TIE_PERCENT))
                    continue;
                if (near_row < 0 || wish_suggest_weapon_compare(row, value, near_row, near_value) > 0)
                {
                    near_row = row;
                    near_value = value;
                }
            }
            if (near_row >= 0)
                *best_row_ptr = near_row;
        }
        *quality_ptr = quality;
        return TRUE;
    }
    return FALSE;
}

/* The weapon type the category gives and the quality to ask for, or STRANGE_OBJECT */
static int
wish_suggest_weapon_pick(int cat, int *quality_ptr)
{
    struct obj *rival;
    int rival_value, best_row;

    if (!wish_suggest_weapon_choice(cat, quality_ptr, &rival, &rival_value, &best_row))
        return STRANGE_OBJECT;
    return (int) wish_suggest_items[best_row].otyp;
}

/* The hero owns an item that a candidate of category cat would be compared with */
static boolean
wish_suggest_category_has_rival(int cat)
{
    const struct wish_suggest_category *category = &wish_suggest_categories[cat];
    struct obj *otmp;

    if (!category->better_phrase)
        return FALSE;
    /* A ring is compared with a worn one only when both hands have one */
    if (category->oclass == RING_CLASS)
        return (boolean) (uleft && uright);
    for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
    {
        if (category->weapon_kind != 0 ? wish_suggest_weapon_competes(otmp)
                                       : wish_suggest_competes(otmp, category->oclass, category->subtype_mask))
            return TRUE;
    }
    return FALSE;
}

/* The list row of the type in the category, or -1 when it is not one of them */
static int
wish_suggest_list_row(int otyp, int cat)
{
    int row;

    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        if ((int) wish_suggest_items[row].otyp == otyp && (int) wish_suggest_items[row].category == cat)
            return row;
    }
    return -1;
}

/* What the key property of a list row adds to the row's value in its own comparison, so that it counts twice
   and in full even when the hero has a weaker one of its family; 0 when the hero has it apart from apart */
static int
wish_suggest_key_bonus(int row, struct obj *apart)
{
    const struct wish_suggest_prop_value *pv;
    int key = (int) wish_suggest_items[row].key_prop;

    if (key == NO_POWER || !wish_suggest_confers((int) wish_suggest_items[row].otyp, key)
        || wish_suggest_prop_held(key, apart))
        return 0;
    pv = wish_suggest_prop_entry(key);
    if (!pv || pv->points <= 0 || (pv->caster_only && !wish_suggest_caster()))
        return 0;
    return 2 * (int) pv->points - wish_suggest_prop_gain(key, apart);
}

/* Why a list row outside the weapon categories is not suggested, or WISH_ROW_OK. *score_ptr gets what decides
   between passing rows of the same order: the value of an armor piece, ring or amulet, the levels a spell is
   above what the hero has for its purpose, or 0 */
static int
wish_suggest_row_result(int row, int *score_ptr)
{
    const struct wish_suggest_item *item = &wish_suggest_items[row];
    int otyp = (int) item->otyp, cat = (int) item->category, value, rival_value, rival_row, rival_key, result;
    const struct objclass *oc = &objects[otyp];
    struct obj *otmp, *rival;

    *score_ptr = 0;
    if (!wish_suggest_basic_eligible(otyp, cat) || wish_suggest_harmful(otyp)
        || (Hate_silver && oc->oc_material == MAT_SILVER))
        return WISH_ROW_NOT_PERMITTED;
    if (oc->oc_class == ARMOR_CLASS)
    {
        /* Robes and cloaks stay permitted */
        if (Role_if(PM_MONK) && (oc->oc_armor_category == ARM_SUIT || oc->oc_armor_category == ARM_SHIELD))
            return WISH_ROW_NOT_PERMITTED;
        if (Role_if(PM_WIZARD) && oc->oc_armor_category == ARM_SUIT)
            return WISH_ROW_NOT_PERMITTED;
        /* No hand is free for a shield */
        if (oc->oc_armor_category == ARM_SHIELD && ((uwep && bimanual(uwep)) || u.twoweap))
            return WISH_ROW_NOT_PERMITTED;
    }
    /* No ring can be put on, as in the checks of Ring_on() */
    if (oc->oc_class == RING_CLASS
        && ((uarmg && is_obj_cursed(uarmg)) || (uwep && bimanual(uwep) && is_obj_cursed(uwep))))
        return WISH_ROW_NOT_PERMITTED;
    if (wish_suggest_need_percent((int) item->need) < 100)
        return WISH_ROW_NEED;

    /* Already owned: a wish for two potions or scrolls gives one or two, so two are enough */
    if (wish_suggest_count_owned(otyp)
        >= ((oc->oc_class == POTION_CLASS || oc->oc_class == SCROLL_CLASS) ? WISH_SUGGEST_ENOUGH_STACK : 1))
        return WISH_ROW_OWNED;
    /* A jar of medicinal salve with salve left cures sickness too */
    if (otyp == UNICORN_HORN)
    {
        for (otmp = invent; otmp; otmp = wish_suggest_next_owned(otmp))
        {
            if (otmp->otyp == JAR_OF_MEDICINAL_SALVE && otmp->charges > 0)
                return WISH_ROW_OWNED;
        }
    }

    if (oc->oc_class == SPBOOK_CLASS)
    {
        result = wish_suggest_spell_result(otyp);
        if (result == WISH_ROW_OK)
            *score_ptr = (int) oc->oc_spell_level - wish_suggest_spell_standing(wish_suggest_spell_purpose(otyp));
        return result;
    }

    if (cat < WISH_CATEGORY_BODY_ARMOR || cat > WISH_CATEGORY_AMULET)
        return (item->key_prop != NO_POWER && wish_suggest_prop_held((int) item->key_prop, (struct obj *) 0))
               ? WISH_ROW_HAS_PROPERTY : WISH_ROW_OK;

    /* An armor piece, ring or amulet has to improve on what it would replace */
    rival = wish_suggest_rival(otyp, &rival_value);
    if (item->key_prop != NO_POWER && wish_suggest_prop_held((int) item->key_prop, rival))
        return WISH_ROW_HAS_PROPERTY;
    if (wish_suggest_slot_blocked(otyp))
        return WISH_ROW_SLOT_BLOCKED;
    /* A listed item of the same or a better rank is not replaced, whatever the values say, unless the hero has
       its key property apart from it */
    rival_row = rival ? wish_suggest_list_row(rival->otyp, cat) : -1;
    if (rival_row >= 0 && (int) wish_suggest_items[rival_row].rank <= (int) item->rank)
    {
        rival_key = (int) wish_suggest_items[rival_row].key_prop;
        if (rival_key == NO_POWER || !wish_suggest_prop_held(rival_key, rival))
            return WISH_ROW_NOT_BETTER;
    }
    value = wish_suggest_value(otyp, oc->oc_enchantable ? wish_suggest_enchantment(otyp) : 0, EXCEPTIONALITY_NORMAL,
                               0, 0, rival)
            + wish_suggest_key_bonus(row, rival);
    if (value > 0 && wish_suggest_too_heavy(otyp, wish_suggest_worn_in_slot(otyp)))
        value /= 2;
    *score_ptr = value;
    if (value < 1 || (rival && value - rival_value < wish_suggest_required_gain(rival_value)))
        return WISH_ROW_NOT_BETTER;
    return WISH_ROW_OK;
}

/* The order of a row among the rows of its category that pass, the lowest first: the rank, or for a
   spellbook the spell level, the highest first */
static int
wish_suggest_row_order(int row)
{
    if ((int) wish_suggest_items[row].category == WISH_CATEGORY_SPELLBOOK)
        return -(int) objects[wish_suggest_items[row].otyp].oc_spell_level;
    return (int) wish_suggest_items[row].rank;
}

/* The rows the pick of a category outside the weapon categories is drawn from: among the rows that pass, those
   of the lowest order and, among them, of the highest score. *order_ptr and *score_ptr get those; returns the
   number of such rows, 0 when no row passes */
static int
wish_suggest_best_rows(int cat, int *order_ptr, int *score_ptr)
{
    int row, order, score, count = 0;

    *order_ptr = 0;
    *score_ptr = 0;
    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        if ((int) wish_suggest_items[row].category != cat || wish_suggest_row_result(row, &score) != WISH_ROW_OK)
            continue;
        order = wish_suggest_row_order(row);
        if (!count || order < *order_ptr || (order == *order_ptr && score > *score_ptr))
        {
            *order_ptr = order;
            *score_ptr = score;
            count = 1;
        }
        else if (order == *order_ptr && score == *score_ptr)
        {
            count++;
        }
    }
    return count;
}

/* The type "Whatever helps me most" gives, or STRANGE_OBJECT: the first in wish_suggest_priorities that passes */
static int
wish_suggest_priority_pick(void)
{
    int i, row, score;

    for (i = 0; i < SIZE(wish_suggest_priorities); i++)
    {
        for (row = 0; row < SIZE(wish_suggest_items); row++)
        {
            if (wish_suggest_items[row].otyp == wish_suggest_priorities[i])
            {
                if (wish_suggest_row_result(row, &score) == WISH_ROW_OK)
                    return (int) wish_suggest_priorities[i];
                break;
            }
        }
    }
    return STRANGE_OBJECT;
}

/* The type category cat (or WISH_SUGGEST_ANY_CATEGORY) gives and the quality to ask for, or STRANGE_OBJECT.
   Among rows of equal order and score one is drawn at random when draw is set, and the first is taken
   otherwise, so that the menu can ask what is offered without drawing */
static int
wish_suggest_pick(int cat, boolean draw, int *quality_ptr)
{
    int row, best, best_score, score, count, pick;

    *quality_ptr = WISH_QUALITY_NORMAL;
    if (cat == WISH_SUGGEST_ANY_CATEGORY)
        return wish_suggest_priority_pick();
    if (cat == WISH_CATEGORY_ONE_HANDED || cat == WISH_CATEGORY_TWO_HANDED)
        return wish_suggest_weapon_pick(cat, quality_ptr);

    count = wish_suggest_best_rows(cat, &best, &best_score);
    if (!count)
        return STRANGE_OBJECT;
    pick = draw ? rn2(count) : 0;
    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        if ((int) wish_suggest_items[row].category != cat || wish_suggest_row_order(row) != best
            || wish_suggest_row_result(row, &score) != WISH_ROW_OK || score != best_score)
            continue;
        if (pick-- == 0)
            return (int) wish_suggest_items[row].otyp;
    }
    return STRANGE_OBJECT;
}

/* The category has something to give; draws no random number */
static boolean
wish_suggest_category_offered(int cat)
{
    int quality;

    return (boolean) (wish_suggest_pick(cat, FALSE, &quality) != STRANGE_OBJECT);
}

/* The wish text for a type, such as "blessed erodeproof +1 speed boots", "blessed +1 gray dragon scale mail" (it
   cannot erode), "2 blessed scrolls of genocide", "blessed wand of death (0:n)" with n its most charges or, for a
   weapon at a quality, "blessed erodeproof +1 exceptional Cyclopean long sword" */
static void
wish_suggest_text(int otyp, int quality, char *buf)
{
    struct obj odummy;
    char namebuf[BUFSZ];
    char oclass = objects[otyp].oc_class;
    boolean stack = (boolean) ((oclass == WAND_CLASS || oclass == TOOL_CLASS || oclass == POTION_CLASS
                                || oclass == SCROLL_CLASS) && objects[otyp].oc_merge);
    int ench;

    wish_suggest_dummy(otyp, &odummy);
    buf[0] = '\0';
    if (stack)
        Sprintf(buf, "%d ", WISH_SUGGEST_STACK_SIZE);
    Strcat(buf, "blessed ");
    if ((oclass == WEAPON_CLASS || oclass == ARMOR_CLASS) && is_damageable(&odummy))
        Strcat(buf, "erodeproof ");
    if (objects[otyp].oc_enchantable)
    {
        ench = wish_suggest_enchantment(otyp);
        if (ench > 0)
            Sprintf(eos(buf), "+%d ", ench);
    }
    if (quality >= WISH_QUALITY_EXCEPTIONAL)
        Strcat(buf, "exceptional ");
    if (quality == WISH_QUALITY_EXCEPTIONAL_MYTHIC)
        Strcat(buf, mythic_prefix_qualities[MYTHIC_PREFIX_CYCLOPEAN].mythic_affix);
    /* actualoname() returns a rotating buffer */
    Strcpy(namebuf, actualoname(&odummy));
    Strcat(buf, stack ? makeplural(namebuf) : namebuf);
    /* readobjnam() grants a wand the charges asked for, up to its maximum */
    if (oclass == WAND_CLASS && objects[otyp].oc_charged)
        Sprintf(eos(buf), " (0:%d)", (int) get_obj_max_charge(&odummy));
}

static const char *const wish_suggest_spell_purpose_names[] =
{
    "none", "attack", "smite", "healing", "protection", "kill", "ally", "area",
};

/* A weapon value in tenths as text with one decimal, such as "12.5", written into buf */
static char *
wish_suggest_tenths(int value, char *buf)
{
    Sprintf(buf, "%s%d.%d", (value < 0) ? "-" : "", abs(value) / WISH_SUGGEST_WEAPON_SCALE,
            abs(value) % WISH_SUGGEST_WEAPON_SCALE);
    return buf;
}

/* Wizard mode: the weapon rows of a category, with their values and why each is or is not offered */
static void
wish_suggest_list_weapons(winid win, int cat)
{
    struct obj *rival;
    char buf[BUFSZ * 2], textbuf[BUFSZ], v1[32], v2[32], v3[32];
    const char *status;
    int quality, shown_quality, rival_value, best_row, best_value = 0, row, prev, otyp, value, value_mythic;
    int value_now, result, s, hits, dmg4;
    boolean chosen;

    chosen = wish_suggest_weapon_choice(cat, &quality, &rival, &rival_value, &best_row);
    if (wish_suggest_weapons_hidden(cat))
    {
        putstr(win, 0, "  (hidden: a Monk, or the wielded weapon or a cursed shield rules it out)");
        return;
    }
    shown_quality = chosen ? quality : WISH_QUALITY_EXCEPTIONAL_MYTHIC;
    if (chosen)
        (void) wish_suggest_weapon_row_result(best_row, quality, rival, rival_value, &best_value);
    Sprintf(buf, "  compared with %s (value %s, to beat by %s) against AC %d; asks for %s",
            rival ? cxname(rival) : "nothing", wish_suggest_tenths(rival_value, v1),
            wish_suggest_tenths(wish_suggest_weapon_required_gain(rival_value), v2), wish_suggest_target_ac(),
            !chosen ? "nothing" : (quality == WISH_QUALITY_EXCEPTIONAL_MYTHIC) ? "exceptional Cyclopean"
                                                                                : "exceptional");
    putstr(win, 0, buf);

    /* Each skill of the category, with the level it is judged at */
    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        if ((int) wish_suggest_items[row].category != cat)
            continue;
        s = (int) objects[wish_suggest_items[row].otyp].oc_skill;
        if (s <= P_NONE || s >= P_NUM_SKILLS)
            continue;
        for (prev = 0; prev < row; prev++)
        {
            if ((int) wish_suggest_items[prev].category == cat
                && (int) objects[wish_suggest_items[prev].otyp].oc_skill == s)
                break;
        }
        if (prev < row)
            continue;
        if (P_RESTRICTED(s))
            Sprintf(buf, "  skill %s: restricted", skill_name(s, FALSE));
        else
            Sprintf(buf, "  skill %s: judged %s (now %s, max %s)%s", skill_name(s, FALSE),
                    skill_level_name_core(wish_suggest_skill_level(s)), skill_level_name_core((int) P_SKILL_LEVEL(s)),
                    skill_level_name_core((int) P_MAX_SKILL_LEVEL(s)),
                    (s == wish_suggest_wielded_skill()) ? ", wielded" : "");
        putstr(win, 0, buf);
    }

    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        if ((int) wish_suggest_items[row].category != cat)
            continue;
        otyp = (int) wish_suggest_items[row].otyp;
        (void) wish_suggest_weapon_row_result(row, WISH_QUALITY_EXCEPTIONAL_MYTHIC, rival, rival_value, &value_mythic);
        (void) wish_suggest_weapon_row_result(row, WISH_QUALITY_EXCEPTIONAL, rival, rival_value, &value);
        (void) wish_suggest_weapon_combat(otyp, objects[otyp].oc_enchantable ? wish_suggest_enchantment(otyp) : 0,
                                          get_exceptionality_multiplier(EXCEPTIONALITY_EXCEPTIONAL), &hits, &dmg4);
        result = wish_suggest_weapon_row_result(row, shown_quality, rival, rival_value, &value_now);
        if (result != WISH_ROW_OK)
            status = wish_suggest_row_result_texts[result];
        else if (row == best_row)
            status = (rival && rival->otyp == otyp
                      && value_now - rival_value < wish_suggest_weapon_required_gain(rival_value))
                         ? "offered: same type, better quality"
                         : wish_suggest_row_result_texts[WISH_ROW_OK];
        else if (best_row >= 0 && wish_suggest_weapon_compare(row, value_now, best_row, best_value) > 0)
            status = "near tie: wielded skill offered";
        else if (value_now != best_value)
            status = "better value offered";
        else if (P_MAX_SKILL_LEVEL(objects[otyp].oc_skill)
                 != P_MAX_SKILL_LEVEL(objects[wish_suggest_items[best_row].otyp].oc_skill))
            status = "higher skill cap offered";
        else
            status = "better rank offered";
        wish_suggest_text(otyp, chosen ? quality : WISH_QUALITY_EXCEPTIONAL, textbuf);
        Sprintf(buf, "  %s: rank %d, hits %d/20 for %d.%02d, value %s exceptional, %s exceptional Cyclopean: %s",
                textbuf, (int) wish_suggest_items[row].rank, hits, dmg4 / 4, (dmg4 % 4) * 25,
                wish_suggest_tenths(value, v1), wish_suggest_tenths(value_mythic, v3), status);
        putstr(win, 0, buf);
    }
}

/* Wizard mode: every row of the list with what decides it, and why it is or is not offered */
static void
wish_suggest_list_scores(void)
{
    winid win;
    char buf[BUFSZ * 2], textbuf[BUFSZ];
    const struct objclass *oc;
    const char *status;
    struct obj *rival;
    int c, row, otyp, result, best, best_score, score, rival_value, value, purpose, quality;

    win = create_nhwindow(NHW_TEXT);
    putstr(win, 0, "Every row of the suggestion list, and why it is or is not offered:");
    otyp = wish_suggest_pick(WISH_SUGGEST_ANY_CATEGORY, FALSE, &quality);
    if (otyp != STRANGE_OBJECT)
    {
        wish_suggest_text(otyp, WISH_QUALITY_NORMAL, textbuf);
        Sprintf(buf, "Whatever helps me most: %s", textbuf);
    }
    else
    {
        Strcpy(buf, "Whatever helps me most: nothing");
    }
    putstr(win, 0, buf);
    putstr(win, 0, "");
    for (c = 0; c < WISH_SUGGEST_NUM_CATEGORIES; c++)
    {
        Sprintf(buf, "%s:", wish_suggest_categories[c].name);
        putstr(win, ATR_HEADING, buf);
        if (c == WISH_CATEGORY_ONE_HANDED || c == WISH_CATEGORY_TWO_HANDED)
        {
            wish_suggest_list_weapons(win, c);
            putstr(win, 0, "");
            continue;
        }
        (void) wish_suggest_best_rows(c, &best, &best_score);
        for (row = 0; row < SIZE(wish_suggest_items); row++)
        {
            if ((int) wish_suggest_items[row].category != c)
                continue;
            otyp = (int) wish_suggest_items[row].otyp;
            oc = &objects[otyp];
            result = wish_suggest_row_result(row, &score);
            if (result != WISH_ROW_OK)
                status = wish_suggest_row_result_texts[result];
            else if (wish_suggest_row_order(row) == best && score == best_score)
                status = wish_suggest_row_result_texts[WISH_ROW_OK];
            else if (wish_suggest_row_order(row) == best)
                status = (c == WISH_CATEGORY_SPELLBOOK) ? "larger gain offered" : "better value offered";
            else
                status = (c == WISH_CATEGORY_SPELLBOOK) ? "higher level offered" : "better rank offered";
            wish_suggest_text(otyp, WISH_QUALITY_NORMAL, textbuf);
            if (c == WISH_CATEGORY_SPELLBOOK)
            {
                purpose = wish_suggest_spell_purpose(otyp);
                Sprintf(buf, "  %s: %s, level %d, chance %d%%, mana %d, castings %d, standing %d: %s", textbuf,
                        wish_suggest_spell_purpose_names[purpose], (int) oc->oc_spell_level,
                        wish_suggest_spell_chance(otyp), (int) get_spellbook_adjusted_mana_cost(otyp),
                        wish_suggest_spell_castings(otyp), wish_suggest_spell_standing(purpose), status);
            }
            else if (c >= WISH_CATEGORY_BODY_ARMOR && c <= WISH_CATEGORY_AMULET)
            {
                rival = wish_suggest_rival(otyp, &rival_value);
                value = wish_suggest_value(otyp, oc->oc_enchantable ? wish_suggest_enchantment(otyp) : 0,
                                           EXCEPTIONALITY_NORMAL, 0, 0, rival)
                        + wish_suggest_key_bonus(row, rival);
                Sprintf(buf, "  %s: rank %d, value %d, rival %s (%d): %s", textbuf,
                        (int) wish_suggest_items[row].rank, value, rival ? cxname(rival) : "none", rival_value,
                        status);
            }
            else
            {
                Sprintf(buf, "  %s: rank %d: %s", textbuf, (int) wish_suggest_items[row].rank, status);
            }
            putstr(win, 0, buf);
        }
        putstr(win, 0, "");
    }
    display_nhwindow(win, FALSE);
    destroy_nhwindow(win);
}

/* Wizard mode: checks that readobjnam() parses every wish text that can be suggested back to its type, and a
   weapon text to its quality, and that every spellbook row keeps the rules of the list */
static void
wish_suggest_self_test(void)
{
    winid win;
    char textbuf[BUFSZ], copybuf[BUFSZ], buf[BUFSZ * 2];
    int row, otyp, cat, quality, first, last, total = 0, failures = 0;
    struct obj *otmp;
    boolean weapon, ok;

    win = create_nhwindow(NHW_TEXT);
    putstr(win, 0, "Suggestion texts that failed:");
    for (row = 0; row < SIZE(wish_suggest_items); row++)
    {
        otyp = (int) wish_suggest_items[row].otyp;
        cat = (int) wish_suggest_items[row].category;
        if (!wish_suggest_basic_eligible(otyp, cat))
        {
            /* For a spellbook the rules do not depend on the hero, so the row is a mistake in the list */
            if (objects[otyp].oc_class == SPBOOK_CLASS)
            {
                total++;
                failures++;
                wish_suggest_text(otyp, WISH_QUALITY_NORMAL, textbuf);
                Sprintf(buf, "%s (breaks a rule of the list)", textbuf);
                putstr(win, 0, buf);
            }
            continue;
        }
        weapon = (boolean) (cat == WISH_CATEGORY_ONE_HANDED || cat == WISH_CATEGORY_TWO_HANDED);
        first = weapon ? WISH_QUALITY_EXCEPTIONAL : WISH_QUALITY_NORMAL;
        last = weapon ? WISH_QUALITY_EXCEPTIONAL_MYTHIC : WISH_QUALITY_NORMAL;
        for (quality = first; quality <= last; quality++)
        {
            if (weapon && !wish_suggest_weapon_quality_ok(otyp, quality))
                continue;
            total++;
            wish_suggest_text(otyp, quality, textbuf);
            Strcpy(copybuf, textbuf);
            otmp = readobjnam(copybuf, (struct obj *) 0, FALSE, (boolean *) 0);
            ok = (boolean) (otmp && otmp != &naughtobj && otmp->otyp == otyp);
            if (ok && quality >= WISH_QUALITY_EXCEPTIONAL && otmp->exceptionality != EXCEPTIONALITY_EXCEPTIONAL)
                ok = FALSE;
            if (ok && quality == WISH_QUALITY_EXCEPTIONAL_MYTHIC && otmp->mythic_prefix != MYTHIC_PREFIX_CYCLOPEAN)
                ok = FALSE;
            if (!ok)
            {
                failures++;
                putstr(win, 0, textbuf);
            }
            if (otmp && otmp != &naughtobj)
                obfree(otmp, (struct obj *) 0);
        }
    }
    if (failures)
    {
        pline("%d of %d suggestion texts failed.", failures, total);
        display_nhwindow(win, FALSE);
    }
    else
    {
        pline("All %d suggestion texts parse.", total);
    }
    destroy_nhwindow(win);
}

/* The suggestion menu; returns the selected row, or WISH_SUGGEST_ROW_TYPE when it is cancelled. Building it
   draws no random number */
static int
wish_suggest_menu(void)
{
    winid win;
    anything any;
    menu_item *selected = (menu_item *) 0;
    boolean listed[WISH_SUGGEST_NUM_CATEGORIES];
    boolean any_listed = FALSE, any_offered, group_listed;
    boolean has_subtitle = (boolean) ((windowprocs.wincap2 & WC2_MENU_IS_FULL_SCREEN) != 0
                                      && (windowprocs.wincap2 & WC2_MENU_PROPER_SUBTITLE) != 0);
    const char *subtitle;
    char let = 'a';
    int c, g, n, quality, result = WISH_SUGGEST_ROW_TYPE;

    for (c = 0; c < WISH_SUGGEST_NUM_CATEGORIES; c++)
    {
        listed[c] = wish_suggest_category_offered(c);
        if (listed[c])
            any_listed = TRUE;
    }
    any_offered = (boolean) (wish_suggest_pick(WISH_SUGGEST_ANY_CATEGORY, FALSE, &quality) != STRANGE_OBJECT);
    if (!any_listed && !any_offered && !has_subtitle)
        pline("Nothing I can suggest would improve on what you have.");

    win = create_nhwindow(NHW_MENU);
    start_menu_style(win, GHMENU_STYLE_CHOOSE_SIMPLE);

    if (any_offered)
    {
        any = zeroany;
        add_menu(win, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR, "Generic",
                 MENU_UNSELECTED);
        any.a_int = WISH_SUGGEST_ROW_ANY;
        add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, "Whatever helps me most", MENU_UNSELECTED);
    }

    for (g = 0; g < SIZE(wish_suggest_groups); g++)
    {
        group_listed = FALSE;
        for (c = wish_suggest_groups[g].first_category; c <= wish_suggest_groups[g].last_category; c++)
        {
            if (listed[c])
                group_listed = TRUE;
        }
        if (!group_listed)
            continue;
        any = zeroany;
        add_menu(win, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
                 wish_suggest_groups[g].heading, MENU_UNSELECTED);
        for (c = wish_suggest_groups[g].first_category; c <= wish_suggest_groups[g].last_category; c++)
        {
            if (!listed[c])
                continue;
            any.a_int = WISH_SUGGEST_ROW_CATEGORY + c;
            add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, wish_suggest_categories[c].name,
                     MENU_UNSELECTED);
        }
    }

    any = zeroany;
    add_menu(win, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR, "Other Choices",
             MENU_UNSELECTED);
    any.a_int = WISH_SUGGEST_ROW_TYPE;
    add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, "Type the wish", MENU_UNSELECTED);
    any.a_int = WISH_SUGGEST_ROW_RANDOM;
    add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, "Random item", MENU_UNSELECTED);
    /* An explicit "nothing" returns from makewish() before the wish is counted */
    any.a_int = WISH_SUGGEST_ROW_NOTHING;
    add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR,
             u.uconduct.wishes == 0 ? "No item (keeps your wishless conduct)" : "No item", MENU_UNSELECTED);

#ifdef DEBUG
    if (wizard)
    {
        any = zeroany;
        add_menu(win, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR, "Debug",
                 MENU_UNSELECTED);
        any.a_int = WISH_SUGGEST_ROW_DEBUG_SCORES;
        add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, "Debug: list suggestion scores",
                 MENU_UNSELECTED);
        any.a_int = WISH_SUGGEST_ROW_DEBUG_TEST;
        add_menu(win, NO_GLYPH, &any, let++, 0, ATR_NONE, NO_COLOR, "Debug: test all suggestion texts",
                 MENU_UNSELECTED);
    }
#endif

    if (!has_subtitle)
        subtitle = (const char *) 0;
    else if (any_listed || any_offered)
        subtitle = "Choose a kind of item to be selected for you";
    else
        subtitle = "No suggestions found that improve on what you have";
    end_menu_ex(win, "What do you wish for?", subtitle);

    n = select_menu(win, PICK_ONE, &selected);
    if (n > 0 && selected)
    {
        result = selected[0].item.a_int;
        free((genericptr_t) selected);
    }
    destroy_nhwindow(win);
    return result;
}

/* Lets the game choose the wished-for item. Returns a WISH_SUGGEST_ result; on WISH_SUGGEST_GRANT, buf holds
   the wish text and *otyp_ptr the type it names */
static int
wish_suggest(char *buf, int *otyp_ptr)
{
    const struct wish_suggest_category *category;
    char qbuf[BUFSZ];
    int row, cat, otyp, quality;

    *otyp_ptr = STRANGE_OBJECT;
    for (;;)
    {
        row = wish_suggest_menu();
        if (row == WISH_SUGGEST_ROW_TYPE)
        {
            return WISH_SUGGEST_RETYPE;
        }
        else if (row == WISH_SUGGEST_ROW_RANDOM)
        {
            buf[0] = '\0';
            return WISH_SUGGEST_RANDOM;
        }
        else if (row == WISH_SUGGEST_ROW_NOTHING)
        {
            if (yn_query("Forgo this wish?") == 'y')
            {
                Strcpy(buf, "nothing");
                return WISH_SUGGEST_NOTHING;
            }
        }
        else if (row == WISH_SUGGEST_ROW_DEBUG_SCORES)
        {
            if (wizard)
                wish_suggest_list_scores();
        }
        else if (row == WISH_SUGGEST_ROW_DEBUG_TEST)
        {
            if (wizard)
                wish_suggest_self_test();
        }
        else if (row == WISH_SUGGEST_ROW_ANY
                 || (row >= WISH_SUGGEST_ROW_CATEGORY
                     && row < WISH_SUGGEST_ROW_CATEGORY + WISH_SUGGEST_NUM_CATEGORIES))
        {
            if (row == WISH_SUGGEST_ROW_ANY)
            {
                cat = WISH_SUGGEST_ANY_CATEGORY;
                Strcpy(qbuf, "Wish for a helpful item?");
            }
            else
            {
                cat = row - WISH_SUGGEST_ROW_CATEGORY;
                category = &wish_suggest_categories[cat];
                /* "Better" only when the hero owns an item to compare with */
                Sprintf(qbuf, "Wish for %s?",
                        wish_suggest_category_has_rival(cat) ? category->better_phrase : category->phrase);
            }
            /* Nothing is drawn before the player confirms */
            if (yn_query(qbuf) == 'y')
            {
                otyp = wish_suggest_pick(cat, TRUE, &quality);
                if (otyp != STRANGE_OBJECT)
                {
                    wish_suggest_text(otyp, quality, buf);
                    *otyp_ptr = otyp;
                    return WISH_SUGGEST_GRANT;
                }
            }
        }
        else
        {
            return WISH_SUGGEST_RETYPE;
        }
    }
}

void
makewish(boolean is_wiz_wish, boolean play_sound)
{
    char buf[BUFSZ] = DUMMY;
    char bufcpy[BUFSZ];
    char promptbuf[BUFSZ];
    struct obj *otmp, nothing;
    int tries = 0;
    int suggested_otyp = STRANGE_OBJECT;
    int64_t prev_artwish = u.uconduct.wisharti;

    promptbuf[0] = '\0';
    nothing = zeroobj; /* lint suppression; only its address matters */
    if (flags.verbose)
    {
        if (play_sound)
            play_sfx_sound(SFX_WISH_FOR_OBJECT);
        You("may wish for an object.");
    }
    ignore_onsleep_autosave = TRUE;
retry:
    Strcpy(promptbuf, "For what do you wish");
#ifdef GNH_MOBILE
    /* The GUI has a Suggest button */
    if (iflags.cmdassist && tries > 0)
        Strcat(promptbuf, " (enter 'help' for assistance)");
#else
    if (iflags.cmdassist && tries > 0)
        Strcat(promptbuf, " (? for suggestions, 'help' for assistance)");
    else
        Strcat(promptbuf, " (? for suggestions)");
#endif
    Strcat(promptbuf, "?");
    getlin_ex(GETLINE_WISHING, ATR_NONE, NO_COLOR, promptbuf, buf, (char*)0, (char*)0, (char*)0);
    (void) mungspaces(buf);
    suggested_otyp = STRANGE_OBJECT;
    if (buf[0] == '\033')
    {
        /* Escape takes a random item */
        buf[0] = '\0';
    }
    else if (!strcmp(buf, "?"))
    {
        buf[0] = '\0';
        if (wish_suggest(buf, &suggested_otyp) == WISH_SUGGEST_RETYPE)
            goto retry;
    }
    else if (!strcmpi(buf, "help"))
    {
        wishcmdassist(MAXWISHTRY - tries);
        goto retry;
    }
    /*
     *  Note: if they wished for and got a non-object successfully,
     *  otmp == &naughtobj.  That includes gold, or an artifact that
     *  has been denied.  Wishing for "nothing" requires a separate
     *  value to remain distinct.
     */
    Strcpy(bufcpy, buf);
    boolean isremovedfromgame = FALSE;
    otmp = readobjnam(buf, &nothing, is_wiz_wish, &isremovedfromgame);
    if (!otmp) {
        pline(isremovedfromgame ? "The requested object has been removed from the game." : "Nothing fitting that description exists in the game.");
        if (++tries < MAXWISHTRY)
            goto retry;
        pline1(thats_enough_tries);
        otmp = readobjnam((char *) 0, (struct obj *) 0, is_wiz_wish, (boolean*)0);
        if (!otmp)
        {
            ignore_onsleep_autosave = FALSE;
            return; /* for safety; should never happen */
        }
    } else if (otmp == &nothing) {
        /* explicitly wished for "nothing", presumably attempting
           to retain wishless conduct */
        ignore_onsleep_autosave = FALSE;
        return;
    }

    play_sfx_sound(SFX_WISH_FULFILLED);

    /* KMH, conduct */
    if (!u.uconduct.wishes++) 
    {
        livelog_printf(LL_CONDUCT | LL_WISH | (prev_artwish < u.uconduct.wisharti ? LL_ARTIFACT : 0),
            "made %s first wish - \"%s\"", uhis(), bufcpy);
    }
    else if (!prev_artwish && u.uconduct.wisharti) 
    {
        /* arti conduct handled in readobjnam() above */
        livelog_printf(LL_CONDUCT | LL_WISH | LL_ARTIFACT,
            "made %s first artifact wish - \"%s\"", uhis(), bufcpy);
    }
    else 
    {
        livelog_printf(LL_WISH | (prev_artwish < u.uconduct.wisharti ? LL_ARTIFACT : 0),
            "wished for \"%s\"", bufcpy);
    }

    issue_achievement(GUI_ACHIEVEMENT_MADE_A_WISH);

    if (otmp != &naughtobj)
    {
        const char
            *verb = ((Is_airlevel(&u.uz) || u.uinwater) ? "slip" : "drop"),
            *oops_msg = (u.uswallow
                         ? "Oops!  %s out of your reach!"
                         : (Is_airlevel(&u.uz) || Is_waterlevel(&u.uz)
                            || levl[u.ux][u.uy].typ < IRONBARS
                            || levl[u.ux][u.uy].typ >= ICE)
                            ? "Oops!  %s away from you!"
                            : "Oops!  %s to the floor!");

#ifdef WISH_TRACKER
        /* write it out to our universal wishtracker file */
        trackwish(bufcpy);
#endif
        /* The text of a suggested wish has to parse back to the type it was composed for. The item is
           identified no further than one from a typed wish */
        if (suggested_otyp != STRANGE_OBJECT && otmp->otyp != suggested_otyp)
            impossible("Suggested wish for %d produced %d.", suggested_otyp, (int) otmp->otyp);
        /* The(aobjnam()) is safe since otmp is unidentified -dlc */
        (void) hold_another_object(otmp, oops_msg,
                                   The(aobjnam(otmp, verb)),
                                   (const char *) 0, TRUE);
        u.uprayer_timeout += rn1(100, 50) / (Role_if(PM_PRIEST) ? 2 : 1); /* the gods take notice */
    }
    if(!is_wiz_wish)
        context.save_checkpoint = TRUE; /* A good point to save to make sure that obtained item remains and is not lost via crash or changed due to cheating */
    ignore_onsleep_autosave = FALSE;
}

void
summonblackblade(struct obj *spell_otmp)
{
    summonitem(spell_otmp, BLACK_BLADE_OF_DISINTEGRATION);
}

void
summonitem(struct obj *spell_otmp, int otyp)
{
    if (!spell_otmp)
        return;

    struct obj* otmp;

    otmp = mksobj(otyp, FALSE, FALSE, FALSE);
    if (otmp) 
    {
        otmp->age = d(objects[spell_otmp->otyp].oc_spell_dur_dice, objects[spell_otmp->otyp].oc_spell_dur_diesize) + objects[spell_otmp->otyp].oc_spell_dur_plus;
        set_obj_nomerge(otmp, 1);
        switch (spell_otmp->otyp)
        {
        case SPE_MAGE_ARMOR:
            otmp->enchantment = max(0, P_SKILL_LEVEL(objects[spell_otmp->otyp].oc_skill) - 1) * 2 + (u.ulevel - 1) / 4;
            break;
        case SPE_BLACK_BLADE_OF_DISASTER:
            otmp->enchantment = max(0, P_SKILL_LEVEL(objects[spell_otmp->otyp].oc_skill) - 1);
            break;
        default:
            break;
        }
        begin_existence(otmp);
        
        const char
            * verb = ((Is_airlevel(&u.uz) || u.uinwater) ? "slip" : "drop"),
            * oops_msg = (u.uswallow
                ? "Oops!  %s out of your reach!"
                : (Is_airlevel(&u.uz) || Is_waterlevel(&u.uz)
                    || levl[u.ux][u.uy].typ < IRONBARS
                    || levl[u.ux][u.uy].typ >= ICE)
                ? "Oops!  %s away from you!"
                : "Oops!  %s to the floor!");

        /* The(aobjnam()) is safe since otmp is unidentified -dlc */
        otmp = hold_another_object(otmp, oops_msg, The(aobjnam(otmp, verb)), (const char*)0, TRUE);

        if (otmp)
            set_obj_nomerge(otmp, 0);
    }
}

void
summonmagearmor(struct obj *spell_otmp)
{
    summonitem(spell_otmp, FORCE_FIELD_ARMOR);
}

struct monst*
summoncreature( // capitalize, markassummoned, disregardstrength, disregardhealth, bloodlust, pacifist, faithful
    int spl_otyp,
    int monst_id,
    const char* message_fmt, //input the summoning message with one %s, which is for the monster name
    uint64_t mmflags,
    uint64_t scflags)
{
    if (monst_id < LOW_PM)
        return (struct monst*)0;

    struct monst* mon = (struct monst*)0;
    boolean capitalize = !!(scflags & SUMMONCREATURE_FLAGS_CAPITALIZE); //capitalize the monster name for %s
    boolean markassummoned = !!(scflags & SUMMONCREATURE_FLAGS_MARK_AS_SUMMONED); //mark as summoned
    boolean disregardstrength = !!(scflags & SUMMONCREATURE_FLAGS_DISREGARDS_STRENGTH);
    boolean disregardhealth = !!(scflags & SUMMONCREATURE_FLAGS_DISREGARDS_HEALTH);
    boolean bloodlust = !!(scflags & SUMMONCREATURE_FLAGS_BLOODLUST);
    boolean pacifist = !!(scflags & SUMMONCREATURE_FLAGS_PACIFIST);
    boolean faithful = !!(scflags & SUMMONCREATURE_FLAGS_FAITHFUL);
    boolean protector = !!(scflags & SUMMONCREATURE_FLAGS_PROTECTOR);

    mon = makemon(&mons[monst_id], u.ux, u.uy, MM_PLAY_SUMMON_ANIMATION | MM_PLAY_SUMMON_SOUND | MM_ANIMATION_WAIT_UNTIL_END | mmflags);
    if (mon)
    {
        set_mon_issummoned(mon, markassummoned);
        set_mon_disregards_enemy_strength(mon, disregardstrength);
        set_mon_disregards_own_health(mon, disregardhealth);
        set_mon_hasbloodlust(mon, bloodlust);
        set_mon_ispacifist(mon, pacifist);
        set_mon_isprotector(mon, protector);

        if(!is_mon_isfaithful(mon))
            set_mon_isfaithful(mon, faithful);

        (void)tamedog(mon, (struct obj*) 0, TAMEDOG_FORCE_ALL, FALSE, 0, FALSE, FALSE, "");

        if(spl_otyp > STRANGE_OBJECT && ((objects[spl_otyp].oc_spell_dur_dice > 1 && objects[spl_otyp].oc_spell_dur_diesize > 1) || objects[spl_otyp].oc_spell_dur_plus))
            mon->summonduration = d(objects[spl_otyp].oc_spell_dur_dice, objects[spl_otyp].oc_spell_dur_diesize) + objects[spl_otyp].oc_spell_dur_plus;
        else
            mon->summonduration = 0;

        if(mon->summonduration > 0) //Otherwise, permanent
            begin_summontimer(mon);

        if(strcmp(message_fmt, "") != 0) //Strings do not match
            pline_ex(ATR_NONE, CLR_MSG_SPELL, message_fmt, capitalize ? Amonnam(mon) : a_monnam(mon)); //"%s appears in a puff of smoke!"
    }
    return mon;
}

void
summondemon(int spl_otyp)
{
    struct monst* mon = (struct monst*) 0;
    int monindex = 0;
    
    monindex = ndemon(A_NONE, TRUE, TRUE);
    
    if(monindex >= LOW_PM)
        mon = makemon(&mons[monindex], u.ux, u.uy, MM_NO_MONSTER_INVENTORY | MM_PLAY_SUMMON_ANIMATION | MM_CHAOTIC_SUMMON_ANIMATION | MM_PLAY_SUMMON_SOUND | MM_ANIMATION_WAIT_UNTIL_END);

    if (mon)
    {
        set_mon_issummoned(mon, TRUE);
        set_mon_disregards_enemy_strength(mon, TRUE);
        set_mon_disregards_own_health(mon, FALSE);
        set_mon_hasbloodlust(mon, TRUE);
        (void)tamedog(mon, (struct obj*) 0, TAMEDOG_FORCE_NON_UNIQUE, FALSE, 0, FALSE, FALSE, "");
        if ((objects[spl_otyp].oc_spell_dur_dice > 0 && objects[spl_otyp].oc_spell_dur_diesize > 0) || objects[spl_otyp].oc_spell_dur_plus > 0)
        {
            mon->summonduration = d(objects[spl_otyp].oc_spell_dur_dice, objects[spl_otyp].oc_spell_dur_diesize) + objects[spl_otyp].oc_spell_dur_plus;
            begin_summontimer(mon);
        }
        //play_sfx_sound_at_location(SFX_SUMMON_DEMON, mon->mx, mon->my);
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s appears before you in a puff of smoke!", Amonnam(mon));
    }
    else
        pline_ex1(ATR_NONE, CLR_MSG_ATTENTION, "However, nothing seems to happen.");

}

void
summondemogorgon(int spl_otyp)
{
    struct monst* mon = (struct monst*) 0;
    int monindex = PM_DEMOGORGON;

    if(!Blind)
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "A pitch black gate forms in the air before you...");
    else
        You_ex(ATR_NONE, CLR_MSG_SPELL, "start to smell unnatural stench of death and decay!");

    if (mvitals[monindex].mvflags & MV_GONE || mvitals[monindex].born > 0)
    {
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "However, nobody answers your call.");
        return;
    }

    mon = makemon(&mons[monindex], u.ux, u.uy, MM_PLAY_SUMMON_ANIMATION | MM_CHAOTIC_SUMMON_ANIMATION | MM_PLAY_SUMMON_SOUND | MM_ANIMATION_WAIT_UNTIL_END);

    if (mon)
    {
        //Demogorgon gets bored and goes back to the abyss
        set_mon_issummoned(mon, TRUE);
        set_mon_disregards_enemy_strength(mon, TRUE);
        set_mon_disregards_own_health(mon, FALSE);
        set_mon_hasbloodlust(mon, TRUE);
        if (u.ualign.type == A_CHAOTIC)
        {
            (void)tamedog(mon, (struct obj*)0, TAMEDOG_FORCE_ALL, FALSE, 0, FALSE, FALSE, "");
            //set_mon_mpeaceful(mon, TRUE);
            //set_mon_isprotector(mon, TRUE);
        }
        mon->summonduration = d(objects[spl_otyp].oc_spell_dur_dice, objects[spl_otyp].oc_spell_dur_diesize) + objects[spl_otyp].oc_spell_dur_plus;
        begin_summontimer(mon);
        if (!Blind)
            pline_ex(ATR_NONE, CLR_MSG_WARNING, "%s steps through the portal!", Monnam(mon));
        else
            You_feel_ex(ATR_NONE, CLR_MSG_WARNING, "a deeply evil presence near you!");
    }
    else
    {
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "However, nothing else happens");
    }
    if (!Blind)
    {
        if (!Deaf)
            pline_ex(ATR_NONE, CLR_MSG_WARNING, "%s hisses maliciously!", Monnam(mon));
    }
    else if(!Deaf)
        You_hear_ex(ATR_NONE, CLR_MSG_WARNING, "malicious hissing!");
}

void
summonbahamut(int spl_otyp UNUSED)
{
    struct monst* mon = (struct monst*) 0;
    int monindex = PM_BAHAMUT;

    if (Deaf)
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "You feel vibrations in the air...");
    else
        You_ex(ATR_NONE, CLR_MSG_SPELL, "start to hear a distinctive heavenly melody from a distance!");

    if ((mvitals[monindex].mvflags & MV_GONE) || mvitals[monindex].born > 0)
    {
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "However, the music stops suddenly.");
        return;
    }

    mon = makemon(&mons[monindex], u.ux, u.uy, MM_PLAY_SUMMON_ANIMATION | MM_LAWFUL_SUMMON_ANIMATION | MM_PLAY_SUMMON_SOUND | MM_ANIMATION_WAIT_UNTIL_END);

    if (mon)
    {
        (void)tamedog(mon, (struct obj*)0, TAMEDOG_FORCE_ALL, FALSE, 0, FALSE, FALSE, "");

        //set_mon_issummoned(mon, TRUE);
        set_mon_disregards_enemy_strength(mon, TRUE);
        set_mon_disregards_own_health(mon, FALSE);
        set_mon_hasbloodlust(mon, FALSE);
        if (!Blind)
            pline_ex(ATR_NONE, CLR_MSG_SPELL, "%s descends from the heavens!", Monnam(mon));
        else
            You_feel_ex(ATR_NONE, CLR_MSG_SPELL, "a %s presence near you!", is_peaceful(mon) ? "benevolent" : "threatening");

        if (!Blind)
        {
            if (is_peaceful(mon))
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s gazes at you and smiles.", Monnam(mon));
            else
                pline_ex(ATR_NONE, CLR_MSG_WARNING, "%s looks worringly angry.", Monnam(mon));
        }
        else if (!Deaf && is_peaceful(mon))
            You_hear_ex(ATR_NONE, CLR_MSG_POSITIVE, "deep voice greeting you.");
    }
    else
    {
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "However, nothing else happens");
    }

}

void
armageddon(void)
{
    struct monst* mon;
    int killstyle = 2; //0 or less = all monsters, but not pets or you, 1 = all monsters and pets, but not you, 2 or higher = also you
    if (Luck >= 0)
    {
        int stylemax = 3;
        if (Luck <= LUCKMAX / 2)
            stylemax++;
        if (P_SKILL_LEVEL(P_NECROMANCY_SPELL) == P_GRAND_MASTER)
            stylemax--;
        killstyle = rn2(stylemax);
    }

    for (mon = fmon; mon; mon = mon->nmon)
    {
        if (is_tame(mon) && killstyle <= 0)
            continue;

        if(!DEADMONSTER(mon))
        {
            mon->mhp = 0;
            xkilled(mon, canseemon(mon) ? XKILL_DROPDEAD : XKILL_NOMSG);
        }
    }

    if (killstyle >= 2)
    {
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Finally, the deadly spell catches up on you... You die.");
        Strcpy(killer.name, "armageddon");
        killer.format = KILLED_BY_AN;
        done(DIED);
    }
}

void
timestop(int duration, int max_duration)
{
    if (context.time_stopped)
    {
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "The flow of time stays still further!");
        restart_timestoptimer((int64_t)duration, (int64_t)max_duration);
    }
    else
    {
        pline_ex(ATR_NONE, CLR_MSG_SPELL, "The flow of time seems to slow down!");
        begin_timestoptimer((int64_t)duration);
    }
}

boolean
is_corpse_animation_spell(int otyp)
{
    switch (otyp)
    {
    case SPE_RAISE_MINOR_ZOMBIE:
    case SPE_RAISE_MINOR_MUMMY:
    case SPE_RAISE_GIANT_ZOMBIE:
    case SPE_RAISE_GIANT_MUMMY:
    case SPE_RAISE_DRACOLICH:
    case SPE_RAISE_ELDER_DRACOLICH:
        return TRUE;
    default:
        break;
    }
    return FALSE;
}

/* whether the last corpse-animation zap reached a corpse */
boolean
corpse_animation_found_corpse(void)
{
    return corpse_animation_hit_corpse;
}

int
mon_to_zombie(int montype)
{
    int zombietype = NON_PM;
    if (montype == PM_HUMAN || (mons[montype].mflags2 & M2_HUMAN) != 0)
        zombietype = PM_HUMAN_ZOMBIE;
    else if (montype == PM_DWARF || (mons[montype].mflags2 & M2_DWARF) != 0)
        zombietype = PM_DWARF_ZOMBIE;
    else if (montype == PM_ELF || (mons[montype].mflags2 & M2_ELF) != 0)
        zombietype = PM_ELF_ZOMBIE;
    else if (montype == PM_GNOLL || (mons[montype].mflags2 & M2_GNOLL) != 0)
        zombietype = PM_GNOLL_ZOMBIE;
    else if (montype == PM_GNOME || (mons[montype].mflags2 & M2_GNOME) != 0)
        zombietype = PM_GNOME_ZOMBIE;
    else if (montype == PM_ORC || (mons[montype].mflags2 & M2_ORC) != 0)
        zombietype = PM_ORC_ZOMBIE;
    else if (montype == PM_KOBOLD || mons[montype].mlet == S_KOBOLD)
        zombietype = PM_KOBOLD_ZOMBIE;
    else if (montype == PM_ETTIN)
        zombietype = PM_ETTIN_ZOMBIE;
    else if (montype == PM_GIANT || (mons[montype].mflags2 & M2_GIANT) != 0)
        zombietype = PM_GIANT_ZOMBIE;

    return zombietype;
}

int
mon_to_mummy(int montype)
{
    int zombietype = NON_PM;
    if (montype == PM_HUMAN || (mons[montype].mflags2 & M2_HUMAN) != 0)
        zombietype = PM_HUMAN_MUMMY;
    else if (montype == PM_DWARF || (mons[montype].mflags2 & M2_DWARF) != 0)
        zombietype = PM_DWARF_MUMMY;
    else if (montype == PM_ELF || (mons[montype].mflags2 & M2_ELF) != 0)
        zombietype = PM_ELF_MUMMY;
    else if (montype == PM_GNOLL || (mons[montype].mflags2 & M2_GNOLL) != 0)
        zombietype = PM_GNOLL_MUMMY;
    else if (montype == PM_GNOME || (mons[montype].mflags2 & M2_GNOME) != 0)
        zombietype = PM_GNOME_MUMMY;
    else if (montype == PM_ORC || (mons[montype].mflags2 & M2_ORC) != 0)
        zombietype = PM_ORC_MUMMY;
    else if (montype == PM_KOBOLD || mons[montype].mlet == S_KOBOLD)
        zombietype = PM_KOBOLD_MUMMY;
    else if (montype == PM_ETTIN)
        zombietype = PM_ETTIN_MUMMY;
    else if (montype == PM_GIANT || (mons[montype].mflags2 & M2_GIANT) != 0)
        zombietype = PM_GIANT_MUMMY;

    return zombietype;
}


static int
get_summon_monster_type(int otyp)
{
    switch(otyp)
    {
    case SPE_SUMMON_GRIZZLY_BEAR:
        return PM_GRIZZLY_BEAR;
    case SPE_SUMMON_OWLBEAR:
        return PM_OWLBEAR;
    case SPE_SUMMON_OWLBEAR_PATRIARCH:
        return PM_OWLBEAR_PATRIARCH;
    case SPE_SUMMON_COCKATRICE:
        return PM_COCKATRICE;
    case SPE_SUMMON_GIANT_COCKATRICE:
        return PM_GIANT_COCKATRICE;
    case SPE_SUMMON_GARGANTUAN_COCKATRICE:
        return PM_GARGANTUAN_COCKATRICE;
    case SPE_SUMMON_GIANT_SPIDER:
        return PM_GIANT_SPIDER;
    case SPE_SUMMON_PHASE_SPIDER:
        return PM_PHASE_SPIDER;
    case SPE_SUMMON_PURPLE_WORM:
        return PM_PURPLE_WORM;
    case SPE_SUMMON_GARGANTUAN_BEETLE:
        return PM_GARGANTUAN_BEETLE;
    case SPE_SUMMON_RAVEN:
        return PM_RAVEN;
    case SPE_SUMMON_WINTER_WOLF:
        return PM_WINTER_WOLF;
    case SPE_SUMMON_DIREWOLF:
        return PM_DIREWOLF;
    case SPE_SUMMON_GIANT_ANT:
        return PM_GIANT_ANT;
    case SPE_SUMMON_SOLDIER_ANT:
        return PM_SOLDIER_ANT;
    case SPE_SUMMON_BISON:
        return PM_BISON;
    case SPE_SUMMON_PEGASUS:
        return PM_PEGASUS;
    case SPE_SUMMON_ROC:
        return PM_ROC;
    default:
        break;
    }
    return NON_PM;
}

void
wish_insurance_check(int check_insurance)
{
    /* Save insurance checkpoint before zapping a wand of wishing or other similar device on mobile, since saving the game is disabled during wishing on mobile */
    /* Should be placed before charges are deducted; and omitted from random wish gain in order to avoid abuse */
    if (check_insurance)
    {
#ifdef GNH_MOBILE
#ifdef INSURANCE
        save_currentstate();
#endif
#endif
    }
}

void
reset_zap(void)
{
    obj_zapped = FALSE;
    corpse_animation_hit_corpse = FALSE;
    poly_zapped = 0;
    m_using = FALSE;
}

/*zap.c*/
