/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    mkobj.c    $NHDT-Date: 1548978605 2019/01/31 23:50:05 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.142 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Derek S. Ray, 2015. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"

static void mkbox_cnts(struct obj *);
static unsigned nextoid(struct obj *, struct obj *);
static void maybe_adjust_light(struct obj *, int);
static void maybe_adjust_sound_volume(struct obj*, double);
static void obj_timer_checks(struct obj *,
                                         xchar, xchar, int);
static void container_weight(struct obj *);
static void save_mtraits(struct obj *, struct monst *);
static void objlist_sanity(struct obj *, int, const char *);
static void mon_obj_sanity(struct monst *, const char *);
static void insane_obj_bits(struct obj*, struct monst*);
static const char *where_name(struct obj *);
static void insane_object(struct obj *, const char *,
                                      const char *, struct monst *);
static void check_contained(struct obj *, const char *);
static void sanity_check_worn(struct obj *);
static uchar get_otyp_initial_material(int);
static uint64_t mkobj_ownerflags(struct monst*);

struct icp {
    int iprob;   /* probability of an item type */
    char iclass; /* item class */
};

static const struct icp mkobjprobs[] = { { 12, WEAPON_CLASS },
                                         { 12, ARMOR_CLASS },
                                         { 11, FOOD_CLASS },
                                         { 5, TOOL_CLASS },
                                         { 5, GEM_CLASS },
                                         { 12, POTION_CLASS },
                                         { 12, SCROLL_CLASS },
                                         { 11, SPBOOK_CLASS },
                                         { 2, WAND_CLASS },
                                         { 5, RING_CLASS },
                                         { 6, REAGENT_CLASS },
                                         { 5, MISCELLANEOUS_CLASS },
                                         { 2, AMULET_CLASS } };

static const struct icp boxiprobs[] = { { 12, GEM_CLASS },
                                        { 12, FOOD_CLASS },
                                        { 10, POTION_CLASS },
                                        { 12, SCROLL_CLASS },
                                        { 14, SPBOOK_CLASS },
                                        { 10, COIN_CLASS },
                                        { 12, WAND_CLASS },
                                        { 6, RING_CLASS },
                                        { 4, REAGENT_CLASS },
                                        { 6, MISCELLANEOUS_CLASS },
                                        { 2, AMULET_CLASS } };

static const struct icp rogueprobs[] = { { 12, WEAPON_CLASS },
                                         { 12, ARMOR_CLASS },
                                         { 22, FOOD_CLASS },
                                         { 22, POTION_CLASS },
                                         { 22, SCROLL_CLASS },
                                         { 5, WAND_CLASS },
                                         { 5, RING_CLASS } };

static const struct icp hellprobs[] = { { 15, WEAPON_CLASS },
                                        { 15, ARMOR_CLASS },
                                        { 12, FOOD_CLASS },
                                        { 12, TOOL_CLASS },
                                        { 8, GEM_CLASS },
                                        { 1, POTION_CLASS },
                                        { 1, SCROLL_CLASS },
                                        { 8, REAGENT_CLASS },
                                        { 8, WAND_CLASS },
                                        { 8, RING_CLASS },
                                        { 8, MISCELLANEOUS_CLASS },
                                        { 4, AMULET_CLASS } };

struct oextra *
newoextra(void)
{
    struct oextra *oextra;

    oextra = (struct oextra *) alloc(sizeof (struct oextra));
    oextra->oname = 0;
    oextra->uoname = 0;
    oextra->omonst = 0;
    oextra->omid = 0;
    oextra->olong = 0;
    oextra->omailcmd = 0;
    return oextra;
}

void
dealloc_oextra(struct obj *o)
{
    struct oextra *x = o->oextra;

    if (x) {
        if (x->oname)
            free((genericptr_t) x->oname);
        if (x->uoname)
            free((genericptr_t)x->uoname);
        if (x->omonst)
            free_omonst(o);     /* 'o' rather than 'x' */
        if (x->omid)
            free((genericptr_t) x->omid);
        if (x->olong)
            free((genericptr_t) x->olong);
        if (x->omailcmd)
            free((genericptr_t) x->omailcmd);

        free((genericptr_t) x);
        o->oextra = (struct oextra *) 0;
    }
}

void
newomonst(struct obj *otmp)
{
    if (!otmp->oextra)
        otmp->oextra = newoextra();

    if (!OMONST(otmp)) {
        struct monst *m = newmonst();

        *m = zeromonst;
        OMONST(otmp) = m;
    }
}

void
free_omonst(struct obj *otmp)
{
    if (otmp->oextra) {
        struct monst *m = OMONST(otmp);

        if (m) {
            if (m->mextra)
                dealloc_mextra(m);
            free((genericptr_t) m);
            OMONST(otmp) = (struct monst *) 0;
        }
    }
}

void
newomid(struct obj *otmp)
{
    if (!otmp->oextra)
        otmp->oextra = newoextra();
    if (!OMID(otmp)) {
        OMID(otmp) = (unsigned *) alloc(sizeof (unsigned));
        (void) memset((genericptr_t) OMID(otmp), 0, sizeof (unsigned));
    }
}

void
free_omid(struct obj *otmp)
{
    if (otmp->oextra && OMID(otmp)) {
        free((genericptr_t) OMID(otmp));
        OMID(otmp) = (unsigned *) 0;
    }
}

void
newolong(struct obj *otmp)
{
    if (!otmp->oextra)
        otmp->oextra = newoextra();
    if (!OLONG(otmp)) {
        OLONG(otmp) = (int64_t *) alloc(sizeof (int64_t));
        (void) memset((genericptr_t) OLONG(otmp), 0, sizeof (int64_t));
    }
}

void
free_olong(struct obj *otmp)
{
    if (otmp->oextra && OLONG(otmp)) {
        free((genericptr_t) OLONG(otmp));
        OLONG(otmp) = (int64_t *) 0;
    }
}

void
new_omailcmd(struct obj *otmp, const char *response_cmd)
{
    if (!otmp->oextra)
        otmp->oextra = newoextra();
    if (OMAILCMD(otmp))
        free_omailcmd(otmp);
    OMAILCMD(otmp) = dupstr(response_cmd);
}

void
free_omailcmd(struct obj *otmp)
{
    if (otmp->oextra && OMAILCMD(otmp)) {
        free((genericptr_t) OMAILCMD(otmp));
        OMAILCMD(otmp) = (char *) 0;
    }
}

struct obj *
mkobj_at_with_flags(char let, int x, int y, boolean init, boolean artif, uchar material, int64_t param1, int64_t param2, uint64_t mkflags)
{
    if (!isok(x, y))
        return (struct obj*)0;

    struct obj *otmp;

    otmp = mkobj_with_flags(let, init, artif, FALSE, (struct monst*)0, material, param1, param2, mkflags);
    if (otmp)
    {
        place_object(otmp, x, y);
        if ((objects[otmp->otyp].oc_flags5 & O5_TILE_IS_TILESET_DEPENDENT) != 0)
        {
            set_obj_has_special_tileset(otmp, 1);
            otmp->special_tileset = is_levl_use_special_tileset(&levl[x][y]) ? levl[x][y].special_tileset : get_current_cmap_type_index();
        }
    }
    return otmp;
}

struct obj *
mkobj_at(char let, int x, int y, boolean artif)
{
    return mkobj_at_with_flags(let, x, y, TRUE, artif, MAT_NONE, 0L, 0L, 0UL);
}

struct obj *
mksobj_at(int otyp, int x, int y, boolean init, boolean artif)
{
    return mksobj_at_with_flags(otyp, x, y, init, artif, MKOBJ_TYPE_NORMAL, (struct monst*)0, MAT_NONE, 0L, 0L, 0UL);
}

struct obj *
mksobj_found_at(int otyp, int x, int y, boolean init, boolean artif)
{
    return mksobj_at_with_flags(otyp, x, y, init, artif, MKOBJ_TYPE_NORMAL, (struct monst*)0, MAT_NONE, 0L, 0L, MKOBJ_FLAGS_FOUND_THIS_TURN);
}

struct obj*
mksobj_at_with_flags(int otyp, int x, int y, boolean init, boolean artif, int mkobj_type, struct monst *mowner, uchar material, int64_t param, int64_t param2, uint64_t mkflags)
{
    if (!isok(x, y))
        return (struct obj*)0;

    struct obj* otmp;

    otmp = mksobj_with_flags(otyp, init, artif, mkobj_type, mowner, material, param, param2, mkflags);
    if (otmp)
    {
        place_object(otmp, x, y);
        if ((objects[otmp->otyp].oc_flags5 & O5_TILE_IS_TILESET_DEPENDENT) != 0)
        {
            set_obj_has_special_tileset(otmp, 1);
            otmp->special_tileset = is_levl_use_special_tileset(&levl[x][y]) ? levl[x][y].special_tileset : get_current_cmap_type_index();
        }
    }
    return otmp;
}

struct obj *
mksobj_migr_to_species(int otyp, unsigned mflags2, boolean init, boolean artif)
{
    struct obj *otmp;

    otmp = mksobj(otyp, init, artif, FALSE);
    if (otmp) {
        add_to_migration(otmp);
        otmp->owornmask = (int64_t) MIGR_TO_SPECIES;
        otmp->corpsenm = mflags2;
    }
    return otmp;
}


/* mkobj(): select a type of item from a class, use mksobj() to create it */
/* mkobj_type = 0 making contents on the floor, = 1 making box contents, = 2 wishing, = 3 forging */
struct obj*
mkobj(char oclass, boolean artif, int mkobj_type)
{
    return mkobj_with_flags(oclass, TRUE, artif, mkobj_type, (struct monst*)0, MAT_NONE, 0L, 0L, 0UL);
}

struct obj *
mkobj_with_flags(char oclass, boolean init, boolean artif, int mkobj_type, struct monst *mowner, uchar material, int64_t param1, int64_t param2, uint64_t mkflags)
{
    int tprob;
    int i = 0;

    for (int try_ct = 0; try_ct < 20; try_ct++)
    {
        if (oclass == RANDOM_CLASS) {
            const struct icp* iprobs = Is_really_rogue_level(&u.uz)
                ? (const struct icp*)rogueprobs
                : Inhell ? (const struct icp*)hellprobs
                : (const struct icp*)mkobjprobs;

            for (tprob = rnd(100); (tprob -= iprobs->iprob) > 0; iprobs++)
                ;
            oclass = iprobs->iclass;
        }

        i = random_objectid_from_class(oclass, mowner, mkflags);

        if (mkobj_type == 1 && (objects[i].oc_flags2 & O2_CONTAINER)) /* No containers in containers */
            continue;
        else if ((mkflags & MKOBJ_FLAGS_SHOP_ITEM) && (objects[i].oc_flags4 & O4_NO_CLASS_GENERATION_IN_SHOP) && try_ct < 15) /* No inappropriate items for shops */
            continue;
        else
            break;
    }
    return mksobj_with_flags(i, init, artif, mkobj_type, mowner, material, param1, param2, mkflags);
}

int
random_objectid_from_class(char oclass, struct monst *mowner, uint64_t rndflags)
{
    if (oclass < 0 || oclass >= MAX_OBJECT_CLASSES)
    {
        impossible("probtype error, oclass=%d", (int)oclass);
        oclass = WEAPON_CLASS;
    }

    int i = 0;
    boolean also_rare = !!(rndflags & MKOBJ_FLAGS_ALSO_RARE);
    int leveldif = level_difficulty();

    if (oclass == SPBOOK_CLASS && !(rndflags & MKOBJ_FLAGS_NORMAL_SPELLBOOK))
        return random_spellbook_objectid(mowner, rndflags);

    int tryct;
    for (tryct = 0; tryct < 50; tryct++)
    {
        int prob = rnd(1000);
        i = bases[(int)oclass];
        while ((prob -= objects[i].oc_prob) > 0)
            i++;

        if (objects[i].oc_class != oclass || !OBJ_NAME(objects[i]))
        {
            panic("probtype error, oclass=%d i=%d", (int)oclass, i);
            return STRANGE_OBJECT;
        }

        if (objects[i].oc_flags3 & O3_NO_GENERATION)
        {
            i = 0;
            continue; /* new try */
        }

        if (!also_rare && (objects[i].oc_flags4 & O4_RARE) && leveldif < 6 && tryct < 25)
        {
            i = 0;
            continue; /* new try */
        }

        if (!also_rare && (objects[i].oc_flags4 & O4_VERY_RARE) && leveldif < 12 && tryct < 25)
        {
            i = 0;
            continue; /* new try */
        }

        if (oclass == GEM_CLASS && In_hell(&u.uz) && tryct < 25)
        {
            /* Kludge to adjust Gehennom gem probabilities */
            if (i < LUCKSTONE)
            {
                int skip_prob = 99 - (int)objects[i].oc_cost / 5;
                if (rn2(100) < skip_prob)
                    continue;
            }
            else if (i > CLAY_PEBBLE)
            {
                int skip_prob = 100 - (int)objects[i].oc_cost / 2; //At 200 gold, no chance of being skipped
                if (rn2(100) < skip_prob)
                    continue;
            }
            else
            {
                if (rn2(2)) // Balance out skipping probabilities so that non-skipped sections do not become overly prevalent
                    continue;
            }
        }
        break;
    }
    if (tryct >= 50)
    {
        switch ((int)oclass)
        {
        case SPBOOK_CLASS:
            i = SPE_LIGHT;
            break;
        case WAND_CLASS:
            i = WAN_LIGHT;
            break;
        case SCROLL_CLASS:
            i = SCR_LIGHT;
            break;
        case POTION_CLASS:
            i = POT_ENLIGHTENMENT;
            break;
        case WEAPON_CLASS:
            i = LONG_SWORD;
            break;
        case ARMOR_CLASS:
            i = CHAIN_MAIL;
            break;
        case RING_CLASS:
            i = RIN_ADORNMENT;
            break;
        case AMULET_CLASS:
            i = AMULET_VERSUS_POISON;
            break;
        case TOOL_CLASS:
            i = TALLOW_CANDLE;
            break;
        case FOOD_CLASS:
            i = FOOD_RATION;
            break;
        case GEM_CLASS:
            i = WORTHLESS_PIECE_OF_WHITE_GLASS;
            break;
        case MISCELLANEOUS_CLASS:
            i = LEATHER_BELT;
            break;
        case ART_CLASS:
            i = BANNER;
            break;
        case ROCK_CLASS:
            i = BOULDER;
            break;
        default:
            i = bases[(int)oclass];
            break;
        }
    }

    return i;
}

int
random_spellbook_objectid(struct monst *mowner, uint64_t rndflags)
{
    int leveldif = level_difficulty();
    int used_dif = mowner ? mowner->m_lev : leveldif;
    int max_spell_level = max(0, min(12, (used_dif - 1) / 2 + 3));
    int min_spell_level = max(-1, min(6, used_dif / 5 - 2));

    int nonrestrschools = 0;
    int school_id;
    for (school_id = P_FIRST_SPELL; school_id <= P_LAST_SPELL; school_id++)
    {
        if (!P_RESTRICTED(school_id))
            nonrestrschools++;;
    }

    uint64_t knownspellschools = mowner ? mon_known_spell_schools(mowner) : 0UL;
    if (!nonrestrschools || (!mowner && !rn2(2)))
        knownspellschools = 0xFFFFFFFFUL;

    boolean flex_first_school = rn2(2);
    uchar acceptable[SPE_BLANK_PAPER - FIRST_SPELL] = { 0 };
    int round;
    int cnt = 0;
    for (round = 0; round < 5; round++)
    {
        size_t siz = sizeof acceptable;
        memset(&acceptable, 0, siz);
        cnt = 0;
        int i;
        for (i = FIRST_SPELL; i < SPE_BLANK_PAPER; i++)
        {
            boolean mon_knows_spell_school = is_known_spell_school(knownspellschools, objects[i].oc_skill);
            if ((objects[i].oc_spell_level >= min_spell_level || round >= 3)
                && (objects[i].oc_spell_level <= max_spell_level || round >= (flex_first_school ? 2 : 1))
                && (!P_RESTRICTED(objects[i].oc_skill) || mon_knows_spell_school || round >= (flex_first_school ? 1 : 2)))
            {
                boolean alreadyknown = FALSE;
                if (round < 4)
                {
                    alreadyknown = already_learnt_spell_type(i);
                }

                if (!alreadyknown)
                {
                    acceptable[i - FIRST_SPELL] = P_RESTRICTED(objects[i].oc_skill) ? 1 : 3;
                    cnt++;
                }
            }
        }
        if (cnt < 5 && rn2(6 - cnt)) //If very few choices, maybe go to the next round
            continue;

        if (cnt > 0)
            break;
    }

    int id;
    if (cnt == 0 || (cnt < 5 && rn2(6 - cnt)))
        goto random_spellbook_here;
    else if (cnt == 1)
    {
        for (id = 0; id < SPE_BLANK_PAPER - FIRST_SPELL; id++)
        {
            if (acceptable[id])
            {
                if (objects[FIRST_SPELL + id].oc_spell_level < 7 || !rn2(3))
                    return FIRST_SPELL + id;
                else
                    break;
            }
        }
        goto random_spellbook_here;
    }
    else if (cnt >= 2 && cnt <= 10 && rn2(2))
    {
        int nofound = -1;
        int noselected = rn2(cnt);
        for (id = 0; id < SPE_BLANK_PAPER - FIRST_SPELL; id++)
        {
            if (acceptable[id])
            {
                nofound++;
                if (nofound != noselected)
                    continue;
                if (objects[FIRST_SPELL + id].oc_spell_level < 7 || !rn2(3))
                    return FIRST_SPELL + id;
                else
                    break;
            }
        }
        goto random_spellbook_here;
    }

    int totalprob = 0;
    for (id = 0; id < SPE_BLANK_PAPER - FIRST_SPELL; id++)
    {
        if (acceptable[id])
            totalprob += (int)objects[FIRST_SPELL + id].oc_prob * (int)acceptable[id];
    }

    if (totalprob == 0)
        goto random_spellbook_here;

    int roll = rn2(totalprob);
    for (id = 0; id < SPE_BLANK_PAPER - FIRST_SPELL; id++)
    {
        if (acceptable[id])
        {
            int obj_id = FIRST_SPELL + id;
            roll -= (int)objects[obj_id].oc_prob * (int)acceptable[id];
            if(roll < 0)
                return obj_id;
        }
    }

random_spellbook_here:
    return random_objectid_from_class(SPBOOK_CLASS, mowner, rndflags | MKOBJ_FLAGS_NORMAL_SPELLBOOK);
}

static void
mkbox_cnts(struct obj *box)
{
    if (!box)
        return;

    int n;
    struct obj *otmp;

    //box->cobj = (struct obj *) 0; /* Box may have previous contents, such as a coffin corpse */

    if (box->oartifact)
    {
        n = 0;
    }
    else
    {
        switch (box->otyp)
        {
        case ICE_BOX:
            n = 20;
            break;
        case BOOKSHELF:
            n = !rn2(50) ? 8 : level_difficulty() >= 10 ? 5 : 4;
            break;
        case MINE_CART:
            n = !rn2(3) ? 0 : 8; /* At least one third of the mine carts are empty */
            break;
        case WEAPON_RACK:
            n = 4;
            break;
        case GOLDEN_CHEST:
        case CHEST:
            n = is_obj_olocked(box) ? 7 : 5;
            break;
        case LARGE_BOX:
            n = is_obj_olocked(box) ? 5 : 3;
            break;
        case COFFIN:
            n = 3;
            break;
        case SARCOPHAGUS:
            n = 4;
            break;
        case SACK:
        case OILSKIN_SACK:
        case BACKPACK:
        case LEATHER_BAG:
        case ORIENTAL_SILK_SACK:
        case EXPENSIVE_HANDBAG:
        case BAG_OF_WIZARDRY:
        case BAG_OF_TREASURE_HAULING:
        case BAG_OF_THE_GLUTTON:
            /* initial inventory: sack starts out empty */
            if (moves <= 1 && !in_mklev) {
                n = 0;
                break;
            }
            /*FALLTHRU*/
        case QUIVER_OF_INFINITE_ARROWS:
        case POUCH_OF_ENDLESS_BOLTS:
        case BAG_OF_INFINITE_SLING_BULLETS:
        case BAG_OF_HOLDING:
            n = 1;
            break;
        default:
            n = 0;
            break;
        }
    }

    for (n = rn2(n + 1); n > 0; n--) 
    {
        if (box->otyp == ICE_BOX) 
        {
            if (!(otmp = mksobj(CORPSE, TRUE, TRUE, TRUE)))
                continue;
            /* Note: setting age to 0 is correct.  Age has a different
             * from usual meaning for objects stored in ice boxes. -KAA
             */
            otmp->age = 0L;
            if (otmp->timed) 
            {
                (void)stop_timer(ROT_CORPSE, obj_to_any(otmp));
                (void)stop_timer(REVIVE_MON, obj_to_any(otmp));
            }
        }
        else if (box->otyp == BOOKSHELF) 
        {
            if (!rn2(4))
            {
                /* A random catalogue */
                otmp = mksobj_with_flags(SPE_MANUAL, TRUE, FALSE, MKOBJ_TYPE_CONTAINER, (struct monst*)0, MAT_NONE, FIRST_CATALOGUE + rn2(NUM_CATALOGUES), 0L, MKOBJ_FLAGS_PARAM_IS_TITLE);
            }
            else if (rn2(3))
                otmp = mkobj(SCROLL_CLASS, FALSE, TRUE);
            else
                otmp = mkobj(SPBOOK_CLASS, FALSE, TRUE);
        } 
        else if (box->otyp == MINE_CART)
        {
            if (!rn2(2))
            {
                otmp = mksobj(ROCK, TRUE, FALSE, 1); /* Half the contents are just rocks */
            }
            else if (!rn2(2))
            {
                otmp = mksobj(rnd_class(NUGGET_OF_IRON_ORE, NUGGET_OF_MITHRIL_ORE), TRUE, FALSE, 1); /* Lots of ores */
            }
            else
            {
                otmp = mkobj(GEM_CLASS, FALSE, TRUE); /* And some GEM_CLASS stuff in general */
            }
        }
        else if (box->otyp == WEAPON_RACK)
        {
            otmp = mkobj(WEAPON_CLASS, TRUE, TRUE);
        }
        else if (box->otyp == SARCOPHAGUS || box->otyp == COFFIN)
        {
            char item_classes[6] = { COIN_CLASS, GEM_CLASS, MISCELLANEOUS_CLASS, AMULET_CLASS, RING_CLASS, WEAPON_CLASS };
            otmp = mkobj(item_classes[rn2(6)], TRUE, TRUE);
            if (otmp->oclass == COIN_CLASS)
            {
                /* 2.5 x level's usual amount; weight adjusted below */
                otmp->quan = (int64_t)(rnd(level_difficulty() + 2) * rnd(75));
                otmp->owt = weight(otmp);
            }
        }
        else
        {
            int tprob;
            const struct icp *iprobs = boxiprobs;

            for (tprob = rnd(100); (tprob -= iprobs->iprob) > 0; iprobs++)
                ;
            if (!(otmp = mkobj(iprobs->iclass, TRUE, TRUE)))
                continue;

            /* handle a couple of special cases */
            if (otmp->oclass == COIN_CLASS)
            {
                /* 2.5 x level's usual amount; weight adjusted below */
                otmp->quan = (int64_t) (rnd(level_difficulty() + 2) * rnd(75));
                otmp->owt = weight(otmp);
            }
            else
                while (is_rock(otmp))
                {
                    otmp->otyp = rnd_class(DILITHIUM_CRYSTAL, JINXSTONE);
                    otmp->material = objects[otmp->otyp].oc_material;
                    if (otmp->quan > 2L)
                        otmp->quan = 1L;
                    otmp->owt = weight(otmp);
                }

            if (Is_weight_changing_bag(box)) 
            {
                if (Is_mbag(otmp)) 
                {
                    otmp->otyp = SACK;
                    otmp->material = objects[otmp->otyp].oc_material;
                    otmp->enchantment = 0;
                    otmp->special_quality = 0;
                    otmp->charges = 0;
                    otmp->speflags = 0;
                    otmp->owt = weight(otmp);
                } 
                else
                {
                    while (otmp->otyp == WAN_CANCELLATION)
                    {
                        otmp->otyp = rnd_class(WAN_LIGHT, WAN_LIGHTNING);
                        otmp->material = objects[otmp->otyp].oc_material;
                    }
                    if (otmp->otyp == WAN_DISJUNCTION) /* We can't replace disjunction because it is an artifact, so it has zero charges instead */
                        otmp->charges = 0;
                }
            }
        }
        (void) add_to_container(box, otmp);
    }
}

/* select a random, common monster type, usually for a corpse */
int
rndmonnum(void)
{
    struct permonst *ptr;
    int i;
    uint64_t excludeflags;
    uint64_t requiredflags;
    int trycnt = 0;

    /* Plan A: get a level-appropriate common monster */
    ptr = rndmonst();
    if (ptr)
        return monsndx(ptr);

    /* Plan B: get any common monster */
    excludeflags = G_UNIQ | G_NOGEN | (Inhell ? G_NOHELL : G_HELL) | (In_mines(&u.uz) ? G_NOMINES : 0);
    requiredflags = In_modron_level(&u.uz) ? G_MODRON : In_bovine_level(&u.uz) ? G_YACC : 0UL;
    do {
        if(trycnt < 10 && In_modron_level(&u.uz))
            i = rn1(PM_MODRON_PENTADRONE - PM_MODRON_MONODRONE + 1, PM_MODRON_MONODRONE);
        else if (trycnt < 10 && In_bovine_level(&u.uz))
            i = !rn2(3) ? PM_HELL_BOVINE : !rn2(2) ? PM_MINOTAUR : PM_BISON;
        else
            i = rn1(SPECIAL_PM - LOW_PM, LOW_PM);
        ptr = &mons[i];
        trycnt++;
        if (trycnt == 25)
        {
            excludeflags = G_UNIQ | G_NOGEN;
            requiredflags = 0UL;
        }
    } while (trycnt < 50 &&
        (ptr->geno & excludeflags) != 0UL &&
        (requiredflags != 0UL && (ptr->geno & requiredflags) == 0UL)
        );

    return i;
}

void
copy_oextra(struct obj *obj2, struct obj *obj1)
{
    if (!obj2 || !obj1 || !obj1->oextra)
        return;

    if (!obj2->oextra)
        obj2->oextra = newoextra();
    if (has_oname(obj1))
        oname(obj2, ONAME(obj1));
    if (has_uoname(obj1))
        uoname(obj2, UONAME(obj1));
    if (has_omonst(obj1))
    {
        if (!OMONST(obj2))
            newomonst(obj2);
        if (OMONST(obj2))
        {
            (void)memcpy((genericptr_t)OMONST(obj2),
                (genericptr_t)OMONST(obj1), sizeof(struct monst));
            OMONST(obj2)->mextra = (struct mextra*) 0;
            OMONST(obj2)->nmon = (struct monst*) 0;
            OMONST(obj2)->m_id = context.ident++;
            if (!OMONST(obj2)->m_id) /* ident overflowed */
                OMONST(obj2)->m_id = context.ident++;
            if (OMONST(obj1)->mextra)
                copy_mextra(OMONST(obj2), OMONST(obj1));
        }
    }
    if (has_omid(obj1)) 
    {
        if (!OMID(obj2))
            newomid(obj2);
        if(OMID(obj2))
            (void) memcpy((genericptr_t) OMID(obj2), (genericptr_t) OMID(obj1),
                      sizeof (unsigned));
    }
    if (has_olong(obj1)) {
        if (!OLONG(obj2))
            newolong(obj2);
        if(OLONG(obj2))
            (void) memcpy((genericptr_t) OLONG(obj2), (genericptr_t) OLONG(obj1),
                      sizeof (int64_t));
    }
    if (has_omailcmd(obj1)) {
        new_omailcmd(obj2, OMAILCMD(obj1));
    }
}

/*
 * Split obj so that it gets size gets reduced by num. The quantity num is
 * put in the object structure delivered by this call.  The returned object
 * has its wornmask cleared and is positioned just following the original
 * in the nobj chain (and nexthere chain when on the floor).
 */
struct obj *
splitobj(struct obj *obj, int64_t num)
{
    struct obj *otmp;

    if (obj->cobj || num <= 0L || obj->quan <= num)
    {
        panic("splitobj: num=%ld, quan=%ld", num, obj->quan); /* can't split containers */
        return (struct obj*)0;
    }
    otmp = newobj();
    *otmp = *obj; /* copies whole structure */
    otmp->oextra = (struct oextra *) 0;
    otmp->o_id = nextoid(obj, otmp);
    otmp->timed = 0;                  /* not timed, yet */
    set_obj_lamplit(otmp, 0);                /* ditto */
    set_obj_makingsound(otmp, 0);            /* ditto */
    otmp->owornmask = 0L;             /* new object isn't worn */
    obj->quan -= num;
    obj->owt = weight(obj);
    otmp->quan = num;
    otmp->owt = weight(otmp); /* -= obj->owt ? */

    context.objsplit.parent_oid = obj->o_id;
    context.objsplit.child_oid = otmp->o_id;
    obj->nobj = otmp;
    /* Only set nexthere when on the floor, nexthere is also used */
    /* as a back pointer to the container object when contained. */
    if (obj->where == OBJ_FLOOR)
        obj->nexthere = otmp;
    copy_oextra(otmp, obj);
    if (has_omid(otmp))
        free_omid(otmp); /* only one association with m_id*/
    if (is_obj_unpaid(obj))
        splitbill(obj, otmp);
    if (obj->timed)
        obj_split_timers(obj, otmp);
    if (obj_sheds_light(obj))
        obj_split_light_source(obj, otmp);
    if (obj_has_sound_source(obj))
        obj_split_sound_source(obj, otmp);
    return otmp;
}

/* when splitting a stack that has o_id-based shop prices, pick an
   o_id value for the new stack that will maintain the same price */
static unsigned
nextoid(struct obj *oldobj, struct obj *newobj)
{
    int olddif, newdif, trylimit = 256; /* limit of 4 suffices at present */
    unsigned oid = context.ident - 1; /* loop increment will reverse -1 */

    olddif = oid_price_adjustment(oldobj, oldobj->o_id);
    do {
        ++oid;
        if (!oid) /* avoid using 0 (in case value wrapped) */
            ++oid;
        newdif = oid_price_adjustment(newobj, oid);
    } while (newdif != olddif && --trylimit >= 0);
    context.ident = oid + 1; /* ready for next new object */
    return oid;
}

/* try to find the stack obj was split from, then merge them back together;
   returns the combined object if unsplit is successful, null otherwise */
struct obj *
unsplitobj(struct obj *obj)
{
    unsigned target_oid = 0;
    struct obj *oparent = 0, *ochild = 0, *list = 0;

    /*
     * We don't operate on floor objects (we're following o->nobj rather
     * than o->nexthere), on free objects (don't know which list to use when
     * looking for obj's parent or child), on bill objects (too complicated,
     * not needed), or on buried or migrating objects (not needed).
     * [This could be improved, but at present additional generality isn't
     * necessary.]
     */
    switch (obj->where) {
    case OBJ_FREE:
    case OBJ_FLOOR:
    case OBJ_ONBILL:
    case OBJ_MEMORY:
    case OBJ_MIGRATING:
    case OBJ_BURIED:
    default:
        return (struct obj *) 0;
    case OBJ_INVENT:
        list = invent;
        break;
    case OBJ_MINVENT:
        list = obj->ocarry->minvent;
        break;
    case OBJ_CONTAINED:
        list = obj->ocontainer->cobj;
        break;
    case OBJ_MAGIC:
        list = magic_objs;
        break;
    }

    /* first try the expected case; obj is split from another stack */
    if (obj->o_id == context.objsplit.child_oid) {
        /* parent probably precedes child and will require list traversal */
        ochild = obj;
        target_oid = context.objsplit.parent_oid;
        if (obj->nobj && obj->nobj->o_id == target_oid)
            oparent = obj->nobj;
    } else if (obj->o_id == context.objsplit.parent_oid) {
        /* alternate scenario: another stack was split from obj;
           child probably follows parent and will be found here */
        oparent = obj;
        target_oid = context.objsplit.child_oid;
        if (obj->nobj && obj->nobj->o_id == target_oid)
            ochild = obj->nobj;
    }
    /* if we have only half the split, scan obj's list to find other half */
    if (ochild && !oparent) {
        /* expected case */
        for (obj = list; obj; obj = obj->nobj)
            if (obj->o_id == target_oid) {
                oparent = obj;
                break;
            }
    } else if (oparent && !ochild) {
        /* alternate scenario */
        for (obj = list; obj; obj = obj->nobj)
            if (obj->o_id == target_oid) {
                ochild = obj;
                break;
            }
    }
    /* if we have both parent and child, try to merge them;
       if successful, return the combined stack, otherwise return null */
    if(oparent && ochild)
        debugprint("unsplitobj: %d", ochild->otyp);
    return (oparent && ochild && merged(&oparent, &ochild)) ? oparent : 0;
}

/* reset splitobj()/unsplitobj() context */
void
clear_splitobjs(void)
{
    context.objsplit.parent_oid = context.objsplit.child_oid = 0;
}

/*
 * Insert otmp right after obj in whatever chain(s) it is on.  Then extract
 * obj from the chain(s).  This function does a literal swap.  It is up to
 * the caller to provide a valid context for the swap.  When done, obj will
 * still exist, but not on any chain.
 *
 * Note:  Don't use use obj_extract_self() -- we are doing an in-place swap,
 * not actually moving something.
 */
void
replace_object(struct obj *obj, struct obj *otmp)
{
    debugprint("replace_object: otyp=%d, where=%d", obj->otyp, obj->where);
    otmp->where = obj->where;
    switch (obj->where) {
    case OBJ_FREE:
        /* do nothing */
        break;
    case OBJ_INVENT:
        otmp->nobj = obj->nobj;
        obj->nobj = otmp;
        extract_nobj(obj, &invent);
        break;
    case OBJ_CONTAINED:
        otmp->nobj = obj->nobj;
        otmp->ocontainer = obj->ocontainer;
        obj->nobj = otmp;
        extract_nobj(obj, &obj->ocontainer->cobj);
        break;
    case OBJ_MINVENT:
        otmp->nobj = obj->nobj;
        otmp->ocarry = obj->ocarry;
        obj->nobj = otmp;
        extract_nobj(obj, &obj->ocarry->minvent);
        break;
    case OBJ_FLOOR:
        otmp->nobj = obj->nobj;
        otmp->nexthere = obj->nexthere;
        otmp->ox = obj->ox;
        otmp->oy = obj->oy;
        obj->nobj = otmp;
        obj->nexthere = otmp;
        extract_nobj(obj, &fobj);
        extract_nexthere(obj, &level.objects[obj->ox][obj->oy]);
        break;
    case OBJ_MEMORY:
        otmp->nobj = obj->nobj;
        otmp->nexthere = obj->nexthere;
        otmp->ox = obj->ox;
        otmp->oy = obj->oy;
        obj->nobj = otmp;
        obj->nexthere = otmp;
        extract_nobj(obj, &memoryobjs);
        extract_nexthere(obj, &level.locations[obj->ox][obj->oy].hero_memory_layers.memory_objchn);
        update_last_memoryobj();
        break;
    case OBJ_MAGIC:
        otmp->nobj = obj->nobj;
        obj->nobj = otmp;
        extract_nobj(obj, &magic_objs);
        break;
    default:
        panic("replace_object: obj position: otyp=%d, where=%d", obj->otyp, obj->where);
        break;
    }
}

/* is 'obj' inside a container whose contents aren't known?
   if so, return the outermost container meeting that criterium */
struct obj *
unknwn_contnr_contents(struct obj *obj)
{
    struct obj *result = 0, *parent;

    while (obj->where == OBJ_CONTAINED) {
        parent = obj->ocontainer;
        if (!is_obj_cknown(parent))
            result = parent;
        obj = parent;
    }
    return result;
}

/*
 * Create a dummy duplicate to put on shop bill.  The duplicate exists
 * only in the billobjs chain.  This function is used when a shop object
 * is being altered, and a copy of the original is needed for billing
 * purposes.  For example, when eating, where an interruption will yield
 * an object which is different from what it started out as; the "I x"
 * command needs to display the original object.
 *
 * The caller is responsible for checking is_obj_unpaid(otmp) and
 * costly_spot(u.ux, u.uy).  This function will make otmp no charge.
 *
 * Note that check_unpaid_usage() should be used instead for partial
 * usage of an object.
 */
void
bill_dummy_object(struct obj *otmp)
{
    struct obj *dummy;
    int64_t cost = 0L;

    if (is_obj_unpaid(otmp)) {
        cost = unpaid_cost(otmp, FALSE);
        debugprint_pos();
        subfrombill(otmp, shop_keeper(*u.ushops));
    }
    dummy = newobj();
    *dummy = *otmp;
    dummy->oextra = (struct oextra *) 0;
    dummy->where = OBJ_FREE;
    dummy->o_id = context.ident++;
    if (!dummy->o_id)
        dummy->o_id = context.ident++; /* ident overflowed */
    dummy->timed = 0;
    copy_oextra(dummy, otmp);
    if (has_omid(dummy))
        free_omid(dummy); /* only one association with m_id*/
    set_obj_lamplit(dummy, 0);
    set_obj_makingsound(dummy, 0);
    dummy->owornmask = 0L; /* dummy object is not worn */
    addtobill(dummy, FALSE, TRUE, TRUE);
    if (cost)
        alter_cost(dummy, -cost);
    /* no_charge is only valid for some locations */
    set_obj_no_charge(otmp,
        (otmp->where == OBJ_FLOOR || otmp->where == OBJ_CONTAINED || otmp->where == OBJ_MAGIC) ? 1 : 0);
    set_obj_unpaid(otmp, 0);
    return;
}

struct obj*
memory_dummy_object(struct obj *otmp)
{
    if (!otmp)
        return (struct obj*)0;

    struct obj* dummy;
    int x = otmp->ox, y = otmp->oy;

    if (!isok(x, y))
        return (struct obj*)0;

    dummy = newobj();
    *dummy = *otmp;
    dummy->nobj = (struct obj*)0; /* set nobj to zero; this is just a copy */
    dummy->cobj = (struct obj*)0;
    add_memory_object_contents(dummy, otmp);
    dummy->nexthere = (struct obj*)0;
    dummy->oextra = (struct oextra*)0;
    dummy->where = OBJ_FREE;
    dummy->o_id_memory = otmp->o_id;
    dummy->o_id = context.ident++;
    if (!dummy->o_id)
        dummy->o_id = context.ident++; /* ident overflowed */
    dummy->timed = 0;
    set_obj_lamplit(dummy, 0);
    set_obj_makingsound(dummy, 0);
    set_obj_unpaid(dummy, 0);
    if (is_obj_lamplit(otmp))
    {
        int64_t burnleft = obj_light_burn_time_left(otmp);

        dummy->item_flags |= ITEM_FLAGS_MEMORY_OBJECT_LAMPLIT;
        if (burnleft > 0)
            dummy->age = burnleft; /* fuel left as seen; a copy has no burn timer */
    }
    /* Insurance not to copy insane bits */
    set_obj_in_use(dummy, 0);
    set_obj_bypass(dummy, 0);
    set_obj_nomerge(dummy, 0);
    copy_oextra(dummy, otmp);
    if (has_omid(dummy))
        free_omid(dummy); /* only one association with m_id*/
    dummy->owornmask = 0L; /* dummy object is not worn */
    obj_clear_found(dummy);
    reset_object_origin_coordinates(dummy);

    /* Add to memoryobjs chain */
    add_to_memoryobjs(dummy);

    /* Add to nexthere memory */
    if (!level.locations[x][y].hero_memory_layers.memory_objchn)
    {
        level.locations[x][y].hero_memory_layers.memory_objchn = dummy;
    }
    else
    {
        /* Do for to preserve order */
        // dummy->nexthere = level.locations[x][y].hero_memory_layers.memory_objchn;
        // level.locations[x][y].hero_memory_layers.memory_objchn = dummy;
        for (struct obj* last_obj = level.locations[x][y].hero_memory_layers.memory_objchn; last_obj; last_obj = last_obj->nexthere)
        {
            if (last_obj->nexthere == (struct obj*)0)
            {
                last_obj->nexthere = dummy;
                break;
            }
        }
    }

    return dummy;
}

void
add_memory_object_contents(struct obj *memory_obj, struct obj *orig_obj)
{
    if (!memory_obj || !orig_obj || !orig_obj->cobj)
        return;

    struct obj* dummy;

    for (struct obj* otmp = orig_obj->cobj; otmp; otmp = otmp->nobj)
    {
        dummy = newobj();
        *dummy = *otmp;
        dummy->nobj = (struct obj*)0;
        dummy->cobj = (struct obj*)0; /* no contains of containers in memory */
        dummy->nexthere = (struct obj*)0;
        dummy->oextra = (struct oextra*)0;
        dummy->where = OBJ_CONTAINED;
        dummy->ocontainer = memory_obj;
        dummy->o_id_memory = otmp->o_id;
        dummy->o_id = context.ident++;
        if (!dummy->o_id)
            dummy->o_id = context.ident++; /* ident overflowed */
        dummy->timed = 0;
        set_obj_lamplit(dummy, 0);
        set_obj_makingsound(dummy, 0);
        set_obj_unpaid(dummy, 0);
        if (is_obj_lamplit(otmp))
        {
            int64_t burnleft = obj_light_burn_time_left(otmp);

            dummy->item_flags |= ITEM_FLAGS_MEMORY_OBJECT_LAMPLIT;
            if (burnleft > 0)
                dummy->age = burnleft; /* fuel left as seen; a copy has no burn timer */
        }
        copy_oextra(dummy, otmp);
        if (has_omid(dummy))
            free_omid(dummy); /* only one association with m_id*/
        dummy->owornmask = 0L; /* dummy object is not worn */

        /* Add to cobj memory */
        if (!memory_obj->cobj)
        {
            memory_obj->cobj = dummy;
        }
        else
        {
            /* Do for to preserve order */
            // dummy->nexthere = level.locations[x][y].hero_memory_layers.memory_objchn;
            // level.locations[x][y].hero_memory_layers.memory_objchn = dummy;
            for (struct obj* last_obj = memory_obj->cobj; last_obj; last_obj = last_obj->nobj)
            {
                if (last_obj->nobj == (struct obj*)0)
                {
                    last_obj->nobj = dummy;
                    break;
                }
            }
        }
    }
}

void
add_to_memoryobjs(struct obj *obj)
{
    if (obj->where != OBJ_FREE)
    {
        panic("add_to_memoryobjs: obj not free");
        return;
    }
    if (obj->timed)
        obj_stop_timers(obj);

    /* These need to be added to the end of the chain */
    if (!lastmemoryobj) /* Should mean that memoryobjs = 0 */
    {
        obj->nobj = memoryobjs; /* Just in case that an object is not lost */
        memoryobjs = obj;
    }
    else
    {
        lastmemoryobj->nobj = obj;
        lastmemoryobj = obj;
        obj->nobj = 0;
    }
    //obj->nobj = memoryobjs;
    //memoryobjs = obj;
    obj->where = OBJ_MEMORY;
}

void
clear_memoryobjs(void)
{
    struct obj* obj; // , * contained_obj;
    debugprint("clear_memoryobjs");
    //context.suppress_container_deletion_warning = 1;
    while ((obj = memoryobjs) != 0) {
        obj_extract_self(obj);
        //while ((contained_obj = obj->cobj) != 0) {
        //    obj_extract_self(contained_obj);
        //    obfree(contained_obj, (struct obj*)0);
        //}
        obfree(obj, (struct obj*)0);
    }
    //context.suppress_container_deletion_warning = 0;
    memoryobjs = 0;
    lastmemoryobj = 0;
}

void
clear_hero_object_memory_at(int x, int y)
{
    if (isok(x, y))
    {
        /* Just in case */
        level.locations[x][y].hero_memory_layers.layer_glyphs[LAYER_OBJECT] = NO_GLYPH;
        level.locations[x][y].hero_memory_layers.layer_gui_glyphs[LAYER_OBJECT] = NO_GLYPH;
        level.locations[x][y].hero_memory_layers.layer_glyphs[LAYER_COVER_OBJECT] = NO_GLYPH;
        level.locations[x][y].hero_memory_layers.layer_gui_glyphs[LAYER_COVER_OBJECT] = NO_GLYPH;
        level.locations[x][y].hero_memory_layers.o_id = 0;

        //context.suppress_container_deletion_warning = 1;

        /* Clear actual memory objects */
        struct obj* obj; // , * contained_obj;
        while ((obj = level.locations[x][y].hero_memory_layers.memory_objchn) != 0)
        {
            obj_extract_self(obj);
            //while ((contained_obj = obj->cobj) != 0) {
            //    obj_extract_self(contained_obj);
            //    dealloc_obj(contained_obj);
            //}
            obfree(obj, (struct obj*)0);
        }
        //context.suppress_container_deletion_warning = 0;
    }
}

/* alteration types; must match COST_xxx macros in hack.h */
static const char *const alteration_verbs[] = {
    "cancel", "drain", "uncharge", "unbless", "uncurse", "disenchant",
    "degrade", "dilute", "erase", "burn", "neutralize", "destroy", "splatter",
    "bite", "open", "break the lock on", "rust", "rot", "tarnish"
};

/* possibly bill for an object which the player has just modified */
void
costly_alteration(struct obj *obj, int alter_type)
{
    xchar ox, oy;
    char objroom;
    boolean set_bknown;
    const char *those, *them;
    struct monst *shkp = 0;

    if (alter_type < 0 || alter_type >= SIZE(alteration_verbs))
    {
        impossible("invalid alteration type (%d)", alter_type);
        alter_type = 0;
    }

    ox = oy = 0;    /* lint suppression */
    objroom = '\0'; /* ditto */
    if (carried(obj) || obj->where == OBJ_FREE)
    {
        /* OBJ_FREE catches obj_no_longer_held()'s transformation
           of crysknife back into worm tooth; the object has been
           removed from inventory but not necessarily placed at
           its new location yet--the unpaid flag will still be set
           if this item is owned by a shop */
        if (!is_obj_unpaid(obj))
            return;
    }
    else 
    {
        /* this get_obj_location shouldn't fail, but if it does,
           use hero's location */
        if (!get_obj_location(obj, &ox, &oy, CONTAINED_TOO))
            ox = u.ux, oy = u.uy;
        if (!costly_spot(ox, oy))
            return;
        objroom = *in_rooms(ox, oy, SHOPBASE);
        /* if no shop cares about it, we're done */
        if (!billable(&shkp, obj, objroom, FALSE))
            return;
    }

    if (obj->quan == 1L)
        those = "that", them = "it";
    else
        those = "those", them = "them";

    /* when shopkeeper describes the object as being uncursed or unblessed
       hero will know that it is now uncursed; will also make the feedback
       from `I x' after bill_dummy_object() be more specific for this item */
    set_bknown = (alter_type == COST_UNCURS || alter_type == COST_UNBLSS);

    switch (obj->where) 
    {
    case OBJ_FREE: /* obj_no_longer_held() */
    case OBJ_INVENT:
        if (set_bknown)
            set_obj_bknown(obj, 1);
        boolean didtalk = FALSE;
        if (iflags.using_gui_sounds)
        {
            debugprint_pos();
            char* o_shop = in_rooms(u.ux, u.uy, SHOPBASE);
            shkp = shop_keeper(*o_shop);
            debugprint_pos();
            if (is_obj_unpaid(obj) && shkp && inhishop(shkp) && is_obj_on_shk_bill(obj, shkp) && costly_spot(u.ux, u.uy))
            {
                //play_voice_shopkeeper_simple_line(shkp, obj->quan == 1L ? SHOPKEEPER_LINE_YOU_ALTER_THAT_YOU_PAY_FOR_IT : SHOPKEEPER_LINE_YOU_ALTER_THOSE_YOU_PAY_FOR_THEM);
                play_voice_shopkeeper_costly_alteration(shkp, obj, alter_type);
                verbalize_ex(ATR_NONE, CLR_MSG_TALK_ANGRY, "You %s %s, you pay for %s!", alteration_verbs[alter_type], those, them);
                didtalk = TRUE;
            }
        }

        if(!didtalk)
            verbalize_ex(ATR_NONE, CLR_MSG_TALK_ANGRY, "You %s %s %s, you pay for %s!",
                      alteration_verbs[alter_type], those, simpleonames(obj),
                      them);

        obj->speflags |= SPEFLAGS_ADDED_TO_YOUR_BILL;
        bill_dummy_object(obj);
        break;
    case OBJ_FLOOR:
        if (set_bknown)
            set_obj_bknown(obj, 1);
        if (costly_spot(u.ux, u.uy) && objroom == *u.ushops) 
        {
            objroom = *in_rooms(ox, oy, SHOPBASE);
            if (billable(&shkp, obj, objroom, FALSE) && shkp)
            {
                //play_voice_shopkeeper_simple_line(shkp, obj->quan == 1L ? SHOPKEEPER_LINE_YOU_ALTER_THAT_YOU_PAY_FOR_IT : SHOPKEEPER_LINE_YOU_ALTER_THOSE_YOU_PAY_FOR_THEM);
                play_voice_shopkeeper_costly_alteration(shkp, obj, alter_type);
                verbalize_ex(ATR_NONE, CLR_MSG_TALK_ANGRY, "You %s %s, you pay for %s!",
                    alteration_verbs[alter_type], those, them);
                obj->speflags |= SPEFLAGS_ADDED_TO_YOUR_BILL;
            }
            bill_dummy_object(obj);
        } 
        else 
        {
            (void) stolen_value(obj, ox, oy, FALSE, FALSE);
        }
        break;
    }
}

static
uint64_t mkobj_ownerflags(struct monst *mtmp)
{
    if (!mtmp)
        return 0UL;

    aligntyp alignment = mon_aligntyp(mtmp);
    uint64_t mkflags = 0UL;
    if (alignment == A_NONE || is_mercenary(mtmp->data) || is_mon_isgd(mtmp))
        mkflags |= MKOBJ_FLAGS_OWNER_IS_NONALIGNED;
    else if (alignment == A_LAWFUL)
        mkflags |= MKOBJ_FLAGS_OWNER_IS_LAWFUL;
    else if (alignment == A_NEUTRAL)
        mkflags |= MKOBJ_FLAGS_OWNER_IS_NEUTRAL;
    else if (alignment == A_CHAOTIC)
        mkflags |= MKOBJ_FLAGS_OWNER_IS_CHAOTIC;

    if (is_demon(mtmp->data))
        mkflags |= MKOBJ_FLAGS_OWNER_IS_DEMON;

    return mkflags;
}

/* These are the classes where dknown is zero by default! */
static const char dknowns[] = { WAND_CLASS,   RING_CLASS, POTION_CLASS, ARMOR_CLASS, MISCELLANEOUS_CLASS, REAGENT_CLASS,
                                SCROLL_CLASS, GEM_CLASS,  SPBOOK_CLASS,
                                WEAPON_CLASS, TOOL_CLASS, FOOD_CLASS, 0 };

/* mksobj(): create a specific type of object */
/* mkobj_type = 0 making contents on the floor, = 1 making box contents, = 2 wishing, = 3 forging */
struct obj*
mksobj(int otyp, boolean init, boolean artif, int mkobj_type)
{
    return mksobj_with_flags(otyp, init, artif, mkobj_type, (struct monst*)0, MAT_NONE, 0L, 0L, 0UL);
}

struct obj*
mksobj_ex(int otyp, boolean init, boolean artif, int mkobj_type, struct monst *mowner, uchar material)
{
    return mksobj_with_flags(otyp, init, artif, mkobj_type, mowner, material, 0L, 0L, 0UL);
}

/*
 * Parameters:
 *   mkobj_type: Note: mkobj_type >= 2 does not randomly generate unrequested special characteristics
 */
struct obj *
mksobj_with_flags(int otyp, boolean init, boolean artif, int mkobj_type, struct monst *mowner, uchar material, int64_t param, int64_t param2, uint64_t mkflags)
{
    int mndx, tryct;
    struct obj *otmp;
    char let = objects[otyp].oc_class;
    boolean forcemythic = (mkflags & MKOBJ_FLAGS_FORCE_MYTHIC_OR_LEGENDARY) != 0;
    boolean forcelegendary = (mkflags & MKOBJ_FLAGS_FORCE_LEGENDARY) != 0;
    boolean forcebasematerial = (mkflags & MKOBJ_FLAGS_FORCE_BASE_MATERIAL) != 0 || mkobj_type > MKOBJ_RANDOM_PROPERTY_MAX_TYPE;
    boolean param_is_spquality = (mkflags & MKOBJ_FLAGS_PARAM_IS_SPECIAL_QUALITY) != 0;
    boolean param_is_mnum = (mkflags & MKOBJ_FLAGS_PARAM_IS_MNUM) != 0;
    boolean foundthisturn = (mkflags & MKOBJ_FLAGS_FOUND_THIS_TURN) != 0;
    uint64_t excludedtitles = 0UL, excludedtitles2 = 0UL;
    if (mkflags & MKOBJ_FLAGS_PARAM_IS_EXCLUDED_INDEX_BITS)
    {
        excludedtitles = (uint64_t)param;
        excludedtitles2 = (uint64_t)param2;
    }
    if (mowner)
    {
        mkflags |= mkobj_ownerflags(mowner);
    }
    boolean no_celestial_or_primordial = (mkflags & MKOBJ_FLAGS_OWNER_IS_DEMON) != 0;
    otmp = newobj();
    *otmp = zeroobj;
    otmp->age = monstermoves;
    otmp->o_id = context.ident++;
    if (!otmp->o_id)
        otmp->o_id = context.ident++; /* ident overflowed */
    otmp->quan = 1L;
    otmp->oclass = let;
    otmp->otyp = otyp;
    otmp->where = OBJ_FREE;
    otmp->glyph = NO_GLYPH;
    otmp->gui_glyph = NO_GLYPH;
    set_obj_dknown(otmp, index(dknowns, let) ? 0 : 1);
    if ((otmp->otyp >= ELVEN_SHIELD && otmp->otyp <= ORCISH_SHIELD)
        || otmp->otyp == SHIELD_OF_REFLECTION
        || objects[otmp->otyp].oc_merge)
        set_obj_dknown(otmp, 0);
    if (!objects[otmp->otyp].oc_uses_known)
        set_obj_known(otmp, 1);
    set_obj_lknown(otmp, 0);
    set_obj_tknown(otmp, 0);
    set_obj_cknown(otmp, (objects[otmp->otyp].oc_flags4 & O4_CONTAINER_CONTENTS_VISIBLE) ? 1 : 0);
    otmp->corpsenm = NON_PM;
    otmp->material = material > 0 ? material : forcebasematerial ? objects[otyp].oc_material : get_otyp_initial_material(otyp);
    otmp->elemental_enchantment = 0;
    otmp->exceptionality = 0;
    otmp->mythic_prefix = 0;
    otmp->mythic_suffix = 0;
    otmp->cooldownleft = 0;
    otmp->repowerleft = 0;
    otmp->invokeleft = 0;
    set_obj_blessed(otmp, 0);
    set_obj_lamplit(otmp, 0);
    set_obj_makingsound(otmp, 0);
    otmp->special_quality = 0;
    set_obj_has_special_tileset(otmp, 0);
    otmp->special_tileset = 0;
    otmp->cobj = (struct obj*)0;

    if ((objects[otmp->otyp].oc_flags4 & O4_CONTAINER_HAS_LID) && (mkflags & MKOBJ_FLAGS_OPEN_COFFIN))
        otmp->speflags |= SPEFLAGS_LID_OPENED;

    if (mkobj_type == MKOBJ_TYPE_NPC_SELLING)
        otmp->speflags |= SPEFLAGS_INTENDED_FOR_SALE;

    if(foundthisturn)
        obj_set_found(otmp);

    int leveldiff = level_difficulty();
    /* Change type before init if need be*/
    if (mkobj_type == MKOBJ_TYPE_NORMAL && (In_mines(&u.uz) || leveldiff < 10) && !Reflecting && Luck > -5)
    {
        if ((otyp == FROST_HORN && !Cold_immunity && !Improved_cold_resistance) || (otyp == FIRE_HORN && !Fire_immunity && !Improved_fire_resistance))
        {
            otmp->otyp = !rn2(3) ? HORN_OF_CHAOS : !rn2(2) ? BRASS_HORN : TOOLED_HORN;
            otmp->material = objects[otmp->otyp].oc_material;
        }
        else if ((otmp->otyp == WAN_COLD && !Cold_immunity && !Improved_cold_resistance) || (otmp->otyp == WAN_FIRE && !Fire_immunity && !Improved_fire_resistance) || (otmp->otyp == WAN_LIGHTNING && !Shock_immunity && !Improved_shock_resistance))
        {
            otmp->otyp = !rn2(3) ? WAN_STRIKING : !rn2(2) ? WAN_DIGGING : WAN_SPEED_MONSTER;
            otmp->material = objects[otmp->otyp].oc_material;
        }
    }
    
    if (mkobj_type == MKOBJ_TYPE_NORMAL && !Inhell && !Reflecting && Luck > -5) /* No instadeath wands on floor ever, except in Gehennom, with bad luck, or with reflection and appropriate resistances */
    {
        if ((otmp->otyp == WAN_DEATH && !Death_resistance) || (otmp->otyp == WAN_DISINTEGRATION && !Disint_resistance) || (otmp->otyp == WAN_PETRIFICATION && !Stone_resistance))
        {
            otmp->otyp = !rn2(2) ? WAN_LIGHTNING : WAN_FIRE;
            otmp->material = objects[otmp->otyp].oc_material;
        }
    }

    if ((mkobj_type == MKOBJ_TYPE_INITIAL && !discover) || ((mkobj_type == MKOBJ_TYPE_NORMAL || mkobj_type == MKOBJ_TYPE_CONTAINER) && (depth(&u.uz) == 1 || depth(&u.uz) == 2 || leveldiff < 5) && Luck < 5))
    {
        if (otmp->otyp == WAN_WISHING)
        {
            otmp->otyp = WAN_POLYMORPH;
            otmp->material = objects[otmp->otyp].oc_material;
        }
    }

    /* Initialize */
    if (init) 
    {
        /* quantity */
        if(objects[otmp->otyp].oc_merge && !is_obj_unique(otmp))
            otmp->quan = get_multigen_quan(objects[otmp->otyp].oc_multigen_type);

        /* charges if any */
        if (objects[otmp->otyp].oc_charged)
            otmp->charges = get_obj_init_charge(otmp);

        /* alternative appearance */
        if ((objects[otmp->otyp].oc_flags5 & O5_HAS_ALTERNATIVE_APPEARANCE) != 0)
        {
            if (rn2(2))
                otmp->speflags |= SPEFLAGS_ALTERNATIVE_APPEARANCE;
        }

        switch (let) {
        case WEAPON_CLASS:
            //otmp->quan = get_multigen_quan(objects[otmp->otyp].oc_multigen_type);// is_multigen(otmp) ? (int64_t) rn1(6, 6) : 1L;
            if (!rn2(11) && !is_cursed_magic_item(otmp))
            {
                otmp->enchantment = rne(3);
                set_obj_blessed(otmp, rn2(2));
            } 
            else if (!rn2(10) || is_cursed_magic_item(otmp)) 
            {
                curse(otmp);
                otmp->enchantment = -rne(3);
            } 
            else
                blessorcurse(otmp, 10);

            if (mkobj_type <= MKOBJ_RANDOM_PROPERTY_MAX_TYPE && is_poisonable(otmp) && !rn2(100) && !(objects[otmp->otyp].oc_flags2 & O2_GENERATED_DEATH_OR_COLD_ENCHANTED))
                set_obj_opoisoned(otmp, 1);
            else if (is_elemental_enchantable(otmp) && ((objects[otmp->otyp].oc_flags2 & O2_GENERATED_DEATH_OR_COLD_ENCHANTED) || (mkobj_type <= MKOBJ_RANDOM_PROPERTY_MAX_TYPE && leveldiff > 4 && (is_multigen(otmp) ? !rn2(40) : !rn2(160)))))
            {
                if (is_death_enchantable(otmp) && ((objects[otmp->otyp].oc_flags2 & O2_GENERATED_DEATH_OR_COLD_ENCHANTED) || (mkobj_type <= MKOBJ_RANDOM_PROPERTY_MAX_TYPE && leveldiff > 16 && !rn2(10))))
                {
                    otmp->elemental_enchantment = DEATH_ENCHANTMENT;
                    if (is_multigen(otmp))
                    {
                        otmp->quan = rnd(2);
                    }
                }
                else
                {
                    otmp->elemental_enchantment = (objects[otmp->otyp].oc_flags2 & O2_GENERATED_DEATH_OR_COLD_ENCHANTED) ? COLD_ENCHANTMENT :
                        leveldiff > 12 ? (!rn2(7) ? COLD_ENCHANTMENT : !rn2(3) ? LIGHTNING_ENCHANTMENT  : FIRE_ENCHANTMENT) :
                        (!rn2(3) && leveldiff > 8 ? LIGHTNING_ENCHANTMENT : FIRE_ENCHANTMENT);

                    if (is_multigen(otmp))
                    {
                        otmp->quan = (otmp->quan + 1) / 2;
                    }
                }
            }

            if (artif && !rn2(20))
                otmp = mk_artifact(otmp, (aligntyp) A_NONE, MKARTIFACT_FLAGS_NONE);

            break;
        case FOOD_CLASS:
            otmp->oeaten = 0;
            switch (otmp->otyp) 
            {
            case CORPSE:
                /* possibly overridden by mkcorpstat() */
                tryct = 50;
                do
                    otmp->corpsenm = undead_to_corpse(rndmonnum());
                while ((mvitals[otmp->corpsenm].mvflags & MV_NOCORPSE)
                       && (--tryct > 0));
                if (tryct == 0)
                {
                    /* perhaps rndmonnum() only wants to make G_NOCORPSE
                       monsters on this level; create an adventurer's
                       corpse instead, then */
                    otmp->corpsenm = PM_HUMAN;
                }
                /* timer set below */
                break;
            case EGG:
                otmp->corpsenm = NON_PM; /* generic egg */
                if (!rn2(3))
                    for (tryct = 200; tryct > 0; --tryct)
                    {
                        mndx = can_be_hatched(rndmonnum());
                        if (mndx != NON_PM && !dead_species(mndx, TRUE))
                        {
                            otmp->corpsenm = mndx; /* typed egg */
                            break;
                        }
                    }
                /* timer set below */
                break;
            case TIN:
                otmp->corpsenm = NON_PM; /* empty (so far) */
                if (!rn2(6))
                    set_tin_variety(otmp, SPINACH_TIN);
                else
                    for (tryct = 200; tryct > 0; --tryct) 
                    {
                        mndx = undead_to_corpse(rndmonnum());
                        if (mndx >= LOW_PM && mons[mndx].cnutrit
                            && !(mvitals[mndx].mvflags & MV_NOCORPSE))
                        {
                            otmp->corpsenm = mndx;
                            set_tin_variety(otmp, RANDOM_TIN);
                            break;
                        }
                    }
                blessorcurse(otmp, 10);
                break;
            case SLIME_MOLD:
                otmp->special_quality = context.current_fruit;
                flags.made_fruit = TRUE;
                break;
            case KELP_FROND:
                //otmp->quan = (int64_t) rnd(2);
                break;
            }
            if (Is_pudding(otmp)) 
            {
                set_obj_globby(otmp, 1);
                set_obj_known(otmp, 1);
                set_obj_dknown(otmp, 1);
                otmp->corpsenm = PM_GRAY_OOZE
                                 + (otmp->otyp - GLOB_OF_GRAY_OOZE);
            } 
            //else 
            //{
            //    if (otmp->otyp != CORPSE && otmp->otyp != MEAT_RING
            //        && otmp->otyp != KELP_FROND && !rn2(6))
            //    {
            //        otmp->quan = 2L;
            //    }
            //}
            break;
        case GEM_CLASS:
            otmp->corpsenm = 0; /* LOADSTONE hack */
            //if (objects[otmp->otyp].oc_merge && !is_obj_unique(otmp))
            //{
                /* NetHack override of quantities */
                //if (is_rock(otmp))
                //    otmp->quan = (int64_t)rn1(6, 6);
                //else if (otmp->otyp == FLINT)
                //    otmp->quan = (int64_t)rnd(30);
                //else if (is_ore(otmp) && Inhell)
                //    otmp->quan = (int64_t)rnd(6); /* Replace the single generation */
                //else if (otmp->otyp != LUCKSTONE && otmp->otyp != TOUCHSTONE && !rn2(6))
                //    otmp->quan = 2L;
                //else
                //    otmp->quan = 1L;
            //}
            break;
        case TOOL_CLASS:
            /* Primary initialization */
            switch (otmp->otyp)
            {
            case TALLOW_CANDLE:
            case WAX_CANDLE:
                otmp->special_quality = SPEQUAL_LIGHT_SOURCE_FUNCTIONAL;
                otmp->age = candle_starting_burn_time(otmp);
                //otmp->quan = 1L + (int64_t) (rn2(2) ? rn2(7) : 0);
                blessorcurse(otmp, 5);
                break;
            case TORCH:
                otmp->special_quality = SPEQUAL_LIGHT_SOURCE_FUNCTIONAL;
                otmp->age = torch_starting_burn_time(otmp);
                //otmp->quan = 1L;
                blessorcurse(otmp, 5);
                break;
            case LARGE_FIVE_BRANCHED_CANDELABRUM:
                otmp->special_quality = !rn2(3) ? 0 : !rn2(2) ? objects[otmp->otyp].oc_special_quality : (short)rnd((int)objects[otmp->otyp].oc_special_quality);
                if (otmp->special_quality > 0)
                {
                    otmp->age = candlelabrum_starting_burn_time(otmp);
                }
                else
                {
                    otmp->age = 0;
                }
                blessorcurse(otmp, 5);
                break;
            case BRASS_LANTERN:
            case OIL_LAMP:
                otmp->special_quality = SPEQUAL_LIGHT_SOURCE_FUNCTIONAL;
                otmp->age = lamp_starting_burn_time(otmp);
                blessorcurse(otmp, 5);
                break;
            case MAGIC_CANDLE:
                otmp->special_quality = SPEQUAL_MAGIC_CANDLE_UNUSED;
                blessorcurse(otmp, 2);
                break;
            case MAGIC_LAMP:
                otmp->special_quality = SPEQUAL_MAGIC_LAMP_CONTAINS_DJINN;
                blessorcurse(otmp, 2);
                break;
            case CHEST:
            case LARGE_BOX:
                set_obj_olocked(otmp, !!(rn2(5)));
                set_obj_otrapped(otmp, !(rn2(10)));
                break;
            case SARCOPHAGUS:
            case COFFIN:
            {
                if (!(mkflags & MKOBJ_FLAGS_OPEN_COFFIN) && !(mkflags & MKOBJ_FLAGS_MONSTER_SPECIFIED))
                {
                    int cnm = NON_PM;
                    struct permonst* ptr = 0;

                    if (otmp->otyp == SARCOPHAGUS)
                    {
                        if (Inhell && !context.amonket_generated && (Is_sanctum(&u.uz) || rn2(100) < leveldiff * 2 - 23))
                        {
                            context.amonket_generated = TRUE;
                            cnm = PM_AMONKET;
                        }
                        else if (!rn2(2))
                        {
                            cnm = NON_PM;
                        }
                        else
                        {
                            boolean low_level = ((leveldiff + u.ulevel) / 2 < mons[PM_LICH].difficulty);
                            int classmonster = NON_PM;
                            ptr = mkclass(rn2(3) || low_level ? S_GREATER_UNDEAD : S_LICH);
                            if (ptr)
                                classmonster = monsndx(ptr);

                            int tmp = ((low_level || rn2(3)) && classmonster > NON_PM ? classmonster :
                                ((leveldiff + u.ulevel) / 2 < mons[PM_SKELETON_WARRIOR].difficulty - 2 ? PM_SKELETON :
                                    !rn2(2) || (leveldiff + u.ulevel) / 2 < mons[PM_SKELETON_LORD].difficulty - 3 ? PM_SKELETON_WARRIOR :
                                    !rn2(2) || (leveldiff + u.ulevel) / 2 < mons[PM_SKELETON_KING].difficulty - 4 ? PM_SKELETON_LORD : PM_SKELETON_KING));

                            if (tmp >= LOW_PM && !(mvitals[tmp].mvflags & MV_GONE))
                                cnm = tmp;
                        }

                        set_corpsenm(otmp, cnm);
                    }
                    else
                    {
                        /* Coffin */
                        int classmonster = NON_PM;
                        if (In_V_tower(&u.uz))
                        {
                            ptr = mkclass(S_VAMPIRE);
                            if(ptr)
                                classmonster = monsndx(ptr);
                            if (classmonster >= LOW_PM)
                                cnm = classmonster;
                            else if (!(mvitals[PM_VAMPIRE].mvflags & MV_GONE))
                                cnm = PM_VAMPIRE;
                        }
                        else
                        {
                            if (!rn2(3))
                                cnm = NON_PM;
                            else
                            {
                                boolean low_level = ((leveldiff + u.ulevel) / 2 < mons[PM_VAMPIRE].difficulty);
                                boolean very_low_level = ((leveldiff + u.ulevel) / 2 < mons[PM_BARROW_WIGHT].difficulty - 1);
                                ptr = mkclass(rn2(3) && !low_level ? S_VAMPIRE : S_LESSER_UNDEAD);
                                if (ptr)
                                    classmonster = monsndx(ptr);
                                int tmp = (rn2(9) && classmonster > NON_PM ? classmonster : very_low_level ? PM_HUMAN_ZOMBIE : low_level ? PM_BARROW_WIGHT : PM_SKELETON_WARRIOR);
                                if (tmp >= LOW_PM && !(mvitals[tmp].mvflags & MV_GONE))
                                    cnm = tmp;
                            }
                        }
                        set_corpsenm(otmp, cnm);
                    }

                    if (otmp->corpsenm == NON_PM && !rn2(2))
                    {
                        if (!rn2(2))
                        {
                            struct obj* otmp2 = mksobj(BONE, TRUE, TRUE, 1);
                            if (otmp2)
                            {
                                otmp2->quan = rnd(4);
                                otmp2->owt = weight(otmp2);
                                (void)add_to_container(otmp, otmp2);
                            }
                            otmp2 = mksobj(HUMAN_SKULL, TRUE, TRUE, 1);
                            if (otmp2)
                                (void)add_to_container(otmp, otmp2);
                        }
                        else
                        {
                            struct obj* corpse = mksobj(CORPSE, TRUE, TRUE, 1);
                            if (corpse)
                            {
                                if(!rn2(5))
                                {
                                    struct obj* corpse2 = tt_oname(corpse);
                                    if(corpse2)
                                        corpse = corpse2;
                                }
                                else
                                    set_corpsenm(corpse, !rn2(4) ? PM_HUMAN : rn2(PM_WIZARD - PM_ARCHAEOLOGIST + 1) + PM_ARCHAEOLOGIST);

                                (void)add_to_container(otmp, corpse);
                            }
                        }
                    }

                    if (otmp->otyp == SARCOPHAGUS && otmp->corpsenm == NON_PM && !rn2(3))
                    {
                        struct obj* otmp2 = mksobj(MUMMY_WRAPPING, TRUE, TRUE, 1);
                        if (otmp2)
                            (void)add_to_container(otmp, otmp2);
                    }

                    otmp->owt = weight(otmp);
                }
                break;
            }
            case EXPENSIVE_CAMERA:
            case TINNING_KIT:
            case MAGIC_MARKER:
            case HORN_OF_PLENTY:
            case BAG_OF_TRICKS:
            case BELL_OF_OPENING:
            case MAGIC_FLUTE:
            case MAGIC_HARP:
            case FROST_HORN:
            case FIRE_HORN:
            case HORN_OF_CHAOS:
            case UNICORN_HORN:
            case DRUM_OF_EARTHQUAKE:
                break;
            case CAN_OF_GREASE:
                otmp->charges = get_obj_init_charge(otmp);
                blessorcurse(otmp, 10);
                break;
            case CRYSTAL_BALL:
                otmp->charges = get_obj_init_charge(otmp);
                blessorcurse(otmp, 2);
                break;
            case FIGURINE:
                tryct = 0;
                do
                    otmp->corpsenm = rndmonnum();
                while (is_human(&mons[otmp->corpsenm]) && tryct++ < 30);
                blessorcurse(otmp, 4);
                break;
            }

            /* Make container contents */
            if (Is_proper_container(otmp) && !Is_magic_chest(otmp))
                mkbox_cnts(otmp);

            break;
        case AMULET_CLASS:
            if (otmp->otyp == AMULET_OF_YENDOR)
                context.made_amulet = TRUE;
            if (rn2(10) && (is_cursed_magic_item(otmp))) 
            {
                curse(otmp);
            }
            else
                blessorcurse(otmp, 10);

            break;
        case REAGENT_CLASS:
        case VENOM_CLASS:
        case CHAIN_CLASS:
        case BALL_CLASS:
            break;
        case POTION_CLASS: /* note: potions get some additional init below */
        case SCROLL_CLASS:
            if (otmp->otyp != SCR_MAIL)
                blessorcurse(otmp, 4);
            break;
        case SPBOOK_CLASS:
            otmp->spestudied = 0;
            blessorcurse(otmp, 17);
            break;
        case ARMOR_CLASS:
            if (rn2(10)
                && (is_cursed_magic_item(otmp) || !rn2(11))) 
            {
                curse(otmp);
                otmp->enchantment = -rne(3);
            } 
            else if (!rn2(10)) 
            {
                set_obj_blessed(otmp, (objects[otmp->otyp].oc_flags2 & O2_GENERATED_BLESSED) ? 1 : rn2(2));
                otmp->enchantment = rne(3);
            } 
            else
                blessorcurse(otmp, 10);

            if (artif && !rn2(40))
                otmp = mk_artifact(otmp, (aligntyp) A_NONE, MKARTIFACT_FLAGS_NONE);

            /* simulate lacquered armor for samurai */
            if (Role_if(PM_SAMURAI) && otmp->otyp == SPLINT_MAIL
                && (moves <= 1 || In_quest(&u.uz))) {
#ifdef UNIXPC
                /* optimizer bitfield bug */
                set_obj_oerodeproof(otmp, 1);
                set_obj_rknown(otmp, 1);
#else
                set_obj_oerodeproof(otmp, 1);
                set_obj_rknown(otmp, 1);
#endif
            }
            break;
        case WAND_CLASS:
            otmp->charges = get_obj_init_charge(otmp);
            blessorcurse(otmp, 17);
            otmp->recharged = 0; /* used to control recharging */
            break;
        case MISCELLANEOUS_CLASS:
        case RING_CLASS:
            if (objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_NORMAL || objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_1_7
                || objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_DOUBLE || objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_POWER
                || objects[otmp->otyp].oc_enchantable == ENCHTYPE_MISCELLANEOUS_NORMAL
                )
            {
                int addition = 0;
                if (objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_NORMAL || objects[otmp->otyp].oc_enchantable == ENCHTYPE_MISCELLANEOUS_NORMAL)
                    addition += rnd(2) + (!rn2(2) ? 0 : !rn2(2) ? 1 : !rn2(2) ? 2 : 3);
                else if (objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_1_7)
                    addition += rnd(3) + (!rn2(3) ? 0 : !rn2(3) ? 1 : !rn2(3) ? 2 : !rn2(3) ? 3 : 4);
                else if (objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_DOUBLE)
                    addition += rnd(4) + (!rn2(4) ? 0 : !rn2(4) ? 1 : !rn2(4) ? 2 : !rn2(4) ? 3 : !rn2(4) ? 4 : !rn2(4) ? 5 : 6);
                else
                    addition += rnd(2);

                if ((is_cursed_magic_item(otmp) || !rn2(11)))
                    curse(otmp);
                else
                    blessorcurse(otmp, 3);

                if (rn2(10)) 
                {
                    if (rn2(10) && bcsign(otmp))
                        otmp->enchantment = bcsign(otmp) * addition; // rne(3);
                    else
                        otmp->enchantment = rn2(2) ? addition : -addition; //rne(3) : -rne(3);
                }
                /* make useless +0 rings much less common */
                if (otmp->enchantment == 0)
                    otmp->enchantment = ((objects[otmp->otyp].oc_enchantable == ENCHTYPE_RING_POWER) ? rnd(3) - 2 : rn2(4) - rn2(3));
                /* negative rings are usually cursed */
                if (otmp->enchantment < 0 && rn2(5))
                    curse(otmp);
            }
            else if (objects[otmp->otyp].oc_enchantable)
            {
                int addition = get_obj_init_enchantment(otmp);
                blessorcurse(otmp, 3);
                otmp->enchantment = bcsign(otmp) * addition;
                /* negative rings are usually cursed */
                if (otmp->enchantment < 0 && rn2(5))
                    curse(otmp);
            }
            else if (rn2(10) && (is_cursed_magic_item(otmp) || !rn2(9))) {
                curse(otmp);
            }
            break;
        case ROCK_CLASS:
            switch (otmp->otyp) {
            case STATUE:
                /* possibly overridden by mkcorpstat() */
                otmp->corpsenm = param_is_mnum && param >= LOW_PM ? (int)param : rndmonnum();

                if(!rn2(2))
                    otmp->speflags |= SPEFLAGS_FACING_RIGHT;
                
                if (randomize_monster_gender(&mons[otmp->corpsenm]))
                {
                    otmp->speflags |= SPEFLAGS_FEMALE;
                }
                else if (!is_neuter(&mons[otmp->corpsenm]))
                {
                    otmp->speflags |= SPEFLAGS_MALE;
                }

                if (!verysmall(&mons[otmp->corpsenm])
                    && rn2(leveldiff / 2 + 10) > 10)
                    (void) add_to_container(otmp, mkobj(SPBOOK_CLASS, FALSE, TRUE));
            }
            break;
        case ART_CLASS:
            switch (otmp->otyp) {
            case PAINTING:
                otmp->special_quality = rn2(MAX_PAINTINGS);
                break;
            case BANNER:
                otmp->special_quality = rn2(MAX_BANNERS);
                break;
            default:
                break;
            }
            break;
        case COIN_CLASS:
            break; /* do nothing */
        default:
            impossible("impossible mkobj %d, sym '%c'.", otmp->otyp,
                       objects[otmp->otyp].oc_class);
            return (struct obj *) 0;
        }
    }

    /* Special quality */
    if(param_is_spquality)
        otmp->special_quality = (short)param;


    /* Default to current tile set, and override later, if necessary */
    if ((objects[otmp->otyp].oc_flags5 & O5_TILE_IS_TILESET_DEPENDENT) != 0)
    {
        set_obj_has_special_tileset(otmp, 1);
        otmp->special_tileset = get_current_cmap_type_index();
    }

    /* Blessed or cursed */
    if (is_obj_generated_blessed(otmp))
    {
        set_obj_cursed(otmp, 0);
        otmp->enchantment = abs(otmp->enchantment);
        set_obj_blessed(otmp, 1);
    }
    else if (is_obj_generated_cursed(otmp))
        curse(otmp);

    /* Exceptionality */
    if (can_have_exceptionality(otmp) && mkobj_type <= MKOBJ_RANDOM_PROPERTY_MAX_TYPE && otmp->oartifact == 0)
    {
        if ((mkflags & MKOBJ_FLAGS_PARAM_IS_EXCEPTIONALITY) && param >= 0)
        {
            otmp->exceptionality = (uchar) param;
        }
        else if (objects[otmp->otyp].oc_flags4 & O4_GENERATED_CELESTIAL)
        {
            otmp->exceptionality = EXCEPTIONALITY_CELESTIAL;
        }
        else if (objects[otmp->otyp].oc_flags4 & O4_GENERATED_PRIMORDIAL)
        {
            otmp->exceptionality = EXCEPTIONALITY_PRIMORDIAL;
        }
        else if (objects[otmp->otyp].oc_flags4 & O4_GENERATED_INFERNAL)
        {
            otmp->exceptionality = EXCEPTIONALITY_INFERNAL;
        }
        else if (objects[otmp->otyp].oc_flags4 & O4_GENERATED_ELITE)
        {
            otmp->exceptionality = EXCEPTIONALITY_ELITE;
        }
        else if (objects[otmp->otyp].oc_flags4 & O4_GENERATED_EXCEPTIONAL)
        {
            otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
        }
        else if (!is_normally_non_exceptional(otmp))
        {
            boolean iswand = otmp->oclass == WAND_CLASS || (otmp->oclass == TOOL_CLASS && is_spelltool(otmp));
            uint64_t ocflags5 = get_obj_oc_flags5(otmp);
            boolean hasdouble = !!(ocflags5 & O5_DOUBLE_EXCEPTIONALITY_CHANCE);
            boolean halfchance = !hasdouble && !!(ocflags5 & O5_HALF_EXCEPTIONALITY_CHANCE);
            boolean doublechance = hasdouble && !(ocflags5 & O5_HALF_EXCEPTIONALITY_CHANCE);
            uchar ownerimpliedexcep = (mkflags & MKOBJ_FLAGS_OWNER_IS_LAWFUL) != 0 && !no_celestial_or_primordial ? EXCEPTIONALITY_CELESTIAL :
                (mkflags & MKOBJ_FLAGS_OWNER_IS_NEUTRAL) != 0 && !no_celestial_or_primordial ? EXCEPTIONALITY_PRIMORDIAL : (mkflags & MKOBJ_FLAGS_OWNER_IS_CHAOTIC) != 0 ? EXCEPTIONALITY_INFERNAL :
                (mkflags & MKOBJ_FLAGS_OWNER_IS_NONALIGNED) != 0 ? EXCEPTIONALITY_ELITE : 0;
            if (In_endgame(&u.uz))
            {
                if (!iswand && (doublechance || !rn2(halfchance ? 4 : 2)))
                    otmp->exceptionality = ownerimpliedexcep ? ownerimpliedexcep : (!rn2(3) && otmp->material != MAT_SILVER ? EXCEPTIONALITY_INFERNAL : !rn2(2) ? EXCEPTIONALITY_PRIMORDIAL : EXCEPTIONALITY_CELESTIAL);
                else if (!rn2(halfchance ? 4 : 2))
                    otmp->exceptionality = EXCEPTIONALITY_ELITE;
                else if (halfchance ? rn2(2) : doublechance ? rn2(8) : rn2(4))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
            else if (Inhell)
            {
                if (!iswand && !rn2(halfchance ? 20 : doublechance ? 5 : 10))
                    otmp->exceptionality = ownerimpliedexcep ? ownerimpliedexcep : (!rn2(3) && otmp->material != MAT_SILVER ? EXCEPTIONALITY_INFERNAL : !rn2(2) ? EXCEPTIONALITY_PRIMORDIAL : EXCEPTIONALITY_CELESTIAL);
                else if (!rn2(halfchance ? 8 : doublechance ? 2 : 4))
                    otmp->exceptionality = EXCEPTIONALITY_ELITE;
                else if (halfchance ? !rn2(4) : doublechance ? rn2(4) : !rn2(2))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
            else if (leveldiff >= 16)
            {
                if (!iswand && !rn2(halfchance ? 400 : doublechance ? 100 : 200))
                    otmp->exceptionality = ownerimpliedexcep ? ownerimpliedexcep : (!rn2(3) && otmp->material != MAT_SILVER ? EXCEPTIONALITY_INFERNAL : !rn2(2) ? EXCEPTIONALITY_PRIMORDIAL : EXCEPTIONALITY_CELESTIAL);
                else if (!iswand && !rn2(halfchance ? 20 : doublechance ? 5 : 10))
                    otmp->exceptionality = EXCEPTIONALITY_ELITE;
                else if (!rn2(halfchance ? 8 : doublechance ? 2 : 4))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
            else if (leveldiff >= 8 && !iswand)
            {
                if (!rn2(halfchance ? 100 : doublechance ? 25 : 50))
                    otmp->exceptionality = EXCEPTIONALITY_ELITE;
                else if (!rn2(halfchance ? 16 : doublechance ? 4 : 8))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
            else if (leveldiff < 2 && !iswand)
            {
                if (!rn2(halfchance ? 400 : doublechance ? 100 : 200))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
            else if (!iswand)
            {
                if (!rn2(halfchance ? 400 : doublechance ? 100 : 200))
                    otmp->exceptionality = EXCEPTIONALITY_ELITE;
                else if (!rn2(halfchance ? 40 : doublechance ? 10 : 20))
                    otmp->exceptionality = EXCEPTIONALITY_EXCEPTIONAL;
            }
        }
        exceptionality_checks(otmp);
    }

    /* Mythic quality */
    if (can_obj_have_mythic(otmp) && (forcemythic || forcelegendary || (leveldiff >= 3 && mkobj_type <= MKOBJ_RANDOM_PROPERTY_MAX_TYPE)) && otmp->oartifact == 0)
    {
        boolean doublechance = !!(get_obj_oc_flags4(otmp) & O4_DOUBLE_MYTHIC_CHANCE);
        boolean makemythic = FALSE;
        if (In_endgame(&u.uz))
            makemythic = otmp->exceptionality || otmp->oclass == ARMOR_CLASS ? !rn2(doublechance ? 2 : 4) : !rn2(doublechance ? 4 : 8);
        else if (Inhell)
            makemythic = otmp->exceptionality || otmp->oclass == ARMOR_CLASS ? !rn2(doublechance ? 3 : 5) : !rn2(doublechance ? 5 : 10);
        else if (leveldiff >= 20)
            makemythic = otmp->exceptionality || otmp->oclass == ARMOR_CLASS ? !rn2(doublechance ? 3 : 6) : !rn2(doublechance ? 6 : 12);
        else if (leveldiff >= 10)
            makemythic = otmp->exceptionality ? !rn2(doublechance ? 4 : 8) : !rn2(doublechance ? 8 : 16);
        else if (leveldiff < 2)
            makemythic = otmp->exceptionality ? !rn2(doublechance ? 100 : 200) : !rn2(doublechance ? 200 : 400);
        else
            makemythic = otmp->exceptionality ? !rn2(doublechance ? 6 : 12) : !rn2(doublechance ? 12 : 24);

        if (makemythic || forcemythic || forcelegendary)
        {
            randomize_mythic_quality(otmp, forcelegendary ? 2 : 0, &otmp->mythic_prefix, &otmp->mythic_suffix);
        }
    }

    if (has_obj_mythic_uncurseable(otmp))
        set_obj_cursed(otmp, 0);

    /* some things must get done (corpsenm, timers) even if init = 0 */
    switch ((otmp->oclass == POTION_CLASS && otmp->otyp != POT_OIL)
            ? POT_WATER
            : otmp->otyp) {
    case CORPSE:
        if (otmp->corpsenm == NON_PM) {
            otmp->corpsenm = undead_to_corpse(rndmonnum());
            if (mvitals[otmp->corpsenm].mvflags & (MV_NOCORPSE | MV_GONE))
                otmp->corpsenm = urole.monsternum;
        }
        /*FALLTHRU*/
    case STATUE:
    case FIGURINE:
        if (otmp->corpsenm == NON_PM)
            otmp->corpsenm = rndmonnum();
        /*FALLTHRU*/
    case EGG:
    /* case TIN: */
        set_corpsenm(otmp, otmp->corpsenm);
        break;
    case POT_OIL:
        otmp->age = potion_starting_burn_time(otmp); /* amount of oil */
        /*FALLTHRU*/
    case POT_WATER: /* POTION_CLASS */
        otmp->speflags &= ~(SPEFLAGS_FROM_SINK); /* overloads corpsenm, which was set to NON_PM */
        break;
    case LEASH:
        otmp->leashmon = 0; /* overloads corpsenm, which was set to NON_PM */
        break;
    case SPE_NOVEL:
        if(mkflags & MKOBJ_FLAGS_PARAM_IS_TITLE)
            otmp->novelidx = (short)param;
        else
            otmp->novelidx = -2; /* "none of the above"; will be changed */

        if (otmp->novelidx != -1) /* Not blank */
        {
            otmp = oname(otmp, noveltitle(&otmp->novelidx, excludedtitles, excludedtitles2));
            set_obj_nknown(otmp, TRUE);
        }
        break;
    case SPE_MANUAL:
        if (mkflags & MKOBJ_FLAGS_PARAM_IS_TITLE)
            otmp->manualidx = (short)param;
        else
            otmp->manualidx = -2; /* "none of the above"; will be changed */

        if (otmp->manualidx != -1) /* Not blank */
        {
            otmp = oname(otmp, manualtitle(&otmp->manualidx, excludedtitles, excludedtitles2));
            set_obj_nknown(otmp, TRUE);
        }
        set_obj_cursed(otmp, 0);
        set_obj_blessed(otmp, 0); /* Never blessed or cursed */
        break;
    }

    /* unique objects may have an associated artifact entry */
    if (is_otyp_unique(otyp) && !otmp->oartifact)
        otmp = mk_artifact(otmp, (aligntyp) A_NONE, MKARTIFACT_FLAGS_NONE);
    otmp->owt = weight(otmp);

    return otmp;
}


short
get_obj_init_charge(struct obj *otmp)
{
    if (!otmp)
        return 0;

    short init_charge = get_init_charge(objects[otmp->otyp].oc_charged);

    /* Possible extra modifications here */

    return init_charge;
}

short
get_obj_max_charge(struct obj *otmp)
{
    if (!otmp)
        return 0;

    short max_charge = get_max_charge(objects[otmp->otyp].oc_charged);

    /* Possible extra modifications here */

    return max_charge;
}

short
get_init_charge(uchar charge_init_index)
{
    short charge = 0;

    switch (charge_init_index)
    {
    default:
    case CHARGED_NOT_CHARGED:
        charge = 0;
        break;
    case CHARGED_GENERAL:
        charge = rne(3);
        break;
    case CHARGED_ALWAYS_1:
        charge = 1;
        break;
    case CHARGED_ALWAYS_2:
        charge = 2;
        break;
    case CHARGED_ALWAYS_3:
        charge = 3;
        break;
    case CHARGED_ALWAYS_4:
        charge = 4;
        break;
    case CHARGED_ALWAYS_5:
        charge = 5;
        break;
    case CHARGED_ALWAYS_6:
        charge = 6;
        break;
    case CHARGED_ALWAYS_7:
        charge = 7;
        break;
    case CHARGED_ALWAYS_8:
        charge = 8;
        break;
    case CHARGED_ALWAYS_9:
        charge = 9;
        break;
    case CHARGED_1D8_1:
        charge = rnd(8) + 1;
        break;
    case CHARGED_WAND_NORMAL_NODIR:
        charge = rn1(5, 11);
        break;
    case CHARGED_WAND_NORMAL_DIR:
        charge = rn1(5, 4);
        break;
    case CHARGED_WAND_WISHING:
        charge = rnd(3);
        break;
    case CHARGED_HORN_NORMAL:
        charge = rn1(5, 4);
        break;
    case CHARGED_UNICORN_HORN:
        charge = 6 + rnd(3);
        break;
    case CHARGED_BAG_OF_TRICKS:
        charge = rnd(20);
        break;
    case CHARGED_CRYSTAL_BALL:
        charge = 2 + rnd(5);
        break;
    case CHARGED_CAN_OF_GREASE:
        charge = rnd(25);
        break;
    case CHARGED_MAGIC_MARKER:
        charge = rn1(70, 30);
        break;
    case CHARGED_LUCK_BLADE:
        charge = 2;
        break;
    case CHARGED_1D6_6:
        charge = rnd(6) + 6;
        break;
    case CHARGED_1D6_9:
        charge = rnd(6) + 9;
        break;
    case CHARGED_2D6_8:
        charge = d(2, 6) + 8;
        break;
    case CHARGED_1D15_15:
        charge = rnd(15) + 15;
        break;
    case CHARGED_1D30_30:
        charge = rnd(30) + 30;
        break;
    case CHARGED_1D45_45:
        charge = rnd(45) + 45;
        break;
    case CHARGED_1D75_75:
        charge = rnd(75) + 75;
        break;
    case CHARGED_1D6_3:
        charge = rnd(6) + 3;
        break;
    case CHARGED_1D4_4:
        charge = rnd(4) + 3;
        break;
    case CHARGED_1D20_20:
        charge = rnd(20) + 20;
        break;
    case CHARGED_HOLY_GRAIL:
        charge = 0;
        break;
    case CHARGED_1D4_1:
        charge = rnd(4) + 1;
        break;
    }

    return charge;
}


short
get_max_charge(uchar charge_init_index)
{
    short charge = 0;

    switch (charge_init_index)
    {
    default:
    case CHARGED_NOT_CHARGED:
        charge = 0;
        break;
    case CHARGED_GENERAL:
        charge = 5;
        break;
    case CHARGED_ALWAYS_1:
        charge = 1;
        break;
    case CHARGED_ALWAYS_2:
        charge = 2;
        break;
    case CHARGED_ALWAYS_3:
        charge = 3;
        break;
    case CHARGED_ALWAYS_4:
        charge = 4;
        break;
    case CHARGED_ALWAYS_5:
        charge = 5;
        break;
    case CHARGED_ALWAYS_6:
        charge = 6;
        break;
    case CHARGED_ALWAYS_7:
        charge = 7;
        break;
    case CHARGED_ALWAYS_8:
        charge = 8;
        break;
    case CHARGED_ALWAYS_9:
        charge = 9;
        break;
    case CHARGED_1D8_1:
        charge = 9;
        break;
    case CHARGED_WAND_NORMAL_NODIR:
        charge = 15;
        break;
    case CHARGED_WAND_NORMAL_DIR:
        charge = 8;
        break;
    case CHARGED_WAND_WISHING:
        charge = 3;
        break;
    case CHARGED_HORN_NORMAL:
        charge = 10;
        break;
    case CHARGED_UNICORN_HORN:
        charge = 9;
        break;
    case CHARGED_BAG_OF_TRICKS:
        charge = 20;
        break;
    case CHARGED_CRYSTAL_BALL:
        charge = 7;
        break;
    case CHARGED_CAN_OF_GREASE:
        charge = 25;
        break;
    case CHARGED_MAGIC_MARKER:
        charge = 100;
        break;
    case CHARGED_LUCK_BLADE:
        charge = 2;
        break;
    case CHARGED_1D6_6:
        charge = 12;
        break;
    case CHARGED_1D6_9:
        charge = 15;
        break;
    case CHARGED_2D6_8:
        charge = 20;
        break;
    case CHARGED_1D15_15:
        charge = 30;
        break;
    case CHARGED_1D30_30:
        charge = 60;
        break;
    case CHARGED_1D45_45:
        charge = 90;
        break;
    case CHARGED_1D75_75:
        charge = 150;
        break;
    case CHARGED_1D6_3:
        charge = 9;
        break;
    case CHARGED_1D4_4:
        charge = 8;
        break;
    case CHARGED_1D20_20:
        charge = 40;
        break;
    case CHARGED_HOLY_GRAIL:
        charge = 2;
        break;
    case CHARGED_1D4_1:
        charge = 5;
        break;
    }

    return charge;
}

const char* recharge_texts[MAX_RECHARGING_TYPES] =
{
    "not rechargeable",
    "rechargeable normally",
    "rechargeable normally as wand",
    "rechargeable once as wand",
    "rechargeable as normal tool",
    "rechargeable as special tool",
    "rechargeable as nonmagical tool",
    "rechargeable as musical instrument",
    "rechargeable as can of grease",
    "rechargeable as unicorn horn",
    "rechargeable as holy symbol",
    "rechargeable as crystal ball",
    "rechargeable as special magical tool",
    "rechargeable as camera",
    "rechargeable as an artifact bell",
    "rechargeable up to nine times",
    "not rechargeable",
    "not rechargeable",
    "rechargeable up to seven times",
    "rechargeable up to seven times",
    "rechargeable up to five times",
    "rechargeable to fill up the jar",
    "rechargeable as a magic cube",
    "rechargeable up to seven times",
};

const char *
get_recharge_text(enum recharging_types recharge_index)
{
    return recharge_texts[recharge_index];
}


int
get_obj_init_enchantment(struct obj *otmp)
{
    if (!otmp)
        return 0;

    int init_spe = get_init_enchantment(objects[otmp->otyp].oc_enchantable);

    /* Possible extra modifications here */

    return init_spe;
}

int
get_obj_max_enchantment(struct obj *otmp)
{
    if (!otmp)
        return 0;

    int max_spe = get_max_enchantment(objects[otmp->otyp].oc_enchantable);

    /* Material */
    max_spe = (max_spe * material_definitions[otmp->material].added_enchantability_multiplier) / (max(1, material_definitions[otmp->material].added_enchantability_divisor));

    /* Extra modifications */
    if (has_obj_mythic_added_enchantability(otmp))
        max_spe = (max_spe * 3) / 2;

    return max_spe;
}

int
get_init_enchantment(int spe_type_index)
{
    int initspe = 1;

    switch (spe_type_index)
    {
    case ENCHTYPE_NO_ENCHANTMENT:
        initspe = 0;
        break;
    case ENCHTYPE_GENERAL_WEAPON:
    case ENCHTYPE_GENERAL_WEAPON_ARMOR:
        initspe = Inhell ? rngh(2, 6) : rngh(3, 3);
        break;
    case ENCHTYPE_GENERAL_ARMOR:
        initspe = Inhell ? rngh(3, 4) : rngh(3, 3);
        break;
    case ENCHTYPE_GENERAL_WEAPON_ALWAYS_START_0:
    case ENCHTYPE_GENERAL_ARMOR_ALWAYS_START_0:
    case ENCHTYPE_PROJECTILE_ALWAYS_START_0:
        initspe = 0;
        break;
    case ENCHTYPE_ELVEN_ARMOR:
        initspe = Inhell ? rngh(2, 5) : rngh(3, 4);
        break;
    case ENCHTYPE_LEATHER_NONBODY_ARMOR:
        initspe = Inhell ? rngh(3, 4) : rngh(3, 3);
        break;
    case ENCHTYPE_LEATHER_BODY_ARMOR:
        initspe = Inhell ? rngh(2, 5) : rngh(3, 4);
        break;
    case ENCHTYPE_ALWAYS_1:
        initspe = 1;
        break;
    case ENCHTYPE_ALWAYS_2:
        initspe = 2;
        break;
    case ENCHTYPE_ALWAYS_3:
        initspe = 3;
        break;
    case ENCHTYPE_ALWAYS_4:
        initspe = 4;
        break;
    case ENCHTYPE_ALWAYS_5:
        initspe = 5;
        break;
    case ENCHTYPE_RING_NORMAL:
        initspe = rnd(5);
        break;
    case ENCHTYPE_RING_1_7:
        initspe = rnd(7);
        break;
    case ENCHTYPE_RING_DOUBLE:
        initspe = rnd(10);
        break;
    case ENCHTYPE_MISCELLANEOUS_NORMAL:
        initspe = rnd(5);
        break;
    case ENCHTYPE_RING_POWER:
        initspe = rnd(3);
        break;
    case ENCHTYPE_PROJECTILE:
        initspe = Inhell ? rngh(3, 4) : rngh(3, 3);
        break;
    case ENCHTYPE_THROWN_WEAPON:
        initspe = Inhell ? rngh(2, 7) : rngh(3, 4);
        break;
    case ENCHTYPE_SINGLE_HANDED_MELEE_WEAPON:
        initspe = Inhell ? rngh(2, 7) : rngh(3, 4);
        break;
    case ENCHTYPE_TWO_HANDED_MELEE_WEAPON:
        initspe = Inhell ? rngh(2, 12) : rngh(3, 7);
        break;
    case ENCHTYPE_SINGLE_HANDED_LAUNCHER:
        initspe = Inhell ? rngh(3, 4) : rngh(3, 3);
        break;
    case ENCHTYPE_TWO_HANDED_LAUNCHER:
        initspe = Inhell ? rngh(2, 5) : rngh(3, 3);
        break;
    case ENCHTYPE_TWO_HANDED_ELVEN_LAUNCHER:
        initspe = Inhell ? rngh(2, 7) : rngh(3, 4);
        break;
    case ENCHTYPE_SINGLE_HANDED_ELVEN_MELEE_WEAPON:
        initspe = Inhell ? rngh(2, 10) : rngh(3, 6);
        break;
    }

    return initspe;
}


int
get_max_enchantment(int spe_type_index)
{
    int maxspe = 1;

    switch (spe_type_index)
    {
    case ENCHTYPE_NO_ENCHANTMENT:
        maxspe = 0;
        break;
    case ENCHTYPE_GENERAL_WEAPON:
    case ENCHTYPE_GENERAL_WEAPON_ALWAYS_START_0:
    case ENCHTYPE_GENERAL_WEAPON_ARMOR:
        maxspe = 10;
        break;
    case ENCHTYPE_GENERAL_ARMOR:
    case ENCHTYPE_GENERAL_ARMOR_ALWAYS_START_0:
        maxspe = 3;
        break;
    case ENCHTYPE_ELVEN_ARMOR:
        maxspe = 5;
        break;
    case ENCHTYPE_LEATHER_NONBODY_ARMOR:
        maxspe = 4;
        break;
    case ENCHTYPE_LEATHER_BODY_ARMOR:
        maxspe = 5;
        break;
    case ENCHTYPE_ALWAYS_1:
        maxspe = 1;
        break;
    case ENCHTYPE_ALWAYS_2:
        maxspe = 2;
        break;
    case ENCHTYPE_ALWAYS_3:
        maxspe = 3;
        break;
    case ENCHTYPE_ALWAYS_4:
        maxspe = 4;
        break;
    case ENCHTYPE_ALWAYS_5:
        maxspe = 5;
        break;
    case ENCHTYPE_RING_NORMAL:
        maxspe = 6;
        break;
    case ENCHTYPE_RING_1_7:
        maxspe = 9;
        break;
    case ENCHTYPE_RING_DOUBLE:
        maxspe = 12;
        break;
    case ENCHTYPE_MISCELLANEOUS_NORMAL:
        maxspe = 7;
        break;
    case ENCHTYPE_PROJECTILE:
        maxspe = 5;
        break;
    case ENCHTYPE_THROWN_WEAPON:
        maxspe = 10;
        break;
    case ENCHTYPE_SINGLE_HANDED_MELEE_WEAPON:
        maxspe = 10;
        break;
    case ENCHTYPE_TWO_HANDED_MELEE_WEAPON:
        maxspe = 15;
        break;
    case ENCHTYPE_SINGLE_HANDED_LAUNCHER:
        maxspe = 5;
        break;
    case ENCHTYPE_TWO_HANDED_LAUNCHER:
        maxspe = 7;
        break;
    case ENCHTYPE_TWO_HANDED_ELVEN_LAUNCHER:
        maxspe = 10;
        break;
    case ENCHTYPE_SINGLE_HANDED_ELVEN_MELEE_WEAPON:
        maxspe = 15;
        break;
    case ENCHTYPE_PROJECTILE_ALWAYS_START_0:
        maxspe = 5;
        break;
    }

    return maxspe;
}

int64_t 
get_multigen_quan(uchar multigen_index)
{
    int quan = 1;

    switch (multigen_index)
    {
    case MULTIGEN_SINGLE:
        quan = 1;
        break;
    case MULTIGEN_1D2:
        quan = rnd(2);
        break;
    case MULTIGEN_1D3:
        quan = rnd(3);
        break;
    case MULTIGEN_1D4:
        quan = rnd(4);
        break;
    case MULTIGEN_1D6:
        quan = rnd(6);
        break;
    case MULTIGEN_1D8:
        quan = rnd(8);
        break;
    case MULTIGEN_1D10:
        quan = rnd(10);
        break;
    case MULTIGEN_2D6:
        quan = d(2, 6);
        break;
    case MULTIGEN_3D6:
        quan = d(3, 6);
        break;
    case MULTIGEN_4D6:
        quan = d(4, 6);
        break;
    case MULTIGEN_5D6:
        quan = d(5, 6);
        break;
    case MULTIGEN_6D6:
        quan = d(6, 6);
        break;
    case MULTIGEN_1D6_1:
        quan = rnd(6) + 1;
        break;
    case MULTIGEN_1D6_2:
        quan = rnd(6) + 2;
        break;
    case MULTIGEN_1D6_3:
        quan = rnd(6) + 3;
        break;
    case MULTIGEN_1D6_4:
        quan = rnd(6) + 4;
        break;
    case MULTIGEN_1D6_5:
        quan = rnd(6) + 5;
        break;
    case MULTIGEN_1D6_6:
        quan = rnd(6) + 6;
        break;
    case MULTIGEN_2D6_1:
        quan = d(2, 6) + 1;
        break;
    case MULTIGEN_2D6_2:
        quan = d(2, 6) + 2;
        break;
    case MULTIGEN_2D6_3:
        quan = d(2, 6) + 3;
        break;
    case MULTIGEN_2D6_4:
        quan = d(2, 6) + 4;
        break;
    case MULTIGEN_2D6_5:
        quan = d(2, 6) + 5;
        break;
    case MULTIGEN_2D6_6:
        quan = d(2, 6) + 6;
        break;
    case MULTIGEN_1D2_1:
        quan = rnd(2) + 1;
        break;
    case MULTIGEN_1D3_1:
        quan = rnd(3) + 1;
        break;
    case MULTIGEN_1D4_1:
        quan = rnd(4) + 1;
        break;
    case MULTIGEN_1D2_2:
        quan = rnd(2) + 2;
        break;
    case MULTIGEN_1D3_2:
        quan = rnd(3) + 2;
        break;
    case MULTIGEN_1D3_3:
        quan = rnd(3) + 3;
        break;
    case MULTIGEN_1D4_2:
        quan = rnd(4) + 2;
        break;
    case MULTIGEN_1D4_3:
        quan = rnd(4) + 3;
        break;
    case MULTIGEN_1D4_4:
        quan = rnd(4) + 4;
        break;
    case MULTIGEN_1D30:
        quan = rnd(30);
        break;
    case MULTIGEN_1_OR_1D6_IN_HELL:
        quan = Inhell ? rnd(6) : 1;
        break;
    case MULTIGEN_1_OR_2:
        quan = !rn2(6) ? 2 : 1;
        break;
    case MULTIGEN_CANDLE:
        quan = 1 + (rn2(2) ? rn2(7) : 0);
        break;
    default:
        break;
    }
    return (int64_t)quan;
}
/*
 * Several areas of the code made direct reassignments
 * to obj->corpsenm. Because some special handling is
 * required in certain cases, place that handling here
 * and call this routine in place of the direct assignment.
 *
 * If the object was a lizard or lichen corpse:
 *     - ensure that you don't end up with some
 *       other corpse type which has no rot-away timer.
 *
 * If the object was a troll corpse:
 *     - ensure that you don't end up with some other
 *       corpse type which resurrects from the dead.
 *
 * Re-calculates the weight of figurines and corpses to suit the
 * new species.
 *
 * Existing timeout value for egg hatch is preserved.
 *
 */
void
set_corpsenm(struct obj *obj, int id)
{
    int64_t when = 0L;

    if (obj->timed) 
    {
        if (obj->otyp == EGG)
            when = stop_timer(HATCH_EGG, obj_to_any(obj));
        else 
        {
            when = 0L;
            obj_stop_timers(obj); /* corpse or figurine */
        }
    }
    obj->corpsenm = id;

    switch (obj->otyp) 
    {
    case CORPSE:
        start_corpse_timeout(obj);
        /* Change the corpse's material to match the monster's body material */
        if (id >= LOW_PM && id < NUM_MONSTERS && mons[id].body_material_type != MAT_NONE)
            obj->material = mons[id].body_material_type;
        obj->owt = weight(obj);
        break;
    case FIGURINE:
        if (obj->corpsenm != NON_PM && !dead_species(obj->corpsenm, TRUE)
            && (carried(obj) || mcarried(obj)))
            attach_fig_transform_timeout(obj);
        obj->owt = weight(obj);
        break;
    case EGG:
        if (obj->corpsenm != NON_PM && !dead_species(obj->corpsenm, TRUE))
            attach_egg_hatch_timeout(obj, when);
        break;
    default: /* tin, etc. */
        obj->owt = weight(obj);
        break;
    }
}

/*
 * Start a corpse decay or revive timer.
 * This takes the age of the corpse into consideration as of 3.4.0.
 */
void
start_corpse_timeout(struct obj *body)
{
    int64_t when = 0;       /* rot away when this old */
    int64_t corpse_age = 0; /* age of corpse          */
    int rot_adjust= 0;
    short action = -1;
    short revivals = has_omonst(body) ? OMONST(body)->mrevived : 0;

#define TAINT_AGE (50L)        /* age when corpses go bad */
#define TROLL_REVIVE_CHANCE 37 /* 1/37 chance for 50 turns ~ 75% chance */
#define PHOENIX_REVIVE_CHANCE 33
#define GENERAL_REVIVE_CHANCE 40 /* 1/40 chance for 50 turns ~ 70% chance */
#define UNIQUE_REVIVE_CHANCE 32 /* 1/32 chance for 50 turns ~ 65% chance */
#define ROT_AGE (250L)         /* age when corpses rot away */

    /* lizards and lichen don't rot */
    if (body->corpsenm < LOW_PM || !nonrotting_corpse(body->corpsenm))
    { 
        action = ROT_CORPSE;             /* default action: rot away */
        rot_adjust = in_mklev ? 25 : 10; /* give some variation */
        corpse_age = monstermoves - body->age;
        if (corpse_age > ROT_AGE)
            when = rot_adjust;
        else
            when = ROT_AGE - corpse_age;
        when += (int64_t)(rnz(rot_adjust) - rot_adjust);
    }

    if (body->corpsenm >= LOW_PM && is_reviver(&mons[body->corpsenm]))
    {
        if (is_rider(&mons[body->corpsenm]))
        {
            /*
             * Riders always revive.  They have a 1/3 chance per turn
             * of reviving after 12 turns.  Always revive by 500.
             */
            action = REVIVE_MON;
            for (when = 12L; when < 500L; when++)
                if (!rn2(3))
                    break;

        }
        else if (mons[body->corpsenm].geno & G_UNIQ)
        {
            /*
             * Tarrasque and other unique monsters always revive.
             */
            action = REVIVE_MON;
            when = random_unique_revive_delay();
        }
        else if (body->corpsenm == PM_PHOENIX && !body->norevive)
        {
            /*
             * Phoenixes always revive on the Elemental Planes and the first time everywhere.
             * On the second and subsequent times, they have 80% or lower chance in Gehennom and 
             * and on Primaterial Plane 95% or lower chance. However, after 4 revivals in Gehennom and 20 otherwise, they have just
             * 50% chance of riving. If they do revive, they have a 1/33 chance per turn of 
             * reviving after 25 turns. They always revive by 500.
             */
            if (In_endgame(&u.uz) || !revivals ? TRUE : revivals >= (Inhell ? 4 : 20) ? rn2(2) : Inhell ? rn2(5 - (revivals - 1)) : rn2(20 - (revivals - 1) * 5))
            {
                action = REVIVE_MON;
                for (when = 25L; when < 500L; when++)
                    if (!rn2(PHOENIX_REVIVE_CHANCE))
                        break;
            }
        }
        else if (mons[body->corpsenm].mlet == S_TROLL)
        {
            int64_t age;
            for (age = 2; age <= TAINT_AGE; age++)
                if (!rn2(TROLL_REVIVE_CHANCE)) 
                { /* troll revives */
                    action = REVIVE_MON;
                    when = age;
                    break;
                }
        }
        else if(!body->norevive)
        {
            /* Base case here for all other monsters */
            int64_t age;
            for (age = 2; age <= TAINT_AGE; age++)
                if (!rn2(GENERAL_REVIVE_CHANCE))
                { /* monster revives */
                    action = REVIVE_MON;
                    when = age;
                    break;
                }
        }
    }

    if (body->norevive)
        body->norevive = 0;

    if(action > -1 && when > 0)
        (void) start_timer(when, TIMER_OBJECT, action, obj_to_any(body));

}

/* Turns until a unique reviving monster, such as the Tarrasque, attempts to revive */
int64_t
random_unique_revive_delay(void)
{
    int64_t when;

    for (when = 24L; when < 500L; when++)
        if (!rn2(UNIQUE_REVIVE_CHANCE))
            break;

    return when;
}

static void
maybe_adjust_light(struct obj *obj, int old_range)
{
    char buf[BUFSZ];
    xchar ox, oy;
    int new_range = current_arti_light_radius(obj), delta = new_range - old_range;

    /* radius of light emitting artifact varies by curse/bless state
       so will change after blessing or cursing */
    if (delta) {
        obj_adjust_light_radius(obj, new_range);
        /* simplifying assumptions:  hero is wielding this object;
           artifacts have to be in use to emit light and monsters'
           gear won't change bless or curse state */
        if (!Blind && get_obj_location(obj, &ox, &oy, 0)) {
            *buf = '\0';
            if (iflags.last_msg == PLNMSG_OBJ_GLOWS)
                /* we just saw "The <obj> glows <color>." from dipping */
                Strcpy(buf, (obj->quan == 1L) ? "It" : "They");
            else if (carried(obj) || cansee(ox, oy))
                Strcpy(buf, Yname2(obj));
            if (*buf) {
                /* initial activation says "dimly" if cursed,
                   "brightly" if uncursed, and "brilliantly" if blessed;
                   when changing intensity, using "less brightly" is
                   straightforward for dimming, but we need "brighter"
                   rather than "more brightly" for brightening; ugh */
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s %s %s%s.", buf, otense(obj, "shine"),
                      (abs(delta) > 1) ? "much " : "",
                      (delta > 0) ? "brighter" : "less brightly");
            }
        }
    }
}

static void
maybe_adjust_sound_volume(struct obj *obj, double old_volume)
{
    char buf[BUFSZ];
    xchar ox, oy;
    double new_volume = obj_ambient_sound_volume(obj), delta = new_volume - old_volume;

    /* radius of light emitting artifact varies by curse/bless state
       so will change after blessing or cursing */
    if (delta) 
    {
        obj_adjust_sound_volume(obj, new_volume);
        /* simplifying assumptions:  hero is wielding this object;
           artifacts have to be in use to emit light and monsters'
           gear won't change bless or curse state */
        if (!Blind && get_obj_location(obj, &ox, &oy, 0)) 
        {
            *buf = '\0';
            Strcpy(buf, (obj->quan == 1L) ? "An object" : "Objects");
            if (carried(obj) || cansee(ox, oy))
                Strcpy(buf, Yname2(obj));

            if (*buf)
            {
                pline("%s %s sound %s%s.", buf, otense(obj, "make"),
                    (absd(delta) > 1.0) ? "much " : "",
                    (delta > 0.0) ? "louder" : "more quietly");
            }
        }
    }
}

/*
 *      bless(), curse(), unbless(), uncurse() -- any relevant message
 *      about glowing amber/black/&c should be delivered prior to calling
 *      these routines to make the actual curse/bless state change.
 */

void
bless(struct obj *otmp)
{
    if (!otmp)
        return;

    int old_light = 0;
    double old_volume = 0;

    if (otmp->oclass == COIN_CLASS)
        return;
    if (is_obj_lamplit(otmp))
        old_light = current_arti_light_radius(otmp);
    if (is_obj_makingsound(otmp))
        old_volume = obj_ambient_sound_volume(otmp);
    set_obj_cursed(otmp, 0);
    set_obj_blessed(otmp, 1);
    if (carried(otmp) && (confers_luck(otmp) || confers_unluck(otmp)))
        updateabon();
    else if (Is_weight_changing_bag(otmp))
        otmp->owt = weight(otmp);
    else if (otmp->otyp == FIGURINE && otmp->timed)
        (void) stop_timer(FIG_TRANSFORM, obj_to_any(otmp));
    if (is_obj_lamplit(otmp))
        maybe_adjust_light(otmp, old_light);
    if (is_obj_makingsound(otmp))
        maybe_adjust_sound_volume(otmp, old_volume);
    return;
}

void
unbless(struct obj *otmp)
{
    if (!otmp)
        return;

    int old_light = 0;
    double old_volume = 0;

    if (is_obj_lamplit(otmp))
        old_light = current_arti_light_radius(otmp);
    if (is_obj_makingsound(otmp))
        old_volume = obj_ambient_sound_volume(otmp);
    set_obj_blessed(otmp, 0);
    if (carried(otmp) && (confers_luck(otmp) || confers_unluck(otmp)))
        updateabon();
    else if (Is_weight_changing_bag(otmp))
        otmp->owt = weight(otmp);
    if (is_obj_lamplit(otmp))
        maybe_adjust_light(otmp, old_light);
    if (is_obj_makingsound(otmp))
        maybe_adjust_sound_volume(otmp, old_volume);
}

void
curse(struct obj *otmp)
{
    if (!otmp)
        return;

    unsigned already_cursed;
    int old_light = 0;
    double old_volume = 0;

    if (otmp->oclass == COIN_CLASS)
        return;
    if (is_obj_lamplit(otmp))
        old_light = current_arti_light_radius(otmp);
    if (is_obj_makingsound(otmp))
        old_volume = obj_ambient_sound_volume(otmp);
    already_cursed = is_obj_cursed(otmp);
    set_obj_blessed(otmp, 0);
    if(is_obj_uncurseable(otmp))
        set_obj_cursed(otmp, 0);
    else
        set_obj_cursed(otmp, 1);
    /* welded two-handed weapon interferes with some armor removal */
    if (is_obj_cursed(otmp))
    {
        if (otmp == uwep && bimanual(uwep))
            reset_remarm();
        /* some cursed items need immediate updating */
        if (carried(otmp) && (confers_luck(otmp) || confers_unluck(otmp))) {
            updateabon();
        }
        else if (Is_weight_changing_bag(otmp)) {
            otmp->owt = weight(otmp);
        }
        else if (otmp->otyp == FIGURINE) {
            if (otmp->corpsenm != NON_PM && !dead_species(otmp->corpsenm, TRUE)
                && (carried(otmp) || mcarried(otmp)))
                attach_fig_transform_timeout(otmp);
        }
        else if (otmp->oclass == SPBOOK_CLASS) {
            /* if book hero is reading becomes cursed, interrupt */
            if (!already_cursed)
                book_cursed(otmp);
        }
        if (is_obj_lamplit(otmp))
            maybe_adjust_light(otmp, old_light);
        if (is_obj_makingsound(otmp))
            maybe_adjust_sound_volume(otmp, old_volume);
    }
    return;
}

void
uncurse(struct obj *otmp)
{
    if (!otmp)
        return;

    int old_light = 0;
    double old_volume = 0;

    if (is_obj_lamplit(otmp))
        old_light = current_arti_light_radius(otmp);
    if (is_obj_makingsound(otmp))
        old_volume = obj_ambient_sound_volume(otmp);
    set_obj_cursed(otmp, 0);
    if (carried(otmp) && (confers_luck(otmp) || confers_unluck(otmp)))
        updateabon();
    else if (Is_weight_changing_bag(otmp))
        otmp->owt = weight(otmp);
    else if (otmp->otyp == FIGURINE && otmp->timed)
        (void) stop_timer(FIG_TRANSFORM, obj_to_any(otmp));
    if (is_obj_lamplit(otmp))
        maybe_adjust_light(otmp, old_light);
    if (is_obj_makingsound(otmp))
        maybe_adjust_sound_volume(otmp, old_volume);
    return;
}

void
blessorcurse(struct obj *otmp, int chance)
{
    if (!otmp)
        return;

    if (is_obj_blessed(otmp) || is_obj_cursed(otmp))
        return;

    if (!rn2(chance)) {
        if (!rn2(2)) {
            curse(otmp);
        } else {
            bless(otmp);
        }
    }
    return;
}

int
bcsign(struct obj *otmp)
{
    return (!!is_obj_blessed(otmp) - !!is_obj_cursed(otmp));
}

/*
 *  Calculate the weight of the given object.  This will recursively follow
 *  and calculate the weight of any containers.
 *
 *  Note:  It is possible to end up with an incorrect weight if some part
 *         of the code messes with a contained object and doesn't update the
 *         container's weight.
 */
unsigned int
get_item_base_weight(struct obj *obj)
{
    if (!obj)
        return 0U;

    unsigned int tmp = objects[obj->otyp].oc_weight;
    double matmult = 1.0;
    if (obj->material != objects[obj->otyp].oc_material)
    {
        double curmult = material_definitions[obj->material].weight_multiplier > 0 ? material_definitions[obj->material].weight_multiplier : 1.0;
        double basemult = material_definitions[objects[obj->otyp].oc_material].weight_multiplier > 0 ? material_definitions[objects[obj->otyp].oc_material].weight_multiplier : 1.0;
        matmult = curmult / basemult;
    }
    tmp = (unsigned int)max(0.0, ((double)tmp * matmult));
    return tmp;
}

int
weight(struct obj *obj)
{
    int wt = (int)get_item_base_weight(obj);

    if (has_obj_mythic_lightness(obj))
        wt /= 8;

    /* glob absorpsion means that merging globs accumulates weight while
       quantity stays 1, so update 'wt' to reflect that, unless owt is 0,
       when we assume this is a brand new glob so use objects[].oc_weight */
    if (is_obj_globby(obj) && obj->owt > 0)
        wt = obj->owt;
    if (Is_container(obj) || obj->otyp == STATUE) {
        struct obj *contents;
        int cwt = 0;

        if (obj->otyp == STATUE && obj->corpsenm >= LOW_PM)
            wt = (int) obj->quan * ((int) mons[obj->corpsenm].cwt * 3 / 2);

        if ((objects[obj->otyp].oc_flags4 & O4_CONTAINER_MAY_CONTAIN_MONSTER))
        {
            struct monst* mtmp = (struct monst*)0;
            if (has_omonst(obj))
            {
                mtmp = get_mtraits(obj, FALSE);
                if (mtmp && mtmp->data)
                {
                    cwt += (int)obj->quan * ((int)mtmp->data->cwt);
                }
            }
            
            if(!mtmp && obj->corpsenm >= LOW_PM)
                cwt += (int)obj->quan * ((int)mons[obj->corpsenm].cwt);
        }

        for (contents = contained_object_chain(obj); contents; contents = contents->nobj)
        {
            if (obj->otyp == BAG_OF_WIZARDRY && is_obj_weight_reduced_by_wizardry(contents))
                cwt += is_obj_cursed(obj) ? (weight(contents) * 2) : is_obj_blessed(obj) ? ((weight(contents) + 15) / 16)
                : ((weight(contents) + 7) / 8);
            else if (obj->otyp == BAG_OF_TREASURE_HAULING && is_obj_weight_reduced_by_treasure_hauling(contents))
                cwt += is_obj_cursed(obj) ? (weight(contents) * 2) : is_obj_blessed(obj) ? ((weight(contents) + 63) / 64)
                : ((weight(contents) + 31) / 32);
            else if (obj->otyp == BAG_OF_THE_GLUTTON && is_obj_weight_reduced_by_the_glutton(contents))
                cwt += is_obj_cursed(obj) ? (weight(contents) * 2) : is_obj_blessed(obj) ? ((weight(contents) + 19) / 20)
                : ((weight(contents) + 9) / 10);
            else
                cwt += weight(contents);
        }
        /*
         *  The weight of bags of holding is calculated as the weight
         *  of the bag plus the weight of the bag's contents modified
         *  as follows:
         *
         *      Bag status      Weight of contents
         *      ----------      ------------------
         *      cursed                  2x
         *      blessed                 x/4 [rounded up: (x+3)/4]
         *      otherwise               x/2 [rounded up: (x+1)/2]
         *
         *  The macro DELTA_CWT in pickup.c also implements these
         *  weight equations.
         */
        if (obj->otyp == BAG_OF_HOLDING)
            cwt = is_obj_cursed(obj) ? (cwt * 2) : is_obj_blessed(obj) ? ((cwt + 3) / 4)
                                                         : ((cwt + 1) / 2);

        return wt + cwt;
    }
    if (obj->otyp == CORPSE && obj->corpsenm >= LOW_PM) {
        int64_t long_wt = obj->quan * (int64_t) mons[obj->corpsenm].cwt;

        wt = (long_wt > LARGEST_INT) ? LARGEST_INT : (int) long_wt;
        if (obj->oeaten)
            wt = eaten_stat(wt, obj);
        return wt;
    } else if (obj->oclass == FOOD_CLASS && obj->oeaten) {
        return eaten_stat((int) obj->quan * wt, obj);
    } else if (obj->oclass == COIN_CLASS) {
        return (int) ((obj->quan - 1) / 10L) + 1;
    } else if (obj->otyp == HEAVY_IRON_BALL && obj->owt != 0) {
        return (int) obj->owt; /* kludge for "very" heavy iron ball */
    } else if (is_obj_candelabrum(obj) && obj->special_quality > 0) {
        return wt + obj->special_quality * (int) objects[TALLOW_CANDLE].oc_weight;
    }
    return (wt ? wt * (int) obj->quan : ((int) obj->quan + 1) >> 1);
}

static const int treefruits[] = { APPLE, ORANGE, PEAR, BANANA, POMEGRANATE, EUCALYPTUS_LEAF, FIG, DRAGON_FRUIT };

struct obj *
rnd_treefruit_at(int x, int y)
{
    return mksobj_at(treefruits[rn2(SIZE(treefruits))], x, y, TRUE, FALSE);
}

int64_t
get_random_gold_amount(void)
{
    int64_t mul = rnd(30 / max(12 - depth(&u.uz), 2));
    int64_t amount = (int64_t)(1 + rnd(level_difficulty() + 2) * mul);
    return amount;
}

void
set_random_gold_amount(struct obj *otmp)
{
    if (!otmp || otmp->otyp != GOLD_PIECE)
        return;

    int64_t amount = get_random_gold_amount();
    otmp->quan = amount;
    otmp->owt = weight(otmp);
}


struct obj *
mkgold(int64_t amount, int x, int y)
{
    struct obj *gold = g_at(x, y);

    if (amount <= 0L) {
        amount = get_random_gold_amount();
    }
    if (gold) {
        gold->quan += amount;
    } else {
        gold = mksobj_at(GOLD_PIECE, x, y, TRUE, FALSE);
        gold->quan = amount;
    }
    gold->owt = weight(gold);
    return gold;
}

/* return TRUE if the corpse has special timing */
#define special_corpse(mnum)                                                 \
    (nonrotting_corpse(mnum) || is_reviver_corpse(mnum))

/*
 * Parameters:
 *   objtype: CORPSE or STATUE
 */
/*
 * OEXTRA note: Passing mtmp causes mtraits to be saved
 * even if ptr passed as well, but ptr is always used for
 * the corpse type (corpsenm). That allows the corpse type
 * to be different from the original monster,
 *      i.e.  vampire -> human corpse
 * yet still allow restoration of the original monster upon
 * resurrection.
 */
struct obj *
mkcorpstat(int objtype, struct monst *mtmp, struct permonst *ptr, int x, int y, unsigned corpstatflags)
{
    struct obj *otmp;
    boolean init = ((corpstatflags & CORPSTAT_INIT) != 0);
    
    if (objtype != CORPSE && objtype != STATUE)
        impossible("making corpstat type %d", objtype);

    if (x == 0 && y == 0) 
    { /* special case - random placement */
        otmp = mksobj(objtype, init, FALSE, FALSE);
        if (otmp)
            (void) rloco(otmp);
    }
    else
        otmp = mksobj_at(objtype, x, y, init, FALSE);

    if (otmp) 
    {
        if (mtmp) 
        {
            if (!ptr)
                ptr = mtmp->data;
            save_mtraits(otmp, mtmp);
        }
        /* use the corpse or statue produced by mksobj() as-is
           unless `ptr' is non-null */
        if (ptr) 
        {
            int old_corpsenm = otmp->corpsenm;

            otmp->corpsenm = monsndx(ptr);
            if (otmp->otyp == CORPSE && (special_corpse(old_corpsenm)
                                         || special_corpse(otmp->corpsenm))) 
            {
                obj_stop_timers(otmp);
                start_corpse_timeout(otmp);
            }
        }

        /* Change the corpse's material to match the monster's body material */
        if (objtype == CORPSE)
        {
            if (!ptr && otmp->corpsenm >= LOW_PM && otmp->corpsenm < NUM_MONSTERS)
                ptr = &mons[otmp->corpsenm];

            if (ptr && ptr->body_material_type != MAT_NONE)
            {
                otmp->material = ptr->body_material_type;
                otmp->owt = weight(otmp);
            }
        }
    }
    return otmp;
}

/*
 * Return the type of monster that this corpse will
 * revive as, even if it has a monster structure
 * attached to it. In that case, you can't just
 * use obj->corpsenm, because the stored monster
 * type can, and often is, different.
 * The return value is an index into mons[].
 */
int
corpse_revive_type(struct obj *obj)
{
    int revivetype;
    struct monst *mtmp;
    if (has_omonst(obj)
        && ((mtmp = get_mtraits(obj, FALSE)) != (struct monst *) 0)) {
        /* mtmp is a temporary pointer to a monster's stored
        attributes, not a real monster */
        revivetype = mtmp->mnum;
    } else
        revivetype = obj->corpsenm;
    return revivetype;
}

/*
 * Attach a monster id to an object, to provide
 * a lasting association between the two.
 */
struct obj *
obj_attach_mid(struct obj *obj, unsigned mid)
{
    if (!mid || !obj)
        return (struct obj *) 0;
    newomid(obj);
    *OMID(obj) = mid;
    return obj;
}

static void
save_mtraits(struct obj *obj, struct monst *mtmp)
{
    if (is_mon_ispriest(mtmp))
        forget_temple_entry(mtmp); /* EPRI() */
    if (is_mon_issmith(mtmp))
        forget_smithy_entry(mtmp); /* ESMI() */
    if (is_mon_isnpc(mtmp))
        forget_npc_entry(mtmp); /* ENPC() */
    if (!has_omonst(obj))
        newomonst(obj);
    if (has_omonst(obj)) 
    {
        struct monst *mtmp2 = OMONST(obj);

        struct mextra* mextra = mtmp2->mextra;
        *mtmp2 = *mtmp;
        mtmp2->mextra = mextra;

        /* invalidate pointers */
        /* m_id is needed to know if this is a revived quest leader */
        /* but m_id must be cleared when loading bones */
        mtmp2->nmon = (struct monst *) 0;
        //mtmp2->data = (struct permonst *) 0; /* This sounds very dangerous to set to zero */
        mtmp2->minvent = (struct obj *) 0;
        mtmp2->mw = (struct obj*)0;
        if (mtmp->mextra)
            copy_mextra(mtmp2, mtmp);
    }
}

/* returns a pointer to a new monst structure based on
 * the one contained within the obj.
 */
struct monst *
get_mtraits(struct obj *obj, boolean copyof)
{
    struct monst *mtmp = (struct monst *) 0;
    struct monst *mnew = (struct monst *) 0;

    if (has_omonst(obj))
        mtmp = OMONST(obj);
    if (mtmp) {
        if (copyof) {
            mnew = newmonst();
            *mnew = *mtmp;
            mnew->mextra = (struct mextra *) 0;
            if (mtmp->mextra)
                copy_mextra(mnew, mtmp);
        } else {
            /* Never insert this returned pointer into mon chains! */
            mnew = mtmp;
        }

        if (mnew && !mnew->data)
            mnew->data = &mons[mnew->mnum];
    }

    return mnew;
}

/*
 * Parameters:
 *   objtype: CORPSE or STATUE
 */
/* make an object named after someone listed in the scoreboard file */
struct obj *
mk_tt_object(int objtype, int x, int y)
{
    struct obj *otmp, *otmp2;
    boolean initialize_it;

    /* player statues never contain books */
    initialize_it = (objtype != STATUE);
    if ((otmp = mksobj_at(objtype, x, y, initialize_it, FALSE)) != 0) {
        /* tt_oname will return null if the scoreboard is empty */
        if ((objtype == STATUE || objtype == CORPSE) && (otmp2 = tt_oname(otmp)) != 0)
            otmp = otmp2;
        else
            set_corpsenm(otmp, rn2(PM_WIZARD - PM_ARCHAEOLOGIST + 1) + PM_ARCHAEOLOGIST);
    }
    return otmp;
}

/*
 * Parameters:
 *   objtype: CORPSE or STATUE
 */
/* make a new corpse or statue, uninitialized if a statue (i.e. no books) */
struct obj *
mk_named_object(int objtype, struct permonst *ptr, int x, int y, const char *nm)
{
    struct obj *otmp;
    unsigned corpstatflags =
        (objtype != STATUE) ? CORPSTAT_INIT : CORPSTAT_NONE;

    otmp = mkcorpstat(objtype, (struct monst *) 0, ptr, x, y, corpstatflags);
    if (nm)
        otmp = oname(otmp, nm);
    return otmp;
}

boolean
is_flammable(struct obj *otmp)
{
    int omat = otmp->material;

    /* Candles and torches can be burned, but they're not flammable in the sense that
     * they can't get fire damage and it makes no sense for them to be
     * fireproofed.
     */
    if (is_candle(otmp) || is_torch(otmp))
        return FALSE;

    if ((get_obj_oc_flags(otmp) & O1_FIRE_RESISTANT) != 0)
        return FALSE;

    return (boolean)material_definitions[omat].flammable; // ((omat <= MAT_WOOD && omat != MAT_LIQUID) || omat == MAT_PLASTIC);
}

boolean
is_rottable(struct obj *otmp)
{
    if (get_obj_oc_flags(otmp) & O1_ROT_RESISTANT)
        return FALSE;

    return (boolean)material_definitions[otmp->material].rottable;// <= MAT_WOOD && objects[otyp].oc_material != MAT_LIQUID);
}

boolean
is_polymorphable(struct obj *otmp)
{
    if (get_obj_oc_flags(otmp) & O1_POLYMORPH_RESISTANT)
        return FALSE;

    if ((otmp->otyp == CORPSE || otmp->otyp == EGG || otmp->otyp == TIN) && otmp->corpsenm >= LOW_PM && otmp->corpsenm < NUM_MONSTERS && (mons[otmp->corpsenm].mresists2 & MR2_POLYMORPH_RESISTANCE) != 0)
        return FALSE;

    return TRUE;
}

/*
 * These routines maintain the single-linked lists headed in level.objects[][]
 * and threaded through the nexthere fields in the object-instance structure.
 */

/* put the object at the given location */
void
place_object(struct obj *otmp, int x, int y)
{
    struct obj *otmp2 = level.objects[x][y];

    if (otmp->where != OBJ_FREE)
    {
        panic("place_object: obj not free");
        return;
    }

    obj_no_longer_held(otmp);
    /* (could bypass this vision update if there is already a boulder here) */
    if (otmp->otyp == BOULDER)
        block_vision_and_hearing_at_point(x, y); /* vision */

    /* obj goes under boulders */
    if (otmp2 && (otmp2->otyp == BOULDER))
    {
        otmp->nexthere = otmp2->nexthere;
        otmp2->nexthere = otmp;
    } 
    else 
    {
        otmp->nexthere = otmp2;
        level.objects[x][y] = otmp;
    }

    /* set the new object's location */
    otmp->ox = otmp->ox0 = x;
    otmp->oy = otmp->oy0 = y;

    otmp->where = OBJ_FLOOR;

    /* add to floor chain */
    otmp->nobj = fobj;
    fobj = otmp;
    if (otmp->timed)
        obj_timer_checks(otmp, x, y, 0);
}

/* put the memory object at the given location */
void
place_memory_object(struct obj *otmp, int x, int y)
{
    struct obj* otmp2 = level.locations[x][y].hero_memory_layers.memory_objchn;

    if (otmp->where != OBJ_FREE)
    {
        panic("place_memory_object: obj not free");
        return;
    }

    /* obj goes under boulders */
    if (otmp2 && (otmp2->otyp == BOULDER))
    {
        otmp->nexthere = otmp2->nexthere;
        otmp2->nexthere = otmp;
    }
    else
    {
        otmp->nexthere = otmp2;
        level.locations[x][y].hero_memory_layers.memory_objchn = otmp;
    }

    /* set the new object's location */
    otmp->ox = x;
    otmp->oy = y;

    otmp->where = OBJ_MEMORY;

    /* add to memory chain */
    if (!memoryobjs)
        lastmemoryobj = otmp;
    otmp->nobj = memoryobjs;
    memoryobjs = otmp; /* Last object stays the same */

    /* If there is a memory object, then it must be flagged as shown */
    if (!level.locations[x][y].hero_memory_layers.memory_objchn)
        level.locations[x][y].hero_memory_layers.layer_flags |= LFLAGS_SHOWING_MEMORY;
}

void
remove_memory_object(struct obj *otmp)
{
    xchar x = otmp->ox;
    xchar y = otmp->oy;

    if (otmp->where != OBJ_MEMORY)
    {
        panic("remove_memory_object: obj not in hero memory: otyp=%d, where=%d", otmp->otyp, otmp->where);
        return;
    }
    extract_nexthere(otmp, &level.locations[x][y].hero_memory_layers.memory_objchn);
    extract_nobj(otmp, &memoryobjs);
    update_last_memoryobj();
}

void
update_last_memoryobj(void)
{
    if (!memoryobjs)
    {
        lastmemoryobj = 0;
        return;
    }
    struct obj* otmp;
    for (otmp = memoryobjs; otmp->nobj; otmp = otmp->nobj)
        ;
    lastmemoryobj = otmp;
}

#define ROT_ICE_ADJUSTMENT 2 /* rotting on ice takes 2 times as long */

/* If ice was affecting any objects correct that now
 * Also used for starting ice effects too. [zap.c]
 */
void
obj_ice_effects(int x, int y, boolean do_buried)
{
    struct obj *otmp;

    for (otmp = level.objects[x][y]; otmp; otmp = otmp->nexthere) {
        if (otmp->timed)
            obj_timer_checks(otmp, x, y, 0);
    }
    if (do_buried) {
        for (otmp = level.buriedobjlist; otmp; otmp = otmp->nobj) {
            if (otmp->ox == x && otmp->oy == y) {
                if (otmp->timed)
                    obj_timer_checks(otmp, x, y, 0);
            }
        }
    }
}

/*
 * Returns an obj->age for a corpse object on ice, that would be the
 * actual obj->age if the corpse had just been lifted from the ice.
 * This is useful when just using obj->age in a check or calculation because
 * rot timers pertaining to the object don't have to be stopped and
 * restarted etc.
 */
int64_t
peek_at_iced_corpse_age(struct obj *otmp)
{
    int64_t age, retval = otmp->age;

    if (otmp->otyp == CORPSE && (otmp->speflags & SPEFLAGS_CORPSE_ON_ICE)) {
        /* Adjust the age; must be same as obj_timer_checks() for off ice*/
        age = monstermoves - otmp->age;
        retval += age * (ROT_ICE_ADJUSTMENT - 1) / ROT_ICE_ADJUSTMENT;
        debugpline3(
          "The %s age has ice modifications: otmp->age = %ld, returning %ld.",
                    s_suffix(doname(otmp)), otmp->age, retval);
        debugpline1("Effective age of corpse: %ld.", monstermoves - retval);
    }
    return retval;
}

/*
 * Parameters:
 *   force: 0 = no force so do checks, <0 = force off, >0 force on
 */
static void
obj_timer_checks(struct obj *otmp, xchar x, xchar y, int force)
{
    int64_t tleft = 0L;
    short action = ROT_CORPSE;
    boolean restart_timer = FALSE;
    boolean on_floor = (otmp->where == OBJ_FLOOR);
    boolean buried = (otmp->where == OBJ_BURIED);

    /* Check for corpses just placed on or in ice */
    if (otmp->otyp == CORPSE && (on_floor || buried) && is_ice(x, y)) {
        tleft = stop_timer(action, obj_to_any(otmp));
        if (tleft == 0L) {
            action = REVIVE_MON;
            tleft = stop_timer(action, obj_to_any(otmp));
        }
        if (tleft != 0L) {
            int64_t age;

            /* mark the corpse as being on ice */
            otmp->speflags |= SPEFLAGS_CORPSE_ON_ICE;
            debugpline3("%s is now on ice at <%d,%d>.", The(xname(otmp)), x,
                        y);
            /* Adjust the time remaining */
            tleft *= ROT_ICE_ADJUSTMENT;
            restart_timer = TRUE;
            /* Adjust the age; time spent off ice needs to be multiplied
               by the ice adjustment and subtracted from the age so that
               later calculations behave as if it had been on ice during
               that time (longwinded way of saying this is the inverse
               of removing it from the ice and of peeking at its age). */
            age = monstermoves - otmp->age;
            otmp->age = monstermoves - (age * ROT_ICE_ADJUSTMENT);
        }

    /* Check for corpses coming off ice */
    } else if (force < 0 || (otmp->otyp == CORPSE && (otmp->speflags & SPEFLAGS_CORPSE_ON_ICE)
                             && !((on_floor || buried) && is_ice(x, y)))) {
        tleft = stop_timer(action, obj_to_any(otmp));
        if (tleft == 0L) {
            action = REVIVE_MON;
            tleft = stop_timer(action, obj_to_any(otmp));
        }
        if (tleft != 0L) {
            int64_t age;

            otmp->speflags &= ~SPEFLAGS_CORPSE_ON_ICE;
            debugpline3("%s is no longer on ice at <%d,%d>.",
                        The(xname(otmp)), x, y);
            /* Adjust the remaining time */
            tleft /= ROT_ICE_ADJUSTMENT;
            restart_timer = TRUE;
            /* Adjust the age */
            age = monstermoves - otmp->age;
            otmp->age += age * (ROT_ICE_ADJUSTMENT - 1) / ROT_ICE_ADJUSTMENT;
        }
    }

    /* now re-start the timer with the appropriate modifications */
    if (restart_timer)
        (void) start_timer(tleft, TIMER_OBJECT, action, obj_to_any(otmp));
}

#undef ROT_ICE_ADJUSTMENT

void
remove_object(struct obj *otmp)
{
    debugprint("remove_object, otyp=%d", otmp->otyp);

    xchar x = otmp->ox;
    xchar y = otmp->oy;

    if (otmp->where != OBJ_FLOOR)
    {
        panic("remove_object: obj not on floor, otyp=%d", otmp->otyp);
        return;
    }
    extract_nexthere(otmp, &level.objects[x][y]);
    extract_nobj(otmp, &fobj);
    /* update vision iff this was the only boulder at its spot */
    if (otmp->otyp == BOULDER && !sobj_at(BOULDER, x, y))
        unblock_vision_and_hearing_at_point(x, y); /* vision */
    if (otmp->timed)
        obj_timer_checks(otmp, x, y, 0);
}

/* throw away all of a monster's inventory */
void
discard_minvent(struct monst *mtmp)
{
    struct obj *otmp, *mwep = MON_WEP(mtmp);
    boolean keeping_mon = (!DEADMONSTER(mtmp));
    debugprint("discard_minvent");
    //context.suppress_container_deletion_warning = 1;
    while ((otmp = mtmp->minvent) != 0) {
        /* this has now become very similar to m_useupall()... */
        obj_extract_self(otmp);
        if (otmp->owornmask) 
        {
            if (keeping_mon) 
            {
                if (otmp == mwep)
                    mwepgone(mtmp), mwep = 0;
                mtmp->worn_item_flags &= ~otmp->owornmask;
                otmp->owornmask = 0L;
                update_all_mon_statistics(mtmp, TRUE);
                if (mtmp == u.usteed && otmp->otyp == SADDLE)
                    dismount_steed(DISMOUNT_FELL);
            }
            otmp->owornmask = 0L; /* obfree() expects this */
        }

        if (otmp->oartifact)
            artifact_taken_away(otmp->oartifact);

        debugprint("discard_minvent: %d", otmp->otyp);
        obfree(otmp, (struct obj *) 0); /* dealloc_obj() isn't sufficient */
    }
    //context.suppress_container_deletion_warning = 0;
}

/*
 * Free obj from whatever list it is on in preparation for deleting it
 * or moving it elsewhere; obj->where will end up set to OBJ_FREE.
 * Doesn't handle unwearing of objects in hero's or monsters' inventories.
 *
 * Object positions:
 *      OBJ_FREE        not on any list
 *      OBJ_FLOOR       fobj, level.locations[][] chains (use remove_object)
 *      OBJ_CONTAINED   cobj chain of container object
 *      OBJ_INVENT      hero's invent chain (use freeinv)
 *      OBJ_MINVENT     monster's invent chain
 *      OBJ_MIGRATING   migrating chain
 *      OBJ_BURIED      level.buriedobjs chain
 *      OBJ_ONBILL      on billobjs chain
 *      OBJ_MEMORY      on memoryobjs chain
 */
void
obj_extract_self(struct obj *obj)
{
    switch (obj->where) {
    case OBJ_FREE:
        break;
    case OBJ_FLOOR:
        remove_object(obj);
        break;
    case OBJ_CONTAINED:
        extract_nobj(obj, &obj->ocontainer->cobj);
        container_weight(obj->ocontainer);
        obj->ocontainer = (struct obj *) 0; /* clear stale back-link */
        break;
    case OBJ_INVENT:
        freeinv(obj);
        break;
    case OBJ_MINVENT:
        extract_nobj(obj, &obj->ocarry->minvent);
        obj->ocarry = (struct monst *) 0; /* clear stale back-link */
        break;
    case OBJ_MIGRATING:
        extract_nobj(obj, &migrating_objs);
        break;
    case OBJ_BURIED:
        extract_nobj(obj, &level.buriedobjlist);
        break;
    case OBJ_ONBILL:
        extract_nobj(obj, &billobjs);
        break;
    case OBJ_MEMORY:
        remove_memory_object(obj);
        break;
    case OBJ_MAGIC:
        extract_nobj(obj, &magic_objs);
        break;
    default:
        panic("obj_extract_self: otyp=%d, where=%d, oid=%u", obj->otyp, obj->where, obj->o_id);
        break;
    }
}

/* Extract the given object from the chain, following nobj chain. */
void
extract_nobj(struct obj *obj, struct obj **head_ptr)
{
    struct obj *curr, *prev;

    curr = *head_ptr;
    for (prev = (struct obj *) 0; curr; prev = curr, curr = curr->nobj) {
        if (curr == obj) {
            if (prev)
                prev->nobj = curr->nobj;
            else
                *head_ptr = curr->nobj;
            break;
        }
    }
    if (!curr)
    {
        panic("extract_nobj: object lost, otyp=%d, where=%d, oid=%u", !obj ? -1 : obj->otyp, !obj ? -1 : obj->where, !obj ? 0 : obj->o_id);
        return;
    }
    obj->where = OBJ_FREE;
    obj->nobj = (struct obj *) 0;
}

/*
 * Extract the given object from the chain, following nexthere chain.
 *
 * This does not set obj->where, this function is expected to be called
 * in tandem with extract_nobj, which does set it.
 */
void
extract_nexthere(struct obj *obj, struct obj **head_ptr)
{
    struct obj *curr, *prev;

    curr = *head_ptr;
    for (prev = (struct obj *) 0; curr; prev = curr, curr = curr->nexthere) {
        if (curr == obj) {
            if (prev)
                prev->nexthere = curr->nexthere;
            else
                *head_ptr = curr->nexthere;
            break;
        }
    }
    if (!curr)
    {
        panic("extract_nexthere: object lost");
        return;
    }
    obj->nexthere = (struct obj *) 0;
}

/*
 * Add obj to mon's inventory.  If obj is able to merge with something already
 * in the inventory, then the passed obj is deleted and TRUE is returned.
 * Otherwise FALSE is returned.
 */
boolean
add_to_minv(struct monst *mon, struct obj *obj)
{
    struct obj *otmp;

    if (obj->where != OBJ_FREE)
    {
        panic("add_to_minv: obj not free");
        return FALSE;
    }
    /* merge if possible */
    debugprint("add_to_minv: %d", obj->otyp);
    for (otmp = mon->minvent; otmp; otmp = otmp->nobj)
        if (merged(&otmp, &obj))
            return TRUE; /* obj merged and then free'd */
    /* else insert; don't bother forcing it to end of chain */
    obj->where = OBJ_MINVENT;
    obj->ocarry = mon;
    obj->nobj = mon->minvent;
    mon->minvent = obj;
    return FALSE; /* obj on mon's inventory chain */
}

/*
 * Add obj to container, make sure obj is "free".  Returns (merged) obj.
 * The input obj may be deleted in the process.
 */
struct obj *
add_to_container(struct obj *container, struct obj *obj)
{
    struct obj *otmp;

    if (obj->where != OBJ_FREE)
    {
        panic("add_to_container: obj not free");
        return (struct obj*)0;
    }
    if (container->where != OBJ_INVENT && container->where != OBJ_MINVENT)
        obj_no_longer_held(obj);

    /* merge if possible */
    debugprint("add_to_container: %d", obj->otyp);
    for (otmp = container->cobj; otmp; otmp = otmp->nobj)
        if (merged(&otmp, &obj))
            return otmp;

    obj->where = OBJ_CONTAINED;
    obj->ocontainer = container;
    obj->nobj = container->cobj;
    container->cobj = obj;
    return obj;
}

void
add_to_migration(struct obj *obj)
{
    if (obj->where != OBJ_FREE)
    {
        panic("add_to_migration: obj not free");
        return;
    }

    /* lock picking context becomes stale if it's for this object */
    if (Is_container(obj))
        maybe_reset_pick(obj);

    obj->where = OBJ_MIGRATING;
    obj->nobj = migrating_objs;
    migrating_objs = obj;
}

struct obj*
add_to_magic_chest(struct obj *obj)
{
    if (obj->where != OBJ_FREE)
    {
        panic("add_to_magic_chest: obj not free");
        return (struct obj*)0;
    }

    /* lock picking context becomes stale if it's for this object */
    if (Is_container(obj))
        maybe_reset_pick(obj);

    /* merge if possible */
    debugprint("add_to_magic_chest: %d", obj->otyp);
    struct obj* otmp;
    for (otmp = magic_objs; otmp; otmp = otmp->nobj)
        if (merged(&otmp, &obj))
            return otmp;

    obj->where = OBJ_MAGIC;
    obj->nobj = magic_objs;
    magic_objs = obj;
    return obj;
}

void
add_to_buried(struct obj *obj)
{
    if (obj->where != OBJ_FREE)
    {
        panic("add_to_buried: obj not free");
        return;
    }

    obj->where = OBJ_BURIED;
    obj->nobj = level.buriedobjlist;
    level.buriedobjlist = obj;
}

/* Recalculate the weight of this container and all of _its_ containers. */
static void
container_weight(struct obj *container)
{
    container->owt = weight(container);
    if (container->where == OBJ_CONTAINED)
        container_weight(container->ocontainer);
    /*
        else if (container->where == OBJ_INVENT)
        recalculate load delay here ???
    */
}

/*
 * Deallocate the object.  _All_ objects should be run through here for
 * them to be deallocated.
 */
void
dealloc_obj(struct obj *obj)
{
    if (obj->where != OBJ_FREE)
        panic("dealloc_obj: obj not free: otyp=%d, where=%d, ox=%d, oy=%d", obj->otyp, obj->where, obj->ox, obj->oy);
    if (obj->nobj)
        panic("dealloc_obj with nobj: otyp=%d, where=%d, ox=%d, oy=%d", obj->otyp, obj->where, obj->ox, obj->oy);
    if (obj->cobj)
        panic("dealloc_obj with cobj: otyp=%d, where=%d, ox=%d, oy=%d", obj->otyp, obj->where, obj->ox, obj->oy);

    /* free up any timers attached to the object */
    if (obj->timed)
        obj_stop_timers(obj);

    /*
     * Free up any light sources attached to the object.
     *
     * We may want to just call del_light_source() without any
     * checks (requires a code change there).  Otherwise this
     * list must track all objects that can have a light source
     * attached to it (and also requires lamplit to be set).
     */

    if (obj_sheds_light(obj))
        del_light_source(LS_OBJECT, obj_to_any(obj));

    if (obj_has_sound_source(obj))
        del_sound_source(SOUNDSOURCE_OBJECT, obj_to_any(obj));

    if (obj == thrownobj)
        thrownobj = 0;
    if (obj == kickedobj)
        kickedobj = 0;
    if (obj == trackedobj)
    {
        trackedobj = 0;
        trackedobj_gone = TRUE;
    }
    if (iflags.object_tracking_item_index > 0)
    {
        int i;
        int objcnt = min(iflags.object_tracking_item_index, MAX_TRACKED_OBJECTS);
        for (i = 0; i < objcnt; i++)
        {
            if (obj == iflags.tracked_object_obj[i])
            {
                iflags.tracked_object_gone[i] = TRUE;
            }
        }
    }
    if (context.quick_zap_wand_oid && context.quick_zap_wand_oid == obj->o_id)
    {
        context.quick_zap_wand_oid = 0;
        /* No need to notify GUI, since where must be OBJ_FREE */
    }
    if (context.quick_engrave_obj_oid && context.quick_engrave_obj_oid == obj->o_id)
    {
        context.quick_engrave_obj_oid = 0;
    }
    if (context.quick_pickaxe_obj_oid && context.quick_pickaxe_obj_oid == obj->o_id)
    {
        context.quick_pickaxe_obj_oid = 0;
    }
    if (context.quick_bag_obj_oid && context.quick_bag_obj_oid == obj->o_id)
    {
        context.quick_bag_obj_oid = 0;
    }

    if (obj->oextra)
        dealloc_oextra(obj);
    obj->item_flags |= ITEM_FLAGS_DEBUG_DEALLOCATED;
    free((genericptr_t) obj);
}

/*
 * Parameters:
 *   tipping: caller emptying entire contents; affects shop handling
 */
/* create an object from a horn of plenty; mirrors bagotricks(makemon.c) */
int
hornoplenty(struct obj *horn, boolean tipping)
{
    int objcount = 0;

    if (!horn || horn->otyp != HORN_OF_PLENTY)
    {
        impossible("bad horn o' plenty");
    } 
    else if (horn->charges < 1)
    {
        play_sfx_sound(SFX_GENERAL_OUT_OF_CHARGES);
        pline_ex1(ATR_NONE, CLR_MSG_FAIL, nothing_happens);
    }
    else 
    {
        struct obj *obj;
        const char *what;

        consume_obj_charge(horn, !tipping);
        if (!rn2(13 - min(4, horn->exceptionality)))
        {
            obj = mkobj(POTION_CLASS, FALSE, FALSE);
            if (objects[obj->otyp].oc_magic)
                do 
                {
                    obj->otyp = rnd_class(POT_ELVEN_HERBAL_BREW, POT_WATER);
                } while (obj->otyp == POT_SICKNESS || obj->otyp == POT_POISON || obj->otyp == POT_URINE);
            what = (obj->quan > 1L) ? "Some potions" : "A potion";
        }
        else 
        {
            obj = mkobj(FOOD_CLASS, FALSE, FALSE);
            if (obj->otyp == FOOD_RATION && !rn2(7 - min(4, horn->exceptionality)))
            {
                obj->otyp = LUMP_OF_ROYAL_JELLY;
                obj->material = objects[obj->otyp].oc_material;
            }
            what = "Some food";
        }
        ++objcount;
        pline("%s %s out.", what, vtense(what, "spill"));
        set_obj_blessed(obj, is_obj_blessed(horn));
        set_obj_cursed(obj, is_obj_cursed(horn));
        obj->owt = weight(obj);
        /* using a shop's horn of plenty entails a usage fee and also
           confers ownership of the created item to the shopkeeper */
        if (is_obj_unpaid(horn))
            addtobill(obj, FALSE, FALSE, tipping);
        /* if it ended up on bill, we don't want "(unpaid, N zorkids)"
           being included in its formatted name during next message */
        iflags.suppress_price++;
        if (!tipping) 
        {
            obj = hold_another_object(obj,
                                      u.uswallow
                                        ? "Oops!  %s out of your reach!"
                                        : (Is_airlevel(&u.uz)
                                           || Is_waterlevel(&u.uz)
                                           || levl[u.ux][u.uy].typ < IRONBARS
                                           || levl[u.ux][u.uy].typ >= ICE)
                                          ? "Oops!  %s away from you!"
                                          : "Oops!  %s to the floor!",
                                      The(aobjnam(obj, "slip")), (char *) 0, TRUE);
            nhUse(obj);
        } 
        else
        {
            /* assumes this is taking place at hero's location */
            if (!can_reach_floor(TRUE))
            {
                (void)hitfloor(obj, TRUE); /* does altar check, message, drop */
            }
            else 
            {
                if (IS_ALTAR(levl[u.ux][u.uy].typ))
                    doaltarobj(obj); /* does its own drop message */
                else
                    pline("%s %s to the %s.", Doname2(obj),
                          otense(obj, "drop"), surface(u.ux, u.uy));
                (void) dropyf(obj);
            }
        }
        iflags.suppress_price--;
        if (is_obj_dknown(horn))
            makeknown(HORN_OF_PLENTY);
    }
    return objcount;
}

/* support for wizard-mode's `sanity_check' option */

static const char NEARDATA /* pline formats for insane_object() */
    ofmt0[] = "%s obj %s %s: %s",
    ofmt3[] = "%s [not null] %s %s: %s",
    /* " held by mon %p (%s)" will be appended, filled by M,mon_nam(M) */
    mfmt1[] = "%s obj %s %s (%s)",
    mfmt2[] = "%s obj %s %s (%s) *not*";

/* Check all object lists for consistency. */
void
obj_sanity_check(void)
{
    int x, y;
    struct obj *obj;

    /*
     * TODO:
     *  Should check whether the is_obj_bypass(obj) and/or is_obj_nomerge(obj) bits
     *  are set.  Those are both used for temporary purposes and should
     *  be clear between moves.
     */

    objlist_sanity(fobj, OBJ_FLOOR, "floor sanity");

    /* check that the map's record of floor objects is consistent;
       those objects should have already been sanity checked via
       the floor list so container contents are skipped here */
    for (x = 0; x < COLNO; x++)
        for (y = 0; y < ROWNO; y++)
            for (obj = level.objects[x][y]; obj; obj = obj->nexthere) {
                /* <ox,oy> should match <x,y>; <0,*> should always be empty */
                if (obj->where != OBJ_FLOOR || x == 0
                    || obj->ox != x || obj->oy != y) {
                    char at_fmt[BUFSZ];

                    Sprintf(at_fmt, "%%s obj@<%d,%d> %%s %%s: %%s@<%d,%d>",
                            x, y, obj->ox, obj->oy);
                    insane_object(obj, at_fmt, "location sanity",
                                  (struct monst *) 0);
                }
            }

    objlist_sanity(invent, OBJ_INVENT, "invent sanity");
    objlist_sanity(magic_objs, OBJ_MAGIC, "magic sanity");
    objlist_sanity(migrating_objs, OBJ_MIGRATING, "migrating sanity");
    objlist_sanity(level.buriedobjlist, OBJ_BURIED, "buried sanity");
    objlist_sanity(billobjs, OBJ_ONBILL, "bill sanity");
    objlist_sanity(memoryobjs, OBJ_MEMORY, "memoryobjs sanity");

    mon_obj_sanity(fmon, "minvent sanity");
    mon_obj_sanity(migrating_mons, "migrating minvent sanity");
    /* monsters temporarily in transit;
       they should have arrived with hero by the time we get called */
    if (mydogs) {
        impossible("mydogs sanity [not empty]");
        mon_obj_sanity(mydogs, "mydogs minvent sanity");
    }

    /* objects temporarily freed from invent/floor lists;
       they should have arrived somewhere by the time we get called */
    if (thrownobj)
        insane_object(thrownobj, ofmt3, "thrownobj sanity",
                      (struct monst *) 0);
    if (kickedobj)
        insane_object(kickedobj, ofmt3, "kickedobj sanity",
                      (struct monst *) 0);
    /* current_wand isn't removed from invent while in use, but should
       be Null between moves when we're called */
    if (current_wand)
        insane_object(current_wand, ofmt3, "current_wand sanity",
                      (struct monst *) 0);
}

/* sanity check for objects on specified list (fobj, &c) */
static void
objlist_sanity(struct obj *objlist, int wheretype, const char *mesg)
{
    struct obj *obj;

    for (obj = objlist; obj; obj = obj->nobj) {
        if (obj->where != wheretype)
            insane_object(obj, ofmt0, mesg, (struct monst *) 0);
        if (Has_contents(obj)) {
            if (wheretype == OBJ_ONBILL)
                /* containers on shop bill should always be empty */
                insane_object(obj, "%s obj contains something! %s %s: %s",
                              mesg, (struct monst *) 0);
            check_contained(obj, mesg);
        }
        if (obj->owornmask) {
            char maskbuf[40];
            boolean bc_ok = FALSE;

            switch (obj->where) {
            case OBJ_INVENT:
            case OBJ_MINVENT:
                sanity_check_worn(obj);
                break;
            case OBJ_MIGRATING:
                /* migrating objects overload the owornmask field
                   with a destination code; skip attempt to check it */
                break;
            case OBJ_FLOOR:
                /* note: ball and chain can also be OBJ_FREE, but not across
                   turns so this sanity check shouldn't encounter that */
                bc_ok = TRUE;
            /*FALLTHRU*/
            default:
                if ((obj != uchain && obj != uball) || !bc_ok) {
                    /* discovered an object not in inventory which
                       erroneously has worn mask set */
                    Sprintf(maskbuf, "worn mask 0x%08llx", (long long)obj->owornmask);
                    insane_object(obj, ofmt0, maskbuf, (struct monst *) 0);
                }
                break;
            }
        }
        /* temporary flags that might have been set but which should
           be clear by the time this sanity check is taking place */
        if (is_obj_in_use(obj) || is_obj_bypass(obj) || is_obj_nomerge(obj))
            insane_obj_bits(obj, (struct monst*)0);
    }
}

/* sanity check for objects carried by all monsters in specified list */
static void
mon_obj_sanity(struct monst *monlist, const char *mesg)
{
    struct monst *mon;
    struct obj *obj, *mwep;

    for (mon = monlist; mon; mon = mon->nmon) {
        if (DEADMONSTER(mon)) continue;
        mwep = MON_WEP(mon);
        if (mwep) {
            if (!mcarried(mwep))
                insane_object(mwep, mfmt1, mesg, mon);
            if (mwep->ocarry != mon)
                insane_object(mwep, mfmt2, mesg, mon);
        }
        for (obj = mon->minvent; obj; obj = obj->nobj) {
            if (obj->where != OBJ_MINVENT)
                insane_object(obj, mfmt1, mesg, mon);
            if (obj->ocarry != mon)
                insane_object(obj, mfmt2, mesg, mon);
            check_contained(obj, mesg);
            if (is_obj_in_use(obj) || is_obj_bypass(obj) || is_obj_nomerge(obj))
                insane_obj_bits(obj, mon);
        }
    }
}

static void
insane_obj_bits(struct obj *obj, struct monst *mon)
{
    unsigned o_in_use, o_bypass, o_nomerge;

    o_in_use = is_obj_in_use(obj);
    o_bypass = is_obj_bypass(obj);
    o_nomerge = is_obj_nomerge(obj);

    if (o_in_use || o_bypass || o_nomerge) {
        char infobuf[QBUFSZ];

        Sprintf(infobuf, "flagged%s%s%s",
            o_in_use ? " in_use" : "",
            o_bypass ? " bypass" : "",
            o_nomerge ? " nomerge" : "");
        insane_object(obj, ofmt0, infobuf, mon);
    }
}

/* This must stay consistent with the defines in obj.h. */
static const char *obj_state_names[NOBJ_STATES] = { "free",      "floor",
                                                    "contained", "invent",
                                                    "minvent",   "migrating",
                                                    "buried",    "onbill",
                                                    "heromemory", "magic" };

static const char *
where_name(struct obj *obj)
{
    static char unknown[32]; /* big enough to handle rogue 64-bit int */
    int where;

    if (!obj)
        return "nowhere";
    where = obj->where;
    if (where < 0 || where >= NOBJ_STATES || !obj_state_names[where]) {
        Sprintf(unknown, "unknown[%d]", where);
        return unknown;
    }
    return obj_state_names[where];
}

static void
insane_object(struct obj *obj, const char *fmt, const char *mesg, struct monst *mon)
{
    const char *objnm, *monnm;
    char altfmt[BUFSZ];

    objnm = monnm = "null!";
    if (obj) {
        iflags.override_ID++;
        objnm = doname(obj);
        iflags.override_ID--;
    }
    if (mon || (strstri(mesg, "minvent") && !strstri(mesg, "contained"))) {
        Strcat(strcpy(altfmt, fmt), " held by mon %s (%s)");
        if (mon)
            monnm = x_monnam(mon, ARTICLE_A, (char *) 0, EXACT_NAME, TRUE);
        impossible(altfmt, mesg, fmt_ptr((genericptr_t) obj), where_name(obj),
              objnm, fmt_ptr((genericptr_t) mon), monnm);
    } else {
        impossible(fmt, mesg, fmt_ptr((genericptr_t) obj), where_name(obj), objnm);
    }
}

/* obj sanity check: check objects inside container */
static void
check_contained(struct obj *container, const char *mesg)
{
    struct obj *obj;
    /* big enough to work with, not too big to blow out stack in recursion */
    char mesgbuf[40], nestedmesg[120];

    if (!Has_contents(container))
        return;
    /* change "invent sanity" to "contained invent sanity"
       but leave "nested contained invent sanity" as is */
    if (!strstri(mesg, "contained"))
        mesg = strcat(strcpy(mesgbuf, "contained "), mesg);

    for (obj = container->cobj; obj; obj = obj->nobj) {
        /* catch direct cycle to avoid unbounded recursion */
        if (obj == container)
        {
            panic("failed sanity check: container holds itself");
            return;
        }
        if (obj->where != OBJ_CONTAINED)
            insane_object(obj, "%s obj %s %s: %s", mesg, (struct monst *) 0);
        else if (obj->ocontainer != container)
            impossible("%s obj %s in container %s, not %s", mesg,
                  fmt_ptr((genericptr_t) obj),
                  fmt_ptr((genericptr_t) obj->ocontainer),
                  fmt_ptr((genericptr_t) container));

        if (Has_contents(obj)) {
            /* catch most likely indirect cycle; we won't notice if
               parent is present when something comes before it, or
               notice more deeply embedded cycles (grandparent, &c) */
            if (obj->cobj == container)
            {
                panic("failed sanity check: container holds its parent");
                return;
            }
            /* change "contained... sanity" to "nested contained... sanity"
               and "nested contained..." to "nested nested contained..." */
            Strcpy(nestedmesg, "nested ");
            copynchars(eos(nestedmesg), mesg, (int) sizeof nestedmesg
                                                  - (int) strlen(nestedmesg)
                                                  - 1);
            /* recursively check contents */
            check_contained(obj, nestedmesg);
        }
    }
}

/* check an object in hero's or monster's inventory which has worn mask set */
static void
sanity_check_worn(struct obj *obj)
{
#if defined(BETA) || defined(DEBUG)
    static const uint64_t wearbits[] = {
        W_ARM,    W_ARMC,   W_ARMH,    W_ARMS,     W_ARMG, W_ARMF,  W_ARMU,  W_ARMO,      W_ARMB,
        W_WEP,    W_QUIVER, W_SWAPWEP, W_SWAPWEP2, W_AMUL, W_RINGL, W_RINGR, W_BLINDFOLD,
        W_MISC,   W_MISC2,  W_MISC3,   W_MISC4,    W_MISC5,
        W_SADDLE, W_BALL,   W_CHAIN,   0
        /* [W_ARTIFACT_CARRIED,W_ARTIFACT_INVOKED are property bits for items which aren't worn] */
    };
    char maskbuf[60];
    const char *what;
    uint64_t owornmask, allmask = 0L;
    boolean embedded = FALSE;
    int i, n = 0;

    /* use owornmask for testing and bit twiddling, but use original
       obj->owornmask for printing */
    owornmask = obj->owornmask;
    /* figure out how many bits are set, and also which are viable */
    for (i = 0; wearbits[i]; ++i) {
        if ((owornmask & wearbits[i]) != 0L)
            ++n;
        allmask |= wearbits[i];
    }
    if (obj == uskin) {
        /* embedded dragon scales have an extra bit set;
           make sure it's set, then suppress it */
        embedded = TRUE;
        if ((owornmask & (W_ARM | I_SPECIAL)) == (W_ARM | I_SPECIAL))
            owornmask &= ~I_SPECIAL;
        else
            n = 0,  owornmask = ~0; /* force insane_object("bogus") below */
    }
    if (n == 2 && carried(obj)
        && obj == uball && (owornmask & W_BALL) != 0L
        && (owornmask & W_WEAPON) != 0L) {
        /* chained ball can be wielded/alt-wielded/quivered; if so,
          pretend it's not chained in order to check the weapon pointer
          (we've already verified the ball pointer by successfully passing
          the if-condition to get here...) */
        owornmask &= ~W_BALL;
        n = 1;
    }
    if (n > 1) {
        /* multiple bits set */
        Sprintf(maskbuf, "worn mask (multiple) 0x%08llx", (long long)obj->owornmask);
        insane_object(obj, ofmt0, maskbuf, (struct monst *) 0);
    }
    if ((owornmask & ~allmask) != 0L
        || (carried(obj) && (owornmask & W_SADDLE) != 0L)) {
        /* non-wearable bit(s) set */
        Sprintf(maskbuf, "worn mask (bogus)) 0x%08llx", (long long)obj->owornmask);
        insane_object(obj, ofmt0, maskbuf, (struct monst *) 0);
    }
    if (n == 1 && (carried(obj) || (owornmask & (W_BALL | W_CHAIN)) != 0L)) {
        what = 0;
        /* verify that obj in hero's invent (or ball/chain elsewhere)
           with owornmask of W_foo is the object pointed to by ufoo */
        switch (owornmask) {
        case W_ARM:
            if (obj != (embedded ? uskin : uarm))
                what = embedded ? "skin" : "suit";
            break;
        case W_ARMC:
            if (obj != uarmc)
                what = "cloak";
            break;
        case W_ARMO:
            if (obj != uarmo)
                what = "robe";
            break;
        case W_ARMH:
            if (obj != uarmh)
                what = "helm";
            break;
        case W_ARMS:
            if (obj != uarms)
            {
                if(is_shield(obj))
                    what = "shield";
                else
                    what = u.twoweap ? "left hand weapon" : "secondary weapon";
            }
            break;
        case W_ARMG:
            if (obj != uarmg)
                what = "gloves";
            break;
        case W_ARMB:
            if (obj != uarmb)
                what = "bracers";
            break;
        case W_MISC:
            if (obj != umisc)
                what = "miscellaneous item";
            break;
        case W_MISC2:
            if (obj != umisc2)
                what = "secondary miscellaneous item";
            break;
        case W_MISC3:
            if (obj != umisc3)
                what = "tertiary miscellaneous item";
            break;
        case W_MISC4:
            if (obj != umisc4)
                what = "quaternary miscellaneous item";
            break;
        case W_MISC5:
            if (obj != umisc5)
                what = "quinary miscellaneous item";
            break;
        case W_ARMF:
            if (obj != uarmf)
                what = "boots";
            break;
        case W_ARMU:
            if (obj != uarmu)
                what = "shirt";
            break;
        case W_WEP:
            if (obj != uwep)
                what = u.twoweap ? "right hand weapon" : "primary weapon";
            break;
        case W_QUIVER:
            if (obj != uquiver)
                what = "quiver";
            break;
        case W_SWAPWEP:
            if (obj != uswapwep)
                what = u.twoweap ? "right hand alternate weapon" : "alternate weapon";
            break;
        case W_SWAPWEP2:
            if (obj != uswapwep2)
                what = u.twoweap ? "left hand alternate weapon" : "another alternate weapon";
            break;
        case W_AMUL:
            if (obj != uamul)
                what = "amulet";
            break;
        case W_RINGL:
            if (obj != uleft)
                what = "left ring";
            break;
        case W_RINGR:
            if (obj != uright)
                what = "right ring";
            break;
        case W_BLINDFOLD:
            if (obj != ublindf)
                what = "blindfold";
            break;
        /* case W_SADDLE: */
        case W_BALL:
            if (obj != uball)
                what = "ball";
            break;
        case W_CHAIN:
            if (obj != uchain)
                what = "chain";
            break;
        default:
            break;
        }
        if (what) {
            Sprintf(maskbuf, "worn mask 0x%08llx != %s", (long long)obj->owornmask, what);
            insane_object(obj, ofmt0, maskbuf, (struct monst *) 0);
        }
    }
    if (n == 1 && (carried(obj) || (owornmask & (W_BALL | W_CHAIN)) != 0L
                   || mcarried(obj))) {
        /* check for items worn in invalid slots; practically anything can
           be wielded/alt-wielded/quivered, so tests on those are limited */
        what = 0;
        if (owornmask & (W_ARMOR & ~W_ARMS)) {
            if (obj->oclass != ARMOR_CLASS)
                what = "armor";
            /* 3.6: dragon scale mail reverts to dragon scales when
               becoming embedded in poly'd hero's skin */
            if (embedded && !is_dragon_scales(obj))
                what = "skin";
        } else if (owornmask & W_WEAPON) {
            /* monsters don't maintain alternate weapon or quiver */
            if (mcarried(obj) && (owornmask & (W_SWAP_WEAPON | W_QUIVER)) != 0L)
                what = (owornmask & W_SWAP_WEAPON) != 0L ? "monst alt weapon?"
                                                     : "monst quiver?";
            /* hero can quiver gold but not wield it (hence not alt-wield
               it either); also catches monster wielding gold */
            else if (obj->oclass == COIN_CLASS
                     && (owornmask & (W_WIELDED_WEAPON | W_SWAP_WEAPON)) != 0L)
                what = (owornmask & W_WIELDED_WEAPON) != 0L ? "weapon" : "alt weapon";
        } else if (owornmask & W_AMUL) {
            if (obj->oclass != AMULET_CLASS)
                what = "amulet";
        } else if (owornmask & W_MISCITEMS) {
            if (obj->oclass != MISCELLANEOUS_CLASS)
                what = "miscellaneous item";
        } else if (owornmask & W_RING) {
            if (obj->oclass != RING_CLASS && obj->otyp != MEAT_RING)
                what = "ring";
        } else if (owornmask & W_BLINDFOLD) {
            if (obj->otyp != BLINDFOLD && obj->otyp != TOWEL
                )
                what = "blindfold";
        } else if (owornmask & W_BALL) {
            if (obj->oclass != BALL_CLASS)
                what = "chained ball";
        } else if (owornmask & W_CHAIN) {
            if (obj->oclass != CHAIN_CLASS)
                what = "chain";
        } else if (owornmask & W_SADDLE) {
            if (obj->otyp != SADDLE)
                what = "saddle";
        }
        if (what) {
            char oclassname[30];
            struct monst *mon = mcarried(obj) ? obj->ocarry : 0;

            /* if we've found a potion worn in the amulet slot,
               this yields "worn (potion amulet)" */
            Strcpy(oclassname, def_oc_syms[(uchar) obj->oclass].name);
            Sprintf(maskbuf, "worn (%s %s)", makesingular(oclassname), what);
            insane_object(obj, ofmt0, maskbuf, mon);
        }
    }
#else /* not (BETA || DEBUG) */
    /* dummy use of obj to avoid "arg not used" complaint */
    if (!obj)
        insane_object(obj, ofmt0, "<null>", (struct monst *) 0);
#endif
}

/*
 * wrapper to make "near this object" convenient
 */
struct obj *
obj_nexto(struct obj *otmp)
{
    if (!otmp) {
        impossible("obj_nexto: wasn't given an object to check");
        return (struct obj *) 0;
    }
    return obj_nexto_xy(otmp, otmp->ox, otmp->oy, TRUE);
}

/*
 * looks for objects of a particular type next to x, y
 * skips over oid if found (lets us avoid ourselves if
 * we're looking for a second type of an existing object)
 *
 * TODO: return a list of all objects near us so we can more
 * reliably predict which one we want to 'find' first
 */
struct obj *
obj_nexto_xy(struct obj *obj, int x, int y, boolean recurs)
{
    struct obj *otmp;
    int fx, fy, ex, ey, otyp = obj->otyp;
    short dx, dy;

    /* check under our "feet" first */
    otmp = sobj_at(otyp, x, y);
    while (otmp) {
        /* don't be clever and find ourselves */
        if (otmp != obj && mergable(otmp, obj))
            return otmp;
        otmp = nxtobj(otmp, otyp, TRUE);
    }

    if (!recurs)
        return (struct obj *) 0;

    /* search in a random order */
    dx = (rn2(2) ? -1 : 1);
    dy = (rn2(2) ? -1 : 1);
    ex = x - dx;
    ey = y - dy;

    for (fx = ex; abs(fx - ex) < 3; fx += dx) {
        for (fy = ey; abs(fy - ey) < 3; fy += dy) {
            /* 0, 0 was checked above */
            if (isok(fx, fy) && (fx != x || fy != y)) {
                if ((otmp = obj_nexto_xy(obj, fx, fy, FALSE)) != 0)
                    return otmp;
            }
        }
    }
    return (struct obj *) 0;
}

/*
 * Causes one object to absorb another, increasing
 * weight accordingly. Frees obj2; obj1 remains and
 * is returned.
 */
struct obj *
obj_absorb(struct obj **obj1, struct obj **obj2)
{
    struct obj *otmp1, *otmp2;
    int o1wt, o2wt;
    int64_t agetmp;
    boolean onfloor;

    /* don't let people dumb it up */
    if (obj1 && obj2) {
        otmp1 = *obj1;
        otmp2 = *obj2;
        if (otmp1 && otmp2 && otmp1 != otmp2) {
            if (is_obj_bknown(otmp1) != is_obj_bknown(otmp2)) {
                set_obj_bknown(otmp1, 0);
                set_obj_bknown(otmp2, 0);
            }
            if (is_obj_rknown(otmp1) != is_obj_rknown(otmp2)) {
                set_obj_rknown(otmp1, 0);
                set_obj_rknown(otmp2, 0);
            }
            if (is_obj_greased(otmp1) != is_obj_greased(otmp2)) {
                set_obj_greased(otmp1, 0);
                set_obj_greased(otmp2, 0);
            }
            if (otmp1->orotten || otmp2->orotten)
                otmp1->orotten = otmp2->orotten = 1;
            o1wt = otmp1->oeaten ? otmp1->oeaten : otmp1->owt;
            o2wt = otmp2->oeaten ? otmp2->oeaten : otmp2->owt;
            /* averaging the relative ages is less likely to overflow
               than averaging the absolute ages directly */
            agetmp = (((moves - otmp1->age) * o1wt
                       + (moves - otmp2->age) * o2wt)
                      / (o1wt + o2wt));
            otmp1->age = moves - agetmp; /* conv. relative back to absolute */
            otmp1->owt += o2wt;
            if (otmp1->oeaten)
                otmp1->oeaten += o2wt;
            otmp1->quan = 1L;
            debugprint("obj_absorb: %d", otmp2->otyp);
            onfloor = (otmp2->where == OBJ_FLOOR);
            obj_extract_self(otmp2);
            newsym(otmp2->ox, otmp2->oy); /* in case of floor */
            if (onfloor)
                maybe_unhide_at(otmp2->ox, otmp2->oy);
            obfree(otmp2, (struct obj*)0);
            //dealloc_obj(otmp2);
            *obj2 = (struct obj *) 0;
            return otmp1;
        }
    }

    impossible("obj_absorb: not called with two actual objects");
    return (struct obj *) 0;
}

/*
 * Causes the heavier object to absorb the lighter object;
 * wrapper for obj_absorb so that floor_effects works more
 * cleanly (since we don't know which we want to stay around)
 */
struct obj *
obj_meld(struct obj **obj1, struct obj **obj2)
{
    struct obj *otmp1, *otmp2;

    if (obj1 && obj2) {
        otmp1 = *obj1;
        otmp2 = *obj2;
        if (otmp1 && otmp2 && otmp1 != otmp2) {
            if (otmp1->owt > otmp2->owt
                || (otmp1->owt == otmp2->owt && rn2(2))) {
                return obj_absorb(obj1, obj2);
            }
            return obj_absorb(obj2, obj1);
        }
    }

    impossible("obj_meld: not called with two actual objects");
    return (struct obj *) 0;
}

/* give a message if hero notices two globs merging [used to be in pline.c] */
void
pudding_merge_message(struct obj *otmp, struct obj *otmp2)
{
    boolean visible = (cansee(otmp->ox, otmp->oy)
                       || cansee(otmp2->ox, otmp2->oy)),
            onfloor = (otmp->where == OBJ_FLOOR || otmp2->where == OBJ_FLOOR),
            inpack = (carried(otmp) || carried(otmp2));

    /* the player will know something happened inside his own inventory */
    play_simple_object_sound(otmp, OBJECT_SOUND_TYPE_GENERAL_EFFECT);
    if ((!Blind && visible) || inpack) 
    {
        if (Hallucination) 
        {
            if (onfloor)
            {
                You_see("parts of the floor melting!");
            } 
            else if (inpack) 
            {
                Your("pack reaches out and grabs something!");
            }
            /* even though we can see where they should be,
             * they'll be out of our view (minvent or container)
             * so don't actually show anything */
        } 
        else if (onfloor || inpack) 
        {
            pline("The %s coalesce%s.", makeplural(obj_typename(otmp->otyp)),
                  inpack ? " inside your pack" : "");
        }
    } 
    else 
    {
        You_hear("a faint sloshing sound.");
    }
}

static
uchar get_otyp_initial_material(int otyp)
{
    uchar mat = objects[otyp].oc_material;
    xchar levdiff = level_difficulty();
    int simple_rare_one_in_chance = levdiff < 10 ? 20 : levdiff < 20 ? 15 : levdiff < 30 ? 10 : 5;
    int silver_rare_one_in_chance = Inhell ? 200 : levdiff < 10 ? 20 : levdiff < 20 ? 15 : levdiff < 30 ? 10 : 5;
    int special_bronze_rare_one_in_chance = levdiff < 10 ? 10 : levdiff < 20 ? 15 : levdiff < 30 ? 20 : 25;
    int mithril_rare_one_in_chance = levdiff < 10 ? 25 : levdiff < 20 ? 20 : levdiff < 30 ? 15 : 10;
    int adamantium_rare_one_in_chance = levdiff < 10 ? 30 : levdiff < 20 ? 25 : levdiff < 30 ? 20 : 15;
    int crystal_long_sword_one_in_chance = levdiff < 10 ? 800 : levdiff < 20 ? 200 : levdiff < 30 ? 100 : 50;
    int silver_long_sword_one_in_chance = Inhell ? 200 : levdiff < 10 ? 100 : levdiff < 20 ? 50 : levdiff < 30 ? 30 : 20;
    int bronze_plate_mail_one_in_chance = levdiff < 10 ? 4 : levdiff < 20 ? 8 : levdiff < 30 ? 16 : 32;
    int crystal_plate_mail_one_in_chance = levdiff < 5 ? 150 : levdiff < 10 ? 75 : levdiff < 20 ? 50 : levdiff < 30 ? 25 : 10;
    int orichalcum_plate_mail_one_in_chance = levdiff < 5 ? 300 : levdiff < 10 ? 125 : levdiff < 20 ? 75 : levdiff < 30 ? 30 : 15;
    int mithril_plate_mail_one_in_chance = levdiff < 5 ? 175 : levdiff < 10 ? 100 : levdiff < 20 ? 50 : levdiff < 30 ? 25 : 10;

    switch (objects[otyp].oc_material_init_type)
    {
    case MATINIT_MAYBE_SILVER:
        if(!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        break;
    case MATINIT_MAYBE_SILVER_OR_BONE:
        if (!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        else if (!rn2(20))
            mat = MAT_BONE;
        break;
    case MATINIT_LONG_SWORD:
        if (!rn2(crystal_long_sword_one_in_chance))
            mat = MAT_HARD_CRYSTAL;
        else if (!rn2(silver_long_sword_one_in_chance))
            mat = MAT_SILVER;
        break;
    case MATINIT_PLATE_MAIL:
        if (!rn2(bronze_plate_mail_one_in_chance))
            mat = MAT_BRONZE;
        else if (!rn2(crystal_plate_mail_one_in_chance))
            mat = MAT_HARD_CRYSTAL;
        else if (!rn2(orichalcum_plate_mail_one_in_chance))
            mat = MAT_ORICHALCUM;
        else if (!rn2(mithril_plate_mail_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(mithril_plate_mail_one_in_chance))
            mat = MAT_ADAMANTIUM;
        break;
    case MATINIT_SLING_BULLET:
        if (!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        else if (!rn2(2))
            mat = MAT_LEAD;
        break;
    case MATINIT_DWARVISH_METAL_ITEM:
        if (!rn2(simple_rare_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(simple_rare_one_in_chance))
            mat = MAT_GEMSTONE;
        else if (!rn2(3))
            mat = MAT_STEEL;
        break;
    case MATINIT_MAYBE_ADAMANTIUM_MITHRIL_OR_SILVER:
        if (!rn2(adamantium_rare_one_in_chance))
            mat = MAT_ADAMANTIUM;
        else if (!rn2(mithril_rare_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        break;
    case MATINIT_MAYBE_STEEL_MITHRIL_OR_SILVER:
        if (!rn2(mithril_rare_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        else if (!rn2(3))
            mat = MAT_STEEL;
        break;
    case MATINIT_CHAIN_MAIL:
        if (!rn2(orichalcum_plate_mail_one_in_chance) && levdiff >= 10)
            mat = MAT_ORICHALCUM;
        else if (!rn2(mithril_plate_mail_one_in_chance) && levdiff >= 6)
            mat = MAT_MITHRIL;
        else if (!rn2(mithril_plate_mail_one_in_chance) && levdiff >= 8)
            mat = MAT_ADAMANTIUM;
        break;
    case MATINIT_MAYBE_BONE:
        if (!rn2(4))
            mat = MAT_BONE;
        break;
    case MATINIT_MAYBE_ADAMANTIUM_OR_MITHRIL:
        if (!rn2(adamantium_rare_one_in_chance))
            mat = MAT_ADAMANTIUM;
        else if (!rn2(mithril_rare_one_in_chance))
            mat = MAT_MITHRIL;
        break;
    case MATINIT_MAYBE_ADAMANTIUM_MITHRIL_OR_BRONZE:
        if (!rn2(adamantium_rare_one_in_chance))
            mat = MAT_ADAMANTIUM;
        else if (!rn2(mithril_rare_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(special_bronze_rare_one_in_chance))
            mat = MAT_BRONZE;
        break;
    case MATINIT_MAYBE_ADAMANTIUM_MITHRIL_SILVER_OR_BONE:
        if (!rn2(adamantium_rare_one_in_chance))
            mat = MAT_ADAMANTIUM;
        else if (!rn2(mithril_rare_one_in_chance))
            mat = MAT_MITHRIL;
        else if (!rn2(silver_rare_one_in_chance))
            mat = MAT_SILVER;
        else if (Inhell ? !rn2(3) : levdiff > 20 ? !rn2(10) : !rn2(20))
            mat = MAT_BONE;
        break;
    case MATINIT_MAYBE_SPECIAL_BONE:
        if (Inhell ? !rn2(3) : levdiff > 20 ? !rn2(10) : !rn2(20))
            mat = MAT_BONE;
        break;
    case MATINIT_MAYBE_DRAGON_HIDE:
        if (!rn2(simple_rare_one_in_chance))
            mat = MAT_DRAGON_HIDE;
        break;
    case MATINIT_BASE_MATERIAL:
    default:
        break;
    }

    return mat;
}

/*mkobj.c*/

#include <stddef.h>
#define ASSERT_OFFSET(field, expected) typedef char _assert_##field[(offsetof(struct obj, field) == expected) ? 1 : -1];
ASSERT_OFFSET(quan, 40)
ASSERT_OFFSET(bitflags, 112)
ASSERT_OFFSET(corpsenm, 100)
ASSERT_OFFSET(firing_m_id, 124)
ASSERT_OFFSET(glyph, 148)
ASSERT_OFFSET(oextra, 160)
typedef char _assert_sizeof[(sizeof(struct obj) == 168) ? 1 : -1];
