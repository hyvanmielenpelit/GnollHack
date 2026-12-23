/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    restore.c    $NHDT-Date: 1555201698 2019/04/14 00:28:18 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.129 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Michael Allison, 2009. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"
#include "lev.h"
#include "tcap.h" /* for TERMLIB and ASCIIGRAPH */

#if defined(MICRO)
extern int dotcnt; /* shared with save */
extern int dotrow; /* shared with save */
#endif

#ifdef ZEROCOMP
static void zerocomp_minit(void);
static void zerocomp_mread(int, genericptr_t, size_t);
static int zerocomp_mgetc(void);
#endif

static void def_minit(void);
static void def_mread(int, genericptr_t, size_t);

static int check_save_file_tracking(int64_t);
static void find_lev_obj(void);
static void find_memory_obj(void);
static void restlevchn(int);
static void restdamage(int, boolean);
static void restobj(int, struct obj *);
static struct obj *restobjchn(int, boolean, boolean);
static void restmon(int, struct monst *);
static struct monst *restmonchn(int, boolean);
static struct fruit *loadfruitchn(int);
static void freefruitchn(struct fruit *);
static void ghostfruit(struct obj *);
static boolean restgamestate(int, unsigned int *, unsigned int *);
static void debugprint_missing_level_monster(const char *, unsigned int, uint64_t);
static void restlevelstate(unsigned int, unsigned int, uint64_t);
static int restlevelfile(int, xchar);
static void restore_msghistory(int);
static void reset_oattached_mids(boolean);
static void rest_levl(int, boolean);
static void restore_gamelog(int);
static void post_restore_to_forum(struct u_realtime);
static void end_load_missing_levels(int, int, boolean);

static struct restore_procs {
    const char *name;
    int mread_flags;
    void (*restore_minit)(void);
    void (*restore_mread)(int, genericptr_t, size_t);
    void (*restore_bclose)(int);
} restoreprocs = {
#if !defined(ZEROCOMP) || (defined(COMPRESS) || defined(ZLIB_COMP))
    "externalcomp", 0, def_minit, def_mread, def_bclose,
#else
    "zerocomp", 0, zerocomp_minit, zerocomp_mread, zerocomp_bclose,
#endif
};

static int rest_ledger = 0; /* save file record being read; 0 = current level and game state */
static boolean rest_restored[MAXLINFO]; /* ledgers dorestore0 has read from the save file */

/*
 * Save a mapping of IDs from ghost levels to the current level.  This
 * map is used by the timer routines when restoring ghost levels.
 */
#define N_PER_BUCKET 64
struct bucket {
    struct bucket *next;
    struct {
        unsigned gid; /* ghost ID */
        unsigned nid; /* new ID */
    } map[N_PER_BUCKET];
};

static void clear_id_mapping(void);
static void add_id_mapping(unsigned, unsigned);

static int n_ids_mapped = 0;
static struct bucket *id_map = 0;

#ifdef AMII_GRAPHICS
void amii_setpens(int); /* use colors from save file */
extern int amii_numcolors;
#endif

#include "display.h"

boolean restoring = FALSE;
boolean reseting = FALSE;
int restoring_savefile_fd = -1;

static NEARDATA struct fruit *oldfruit;
NEARDATA int64_t omoves;

#define Is_IceBox(o) ((o)->otyp == ICE_BOX ? TRUE : FALSE)

/* Recalculate level.objects[x][y], since this info was not saved. */
static void
find_lev_obj(void)
{
    struct obj *fobjtmp = (struct obj *) 0;
    struct obj *otmp;
    int x, y;

    for (x = 0; x < COLNO; x++)
        for (y = 0; y < ROWNO; y++)
            level.objects[x][y] = (struct obj *) 0;

    /*
     * Reverse the entire fobj chain, which is necessary so that we can
     * place the objects in the proper order.  Make all obj in chain
     * OBJ_FREE so place_object will work correctly.
     */
    while ((otmp = fobj) != 0) {
        fobj = otmp->nobj;
        otmp->nobj = fobjtmp;
        otmp->where = OBJ_FREE;
        fobjtmp = otmp;
    }
    /* fobj should now be empty */

    /* Set level.objects (as well as reversing the chain back again) */
    while ((otmp = fobjtmp) != 0) {
        fobjtmp = otmp->nobj;
        place_object(otmp, otmp->ox, otmp->oy);
    }
}

static void
find_memory_obj(void)
{
    struct obj* memoryobjstmp = (struct obj*)0;
    struct obj* otmp;
    int x, y;

    for (x = 0; x < COLNO; x++)
        for (y = 0; y < ROWNO; y++)
            level.locations[x][y].hero_memory_layers.memory_objchn = (struct obj*)0;

    /*
     * Reverse the entire memoryobjs chain, which is necessary so that we can
     * place the objects in the proper order.  Make all obj in chain
     * OBJ_FREE so place_object will work correctly.
     */
    while ((otmp = memoryobjs) != 0) {
        memoryobjs = otmp->nobj;
        otmp->nobj = memoryobjstmp;
        otmp->where = OBJ_FREE;
        memoryobjstmp = otmp;
    }
    /* memoryobjs should now be empty */
    lastmemoryobj = 0;

    /* Set level.locations[x][y].hero_memory_layers.memory_objchn (as well as reversing the chain back again) */
    while ((otmp = memoryobjstmp) != 0) {
        memoryobjstmp = otmp->nobj;
        place_memory_object(otmp, otmp->ox, otmp->oy);
    }
    update_last_memoryobj();
}

/* Things that were marked "in_use" when the game was saved (ex. via the
 * infamous "HUP" cheat) get used up here.
 */
void
inven_inuse(boolean quietly)
{
    struct obj *otmp, *otmp2;

    for (otmp = invent; otmp; otmp = otmp2) 
    {
        otmp2 = otmp->nobj;
        otmp->item_flags &= ~ITEM_FLAGS_LAVA_EFFECTS_SKIP;
        if (Is_proper_container(otmp))
            unmark_unpaid_container_contents(otmp);
        if (is_obj_in_use(otmp))
        {
            if (otmp->otyp == AMULET_OF_YENDOR
                || otmp->otyp == CANDELABRUM_OF_INVOCATION
                || otmp->otyp == BELL_OF_OPENING
                || otmp->otyp == SPE_BOOK_OF_THE_DEAD
                || (!quietly && ( /* Prevent finishing only if done non-quietly (not in end but in restore) */
                       is_quest_artifact(otmp)
                    || otmp->oartifact > 0
                    || Is_proper_container(otmp)
                    ))
                )
            {
                set_obj_in_use(otmp, 0); /* Likely memory corruption; prevent destruction of any critical items */
                char dbuf[BUFSZ * 2];
                Sprintf(dbuf, "A mysterious force prevents finishing off %s...", the(xname(otmp)));
                if (!quietly)
                    impossible("%s", dbuf);
                else
                    issue_debuglog_priority(0, dbuf);
            }
            else
            {
                if (!quietly)
                    pline("Finishing off %s...", xname(otmp));
                debugprint("inven_inuse: %d", otmp->otyp);
                useup(otmp);
            }
        }
    }
}

static void
restlevchn(int fd)
{
    int cnt;
    s_level *tmplev, *x;
    //debugprint("restlevchn");

    sp_levchn = (s_level *) 0;
    mread(fd, (genericptr_t) &cnt, sizeof(int));
    for (; cnt > 0; cnt--) 
    {
        tmplev = (s_level *) alloc(sizeof(s_level));
        if (!tmplev)
            return;
        mread(fd, (genericptr_t) tmplev, sizeof(s_level));
        if (!sp_levchn)
            sp_levchn = tmplev;
        else {
            for (x = sp_levchn; x->next; x = x->next)
                ;
            x->next = tmplev;
        }
        tmplev->next = (s_level *) 0;
    }
}

static void
restdamage(int fd, boolean ghostly)
{
    int counter;
    struct damage *tmp_dam;
    //debugprint("restdamage");

    mread(fd, (genericptr_t) &counter, sizeof(counter));
    if (!counter)
        return;
    tmp_dam = (struct damage *) alloc(sizeof(struct damage));
    while (--counter >= 0) {
        char damaged_shops[5], *shp = (char *) 0;

        mread(fd, (genericptr_t) tmp_dam, sizeof(*tmp_dam));
        if (ghostly)
            tmp_dam->when += (monstermoves - omoves);
        Strcpy(damaged_shops,
               in_rooms(tmp_dam->place.x, tmp_dam->place.y, SHOPBASE));
        if (u.uz.dlevel) {
            /* when restoring, there are two passes over the current
             * level.  the first time, u.uz isn't set, so neither is
             * shop_keeper().  just wait and process the damage on
             * the second pass.
             */
            debugprint_pos();
            for (shp = damaged_shops; *shp; shp++) {
                struct monst *shkp = shop_keeper(*shp);

                if (shkp && inhishop(shkp)
                    && repair_damage(shkp, tmp_dam, (int *) 0, TRUE))
                    break;
            }
        }
        if (!shp || !*shp) {
            tmp_dam->next = level.damagelist;
            level.damagelist = tmp_dam;
            tmp_dam = (struct damage *) alloc(sizeof(*tmp_dam));
        }
    }
    free((genericptr_t) tmp_dam);
}

/* restore one object */
static void
restobj(int fd, struct obj *otmp)
{
    size_t buflen;
    //debugprint("restobj");

    mread(fd, (genericptr_t) otmp, sizeof(struct obj));

    /* next object pointers are invalid; otmp->cobj needs to be left
       as is--being non-null is key to restoring container contents */
    otmp->nobj = otmp->nexthere = (struct obj *) 0;
    /* non-null oextra needs to be reconstructed */
    if (otmp->oextra) {
        otmp->oextra = newoextra();

        /* oname - object's true name */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) { /* includes terminating '\0' */
            new_oname(otmp, buflen);
            mread(fd, (genericptr_t) ONAME(otmp), buflen);
        }
        /* uoname - object's user-specified name */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) { /* includes terminating '\0' */
            new_uoname(otmp, buflen);
            mread(fd, (genericptr_t)UONAME(otmp), buflen);
        }
        /* omonst - corpse or statue might retain full monster details */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newomonst(otmp);
            /* this is actually a monst struct, so we
               can just defer to restmon() here */
            restmon(fd, OMONST(otmp));
        }
        /* omid - monster id number, connecting corpse to ghost */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newomid(otmp);
            mread(fd, (genericptr_t) OMID(otmp), buflen);
        }
        /* olong - temporary gold */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newolong(otmp);
            mread(fd, (genericptr_t) OLONG(otmp), buflen);
        }
        /* omailcmd - feedback mechanism for scroll of mail */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            char *omailcmd = (char *) alloc(buflen);

            mread(fd, (genericptr_t) omailcmd, buflen);
            new_omailcmd(otmp, omailcmd);
            free((genericptr_t) omailcmd);
        }
    }
}

static struct obj *
restobjchn(int fd, boolean ghostly, boolean frozen)
{
    struct obj *otmp, *otmp2 = 0;
    struct obj *first = (struct obj *) 0;
    size_t buflen;
    //debugprint("restobjchn");

    while (1) {
        mread(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen == 0)
            break;

        otmp = newobj();
        if (!otmp)
            return (struct obj*)0;

        restobj(fd, otmp);
        if (!first)
            first = otmp;
        else
            otmp2->nobj = otmp;

        if (ghostly) {
            unsigned nid = context.ident++;
            add_id_mapping(otmp->o_id, nid);
            otmp->o_id = nid;
        }
        if (ghostly && otmp->otyp == SLIME_MOLD)
            ghostfruit(otmp);
        /* Ghost levels get object age shifted from old player's clock
         * to new player's clock.  Assumption: new player arrived
         * immediately after old player died.
         */
        if (ghostly && !frozen && !age_is_relative(otmp))
            otmp->age = monstermoves - omoves + otmp->age;

        /* get contents of a container or statue */
        if (Has_contents(otmp)) 
        {
            struct obj *otmp3;

            otmp->cobj = restobjchn(fd, ghostly, Is_IceBox(otmp));
            /* restore container back pointers */
            for (otmp3 = otmp->cobj; otmp3; otmp3 = otmp3->nobj)
                otmp3->ocontainer = otmp;
        } 
        else if (SchroedingersBox(otmp)) 
        {
            struct obj *catcorpse;

            /*
             * TODO:  Remove this after 3.6.x save compatibility is dropped.
             *
             * For 3.6.2, SchroedingersBox() always has a cat corpse in it.
             * For 3.6.[01], it was empty and its weight was falsified
             * to have the value it would have had if there was one inside.
             * Put a non-rotting cat corpse in this box to convert to 3.6.2.
             *
             * [Note: after this fix up, future save/restore of this object
             * will take the Has_contents() code path above.]
             */
            if ((catcorpse = mksobj(CORPSE, TRUE, FALSE, FALSE)) != 0) {
                otmp->speflags |= SPEFLAGS_SCHROEDINGERS_BOX;  //otmp->enchantment = 1; /* flag for special SchroedingersBox */
                catcorpse->speflags |= SPEFLAGS_SCHROEDINGERS_BOX; /* Schroedinger's cat in fact */
                set_corpsenm(catcorpse, PM_HOUSECAT);
                (void) stop_timer(ROT_CORPSE, obj_to_any(catcorpse));
                add_to_container(otmp, catcorpse);
                otmp->owt = weight(otmp);
            }
        }
        if (is_obj_bypass(otmp))
            set_obj_bypass(otmp, 0);
        if (!ghostly) {
            /* fix the pointers */
            if (otmp->o_id == context.victual.o_id)
                context.victual.piece = otmp;
            if (otmp->o_id == context.tin.o_id)
                context.tin.tin = otmp;
            if (otmp->o_id == context.spbook.o_id)
                context.spbook.book = otmp;
        }
        otmp2 = otmp;
    }
    if (first && otmp2->nobj) {
        impossible("Restobjchn: error reading objchn.");
        otmp2->nobj = 0;
    }

    return first;
}

/* restore one monster */
static void
restmon(int fd, struct monst *mtmp)
{
    size_t buflen;
    //debugprint("restmon");

    mread(fd, (genericptr_t) mtmp, sizeof(struct monst));

    /* next monster pointer is invalid */
    mtmp->nmon = (struct monst *) 0;
    /* non-null mextra needs to be reconstructed */
    if (mtmp->mextra) {
        mtmp->mextra = newmextra();

        /* mname - monster's name */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) { /* includes terminating '\0' */
            new_mname(mtmp, buflen);
            mread(fd, (genericptr_t) MNAME(mtmp), buflen);
        }
        /* umname - monster's uname */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) { /* includes terminating '\0' */
            new_umname(mtmp, buflen);
            mread(fd, (genericptr_t)UMNAME(mtmp), buflen);
        }
        /* egd - vault guard */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newegd(mtmp);
            mread(fd, (genericptr_t) EGD(mtmp), sizeof(struct egd));
        }
        /* epri - temple priest */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newepri(mtmp);
            mread(fd, (genericptr_t) EPRI(mtmp), sizeof(struct epri));
        }
        /* esmi - smith */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) {
            newesmi(mtmp);
            mread(fd, (genericptr_t)ESMI(mtmp), sizeof(struct esmi));
        }
        /* enpc - non-player character */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) {
            newenpc(mtmp);
            mread(fd, (genericptr_t)ENPC(mtmp), sizeof(struct enpc));
        }
        /* eshk - shopkeeper */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            neweshk(mtmp);
            mread(fd, (genericptr_t) ESHK(mtmp), sizeof(struct eshk));
        }
        /* emin - minion */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newemin(mtmp);
            mread(fd, (genericptr_t) EMIN(mtmp), sizeof(struct emin));
        }
        /* edog - pet */
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen > 0) {
            newedog(mtmp);
            mread(fd, (genericptr_t) EDOG(mtmp), sizeof(struct edog));
        }
        /* mmonst - original form when polymorphed */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) {
            newmmonst(mtmp);
            restmon(fd, MMONST(mtmp));
        }
        /* mobj - object that mimic is posing as */
        mread(fd, (genericptr_t)&buflen, sizeof(buflen));
        if (buflen > 0) {
            newmobj(mtmp);
            restobj(fd, MOBJ(mtmp));
        }
        /* mcorpsenm - obj->corpsenm for mimic posing as corpse or
           statue (inline int rather than pointer to something) */
        mread(fd, (genericptr_t) &MCORPSENM(mtmp), sizeof MCORPSENM(mtmp));
    } /* mextra */

    /* Relink data */
    mtmp->data = &mons[mtmp->mnum];
}

static struct monst *
restmonchn(int fd, boolean ghostly)
{
    struct monst *mtmp, *mtmp2 = 0;
    struct monst *first = (struct monst *) 0;
    size_t buflen;
    //debugprint("restmonchn");

    while (1) {
        mread(fd, (genericptr_t) &buflen, sizeof(buflen));
        if (buflen == 0)
            break;

        mtmp = newmonst();
        if (!mtmp)
            return (struct monst*) 0;

        restmon(fd, mtmp);
        if (!first)
            first = mtmp;
        else
            mtmp2->nmon = mtmp;

        if (ghostly) {
            unsigned nid = context.ident++;
            add_id_mapping(mtmp->m_id, nid);
            mtmp->m_id = nid;
        }
        if (ghostly) {
            int mndx = monsndx(mtmp->data);
            if (propagate(mndx, TRUE, ghostly) == 0) {
                /* cookie to trigger purge in getbones() */
                mtmp->mbasehpmax = DEFUNCT_MONSTER;
            }
        }
        if (mtmp->minvent) {
            struct obj *obj;
            mtmp->minvent = restobjchn(fd, ghostly, FALSE);
            /* restore monster back pointer */
            for (obj = mtmp->minvent; obj; obj = obj->nobj)
                obj->ocarry = mtmp;
        }
        if (mtmp->mw) {
            struct obj *obj;

            for (obj = mtmp->minvent; obj; obj = obj->nobj)
                if (obj->owornmask & W_WEP)
                    break;
            if (obj)
                mtmp->mw = obj;
            else {
                MON_NOWEP(mtmp);
                impossible("bad monster weapon restore");
            }
        }

        if (is_mon_isshk(mtmp))
            restshk(mtmp, ghostly);
        if (is_mon_ispriest(mtmp))
            restpriest(mtmp, ghostly);
        if (is_mon_issmith(mtmp))
            restsmith(mtmp, ghostly);
        if (is_mon_isnpc(mtmp))
            restnpc(mtmp, ghostly);

        if (!ghostly) {
            if (mtmp->m_id == context.polearm.m_id)
                context.polearm.hitmon = mtmp;
        }
        mtmp2 = mtmp;
    }
    if (first && mtmp2->nmon) {
        impossible("Restmonchn: error reading monchn.");
        mtmp2->nmon = 0;
    }
    return first;
}

static struct fruit *
loadfruitchn(int fd)
{
    struct fruit *flist, *fnext;
    //debugprint("loadfruitchn");

    flist = 0;
    while (fnext = newfruit(), mread(fd, (genericptr_t) fnext, sizeof *fnext), fnext->fid != 0)
    {
        fnext->nextf = flist;
        flist = fnext;
    }
    dealloc_fruit(fnext);
    return flist;
}

static void
freefruitchn(struct fruit *flist)
{
    struct fruit *fnext;

    while (flist) 
    {
        fnext = flist->nextf;
        dealloc_fruit(flist);
        flist = fnext;
    }
}

static void
ghostfruit(struct obj *otmp)
{
    struct fruit *oldf;

    for (oldf = oldfruit; oldf; oldf = oldf->nextf)
        if (oldf->fid == otmp->special_quality)
            break;

    if (!oldf)
        impossible("no old fruit?");
    else
        otmp->special_quality = fruitadd(oldf->fname, (struct fruit *) 0);
}

#ifdef ANDROID
#define SYSOPT_CHECK_SAVE_UID FALSE
#else
#ifdef SYSCF
#define SYSOPT_CHECK_SAVE_UID sysopt.check_save_uid
#else
#define SYSOPT_CHECK_SAVE_UID TRUE
#endif
#endif


static
boolean
restgamestate(int fd, unsigned int *stuckid, unsigned int *steedid)
{
    struct flag newgameflags;
#ifdef SYSFLAGS
    struct sysflag newgamesysflags;
#endif
    struct context_info *newgamecontext = (struct context_info*)malloc(sizeof(struct context_info));; /* all 0, but has some pointers */
    struct obj *otmp, *tmp_bc;
    char timebuf[15];
    uint64_t uid;
    boolean defer_perm_invent;
    //debugprint("restgamestate1");

    mread(fd, (genericptr_t) &uid, sizeof uid);
    if (SYSOPT_CHECK_SAVE_UID
        && uid != (uint64_t) getuid()) { /* strange ... */
        /* for wizard mode, issue a reminder; for others, treat it
           as an attempt to cheat and refuse to restore this file */
        pline("Saved game was not yours.");
        if (!wizard)
            return FALSE;
    }

    init_tiledata();
#ifdef USE_TILES
    process_tiledata(1, (const char*)0, glyph2tile, glyphtileflags);
#endif

    *newgamecontext = context; /* copy statically init'd context */
    mread(fd, (genericptr_t) &context, sizeof (struct context_info));
    context.warntype.species = (context.warntype.speciesidx >= LOW_PM)
                                  ? &mons[context.warntype.speciesidx]
                                  : (struct permonst *) 0;
    /* context.victual.piece, .tin.tin, .spellbook.book, and .polearm.hitmon
       are pointers which get set to Null during save and will be recovered
       via corresponding o_id or m_id while objs or mons are being restored */

    /* we want to be able to revert to command line/environment/config
       file option values instead of keeping old save file option values
       if partial restore fails and we resort to starting a new game */
    newgameflags = flags;
    mread(fd, (genericptr_t) &flags, sizeof (struct flag));
    /* avoid keeping permanent inventory window up to date during restore
       (setworn() calls update_inventory); attempting to include the cost
       of unpaid items before shopkeeper's bill is available is a no-no;
       named fruit names aren't accessible yet either
       [3.6.2: moved perm_invent from flags to iflags to keep it out of
       save files; retaining the override here is simpler than trying to
       to figure out where it really belongs now] */
    defer_perm_invent = iflags.perm_invent;
    iflags.perm_invent = FALSE;
    /* wizard and discover are actually flags.debug and flags.explore;
       player might be overriding the save file values for them;
       in the discover case, we don't want to set that for a normal
       game until after the save file has been removed */
    iflags.deferred_X = (newgameflags.explore && !discover);
    if (newgameflags.debug) {
        /* authorized by startup code; wizard mode exists and is allowed */
        wizard = TRUE, discover = iflags.deferred_X = FALSE;
    } else if (wizard) {
        /* specified by save file; check authorization now */
        set_playmode();
    }
#ifdef SYSFLAGS
    newgamesysflags = sysflags;
    mread(fd, (genericptr_t) &sysflags, sizeof(struct sysflag));
#endif
    mread(fd, (genericptr_t)&spl_orderindx, sizeof(spl_orderindx));
    role_init(); /* Reset the initial role, race, gender, and alignment */
#ifdef AMII_GRAPHICS
    amii_setpens(amii_numcolors); /* use colors from save file */
#endif
    mread(fd, (genericptr_t) &u, sizeof(struct you));

#define ReadTimebuf(foo)                   \
    mread(fd, (genericptr_t) timebuf, 14); \
    timebuf[14] = '\0';                    \
    foo = time_from_yyyymmddhhmmss(timebuf);

    ReadTimebuf(ubirthday);
    mread(fd, &urealtime, sizeof urealtime);
    //ReadTimebuf(urealtime.start_timing); /** [not used] **/
    /* current time is the time to use for next urealtime.realtime update */
    urealtime.start_timing = getnow();

    set_uasmon();
#ifdef CLIPPING
    cliparound(u.ux, u.uy, TRUE);
#endif
    if (u.uhp <= 0 && (!Upolyd || u.mh <= 0)) {
        u.ux = u.uy = 0; /* affects pline() [hence You()] */
        You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "were not healthy enough to survive restoration.");
        /* wiz1_level.dlevel is used by mklev.c to see if lots of stuff is
         * uninitialized, so we only have to set it and not the other stuff.
         */
        wiz1_level.dlevel = 0;
        u.uz.dnum = 0;
        u.uz.dlevel = 1;
        /* revert to pre-restore option settings */
        iflags.deferred_X = FALSE;
        iflags.perm_invent = defer_perm_invent;
        flags = newgameflags;
#ifdef SYSFLAGS
        sysflags = newgamesysflags;
#endif
        context = *newgamecontext;
        free(newgamecontext);
        return FALSE;
    }
    free(newgamecontext);

    /* in case hangup save occurred in midst of level change */
    assign_level(&u.uz0, &u.uz);

    /* this stuff comes after potential aborted restore attempts */
    restore_killers(fd);
    restore_timers(fd, RANGE_GLOBAL, FALSE, 0L);
    restore_light_sources(fd);
    restore_sound_sources(fd);
    //debugprint("restgamestate2");
    invent = restobjchn(fd, FALSE, FALSE);
    /* tmp_bc only gets set here if the ball & chain were orphaned
       because you were swallowed; otherwise they will be on the floor
       or in your inventory */
    //debugprint("restgamestate3");
    tmp_bc = restobjchn(fd, FALSE, FALSE);
    if (tmp_bc) {
        for (otmp = tmp_bc; otmp; otmp = otmp->nobj) {
            if (otmp->owornmask)
                setwornquietly(otmp, otmp->owornmask);
        }
        if (!uball || !uchain)
            impossible("restgamestate: lost ball & chain");
    }

    //debugprint("restgamestate4");
    magic_objs = restobjchn(fd, FALSE, FALSE);
    //debugprint("restgamestate5");
    migrating_objs = restobjchn(fd, FALSE, FALSE);
    //debugprint("restgamestate6");
    migrating_mons = restmonchn(fd, FALSE);
    //debugprint("restgamestate7");
    mread(fd, (genericptr_t) mvitals, sizeof(mvitals));

    /*
     * There are some things after this that can have unintended display
     * side-effects too early in the game.
     * Disable see_monsters() here, re-enable it at the top of moveloop()
     */
    defer_see_monsters = TRUE;

    /* this comes after inventory has been loaded */
    for (otmp = invent; otmp; otmp = otmp->nobj)
        if (otmp->owornmask)
            setwornquietly(otmp, otmp->owornmask);
    /* reset weapon so that player will get a reminder about "bashing"
       during next fight when bare-handed or wielding an unconventional
       item; for pick-axe, we aren't able to distinguish between having
       applied or wielded it, so be conservative and assume the former */
    otmp = uwep;   /* `uwep' usually init'd by setworn() in loop above */
    uwep = 0;      /* clear it and have setuwep() reinit */
    setuwepquietly(otmp, W_WEP); /* (don't need any null check here) */

    /*
    if (!uwep || uwep->otyp == PICK_AXE || uwep->otyp == GRAPPLING_HOOK)
        unweapon = TRUE;
    */

    restore_dungeon(fd);
    restlevchn(fd);
    mread(fd, (genericptr_t) &moves, sizeof moves);
    mread(fd, (genericptr_t) &monstermoves, sizeof monstermoves);
    mread(fd, (genericptr_t) &quest_status, sizeof (struct q_score));
    mread(fd, (genericptr_t) spl_book, (MAXSPELL + 1) * sizeof (struct spell));
    restore_artifacts(fd);
    restore_oracles(fd);
    if (u.ustuck)
        mread(fd, (genericptr_t) stuckid, sizeof *stuckid);
    if (u.usteed)
        mread(fd, (genericptr_t) steedid, sizeof *steedid);
    mread(fd, (genericptr_t) pl_character, sizeof pl_character);

    mread(fd, (genericptr_t) pl_fruit, sizeof pl_fruit);
    freefruitchn(ffruit); /* clean up fruit(s) made by process_options_file() */
    ffruit = loadfruitchn(fd);

    restnames(fd);
    restore_waterlevel(fd);
    restore_msghistory(fd);
    restore_gamelog(fd);

    /* must come after all mons & objs are restored */
    relink_timers(FALSE);
    relink_light_sources(FALSE);
    relink_sound_sources(FALSE);
    /* inventory display is now viable */
    iflags.perm_invent = defer_perm_invent;

    issue_simple_gui_command(GUI_CMD_LOAD_GLYPHS);
#ifdef WHEREIS_FILE
    touch_whereis();
#endif
    return TRUE;
}

/* debugprint the restore context of a monster the game state refers to by id
   but which is not on the restored level */
static void
debugprint_missing_level_monster(const char *role, unsigned int m_id, uint64_t num_recoveries)
{
    struct monst *mtmp;
    struct trap *ttmp = (struct trap *) 0;
    int nmon = 0, ntame = 0;
    int typ = -1;

    for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
    {
        nmon++;
        if (is_tame(mtmp))
            ntame++;
    }
    for (mtmp = migrating_mons; mtmp; mtmp = mtmp->nmon)
    {
        if (mtmp->m_id == m_id)
            break;
    }
    if (isok(u.ux, u.uy))
    {
        typ = (int) levl[u.ux][u.uy].typ;
        ttmp = t_at(u.ux, u.uy);
    }

    /* levmoves above mmoves means the level was written later than the game state */
    debugprint("restlevelstate: %s id=%u missing, recoveries=%llu, uz=%d/%d, u=<%d,%d>, moves=%lld, mmoves=%lld, levmoves=%lld",
               role, m_id, (unsigned long long) num_recoveries, (int) u.uz.dnum, (int) u.uz.dlevel,
               (int) u.ux, (int) u.uy, (long long) moves, (long long) monstermoves, (long long) omoves);
    debugprint("restlevelstate: fmon=%d, tame=%d, migrating=%d (to %d/%d), typ=%d, trap=%d",
               nmon, ntame, mtmp ? 1 : 0, mtmp ? (int) mtmp->mux : -1, mtmp ? (int) mtmp->muy : -1,
               typ, ttmp ? (int) ttmp->ttyp : -1);
}

/* update game state pointers to those valid for the current level (so we
 * don't dereference a wild u.ustuck when saving the game state, for instance)
 */
static void
restlevelstate(unsigned int stuckid, unsigned int steedid, uint64_t num_recoveries)
{
    struct monst *mtmp;

    if (stuckid) {
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
            if (mtmp->m_id == stuckid)
                break;
        if (!mtmp)
        {
            debugprint_missing_level_monster("ustuck", stuckid, num_recoveries);
            program_state.panic_handling = 3; /* Safe to do a full game reset and ok to replace the save file with backup */
            panic("Cannot find the monster ustuck: stuckid=%u", stuckid);
            return;
        }
        u.ustuck = mtmp;
    }
    if (steedid) {
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
            if (mtmp->m_id == steedid)
                break;
        if (!mtmp)
        {
            debugprint_missing_level_monster("usteed", steedid, num_recoveries);
            program_state.panic_handling = 3; /* Safe to do a full game reset and ok to replace the save file with backup */
            panic("Cannot find the monster usteed: steedid=%u", steedid);
            return;
        }
        u.usteed = mtmp;
        remove_monster(mtmp->mx, mtmp->my);
    }
}

/*
 * Parameters:
 *   fd: fd used in MFLOPPY only
 */
/*ARGSUSED*/
static int
restlevelfile(int fd, xchar ltmp)
{
    int nfd;
    char whynot[BUFSZ];

#ifndef MFLOPPY
    nhUse(fd);
#endif
    nfd = create_levelfile(ltmp, whynot);
    if (nfd < 0) {
        /* BUG: should suppress any attempt to write a panic
           save file if file creation is now failing... */
        panic("restlevelfile: %s", whynot);
        return 0;
    }
#ifdef MFLOPPY
    if (!savelev(nfd, ltmp, COUNT_SAVE)) {
        /* The savelev can't proceed because the size required
         * is greater than the available disk space.
         */
        pline("Not enough space on `%s' to restore your game.", levels);

        /* Remove levels and bones that may have been created.
         */
        (void) nhclose(nfd);
#ifdef AMIGA
        clearlocks();
#else /* !AMIGA */
        eraseall(levels, alllevels);
        eraseall(levels, allbones);

        /* Perhaps the person would like to play without a
         * RAMdisk.
         */
        if (ramdisk) {
            /* PlaywoRAMdisk may not return, but if it does
             * it is certain that ramdisk will be 0.
             */
            playwoRAMdisk();
            /* Rewind save file and try again */
            (void) lseek(fd, (off_t) 0, 0);
            (void) validate(fd, (char *) 0); /* skip version etc */
            return dorestore(fd, FALSE);            /* 0 or 1 */
        }
#endif /* ?AMIGA */
        pline("Be seeing you...");
        nh_terminate(EXIT_SUCCESS);
    }
#endif /* MFLOPPY */
    //debugprint("restlevelfile (fd=%d)", nfd);
    bufon(nfd);
    savelev(nfd, ltmp, WRITE_SAVE | FREE_SAVE);
    bclose(nfd);
    return 2;
}

int
dorestore(int fd, boolean is_backup)
{
    int loadres = dorestore0(fd);
    if (!loadres && !is_backup)
    {
        const char *fallback_desc = "";

        if (!restore_fallback_savefile(&fallback_desc))
        {
            pline("Restoring save file failed.  Replaced save file with %s.", fallback_desc);
            mark_synch(); /* flush output */
            fd = open_and_validate_saved_game(FALSE, (boolean*)0);
            if (fd >= 0)
            {
                pline("Restoring %s...", fallback_desc);
                mark_synch(); /* flush output */
                loadres = dorestore0(fd);
            }
        }
    }
    if (loadres)
    {
        /* Success! */
        delete_excess_levelfiles();

        /* Welcome */
        welcome(FALSE);
        check_special_room(FALSE);
        return 1;
    }
    return 0;
}

static void
show_load_message(const char *title, const char *msg)
{
    struct special_view_info info = { 0 };

    if (!msg || !open_special_view || !iflags.window_inited || iflags.debug_fuzzer)
        return;
    info.viewtype = SPECIAL_VIEW_MESSAGE;
    info.title = title;
    info.text = msg;
    (void) open_special_view(info);
}

/* Ends a load that did not start the game. Does not return. */
static void
end_load_to_main_screen(void)
{
    (void) delete_tmp_backup_savefile();
    restoreprocs.mread_flags = 0;
    restoring = FALSE;
    nh_compress(fqname(SAVEF, SAVEPREFIX, 1));
    nh_bail(EXIT_SUCCESS, (char *) 0, TRUE); /* clearlocks(), then the main screen */
}

/* Ends a load whose save file lacks flagged levels, after offering the earlier save file and the backup. Does not return. */
static void
end_load_missing_levels(int fd, int n_missing, boolean was_corrupted)
{
    struct special_view_info info = { 0 };
    char txtbuf[BUFSZ * 2 + SAVESIZE];
    char probbuf[BUFSZ];
    const char *msg = (const char *) 0;
    const char *outcome = "backup declined";

    (void) nhclose(fd); /* before the save file may be replaced */
    Sprintf(probbuf, "is missing %d dungeon level%s", n_missing, plur(n_missing));
    if (was_corrupted)
    {
        msg = "The save file is missing dungeon levels and cannot be loaded.";
        outcome = "save file corrupted";
    }
    else if (ask_restore_prerecovery_savefile(probbuf, TRUE))
    {
        if (restore_prerecovery_savefile())
        {
            msg = "Restoring the earlier save file failed.";
            outcome = "earlier save restore failed";
        }
        else
            outcome = "earlier save restored";
    }
    else if (!check_has_backup_savefile())
    {
        msg = "The save file is missing dungeon levels and cannot be loaded, and there is no backup save file.";
        outcome = "no backup";
    }
    else if (backup_savefile_matches_savefile())
    {
        msg = "The save file is missing dungeon levels and cannot be loaded. "
              "Its backup save file is identical and cannot be used to restore the saved game.";
        outcome = "backup identical";
    }
    else
    {
        int res;

        info.viewtype = SPECIAL_VIEW_GUI_YN_CONFIRMATION_DEFAULT_Y;
        info.title = "Missing Dungeon Levels";
        Sprintf(txtbuf,
                "Save file \"%s\" is missing %d dungeon level%s and cannot be loaded. "
                "Do you want to replace it with its backup save file and return to the main screen?",
                SAVEF, n_missing, plur(n_missing));
        info.text = txtbuf;
        res = open_special_view(info);
        Sprintf(txtbuf, "end_load_missing_levels: replace with backup answered %c",
                (res > ' ' && res < 127) ? res : '?');
        issue_breadcrumb(txtbuf);
        if (res == 'y')
        {
            if (restore_backup_savefile(TRUE))
            {
                msg = "Replacing the save file with its backup failed.";
                outcome = "backup restore failed";
            }
            else
                outcome = "backup restored";
        }
    }
    show_load_message("Save File Not Loaded", msg);
    Sprintf(txtbuf, "end_load_missing_levels: %s", outcome);
    issue_breadcrumb(txtbuf);
    debugprint("end_load_missing_levels: %d missing, %s", n_missing, outcome);
    silent_nonfatal_error("dorestore0: flagged levels are not in the save file");
    issue_breadcrumb("end_load_missing_levels: save file not loaded");
    end_load_to_main_screen();
}

int
dorestore0(int fd)
{
    unsigned int stuckid = 0, steedid = 0;
    xchar ltmp;
    int rtmp;
    struct obj *otmp;
    struct save_game_stats game_stats = { 0 };
    struct save_game_stats dummy_stats = { 0 };
    boolean was_corrupted = FALSE;
    d_level uz_save;
    debugprint("dorestore0");
    issue_breadcrumb("Start dorestore0");

    restoring = TRUE;
    restoring_savefile_fd = fd;
    rest_ledger = 0;
    (void) memset((genericptr_t) rest_restored, 0, sizeof rest_restored);
    boolean readok = get_plname_from_file(fd, plname, sizeof(plname));
    if (!readok)
    {
        (void)nhclose(fd);
        (void)delete_savefile();
        restoring = FALSE;
        return 0;
    }
    get_save_game_stats_from_file(fd, &game_stats);
    debugprint("dorestore0: recoveries=%llu", (unsigned long long) game_stats.num_recoveries);
    getlev(fd, 0, (xchar) 0, FALSE);
    if (!restgamestate(fd, &stuckid, &steedid)) 
    {
        display_nhwindow(WIN_MESSAGE, TRUE);
        savelev(-1, 0, FREE_SAVE); /* discard current level */
        (void) nhclose(fd);
        (void) delete_savefile();
        restoring = FALSE;
        return 0;
    }
    restlevelstate(stuckid, steedid, game_stats.num_recoveries);

    struct u_realtime restored_realtime = urealtime;
    debugprint("dorestore0A (fd=%d, ltmp=%d)", fd, (int)ledger_no(&u.uz));
    rtmp = restlevelfile(fd, ledger_no(&u.uz));
    if (rtmp < 2)
        return rtmp; /* dorestore called recursively */
    rest_restored[ledger_no(&u.uz)] = TRUE;

    /* these pointers won't be valid while we're processing the
     * other levels, but they'll be reset again by restlevelstate()
     * afterwards, and in the meantime at least u.usteed may mislead
     * place_monster() on other levels
     */
    u.ustuck = (struct monst *) 0;
    u.usteed = (struct monst *) 0;

#ifdef MICRO
#ifdef AMII_GRAPHICS
    {
        extern struct window_procs amii_procs;
        if (WINDOWPORT("amii") {
            extern winid WIN_BASE;
            clear_nhwindow(WIN_BASE); /* hack until there's a hook for this */
        }
    }
#else
        clear_nhwindow(WIN_MAP);
#endif
    clear_nhwindow(WIN_MESSAGE);
    You("return to level %d in %s%s.", depth(&u.uz),
        dungeons[u.uz.dnum].dname,
        flags.debug ? " while in debug mode"
                    : flags.explore ? " while in explore mode" : "");
    curs(WIN_MAP, 1, 1);
    dotcnt = 0;
    dotrow = 2;
    if (!WINDOWPORT("X11"))
        putstr(WIN_MAP, 0, "Restoring:");
#endif
    /* As in dosave0(), a zero u.uz marks levels that are only being copied:
       getlev() skips monster catch-up and savelev() keeps their timestamp */
    uz_save = u.uz;
    u.uz.dnum = u.uz.dlevel = 0;
    while (1) {
        restoreprocs.mread_flags = 1; /* return despite error */
        mread(fd, (genericptr_t) &ltmp, sizeof ltmp);
        if (restoreprocs.mread_flags == -1)
            break;
        rest_ledger = (int) ltmp;
        restoreprocs.mread_flags = 2; /* return despite error */
        getlev(fd, 0, ltmp, FALSE);
        if (restoreprocs.mread_flags == -2)
            break;
#ifdef MICRO
        curs(WIN_MAP, 1 + dotcnt++, dotrow);
        if (dotcnt >= (COLNO - 1)) {
            dotrow++;
            dotcnt = 0;
        }
        if (!WINDOWPORT("X11")) {
            putstr(WIN_MAP, 0, ".");
        }
        mark_synch();
#endif
        //debugprint("dorestore0B (fd=%d, ltmp=%d)", fd, (int)ltmp);
        rtmp = restlevelfile(fd, ltmp);
        if (rtmp < 2)
            return rtmp; /* dorestore called recursively */
        if (ltmp > 0) // && ltmp < MAXLINFO)  //ltmp is xchar so generally cannot be higher than 127
            rest_restored[ltmp] = TRUE;
        if (restoreprocs.mread_flags == -2)
            break;
    }
    u.uz = uz_save;
    if (restoreprocs.mread_flags == -2)
    {
        was_corrupted = TRUE;
        if (ask_restore_prerecovery_savefile("is corrupted", TRUE))
        {
            (void) nhclose(fd);
            if (restore_prerecovery_savefile())
                show_load_message("Save File Not Loaded", "Restoring the earlier save file failed.");
            issue_breadcrumb("dorestore0: corrupted save file, earlier save file restored");
            end_load_to_main_screen();
            /*NOTREACHED*/
        }
        if (query_about_corrupted_savefile())
        {
            (void)nhclose(fd);
            (void)delete_savefile();
            restoring = FALSE;
            return 0;
        }
    }
    {
        int lev, n_missing = 0;
        char missbuf[BUFSZ] = "";

        for (lev = 1; lev <= (int) maxledgerno() && lev < MAXLINFO; lev++)
        {
            if (!(level_info[lev].flags & LFILE_EXISTS) || rest_restored[lev])
                continue;
            if (strlen(missbuf) < sizeof missbuf - 8)
                Sprintf(eos(missbuf), " %d", lev);
            n_missing++;
        }
        if (n_missing > 0)
        {
            debugprint("dorestore0: flagged but not in save:%s; current %d, max %d, corrupted %d, recoveries %llu",
                       missbuf, (int) ledger_no(&u.uz), (int) maxledgerno(), (int) was_corrupted,
                       (unsigned long long) game_stats.num_recoveries);
            end_load_missing_levels(fd, n_missing, was_corrupted);
            /*NOTREACHED*/
        }
    }
    restoreprocs.mread_flags = 0;

#ifdef BSD
    (void) lseek(fd, 0L, 0);
#else
    (void) lseek(fd, (off_t) 0, 0);
#endif
    (void) validate(fd, (char *) 0); /* skip version and savefile info */
    readok = get_plname_from_file(fd, plname, sizeof(plname));
    if (!readok)
    {
        (void)nhclose(fd);
        (void)delete_savefile();
        restoring = FALSE;
        return 0;
    }
    get_save_game_stats_from_file(fd, &dummy_stats);
    n_game_recoveries = dummy_stats.num_recoveries;

    getlev(fd, 0, (xchar) 0, FALSE);
    (void) nhclose(fd);

    /* Now set the restore settings to match the
     * settings used by the save file output routines
     */
    reset_restpref();

    /* Uses up the save's server tracking record, so it comes after every level file exists */
    if (!check_save_file_tracking(game_stats.time_stamp)) /* Needs to be here so wizard and other modes have been set */
    {
        savelev(-1, 0, FREE_SAVE); /* discard current level */
        restoring = FALSE;
        const char* fq_save = fqname(SAVEF, SAVEPREFIX, 1);
        nh_compress(fq_save);
        nh_bail(EXIT_SUCCESS, "Aborting loading the save file due to save file tracking...", TRUE);
        return 0;
    }
    restlevelstate(stuckid, steedid, game_stats.num_recoveries);
#ifdef INSURANCE
    /* Only once every level file exists, and before the save file is deleted below:
       recover_savefile() rebuilds the save from this and whichever level files exist */
    savestateinlock(0);
#endif
    program_state.something_worth_saving = 1; /* useful data now exists */

    if (!wizard && !discover && !CasualMode)
        (void) delete_savefile();
    if (Is_really_rogue_level(&u.uz))
        assign_graphics(ROGUESET);

#ifdef MFLOPPY
    gameDiskPrompt();
#endif
    max_rank_sz(); /* to recompute mrank_sz (botl.c) */
    /* take care of iron ball & chain */
    for (otmp = fobj; otmp; otmp = otmp->nobj)
        if (otmp->owornmask)
            setwornquietly(otmp, otmp->owornmask);

    /* docrt() below draws the restored state */
    hallucination_drawn = Hallucination;
    update_all_character_properties((struct obj*)0, FALSE);

    /* in_use processing must be after:
     *    + The inventory has been read so that freeinv() works.
     *    + The current level has been restored so billing information
     *      is available.
     */
    inven_inuse(FALSE);
    update_inventory();

    load_qtlist(); /* re-load the quest text info */
    /* Set up the vision internals, after levl[] data is loaded
       but before docrt(). */
    reglyph_darkroom();
    object_identity_check("restore");
    run_timers(); /* expire all timers that have gone off while away */

    vision_reset();
    vision_full_recalc = 1; /* recompute vision (not saved) */
    debugprint_pos();
    docrt();
    clear_nhwindow(WIN_MESSAGE);
    status_reassess();

    restoring = FALSE;

    /* Play ambient sounds for the dungeon; check_special_room will play music */
    play_level_ambient_sounds();
    play_environment_ambient_sounds();
    if (!was_corrupted)
        (void)move_tmp_backup_savefile_to_actual_backup_savefile(); /* Restore was successful, update backup savefile */
    else
        (void)delete_tmp_backup_savefile();
    (void) delete_prerecovery_savefile();

    post_restore_to_forum(restored_realtime);
    issue_breadcrumb("Finish dorestore0");
    return 1;
}

static int
check_save_file_tracking(int64_t time_stamp)
{
    if (wizard || discover || CasualMode || flags.non_scoring || iflags.save_file_secure)
        return 1;

    if (!iflags.save_file_tracking_supported)
    {
        if (flags.save_file_tracking_value == SAVEFILETRACK_VALID)
        {
            char ans = yn_query("Save file tracking is not supported. Do you want to mark this save file unsuccessfully tracked?");
            if (ans == 'y')
            {
                flags.save_file_tracking_migrated = TRUE;
                flags.save_file_tracking_value = SAVEFILETRACK_INVALID;
                const char* fq_save = fqname(SAVEF, SAVEPREFIX, 0);
                issue_gui_command(GUI_CMD_DELETE_TRACKING_FILE, 0, 0, fq_save);
            }
            else
                return 0; // Return to main menu
        }
    }
    else if (!flags.save_file_tracking_migrated)
    {
        flags.save_file_tracking_migrated = TRUE;
        flags.save_file_tracking_value = SAVEFILETRACK_VALID;
    }
    else if (iflags.save_file_tracking_needed && flags.save_file_tracking_value == SAVEFILETRACK_VALID)
    {
        const char* fq_save = fqname(SAVEF, SAVEPREFIX, 0);
        if (iflags.save_file_tracking_on)
        {
            struct special_view_info info = { 0 };
            info.viewtype = SPECIAL_VIEW_SAVE_FILE_TRACKING_LOAD;
            info.text = fq_save;
            info.time_stamp = time_stamp;
            int errorcode = open_special_view(info);
            if (errorcode > 0)
            {
                //Query if save file tracking should be turned off, turn save file tracking on in settings, or return to main menu
                char ans = yn_query("Save file tracking validation failed. Do you want to mark this save file unsuccessfully tracked?");
                if (ans == 'y')
                {
                    flags.save_file_tracking_value = SAVEFILETRACK_INVALID;
                    issue_gui_command(GUI_CMD_DELETE_TRACKING_FILE, 0, 0, fq_save);
                }
                else
                    return 0; // Return to main menu
            }
        }
        else
        {
            //Save game tracking is needed but is going to be switched off in the save game
            //Query if save file tracking should be turned off, turn save file tracking on in settings, or return to main menu
            char ans = yn_query("Save file tracking is turned off. Do you want to mark this save file unsuccessfully tracked?");
            if (ans == 'y')
            {
                flags.save_file_tracking_value = SAVEFILETRACK_INVALID;
                issue_gui_command(GUI_CMD_DELETE_TRACKING_FILE, 0, 0, fq_save);
            }
            else
                return 0; // Return to main menu
        }
    }
    return 1;
}

static void
post_restore_to_forum(struct u_realtime restored_realtime)
{
    char dgnlvlbuf[BUFSZ * 2];
    print_current_dgnlvl(dgnlvlbuf);
    post_to_forum_rt_printf(LL_GAME_RESTORE, restored_realtime, "resumed %s journey %s", uhis(), dgnlvlbuf);
}

void
restcemetery(int fd, struct cemetery **cemeteryaddr)
{
    struct cemetery *bonesinfo, **bonesaddr;
    int flag;
    //debugprint("restcemetery");

    mread(fd, (genericptr_t) &flag, sizeof flag);
    if (flag == 0) {
        bonesaddr = cemeteryaddr;
        do {
            bonesinfo = (struct cemetery *) alloc(sizeof *bonesinfo);
            mread(fd, (genericptr_t) bonesinfo, sizeof *bonesinfo);
            *bonesaddr = bonesinfo;
            bonesaddr = &(*bonesaddr)->next;
        } while (*bonesaddr);
    } else {
        *cemeteryaddr = 0;
    }
}

/*ARGSUSED*/
static void
rest_levl(int fd, boolean rlecomp)
{
#ifdef RLECOMP
    short i, j;
    uchar len;
    struct rm r;

    if (rlecomp) {
        (void) memset((genericptr_t) &r, 0, sizeof(r));
        i = 0;
        j = 0;
        len = 0;
        while (i < ROWNO) {
            while (j < COLNO) {
                if (len > 0) {
                    levl[j][i] = r;
                    len -= 1;
                    j += 1;
                } else {
                    mread(fd, (genericptr_t) &len, sizeof(uchar));
                    mread(fd, (genericptr_t) &r, sizeof(struct rm));
                }
            }
            j = 0;
            i += 1;
        }
        return;
    }
#else /* !RLECOMP */
    nhUse(rlecomp);
#endif /* ?RLECOMP */
    //debugprint("rest_levl");
    mread(fd, (genericptr_t) levl, sizeof levl);
}

void
trickery(char *reason)
{
    pline("Strange, this map is not as I remember it.");
    pline("Somebody is trying some trickery here...");
    pline("This game is void.");
    Strcpy(killer.name, reason ? reason : "");
    done(TRICKED);
}

void
getlev(int fd, int pid, xchar lev, boolean ghostly)
{
    struct trap *trap;
    struct monst *mtmp;
    int64_t elapsed;
    branch *br;
    int hpid;
    xchar dlvl;
    int x, y;
#ifdef TOS
    short tlev;
#endif
    //debugprint("getlev1: %d", lev);

    if (ghostly)
        clear_id_mapping();

#if defined(MSDOS) || defined(OS2)
    setmode(fd, O_BINARY);
#endif
    /* Load the old fruit info.  We have to do it first, so the
     * information is available when restoring the objects.
     */
    if (ghostly)
        oldfruit = loadfruitchn(fd);

    /* First some sanity checks */
    mread(fd, (genericptr_t) &hpid, sizeof(hpid));
/* CHECK:  This may prevent restoration */
#ifdef TOS
    mread(fd, (genericptr_t) &tlev, sizeof(tlev));
    dlvl = tlev & 0x00ff;
#else
    mread(fd, (genericptr_t) &dlvl, sizeof(dlvl));
#endif
    if ((pid && pid != hpid) || (lev && dlvl != lev)) {
        char trickbuf[BUFSZ];

        if (pid && pid != hpid)
            Sprintf(trickbuf, "PID (%d) doesn't match saved PID (%d)!", hpid,
                    pid);
        else
            Sprintf(trickbuf, "This is level %d, not %d!", dlvl, lev);
        if (wizard)
            pline1(trickbuf);
        nhclose(fd);
#ifdef GNH_MOBILE
        set_panic_handling(3, TRUE);
        /* the leading literal keeps this grouping as a single Sentry issue;
           trickbuf embeds the actual PID/level numbers, which would otherwise
           fingerprint every occurrence as a separate one */
        panic("getlev: level/PID mismatch: %s", trickbuf);
#else
        trickery(trickbuf);
#endif
        return;
    }
    restcemetery(fd, &level.bonesinfo);
    rest_levl(fd,
              (boolean) ((sfrestinfo.sfi1 & SFI1_RLECOMP) == SFI1_RLECOMP));
    mread(fd, (genericptr_t) lastseentyp, sizeof(lastseentyp));
    mread(fd, (genericptr_t) &omoves, sizeof(omoves));
    elapsed = monstermoves - omoves;
    mread(fd, (genericptr_t) &upstair, sizeof(stairway));
    mread(fd, (genericptr_t) &dnstair, sizeof(stairway));
    mread(fd, (genericptr_t) &upladder, sizeof(stairway));
    mread(fd, (genericptr_t) &dnladder, sizeof(stairway));
    mread(fd, (genericptr_t) &sstairs, sizeof(stairway));
    mread(fd, (genericptr_t) &updest, sizeof(dest_area));
    mread(fd, (genericptr_t) &dndest, sizeof(dest_area));
    mread(fd, (genericptr_t) &noteledest, sizeof(dest_area));
    mread(fd, (genericptr_t) &level.flags, sizeof(level.flags));
    mread(fd, (genericptr_t) doors, sizeof(doors));
    rest_rooms(fd); /* No joke :-) */
    if (nroom)
        doorindex = rooms[nroom - 1].fdoor + rooms[nroom - 1].doorct;
    else
        doorindex = 0;

    restore_timers(fd, RANGE_LEVEL, ghostly, elapsed);
    restore_light_sources(fd);
    restore_sound_sources(fd);
    //debugprint("getlev2: %d", lev);
    fmon = restmonchn(fd, ghostly);

    rest_worm(fd); /* restore worm information */
    ftrap = 0;
    while (trap = newtrap(),
           mread(fd, (genericptr_t) trap, sizeof(struct trap)),
           trap->tx != 0) { /* need "!= 0" to work around DICE 3.0 bug */
        trap->ntrap = ftrap;
        ftrap = trap;
    }
    dealloc_trap(trap);
    //debugprint("getlev3: %d", lev);
    fobj = restobjchn(fd, ghostly, FALSE);
    find_lev_obj();
    /* restobjchn()'s `frozen' argument probably ought to be a callback
       routine so that we can check for objects being buried under ice */
    //debugprint("getlev4: %d", lev);
    level.buriedobjlist = restobjchn(fd, ghostly, FALSE);
    //debugprint("getlev5: %d", lev);
    billobjs = restobjchn(fd, ghostly, FALSE);
    //debugprint("getlev6: %d", lev);
    memoryobjs = restobjchn(fd, ghostly, FALSE);
    //debugprint("getlev7: %d", lev);
    find_memory_obj();
    rest_engravings(fd);
    //debugprint_pos();

    /* reset level.monsters for new level */
    for (x = 0; x < COLNO; x++)
        for (y = 0; y < ROWNO; y++)
            level.monsters[x][y] = (struct monst *) 0;
    for (mtmp = fmon; mtmp; mtmp = mtmp->nmon) {
        if (is_mon_isshk(mtmp))
            set_residency(mtmp, FALSE);
        place_monster(mtmp, mtmp->mx, mtmp->my);
        if (mtmp->wormno)
            place_wsegs(mtmp, NULL);

        /* regenerate monsters while on another level */
        if (!u.uz.dlevel)
            continue;
        if (ghostly) {
            /* reset peaceful/mhostility relative to new character;
               shopkeepers will reset based on name */
            if (!is_mon_isshk(mtmp))
                set_mon_mpeaceful(mtmp, 
                    (is_unicorn(mtmp->data)
                     && sgn(u.ualign.type) == sgn(mtmp->data->maligntyp))
                        ? TRUE
                        : is_mon_peace_minded(mtmp, TRUE));
            set_mhostility(mtmp);
            newsym(mtmp->mx, mtmp->my);
        } else if (elapsed > 0L) {
            mon_catchup_elapsed_time(mtmp, elapsed);
        }
        /* update shape-changers in case protection against
           them is different now than when the level was saved */
        restore_cham(mtmp);
        /* give hiders a chance to hide before their next move */
        if (ghostly || elapsed > (int64_t) rnd(10))
            hide_monst(mtmp);
    }

    /* polymorphs that expired during catch-up revert only now that every monster is placed */
    if (u.uz.dlevel)
    {
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
            (void) revert_pending_mon_polymorph(mtmp);
    }

    restdamage(fd, ghostly);
    rest_regions(fd, ghostly);

    if (ghostly) 
    {
        /* Now get rid of all the temp fruits... */
        freefruitchn(oldfruit), oldfruit = 0;

        if (lev > ledger_no(&medusa_level)
            && lev < ledger_no(&stronghold_level) && xdnstair == 0)
        {
            coord cc;

            mazexy(&cc);
            xdnstair = cc.x;
            ydnstair = cc.y;
            levl[cc.x][cc.y].typ = STAIRS;
        }

        br = Is_branchlev(&u.uz);
        if (br && u.uz.dlevel == 1) 
        {
            d_level ltmp;

            if (on_level(&u.uz, &br->end1))
                assign_level(&ltmp, &br->end2);
            else
                assign_level(&ltmp, &br->end1);

            switch (br->type) 
            {
            case BR_STAIR:
            case BR_NO_END1:
            case BR_NO_END2: /* OK to assign to sstairs if it's not used */
                assign_level(&sstairs.tolev, &ltmp);
                break;
            case BR_PORTAL: /* max of 1 portal per level */
                for (trap = ftrap; trap; trap = trap->ntrap)
                    if (trap->ttyp == MAGIC_PORTAL)
                        break;
                if (!trap)
                {
                    panic("getlev: need portal but none found");
                    return;
                }
                assign_level(&trap->dst, &ltmp);
                break;
            }
        } 
        else if (!br) 
        {
            struct trap *ttmp = 0;

            /* Remove any dangling portals. */
            for (trap = ftrap; trap; trap = ttmp) 
            {
                ttmp = trap->ntrap;
                if (trap->ttyp == MAGIC_PORTAL)
                {
                    deltrap(trap);
                    issue_breadcrumb("Dangling portal deleted.");
                }
            }
        }
    }

    /* must come after all mons & objs are restored */
    relink_timers(ghostly);
    relink_light_sources(ghostly);
    relink_sound_sources(ghostly);
    reset_oattached_mids(ghostly);
    remove_expired_regions(ghostly);

    if (ghostly)
        clear_id_mapping();
}

boolean
get_plname_from_file(int fd, char *plbuf, size_t plbuf_size)
{
    int pltmpsiz = 0;
    IGNORE_RESULT read(fd, (genericptr_t) &pltmpsiz, (readLenType)sizeof(pltmpsiz));
    if (pltmpsiz < 0 || (size_t)pltmpsiz > plbuf_size)
        return FALSE;
    IGNORE_RESULT read(fd, (genericptr_t) plbuf, (readLenType) pltmpsiz);
    return TRUE; /* Might want to check if the read length is the same as requested */
}

void
get_save_game_stats_from_file(int fd, struct save_game_stats *stats_ptr)
{
    IGNORE_RESULT read(fd, (genericptr_t)stats_ptr, (readLenType)sizeof(struct save_game_stats));
    return;
}

static void
restore_gamelog(int fd)
{
    int slen = 0;
    struct gamelog_line tmp;
    char* tmpstr = 0;
    //debugprint("restore_gamelog");

    while (1) {
        mread(fd, &slen, sizeof slen);
        if (slen < 0)
            break;
        tmpstr = (char*)alloc((size_t)slen + 1);
        mread(fd, tmpstr, (size_t)slen);
        mread(fd, &tmp, sizeof tmp);
        tmpstr[slen] = '\0';
        gamelog_add(tmp.flags, tmp.turn, tmpstr);
        free(tmpstr);
    }
}


static void
restore_msghistory(int fd)
{
    int msgsize, msgcount = 0;
    char msg[BUFSZ];
    char attrs[BUFSZ];
    char colors[BUFSZ];
    //debugprint("restore_msghistory");

    while (1) {
        mread(fd, (genericptr_t) &msgsize, sizeof(msgsize));
        if (msgsize == -1)
            break;
        if (msgsize < 1 || msgsize > (BUFSZ - 1))
        {
            long long at = (long long) lseek(fd, (off_t) 0, SEEK_CUR);
            long long size = (long long) lseek(fd, (off_t) 0, SEEK_END);

            debugprint("restore_msghistory: after %d messages, at %lld of %lld", msgcount, at, size);
            program_state.panic_handling = 3; /* Safe to do a full game reset and ok to replace the save file with backup */
            if (msgsize < 1)
                panic("restore_msghistory: bad msg size (%d)", msgsize);
            else
                panic("restore_msghistory: msg too big (%d)", msgsize);
            return;
        }
        mread(fd, (genericptr_t) msg, msgsize);
        msg[msgsize] = '\0';
        mread(fd, (genericptr_t) attrs, msgsize);
        attrs[msgsize] = '\0';
        mread(fd, (genericptr_t) colors, msgsize);
        colors[msgsize] = '\0';
        putmsghistory_ex(msg, attrs, colors, TRUE);
        ++msgcount;
    }
    if (msgcount)
        putmsghistory((char *) 0, TRUE);
    debugpline1("Read %d messages from savefile.", msgcount);
}

/* Clear all structures for object and monster ID mapping. */
static void
clear_id_mapping(void)
{
    struct bucket *curr;

    while ((curr = id_map) != 0) {
        id_map = curr->next;
        free((genericptr_t) curr);
    }
    n_ids_mapped = 0;
}

/* Add a mapping to the ID map. */
static void
add_id_mapping(unsigned gid, unsigned nid)
{
    int idx;

    idx = n_ids_mapped % N_PER_BUCKET;
    /* idx is zero on first time through, as well as when a new bucket is */
    /* needed */
    if (idx == 0) {
        struct bucket *gnu = (struct bucket *) alloc(sizeof(struct bucket));
        gnu->next = id_map;
        id_map = gnu;
    }

    id_map->map[idx].gid = gid;
    id_map->map[idx].nid = nid;
    n_ids_mapped++;
}

/*
 * Global routine to look up a mapping.  If found, return TRUE and fill
 * in the new ID value.  Otherwise, return false and return -1 in the new
 * ID.
 */
boolean
lookup_id_mapping(unsigned gid, unsigned *nidp)
{
    int i;
    struct bucket *curr;

    if (n_ids_mapped)
    {
        for (curr = id_map; curr; curr = curr->next) 
        {
            /* first bucket might not be totally full */
            if (curr == id_map) 
            {
                i = n_ids_mapped % N_PER_BUCKET;
                if (i == 0)
                    i = N_PER_BUCKET;
            } 
            else
                i = N_PER_BUCKET;

            while (--i >= 0)
            {
                if (gid == curr->map[i].gid)
                {
                    *nidp = curr->map[i].nid;
                    return TRUE;
                }
            }
        }
    }

    return FALSE;
}

static void
reset_oattached_mids(boolean ghostly)
{
    struct obj *otmp;
    unsigned oldid, nid;
    for (otmp = fobj; otmp; otmp = otmp->nobj) {
        if (ghostly && has_omonst(otmp)) {
            struct monst *mtmp = OMONST(otmp);

            mtmp->m_id = 0;
            set_mon_mpeaceful(mtmp, mtmp->mtame = 0); /* pet's owner died! */
            set_mon_ispartymember(mtmp, FALSE);
        }
        if (ghostly && has_omid(otmp)) {
            (void) memcpy((genericptr_t) &oldid, (genericptr_t) OMID(otmp),
                          sizeof(oldid));
            if (lookup_id_mapping(oldid, &nid))
                (void) memcpy((genericptr_t) OMID(otmp), (genericptr_t) &nid,
                              sizeof(nid));
            else
                free_omid(otmp);
        }
    }
}

void
print_current_dgnlvl(char *buf)
{
    if (!buf)
        return;

    const char* lvl_name = 0;
    s_level* slev = Is_special(&u.uz);
    mapseen* mptr = 0;
    if (slev)
        mptr = find_mapseen(&u.uz);

    if (slev && mptr && is_msflag_special_level_true_nature_known(&mptr->flags))
        lvl_name = slev->name;

    char lvlbuf[BUFSZ], dgnbuf[BUFSZ];
    print_dgnlvl_buf(lvlbuf, dgnbuf, lvl_name, dungeons[u.uz.dnum].dname, u.uz.dlevel, (boolean*)0);
    Sprintf(buf, "%s%s", lvlbuf, dgnbuf);
}

void
print_dgnlvl_buf(char *lvlbuf, char *dgnbuf, const char *lvl_name, const char *dgn_name, int dlevel, boolean *has_lvl_name_ptr)
{
    if (!lvlbuf || !dgnbuf)
        return;

    Sprintf(dgnbuf, "%s", dgn_name && *dgn_name ? dgn_name : "Dungeon");
    if (!strncmp(dgnbuf, "The ", 4))
        *dgnbuf = lowc(*dgnbuf);

    if(has_lvl_name_ptr)
        *has_lvl_name_ptr = FALSE;
    if (lvl_name && *lvl_name)
    {
        char namedlvlbuf[BUFSZ];
        Strcpy(namedlvlbuf, lvl_name);

        const char* lvlconjunction = "in";
        const char* dgnconjunction = "in";
        boolean lvl_has_level = strstr(lvl_name, "Level") != 0;
        boolean lvl_has_plane = strstr(lvl_name, "Plane") != 0;
        boolean lvl_has_island = strstr(lvl_name, "Island") != 0;
        if (lvl_has_level)
            dgnconjunction = "of";
        if (lvl_has_level || lvl_has_plane || lvl_has_island)
            lvlconjunction = "on";

        const char* addedthe = "";
        if (strncmpi(namedlvlbuf, "the ", 4) && lvl_has_plane)
            addedthe = "the ";
        if (!strncmp(namedlvlbuf, "The ", 4))
            *namedlvlbuf = lowc(*namedlvlbuf);

        Sprintf(lvlbuf, "%s %s%s %s ", lvlconjunction, addedthe, namedlvlbuf, dgnconjunction);
        if(has_lvl_name_ptr)
            *has_lvl_name_ptr = TRUE;
    }
    else
        Sprintf(lvlbuf, "on level %d of ", dlevel);
}

void
print_character_description(char *characterbuf, short ulevel, short rolenum, short racenum, boolean gender, aligntyp aligntype, const char *prefix)
{
    if (!characterbuf)
        return;

    if (!prefix)
        prefix = "";

    char alignbuf[BUFSZ], genderwithspacebuf[BUFSZ], racebuf[BUFSZ], rolebuf[BUFSZ], tmpbuf[BUFSZ];

    strcpy_capitalized_for_title(alignbuf, aligns[1 - aligntype].adj);
    strcpy_capitalized_for_title(racebuf, races[racenum].adj);
    if (roles[rolenum].name.f)
    {
        Strcpy(genderwithspacebuf, "");
        if (gender)
        {
            strcpy_capitalized_for_title(rolebuf, roles[rolenum].name.f);
        }
        else
            strcpy_capitalized_for_title(rolebuf, roles[rolenum].name.m);
    }
    else
    {
        Sprintf(tmpbuf, "%s ", genders[gender].adj);
        strcpy_capitalized_for_title(genderwithspacebuf, tmpbuf);
        strcpy_capitalized_for_title(rolebuf, roles[rolenum].name.m);
    }

    Sprintf(characterbuf, "%sLevel %d %s %s%s %s", prefix, ulevel, alignbuf, genderwithspacebuf, racebuf, rolebuf);
}

void
print_location_description(char *adventuringbuf, const char *level_name, const char *dgn_name, int dlevel, schar dgn_depth, const char *prefix)
{
    if (!adventuringbuf)
        return;

    if (!prefix)
        prefix = "";

    char lvlbuf[BUFSZ] = "", dgnbuf[BUFSZ] = "", totallevelbuf[BUFSZ] = "";
    boolean has_lvl_name = FALSE;
    print_dgnlvl_buf(lvlbuf, dgnbuf, level_name, dgn_name, dlevel, &has_lvl_name);

    if (!has_lvl_name && dgn_depth != (schar)dlevel)
        Sprintf(totallevelbuf, ", which is dungeon level %d", dgn_depth);
    Sprintf(adventuringbuf, "%sAdventuring %s%s%s", prefix, lvlbuf, dgnbuf, totallevelbuf);
}

void
print_mode_duration_description(char *playingbuf, schar difficulty, int64_t umoves, boolean debug_mode, boolean explore_mode, boolean modern_mode, boolean casual_mode, boolean is_non_scoring, boolean tournament_mode, const char *prefix)
{
    if (!playingbuf)
        return;

    if (!prefix)
        prefix = "";

    Sprintf(playingbuf, "%sPlaying at %s difficulty in %s mode for %lld turns", prefix, get_game_difficulty_text(difficulty),
        get_game_mode_text_core(debug_mode, explore_mode, modern_mode, casual_mode, is_non_scoring, tournament_mode, TRUE),
        (long long)umoves);
}

void
print_timestamp_description(char *savedbuf, const char *descr, time_t stamp, const char *prefix)
{
    if (!savedbuf)
        return;

    if (!prefix)
        prefix = "";

    char timebuf[BUFSZ] = "";
    char* timestr = ctime(&stamp);
    if (timestr && *timestr)
    {
        Strncpy(timebuf, timestr, strlen(timestr) - 1);
        timebuf[strlen(timestr) - 1] = 0;
    }
    else
    {
        Strcpy(timebuf, "unknown date");
    }

    Sprintf(savedbuf, "%s%s %s", prefix, descr, timebuf);
}


#ifdef SELECTSAVED
/*
 * Parameters:
 *   bannerwin: if not WIN_ERR, clear window and show copyright in menu
 */
/* put up a menu listing each character from this player's saved games;
   returns 1: use plname[], 0: new game, -1: quit */
int
restore_menu(winid bannerwin)
{
    winid tmpwin;
    anything any;
    struct save_game_data *saved;
    menu_item *chosen_action = (menu_item *) 0;
    int ch = 0, ret = 0; /* ch: 0 => new game */
    boolean repeat = TRUE;
    boolean firsttime = TRUE;
    int k;

    do
    {
        *plname = '\0';
        saved = get_saved_games(); /* array of character names */
        repeat = TRUE;
        ch = ret = 0;

        if (firsttime && (!saved || !saved[0].playername))
            return 2; /* start new game straight; there's no menu to return to */

        firsttime = FALSE;

        tmpwin = create_nhwindow(NHW_MENU);
        start_menu_style(tmpwin, GHMENU_STYLE_START_GAME_MENU);
        any = zeroany; /* no selection */

        if (bannerwin != WIN_ERR)
        {
            /* for tty; erase copyright notice and redo it in the menu */
            clear_nhwindow(bannerwin);
        }

#ifndef GNH_MOBILE
        /* COPYRIGHT_BANNER_[ABCD] */
        for (k = 1; k <= 4; ++k)
            add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                copyright_banner_line(k), MENU_UNSELECTED);
        add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, "",
            MENU_UNSELECTED);
#endif
        int ccg_saveno = -1;
        if (*recovery_plname && saved)
        {
            char ccgbuf[BUFSZ] = "", rnbuf[BUFSZ] = "";
            boolean found_rplname = FALSE;
            for (k = 0; saved[k].playername && saved[k].playername[0]; k++)
            {
                if (!strcmp(recovery_plname, saved[k].playername) && !saved[k].is_error_save_file && !saved[k].is_imported_save_file)
                {
                    found_rplname = TRUE;
                    ccg_saveno = k;
                    if (saved[k].is_running)
                        break; /* prefer crashed file */
                }
            }
            if (found_rplname)
            {
#ifdef GNH_MOBILE
                char rolebuf[BUFSZ], racebuf[BUFSZ];
                strcpy_capitalized_for_title(racebuf, races[saved[ccg_saveno].gamestats.racenum].adj);
                strcpy_capitalized_for_title(rolebuf, saved[ccg_saveno].gamestats.gender && roles[saved[ccg_saveno].gamestats.rolenum].name.f ? roles[saved[ccg_saveno].gamestats.rolenum].name.f : roles[saved[ccg_saveno].gamestats.rolenum].name.m);

                size_t totlen = strlen(recovery_plname) + strlen(racebuf) + strlen(rolebuf);
                if(totlen >= PL_NSIZ)
                    Sprintf(rnbuf, " (%s)", recovery_plname);
                else
                    Sprintf(rnbuf, " (%s, %s %s)", recovery_plname, racebuf, rolebuf);
#endif
                Sprintf(ccgbuf, "Continue Current Game%s", rnbuf);
                any.a_int = 3;
                add_menu(tmpwin, NO_GLYPH, &any, 'c', 0, ATR_HEADING, 
                    saved[ccg_saveno].is_running ? CLR_MAGENTA : saved[ccg_saveno].is_error_save_file ? CLR_BROWN : saved[ccg_saveno].is_imported_save_file ? CLR_BLUE : NO_COLOR,
                    ccgbuf,
                    MENU_UNSELECTED);
            }
        }

        char ngbuf[BUFSZ] = "", modebuf[BUFSZ] = "", descbuf[BUFSZ] = "";
        strcpy_capitalized_for_title(modebuf, get_game_mode_text(FALSE));
#ifdef GNH_MOBILE
        char dtmpbuf[BUFSZ];
        Strcpy(dtmpbuf, get_game_mode_description());
        *dtmpbuf = highc(*dtmpbuf);
        Sprintf(descbuf, " (%s)", dtmpbuf);
#endif
        if (TournamentMode)
            Sprintf(ngbuf, "New %s Game%s", modebuf, descbuf);
        else
            Sprintf(ngbuf, "New Game in %s Mode%s", modebuf, descbuf);

        any.a_int = -1;
        add_menu(tmpwin, NO_GLYPH, &any, 'n', 0, ATR_HEADING, NO_COLOR, ngbuf,
            MENU_UNSELECTED);

        if (saved && saved[0].playername)
        {
            any.a_int = 1;
            add_menu(tmpwin, NO_GLYPH, &any, 'l', 0, ATR_HEADING, NO_COLOR, "Load Saved Game",
                MENU_UNSELECTED);

            any.a_int = 2;
            add_menu(tmpwin, NO_GLYPH, &any, 'd', 0, ATR_HEADING, NO_COLOR, "Delete Saved Game",
                MENU_UNSELECTED);
        }

        any.a_int = -2;
        add_menu(tmpwin, NO_GLYPH, &any, 'q', 0, ATR_HEADING, NO_COLOR, "Quit",
            MENU_UNSELECTED);

#ifdef GNH_MOBILE
        end_menu(tmpwin, "GnollHack");
#else
        end_menu(tmpwin, (char*)0);
#endif

        if (select_menu(tmpwin, PICK_ONE, &chosen_action) > 0)
        {
            ret = chosen_action->item.a_int;
            free((genericptr_t)chosen_action);
        }
        else
            ret = -2;

        destroy_nhwindow(tmpwin);

        if (bannerwin != WIN_ERR)
        {
            /* for tty; clear the menu away and put subset of copyright back
                */
            clear_nhwindow(bannerwin);
        }

        switch (ret)
        {
        case 1: /* Load Saved Game */
        case 2: /* Delete Saved Game */
            ch = select_saved_game(bannerwin, ret - 1, saved);
            if (ch > 0)
                repeat = FALSE;
            break;
        case 3: /* Continue Current Game */
            if (ccg_saveno >= 0 && saved[ccg_saveno].playername > 0)
            {
                ch = ccg_saveno + 1;
                Strncpy(plname, saved[ccg_saveno].playername, PL_NSIZ - 1);
                plname[PL_NSIZ - 1] = '\0';
                plname_from_error_savefile = saved[ccg_saveno].is_error_save_file;
                plname_from_imported_savefile = saved[ccg_saveno].is_imported_save_file;
                repeat = FALSE;
            }
            else /* Start new game; something's wrong */
            {
                ch = 0;
                repeat = FALSE;
            }
            break;
        case -1: /* New Game */
            ch = 0;
            repeat = FALSE;
            break;
        case -2:
        default: /* Quit */
            ch = -1;
            repeat = FALSE;
            break;
        }

        if (bannerwin != WIN_ERR)
        {
            /* for tty; clear the menu away and put subset of copyright back
                */
            clear_nhwindow(bannerwin);
            /* COPYRIGHT_BANNER_A, preceding "Who are you?" prompt */
            if (ch == 0)
            {
                int i;
                for (i = 1; i <= 4; ++i)
                    putstr(bannerwin, 0, copyright_banner_line(i));
                putstr(bannerwin, 0, "");
            }
        }

        free_saved_games(saved);
    } while (repeat);
    return (ch > 0) ? 1 : ch;
}

/*
 * Parameters:
 *   bannerwin: if not WIN_ERR, clear window and show copyright in menu
 */
int
select_saved_game(winid bannerwin, uchar style, struct save_game_data *saved)
{
    if (!saved)
        return 0;

    boolean repeat = FALSE;
    int ch = 0;
    do
    {
        repeat = FALSE;
        ch = 0;
        winid tmpwin;
        anything any;
        menu_item* chosen_game = (menu_item*)0;
        int k, clet; /* ch: 0 => new game */
        const char* titlestr = style == 0 ? "Load a Saved Game" : "Delete a Saved Game";

        tmpwin = create_nhwindow(NHW_MENU);
        start_menu_style(tmpwin, style == 0 ? GHMENU_STYLE_CHOOSE_SAVED_GAME : GHMENU_STYLE_DELETE_SAVED_GAME);
        any = zeroany; /* no selection */

#ifndef GNH_MOBILE
        add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
            titlestr, MENU_UNSELECTED);
#endif

#if defined(TTY_GRAPHICS) || defined(CURSES_GRAPHICS)
        char prefix[8] = "    ";
#else
        char prefix[8] = "";
#endif
        for (k = 0; saved[k].playername; ++k)
        {
            char namebuf[BUFSZ], characterbuf[BUFSZ], adventuringbuf[BUFSZ];
            char playingbuf[BUFSZ], savedbuf[BUFSZ];
            boolean elsewhere = FALSE;
            //char adventuringbuf[BUFSZ], lvlbuf[BUFSZ], dgnbuf[BUFSZ], totallevelbuf[BUFSZ] = "";
            //boolean has_lvl_name = FALSE;

#ifdef GNH_MOBILE
            elsewhere = game_in_progress_elsewhere(saved[k].playername);
#endif
            Sprintf(namebuf, "%s%s%s%s", saved[k].playername,
                    elsewhere ? " [Running in another window]" : saved[k].is_running ? " [Crashed]" : "",
                    saved[k].is_error_save_file ? " [Saved upon Error]" : "",
                    saved[k].is_imported_save_file ? " [Imported]" : "");
            print_character_description(characterbuf, saved[k].gamestats.ulevel, saved[k].gamestats.rolenum, saved[k].gamestats.racenum, saved[k].gamestats.gender, saved[k].gamestats.alignment, prefix);
            print_location_description(adventuringbuf, saved[k].gamestats.level_name, saved[k].gamestats.dgn_name, (int)saved[k].gamestats.dlevel, saved[k].gamestats.depth, prefix);
            print_mode_duration_description(playingbuf, saved[k].gamestats.game_difficulty, saved[k].gamestats.umoves, saved[k].gamestats.debug_mode, saved[k].gamestats.explore_mode, saved[k].gamestats.modern_mode, saved[k].gamestats.casual_mode, (boolean)((saved[k].gamestats.save_flags& SAVEFLAGS_NON_SCORING) != 0), (boolean)((saved[k].gamestats.save_flags& SAVEFLAGS_TOURNAMENT_MODE) != 0), prefix);
            print_timestamp_description(savedbuf, "Game was saved on", (time_t)saved[k].gamestats.time_stamp, prefix);

            //print_dgnlvl_buf(lvlbuf, dgnbuf, saved[k].gamestats.level_name, saved[k].gamestats.dgn_name, (int)saved[k].gamestats.dlevel, &has_lvl_name);
            //if (!has_lvl_name && saved[k].gamestats.depth != (schar)saved[k].gamestats.dlevel)
            //    Sprintf(totallevelbuf, ", which is dungeon level %d", saved[k].gamestats.depth);

            //Sprintf(adventuringbuf, "%sAdventuring %s%s%s", prefix, lvlbuf, dgnbuf, totallevelbuf);
            //Sprintf(playingbuf, "%sPlaying at %s difficulty in %s mode for %lld turns", prefix, get_game_difficulty_text(saved[k].gamestats.game_difficulty),
            //    get_game_mode_text_core(saved[k].gamestats.debug_mode, saved[k].gamestats.explore_mode, saved[k].gamestats.modern_mode, saved[k].gamestats.casual_mode, (boolean)((saved[k].gamestats.save_flags & SAVEFLAGS_NON_SCORING) != 0), (boolean)((saved[k].gamestats.save_flags & SAVEFLAGS_TOURNAMENT_MODE) != 0), TRUE),
            //    (long long)saved[k].gamestats.umoves);
            //time_t stamp = (time_t)saved[k].gamestats.time_stamp;
            //char* timestr = ctime(&stamp);
            //if (timestr && *timestr)
            //{
            //    Strncpy(timebuf, timestr, strlen(timestr) - 1);
            //    timebuf[strlen(timestr) - 1] = 0;
            //}
            //else
            //{
            //    Strcpy(timebuf, "unknown date");
            //}

            //Sprintf(savedbuf, "%sGame was saved on %s", prefix, timebuf);

            //int glyph = saved[k].gamestats.glyph;
            int gui_glyph = saved[k].gamestats.gui_glyph;
            any.a_int = k + 1;

            add_menu(tmpwin, gui_glyph, &any, 0, 0, ATR_HEADING | ATR_BOLD, 
                style == 1 ? CLR_RED : saved[k].is_running ? CLR_MAGENTA : saved[k].is_error_save_file ? CLR_BROWN : saved[k].is_imported_save_file ? CLR_BLUE : NO_COLOR, 
                namebuf, MENU_UNSELECTED);

            any.a_int = 0;
            add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, characterbuf,
                MENU_UNSELECTED);

            add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, adventuringbuf,
                MENU_UNSELECTED);

            add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, playingbuf,
                MENU_UNSELECTED);

            add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, savedbuf,
                MENU_UNSELECTED);
        }

        clet = (k + 1 <= 'q' - 'a') ? 'q' : 0; /* back to menu */
        any.a_int = -1;
        add_menu(tmpwin, NO_GLYPH, &any, clet, 0, ATR_HEADING, NO_COLOR,
            "Quit back to menu", MENU_SELECTED);

    #ifdef GNH_MOBILE
        end_menu(tmpwin, titlestr);
    #else
        /* no prompt on end_menu, as we've done our own at the top */
        end_menu(tmpwin, (char*)0);
    #endif

        int n = select_menu(tmpwin, PICK_ONE, &chosen_game);
        boolean shoulddelete = FALSE;
        boolean is_running = FALSE;
        if (n > 0)
        {
            ch = chosen_game->item.a_int;
            if (ch > 0 && saved[ch - 1].playername > 0)
            {
                Strncpy(plname, saved[ch - 1].playername, PL_NSIZ - 1);
                plname[PL_NSIZ - 1] = '\0';
                plname_from_error_savefile = saved[ch - 1].is_error_save_file;
                plname_from_imported_savefile = saved[ch - 1].is_imported_save_file;
                is_running = saved[ch - 1].is_running;
#ifdef GNH_MOBILE
                if (game_in_progress_elsewhere(plname))
                {
                    show_game_already_running(style == 1
                        ? "This character is being played in another GnollHack window, so its files cannot be deleted now."
                        : "This character is already being played in another GnollHack window. "
                          "Save or exit the game there, then load it here.");
                    *plname = 0;
                    plname_from_error_savefile = FALSE;
                    plname_from_imported_savefile = FALSE;
                    ch = 0;
                    repeat = TRUE;
                }
                else
#endif
                if (style == 1)
                {
                    shoulddelete = TRUE;
                }
                else if (!confirm_imported_load())
                {
                    *plname = 0;
                    plname_from_error_savefile = FALSE;
                    plname_from_imported_savefile = FALSE;
                    ch = 0;
                    repeat = TRUE;
                }
            }
            else if (ch < 0)
                ch = 0; // ++ch; /* -1 -> 0 (new game), -2 -> -1 (quit) */

            free((genericptr_t)chosen_game);
        }
        else
        {
            ch = 0; /* back to menu */
        }

        if (shoulddelete)
        {
            if (bannerwin != WIN_ERR)
                clear_nhwindow(bannerwin);
            char qbuf[QBUFSZ], tbuf[BUFSZ];
            if (is_running)
            {
                Sprintf(qbuf, "Are you sure to delete the crashed game files for \'%s\'?", plname);
                Strcpy(tbuf, "Delete Crashed Game?");
            }
            else
            {
                Sprintf(qbuf, "Are you sure to delete the saved game for \'%s\'?", plname);
                Strcpy(tbuf, "Delete Saved Game?");
            }
            int ans = yn_query_ex(ATR_NONE, CLR_RED, tbuf, qbuf);
            if (ans == 'y')
            {
                set_savefile_name(TRUE);
                if (is_running)
                {
                    delete_running_files();
                    /* Save file exists */
                    boolean save_exists = check_existing_save_file();
                    boolean error_save_exists = check_existing_error_save_file();
                    if (!save_exists && !error_save_exists) /* Saved game can be deleted separately from the menu */
                    {
                        boolean backup_save_exists = check_has_backup_savefile();
                        if (backup_save_exists)
                        {
                            Strcpy(tbuf, "Restore Backup?");
                            Sprintf(qbuf, "Do you want to restore the backup saved game for \'%s\'? Answering \'No\' will delete the backup.", plname);
                            ans = yn_query_ex(ATR_NONE, CLR_GREEN, tbuf, qbuf);
                            switch (ans)
                            {
                            default:
                            case 'y':
                                restore_backup_savefile(TRUE);
                                break;
                            case 'n':
                                delete_tmp_backup_savefile();
                                delete_backup_savefile();
                                delete_prerecovery_savefile();
                                break;
                            }
                        }
                    }
                }
                else
                {
                    delete_character_savefiles();
                }
            }
            else
                repeat = TRUE;

            *plname = 0;
            ch = 0;
        }

        destroy_nhwindow(tmpwin);

    } while (repeat);

    if (bannerwin != WIN_ERR)
    {
        /* for tty; clear the menu away and put subset of copyright back
         */
        clear_nhwindow(bannerwin);
        /* COPYRIGHT_BANNER_A, preceding "Who are you?" prompt */
        int i;
        for (i = 1; i <= 4; ++i)
            putstr(bannerwin, 0, copyright_banner_line(i));
        putstr(bannerwin, 0, "");
    }

    /* No game is loaded, so no save file name variant applies */
    if (ch <= 0)
    {
        plname_from_error_savefile = FALSE;
        plname_from_imported_savefile = FALSE;
    }
    return ch;
}

#endif /* SELECTSAVED */

/* SAME_NAME_SAVE_* bits for the saves and running games named plname; running games of this
   mode count only with include_running. For the save to load, *error_ptr and *imported_ptr get
   the flags of the regular save if there is one, else of the imported one. */
int
check_same_name_saves(boolean include_running, boolean *error_ptr, boolean *imported_ptr)
{
    int res = SAME_NAME_SAVE_NONE;
    boolean regular_is_error_only = TRUE, imported_is_error = FALSE, have_imported = FALSE;
    struct save_game_data *saved = get_saved_games_ex(TRUE); /* every mode */

    if (saved)
    {
        int i;
        for (i = 0; saved[i].playername; i++)
        {
            boolean is_tournament_save;

            if (strcmp(saved[i].playername, plname))
                continue;

            is_tournament_save = (saved[i].gamestats.save_flags & SAVEFLAGS_TOURNAMENT_MODE) != 0;
            /* Imported saves cannot be loaded in tournament mode */
            if (is_tournament_save != (TournamentMode != 0) || (TournamentMode && saved[i].is_imported_save_file))
            {
                res |= SAME_NAME_SAVE_OTHER_MODE;
                if (saved[i].is_imported_save_file)
                    res |= SAME_NAME_SAVE_OTHER_MODE_IMPORTED;
            }
            else if (saved[i].is_running)
            {
                if (include_running)
                    res |= SAME_NAME_SAVE_RUNNING;
            }
            else if (saved[i].is_imported_save_file)
            {
                res |= SAME_NAME_SAVE_IMPORTED;
                if (!have_imported || !saved[i].is_error_save_file)
                    imported_is_error = saved[i].is_error_save_file;
                have_imported = TRUE;
            }
            else
            {
                res |= SAME_NAME_SAVE_REGULAR;
                if (!saved[i].is_error_save_file)
                    regular_is_error_only = FALSE;
            }
        }
        free_saved_games(saved);
    }

    /* The save to load: a regular one before an imported one, and a save before an error save */
    if (error_ptr)
        *error_ptr = (res & SAME_NAME_SAVE_REGULAR) ? regular_is_error_only
                     : (res & SAME_NAME_SAVE_IMPORTED) ? imported_is_error : FALSE;
    if (imported_ptr)
        *imported_ptr = !(res & SAME_NAME_SAVE_REGULAR) && (res & SAME_NAME_SAVE_IMPORTED) != 0;

    /* get_saved_games_ex() leaves SAVEF naming the last file it read */
    set_savefile_name(TRUE);
    return res;
}

/* TRUE if the imported save for plname may be loaded. A regular save of the same name would be
   overwritten by it, so the player is asked first, and on Yes its file set is deleted. A crashed
   game of the same name would be recovered into the imported save file, so the load is refused
   while one exists. */
boolean
confirm_imported_load(void)
{
    char qbuf[BUFSZ + PL_NSIZ];
    boolean saved_from_error = plname_from_error_savefile;
    int matches;

    if (!plname_from_imported_savefile)
        return TRUE;

    matches = check_same_name_saves(TRUE, (boolean *)0, (boolean *)0);
    if (matches & SAME_NAME_SAVE_RUNNING)
    {
        Sprintf(qbuf, "A game for \'%s\' did not end properly. Recover or delete that game first, then load the imported game.", plname);
#ifdef GNH_MOBILE
        show_save_name_message("Game Not Recovered", qbuf);
#else
        pline1(qbuf);
#endif
        return FALSE;
    }
    if (!(matches & SAME_NAME_SAVE_REGULAR))
        return TRUE;

    Sprintf(qbuf, "There is also a saved game for \'%s\' that was not imported. Loading the imported game replaces it, and that game and its backup will be deleted. Do you want to continue?", plname);
    if (yn_query_ex(ATR_NONE, CLR_RED, "Replace Saved Game?", qbuf) != 'y')
        return FALSE;

    plname_from_error_savefile = FALSE;
    plname_from_imported_savefile = FALSE;
    set_savefile_name(TRUE);
    delete_character_savefiles();
    plname_from_error_savefile = saved_from_error;
    plname_from_imported_savefile = TRUE;
    set_savefile_name(TRUE);
    return TRUE;
}


void
minit(void)
{
    (*restoreprocs.restore_minit)();
    return;
}

void
mread(int fd, genericptr_t buf, size_t len)
{
    (*restoreprocs.restore_mread)(fd, buf, len);
    return;
}

/* examine the version info and the savefile_info data
   that immediately follows it.
   Return 0 if it passed the checks.
   Return 1 if it failed the version check.
   Return 2 if it failed the savefile feature check.
   Return -1 if it failed for some unknown reason.
 */
int
validate(int fd, const char *name)
{
    int rlen;
    struct savefile_info sfi;
    uint64_t compatible;
    boolean verbose = name ? TRUE : FALSE, reslt = FALSE;

    if (!(reslt = uptodate(fd, name)))
        return 1;

    rlen = (int)read(fd, (genericptr_t) &sfi, (readLenType)sizeof sfi);
    minit(); /* ZEROCOMP */
    if (rlen == 0) {
        if (verbose) {
            pline("File \"%s\" is empty during save file feature check?",
                  name);
            wait_synch();
        }
        return -1;
    }

    compatible = (sfi.sfi1 & sfcap.sfi1);

    if ((sfi.sfi1 & SFI1_ZEROCOMP) == SFI1_ZEROCOMP) {
        if ((compatible & SFI1_ZEROCOMP) != SFI1_ZEROCOMP) {
            if (verbose) {
                pline("File \"%s\" has incompatible ZEROCOMP compression.",
                      name);
                wait_synch();
            }
            return 2;
        } else if ((sfrestinfo.sfi1 & SFI1_ZEROCOMP) != SFI1_ZEROCOMP) {
            set_restpref("zerocomp");
        }
    }

    if ((sfi.sfi1 & SFI1_EXTERNALCOMP) == SFI1_EXTERNALCOMP) {
        if ((compatible & SFI1_EXTERNALCOMP) != SFI1_EXTERNALCOMP) {
            if (verbose) {
                pline("File \"%s\" lacks required internal compression.",
                      name);
                wait_synch();
            }
            return 2;
        } else if ((sfrestinfo.sfi1 & SFI1_EXTERNALCOMP)
                   != SFI1_EXTERNALCOMP) {
            set_restpref("externalcomp");
        }
    }

    /* RLECOMP check must be last, after ZEROCOMP or INTERNALCOMP adjustments
     */
    if ((sfi.sfi1 & SFI1_RLECOMP) == SFI1_RLECOMP) {
        if ((compatible & SFI1_RLECOMP) != SFI1_RLECOMP) {
            if (verbose) {
                pline("File \"%s\" has incompatible run-length compression.",
                      name);
                wait_synch();
            }
            return 2;
        } else if ((sfrestinfo.sfi1 & SFI1_RLECOMP) != SFI1_RLECOMP) {
            set_restpref("rlecomp");
        }
    }
    /* savefile does not have RLECOMP level location compression, so adjust */
    else
        set_restpref("!rlecomp");

    return 0;
}

void
reset_restpref(void)
{
#ifdef ZEROCOMP
    if (iflags.zerocomp)
        set_restpref("zerocomp");
    else
#endif
        set_restpref("externalcomp");
#ifdef RLECOMP
    if (iflags.rlecomp)
        set_restpref("rlecomp");
    else
#endif
        set_restpref("!rlecomp");
}

void
set_restpref(const char *suitename)
{
    if (!strcmpi(suitename, "externalcomp")) {
        restoreprocs.name = "externalcomp";
        restoreprocs.restore_mread = def_mread;
        restoreprocs.restore_minit = def_minit;
        sfrestinfo.sfi1 |= SFI1_EXTERNALCOMP;
        sfrestinfo.sfi1 &= ~SFI1_ZEROCOMP;
        def_minit();
    }
    if (!strcmpi(suitename, "!rlecomp")) {
        sfrestinfo.sfi1 &= ~SFI1_RLECOMP;
    }
#ifdef ZEROCOMP
    if (!strcmpi(suitename, "zerocomp")) {
        restoreprocs.name = "zerocomp";
        restoreprocs.restore_mread = zerocomp_mread;
        restoreprocs.restore_minit = zerocomp_minit;
        sfrestinfo.sfi1 |= SFI1_ZEROCOMP;
        sfrestinfo.sfi1 &= ~SFI1_EXTERNALCOMP;
        zerocomp_minit();
    }
#endif
#ifdef RLECOMP
    if (!strcmpi(suitename, "rlecomp")) {
        sfrestinfo.sfi1 |= SFI1_RLECOMP;
    }
#endif
}

#ifdef ZEROCOMP
#define RLESC '\0' /* Leading character for run of RLESC's */

#ifndef ZEROCOMP_BUFSIZ
#define ZEROCOMP_BUFSIZ BUFSZ
#endif
static NEARDATA unsigned char inbuf[ZEROCOMP_BUFSIZ];
static NEARDATA unsigned short inbufp = 0;
static NEARDATA unsigned short inbufsz = 0;
static NEARDATA short inrunlength = -1;
static NEARDATA int mreadfd;

static int
zerocomp_mgetc(void)
{
    if (inbufp >= inbufsz) {
        inbufsz = read(mreadfd, (genericptr_t) inbuf, sizeof inbuf);
        if (!inbufsz) {
            if (inbufp > sizeof inbuf)
                fatal_error("EOF on file #%d.\n", mreadfd);
            inbufp = 1 + sizeof inbuf; /* exactly one warning :-) */
            return -1;
        }
        inbufp = 0;
    }
    return inbuf[inbufp++];
}

static void
zerocomp_minit(void)
{
    inbufsz = 0;
    inbufp = 0;
    inrunlength = -1;
}

static void
zerocomp_mread(int fd, genericptr_t buf, size_t len)
{
    /*int readlen = 0;*/
    if (fd < 0)
        fatal_error("Restore error; mread attempting to read file %d.", fd);
    mreadfd = fd;
    while (len--) {
        if (inrunlength > 0) {
            inrunlength--;
            *(*((char **) &buf))++ = '\0';
        } else {
            short ch = zerocomp_mgetc();
            if (ch < 0) {
                restoreprocs.mread_flags = -1;
                return;
            }
            if ((*(*(char **) &buf)++ = (char) ch) == RLESC) {
                inrunlength = zerocomp_mgetc();
            }
        }
        /*readlen++;*/
    }
}
#endif /* ZEROCOMP */

static void
def_minit(void)
{
    return;
}

static void
def_mread(int fd, genericptr_t buf, size_t len)
{
    int rlen;

    rlen = (int)read(fd, buf, (readLenType) len);
    if ((readLenType) rlen != (readLenType) len) {
        if (restoreprocs.mread_flags == 1) { /* means "return anyway", no corruption */
            restoreprocs.mread_flags = -1;
            return;
        } else if (restoreprocs.mread_flags == 2) { /* means "return anyway", apparent corruption */
            restoreprocs.mread_flags = -2;
            return;
        } else {
            char errorbuf[BUFSZ];
            long long at = (long long) lseek(fd, (off_t) 0, SEEK_CUR);
            long long size = (long long) lseek(fd, (off_t) 0, SEEK_END);

            /* mread_flags -2: an earlier short read in this level record was tolerated */
            debugprint("def_mread: read %d of %zu at %lld (size %lld), restoring %d, ledger %d, flags %d",
                       rlen, len, at >= 0 ? at - (long long) max(rlen, 0) : -1LL, size,
                       (int) restoring, rest_ledger, restoreprocs.mread_flags);
            Sprintf(errorbuf, "Read %d instead of %zu bytes.", rlen, len);
            raw_print(errorbuf);
            if (restoring) 
            {
                (void) nhclose(fd);
                (void) delete_tmp_backup_savefile();
                if (ask_delete_invalid_savefile("corrupted", TRUE) == -2
                    && open_special_view && iflags.window_inited && !iflags.debug_fuzzer)
                {
                    struct special_view_info info = { 0 };

                    info.viewtype = SPECIAL_VIEW_MESSAGE;
                    info.title = "Save File Replaced";
                    info.text = "The save file has been replaced with an earlier save file or its backup. "
                                "Load the game again to continue from it.";
                    (void) open_special_view(info);
                }
                fatal_error("Error restoring old game: %s", errorbuf);
            }
            panic("Error reading level file: %s", errorbuf);
            return;
        }
    }
}

void
reset_restore(void)
{
    clear_id_mapping();
    freefruitchn(oldfruit), oldfruit = 0;
    omoves = 0;
    rest_ledger = 0;
    (void)memset((genericptr_t)rest_restored, 0, sizeof rest_restored);

#ifdef ZEROCOMP
    *inbuf = 0;
    inbufp = 0;
    inbufsz = 0;
    inrunlength = -1;
    mreadfd = 0;
#endif
}

/*restore.c*/
