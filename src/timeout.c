/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    timeout.c    $NHDT-Date: 1545182148 2018/12/19 01:15:48 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.89 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2018. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"
#include "lev.h" /* for checking save modes */

/* -------------------------------------------------------------------------
 */
 /*
  * Generic Timeout Functions.
  *
  * Interface:
  *
  * General:
  *  boolean start_timer(int64_t timeout,short kind,short func_index,
  *                      anything *arg)
  *      Start a timer of kind 'kind' that will expire at time
  *      monstermoves+'timeout'.  Call the function at 'func_index'
  *      in the timeout table using argument 'arg'.  Return TRUE if
  *      a timer was started.  This places the timer on a list ordered
  *      "sooner" to "later".  If an object, increment the object's
  *      timer count.
  *
  *  int64_t stop_timer(short func_index, anything *arg)
  *      Stop a timer specified by the (func_index, arg) pair.  This
  *      assumes that such a pair is unique.  Return the time the
  *      timer would have gone off.  If no timer is found, return 0.
  *      If an object, decrement the object's timer count.
  *
  *  int64_t peek_timer(short func_index, anything *arg)
  *      Return time specified timer will go off (0 if no such timer).
  *
  *  void run_timers(void)
  *      Call timers that have timed out.
  *
  * Save/Restore:
  *  void save_timers(int fd, int mode, int range)
  *      Save all timers of range 'range'.  Range is either global
  *      or local.  Global timers follow game play, local timers
  *      are saved with a level.  Object and monster timers are
  *      saved using their respective id's instead of pointers.
  *
  *  void restore_timers(int fd, int range, boolean ghostly, int64_t adjust)
  *      Restore timers of range 'range'.  If from a ghost pile,
  *      adjust the timeout by 'adjust'.  The object and monster
  *      ids are not restored until later.
  *
  *  void relink_timers(boolean ghostly)
  *      Relink all object and monster timers that had been saved
  *      using their object's or monster's id number.
  *
  * Object Specific:
  *  void obj_move_timers(struct obj *src, struct obj *dest)
  *      Reassign all timers from src to dest.
  *
  *  void obj_split_timers(struct obj *src, struct obj *dest)
  *      Duplicate all timers assigned to src and attach them to dest.
  *
  *  void obj_stop_timers(struct obj *obj)
  *      Stop all timers attached to obj.
  *
  *  boolean obj_has_timer(struct obj *object, short timer_type)
  *      Check whether object has a timer of type timer_type.
  */

static const char* kind_name(short);
static void print_queue(winid, timer_element*);
static void insert_timer(timer_element*);
static timer_element* remove_timer(timer_element**, short, ANY_P*);
static timer_element* remove_timer_type(timer_element**, short);
static void write_timer(int, timer_element*);
static boolean mon_is_local(struct monst*);
static boolean timer_is_local(timer_element*);
static boolean timer_attach_invalid(timer_element*, boolean);
static int maybe_write_timer(int, int, boolean);
static boolean timer_looks_corrupt(timer_element*);
static int count_obj_timers(struct obj*, short);
static void check_shared_object_ids(const char*);
static void check_object_timer_pairs(const char*);

static void stoned_dialogue(void);
static void vomiting_dialogue(void);
static void choke_dialogue(void);
static void levitation_dialogue(void);
static void slime_dialogue(void);
static void slimed_to_death(struct kinfo *);
static void slip_or_trip(void);
static void laugh_uncontrollably(void);
static void get_odd_idea(void);
static void see_lamp_flicker(struct obj *, const char *);
static void lantern_message(struct obj *);
static int cleanup_burn(ANY_P *, int64_t);
static int cleanup_sound(ANY_P*, int64_t);
static void sick_dialogue(void);
static void food_poisoned_dialogue(void);
static void mummy_rot_dialogue(void);

static boolean alternate_sick_text = FALSE;

static NEARDATA const char* const sick_texts[] = {
    "You are starting to feel badly feverish.",        /* 8 */
    "Your fever is rising very high.",    /* 7 */
    "You are feeling extremely feverish.",          /* 6 */
    "Your condition is starting to deteriorate badly.",       /* 5 */
    "You feel your condition is becoming critical.",      /* 4 */
    "You are feeling really deathly sick.", /* 3 */
    "You feel you are at death's door.",        /* 2 */
    "The sickness is fatal."            /* 1 */
};

static void
sick_dialogue(void)
{
    if (!is_living(youmonst.data))
        return;

    int64_t i = (Sick & TIMEOUT);

    if (i > 0L && i <= SIZE(sick_texts)) {
        char buf[BUFSZ];
        Strcpy(buf, sick_texts[SIZE(sick_texts) - i]);
        pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, buf);
    }
    else if (has_head(youmonst.data) && !rn2(3))
    {
        if(!rn2(2))
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "cough%s.", (alternate_sick_text ? " roughly" : ""));
        else
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "have a %sbout of coughing.", (alternate_sick_text ? "severe " : "terrible "));

        alternate_sick_text = !alternate_sick_text;
        if (multi > 0)
            nomul(0);
    }

    boolean updategui = FALSE;
    if (i <= 8)
    {
        set_itimeout(&HConfusion, max((HConfusion & TIMEOUT), i + 1));
        updategui = TRUE;
    }

    if (i <= 4)
    {
        set_itimeout(&HStun, max((HStun & TIMEOUT), i + 1));
        updategui = TRUE;
    }

    if (updategui)
    {
        refresh_u_tile_gui_info(TRUE);
        context.botl = context.botlx = 1;
    }

}


static NEARDATA const char* const food_poisoned_texts[] = {
    "You are feeling very feverish.",        /* 8 */
    "Your stomach is hurting terribly.",    /* 7 */
    "You are feeling extremely feverish.",          /* 6 */
    "You are experiencing massive stomach pains.",       /* 5 */
    "You feel your condition is becoming critical.",      /* 4 */
    "You are feeling really deathly sick.", /* 3 */
    "You feel you are at death's door.",        /* 2 */
    "The food poisoning is fatal."            /* 1 */
};

static void
food_poisoned_dialogue(void)
{
    if (!is_living(youmonst.data))
        return;

    int64_t i = (FoodPoisoned & TIMEOUT);

    if (i > 0L && i <= SIZE(food_poisoned_texts)) {
        char buf[BUFSZ];

        Strcpy(buf, food_poisoned_texts[SIZE(food_poisoned_texts) - i]);
        pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, buf);
    }
    else if (!rn2(3))
    {
        if (!rn2(2))
            Your_ex(ATR_NONE, CLR_MSG_NEGATIVE, "stomach hurts%s.", (alternate_sick_text ? " badly" : ""));
        else
            You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "experience a %sbout of stomach cramps.", (alternate_sick_text ? "severe " : "terrible "));

        alternate_sick_text = !alternate_sick_text;

        if (multi > 0)
            nomul(0);
    }

    boolean updategui = FALSE;
    if (i <= 8)
    {
        set_itimeout(&HConfusion, max((HConfusion & TIMEOUT), i + 1));
        updategui = TRUE;
    }

    if (i <= 4)
    {
        set_itimeout(&HStun, max((HStun & TIMEOUT), i + 1));
        updategui = TRUE;
    }

    if (updategui)
    {
        refresh_u_tile_gui_info(TRUE);
        context.botl = context.botlx = 1;
    }
}


static void
mummy_rot_dialogue(void)
{
    if (!is_living(youmonst.data) || Sick_resistance)
        return;

    int i = context.mummyrot_advancement;

    if (i < 20)
    {
        switch (i % 10)
        {
        case 0:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s patches of skin are appearing on your %s!", i >= 10 ? "More black" : "Black", body_part(FACE));
            break;
        case 1:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s is turning black!", i >= 10 ? "Another one" : "One", makeplural(body_part(FINGERTIP)));
            break;
        case 2:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s is turning black!", i >= 10 ? "Another one" : "One", makeplural(body_part(TOE)));
            break;
        case 3:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s patches of your skin are turning black!", i >= 10 ? "Huge" : "Large");
            break;
        case 4:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s is turning black!", i >= 10 ? "Another one" : "One", makeplural(body_part(FINGER)));
            break;
        case 5:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s falls off!", i >= 10 ? "Large patches of your hair" : "One of your teeth");
            break;
        case 6:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Your %s are turning %sblack!", makeplural(body_part(HAND)), i >= 10 ? "pitch " : "");
            break;
        case 7:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s feels loose!", i >= 10 ? "Another one" : "One", makeplural(body_part(FINGER)));
            break;
        case 8:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Your %s are turning %sblack!", makeplural(body_part(FOOT)), i >= 10 ? "pitch " : "");
            break;
        case 9:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s feels loose!", i >= 10 ? "Another one" : "One", makeplural(body_part(TOE)));
            break;
        default:
            break;
        }
    }
    else
    {
        int sel_index = i - 20;
        if (sel_index >= 4 * 6)
            sel_index = !rn2(2) ? 0 : 3;

        switch (sel_index % 6)
        {
        case 0:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s falls off!", sel_index >= 30 ? "Further parts" : "A part", body_part(FACE));
            break;
        case 1:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s falls off!", sel_index >= 30 ? "Another one" : "One", makeplural(body_part(FINGER)));
            break;
        case 2:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s falls off!", sel_index >= 30 ? "Another one" : "One", makeplural(body_part(TOE)));
            break;
        case 3:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s of your %s falls off!", sel_index >= 30 ? "Further parts" : "A part", body_part(NOSE));
            break;
        case 4:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Further patches of your hair falls off!");
            break;
        case 5:
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Another one of your teeth falls off!");
            break;
        default:
            break;
        }
    }

    if(context.mummyrot_advancement < 50)
        context.mummyrot_advancement++;

    nomul(0);
}


/* He is being petrified - dialogue by inmet!tower */
static NEARDATA const char *const stoned_texts[] = {
    "You are slowing down.",            /* 5 */
    "Your limbs are stiffening.",       /* 4 */
    "Your limbs have turned to stone.", /* 3 */
    "You have turned to stone.",        /* 2 */
    "You are a statue."                 /* 1 */
};

static void
stoned_dialogue(void)
{
    int64_t i = (Stoned & TIMEOUT);

    if (i > 0L && i <= SIZE(stoned_texts)) {
        char buf[BUFSZ];

        Strcpy(buf, stoned_texts[SIZE(stoned_texts) - i]);
        if (nolimbs(youmonst.data) && strstri(buf, "limbs"))
            (void) strsubst(buf, "limbs", "extremities");
        pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, buf);
    }
    switch ((int) i) {
    case 5: /* slowing down */
        HFast = 0L;
        if (multi > 0)
            nomul(0);
        break;
    case 4: /* limbs stiffening */
        /* just one move left to save oneself so quit fiddling around;
           don't stop attempt to eat tin--might be lizard or acidic */
        if (!Popeye(STONED))
            stop_occupation();
        if (multi > 0)
            nomul(0);
        break;
    case 3: /* limbs turned to stone */
        stop_occupation();
        nomul(-3); /* can't move anymore */
        multi_reason = "getting stoned";
        nomovemsg = You_can_move_again; /* not unconscious */
        nomovemsg_attr = ATR_NONE;
        nomovemsg_color = CLR_MSG_SUCCESS;
        /* "your limbs have turned to stone" so terminate wounded legs */
        if (Wounded_legs && !u.usteed)
            heal_legs(2);
        break;
    case 2: /* turned to stone */
        if ((HDeaf & TIMEOUT) > 0L && (HDeaf & TIMEOUT) < 5L)
        {
            set_itimeout(&HDeaf, 5L); /* avoid Hear_again at tail end */
            play_environment_ambient_sounds();
        }
        /* if also vomiting or turning into slime, stop those (no messages) */
        if (Vomiting)
            make_vomiting(0L, FALSE);
        if (Slimed)
            make_slimed(0L, (char *) 0, 0, (char*)0, 0);
        break;
    default:
        break;
    }
    exercise(A_DEX, FALSE);
}

/* hero is getting sicker and sicker prior to vomiting */
static NEARDATA const char *const vomiting_texts[] = {
    "are feeling mildly nauseated.", /* 14 */
    "feel slightly confused.",       /* 11 */
    "can't seem to think straight.", /* 8 */
    "feel incredibly sick.",         /* 5 */
    "are about to vomit."            /* 2 */
};

static void
vomiting_dialogue(void)
{
    const char *txt = 0;
    int64_t v = (Vomiting & TIMEOUT);

    /* note: nhtimeout() hasn't decremented timed properties for the
       current turn yet, so we use Vomiting-1 here */
    switch ((int) (v - 1L)) {
    case 14:
        txt = vomiting_texts[0];
        break;
    case 11:
        txt = vomiting_texts[1];
        break;
    case 6:
        make_stunned(itimeout_incr(HStun, d(2, 4)), FALSE);
        if (!Popeye(VOMITING))
            stop_occupation();
    /*FALLTHRU*/
    case 9:
        make_confused(itimeout_incr(HConfusion, d(2, 4)), FALSE);
        if (multi > 0)
            nomul(0);
        break;
    case 8:
        txt = vomiting_texts[2];
        break;
    case 5:
        txt = vomiting_texts[3];
        break;
    case 2:
        txt = vomiting_texts[4];
        if (cantvomit(youmonst.data))
            txt = "gag uncontrollably.";
        else if (Hallucination)
            /* "hurl" is short for "hurl chunks" which is slang for
               relatively violent vomiting... */
            txt = "are about to hurl!";
        break;
    case 0:
        stop_occupation();
        if (!cantvomit(youmonst.data)) {
            morehungry(20);
            /* case 2 used to be "You suddenly vomit!" but it wasn't sudden
               since you've just been through the earlier messages of the
               countdown, and it was still possible to move around between
               that message and "You can move again." (from vomit()'s
               nomul(-2)) with no intervening message; give one here to
               have more specific point at which hero became unable to move
               [vomit() issues its own message for the cantvomit() case
               and for the FAINTING-or-worse case where stomach is empty] */
            if (u.uhs < FAINTING)
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "%s!", !Hallucination ? "vomit" : "hurl chunks");
        }
        vomit();
        break;
    default:
        break;
    }
    if (txt)
        You_ex1(ATR_NONE, CLR_MSG_NEGATIVE, txt);
    exercise(A_CON, FALSE);
}

static NEARDATA const char *const choke_texts[] = {
    "You find it hard to breathe.",
    "You're gasping for air.",
    "You can no longer breathe.",
    "You're turning %s.",
    "You suffocate."
};

static NEARDATA const char *const choke_texts2[] = {
    "Your %s is becoming constricted.",
    "Your blood is having trouble reaching your brain.",
    "The pressure on your %s increases.",
    "Your consciousness is fading.",
    "You suffocate."
};

static void
choke_dialogue(void)
{
    int64_t i = (Strangled & TIMEOUT);

    if (i > 0 && i <= SIZE(choke_texts)) {
        if (Breathless || !rn2(50))
            pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, choke_texts2[SIZE(choke_texts2) - i], body_part(NECK));
        else {
            const char *str = choke_texts[SIZE(choke_texts) - i];

            if (index(str, '%'))
                pline_multi_ex(ATR_NONE, CLR_MSG_NEGATIVE, no_multiattrs, multicolor_buffer, str, hcolor_multi_buf0(NH_BLUE));
            else
                pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, str);
        }
    }
    exercise(A_STR, FALSE);
}

static NEARDATA const char *const levi_texts[] = {
    "You float slightly lower.",
    "You wobble unsteadily %s the %s."
};

static void
levitation_dialogue(void)
{
    /* the longer timed part ends the levitation */
    int64_t lev_timeout = max(HLevitation & TIMEOUT, HLevitation_from_spell & TIMEOUT);
    /* -1 because the last message comes via float_down() */
    int64_t i = ((lev_timeout - 1L) / 2L);

    if (ELevitation || ELevitation_from_spell || (HLevitation_from_spell & ~TIMEOUT))
        return;

    if (!ACCESSIBLE(levl[u.ux][u.uy].typ)
        && !is_pool_or_lava(u.ux,u.uy))
        return;

    if ((lev_timeout % 2L) && i > 0L && i <= SIZE(levi_texts)) {
        const char *s = levi_texts[SIZE(levi_texts) - i];

        if (index(s, '%')) {
            boolean danger = (is_pool_or_lava(u.ux, u.uy)
                              && !Is_waterlevel(&u.uz));

            pline(s, danger ? "over" : "in",
                  danger ? surface(u.ux, u.uy) : "air");
        } else
            pline1(s);
    }
}

static NEARDATA const char *const slime_texts[] = {
    "You are turning a little %s.",   /* 5 */
    "Your limbs are getting oozy.",   /* 4 */
    "Your skin begins to peel away.", /* 3 */
    "You are turning into %s.",       /* 2 */
    "You have become %s."             /* 1 */
};

static void
slime_dialogue(void)
{
    int64_t i = (Slimed & TIMEOUT) / 2L;

    if (i == 1L) {
        /* display as green slime during "You have become green slime."
           but don't worry about not being able to see self; if already
           mimicking something else at the time, implicitly be revealed */
        youmonst.m_ap_type = M_AP_MONSTER;
        youmonst.mappearance = PM_GREEN_SLIME;
    }
    if (((Slimed & TIMEOUT) % 2L) && i >= 0L && i < SIZE(slime_texts)) {
        char buf[BUFSZ];

        Strcpy(buf, slime_texts[SIZE(slime_texts) - i - 1L]);
        if (nolimbs(youmonst.data) && strstri(buf, "limbs"))
            (void) strsubst(buf, "limbs", "extremities");

        if (index(buf, '%')) {
            if (i == 4L) {  /* "you are turning green" */
                if (!Blind) /* [what if you're already green?] */
                    pline_multi_ex(ATR_NONE, CLR_MSG_NEGATIVE, no_multiattrs, multicolor_buffer, buf, hcolor_multi_buf0(NH_GREEN));
            } else
                pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, buf,
                      an(Hallucination ? rndmonnam(NULL) : "green slime"));
        } else
            pline_ex1(ATR_NONE, CLR_MSG_NEGATIVE, buf);
    }

    switch (i) {
    case 3L:  /* limbs becoming oozy */
        HFast = 0L; /* lose intrinsic speed */
        if (!Popeye(SLIMED))
            stop_occupation();
        if (multi > 0)
            nomul(0);
        break;
    case 2L: /* skin begins to peel */
        if ((HDeaf & TIMEOUT) > 0L && (HDeaf & TIMEOUT) < 5L)
        {
            set_itimeout(&HDeaf, 5L); /* avoid Hear_again at tail end */
            play_environment_ambient_sounds();
        }
        break;
    case 1L: /* turning into slime */
        /* if also turning to stone, stop doing that (no message) */
        if (Stoned)
            make_stoned(0L, (char *) 0, KILLED_BY_AN, (char *) 0, 0);
        break;
    }
    exercise(A_DEX, FALSE);
}

void
burn_away_slime(void)
{
    if (Slimed) {
        make_slimed(0L, "The slime that covers you is burned away!", 0, (char*)0, 0);
    }
}

/* countdown timer for turning into green slime has run out; kill our hero */
static void
slimed_to_death(struct kinfo *kptr)
{
    uchar save_mvflags;

    /* redundant: polymon() cures sliming when polying into green slime */
    if (Upolyd && youmonst.data == &mons[PM_GREEN_SLIME]) {
        dealloc_killer(kptr);
        return;
    }
    /* more sure killer reason is set up */
    if (kptr && kptr->name[0]) {
        killer.format = kptr->format;
        Strcpy(killer.name, kptr->name);
        killer.hint_idx = kptr->hint_idx;
    } else {
        killer.format = NO_KILLER_PREFIX;
        Strcpy(killer.name, "turned into green slime");
        killer.hint_idx = HINT_KILLED_SLIMED;
    }
    dealloc_killer(kptr);

    /*
     * Polymorph into a green slime, which might destroy some worn armor
     * (potentially affecting bones) and dismount from steed.
     * Can't be Unchanging; wouldn't have turned into slime if we were.
     * Despite lack of Unchanging, neither done() nor savelife() calls
     * rehumanize() if hero dies while polymorphed.
     * polymon() undoes the slime countdown's mimick-green-slime hack
     * but does not perform polyself()'s light source bookkeeping.
     * No longer need to manually increment uconduct.polyselfs to reflect
     * [formerly implicit] change of form; polymon() takes care of that.
     * Temporarily ungenocide if necessary.
     */
    debugprint("slimed_to_death");
    if (emitted_light_range(youmonst.data))
        del_light_source(LS_MONSTER, monst_to_any(&youmonst));
    if (mon_ambient_sound(youmonst.data))
        del_sound_source(SOUNDSOURCE_MONSTER, monst_to_any(&youmonst));
    save_mvflags = mvitals[PM_GREEN_SLIME].mvflags;
    mvitals[PM_GREEN_SLIME].mvflags = save_mvflags & ~MV_GENOCIDED;
    (void) polymon(PM_GREEN_SLIME);
    mvitals[PM_GREEN_SLIME].mvflags = save_mvflags;
    done(TURNED_SLIME);

    /* life-saved; even so, hero still has turned into green slime;
       player may have genocided green slimes after being infected */
    if ((mvitals[PM_GREEN_SLIME].mvflags & MV_GENOCIDED) != 0) {
        killer.format = KILLED_BY;
        Strcpy(killer.name, "slimicide");
        /* immediately follows "OK, so you don't die." */
        pline_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Yes, you do.  Green slime has been genocided...");
        done(GENOCIDED);
        /* could be life-saved again (only in explore or wizard mode)
           but green slimes are gone; just stay in current form */
    }
    return;
}

/* Intrinsic Passwall is temporary when your god is trying to fix
   all troubles and then TROUBLE_STUCK_IN_WALL calls _telesafe_teleds() but
   it can't find anywhere to place you.  If that happens you get a small
   value for (HPasses_walls & TIMEOUT) to move somewhere yourself.
   Message given is "you feel much slimmer" as a joke hint that you can
   move between things which are closely packed--like the substance of
   solid rock! */
static NEARDATA const char *const phaze_texts[] = {
    "You start to feel bloated.",
    "You are feeling rather flabby.",
};

static void
phaze_dialogue(void)
{
    /* the longer timed part ends the passwall */
    int64_t phaze_timeout = max(HPasses_walls & TIMEOUT, HPasses_walls_from_spell & TIMEOUT);
    int64_t i = (phaze_timeout / 2L);

    if (EPasses_walls || (HPasses_walls & ~TIMEOUT)
        || EPasses_walls_from_spell || (HPasses_walls_from_spell & ~TIMEOUT))
        return;

    if ((phaze_timeout % 2L) && i > 0L && i <= SIZE(phaze_texts))
        pline1(phaze_texts[SIZE(phaze_texts) - i]);
}

void
nh_timeout(void)
{
    struct prop *upp;
    struct kinfo *kptr;
    int sleeptime;
    int m_idx;
    
    /* Conditions */
    boolean was_flying = !!Flying;
    boolean was_levitating = !!Levitating;
    boolean had_hallucination = !!Hallucination;
    boolean was_blind = !!Blind;
    boolean was_deaf = !!Deaf;
    boolean was_stunned = !!Stunned;
    boolean was_confused = !!Confusion;
    boolean was_terminally_ill = !!Sick;
    boolean was_food_poisoned = !!FoodPoisoned;
    boolean was_stoned = !!Stoned;
    boolean was_strangled = (Strangled && !Breathless);
    boolean was_suffocating = (Airless_environment && !Survives_without_air);
    boolean was_vomiting = !!Vomiting;
    boolean was_slimed = !!Slimed;
    boolean had_mummyrot = !!MummyRot;
    boolean was_silenced = !!Silenced;
    boolean was_cancelled = !!Cancelled;
    boolean was_paralyzed = !!Paralyzed;
    boolean was_sleeping = !!Sleeping;
    boolean was_fearful = !!Fearful;
    int old_weight_cap = near_capacity();
    /* Hunger status cannot change here */
    struct monst* old_ustuck = u.ustuck;
    struct monst* old_usteed = u.usteed;
    int old_ulycn = u.ulycn;
    int old_move = get_u_move_speed(TRUE);
    int oldstr = ACURR(A_STR);
    int olddex = ACURR(A_DEX);
    int oldcon = ACURR(A_CON);
    int oldint = ACURR(A_INT);
    int oldwis = ACURR(A_WIS);
    int oldcha = ACURR(A_CHA);
    
    
    int baseluck = (flags.moonphase == FULL_MOON) ? 1 : 0;

    if (flags.friday13)
        baseluck -= 1;

    if (is_qstatus_killed_leader()) {
        if (is_qstatus_leader_is_dead()) {
            baseluck -= 4;
        } else {
            baseluck -= 2;
        }
    }

    if (u.uluck != baseluck
        && moves % ((is_uhave_amulet() || u.ugangr) ? 300 : 600) == 0) {
        /* Cursed luckstones stop bad luck from timing out; blessed luckstones
         * stop good luck from timing out; normal luckstones stop both;
         * neither is stopped if you don't have a luckstone.
         * Luck is based at 0 usually, +1 if a full moon and -1 on Friday 13th
         */
        //int time_luck = stone_luck(FALSE);
        //boolean nostone = !carrying(LUCKSTONE) && !stone_luck(TRUE);

        if (u.uluck > baseluck  && !u.luck_does_not_timeout)//(u.uluck > baseluck && (nostone || time_luck < 0))
            u.uluck--;
        else if (u.uluck < baseluck && !u.unluck_does_not_timeout) //(u.uluck < baseluck && (nostone || time_luck > 0))
            u.uluck++;
    }
    if (u.uinvulnerable)
        return; /* things past this point could kill you */
    if (Slimed && (Slime_resistance || Unchanging || slimeproof(youmonst.data)))
    {
        if (Slime_resistance || flaming(youmonst.data))
            burn_away_slime();
        else
            make_slimed(0L, "The slime disappears!", 0, (char *) 0, 0);
    }
    if (Stoned)
        stoned_dialogue();
    if (Slimed)
        slime_dialogue();
    if (Vomiting)
        vomiting_dialogue();
    if (Strangled && !Breathless)
        choke_dialogue();
    if (Sick)
        sick_dialogue();
    if (FoodPoisoned)
        food_poisoned_dialogue();
    if ((HLevitation & TIMEOUT) || (HLevitation_from_spell & TIMEOUT))
        levitation_dialogue();
    if ((HPasses_walls & TIMEOUT) || (HPasses_walls_from_spell & TIMEOUT))
        phaze_dialogue();
    if (u.mtimedone && !--u.mtimedone) {
        if (Unchanging)
            u.mtimedone = rnd(100 * (int)youmonst.data->mlevel + 1);
        else if (is_were(youmonst.data))
            you_unwere(FALSE); /* if polycontrl, asks whether to rehumanize */
        else
            rehumanize();
    }
    if (u.ucreamed)
        u.ucreamed--;

    if (u.ugallop) {
        if (--u.ugallop == 0L && u.usteed)
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s stops galloping.", Monnam(u.usteed));
    }

    //Reduce spell cooldown timers
    int sp_no;
    for (sp_no = 0; sp_no < MAXSPELL; ++sp_no)
        if (spl_book[sp_no].sp_id == NO_SPELL)
            break;
        else if (spl_book[sp_no].sp_cooldownleft > 0)
            spl_book[sp_no].sp_cooldownleft--;


    //Reduce item cooldown timers
    struct monst* mon, * mmtmp[3];
    int i;

    /* first go through various obj lists directly */
    reduce_item_cooldown(invent);
    reduce_item_cooldown(fobj);
    reduce_item_cooldown(level.buriedobjlist);
    reduce_item_cooldown(migrating_objs);
    reduce_item_cooldown(magic_objs);

    /* second go through monster inventories */
    mmtmp[0] = fmon;
    mmtmp[1] = migrating_mons;
    mmtmp[2] = mydogs; /* for use during level changes */
    for (i = 0; i < 3; i++)
        for (mon = mmtmp[i]; mon; mon = mon->nmon)
            reduce_item_cooldown(mon->minvent);

    /* records which pausable spell effects are running before the timers count down */
    note_spell_effect_states();

    for (upp = u.uprops; upp < u.uprops + SIZE(u.uprops); upp++)
    {
        int propnum = (int)(upp - u.uprops);
        int extratime = 0;
        if ((upp->intrinsic & TIMEOUT) && !(--upp->intrinsic & TIMEOUT))
        {
            kptr = find_delayed_killer(propnum);
            switch (propnum) {
            case STONED:
                if (kptr && kptr->name[0]) {
                    killer.format = kptr->format;
                    Strcpy(killer.name, kptr->name);
                    killer.hint_idx = kptr->hint_idx;
                }
                else {
                    killer.format = NO_KILLER_PREFIX;
                    Strcpy(killer.name, "killed by petrification");
                    killer.hint_idx = HINT_KILLED_PETRIFICATION;
                }
                if (kptr)
                    dealloc_killer(kptr);
                /* (unlike sliming, you aren't changing form here) */
                play_sfx_sound(SFX_PETRIFY);
                done(STONING);
                break;
            case SLIMED:
                /* involuntarily break "never changed form" conduct */
                issue_achievement(GUI_ACHIEVEMENT_POLYMORPHED_FORM);
                if (!u.uconduct.polyselfs++)
                    livelog_printf(LL_CONDUCT, "%s",
                        "changed form for the first time by turning to slime");
                slimed_to_death(kptr); /* done(TURNED_SLIME) */
                break;
            case VOMITING:
                make_vomiting(0L, TRUE);
                break;
            case SICK:
            case FOOD_POISONED:
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die from your illness.");

                if (kptr && kptr->name[0])
                {
                    killer.format = kptr->format;
                    Strcpy(killer.name, kptr->name);
                    killer.hint_idx = kptr->hint_idx;
                }
                else
                {
                    killer.format = KILLED_BY_AN;
                    killer.name[0] = 0; /* take the default */
                    killer.hint_idx = 0;
                }
    
                if(kptr)
                    dealloc_killer(kptr);

                if ((m_idx = name_to_mon(killer.name)) >= LOW_PM)
                {
                    if (is_mname_proper_name(&mons[m_idx]))
                    {
                        killer.format = KILLED_BY;
                    }
                    else if (mons[m_idx].geno & G_UNIQ)
                    {
                        Strcpy(killer.name, the(killer.name));
                        killer.format = KILLED_BY;
                    }
                }
                done(ILLNESS);
                break;
            case MUMMY_ROT:
                if (MummyRot)
                    mummy_rot_dialogue();

                if (ABASE(A_CON) <= ATTRMIN(A_CON) + 2)
                    You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "desiccated.");
                else
                    You_feel_ex(ATR_NONE, CLR_MSG_NEGATIVE, "gangrenous.");

                if (ABASE(A_CHA) > ATTRMIN(A_CHA))
                {
                    adjattrib(A_CHA, -1, TRUE);
                }
                if (ABASE(A_CON) > ATTRMIN(A_CON))
                {
                    adjattrib(A_CON, -1, TRUE);
                }
                else
                {
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "die from your illness.");
                
                    if (kptr && kptr->name[0]) 
                    {
                        killer.format = kptr->format;
                        Strcpy(killer.name, kptr->name);
                        killer.hint_idx = kptr->hint_idx;
                    }
                    else 
                    {
                        killer.format = KILLED_BY_AN;
                        killer.name[0] = 0; /* take the default */
                        killer.hint_idx = 0;
                    }

                    if (kptr)
                        dealloc_killer(kptr);

                    if ((m_idx = name_to_mon(killer.name)) >= LOW_PM) 
                    {
                        if (is_mname_proper_name(&mons[m_idx])) 
                        {
                            killer.format = KILLED_BY;
                        }
                        else if (mons[m_idx].geno & G_UNIQ) 
                        {
                            Strcpy(killer.name, the(killer.name));
                            killer.format = KILLED_BY;
                        }
                    }
                    done(ROTTED);
                    /* Life saved */
                    make_mummy_rotted(0L, (char*)0, FALSE, 0);
                }

                break;
            case SLEEPY:
                if (unconscious() || Sleep_resistance) {
                    //incr_itimeout(&HSleepy, rnd(100));
                }
                else if (Sleepy) {
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "fall asleep.");
                    sleeptime = rnd(20);
                    fall_asleep(-sleeptime, TRUE);
                    extratime = sleeptime;
                    //incr_itimeout(&HSleepy, sleeptime + rnd(100));
                }
                break;
            case STRANGLED:
                killer.format = KILLED_BY_AN;
                if (Breathless)
                {
                    // Nothing
                }
                else if (uamul && uamul->otyp == AMULET_OF_STRANGULATION)
                {
                    Strcpy(killer.name, "amulet of strangulation");
                    killer.hint_idx = HINT_KILLED_ITEM_STRANGULATION;
                    done(STRANGULATION);
                }
                else if (u.ustuck && (is_constrictor(u.ustuck->data) || hug_throttles(u.ustuck->data)))
                {
                    killer.hint_idx = HINT_KILLED_MONSTER_STRANGULATION;
                    done_in_by(u.ustuck, STRANGULATION);
                }
                /* must be declining to die in explore|wizard mode;
                   treat like being cured of strangulation by prayer */
                if (uamul && uamul->otyp == AMULET_OF_STRANGULATION) {
                    play_sfx_sound(SFX_ITEM_VANISHES);
                    Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "amulet vanishes!");
                    debugprint("nh_timeout: %d", uamul->otyp);
                    useup(uamul);
                }
                break;
            case AIRLESS_ENVIRONMENT:
            {
                boolean drowned_by_monster = u.ustuck && is_pool(u.ustuck->mx, u.ustuck->my) && !Swimming && !Amphibious;
                if (Survives_without_air)
                {
                    //Nothing
                }
                else
                {
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, Underwater || drowned_by_monster ? "drown." : "suffocate.");
                    if (drowned_by_monster)
                    {
                        killer.hint_idx = HINT_KILLED_DROWNED_BY_MONSTER;
                        done_in_by(u.ustuck, DROWNED);
                    }
                    else
                    {
                        killer.format = KILLED_BY;
                        boolean isdrowning = (Underwater || is_pool(u.ux, u.uy));

                        if (isdrowning)
                        {
                            killer.hint_idx = HINT_KILLED_DROWNED;
                            killer.format = KILLED_BY_AN;
                            Sprintf(killer.name, "%s", is_pool(u.ux, u.uy) ? (levl[u.ux][u.uy].typ == MOAT ? "moat" : "pool of water") : "body of water");
                        }
                        else
                        {
                            killer.hint_idx = u.uburied ? HINT_KILLED_SUFFOCATION_BY_BEING_BURIED : HINT_KILLED_SUFFOCATION;
                            Sprintf(killer.name, "%s", u.uburied ? "being buried alive" : "");
                        }

                        done(isdrowning ? DROWNING : SUFFOCATION);
                    }
                }
                break;
            }
            case FUMBLING:
                /* call this only when a move took place.  */
                /* otherwise handle fumbling msgs locally. */
                if (u.umoved && !Levitating) {
                    slip_or_trip();
                    nomul(-2);
                    multi_reason = "fumbling";
                    nomovemsg = "";
                    nomovemsg_attr = ATR_NONE;
                    nomovemsg_color = NO_COLOR;
                    /* The more you are carrying the more likely you
                     * are to make noise when you fumble.  Adjustments
                     * to this number must be thoroughly play tested.
                     */
                    if ((inv_weight() > -500)) {
                        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "make a lot of noise!");
                        wake_nearby();
                    }
                }
                /* from outside means slippery ice; don't reset
                   counter if that's the only fumble reason */
                HFumbling &= ~FROM_ACQUIRED;
                //if (Fumbling)
                //    incr_itimeout(&HFumbling, rnd(20));
                break;
            case LAUGHING:
                laugh_uncontrollably();
                nomul(-1);
                multi_reason = "laughing";
                wake_nearby();
                //if (Laughing)
                //    incr_itimeout(&HLaughing, rnd(20));
                break;
            case ODD_IDEAS:
                get_odd_idea();
                nomul(0);
                multi_reason = "getting visionary ideas";
                //if (OddIdeas)
                //    incr_itimeout(&HOddIdeas, 150 + rnd(100));
                break;
            case CONFUSION:
                /* So make_confused works properly */
                set_itimeout(&HConfusion, 1L);
                make_confused(0L, TRUE);
                if (!Confusion)
                    stop_occupation();
                break;
            case STUNNED:
                set_itimeout(&HStun, 1L);
                make_stunned(0L, TRUE);
                if (!Stunned)
                    stop_occupation();
                break;
            case BLINDED:
                set_itimeout(&Blinded, 1L);
                make_blinded(0L, TRUE);
                if (!Blind)
                    stop_occupation();
                break;
            case DEAF:
                set_itimeout(&HDeaf, 1L);
                make_deaf(0L, TRUE);
                context.botl = context.botlx = TRUE;
                if (!Deaf)
                    stop_occupation();
                break;
            case WOUNDED_LEGS:
                heal_legs(0);
                stop_occupation();
                break;
            case HALLUC:
                set_itimeout(&HHallucination, 1L);
                (void)make_hallucinated(0L, TRUE, 0L);
                if (!Hallucination)
                    stop_occupation();
                break;
            default:
                property_expiry_message(propnum, was_flying);
            }
            newsym(u.ux, u.uy);
        }
        else if ((upp->intrinsic & TIMEOUT) && ((upp->intrinsic & TIMEOUT) == 3) && !(upp->intrinsic & ~TIMEOUT) && !(upp->extrinsic))
        {
            /* Early warning */
            switch (propnum) {
            case FAST:
                if (!Lightning_fast && !Super_fast && !Ultra_fast && !Very_fast)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less quick than before.");
                break;
            case VERY_FAST:
                if (!Lightning_fast && !Super_fast && !Ultra_fast)
                {
                    You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel%s less quick than before.",
                        Fast ? " a bit" : "");
                    nomul(0);
                }
                break;
            case ULTRA_FAST:
                if (!Lightning_fast && !Super_fast)
                {
                    You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel%s less quick than before.",
                        Very_fast || Fast ? " a bit" : "");
                    nomul(0);
                }
                break;
            case SUPER_FAST:
                if (!Lightning_fast)
                {
                    You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel%s less quick than before.",
                        Ultra_fast || Very_fast || Fast ? " a bit" : "");
                    nomul(0);
                }
                break;
            case LIGHTNING_FAST:
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel%s less quick than before.",
                    Super_fast || Ultra_fast || Very_fast || Fast ? " a bit" : "");
                nomul(0);
                break;
            case SLOWED:
                You_feel_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to speed up.");
                break;
            case HEROISM:
                if (!Super_heroism && !Heroism)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less heroic than before.");
                break;
            case SUPER_HEROISM:
                if (!Super_heroism)
                {
                    You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel%s less heroic than before.",
                        Heroism ? " a bit" : "");
                    nomul(0);
                }
                break;
            case RAPID_REGENERATION:
                if (!Divine_regeneration && !Rapidest_regeneration && !Rapider_regeneration)
                {
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to heal %sless rapidly than before.",
                        Regeneration ? "" : "much ");
                    nomul(0);
                }
                break;
            case RAPIDER_REGENERATION:
                if (!Divine_regeneration && !Rapidest_regeneration)
                {
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to heal %sless rapidly than before.",
                        Rapid_regeneration || Regeneration ? "" : "much ");
                    nomul(0);
                }
                break;
            case RAPIDEST_REGENERATION:
                if (!Divine_regeneration)
                {
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to heal %sless rapidly than before.",
                        Rapider_regeneration || Rapid_regeneration || Regeneration ? "" : "much ");
                    nomul(0);
                }
                break;
            case DIVINE_REGENERATION:
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to heal %sless rapidly than before.",
                    Rapidest_regeneration || Rapider_regeneration || Rapid_regeneration || Regeneration ? "" : "much ");
                nomul(0);
                break;
            case RAPID_ENERGY_REGENERATION:
                if (!Rapidest_energy_regeneration && !Rapider_energy_regeneration)
                {
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to gain mana %sless rapidly than before.",
                        Energy_regeneration ? "" : "much ");
                    nomul(0);
                }
                break;
            case RAPIDER_ENERGY_REGENERATION:
                if (!Rapidest_energy_regeneration)
                {
                    You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to gain mana %sless rapidly than before.",
                        Rapid_energy_regeneration || Energy_regeneration ? "" : "much ");
                    nomul(0);
                }
                break;
            case RAPIDEST_ENERGY_REGENERATION:
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to gain mana %sless rapidly than before.",
                    Rapider_energy_regeneration || Rapid_energy_regeneration || Energy_regeneration ? "" : "much ");
                nomul(0);
                break;
            case WOUNDING_RESISTANCE:
                You_feel_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "you are starting to feel more vulnerable to wounding.");
                break;
            case CRAZED:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more sane than before.");
                break;
            case SILENCED:
                You_feel_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "your is starting to return.");
                break;
            case INVISIBILITY:
                /* a longer or lasting spell part warns, or keeps the hero invisible, instead;
                   the spell part is counted down later in this pass, so 4 means it ends with this one */
                if ((HInvisibility_from_spell & TIMEOUT) <= 4 && !EInvisibility_from_spell
                    && !(HInvisibility_from_spell & ~TIMEOUT))
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more visible.");
                break;
            case INVISIBILITY_FROM_SPELL:
                /* only if nothing else keeps the hero invisible; a normal part ending that turn warns instead */
                if (!EInvisibility && (HInvisibility & TIMEOUT) < 3 && !(HInvisibility & ~TIMEOUT))
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more visible.");
                break;
            case SEE_INVISIBLE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "vision of invisible monsters is becoming less clear.");
                break;
            case LEVITATION:
                /* a longer or lasting spell part warns, or keeps the hero up, instead;
                   the spell part is counted down later in this pass, so 4 means it ends with this one */
                if ((HLevitation_from_spell & TIMEOUT) <= 4 && !ELevitation_from_spell
                    && !(HLevitation_from_spell & ~TIMEOUT))
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less buoyant.");
                break;
            case LEVITATION_FROM_SPELL:
                /* only when nothing else keeps the hero up; a potion part ending on the same turn warns instead */
                if (!ELevitation && (HLevitation & TIMEOUT) < 3 && !(HLevitation & ~(I_SPECIAL | TIMEOUT)))
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less buoyant.");
                break;
            case FLYING:
                /* timed Flying is via #wizintrinsic only */
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less aerial.");
                break;
            case PASSES_WALLS:
                /* a longer or lasting spell part warns, or keeps the hero passing, instead;
                   the spell part is counted down later in this pass, so 4 means it ends with this one */
                if ((HPasses_walls_from_spell & TIMEOUT) <= 4 && !EPasses_walls_from_spell
                    && !(HPasses_walls_from_spell & ~TIMEOUT))
                {
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "You're starting to get back to your %s self again.",
                        !Upolyd ? "normal" : "unusual");
                    nomul(0);
                }
                break;
            case PASSES_WALLS_FROM_SPELL:
                /* only if nothing else keeps the hero passing; a normal part ending that turn warns instead */
                if (!EPasses_walls && (HPasses_walls & TIMEOUT) < 3 && !(HPasses_walls & ~TIMEOUT))
                {
                    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "You're starting to get back to your %s self again.",
                        !Upolyd ? "normal" : "unusual");
                    nomul(0);
                }
                break;
            case LEVITATION_INVOCATION:
                /* a running effect gives its own warning */
                if ((HLevitation_from_spell & TIMEOUT) == 0)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "power to resume levitation is about to fade.");
                break;
            case PASSES_WALLS_INVOCATION:
                /* a running effect gives its own warning */
                if ((HPasses_walls_from_spell & TIMEOUT) == 0)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "power to resume passwall is about to fade.");
                break;
            case REFLECTING:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel less reflecting than before.");
                break;
            case FIRE_IMMUNITY:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to burning than before.");
                break;
            case COLD_IMMUNITY:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to frostbites than before.");
                break;
            case SHOCK_IMMUNITY:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to electricity than before.");
                break;
            case IMPROVED_FIRE_RESISTANCE:
                if (!Fire_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to burning than before.");
                break;
            case IMPROVED_COLD_RESISTANCE:
                if (!Cold_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to frostbites than before.");
                break;
            case IMPROVED_SHOCK_RESISTANCE:
                if (!Shock_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to electricity than before.");
                break;
            case FIRE_RESISTANCE:
                if(!Improved_fire_resistance && !Fire_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to burning than before.");
                break;
            case COLD_RESISTANCE:
                if (!Improved_cold_resistance && !Cold_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to frostbites than before.");
                break;
            case SHOCK_RESISTANCE:
                if (!Improved_shock_resistance && !Shock_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to electricity than before.");
                break;
            case DISINTEGRATION_RESISTANCE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "body is starting to feel less firm than before.");
                break;
            case POISON_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less healthy than before.");
                break;
            case ACID_IMMUNITY:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to acid than before.");
                break;
            case IMPROVED_ACID_RESISTANCE:
                if (!Acid_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to acid than before.");
                break;
            case ACID_RESISTANCE:
                if (!Improved_acid_resistance && !Acid_immunity)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to acid than before.");
                break;
            case STONE_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel a bit less limber than before.");
                break;
            case DRAIN_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more suspectible to draining than before.");
                break;
            case SICK_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more bothered by bugs.");
                break;
            case INVULNERABLE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel more prone to damage than before.");
                break;
            case ANTIMAGIC:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from magic.");
                break;
            case MAGIC_MISSILE_IMMUNITY:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from magic missiles.");
                break;
            case IMPROVED_MAGIC_MISSILE_RESISTANCE:
                if (!Magic_missile_immunity)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from magic missiles.");
                break;
            case MAGIC_MISSILE_RESISTANCE:
                if (!Improved_magic_missile_resistance && !Magic_missile_immunity)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from magic missiles.");
                break;
            case CANCELLED:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic is about to start to flow more normally.");
                break;
            case CANCELLATION_RESISTANCE:
                /* Nothing intentionally */
                break;
            case THREE_FOURTHS_MAGIC_RESISTANCE:
                if (!Half_magic_resistance && !One_fourth_magic_resistance && !No_magic_resistance)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is starting to work more properly.");
                break;
            case HALVED_MAGIC_RESISTANCE:
                if (!One_fourth_magic_resistance && !No_magic_resistance)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is starting to work more properly.");
                break;
            case ONE_FOURTH_MAGIC_RESISTANCE:
                if (!No_magic_resistance)
                    You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is starting to work more properly.");
                break;
            case NO_MAGIC_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is starting to work more properly.");
                break;
            case PARALYZED:
                //if(!(Undead_immobility && is_undead(youmonst.data)))
                //    Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "limbs are starting move a bit.");
                break;
            case UNDEAD_IMMOBILITY:
                //if (!(Undead_immobility && is_undead(youmonst.data)))
                //    Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "limbs are starting move a bit.");
                break;
            case FEARFUL:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to regain your composure.");
                break;
            case SLEEPING:
                //You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are starting to wake up.");
                break;
            case SUMMON_FORBIDDEN:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "feel summoning is starting to work a bit more properly again.");
                break;
            case CHARMED:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "own motivations are starting to make a bit more sense to you.");
                break;
            case UNDEAD_CONTROL:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to be more in control of your own actions.");
                break;
            case DEATH_RESISTANCE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "soul's silver cord is starting to feel thinner than before.");
                break;
            case CHARM_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less certain of your own motivations.");
                break;
            case FEAR_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less courageous.");
                break;
            case MIND_SHIELDING:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from mental attacks, control, and detection.");
                break;
            case LYCANTHROPY_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from lycanthropy.");
                break;
            case CURSE_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected from curses.");
                break;
            case LIFESAVED:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more mortal than before.");
                break;
            case DETECT_MONSTERS:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less sensitive to the presence of monsters than before.");
                break;
            case BLIND_TELEPATHY:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less telepathic when blind than before.");
                break;
            case TELEPAT:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less telepathic than before.");
                break;
            case XRAY_VISION:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "vision through the walls is starting to get blurred.");
                break;
            case ASTRAL_VISION:
                if (!XRay_vision)
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "vision through the walls is starting to get blurred.");
                else
                    Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "vision through the walls is starting to get more short sighted.");
                break;
            case TRUE_SEEING:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "sight is starting to get more mundane.");
                break;
            case WATER_WALKING:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less able to walk on water than before.");
                break;
            case MAGICAL_BREATHING:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less able to breathe in water than before.");
                break;
            case DISPLACED:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "mirror image is starting to vanish.");
                break;
            case CONFLICT:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "neighborhood is starting to feel less quarrelsome than before.");
                break;
            case MAGICAL_PROTECTION:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less protected than before.");
                break;
            case MAGICAL_SHIELDING:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less shielded than before.");
                break;
            case MAGICAL_BARKSKIN:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel less bark-like than before.");
                break;
            case MAGICAL_STONESKIN:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel less stone-like than before.");
                break;
            case BISECTION_RESISTANCE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel less steel-like than before.");
                break;
            case TITAN_STRENGTH:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less strong than before.");
                break;
            case DIVINE_ENDURANCE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "endurance is starting to feel worse than before.");
                break;
            case DIVINE_DEXTERITY:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less dextrous than before.");
                break;
            case DIVINE_INTELLECT:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less smart than before.");
                break;
            case DIVINE_WISDOM:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "common sense is starting to feel less abundant than before.");
                break;
            case DIVINE_CHARISMA:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel less charming than before.");
                break;
            case SLIME_RESISTANCE:
                Your_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "skin is starting to feel less fiery than before.");
                break;
            case POLYMORPH_RESISTANCE:
                You_ex1_nomul(ATR_NONE, CLR_MSG_ATTENTION, "are starting to feel more prone to change than before.");
                break;
            }
        }
        else if ((upp->intrinsic & TIMEOUT) > 0)
        {
            // Continuous warning
            switch (propnum) {
            case STRANGLED:
                if (!Breathless)
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "are being strangled!");
                else
                    upp->intrinsic &= ~TIMEOUT; /* You can breathe, so clear the strangulation timeout -- It will be set to the full time value below */
                break;
            case AIRLESS_ENVIRONMENT:
                if (!Survives_without_air)
                    You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "cannot breathe!");
                else
                    upp->intrinsic &= ~TIMEOUT; /* You can breathe, so clear the suffocation timeout -- It will be set to the full time value below */
                break;
            }
        }

        /* Finally, add time to recurring intrinsics */
        if ((upp->intrinsic & TIMEOUT) == 0 && property_definitions[propnum].recurring && (upp->extrinsic || (upp->intrinsic & ~TIMEOUT)))
        {
            incr_itimeout(&upp->intrinsic, extratime + property_definitions[propnum].recurring_constant + (property_definitions[propnum].recurring_random > 0 ? rn2(property_definitions[propnum].recurring_random + 1) : 0));
        }
    }

    /* Needs to be called if e.g. amulet of strangulation vanished */
    update_all_character_properties((struct obj*)0, TRUE);

    run_timers();

    /* Condition change check */
    if ((was_flying != !!Flying)
        || (was_levitating != !!Levitating)
        || (had_hallucination != !!Hallucination)
        || (was_blind != !!Blind)
        || (was_deaf != !!Deaf)
        || (was_stunned != !!Stunned)
        || (was_confused != !!Confusion)
        || (was_terminally_ill != !!Sick)
        || (was_food_poisoned != !!FoodPoisoned)
        || (was_stoned != !!Stoned)
        || (was_strangled != (Strangled && !Breathless))
        || (was_suffocating != (Airless_environment && !Survives_without_air))
        || (was_vomiting != !!Vomiting)
        || (was_slimed != !!Slimed)
        || (had_mummyrot != !!MummyRot)
        || (was_silenced != !!Silenced)
        || (was_cancelled != !!Cancelled)
        || (was_paralyzed != !!Paralyzed)
        || (was_sleeping != !!Sleeping)
        || (was_fearful != !!Fearful)
        || (old_weight_cap != near_capacity())
        || (old_ustuck != u.ustuck)
        || (old_usteed != u.usteed)
        || (old_ulycn != u.ulycn)
        || (ACURR(A_STR) != oldstr)
        || (ACURR(A_DEX) != olddex)
        || (ACURR(A_CON) != oldcon)
        || (ACURR(A_INT) != oldint)
        || (ACURR(A_WIS) != oldwis)
        || (ACURR(A_CHA) != oldcha)
        || (old_move != get_u_move_speed(TRUE))
        )
        context.botl = context.botlx = 1;


}

void
fall_asleep(int how_long, boolean wakeup_msg)
{
    stop_occupation();
    incr_itimeout(&HSleeping, abs(how_long));
    context.botl = context.botlx = 1;
    refresh_u_tile_gui_info(TRUE);

    if (wakeup_msg)
    {
        /* Do nothing at the moment */
    }
}

/* Attach an egg hatch timeout to the given egg.
 *      when = Time to hatch, usually only passed if re-creating an
 *             existing hatch timer. Pass 0L for random hatch time.
 */
void
attach_egg_hatch_timeout(struct obj *egg, int64_t when)
{
    int i;

    /* stop previous timer, if any */
    (void) stop_timer(HATCH_EGG, obj_to_any(egg));

    /*
     * Decide if and when to hatch the egg.  The old hatch_it() code tried
     * once a turn from age 151 to 200 (inclusive), hatching if it rolled
     * a number x, 1<=x<=age, where x>150.  This yields a chance of
     * hatching > 99.9993%.  Mimic that here.
     */
    if (!when) {
        for (i = (MAX_EGG_HATCH_TIME - 50) + 1; i <= MAX_EGG_HATCH_TIME; i++)
            if (rnd(i) > 150) {
                /* egg will hatch */
                when = (int64_t) i;
                break;
            }
    }
    if (when) {
        (void) start_timer(when, TIMER_OBJECT, HATCH_EGG, obj_to_any(egg));
    }
}

/* prevent an egg from ever hatching */
void
kill_egg(struct obj *egg)
{
    /* stop previous timer, if any */
    (void) stop_timer(HATCH_EGG, obj_to_any(egg));
}

/* timer callback routine: hatch the given egg */
int
hatch_egg(anything *arg, int64_t timeout)
{
    struct obj *egg;
    struct monst *mon, *mon2;
    coord cc;
    xchar x, y;
    boolean yours, tamed, silent, knows_egg = FALSE;
    boolean cansee_hatchspot = FALSE;
    boolean egg_onfloor;
    int i, mnum, hatchcount = 0, obj_gone = FALSE;

    egg = arg->a_obj;
    /* sterilized while waiting */
    if (egg->corpsenm == NON_PM)
        return FALSE;

    mon = mon2 = (struct monst *) 0;
    mnum = big_to_little(egg->corpsenm);
    /* The identity of one's father is learned, not innate */
    yours = (egg->speflags & SPEFLAGS_YOURS) != 0;
    tamed = yours || (!flags.female && carried(egg) && !rn2(2));
    silent = (timeout != monstermoves); /* hatched while away */

    /* only can hatch when in INVENT, FLOOR, MINVENT */
    if (get_obj_location(egg, &x, &y, 0)) 
    {
        hatchcount = rnd((int) egg->quan);
        cansee_hatchspot = isok(x, y) && cansee(x, y) && !silent;
        if (isok(x, y) && !(mons[mnum].geno & G_UNIQ) && !(mvitals[mnum].mvflags & (MV_GENOCIDED | MV_EXTINCT))) 
        {
            for (i = hatchcount; i > 0; i--) 
            {
                if (!enexto(&cc, x, y, &mons[mnum])
                    || !(mon = makemon(&mons[mnum], cc.x, cc.y, MM_NO_MONSTER_INVENTORY)))
                    break;
                /* tame if your own egg hatches while you're on the
                   same dungeon level, or any dragon egg which hatches
                   while it's in your inventory */
                if ((tamed && !silent)
                    || (carried(egg) && mon->data->mlet == S_DRAGON)) 
                {
                    if (tamedog(mon, (struct obj *) 0, TAMEDOG_NO_FORCED_TAMING, FALSE, 0, FALSE, FALSE, "")) {
                        if (carried(egg) && mon->data->mlet != S_DRAGON)
                        {
                            mon->mtame = 20;
                            u.uconduct.pets++;
                        }
                    }
                }
                if (mon) /* Hatched monsters do not have rumors obviously */
                {
                    mon->rumorsleft = 0;
                    if (yours)
                        mon->mon_flags |= MON_FLAGS_YOUR_CHILD;
                }
                if (mvitals[mnum].mvflags & MV_EXTINCT)
                    break;  /* just made last one */
                mon2 = mon; /* in case makemon() fails on 2nd egg */
            }
            if (!mon)
                mon = mon2;
            hatchcount -= i;
            egg->quan -= (int64_t) hatchcount;
            play_sfx_sound_at_location(SFX_EGG_HATCH, x, y);
        }
#if 0
    /*
     * We could possibly hatch while migrating, but the code isn't
     * set up for it...
     */
    } else if (obj->where == OBJ_MIGRATING) {
        /*
         * We can do several things.  The first ones that come to
         * mind are:
         * + Create the hatched monster then place it on the migrating
         *   mons list.  This is tough because all makemon() is made
         *   to place the monster as well.  Makemon() also doesn't lend
         *   itself well to splitting off a "not yet placed" subroutine.
         * + Mark the egg as hatched, then place the monster when we
         *   place the migrating objects.
         * + Or just kill any egg which gets sent to another level.
         *   Falling is the usual reason such transportation occurs.
         */
        cansee_hatchspot = FALSE;
        mon = ???;
#endif
    }

    if (mon) 
    {
        char monnambuf[BUFSZ], carriedby[BUFSZ];
        boolean siblings = (hatchcount > 1), redraw = FALSE;

        if (cansee_hatchspot) 
        {
            /* [bug?  m_monnam() yields accurate monster type
               regardless of hallucination] */
            Sprintf(monnambuf, "%s%s", siblings ? "some " : "",
                    siblings ? makeplural(m_monnam(mon)) : an(m_monnam(mon)));
            /* we don't learn the egg type here because learning
               an egg type requires either seeing the egg hatch
               or being familiar with the egg already,
               as well as being able to see the resulting
               monster, checked below
            */
        }

        play_movement_sound(mon, CLIMBING_TYPE_STAIRS_DOWN);

        switch (egg->where) {
        case OBJ_INVENT:
            knows_egg = TRUE; /* true even if you are blind */
            if (!cansee_hatchspot)
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s %s from your pack!", something,
                         locomotion(mon->data, "drop"));
            else
                You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s %s out of your pack!", monnambuf,
                        locomotion(mon->data, "drop"));
            if (tamed) {
                pline_ex(ATR_NONE, CLR_MSG_POSITIVE, "%s cries sound like \"%s%s\"",
                      siblings ? "Their" : "Its",
                      flags.female ? "mommy" : "daddy", yours ? "." : "?");
            } else if (mon->data->mlet == S_DRAGON && !Deaf) {
                verbalize_ex(ATR_NONE, CLR_MSG_TALK_NORMAL, "Gleep!"); /* Mything eggs :-) */
            }
            break;

        case OBJ_MAGIC:
        case OBJ_FLOOR:
            if (cansee_hatchspot) {
                knows_egg = TRUE;
                You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s hatch.", monnambuf);
                redraw = TRUE; /* update egg's map location */
            }
            break;

        case OBJ_MINVENT:
            if (cansee_hatchspot) {
                /* egg carrying monster might be invisible */
                mon2 = egg->ocarry;
                if (canseemon(mon2)
                    && (!mon2->wormno || cansee(mon2->mx, mon2->my))) {
                    Strcpy(carriedby, mon_possessive_ex(mon2, "pack", FALSE, "carried by", a_monnam));
                    knows_egg = TRUE;
                } else if (is_pool(mon->mx, mon->my)) {
                    Strcpy(carriedby, "empty water");
                } else {
                    Strcpy(carriedby, "thin air");
                }
                You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s %s out of %s!", monnambuf,
                        locomotion(mon->data, "drop"), carriedby);
            }
            break;
#if 0
        case OBJ_MIGRATING:
            break;
#endif
        default:
            impossible("egg hatched where? (%d)", (int) egg->where);
            break;
        }

        if (cansee_hatchspot && knows_egg)
            learn_egg_type(mnum);

        if (egg->quan > 0) {
            /* still some eggs left */
            /* Instead of ordinary egg timeout use a short one */
            attach_egg_hatch_timeout(egg, (int64_t) rnd(12));
        } else if (carried(egg)) {
            debugprint("hatch_egg1: %d", egg->otyp);
            useup(egg);
            obj_gone = TRUE;
        } else {
            /* free egg here because we use it above */
            debugprint("hatch_egg2: %d", egg->otyp);
            egg_onfloor = (egg->where == OBJ_FLOOR);
            obj_extract_self(egg);
            obfree(egg, (struct obj *) 0);
            if (egg_onfloor)
                maybe_unhide_at(x, y);
            obj_gone = TRUE;
        }
        if (redraw)
            newsym(x, y);

        if (mon && yours && !has_mname(mon) && is_tame(mon) && cansee_hatchspot)
        {
            char buf[BUFSZ] = "";
            char hatchedmonnambuf[BUFSZ] = "";
            char qbuf[QBUFSZ] = "";
            /* Give true name to the hatch child */
            Sprintf(qbuf, "Which name do you want to give to %s?",
                distant_monnam(mon, ARTICLE_THE, hatchedmonnambuf));
            getlin_ex(GETLINE_LABEL_NAME, ATR_NONE, NO_COLOR, qbuf, buf, "type the name", (char*)0, "You have gained offspring.");
            if (!*buf || *buf == '\033')
            {
                //Nothing
            }
            else
            {
                /* strip leading and trailing spaces; unnames monster if all spaces */
                (void)mungspaces(buf);
                if ((mon->data->geno & G_UNIQ) || is_mon_ispriest(mon) || is_mon_isminion(mon) || is_mon_isshk(mon) || is_mon_issmith(mon) || is_mon_isnpc(mon))
                {
                    pline("Unfortunately, %s will not accept the name %s.", hatchedmonnambuf, buf);
                }
                else
                {
                    (void)christen_monst(mon, buf);
                    set_mon_u_know_mname(mon, 1);
                    /* Clear out umname */
                    if (has_umname(mon))
                        free_umname(mon);
                }
            }
        }
    }
    return obj_gone;
}

/* Learn to recognize eggs of the given type. */
void
learn_egg_type(int mnum)
{
    /* baby monsters hatch from grown-up eggs */
    if (mnum > NON_PM && mnum < NUM_MONSTERS)
    {
        mnum = little_to_big(mnum);
        mvitals[mnum].mvflags |= MV_KNOWS_EGG;
        /* we might have just learned about other eggs being carried */
        update_inventory();
    }
}

/* Learn to recognize eggs of the given type. */
void
learn_corpse_type(int mnum)
{
    if(mnum > NON_PM && mnum < NUM_MONSTERS)
        mvitals[mnum].mvflags |= MV_KNOWS_CORPSE;
}

/* Attach a fig_transform timeout to the given figurine. */
void
attach_fig_transform_timeout(struct obj *figurine)
{
    int i;

    /* stop previous timer, if any */
    (void) stop_timer(FIG_TRANSFORM, obj_to_any(figurine));

    /*
     * Decide when to transform the figurine.
     */
    i = rnd(9000) + 200;
    /* figurine will transform */
    (void) start_timer((int64_t) i, TIMER_OBJECT, FIG_TRANSFORM,
                       obj_to_any(figurine));
}

/* give a fumble message */
static void
slip_or_trip(void)
{
    struct obj *otmp = vobj_at(u.ux, u.uy), *otmp2;
    const char *what;
    char buf[OBUFSZ];
    boolean on_foot = TRUE;
    if (u.usteed)
        on_foot = FALSE;

    if (otmp && on_foot && !u.uinwater && is_pool(u.ux, u.uy))
        otmp = 0;

    if (otmp && on_foot) { /* trip over something in particular */
        /*
          If there is only one item, it will have just been named
          during the move, so refer to by via pronoun; otherwise,
          if the top item has been or can be seen, refer to it by
          name; if not, look for rocks to trip over; trip over
          anonymous "something" if there aren't any rocks.
        */
        what = (iflags.last_msg == PLNMSG_ONE_ITEM_HERE)
                ? ((otmp->quan == 1L) ? "it"
                      : Hallucination ? "they" : "them")
                : (is_obj_dknown(otmp) || !Blind)
                      ? doname(otmp)
                      : ((otmp2 = sobj_at(ROCK, u.ux, u.uy)) == 0
                             ? something
                             : (otmp2->quan == 1L ? "a rock" : "some rocks"));

        play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_TRIP);
        if (Hallucination) {
            what = strcpy(buf, what);
            buf[0] = highc(buf[0]);
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Egads!  %s bite%s your %s!", what,
                  (!otmp || otmp->quan == 1L) ? "s" : "", body_part(FOOT));
        } else {
            You_ex(ATR_NONE, CLR_MSG_ATTENTION,  "trip over %s.", what);
        }
        if (!uarmf && otmp->otyp == CORPSE && otmp->corpsenm >= LOW_PM
            && touch_petrifies(&mons[otmp->corpsenm]) && !Stone_resistance) {
            Sprintf(killer.name, "tripping over %s corpse",
                    an(corpse_monster_name(otmp)));
            killer.hint_idx = HINT_KILLED_TOUCHED_COCKATRICE_CORPSE;
            instapetrify(killer.name);
        }
    } else if (rn2(3) && is_ice(u.ux, u.uy)) {
        play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_SLIP);
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s %s%s on the ice.",
              u.usteed ? upstart(x_monnam(u.usteed,
                                          (has_mname(u.usteed)) ? ARTICLE_NONE
                                                                : ARTICLE_THE,
                                          (char *) 0, SUPPRESS_SADDLE, FALSE))
                       : "You",
              rn2(2) ? "slip" : "slide", on_foot ? "" : "s");
    } else {
        if (on_foot) {
            switch (rn2(4)) {
            case 1:
                play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_TRIP);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "trip over your own %s.",
                    Hallucination ? "elbow" : makeplural(body_part(FOOT)));
                break;
            case 2:
                play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_SLIP);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "slip %s.",
                    Hallucination ? "on a banana peel" : "and nearly fall");
                break;
            case 3:
                play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_FLOUNDER);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "flounder.");
                break;
            default:
                play_player_flounder_sound(MONSTER_FLOUNDER_SOUND_STUMBLE);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "stumble.");
                break;
            }
        } else {
            switch (rn2(4)) {
            case 1:
                Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s slip out of the stirrups.",
                     makeplural(body_part(FOOT)));
                break;
            case 2:
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "let go of the reins.");
                break;
            case 3:
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "bang into the saddle-horn.");
                break;
            default:
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "slide to one side of the saddle.");
                break;
            }
            dismount_steed(DISMOUNT_FELL);
        }
    }
}

/* give a fumble message */
static void
laugh_uncontrollably(void)
{
    play_simple_player_sound(MONSTER_SOUND_TYPE_LAUGHTER);
    switch (rn2(4)) {
        case 1:
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "start laughing uncontrollably.");
            break;
        case 2:
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly almost laugh your head off.");
            break;
        case 3:
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "remember something funny and laugh out loudly.");
            break;
        default:
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "giggle at some funny thoughts.");
            break;
        }
}

/* give an odd idea message */
static void
get_odd_idea(void)
{
    context.oddideacnt++;
    switch (context.oddideacnt)
    {
    case 1:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are suddenly sure that the government is controlled by...");
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "...squid-faced, brain-sucking aliens from inside the hollow earth.");
        break;
    case 2:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly feel as if strange beings shaped like... ");
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "...platonic solids are trying to contact you telepathically.");
        break;
    case 3:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly feel that the radiation inside the dungeon is getting stronger.");
        break;
    case 4:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are suddenly even more convinced that the government is controlled by...");
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "...squid-faced, brain-sucking aliens from inside the hollow earth.");
        break;
    case 5:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly feel as if strange beings shaped like...");
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "...platonic solids are trying to contact you telepathically again.");
        break;
    case 6:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly feel that the radiation inside the dungeon is getting even stronger.");
        context.oddideacnt = 3;
        break;
    default:
        You_ex(ATR_NONE, CLR_MSG_ATTENTION, "suddenly feel somewhat paranoid.");
        break;
    }
}

/* Print a lamp flicker message with tailer. */
static void
see_lamp_flicker(struct obj *obj, const char *tailer)
{
    switch (obj->where) {
    case OBJ_INVENT:
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s flickers%s.", Yname2(obj), tailer);
        break;
    case OBJ_MINVENT:
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s flickers%s.", Yname2(obj), tailer);
        break;
    case OBJ_FLOOR:
        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s flicker%s.", an(xname(obj)), tailer);
        break;
    }
}

/* Print a dimming message for brass lanterns. */
static void
lantern_message(struct obj *obj)
{
    /* from adventure */
    switch (obj->where) {
    case OBJ_INVENT:
        Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "lantern is getting dim.");
        if (Hallucination)
            pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Batteries have not been invented yet.");
        break;
    case OBJ_FLOOR:
        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "a lantern getting dim.");
        break;
    case OBJ_MINVENT:
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s is getting dim.", Monnam_possessive_ex(obj->ocarry, "lantern", "carried by"));
        break;
    }
}

/*
 * Timeout callback for for objects that are burning. E.g. lamps, candles.
 * See begin_burn() for meanings of obj->age and obj->enchantment.
 */
int
burn_object(anything *arg, int64_t timeout)
{
    struct obj *obj = arg->a_obj;
    boolean canseeit, many, is_candelabrum, need_newsym, need_invupdate;
    boolean onfloor;
    xchar x, y, fx, fy;
    char whose[BUFSZ];
    int is_gone = FALSE;

    is_candelabrum = is_obj_candelabrum(obj);
    many = is_candelabrum ? obj->special_quality > 1 : obj->quan > 1L;

    /* timeout while away */
    if (timeout != monstermoves) {
        int64_t how_long = monstermoves - timeout;

        if (how_long >= obj->age) {
            obj->age = 0;
            debugprint("burn_object1");
            end_burn(obj, FALSE);

            if (is_candelabrum) {
                obj->special_quality = 0; /* no more candles */
                obj->owt = weight(obj);
            } else if (is_candle(obj) || obj->otyp == POT_OIL) {
                /* get rid of candles and burning oil potions;
                   we know this object isn't carried by hero,
                   nor is it migrating */
                debugprint("burn_object1b: %d", obj->otyp);
                onfloor = (obj->where == OBJ_FLOOR);
                fx = obj->ox;
                fy = obj->oy;
                obj_extract_self(obj);
                obfree(obj, (struct obj *) 0);
                if (onfloor)
                    maybe_unhide_at(fx, fy);
                obj = (struct obj *) 0;
                is_gone = TRUE;
            }

        } else {
            obj->age -= how_long;
            begin_burn(obj, TRUE);
        }
        return is_gone;
    }

    /* only interested in INVENT, FLOOR, and MINVENT */
    if (get_obj_location(obj, &x, &y, 0)) {
        canseeit = !Blind && cansee(x, y);
        /* set `whose[]' to be "Your " or "Fred's " or "The goblin's " */
        (void) Shk_Your(whose, obj);
    } else {
        canseeit = FALSE;
    }
    need_newsym = need_invupdate = FALSE;

    boolean warncolor = FALSE;
    /* obj->age is the age remaining at this point.  */
    switch (obj->otyp) {
    case POT_OIL:
        /* this should only be called when we run out */
        if (canseeit) {
            switch (obj->where) {
            case OBJ_INVENT:
                need_invupdate = TRUE;
                warncolor = TRUE;
                /*FALLTHRU*/
            case OBJ_MINVENT:
                pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%spotion of oil has burnt away.", whose);
                break;
            case OBJ_FLOOR:
                You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "a burning potion of oil go out.");
                need_newsym = TRUE;
                break;
            }
        }
        debugprint("burn_object2");
        end_burn(obj, FALSE); /* turn off light source */
        if (carried(obj)) {
            debugprint("burn_object: %d", obj->otyp);
            useupall(obj);
        } else {
            /* clear migrating obj's destination code before obfree
               to avoid false complaint of deleting worn item */
            if (obj->where == OBJ_MIGRATING)
                obj->owornmask = 0L;
            debugprint("burn_object2b: %d", obj->otyp);
            onfloor = (obj->where == OBJ_FLOOR);
            fx = obj->ox;
            fy = obj->oy;
            obj_extract_self(obj);
            obfree(obj, (struct obj *) 0);
            if (onfloor)
                maybe_unhide_at(fx, fy);
        }
        obj = (struct obj *) 0;
        is_gone = TRUE;
        break;

    case BRASS_LANTERN:
    case OIL_LAMP:
        switch ((int) obj->age) {
        case 150:
        case 100:
        case 50:
            if (canseeit) {
                if (obj->otyp == BRASS_LANTERN)
                    lantern_message(obj);
                else
                    see_lamp_flicker(obj,
                                     obj->age == 50L ? " considerably" : "");
            }
            break;

        case 25:
            if (canseeit) {
                if (obj->otyp == BRASS_LANTERN)
                    lantern_message(obj);
                else {
                    switch (obj->where) {
                    case OBJ_INVENT:
                        warncolor = TRUE;
                        /* FALLTHRU */
                    case OBJ_MINVENT:
                        pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s seems about to go out.", Yname2(obj));
                        break;
                    case OBJ_FLOOR:
                        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s about to go out.", an(xname(obj)));
                        break;
                    }
                }
            }
            break;

        case 0:
            /* even if blind you'll know if holding it */
            if (canseeit || obj->where == OBJ_INVENT) {
                switch (obj->where) {
                case OBJ_INVENT:
                    need_invupdate = TRUE;
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    if (obj->otyp == BRASS_LANTERN)
                        pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%slantern has run out of power.", whose);
                    else
                        pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s has gone out.", Yname2(obj));
                    break;
                case OBJ_FLOOR:
                    if (obj->otyp == BRASS_LANTERN)
                        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "a lantern run out of power.");
                    else
                        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s go out.", an(xname(obj)));
                    break;
                }
            }
            debugprint("burn_object3");
            end_burn(obj, FALSE);
            break;

        default:
            /*
             * Someone added fuel to the lamp while it was
             * lit.  Just fall through and let begin burn
             * handle the new age.
             */
            break;
        }

        if (obj->age)
            begin_burn(obj, TRUE);

        break;
    case TORCH:
        switch (obj->age) {
        case 75:
            if (canseeit)
                switch (obj->where) {
                case OBJ_INVENT:
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%storch%s getting burnt out.", whose,
                        many ? "es are" : " is");
                    break;
                case OBJ_FLOOR:
                    You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%storch%s getting burnt out.",
                        many ? "some "
                        : "a ",
                        many ? "s" : "");
                    break;
                }
            break;

        case 15:
            if (canseeit)
                switch (obj->where) {
                case OBJ_INVENT:
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%storch%s flame%s flicker%s low!", whose,
                        many ? "es'" : "'s",
                        many ? "s" : "", many ? "" : "s");
                    break;
                case OBJ_FLOOR:
                    You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%storch%s flame%s flicker low!",
                        many ? "some " : "a ",
                        many ? "es'" : "'s", many ? "s" : "");
                    break;
                }
            break;

        case 0:
            /* we know even if blind and in our inventory */
            if (canseeit || obj->where == OBJ_INVENT) 
            {
                switch (obj->where) {
                case OBJ_INVENT:
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s %s consumed!", Yname2(obj),
                        many ? "are" : "is");
                    break;
                case OBJ_FLOOR:
                    /*
                        You see some wax candles consumed!
                        You see a wax candle consumed!
                        */
                    You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s%s consumed!", many ? "some " : "",
                        many ? xname(obj) : an(xname(obj)));
                    need_newsym = TRUE;
                    break;
                }

                /* post message */
                pline_ex(ATR_NONE, Hallucination ? CLR_MSG_HALLUCINATED : warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, 
                    Hallucination
                    ? (many ? "They shriek!" : "It shrieks!")
                    : Blind ? "" : (many ? "Their flames die."
                        : "Its flame dies."));
                
            }
            debugprint("burn_object4");
            end_burn(obj, FALSE);

            if (carried(obj)) 
            {
                debugprint("burn_object5b: %d", obj->otyp);
                useupall(obj);
            }
            else
            {
                /* clear migrating obj's destination code
                    so obfree won't think this item is worn */
                if (obj->where == OBJ_MIGRATING)
                    obj->owornmask = 0L;
                debugprint("burn_object6: %d", obj->otyp);
                onfloor = (obj->where == OBJ_FLOOR);
                fx = obj->ox;
                fy = obj->oy;
                obj_extract_self(obj);
                obfree(obj, (struct obj*)0);
                if (onfloor)
                    maybe_unhide_at(fx, fy);
            }
            obj = (struct obj*)0;
            is_gone = TRUE;
            break; /* case [age ==] 0 */

        default:
            /*
             * Someone added fuel (candles) to the menorah while
             * it was lit.  Just fall through and let begin burn
             * handle the new age.
             */
            break;
        }

        if (obj && obj->age)
            begin_burn(obj, TRUE);
        break; /* case [otyp ==] candelabrum|tallow_candle|wax_candle */

    case CANDELABRUM_OF_INVOCATION:
    case LARGE_FIVE_BRANCHED_CANDELABRUM:
    case TALLOW_CANDLE:
    case WAX_CANDLE:
        switch (obj->age) {
        case 75:
            if (canseeit)
                switch (obj->where) {
                case OBJ_INVENT:
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s%scandle%s getting short.", whose,
                        is_candelabrum ? "candelabrum's " : "",
                          many ? "s are" : " is");
                    break;
                case OBJ_FLOOR:
                    You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%scandle%s getting short.",
                        is_candelabrum ? "a candelabrum's " : many ? "some "
                                                                : "a ",
                            many ? "s" : "");
                    break;
                }
            break;

        case 15:
            if (canseeit)
                switch (obj->where) {
                case OBJ_INVENT:
                    warncolor = TRUE;
                    /* FALLTHRU */
                case OBJ_MINVENT:
                    pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s%scandle%s flame%s flicker%s low!", whose,
                        is_candelabrum ? "candelabrum's " : "", many ? "s'" : "'s",
                          many ? "s" : "", many ? "" : "s");
                    break;
                case OBJ_FLOOR:
                    You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%scandle%s flame%s flicker low!",
                        is_candelabrum ? "a candelabrum's " : many ? "some "
                                                                : "a ",
                            many ? "s'" : "'s", many ? "s" : "");
                    break;
                }
            break;

        case 0:
            /* we know even if blind and in our inventory */
            if (canseeit || obj->where == OBJ_INVENT) {
                if (is_candelabrum) {
                    switch (obj->where) {
                    case OBJ_INVENT:
                        need_invupdate = TRUE;
                        warncolor = TRUE;
                        /* FALLTHRU */
                    case OBJ_MINVENT:
                        pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%scandelabrum's flame%s.", whose,
                              many ? "s die" : " dies");
                        break;
                    case OBJ_FLOOR:
                        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "a candelabrum's flame%s die.",
                                many ? "s" : "");
                        break;
                    }
                } else {
                    switch (obj->where) {
                    case OBJ_INVENT:
                        /* no need_invupdate for update_inventory() necessary;
                           useupall() -> freeinv() handles it */
                        warncolor = TRUE;
                        /* FALLTHRU */
                    case OBJ_MINVENT:
                        pline_ex(ATR_NONE, warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, "%s %s consumed!", Yname2(obj),
                              many ? "are" : "is");
                        break;
                    case OBJ_FLOOR:
                        /*
                          You see some wax candles consumed!
                          You see a wax candle consumed!
                         */
                        You_see_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s%s consumed!", many ? "some " : "",
                                many ? xname(obj) : an(xname(obj)));
                        need_newsym = TRUE;
                        break;
                    }

                    /* post message */
                    pline_ex(ATR_NONE, Hallucination ? CLR_MSG_HALLUCINATED : warncolor ? CLR_MSG_WARNING : CLR_MSG_ATTENTION, 
                        Hallucination
                              ? (many ? "They shriek!" : "It shrieks!")
                              : Blind ? "" : (many ? "Their flames die."
                                                   : "Its flame dies."));
                }
            }
            debugprint("burn_object5");
            end_burn(obj, FALSE);

            if (is_candelabrum) {
                obj->special_quality = 0;
                obj->owt = weight(obj);
            } else {
                if (carried(obj)) {
                    debugprint("burn_object3b: %d", obj->otyp);
                    useupall(obj);
                } else {
                    /* clear migrating obj's destination code
                       so obfree won't think this item is worn */
                    if (obj->where == OBJ_MIGRATING)
                        obj->owornmask = 0L;
                    debugprint("burn_object4b: %d", obj->otyp);
                    onfloor = (obj->where == OBJ_FLOOR);
                    fx = obj->ox;
                    fy = obj->oy;
                    obj_extract_self(obj);
                    obfree(obj, (struct obj *) 0);
                    if (onfloor)
                        maybe_unhide_at(fx, fy);
                }
                obj = (struct obj *) 0;
                is_gone = TRUE;
            }
            break; /* case [age ==] 0 */

        default:
            /*
             * Someone added fuel (candles) to the menorah while
             * it was lit.  Just fall through and let begin burn
             * handle the new age.
             */
            break;
        }

        if (obj && obj->age)
            begin_burn(obj, TRUE);
        break; /* case [otyp ==] candelabrum|tallow_candle|wax_candle */

    default:
        impossible("burn_object: unexpected obj %s", xname(obj));
        break;
    }
    if (need_newsym)
        newsym(x, y);
    if (need_invupdate)
        update_inventory();
    return is_gone;
}

/*
 * Start a burn timeout on the given object. If not "already lit" then
 * create a light source for the vision system.  There had better not
 * be a burn already running on the object.
 *
 * Magic lamps stay lit as long as there's a genie inside, so don't start
 * a timer.
 *
 * Burn rules:
 *      potions of oil, lamps & candles:
 *              age = # of turns of fuel left
 *              special_quality = <unused>
 *      magic lamps:
 *              age = <unused>
 *              special_quality = 0 not lightable, 1 lightable forever
 *      magic candles:
 *              age = <unused>
 *              special_quality = 0 not lightable, 1 lightable forever, partly used, 2 lightable forever, unused
 *      candelabrum:
 *              age = # of turns of fuel left
 *              special_quality = # of candles
 *
 * Once the burn begins, the age will be set to the amount of fuel
 * remaining _once_the_burn_finishes_.  If the burn is terminated
 * early then fuel is added back.
 *
 * This use of age differs from the use of age for corpses and eggs.
 * For the latter items, age is when the object was created, so we
 * know when it becomes "bad".
 *
 * This is a "silent" routine - it should not print anything out.
 */
void
begin_burn(struct obj *obj, boolean already_lit)
{
    if (!obj)
        return;

    if (obj->age == 0 && !obj_burns_infinitely(obj))
        return;

    int radius = obj_light_radius(obj);
    int64_t turns = 0;
    boolean do_timer = TRUE;
    boolean do_lamplit = FALSE;
    boolean do_update_inventory = FALSE;
    if (obj_burns_infinitely(obj))
    {
        /* Infinite burn */
        do_timer = FALSE;
        do_lamplit = TRUE;
        //set_obj_lamplit(obj, 1);

        if (obj->otyp == MAGIC_CANDLE)
        {
            if (obj->special_quality == SPEQUAL_MAGIC_CANDLE_UNUSED)
                obj->special_quality = SPEQUAL_MAGIC_CANDLE_PARTLY_USED;
        }
    }
    else
    {
        switch (obj->otyp) 
        {
        case MAGIC_LAMP:
            //set_obj_lamplit(obj, 1);
            do_timer = FALSE;
            do_lamplit = TRUE;
            break;
        case MAGIC_CANDLE:
            //set_obj_lamplit(obj, 1);
            do_lamplit = TRUE;
            if (obj->special_quality == SPEQUAL_MAGIC_CANDLE_UNUSED)
                obj->special_quality = SPEQUAL_MAGIC_CANDLE_PARTLY_USED;
            do_timer = FALSE;
            break;
        case POT_OIL:
            turns = obj->age;
            if (obj->odiluted)
                turns = (3L * turns + 2L) / 4L;
            //radius = 1; /* very dim light */
            break;

        case BRASS_LANTERN:
        case OIL_LAMP:
            /* magic times are 150, 100, 50, 25, and 0 */
            if (obj->age > 150L)
                turns = obj->age - 150L;
            else if (obj->age > 100L)
                turns = obj->age - 100L;
            else if (obj->age > 50L)
                turns = obj->age - 50L;
            else if (obj->age > 25L)
                turns = obj->age - 25L;
            else
                turns = obj->age;
            break;

        case TORCH:
            /* magic times are 75, 15, and 0 */
            if (obj->age > 75L)
                turns = obj->age - 75L;
            else if (obj->age > 15L)
                turns = obj->age - 15L;
            else
                turns = obj->age;
            break;

        case CANDELABRUM_OF_INVOCATION:
        case LARGE_FIVE_BRANCHED_CANDELABRUM:
        case TALLOW_CANDLE:
        case WAX_CANDLE:
            /* magic times are 75, 15, and 0 */
            if (obj->age > 75L)
                turns = obj->age - 75L;
            else if (obj->age > 15L)
                turns = obj->age - 15L;
            else
                turns = obj->age;
            //radius = candle_light_range(obj);
            break;

        default:
            if(!is_obj_light_source(obj))
                impossible("begin burn: unexpected %s", xname(obj));
            turns = obj->age;
            break;
        }
    }

    if (do_timer) 
    {
        if (start_timer(turns, TIMER_OBJECT, BURN_OBJECT, obj_to_any(obj))) {
            //set_obj_lamplit(obj, 1);
            do_lamplit = TRUE;
            obj->age -= turns;
            if (carried(obj) && !already_lit)
                do_update_inventory = TRUE;
        }
        else 
        {
            //set_obj_lamplit(obj, 0);
            do_lamplit = FALSE;
        }
    } 
    else 
    {
        if (carried(obj) && !already_lit)
            do_update_inventory = TRUE;
    }

    if (do_lamplit && !already_lit && !is_obj_lamplit(obj) /* Insurance against doing two light sources */)
    {
        xchar x, y;

        if (get_obj_location(obj, &x, &y, CONTAINED_TOO | BURIED_TOO))
        {
            new_light_source(x, y, radius, LS_OBJECT, obj_to_any(obj), 0);
            set_obj_lamplit(obj, 1);
        }
        else
            impossible("begin_burn: can't get obj position");
    }

    if (do_update_inventory)
        update_inventory(); 
}

/*
 * Stop a burn timeout on the given object if timer attached.  Darken
 * light source.
 */
void
end_burn(struct obj *obj, boolean timer_attached)
{
    if (!is_obj_lamplit(obj))
    {
        debugprint_obj_identity("end_burn", obj);
        debugprint("end_burn: burn timers=%d, oid resolves=%d",
            count_obj_timers(obj, BURN_OBJECT), find_oid(obj->o_id) == obj);
        impossible("end_burn: obj %s not lit", xname(obj));
        return;
    }

    if (obj_burns_infinitely(obj))
        timer_attached = FALSE;

    xchar was_timed = obj->timed;
    if (!timer_attached) 
    {
        debugprint("end_burn");
        /* [DS] Cleanup explicitly, since timer cleanup won't happen */
        del_light_source(LS_OBJECT, obj_to_any(obj));
        set_obj_lamplit(obj, 0);
        if (obj->where == OBJ_INVENT)
            update_inventory();
    }
    else if (!stop_timer(BURN_OBJECT, obj_to_any(obj)) && was_timed) /* Could be also timeout == monstermoves */
        impossible("end_burn: obj %s not timed!", xname(obj));
}

/*
 * Cleanup a burning object if timer stopped.
 */
static int
cleanup_burn(anything *arg, int64_t expire_time)
{
    struct obj *obj = arg->a_obj;
    if (!is_obj_lamplit(obj)) {
        impossible("cleanup_burn: obj %s not lit", xname(obj));
        return FALSE;
    }

    debugprint("cleanup_burn");
    del_light_source(LS_OBJECT, obj_to_any(obj));
    set_obj_lamplit(obj, 0);

    /* restore unused time */
    obj->age += expire_time - monstermoves;

    if (obj->where == OBJ_INVENT)
        update_inventory();
    return FALSE;
}

//Black Blade
/*
 * Timeout callback for for Black Blade and other summonable objects, very similar to rot_corpse
 */
int
unsummon_item(anything *arg, int64_t timeout)
{
    xchar x = 0, y = 0;
    struct obj* obj = arg->a_obj;
    boolean on_floor = obj->where == OBJ_FLOOR,
        in_invent = obj->where == OBJ_INVENT,
        canseeunsummon = FALSE,
        iswielded = FALSE;
    char whosebuf[BUFSZ] = "";

    if (!obj)
        return FALSE;

    debugprint("unsummon_item: otyp=%d", obj->otyp);
    issue_breadcrumb2("unsummon_item: otyp=", obj->otyp);

    if (timeout)
    {
        /* Do nothing */
    }

    if (on_floor) 
    {
        x = obj->ox;
        y = obj->oy;
        if(cansee(x,y))
        {
            canseeunsummon = TRUE;
            iswielded = FALSE;
            Strcpy(whosebuf, "The ");
        }
    }
    else if (in_invent) 
    {
        boolean ogone = FALSE;
        if (obj->owornmask)
            ogone = remove_worn_item(obj, TRUE);
        if (ogone)
            return TRUE;
        Strcpy(whosebuf, "Your ");
        canseeunsummon = TRUE;
    }
    else if (obj->where == OBJ_MINVENT && obj->ocarry && obj->owornmask)
    {
        if (obj == MON_WEP(obj->ocarry))
        {
            setmnotwielded(obj->ocarry, obj);
        }
        else
        {
            obj->owornmask = 0L;
        }
        if (mon_is_local_mx(obj->ocarry) && canseemon(obj->ocarry))
        {
            canseeunsummon = TRUE;
            Strcpy(whosebuf, s_suffix(Monnam(obj->ocarry)));
            Strcat(whosebuf, " ");
            iswielded = FALSE; //Do not show this for monsters
        }
    }
    else if (obj->where == OBJ_MIGRATING) 
    {
        /* clear destination flag so that obfree()'s check for
           freeing a worn object doesn't get a false hit */
        obj->owornmask = 0L;
        canseeunsummon = FALSE;
    }

    if (flags.verbose && canseeunsummon) 
    {
        char* bbname = xname(obj);
        boolean animon = FALSE;
        if (isok(x, y))
        {
            animon = TRUE;
            play_special_effect_at(SPECIAL_EFFECT_PUFF_OF_SMOKE, 0, x, y, FALSE);
            play_sfx_sound_at_location(SFX_VANISHES_IN_PUFF_OF_SMOKE, x, y);
            special_effect_wait_until_action(0);
        }

        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s%s%s %s in a puff of smoke%c", whosebuf, iswielded ? "wielded " : "", bbname,
            otense(obj, "vanish"), iswielded ? '!' : '.');

        if (animon)
        {
            special_effect_wait_until_end(0);
        }
    }

    /* Update statistics */
    if (in_invent)
    {
        update_all_character_properties(canseeunsummon ? obj : (struct obj*)0, canseeunsummon);
    }
    else if (obj->where == OBJ_MINVENT && obj->ocarry)
    {
        update_all_mon_statistics(obj->ocarry, canseeunsummon);
    }

    /* Destroy item */
    if (carried(obj)) 
    {
        debugprint("unsummon_item1: %d", obj->otyp);
        useupall(obj);
    }
    else 
    {
        /* clear migrating obj's destination code
           so obfree won't think this item is worn */
        debugprint("unsummon_item2: %d", obj->otyp);
        obj_extract_self(obj);
        obfree(obj, (struct obj*) 0);
    }
    obj = (struct obj*) 0;

    /* Additional floor considerations */
    if (on_floor) 
    {
        struct monst* mtmp = m_at(x, y);

        /* a hiding monster may be exposed */
        if (mtmp && !OBJ_AT(x, y) && is_mon_mundetected(mtmp) && hides_under(mtmp->data)) 
        {
            set_mon_mundetected(mtmp, 0);
        }
        else if (x == u.ux && y == u.uy && u.uundetected && hides_under(youmonst.data))
            (void)hideunder(&youmonst);
        newsym(x, y);
    }
    else if (in_invent)
        update_inventory();

    return TRUE;
}

/*
 * Start an existence timeout on the given object. 
 */
void
begin_existence(struct obj *obj)
{
    if (start_timer(obj->age, TIMER_OBJECT, ITEM_UNSUMMON, obj_to_any(obj))) {
        obj->age = 0; //Not strictly necessary
    }
}

//Monster summons here

/*
 * Timeout callback for for summon monster spells
 */
int
unsummon_monster(anything *arg, int64_t timeout)
{
    struct monst* mon = arg->a_monst;

    if (!mon || (mon && DEADMONSTER(mon)))
        return FALSE;

    debugprint("unsummon_monster: mnum=%d", mon->mnum);
    issue_breadcrumb2("unsummon_monster: mnum=", mon->mnum);

    if (timeout)
    {
        /* Do nothing */
    }

    if (!mon_is_local(mon))
    {
        /* mon is migrating to another level */
        mon->mon_flags |= MON_FLAGS_ADD_UNSUMMON_TIMER;
        return TRUE;
    }

    if (canseemon(mon)) {
        play_special_effect_at(SPECIAL_EFFECT_PUFF_OF_SMOKE, 0, mon->mx, mon->my, FALSE);
        play_sfx_sound_at_location(SFX_VANISHES_IN_PUFF_OF_SMOKE, mon->mx, mon->my);
        special_effect_wait_until_action(0);
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "%s vanishes in a puff of smoke!", Monnam(mon));
        special_effect_wait_until_end(0);
    }
    else
        play_sfx_sound_at_location(SFX_VANISHES_IN_PUFF_OF_SMOKE, mon->mx, mon->my);

    if (glyph_is_invisible(levl[mon->mx][mon->my].hero_memory_layers.glyph))
        unmap_object(mon->mx, mon->my);

    release_monster_objects(mon, FALSE, FALSE, FALSE);
    mongone(mon);
    return TRUE;
}


/*
 * Start a summon timeout on the given monster.
 */
void
begin_summontimer(struct monst *mon)
{
    if (start_timer(mon->summonduration, TIMER_MONSTER, MONSTER_UNSUMMON, monst_to_any(mon))) {
        mon->summonduration = 0; //Not strictly necessary
    }
}



/*
 * Start a timeout for the time stop spell.
 */
void
begin_timestoptimer(int64_t duration)
{
    anything any = zeroany;
    if (start_timer(duration, TIMER_GLOBAL, TIME_RESTART, &any))
    {
        context.time_stopped = TRUE;
    }
}

void
restart_timestoptimer(int64_t duration, int64_t max_duration)
{
    int64_t time_left = stop_timer_type(TIME_RESTART);
    int64_t new_duration = duration + time_left;
    begin_timestoptimer(max_duration > 0 ? min(max_duration, new_duration) : new_duration);
}

int
restart_time(anything *arg, int64_t timeout)
{
    if (!arg && timeout)
    {
        /* Do nothing */
    }
    
    context.time_stopped = FALSE;
    pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "The flow of time seems faster again.");
    return FALSE;
}


void
do_storms(void)
{
    int nstrike;
    int x, y;
    int dirx, diry;
    int count;

    /* no lightning if not the air level or too often, even then */
    if (!Is_airlevel(&u.uz) || rn2(8))
        return;

    /* the number of strikes is 8-log2(nstrike) */
    for (nstrike = rnd(64); nstrike <= 64; nstrike *= 2) {
        count = 0;
        do {
            x = rnd(COLNO - 1);
            y = rn2(ROWNO);
        } while (++count < 100 && levl[x][y].typ != CLOUD);

        if (count < 100) {
            dirx = rn2(3) - 1;
            diry = rn2(3) - 1;
            if (dirx != 0 || diry != 0)
                buzz(-15, /* "monster" LIGHTNING spell */
                     (struct obj*)0, (struct monst*)0, 8, 8, 0, x, y, dirx, diry);
        }
    }

    if (levl[u.ux][u.uy].typ == CLOUD) {
        /* Inside a cloud during a thunder storm is deafening. */
        /* Even if already deaf, we sense the thunder's vibrations. */
        pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "Kaboom!!!  Boom!!  Boom!!");
        incr_itimeout(&HDeaf, rn1(20, 30));
        context.botl = context.botlx = TRUE;
        refresh_u_tile_gui_info(TRUE);
        play_environment_ambient_sounds();
        if (!u.uinvulnerable) {
            stop_occupation();
            nomul(-3);
            multi_reason = "hiding from thunderstorm";
            nomovemsg = 0;
            nomovemsg_attr = ATR_NONE;
            nomovemsg_color = NO_COLOR;
        }
    } else
        You_hear("a rumbling noise.");
}

/* ordered timer list */
static timer_element *timer_base; /* "active" */
static uint64_t timer_id = 1;

/* each object identity report is sent at most once per game; cleared in reset_timers() */
static boolean reported_shared_oid = FALSE;
static boolean reported_timer_pair = FALSE;
static boolean reported_start_timer_pair = FALSE;
static boolean reported_write_timer_mismatch = FALSE;

/* If defined, then include names when printing out the timer queue */
#define VERBOSE_TIMER

typedef struct {
    timeout_proc f, cleanup;
#ifdef VERBOSE_TIMER
    const char *name;
#define TTAB(a, b, c) \
    {                 \
        a, b, c       \
    }
#else
#define TTAB(a, b, c) \
    {                 \
        a, b          \
    }
#endif
} ttable;

/* table of timeout functions */
static const ttable timeout_funcs[NUM_TIME_FUNCS] = {
    TTAB(rot_organic, (timeout_proc) 0, "rot_organic"),
    TTAB(rot_corpse, (timeout_proc) 0, "rot_corpse"),
    TTAB(revive_mon, (timeout_proc) 0, "revive_mon"),
    TTAB(burn_object, cleanup_burn, "burn_object"),
    TTAB(make_sound_object, cleanup_sound,  "make_sound_object"),
    TTAB(hatch_egg, (timeout_proc) 0, "hatch_egg"),
    TTAB(fig_transform, (timeout_proc) 0, "fig_transform"),
    TTAB(melt_ice_away, (timeout_proc) 0, "melt_ice_away"),
    TTAB(unsummon_item, (timeout_proc)0, "unsummon_item"),
    TTAB(unsummon_monster, (timeout_proc)0, "unsummon_monster"),
    TTAB(restart_time, (timeout_proc)0, "restart_time")
};
#undef TTAB

static const char *
kind_name(short kind)
{
    switch (kind) {
    case TIMER_LEVEL:
        return "level";
    case TIMER_GLOBAL:
        return "global";
    case TIMER_OBJECT:
        return "object";
    case TIMER_MONSTER:
        return "monster";
    }
    return "unknown";
}

static void
print_queue(winid win, timer_element *base)
{
    timer_element *curr;
    char buf[BUFSZ];

    if (!base) {
        putstr(win, 0, " <empty>");
    } else {
        putstr(win, 0, "timeout  id   kind   call");
        for (curr = base; curr; curr = curr->next) {
#ifdef VERBOSE_TIMER
            Sprintf(buf, " %4lld   %4lld  %-6s %s(%s)", (long long)curr->timeout,
                    (long long)curr->tid, kind_name(curr->kind),
                    timeout_funcs[curr->func_index].name,
                    fmt_ptr((genericptr_t) curr->arg.a_void));
#else
            Sprintf(buf, " %4ld   %4ld  %-6s #%d(%s)", curr->timeout,
                    curr->tid, kind_name(curr->kind), curr->func_index,
                    fmt_ptr((genericptr_t) curr->arg.a_void));
#endif
            putstr(win, 0, buf);
        }
    }
}

int
wiz_timeout_queue(void)
{
    winid win;
    char buf[BUFSZ];
    const char *propname;
    int64_t intrinsic;
    int i, p, count, longestlen, ln, specindx = 0;

    win = create_nhwindow(NHW_MENU); /* corner text window */
    if (win == WIN_ERR)
        return 0;

    Sprintf(buf, "Current time = %lld.", (long long)monstermoves);
    putstr(win, 0, buf);
    putstr(win, 0, "");
    putstr(win, 0, "Active timeout queue:");
    putstr(win, 0, "");
    print_queue(win, timer_base);

    /* Timed properies:
     * check every one; the majority can't obtain temporary timeouts in
     * normal play but those can be forced via the #wizintrinsic command.
     */
    count = longestlen = 0;
    for (i = 0; (propname = propertynames[i].prop_name) != 0; ++i) {
        p = propertynames[i].prop_num;
        intrinsic = u.uprops[p].intrinsic;
        if (intrinsic & TIMEOUT) {
            ++count;
            if ((ln = (int) strlen(propname)) > longestlen)
                longestlen = ln;
        }
        if (specindx == 0 && p == FIRE_IMMUNITY)
            specindx = i;
    }
    putstr(win, 0, "");
    if (!count) {
        putstr(win, 0, "No timed properties.");
    } else {
        putstr(win, 0, "Timed properties:");
        putstr(win, 0, "");
        for (i = 0; (propname = propertynames[i].prop_name) != 0; ++i) {
            p = propertynames[i].prop_num;
            intrinsic = u.uprops[p].intrinsic;
            if (intrinsic & TIMEOUT) {
                if (specindx > 0 && i >= specindx) {
                    putstr(win, 0, " -- settable via #wizinstrinc only --");
                    specindx = 0;
                }
                /* timeout value can be up to 16777215 (0x00ffffff) but
                   width of 4 digits should result in values lining up
                   almost all the time (if/when they don't, it won't
                   look nice but the information will still be accurate) */
                Sprintf(buf, " %*s %4lld", -longestlen, propname,
                    (long long)(intrinsic & TIMEOUT));
                putstr(win, 0, buf);
            }
        }
    }
    display_nhwindow(win, FALSE);
    destroy_nhwindow(win);

    return 0;
}

void
timer_sanity_check(void)
{
    timer_element *curr;

    /* this should be much more complete */
    for (curr = timer_base; curr; curr = curr->next)
    {
        if (curr->kind == TIMER_OBJECT) {
            struct obj* obj = curr->arg.a_obj;

            if (obj->timed == 0) {
                impossible("timer sanity: untimed obj %s, timer %ld",
                    fmt_ptr((genericptr_t)obj), curr->tid);
            }
        }
        else if (curr->kind == TIMER_MONSTER) {
            struct monst* mon = curr->arg.a_monst;

            if (mon->timed == 0) {
                impossible("timer sanity: untimed mon %s, timer %ld",
                    fmt_ptr((genericptr_t)mon), curr->tid);
            }
        }
    }
}

/*
 * Pick off timeout elements from the global queue and call their functions.
 * Do this until their time is less than or equal to the move count.
 */
void
run_timers(void)
{
    timer_element *curr;

    /*
     * Always use the first element.  Elements may be added or deleted at
     * any time.  The list is ordered, we are done when the first element
     * is in the future.
     */
    while (timer_base && timer_base->timeout <= monstermoves) 
    {
        curr = timer_base;
        timer_base = curr->next;

        if (curr->kind == TIMER_OBJECT)
        {
            (curr->arg.a_obj)->timed--;
            //debugprint("run_timers: %d, %d", (curr->arg.a_obj)->otyp, (curr->arg.a_obj)->corpsenm);
        }
        else if (curr->kind == TIMER_MONSTER)
        {
            (curr->arg.a_monst)->timed--;
        }

        if ((*timeout_funcs[curr->func_index].f)(&curr->arg, curr->timeout))
        {
            /* obj been deleted, so other timers pointing to it must be removed */
            if (curr->kind == TIMER_OBJECT)
            {
                /* This will NOT free curr, since it has been removed from timer_base */
                obj_remove_timers(curr->arg.a_obj);
            }
            else if (curr->kind == TIMER_MONSTER)
            {
                /* This will NOT free curr, since it has been removed from timer_base */
                mon_remove_timers(curr->arg.a_monst);
            }
            free((genericptr_t)curr);
        }
        else
        {
            free((genericptr_t)curr);
        }
    }
}

/*
 * Start a timer.  Return TRUE if successful.
 */
boolean
start_timer(int64_t when, short kind, short func_index, anything *arg)
{
    timer_element* gnu;

    if (func_index < 0 || func_index >= NUM_TIME_FUNCS)
    {
        panic("start_timer");
        return FALSE;
    }

    if (kind == TIMER_OBJECT && count_obj_timers(arg->a_obj, func_index) > 0)
    {
        debugprint("start_timer: func_index=%d", (int) func_index);
        debugprint_obj_identity("start_timer", arg->a_obj);
        if (!reported_start_timer_pair)
        {
            reported_start_timer_pair = TRUE;
            silent_impossible("start_timer: object already has a timer of this kind");
        }
    }

    gnu = (timer_element*)alloc(sizeof(timer_element));
    (void)memset((genericptr_t)gnu, 0, sizeof(timer_element));
    gnu->next = 0;
    gnu->tid = timer_id++;
    gnu->timeout = monstermoves + when;
    gnu->kind = kind;
    gnu->needs_fixup = 0;
    gnu->func_index = func_index;
    gnu->arg = *arg;
    insert_timer(gnu);

    if (kind == TIMER_OBJECT) /* increment object's timed count */
    {
        (arg->a_obj)->timed++;
    }
    else if (kind == TIMER_MONSTER) /* increment monster's timed count */
    {
        (arg->a_monst)->timed++;
    }
    /* should check for duplicates and fail if any */
    return TRUE;
}

/*
 * Remove the timer from the current list and free it up.  Return the time
 * remaining until it would have gone off, 0 if not found.
 */
int64_t
stop_timer(short func_index, anything *arg)
{
    timer_element *doomed;
    int64_t timeout;

    doomed = remove_timer(&timer_base, func_index, arg);

    if (doomed) 
    {
        timeout = doomed->timeout;
        if (doomed->kind == TIMER_OBJECT) 
        {
            (arg->a_obj)->timed--;
        }
        else if (doomed->kind == TIMER_MONSTER) 
        {
            (arg->a_monst)->timed--;
        }
        if (timeout_funcs[doomed->func_index].cleanup)
            (void)(*timeout_funcs[doomed->func_index].cleanup)(arg, timeout);
        free((genericptr_t) doomed);
        return (timeout - monstermoves);
    }
    return 0L;
}

int64_t
stop_timer_type(short func_index)
{
    timer_element* timer_to_delete = remove_timer_type(&timer_base, func_index);
    if (timer_to_delete)
    {
        int64_t timeout = timer_to_delete->timeout;
        anything dummyany = zeroany;
        if (timeout_funcs[timer_to_delete->func_index].cleanup)
            (void)(*timeout_funcs[timer_to_delete->func_index].cleanup)(&dummyany, timeout);
        free((genericptr_t)timer_to_delete);
        return (timeout - monstermoves);
    }
    return 0L;
}

/*
 * Find the timeout of specified timer; return 0 if none.
 */
int64_t
peek_timer(short type, anything *arg)
{
    timer_element *curr;

    for (curr = timer_base; curr; curr = curr->next) 
    {
        if (curr->func_index == type && curr->arg.a_void == arg->a_void)
            return curr->timeout;
    }
    return 0L;
}

/*
 * Move all object timers from src to dest, leaving src untimed.
 */
void
obj_move_timers(struct obj *src, struct obj *dest)
{
    int count;
    timer_element *curr;

    for (count = 0, curr = timer_base; curr; curr = curr->next) 
    {
        if (curr->kind == TIMER_OBJECT && curr->arg.a_obj == src) 
        {
            curr->arg.a_obj = dest;
            dest->timed++;
            count++;
        }
    }
    if (count != src->timed)
        panic("obj_move_timers");
    src->timed = 0;
}

/*
 * Move all object timers from src to dest, leaving src untimed.
 */
void
mon_move_timers(struct monst *src, struct monst *dest)
{
    int count;
    timer_element* curr;

    for (count = 0, curr = timer_base; curr; curr = curr->next) 
    {
        if (curr->kind == TIMER_MONSTER && curr->arg.a_monst == src) 
        {
            curr->arg.a_monst = dest;
            dest->timed++;
            count++;
        }
    }
    if (count != src->timed)
        panic("mon_move_timers");
    src->timed = 0;
}

/*
 * Find all object timers and duplicate them for the new object "dest".
 */
void
obj_split_timers(struct obj *src, struct obj *dest)
{
    timer_element *curr, *next_timer = 0;

    for (curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next; /* things may be inserted */
        if (curr->kind == TIMER_OBJECT && curr->arg.a_obj == src) 
        {
            (void) start_timer(curr->timeout - monstermoves, TIMER_OBJECT,
                               curr->func_index, obj_to_any(dest));
        }
    }
}

/*
 * Find all monster timers and duplicate them for the new monster "dest".
 */
void
mon_split_timers(struct monst *src, struct monst *dest)
{
    timer_element* curr, * next_timer = 0;

    for (curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next; /* things may be inserted */
        if (curr->kind == TIMER_MONSTER && curr->arg.a_monst == src) 
        {
            (void)start_timer(curr->timeout - monstermoves, TIMER_MONSTER,
                curr->func_index, monst_to_any(dest));
        }
    }
}

/*
 * Stop all timers attached to this object.  We can get away with this because
 * all object pointers are unique.
 */
void
obj_stop_timers(struct obj *obj)
{
    timer_element *curr, *prev, *next_timer = 0;

    for (prev = 0, curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next;
        if (curr->kind == TIMER_OBJECT && curr->arg.a_obj == obj) 
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            if (timeout_funcs[curr->func_index].cleanup)
                (void)(*timeout_funcs[curr->func_index].cleanup)(&curr->arg, curr->timeout);
            free((genericptr_t) curr);
        }
        else 
        {
            prev = curr;
        }
    }
    obj->timed = 0;
}

/* This is for the situation where obj has been freed, and timers pointing to it must be removed */
void
obj_remove_timers(struct obj *obj)
{
    timer_element* curr, * prev, * next_timer = 0;

    for (prev = 0, curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next;
        if (curr->kind == TIMER_OBJECT && curr->arg.a_obj == obj) 
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            free((genericptr_t)curr);
        }
        else 
        {
            prev = curr;
        }
    }
}

/*
 * Stop all timers attached to this monster.  We can get away with this because
 * all object pointers are unique.
 */
void
mon_stop_timers(struct monst *mon)
{
    timer_element* curr, * prev, * next_timer = 0;

    for (prev = 0, curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next;
        if (curr->kind == TIMER_MONSTER && curr->arg.a_monst == mon) 
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            if (timeout_funcs[curr->func_index].cleanup)
                (void)(*timeout_funcs[curr->func_index].cleanup)(&curr->arg, curr->timeout);
            free((genericptr_t)curr);
        }
        else 
        {
            prev = curr;
        }
    }
    mon->timed = 0;
}

/* This is for the situation where mon has been freed, and timers pointing to it must be removed */
void
mon_remove_timers(struct monst *mon)
{
    timer_element* curr, * prev, * next_timer = 0;

    for (prev = 0, curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next;
        if (curr->kind == TIMER_MONSTER && curr->arg.a_monst == mon) 
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            free((genericptr_t)curr);
        }
        else 
        {
            prev = curr;
        }
    }
}


/*
 * Check whether object has a timer of type timer_type.
 */
boolean
obj_has_timer(struct obj *object, short timer_type)
{
    int64_t timeout = peek_timer(timer_type, obj_to_any(object));

    return (boolean) (timeout != 0L);
}

/*
 * Check whether object has a timer of type timer_type.
 */
boolean
mon_has_timer(struct monst *mon, short timer_type)
{
    int64_t timeout = peek_timer(timer_type, monst_to_any(mon));

    return (boolean)(timeout != 0L);
}

/*
 * Stop all timers of index func_index at this spot.
 *
 */
void
spot_stop_timers(xchar x, xchar y, short func_index)
{
    timer_element *curr, *prev, *next_timer = 0;
    int64_t where = (((int64_t) x << 16) | ((int64_t) y));

    for (prev = 0, curr = timer_base; curr; curr = next_timer) 
    {
        next_timer = curr->next;
        if (curr->kind == TIMER_LEVEL && curr->func_index == func_index
            && curr->arg.a_long == where) 
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            if (timeout_funcs[curr->func_index].cleanup)
                (void)(*timeout_funcs[curr->func_index].cleanup)(&curr->arg, curr->timeout);
            free((genericptr_t) curr);
        }
        else 
        {
            prev = curr;
        }
    }
}

/*
 * When is the spot timer of type func_index going to expire?
 * Returns 0L if no such timer.
 */
int64_t
spot_time_expires(xchar x, xchar y, short func_index)
{
    timer_element *curr;
    int64_t where = (((int64_t) x << 16) | ((int64_t) y));

    for (curr = timer_base; curr; curr = curr->next) 
    {
        if (curr->kind == TIMER_LEVEL && curr->func_index == func_index
            && curr->arg.a_long == where)
            return curr->timeout;
    }
    return 0L;
}

int64_t
spot_time_left(xchar x, xchar y, short func_index)
{
    int64_t expires = spot_time_expires(x, y, func_index);
    return (expires > 0L) ? expires - monstermoves : 0L;
}

/* Insert timer into the global queue */
static void
insert_timer(timer_element *gnu)
{
    timer_element *curr, *prev;

    for (prev = 0, curr = timer_base; curr; prev = curr, curr = curr->next)
        if (curr->timeout >= gnu->timeout)
            break;

    gnu->next = curr;
    if (prev)
        prev->next = gnu;
    else
        timer_base = gnu;
}

static timer_element *
remove_timer(timer_element **base, short func_index, anything *arg)
{
    timer_element *prev, *curr;

    for (prev = 0, curr = *base; curr; prev = curr, curr = curr->next)
        if (curr->func_index == func_index && curr->arg.a_void == arg->a_void)
            break;

    if (curr) {
        if (prev)
            prev->next = curr->next;
        else
            *base = curr->next;
    }

    return curr;
}

static timer_element*
remove_timer_type(timer_element** base, short func_index)
{
    timer_element* prev, * curr;

    for (prev = 0, curr = *base; curr; prev = curr, curr = curr->next)
        if (curr->func_index == func_index)
            break;

    if (curr) {
        if (prev)
            prev->next = curr->next;
        else
            *base = curr->next;
    }

    return curr;
}

static void
write_timer(int fd, timer_element *timer)
{
    anything arg_save;

    arg_save = zeroany;
    switch (timer->kind) {
    case TIMER_GLOBAL:
    case TIMER_LEVEL:
        /* assume no pointers in arg */
        bwrite(fd, (genericptr_t) timer, sizeof(timer_element));
        break;

    case TIMER_OBJECT:
        if (timer->needs_fixup)
            bwrite(fd, (genericptr_t) timer, sizeof(timer_element));
        else {
            struct obj *found;

            /* replace object pointer with id */
            arg_save.a_obj = timer->arg.a_obj;
            found = find_oid((arg_save.a_obj)->o_id);
            if (found != arg_save.a_obj)
            {
                debugprint("write_timer: func_index=%d", (int) timer->func_index);
                debugprint_obj_identity("write_timer attached", arg_save.a_obj);
                debugprint_obj_identity("write_timer found", found);
                if (!reported_write_timer_mismatch)
                {
                    reported_write_timer_mismatch = TRUE;
                    silent_impossible("write_timer: object timer does not resolve to its object");
                }
            }
            timer->arg = zeroany;
            timer->arg.a_uint = (arg_save.a_obj)->o_id;
            timer->needs_fixup = 1;
            bwrite(fd, (genericptr_t) timer, sizeof(timer_element));
            timer->arg.a_obj = arg_save.a_obj;
            timer->needs_fixup = 0;
        }
        break;

    case TIMER_MONSTER:
        if (timer->needs_fixup)
            bwrite(fd, (genericptr_t) timer, sizeof(timer_element));
        else {
            /* replace monster pointer with id */
            arg_save.a_monst = timer->arg.a_monst;
            timer->arg = zeroany;
            timer->arg.a_uint = (arg_save.a_monst)->m_id;
            timer->needs_fixup = 1;
            bwrite(fd, (genericptr_t) timer, sizeof(timer_element));
            timer->arg.a_monst = arg_save.a_monst;
            timer->needs_fixup = 0;
        }
        break;

    default:
        panic("write_timer");
        break;
    }
}

/*
 * Return TRUE if the object will stay on the level when the level is
 * saved.
 */
boolean
obj_is_local(struct obj *obj)
{
    switch (obj->where) {
    case OBJ_INVENT:
    case OBJ_MIGRATING:
    case OBJ_MAGIC:
        return FALSE;
    case OBJ_FLOOR:
    case OBJ_BURIED:
    case OBJ_ONBILL:
    case OBJ_MEMORY:
        return TRUE;
    case OBJ_CONTAINED:
        return obj_is_local(obj->ocontainer);
    case OBJ_MINVENT:
        return mon_is_local(obj->ocarry);
    case OBJ_FREE:
        impossible("obj_is_local: obj->where is OBJ_FREE (o_id=%u, otyp=%d, corpsenm=%d, timed=%d, lamplit=%d, makingsound=%d, dealloc=%d)",
            obj->o_id, obj->otyp, obj->corpsenm, obj->timed, is_obj_lamplit(obj), is_obj_makingsound(obj), (obj->item_flags & ITEM_FLAGS_DEBUG_DEALLOCATED) != 0);
        return FALSE;
    }
    panic("obj_is_local: obj->where=%d (o_id=%u, otyp=%d, corpsenm=%d, timed=%d, lamplit=%d, makingsound=%d, dealloc=%d)", obj->where,
        obj->o_id, obj->otyp, obj->corpsenm, obj->timed, is_obj_lamplit(obj), is_obj_makingsound(obj), (obj->item_flags & ITEM_FLAGS_DEBUG_DEALLOCATED) != 0);
    return FALSE;
}

/*
 * Return TRUE if obj cannot be recovered by find_oid() after a save/restore
 * cycle, which means any timer, light source, or sound source attached to it
 * must be discarded rather than written to the save file.
 *
 * obj->where == OBJ_FREE is supposed to mean "on no object chain", and the
 * save file is built by walking those chains -- so such an attachment could
 * never be relinked.  But the two facts can disagree: an object may carry a
 * stale OBJ_FREE in 'where' while still being linked into fobj, invent, a
 * container, or a monster's minvent.  In that case the object really is
 * written to the save file and find_oid() really would resolve it, so the
 * attachment must be kept.  Ask find_oid() rather than trusting 'where'.
 *
 * 'funcname' and 'report' only feed the diagnostics; the return value never
 * depends on 'report'.  Callers pass report only on the counting pass so that
 * each problem is reported once per save rather than twice.
 */
boolean
obj_attach_invalid(struct obj *obj, const char *funcname, boolean report)
{
    if (!obj)
    {
        if (report)
            impossible("%s: attached object is null", funcname);
        return TRUE;
    }

    /* checked before anything else: a deallocated obj has already been
       free()d, so walking the object chains with it would only compound
       the problem */
    if ((obj->item_flags & ITEM_FLAGS_DEBUG_DEALLOCATED) != 0)
    {
        if (report)
            impossible("%s: attached object is deallocated (o_id=%u, otyp=%d, corpsenm=%d, timed=%d, lamplit=%d, makingsound=%d)",
                funcname, obj->o_id, obj->otyp, obj->corpsenm, obj->timed, is_obj_lamplit(obj), is_obj_makingsound(obj));
        return TRUE;
    }

    if (obj->where == OBJ_FREE)
    {
        int where = OBJ_FREE;
        int base_where = OBJ_FREE;
        if (find_oid_ex(obj->o_id, &where, &base_where) == obj)
        {
            /* reachable after all: obj->where is stale, the chain is real.
               Keep the attachment, it will relink correctly. */
            if (report)
                impossible("%s: attached object is OBJ_FREE but still on chain %d [base=%d] (o_id=%u, otyp=%d, corpsenm=%d, timed=%d, lamplit=%d, makingsound=%d)",
                    funcname, where, base_where, obj->o_id, obj->otyp, obj->corpsenm, obj->timed, is_obj_lamplit(obj), is_obj_makingsound(obj));
            /* Fix obj->where based on where the object was found */
            obj->where = where;
            return FALSE;
        }

        /* genuinely unreachable, or a different object answers to this o_id;
           relinking would either fail or bind to the wrong object */
        if (report)
            impossible("%s: attached object is OBJ_FREE and unreachable (o_id=%u, otyp=%d, corpsenm=%d, timed=%d, lamplit=%d, makingsound=%d)",
                funcname, obj->o_id, obj->otyp, obj->corpsenm, obj->timed, is_obj_lamplit(obj), is_obj_makingsound(obj));
        return TRUE;
    }

    return FALSE;
}

/*
 * Write one debugprint() line identifying obj for a crash report: its o_id,
 * type and location, the location of its outermost container and the monster
 * carrying that, and its light and timer state.  Numbers only, so that no
 * name the player gave an object or a monster reaches the report.
 */
void
debugprint_obj_identity(const char *tag, struct obj *obj)
{
    struct obj *top;
    int steps = 0, top_where, carrier = -1, tame = 0;

    if (!obj)
    {
        debugprint("%s: none", tag);
        return;
    }

    /* a deallocated obj has already been free()d; its links may be garbage */
    if ((obj->item_flags & ITEM_FLAGS_DEBUG_DEALLOCATED) != 0)
    {
        debugprint("%s: deallocated oid=%u", tag, obj->o_id);
        return;
    }

    /* bounded, so that a container chain that loops cannot hang the report */
    for (top = obj; top->where == OBJ_CONTAINED && top->ocontainer && steps < 32; top = top->ocontainer)
        steps++;

    if (top->where == OBJ_CONTAINED)
        top_where = -2; /* the chain did not end */
    else
    {
        top_where = top->where;
        if (top_where == OBJ_MINVENT && top->ocarry)
        {
            carrier = top->ocarry->mnum;
            tame = is_tame(top->ocarry) ? 1 : 0;
        }
    }

    debugprint("%s: oid=%u otyp=%d where=%d top=%d carrier=%d tame=%d lamplit=%d timed=%d age=%lld",
        tag, obj->o_id, obj->otyp, obj->where, top_where, carrier, tame,
        is_obj_lamplit(obj) ? 1 : 0, (int) obj->timed, (long long) obj->age);
}

/*
 * Number of object timers with func_index attached to obj on the active
 * list.  run_timers() unlinks a timer before calling its function, so a
 * timer that is running is not counted.
 */
static int
count_obj_timers(struct obj *obj, short func_index)
{
    timer_element *curr;
    int cnt = 0;

    for (curr = timer_base; curr; curr = curr->next)
        if (curr->kind == TIMER_OBJECT && !curr->needs_fixup
            && curr->func_index == func_index && curr->arg.a_obj == obj)
            cnt++;

    return cnt;
}

struct oid_entry {
    unsigned o_id;
    struct obj *obj;
};

static int CFDECLSPEC oid_entry_cmp(const genericptr, const genericptr);
static int count_objs_in_chain(struct obj *);
static int collect_objs_in_chain(struct obj *, struct oid_entry *, int, int);

static int CFDECLSPEC
oid_entry_cmp(const genericptr p, const genericptr q)
{
    unsigned a = ((const struct oid_entry *) p)->o_id;
    unsigned b = ((const struct oid_entry *) q)->o_id;

    return (a < b) ? -1 : (a > b) ? 1 : 0;
}

static int
count_objs_in_chain(struct obj *chain)
{
    int cnt = 0;

    for (; chain; chain = chain->nobj)
    {
        cnt++;
        if (Has_contents(chain))
            cnt += count_objs_in_chain(chain->cobj);
    }
    return cnt;
}

static int
collect_objs_in_chain(struct obj *chain, struct oid_entry *arr, int idx, int max)
{
    for (; chain && idx < max; chain = chain->nobj)
    {
        arr[idx].o_id = chain->o_id;
        arr[idx].obj = chain;
        idx++;
        if (Has_contents(chain))
            idx = collect_objs_in_chain(chain->cobj, arr, idx, max);
    }
    return idx;
}

/*
 * Report objects that share an o_id.  The chains walked are exactly those
 * find_oid() searches, because a shared o_id there makes relink_timers() and
 * relink_light_sources() attach every timer and light source with that id to
 * whichever object find_oid() reaches first.
 */
static void
check_shared_object_ids(const char *caller)
{
    struct obj *chains[5];
    struct monst *mchains[3], *mon;
    struct oid_entry *arr;
    int i, n = 0, filled = 0, pairs = 0;

    chains[0] = invent;
    chains[1] = fobj;
    chains[2] = level.buriedobjlist;
    chains[3] = migrating_objs;
    chains[4] = magic_objs;
    mchains[0] = fmon;
    mchains[1] = migrating_mons;
    mchains[2] = mydogs;

    for (i = 0; i < 5; i++)
        n += count_objs_in_chain(chains[i]);
    for (i = 0; i < 3; i++)
        for (mon = mchains[i]; mon; mon = mon->nmon)
            n += count_objs_in_chain(mon->minvent);

    if (n < 2)
        return;

    arr = (struct oid_entry *) alloc((size_t) n * sizeof (struct oid_entry));
    for (i = 0; i < 5; i++)
        filled = collect_objs_in_chain(chains[i], arr, filled, n);
    for (i = 0; i < 3; i++)
        for (mon = mchains[i]; mon; mon = mon->nmon)
            filled = collect_objs_in_chain(mon->minvent, arr, filled, n);

    qsort((genericptr_t) arr, (size_t) filled, sizeof (struct oid_entry), oid_entry_cmp);

    for (i = 1; i < filled; i++)
    {
        if (arr[i].o_id != arr[i - 1].o_id || arr[i].obj == arr[i - 1].obj)
            continue;
        if (pairs < 3)
        {
            debugprint_obj_identity("shared oid a", arr[i - 1].obj);
            debugprint_obj_identity("shared oid b", arr[i].obj);
        }
        pairs++;
    }
    free((genericptr_t) arr);

    if (pairs > 0)
    {
        debugprint("%s: %d shared oid pairs", caller, pairs);
        reported_shared_oid = TRUE;
        silent_impossible("Object ID shared by more than one object");
    }
}

/* Report objects carrying two timers with the same timeout function. */
static void
check_object_timer_pairs(const char *caller)
{
    timer_element *curr, *later;
    int pairs = 0;

    for (curr = timer_base; curr; curr = curr->next)
    {
        if (curr->kind != TIMER_OBJECT || curr->needs_fixup)
            continue;
        for (later = curr->next; later; later = later->next)
        {
            if (later->kind == TIMER_OBJECT && !later->needs_fixup
                && later->func_index == curr->func_index && later->arg.a_obj == curr->arg.a_obj)
            {
                if (pairs < 3)
                {
                    debugprint("%s: timer pair func_index=%d", caller, (int) curr->func_index);
                    debugprint_obj_identity("timer pair", curr->arg.a_obj);
                }
                pairs++;
                break;
            }
        }
    }

    if (pairs > 0)
    {
        debugprint("%s: %d timer pairs", caller, pairs);
        reported_timer_pair = TRUE;
        silent_impossible("Object has two timers of one kind");
    }
}

/*
 * Consistency checks of object identity for crash reports: shared o_ids,
 * two timers of one kind on one object, and object light sources whose
 * o_id leads to another object.  Each check reports at most once per game.
 */
void
object_identity_check(const char *caller)
{
    if (!reported_shared_oid)
        check_shared_object_ids(caller);
    if (!reported_timer_pair)
        check_object_timer_pairs(caller);
    light_source_identity_check(caller);
}

/*
 * Monster counterpart of obj_attach_invalid().  struct monst has no 'where'
 * field, so there is no equivalent of the OBJ_FREE check here; a monster
 * unlinked from fmon and abandoned would still have to be caught on restore.
 */
boolean
mon_attach_invalid(struct monst *mon, const char *funcname, boolean report)
{
    if (!mon)
    {
        if (report)
            impossible("%s: attached monster is null", funcname);
        return TRUE;
    }

    if ((mon->mon_flags & MON_FLAGS_DEBUG_DEALLOCATED) != 0)
    {
        if (report)
            impossible("%s: attached monster is deallocated (m_id=%u, mnum=%d)",
                funcname, mon->m_id, mon->mnum);
        return TRUE;
    }

    return FALSE;
}

/*
 * Return TRUE if the given monster will stay on the level when the
 * level is saved.
 */
static boolean
mon_is_local(struct monst *mon)
{
    struct monst *curr;

    for (curr = migrating_mons; curr; curr = curr->nmon)
        if (curr == mon)
            return FALSE;
    /* `mydogs' is used during level changes, never saved and restored */
    for (curr = mydogs; curr; curr = curr->nmon)
        if (curr == mon)
            return FALSE;
    return TRUE;
}

/*
 * Return TRUE if the timer is attached to something that will stay on the
 * level when the level is saved.
 */
static boolean
timer_is_local(timer_element *timer)
{
    switch (timer->kind) {
    case TIMER_LEVEL:
        return TRUE;
    case TIMER_GLOBAL:
        return FALSE;
    case TIMER_OBJECT:
        return obj_is_local(timer->arg.a_obj);
    case TIMER_MONSTER:
        return mon_is_local(timer->arg.a_monst);
    }
    panic("timer_is_local");
    return FALSE;
}

/*
 * Return TRUE if the thing this timer is attached to could not be found
 * again by relink_timers() after a save/restore cycle, so that writing the
 * timer to the save file would only produce an unrelinkable orphan.  Covers
 * both deallocated and (for objects) unreachable OBJ_FREE attachments.
 *
 * 'report' is passed only on the counting pass of maybe_write_timer(), so
 * that each problem is reported once per save rather than twice.  The return
 * value does not depend on it -- both passes must agree, or the count written
 * to the save file would not match the number of timers that follow it.
 */
static boolean
timer_attach_invalid(timer_element* timer, boolean report)
{
    switch (timer->kind) {
    case TIMER_LEVEL:
        return FALSE;
    case TIMER_GLOBAL:
        return FALSE;
    case TIMER_OBJECT:
        return obj_attach_invalid(timer->arg.a_obj, "maybe_write_timer", report);
    case TIMER_MONSTER:
        return mon_attach_invalid(timer->arg.a_monst, "maybe_write_timer", report);
    }
    return TRUE;
}

/*
 * Part of the save routine.  Count up the number of timers that would
 * be written.  If write_it is true, actually write the timer.
 */
static int
maybe_write_timer(int fd, int range, boolean write_it)
{
    int count = 0;
    timer_element *curr;

    for (curr = timer_base; curr; curr = curr->next)
    {
        /* range-independent, so checked before the range split */
        if (timer_attach_invalid(curr, !write_it))
            continue;

        if (range == RANGE_GLOBAL) {
            /* global timers */

            if (!timer_is_local(curr)) {
                count++;
                if (write_it)
                    write_timer(fd, curr);
            }

        } else {
            /* local timers */

            if (timer_is_local(curr)) {
                count++;
                if (write_it)
                    write_timer(fd, curr);
            }
        }
    }

    return count;
}

/*
 * Save part of the timer list.  The parameter 'range' specifies either
 * global or level timers to save.  The timer ID is saved with the global
 * timers.
 *
 * Global range:
 *      + timeouts that follow the hero (global)
 *      + timeouts that follow obj & monst that are migrating
 *
 * Level range:
 *      + timeouts that are level specific (e.g. storms)
 *      + timeouts that stay with the level (obj & monst)
 */
void
save_timers(int fd, int mode, int range)
{
    timer_element *curr, *prev, *next_timer = 0;
    int count;

    if (perform_bwrite(mode)) {
        if (range == RANGE_GLOBAL)
            bwrite(fd, (genericptr_t) &timer_id, sizeof(timer_id));

        count = maybe_write_timer(fd, range, FALSE);
        bwrite(fd, (genericptr_t) &count, sizeof count);
        (void) maybe_write_timer(fd, range, TRUE);
    }

    if (release_data(mode)) {
        for (prev = 0, curr = timer_base; curr; curr = next_timer) {
            next_timer = curr->next; /* in case curr is removed */

            if (!(!!(range == RANGE_LEVEL) ^ !!timer_is_local(curr))) {
                if (prev)
                    prev->next = curr->next;
                else
                    timer_base = curr->next;
                free((genericptr_t) curr);
                /* prev stays the same */
            } else {
                prev = curr;
            }
        }
    }
}

/*
 * Parameters:
 *   ghostly: restoring from a ghost level
 *   adjust: how much to adjust timeout
 */
/*
 * Pull in the structures from disk, but don't recalculate the object and
 * monster pointers.
 */
void
restore_timers(int fd, int range, boolean ghostly, int64_t adjust)
{
    int count;
    timer_element *curr;
    //debugprint("restore_timers");

    if (range == RANGE_GLOBAL)
        mread(fd, (genericptr_t) &timer_id, sizeof timer_id);

    /* restore elements */
    mread(fd, (genericptr_t) &count, sizeof count);
    while (count-- > 0) {
        curr = (timer_element *) alloc(sizeof(timer_element));
        mread(fd, (genericptr_t) curr, sizeof(timer_element));
        if (ghostly)
            curr->timeout += adjust;
        insert_timer(curr);
    }
}

void
reset_timers(void)
{
    timer_element* curr, * next_timer = 0;

    for (curr = timer_base; curr; curr = next_timer) {
        next_timer = curr->next; /* in case curr is removed */
        free((genericptr_t)curr);
        /* prev stays the same */
    }

    timer_base = 0;
    timer_id = 1;
    reported_shared_oid = FALSE;
    reported_timer_pair = FALSE;
    reported_start_timer_pair = FALSE;
    reported_write_timer_mismatch = FALSE;
}

/* to support '#stats' wizard-mode command */
void
timer_stats(const char *hdrfmt, char *hdrbuf, int64_t *count, size_t *size)
{
    timer_element *te;

    Sprintf(hdrbuf, hdrfmt, (int64_t) sizeof (timer_element));
    *count = *size = 0L;
    for (te = timer_base; te; te = te->next) {
        ++*count;
        *size += sizeof *te;
    }
}

/*
 * Return TRUE if the timer_element's fields look inconsistent with a
 * validly-written timer, suggesting save-file corruption rather than a
 * one-off logic bug such as a stale needs_fixup flag on a level/global
 * timer.
 *
 * The checks are conservative: any single field being out of its valid
 * range is enough to flag the whole struct.  This is called only after
 * the kind has already been found unexpected, so a FALSE here means
 * "the rest of the struct looks fine, probably just a flag error".
 */
static boolean
timer_looks_corrupt(timer_element *timer)
{
    if (timer->kind < 0 || timer->kind >= MAX_TIMER_TYPES)
        return TRUE;
    if (timer->func_index < 0 || timer->func_index >= NUM_TIME_FUNCS)
        return TRUE;
    if (timer->needs_fixup != 0 && timer->needs_fixup != 1)
        return TRUE;
    return FALSE;
}

/* reset all timers that are marked for reseting
 *
 * A timer whose object or monster cannot be found refers to something that
 * is not in the save file at all, so there is nothing to relink it to.  Such
 * a timer is dropped with an impossible() rather than a panic(): the timer is
 * worthless either way, but a panic here leaves the whole save file
 * permanently unloadable (and, since panic() does not return, it also skips
 * the backup-savefile fallback in load_saved_game()).  Dropping it loses
 * nothing observable and lets the rest of the game come back.
 *
 * Dropped timers are only unlinked and freed -- the cleanup callback is not
 * run and obj->timed / mon->timed are not decremented, because there is no
 * object or monster left to clean up or decrement.  This matches what
 * reset_timers() and save_timers()'s release_data pass do.
 */
void
relink_timers(boolean ghostly)
{
    timer_element *curr, *prev, *next_timer;
    unsigned nid;
    boolean drop_it;

    for (prev = 0, curr = timer_base; curr; curr = next_timer)
    {
        next_timer = curr->next; /* in case curr is removed */
        drop_it = FALSE;

        if (curr->needs_fixup)
        {
            if (curr->kind == TIMER_OBJECT)
            {
                nid = 0;
                if (ghostly)
                {
                    if (!lookup_id_mapping(curr->arg.a_uint, &nid))
                    {
                        impossible("relink_timers: no id mapping for o_id %u (func_index=%d)",
                            curr->arg.a_uint, (int) curr->func_index);
                        drop_it = TRUE;
                    }
                }
                else
                    nid = curr->arg.a_uint;

                if (!drop_it)
                {
                    curr->arg.a_obj = find_oid(nid);
                    if (!curr->arg.a_obj)
                    {
                        impossible("relink_timers: cant find o_id %u (func_index=%d, ghostly=%d)",
                            nid, (int) curr->func_index, (int) ghostly);
                        drop_it = TRUE;
                    }
                    else
                    {
                        curr->needs_fixup = 0;
                    }
                }
            }
            else if (curr->kind == TIMER_MONSTER)
            {
                nid = 0;
                if (ghostly)
                {
                    if (!lookup_id_mapping(curr->arg.a_uint, &nid))
                    {
                        impossible("relink_timers: no id mapping for m_id %u (func_index=%d)",
                            curr->arg.a_uint, (int) curr->func_index);
                        drop_it = TRUE;
                    }
                }
                else
                    nid = curr->arg.a_uint;

                if (!drop_it)
                {
                    curr->arg.a_monst = find_mid_ew(nid);
                    if (!curr->arg.a_monst)
                    {
                        impossible("relink_timers: cant find m_id %u (func_index=%d, ghostly=%d)",
                            nid, (int) curr->func_index, (int) ghostly);
                        drop_it = TRUE;
                    }
                    else
                    {
                        curr->needs_fixup = 0;
                    }
                }
            }
            else if (curr->kind == TIMER_LEVEL || curr->kind == TIMER_GLOBAL)
            {
                /* Valid kind that carries no pointer to fix up --
                   needs_fixup should never be set on these.  Check
                   whether the rest of the struct looks sane: if it
                   does, this is just a stale flag; if not, the struct
                   was likely read at the wrong offset or is corrupt. */
                if (restoring && timer_looks_corrupt(curr))
                {
                    set_panic_handling(3, TRUE);
                    panic("relink_timers: level/global timer looks corrupt: kind=%d (%s), needs_fixup=%d, ghostly=%d, func_index=%d, tid=%llu, timeout=%lld, monstermoves=%lld, arg.a_uint=%u",
                        (int) curr->kind, kind_name(curr->kind), (int) curr->needs_fixup,
                        (int) ghostly, (int) curr->func_index, (unsigned long long) curr->tid,
                        (long long) curr->timeout, (long long) monstermoves, curr->arg.a_uint);
                    return;
                }
                impossible("relink_timers: unexpected needs_fixup on kind %d (%s), ghostly=%d, func_index=%d, tid=%llu, timeout=%lld, arg.a_uint=%u",
                    (int) curr->kind, kind_name(curr->kind),
                    (int) ghostly, (int) curr->func_index, (unsigned long long) curr->tid,
                    (long long) curr->timeout, curr->arg.a_uint);
                curr->needs_fixup = 0;
            }
            else
            {
                /* kind is outside the valid range -- the struct is
                   garbage, not just a flag error */
                if (restoring)
                {
                    set_panic_handling(3, TRUE);
                    panic("relink_timers: garbage kind %d (%s) with needs_fixup=%d, ghostly=%d, func_index=%d, tid=%llu, timeout=%lld, monstermoves=%lld, arg.a_uint=%u",
                        (int) curr->kind, kind_name(curr->kind), (int) curr->needs_fixup,
                        (int) ghostly, (int) curr->func_index, (unsigned long long) curr->tid,
                        (long long) curr->timeout, (long long) monstermoves, curr->arg.a_uint);
                    return;
                }
                impossible("relink_timers: garbage kind %d (%s) with needs_fixup=%d, ghostly=%d, func_index=%d, tid=%llu, timeout=%lld, monstermoves=%lld, arg.a_uint=%u",
                    (int) curr->kind, kind_name(curr->kind), (int) curr->needs_fixup,
                    (int) ghostly, (int) curr->func_index, (unsigned long long) curr->tid,
                    (long long) curr->timeout, (long long) monstermoves, curr->arg.a_uint);
                drop_it = TRUE;
            }
        }

        if (drop_it)
        {
            if (prev)
                prev->next = curr->next;
            else
                timer_base = curr->next;
            free((genericptr_t) curr);
            /* prev stays the same */
        }
        else
            prev = curr;
    }
}

/*
 * Timeout callback for for objects that are making noise.
 */
int
make_sound_object(anything *arg, int64_t timeout)
{
    if (!arg && timeout)
    {
        /* Do nothing */
    }

    return FALSE;
}

/*
 * Cleanup an object making sound if timer stopped.
 */
static int
cleanup_sound(anything *arg, int64_t expire_time)
{
    struct obj* obj = arg->a_obj;
    if (!is_obj_makingsound(obj))
    {
        impossible("cleanup_sound: obj %s not making sound", xname(obj));
        return FALSE;
    }

    del_sound_source(SOUNDSOURCE_OBJECT, obj_to_any(obj));

    /* restore unused time */
    obj->age += expire_time - monstermoves;

    set_obj_makingsound(obj, 0);

    if (obj->where == OBJ_INVENT)
        update_inventory();
    return FALSE;
}

void
property_expiry_message(int propidx, boolean was_flying)
{
    switch (propidx)
    {
    case REFLECTING:
        if (!Reflecting)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels less reflecting than before.");
        }
        break;
    case FIRE_IMMUNITY:
        if (!Fire_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to burning than before.");
        }
        break;
    case COLD_IMMUNITY:
        if (!Cold_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to frostbites than before.");
        }
        break;
    case SHOCK_IMMUNITY:
        if (!Shock_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to electricity than before.");
        }
        break;
    case IMPROVED_FIRE_RESISTANCE:
        if (!Improved_fire_resistance && !Fire_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to burning than before.");
        }
        break;
    case IMPROVED_COLD_RESISTANCE:
        if (!Improved_cold_resistance && !Cold_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to frostbites than before.");
        }
        break;
    case IMPROVED_SHOCK_RESISTANCE:
        if (!Improved_shock_resistance && !Shock_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to electricity than before.");
        }
        break;
    case FIRE_RESISTANCE:
        if (!Fire_resistance && !Improved_fire_resistance && !Fire_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to burning than before.");
        }
        break;
    case COLD_RESISTANCE:
        if (!Cold_resistance && !Improved_cold_resistance && !Cold_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to frostbites than before.");
        }
        break;
    case SHOCK_RESISTANCE:
        if (!Shock_resistance && !Improved_shock_resistance && !Shock_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to electricity than before.");
        }
        break;
    case DISINTEGRATION_RESISTANCE:
        if (!Disint_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "body feels less firm than before.");
        }
        break;
    case POISON_RESISTANCE:
        if (!Poison_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less healthy than before.");
        }
        break;
    case ACID_IMMUNITY:
        if (!Acid_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to acid than before.");
        }
        break;
    case IMPROVED_ACID_RESISTANCE:
        if (!Improved_acid_resistance && !Acid_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to acid than before.");
        }
        break;
    case ACID_RESISTANCE:
        if (!Acid_resistance && !Improved_acid_resistance && !Acid_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to acid than before.");
        }
        break;
    case STONE_RESISTANCE:
        if (!Stone_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less limber than before.");
            check_wielded_cockatrice(FALSE, FALSE, TRUE);
        }
        break;
    case DRAIN_RESISTANCE:
        if (!Drain_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel more suspectible to draining than before.");
        }
        break;
    case SICK_RESISTANCE:
        if (!Sick_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel like you might be catching a cold easier now.");
        }
        break;
    case INVULNERABLE:
        if (!Invulnerable)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels more prone to damage than before.");
        }
        break;
    case ANTIMAGIC:
        if (!Antimagic)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less protected from magic.");
        }
        break;
    case MAGIC_MISSILE_IMMUNITY:
        if (!Magic_missile_immunity)
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less protected from magic missiles.");
        break;
    case IMPROVED_MAGIC_MISSILE_RESISTANCE:
        if (!Improved_magic_missile_resistance && !Magic_missile_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less protected from magic missiles.");
        }
        break;
    case MAGIC_MISSILE_RESISTANCE:
        if (!Magic_missile_resistance && !Improved_magic_missile_resistance && !Magic_missile_immunity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less protected from magic missiles.");
        }
        break;
    case CANCELLED:
        if (!Cancelled)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic is flowing more normally.");
        }
        break;
    case CANCELLATION_RESISTANCE:
        /* Nothing intentionally */
        break;
    case THREE_FOURTHS_MAGIC_RESISTANCE:
        if (!Three_fourths_magic_resistance && !Half_magic_resistance && !One_fourth_magic_resistance && !No_magic_resistance)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is working more properly.");
        }
        break;
    case HALVED_MAGIC_RESISTANCE:
        if (!Half_magic_resistance && !One_fourth_magic_resistance && !No_magic_resistance)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is working more properly.");
        }
        break;
    case ONE_FOURTH_MAGIC_RESISTANCE:
        if (!One_fourth_magic_resistance && !No_magic_resistance)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is working more properly.");
        }
        break;
    case NO_MAGIC_RESISTANCE:
        if (!No_magic_resistance)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel your magic resistance is working more properly.");
        }
        break;
    case FEARFUL:
        if (!Fearful)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "regain your composure.");
        }
        break;
    case SUMMON_FORBIDDEN:
        if (!Summon_forbidden)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel summoning is working properly again.");
        }
        break;
    case CHARMED:
        if (!Charmed_or_controlled)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "own motivations make more sense to you now.");
        }
        break;
    case UNDEAD_CONTROL:
        if (!Charmed_or_controlled)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "are more in control of your own actions.");
        }
        break;
    case DEATH_RESISTANCE:
        if (!Death_resistance)
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "soul's silver cord feels thinner than before.");
        break;
    case CHARM_RESISTANCE:
        if (!Charm_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less certain of your own motivations.");
        }
        break;
    case FEAR_RESISTANCE:
        if (!Fear_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less courageous.");
        }
        break;
    case MIND_SHIELDING:
        if (!Mind_shielding)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "unprotected from mental attacks, control, and detection.");
        }
        break;
    case LYCANTHROPY_RESISTANCE:
        if (!Lycanthropy_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel that your immunity to lycanthropy is gone.");
        }
        break;
    case CURSE_RESISTANCE:
        if (!Curse_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less protected from curses.");
        }
        break;
    case LIFESAVED:
        if (!Lifesaved)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel more mortal than before.");
        }
        break;
    case DETECT_MONSTERS:
        if (!Detect_monsters)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less sensitive to the presence of monsters than before.");
        }
        see_monsters();
        break;
    case BLIND_TELEPATHY:
        if (!Blind_telepat)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less telepathic when blind.");
        }
        see_monsters();
        break;
    case TELEPAT:
        if (!Unblind_telepat)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less telepathic.");
        }
        see_monsters();
        break;
    case XRAY_VISION:
        if (!Astral_vision && !XRay_vision)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "can no longer see through walls.");
        }
        see_monsters();
        break;
    case ASTRAL_VISION:
        if (!Astral_vision)
        {
            if (XRay_vision)
            {
                play_sfx_sound(SFX_PROTECTION_END_WARNING);
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "The range of your vision through walls becomes shorter.");
            }
            else
            {
                play_sfx_sound(SFX_PROTECTION_END_WARNING);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "can no longer see through walls.");
            }
        }
        see_monsters();
        break;
    case TRUE_SEEING:
        if (!True_seeing)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "sight has become mundane.");
        }
        see_monsters();
        break;
    case WATER_WALKING:
        if (!Wwalking)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less able to walk on water.");
        }
        break;
    case MAGICAL_BREATHING:
        if (!EMagical_breathing && !HMagical_breathing)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less able to breathe in water.");
        }
        break;
    case DISPLACED:
        if (!Displaced)
        {
            play_sfx_sound(SFX_VANISHES_IN_PUFF_OF_SMOKE);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "mirror image vanishes.");
        }
        break;
    case CONFLICT:
        if (!Conflict)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "neighborhood feels less quarrelsome than before.");
        }
        break;
    case MAGICAL_PROTECTION:
        if (!Magical_protection)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less protected than before.");
        }
        break;
    case MAGICAL_SHIELDING:
        if (!Magical_shielding)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less shielded than before.");
        }
        break;
    case MAGICAL_BARKSKIN:
        if (!Magical_barkskin)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels less bark-like than before.");
        }
        break;
    case MAGICAL_STONESKIN:
        if (!Magical_stoneskin)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels less stone-like than before.");
        }
        break;
    case BISECTION_RESISTANCE:
        if (!Bisection_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels less steel-like than before.");
        }
        break;
    case TITAN_STRENGTH:
        if (!Titan_strength)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less strong than before.");
        }
        break;
    case DIVINE_ENDURANCE:
        if (!Divine_endurance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel you have less endurance than before.");
        }
        break;
    case DIVINE_DEXTERITY:
        if (!Divine_dexterity)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less dexterous than before.");
        }
        break;
    case DIVINE_INTELLECT:
        if (!Divine_intellect)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less smart than before.");
        }
        break;
    case DIVINE_WISDOM:
        if (!Divine_wisdom)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel you have less common sense than before.");
        }
        break;
    case DIVINE_CHARISMA:
        if (!Divine_charisma)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "feel less charming than before.");
        }
        break;
    case FAST:
        if (!Lightning_fast && !Super_fast && !Ultra_fast && !Very_fast && !Fast)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less quick than before.");
        }
        break;
    case VERY_FAST:
        if (!Lightning_fast && !Super_fast && !Ultra_fast && !Very_fast)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%sless quick than before.",
                Fast ? "a bit " : "");
        }
        break;
    case ULTRA_FAST:
        if (!Lightning_fast && !Super_fast && !Ultra_fast)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%sless quick than before.",
                Very_fast || Fast ? "a bit " : "");
        }
        break;
    case SUPER_FAST:
        if (!Lightning_fast && !Super_fast)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%sless quick than before.",
                Ultra_fast || Very_fast || Fast ? "a bit " : "");
        }
        break;
    case LIGHTNING_FAST:
        if (!Lightning_fast)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%sless quick than before.",
                Super_fast || Ultra_fast || Very_fast || Fast ? "a bit " : "");
        }
        break;
    case SLOWED:
        if (!Slowed)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "yourself speed up%s.",
                Very_fast || Ultra_fast || Super_fast || Lightning_fast ? " a lot" : Fast ? "" : " a bit");
        }
        break;
    case HEROISM:
        if (!Super_heroism && !Heroism)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "less heroic than before.");
        }
        break;
    case SUPER_HEROISM:
        if (!Super_heroism)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "%sless heroic than before.",
                Heroism ? "a bit " : "");
        }
        break;
    case RAPID_REGENERATION:
        if (!Divine_regeneration && !Rapidest_regeneration && !Rapider_regeneration && !Rapid_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are healing %sless rapidly than before.",
                Regeneration ? "" : "much ");
        }
        break;
    case RAPIDER_REGENERATION:
        if (!Divine_regeneration && !Rapidest_regeneration && !Rapider_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are healing %sless rapidly than before.",
                Rapid_regeneration || Regeneration ? "" : "much ");
        }
        break;
    case RAPIDEST_REGENERATION:
        if (!Divine_regeneration && !Rapidest_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are healing %sless rapidly than before.",
                Rapider_regeneration || Rapid_regeneration || Regeneration ? "" : "much ");
        }
        break;
    case DIVINE_REGENERATION:
        if (!Divine_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are healing %sless rapidly than before.",
                Rapidest_regeneration || Rapider_regeneration || Rapid_regeneration || Regeneration ? "" : "much ");
        }
        break;
    case RAPID_ENERGY_REGENERATION:
        if (!Rapidest_energy_regeneration && !Rapider_energy_regeneration && !Rapid_energy_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are gaining mana %sless rapidly than before.",
                Energy_regeneration ? "" : "much ");
        }
        break;
    case RAPIDER_ENERGY_REGENERATION:
        if (!Rapidest_energy_regeneration && !Rapider_energy_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are gaining mana %sless rapidly than before.",
                Rapid_energy_regeneration || Energy_regeneration ? "" : "much ");
        }
        break;
    case RAPIDEST_ENERGY_REGENERATION:
        if (!Rapidest_energy_regeneration)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "you are gaining mana %sless rapidly than before.",
                Rapider_energy_regeneration || Rapid_energy_regeneration || Energy_regeneration ? "" : "much ");
        }
        break;
    case WOUNDING_RESISTANCE:
        if (!Wounding_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "vulnerable to wounding!");
        }
        break;
    case CRAZED:
        if (!Crazed)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "more sane than before!");
        }
        break;
    case SILENCED:
        if (!Silenced)
        {
            play_sfx_sound(SFX_NEGATIVE_EFFECT_ENDED);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "can speak again!");
        }
        break;

    case INVISIBILITY:
    case INVISIBILITY_FROM_SPELL:
        newsym(u.ux, u.uy);
        if (!Invis && !Blocks_Invisibility && !Blind) {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You(!Can_see_invisible
                ? "are no longer invisible."
                : "can no longer see through yourself.");
            stop_occupation();
        }
        break;
    case SEE_INVISIBLE:
        set_mimic_blocking(); /* do special mimic handling */
        see_monsters();       /* make invis mons appear */
        newsym(u.ux, u.uy);   /* make self appear */
        stop_occupation();
        if (!Can_see_invisible)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are no longer able to see invisibile monsters.");
        }
        break;
    case LEVITATION:
        (void)float_down(I_SPECIAL | TIMEOUT, 0L);
        break;
    case LEVITATION_FROM_SPELL:
        /* lands only if nothing else keeps the hero up */
        (void)float_down(0L, 0L);
        break;
    case FLYING:
        /* timed Flying is via #wizintrinsic only */
        if (was_flying && !Flying) {
            context.botl = context.botlx = 1;
            You_ex(ATR_NONE, CLR_MSG_ATTENTION, "land.");
            spoteffects(TRUE);
        }
        break;
    case WARN_OF_MON:
        /* timed Warn_of_mon is via #wizintrinsic only */
        if (!Warn_of_mon) {
            context.warntype.speciesidx = NON_PM;
            if (context.warntype.species) {
                play_sfx_sound(SFX_PROTECTION_END_WARNING);
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are no longer warned about %s.",
                    makeplural(context.warntype.species->mname));
                context.warntype.species = (struct permonst*)0;
            }
        }
        break;
    case WARN_UNDEAD:
    case WARN_DEMON:
    case WARN_ORC:

    case WARN_TROLL:
    case WARN_GIANT:
    case WARN_DRAGON:

    case WARN_ELF:
    case WARN_DWARF:
    case WARN_GNOLL:

    case WARN_HUMAN:
    case WARN_LYCANTHROPE:
    case WARN_ANGEL:

    case WARN_OGRE:
    case WARN_GNOME:
        break;
    case PASSES_WALLS:
    case PASSES_WALLS_FROM_SPELL:
        if (!Passwall) {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            if (stuck_in_wall())
                You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "hemmed in again.");
            else
                pline_ex(ATR_NONE, CLR_MSG_ATTENTION, "You're back to your %s self again.",
                    !Upolyd ? "normal" : "unusual");
        }
        break;
    case LEVITATION_INVOCATION:
    case PASSES_WALLS_INVOCATION:
        spell_invocation_expired(propidx);
        break;
    case SLEEPING:
        if (!Sleeping)
        {
            u.usleep = 0;
            if (Paralyzed_or_immobile)
                You_ex(ATR_NONE, CLR_MSG_NEGATIVE, "wake up but still cannot move!");
            else
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "wake up!");
        }
        break;
    case UNDEAD_IMMOBILITY:
    case PARALYZED:
        if (!Paralyzed_or_immobile)
        {
            if (Sleeping)
                You_ex(ATR_NONE, CLR_MSG_ATTENTION, "are no longer paralyzed but still asleep!");
            else if (nolimbs(youmonst.data))
                You_ex(ATR_NONE, CLR_MSG_SUCCESS, "are no longer paralyzed");
            else
                Your_ex(ATR_NONE, CLR_MSG_SUCCESS, "limbs are moving again!");
        }
        break;
    case SLIME_RESISTANCE:
        if (!Slime_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            Your_ex(ATR_NONE, CLR_MSG_ATTENTION, "skin feels less fiery than before.");
        }
        break;
    case POLYMORPH_RESISTANCE:
        if (!Polymorph_resistance)
        {
            play_sfx_sound(SFX_PROTECTION_END_WARNING);
            You_feel_ex(ATR_NONE, CLR_MSG_ATTENTION, "more prone to change than before.");
        }
        break;
    default:
        break;
    }
}


/*timeout.c*/
