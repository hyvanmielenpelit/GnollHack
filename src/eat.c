/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    eat.c    $NHDT-Date: 1542765357 2018/11/21 01:55:57 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.197 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2012. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"

static int eatmdone(void);
static int eatfood(void);
static struct obj *costly_tin(int);
static int opentin(void);
static int unfaint(void);

static const char *food_xname(struct obj *, boolean);
static void choke(struct obj *);
static void recalc_wt(void);
static struct obj *touchfood(struct obj *);
static void do_reset_eat(void);
static void done_eating(boolean);
static void corpse_pre_effect(int, uchar);
static void givit(int, struct permonst *);
static void temporary_givit(int, int);
static void corpse_after_effect(int, uchar);
static void consume_tin(const char *);
static void start_tin(struct obj *);
static int eatcorpse(struct obj *);
static void start_eating(struct obj *, boolean);
static void food_pre_effect(struct obj *);
static void food_after_effect(struct obj *);
static int bite(void);
static int edibility_prompts(struct obj *);
static int rottenfood(struct obj *);
static void eatspecial(void);
static int bounded_increase(int, int, int);
static void accessory_has_effect(struct obj *);
static void eataccessory(struct obj *);
static const char *foodword(struct obj *);
static int tin_variety(struct obj *, boolean);
static boolean maybe_cannibal(int, boolean);
static int get_corpse_reqtime(struct obj*);
static int get_food_nmod(struct obj*, int);
static void add_nutrition_term(char *, size_t, boolean *, const char *, double, const char *);
static void add_nutrition_item_term(char *, size_t, boolean *, int *, struct obj *);


char msgbuf[BUFSZ];

/* also used to see if you're allowed to eat cats and dogs */
#define CANNIBAL_ALLOWED() (Role_if(PM_CAVEMAN) || Race_if(PM_ORC))

/* Rider corpses are treated as non-rotting so that attempting to eat one
   will be sure to reach the stage of eating where that meal is fatal */
/* non-rotting non-corpses; unlike lizard corpses, these items will behave
   as if rotten if they are cursed (fortune cookies handled elsewhere) */
static NEARDATA const char comestibles[] = { FOOD_CLASS, REAGENT_CLASS, 0 };
static NEARDATA const char offerfodder[] = { FOOD_CLASS, AMULET_CLASS,
                                                 0 };

/* Gold must come first for getobj(). */
static NEARDATA const char allobj[] = {
    COIN_CLASS,   WEAPON_CLASS, ARMOR_CLASS,  POTION_CLASS,
    SCROLL_CLASS, WAND_CLASS,   RING_CLASS,   AMULET_CLASS, MISCELLANEOUS_CLASS,
    FOOD_CLASS,   REAGENT_CLASS,  TOOL_CLASS,   GEM_CLASS, ART_CLASS,
    ROCK_CLASS,      BALL_CLASS,   CHAIN_CLASS,  SPBOOK_CLASS, 0
};

static boolean force_save_hs = FALSE;

/* see hunger states in hack.h - texts used on bottom line */
const char *hu_stat[] = { "Satiated", "        ", "Hungry  ", "Weak    ",
                          "Fainting", "Fainted ", "Starved " };

extern const char *const enc_stat[]; /* defined in botl.c */

/*
 * Decide whether a particular object can be eaten by the possibly
 * polymorphed character.  Not used for monster checks.
 */
boolean
is_edible(struct obj *obj)
{
    /* protect invocation tools but not Rider corpses (handled elsewhere)*/
    /* if (obj->oclass != FOOD_CLASS && obj_resists(obj, 0, 0)) */
    if (is_obj_unique(obj) || obj->oartifact
        || is_obj_indestructible(obj))
        return FALSE;
    /* above also prevents the Amulet from being eaten, so we must never
       allow fake amulets to be eaten either [which is already the case] */

    if (metallivorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_metallic(obj)
        && (!rust_causing_and_ironvorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) || is_rustprone(obj)))
        return TRUE;

    if (lithovorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_lithovore(obj) && !((In_sokoban(&u.uz) && obj->otyp == BOULDER)))
        return TRUE;

    if (magicvorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_magicvore(obj))
        return TRUE;

    if (woodvorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_woodvore(obj))
        return TRUE;

    if (bonevorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_bonevore(obj))
        return TRUE;

    if (chitinvorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_chitinvore(obj))
        return TRUE;

    if (toothvorous(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_obj_edible_by_toothvore(obj))
        return TRUE;

    /* Ghouls only eat non-veggy corpses or eggs (see dogfood()) */
    if (u.umonnum == PM_GHOUL)
        return (boolean)((obj->otyp == CORPSE && obj->corpsenm >= LOW_PM
                          && !vegan(&mons[obj->corpsenm]))
                         || (obj->otyp == EGG));

    if (slurps_items(&mons[Upolyd ? u.umonnum : urace.monsternum]) && is_slurpable(obj)
        /* [g.cubes can eat containers and retain all contents
            as engulfed items, but poly'd player can't do that] */
        && !Has_contents(obj))
        return TRUE;

    //boolean carnivorous = carnivorous(youmonst.data);
    //boolean isgnoll = is_gnoll(youmonst.data);
    //boolean isorc = is_orc(youmonst.data);

    /* return (boolean) !!index(comestibles, obj->oclass); */
    return (boolean)is_obj_normally_edible(obj);
}

const char*
is_nonedible_corpse_material(struct permonst *ptr, struct obj *obj)
{
    if (!ptr || !obj || obj->otyp != CORPSE)
        return (const char*)0;

    if (slurps_items(ptr) && is_slurpable(obj))
        return (const char*)0;

    if (is_metallic(obj))
    {
        if (metallivorous(ptr))
            return (const char*)0;
        else if (rust_causing_and_ironvorous(ptr) && is_rustprone(obj))
        {
            //if (is_obj_oerodeproof(obj))
            //    return is_obj_rknown(obj) ? "rustproof" : "not tasty metal";
            //else
            return (const char*)0;
        }
        else
            return "metallic";
    }

    if (is_obj_stony(obj))
        return !lithovorous(ptr) ? "stony" : (const char*)0;

    if (obj->material >= MAT_PLASTIC && obj->material <= MAT_CRYSTAL)
        return !lithovorous(ptr) && !chitinvorous(ptr) && !toothvorous(ptr) ? "not made of edible material" : (const char*)0;

    if (is_obj_void(obj)) /* Wraith corpses are ok */
        return (const char*)0;

    if (is_obj_gas(obj) || is_obj_energy(obj)) /* Other non-physical materials are ok */
        return (const char*)0;

    if (is_obj_liquid(obj) || obj->material == MAT_ICE) /* Liquid and ice are ok */
        return (const char*)0;

    /* Special cases */
    if (obj->material == MAT_MODRONITE) /* Only special eaters and modrons can eat modronite */
        return is_modron(ptr) || lithovorous(ptr) || toothvorous(ptr) || chitinvorous(ptr) ? (const char*)0 : "too alien";

    if (obj->material == MAT_PLASTIC)
        return lithovorous(ptr) || toothvorous(ptr) || chitinvorous(ptr) ? (const char*)0 : "made of plastic";

    if (obj->material == MAT_FORCEFIELD)
        return magicvorous(ptr) ? (const char*)0 : "made of force field";

    if (obj->material == MAT_BONE)
        return bonevorous(ptr) ? (const char*)0 : "made of bone";

    if (obj->material == MAT_TOOTH)
        return toothvorous(ptr) ? (const char*)0 : "made of tooth";

    if (obj->material == MAT_CHITIN)
        return chitinvorous(ptr) ? (const char*)0 : "made of chitin";

    if (obj->material == MAT_WOOD)
        return woodvorous(ptr) ? (const char*)0 : "made of wood";

    if (!is_organic(obj))
        return "inorganic";

    return (const char*)0;
}

void
display_nutrition_floating_text(int x, int y, int nutr)
{
    if (!isok(x, y))
        return;

    if (nutr > 0)
    {
        char ftbuf[BUFSZ];
        Sprintf(ftbuf, "+%d nutrition", nutr);
        display_floating_text(x, y, ftbuf, FLOATING_TEXT_NUTRITION_GAIN, ATR_NONE, NO_COLOR, 0UL);
    }
}

void
display_famine_floating_text(int x, int y, int nutrloss)
{
    if (!isok(x, y))
        return;

    if (nutrloss > 0)
    {
        char ftbuf[BUFSZ];
        Sprintf(ftbuf, "-%d nutrition", nutrloss);
        display_floating_text(x, y, ftbuf, FLOATING_TEXT_NUTRITION_LOSS, ATR_NONE, NO_COLOR, 0UL);
    }
}

/* used for hero init, life saving (if choking), and prayer results of fix
   starving, fix weak from hunger, or golden glow boon (if u.uhunger < 900) */
void
init_uhunger(void)
{
    context.botl = (u.uhs != NOT_HUNGRY || ATEMP(A_STR) < 0);
    u.uhunger = 900;
    u.uhs = NOT_HUNGRY;
    if (ATEMP(A_STR) < 0) {
        ATEMP(A_STR) = 0;
        (void) encumber_msg();
    }
}

/* tin types [SPINACH_TIN = -1, overrides corpsenm, nut==600] */
static const struct {
    const char *txt;                      /* description */
    int nut;                              /* nutrition */
    boolean fodder;                  /* stocked by health food shops */
    boolean greasy;                  /* causes slippery fingers */
} tintxts[] = { { "rotten", -50, 0, 0 },  /* ROTTEN_TIN = 0 */
                { "homemade", 50, 1, 0 }, /* HOMEMADE_TIN = 1 */
                { "soup made from", 20, 1, 0 },
                { "french fried", 40, 0, 1 },
                { "pickled", 40, 1, 0 },
                { "boiled", 50, 1, 0 },
                { "smoked", 50, 1, 0 },
                { "dried", 55, 1, 0 },
                { "deep fried", 60, 0, 1 },
                { "szechuan", 70, 1, 0 },
                { "broiled", 80, 0, 0 },
                { "stir fried", 80, 0, 1 },
                { "sauteed", 95, 0, 0 },
                { "candied", 100, 1, 0 },
                { "pureed", 500, 1, 0 },
                { "", 0, 0, 0 } };
#define TTSZ SIZE(tintxts)

static char *eatmbuf = 0; /* set by corpse_after_effect() */

/* called after mimicing is over */
static int
eatmdone(void)
{
    /* release `eatmbuf' */
    if (eatmbuf) {
        if (nomovemsg == eatmbuf)
        {
            nomovemsg = 0;
            nomovemsg_attr = ATR_NONE;
            nomovemsg_color = NO_COLOR;
        }
        free((genericptr_t) eatmbuf), eatmbuf = 0;
    }
    /* update display */
    if (U_AP_TYPE) {
        youmonst.m_ap_type = M_AP_NOTHING;
        newsym(u.ux, u.uy);
    }
    return 0;
}

/* called when hallucination is toggled */
void
eatmupdate(void)
{
    const char *altmsg = 0;
    int altapp = 0; /* lint suppression */

    if (!eatmbuf || nomovemsg != eatmbuf)
        return;

    if (is_obj_mappear(&youmonst,ORANGE) && !Hallucination) {
        /* revert from hallucinatory to "normal" mimicking */
        altmsg = "You now prefer mimicking yourself.";
        altapp = GOLD_PIECE;
    } else if (is_obj_mappear(&youmonst,GOLD_PIECE) && Hallucination) {
        /* won't happen; anything which might make immobilized
           hero begin hallucinating (black light attack, theft
           of Grayswandir) will terminate the mimicry first */
        altmsg = "Your rind escaped intact.";
        altapp = ORANGE;
    }

    if (altmsg) {
        /* replace end-of-mimicking message */
        if (strlen(altmsg) > strlen(eatmbuf)) {
            free((genericptr_t) eatmbuf);
            eatmbuf = (char *) alloc(strlen(altmsg) + 1);
        }
        nomovemsg = strcpy(eatmbuf, altmsg);
        nomovemsg_attr = ATR_NONE;
        nomovemsg_color = NO_COLOR;
        /* update current image */
        youmonst.mappearance = altapp;
        if (has_mobj(&youmonst))
            free_mobj(&youmonst);
        newsym(u.ux, u.uy);
    }
}

/* ``[the(] singular(food, xname) [)]'' */
static const char *
food_xname(struct obj *food, boolean the_pfx)
{
    const char *result;

    if (food->otyp == CORPSE) {
        result = corpse_xname(food, (const char *) 0,
                              CXN_SINGULAR | (the_pfx ? CXN_PFX_THE : 0));
        /* not strictly needed since pname values are capitalized
           and the() is a no-op for them */
        if (food->corpsenm >= LOW_PM && is_mname_proper_name(&mons[food->corpsenm]))
            the_pfx = FALSE;
    } else {
        /* the ordinary case */
        result = singular(food, xname);
    }
    if (the_pfx)
        result = the(result);
    return result;
}

/* Created by GAN 01/28/87
 * Amended by AKP 09/22/87: if not hard, don't choke, just vomit.
 * Amended by 3.  06/12/89: if not hard, sometimes choke anyway, to keep risk.
 *                11/10/89: if hard, rarely vomit anyway, for slim chance.
 *
 * To a full belly all food is bad. (It.)
 */
static void
choke(struct obj *food)
{
    /* only happens if you were satiated */
    if (u.uhs != SATIATED) {
        if (!food || food->otyp != AMULET_OF_STRANGULATION)
            return;
    } else if (Role_if(PM_KNIGHT) && u.ualign.type == A_LAWFUL) {
        play_sfx_sound(SFX_GUILTY);
        adjalign(-1); /* gluttony is unchivalrous */
        You_feel("like a glutton!");
    }

    exercise(A_CON, FALSE);

    if (Breathless || (!Strangled && !rn2(20))) {
        /* choking by eating AoS doesn't involve stuffing yourself */
        if (food && food->otyp == AMULET_OF_STRANGULATION) {
            You_ex(ATR_NONE, CLR_MSG_WARNING, "choke, but recover your composure.");
            return;
        }
        You("stuff yourself and then vomit voluminously.");
        morehungry(1000); /* you just got *very* sick! */
        vomit();
    } else {
        killer.format = KILLED_BY_AN;
        /*
         * Note all "killer"s below read "Choked on %s" on the
         * high score list & tombstone.  So plan accordingly.
         */
        if (food) {
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "choke over your %s.", foodword(food));
            if (food->oclass == COIN_CLASS) {
                Strcpy(killer.name, "very rich meal");
            } else {
                killer.format = KILLED_BY;
                Strcpy(killer.name, killer_xname(food));
            }
        } else {
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "choke over it.");
            Strcpy(killer.name, "quick snack");
        }
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die...");
        done(CHOKING);
    }
}

/* modify object wt. depending on time spent consuming it */
static void
recalc_wt(void)
{
    struct obj *piece = context.victual.piece;
    if (!piece) {
        impossible("recalc_wt without piece");
        return;
    }
    debugpline1("Old weight = %d", piece->owt);
    debugpline2("Used time = %d, Req'd time = %d", context.victual.usedtime,
                context.victual.reqtime);
    piece->owt = weight(piece);
    debugpline1("New weight = %d", piece->owt);
}

/* called when eating interrupted by an event */
void
reset_eat(void)
{
    /* we only set a flag here - the actual reset process is done after
     * the round is spent eating.
     */
    if (context.victual.eating && !context.victual.doreset) {
        debugpline0("reset_eat...");
        context.victual.doreset = TRUE;
    }
    return;
}

//unsigned
//mon_nutrition_size_multiplier(mtmp)
//struct monst* mtmp;
//{
//    unsigned nutr_size_mult = 1;
//    switch (mtmp->data->msize)
//    {
//    case MZ_TINY:
//        nutr_size_mult = 4;
//        break;
//    case MZ_SMALL:
//        nutr_size_mult = 2;
//        break;
//    default:
//    case MZ_MEDIUM:
//        nutr_size_mult = 1;
//        break;
//    case MZ_LARGE:
//        nutr_size_mult = 1;
//        break;
//    case MZ_HUGE:
//        nutr_size_mult = 1;
//        break;
//    case MZ_GIGANTIC:
//        nutr_size_mult = 1;
//        break;
//    }
//
//    return nutr_size_mult;
//}

unsigned
mon_nutrition_factor(struct obj *otmp, struct monst *mtmp, boolean is_numerator)
{
    if (!mtmp || !otmp)
        return 1U;

    unsigned res = 1U;
    boolean isyou = mtmp == &youmonst;
    if (otmp->otyp == ELVEN_WAYBREAD
        && (isyou ? maybe_polyd(is_elf(mtmp->data), Race_if(PM_ELF)) : is_elf(mtmp->data)))
        res = is_numerator ? 5U : 4U;
    else if (otmp->otyp == ELVEN_WAYBREAD
        && (isyou ? maybe_polyd(is_orc(mtmp->data), Race_if(PM_ORC)) : is_orc(mtmp->data)))
        res = is_numerator ? 3U : 4U;
    else if (otmp->otyp == CRAM_RATION 
        && (isyou ? maybe_polyd(is_dwarf(mtmp->data), Race_if(PM_DWARF)) : is_dwarf(mtmp->data)))
        res = is_numerator ? 7U : 6U;
    else if (otmp->otyp == TRIPE_RATION
        && (isyou ? maybe_polyd(is_gnoll(mtmp->data), Race_if(PM_GNOLL)) : is_gnoll(mtmp->data)))
        res = is_numerator ? 3U : 1U;

    if (otmp->oclass == FOOD_CLASS)
    {
        boolean is_veg = FALSE;
        if (otmp->otyp == CORPSE && otmp->corpsenm >= LOW_PM)
        {
            if (is_vegetarian_food(&mons[otmp->corpsenm]) || is_vegan_food(&mons[otmp->corpsenm]))
                is_veg = TRUE;
        }
        else
        {
            if (otmp->otyp == TIN && (otmp->special_quality == SPEQUAL_TIN_CONTAINS_SPINACH || (otmp->corpsenm >= LOW_PM && (is_vegetarian_food(&mons[otmp->corpsenm]) || is_vegan_food(&mons[otmp->corpsenm])))))
                is_veg = TRUE;
            else if (otmp->material == MAT_VEGGY)
                is_veg = TRUE;
        }
        if (is_numerator && is_veg 
            && herbivorous(mtmp->data) && !carnivorous(mtmp->data)
            && !is_mplayer(mtmp->data) 
            && !is_human(mtmp->data) && !is_elf(mtmp->data) && !is_dwarf(mtmp->data) && !is_gnoll(mtmp->data) && !is_orc(mtmp->data)
            )
            res *= 4U;
    }

    switch (mtmp->data->msize)
    {
    case MZ_TINY:
        res *= is_numerator ? 4U : 1U;
        break;
    case MZ_SMALL:
        res *= is_numerator ? 2U : 1U;
        break;
    default:
    case MZ_MEDIUM:
        //res *= is_numerator ? 1U : 1U;
        break;
    case MZ_LARGE:
        //res *= is_numerator ? 1U : 1U;
        break;
    case MZ_HUGE:
        //res *= is_numerator ? 1U : 1U;
        break;
    case MZ_GIGANTIC:
        //res *= is_numerator ? 1U : 1U;
        break;
    }

    return res;
}

/* base nutrition of a food-class object */
unsigned
obj_nutrition(struct obj *otmp)
{
    if (!otmp || (otmp->otyp == CORPSE && otmp->corpsenm < LOW_PM))
        return 0;

    //boolean isyou = mtmp == &youmonst;
    unsigned nut = (otmp->otyp == CORPSE && otmp->corpsenm >= LOW_PM) ? mons[otmp->corpsenm].cnutrit
        : (otmp->otyp == STATUE) ? (unsigned)((otmp->owt * objects[ROCK].oc_nutrition) / (max(1, otmp->quan * objects[ROCK].oc_weight)))
                      : is_obj_globby(otmp) ? otmp->owt
                         : objects[otmp->otyp].oc_nutrition;

    /* Moved elsewhere to be just a multiplier on gained nutrition; oeaten now always corresponds to the original */
#if 0
    if (otmp->otyp == ELVEN_WAYBREAD) 
    {
        if (isyou ? maybe_polyd(is_elf(mtmp->data), Race_if(PM_ELF)) : is_elf(mtmp->data))
            nut += nut / 4; /* 800 -> 1000 */
        else if (isyou ? maybe_polyd(is_orc(mtmp->data), Race_if(PM_ORC)) : is_orc(mtmp->data))
            nut -= nut / 4; /* 800 -> 600 */
        /* prevent polymorph making a partly eaten wafer
           become more nutritious than an untouched one */
        if (otmp->oeaten >= nut)
            otmp->oeaten = (otmp->oeaten < objects[ELVEN_WAYBREAD].oc_nutrition)
                              ? (nut - 1) : nut;
    } 
    else if (otmp->otyp == CRAM_RATION) 
    {
        if (isyou ? maybe_polyd(is_dwarf(mtmp->data), Race_if(PM_DWARF)) : is_dwarf(mtmp->data))
            nut += nut / 6; /* 600 -> 700 */
        /* prevent polymorph making a partly eaten ration
           become more nutritious than an untouched one */
        if (otmp->oeaten >= nut)
            otmp->oeaten = (otmp->oeaten < objects[CRAM_RATION].oc_nutrition)
            ? (nut - 1) : nut;
    }
    else if (otmp->otyp == TRIPE_RATION) 
    {
        if (isyou ? maybe_polyd(is_gnoll(mtmp->data), Race_if(PM_GNOLL)) : is_gnoll(mtmp->data))
            nut += nut * 2; /* 200 -> 600 */
        /* prevent polymorph making a partly eaten ration
           become more nutritious than an untouched one */
        if (otmp->oeaten >= nut)
            otmp->oeaten = (otmp->oeaten < objects[TRIPE_RATION].oc_nutrition)
            ? (nut - 1) : nut;
    }
#endif

    return nut;
}

unsigned
mon_obj_nutrition_value(struct obj *otmp, struct monst *mtmp)
{
    if (!otmp)
        return 0U;
    unsigned nut = obj_nutrition(otmp);
    if (!mtmp)
        return nut;
    if (magicvorous(mtmp->data))
        nut += (unsigned)magic_nutrition(otmp);
    unsigned mult = mon_nutrition_factor(otmp, mtmp, TRUE);
    unsigned divisor = mon_nutrition_factor(otmp, mtmp, FALSE);
    return (nut * mult) / divisor;
}

int
adjust_nutrition_base_value(int basevalue, struct obj *otmp, struct monst *mtmp)
{
    if (!otmp || !mtmp)
        return basevalue;
    unsigned mult = mon_nutrition_factor(otmp, mtmp, TRUE);
    unsigned divisor = mon_nutrition_factor(otmp, mtmp, FALSE);
    return (basevalue * (int)mult) / (int)divisor;
}

unsigned
mon_obj_oeaten_value(struct obj *otmp, struct monst *mtmp)
{
    if (!otmp)
        return 0U;
    unsigned nut = otmp->oeaten;
    if (!mtmp)
        return nut;
    unsigned mult = mon_nutrition_factor(otmp, mtmp, TRUE);
    unsigned divisor = mon_nutrition_factor(otmp, mtmp, FALSE);
    return (nut * mult) / divisor;
}

/* returns the piece to eat, or null if it had to be dropped and did not stay on the floor */
static struct obj *
touchfood(struct obj *otmp)
{
    if (otmp->quan > 1L) {
        if (!carried(otmp))
            (void) splitobj(otmp, otmp->quan - 1L);
        else
            otmp = splitobj(otmp, 1L);
        debugpline0("split object,");
    }

    if (!otmp->oeaten) {
        costly_alteration(otmp, COST_BITE);
        otmp->oeaten = obj_nutrition(otmp);
    }

    if (carried(otmp))
    {
        freeinv(otmp);
        if (inv_cnt(FALSE) >= 52)
        {
            boolean gone;

            sellobj_state(SELL_DONTSELL);
            set_obj_nomerge(otmp, 1); /* the piece stays a single object on the floor */
            gone = dropyf(otmp);
            sellobj_state(SELL_NORMAL);
            if (gone)
                return (struct obj *) 0; /* burned in lava, or digested by an engulfer */
            set_obj_nomerge(otmp, 0);
            if (otmp->where != OBJ_FLOOR)
                return (struct obj *) 0; /* an engulfer holds it */
        }
        else
        {
            set_obj_nomerge(otmp, 1); /* used to prevent merge */
            otmp = addinv(otmp);
            set_obj_nomerge(otmp, 0);
        }
    }
    return otmp;
}

/* When food decays, in the middle of your meal, we don't want to dereference
 * any dangling pointers, so set it to null (which should still trigger
 * do_reset_eat() at the beginning of eatfood()) and check for null pointers
 * in do_reset_eat().
 */
void
food_disappears(struct obj *obj)
{
    if (obj == context.victual.piece) {
        context.victual.piece = (struct obj *) 0;
        context.victual.o_id = 0;
    }
    if (obj == context.tin.tin) {
        context.tin.tin = (struct obj *) 0;
        context.tin.o_id = 0;
    }
    if (obj->timed)
        obj_stop_timers(obj);
}

/* renaming an object used to result in it having a different address,
   so the sequence start eating/opening, get interrupted, name the food,
   resume eating/opening would restart from scratch */
void
food_substitution(struct obj *old_obj, struct obj *new_obj)
{
    if (old_obj == context.victual.piece) {
        context.victual.piece = new_obj;
        context.victual.o_id = new_obj->o_id;
    }
    if (old_obj == context.tin.tin) {
        context.tin.tin = new_obj;
        context.tin.o_id = new_obj->o_id;
    }
}

static void
do_reset_eat(void)
{
    debugpline0("do_reset_eat...");
    if (context.victual.piece) {
        context.victual.o_id = 0;
        context.victual.piece = touchfood(context.victual.piece);
        if (context.victual.piece)
            context.victual.o_id = context.victual.piece->o_id;
        recalc_wt();
    }
    context.victual.fullwarn = context.victual.eating =
        context.victual.doreset = FALSE;
    /* Do not set canchoke to FALSE; if we continue eating the same object
     * we need to know if canchoke was set when they started eating it the
     * previous time.  And if we don't continue eating the same object
     * canchoke always gets recalculated anyway.
     */
    stop_occupation();
    update_hunger_status(FALSE);
}

/* called each move during eating process */
static int
eatfood(void)
{
    if (!context.victual.piece
        || (!carried(context.victual.piece)
            && !obj_here(context.victual.piece, u.ux, u.uy))) {
        /* maybe it was stolen? */
        do_reset_eat();
        return 0;
    }
    if (!context.victual.eating)
        return 0;

    if (++context.victual.usedtime <= context.victual.reqtime) {
        if (bite())
            return 0;
        return 1; /* still busy */
    } else {        /* done */
        done_eating(TRUE);
        return 0;
    }
}

static void
done_eating(boolean message)
{
    struct obj *piece = context.victual.piece;

    set_obj_in_use(piece, TRUE);
    occupation = 0; /* do this early, so update_hunger_status() knows we're done */
    update_hunger_status(FALSE);
    if (nomovemsg) {
        if (message)
            pline_ex1(nomovemsg_attr, nomovemsg_color, nomovemsg);
        nomovemsg = 0;
        nomovemsg_attr = ATR_NONE;
        nomovemsg_color = NO_COLOR;
    } else if (message)
        You("finish eating %s.", food_xname(piece, TRUE));

    if (occsoundset > 0)
    {
        stop_occupation_ambient_sound(occsoundset, occtyp);
        play_occupation_immediate_sound(occsoundset, occtyp, OCCUPATION_SOUND_TYPE_FINISH);
        occsoundset = 0;
        occtyp = 0;
    }

    if (is_obj_rotting_corpse(piece))
        corpse_after_effect(piece->corpsenm, (uchar)is_female_corpse_or_statue(piece));
    else
        food_after_effect(piece);

    int nutr = adjust_nutrition_base_value(context.victual.total_nutrition, piece, &youmonst);
    display_nutrition_floating_text(u.ux, u.uy, nutr);

    if (carried(piece))
    {
        if (!(piece->speflags & SPEFLAGS_ADDED_TO_YOUR_BILL) && is_obj_unpaid(piece) && costly_spot(u.ux, u.uy))
        {
            struct monst* shkp = 0;
            boolean billable_food = FALSE;
            debugprint_pos();
            char* o_shop = in_rooms(u.ux, u.uy, SHOPBASE);
            shkp = shop_keeper(*o_shop);
            debugprint_pos();
            if (shkp && inhishop(shkp) && is_obj_on_shk_bill(piece, shkp))
            {
                billable_food = TRUE;
            }
            if (billable_food && shkp && !Deaf && !muteshk(shkp))
            {
                play_voice_shopkeeper_simple_line(shkp, SHOPKEEPER_LINE_ILL_ADD_THAT_TO_YOUR_BILL);
                piece->speflags |= SPEFLAGS_ADDED_TO_YOUR_BILL;
            }
        }
        debugprint("done_eating: %d", piece->otyp);
        useup(piece);
    }
    else
    {
        /* useupf handles shopkeeper */
        useupf(piece, 1L);
    }
    context.victual.piece = (struct obj *) 0;
    context.victual.o_id = 0;
    context.victual.fullwarn = context.victual.eating = context.victual.doreset = FALSE;
    context.victual.total_nutrition = 0;

}

void
eating_conducts(struct permonst *pd)
{
    //u.uconduct.food++;
    //if (!vegan(pd))
    //    u.uconduct.unvegan++;
    //if (!vegetarian(pd))
    //    violated_vegetarian();

    int ll_conduct = 0;
    if (!u.uconduct.food++) {
        livelog_printf(LL_CONDUCT, "ate for the first time - %s", pd->mname);
        ll_conduct++;
    }
    if (!vegan(pd))
        if (!u.uconduct.unvegan++ && !ll_conduct) {
            livelog_printf(LL_CONDUCT, "consumed animal products (%s) for the first time",
                pd->mname);
            ll_conduct++;
        }
    if (!vegetarian(pd)) {
        if (!u.uconduct.unvegetarian && !ll_conduct)
            livelog_printf(LL_CONDUCT, "tasted meat (%s) for the first time", pd->mname);
        violated_vegetarian();
    }
}

/*
 * Parameters:
 *   dmg_p: for dishing out extra damage in lieu of Int loss
 */
/* handle side-effects of tentacled one's tentacle attack */
int
eat_brains(struct monst *magr, struct monst *mdef, boolean visflag, double *dmg_p)
{
    struct permonst *pd = mdef->data;
    boolean give_nutrit = FALSE;
    int result = MM_HIT;
    double xtra_dmg = 0;
    int int_loss = rnd(2);

    if (is_incorporeal(pd)) {
        if (visflag)
            pline("%s is unharmed.", Name_possessive2((mdef == &youmonst) ? "your" : mon_nam(mdef), "brain"));
        return MM_MISS; /* side-effects can't occur */
    } else if (magr == &youmonst) {
        You("eat %s!", mon_nam_possessive(mdef, "brain"));
    } else if (mdef == &youmonst) {
        Your_ex(ATR_NONE, CLR_MSG_WARNING, "brain is being eaten!");
    } else { /* monster against monster */
        if (visflag && canspotmon(mdef))
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is eaten!", Monnam_possessive(mdef, "brain"));
    }

    if (!magr || !mdef)
        return MM_MISS;

    if (flesh_petrifies(pd))
    {
        /* tentacled one has attempted to eat the brains of a petrification
           inducing critter (most likely Medusa; attacking a cockatrice via
           tentacle-touch should have been caught before reaching this far) */
        if (magr == &youmonst) 
        {
            if (!Stone_resistance && !Stoned)
                make_stoned(5L, (char *) 0, KILLED_BY_AN, mon_monster_name(mdef), HINT_KILLED_ATE_COCKATRICE_CORPSE);
        }
        else if (!resists_ston(magr))
        {
            /* no need to check for poly_when_stoned or Stone_resistance;
               tentacled ones don't have those capabilities */
            if(visflag)
                play_sfx_sound_at_location(SFX_PETRIFY, magr->mx, magr->my);

            if (visflag && canseemon(magr))
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s turns to stone!", Monnam(magr));
            monstone(magr);
            if (!DEADMONSTER(magr))
            {
                /* life-saved; don't continue eating the brains */
                return MM_MISS;
            }
            else 
            {
                if (is_tame(magr) && !visflag)
                    /* parallels mhitm.c's brief_feeling */
                    You_ex(ATR_NONE, CLR_MSG_WARNING, "have a sad thought for a moment, then it passes.");
                return MM_AGR_DIED;
            }
        }
    }

    if (magr == &youmonst) 
    {
        /*
         * player tentacled one is eating something's brain
         */
        eating_conducts(pd);
        if (mindless(pd) || has_fixed_ability(mdef) || has_brain_protection(mdef))
        { /* (cannibalism not possible here) */
            pline("%s doesn't notice.", Monnam(mdef));
            /* all done; no extra harm inflicted upon target */
            return MM_MISS;
        }
        else if (is_rider(pd))
        {
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ingesting that is fatal.");
            Sprintf(killer.name, "unwisely ate the brain of %s", mon_monster_name(mdef));
            killer.format = NO_KILLER_PREFIX;
            done(DIED);
            /* life-saving needed to reach here */
            exercise(A_WIS, FALSE);

            if (m_adjattrib(mdef, A_INT, -int_loss, TRUE) >= 2)
                *dmg_p += mdef->mhp;

            if (!has_fixed_ability(mdef))
                pline("%s loses %d intelligence %s.", Monnam(mdef), int_loss, int_loss == 1 ? "point" : "points");
        } 
        else
        {
            morehungry(-rnd(30)); /* cannot choke */
            if (ABASE(A_INT) < AMAX(A_INT)) {
                /* recover lost Int; won't increase current max */
                ABASE(A_INT) += 1; // rnd(4);
                if (ABASE(A_INT) > AMAX(A_INT))
                    ABASE(A_INT) = AMAX(A_INT);
                context.botl = 1;
                You("feel smarter.");
            }

            exercise(A_WIS, TRUE);

            if (m_adjattrib(mdef, A_INT, -int_loss, TRUE) >= 2)
                *dmg_p += mdef->mhp;

            if (!has_fixed_ability(mdef))
                pline("%s loses %d intelligence %s.", Monnam(mdef), int_loss, int_loss == 1 ? "point" : "points");
        }
        /* targetting another tentacled one or your own underlying species
           is cannibalism */
        (void) maybe_cannibal(mdef->mnum, TRUE);

    } 
    else if (mdef == &youmonst) 
    {
        /*
         * monster tentacled one is eating hero's brain
         */
        /* no such thing as mindless players */

        if (Brain_protection || Fixed_abil)
        {
            pline("However, your brain is unharmed.");
            /* all done; no extra harm inflicted upon target */
            return MM_MISS;
        }

        //REDUCE INTELLIGENCE
        int adjresult = adjattrib(A_INT, -int_loss, FALSE);
        
        forget_levels(25);  /* lose memory of 25% of levels */
        forget_objects(25); /* lose memory of 25% of objects */

        if(!Fixed_abil)
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "lose %d intelligence %s!", int_loss, int_loss > 1 ? "points" : "point");

        if (adjresult == 1 && !Fixed_abil)
            play_sfx_sound(SFX_LOSE_ABILITY);

        if (adjresult >= 2)
        {
            static NEARDATA const char brainlessness[] = "brainlessness";

            if (Lifesaved)
            {
                Strcpy(killer.name, brainlessness);
                killer.format = KILLED_BY;
                killer.hint_idx = HINT_KILLED_BRAINLESSNESS;
                done(DIED);
                /* amulet of life saving has now been used up */
                pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Unfortunately your brain is still gone.");
                /* sanity check against adding other forms of life-saving */
                u.uprops[LIFESAVED].extrinsic =
                    u.uprops[LIFESAVED].intrinsic = 0L;
            }
            else
            {
                Your_ex(ATR_NONE, CLR_MSG_NEGATIVE, "last thought fades away.");
            }
            Strcpy(killer.name, brainlessness);
            killer.format = KILLED_BY;
            killer.hint_idx = HINT_KILLED_BRAINLESSNESS;
            done(DIED);
            /* can only get here when in wizard or explore mode and user has
               explicitly chosen not to die; arbitrarily boost intelligence */
            ABASE(A_INT) = ATTRMIN(A_INT) + 2;
            You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "like a scarecrow.");
        }
        give_nutrit = TRUE; /* in case a conflicted pet is doing this */
        exercise(A_WIS, FALSE);
        brain_hint(magr);
        /* caller handles Int and memory loss */

    }
    else 
    { /* mhitm */
        /*
         * monster tentacled one is eating another monster's brain
         */
        if (mindless(pd) || has_fixed_ability(mdef) || has_brain_protection(mdef))
        {
            if (visflag && canspotmon(mdef))
                pline("%s doesn't notice.", Monnam(mdef));
            return MM_MISS;
        } 
        else if (is_rider(pd)) 
        {
            mondied(magr);
            if (DEADMONSTER(magr))
                result = MM_AGR_DIED;
            /* Rider takes extra damage regardless of whether attacker dies */
            *dmg_p += xtra_dmg;
        } 
        else 
        {
            if (m_adjattrib(mdef, A_INT, -int_loss, TRUE) >= 2)
                *dmg_p += mdef->mhp;

            give_nutrit = TRUE;
            if (*dmg_p >= mdef->mhp && visflag && canspotmon(mdef))
                pline("%s fades away...",
                      Monnam_possessive(mdef, "last thought"));
        }
    }

    if (give_nutrit && magr->mtame && !is_mon_isminion(magr))
    {
        EDOG(magr)->hungrytime += rnd(60);
        magr->mprops[CONFUSION] &= ~M_INTRINSIC_ACQUIRED;
    }

    return result;
}

static NEARDATA int64_t ate_brains = 0L;

/* eating a corpse or egg of one's own species is usually naughty */
static boolean
maybe_cannibal(int pm, boolean allowmsg)
{
    struct permonst *fptr = &mons[pm]; /* food type */

    /* when poly'd into a tentacled one, multiple tentacle hits in one
       turn cause multiple digestion checks to occur; avoid giving
       multiple luck penalties for the same attack */
    if (moves == ate_brains)
        return FALSE;
    ate_brains = moves; /* ate_anything, not just brains... */

    if (!CANNIBAL_ALLOWED()
        /* non-cannibalistic heroes shouldn't eat own species ever
           and also shouldn't eat current species when polymorphed
           (even if having the form of something which doesn't care
           about cannibalism--hero's innate traits aren't altered) */
        && (your_race(fptr)
            || (Upolyd && same_race(youmonst.data, fptr))
            || (u.ulycn >= LOW_PM && were_beastie(pm) == u.ulycn))) {
        if (allowmsg) {
            if (Upolyd && your_race(fptr))
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "have a bad feeling deep inside.");
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "cannibal!  You will regret this!");
        }
        HAggravate_monster |= FROM_ACQUIRED;
        change_luck(-rn1(4, 2), TRUE); /* -5..-2 */
        return TRUE;
    }
    return FALSE;
}

/*
 * Parameters:
 *   gender: 0 = male, 1 = female, 2 = unknown
 */
static void
corpse_pre_effect(int pm, uchar gender)
{
    if (pm < LOW_PM)
        return;

    (void) maybe_cannibal(pm, TRUE);
    if (flesh_petrifies(&mons[pm])) 
    {
        if (!Stone_resistance
            && !(poly_when_stoned(youmonst.data)
                 && polymon(PM_STONE_GOLEM))) 
        {
            Sprintf(killer.name, "tasting %s meat", pm_general_name(&mons[pm], gender));
            killer.format = KILLED_BY;
            play_sfx_sound(SFX_PETRIFY);
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "turn to stone.");
            done(STONING);
            if (context.victual.piece)
                context.victual.eating = FALSE;
            return; /* lifesaved */
        }
    }

    if (has_monster_type_nonedible_corpse(&mons[pm]))
    {
        You_feel("this is too hard to eat.");
        if (is_reviver(&mons[pm]) && revives_upon_meddling(&mons[pm]))
        {
            if (revive_corpse(context.victual.piece)) {
                context.victual.piece = (struct obj*)0;
                context.victual.o_id = 0;
            }
        }
        else if (context.victual.piece)
            context.victual.eating = FALSE;
        return; /* no eating */
    }


    switch (pm) {
    case PM_LITTLE_DOG:
    case PM_DOG:
    case PM_LARGE_DOG:
    case PM_KITTEN:
    case PM_HOUSECAT:
    case PM_LARGE_CAT:
        /* cannibals are allowed to eat domestic animals without penalty */
        if (!CANNIBAL_ALLOWED()) {
            You_feel("that eating the %s was a bad idea.", pm_general_name(&mons[pm], gender));
            HAggravate_monster |= FROM_ACQUIRED;
        }
        break;
    case PM_LIZARD:
    {
        if (Stoned)
            fix_petrification();
        else
            You_feel("a bit more limber than before.");

        /* Grants temporary stoning resistance */
        incr_itimeout(&HStone_resistance, 13);
        refresh_u_tile_gui_info(TRUE);
        break;
    }
    case PM_DEATH:
    case PM_PESTILENCE:
    case PM_FAMINE: {
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Eating that is instantly fatal.");
        Sprintf(killer.name, "unwisely ate the body of %s", pm_general_name(&mons[pm], gender));
        killer.format = NO_KILLER_PREFIX;
        done(DIED);
        /* life-saving needed to reach here */
        exercise(A_WIS, FALSE);
        /* It so happens that since we know these monsters */
        /* cannot appear in tins, context.victual.piece will always */
        /* be what we want, which is not generally true. */
        if (revive_corpse(context.victual.piece)) {
            context.victual.piece = (struct obj *) 0;
            context.victual.o_id = 0;
        }
        return;
    }
    case PM_GREEN_SLIME:
        if (!Slimed && !Unchanging && !Slime_resistance && !slimeproof(youmonst.data)) {
            play_sfx_sound(SFX_START_SLIMING);
            You("don't feel very well.");
            make_slimed(10L, (char *) 0, KILLED_BY, "eating green slime", HINT_KILLED_ATE_GREEN_SLIME);
        }
    /* Fall through */
    default:
        if (has_acidic_corpse(&mons[pm]) && Stoned)
            fix_petrification();
        break;
    }
}

void
fix_petrification(void)
{
    char buf[BUFSZ];

    if (Hallucination)
        Sprintf(buf, "What a pity--you just ruined a future piece of %sart!",
                ACURR(A_CHA) > 15 ? "fine " : "");
    else
        Strcpy(buf, "You feel limber!");

    if (Stoned)
        play_sfx_sound(SFX_CURE_AILMENT);

    make_stoned(0L, buf, 0, (char *) 0, 0);
}

/*
 * If you add an intrinsic that can be gotten by eating a monster, add it
 * to intrinsic_possible() and givit().  (It must already be in prop.h to
 * be an intrinsic property.)
 * It would be very easy to make the intrinsics not try to give you one
 * that you already had by checking to see if you have it in
 * intrinsic_possible() instead of givit(), but we're not that nice.
 */

/* intrinsic_possible() returns TRUE iff a monster can give an intrinsic. */
boolean
intrinsic_possible(int type, struct permonst *ptr)
{
    uint64_t conveyed = prop_to_conveyed(type);
    return !!(ptr->mconveys & conveyed);
}

static void
temporary_givit(int type, int duration)
{
    if (duration <= 0)
        return;

    switch (type) {
    case REGENERATION:
        if (!Regeneration) 
        {
            You(Hallucination ? "feel strangely tickly." : "feel warm in your stomach.");
        }
        break;
    case ENERGY_REGENERATION:
        if (!Energy_regeneration)
        {
            You(Hallucination ? "feel oddly ticklish." : "feel replenished in your stomach.");
        }
        break;
    default:
        break;
    }

    incr_itimeout(&u.uprops[type].intrinsic, duration);
    refresh_u_tile_gui_info(TRUE);
}

/* givit() tries to give you an intrinsic based on the monster's level
 * and what type of intrinsic it is trying to give you.
 */
static void
givit(int type, struct permonst *ptr)
{
    if (ptr)
    {
        int chance;

        debugpline1("Attempting to give intrinsic %d", type);
        /* some intrinsics are easier to get than others */
        switch (type) {
        case POISON_RESISTANCE:
            if ((ptr == &mons[PM_KILLER_BEE] || ptr == &mons[PM_SCORPION])
                && !rn2(4))
                chance = 1;
            else
                chance = 15;
            break;
        case TELEPORT:
            chance = 10;
            break;
        case TELEPORT_CONTROL:
            chance = 12;
            break;
        case BLIND_TELEPATHY:
            chance = 1;
            break;
        case TELEPAT:
            chance = 15;
            break;
        default:
            chance = 15;
            break;
        }

        if ((int) ptr->mlevel <= rn2(chance))
            return; /* failed die roll */
    }

    switch (type) {
    case FIRE_RESISTANCE:
        debugpline0("Trying to give fire resistance");
        if (!(HFire_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_FIRE_RESISTANCE);
            You_ex(ATR_NONE, Hallucination ? CLR_MSG_ATTENTION : CLR_MSG_POSITIVE, Hallucination ? "be chillin'." : "feel cold for a moment.");
            HFire_resistance |= FROM_ACQUIRED;
        }
        break;
    case SLEEP_RESISTANCE:
        debugpline0("Trying to give sleep resistance");
        if (!(HSleep_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_SLEEP_RESISTANCE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "wide awake.");
            HSleep_resistance |= FROM_ACQUIRED;
        }
        break;
    case COLD_RESISTANCE:
        debugpline0("Trying to give cold resistance");
        if (!(HCold_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_COLD_RESISTANCE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "hot inside.");
            HCold_resistance |= FROM_ACQUIRED;
        }
        break;
    case ACID_RESISTANCE:
        debugpline0("Trying to give acid resistance");
        if (!(HAcid_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_ACID_RESISTANCE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "less soluble.");
            HAcid_resistance |= FROM_ACQUIRED;
        }
        break;
    case DISINTEGRATION_RESISTANCE:
        debugpline0("Trying to give disintegration resistance");
        if (!(HDisint_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_DISINTEGRATION_RESISTANCE);
            You_feel_ex(ATR_NONE, Hallucination ? CLR_MSG_ATTENTION : CLR_MSG_POSITIVE, Hallucination ? "totally together, man." : "very firm.");
            HDisint_resistance |= FROM_ACQUIRED;
        }
        break;
    case SHOCK_RESISTANCE: /* shock (electricity) resistance */
        debugpline0("Trying to give shock resistance");
        if (!(HShock_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_SHOCK_RESISTANCE);
            if (Hallucination)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "more grounded in reality.");
            else
                Your_ex(ATR_NONE, CLR_MSG_POSITIVE, "health currently feels a bit more amplified!");
            HShock_resistance |= FROM_ACQUIRED;
        }
        break;
    case DEATH_RESISTANCE: /* death resistance */
        debugpline0("Trying to give death resistance");
        if (!(HDeath_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_DEATH_RESISTANCE);
            if (Hallucination)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "immortal!");
            else
                Your_ex(ATR_NONE, CLR_MSG_POSITIVE, "life force feels firmer!");
            HDeath_resistance |= FROM_ACQUIRED;
        }
        break;
    case CHARM_RESISTANCE: /* charm resistance */
        debugpline0("Trying to give charm resistance");
        if (!(HCharm_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_CHARM_RESISTANCE);
            if (Hallucination)
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "The machinations of the world suddenly make more sense to you!");
            else
                You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "more firm about your own motivations!");
            HCharm_resistance |= FROM_ACQUIRED;
        }
        break;
    case FEAR_RESISTANCE: /* fear resistance */
        debugpline0("Trying to give fear resistance");
        if (!(HFear_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_FEAR_RESISTANCE);
            if (Hallucination)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "like Thelma and Louise!");
            else
                You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "courageous!");
            HFear_resistance |= FROM_ACQUIRED;
        }
        break;
    case MIND_SHIELDING: /* mind shielding */
        debugpline0("Trying to give mind shielding");
        if (!(HMind_shielding & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_MIND_SHIELDING);
            if (Hallucination)
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "You finally feel secure from those tentacled monstrosities!");
            else
                You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "shielded against mental detection!");
            HMind_shielding |= FROM_ACQUIRED;
        }
        break;
    case LYCANTHROPY_RESISTANCE: /* immunity to lycanthropy */
        debugpline0("Trying to give immunity to lycanthropy");
        if (!(HLycanthropy_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_LYCANTHROPY_RESISTANCE);
            if (Hallucination)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "bugs do not bother you!");
            else
                You_ex(ATR_NONE, CLR_MSG_POSITIVE, "are protected against lycanthropy!");
            HLycanthropy_resistance |= FROM_ACQUIRED;
        }
        break;
    case CURSE_RESISTANCE: /* protection from curses */
        debugpline0("Trying to give protection from curses");
        if (!(HCurse_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_CURSE_RESISTANCE);
            if (Hallucination)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "auras are suddenly a bit less bothersome to you!");
            else
                You_ex(ATR_NONE, CLR_MSG_POSITIVE, "are protected against curses!");
            HCurse_resistance |= FROM_ACQUIRED;
        }
        break;
    case POISON_RESISTANCE:
        debugpline0("Trying to give poison resistance");
        if (!(HPoison_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_POISON_RESISTANCE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, Poison_resistance ? "especially healthy." : "healthy.");
            HPoison_resistance |= FROM_ACQUIRED;
        }
        break;
    case STONE_RESISTANCE:
        debugpline0("Trying to give petrification resistance");
        if (!(HStone_resistance & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_STONE_RESISTANCE);
            You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, Stone_resistance ? "especially limber." : "limber.");
            HStone_resistance |= FROM_ACQUIRED;
        }
        break;
    case TELEPORT:
        debugpline0("Trying to give teleport");
        if (!(HTeleportation & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_TELEPORT);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, Hallucination ? "diffuse." : "very jumpy.");
            HTeleportation |= FROM_ACQUIRED;
        }
        break;
    case TELEPORT_CONTROL:
        debugpline0("Trying to give teleport control");
        if (!(HTeleport_control & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_TELEPORT_CONTROL);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, Hallucination ? "centered in your personal space."
                                   : "in control of yourself.");
            HTeleport_control |= FROM_ACQUIRED;
        }
        break;
    case BLIND_TELEPATHY:
        debugpline0("Trying to give blind-telepathy");
        if (!(HBlind_telepat & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_BLIND_TELEPATHY);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, Hallucination ? "in touch with the cosmos."
                                   : "a strange mental acuity.");
            HBlind_telepat |= FROM_ACQUIRED;
            /* If blind, make sure monsters show up. */
            if (Blind)
                see_monsters();
        }
        break;
    case TELEPAT:
        debugpline0("Trying to give telepathy");
        if (!(HTelepat & FROM_ACQUIRED)) {
            play_sfx_sound(SFX_INTRINSIC_ACQUIRED_TELEPATHY);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, Hallucination ? "in touch with the cosmos."
                : "a peculiar mental acuity.");
            HTelepat |= FROM_ACQUIRED;
            see_monsters();
        }
        break;
    default:
        debugpline0("Tried to give an impossible intrinsic");
        break;
    }
}

/*
 * Parameters:
 *   gender: 0 = male, 1 = female, 2 = unknown
 */
/* called after completely consuming a corpse */
static void
corpse_after_effect(int pm, uchar gender UNUSED)
{
    int tmp = 0;
    int catch_lycanthropy = NON_PM;
    boolean check_intrinsics = FALSE;

    /* in case `afternmv' didn't get called for previously mimicking
       gold, clean up now to avoid `eatmbuf' memory leak */
    if (eatmbuf)
        (void) eatmdone();

    if (pm < LOW_PM || pm >= NUM_MONSTERS)
        return;

    /* Gain knowledge of the corpse properties by eating */
    mvitals[pm].mvflags |= MV_KNOWS_CORPSE;

    struct permonst* ptr = &mons[pm];
    boolean donotcheckfurther = FALSE;
    if (has_hallucinating_corpse(ptr))
    {
        pline_ex(ATR_NONE, CLR_MSG_HALLUCINATED, "Oh wow!  Great stuff!");
        play_sfx_sound(SFX_ACQUIRE_HALLUCINATION);
        (void)make_hallucinated((HHallucination & TIMEOUT) + 200L, FALSE,
            0L);
        donotcheckfurther = TRUE;
    }

    if (has_stunning_corpse(ptr))
    {
        if (!Stunned)
            play_sfx_sound(SFX_ACQUIRE_STUN);
        make_stunned((HStun & TIMEOUT) + (int)mons[pm].mlevel * 2 + 5 + rnd(20), FALSE);
        standard_hint("Some corpses make you stunned. You can also check this out by using a wand of probing.", &u.uhint.ate_stunning_corpse);
        donotcheckfurther = TRUE;
    }

    if (conveys_see_invisible(ptr))
    {
        if (!See_invisible)
        {
            //First temporary
            set_itimeout(&HSee_invisible, (int64_t)rn1(100, 50));
        }
        else
        {
            //Then permanent
            HSee_invisible |= FROM_ACQUIRED;
        }
        refresh_u_tile_gui_info(FALSE);
        set_mimic_blocking(); /* do special mimic handling */
        see_monsters();       /* see invisible monsters */
        newsym(u.ux, u.uy);   /* see yourself! */
        check_seen_bosses();
        donotcheckfurther = TRUE;
    }

    if (conveys_invisibility(ptr))
    {
        if (!Invis)
        {
            //First temporary
            set_itimeout(&HInvisibility, (int64_t)rn1(100, 50));
            if (!Blind && !Blocks_Invisibility)
                self_invis_message();
        }
        else
        {
            //Then permanent
            if (!(HInvisibility & INTRINSIC))
                You_feel("hidden!");
            HInvisibility |= FROM_ACQUIRED;
            HSee_invisible |= FROM_ACQUIRED;
        }
        refresh_u_tile_gui_info(FALSE);
        newsym(u.ux, u.uy);
        donotcheckfurther = TRUE;
    }

    if (donotcheckfurther)
    {
        flush_screen(1);
        return;
    }

    if (has_polymorphing_corpse(ptr))
    {
        if (Unchanging || Polymorph_resistance || Protection_from_shape_changers) {
            You_feel("momentarily different."); /* same as poly trap */
        }
        else {
            You_feel("a change coming over you.");
            polyself(0);
        }
        standard_hint("Some corpses cause to polymorph. You can check this out by using a wand of probing.", &u.uhint.ate_polymorphing_corpse);
    }

    switch (pm) {
    case PM_NEWT:
        /* MRKR: "eye of newt" may give small magical energy boost */
        if (rn2(3) || 3 * u.uen <= 2 * u.uenmax) {
            int old_uen = u.uen;

            u.uen += rnd(3);
            if (u.uen > u.uenmax) {
                if (!rn2(3))
                    u.ubaseenmax++;
                updatemaxen();
                u.uen = u.uenmax;
            }
            if (old_uen != u.uen) {
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "a mild buzz.");
                context.botl = 1;
            }
        }
        break;
    case PM_HUMAN_WERERAT:
        catch_lycanthropy = PM_WERERAT;
        break;
    case PM_HUMAN_WEREJACKAL:
        catch_lycanthropy = PM_WEREJACKAL;
        break;
    case PM_HUMAN_WEREWOLF:
        catch_lycanthropy = PM_WEREWOLF;
        break;
    case PM_HUMAN_WEREBEAR:
        catch_lycanthropy = PM_WEREBEAR;
        break;
    case PM_NURSE:
        if (Upolyd)
            u.mh = u.mhmax;
        else
            u.uhp = u.uhpmax;
        make_blinded(0L, !u.ucreamed);
        context.botl = 1;
        check_intrinsics = TRUE; /* might also convey poison resistance */
        break;
    case PM_CHAOS_MIMIC:
        tmp += 10;
        /*FALLTHRU*/
    case PM_GARGANTUAN_MIMIC:
        tmp += 10;
        /*FALLTHRU*/
    case PM_GIANT_MIMIC:
        tmp += 10;
        /*FALLTHRU*/
    case PM_LARGE_MIMIC:
        tmp += 20;
        /*FALLTHRU*/
    case PM_SMALL_MIMIC:
        tmp += 20;
        if (!is_mimic(youmonst.data) && !Unchanging && !Polymorph_resistance && !Protection_from_shape_changers) {
            char buf[BUFSZ];
            issue_achievement(GUI_ACHIEVEMENT_POLYMORPHED_FORM);
            if (!u.uconduct.polyselfs++) /* you're changing form */
                livelog_printf(LL_CONDUCT, "changed form for the first time by mimicking %s",
                    Hallucination ? "an orange" : "a pile of gold");
            You_cant_ex(ATR_NONE, CLR_MSG_NEGATIVE, "resist the temptation to mimic %s.",
                     Hallucination ? "an orange" : "a pile of gold");
            /* A pile of gold can't ride. */
            if (u.usteed)
                dismount_steed(DISMOUNT_FELL);
            nomul(-tmp);
            multi_reason = "pretending to be a pile of gold";
            Sprintf(buf,
                    Hallucination
                       ? "You suddenly dread being peeled and mimic %s again!"
                       : "You now prefer mimicking %s again.",
                    an(Upolyd ? mon_monster_name(&youmonst) : urace.noun));
            eatmbuf = dupstr(buf);
            nomovemsg = eatmbuf;
            nomovemsg_attr = ATR_NONE;
            nomovemsg_color = NO_COLOR;
            afternmv = eatmdone;
            /* ??? what if this was set before? */
            //youmonst.m_ap_type = M_AP_OBJECT;
            //youmonst.mappearance = Hallucination ? ORANGE : GOLD_PIECE;
            set_mimic_new_mobj(&youmonst, Hallucination ? ORANGE : GOLD_PIECE);
            newsym(u.ux, u.uy);
            curs_on_u();
            /* make gold symbol show up now */
            create_context_menu(CREATE_CONTEXT_MENU_BLOCKING_WINDOW);
            display_nhwindow(WIN_MAP, TRUE);
            create_context_menu(CREATE_CONTEXT_MENU_NORMAL);
            standard_hint("Some corpses cause to polymorph. You can check this out by using a wand of probing.", &u.uhint.ate_polymorphing_corpse);
        }
        break;
    case PM_QUANTUM_MECHANIC:
    case PM_ELDER_QUANTUM_MECHANIC:
        Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "velocity suddenly seems very uncertain!");
        if (HFast & INTRINSIC) {
            HFast &= ~INTRINSIC;
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "seem slower.");
        } else {
            HFast |= FROM_ACQUIRED;
            You_ex(ATR_NONE, CLR_MSG_POSITIVE, "seem faster.");
        }
        break;
    case PM_LIZARD:
        if ((HStun & TIMEOUT) > 2)
            make_stunned(2L, FALSE);
        if ((HConfusion & TIMEOUT) > 2)
            make_confused(2L, FALSE);
        break;
    case PM_DISENCHANTER:
        /* picks an intrinsic at random and removes it; there's
           no feedback if hero already lacks the chosen ability */
        debugpline0("using attrcurse to strip an intrinsic");
        attrcurse();
        break;
    default:
        check_intrinsics = TRUE;
        break;
    }

    /* Level gain has been moved here, 100% chance */
    if (conveys_level(ptr))
    {
        pluslvl(FALSE);
        (void) u_grow_up((struct monst *) 0);
        check_intrinsics = FALSE;
    }

    /* Possibly convey an intrinsic */
    if (check_intrinsics)
    {
        boolean conveys_STR = conveys_strength(ptr);
        boolean conveys_DEX = conveys_dexterity(ptr);
        boolean conveys_CON = conveys_constitution(ptr);
        boolean conveys_INT = conveys_intelligence(ptr);
        boolean conveys_WIS = conveys_wisdom(ptr);
        boolean conveys_CHA = conveys_charisma(ptr);
        int i, count;

        /* Check the monster for all of the intrinsics.  If this
         * monster can give more than one, pick one to try to give
         * from among all it can give.
         *
         * Strength from giants is now treated like an intrinsic
         * rather than being given unconditionally.
         */
        count = 0; /* number of possible intrinsics */
        tmp = 0;   /* which one we will try to give */

        int mdifficulty = ptr->difficulty;
        int percent = 1;

        if (ptr->mlet == S_NYMPH)
            percent = 25;
        else if (ptr->mlet == S_GIANT)
            percent = 50;
        else if (ptr->mlet == S_OGRE)
            percent = 25;
        else if (ptr->mlet == S_SNAKE)
            percent = 10;
        else if (ptr->mlet == S_YETI)
            percent = 20;
        else if (ptr == &mons[PM_FLOATING_EYE])
            percent = 100;
        else if (is_tentacled_one(ptr))
            percent = 25;
        else
            percent = min(30, max(1, mdifficulty));

        if (conveys_STR && rn2(100) < percent)
        {
            count = 1;
            tmp = -1; /* use -1 as fake prop index for STR */
            debugpline1("\"Intrinsic\" strength, %d", tmp);
        }

        if (conveys_DEX && rn2(100) < percent) {
            if (count == 0 || !rn2(2))
            {
                count = 1;
                tmp = -2;
                debugpline1("\"Intrinsic\" dexterity, %d", tmp);
            }
        }

        if (conveys_CON && rn2(100) < percent)
        {
            if (count == 0 || !rn2(2))
            {
                count = 1;
                tmp = -3;
                debugpline1("\"Intrinsic\" constitution, %d", tmp);
            }
        }

        if (conveys_INT && rn2(100) < percent)
        {
            if (count == 0 || !rn2(2))
            {
                count = 1;
                tmp = -4;
                debugpline1("\"Intrinsic\" intelligence, %d", tmp);
            }
        }

        if (conveys_WIS && rn2(100) < percent)
        {
            if (count == 0 || !rn2(2))
            {
                count = 1;
                tmp = -5;
                debugpline1("\"Intrinsic\" wisdom, %d", tmp);
            }
        }

        if (conveys_CHA && rn2(100) < percent)
        {
            if (count == 0 || !rn2(2))
            {
                count = 1;
                tmp = -6;
                debugpline1("\"Intrinsic\" charisma, %d", tmp);
            }
        }


        for (i = 1; i <= LAST_PROP; i++) {
            if (!intrinsic_possible(i, ptr))
                continue;
            ++count;
            /* a 1 in count chance of replacing the old choice
               with this one, and a count-1 in count chance
               of keeping the old choice (note that 1 in 1 and
               0 in 1 are what we want for the first candidate) */
            if (!rn2(count)) {
                debugpline2("Intrinsic %d replacing %d", i, tmp);
                tmp = i;
            }
        }

        /* if something was chosen, give it now (givit() might fail) */
        if (tmp == -1)
            gainstr((struct obj*)0, 0, TRUE);
        else if (tmp == -2)
        {
            play_sfx_sound(SFX_GAIN_ABILITY);
            (void)adjattrib(A_DEX, 1, -1);
        }
        else if (tmp == -3)
        {
            play_sfx_sound(SFX_GAIN_ABILITY);
            (void)adjattrib(A_CON, 1, -1);
        }
        else if (tmp == -4)
        {
            play_sfx_sound(SFX_GAIN_ABILITY);
            (void)adjattrib(A_INT, 1, -1);
        }
        else if (tmp == -5)
        {
            play_sfx_sound(SFX_GAIN_ABILITY);
            (void)adjattrib(A_WIS, 1, -1);
        }
        else if (tmp == -6)
        {
            play_sfx_sound(SFX_GAIN_ABILITY);
            (void)adjattrib(A_CHA, 1, -1);
        }
        else if (tmp > 0)
            givit(tmp, ptr);
        else if (conveys_STR && !rn2(3))
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "momentarily pumped up, but then the feeling passes.");
        else if (conveys_DEX && !rn2(3))
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "more flexible for a moment, but then the feeling passes.");
        else if (conveys_CON && !rn2(3))
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "your stamina is momentarily increased, but then the feeling passes.");
        else if (conveys_INT && !rn2(3))
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "That made your brain work a bit faster for a moment.");
        else if (conveys_WIS && !rn2(3))
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "that flavor gave you more perspective on the world for a moment.");
        else if (conveys_CHA && !rn2(3))
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "that had a beneficial effect on your skin.");

    } /* check_intrinsics */

    if (catch_lycanthropy >= LOW_PM && !Lycanthropy_resistance) {
        set_ulycn(catch_lycanthropy);
        retouch_equipment(2);
    }
    flush_screen(1);
    return;
}

void
violated_vegetarian(void)
{
    u.uconduct.unvegetarian++;
    if (Role_if(PM_MONK)) {
        play_sfx_sound(SFX_GUILTY);
        You_feel_ex(ATR_NONE, CLR_MSG_WARNING, "guilty.");
        adjalign(-1);
    }
    return;
}

/*
 * Parameters:
 *   alter_type: COST_xxx
 */
/* common code to check and possibly charge for 1 context.tin.tin,
 * will split() context.tin.tin if necessary */
static struct obj *
costly_tin(int alter_type)
{
    struct obj *tin = context.tin.tin;

    if (carried(tin) ? is_obj_unpaid(tin)
                     : (costly_spot(tin->ox, tin->oy) && !is_obj_no_charge(tin))) {
        if (tin->quan > 1L) {
            tin = context.tin.tin = splitobj(tin, 1L);
            context.tin.o_id = tin->o_id;
        }
        costly_alteration(tin, alter_type);
    }
    return tin;
}

int
tin_variety_txt(char *s, int *tinvariety)
{
    int k, l;

    if (s && tinvariety) {
        *tinvariety = -1;
        for (k = 0; k < TTSZ - 1; ++k) {
            l = (int) strlen(tintxts[k].txt);
            if (!strncmpi(s, tintxts[k].txt, l) && ((int) strlen(s) > l)
                && s[l] == ' ') {
                *tinvariety = k;
                return (l + 1);
            }
        }
    }
    return 0;
}

/*
 * This assumes that buf already contains the word "tin",
 * as is the case with caller xname().
 */
void
tin_details(struct obj *obj, int mnum, char *buf)
{
    char buf2[BUFSZ];
    int r = tin_variety(obj, TRUE);

    if (obj && buf) {
        if (r == SPINACH_TIN)
            Strcat(buf, " of spinach");
        else if (mnum == NON_PM)
            Strcpy(buf, "empty tin");
        else {
            if ((is_obj_cknown(obj) || iflags.override_ID) && obj->special_quality < 0) {
                if (r == ROTTEN_TIN || r == HOMEMADE_TIN) {
                    /* put these before the word tin */
                    Sprintf(buf2, "%s %s of ", tintxts[r].txt, buf);
                    Strcpy(buf, buf2);
                } else {
                    Sprintf(eos(buf), " of %s ", tintxts[r].txt);
                }
            } else {
                Strcpy(eos(buf), " of ");
            }
            if (vegetarian(&mons[mnum]))
                Sprintf(eos(buf), "%s", pm_monster_name(&mons[mnum], (obj->speflags & SPEFLAGS_FEMALE) != 0));
            else
                Sprintf(eos(buf), "%s meat", pm_monster_name(&mons[mnum], (obj->speflags & SPEFLAGS_FEMALE) != 0));
        }
    }
}

void
set_tin_variety(struct obj *obj, int forcetype)
{
    int r;

    if (forcetype == SPINACH_TIN
        || (forcetype == HEALTHY_TIN
            && (obj->corpsenm == NON_PM /* empty or already spinach */
                || !vegetarian(&mons[obj->corpsenm])))) { /* replace meat */
        obj->corpsenm = NON_PM; /* not based on any monster */
        obj->special_quality = SPEQUAL_TIN_CONTAINS_SPINACH;           /* spinach */
        return;
    } else if (forcetype == HEALTHY_TIN) {
        r = tin_variety(obj, FALSE);
        if (r < 0 || r >= TTSZ)
            r = ROTTEN_TIN; /* shouldn't happen */
        while ((r == ROTTEN_TIN && !is_obj_cursed(obj)) || !tintxts[r].fodder)
            r = rn2(TTSZ - 1);
    } else if (forcetype >= 0 && forcetype < TTSZ - 1) {
        r = forcetype;
    } else {               /* RANDOM_TIN */
        r = rn2(TTSZ - 1); /* take your pick */
        if (r == ROTTEN_TIN && obj->corpsenm != NON_PM && nonrotting_corpse(obj->corpsenm))
            r = HOMEMADE_TIN; /* lizards don't rot */
    }
    obj->special_quality = -(r + 1); /* offset by 1 to allow index 0 */
}

/*
 * Parameters:
 *   disp: we're just displaying so leave things alone
 */
static int
tin_variety(struct obj *obj, boolean disp)
{
    int r;

    if (obj->special_quality == 1) {
        r = SPINACH_TIN;
    } else if (is_obj_cursed(obj) || obj->orotten) {
        r = ROTTEN_TIN; /* always rotten if cursed */
    } else if (obj->special_quality < 0) {
        r = -(obj->special_quality);
        --r; /* get rid of the offset */
    } else
        r = rn2(TTSZ - 1);

    if (!disp && r == HOMEMADE_TIN && !is_obj_blessed(obj) && !rn2(7))
        r = ROTTEN_TIN; /* some homemade tins go bad */

    if (r == ROTTEN_TIN && obj->corpsenm != NON_PM && nonrotting_corpse(obj->corpsenm))
        r = HOMEMADE_TIN; /* lizards don't rot */
    return r;
}

static void
consume_tin(const char *mesg)
{
    const char *what;
    int which, mnum, r;
    struct obj *tin = context.tin.tin;

    r = tin_variety(tin, FALSE);
    if (is_obj_otrapped(tin) || (is_obj_cursed(tin) && r != HOMEMADE_TIN && !rn2(8))) 
    {
        b_trapped("tin", 0, u.ux, u.uy);
        tin = costly_tin(COST_DSTROY);
        goto use_up_tin;
    }

    pline1(mesg); /* "You succeed in opening the tin." */

    if (r != SPINACH_TIN) 
    {
        mnum = tin->corpsenm;
        if (mnum == NON_PM) 
        {
            pline("It turns out to be empty.");
            set_obj_dknown(tin, 1);
            set_obj_known(tin, 1);
            tin = costly_tin(COST_OPEN);
            goto use_up_tin;
        }

        which = 0; /* 0=>plural, 1=>as-is, 2=>"the" prefix */
        if (is_cockatrice(&mons[mnum]) // (mnum == PM_COCKATRICE || mnum == PM_CHICKATRICE)
            && (Stone_resistance || Hallucination)) 
        {
            what = "chicken";
            which = 1; /* suppress pluralization */
        } 
        else if (Hallucination) 
        {
            what = rndmonnam(NULL);
        } 
        else 
        {
            what = pm_monster_name(&mons[mnum], (tin->speflags & SPEFLAGS_FEMALE) != 0);
            if (the_unique_pm(&mons[mnum]))
                which = 2;
            else if (is_mname_proper_name(&mons[mnum]))
                which = 1;
        }
        if (which == 0)
            what = makeplural(what);
        else if (which == 2)
            what = the(what);

        char smellsbuf[BUFSZ];
        boolean chokewarn = u.uhs == SATIATED && u.uhunger >= NUTRITION_CHOKE_AMOUNT - tintxts[r].nut;
        const char* eatit = chokewarn ? "However, you are feeling very full; eat it nevertheless?" : "Eat it?";
        Sprintf(smellsbuf, "It smells like %s.", what);
        pline1(smellsbuf);

        //if (yn_query("Eat it?") == 'n') 
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, chokewarn ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "Tin Opened", eatit, ynchars, 'n', yndescs, smellsbuf) != 'y'
            || check_vegan_food(tin) == 1)
        {
            if (flags.verbose)
                You("discard the open tin.");
            if (!Hallucination) {
                set_obj_dknown(tin, 1);
                set_obj_known(tin, 1);
            }
            tin = costly_tin(COST_OPEN);
            play_simple_object_sound(tin, OBJECT_SOUND_TYPE_GENERAL_EFFECT);
            goto use_up_tin;
        }

        /* in case stop_occupation() was called on previous meal */
        context.victual.piece = (struct obj *) 0;
        context.victual.o_id = 0;
        context.victual.fullwarn = context.victual.eating =
            context.victual.doreset = FALSE;

        play_occupation_immediate_sound(objects[tin->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
        You("consume %s %s.", tintxts[r].txt, pm_common_name(&mons[mnum]));

        eating_conducts(&mons[mnum]);

        set_obj_dknown(tin, 1);
        set_obj_known(tin, 1);
        corpse_pre_effect(mnum, 2);
        corpse_after_effect(mnum, 2);

        /* charge for one at pre-eating cost */
        tin = costly_tin(COST_OPEN);

        if (tintxts[r].nut < 0) /* rotten */
            make_vomiting((int64_t) rn1(15, 10), FALSE);
        else
        {
            int nutr = adjust_nutrition_base_value(tintxts[r].nut, tin, &youmonst);
            lesshungry(nutr);
            display_nutrition_floating_text(u.ux, u.uy, nutr);
        }

        if (tintxts[r].greasy) 
        {
            /* Assume !Glib, because you can't open tins when Glib. */
            play_sfx_sound(SFX_ACQUIRE_GLIB);
            incr_itimeout(&Glib, rnd(15));
            refresh_u_tile_gui_info(TRUE);
            pline_ex(ATR_NONE, CLR_MSG_WARNING, "Eating %s food made your %s very slippery.",
                  tintxts[r].txt, makeplural(body_part(FINGER)));
        }

    }
    else
    { /* spinach... */
        char containsbuf[BUFSZ];
        int nutr = is_obj_blessed(tin)
            ? 600                   /* blessed */
            : !is_obj_cursed(tin)
            ? (400 + rnd(200))   /* uncursed */
            : (200 + rnd(400)); /* cursed */
        nutr = adjust_nutrition_base_value(nutr, tin, &youmonst);
        boolean chokewarn = u.uhs == SATIATED && u.uhunger >= NUTRITION_CHOKE_AMOUNT - nutr;
        const char* eatit = chokewarn ? "However, you are feeling very full; eat it nevertheless?" : "Eat it?";
        if (is_obj_cursed(tin))
        {
            Sprintf(containsbuf, "It contains some decaying%s%s substance.",
                  Blind ? "" : " ", Blind ? "" : hcolor(NH_GREEN));
        }
        else 
        {
            Strcpy(containsbuf, "It contains spinach.");
            set_obj_dknown(tin, 1);
            set_obj_known(tin, 1);
        }

        pline1(containsbuf);

        //if (yn_query("Eat it?") == 'n') 
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, chokewarn ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "Tin Opened", eatit, ynchars, 'n', yndescs, containsbuf) != 'y')
        {
            if (flags.verbose)
                You("discard the open tin.");
            tin = costly_tin(COST_OPEN);
            play_simple_object_sound(tin, OBJECT_SOUND_TYPE_GENERAL_EFFECT);
            goto use_up_tin;
        }

        /*
         * Same order as with non-spinach above:
         * conduct update, side-effects, shop handling, and nutrition.
         */
        play_occupation_immediate_sound(objects[tin->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
        if (!u.uconduct.food++)
            livelog_printf(LL_CONDUCT, "%s", "ate for the first time (spinach)");
        if (!is_obj_cursed(tin))
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "This makes you feel like %s!",
                  /* "Swee'pea" is a character from the Popeye cartoons */
                  Hallucination ? "Swee'pea"
                  /* "feel like Popeye" unless sustain ability suppresses
                     any attribute change; this slightly oversimplifies
                     things:  we want "Popeye" if no strength increase
                     occurs due to already being at maximum, but we won't
                     get it if at-maximum and fixed-abil both apply */
                  : !Fixed_abil ? "Popeye"
                  /* no gain, feel like another character from Popeye */
                  : (flags.female ? "Olive Oyl" : "Bluto"));
        gainstr(tin, 0, FALSE);

        tin = costly_tin(COST_OPEN);

        lesshungry(nutr);
        display_nutrition_floating_text(u.ux, u.uy, nutr);
    }

use_up_tin:
    debugprint("consume_tin: %d", tin->otyp);
    if (carried(tin))
        useup(tin);
    else
        useupf(tin, 1L);
    context.tin.tin = (struct obj *) 0;
    context.tin.o_id = 0;
}

/* called during each move whilst opening a tin */
static int
opentin(void)
{
    /* perhaps it was stolen (although that should cause interruption) */
    if (!context.tin.tin
        || context.tin.tin->o_id != context.tin.o_id)
    {
        context.tin.tin = (struct obj *) 0;
        context.tin.o_id = 0;
        return 0;
    }
    if (!carried(context.tin.tin)
        && (!obj_here(context.tin.tin, u.ux, u.uy) || !can_reach_floor(TRUE)))
    {
        context.tin.tin = (struct obj *) 0;
        context.tin.o_id = 0;
        return 0;
    }
    if (context.tin.usedtime++ >= 50) {
        play_sfx_sound(SFX_GENERAL_TRIED_ACTION_BUT_IT_FAILED);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "give up your attempt to open the tin.");
        context.tin.tin = (struct obj *) 0;
        context.tin.o_id = 0;
        return 0;
    }
    if (context.tin.usedtime < context.tin.reqtime)
        return 1; /* still busy */

    consume_tin("You succeed in opening the tin.");
    return 0;
}

/* called when starting to open a tin */
static void
start_tin(struct obj *otmp)
{
    const char *mesg = 0;
    int tmp;

    if (metallivorous(youmonst.data)) 
    {
        mesg = "You bite right into the metal tin...";
        tmp = 0;
    } 
    else if (!can_operate_objects(youmonst.data)) 
    { /* nohands || verysmall */
        play_sfx_sound(SFX_GENERAL_CANNOT);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "cannot handle the tin properly to open it.");
        return;
    } 
    else if (is_obj_blessed(otmp)) 
    {
        /* 50/50 chance for immediate access vs 1 turn delay (unless
           wielding blessed tin opener which always yields immediate
           access); 1 turn delay case is non-deterministic:  getting
           interrupted and retrying might yield another 1 turn delay
           or might open immediately on 2nd (or 3rd, 4th, ...) try */
        tmp = (uwep && is_obj_blessed(uwep) && uwep->otyp == TIN_OPENER) ? 0 : rn2(2);
        if (!tmp)
            mesg = "The tin opens like magic!";
        else
            pline_The("tin seems easy to open.");
    } 
    else if (uwep) 
    {
        switch (uwep->otyp)
        {
        case TIN_OPENER:
            mesg = "You easily open the tin."; /* iff tmp==0 */
            tmp = rn2(is_obj_cursed(uwep) ? 3 : !is_obj_blessed(uwep) ? 2 : 1);
            break;
        case DAGGER:
        case ELVEN_DAGGER:
        case ORCISH_DAGGER:
        case ATHAME:
        case KNIFE:
        case STILETTO:
        case CRYSKNIFE:
            tmp = 3;
            break;
        case PICK_AXE:
        case AXE:
            tmp = 6;
            break;
        default:
            goto no_opener;
        }
        pline("Using %s you try to open the tin.", yobjnam(uwep, (char *) 0));
    }
    else
    {
    no_opener:
        pline("It is not so easy to open this tin.");
        if (Glib)
        {
            pline_The("tin slips from your %s.",
                      makeplural(body_part(FINGER)));
            if (otmp->quan > 1L) 
            {
                otmp = splitobj(otmp, 1L);
            }
            if (carried(otmp))
                (void)dropxf(otmp);
            else
                stackobj(otmp);
            return;
        }
        tmp = rn1(1 + 500 / ((int) (ACURR(A_DEX) + ACURRSTR)), 10);
    }

    context.tin.tin = otmp;
    context.tin.o_id = otmp->o_id;
    if (!tmp) {
        consume_tin(mesg); /* begin immediately */
    } else {
        context.tin.reqtime = tmp;
        context.tin.usedtime = 0;
        set_occupation(opentin, "opening the tin", ATR_NONE, CLR_MSG_ATTENTION, objects[otmp->otyp].oc_soundset, OCCUPATION_OPENING_TIN, OCCUPATION_SOUND_TYPE_START, 0);
    }
    return;
}

/* called when waking up after fainting */
int
Hear_again(void)
{
    /* Chance of deafness going away while fainted/sleeping/etc. */
    if (!rn2(2)) {
        make_deaf(0L, FALSE);
        context.botl = context.botlx = TRUE;
    }
    return 0;
}

/* called on the "first bite" of rotten food */
static int
rottenfood(struct obj *obj)
{
    pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Blecch!  Rotten %s!", foodword(obj));
    if (!rn2(4))
    {
        if (Hallucination)
            You_feel_ex(ATR_NONE, CLR_MSG_HALLUCINATED, "rather trippy.");
        else
            You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "rather %s.", body_part(LIGHT_HEADED));

        if (!Confusion)
            play_sfx_sound(SFX_ACQUIRE_CONFUSION);
        make_confused(itimeout_incr(HConfusion, d(2, 4)), FALSE);
    } 
    else if (!rn2(4) && !Blind) 
    {
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Everything suddenly goes dark.");
        /* hero is not Blind, but Blinded timer might be nonzero if
           blindness is being overridden by the Eyes of the Overworld */
        if (!Blinded)
            play_sfx_sound(SFX_ACQUIRE_BLINDNESS);
        make_blinded((Blinded & TIMEOUT) + (int64_t) d(2, 10), FALSE);
        if (!Blind)
            Your1(vision_clears);
    }
    else if (!rn2(3)) 
    {
        const char *what, *where;
        int duration = rnd(10);

        if (!Blind)
            what = "goes", where = "dark";
        else if (Levitating || Is_airlevel(&u.uz) || Is_waterlevel(&u.uz))
            what = "you lose control of", where = "yourself";
        else
            what = "you slap against the",
            where = (u.usteed) ? "saddle" : surface(u.ux, u.uy);
        pline_The_ex(ATR_NONE, CLR_MSG_NEGATIVE, "world spins and %s %s.", what, where);
        incr_itimeout(&HDeaf, duration);
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        play_environment_ambient_sounds();
        nomul(-duration);
        multi_reason = "unconscious from rotten food";
        nomovemsg = "You are conscious again.";
        nomovemsg_attr = ATR_NONE;
        nomovemsg_color = CLR_MSG_ATTENTION;
        afternmv = Hear_again;
        return 1;
    }
    return 0;
}

/* called when a corpse is selected as food */
static int
eatcorpse(struct obj *otmp)
{
    int retcode = 0, tp = 0, mnum = otmp->corpsenm, ll_conduct = 0;

    if (mnum < LOW_PM)
        return retcode; /* Should not happen, but just in case to avoid out of bounds errors */

    boolean stoneable = (flesh_petrifies(&mons[mnum]) && !Stone_resistance
                         && !poly_when_stoned(youmonst.data)),
            slimeable = (mnum == PM_GREEN_SLIME && !Slimed && !Unchanging && !Slime_resistance
                         && !slimeproof(youmonst.data)),
            glob = is_obj_globby(otmp) ? TRUE : FALSE;

    int64_t rotted = get_rotted_status(otmp);

    /* KMH, conduct */
    if (!vegan(&mons[mnum])) {
        if (!u.uconduct.unvegan++) {
            livelog_printf(LL_CONDUCT, "consumed animal products for the first time, by eating %s",
                an(food_xname(otmp, FALSE)));
            ll_conduct++;
        }
    }

    if (!vegetarian(&mons[mnum])) {
        if (!u.uconduct.unvegetarian && !ll_conduct)
            livelog_printf(LL_CONDUCT, "tasted meat for the first time, by eating %s",
                an(food_xname(otmp, FALSE)));
        violated_vegetarian();
    }

    //if (!nonrotting_corpse(mnum)) {
    //    int64_t age = peek_at_iced_corpse_age(otmp);

    //    rotted = (monstermoves - age) / (CORPSE_ROTTING_SPEED + 0 /*rn2(CORPSE_ROTTING_SPEED_VARIATION)*/);
    //    if (is_obj_cursed(otmp))
    //        rotted += 2L;
    //    else if (is_obj_blessed(otmp))
    //        rotted -= 2L;
    //}

    if (mnum != PM_ACID_BLOB && !stoneable && !slimeable && rotted > 5L)
    {
        boolean cannibal = maybe_cannibal(mnum, FALSE);

        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ulch - that %s was tainted%s!",
              (mons[mnum].mlet == S_FUNGUS) ? "fungoid vegetation"
                  : glob ? "glob"
                      : vegetarian(&mons[mnum]) ? "protoplasm"
                          : "meat",
              cannibal ? ", you cannibal" : "");
        if (Sick_resistance) {
            pline("It doesn't seem at all sickening, though...");
            standard_hint("Corpses rot and become dangerous to eat after a while. You can check their status out by using a wand of probing.", &u.uhint.ate_rotten_corpse);
        }
        else
        {
            int64_t sick_time;

            sick_time = (int64_t) rn1(10, 10);
            /* make sure new ill doesn't result in improvement */
            if (FoodPoisoned && (sick_time > FoodPoisoned))
                sick_time = (FoodPoisoned > 1L) ? FoodPoisoned - 1L : 1L;

            if(!FoodPoisoned)
                play_sfx_sound(SFX_CATCH_FOOD_POISONING);


            make_food_poisoned(sick_time, corpse_xname(otmp, "rotted", CXN_NORMAL),
                      TRUE, HINT_KILLED_OLD_CORPSE);

            pline_ex(ATR_NONE, CLR_MSG_WARNING, "(It must have died too long ago to be safe to eat.)");
            standard_hint("Corpses rot and become dangerous to eat after a while. You can check their status out by using a wand of probing.", &u.uhint.ate_rotten_corpse);
        }
        debugprint("eatcorpse: %d", otmp->otyp);
        if (carried(otmp))
            useup(otmp);
        else
            useupf(otmp, 1L);
        return 2;
    } 
    else if (has_sickening_corpse(&mons[mnum]) && rn2(5))
    {
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ulch - that must have been infected by terminal disease!");
        if (Sick_resistance)
        {
            pline("It doesn't seem at all sickening, though...");
            standard_hint("Some corpses are inflicted by terminal illness. You can check this out by using a wand of probing.", &u.uhint.ate_sickening_corpse);
        }
        else
        {
            int64_t sick_time;

            sick_time = (int64_t)rn1(10, 10);
            /* make sure new ill doesn't result in improvement */
            if (Sick && (sick_time > Sick))
                sick_time = (Sick > 1L) ? Sick - 1L : 1L;

            if (!Sick)
                play_sfx_sound(SFX_CATCH_TERMINAL_ILLNESS);

            make_sick(sick_time, corpse_xname(otmp, "", CXN_NORMAL), TRUE, HINT_KILLED_SICKENING_CORPSE);

            if (!touchfood(otmp))
                return 2; /* the piece is gone */
            standard_hint("Some corpses are inflicted by terminal illness. You can check this out by using a wand of probing.", &u.uhint.ate_sickening_corpse);
            return 1;
        }
    }
    else if (has_mummy_rotted_corpse(&mons[mnum]) && rn2(5))
    {
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ecch - that must have been infected by mummy rot!");
        if (Sick_resistance)
        {
            pline("It doesn't seem at all sickening, though...");
            standard_hint("Some corpses are inflicted by mummy rot. You can check this out by using a wand of probing.", &u.uhint.ate_mummy_rotted_corpse);
        }
        else
        {
            play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            play_sfx_sound(SFX_CATCH_MUMMY_ROT);
            make_mummy_rotted(-1L, corpse_xname(otmp, "", CXN_NORMAL), TRUE, HINT_KILLED_MUMMY_ROTTED_CORPSE);

            if (!touchfood(otmp))
                return 2; /* the piece is gone */
            standard_hint("Some corpses are inflicted by mummy rot. You can check this out by using a wand of probing.", &u.uhint.ate_mummy_rotted_corpse);
            return 1;
        }
    }
    else if (has_acidic_corpse(&mons[mnum]) && !Acid_immunity
             && !(Improved_acid_resistance && (Upolyd ? u.mh : u.uhp) >= 5) && !(Acid_resistance && (Upolyd ? u.mh : u.uhp) >= 10))
    {
        tp++;
        You_ex(ATR_NONE, CLR_MSG_WARNING, "have a very bad case of stomach acid.");   /* not body_part() */
        losehp(adjust_damage(rnd(15), (struct monst*)0, &youmonst, AD_ACID, ADFLAGS_NONE), !glob ? "acidic corpse" : "acidic glob",
               KILLED_BY_AN); /* acid damage */
    } 
    else if (has_poisonous_corpse(&mons[mnum]) && rn2(5))
    {
        tp++;
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ecch - that must have been poisonous!");
        if (!Poison_resistance)
        {
            play_sfx_sound(SFX_LOSE_ABILITY);
            losestr(rnd(4));
            losehp(adjust_damage(rnd(15), (struct monst*)0, &youmonst, AD_DRST, ADFLAGS_NONE), !glob ? "poisonous corpse" : "poisonous glob",
                   KILLED_BY_AN);
        } 
        else
        {
            play_sfx_sound(SFX_GENERAL_UNAFFECTED);
            You_ex(ATR_NONE, CLR_MSG_SUCCESS, "seem unaffected by the poison.");
        }
        standard_hint("Some corpses are inherently poisonous. You can check this out by using a wand of probing.", &u.uhint.ate_poisonous_corpse);
        /* now any corpse left too long will make you mildly ill */
    } 
    else if ((rotted > 5L || (rotted > 3L && rn2(5))) && !Sick_resistance)
    {
        tp++;
        You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%ssick.", (FoodPoisoned) ? "very " : "");
        losehp(adjust_damage(rnd(8), (struct monst*)0, &youmonst, AD_DISE, ADFLAGS_NONE), !glob ? "cadaver" : "rotted glob", KILLED_BY_AN);
    }

    /* delay is weight dependent */
    context.victual.reqtime = get_corpse_reqtime(otmp); // 3 + ((!glob ? mons[mnum].cwt : otmp->owt) >> 6);

    if (!tp && !nonrotting_corpse(mnum) && (otmp->orotten))
    { //  || !rn2(7)
        if (rottenfood(otmp)) 
        {
            otmp->orotten = TRUE;
            otmp = touchfood(otmp);
            if (!otmp)
                return 2; /* the piece is gone */
            retcode = 1;
        }

        if (otmp->corpsenm >= LOW_PM ? !mons[otmp->corpsenm].cnutrit : !objects[otmp->otyp].oc_nutrition) 
        {
            /* no nutrition: rots away, no message if you passed out */
            if (!retcode)
                pline_The_ex(ATR_NONE, CLR_MSG_ATTENTION, "corpse rots away completely.");
            debugprint("eatcorpse2: %d", otmp->otyp);
            if (carried(otmp))
                useup(otmp);
            else
                useupf(otmp, 1L);
            retcode = 2;
        }

        if (!retcode)
            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
    } else if (is_cockatrice(&mons[mnum]) //(mnum == PM_COCKATRICE || mnum == PM_CHICKATRICE)
               && (Stone_resistance || Hallucination)) {
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "This tastes just like chicken!");
    } else if (mnum == PM_FLOATING_EYE && u.umonnum == PM_RAVEN) {
        You_ex(ATR_NONE, CLR_MSG_SUCCESS, "peck the eyeball with delight.");
    } else {
        /* yummy is always False for omnivores, palatable always True */
        boolean yummy = (vegan(&mons[mnum])
                            ? (!carnivorous(youmonst.data)
                               && herbivorous(youmonst.data))
                            : (carnivorous(youmonst.data)
                               && !herbivorous(youmonst.data))),
            palatable = ((vegetarian(&mons[mnum])
                          ? herbivorous(youmonst.data)
                          : carnivorous(youmonst.data))
                         && rn2(10)
                         && ((rotted < 1) ? TRUE : !rn2((int)rotted+1)));

        const char *pmxnam = food_xname(otmp, FALSE);

        if (!strncmpi(pmxnam, "the ", 4))
            pmxnam += 4;
        pline("%s%s %s %s%c",
            is_mname_proper_name(&mons[mnum])
                 ? "" : the_unique_pm(&mons[mnum]) ? "The " : "This ",
              pmxnam,
              Hallucination ? "is" : "tastes",
                  /* tiger reference is to TV ads for "Frosted Flakes",
                     breakfast cereal targeted at kids by "Tony the tiger" */
              Hallucination
                 ? (yummy ? ((u.umonnum == PM_LARGE_CAT) ? "gr-r-reat" : "gnarly")
                          : palatable ? "copacetic" : "grody")
                 : (yummy ? "delicious" : palatable ? "okay" : "terrible"),
              (yummy || !palatable) ? '!' : '.');
    }

    return retcode;
}

/* called as you start to eat */
static void
start_eating(struct obj *otmp, boolean resume)
{
    const char *old_nomovemsg, *save_nomovemsg;

    debugpline2("start_eating: %s (victual = %s)",
                /* note: fmt_ptr() returns a static buffer but supports
                   several such so we don't need to copy the first result
                   before calling it a second time */
                fmt_ptr((genericptr_t) otmp),
                fmt_ptr((genericptr_t) context.victual.piece));
    debugpline1("reqtime = %d", context.victual.reqtime);
    debugpline1("(original reqtime = %d)", objects[otmp->otyp].oc_delay);
    debugpline1("nmod = %d", context.victual.nmod);
    debugpline1("oeaten = %d", otmp->oeaten);
    context.victual.fullwarn = context.victual.doreset = FALSE;
    context.victual.eating = TRUE;
    context.victual.total_nutrition = otmp->oeaten;

    if (is_obj_rotting_corpse(otmp)) {
        corpse_pre_effect(context.victual.piece->corpsenm, (uchar)is_female_corpse_or_statue(otmp));
        if (!context.victual.piece || !context.victual.eating) {
            /* rider revived, or died and lifesaved */
            return;
        }
    }

    old_nomovemsg = nomovemsg;
    play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, resume ? OCCUPATION_SOUND_TYPE_RESUME : OCCUPATION_SOUND_TYPE_START);
    if (bite()) {
        /* survived choking, finish off food that's nearly done;
           need this to handle cockatrice eggs, fortune cookies, etc */
        if (++context.victual.usedtime >= context.victual.reqtime) {
            /* don't want done_eating() to issue nomovemsg if it
               is due to vomit() called by bite() */
            save_nomovemsg = nomovemsg;
            if (!old_nomovemsg)
                nomovemsg = 0;
            done_eating(FALSE);
            if (!old_nomovemsg)
                nomovemsg = save_nomovemsg;
        }
        return;
    }

    if (++context.victual.usedtime >= context.victual.reqtime) {
        /* print "finish eating" message if they just resumed -dlc */
        done_eating(context.victual.reqtime > 1 ? TRUE : FALSE);
        return;
    }

    Sprintf(msgbuf, "eating %s", food_xname(otmp, TRUE));
    set_occupation(eatfood, msgbuf, ATR_NONE, CLR_MSG_ATTENTION, objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, MAX_OCCUPATION_SOUND_TYPES, 0);
}

/*
 * called on "first bite" of (non-corpse) food.
 * used for non-rotten non-tin non-corpse food
 */
static void
food_pre_effect(struct obj *otmp)
{
    switch (otmp->otyp) {
    case FOOD_RATION:
        if (u.uhunger <= 200)
            pline(Hallucination ? "Oh wow, like, superior, man!"
                                : "That food really hit the spot!");
        else if (u.uhunger <= 700)
            pline("That satiated your %s!", body_part(STOMACH));
        break;
    case CLUMP_OF_BAT_GUANO:
        pline(Hallucination ? "Oh wow, like, what a guano that was!"
            : "That guano tasted just terrible!");
        break;
    case TRIPE_RATION:
        if (maybe_polyd(is_gnoll(youmonst.data), Race_if(PM_GNOLL)))    {
            if (u.uhunger <= 200)
                pline(Hallucination ? "Woof! Like best tripe I ever had!"
                    : "That tripe really hit the spot!");
            else if (u.uhunger <= 700)
                pline("That satiated your %s!", body_part(STOMACH));
        }
        else if (carnivorous(youmonst.data) && !humanoid(youmonst.data))
            pline("That tripe ration was surprisingly good!");
        else if (maybe_polyd(is_orc(youmonst.data), Race_if(PM_ORC)))
            pline(Hallucination ? "Tastes great!  Less filling!"
                                : "Mmm, tripe... not bad!");
        else {
            pline("Yak - dog food!");
            more_experienced(1, 0);
            newexplevel();
            /* not cannibalism, but we use similar criteria
               for deciding whether to be sickened by this meal */
            if (rn2(2) && !CANNIBAL_ALLOWED())
                make_vomiting((int64_t) rn1(context.victual.reqtime, 14), FALSE);
        }
        break;
    case ELVEN_WAYBREAD:
        if (maybe_polyd(is_orc(youmonst.data), Race_if(PM_ORC))) {
            pline("%s", "!#?&* elf kibble!");
            break;
        } else if (maybe_polyd(is_elf(youmonst.data), Race_if(PM_ELF))) {
            pline("A little goes a long way.");
            break;
        }
        goto give_feedback;
    case MEATBALL:
    case MEAT_STICK:
    case HUGE_CHUNK_OF_MEAT:
    case MEAT_RING:
        goto give_feedback;
    case CLOVE_OF_GARLIC:
        if (is_undead(youmonst.data)) {
            make_vomiting((int64_t) rn1(context.victual.reqtime, 5), FALSE);
            break;
        }
        /*FALLTHRU*/
    default:
        if (otmp->otyp == SLIME_MOLD && !is_obj_cursed(otmp)
            && otmp->special_quality == context.current_fruit) {
            pline("My, that was a %s %s!",
                  Hallucination ? "primo" : "yummy",
                  singular(otmp, xname));
        } else if (otmp->otyp == APPLE && is_obj_cursed(otmp) && !Sleep_resistance) {
            ; /* skip core joke; feedback deferred til food_after_effect() */

#if defined(MAC) || defined(MACOSX)
        /* KMH -- Why should Unix have all the fun?
           We check MACOSX before UNIX to get the Apple-specific apple
           message; the '#if UNIX' code will still kick in for pear. */
        } else if (otmp->otyp == APPLE) {
            pline("Delicious!  Must be a Macintosh!");
#endif

#ifdef UNIX
        } else if (otmp->otyp == APPLE || otmp->otyp == PEAR) {
            if (!Hallucination) {
                pline("Core dumped.");
            } else {
                /* This is based on an old Usenet joke, a fake a.out manual
                 * page
                 */
                int x = rnd(100);

                pline("%s -- core dumped.",
                      (x <= 75)
                         ? "Segmentation fault"
                         : (x <= 99)
                            ? "Bus error"
                            : "Yo' mama");
            }
#endif
        } else if (otmp->otyp == EGG && stale_egg(otmp)) {
            pline("Ugh.  Rotten egg."); /* perhaps others like it */
            /* increasing existing nausea means that it will take longer
               before eventual vomit, but also means that constitution
               will be abused more times before illness completes */
            make_vomiting((Vomiting & TIMEOUT) + (int64_t) d(10, 4), TRUE);
        } else {
        give_feedback:
            pline("This %s is %s", singular(otmp, xname),
                  is_obj_cursed(otmp)
                     ? (Hallucination ? "grody!" : "terrible!")
                     : (otmp->otyp == CRAM_RATION
                        || otmp->otyp == K_RATION
                        || otmp->otyp == C_RATION)
                        ? "bland."
                        : Hallucination ? "gnarly!" : "delicious!");
        }
        break; /* default */
    } /* switch */
}

/* increment a combat intrinsic with limits on its growth */
static int
bounded_increase(int old, int inc, int typ)
{
    int absold, absinc, sgnold, sgninc;

    /* don't include any amount coming from worn rings (caller handles
       'protection' differently) */
    if (uright && uright->otyp == typ && typ != RIN_PROTECTION)
        old -= uright->enchantment;
    if (uleft && uleft->otyp == typ && typ != RIN_PROTECTION)
        old -= uleft->enchantment;
    absold = abs(old), absinc = abs(inc);
    sgnold = sgn(old), sgninc = sgn(inc);

    if (absinc == 0 || sgnold != sgninc || absold + absinc < 10) {
        ; /* use inc as-is */
    } else if (absold + absinc < 20) {
        absinc = rnd(absinc); /* 1..n */
        if (absold + absinc < 10)
            absinc = 10 - absold;
        inc = sgninc * absinc;
    } else if (absold + absinc < 40) {
        absinc = rn2(absinc) ? 1 : 0;
        if (absold + absinc < 20)
            absinc = rnd(20 - absold);
        inc = sgninc * absinc;
    } else {
        inc = 0; /* no further increase allowed via this method */
    }
    /* put amount from worn rings back */
    if (uright && uright->otyp == typ && typ != RIN_PROTECTION)
        old += uright->enchantment;
    if (uleft && uleft->otyp == typ && typ != RIN_PROTECTION)
        old += uleft->enchantment;
    return old + inc;
}

static void
accessory_has_effect(struct obj *otmp)
{
    pline_ex(ATR_NONE, CLR_MSG_MYSTICAL, "Magic spreads through your body as you digest the %s.",
          (otmp->oclass == RING_CLASS) ? "ring" : (otmp->oclass == AMULET_CLASS) ? "amulet" : cxname(otmp));
}

static void
eataccessory(struct obj *otmp)
{
    int typ = otmp->otyp;
    int usedprop = objects[typ].oc_oprop;
    int64_t oldprop;

    if (objects[typ].oc_oprop2 && objects[typ].oc_oprop3 && rn2(3))
        usedprop = rn2(2) ? objects[typ].oc_oprop2 : objects[typ].oc_oprop3;
    else if (objects[typ].oc_oprop2 && rn2(2))
        usedprop = objects[typ].oc_oprop2;

    /* Note: rings are not so common that this is unbalancing. */
    /* (How often do you even _find_ 3 rings of polymorph in a game?) */

    oldprop = u.uprops[usedprop].intrinsic;
    if (otmp == uleft || otmp == uright) 
    {
        Ring_gone(otmp);
        if (u.uhp <= 0)
            return; /* died from sink fall */
    }
    set_obj_known(otmp, 1);
    set_obj_dknown(otmp, 1); /* by taste */
    if (!rn2(otmp->oclass == RING_CLASS ? 3 : 5)) 
    {
        switch (otmp->otyp) 
        {
        default:
            if (!usedprop)
                break; /* should never happen */

            if (!(u.uprops[usedprop].intrinsic & FROM_ACQUIRED))
                accessory_has_effect(otmp);

            boolean was_seeing_invisible = Can_see_invisible;
            boolean was_invisible = Invis;

            u.uprops[usedprop].intrinsic |= FROM_ACQUIRED;

            switch (usedprop) 
            {
            case TRUE_SEEING:
            case SEE_INVISIBLE:
                set_mimic_blocking();
                see_monsters();
                if (Invis && !was_seeing_invisible && Can_see_invisible && !Blind) 
                {
                    newsym(u.ux, u.uy);
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Suddenly you can see yourself.");
                    makeknown(typ);
                }
                check_seen_bosses();
                if (typ != RIN_SUPREME_POWER)
                    break;

                /* FALLTHRU */
            case INVISIBILITY:
                if (!was_invisible && Invis && !Can_see_invisible && !Blind) 
                {
                    newsym(u.ux, u.uy);
                    Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "body takes on a %s transparency...",
                         Hallucination ? "normal" : "strange");
                    makeknown(typ);
                }
                break;
            case PROT_FROM_SHAPE_CHANGERS:
                rescham();
                break;
            case LEVITATION:
                /* undo the `.intrinsic |= FROM_ACQUIRED' done above */
                u.uprops[LEVITATION].intrinsic = oldprop;
                if (!Levitating) 
                {
                    float_up();
                    incr_itimeout(&HLevitation, d(10, 20));
                    makeknown(typ);
                    refresh_u_tile_gui_info(TRUE);
                }
                break;
            } /* inner switch */
            break; /* default case of outer switch */
        case RIN_GAIN_STRENGTH:
            accessory_has_effect(otmp);
            if (adjattrib(A_STR, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_GAIN_DEXTERITY:
            accessory_has_effect(otmp);
            if (adjattrib(A_DEX, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_GAIN_CONSTITUTION:
            accessory_has_effect(otmp);
            if (adjattrib(A_CON, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_GAIN_INTELLIGENCE:
            accessory_has_effect(otmp);
            if (adjattrib(A_INT, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_GAIN_WISDOM:
            accessory_has_effect(otmp);
            if (adjattrib(A_WIS, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_ADORNMENT:
            accessory_has_effect(otmp);
            if (adjattrib(A_CHA, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_POWER:
            accessory_has_effect(otmp);
            if (adjattrib(A_STR, otmp->enchantment, -1) || adjattrib(A_DEX, otmp->enchantment, -1)
                || adjattrib(A_CON, otmp->enchantment, -1) || adjattrib(A_INT, otmp->enchantment, -1)
                || adjattrib(A_WIS, otmp->enchantment, -1) || adjattrib(A_CHA, otmp->enchantment, -1))
            {
                play_sfx_sound(otmp->enchantment >= 0 ? SFX_GAIN_ABILITY : SFX_LOSE_ABILITY);
                makeknown(typ);
            }
            break;
        case RIN_INCREASE_ACCURACY:
            accessory_has_effect(otmp);
            u.ubasehitinc = (schar) bounded_increase((int) u.ubasehitinc, otmp->enchantment,
                                                 RIN_INCREASE_ACCURACY);
            break;
        case RIN_INCREASE_DAMAGE:
            accessory_has_effect(otmp);
            u.ubasedaminc = (schar) bounded_increase((int) u.ubasedaminc, otmp->enchantment,
                                                 RIN_INCREASE_DAMAGE);
            break;
        case RIN_PROTECTION:
            accessory_has_effect(otmp);
            HMagical_protection |= FROM_ACQUIRED;
            u.ubaseacbonus = (schar)bounded_increase((int)u.ubaseacbonus, otmp->enchantment,
                RIN_PROTECTION);
            //u.ublessed = bounded_increase(u.ublessed, otmp->enchantment,
            //                              RIN_PROTECTION);
            find_ac();
            context.botl = 1;
            break;
        case RIN_FORTITUDE:
        case PERIAPT_OF_VITALITY:
            u.ubasehpmax += d(1, 4);
            updatemaxhp();
            break;
        case RIN_THE_SERPENT_GOD:
        case RIN_WIZARDRY:
        case AMULET_OF_MANA:
        case DEMON_BLOOD_TALISMAN:
            u.ubaseenmax += d(1, 4);
            updatemaxen();
            break;
        case RIN_FREE_ACTION:
            /* Give sleep resistance instead */
            if (!(HSleep_resistance & FROM_ACQUIRED))
                accessory_has_effect(otmp);
            if (!Sleep_resistance)
                You_feel_ex(ATR_NONE, CLR_MSG_POSITIVE, "wide awake.");
            HSleep_resistance |= FROM_ACQUIRED;
            break;
        case BELT_OF_CHANGE:
        case AMULET_OF_CHANGE:
            accessory_has_effect(otmp);
            makeknown(typ);
            change_sex();
            You_ex(ATR_NONE, CLR_MSG_WARNING, "are suddenly very %s!",
                flags.female ? "feminine" : "masculine");
            newsym(u.ux, u.uy);
            context.botl = 1;
            break;
        case AMULET_OF_UNCHANGING:
            /* un-change: it's a pun */
            if (!Unchanging && Upolyd) 
            {
                accessory_has_effect(otmp);
                makeknown(typ);
                rehumanize();
            }
            break;
        case AMULET_OF_STRANGULATION: /* bad idea! */
            /* no message--this gives no permanent effect */
            choke(otmp);
            break;
        case AMULET_OF_RESTFUL_SLEEP: 
        { /* another bad idea! */
            //int64_t newnap = (int64_t) rnd(100), oldnap = (HSleepy & TIMEOUT);

            if (!(HSleepy & FROM_ACQUIRED))
                accessory_has_effect(otmp);
            HSleepy |= FROM_ACQUIRED;
            /* might also be wearing one; use shorter of two timeouts */
            //if (newnap < oldnap || oldnap == 0L)
            //    HSleepy = (HSleepy & ~TIMEOUT) | newnap;
            break;
        }
        case RIN_SUSTAIN_ABILITY:
        case AMULET_OF_LIFE_SAVING:
        case AMULET_OF_REFLECTION: /* nice try */
            /* can't eat Amulet of Yendor or fakes,
             * and no oc_prop even if you could -3.
             */
            break;
        }
    }
}

static boolean
eat_statue(struct obj *obj)
{
    if (pre_break_statue(obj))
    {
        debugprint("eat_statue: %d", obj->otyp);
        if (carried(obj))
            useup(obj);
        else
            useupf(obj, 1L);
        return TRUE;
    }
    else
        return FALSE;

}

/* called after eating non-food */
static void
eatspecial(void)
{
    struct obj *otmp = context.victual.piece;

    /* lesshungry wants an occupation to handle choke messages correctly */
    play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
    set_occupation(eatfood, "eating non-food", ATR_NONE, CLR_MSG_ATTENTION, 0, 0, 0, 0);
    lesshungry(context.victual.nmod);
    display_nutrition_floating_text(u.ux, u.uy, context.victual.nmod);
    occupation = 0;
    context.victual.piece = (struct obj *) 0;
    context.victual.o_id = 0;
    context.victual.eating = 0;
    context.victual.total_nutrition = 0;
    debugprint("eatspecial: %d", otmp->otyp);
    if (otmp->oclass == COIN_CLASS) {
        if (carried(otmp))
            useupall(otmp);
        else
            useupf(otmp, otmp->quan);
        vault_gd_watching(GD_EATGOLD);
        return;
    }
    if (otmp->material == MAT_PAPER) {
#ifdef MAIL
        if (otmp->otyp == SCR_MAIL)
            /* no nutrition */
            pline("This junk mail is less than satisfying.");
        else
#endif
        if (otmp->otyp == SCR_SCARE_MONSTER)
            /* to eat scroll, hero is currently polymorphed into a monster */
            pline("Yuck%c", is_obj_blessed(otmp) ? '!' : '.');
        else if (otmp->oclass == SCROLL_CLASS
                 /* check description after checking for specific scrolls */
                 && !strcmpi(OBJ_DESCR(objects[otmp->otyp]), "YUM YUM"))
            pline("Yum%c", is_obj_blessed(otmp) ? '!' : '.');
        else
            pline("Needs salt...");
    }
    if (otmp->oclass == POTION_CLASS) {
        otmp->quan++; /* dopotion() does a useup() */
        (void) dopotion(otmp);
    } else if (otmp->oclass == RING_CLASS || otmp->oclass == AMULET_CLASS || otmp->oclass == MISCELLANEOUS_CLASS) {
        eataccessory(otmp);
    } else if (otmp->otyp == LEASH && otmp->leashmon) {
        o_unleash(otmp);
    }

    /* KMH -- idea by "Tommy the Terrorist" */
    if (is_trident(otmp) && !is_obj_cursed(otmp)) {
        /* sugarless chewing gum which used to be heavily advertised on TV */
        pline(Hallucination ? "Four out of five dentists agree."
                            : "That was pure chewing satisfaction!");
        exercise(A_WIS, TRUE);
    }
    if (otmp->otyp == FLINT && !is_obj_cursed(otmp)) {
        /* chewable vitamin for kids based on "The Flintstones" TV cartoon */
        pline("Yabba-dabba delicious!");
        exercise(A_CON, TRUE);
    }

    if (otmp == uwep && otmp->quan == 1L)
        uwepgone();
    if (otmp == uarms && otmp->quan == 1L)
        uwep2gone();
    if (otmp == uquiver && otmp->quan == 1L)
        uqwepgone();
    if (otmp == uswapwep && otmp->quan == 1L)
        uswapwepgone();
    if (otmp == uswapwep2 && otmp->quan == 1L)
        uswapwep2gone();

    if (otmp == uball)
        unpunish();
    if (otmp == uchain)
        unpunish(); /* but no useup() */
    else if (otmp->otyp == STATUE)
        (void)eat_statue(otmp);
    else if (carried(otmp))
        useup(otmp);
    else
        useupf(otmp, 1L);
}

static const char *
foodword(struct obj *otmp)
{
    if (!otmp)
        return "invalid item";

    static const char food[] = "food";

    if (otmp->oclass == FOOD_CLASS)
        return food;

    if (otmp->oclass == GEM_CLASS && (otmp->material == MAT_GLASS || otmp->material == MAT_CRYSTAL)
        && is_obj_dknown(otmp))
        makeknown(otmp->otyp);
    return material_definitions[otmp->material].foodword;
}

/* called after consuming (non-corpse) food */
static void
food_after_effect(struct obj *otmp)
{
    if (!is_obj_normally_edible(otmp))
        return;

    if (rn2(100) >= objects[otmp->otyp].oc_effect_probability)
        return;

    /* Properties */
    int duration = d(objects[otmp->otyp].oc_spell_dur_dice, objects[otmp->otyp].oc_spell_dur_diesize) + objects[otmp->otyp].oc_spell_dur_plus;
    if (objects[otmp->otyp].oc_edible_effect > 0)
    {
        if (duration > 0)
            temporary_givit((int)objects[otmp->otyp].oc_edible_effect, duration);
        else
            givit((int)objects[otmp->otyp].oc_edible_effect, (struct permonst*)0); // u.uprops[objects[otmp->otyp].oc_oprop].intrinsic |= FROM_ACQUIRED;
    }

    switch (objects[otmp->otyp].oc_edible_effect) 
    {
    case EDIBLEFX_CURE_LYCANTHROPY:
        if (u.ulycn >= LOW_PM || is_were(youmonst.data))
        {
            play_sfx_sound(SFX_CURE_DISEASE);
            you_unwere(TRUE);
        }
        break;
    case EDIBLEFX_CURE_BLINDNESS:
        if (!u.uswallow
            || !attacktype_fordmg(u.ustuck->data, AT_ENGL, AD_BLND))
        {
            if (Blinded)
                play_sfx_sound(SFX_CURE_AILMENT);
            make_blinded((int64_t)u.ucreamed, TRUE);
        }
        break;
    case EDIBLEFX_READ_FORTUNE:
        outrumor((struct monst*)0, otmp, bcsign(otmp), BY_COOKIE);
        if (!Blind)
            if (!u.uconduct.literate++)
                livelog_printf(LL_CONDUCT, "%s", "became literate by reading the fortune inside a cookie");
        break;
    case EDIBLEFX_ROYAL_JELLY:
        /* This stuff seems to be VERY healthy! */
        gainstr(otmp, 1, TRUE);
        if (Upolyd) {
            u.mh += is_obj_cursed(otmp) ? -rnd(20) : rnd(20);
            if (u.mh > u.mhmax) {
                if (!rn2(17))
                    u.basemhmax++;
                updatemaxhp();
                u.mh = u.mhmax;
            } else if (u.mh <= 0) {
                rehumanize();
            }
        } else {
            u.uhp += is_obj_cursed(otmp) ? -rnd(20) : rnd(20);
            if (u.uhp > u.uhpmax) {
                if (!rn2(17))
                    u.ubasehpmax++;
                updatemaxhp();
                u.uhp = u.uhpmax;
            } else if (u.uhp <= 0) {
                killer.format = KILLED_BY_AN;
                Strcpy(killer.name, "rotten lump of royal jelly");
                done(POISONING);
            }
        }
        if (!is_obj_cursed(otmp))
            heal_legs(0);
        break;
    case EDIBLEFX_GAIN_STRENGTH:
        if (otmp->otyp == HANDFUL_OF_SPINACH_LEAVES)
            pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "That made you feel like %s!",
                Hallucination ? "Swee'pea"
                : !Fixed_abil ? "Popeye"
                : (flags.female ? "Olive Oyl" : "Bluto"));

        gainstr(otmp, 1, TRUE);
        break;
    case EDIBLEFX_GAIN_DEXTERITY:
        if(adjattrib(A_DEX, (otmp && is_obj_cursed(otmp)) ? -1 : (otmp && is_obj_blessed(otmp)) ? rnd(2) : 1,
            TRUE ? -1 : 1))
            play_sfx_sound(SFX_GAIN_ABILITY);
        break;
    case EDIBLEFX_GAIN_CONSTITUTION:
        if(adjattrib(A_CON, (otmp && is_obj_cursed(otmp)) ? -1 : (otmp && is_obj_blessed(otmp)) ? rnd(2) : 1,
            TRUE ? -1 : 1))
            play_sfx_sound(SFX_GAIN_ABILITY);
        break;
    case EDIBLEFX_GAIN_INTELLIGENCE:
        if(adjattrib(A_INT, (otmp && is_obj_cursed(otmp)) ? -1 : (otmp && is_obj_blessed(otmp)) ? rnd(2) : 1,
            TRUE ? -1 : 1))
            play_sfx_sound(SFX_GAIN_ABILITY);
        break;
    case EDIBLEFX_GAIN_WISDOM:
        if(adjattrib(A_WIS, (otmp && is_obj_cursed(otmp)) ? -1 : (otmp && is_obj_blessed(otmp)) ? rnd(2) : 1,
            TRUE ? -1 : 1))
            play_sfx_sound(SFX_GAIN_ABILITY);
        break;
    case EDIBLEFX_GAIN_CHARISMA:
        if(adjattrib(A_CHA, (otmp && is_obj_cursed(otmp)) ? -1 : (otmp && is_obj_blessed(otmp)) ? rnd(2) : 1,
            TRUE ? -1 : 1))
            play_sfx_sound(SFX_GAIN_ABILITY);
        break;
    case EDIBLEFX_RESTORE_ABILITY:
    {
        int otyp = POT_RESTORE_ABILITY;
        struct obj* pseudo = mksobj(otyp, FALSE, FALSE, FALSE);
        set_obj_blessed(pseudo, is_obj_blessed(otmp));
        set_obj_cursed(pseudo, is_obj_cursed(otmp));
        pseudo->quan = 20L; /* do not let useup get it */
        (void)peffects(pseudo);
        debugprint("food_after_effect: %d", pseudo->otyp);
        obfree(pseudo, (struct obj*)0);
        break;
    }
    case EDIBLEFX_GAIN_LEVEL:
    {
        int otyp = is_obj_cursed(otmp) ? POT_POISON : POT_GAIN_LEVEL;
        struct obj* pseudo = mksobj(otyp, FALSE, FALSE, FALSE);
        set_obj_blessed(pseudo, is_obj_blessed(otmp));
        set_obj_cursed(pseudo, FALSE);
        pseudo->quan = 20L; /* do not let useup get it */
        (void)peffects(pseudo);
        debugprint("food_after_effect2: %d", pseudo->otyp);
        obfree(pseudo, (struct obj*)0);
        break;
    }
    case EDIBLEFX_EGG:
        if (otmp->corpsenm >= LOW_PM && flesh_petrifies(&mons[otmp->corpsenm])) {
            if (!Stone_resistance
                && !(poly_when_stoned(youmonst.data)
                     && polymon(PM_STONE_GOLEM))) {
                if (!Stoned) {
                    Sprintf(killer.name, "%s egg",
                            corpse_monster_name(otmp));
                    make_stoned(5L, (char *) 0, KILLED_BY_AN, killer.name, HINT_KILLED_ATE_COCKATRICE_CORPSE);
                }
            }
            /* note: no "tastes like chicken" message for eggs */
        }
        break;
    case EDIBLEFX_CURE_SICKNESS:
    {
        boolean cured = FALSE;
        if (Sick && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_sick(0L, (char*)0, TRUE, 0);
        }
        if (FoodPoisoned && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_food_poisoned(0L, (char*)0, TRUE, 0);
        }
        if (MummyRot && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_mummy_rotted(0L, (char*)0, TRUE, 0);
        }
        if (Vomiting && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_vomiting(0L, TRUE);
        }
        if (Slimed && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_slimed(0L, "The slime disappears!", 0, (char*)0, 0);
        }
        if (cured)
            play_sfx_sound(SFX_CURE_DISEASE);
        break;
    }
    case EDIBLEFX_APPLE:
        if (is_obj_cursed(otmp) && !Sleep_resistance) {
            /* Snow White; 'poisoned' applies to [a subset of] weapons,
               not food, so we substitute cursed; fortunately our hero
               won't have to wait for a prince to be rescued/revived */
            if (Race_if(PM_DWARF) && Hallucination)
                verbalize_ex(ATR_NONE, CLR_MSG_HALLUCINATED, "Heigh-ho, ho-hum, I think I'll skip work today.");
            else if (Deaf || !flags.acoustics)
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "fall asleep.");
            else
            {
                play_sfx_sound(SFX_SINISTER_LAUGHTER);
                You_hear_ex(ATR_NONE, CLR_MSG_NEGATIVE, "sinister laughter as you fall asleep...");
            }

            if(!Sleeping)
                play_sfx_sound(SFX_ACQUIRE_SLEEP);
            fall_asleep(-rn1(6, 15), TRUE);
        }
        break;
    case EDIBLEFX_CURE_PETRIFICATION:
        if (!is_obj_cursed(otmp))
        {
            if (Stoned)
                fix_petrification();
            else
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "a bit more limber than before.");

            /* Grants temporary stoning resistance */
            incr_itimeout(&HStone_resistance, 13);
            refresh_u_tile_gui_info(TRUE);
        }
        else
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Ulch! That %s had a nasty slimy texture.", cxname(otmp));
        break;
    case EDIBLEFX_CURE_TELEPORTITIS:
        if (!is_obj_cursed(otmp))
        {
            if (HTeleportation)
            {
                play_sfx_sound(SFX_CURE_AILMENT);
                HTeleportation = 0;
                You_feel_ex(ATR_NONE, CLR_MSG_SUCCESS, "more composed than before.");
            }
            else
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "a bit more composed than before.");

            refresh_u_tile_gui_info(TRUE);
        }
        else
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Ulch! That %s had a nasty rubbery texture.", cxname(otmp));
        break;
    case EDIBLEFX_CURE_HALLUCINATION:
    {
        boolean cured = FALSE;
        if (Hallucination && !is_obj_cursed(otmp))
        {
            cured = TRUE;
            make_hallucinated(0L, TRUE, 0);
        }
        if (cured)
            play_sfx_sound(SFX_CURE_DISEASE);
        break;
    }
    }
    return;
}

#if 0
/* intended for eating a spellbook while polymorphed, but not used;
   "leather" applied to appearance, not composition, and has been
   changed to "leathery" to reflect that */
static boolean leather_cover(struct obj *);

static boolean
leather_cover(struct obj *otmp)
{
    const char *odesc = OBJ_DESCR(objects[otmp->otyp]);

    if (odesc && (otmp->oclass == SPBOOK_CLASS)) {
        if (!strcmp(odesc, "leather"))
            return TRUE;
    }
    return FALSE;
}
#endif

int64_t
get_rotted_status(struct obj *obj)
{
    if (!obj || !is_obj_rotting_corpse(obj) || obj->corpsenm < LOW_PM || obj->corpsenm >= NUM_MONSTERS)
        return 0;

    int64_t rotted = 0L;
    int mnum = obj->corpsenm;
    if (!nonrotting_corpse(mnum))
    {
        int64_t age = peek_at_iced_corpse_age(obj);

        /* worst case rather than random
            in this calculation to force prompt */
        rotted = (monstermoves - age) / (CORPSE_ROTTING_SPEED + 0 /* was rn2(CORPSE_ROTTING_SPEED_VARIATION) */);
        if (is_obj_cursed(obj))
            rotted += 2L;
        else if (is_obj_blessed(obj))
            rotted -= 2L;
    }

    return max(0, rotted);
}
/*
 * return 0 if the food was not dangerous.
 * return 1 if the food was dangerous and you chose to stop.
 * return 2 if the food was dangerous and you chose to eat it anyway.
 */
static int
edibility_prompts(struct obj *otmp)
{
    /* Blessed food detection grants hero a one-use
     * ability to detect food that is unfit for consumption
     * or dangerous and avoid it.
     */
    char buf[BUFSZ], foodsmell[BUFSZ],
         it_or_they[QBUFSZ], eat_it_anyway[QBUFSZ];
    boolean cadaver = is_obj_rotting_corpse(otmp), // (otmp->otyp == CORPSE || is_obj_globby(otmp)),
            stoneorslime = FALSE;
    int material = otmp->material, mnum = otmp->corpsenm;
    int64_t rotted = 0L;

    Strcpy(foodsmell, Tobjnam(otmp, "smell"));
    Strcpy(it_or_they, (otmp->quan == 1L) ? "it" : "they");
    Sprintf(eat_it_anyway, "Eat %s anyway?",
            (otmp->quan == 1L) ? "it" : "one");

    if (cadaver || otmp->otyp == EGG || otmp->otyp == TIN)
    {
        /* These checks must match those in eatcorpse() */
        stoneorslime = (mnum >= LOW_PM && flesh_petrifies(&mons[mnum]) && !Stone_resistance
                        && !poly_when_stoned(youmonst.data));

        if (mnum == PM_GREEN_SLIME || otmp->otyp == GLOB_OF_GREEN_SLIME)
            stoneorslime = (!Unchanging && !Slime_resistance && !slimeproof(youmonst.data));

        if (cadaver && mnum >= LOW_PM && !nonrotting_corpse(mnum))
        {
            rotted = get_rotted_status(otmp);
            set_obj_rotknown(otmp, 1);
            //int64_t age = peek_at_iced_corpse_age(otmp);

            ///* worst case rather than random
            //   in this calculation to force prompt */
            //rotted = (monstermoves - age) / (CORPSE_ROTTING_SPEED + 0 /* was rn2(CORPSE_ROTTING_SPEED_VARIATION) */);
            //if (is_obj_cursed(otmp))
            //    rotted += 2L;
            //else if (is_obj_blessed(otmp))
            //    rotted -= 2L;
        }
    }

    /*
     * These problems with food should be checked in
     * order from most detrimental to least detrimental.
     */
    if (is_obj_normally_edible(otmp))
    {
        if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_TAINTED || (cadaver && mnum != PM_ACID_BLOB && rotted > 5L && !Sick_resistance))
        {
            /* Tainted meat */
            Sprintf(buf, "%s like %s could be tainted!  %s", foodsmell, it_or_they,
                eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_HALLUCINATING || objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_SICKENING
            || stoneorslime || (cadaver && mnum >= LOW_PM && (has_sickening_corpse(&mons[mnum]) || has_mummy_rotted_corpse(&mons[mnum])) && !Sick_resistance))
        {
            Sprintf(buf, "%s like %s could be something very dangerous!  %s",
                foodsmell, it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (cadaver && mnum >= LOW_PM && is_were(&mons[mnum]) && !Lycanthropy_resistance)
        {
            /* lycanthropy */
            Sprintf(buf, "%s like %s could be infected with lycanthropy!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (cadaver && mnum >= LOW_PM && has_polymorphing_corpse(&mons[mnum])
            && !Unchanging && !Polymorph_resistance && !Protection_from_shape_changers)
        {
            /* polymorphing */
            Sprintf(buf, "%s like %s could cause polymorph!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (cadaver && mnum >= LOW_PM && is_mimic(&mons[mnum])
            && !Unchanging && !Polymorph_resistance && !Protection_from_shape_changers)
        {
            /* mimicking */
            Sprintf(buf, "%s like %s could cause mimicking!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (cadaver && mnum >= LOW_PM && has_hallucinating_corpse(&mons[mnum]) && !Halluc_resistance)
        {
            /* hallucinating */
            Sprintf(buf, "%s like %s could cause hallucination!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_ROTTEN || otmp->orotten || (cadaver && rotted > 3L)) {
            /* Rotten */
            Sprintf(buf, "%s like %s could be rotten! %s", foodsmell, it_or_they,
                eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_POISONOUS || objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_DEADLY_POISONOUS
            || (cadaver && mnum >= LOW_PM && has_poisonous_corpse(&mons[mnum]) && !Poison_resistance))
        {
            /* poisonous */
            Sprintf(buf, "%s like %s might be poisonous!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if ((cadaver && mnum >= LOW_PM && has_stunning_corpse(&mons[mnum]) && !Stun_resistance))
        {
            /* stunning */
            Sprintf(buf, "%s like %s might make you stunned!  %s", foodsmell,
                it_or_they, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if (otmp->otyp == APPLE && is_obj_cursed(otmp) && !Sleep_resistance)
        {
            /* causes sleep, for long enough to be dangerous */
            Sprintf(buf, "%s like %s might have been poisoned.  %s", foodsmell,
                it_or_they, eat_it_anyway);
            return (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n') ? 1 : 2;
        }

        if (cadaver && mnum >= LOW_PM && !vegetarian(&mons[mnum]) && !u.uconduct.unvegetarian
            && Role_if(PM_MONK))
        {
            Sprintf(buf, "%s unhealthy.  %s", foodsmell, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }

        if ((objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_ACIDIC
            || (cadaver && mnum >= LOW_PM && has_acidic_corpse(&mons[mnum])))
            && !Acid_immunity && !(Improved_acid_resistance && (Upolyd ? u.mh : u.uhp) >= 5) && !(Acid_resistance && (Upolyd ? u.mh : u.uhp) >= 10))
        {
            Sprintf(buf, "%s rather acidic.  %s", foodsmell, eat_it_anyway);
            if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
                return 1;
            else
                return 2;
        }
    }

    if (Upolyd && rust_causing_and_ironvorous(youmonst.data) && is_metallic(otmp)
        && is_obj_oerodeproof(otmp)) 
    {
        Sprintf(buf, "%s disgusting to you right now.  %s", foodsmell,
                eat_it_anyway);
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
            return 1;
        else
            return 2;
    }

    /*
     * Breaks conduct, but otherwise safe.
     */
    if (!u.uconduct.unvegan && !maybe_polyd(is_gnoll(youmonst.data), Race_if(PM_GNOLL))
        && ((material == MAT_LEATHER || material == MAT_BONE
             || material == MAT_DRAGON_HIDE || material == MAT_WAX)
             || (cadaver && mnum >= LOW_PM && !vegan(&mons[mnum]))))
    {
        Sprintf(buf, "%s foul and unfamiliar to you.  %s", foodsmell,
                eat_it_anyway);
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
            return 1;
        else
            return 2;
    }

    if (!u.uconduct.unvegetarian && !maybe_polyd(is_gnoll(youmonst.data), Race_if(PM_GNOLL))
        && ((material == MAT_LEATHER || material == MAT_BONE
             || material == MAT_DRAGON_HIDE)
             || (cadaver && mnum >= LOW_PM && !vegetarian(&mons[mnum]))))
    {
        Sprintf(buf, "%s unfamiliar to you.  %s", foodsmell, eat_it_anyway);
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
            return 1;
        else
            return 2;
    }

    if (cadaver && mnum != PM_ACID_BLOB && rotted > 5L && Sick_resistance) 
    {
        /* Tainted meat with Sick_resistance */
        Sprintf(buf, "%s like %s could be tainted!  %s",
                foodsmell, it_or_they, eat_it_anyway);
        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, (const char*)0, buf, ynchars, 'n', yndescs, (const char*)0) == 'n')
            return 1;
        else
            return 2;
    }

    return 0;
}

int
magic_nutrition(struct obj *otmp)
{
    if (!otmp)
        return 0;

    int basenutrit = 0;
    if (otmp->material == MAT_FORCEFIELD)
    {
        if (otmp->oclass == ARMOR_CLASS)
        {
            basenutrit += 25 * (int)objects[otmp->otyp].oc_armor_class;
            basenutrit += 25 * (int)objects[otmp->otyp].oc_magic_cancellation;
        }
        else
            basenutrit += 50;
    }
    basenutrit += 25 * abs(otmp->enchantment);
    basenutrit += 25 * otmp->charges;
    if (otmp->elemental_enchantment > 0)
    {
        basenutrit += 100 * (int)otmp->elemental_enchantment;
    }
    if (otmp->mythic_prefix > 0)
        basenutrit += 250;
    if (otmp->mythic_suffix > 0)
        basenutrit += 250;
    return basenutrit;
}

boolean
is_obj_vegan_food(struct obj *otmp)
{
    if (!otmp)
        return TRUE;

    if (otmp->otyp == CORPSE && otmp->corpsenm >= LOW_PM)
        return vegan(&mons[otmp->corpsenm]);

    if (otmp->otyp == TIN && otmp->corpsenm >= LOW_PM)
        return vegan(&mons[otmp->corpsenm]);

    switch (otmp->material)
    {
    case MAT_ORGANIC:
    case MAT_FLESH:
    case MAT_WAX:
        return FALSE;
    default:
        if (otmp->otyp == PANCAKE || otmp->otyp == FORTUNE_COOKIE /*eggs*/
            || otmp->otyp == CREAM_PIE || otmp->otyp == CANDY_BAR /*milk*/
            || otmp->otyp == LUMP_OF_ROYAL_JELLY)
        {
            return FALSE;
        }
        break;
    }

    return TRUE;
}

int
check_vegan_food(struct obj *otmp)
{
    if (!u.uconduct.unvegan && ParanoidVegan && !is_obj_vegan_food(otmp))
    {
        if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Non-Vegan Food", 
            "You are about to start eating non-vegan food. Continue?") == 'n')
            return 1;
    }
    return 0;
}

/* 'e' command */
int
doeat(void)
{
    struct obj *otmp;
    int basenutrit; /* nutrition of full item */
    boolean dont_start = FALSE, nodelicious = FALSE;
    boolean hadhallucination = !!Hallucination;
    int ll_conduct = 0; /* livelog hardest conduct food>vegn>vegt */

    if (Strangled) 
    {
        play_sfx_sound(SFX_GENERAL_CURRENTLY_UNABLE_TO_DO);
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "If you can't breathe air, how can you consume solids?");
        return 0;
    }

    if (getobj_autoselect_obj)
    {
        otmp = getobj_autoselect_obj;
    }
    else
    {
        if (!(otmp = floorfood("eat", 0)))
            return 0;
    }

    if (check_capacity((char *) 0))
        return 0;

    if (u_innate_edibility_appraisal() || Edibility_appraisal)
    {
        int res = edibility_prompts(otmp);

        if (res == 1) 
        {
            return 0;
        }
    } 
    else if (u.uedibility) 
    {
        int res = edibility_prompts(otmp);

        if (res) 
        {
            Your(
               "%s stops tingling and your sense of smell returns to normal.",
                 body_part(NOSE));
            u.uedibility = 0;
            if (res == 1)
                return 0;
        }
    }
    else if (is_obj_rotting_corpse(otmp) && ParanoidCorpse && !is_nonedible_corpse_material(youmonst.data, otmp) && otmp->corpsenm >= LOW_PM)
    {
        /* Paranoid corpse check */
        boolean corpseknown = u_know_corpsenm(otmp->corpsenm);
        boolean corpseknown_or_partly_eaten = corpseknown || otmp->oeaten;
        boolean is_corpse_age_safe_known = (monstermoves - peek_at_iced_corpse_age(otmp)) / CORPSE_ROTTING_SPEED + (is_obj_bknown(otmp) ? (is_obj_blessed(otmp) ? -2L : is_obj_cursed(otmp) ? 2L : 0L) : 2L) <= 3L;
        boolean is_corpse_age_safe_actual = get_rotted_status(otmp) <= 3L;
        boolean death_time_known_ok = (otmp->item_flags & ITEM_FLAGS_DEATH_TIMING_KNOWN) != 0 && is_corpse_age_safe_known;
        boolean death_time_known_not_ok = (otmp->item_flags & ITEM_FLAGS_DEATH_TIMING_KNOWN) != 0 && (is_obj_bknown(otmp) ? !is_corpse_age_safe_known : (monstermoves - otmp->age) / CORPSE_ROTTING_SPEED - 2L > 3L);
        boolean partly_eaten_fresh_ok = otmp->oeaten && is_corpse_age_safe_actual;
        boolean maybe_unfresh = !is_obj_rotknown(otmp) && !nonrotting_corpse(otmp->corpsenm) && !death_time_known_ok && !partly_eaten_fresh_ok;
        boolean known_unfresh = !is_obj_rotknown(otmp) && !nonrotting_corpse(otmp->corpsenm) && death_time_known_not_ok;
        boolean known_rotten = is_obj_rotknown(otmp) && (otmp->orotten || !is_corpse_age_safe_actual);
        boolean known_stunning_corpse = corpseknown && has_stunning_corpse(&mons[otmp->corpsenm]) && !Stun_resistance;
        boolean known_acidic_corpse = corpseknown && has_acidic_corpse(&mons[otmp->corpsenm])
            && !Acid_immunity && !(Improved_acid_resistance && (Upolyd ? u.mh : u.uhp) >= 5) && !(Acid_resistance && (Upolyd ? u.mh : u.uhp) >= 10);
        boolean known_poisonous_corpse = corpseknown && has_poisonous_corpse(&mons[otmp->corpsenm]) && !Poison_resistance;
        boolean known_hallucinating_corpse = corpseknown && has_hallucinating_corpse(&mons[otmp->corpsenm]) && !Halluc_resistance;
        boolean known_sickening_corpse = corpseknown && has_sickening_corpse(&mons[otmp->corpsenm]) && !Sick_resistance;
        boolean known_mummyrotted_corpse = corpseknown && has_mummy_rotted_corpse(&mons[otmp->corpsenm]) && !Sick_resistance;
        boolean known_lycanthropy_corpse = is_were(&mons[otmp->corpsenm]) && !Lycanthropy_resistance;
        boolean known_mimic_corpse = corpseknown && is_mimic(&mons[otmp->corpsenm]) && !Unchanging && !Polymorph_resistance && !Protection_from_shape_changers;
        boolean known_polymorphing_corpse = corpseknown && has_polymorphing_corpse(&mons[otmp->corpsenm]) && !Unchanging && !Polymorph_resistance && !Protection_from_shape_changers;
        boolean known_petrifying_corpse = corpseknown && flesh_petrifies(&mons[otmp->corpsenm]) && !Stone_resistance && !poly_when_stoned(youmonst.data);
        boolean known_sliming_corpse = corpseknown && (otmp->corpsenm == PM_GREEN_SLIME || otmp->otyp == GLOB_OF_GREEN_SLIME) && !Unchanging && !Slime_resistance && !slimeproof(youmonst.data);
        boolean ask_rotten = TRUE;
        char cbuf[BUFSZ], rottext[BUFSZ] = "";
        const char* verb = otense(otmp, "are");
        const char* obj_its = otmp->quan == 1 ? "its" : "their";
        if (!corpseknown)
        {
            if (known_rotten)
                Sprintf(rottext, ", %s rotten, and %s properties are unknown", verb, obj_its);
            else if (known_unfresh)
                Sprintf(rottext, ", %s unfresh, and %s properties are unknown", verb, obj_its);
            else if (maybe_unfresh)
                Sprintf(rottext, " and %s properties and freshness are unknown", obj_its);
            else
                Sprintf(rottext, " and %s properties are unknown", obj_its);
        }
        else
        {
            if (known_rotten)
                Sprintf(rottext, " and %s rotten", verb);
            else if (known_unfresh)
                Sprintf(rottext, " and %s unfresh", verb);
            else if (maybe_unfresh)
                Strcpy(rottext, " and may not be fresh");
        }

        if (known_petrifying_corpse)
        {
            Sprintf(cbuf, "%s %s petrifying%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Petrifying Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_sliming_corpse)
        {
            Sprintf(cbuf, "%s %s sliming%s. Continue?", The(cxname(otmp)), otense(otmp, "cause"), rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Sliming Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_sickening_corpse)
        {
            Sprintf(cbuf, "%s %s infected with terminal illness%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Infected Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_mummyrotted_corpse)
        {
            Sprintf(cbuf, "%s %s infected with mummy rot%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Corpse with Mummy Rot", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_lycanthropy_corpse)
        {
            Sprintf(cbuf, "%s %s infected with lycanthropy%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Corpse with Lycanthropy", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_polymorphing_corpse)
        {
            Sprintf(cbuf, "%s %s polymorph%s. Continue?", The(cxname(otmp)), otense(otmp, "cause"), rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Polymorphing Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_mimic_corpse)
        {
            Sprintf(cbuf, "%s %s mimicking%s. Continue?", The(cxname(otmp)), otense(otmp, "cause"), rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Corpse Causes Mimicking", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_hallucinating_corpse)
        {
            Sprintf(cbuf, "%s %s hallucination%s. Continue?", The(cxname(otmp)), otense(otmp, "cause"), rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Hallucinating Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_poisonous_corpse)
        {
            Sprintf(cbuf, "%s %s poisonous%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Poisonous Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_stunning_corpse)
        {
            Sprintf(cbuf, "%s %s stunning%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Stunning Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }
        else if (known_acidic_corpse)
        {
            Sprintf(cbuf, "%s %s acidic%s. Continue?", The(cxname(otmp)), verb, rottext);
            if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Acidic Corpse", cbuf) == 'n')
                return 0;
            ask_rotten = FALSE;
        }

        if (ask_rotten)
        {
            if (known_rotten)
            {
                *rottext = 0;
                if (!corpseknown)
                    Sprintf(rottext, " and %s properties are unknown", obj_its);
                Sprintf(cbuf, "%s %s rotten%s. Continue?", The(cxname(otmp)), verb, rottext);
                if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Rotten Corpse", cbuf) == 'n')
                    return 0;
            }
            else if (known_unfresh)
            {
                *rottext = 0;
                if (!corpseknown)
                    Sprintf(rottext, " and %s properties are unknown", obj_its);
                Sprintf(cbuf, "%s %s unfresh%s. Continue?", The(cxname(otmp)), verb, rottext);
                if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Unfresh Corpse", cbuf) == 'n')
                    return 0;
            }
            else
            {
                if (!corpseknown_or_partly_eaten || maybe_unfresh)
                {
                    if (!corpseknown_or_partly_eaten && maybe_unfresh)
                    {
                        Sprintf(cbuf, "The freshness and properties of %s are unknown. Continue?", thecxname(otmp));
                        if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Unknown Corpse Qualities", cbuf) == 'n')
                            return 0;
                    }
                    else if (!corpseknown_or_partly_eaten)
                    {
                        Sprintf(cbuf, "The properties of %s are unknown. Continue?", thecxname(otmp));
                        if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Unknown Corpse Qualities", cbuf) == 'n')
                            return 0;
                    }
                    else
                    {
                        Sprintf(cbuf, "The freshness of %s is unknown. Continue?", thecxname(otmp));
                        if (yn_query_ex(ATR_NONE, CLR_MSG_WARNING, "Unknown Corpse Freshness", cbuf) == 'n')
                            return 0;
                    }
                }
            }
        }
    }

    /* We have to make non-foods take 1 move to eat, unless we want to
     * do ridiculous amounts of coding to deal with partly eaten plate
     * mails, players who polymorph back to human in the middle of their
     * metallic meal, etc....
     */
    const char* corpse_reason;
    if (!is_edible(otmp))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "cannot eat that!");
        return 0;
    }
    else if ((corpse_reason = is_nonedible_corpse_material(youmonst.data, otmp)) != 0)
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "cannot eat such a corpse; it is %s!", corpse_reason);
        return 0;
    }
    else if ((otmp->owornmask & (W_ARMOR | W_BLINDFOLD | W_AMUL | W_SADDLE)) != 0)
    {
        /* let them eat rings */
        play_sfx_sound(SFX_GENERAL_CANNOT);
        You_cant_ex(ATR_NONE, CLR_MSG_FAIL, "eat %s you're wearing.", something);
        return 0;
    }
    else if (!(carried(otmp) ? retouch_object(&otmp, FALSE)
                               : touch_artifact(otmp, &youmonst)))
    {
        return 1; /* got blasted so use a turn */
    }

    if (otmp->otyp != TIN) //Tins are treated separately, since you do not know their nutrition before
    {
        if (check_vegan_food(otmp))
            return 0;

        int total_nutrition = (int)obj_nutrition(otmp);
        int nutrition_left = otmp->oeaten ? (int)otmp->oeaten : total_nutrition;
        int reqtime = otmp->otyp == CORPSE ? get_corpse_reqtime(otmp) : is_obj_normally_edible(otmp) && objects[otmp->otyp].oc_delay && total_nutrition > 0 ? rounddiv((int)objects[otmp->otyp].oc_delay * nutrition_left, total_nutrition) : 1;
        int nmod = get_food_nmod(otmp, reqtime);
        boolean chokewarn = u.uhs == SATIATED && can_obj_cause_choking(otmp) 
            && u.uhunger >= NUTRITION_CHOKE_AMOUNT + adjust_nutrition_base_value(min(0, nmod), otmp, &youmonst);
        if (chokewarn)
        {
            char qbuf[QBUFSZ];
            Sprintf(qbuf, "You are feeling very full; eat %s nevertheless?", thecxname(otmp));
            char ans = yn_function_core(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, NO_GLYPH, (const char*)0, qbuf, ynqchars, 'n', ynqdescs, (const char*)0, 0UL);
            if (ans != 'y')
            {
                return 0;
            }
        }
    }

    if (is_metallic(otmp) && rust_causing_and_ironvorous(youmonst.data)
        && is_obj_oerodeproof(otmp))
    {
        set_obj_rknown(otmp, TRUE);
        if (otmp->quan > 1L)
        {
            if (!carried(otmp))
                (void) splitobj(otmp, otmp->quan - 1L);
            else
                otmp = splitobj(otmp, 1L);
        }

        play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);

        pline_ex(ATR_NONE, CLR_MSG_WARNING, "Ulch - that %s was rustproofed!", xname(otmp));
        /* The regurgitated object's rustproofing is gone now */
        set_obj_oerodeproof(otmp, 0);
        if (!Stunned)
            play_sfx_sound(SFX_ACQUIRE_STUN);
        make_stunned((HStun & TIMEOUT) + (int64_t) rn2(10), TRUE);
        /*
         * We don't expect rust monsters to be wielding welded weapons
         * or wearing cursed rings which were rustproofed, but guard
         * against the possibility just in case.
         */
        if (welded(otmp, &youmonst) || (is_obj_cursed(otmp) && (otmp->owornmask & W_RING)))
        {
            set_obj_bknown(otmp, 1); /* for ring; welded() does this for weapon */
            You("spit out %s.", the(xname(otmp)));
        }
        else 
        {
            You("spit %s out onto the %s.", the(xname(otmp)),
                surface(u.ux, u.uy));

            boolean obj_gone = FALSE;
            if (carried(otmp))
            {
                /* no need to check for leash in use; it's not metallic */
                if (otmp->owornmask)
                    obj_gone = remove_worn_item(otmp, FALSE);
                if (!obj_gone)
                {
                    freeinv(otmp);
                    obj_gone = dropyf(otmp);
                }
            }
            if (!obj_gone)
                stackobj(otmp);
        }
        return 1;
    }

    /* KMH -- Slow digestion is... indigestible */
    if (otmp->otyp == RIN_SLOW_DIGESTION)
    {
        char dcbuf[BUFSZ] = "";
        play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
        Strcpy(dcbuf, "This ring is indigestible!");
        pline1(dcbuf);
        (void) rottenfood(otmp);
        if (is_obj_dknown(otmp) && !objects[otmp->otyp].oc_name_known
            && !objects[otmp->otyp].oc_uname)
            docall(otmp, dcbuf);
        return 1;
    }

    if (!is_obj_normally_edible(otmp)) 
    {
        int material;

        context.victual.reqtime = 1;
        context.victual.piece = otmp;
        context.victual.o_id = otmp->o_id;
        /* Don't split it, we don't need to if it's 1 move */
        context.victual.usedtime = 0;
        context.victual.canchoke = (u.uhs == SATIATED) && can_obj_cause_choking(otmp);
        /* Note: gold weighs 1 pt. for each 1000 pieces (see
           pickup.c) so gold and non-gold is consistent. */
        if (otmp->oclass == COIN_CLASS)
            basenutrit = ((otmp->quan > 200000L)
                             ? 2000
                             : (int) (otmp->quan / 100L));
        else if (otmp->oclass == BALL_CLASS || otmp->oclass == CHAIN_CLASS)
            basenutrit = weight(otmp);
        /* oc_nutrition is usually weight anyway */
        else
            basenutrit = objects[otmp->otyp].oc_nutrition;

        boolean magiceaten = FALSE;
        if (magicvorous(youmonst.data))
        {
            magiceaten = TRUE;
            basenutrit += magic_nutrition(otmp);
        }

#ifdef MAIL
        if (otmp->otyp == SCR_MAIL) {
            basenutrit = 0;
            nodelicious = TRUE;
        }
#endif
        context.victual.nmod = basenutrit;
        context.victual.eating = TRUE; /* needed for lesshungry() */
        context.victual.total_nutrition = basenutrit;

        if (!u.uconduct.food++) {
            ll_conduct++;
            livelog_printf(LL_CONDUCT, "ate for the first time (%s)", food_xname(otmp, FALSE));
        }

        material = otmp->material;
        if (material == MAT_LEATHER || material == MAT_BONE
            || material == MAT_DRAGON_HIDE) 
        {
            if (!u.uconduct.unvegetarian && !ll_conduct)
                livelog_printf(LL_CONDUCT, "tasted meat for the first time, by eating %s",
                    an(food_xname(otmp, FALSE)));
            violated_vegetarian();
        }
        else if (material == MAT_WAX)
        {
            if (!u.uconduct.unvegan++ && !ll_conduct) {
                livelog_printf(LL_CONDUCT, "consumed animal products for the first time, by eating %s",
                    an(food_xname(otmp, FALSE)));
                ll_conduct++;
            }
        }

        if (!magiceaten && is_obj_cursed(otmp))
        {
            play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            (void) rottenfood(otmp);
            nodelicious = TRUE;
        }
        else if (otmp->material == MAT_PAPER)
            nodelicious = TRUE;

        if (!magiceaten && otmp->elemental_enchantment == DEATH_ENCHANTMENT && !(Death_resistance || Invulnerable || is_not_living(youmonst.data) || is_demon(youmonst.data)))
        {
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ingesting %s is fatal.", acxname(otmp));
            char kbuf[OBUFSZ];

            Sprintf(kbuf, "unwisely ate %s", acxname(otmp));
            copy_killer_name(killer.name, kbuf);
            killer.format = NO_KILLER_PREFIX;
            done(DIED);
            /* life-saving needed to reach here */
            exercise(A_WIS, FALSE);
        }

        if (otmp->oclass == WEAPON_CLASS && is_obj_opoisoned(otmp)) 
        {
            play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ecch - that must have been poisonous!");
            if (!Poison_resistance) 
            {
                losestr(rnd(4));
                losehp(adjust_damage(rnd(15), (struct monst*)0, &youmonst, AD_DRST, ADFLAGS_NONE), xname(otmp), KILLED_BY_AN);
            } 
            else
            {
                play_sfx_sound(SFX_GENERAL_UNAFFECTED);
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "seem unaffected by the poison.");
            }
        } 
        else if (!nodelicious) 
        {
            play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            pline("%s%s is delicious!",
                  (obj_is_pname(otmp)
                   && !any_quest_artifact(otmp))
                      ? ""
                      : "This ",
                  (otmp->oclass == COIN_CLASS)
                      ? foodword(otmp)
                      : singular(otmp, xname));
        }
        eatspecial();
        return 1;
    }

    if (otmp == context.victual.piece)
    {
        /* If they weren't able to choke, they don't suddenly become able to
         * choke just because they were interrupted.  On the other hand, if
         * they were able to choke before, if they lost food it's possible
         * they shouldn't be able to choke now.
         */
        if (u.uhs != SATIATED)
            context.victual.canchoke = FALSE;
        context.victual.o_id = 0;
        context.victual.piece = touchfood(otmp);
        if (!context.victual.piece)
        {
            /* the piece was dropped and is gone; nothing to resume */
            do_reset_eat();
            return 1;
        }
        context.victual.o_id = context.victual.piece->o_id;
        You("resume your meal.");
        start_eating(context.victual.piece, TRUE);
        return 1;
    }

    /* nothing in progress - so try to find something. */
    /* tins are a special case */
    /* tins must also check conduct separately in case they're discarded */
    if (otmp->otyp == TIN)
    {
        start_tin(otmp);
        return 1;
    }

    context.victual.o_id = 0;
    context.victual.piece = otmp = touchfood(otmp);
    if (!otmp)
    {
        /* the piece was dropped and is gone before the first bite */
        return 1;
    }
    context.victual.o_id = otmp->o_id;

    /* KMH, conduct */
    if (!u.uconduct.food++)
    {
        livelog_printf(LL_CONDUCT, "ate for the first time - %s",
            food_xname(otmp, FALSE));
        ll_conduct++;
    }
    context.victual.usedtime = 0;

    /* Now we need to calculate delay and nutritional info.
     * The base nutrition calculated here and in eatcorpse() accounts
     * for normal vs. rotten food.  The reqtime and nutrit values are
     * then adjusted in accordance with the amount of food left.
     */
    int identifycolor = CLR_MSG_ATTENTION;
    if (is_obj_rotting_corpse(otmp))
    {
        play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
        int tmp = eatcorpse(otmp);

        if (tmp == 2)
        {
            /* used up */
            context.victual.piece = (struct obj *) 0;
            context.victual.o_id = 0;
            return 1;
        }
        else if (tmp)
        {
            dont_start = TRUE;
        }
        /* if not used up, eatcorpse sets up reqtime and may modify oeaten */
    } 
    else 
    {
        /* No checks for MAT_WAX, MAT_LEATHER, MAT_BONE, MAT_DRAGON_HIDE.  These are
         * all handled in the != FOOD_CLASS case, above.
         */
        switch (otmp->material)
        {
        case MAT_ORGANIC:
        case MAT_FLESH:
            if (!u.uconduct.unvegan++ && !ll_conduct) {
                ll_conduct++;
                livelog_printf(LL_CONDUCT, "consumed animal products for the first time, by eating %s",
                    an(food_xname(otmp, FALSE)));
            }
            if (otmp->otyp != EGG)
            {
                if (!u.uconduct.unvegetarian && !ll_conduct)
                    livelog_printf(LL_CONDUCT, "tasted meat for the first time, by eating %s",
                        an(food_xname(otmp, FALSE)));
                violated_vegetarian();
            }
            break;

        default:
            if (otmp->otyp == PANCAKE || otmp->otyp == FORTUNE_COOKIE /*eggs*/
                || otmp->otyp == CREAM_PIE || otmp->otyp == CANDY_BAR /*milk*/
                || otmp->otyp == LUMP_OF_ROYAL_JELLY)
            {
                if (!u.uconduct.unvegan++ && !ll_conduct)
                    livelog_printf(LL_CONDUCT, "consumed animal products (%s) for the first time",
                        food_xname(otmp, FALSE));
            }
            break;
        }

        context.victual.reqtime = objects[otmp->otyp].oc_delay;

        if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_TAINTED)
        {
            play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ulch - that %s was tainted!", cxname(otmp));
            if (Sick_resistance)
            {
                pline("It doesn't seem at all sickening, though...");
                standard_hint("Some food items can be inherently tainted. You can check this out, e.g., by using a wand of probing.", &u.uhint.ate_tainted_corpse);
            }
            else 
            {
                identifycolor = CLR_MSG_NEGATIVE;
                int64_t sick_time;
                sick_time = (int64_t)rn1(10, 10);
                /* make sure new ill doesn't result in improvement */
                if (FoodPoisoned && (sick_time > FoodPoisoned))
                    sick_time = (FoodPoisoned > 1L) ? FoodPoisoned - 1L : 1L;

                if (!FoodPoisoned)
                    play_sfx_sound(SFX_CATCH_FOOD_POISONING);

                standard_hint("Some food items can be inherently tainted. You can check this out by identifying the item.", &u.uhint.ate_tainted_food);
                make_food_poisoned(sick_time, doname(otmp), TRUE, HINT_KILLED_TAINTED_CORPSE);
            }
            debugprint("doeat: %d", otmp->otyp);
            if (carried(otmp))
                useup(otmp);
            else
                useupf(otmp, 1L);

            return 2;
        }
        else if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_ACIDIC && !Acid_immunity
                 && !(Improved_acid_resistance && (Upolyd ? u.mh : u.uhp) >= 5) && !(Acid_resistance && (Upolyd ? u.mh : u.uhp) >= 10)) 
        {
            You_ex(ATR_NONE, CLR_MSG_WARNING, "have a very bad case of stomach acid.");   /* not body_part() */
            losehp(adjust_damage(rnd(15), (struct monst*)0, &youmonst, AD_ACID, FALSE), "acidic food",
                KILLED_BY_AN); /* acid damage */
            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
        }
        else if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_POISONOUS)
        {
            identifycolor = CLR_MSG_NEGATIVE;
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ecch - that must have been poisonous!");
            if (!Poison_resistance) 
            {
                losestr(rnd(4));
                losehp(adjust_damage(rnd(15), (struct monst*)0, &youmonst, AD_DRST, ADFLAGS_NONE), "poisonous food",
                    KILLED_BY_AN);
            }
            else
            {
                play_sfx_sound(SFX_GENERAL_UNAFFECTED);
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "seem unaffected by the poison.");
            }
            standard_hint("Some food items can be inherently poisonous. You can check this out by identifying the item.", &u.uhint.ate_poisonous_food);
            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
        }
        else if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_DEADLY_POISONOUS)
        {
            identifycolor = CLR_MSG_NEGATIVE;
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Ecch - that must have been terribly poisonous!");
            if (!Poison_resistance) 
            {
                losestr(d(2, 6));
                losehp(adjust_damage(d(5, 20), (struct monst*)0, &youmonst, AD_DRST, ADFLAGS_NONE), "poisonous food",
                    KILLED_BY_AN);
            }
            else
            {
                play_sfx_sound(SFX_GENERAL_UNAFFECTED);
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "seem unaffected by the poison.");
            }
            standard_hint("Some food items can be inherently poisonous. You can check this out by identifying the item.", &u.uhint.ate_poisonous_food);
            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
        }
        else if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_SICKENING && !Sick_resistance)
        {
            identifycolor = CLR_MSG_NEGATIVE;
            You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%ssick.", (FoodPoisoned) ? "very " : "");
            //losehp(adjust_damage(rnd(8), (struct monst*)0, &youmonst, AD_DISE, ADFLAGS_NONE), "sickening food", KILLED_BY_AN);
            identifycolor = CLR_MSG_NEGATIVE;
            int64_t sick_time;
            sick_time = (int64_t)rn1(10, 10);
            /* make sure new ill doesn't result in improvement */
            if (Sick && (sick_time > Sick))
                sick_time = (Sick > 1L) ? Sick - 1L : 1L;
            if (!Sick)
                play_sfx_sound(SFX_CATCH_TERMINAL_ILLNESS);
            make_sick(sick_time, doname(otmp), TRUE, HINT_KILLED_SICKENING_CORPSE);
            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
            standard_hint("Some food items can be inflicted by terminal illness. You can check this out by identifying the item.", &u.uhint.ate_sickening_food);
        }
        else if (objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_HALLUCINATING && !Halluc_resistance)
        {
            identifycolor = CLR_MSG_NEGATIVE;
            int duration = d(objects[otmp->otyp].oc_spell_dur_dice, objects[otmp->otyp].oc_spell_dur_diesize) + objects[otmp->otyp].oc_spell_dur_plus;

            if(duration > 0)
            {
                play_sfx_sound(SFX_ACQUIRE_HALLUCINATION);
                (void)make_hallucinated(itimeout_incr(HHallucination, duration), TRUE, 0L);
                standard_hint("Some food items cause hallucination. You can check this out by identifying the item.", &u.uhint.ate_hallucinating_food);
            }

            consume_oeaten(otmp, 2); /* oeaten >>= 2 */
        }
        else if (otmp->otyp != FORTUNE_COOKIE
            && (is_obj_cursed(otmp) || otmp->orotten || objects[otmp->otyp].oc_edible_subtype == EDIBLETYPE_ROTTEN 
                || (!nonrotting_food(otmp->otyp) && (monstermoves - otmp->age) > (is_obj_blessed(otmp) ? BLESSED_ROTTING_THRESHOLD : ROTTING_THRESHOLD)
                                 && (otmp->orotten || !rn2(7))
                   )
               )) 
        {
            if (rottenfood(otmp))
            {
                otmp->orotten = TRUE;
                dont_start = TRUE;
                play_occupation_immediate_sound(objects[otmp->otyp].oc_soundset, OCCUPATION_EATING, OCCUPATION_SOUND_TYPE_START);
            }
            consume_oeaten(otmp, 1); /* oeaten >>= 1 */
        } 
        else
            food_pre_effect(otmp);
    }

    /* re-calc the nutrition */
    basenutrit = (int) obj_nutrition(otmp);

    if (!objects[otmp->otyp].oc_name_known && (objects[otmp->otyp].oc_flags3 & O3_EATING_IDENTIFIES) && !hadhallucination)
    {
        makeknown(otmp->otyp);
        //if(objects[otmp->otyp].oc_edible_subtype != EDIBLETYPE_NORMAL)
        pline_ex(ATR_NONE, identifycolor, "That was %s!", an(cxname_singular(otmp)));
    }

    debugpline3(
     "before rounddiv: victual.reqtime == %d, oeaten == %d, basenutrit == %d",
                context.victual.reqtime, otmp->oeaten, basenutrit);

    context.victual.reqtime = (basenutrit == 0) ? 0
        : rounddiv(context.victual.reqtime * (int) otmp->oeaten, basenutrit);

    debugpline1("after rounddiv: victual.reqtime == %d",
                context.victual.reqtime);

    context.victual.nmod = get_food_nmod(otmp, context.victual.reqtime);
    context.victual.canchoke = (u.uhs == SATIATED) && can_obj_cause_choking(otmp);

    if (!dont_start)
        start_eating(otmp, FALSE);

    return 1;
}

int
use_tin_opener(struct obj *obj)
{
    struct obj *otmp;
    int res = 0;

    if (!carrying(TIN)) {
        You("have no tin to open.");
        return 0;
    }

    if (obj != uwep) {
        if (is_obj_cursed(obj) && is_obj_bknown(obj)) {
            char qbuf[QBUFSZ];

            if (yn_query(safe_qbuf(qbuf, "Really wield ", "?",
                              obj, doname, thesimpleoname, "that")) != 'y')
                return 0;
        }
        if (!wield_tool(obj, "use"))
            return 0;
        res = 1;
    }

    otmp = getobj(comestibles, "open", 0, "");
    if (!otmp)
        return res;

    start_tin(otmp);
    return 1;
}

/* Take a single bite from a piece of food, checking for choking and
 * modifying usedtime.  Returns 1 if they choked and survived, 0 otherwise.
 */
static int
bite(void)
{
    if (context.victual.canchoke && u.uhunger >= NUTRITION_CHOKE_AMOUNT)
    {
        choke(context.victual.piece);
        return 1;
    }

    if (context.victual.doreset) 
    {
        do_reset_eat();
        return 0;
    }

    force_save_hs = TRUE;

    if (context.victual.nmod < 0) 
    {
        int amt = adjust_nutrition_base_value(-context.victual.nmod, context.victual.piece, &youmonst);
        lesshungry(amt);
        consume_oeaten(context.victual.piece,
                       context.victual.nmod); /* -= -nmod */
    } 
    else if (context.victual.nmod > 0
               && (context.victual.usedtime % context.victual.nmod)) 
    {
        lesshungry(1);
        consume_oeaten(context.victual.piece, -1); /* -= 1 */
    }
    force_save_hs = FALSE;
    recalc_wt();
    return 0;
}

/* Append "<label> <value><suffix>" to termsbuf, comma separated.  Room for
   ", ..." is always kept: a term that does not fit is replaced by it, and
   *cut makes every later term a no-op. */
static void
add_nutrition_term(char *termsbuf, size_t termsbufsz, boolean *cut, const char *label, double value, const char *suffix)
{
    char termbuf[BUFSZ];
    size_t len;

    if (!termsbuf || !cut || *cut || !label || !suffix)
        return;

    Sprintf(termbuf, "%s%.200s %.2f%.40s", *termsbuf ? ", " : "", label, value, suffix);
    len = strlen(termsbuf);
    if (len + strlen(termbuf) + 5 < termsbufsz)
    {
        Strcpy(termsbuf + len, termbuf);
    }
    else
    {
        if (len + 5 < termsbufsz)
            Strcpy(termsbuf + len, ", ...");
        *cut = TRUE;
    }
}

/* A 0.05 term for a worn item, or for the carried Amulet of Yendor if obj is null */
static void
add_nutrition_item_term(char *termsbuf, size_t termsbufsz, boolean *cut, int *item_terms, struct obj *obj)
{
    if (item_terms)
        (*item_terms)++;
    if (termsbuf)
        add_nutrition_term(termsbuf, termsbufsz, cut, obj ? simpleonames(obj) : "Amulet of Yendor (carried)", 0.05, "");
}

/* calculate the nutrition consumption rate */
double
calchungry(boolean *known_props)
{
    return calchungry_ex(known_props, (char *) 0, 0, (int *) 0);
}

/* calculate the nutrition consumption rate; if termsbuf is given, also list
   its terms there, in the order they are added, and if item_terms is given,
   count the 0.05 item terms */
double
calchungry_ex(boolean *known_props, char *termsbuf, size_t termsbufsz, int *item_terms)
{
    boolean cut = FALSE;
    int enc;

    if (termsbuf && termsbufsz > 0)
        *termsbuf = '\0';
    else
        termsbuf = (char *) 0;
    if (item_terms)
        *item_terms = 0;

    if (!known_props)
        return 0.0;

    double res = 0.0;
    const char *basenote = "";
    if (!is_non_eater(youmonst.data) && (!known_props[SLOW_DIGESTION] || !Slow_digestion))
    {
        if (known_props[HALF_SLOW_DIGESTION] && Half_slow_digestion)
        {
            res = 0.5;
            basenote = Unaware ? " (half slow digestion, unaware)" : " (half slow digestion)";
        }
        else
        {
            res = 1;
            basenote = Unaware ? " (unaware)" : "";
        }
        if (Unaware)
            res /= 10;
    }
    else
    {
        basenote = is_non_eater(youmonst.data) ? " (your form does not eat)" : " (slow digestion)";
    }
    add_nutrition_term(termsbuf, termsbufsz, &cut, "base rate", res, basenote);

    if (known_props[HUNGER] && Hunger)
    {
        res += 1;
        add_nutrition_term(termsbuf, termsbufsz, &cut, "Hunger property", 1.0, "");
    }

    if (known_props[REGENERATION] && ((HRegeneration & ~FROM_FORM) || (ERegeneration & ~(W_ARTIFACT_INVOKED | W_WEP))))
    {
        res += 0.5;
        add_nutrition_term(termsbuf, termsbufsz, &cut, "Regeneration", 0.5, "");
    }
    enc = near_capacity();
    if (enc > SLT_ENCUMBER)
    {
        res += 0.5;
        add_nutrition_term(termsbuf, termsbufsz, &cut, enc_stat[enc], 0.5, "");
    }
    if (known_props[CONFLICT] && (HConflict || (EConflict & (~W_ARTIFACT_INVOKED))))
    {
        res += 0.5;
        add_nutrition_term(termsbuf, termsbufsz, &cut, "Conflict", 0.5, "");
    }

    /* worn items in the order of the 20-turn cycle in gethungry() */
    if (umisc && objects[umisc->otyp].oc_name_known && obj_consumes_nutrition_every_20_turns(umisc))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, umisc);
    }
    if (uleft && objects[uleft->otyp].oc_name_known && objects[uleft->otyp].oc_magic && (uleft->enchantment || !objects[uleft->otyp].oc_enchantable))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, uleft);
    }
    if (umisc2 && objects[umisc2->otyp].oc_name_known && obj_consumes_nutrition_every_20_turns(umisc2))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, umisc2);
    }
    if (uamul && objects[uamul->otyp].oc_name_known && objects[uamul->otyp].oc_magic)
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, uamul);
    }
    if (umisc3 && objects[umisc3->otyp].oc_name_known && obj_consumes_nutrition_every_20_turns(umisc3))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, umisc3);
    }
    if (uright && objects[uright->otyp].oc_name_known && objects[uright->otyp].oc_magic && (uright->enchantment || !objects[uright->otyp].oc_enchantable))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, uright);
    }
    if (umisc4 && objects[umisc4->otyp].oc_name_known && obj_consumes_nutrition_every_20_turns(umisc4))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, umisc4);
    }
    if (objects[AMULET_OF_YENDOR].oc_name_known && is_uhave_amulet())
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, (struct obj *) 0);
    }
    if (umisc5 && objects[umisc5->otyp].oc_name_known && obj_consumes_nutrition_every_20_turns(umisc5))
    {
        res += 0.05;
        add_nutrition_item_term(termsbuf, termsbufsz, &cut, item_terms, umisc5);
    }

    return res;
}


/* as time goes by - called by moveloop(every move) & domove(melee attack) */
void
gethungry(void)
{
    if (u.uinvulnerable)
        return; /* you don't feel hungrier */

    /* being polymorphed into a creature which doesn't eat prevents
       this first uhunger decrement, but to stay in such form the hero
       will need to wear an Amulet of Unchanging so still burn a small
       amount of nutrition in the 'moves % 20' ring/amulet check below */
    if ((!Unaware || !rn2(10)) /* slow metabolic rate while asleep */
        && !is_non_eater(youmonst.data)
        && !Slow_digestion)
    {
        if (Half_slow_digestion)
        {
            if (moves % 2)
            { /* odd turns */
                u.uhunger--; /* ordinary food consumption */
            }
        }
        else
        {
            /* every turn */
            u.uhunger--; /* ordinary food consumption */
        }
    }

    /* Now hunger is doubly fast, used to be just even turns --JG */
    if (Hunger)
        u.uhunger--;

    if (moves % 2)
    { /* odd turns */
        /* Regeneration uses up food, unless due to an artifact */
        if ((HRegeneration & ~FROM_FORM)
            || (ERegeneration & ~(W_ARTIFACT_INVOKED | W_ARTIFACT_CARRIED | W_CARRIED | W_WEP | W_WEP2)))
            u.uhunger--;
        if (near_capacity() > SLT_ENCUMBER)
            u.uhunger--;
    }
    else 
    { /* even turns */
        /* Conflict uses up food too */
        if (HConflict || (EConflict & (~W_ARTIFACT_INVOKED)))
            u.uhunger--;
        /* +0 charged rings don't do anything, so don't affect hunger.
           Slow digestion cancels move hunger but still causes ring hunger. */
        switch ((int) (moves % 20)) { /* note: use even cases only */
        case 2:
            if(umisc && obj_consumes_nutrition_every_20_turns(umisc))
                u.uhunger--;
            break;
        case 4:
            if (uleft && objects[uleft->otyp].oc_magic && (uleft->enchantment || !objects[uleft->otyp].oc_enchantable))
                u.uhunger--;
            break;
        case 6:
            if (umisc2 && obj_consumes_nutrition_every_20_turns(umisc2))
                u.uhunger--;
            break;
        case 8:
            if (uamul && objects[uamul->otyp].oc_magic)
                u.uhunger--;
            break;
        case 10:
            if (umisc3 && obj_consumes_nutrition_every_20_turns(umisc3))
                u.uhunger--;
            break;
        case 12:
            if (uright && objects[uright->otyp].oc_magic && (uright->enchantment || !objects[uright->otyp].oc_enchantable))
                u.uhunger--;
            break;
        case 14:
            if (umisc4 && obj_consumes_nutrition_every_20_turns(umisc4))
                u.uhunger--;
            break;
        case 16:
            if (is_uhave_amulet())
                u.uhunger--;
            break;
        case 18:
            if (umisc5 && obj_consumes_nutrition_every_20_turns(umisc5))
                u.uhunger--;
            break;
        default:
            break;
        }
    }
    update_hunger_status(TRUE);
}

/* called after vomiting and after performing feats of magic */
void
morehungry(int num)
{
    u.uhunger -= num;
    update_hunger_status(TRUE);
}

/* called after eating (and after drinking fruit juice) */
void
lesshungry(int num)
{
    /* See comments in update_hunger_status() for discussion on force_save_hs */
    boolean iseating = (occupation == eatfood) || force_save_hs;

    debugpline1("lesshungry(%d)", num);
    u.uhunger += num;

    if (u.uhunger >= NUTRITION_CHOKE_AMOUNT)
    {
        if (!iseating || context.victual.canchoke) 
        {
            if (iseating) 
            {
                choke(context.victual.piece);
                reset_eat();
            } 
            else
                choke(occupation == opentin ? context.tin.tin
                                            : (struct obj *) 0);
            /* no reset_eat() */
        }
    }
    else 
    {
        /* Have lesshungry() report when you're nearly full so all eating
         * warns when you're about to choke.
         */
        if (u.uhunger >= NUTRITION_FULL_AMOUNT) 
        {
            if (!context.victual.eating
                || (context.victual.eating && !context.victual.fullwarn)) 
            {
                const char* hardtimetxt = "You're having a hard time getting all of it down.";
                nomovemsg = "You're finally finished.";
                nomovemsg_attr = ATR_NONE;
                nomovemsg_color = NO_COLOR;
                if (!context.victual.eating)
                {
                    pline1(hardtimetxt);
                    multi = -2;
                } 
                else 
                {
                    context.victual.fullwarn = TRUE;
                    if (context.victual.canchoke
                        && context.victual.reqtime > 1) 
                    {
                        const char* conteattxt = "Continue eating?";
                        pline1(hardtimetxt);
                        /* a one-gulp food will not survive a stop */
                        if (yn_function_es(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_WARNING, "Choking Warning", conteattxt, ynchars, 'n', yndescs, hardtimetxt) != 'y')
                        {
                            reset_eat();
                            nomovemsg = (char *) 0;
                            nomovemsg_attr = ATR_NONE;
                            nomovemsg_color = NO_COLOR;
                        }
                    }
                    else
                    {
                        pline1(hardtimetxt);
                    }
                }
            }
        }
    }
    update_hunger_status(FALSE);
}

static
int
unfaint(void)
{
    (void) Hear_again();
    if (u.uhs > FAINTING)
        u.uhs = FAINTING;
    stop_occupation();
    context.botl = context.botlx = TRUE;
    return 0;
}

boolean
is_fainted(void)
{
    return (boolean) (u.uhs == FAINTED);
}

/* call when a faint must be prematurely terminated */
void
reset_faint(void)
{
    if (afternmv == unfaint)
        unmul_ex(ATR_NONE, CLR_MSG_ATTENTION, "You revive.");
}

static unsigned save_hs;
static boolean saved_hs = FALSE;

void
reset_hunger_status(void)
{
    save_hs = 0;
    saved_hs = FALSE;
    ate_brains = 0L;
}

/* compute and comment on your (new?) hunger status */
void
update_hunger_status(boolean incr)
{
    unsigned newhs;
    int h = u.uhunger;

    newhs = (h > 1000)
                ? SATIATED
                : (h > 150) ? NOT_HUNGRY
                            : (h > 50) ? HUNGRY : (h > 0) ? WEAK : FAINTING;

    /* While you're eating, you may pass from WEAK to HUNGRY to NOT_HUNGRY.
     * This should not produce the message "you only feel hungry now";
     * that message should only appear if HUNGRY is an endpoint.  Therefore
     * we check to see if we're in the middle of eating.  If so, we save
     * the first hunger status, and at the end of eating we decide what
     * message to print based on the _entire_ meal, not on each little bit.
     */
    /* It is normally possible to check if you are in the middle of a meal
     * by checking occupation == eatfood, but there is one special case:
     * start_eating() can call bite() for your first bite before it
     * sets the occupation.
     * Anyone who wants to get that case to work _without_ an ugly static
     * force_save_hs variable, feel free.
     */
    /* Note: If you become a certain hunger status in the middle of the
     * meal, and still have that same status at the end of the meal,
     * this will incorrectly print the associated message at the end of
     * the meal instead of the middle.  Such a case is currently
     * impossible, but could become possible if a message for SATIATED
     * were added or if HUNGRY and WEAK were separated by a big enough
     * gap to fit two bites.
     */
    if (occupation == eatfood || force_save_hs) {
        if (!saved_hs) {
            save_hs = u.uhs;
            saved_hs = TRUE;
        }
        u.uhs = newhs;
        return;
    } else {
        if (saved_hs) {
            u.uhs = save_hs;
            saved_hs = FALSE;
        }
    }

    if (newhs == FAINTING) {
        /* u,uhunger is likely to be negative at this point */
        int uhunger_div_by_10 = sgn(u.uhunger) * ((abs(u.uhunger) + 5) / 10);

        if (is_fainted())
            newhs = FAINTED;
        if (u.uhs <= WEAK || rn2(20 - uhunger_div_by_10) >= 19) {
            if (!is_fainted() && multi >= 0 /* %% */) {
                int duration = 10 - uhunger_div_by_10;

                /* stop what you're doing, then faint */
                stop_occupation();
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "faint from lack of food.");
                incr_itimeout(&HDeaf, duration);
                context.botl = context.botlx = TRUE;
                bot();
                refresh_u_tile_gui_info(TRUE);
                play_environment_ambient_sounds();
                nomul(-duration);
                multi_reason = "fainted from lack of food";
                nomovemsg = "You regain consciousness.";
                nomovemsg_attr = ATR_NONE;
                nomovemsg_color = CLR_MSG_ATTENTION;
                afternmv = unfaint;
                newhs = FAINTED;
                if (!Levitating)
                    selftouch("Falling, you");
            }

        /* this used to be -(200 + 20 * Con) but that was when being asleep
           suppressed per-turn uhunger decrement but being fainted didn't;
           now uhunger becomes more negative at a slower rate */
        } else if (u.uhunger < -(100 + 10 * (int) ACURR(A_CON))) {
            u.uhs = STARVED;
            context.botl = context.botlx = TRUE;
            bot();
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die from starvation.");
            killer.format = KILLED_BY;
            Strcpy(killer.name, "starvation");
            killer.hint_idx = HINT_KILLED_STARVATION;
            done(STARVING);
            /* if we return, we lifesaved, and that calls update_hunger_status */
            return;
        }
        pray_hint("recover from fainting due to hunger", "eating food (including fresh edible corpses)", &u.uhint.got_fainting);
    }

    if (newhs != u.uhs) {
        if (newhs >= WEAK && u.uhs < WEAK) {
            /* this used to be losestr(1) which had the potential to
               be fatal (still handled below) by reducing HP if it
               tried to take base strength below minimum of 3 */
            ATEMP(A_STR) = -1; /* temporary loss overrides Fixed_abil */
            /* defer context.botl status update until after hunger message */
        } else if (newhs < WEAK && u.uhs >= WEAK) {
            /* this used to be losestr(-1) which could be abused by
               becoming weak while wearing ring of sustain ability,
               removing ring, eating to 'restore' strength which boosted
               strength by a point each time the cycle was performed;
               substituting "while polymorphed" for sustain ability and
               "rehumanize" for ring removal might have done that too */
            ATEMP(A_STR) = 0; /* repair of loss also overrides Fixed_abil */
            /* defer context.botl status update until after hunger message */
        }

        switch (newhs) {
        case HUNGRY:
            if (Hallucination) {
                You((!incr) ? "now have a lesser case of the munchies."
                            : "are getting the munchies.");
            } else
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, (!incr) ? "only feel hungry now."
                            : (u.uhunger < 145)
                                  ? "feel hungry."
                                  : "are beginning to feel hungry.");
            if (incr && occupation
                && (occupation != eatfood && occupation != opentin))
                stop_occupation();
            clear_run_and_travel();
            pray_hint("recover from hunger", "eating food (including fresh edible corpses)", &u.uhint.got_hungry);
            break;
        case WEAK:
            if (Hallucination)
                pline((!incr) ? "You still have the munchies."
              : "The munchies are interfering with your motor capabilities.");
            else if (incr && (Role_if(PM_WIZARD) || Race_if(PM_ELF)
                              || Role_if(PM_VALKYRIE)))
                pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s needs food, badly!",
                      (Role_if(PM_WIZARD) || Role_if(PM_VALKYRIE))
                          ? urole.name.m
                          : "Elf");
            else
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, (!incr)
                        ? "feel weak now."
                        : (u.uhunger < 45) ? "feel weak."
                                           : "are beginning to feel weak.");
            if (incr && occupation
                && (occupation != eatfood && occupation != opentin))
                stop_occupation();
            clear_run_and_travel();
            pray_hint("recover from weakness due to hunger", "eating food (including fresh edible corpses)", &u.uhint.got_weak);
            break;
        }
        u.uhs = newhs;
        context.botl = context.botlx = TRUE;
        bot();
        newsym(u.ux, u.uy);  //force_redraw_at(u.ux, u.uy);
        flush_screen(1);
        if ((Upolyd ? u.mh : u.uhp) < 1) {
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die from hunger and exhaustion.");
            killer.format = KILLED_BY;
            Strcpy(killer.name, "exhaustion");
            killer.hint_idx = HINT_KILLED_STARVATION;
            done(STARVING);
            return;
        }
    }
}

/*
 * Parameters:
 *   corpsecheck: 0, no check, 1, corpses, 2, tinnable corpses
 */
/* Returns an object representing food.
 * Object may be either on floor or in inventory.
 */
struct obj *
floorfood(const char *verb, int corpsecheck)
{
    struct obj *otmp;
    char qbuf[QBUFSZ];
    char c;
    boolean feeding = !strcmp(verb, "eat"),    /* corpsecheck==0 */
        offering = !strcmp(verb, "sacrifice"); /* corpsecheck==1 */

    /* if we can't touch floor objects then use invent food only */
    if (iflags.menu_requested /* command was preceded by 'm' prefix */
        || !can_reach_floor(TRUE) || (feeding && u.usteed)
        || (is_pool_or_lava(u.ux, u.uy)
            && (Walks_on_water || is_clinger(youmonst.data)
                || (Flying && !Breathless))))
        goto skipfloor;

    if (feeding && metallivorous(youmonst.data)) 
    {
        struct obj *gold;
        struct trap *ttmp = t_at(u.ux, u.uy);

        if (ttmp && ttmp->tseen && ttmp->ttyp == BEAR_TRAP) 
        {
            boolean u_in_beartrap = (u.utrap && u.utraptype == TT_BEARTRAP);

            /* If not already stuck in the trap, perhaps there should
               be a chance to becoming trapped?  Probably not, because
               then the trap would just get eaten on the _next_ turn... */
            Sprintf(qbuf, "There is a bear trap here (%s); eat it?",
                    u_in_beartrap ? "holding you" : "armed");
            
            if ((c = yn_function(qbuf, ynqchars, 'n', ynqdescs)) == 'y')
            {
                deltrap(ttmp);
                if (u_in_beartrap)
                    reset_utrap(TRUE);
                return mksobj(BEARTRAP, TRUE, FALSE, FALSE);
            } 
            else if (c == 'q')
            {
                return (struct obj *) 0;
            }
        }

        if (!rust_causing_and_ironvorous(youmonst.data)
            && (gold = g_at(u.ux, u.uy)) != 0) 
        {
            if (gold->quan == 1L)
                Sprintf(qbuf, "There is 1 gold piece here; eat it?");
            else
                Sprintf(qbuf, "There are %lld gold pieces here; eat them?",
                        (long long)gold->quan);

            if ((c = yn_function(qbuf, ynqchars, 'n', ynqdescs)) == 'y') 
            {
                return gold;
            } 
            else if (c == 'q')
            {
                return (struct obj *) 0;
            }
        }
    }

    /* Is there some food (probably a heavy corpse) here on the ground? */
    for (otmp = level.objects[u.ux][u.uy]; otmp; otmp = otmp->nexthere) 
    {
        if (corpsecheck
                ? (otmp->otyp == CORPSE
                   && (corpsecheck == 1 || tinnable(otmp)))
                : feeding ? (otmp->oclass != COIN_CLASS && is_edible(otmp))
                          : otmp->oclass == FOOD_CLASS)
        {
            char qsfx[QBUFSZ];
            boolean one = (otmp->quan == 1L);

            /* if blind and without gloves, attempting to eat (or tin or
               offer) a cockatrice corpse is fatal before asking whether
               or not to use it; otherwise, 'm<dir>' followed by 'e' could
               be used to locate cockatrice corpses without touching them */
            if (otmp->otyp == CORPSE && will_feel_cockatrice(otmp, FALSE))
            {
                feel_cockatrice(otmp, FALSE);
                /* if life-saved (or poly'd into stone golem), terminate
                   attempt to eat off floor */
                return (struct obj *) 0;
            }

            /* "There is <an object> here; <verb> it?" or
               "There are <N objects> here; <verb> one?" */
            Sprintf(qbuf, "There %s ", otense(otmp, "are"));
            Sprintf(qsfx, " here; %s %s?", verb, one ? "it" : "one");

            (void) safe_qbuf(qbuf, qbuf, qsfx, otmp, doname, ansimpleoname,
                             one ? something : (const char *) "things");
            
            if ((c = yn_function_core(YN_STYLE_GENERAL, ATR_NONE, NO_COLOR, NO_GLYPH, (const char*)0, qbuf, ynqchars, 'n', ynqdescs, (const char*)0, 0UL)) == 'y')
                return  otmp;
            else if (c == 'q')
                return (struct obj *) 0;
        }
    }

skipfloor:
    /* We cannot use ALL_CLASSES since that causes getobj() to skip its
     * "ugly checks" and we need to check for inedible items.
     */
    otmp = getobj(feeding ? allobj : offering ? offerfodder : comestibles,
                  verb, 0, "");
    if (corpsecheck && otmp && !(offering && otmp->oclass == AMULET_CLASS))
        if (otmp->otyp != CORPSE || (corpsecheck == 2 && !tinnable(otmp)))
        {
            play_sfx_sound(SFX_GENERAL_CANNOT);
            You_cant_ex(ATR_NONE, CLR_MSG_FAIL, "%s that!", verb);
            return (struct obj *) 0;
        }
    return otmp;
}

/* Side effects of vomiting */
/* added nomul (MRS) - it makes sense, you're too busy being sick! */
void
vomit(void) /* A good idea from David Neves */
{
    if (cantvomit(youmonst.data)) 
    {
        /* doesn't cure food poisoning; message assumes that we aren't
           dealing with some esoteric body_part() */
        Your("jaw gapes convulsively.");
    }
    else 
    {
        if (FoodPoisoned)
            make_food_poisoned(0L, (char *) 0, TRUE, 0);

        /* if not enough in stomach to actually vomit then dry heave;
           vomiting_dialog() gives a vomit message when its countdown
           reaches 0, but only if u.uhs < FAINTING (and !cantvomit()) */
        if (u.uhs >= FAINTING)
            Your("%s heaves convulsively!", body_part(STOMACH));
    }

    /* nomul()/You_can_move_again used to be unconditional, which was
       viable while eating but not for Vomiting countdown where hero might
       be immobilized for some other reason at the time vomit() is called */
    if (multi >= -2) 
    {
        nomul(-2);
        multi_reason = "vomiting";
        nomovemsg = You_can_move_again;
        nomovemsg_attr = ATR_NONE;
        nomovemsg_color = CLR_MSG_SUCCESS;
    }
}

int
eaten_stat(int base, struct obj *obj)
{
    unsigned uneaten_amt, full_amount;

    /* get full_amount first; obj_nutrition() might modify obj->oeaten */
    full_amount = obj_nutrition(obj);
    uneaten_amt = obj->oeaten;
    if (uneaten_amt > full_amount) {
        impossible("partly eaten food (%u) more nutritious than untouched food (%u): otyp=%d, corpsenm=%d",
                   uneaten_amt, full_amount, obj->otyp, obj->corpsenm);
        obj->oeaten = uneaten_amt = full_amount; /* Update oeaten so that the impossible does not repeat */
    }

    base = (int) (full_amount ? ((int64_t) base * (int64_t) uneaten_amt) / ((int64_t) full_amount) : (int64_t)0);
    return (base < 1) ? 1 : base;
}

/* reduce obj's oeaten field, making sure it never hits or passes 0 */
void
consume_oeaten(struct obj *obj, int amt)
{
    /*
     * This is a hack to try to squelch several long standing mystery
     * food bugs.  A better solution would be to rewrite the entire
     * victual handling mechanism from scratch using a less complex
     * model.  Alternatively, this routine could call done_eating()
     * or food_disappears() but its callers would need revisions to
     * cope with context.victual.piece unexpectedly going away.
     *
     * Multi-turn eating operates by setting the food's oeaten field
     * to its full nutritional value and then running a counter which
     * independently keeps track of whether there is any food left.
     * The oeaten field can reach exactly zero on the last turn, and
     * the object isn't removed from inventory until the next turn
     * when the "you finish eating" message gets delivered, so the
     * food would be restored to the status of untouched during that
     * interval.  This resulted in unexpected encumbrance messages
     * at the end of a meal (if near enough to a threshold) and would
     * yield full food if there was an interruption on the critical
     * turn.  Also, there have been reports over the years of food
     * becoming massively heavy or producing unlimited satiation;
     * this would occur if reducing oeaten via subtraction attempted
     * to drop it below 0 since its unsigned type would produce a
     * huge positive value instead.  So far, no one has figured out
     * _why_ that inappropriate subtraction might sometimes happen.
     */

    if (amt > 0) {
        /* bit shift to divide the remaining amount of food */
        obj->oeaten >>= amt;
    } else {
        /* simple decrement; value is negative so we actually add it */
        if ((int) obj->oeaten > -amt)
            obj->oeaten += amt;
        else
            obj->oeaten = 0;
    }

    if (obj->oeaten == 0) {
        if (obj == context.victual.piece) /* always true unless wishing... */
            context.victual.reqtime =
                context.victual.usedtime; /* no bites left */
        obj->oeaten = 1; /* smallest possible positive value */
    }
}

/* called when eatfood occupation has been interrupted,
   or in the case of theft, is about to be interrupted */
boolean
maybe_finished_meal(boolean stopping)
{
    /* in case consume_oeaten() has decided that the food is all gone */
    if (occupation == eatfood)
    {
        if (context.victual.usedtime >= context.victual.reqtime) 
        {
            if (stopping)
            {
                occupation = 0; /* for do_reset_eat */
                if (occsoundset > 0)
                {
                    stop_occupation_ambient_sound(occsoundset, occtyp);
                    play_occupation_immediate_sound(occsoundset, occtyp, OCCUPATION_SOUND_TYPE_INTERRUPTED);
                    occsoundset = 0;
                    occtyp = 0;
                }
            }
            (void)eatfood();   /* calls done_eating() to use up
                                   context.victual.piece */
            return TRUE;
        }
        if (stopping && context.victual.piece)
        {
            int nutr = context.victual.total_nutrition - context.victual.piece->oeaten;
            nutr = adjust_nutrition_base_value(nutr, context.victual.piece, &youmonst);
            display_nutrition_floating_text(u.ux, u.uy, nutr);
        }
    }
    return FALSE;
}

/* Tin of <something> to the rescue?  Decide whether current occupation
   is an attempt to eat a tin of something capable of saving hero's life.
   We don't care about consumption of non-tinned food here because special
   effects there take place on first bite rather than at end of occupation.
   [Popeye the Sailor gets out of trouble by eating tins of spinach. :-] */
boolean
Popeye(int threat)
{
    struct obj *otin;
    int mndx;

    if (occupation != opentin)
        return FALSE;
    otin = context.tin.tin;
    /* make sure hero still has access to tin */
    if (!carried(otin)
        && (!obj_here(otin, u.ux, u.uy) || !can_reach_floor(TRUE)))
        return FALSE;
    /* unknown tin is assumed to be helpful */
    if (!is_obj_known(otin))
        return TRUE;
    /* known tin is helpful if it will stop life-threatening problem */
    mndx = otin->corpsenm;
    switch (threat) {
    /* note: not used; hunger code bypasses stop_occupation() when eating */
    case HUNGER:
        return (boolean) (mndx != NON_PM || otin->special_quality == 1);
    /* flesh from lizards and acidic critters stops petrification */
    case STONED:
        return (boolean) (mndx >= LOW_PM
                          && (mndx == PM_LIZARD || has_acidic_corpse(&mons[mndx])));
    /* no tins can cure these (yet?) */
    case SLIMED:
    case SICK:
    case FOOD_POISONED:
    case MUMMY_ROT:
    case VOMITING:
        break;
    default:
        break;
    }
    return FALSE;
}

static
int get_corpse_reqtime(struct obj *otmp)
{
    if (!otmp || otmp->corpsenm < LOW_PM || otmp->corpsenm >= NUM_MONSTERS)
        return 0;

    return 3 + ((!is_obj_globby(otmp) ? mons[otmp->corpsenm].cwt : otmp->owt) >> 6);
}

static
int get_food_nmod(struct obj *otmp, int reqtime)
{
    if (!otmp)
        return 0;

    /*
     * calculate the modulo value (nutrit. units per round eating)
     * note: this isn't exact - you actually lose a little nutrition due
     *       to this method.
     * TODO: add in a "remainder" value to be given at the end of the meal.
     */
    int nutrition_left = otmp->oeaten ? (int)otmp->oeaten : (int)obj_nutrition(otmp);

    if (!otmp || reqtime == 0 || nutrition_left == 0)
        /* possible if most has been eaten before */
        return 0;
    else if (nutrition_left >= reqtime)
        return -(nutrition_left / reqtime);
    else
        return reqtime % nutrition_left;
}


/*eat.c*/
