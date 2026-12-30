/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    cmd.c    $NHDT-Date: 1557088405 2019/05/05 20:33:25 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.333 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2013. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"
#include "lev.h"
#include "func_tab.h"
#include <math.h>

/* Macros for meta and ctrl modifiers:
 *   M and C return the meta/ctrl code for the given character;
 *     e.g., (C('c') is ctrl-c
 */
#ifndef M
#ifndef NHSTDC
#define M(c) (0x80 | (c))
#else
#define M(c) ((c) - 128)
#endif /* NHSTDC */
#endif

#ifndef C
#define C(c) (0x40 & (c) ? 0x1f & (c) : (0x80 | (0x1f & (c))))
#endif

#define unctrl(c) ((((c) & 0xE0) == 0) ? (0x60 | (c)) : (((c) & 0x80) != 0 && ((c) & 0x40) == 0) ? (0x20 | (0x7f & (c))) : (c))
#define unmeta(c) (0x7f & (c))


#ifdef ALTMETA
static boolean alt_esc = FALSE;
#endif
static boolean escape_sequence_key_start_allowed = FALSE;
static NEARDATA int last_multi;

struct cmd Cmd = { 0 }; /* flag.h */

extern const char *hu_stat[];  /* hunger status from eat.c */
extern const char *enc_stat[]; /* encumbrance status from botl.c */

#ifdef UNIX
/*
 * Some systems may have getchar() return EOF for various reasons, and
 * we should not quit before seeing at least NR_OF_EOFS consecutive EOFs.
 */
#if defined(SYSV) || defined(DGUX) || defined(HPUX)
#define NR_OF_EOFS 20
#endif
#endif

#define CMD_TRAVEL (char) 0xFC //(Meta-0x7C) //0x90
#define CMD_CLICKLOOK (char) 0xFD //(Meta-0x7D) //0x8F
#define CMD_TRAVEL_ATTACK (char) 0xFE //(Meta-0x7E)
#define CMD_TRAVEL_WALK (char) 0xFB //(Meta-0x7B)
#define CMD_CLICKFIRE (char) 0xE0 //(Meta-0x60)
#define CMD_CLICKCAST (char) 0xDE //(Meta-0x5E)
#define CMD_CLICKZAP (char) 0xDD //(Meta-0x5D)
#define CMD_CLICKPOLE (char) 0xDC //(Meta-0x5C)
 /* Meta-DB available */

#ifdef DEBUG
extern int wiz_debug_cmd_bury(void);
#endif

#ifdef DUMB /* stuff commented out in extern.h, but needed here */
extern int doapply(void);            /**/
extern int dorub(void);              /**/
extern int dojump(void);             /**/
extern int doextlist(void);          /**/
extern int enter_explore_mode(void); /**/
extern int dodrop(void);             /**/
extern int doddrop(void);            /**/
extern int dodropmany(void);         /**/
extern int doautostash(void);        /**/
extern int dodown(void);             /**/
extern int doup(void);               /**/
extern int donull(void);             /**/
extern int dowipe(void);             /**/
extern int docallcnd(void);          /**/
extern int dotakeoff(void);          /**/
extern int doremring(void);          /**/
extern int dowear(void);             /**/
extern int doputon(void);            /**/
extern int doddoremarm(void);        /**/
extern int ddowear(void);            /**/
extern int dokick(void);             /**/
extern int dofire(void);             /**/
extern int dothrow(void);            /**/
extern int doeat(void);              /**/
extern int done2(void);              /**/
extern int vanquished(void);         /**/
extern int doengrave(void);          /**/
extern int dopickup(void);           /**/
extern int ddoinv(void);             /**/
extern int dotypeinv(void);          /**/
extern int dolook(void);             /**/
extern int doprgold(void);           /**/
extern int doprwep(void);            /**/
extern int doprarm(void);            /**/
extern int doprring(void);           /**/
extern int dopramulet(void);         /**/
extern int doprtool(void);           /**/
extern int dosuspend(void);          /**/
extern int doforce(void);            /**/
extern int doopen(void);             /**/
extern int doclose(void);            /**/
extern int dosh(void);               /**/
extern int dodiscovered(void);       /**/
extern int doclassdisco(void);       /**/
extern int doset(void);              /**/
extern int dotogglepickup(void);     /**/
extern int dotoggledecorations(void);/**/
extern int dowhatis(void);           /**/
extern int doquickwhatis(void);      /**/
extern int dowhatdoes(void);         /**/
extern int dohelp(void);             /**/
extern int dohistory(void);          /**/
extern int doloot(void);             /**/
extern int dodrink(void);            /**/
extern int dodip(void);              /**/
extern int dosacrifice(void);        /**/
extern int dopray(void);             /**/
extern int dotip(void);              /**/
extern int doturn(void);             /**/
extern int doredraw(void);           /**/
extern int doread(void);             /**/
extern int dosave(void);             /**/
extern int dosearch(void);           /**/
extern int doidtrap(void);           /**/
extern int dopay(void);              /**/
extern int dosit(void);              /**/
extern int dotalk(void);             /**/
extern int docast(void);             /**/
extern int dovspell(void);           /**/
extern int dosortspell(void);        /**/
extern int dotelecmd(void);          /**/
extern int dountrap(void);           /**/
extern int doversion(void);          /**/
extern int doextversion(void);       /**/
extern int doswapweapon(void);       /**/
extern int dowield(void);            /**/
extern int dowieldquiver(void);      /**/
extern int dounwield(void);          /**/
extern int dostash(void);            /**/
extern int dostashfloor(void);       /**/
extern int dozap(void);              /**/
extern int doorganize(void);         /**/
#endif /* DUMB */

#ifdef ANDROID
extern void quit_possible(void);
#endif

static int (*timed_occ_fn)(void);

static int dosuspend_core(void);
static int dosh_core(void);
static int doherecmdmenu(void);
static int dotherecmdmenu(void);
static int doprev_message(void);
static int dolight(void);
static int timed_occupation(void);
static int doextcmd(void);
static int dotravel(void);
static int doface(void);
static int doengage(void);
static int doterrain(void);
static int wiz_wish(void);
static int wiz_identify(void);
static int wiz_intrinsic(void);
static int wiz_map(void);
static int wiz_makemap(void);
static int wiz_files(void);
static int wiz_genesis(void);
static int wiz_where(void);
static int wiz_detect(void);
#if defined(DEBUG)
static int wiz_panic(void);
static int wiz_crashtest(void);
static int wiz_debug(void);
static int wiz_deleteitem(void);
#endif
static int wiz_polyself(void);
static int wiz_level_tele(void);
static int wiz_level_change(void);
static int wiz_show_seenv(void);
static int wiz_show_vision(void);
static int wiz_smell(void);
static int wiz_intrinsic(void);
static int wiz_show_wmodes(void);
static void wiz_map_levltyp(void);
#if !defined(GNH_MOBILE) && defined(DEBUG)
static int wiz_save_monsters(void);
static int wiz_save_tiledata(void);
static int wiz_count_tiles(void);
static int wiz_save_glyph2tiles(void);
static int wiz_save_quest_texts(void);
#endif
static void wiz_levltyp_legend(void);
#if defined(__BORLANDC__) && !defined(_WIN32)
extern void show_borlandc_stats(winid);
#endif
#ifdef DEBUG_MIGRATING_MONS
static int wiz_migrate_mons(void);
#endif
static size_t size_monst(struct monst *, boolean);
static size_t size_obj(struct obj *);
static void count_obj(struct obj *, int64_t *, size_t *,
                                  boolean, boolean);
static void obj_chain(winid, const char *, struct obj *,
                                  boolean, int64_t *, size_t *);
static void mon_invent_chain(winid, const char *, struct monst *,
                                         int64_t *, size_t *);
static void mon_chain(winid, const char *, struct monst *,
                                  boolean, int64_t *, size_t *);
static void contained_stats(winid, const char *, int64_t *, size_t *);
static void misc_stats(winid, int64_t *, size_t *);
static int wiz_show_stats(void);
static boolean accept_menu_prefix(int (*)(void));
static int wiz_rumor_check(void);
static int doattributes(void);
static int dopolyformstatistics(void);
static int doviewpetstatistics(struct monst*);
static void clear_available_ability_list(void);

static void enlght_out(const char *, int);
static void enlght_line(const char *, const char *, const char *,
                                    const char *, boolean);
static char *enlght_combatinc(const char *, int, int, char *);
static void enlght_halfdmg(int, int);
static boolean walking_on_water(void);
static boolean cause_known(int);
static char *attrval(int, int, char *);
static void background_enlightenment(int, int);
static void basics_enlightenment(int, int);
static void game_enlightenment(int, int);
static void characteristics_enlightenment(int, int);
static void one_characteristic(int, int, int);
static boolean innate_attribute_value_hidden(int, int);
static void attribute_loss_line(int, int, int, int);
static void losses_enlightenment(int, int);
static void status_enlightenment(int, int);
static void known_properties_enlightenment(void);
static void attributes_enlightenment(int, int);

static void add_herecmd_menuitem(winid, int (*)(void),
                                             const char *);
static char here_cmd_menu(boolean);
static char there_cmd_menu(boolean, int, int);
static char *parse(void);
static void show_direction_keys(winid, char, boolean);
static boolean help_dir(char, int, const char *);
static void add_command_menu_items(winid, int);
static void check_gui_special_effect(void);
static int print_monster_abilities(winid, int);
static int print_steed_abilities(winid, int);
static void print_weapon_skill_line_core(enum p_skills, boolean, int);
static void print_weapon_skill_line(struct obj*, boolean, int);

static const char *readchar_queue = "";
static coord clicklook_cc;
static coord clickpole_cc;
static boolean special_effect_shown = FALSE;

static int
doprev_message(void)
{
    return nh_doprev_message();
}

/* Count down by decrementing multi */
static int
timed_occupation(void)
{
    (*timed_occ_fn)();
    if (multi > 0)
        multi--;
    return multi > 0;
}

/* If you have moved since initially setting some occupations, they
 * now shouldn't be able to restart.
 *
 * The basic rule is that if you are carrying it, you can continue
 * since it is with you.  If you are acting on something at a distance,
 * your orientation to it must have changed when you moved.
 *
 * The exception to this is taking off items, since they can be taken
 * off in a number of ways in the intervening time, screwing up ordering.
 *
 *      Currently:      Take off all armor.
 *                      Picking Locks / Forcing Chests.
 *                      Setting traps.
 */
void
reset_occupations(void)
{
    reset_remarm();
    reset_pick();
    reset_trapset();
}

/* values last sent with update_status_button, indexed by status_button_types */
static int last_status_button_values[MAX_STATUS_BUTTONS] = { 0 };

void
reset_cmd(void)
{
    memset((genericptr_t)last_status_button_values, 0, sizeof(last_status_button_values));
}

/* If a time is given, use it to timeout this function, otherwise the
 * function times out by its own means.
 */
void
set_occupation(int (*fn)(void), const char *txt, int attr, int color, enum object_soundset_types soundset_id, enum object_occupation_types occ_type, enum occupation_sound_types sound_type, int xtime)
{
    if (xtime) 
    {
        occupation = timed_occupation;
        timed_occ_fn = fn;
    } 
    else
        occupation = fn;

    occtxt = txt;
    occattr = attr;
    occclr = color;
    occtime = 0;
    occsoundset = soundset_id;
    occtyp = occ_type;
    if (soundset_id > 0)
    {
        if(sound_type < MAX_OCCUPATION_SOUND_TYPES)
            play_occupation_immediate_sound(soundset_id, occ_type, sound_type);

        start_occupation_ambient_sound(soundset_id, occ_type);
    }
    return;
}

static char popch(void);

/* Provide a means to redo the last command.  The flag `in_doagain' is set
 * to true while redoing the command.  This flag is tested in commands that
 * require additional input (like `throw' which requires a thing and a
 * direction), and the input prompt is not shown.  Also, while in_doagain is
 * TRUE, no keystrokes can be saved into the saveq.
 */
#define BSIZE 20
static char pushq[BSIZE], saveq[BSIZE];
static NEARDATA int phead, ptail, shead, stail;

static char
popch(void)
{
    /* If occupied, return '\0', letting tgetch know a character should
     * be read from the keyboard.  If the character read is not the
     * ABORT character (as checked in pcmain.c), that character will be
     * pushed back on the pushq.
     */
    if (occupation)
        return '\0';
    if (in_doagain)
        return (char) ((shead != stail) ? saveq[stail++] : '\0');
    else
        return (char) ((phead != ptail) ? pushq[ptail++] : '\0');
}

char
pgetchar(void) /* courtesy of aeb@cwi.nl */
{
    int ch;

    if (iflags.debug_fuzzer)
        return randomkey();
    if (!(ch = popch()))
        ch = nhgetch();
    return (char) ch;
}

/* A ch == 0 resets the pushq */
void
pushch(char ch)
{
    if (!ch)
        phead = ptail = 0;
    if (phead < BSIZE)
        pushq[phead++] = ch;
    return;
}

/* A ch == 0 resets the saveq.  Only save keystrokes when not
 * replaying a previous command.
 */
void
savech(char ch)
{
    if (!in_doagain && !skip_savech) {
        if (!ch)
            phead = ptail = shead = stail = 0;
        else if (shead < BSIZE)
            saveq[shead++] = ch;
    }
    return;
}

/* here after # - now read a full-word command */
static int
doextcmd(void)
{
    int idx, retval;
    int (*func)(void);

    /* keep repeating until we don't run help or quit */
    do {
        idx = get_ext_cmd();
        if (idx < 0)
            return 0; /* quit */

        func = extcmdlist[idx].ef_funct;
        if (!wizard && (extcmdlist[idx].flags & WIZMODECMD)) {
            play_sfx_sound(SFX_GENERAL_CANNOT);
            You_ex(ATR_NONE, CLR_MSG_FAIL, "can't do that.");
            return 0;
        }
        if (!(wizard || discover || CasualMode) && (extcmdlist[idx].flags & CASUALMODECMD)) {
            play_sfx_sound(SFX_GENERAL_CANNOT);
            You_ex(ATR_NONE, CLR_MSG_FAIL, "can't do that.");
            return 0;
        }
        if (iflags.menu_requested && !accept_menu_prefix(func)) {
            pline("'%s' prefix has no effect for the %s command.",
                  visctrl(Cmd.spkeys[NHKF_REQMENU]),
                  extcmdlist[idx].ef_txt);
            iflags.menu_requested = FALSE;
        }
        retval = (*func)();
    } while (func == doextlist);

    return retval;
}

/* here after #? - now list all full-word commands and provid
   some navigation capability through the long list */
int
doextlist(void)
{
    const struct ext_func_tab *efp;
    char buf[BUFSZ], searchbuf[BUFSZ], promptbuf[QBUFSZ];
    winid menuwin;
    anything any;
    menu_item* selected = (menu_item*)0;
    int n, pass;
    int menumode = 0, menushown[3], onelist = 0;
    boolean redisplay = TRUE, search = FALSE;
    static const char *headings[] = { "Extended commands",
                                      "Casual Extended Commands",
                                      "Debugging Extended Commands",
                                      };

    searchbuf[0] = '\0';
    menuwin = create_nhwindow_ex(NHW_MENU, GHWINDOW_STYLE_DISPLAY_FILE, NO_GLYPH, zerocreatewindowinfo);

    while (redisplay) {
        redisplay = FALSE;
        any = zeroany;
        start_menu_style(menuwin, GHMENU_STYLE_CHOOSE_COMMAND);
#ifndef GNH_MOBILE
        add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_TITLE, NO_COLOR,
                 "Extended Commands List", MENU_UNSELECTED);
        add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_HALF_SIZE, NO_COLOR,
            " ", MENU_UNSELECTED);
#endif

        Strcpy(buf, menumode ? "Show" : "Hide");
        Strcat(buf, " commands that don't autocomplete");
        if (!menumode)
            Strcat(buf, " (those not marked with [A])");
        any.a_int = 1;
        add_menu(menuwin, NO_GLYPH, &any, 'a', 0, ATR_NONE, NO_COLOR, buf,
                 MENU_UNSELECTED);

        if (!*searchbuf) {
            any.a_int = 2;
            /* was 's', but then using ':' handling within the interface
               would only examine the two or three meta entries, not the
               actual list of extended commands shown via separator lines;
               having ':' as an explicit selector overrides the default
               menu behavior for it; we retain 's' as a group accelerator */
            add_menu(menuwin, NO_GLYPH, &any, ':', 's', ATR_NONE, NO_COLOR,
                     "Search extended commands", MENU_UNSELECTED);
        } else {
            Strcpy(buf, "Show all, clear search");
            if (strlen(buf) + strlen(searchbuf) + strlen(" (\"\")") < QBUFSZ)
                Sprintf(eos(buf), " (\"%s\")", searchbuf);
            any.a_int = 3;
            /* specifying ':' as a group accelerator here is mostly a
               statement of intent (we'd like to accept it as a synonym but
               also want to hide it from general menu use) because it won't
               work for interfaces which support ':' to search; use as a
               general menu command takes precedence over group accelerator */
            add_menu(menuwin, NO_GLYPH, &any, 's', ':', ATR_NONE, NO_COLOR,
                     buf, MENU_UNSELECTED);
        }
        if (wizard) {
            any.a_int = 4;
            add_menu(menuwin, NO_GLYPH, &any, 'z', 0, ATR_NONE, NO_COLOR,
                     onelist ? "Show debugging commands in separate section"
                     : "Show all alphabetically, including debugging commands",
                     MENU_UNSELECTED);
        }
        any = zeroany;
        add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_HALF_SIZE, NO_COLOR,
                 " ", MENU_UNSELECTED);
        menushown[0] = menushown[1] = menushown[2] = 0;
        n = 0;
        for (pass = 0; pass <= 2; ++pass) {
            /* skip second/third pass if not in wizard mode or wizard mode
               commands are being integrated into a single list */
            if (pass == 1 && (onelist || !(wizard || discover || CasualMode)))
                continue;
            if (pass == 2 && (onelist || !wizard))
                break;
            for (efp = extcmdlist; efp->ef_txt; efp++) {
                int wizc, casualc;

                if ((efp->flags & CMD_NOT_AVAILABLE) != 0)
                    continue;
                /* if hiding non-autocomplete commands, skip such */
                if (menumode == 1 && (efp->flags & AUTOCOMPLETE) == 0)
                    continue;
                /* if searching, skip this command if it doesn't match */
                if (*searchbuf
                    /* first try case-insensitive substring match */
                    && !strstri(efp->ef_txt, searchbuf)
                    && !strstri(efp->ef_desc, searchbuf)
                    /* wildcard support; most interfaces use case-insensitve
                       pmatch rather than regexp for menu searching */
                    && !pmatchi(searchbuf, efp->ef_txt)
                    && !pmatchi(searchbuf, efp->ef_desc))
                    continue;
                /* skip wizard mode commands if not in wizard mode;
                   when showing two sections, skip wizard mode commands
                   in pass==0 and skip other commands in pass==1 */
                wizc = (efp->flags & WIZMODECMD) != 0;
                casualc = (efp->flags & CASUALMODECMD) != 0;
                if (wizc && !wizard)
                    continue;
                if (casualc && !(wizard || discover || CasualMode))
                    continue;
                if (!onelist && ((pass != 1 && casualc) || (pass == 1 && !casualc)))
                    continue;
                if (!onelist && ((pass != 2 && wizc) || (pass == 2 && !wizc)))
                    continue;

                /* We're about to show an item, have we shown the menu yet?
                   Doing menu in inner loop like this on demand avoids a
                   heading with no subordinate entries on the search
                   results menu. */
                if (!menushown[pass]) {
                    Strcpy(buf, headings[pass]);
                    add_extended_menu(menuwin, NO_GLYPH, &any, 0, 0,
                             iflags.menu_headings | ATR_HEADING, NO_COLOR, buf, MENU_UNSELECTED, menu_heading_info());
                    menushown[pass] = 1;
                }
                Sprintf(buf, " %-14s %-3s %s",
                        efp->ef_txt,
                        (efp->flags & AUTOCOMPLETE) ? "[A]" : "  ",
                        efp->ef_desc);
                add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_INDENT_AT_BRACKET_OR_DOUBLE_SPACE, NO_COLOR,
                         buf, MENU_UNSELECTED);
                ++n;
            }
            if (n)
                add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_HALF_SIZE, NO_COLOR,
                         " ", MENU_UNSELECTED);
        }
        if (*searchbuf && !n)
            add_menu(menuwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                     "no matches", MENU_UNSELECTED);
#ifndef GNH_MOBILE
        end_menu(menuwin, (char *) 0);
#else
        end_menu(menuwin, "Extended Commands List");
#endif
        n = select_menu(menuwin, PICK_ONE, &selected);
        if (n > 0 && selected)
        {
            switch (selected[0].item.a_int) 
            {
            case 1: /* 'a': toggle show/hide non-autocomplete */
                menumode = 1 - menumode;  /* toggle 0 -> 1, 1 -> 0 */
                redisplay = TRUE;
                break;
            case 2: /* ':' when not searching yet: enable search */
                search = TRUE;
                break;
            case 3: /* 's' when already searching: disable search */
                search = FALSE;
                searchbuf[0] = '\0';
                redisplay = TRUE;
                break;
            case 4: /* 'z': toggle showing wizard mode commands separately */
                search = FALSE;
                searchbuf[0] = '\0';
                onelist = 1 - onelist;  /* toggle 0 -> 1, 1 -> 0 */
                redisplay = TRUE;
                break;
            }
            free((genericptr_t) selected);
        } else {
            search = FALSE;
            searchbuf[0] = '\0';
        }
        if (search) {
            Strcpy(promptbuf, "Extended command list search phrase");
            Strcat(promptbuf, "?");
            getlin(promptbuf, searchbuf);
            (void) mungspaces(searchbuf);
            if (searchbuf[0] == '\033')
                searchbuf[0] = '\0';
            if (*searchbuf)
                redisplay = TRUE;
            search = FALSE;
        }
    }
    destroy_nhwindow(menuwin);
    return 0;
}

#if defined(TTY_GRAPHICS) || defined(CURSES_GRAPHICS)
#define MAX_EXT_CMD 200 /* Change if we ever have more ext cmds */

/*
 * This is currently used only by the tty interface and is
 * controlled via runtime option 'extmenu'.  (Most other interfaces
 * already use a menu all the time for extended commands.)
 *
 * ``# ?'' is counted towards the limit of the number of commands,
 * so we actually support MAX_EXT_CMD-1 "real" extended commands.
 *
 * Here after # - now show pick-list of possible commands.
 */
int
extcmd_via_menu(void)
{
    const struct ext_func_tab *efp;
    menu_item *pick_list = (menu_item *) 0;
    winid win;
    anything any;
    const struct ext_func_tab *choices[MAX_EXT_CMD + 1];
    char buf[BUFSZ];
    char cbuf[QBUFSZ], prompt[QBUFSZ], fmtstr[20];
    int i, n, nchoices, acount;
    int ret, len, biggest;
    int accelerator, prevaccelerator;
    int matchlevel = 0;
    boolean wastoolong, one_per_line;

    ret = 0;
    cbuf[0] = '\0';
    biggest = 0;
    while (!ret) {
        i = n = 0;
        any = zeroany;
        /* populate choices */
        for (efp = extcmdlist; efp->ef_txt; efp++) {
            if ((efp->flags & CMD_NOT_AVAILABLE)
                || !(efp->flags & AUTOCOMPLETE)
                || (!wizard && (efp->flags & WIZMODECMD)))
                continue;
            if (!matchlevel || !strncmp(efp->ef_txt, cbuf, matchlevel)) {
                choices[i] = efp;
                if ((len = (int) strlen(efp->ef_desc)) > biggest)
                    biggest = len;
                if (++i > MAX_EXT_CMD) {
#if defined(BETA)
                    impossible(
      "Exceeded %d extended commands in doextcmd() menu; 'extmenu' disabled.",
                               MAX_EXT_CMD);
#endif /* BETA */
                    iflags.extmenu = 0;
                    return -1;
                }
            }
        }
        choices[i] = (struct ext_func_tab *) 0;
        nchoices = i;
        /* if we're down to one, we have our selection so get out of here */
        if (nchoices  <= 1) {
            ret = (nchoices == 1) ? (int) (choices[0] - extcmdlist) : -1;
            break;
        }

        /* otherwise... */
        win = create_nhwindow(NHW_MENU);
        start_menu(win);
        Sprintf(fmtstr, "%%-%ds", biggest + 15);
        prompt[0] = '\0';
        wastoolong = FALSE; /* True => had to wrap due to line width
                             * ('w' in wizard mode) */
        /* -3: two line menu header, 1 line menu footer (for prompt) */
        one_per_line = (nchoices < ROWNO - 3);
        accelerator = prevaccelerator = 0;
        acount = 0;
        for (i = 0; choices[i]; ++i) {
            accelerator = choices[i]->ef_txt[matchlevel];
            if (accelerator != prevaccelerator || one_per_line)
                wastoolong = FALSE;
            if (accelerator != prevaccelerator || one_per_line
                || (acount >= 2
                    /* +4: + sizeof " or " - sizeof "" */
                    && (strlen(prompt) + 4 + strlen(choices[i]->ef_txt)
                        /* -6: enough room for 1 space left margin
                         *   + "%c - " menu selector + 1 space right margin */
                        >= min(sizeof prompt, COLNO - 6)))) {
                if (acount) {
                    /* flush extended cmds for that letter already in buf */
                    Sprintf(buf, fmtstr, prompt);
                    any.a_char = prevaccelerator;
                    add_menu(win, NO_GLYPH, &any, any.a_char, 0, ATR_NONE, NO_COLOR,
                             buf, FALSE);
                    acount = 0;
                    if (!(accelerator != prevaccelerator || one_per_line))
                        wastoolong = TRUE;
                }
            }
            prevaccelerator = accelerator;
            if (!acount || one_per_line) {
                Sprintf(prompt, "%s%s [%s]", wastoolong ? "or " : "",
                        choices[i]->ef_txt, choices[i]->ef_desc);
            } else if (acount == 1) {
                Sprintf(prompt, "%s%s or %s", wastoolong ? "or " : "",
                        choices[i - 1]->ef_txt, choices[i]->ef_txt);
            } else {
                Strcat(prompt, " or ");
                Strcat(prompt, choices[i]->ef_txt);
            }
            ++acount;
        }
        if (acount) {
            /* flush buf */
            Sprintf(buf, fmtstr, prompt);
            any.a_char = prevaccelerator;
            add_menu(win, NO_GLYPH, &any, any.a_char, 0, ATR_NONE, NO_COLOR, buf,
                     FALSE);
        }
        Sprintf(prompt, "Extended Command: %s", cbuf);
        end_menu(win, prompt);
        n = select_menu(win, PICK_ONE, &pick_list);
        destroy_nhwindow(win);
        if (n == 1) {
            if (matchlevel > (QBUFSZ - 2)) {
                free((genericptr_t) pick_list);
#if defined(BETA)
                impossible("Too many chars (%d) entered in extcmd_via_menu()",
                           matchlevel);
#endif
                ret = -1;
            } else {
                cbuf[matchlevel++] = pick_list[0].item.a_char;
                cbuf[matchlevel] = '\0';
                free((genericptr_t) pick_list);
            }
        } else {
            if (matchlevel) {
                ret = 0;
                matchlevel = 0;
            } else
                ret = -1;
        }
    }
    return ret;
}
#endif /* TTY_GRAPHICS */


#define MAXABILITYNUM 128
#define MAXNAMELENGTH 80

struct available_ability
{
    char name[MAXNAMELENGTH];
    int (*function_ptr)();
    int (*function_mtmp_ptr)(struct monst*);
    struct monst* target_mtmp;
};

static struct available_ability available_ability_list[MAXABILITYNUM] = { {"", 0, 0, 0} };

/* Empties every slot so that a menu build starts from a table with no leftover entries */
static void
clear_available_ability_list(void)
{
    int i;
    for (i = 0; i < MAXABILITYNUM; i++)
    {
        available_ability_list[i].name[0] = '\0';
        available_ability_list[i].function_ptr = 0;
        available_ability_list[i].function_mtmp_ptr = 0;
        available_ability_list[i].target_mtmp = 0;
    }
}

int
doability(void)
{
    int i;
    int res = 0;

    do
    {
        menu_item* pick_list = (menu_item*)0;
        winid win;
        anything any;
        int abilitynum = 0;
        int glyph = 0;
        glyph = player_to_glyph_index(urole.rolenum, urace.racenum, Ufemale, u.ualign.type, 0) + GLYPH_PLAYER_OFF;
        int gui_glyph = maybe_get_replaced_glyph(glyph, u.ux, u.uy, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, &youmonst, 0UL, 0UL, 0UL, MAT_NONE, 0));

        clear_available_ability_list();

        any = zeroany;
        win = create_nhwindow_ex(NHW_MENU, GHWINDOW_STYLE_CHARACTER_MENU_SCREEN, gui_glyph, extended_create_window_info_from_mon(&youmonst));
        start_menu_style(win, GHMENU_STYLE_CHARACTER);

        /* CHARACTER ABILITY INFORMATION */
        any = zeroany;
        add_extended_menu(win, NO_GLYPH, &any,
            0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
            "Character Abilities                   ", MENU_UNSELECTED, menu_heading_info());

        Strcpy(available_ability_list[abilitynum].name, "Statistics");
        available_ability_list[abilitynum].function_ptr = &docharacterstatistics;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, YOU_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;


        Strcpy(available_ability_list[abilitynum].name, "Attributes");
        available_ability_list[abilitynum].function_ptr = &doattributes;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, ATTRIBUTES_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Skills");
        available_ability_list[abilitynum].function_ptr = &doskill;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, SKILLS_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;

        if (Upolyd)
        {
            Strcpy(available_ability_list[abilitynum].name, "Polymorphed form");
            available_ability_list[abilitynum].function_ptr = &dopolyformstatistics;
            available_ability_list[abilitynum].target_mtmp = 0;

            any = zeroany;
            any.a_int = abilitynum + 1;
            glyph = flags.female ? female_monnum_to_glyph(u.umonnum) : monnum_to_glyph(u.umonnum);
            gui_glyph = maybe_get_replaced_glyph(glyph, u.ux, u.uy, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, &youmonst, 0UL, 0UL, 0UL, MAT_NONE, 0));

            add_menu(win, gui_glyph, &any,
                0, 0, ATR_NONE, NO_COLOR,
                available_ability_list[abilitynum].name, MENU_UNSELECTED);

            abilitynum++;
        }

        if (Upolyd || u.usteed)
        {
            int monabilitynum = print_monster_abilities(WIN_ERR, 0); /* Count monster abilities */
            if (monabilitynum > 0)
            {
                /* Monster abilities */
                Strcpy(available_ability_list[abilitynum].name, "Monster abilities");
                available_ability_list[abilitynum].function_ptr = &domonsterability;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_active_menu(win, MONSTER_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
                    0, 0, ATR_NONE, NO_COLOR, available_ability_list[abilitynum].name, MENU_UNSELECTED);

                abilitynum++;
            }
        }

        if (has_controllable_spell_effects())
        {
            /* Spell effects */
            Strcpy(available_ability_list[abilitynum].name, "Spell effects");
            available_ability_list[abilitynum].function_ptr = &doeffects;
            available_ability_list[abilitynum].target_mtmp = 0;

            any = zeroany;
            any.a_int = abilitynum + 1;

            add_active_menu(win, EFFECTS_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
                0, 0, ATR_NONE, NO_COLOR, available_ability_list[abilitynum].name, MENU_UNSELECTED);

            abilitynum++;
        }

#ifndef GNH_MOBILE
        /* SKILL-BASED ABILITIES */
        any = zeroany;
        add_extended_menu(win, NO_GLYPH, &any,
            0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
            "Use Skill-Based Abilities             ", MENU_UNSELECTED, menu_heading_info());

        /* Ride */
        Strcpy(available_ability_list[abilitynum].name, "Ride");
        available_ability_list[abilitynum].function_ptr = &doride;
        available_ability_list[abilitynum].target_mtmp = 0;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_extended_menu(win, RIDE_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED, !P_RESTRICTED(P_RIDING) ? active_menu_info() : zeroextendedmenuinfo);

        abilitynum++;

        /* Untrap */
        Strcpy(available_ability_list[abilitynum].name, "Untrap");
        available_ability_list[abilitynum].function_ptr = &dountrap;
        available_ability_list[abilitynum].target_mtmp = 0;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_extended_menu(win, UNTRAP_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED, !P_RESTRICTED(P_DISARM_TRAP) ? active_menu_info() : zeroextendedmenuinfo);

        abilitynum++;

#endif

        /* Game Status */
        any = zeroany;
        add_extended_menu(win, NO_GLYPH, &any,
            0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
            "Game Status                           ", MENU_UNSELECTED, menu_heading_info());

        /*
        Strcpy(available_ability_list[abilitynum].name, "Quests");
        available_ability_list[abilitynum].function_ptr = &doquests;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_menu(win, NO_GLYPH, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;
        */

        Strcpy(available_ability_list[abilitynum].name, "Goals and achievements");
        available_ability_list[abilitynum].function_ptr = &doconduct;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, CONDUCT_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Dungeon overview");
        available_ability_list[abilitynum].function_ptr = &dooverview;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, OVERVIEW_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Game events");
        available_ability_list[abilitynum].function_ptr = &do_gamelog;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, CHRONICLE_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Killed monsters");
        available_ability_list[abilitynum].function_ptr = &dokilledmonsters;

        any = zeroany;
        any.a_int = abilitynum + 1;

        int nkilled = 0;
        for (i = LOW_PM; i < NUM_MONSTERS; i++)
            nkilled += (int)mvitals[i].died;

        add_extended_menu(win, KILLED_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED, nkilled ? active_menu_info() : zeroextendedmenuinfo);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Genocided monsters");
        available_ability_list[abilitynum].function_ptr = &dogenocidedmonsters;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_extended_menu(win, GENOCIDED_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED, num_genocides() ? active_menu_info() : zeroextendedmenuinfo);

        abilitynum++;

        Strcpy(available_ability_list[abilitynum].name, "Discovered items");
        available_ability_list[abilitynum].function_ptr = &dodiscovered;

        any = zeroany;
        any.a_int = abilitynum + 1;

        add_active_menu(win, DISCOVERED_COMMAND_TILE + GLYPH_COMMAND_TILE_OFF, &any,
            0, 0, ATR_NONE, NO_COLOR,
            available_ability_list[abilitynum].name, MENU_UNSELECTED);

        abilitynum++;



        /* Your pets' statistics */
        int petcount = 0;
        struct monst* mtmp;
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
        {
            if (!DEADMONSTER(mtmp) && is_tame(mtmp))
            {
                petcount++;
            }
        }

        if (petcount > 0)
        {
            any = zeroany;
            add_extended_menu(win, NO_GLYPH, &any,
                0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
                "Companion Statistics                ", MENU_UNSELECTED, menu_heading_info());

            for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
            {
                if (!DEADMONSTER(mtmp) && is_tame(mtmp))
                {
                    char namebuf[MAXNAMELENGTH];
                    if (UMNAME(mtmp))
                    {
                        char umnbuf[BUFSZ * 2];
                        Strcpy(umnbuf, UMNAME(mtmp));
                        umnbuf[min(MAXNAMELENGTH, PL_PSIZ) - 1] = '\0'; /* Limit the length of the name */
                        Strcpy(namebuf, umnbuf);
                    }
                    else if (MNAME(mtmp) && is_mon_u_know_mname(mtmp))
                    {
                        char mnbuf[BUFSZ * 2];
                        Strcpy(mnbuf, MNAME(mtmp));
                        mnbuf[min(MAXNAMELENGTH, PL_PSIZ) - 1] = '\0'; /* Limit the length of the name */
                        Strcpy(namebuf, mnbuf);
                    }
                    else
                    {
                        char buf[BUFSZ];
                        Strcpy(buf, mon_monster_name(mtmp));
                        *buf = highc(*buf);
                        Strncpy(namebuf, buf, MAXNAMELENGTH - 1);
                        namebuf[MAXNAMELENGTH - 1] = '\0';
                    }

                    Sprintf(available_ability_list[abilitynum].name, "%s", namebuf);
                    available_ability_list[abilitynum].function_mtmp_ptr = &doviewpetstatistics;
                    available_ability_list[abilitynum].target_mtmp = mtmp;

                    any = zeroany;
                    any.a_int = abilitynum + 1;

                    glyph = abs(any_mon_to_glyph(mtmp, rn2_on_display_rng));
                    gui_glyph = maybe_get_replaced_glyph(glyph, mtmp->mx, mtmp->my, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, mtmp, 0UL, 0UL, 0UL, MAT_NONE, 0));

                    add_menu(win, gui_glyph, &any,
                        0, 0, ATR_NONE, NO_COLOR,
                        available_ability_list[abilitynum].name, MENU_UNSELECTED);

                    abilitynum++;

                    if (abilitynum >= MAXABILITYNUM)
                        break;
                }
            }
        }

        end_menu(win, "Character and Game Status");


        if (abilitynum <= 0)
        {
            You("don't have any special abilities.");
            destroy_nhwindow(win);
            return 0;
        }

        i = '\0';
        if (select_menu(win, PICK_ONE, &pick_list) > 0)
        {
            i = pick_list->item.a_int;
            free((genericptr_t)pick_list);
        }
        destroy_nhwindow(win);

        if (i == '\0' || i > abilitynum || i < 1)
            return 0;

        int j = i - 1;
        if (available_ability_list[j].function_mtmp_ptr && available_ability_list[j].target_mtmp)
            res = (available_ability_list[j].function_mtmp_ptr)(available_ability_list[j].target_mtmp);
        else if (available_ability_list[j].function_ptr)
            res = (available_ability_list[j].function_ptr)();
        else
            return 0;
    } while (!res);
    //issue_gui_command(GUI_CMD_COLLECT_GARBAGE, 1, 0, (char*)0);
    return res;
}

/* #monster command - use special monster ability while polymorphed */
int
domonsterability(void)
{
    int i = '\0';

    menu_item* pick_list = (menu_item*)0;
    winid win;
    int glyph, gui_glyph;
    glyph = abs(u_to_glyph());
    gui_glyph = maybe_get_replaced_glyph(glyph, u.ux, u.uy, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, &youmonst, 0UL, 0UL, 0UL, MAT_NONE, 0));

    struct extended_create_window_info createinfo = extended_create_window_info_from_mon(&youmonst);
    win = create_nhwindow_ex(NHW_MENU, GHWINDOW_STYLE_MONSTER_COMMAND_MENU, gui_glyph, createinfo);
    start_menu_style(win, GHMENU_STYLE_MONSTER_ABILITY);
    clear_available_ability_list();
    int abilitynum = print_monster_abilities(win, 0);
    end_menu(win, "Monster Abilities");

    if (abilitynum <= 0)
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        You_ex(ATR_NONE, CLR_MSG_FAIL, "don't have any monster abilities at your disposal.");
        destroy_nhwindow(win);
        return 0;
    }

    if (select_menu(win, PICK_ONE, &pick_list) > 0)
    {
        i = pick_list->item.a_int;
        free((genericptr_t)pick_list);
    }
    destroy_nhwindow(win);

    if (i == '\0' || i > abilitynum || i < 1)
        return 0;

    int res = 0;
    int j = i - 1;
    if (available_ability_list[j].function_mtmp_ptr && available_ability_list[j].target_mtmp)
        res = (available_ability_list[j].function_mtmp_ptr)(available_ability_list[j].target_mtmp);
    else if (available_ability_list[j].function_ptr)
        res = (available_ability_list[j].function_ptr)();

    return res;
}

/* sends whether the Monster and Effects status buttons apply; only changed values unless force is set */
void
update_status_buttons(boolean force)
{
    int monster_val = ((Upolyd || u.usteed) && print_monster_abilities(WIN_ERR, 0) > 0) ? 1 : 0;
    int effects_val = has_controllable_spell_effects() ? 1 : 0;

    if (force || monster_val != last_status_button_values[STATUS_BUTTON_MONSTER_ABILITIES])
    {
        last_status_button_values[STATUS_BUTTON_MONSTER_ABILITIES] = monster_val;
        update_status_button((int)(uchar)M('M'), STATUS_BUTTON_MONSTER_ABILITIES, monster_val, 0UL);
    }

    if (force || effects_val != last_status_button_values[STATUS_BUTTON_EFFECTS])
    {
        last_status_button_values[STATUS_BUTTON_EFFECTS] = effects_val;
        update_status_button((int)(uchar)M('Z'), STATUS_BUTTON_EFFECTS, effects_val, 0UL);
    }
}

static
int
print_monster_abilities(winid win, int abilitynum)
{
    anything any;
    int glyph = 0, gui_glyph = 0;
    const char* fmt = ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0) ?
        "%s (&mana; %d)" : "%s (%d mana)";
    struct extended_menu_info menuinfo = zeroextendedmenuinfo;
    menuinfo.menu_flags |= MENU_FLAGS_USE_SPECIAL_SYMBOLS;

    /* Monster abilities */
    if (can_breathe(youmonst.data)
        || attacktype(youmonst.data, AT_SPIT)
        || youmonst.data->mlet == S_NYMPH
        || attacktype(youmonst.data, AT_GAZE)
        || is_were(youmonst.data)
        || webmaker(youmonst.data)
        || is_hider(youmonst.data)
        || is_tentacled_one(youmonst.data)
        || u.umonnum == PM_GREMLIN
        || is_unicorn(youmonst.data)
        || youmonst.data->msound == MS_SHRIEK
        || youmonst.data->mlet == S_VAMPIRE
        || lays_eggs(youmonst.data)
        )
    {
        any = zeroany;
        if(win != WIN_ERR)
            add_extended_menu(win, NO_GLYPH, &any,
            0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
            "Your Abilities", MENU_UNSELECTED, menu_heading_info());

        if (can_breathe(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Sprintf(available_ability_list[abilitynum].name, fmt, "Use breath weapon", BREATH_WEAPON_MANA_COST);
                available_ability_list[abilitynum].function_ptr = &dobreathe;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (attacktype(youmonst.data, AT_SPIT))
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Spit");
                available_ability_list[abilitynum].function_ptr = &dospit;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (youmonst.data->mlet == S_NYMPH)
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Remove chained items");
                available_ability_list[abilitynum].function_ptr = &doremove;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (attacktype(youmonst.data, AT_GAZE))
        {
            if (win != WIN_ERR)
            {
                int i, adtyp = 0;
                for (i = 0; i < NATTK; i++) {
                    if (youmonst.data->mattk[i].aatyp == AT_GAZE) {
                        adtyp = youmonst.data->mattk[i].adtyp;
                        break;
                    }
                }
                int gazemanacost = (adtyp == AD_CNCL ? CNCL_GAZE_MANA_COST : EYE_STALK_MANA_COST);
                const char* gazefmt = ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0) ?
                    "Gaze%s (&mana; %d)" : "Gaze%s (%d mana)";

                char gazebuf[BUFSZ * 2];
                Sprintf(gazebuf, gazefmt, youmonst.data->mlet == S_EYE ? " with central eye" : "", gazemanacost);
                Strcpy(available_ability_list[abilitynum].name, gazebuf);
                available_ability_list[abilitynum].function_ptr = &dogaze;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (attacktype(youmonst.data, AT_EYES))
        {
            if (win != WIN_ERR)
            {
                Sprintf(available_ability_list[abilitynum].name, fmt, "Gaze with one or more eyestalks", EYE_STALK_MANA_COST);
                available_ability_list[abilitynum].function_ptr = &doeyestalk;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (is_were(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Sprintf(available_ability_list[abilitynum].name, fmt, "Summon monsters", WERE_SUMMON_MANA_COST);
                available_ability_list[abilitynum].function_ptr = &dosummon;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (webmaker(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Spin web");
                available_ability_list[abilitynum].function_ptr = &dospinweb;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (is_hider(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Hide");
                available_ability_list[abilitynum].function_ptr = &dohide;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (is_tentacled_one(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Sprintf(available_ability_list[abilitynum].name, fmt, "Project a mind blast", MIND_BLAST_MANA_COST);
                available_ability_list[abilitynum].function_ptr = &domindblast;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (u.umonnum == PM_GREMLIN)
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Dry a fountain");
                available_ability_list[abilitynum].function_ptr = &dodryfountain;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (is_unicorn(youmonst.data))
        {
            if (win != WIN_ERR)
            {
                Sprintf(available_ability_list[abilitynum].name, fmt, "Use your horn", UNICORN_HORN_MANA_COST);
                available_ability_list[abilitynum].function_ptr = &douseunicornhorn;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (youmonst.data->msound == MS_SHRIEK)
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Shriek");
                available_ability_list[abilitynum].function_ptr = &doshriek;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                if (win != WIN_ERR)
                    add_extended_menu(win, NO_GLYPH, &any,
                        0, 0, ATR_NONE, NO_COLOR,
                        available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (youmonst.data->mlet == S_VAMPIRE)
        {
            if (win != WIN_ERR)
            {
                Strcpy(available_ability_list[abilitynum].name, "Assume another form");
                available_ability_list[abilitynum].function_ptr = &dopoly;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }

        if (lays_eggs(youmonst.data) && flags.female)
        {
            if (win != WIN_ERR)
            {
                const char* layfmt = ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0) ?
                    "%s an egg (&food; %d)" : "%s an egg (%d nutrition)";

                Sprintf(available_ability_list[abilitynum].name, layfmt, eggs_in_water(youmonst.data) ? "Spawn" : "Lay", (int)objects[EGG].oc_nutrition);
                available_ability_list[abilitynum].function_ptr = &dolayegg;
                available_ability_list[abilitynum].target_mtmp = 0;

                any = zeroany;
                any.a_int = abilitynum + 1;

                add_extended_menu(win, NO_GLYPH, &any,
                    0, 0, ATR_NONE, NO_COLOR,
                    available_ability_list[abilitynum].name, MENU_UNSELECTED, menuinfo);
            }
            abilitynum++;
        }
    }


    /* Your steed's abilities */
    if (u.usteed && can_breathe(u.usteed->data))
    {
        any = zeroany;
        glyph = abs(any_mon_to_glyph(u.usteed, rn2_on_display_rng));
        gui_glyph = maybe_get_replaced_glyph(glyph, u.ux, u.uy, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, u.usteed, 0UL, 0UL, 0UL, MAT_NONE, 0));
        if (win != WIN_ERR)
            add_extended_menu(win, gui_glyph, &any,
            0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
            "Your Steed's Abilities", MENU_UNSELECTED, menu_heading_info());

        abilitynum = print_steed_abilities(win, abilitynum);
    }

    return abilitynum;
}

static
int
print_steed_abilities(winid win, int abilitynum)
{
    if (!u.usteed)
        return 0;

    anything any;
    if (can_breathe(u.usteed->data))
    {
        if (win != WIN_ERR)
        {
            struct extended_menu_info steedmenuinfo = zeroextendedmenuinfo;
            int mcolor = NO_COLOR;
            steedmenuinfo.menu_flags |= MENU_FLAGS_USE_SPECIAL_SYMBOLS;
            any = zeroany;
            if (u.usteed->mspec_used > 0)
            {
                Sprintf(available_ability_list[abilitynum].name, "Breath weapon cooling down (%u turn%s left)", u.usteed->mspec_used, plur(u.usteed->mspec_used));
                mcolor = CLR_GRAY;
            }
            else
            {
                char cooldownbuf[BUFSZ];
                struct attack* mattk = attacktype_fordmg(u.usteed->data, AT_BREA, AD_ANY);
                int typ = get_ray_adtyp(mattk->adtyp);
                if (typ == AD_SLEE)
                    printdice(cooldownbuf, MONSTER_BREATH_WEAPON_SLEEP_COOLDOWN_DICE, MONSTER_BREATH_WEAPON_SLEEP_COOLDOWN_DIESIZE, MONSTER_BREATH_WEAPON_SLEEP_COOLDOWN_CONSTANT);
                else
                    printdice(cooldownbuf, MONSTER_BREATH_WEAPON_NORMAL_COOLDOWN_DICE, MONSTER_BREATH_WEAPON_NORMAL_COOLDOWN_DIESIZE, MONSTER_BREATH_WEAPON_NORMAL_COOLDOWN_CONSTANT);
                const char* steedbreathefmt = ((windowprocs.wincap2 & WC2_SPECIAL_SYMBOLS) != 0) ?
                    "%s (&cool; %s after use)" : "%s (%s turn cooldown after use)";
                Sprintf(available_ability_list[abilitynum].name, steedbreathefmt, "Command the steed to use breath weapon", cooldownbuf);
                any.a_int = abilitynum + 1;
                mcolor = NO_COLOR;
            }

            available_ability_list[abilitynum].function_ptr = &dosteedbreathe;
            available_ability_list[abilitynum].target_mtmp = 0;

            add_extended_menu(win, NO_GLYPH, &any,
                0, 0, ATR_NONE, mcolor,
                available_ability_list[abilitynum].name, MENU_UNSELECTED, steedmenuinfo);
        }
        abilitynum++;
    }
    return abilitynum;
}

#undef MAXNAMELENGTH
#undef MAXABILITYNUM

/* #monster command - use special monster ability while polymorphed -- OBSOLETE --JG, use domonsterability instead */
int
domonability(void)
{
    if (can_breathe(youmonst.data))
        return dobreathe();
    else if (attacktype(youmonst.data, AT_SPIT))
        return dospit();
    else if (youmonst.data->mlet == S_NYMPH)
        return doremove();
    else if (attacktype(youmonst.data, AT_GAZE))
        return dogaze();
    else if (is_were(youmonst.data))
        return dosummon();
    else if (webmaker(youmonst.data))
        return dospinweb();
    else if (is_hider(youmonst.data))
        return dohide();
    else if (is_tentacled_one(youmonst.data))
        return domindblast();
    else if (u.umonnum == PM_GREMLIN) {
        if (IS_FOUNTAIN(levl[u.ux][u.uy].typ)) {
            if (split_mon(&youmonst, (struct monst *) 0))
                dryup(u.ux, u.uy, TRUE);
        } else
            There("is no fountain here.");
    } else if (is_unicorn(youmonst.data)) {
        return douseunicornhorn();
    } else if (youmonst.data->msound == MS_SHRIEK) {
        You("shriek.");
        if (u.uburied)
            pline("Unfortunately sound does not carry well through rock.");
        else
            aggravate();
    } else if (youmonst.data->mlet == S_VAMPIRE)
        return dopoly();
    else if (Upolyd)
        pline("Any special ability you may have is purely reflexive.");
    else
        You("don't have a special ability in your normal form!");
    return 0;
}

int
enter_explore_mode(void)
{
    if (wizard)
    {
        You("are in debug mode.");
    }
    else if (discover) 
    {
        You("are already in explore mode.");
    } 
    else if (TournamentMode)
    {
        You("cannot access explore mode in tournament mode.");
    }
    else
    {
#if defined(GNH_MOBILE)
        You("cannot access explore mode.");
#else
#ifdef SYSCF
#if defined(UNIX)
        if (!sysopt.explorers || !sysopt.explorers[0]
            || !check_user_string(sysopt.explorers)) 
        {
            if (!wizard) 
            {
                You("cannot access explore mode.");
                return 0;
            }
            else 
            {
                pline1("Note: normally you wouldn't be allowed into explore mode.");
                /* keep going */
            }
        }
#endif
#endif
        pline_ex(ATR_NONE, CLR_MSG_WARNING,
        "Beware!  From explore mode there will be no return to normal game.");
        if (paranoid_query_ex(ATR_NONE, CLR_MSG_WARNING, ParanoidQuit, "Confirm Explore Mode",
                           "Do you want to enter explore mode?")) 
        {
            clear_nhwindow(WIN_MESSAGE);
            discover = TRUE;
            CasualMode = FALSE, ModernMode = FALSE;
            You_ex(ATR_NONE, CLR_MSG_HINT, "are now in %s mode.", get_game_mode_text(TRUE));
            context.botl = context.botlx = 1;
        } 
        else 
        {
            clear_nhwindow(WIN_MESSAGE);
            pline("Resuming normal game.");
        }
#endif
    }
    return 0;
}

/* ^W command - wish for something */
static int
wiz_wish(void) /* Unlimited wishes for debug mode by Paul Polderman */
{
    if (wizard) {
        boolean save_verbose = flags.verbose;

        flags.verbose = FALSE;
        makewish(TRUE, FALSE);
        flags.verbose = save_verbose;
        (void) encumber_msg();
    } else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_wish)));
    return 0;
}

/* ^I command - reveal and optionally identify hero's inventory */
static int
wiz_identify(void)
{
    if (wizard) {
        iflags.override_ID = (int) cmd_from_func(wiz_identify);
        /* command remapping might leave #wizidentify as the only way
           to invoke us, in which case cmd_from_func() will yield NUL;
           it won't matter to display_inventory()/display_pickinv()
           if ^I invokes some other command--what matters is that
           display_pickinv() and xname() see override_ID as nonzero */
        if (!iflags.override_ID)
            iflags.override_ID = C('I');
        (void) display_inventory((char *) 0, FALSE, SHOWWEIGHTS_NONE, FALSE);
        iflags.override_ID = 0;
        update_inventory();
    } else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_identify)));
    return 0;
}

/* #wizmakemap - discard current dungeon level and replace with a new one */
static int
wiz_makemap(void)
{
    if (wizard) {
        struct monst *mtmp;
        boolean was_in_W_tower = In_W_tower(u.ux, u.uy, &u.uz);

        rm_mapseen(ledger_no(&u.uz));
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon) {
            if (is_mon_isgd(mtmp)) { /* vault is going away; get rid of guard */
                set_mon_isgd(mtmp, 0);
                mongone(mtmp);
            }
            if (DEADMONSTER(mtmp))
                continue;
            if (is_mon_isshk(mtmp))
                setpaid(mtmp);
            /* TODO?
             *  Reduce 'born' tally for each monster about to be discarded
             *  by savelev(), otherwise replacing heavily populated levels
             *  tends to make their inhabitants become extinct.
             */
        }
        if (Punished) {
            ballrelease(FALSE);
            unplacebc();
        }
        /* reset lock picking unless it's for a carried container */
        maybe_reset_pick((struct obj *) 0);
        /* reset interrupted digging if it was taking place on this level */
        if (on_level(&context.digging.level, &u.uz))
            (void) memset((genericptr_t) &context.digging, 0,
                          sizeof (struct dig_info));
        /* reset cached targets */
        iflags.travelcc.x = iflags.travelcc.y = 0; /* travel destination */
        context.polearm.hitmon = (struct monst *) 0; /* polearm target */
        /* escape from trap */
        reset_utrap(FALSE);
        check_special_room(TRUE); /* room exit */
        u.ustuck = (struct monst *) 0;
        u.uswallow = 0;
        u.uinwater = 0;
        u.uundetected = 0; /* not hidden, even if means are available */
        dmonsfree(); /* purge dead monsters from 'fmon' */
        /* keep steed and other adjacent pets after releasing them
           from traps, stopping eating, &c as if hero were ascending */
        move_monsters_to_mydogs(TRUE, TRUE); /* (pets-only; normally we'd be using 'FALSE' here) */

        /* discard current level; "saving" is used to release dynamic data */
        savelev(-1, ledger_no(&u.uz), FREE_SAVE);
        /* create a new level; various things like bestowing a guardian
           angel on Astral or setting off alarm on Ft.Ludios are handled
           by goto_level(do.c) so won't occur for replacement levels */
        mklev();

        vision_reset();
        vision_full_recalc = 1;
        cls();
        /* was using safe_teleds() but that doesn't honor arrival region
           on levels which have such; we don't force stairs, just area */
        u_on_rndspot((is_uhave_amulet() ? 1 : 0) /* 'going up' flag */
                     | (was_in_W_tower ? 2 : 0));
        arrival_from_mydogs_and_migrating_mons();
        /* u_on_rndspot() might pick a spot that has a monster, or arrival_from_mydogs_and_migrating_mons()
           might pick the hero's spot (only if there isn't already a monster
           there), so we might have to move hero or the co-located monster */
        if ((mtmp = m_at(u.ux, u.uy)) != 0)
            u_collide_m(mtmp);
        initrack();
        if (Punished) {
            unplacebc();
            placebc();
        }
        debugprint_pos();
        docrt();
        flush_screen(1);
        deliver_splev_message(); /* level entry */
        check_special_room(FALSE); /* room entry */
#ifdef INSURANCE
        save_currentstate();
#endif
    } else {
        pline(unavailcmd, "#wizmakemap");
    }
    return 0;
}

/* ^F command - reveal the level map and any traps on it */
static int
wiz_map(void)
{
    if (wizard) {
        struct trap *t;
        int64_t save_Hconf = HConfusion, save_Hhallu = HHallucination;

        HConfusion = HHallucination = 0L;
        for (t = ftrap; t != 0; t = t->ntrap) {
            t->tseen = 1;
            map_trap(t, TRUE);
        }
        do_mapping();
        HConfusion = save_Hconf;
        HHallucination = save_Hhallu;
    } else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_map)));
    return 0;
}

/* ^G command - generate monster(s); a count prefix will be honored */
static int
wiz_genesis(void)
{
    if (wizard)
        (void) create_particular();
    else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_genesis)));
    return 0;
}

/* ^O command - display dungeon layout */
static int
wiz_where(void)
{
    if (wizard)
        (void) print_dungeon(FALSE, (schar *) 0, (xchar *) 0);
    else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_where)));
    return 0;
}

static int
wiz_files(void)
{
    if (wizard)
        list_files();
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_files)));
    return 0;
}

/* ^E command - detect unseen (secret doors, traps, hidden monsters) */
static int
wiz_detect(void)
{
    if (wizard)
        (void) findit();
    else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_detect)));
    return 0;
}

/* ^V command - level teleport */
static int
wiz_level_tele(void)
{
    if (wizard)
        level_tele(1, TRUE, zerodlevel, 0);
    else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_level_tele)));
    return 0;
}

/* #levelchange command - adjust hero's experience level */
static int
wiz_level_change(void)
{
    char buf[BUFSZ] = DUMMY;
    int newlevel = 0;
    int ret;

    getlin_ex(GETLINE_LEVEL_CHANGE, ATR_NONE, NO_COLOR, "To what experience level do you want to be set?", buf, (char*)0, (char*)0, (char*)0);
    (void) mungspaces(buf);
    if (buf[0] == '\033' || buf[0] == '\0')
        ret = 0;
    else
        ret = sscanf(buf, "%d", &newlevel);

    if (ret != 1) {
        pline1(Never_mind);
        return 0;
    }
    if (newlevel == u.ulevel) {
        You("are already that experienced.");
    } else if (newlevel < u.ulevel) {
        if (u.ulevel == 1) {
            You("are already as inexperienced as you can get.");
            return 0;
        }
        if (newlevel < 1)
            newlevel = 1;
        while (u.ulevel > newlevel)
            losexp("#levelchange");
    } else {
        if (u.ulevel >= MAXULEV) {
            You("are already as experienced as you can get.");
            return 0;
        }
        if (newlevel > MAXULEV)
            newlevel = MAXULEV;
        while (u.ulevel < newlevel)
            pluslvl(FALSE);
    }
    u.ulevelmax = u.ulevel;
    return 0;
}

/* #panic command - test program's panic handling */
#if defined(DEBUG)
static int
wiz_panic(void)
{
    if (wizard)
    {
        if (iflags.debug_fuzzer) {
            u.uhp = u.uhpmax = 1000;
            u.uen = u.uenmax = 1000;
            return 0;
        }
        if (yn_query("Do you want to call panic() and end your game?") == 'y')
            panic("Crash test.");
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_panic)));
    return 0;
}

/* #crashtest command - test the native crash reporter */
static int
wiz_crashtest(void)
{
    volatile int *volatile crash_ptr = (volatile int *)0;
    char c;

    if (!wizard)
    {
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_crashtest)));
        return 0;
    }

    c = yn_function("Crash the game with a segmentation fault or an abort?", "saq", 'q',
                    "Seg fault\nAbort\nCancel");
    if (c == 's')
        *crash_ptr = 0;
    else if (c == 'a')
        abort();
    return 0;
}

static int
wiz_debug(void)
{
    if (wizard)
    {
        int wiz_debug_cmd_idx = 3;
        switch (wiz_debug_cmd_idx)
        {
        case 0:
        {
            struct obj* otmp;
            struct monst* mtmp;
            int cnt = 0;
            for (otmp = fobj; otmp; otmp = otmp->nobj)
            {
                if (has_omonst(otmp)
                    && (mtmp = get_mtraits(otmp, FALSE)) != 0
                    && is_tame(mtmp))
                {
                    pline("obj found: %s at (%d,%d)", cxname(otmp), otmp->ox, otmp->oy);
                    cnt++;
                }
            }
            pline("%d obj%s found. u at (%d,%d)", cnt, plur(cnt), u.ux, u.uy);
            break;
        }
        case 1:
        {
            //context.suppress_container_deletion_warning = 1;
            int i;
            issue_debuglog(0, "Starting mimics");
            for (i = 0; i < 2000; i++)
            {
                //context.suppress_container_deletion_warning = 1;
                struct monst* mon = makemon(&mons[PM_SMALL_MIMIC], u.ux, u.uy, MM_ADJACENTOK | MM_NOCOUNTBIRTH);
                if (mon)
                {
                    const char* firstmatch = "unknown";
                    coord cc;
                    char descbuf[BUFSZ * 5];
                    *descbuf = 0;
                    nhsym ch = 0;
                    int color = 0;
                    uint64_t special = 0;
                    cc.x = mon->mx;
                    cc.y = mon->my;
                    int subset = TER_MAP | TER_TRP | TER_OBJ | TER_MON;
                    int default_glyph = base_cmap_to_glyph(is_levflag_arboreal(&level.flags) ? S_tree : S_unexplored);
                    int glyph = reveal_terrain_getglyph(cc.x, cc.y, FALSE, u.uswallow,
                        default_glyph, subset);

                    struct layer_info layers = nul_layerinfo;
                    layers.glyph = glyph;
                    (void) mapglyph(layers, &ch, &color, &special, cc.x, cc.y);

                    Sprintf(descbuf, "Mimic %d, m_ap_type=%d, mappearance=%u, has_mobj=%d, otyp=%d, mobj_corpsenm=%d, MCORPSENM=%d", i, mon->m_ap_type, mon->mappearance, has_mobj(mon), has_mobj(mon) ? MOBJ(mon)->otyp : 0, has_mobj(mon) ? MOBJ(mon)->corpsenm : -2, has_mcorpsenm(mon) ? MCORPSENM(mon) : -2);
                    issue_debuglog(0, descbuf);
                    *descbuf = 0;
                    (void) do_screen_description(cc, TRUE, ch, descbuf, &firstmatch, (struct permonst**)0);
                    //context.suppress_container_deletion_warning = 1;
                    mongone(mon);
                }
            }
            issue_debuglog(0, "Starting items");
            for (i = 0; i < 3000; i++)
            {
                //context.suppress_container_deletion_warning = 1;
                struct obj* otmp = mkobj_at(RANDOM_CLASS, u.ux + 1 + -2 * rn2(2), u.uy + 1 + -2 * rn2(2), TRUE);
                if (otmp)
                {
                    coord cc;
                    cc.x = otmp->ox;
                    cc.y = otmp->oy;
                    if (isok(cc.x, cc.y))
                    {
                        const char* firstmatch = "unknown";
                        char descbuf[BUFSZ * 5];
                        *descbuf = 0;
                        nhsym ch = 0;
                        int color = 0;
                        uint64_t special = 0;
                        int subset = TER_MAP | TER_TRP | TER_OBJ | TER_MON;
                        int default_glyph = base_cmap_to_glyph(is_levflag_arboreal(&level.flags) ? S_tree : S_unexplored);
                        int glyph = reveal_terrain_getglyph(cc.x, cc.y, FALSE, u.uswallow,
                            default_glyph, subset);

                        struct layer_info layers = nul_layerinfo;
                        layers.glyph = glyph;
                        (void) mapglyph(layers, &ch, &color, &special, cc.x, cc.y);

                        Sprintf(descbuf, "Item %d, otyp=%d", i, otmp->otyp);
                        issue_debuglog(0, descbuf);
                        *descbuf = 0;
                        (void) do_screen_description(cc, TRUE, ch, descbuf, &firstmatch, (struct permonst**)0);
                        //context.suppress_container_deletion_warning = 1;
                        useupf(otmp, otmp->quan);
                    }
                }
            }            
            pline1("Debug test 1 done.");
            //context.suppress_container_deletion_warning = 0;
            break;
        }
        case 2:
        {
            pline1("Starting debug test 2.");
            int i, otyp, glyph;
            for (i = 1; i <= 200000; i++)
            {
                glyph = -100000 + i - 1;
                otyp = glyph_to_otyp(glyph);
                if (otyp < 0 || otyp >= NUM_OBJECTS)
                {
                    pline("Detected otyp %d using glyph %d!", otyp, glyph);
                    break;
                }
                if (i % 100000 == 0)
                    pline("Debug test 2 progressing at %d...", i);
            }
            pline1("Debug test 2 done.");
            break;
        }
        case 3:
        {
            pline1("Adding all spells...");
            int i;
            for (i = 0; i < SPE_BLANK_PAPER - FIRST_SPELL; i++)
            {
                if (!already_learnt_spell_type(FIRST_SPELL + i))
                {
                    struct obj pseudo = { 0 };
                    pseudo.otyp = FIRST_SPELL + i;
                    pseudo.oclass = objects[pseudo.otyp].oc_class;
                    initialspell(&pseudo);
                }
            }
            pline1("Done.");
            break;
        }
        default:
            pline1(Never_mind);
            break;
        }
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_debug)));
    return 0;
}
static int
wiz_deleteitem(void)
{
    if (wizard)
    {
        struct obj* obj = getobj(getobj_allobj, "delete", 0, "");
        if (!obj)
            return 0;
        char* objname = upstart(thecxname(obj));
        debugprint("wiz_deleteitem: %d", obj->otyp);
        useupall(obj);
        pline("%s has been deleted.", objname);
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_deleteitem)));
    return 0;
}
#endif

/* #polyself command - change hero's form */
static int
wiz_polyself(void)
{
    if (wizard)
        polyself(1);
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_polyself)));
    return 0;
}

/* #seenv command */
static int
wiz_show_seenv(void)
{
    winid win;
    int x, y, v, startx, stopx, curx;
    char row[COLNO + 1];

    win = create_nhwindow(NHW_TEXT);
    /*
     * Each seenv description takes up 2 characters, so center
     * the seenv display around the hero.
     */
    startx = max(1, u.ux - (COLNO / 4));
    stopx = min(startx + (COLNO / 2), COLNO);
    /* can't have a line exactly 80 chars long */
    if (stopx - startx == COLNO / 2)
        startx++;

    for (y = 0; y < ROWNO; y++) {
        for (x = startx, curx = 0; x < stopx; x++, curx += 2) {
            if (x == u.ux && y == u.uy) {
                row[curx] = row[curx + 1] = '@';
            } else {
                v = levl[x][y].seenv & 0xff;
                if (v == 0)
                    row[curx] = row[curx + 1] = ' ';
                else
                    Sprintf(&row[curx], "%02x", v);
            }
        }
        /* remove trailing spaces */
        for (x = curx - 1; x >= 0; x--)
            if (row[x] != ' ')
                break;
        row[x + 1] = '\0';

        putstr(win, 0, row);
    }
    display_nhwindow(win, TRUE);
    destroy_nhwindow(win);
    return 0;
}

/* #vision command */
static int
wiz_show_vision(void)
{
    winid win;
    int x, y, v;
    char row[COLNO + 1];

    win = create_nhwindow(NHW_TEXT);
    Sprintf(row, "Flags: 0x%x could see, 0x%x in sight, 0x%x temp lit",
            COULD_SEE, IN_SIGHT, TEMP_LIT);
    putstr(win, 0, row);
    putstr(win, 0, "");
    for (y = 0; y < ROWNO; y++) {
        for (x = 1; x < COLNO; x++) {
            if (x == u.ux && y == u.uy)
                row[x] = '@';
            else {
                v = viz_array[y][x]; /* data access should be hidden */
                if (v == 0)
                    row[x] = ' ';
                else
                    row[x] = '0' + viz_array[y][x];
            }
        }
        /* remove trailing spaces */
        for (x = COLNO - 1; x >= 1; x--)
            if (row[x] != ' ')
                break;
        row[x + 1] = '\0';

        putstr(win, 0, &row[1]);
    }
    display_nhwindow(win, TRUE);
    destroy_nhwindow(win);
    return 0;
}

/* #wmode command */
static int
wiz_show_wmodes(void)
{
    winid win;
    int x, y;
    char row[COLNO + 1];
    struct rm *lev;
    boolean istty = WINDOWPORT("tty");

    win = create_nhwindow(NHW_TEXT);
    if (istty)
        putstr(win, 0, ""); /* tty only: blank top line */
    for (y = 0; y < ROWNO; y++) {
        for (x = 0; x < COLNO; x++) {
            lev = &levl[x][y];
            if (x == u.ux && y == u.uy)
                row[x] = '@';
            else if (IS_WALL_OR_SDOOR(lev->typ))
                row[x] = '0' + (lev->wall_info & WM_MASK);
            else if (lev->typ == CORR)
                row[x] = '#';
            else if (IS_ROOM(lev->typ) || IS_DOOR(lev->typ))
                row[x] = '.';
            else
                row[x] = 'x';
        }
        row[COLNO] = '\0';
        /* map column 0, levl[0][], is off the left edge of the screen */
        putstr(win, 0, &row[1]);
    }
    display_nhwindow(win, TRUE);
    destroy_nhwindow(win);
    return 0;
}

/* wizard mode variant of #terrain; internal levl[][].typ values in base-36 */
static void
wiz_map_levltyp(void)
{
    winid win;
    int x, y, terrain;
    char row[COLNO + 1];
    boolean istty = !strcmp(windowprocs.name, "tty");

    win = create_nhwindow(NHW_TEXT);
    /* map row 0, levl[][0], is drawn on the second line of tty screen */
    if (istty)
        putstr(win, 0, ""); /* tty only: blank top line */
    for (y = 0; y < ROWNO; y++) {
        /* map column 0, levl[0][], is off the left edge of the screen;
           it should always have terrain type "undiggable stone" */
        for (x = 1; x < COLNO; x++) {
            terrain = levl[x][y].typ;
            /* assumes there aren't more than 10+26+26 terrain types */
            row[x - 1] = (char) ((terrain == STONE && !may_dig(x, y))
                                    ? '*'
                                    : (terrain < 10)
                                       ? '0' + terrain
                                       : (terrain < 36)
                                          ? 'a' + terrain - 10
                                          : 'A' + terrain - 36);
        }
        x--;
        if (levl[0][y].typ != STONE || may_dig(0, y))
            row[x++] = '!';
        row[x] = '\0';
        putstr(win, 0, row);
    }

    {
        char dsc[BUFSZ];
        s_level *slev = Is_special(&u.uz);

        Sprintf(dsc, "D:%d,L:%d", u.uz.dnum, u.uz.dlevel);
        /* [dungeon branch features currently omitted] */
        /* special level features */
        if (slev) {
            Sprintf(eos(dsc), " \"%s\"", slev->name);
            /* special level flags (note: dungeon.def doesn't set `maze'
               or `hell' for any specific levels so those never show up) */
            if (slev->flags.maze_like)
                Strcat(dsc, " mazelike");
            if (slev->flags.hellish)
                Strcat(dsc, " hellish");
            if (slev->flags.town)
                Strcat(dsc, " town");
            if (slev->flags.rogue_like)
                Strcat(dsc, " roguelike");
            /* alignment currently omitted to save space */
        }
        /* level features */
        if (level.flags.nfountains)
            Sprintf(eos(dsc), " %c:%d", defsyms[S_fountain].sym,
                    (int) level.flags.nfountains);
        if (level.flags.nsinks)
            Sprintf(eos(dsc), " %c:%d", defsyms[S_sink].sym,
                    (int) level.flags.nsinks);
        if (is_levflag_has_vault(&level.flags))
            Strcat(dsc, " vault");
        if (is_levflag_has_shop(&level.flags))
            Strcat(dsc, " shop");
        if (is_levflag_has_temple(&level.flags))
            Strcat(dsc, " temple");
        if (is_levflag_has_smithy(&level.flags))
            Strcat(dsc, " smithy");
        if (is_levflag_has_npc_room(&level.flags))
            Strcat(dsc, " residence");
        if (is_levflag_has_court(&level.flags))
            Strcat(dsc, " throne");
        if (is_levflag_has_zoo(&level.flags))
            Strcat(dsc, " zoo");
        if (is_levflag_has_morgue(&level.flags))
            Strcat(dsc, " morgue");
        if (is_levflag_has_barracks(&level.flags))
            Strcat(dsc, " barracks");
        if (is_levflag_has_armory(&level.flags))
            Strcat(dsc, " armory");
        if (is_levflag_has_beehive(&level.flags))
            Strcat(dsc, " hive");
        if (is_levflag_has_garden(&level.flags))
            Strcat(dsc, " garden");
        if (is_levflag_has_library(&level.flags))
            Strcat(dsc, " library");
        if (is_levflag_has_dragonlair(&level.flags))
            Strcat(dsc, " dragonlair");
        if (is_levflag_has_swamp(&level.flags))
            Strcat(dsc, " swamp");
        /* level flags */
        if (is_levflag_noteleport(&level.flags))
            Strcat(dsc, " noTport");
        if (is_levflag_hardfloor(&level.flags))
            Strcat(dsc, " noDig");
        if (is_levflag_nommap(&level.flags))
            Strcat(dsc, " noMMap");
        if (!is_levflag_hero_memory(&level.flags))
            Strcat(dsc, " noMem");
        if (is_levflag_shortsighted(&level.flags))
            Strcat(dsc, " shortsight");
        if (is_levflag_graveyard(&level.flags))
            Strcat(dsc, " graveyard");
        if (is_levflag_is_maze_lev(&level.flags))
            Strcat(dsc, " maze");
        if (is_levflag_is_cavernous_lev(&level.flags))
            Strcat(dsc, " cave");
        if (is_levflag_arboreal(&level.flags))
            Strcat(dsc, " tree");
        if (Sokoban)
            Strcat(dsc, " sokoban-rules");
        /* non-flag info; probably should include dungeon branching
           checks (extra stairs and magic portals) here */
        if (Invocation_lev(&u.uz))
            Strcat(dsc, " invoke");
        if (On_W_tower_level(&u.uz))
            Strcat(dsc, " tower");
        /* append a branch identifier for completeness' sake */
        if (u.uz.dnum == main_dungeon_dnum)
            Strcat(dsc, " dungeon");
        else if (u.uz.dnum == mines_dnum)
            Strcat(dsc, " mines");
        else if (In_sokoban(&u.uz))
            Strcat(dsc, " sokoban");
        else if (u.uz.dnum == quest_dnum)
            Strcat(dsc, " quest");
        else if (Is_knox(&u.uz))
            Strcat(dsc, " ludios");
        else if (u.uz.dnum == gehennom_dnum)
            Strcat(dsc, " gehennom");
        else if (u.uz.dnum == tower_dnum)
            Strcat(dsc, " vlad");
        else if (In_endgame(&u.uz))
            Strcat(dsc, " endgame");
        else {
            /* somebody's added a dungeon branch we're not expecting */
            const char *brname = dungeons[u.uz.dnum].dname;

            if (!brname || !*brname)
                brname = "unknown";
            if (!strncmpi(brname, "the ", 4))
                brname += 4;
            Sprintf(eos(dsc), " %s", brname);
        }
        /* limit the line length to map width */
        if (strlen(dsc) >= COLNO)
            dsc[COLNO - 1] = '\0'; /* truncate */
        putstr(win, 0, dsc);
    }

    display_nhwindow(win, TRUE);
    destroy_nhwindow(win);
    return;
}

#if !defined(GNH_MOBILE) && defined(DEBUG)
/* Save monster list */
static int
wiz_save_monsters(void) /* Save a csv file for monsters */
{
    if (wizard) 
    {
        int i, j;
        pline("Starting writing monsters.csv...");
        const char* fq_save = "monsters.csv";
        int fd;

        (void)remove(fq_save);

#ifdef MAC
        fd = macopen(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, TEXT_TYPE);
#else
        fd = open(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, FCMASK);
#endif
        char buf[BUFSZ * 2];

        Sprintf(buf, "Name,Level,Move,AC,MC,MR,Alignment,GenoFlags,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < NATTK; j++)
        {
            Sprintf(buf, "Attack%d,Type,DmgType,DiceNum,DieSize,DmgPlus,MCAdj,", j+1);
            (void)write(fd, buf, strlen(buf));

        }

        Sprintf(buf, ",CorpseWeight,Nutrition,SoundType,Size,STR,DEX,CON,INT,WIS,CHA,");
        (void)write(fd, buf, strlen(buf));

        Sprintf(buf, "MResists,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < 32; j++)
        {
            Sprintf(buf, "%d,", j+1);
            (void)write(fd, buf, strlen(buf));
        }
        Sprintf(buf, "MConveys,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < 32; j++)
        {
            Sprintf(buf, "%d,", j + 1);
            (void)write(fd, buf, strlen(buf));
        }
        Sprintf(buf, "MFlags1,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < 32; j++)
        {
            Sprintf(buf, "%d,", j + 1);
            (void)write(fd, buf, strlen(buf));
        }
        Sprintf(buf, "MFlags2,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < 32; j++)
        {
            Sprintf(buf, "%d,", j + 1);
            (void)write(fd, buf, strlen(buf));
        }
        Sprintf(buf, "MFlags3,");
        (void)write(fd, buf, strlen(buf));
        for (j = 0; j < 32; j++)
        {
            Sprintf(buf, "%d,", j + 1);
            (void)write(fd, buf, strlen(buf));
        }
        Sprintf(buf, ",Difficulty,Color,");
        (void)write(fd, buf, strlen(buf));

        Sprintf(buf, ",STR-ToHit-Bonus,STR-DmgBonus,DEX-ToHit-Bonus,DEX-AC-Bonus,CON-HP-Bonus\n");
        (void)write(fd, buf, strlen(buf));


        for (i = LOW_PM; i < NUM_MONSTERS; i++)
        {
            Sprintf(buf, "%s,%d,%d,%d,%d,%d,%d,%llu,",
                mons[i].mname, 
                (int)mons[i].mlevel, (int)mons[i].mmove, 
                (int)mons[i].ac, (int)mons[i].mc, (int)mons[i].mr, 
                (int)mons[i].maligntyp, (unsigned long long)mons[i].geno);
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < NATTK; j++)
            {
                Sprintf(buf, ",%d,%d,%d,%d,%d,%d,", 
                    mons[i].mattk[j].aatyp, mons[i].mattk[j].adtyp, 
                    mons[i].mattk[j].damn, mons[i].mattk[j].damd, mons[i].mattk[j].damp, 
                    mons[i].mattk[j].mcadj);
                (void)write(fd, buf, strlen(buf));
            }

            Sprintf(buf, ",%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,", 
                mons[i].cwt, mons[i].cnutrit, mons[i].msound, mons[i].msize, 
                mons[i].str, mons[i].dex, mons[i].con, mons[i].intl, mons[i].wis, mons[i].cha);
            (void)write(fd, buf, strlen(buf));

            Sprintf(buf, ",");
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < 32; j++)
            {
                Sprintf(buf, "%d,", (mons[i].mresists & ((uint64_t)1 << j)) ? 1 : 0);
                (void)write(fd, buf, strlen(buf));
            }
            Sprintf(buf, ",");
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < 32; j++)
            {
                Sprintf(buf, "%d,", (mons[i].mconveys & ((uint64_t)1 << j)) ? 1 : 0);
                (void)write(fd, buf, strlen(buf));
            }
            Sprintf(buf, ",");
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < 32; j++)
            {
                Sprintf(buf, "%d,", (mons[i].mflags1 & ((uint64_t)1 << j)) ? 1 : 0);
                (void)write(fd, buf, strlen(buf));
            }
            Sprintf(buf, ",");
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < 32; j++)
            {
                Sprintf(buf, "%d,", (mons[i].mflags2 & ((uint64_t)1 << j)) ? 1 : 0);
                (void)write(fd, buf, strlen(buf));
            }
            Sprintf(buf, ",");
            (void)write(fd, buf, strlen(buf));
            for (j = 0; j < 32; j++)
            {
                Sprintf(buf, "%d,", (mons[i].mflags3 & ((uint64_t)1 << j)) ? 1 : 0);
                (void)write(fd, buf, strlen(buf));
            }
            Sprintf(buf, ",%d,%d,",
                mons[i].difficulty, mons[i].mcolor);
            (void)write(fd, buf, strlen(buf));
            Sprintf(buf, ",%d,%d,%d,%d,%0.1f\n",
                (int)strength_tohit_bonus_core(mons[i].str, TRUE), (int)strength_damage_bonus_core(mons[i].str, TRUE), dexterity_tohit_bonus(mons[i].dex), dexterity_ac_bonus(mons[i].dex),constitution_hp_bonus(mons[i].con));
            (void)write(fd, buf, strlen(buf));

        }
        (void)close(fd);

        pline("Done!");
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_monsters)));
    return 0;
}


/* Save tile data */
static int
wiz_save_tiledata(void) /* Save a csv file for tile data */
{
#ifdef USE_TILES
    if (wizard)
    {
        const char* fq_save = "tile_definition.csv";
        pline("Starting writing %s...", fq_save);
        int cnt = process_tiledata(0, fq_save, (int*)0, (uchar*)0);
        pline("Done writing %s. %d tiles written.", fq_save, cnt);
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_tiledata)));
#endif
    return 0;
}

/* Count tiles */
static int
wiz_count_tiles(void) /* Save a csv file for tile data */
{
#ifdef USE_TILES
    if (wizard)
    {
        int cnt = process_tiledata(2, (const char*)0, (int*)0, (uchar*)0);
        pline("There are %d tiles.", cnt);
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_count_tiles)));
#endif
    return 0;
}

static int
wiz_save_glyph2tiles(void) /* Save a csv file for tile data */
{
#ifdef USE_TILES
    if (wizard)
    {
        const char* fq_save = "glyph2tile_out.csv";
        int fd;
        char buf[BUFSZ];
        pline("Starting writing %s...", fq_save);
        (void)remove(fq_save);

#ifdef MAC
        fd = macopen(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, TEXT_TYPE);
#else
        fd = open(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, FCMASK);
#endif
        int i;
        for (i = 0; i < MAX_GLYPH; i++)
        {
            const char* header = "";
            const char* special = "";
            switch (i)
            {
            case GLYPH_MON_OFF:
                header = "MON_OFF";
                break;
            case GLYPH_BODY_OFF:
                header = "MON_BODY_OFF";
                break;
            case GLYPH_ATTACK_OFF:
                header = "MON_ATTACK_OFF";
                break;
            case GLYPH_THROW_OFF:
                header = "MON_THROW_OFF";
                break;
            case GLYPH_FIRE_OFF:
                header = "MON_FIRE_OFF";
                break;
            case GLYPH_CAST_NODIR_OFF:
                header = "MON_CAST_NODIR_OFF";
                break;
            case GLYPH_CAST_DIR_OFF:
                header = "MON_CAST_DIR_OFF";
                break;
            case GLYPH_SPECIAL_ATTACK_OFF:
                header = "MON_SPECIAL_ATTACK_OFF";
                break;
            case GLYPH_KICK_OFF:
                header = "MON_KICK_OFF";
                break;
            case GLYPH_ITEM_USE_OFF:
                header = "MON_ITEM_USE_OFF";
                break;
            case GLYPH_DOOR_USE_OFF:
                header = "MON_DOOR_USE_OFF";
                break;
            case GLYPH_DEATH_OFF:
                header = "MON_DEATH_OFF";
                break;
            case GLYPH_FEMALE_MON_OFF:
                header = "FEMALE_MON_OFF";
                break;
            case GLYPH_FEMALE_BODY_OFF:
                header = "FEMALE_BODY_MON_OFF";
                break;
            case GLYPH_FEMALE_ATTACK_OFF:
                header = "FEMALE_ATTACK_OFF";
                break;
            case GLYPH_FEMALE_THROW_OFF:
                header = "MON_FEMALE_THROW_OFF";
                break;
            case GLYPH_FEMALE_FIRE_OFF:
                header = "MON_FEMALE_FIRE_OFF";
                break;
            case GLYPH_FEMALE_CAST_NODIR_OFF:
                header = "MON_FEMALE_CAST_NODIR_OFF";
                break;
            case GLYPH_FEMALE_CAST_DIR_OFF:
                header = "MON_FEMALE_CAST_DIR_OFF";
                break;
            case GLYPH_FEMALE_SPECIAL_ATTACK_OFF:
                header = "MON_FEMALE_SPECIAL_ATTACK_OFF";
                break;
            case GLYPH_FEMALE_KICK_OFF:
                header = "MON_FEMALE_KICK_OFF";
                break;
            case GLYPH_FEMALE_ITEM_USE_OFF:
                header = "MON_FEMALE_ITEM_USE_OFF";
                break;
            case GLYPH_FEMALE_DOOR_USE_OFF:
                header = "MON_FEMALE_DOOR_USE_OFF";
                break;
            case GLYPH_FEMALE_DEATH_OFF:
                header = "MON_FEMALE_DEATH_OFF";
                break;
            case GLYPH_INVIS_OFF:
                header = "INVIS_OFF";
                break;
            case GLYPH_OBJ_OFF:
                header = "OBJ_OFF";
                break;
            case GLYPH_OBJ_MISSILE_OFF:
                header = "OBJ_MISSILE_OFF";
                break;
            case GLYPH_CMAP_OFF:
                header = "CMAP_OFF";
                break;
            case GLYPH_BROKEN_CMAP_OFF:
                header = "BROKEN_CMAP_OFF";
                break;
            case GLYPH_CMAP_VARIATION_OFF:
                header = "CMAP_VARIATION_OFF";
                break;
            case GLYPH_BROKEN_CMAP_VARIATION_OFF:
                header = "BROKEN_CMAP_VARIATION_OFF";
                break;
            case GLYPH_EXPLODE_OFF:
                header = "EXPLODE_OFF";
                break;
            case GLYPH_ZAP_OFF:
                header = "ZAP_OFF";
                break;
            case GLYPH_SWALLOW_OFF:
                header = "SWALLOW_OFF";
                break;
            case GLYPH_WARNING_OFF:
                header = "WARNING_OFF";
                break;
            case GLYPH_WORM_OFF:
                header = "EXPLODE_OFF";
                break;
            case GLYPH_ARTIFACT_OFF:
                header = "ARTIFACT_OFF";
                break;
            case GLYPH_ARTIFACT_MISSILE_OFF:
                header = "ARTIFACT_MISSILE_OFF";
                break;
            case GLYPH_STATUE_OFF:
                header = "STATUE_OFF";
                break;
            case GLYPH_FEMALE_STATUE_OFF:
                header = "FEMALE_STATUE_OFF";
                break;
            case GLYPH_PLAYER_OFF:
                header = "PLAYER_OFF";
                break;
            case GLYPH_PLAYER_ATTACK_OFF:
                header = "PLAYER_ATTACK_OFF";
                break;
            case GLYPH_PLAYER_THROW_OFF:
                header = "PLAYER_THROW_OFF";
                break;
            case GLYPH_PLAYER_FIRE_OFF:
                header = "PLAYER_FIRE_OFF";
                break;
            case GLYPH_PLAYER_CAST_NODIR_OFF:
                header = "PLAYER_CAST_NODIR_OFF";
                break;
            case GLYPH_PLAYER_CAST_DIR_OFF:
                header = "PLAYER_CAST_DIR_OFF";
                break;
            case GLYPH_PLAYER_SPECIAL_ATTACK_OFF:
                header = "PLAYER_SPECIAL_ATTACK_OFF";
                break;
            case GLYPH_PLAYER_KICK_OFF:
                header = "PLAYER_KICK_OFF";
                break;
            case GLYPH_PLAYER_ITEM_USE_OFF:
                header = "PLAYER_ITEM_USE_OFF";
                break;
            case GLYPH_PLAYER_DOOR_USE_OFF:
                header = "PLAYER_DOOR_USE_OFF";
                break;
            case GLYPH_PLAYER_DEATH_OFF:
                header = "PLAYER_DEATH_OFF";
                break;
            case GLYPH_SPECIAL_EFFECT_OFF:
                header = "SPECIAL_EFFECT_OFF";
                break;
            case GLYPH_SIMPLE_DOODAD_OFF:
                header = "SIMPLE_DOODAD_OFF";
                break;
            case GLYPH_MIRRORABLE_DOODAD_OFF:
                header = "MIRRORABLE_DOODAD_OFF";
                break;
            case GLYPH_CURSOR_OFF:
                header = "CURSOR_OFF";
                break;
            case GLYPH_HIT_TILE_OFF:
                header = "GENERAL_HIT_TILE_OFF";
                break;
            case GLYPH_GENERAL_TILE_OFF:
                header = "GENERAL_TILE_OFF";
                break;
            case GLYPH_UI_TILE_OFF:
                header = "GENERAL_UI_TILE_OFF";
                break;
            case GLYPH_SPELL_TILE_OFF:
                header = "GENERAL_SPELL_TILE_OFF";
                break;
            case GLYPH_SKILL_TILE_OFF:
                header = "GENERAL_SKILL_TILE_OFF";
                break;
            case GLYPH_COMMAND_TILE_OFF:
                header = "GENERAL_COMMAND_TILE_OFF";
                break;
            case GLYPH_BUFF_OFF:
                header = "BUFF_OFF";
                break;
            case GLYPH_REPLACEMENT_OFF:
                header = "REPLACEMENT_OFF";
                break;
            case GLYPH_ANIMATION_OFF:
                header = "ANIMATION_OFF";
                break;
            case GLYPH_ENLARGEMENT_OFF:
                header = "ENLARGEMENT_OFF";
                break;
            }
            if (strcmp(header, ""))
            {
                Sprintf(buf, "%s\n", header);
                (void)write(fd, buf, strlen(buf));
            }

            if (i == abs(u_to_glyph()))
                special = ",YOU";

            Sprintf(buf, "glyph=%d,tile=%d,repl=%d,flags=%d%s\n", i, glyph2tile[i], glyph2replacement[i], glyphtileflags[i], special);
            (void)write(fd, buf, strlen(buf));
        }

        (void)close(fd);
        pline("Done writing %s. %d glyphs written.", fq_save, MAX_GLYPH);
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_glyph2tiles)));
#endif
    return 0;
}


/* Save monster list */
static int
wiz_save_quest_texts(void) /* Save a csv file for monsters */
{
    if (wizard)
    {
        pline("Starting writing quest_texts.txt...");
        const char* fq_save = "quest_texts.txt";
        int fd;

        (void)remove(fq_save);

#ifdef MAC
        fd = macopen(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, TEXT_TYPE);
#else
        fd = open(fq_save, O_WRONLY | O_TEXT | O_CREAT | O_TRUNC, FCMASK);
#endif
        write_quest_texts(fd);

        (void)close(fd);
        pline("Done writing %s.", fq_save);
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_quest_texts)));

    return 0;
}

/* Save spells into .md files */
static int
wiz_save_spells(void)
{
    if (wizard)
    {
        write_spells();
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_spells)));

    return 0;
}

/* Save monsters into .md files */
static int
wiz_save_monsters_md(void)
{
    if (wizard)
    {
        write_monsters();
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_monsters_md)));

    return 0;
}

/* Save items into .md files */
static int
wiz_save_items_md(void)
{
    if (wizard)
    {
        write_items();
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(wiz_save_items_md)));

    return 0;
}

#endif /* !GNH_MOBILE && DEBUG */

/* temporary? hack, since level type codes aren't the same as screen
   symbols and only the latter have easily accessible descriptions */
static const char *levltyp[MAX_LEVTYPE + 2] = {
    "stone", 
    "vertical wall", 
    "horizontal wall", 
    "top-left corner wall",
    "top-right corner wall", 
    "bottom-left corner wall",
    "bottom-right corner wall", 
    "cross wall", "tee-up wall", 
    "tee-down wall",
    "tee-left wall", 
    "tee-right wall", 
    "drawbridge wall", 
    "tree",
    "secret door", 
    "secret corridor", 
    "pool", 
    "moat", 
    "water",
    "drawbridge up", 
    "lava pool", 
    "iron bars", 
    "door", 
    "corridor", 
    "room",
    "stairs", 
    "ladder", 
    "fountain", 
    "throne", 
    "sink", 
    "grave", 
    "brazier",
    "signpost",
    "anvil", 
    "altar", 
    "ice",
    "drawbridge down", 
    "air", 
    "cloud", 
    "grass", 
    "ground", 
    "unexplored",
    /* not a real terrain type, but used for undiggable stone
       by wiz_map_levltyp() */
    "unreachable/undiggable",
    /* padding in case the number of entries above is odd */
    ""
};

/* explanation of base-36 output from wiz_map_levltyp() */
static void
wiz_levltyp_legend(void)
{
    winid win;
    int i, j, last, c;
    const char *dsc, *fmt;
    char buf[BUFSZ];

    win = create_nhwindow(NHW_TEXT);
    putstr(win, 0, "#terrain encodings:");
    putstr(win, 0, "");
    fmt = " %c - %-28s"; /* TODO: include tab-separated variant for win32 */
    *buf = '\0';
    /* output in pairs, left hand column holds [0],[1],...,[N/2-1]
       and right hand column holds [N/2],[N/2+1],...,[N-1];
       N ('last') will always be even, and may or may not include
       the empty string entry to pad out the final pair, depending
       upon how many other entries are present in levltyp[] */
    last = SIZE(levltyp) & ~1;
    for (i = 0; i < last / 2; ++i)
        for (j = i; j < last; j += last / 2) {
            dsc = levltyp[j];
            c = !*dsc ? ' '
                   : !strncmp(dsc, "unreachable", 11) ? '*'
                      /* same int-to-char conversion as wiz_map_levltyp() */
                      : (j < 10) ? '0' + j
                         : (j < 36) ? 'a' + j - 10
                            : 'A' + j - 36;
            Sprintf(eos(buf), fmt, c, dsc);
            if (j > i) {
                putstr(win, 0, buf);
                *buf = '\0';
            }
        }
    display_nhwindow(win, TRUE);
    destroy_nhwindow(win);
    return;
}

/* #wizsmell command - test usmellmon(). */
static int
wiz_smell(void)
{
    int ans = 0;
    int mndx;  /* monster index */
    coord cc;  /* screen pos of unknown glyph */
    int glyph; /* glyph at selected position */

    cc.x = u.ux;
    cc.y = u.uy;
    mndx = 0; /* gcc -Wall lint */
    if (!olfaction(youmonst.data)) {
        You("are incapable of detecting odors in your present form.");
        return 0;
    }

    pline("You can move the cursor to a monster that you want to smell.");
    do {
        pline("Pick a monster to smell.");
        ans = getpos(&cc, TRUE, "a monster", CURSOR_STYLE_LOOK_CURSOR);
        if (ans < 0 || cc.x < 0) {
            return 0; /* done */
        }
        /* Convert the glyph at the selected position to a mndxbol. */
        glyph = glyph_at(cc.x, cc.y);
        if (glyph_is_monster(glyph))
            mndx = glyph_to_mon(glyph);
        else
            mndx = 0;
        /* Is it a monster? */
        if (mndx) {
            if (!usmellmon(&mons[mndx]))
                pline("That monster seems to give off no smell.");
        } else
            pline("That is not a monster.");
    } while (TRUE);
    return 0;
}

/* #wizinstrinsic command to set some intrinsics for testing */
static int
wiz_intrinsic(void)
{
    if (wizard) 
    {
        static const char wizintrinsic[] = "#wizintrinsic";
        static const char fmt[] = "You are%s %s.";
        winid win;
        anything any;
        char buf[BUFSZ];
        int i, j, n, p, amt;
        int64_t oldtimeout, newtimeout;
        const char *propname;
        menu_item *pick_list = (menu_item *) 0;

        any = zeroany;
        win = create_nhwindow(NHW_MENU);
        start_menu(win);
        for (i = 0; (propname = propertynames[i].prop_name) != 0; ++i) 
        {
            p = propertynames[i].prop_num;
            if (p == HALLUC_RES) 
            {
                /* Grayswandir vs hallucination; ought to be redone to
                   use u.uprops[HALLUC].blocked instead of being treated
                   as a separate property; letting in be manually toggled
                   even only in wizard mode would be asking for trouble... */
                continue;
            }
            if (p == FIRE_IMMUNITY) 
            {
                any.a_int = 0;
                add_menu(win, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, "--", FALSE);
            }
            any.a_int = i + 1; /* +1: avoid 0 */
            oldtimeout = u.uprops[p].intrinsic & TIMEOUT;
            if (oldtimeout)
                Sprintf(buf, "%-27s [%lli]", propname, (long long)oldtimeout);
            else
                Sprintf(buf, "%s", propname);
            add_menu(win, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
        }
        end_menu(win, "Which intrinsics?");
        n = select_menu(win, PICK_ANY, &pick_list);
        destroy_nhwindow(win);

        amt = 30; /* TODO: prompt for duration */
        for (j = 0; j < n; ++j) 
        {
            i = pick_list[j].item.a_int - 1; /* -1: reverse +1 above */
            p = propertynames[i].prop_num;
            oldtimeout = u.uprops[p].intrinsic & TIMEOUT;
            newtimeout = oldtimeout + (int64_t) amt;
            switch (p) 
            {
            case SICK:
            case FOOD_POISONED:
            case MUMMY_ROT:
            case SLIMED:
            case STONED:
                if (oldtimeout > 0L && newtimeout > oldtimeout)
                    newtimeout = oldtimeout;
                break;
            }

            switch (p) 
            {
            case BLINDED:
                make_blinded(newtimeout, TRUE);
                break;
#if 0       /* make_confused() only gives feedback when confusion is
             * ending so use the 'default' case for it instead */
            case CONFUSION:
                make_confused(newtimeout, TRUE);
                break;
#endif /*0*/
            case DEAF:
                make_deaf(newtimeout, TRUE);
                break;
            case HALLUC:
                make_hallucinated(newtimeout, TRUE, 0L);
                break;
            case SICK:
                make_sick(newtimeout, wizintrinsic, TRUE, 0);
                break;
            case FOOD_POISONED:
                make_food_poisoned(newtimeout, wizintrinsic, TRUE, 0);
                break;
            case MUMMY_ROT:
                make_mummy_rotted(newtimeout, wizintrinsic, TRUE, 0);
                break;
            case SLIMED:
                Sprintf(buf, fmt,
                        !Slimed ? "" : " still", "turning into slime");
                make_slimed(newtimeout, buf, KILLED_BY, wizintrinsic, 0);
                break;
            case STONED:
                Sprintf(buf, fmt,
                        !Stoned ? "" : " still", "turning into stone");
                make_stoned(newtimeout, buf, KILLED_BY, wizintrinsic, 0);
                break;
            case STUNNED:
                make_stunned(newtimeout, TRUE);
                break;
            case VOMITING:
                Sprintf(buf, fmt, !Vomiting ? "" : " still", "vomiting");
                make_vomiting(newtimeout, FALSE);
                pline1(buf);
                break;
            case WARN_OF_MON:
                if (!Warn_of_mon) {
                    context.warntype.speciesidx = PM_GRID_BUG;
                    context.warntype.species
                                         = &mons[context.warntype.speciesidx];
                }
                goto def_feedback;
            case LEVITATION:
            case LEVITATION_FROM_SPELL:
            case FLYING:
                float_vs_flight();
                /*FALLTHRU*/
            default:
            def_feedback:
                pline("Timeout for %s %s %d.", propertynames[i].prop_name,
                      oldtimeout ? "increased by" : "set to", amt);
                incr_itimeout(&u.uprops[p].intrinsic, amt);
                refresh_u_tile_gui_info(TRUE);
                break;
            }
            context.botl = 1; /* probably not necessary... */
        }
        if (n >= 1)
            free((genericptr_t) pick_list);
        doredraw();
    } 
    else
        pline(unavailcmd, visctrl((int) cmd_from_func(wiz_intrinsic)));

    return 0;
}

/* #wizrumorcheck command - verify each rumor access */
static int
wiz_rumor_check(void)
{
    rumor_check();
    return 0;
}

/* #terrain command -- show known map, inspired by crawl's '|' command */
static int
doterrain(void)
{
    winid men;
    menu_item *sel;
    anything any;
    int n;
    int which;

    /*
     * normal play: choose between known map without mons, obj, and traps
     *  (to see underlying terrain only), or
     *  known map without mons and objs (to see traps under mons and objs), or
     *  known map without mons (to see objects under monsters);
     * explore mode: normal choices plus full map (w/o mons, objs, traps);
     * wizard mode: normal and explore choices plus
     *  a dump of the internal levl[][].typ codes w/ level flags, or
     *  a legend for the levl[][].typ codes dump
     */
    men = create_nhwindow(NHW_MENU);
    start_menu_style(men, GHMENU_STYLE_CHOOSE_COMMAND);
    any = zeroany;
    any.a_int = 1;
    add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
             "known map without monsters, objects, and traps",
             MENU_SELECTED);
    any.a_int = 2;
    add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
             "known map without monsters and objects",
             MENU_UNSELECTED);
    any.a_int = 3;
    add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
             "known map without monsters",
             MENU_UNSELECTED);
    if (discover || wizard) {
        any.a_int = 4;
        add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                 "full map without monsters, objects, and traps",
                 MENU_UNSELECTED);
        if (wizard) {
            any.a_int = 5;
            add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                     "internal levl[][].typ codes in base-36",
                     MENU_UNSELECTED);
            any.a_int = 6;
            add_menu(men, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR,
                     "legend of base-36 levl[][].typ codes",
                     MENU_UNSELECTED);
        }
    }
    end_menu(men, "View which?");

    n = select_menu(men, PICK_ONE, &sel);
    destroy_nhwindow(men);
    /*
     * n <  0: player used ESC to cancel;
     * n == 0: preselected entry was explicitly chosen and got toggled off;
     * n == 1: preselected entry was implicitly chosen via <space>|<enter>;
     * n == 2: another entry was explicitly chosen, so skip preselected one.
     */
    which = (n < 0) ? -1 : (n == 0) ? 1 : sel[0].item.a_int;
    if (n > 1 && which == 1)
        which = sel[1].item.a_int;
    if (n > 0)
        free((genericptr_t) sel);

    switch (which) {
    case 1: /* known map */
        reveal_terrain(0, TER_MAP);
        break;
    case 2: /* known map with known traps */
        reveal_terrain(0, TER_MAP | TER_TRP);
        break;
    case 3: /* known map with known traps and objects */
        reveal_terrain(0, TER_MAP | TER_TRP | TER_OBJ);
        break;
    case 4: /* full map */
        reveal_terrain(1, TER_MAP);
        break;
    case 5: /* map internals */
        wiz_map_levltyp();
        break;
    case 6: /* internal details */
        wiz_levltyp_legend();
        break;
    default:
        break;
    }
    return 0; /* no time elapses */
}

/* -enlightenment and conduct- */
static winid en_win = WIN_ERR;
static boolean en_via_menu = FALSE;
static const char You_[] = "You ", are[] = "are ", were[] = "were ",
                  have[] = "have ", had[] = "had ", can[] = "can ",
                  could[] = "could ", cannot[] = "cannot ", could_not[] = "could not ";
static const char have_been[] = "have been ", have_never[] = "have never ", have_not[] = "have not ", had_not[] = "had not ",
                  never[] = "never ";

#define enl_msg(prefix, present, past, suffix, ps) \
    enlght_line(prefix, final ? past : present, suffix, ps, FALSE)
#define enl_msg2(prefix, present, past, suffix, ps) \
    enlght_line(prefix, final ? past : present, suffix, ps, TRUE)
#define you_are(attr, ps) enl_msg(You_, are, were, attr, ps)
#define you_have(attr, ps) enl_msg(You_, have, had, attr, ps)
#define you_have_not(attr, ps) enl_msg(You_, have_not, had_not, attr, ps)
#define you_have_not2(attr) enl_msg2(You_, have_not, had_not, attr, "")
#define you_can(attr, ps) enl_msg(You_, can, could, attr, ps)
#define you_cannot(attr, ps) enl_msg(You_, cannot, could_not, attr, ps)
#define you_have_been(goodthing) enl_msg(You_, have_been, were, goodthing, "")
#define you_have_never(badthing) \
    enl_msg(You_, have_never, never, badthing, "")
#define you_have_X(something) \
    enl_msg(You_, have, (const char *) "", something, "")

static void
enlght_out(const char *buf, int attr)
{
    if (en_via_menu) {
        anything any;

        any = zeroany;
        add_menu(en_win, NO_GLYPH, &any, 0, 0, attr, NO_COLOR, buf, FALSE);
    } else
        putstr(en_win, attr, buf);
}

static void
enlght_line(const char *start, const char *middle, const char *end, const char *ps, boolean parentheses)
{
    char buf[OBUFSZ + BUFSZ];

    Sprintf(buf, " %s%s%s%s%s.%s", parentheses ? "(" : "", start, middle, end, ps, parentheses ? ")" : "");
    enlght_out(buf, ATR_NONE);
}

/* format increased chance to hit or damage or defense (Protection) */
static char *
enlght_combatinc(const char *inctyp, int incamt, int final, char *outbuf)
{
    const char *modif, *bonus;
    boolean invrt;
    int absamt;

    absamt = abs(incamt);
    /* Protection amount is typically larger than damage or to-hit;
       reduce magnitude by a third in order to stretch modifier ranges
       (small:1..5, moderate:6..10, large:11..19, huge:20+) */
    if (!strcmp(inctyp, "defense"))
        absamt = (absamt * 2) / 3;

    if (absamt <= 3)
        modif = "small";
    else if (absamt <= 6)
        modif = "moderate";
    else if (absamt <= 12)
        modif = "large";
    else
        modif = "huge";

    modif = !incamt ? "no" : an(modif); /* ("no" case shouldn't happen) */
    bonus = (incamt >= 0) ? "bonus" : "penalty";
    /* "bonus <foo>" (to hit) vs "<bar> bonus" (damage, defense) */
    invrt = strcmp(inctyp, "to hit") ? TRUE : FALSE;

    Sprintf(outbuf, "%s %s %s", modif, invrt ? inctyp : bonus,
            invrt ? bonus : inctyp);
    if (final || wizard)
        Sprintf(eos(outbuf), " (%s%d)", (incamt > 0) ? "+" : "", incamt);

    return outbuf;
}

/* report half physical or half spell damage */
static void
enlght_halfdmg(int category, int final)
{
    const char *category_name;
    char buf[BUFSZ];

    switch (category) {
    case HALF_PHYSICAL_DAMAGE:
        category_name = "physical";
        break;
    case HALF_PHYSICAL_DAMAGE_AGAINST_UNDEAD_AND_DEMONS:
        category_name = "physical";
        break;
    case HALF_SPELL_DAMAGE:
        category_name = "spell";
        break;
    default:
        category_name = "unknown";
        break;
    }
    Sprintf(buf, " %s %s damage%s", (final || wizard) ? "half" : "reduced",
            category_name, category == HALF_PHYSICAL_DAMAGE_AGAINST_UNDEAD_AND_DEMONS ? " from undead and demons" : "");
    enl_msg(You_, "take", "took", buf, from_what(category));
}

/* is hero actively using water walking capability on water (or lava)? */
static boolean
walking_on_water(void)
{
    if (u.uinwater || Moves_above_ground)
        return FALSE;
    return (boolean) (Walks_on_water
                      && (is_pool(u.ux, u.uy) || is_lava(u.ux, u.uy)));
}

/*
 * Parameters:
 *   propindx: index of a property which can be conveyed by worn item
 */
/* check whether hero is wearing something that player definitely knows
   confers the target property; item must have been seen and its type
   discovered but it doesn't necessarily have to be fully identified */
static boolean
cause_known(int propindx)
{
    struct obj *o;

    /* simpler than from_what()/what_gives(); we don't attempt to
       handle artifacts and we deliberately ignore wielded items */

    for (o = invent; o; o = o->nobj) 
    {
        //if (!object_stats_known(o))
        //    continue;

        if (item_is_giving_known_power(o, propindx))
            return TRUE;
    }
    return FALSE;
}

/* appends a cause from from_what() to an enlightenment cause list, joined with " and"; truncates at bufsize */
static void
append_enlightenment_cause(char *buf, size_t bufsize, const char *cause)
{
    size_t len = strlen(buf);

    if (!cause || !*cause || len + 1 >= bufsize)
        return;
    if (len > 0)
    {
        (void) strncat(buf, " and", bufsize - len - 1);
        len = strlen(buf);
    }
    (void) strncat(buf, cause, bufsize - len - 1);
}

boolean 
object_stats_known(struct obj *obj)
{
    if (!obj)
        return FALSE;

    boolean statsknown = obj->oartifact ? is_obj_aknown(obj) && is_obj_nknown(obj) : objects[obj->otyp].oc_name_known;
    boolean dknown = is_obj_dknown(obj);
    return (statsknown && dknown);
}


/*
 * Parameters:
 *   resultbuf: should be at least [7] to hold "18/100\0"
 */
/* format a characteristic value, accommodating Strength's strangeness */
static char *
attrval(int attrindx, int attrvalue, char resultbuf[])
{
    if (attrindx != A_STR || attrvalue <= 18)
        Sprintf(resultbuf, "%d", attrvalue);
    else if (attrvalue > STR18(100)) /* 19 to 25 */
        Sprintf(resultbuf, "%d", attrvalue - 100);
    else /* simplify "18/ **" to be "18/100" */
        Sprintf(resultbuf, "18/%02d", attrvalue - 18);
    return resultbuf;
}

/* AI snapshot: every property the player knows the hero to have, with where
   it comes from; the set the character statistics screen lists */
static void
known_properties_enlightenment(void)
{
    char buf[BUFSZ * 2];
    boolean known_props[MAX_PROPS];
    struct propname pn;
    struct obj *otmp;
    const char *nam, *sep;
    int64_t innate;
    int prop;
    boolean found = FALSE, anyitem;

    get_known_props(known_props);
    enlght_out(" ", ATR_HALF_SIZE);
    enlght_out("Known properties:", ATR_SUBHEADING);
    for (prop = 1; prop <= LAST_PROP; prop++)
    {
        if (!known_props[prop])
            continue;
        pn = get_property_name_ex(prop);
        if (!pn.prop_noun || !*pn.prop_noun)
            continue;

        Sprintf(buf, " %s", pn.prop_noun);
        *(buf + 1) = highc(*(buf + 1));
        if (pn.prop_desc)
            Sprintf(eos(buf), " (%s)", pn.prop_desc);

        sep = ": ";
        innate = u.uprops[prop].intrinsic & (INTRINSIC | FROM_FORM);
        if (innate)
        {
            Sprintf(eos(buf), "%sfrom %s", sep,
                    (innate & FROM_RACE) ? "race"
                    : (innate & FROM_ROLE) ? "role"
                    : (innate & FROM_ACQUIRED) ? "an acquired intrinsic"
                    : "polymorphed form");
            sep = "; ";
        }

        anyitem = FALSE;
        if (u.uprops[prop].extrinsic)
        {
            for (otmp = invent; otmp; otmp = otmp->nobj)
            {
                if (!item_is_giving_known_power(otmp, prop))
                    continue;
                nam = cxname(otmp);
                /* "; from x - ", the name, and room for the clause below */
                if (strlen(buf) + strlen(nam) + 40 >= sizeof buf)
                    break;
                Sprintf(eos(buf), "%sfrom %c - %s", sep, otmp->invlet, nam);
                sep = "; ";
                anyitem = TRUE;
            }
            /* get_known_props() goes by what_gives(), which also covers
               carried and invoked artifacts */
            if (!anyitem && (otmp = what_gives(prop, TRUE)) != 0 
                && (nam = cxname(otmp)) != 0 && strlen(buf) + strlen(nam) + 40 < sizeof buf)
            {
                Sprintf(eos(buf), "%sfrom %c - %s", sep, otmp->invlet, nam);
                sep = "; ";
            }
        }

        if ((u.uprops[prop].intrinsic & TIMEOUT) != 0
            && !property_definitions[prop].recurring)
            Sprintf(eos(buf), "%stemporary effect", sep);

        enlght_out(buf, ATR_NONE);
        found = TRUE;
    }
    if (!found)
        enlght_out(" None known to the player.", ATR_NONE);
    enlght_out(" Properties the player has not learned of are not listed.",
               ATR_NONE);
}

/*
 * Parameters:
 *   mode: BASICENLIGHTENMENT | MAGICENLIGHTENMENT | GAMEENLIGHTENMENT
 *   final: ENL_GAMEINPROGRESS:0, ENL_GAMEOVERALIVE, ENL_GAMEOVERDEAD
 */
void
enlightenment(int mode, int final)
{
    char buf[BUFSZ], tmpbuf[BUFSZ];
    int glyph = player_to_glyph_index(urole.rolenum, urace.racenum, Ufemale, u.ualign.type, 0) + GLYPH_PLAYER_OFF;
    int gui_glyph = maybe_get_replaced_glyph(glyph, u.ux, u.uy, data_to_replacement_info(glyph, LAYER_MONSTER, (struct obj*)0, &youmonst, 0UL, 0UL, 0UL, MAT_NONE, 0));

    en_win = create_nhwindow_ex(NHW_MENU, GHWINDOW_STYLE_ENLIGHTENMENT_SCREEN, gui_glyph, extended_create_window_info_from_mon(&youmonst));
    en_via_menu = !final && !iflags.in_dumplog;
    if (en_via_menu)
        start_menu_style(en_win, GHMENU_STYLE_ATTRIBUTES);

    Strcpy(tmpbuf, plname);
    *tmpbuf = highc(*tmpbuf); /* same adjustment as bottom line */
    /* as in background_enlightenment, when poly'd we need to use the saved
       gender in u.mfemale rather than the current you-as-monster gender */
#ifdef GNH_MOBILE
    if (final || iflags.in_dumplog)
#endif
    {
        Sprintf(buf, "%s the %s's attributes:", tmpbuf,
            (Ufemale && urole.name.f)
            ? urole.name.f
            : urole.name.m);

        /* title */
        enlght_out(buf, ATR_HEADING); /* "Conan the Archaeologist's attributes:" */
    }

    /* background and characteristics; ^X or end-of-game disclosure */
    if (mode & BASICENLIGHTENMENT) {
        /* role, race, alignment, deities, dungeon level, time, experience */
        background_enlightenment(mode, final);
        /* hit points, energy points, armor class, gold */
        basics_enlightenment(mode, final);
        /* strength, dexterity, &c */
        characteristics_enlightenment(mode, final);
    }
    /* lost levels, drained maximums and lowered attributes, if any;
       shown for both basic and magic enlightenment */
    losses_enlightenment(mode, final);
    /* expanded status line information, including things which aren't
       included there due to space considerations--such as obvious
       alternative movement indicators (riding, levitation, &c), and
       various troubles (turning to stone, trapped, confusion, &c);
       shown for both basic and magic enlightenment */
    status_enlightenment(mode, final);
    if (iflags.dumping_ai_snapshot)
        known_properties_enlightenment();
    /* remaining attributes; shown for potion,&c or wizard mode and
       explore mode ^X or end of game disclosure */
    if (mode & MAGICENLIGHTENMENT) {
        /* intrinsics and other traditional enlightenment feedback */
        attributes_enlightenment(mode, final);
    }

    if (mode & GAMEENLIGHTENMENT) {
        /* game status */
        game_enlightenment(mode, final);
    }

    if (!en_via_menu) 
    {
        display_nhwindow(en_win, TRUE);
    }
    else 
    {
        menu_item *selected = 0;
        if ((windowprocs.wincap2 & WC2_MENU_PROPER_SUBTITLE) != 0)
        {
            Sprintf(buf, "%s the %s", tmpbuf,
                (Ufemale && urole.name.f)
                ? urole.name.f
                : urole.name.m);

            /* title */
            //enlght_out(buf, ATR_TITLE); /* "Conan the Archaeologist" */
            //Sprintf(buf, "Attributes");
            //enlght_out(buf, ATR_SUBTITLE); /* "Attributes" */

            end_menu_ex(en_win, "Attributes", buf);
        }
        else
        {
            end_menu(en_win, (char*)0);
        }
        if (select_menu(en_win, PICK_NONE, &selected) > 0)
            free((genericptr_t) selected);
        en_via_menu = FALSE;
    }
    destroy_nhwindow(en_win);
    en_win = WIN_ERR;
}

/*ARGSUSED*/
/* display role, race, alignment and such to en_win */
static void
background_enlightenment(int unused_mode UNUSED, int final)
{
    const char *role_titl, *rank_titl;
    int innategend, difgend, difalgn;
    char buf[BUFSZ], tmpbuf[BUFSZ];

    /* note that if poly'd, we need to use u.mfemale instead of flags.female
       to access hero's saved gender-as-human/elf/&c rather than current one */
    innategend = Ufemale ? 1 : 0;
    role_titl = (innategend && urole.name.f) ? urole.name.f : urole.name.m;
    rank_titl = rank_of(u.ulevel, Role_switch, innategend);
#ifndef GNH_MOBILE
    enlght_out(" ", ATR_HALF_SIZE); /* separator after title */
#endif
    enlght_out("Background:", ATR_SUBHEADING);

    /* if polymorphed, report current shape before underlying role;
       will be repeated as first status: "you are transformed" and also
       among various attributes: "you are in beast form" (after being
       told about lycanthropy) or "you are polymorphed into <a foo>"
       (with countdown timer appended for wizard mode); we really want
       the player to know he's not a samurai at the moment... */
    if (Upolyd) {
        struct permonst *uasmon = youmonst.data;

        tmpbuf[0] = '\0';
        /* here we always use current gender, not saved role gender */
        if (!is_male(uasmon) && !is_female(uasmon) && !is_neuter(uasmon))
            Sprintf(tmpbuf, "%s ", genders[flags.female ? 1 : 0].adj);
        Sprintf(buf, "%sin %s%s form", !final ? "currently " : "", tmpbuf,
                pm_monster_name(uasmon, flags.female));
        you_are(buf, "");
    }

    /* report role; omit gender if it's redundant (eg, "female priestess") */
    tmpbuf[0] = '\0';
    if (!urole.name.f
        && ((urole.allow & ROLE_GENDMASK) == (ROLE_MALE | ROLE_FEMALE)
            || innategend != flags.initgend))
        Sprintf(tmpbuf, "%s ", genders[innategend].adj);
    buf[0] = '\0';
    if (Upolyd)
        Strcpy(buf, "actually "); /* "You are actually a ..." */
    if (!strcmpi(rank_titl, role_titl)) {
        /* omit role when rank title matches it */
        Sprintf(eos(buf), "%s, level %d %s%s", an(rank_titl), u.ulevel,
                tmpbuf, urace.noun);
    } else {
        Sprintf(eos(buf), "%s, a level %d %s%s %s", an(rank_titl), u.ulevel,
                tmpbuf, urace.adj, role_titl);
    }
    you_are(buf, "");

    /* report alignment (bypass you_are() in order to omit ending period);
       adverb is used to distinguish between temporary change (helm of opp.
       alignment), permanent change (one-time conversion), and original */
    Sprintf(buf, " %s%s%s, %son a mission for %s",
            You_, !final ? are : were,
            align_str(u.ualign.type),
            /* helm of opposite alignment (might hide conversion) */
            (u.ualign.type != u.ualignbase[A_CURRENT])
               /* what's the past tense of "currently"? if we used "formerly"
                  it would sound like a reference to the original alignment */
               ? (!final ? "currently " : "temporarily ")
               /* permanent conversion */
               : (u.ualign.type != u.ualignbase[A_ORIGINAL])
                  /* and what's the past tense of "now"? certainly not "then"
                     in a context like this...; "belatedly" == weren't that
                     way sooner (in other words, didn't start that way) */
                  ? (!final ? "now " : "belatedly ")
                  /* atheist (ignored in very early game) */
                  : (!u.uconduct.gnostic && moves > 1000L)
                     ? "nominally "
                     /* lastly, normal case */
                     : "",
            u_gname());

    boolean usenextrow = TRUE;
#ifdef GNH_MOBILE
    usenextrow = (boolean)(final || iflags.in_dumplog);
#endif
    if (usenextrow)
    {
        enlght_out(buf, ATR_NONE);
        Strcpy(buf, "");
    }

    /* show the rest of this game's pantheon (finishes previous sentence)
       [appending "also Moloch" at the end would allow for straightforward
       trailing "and" on all three aligned entries but looks too verbose] */
    Sprintf(eos(buf), " who %s opposed by", !final ? "is" : "was");
    if (u.ualign.type != A_LAWFUL)
        Sprintf(eos(buf), " %s (%s) and", align_gname(A_LAWFUL),
                align_str(A_LAWFUL));
    if (u.ualign.type != A_NEUTRAL)
        Sprintf(eos(buf), " %s (%s)%s", align_gname(A_NEUTRAL),
                align_str(A_NEUTRAL),
                (u.ualign.type != A_CHAOTIC) ? " and" : "");
    if (u.ualign.type != A_CHAOTIC)
        Sprintf(eos(buf), " %s (%s)", align_gname(A_CHAOTIC),
                align_str(A_CHAOTIC));
    Strcat(buf, "."); /* terminate sentence */
    enlght_out(buf, ATR_NONE);

    /* show original alignment,gender,race,role if any have been changed;
       giving separate message for temporary alignment change bypasses need
       for tricky phrasing otherwise necessitated by possibility of having
       helm of opposite alignment mask a permanent alignment conversion */
    difgend = (innategend != flags.initgend);
    difalgn = (((u.ualign.type != u.ualignbase[A_CURRENT]) ? 1 : 0)
               + ((u.ualignbase[A_CURRENT] != u.ualignbase[A_ORIGINAL])
                  ? 2 : 0));
    if (difalgn & 1) { /* have temporary alignment so report permanent one */
        Sprintf(buf, "actually %s", align_str(u.ualignbase[A_CURRENT]));
        you_are(buf, "");
        difalgn &= ~1; /* suppress helm from "started out <foo>" message */
    }
    if (difgend || difalgn) { /* sex change or perm align change or both */
        Sprintf(buf, " You started out %s%s%s.",
                difgend ? genders[flags.initgend].adj : "",
                (difgend && difalgn) ? " and " : "",
                difalgn ? align_str(u.ualignbase[A_ORIGINAL]) : "");
        enlght_out(buf, ATR_NONE);
    }

    /* 3.6.2: dungeon level, so that ^X really has all status info as
       claimed by the comment below; this reveals more information than
       the basic status display, but that's one of the purposes of ^X;
       similar information is revealed by #overview; the "You died in
       <location>" given by really_done() is more rudimentary than this */
    *buf = *tmpbuf = '\0';
    if (In_endgame(&u.uz)) {
        int egdepth = observable_depth(&u.uz);

        (void) endgamelevelname(tmpbuf, egdepth);
        Sprintf(buf, "in the endgame, on the %s%s",
                !strncmp(tmpbuf, "Plane", 5) ? "Elemental " : "", tmpbuf);
    } else if (Is_knox(&u.uz)) {
        /* this gives away the fact that the knox branch is only 1 level */
        Sprintf(buf, "on the %s level", dungeons[u.uz.dnum].dname);
        /* TODO? maybe phrase it differently when actually inside the fort,
           if we're able to determine that (not trivial) */
    } else {
        char dgnbuf[QBUFSZ];

        Strcpy(dgnbuf, dungeons[u.uz.dnum].dname);
        if (!strncmpi(dgnbuf, "The ", 4))
            *dgnbuf = lowc(*dgnbuf);
        Sprintf(tmpbuf, "level %d",
                In_quest(&u.uz) ? dunlev(&u.uz) : depth(&u.uz));
        /* TODO? maybe extend this bit to include various other automatic
           annotations from the dungeon overview code */
        if (Is_really_rogue_level(&u.uz))
            Strcat(tmpbuf, ", a primitive area");
        else if (Is_bigroom(&u.uz) && !Blind)
            Strcat(tmpbuf, ", a very big room");
        Sprintf(buf, "in %s, on %s", dgnbuf, tmpbuf);
    }
    you_are(buf, "");

    /* this is shown even if the 'time' option is off */
    if (moves == 1L) {
        you_have("just started your adventure", "");
    } else {
        /* 'turns' grates on the nerves in this context... */
        Sprintf(buf, "the dungeon %lld turn%s ago", (long long)moves, plur(moves));
        /* same phrasing for current and final: "entered" is unconditional */
        enlght_line(You_, "entered ", buf, "", FALSE);
    }
    if (!Upolyd) {
        /* flags.showexp does not matter */
        /* experience level is already shown above */
        Sprintf(buf, "%-1lld experience point%s", (long long)u.uexp, plur(u.uexp));
        if (wizard) {
            if (u.ulevel < 30) {
                int ulvl = (int) u.ulevel;
                int64_t nxtlvl = newuexp(ulvl);
                /* int64_t oldlvl = (ulvl > 1) ? newuexp(ulvl - 1) : 0; */

                Sprintf(eos(buf), ", %lld %s%sneeded to attain level %d",
                    (long long)(nxtlvl - u.uexp), (u.uexp > 0) ? "more " : "",
                        !final ? "" : "were ", (ulvl + 1));
            }
        }
        you_have(buf, "");
    }

    Sprintf(buf, "%lld", (long long)get_current_game_score());
    enl_msg("Your game score ", "is ", "was ", buf, "");
}

/* hit points, energy points, armor class -- essential information which
   doesn't fit very well in other categories */
/*ARGSUSED*/
static void
basics_enlightenment(int mode UNUSED, int final)
{
    static const char Power[] = "mana";
    char buf[BUFSZ];
    int pw = u.uen, hp = (Upolyd ? u.mh : u.uhp),
        pwmax = u.uenmax, hpmax = (Upolyd ? u.mhmax : u.uhpmax);

    enlght_out(" ", ATR_HALF_SIZE); /* separator after background */
    enlght_out("Basics:", ATR_SUBHEADING);

    if (hp < 0)
        hp = 0;
    /* "1 out of 1" rather than "all" if max is only 1; should never happen */
    if (hp == hpmax && hpmax > 1)
        Sprintf(buf, "%d hit points in total", hpmax);
    else
        Sprintf(buf, "%d out of %d hit point%s", hp, hpmax, plur(hpmax));
    you_have(buf, "");

    /* low max energy is feasible, so handle couple of extra special cases */
    if (pwmax == 0 || (pw == pwmax && pwmax == 2)) /* both: "all 2" is silly */
        Sprintf(buf, "%s %s", !pwmax ? "no" : "both", Power);
    else if (pw == pwmax && pwmax > 2)
        Sprintf(buf, "%d %s in total", pwmax, Power);
    else
        Sprintf(buf, "%d out of %d %s", pw, pwmax, Power);
    you_have(buf, "");

    if (Upolyd) {
        switch (mons[u.umonnum].mlevel) {
        case 0:
            /* status line currently being explained shows "HD:0" */
            Strcpy(buf, "0 hit dice (actually 1/2)");
            break;
        case 1:
            Strcpy(buf, "1 hit die");
            break;
        default:
            Sprintf(buf, "%d hit dice", (int)mons[u.umonnum].mlevel);
            break;
        }
        you_have(buf, "");
    }

    Sprintf(buf, "%d", u.uac);
    enl_msg("Your armor class ", "is ", "was ", buf, "");

    Sprintf(buf, "%d (%d%% chance)", u.umc, magic_negation_percentage(u.umc));
    enl_msg("Your magic cancellation ", "is ", "was ", buf, "");

    /* gold; similar to doprgold(#seegold) but without shop billing info;
       same amount as shown on status line which ignores container contents */
    {
        static const char Your_wallet[] = "Your wallet ";
        int64_t umoney = money_cnt(invent);

        if (!umoney) {
            enl_msg(Your_wallet, "is ", "was ", "empty", "");
        } else {
            Sprintf(buf, "%lld %s", (long long)umoney, currency(umoney));
            enl_msg(Your_wallet, "contains ", "contained ", buf, "");
        }
    }

    if (flags.pickup) {
        char ocl[MAX_OBJECT_CLASSES + 1];

        Strcpy(buf, "on");
        oc_to_str(flags.pickup_types, ocl);
        Sprintf(eos(buf), " for %s%s%s",
                *ocl ? "'" : "", *ocl ? ocl : "all types", *ocl ? "'" : "");
        if (flags.pickup_thrown && *ocl) /* *ocl: don't show if 'all types' */
            Strcat(buf, " plus thrown");
        if (iflags.autopickup_exceptions[AP_GRAB]
            || iflags.autopickup_exceptions[AP_LEAVE])
            Strcat(buf, ", with exceptions");
    } 
    else if (flags.pickup_thrown)
    {
        Strcpy(buf, "on for thrown only");
    }
    else
        Strcpy(buf, "off");
    enl_msg("Autopickup ", "is ", "was ", buf, "");
}

static void
game_enlightenment(int mode UNUSED, int final)
{
    char buf[BUFSZ];

    enlght_out(" ", ATR_HALF_SIZE); /* separator after background */
    enlght_out("Game:", ATR_SUBHEADING);

    const char* game_dif_text = get_game_difficulty_text(context.game_difficulty);
    Strcpy(buf, game_dif_text);
    double monster_damage_mult = 1;
    double monster_hp_mult = 1;
    get_game_difficulty_multipliers(&monster_damage_mult, &monster_hp_mult);
    int pct_monster_dmg_mult = (int)(monster_damage_mult * 100);
    int pct_player_dmg_mult = (int)((1 / monster_hp_mult) * 100);
    char difficultybuf[BUFSZ * 2];
    Sprintf(difficultybuf, " (%d%% damage by monsters, %d%% by player)", pct_monster_dmg_mult, pct_player_dmg_mult);
    enl_msg("Your game difficulty ", "is ", "was ", buf, difficultybuf);

    char modebuf[BUFSZ * 2];
    Sprintf(modebuf, " mode (%s)", get_game_mode_description());
    enl_msg("You ", "are playing in ", "were playing in ", get_game_mode_text(TRUE), modebuf);

    print_realtime(modebuf, get_current_game_duration());
    Sprintf(buf, "%s", modebuf);
    enl_msg("You ", "have been playing the game for ", "had been playing the game for ", buf, "");

    /* where the save file lives and whether it is tracked has no bearing
       on play, so the AI snapshot leaves it out */
    if (!iflags.dumping_ai_snapshot)
    {
        if (iflags.save_file_secure)
        {
            enl_msg("You ", "are ", "were ", "playing the game on a secure server", "");
        }
        else
        {
            if (!iflags.save_file_tracking_supported)
                enl_msg("Save file tracking ", "is ", "was ", "not supported on your platform", "");
            else
            {
                if (wizard || discover || CasualMode)
                {
                    enl_msg("Your game mode ", "is ", "was ", "not eligible for save file tracking", "");
                }
                else
                {
                    if (!iflags.save_file_tracking_needed)
                    {
                        enl_msg("Save file tracking ", "is ", "was ", "supported but not needed on your platform", "");
                    }
                    else
                    {
                        enl_msg("Save file tracking ", "is ", "was ", "supported and needed on your platform", "");
                        enl_msg("Save file tracking ", "is ", "was ", iflags.save_file_tracking_on ? "on" : "off", "");
                    }
                    enl_msg("Your save file ", "has been ", "had been ", flags.save_file_tracking_value ? "successfully " : "unsuccessfully ", "tracked");
                }
            }
        }
    }
}

/* characteristics: expanded version of bottom line strength, dexterity, &c */
static void
characteristics_enlightenment(int mode, int final)
{
    char buf[BUFSZ];

    enlght_out(" ", ATR_HALF_SIZE);
    Sprintf(buf, "%s Characteristics:", !final ? "Current" : "Final");
    enlght_out(buf, ATR_SUBHEADING);

    /* bottom line order */
    one_characteristic(mode, final, A_STR); /* strength */
    one_characteristic(mode, final, A_DEX); /* dexterity */
    one_characteristic(mode, final, A_CON); /* constitution */
    one_characteristic(mode, final, A_INT); /* intelligence */
    one_characteristic(mode, final, A_WIS); /* wisdom */
    one_characteristic(mode, final, A_CHA); /* charisma */
}

/* display one attribute value for characteristics_enlightenment() */
static void
one_characteristic(int mode, int final, int attrindx)
{
    extern const char *const attrname[]; /* attrib.c */
    boolean hide_innate_value = innate_attribute_value_hidden(mode, attrindx);
    boolean interesting_alimit;
    int acurrent, abase, apeak, alimit;
    const char *paren_pfx;
    char subjbuf[BUFSZ], valubuf[BUFSZ], valstring[32];
    boolean parenthesis_open = FALSE;

    acurrent = ACURR(attrindx);
    (void) attrval(attrindx, acurrent, valubuf); /* Sprintf(valubuf,"%d",) */
    Sprintf(subjbuf, "Your %s ", attrname[attrindx]);

    if (!hide_innate_value) {
        /* show abase, amax, and/or attrmax if acurr doesn't match abase
           (a magic bonus or penalty is in effect) or abase doesn't match
           amax (some points have been lost to poison or exercise abuse
           and are restorable) or attrmax is different from normal human
           (while game is in progress; trying to reduce dependency on
           spoilers to keep track of such stuff) or attrmax was different
           from abase (at end of game; this attribute wasn't maxed out) */
        abase = ABASE(attrindx);
        apeak = AMAX(attrindx);
        alimit = ATTRMAX(attrindx);
        /* criterium for whether the limit is interesting varies */
        interesting_alimit =
            final ? TRUE /* was originally `(abase != alimit)' */
                  : (alimit != (attrindx != A_STR ? 18 : STR18(100)));
        paren_pfx = final ? " (" : " (current, ";
        if (acurrent != abase) {
            parenthesis_open = TRUE;
            Sprintf(eos(valubuf), "%sbase:%s", paren_pfx,
                    attrval(attrindx, abase, valstring));
            paren_pfx = ", ";
        }
        if (abase != apeak) {
            parenthesis_open = TRUE;
            Sprintf(eos(valubuf), "%speak:%s", paren_pfx,
                    attrval(attrindx, apeak, valstring));
            paren_pfx = ", ";
        }
        if (interesting_alimit) {
            parenthesis_open = TRUE;
            Sprintf(eos(valubuf), "%s%slimit:%s", paren_pfx,
                    /* more verbose if exceeding 'limit' due to magic bonus */
                    (acurrent > alimit) ? "innate " : "",
                    attrval(attrindx, alimit, valstring));
            /* paren_pfx = ", "; */
        }
    }

    if (attrindx == A_STR)
    {
        int currstr = ACURR(A_STR);
        int tohitbonus_constant = (currstr < STR18(100) ? (int)strength_tohit_bonus_core(min(18, currstr), TRUE) : (int)strength_tohit_bonus_core(currstr, TRUE));
        int tohitbonus_random = ((currstr > 18 && currstr < STR18(100)) ? 1 : 0);
        int dmgbonus_constant = (currstr < STR18(100) ? (int)strength_damage_bonus_core(min(18, currstr), TRUE) : (int)strength_damage_bonus_core(currstr, TRUE));
        int dmgbonus_random = ((currstr > 18 && currstr < STR18(100)) ? 2 : 0);
        //int random_chance = ((currstr > 18 && currstr < STR18(100)) ? currstr - 18 : 0);
        char tohitbuf[BUFSZ * 2];
        char dmgbuf[BUFSZ * 2];

        Sprintf(tohitbuf, "-%d", tohitbonus_constant + tohitbonus_random);
        Sprintf(dmgbuf, "-%d", dmgbonus_constant + dmgbonus_random);

        Sprintf(eos(valubuf), "%s%s%d%s to-hit %s, %s%d%s damage %s", 
            parenthesis_open ? ", " : " (",
            tohitbonus_constant >= 0 ? "+" : "",
            tohitbonus_constant,
            tohitbonus_random ? tohitbuf : "",
            tohitbonus_constant >= 0 ? "bonus" : "penalty",
            dmgbonus_constant >= 0 ? "+" : "",
            dmgbonus_constant,
            dmgbonus_random ? dmgbuf : "",
            dmgbonus_constant >= 0 ? "bonus" : "penalty"
            );

        parenthesis_open = TRUE;
    }
    else if (attrindx == A_DEX)
    {
        int tohitbonus = dexterity_tohit_bonus(ACURR(A_DEX));
        int acbonus = -dexterity_ac_bonus(ACURR(A_DEX));

        Sprintf(eos(valubuf), "%s%s%d to-hit %s, %s%d AC %s",
            parenthesis_open ? ", " : " (",
            tohitbonus >= 0 ? "+" : "", tohitbonus, tohitbonus >= 0 ? "bonus" : "penalty",
            acbonus >= 0 ? "+" : "", acbonus, acbonus <= 0 ? "bonus" : "penalty");

        parenthesis_open = TRUE;
    }
    else if (attrindx == A_CON)
    {
        double hpbonus = constitution_hp_bonus(ACURR(A_CON));

        Sprintf(eos(valubuf), "%s%s%0.1f HP %s per level",
            parenthesis_open ? ", " : " (",
            hpbonus >= 0 ? "+" : "", hpbonus, hpbonus >= 0 ? "bonus" : "penalty");

        parenthesis_open = TRUE;
    }

    if (parenthesis_open)
        Strcat(valubuf, ")");

    enl_msg(subjbuf, "is ", "was ", valubuf, "");
}

/* whether one_characteristic() hides the base and peak values of attrindx */
static boolean
innate_attribute_value_hidden(int mode, int attrindx)
{
    boolean hide_innate_value = FALSE;

    /* being polymorphed or wearing certain cursed items prevents
       hero from reliably tracking changes to characteristics so
       we don't show base & peak values then; when the items aren't
       cursed, hero could take them off to check underlying values
       and we show those in such case so that player doesn't need
       to actually resort to doing that */
    if (Upolyd) {
        hide_innate_value = TRUE;
    } else if (Fixed_abil) {
        if (stuck_ring(uleft, RIN_SUSTAIN_ABILITY)
            || stuck_ring(uright, RIN_SUSTAIN_ABILITY))
            hide_innate_value = TRUE;
    }

    if (AFIXMIN(attrindx) > 0 || AFIXMAX(attrindx) > 0)
        hide_innate_value = TRUE;

    /* note: final disclosure includes MAGICENLIGHTENTMENT */
    if ((mode & MAGICENLIGHTENMENT) && !Upolyd)
        hide_innate_value = FALSE;

    return hide_innate_value;
}

/* one attribute below its peak, for losses_enlightenment() */
static void
attribute_loss_line(int final, int attrindx, int peak, int base)
{
    extern const char *const attrname[]; /* attrib.c */
    char subjbuf[BUFSZ], buf[BUFSZ], peakbuf[32], basebuf[32];

    Sprintf(subjbuf, "Your %s ", attrname[attrindx]);
    Sprintf(buf, "from %s to %s", attrval(attrindx, peak, peakbuf), attrval(attrindx, base, basebuf));
    enl_msg(subjbuf, "has been reduced ", "had been reduced ", buf, "");
}

/* losses that restore ability can undo: experience levels, maximum hit point
   and mana drain, and attribute points below their peak; while polymorphed,
   ABASE and AMAX belong to the current form and the normal form's attributes
   are saved in u.macurr and u.mamax until rehumanize(), so its losses get a
   section of their own */
static void
losses_enlightenment(int mode, int final)
{
    static const int attr_order[A_MAX] = { A_STR, A_DEX, A_CON, A_INT, A_WIS, A_CHA };
    boolean show_attr[A_MAX], show_normal_attr[A_MAX];
    boolean any_attr = FALSE, any_normal_attr = FALSE;
    int lostlevels = u.ulevelmax - u.ulevel;
    int hpdrain = Upolyd ? u.basemhdrain : u.ubasehpdrain;
    int i, attrindx;
    char buf[BUFSZ], psbuf[BUFSZ];

    for (i = 0; i < A_MAX; i++)
    {
        attrindx = attr_order[i];
        show_attr[i] = ABASE(attrindx) < AMAX(attrindx)
            && ((mode & MAGICENLIGHTENMENT) || !innate_attribute_value_hidden(mode, attrindx));
        show_normal_attr[i] = Upolyd && (mode & MAGICENLIGHTENMENT)
            && MCURR(attrindx) < MMAX(attrindx);
        if (show_attr[i])
            any_attr = TRUE;
        if (show_normal_attr[i])
            any_normal_attr = TRUE;
    }

    if (lostlevels > 0 || hpdrain < 0 || u.ubaseendrain < 0 || any_attr)
    {
        enlght_out(" ", ATR_HALF_SIZE);
        enlght_out("Restorable Losses:", ATR_SUBHEADING);

        if (lostlevels > 0)
        {
            Sprintf(buf, "lost %d experience level%s", lostlevels, plur(lostlevels));
            Sprintf(psbuf, " (maximum level %d)", u.ulevelmax);
            you_have(buf, psbuf);
        }

        if (hpdrain < 0)
        {
            Sprintf(buf, "%d", -hpdrain);
            enl_msg("Your maximum hit points ", "have been drained by ", "had been drained by ", buf, "");
        }

        if (u.ubaseendrain < 0)
        {
            Sprintf(buf, "%d", -u.ubaseendrain);
            enl_msg("Your maximum mana ", "has been drained by ", "had been drained by ", buf, "");
        }

        for (i = 0; i < A_MAX; i++)
        {
            if (!show_attr[i])
                continue;

            attrindx = attr_order[i];
            attribute_loss_line(final, attrindx, AMAX(attrindx), ABASE(attrindx));
        }
    }

    if (Upolyd && (u.ubasehpdrain < 0 || any_normal_attr))
    {
        enlght_out(" ", ATR_HALF_SIZE);
        enlght_out("Restorable Losses in Your Normal Form:", ATR_SUBHEADING);

        if (u.ubasehpdrain < 0)
        {
            Sprintf(buf, "%d", -u.ubasehpdrain);
            enl_msg("Your maximum hit points ", "have been drained by ", "had been drained by ", buf, "");
        }

        for (i = 0; i < A_MAX; i++)
        {
            if (!show_normal_attr[i])
                continue;

            attrindx = attr_order[i];
            attribute_loss_line(final, attrindx, MMAX(attrindx), MCURR(attrindx));
        }
    }
}

/* status: selected obvious capabilities, assorted troubles */
static void
status_enlightenment(int mode, int final)
{
    boolean magic = (mode & MAGICENLIGHTENMENT) ? TRUE : FALSE;
    int cap;
    enum p_skills wtype;
    char buf[OBUFSZ], youtoo[BUFSZ];
    boolean Riding = (u.usteed
                      /* if hero dies while dismounting, u.usteed will still
                         be set; we want to ignore steed in that situation */
                      && !(final == ENL_GAMEOVERDEAD
                           && !strcmp(killer.name, "riding accident")));
    const char *steedname = (!u.usteed ? (char *) 0
                      : x_monnam(u.usteed, is_tame(u.usteed) ? ARTICLE_YOUR : ARTICLE_THE, (char *) 0,
                        (SUPPRESS_SADDLE | SUPPRESS_HALLUCINATION), FALSE));

    /*\
     * Status (many are abbreviated on bottom line; others are or
     *     should be discernible to the hero hence to the player)
    \*/
    enlght_out(" ", ATR_HALF_SIZE); /* separator after title or characteristics */
    enlght_out(final ? "Final Status:" : "Current Status:", ATR_SUBHEADING);

    Strcpy(youtoo, You_);
    /* not a traditional status but inherently obvious to player; more
       detail given below (attributes section) for magic enlightenment */
    if (Upolyd) {
        Strcpy(buf, "transformed");
        if (ugenocided())
            Sprintf(eos(buf), " and %s %s inside",
                    final ? "felt" : "feel", udeadinside());
        you_are(buf, "");
    }
    /* not a trouble, but we want to display riding status before maybe
       reporting steed as trapped or hero stuck to cursed saddle */
    if (Riding) {
        Sprintf(buf, "riding %s", steedname);
        you_are(buf, "");
        Sprintf(eos(youtoo), "and %s ", steedname);
    }
    /* other movement situations that hero should always know */
    if (Levitating) {
        if (Lev_at_will && magic)
            you_are("levitating, at will", "");
        else
        {
            /* normal and spell levitation are reported as separate causes */
            char levbuf[OBUFSZ] = "";
            boolean show_cause = (magic || is_innate(LEVITATION) || cause_known(LEVITATION));
            /* the hero cast a timed spell part; an item granting the invocation must have a known power */
            boolean show_spell_cause = (magic || (HLevitation_from_spell & TIMEOUT)
                || is_innate(LEVITATION_INVOCATION) || cause_known(LEVITATION_INVOCATION));

            if (show_cause && Levitation)
                append_enlightenment_cause(levbuf, sizeof levbuf, from_what(LEVITATION));
            if (show_spell_cause && Levitation_from_spell)
                append_enlightenment_cause(levbuf, sizeof levbuf, from_what(LEVITATION_FROM_SPELL));
            enl_msg(youtoo, are, were, "levitating", levbuf);
        }
    } else if (Flying) { /* can only fly when not levitating */
        enl_msg(youtoo, are, were, "flying", !(magic || is_innate(FLYING) || cause_known(FLYING)) ? "" : from_what(FLYING));
    }

    if (Underwater) {
        you_are("underwater", "");
    } else if (u.uinwater) {
        you_are(Swimming ? "swimming" : "in water", !(magic || is_innate(SWIMMING) || cause_known(SWIMMING)) ? "" : from_what(SWIMMING));
    } else if (walking_on_water()) {
        /* show active Wwalking here, potential Wwalking elsewhere */
        Sprintf(buf, "walking on %s",
                is_pool(u.ux, u.uy) ? "water"
                : is_lava(u.ux, u.uy) ? "lava"
                  : surface(u.ux, u.uy)); /* catchall; shouldn't happen */
        you_are(buf, !(magic || is_innate(WATER_WALKING) || cause_known(WATER_WALKING)) ? "" : from_what(WATER_WALKING));
    }
    if (Upolyd && (u.uundetected || U_AP_TYPE != M_AP_NOTHING))
        youhiding(TRUE, final);

    /* internal troubles, mostly in the order that prayer ranks them */
    if (Stoned)
        you_are("turning to stone", "");
    if (Slimed)
        you_are("turning into slime", "");
    if (Strangled) {
        Strcpy(buf, "being strangled");
        if (wizard)
            Sprintf(eos(buf), " (%lld)", (long long)(Strangled & TIMEOUT));
        you_are(buf, !(magic || cause_known(STRANGLED)) ? "" : from_what(STRANGLED));
    }

    if (u.uburied)
    {
        you_are("buried", "");
    }
    if (Airless_environment)
    {
        Strcpy(buf, "in an airless environment");
            if (wizard)
                Sprintf(eos(buf), " (%lld)", (long long)(HAirless_environment & TIMEOUT));
            you_are(buf, from_what(AIRLESS_ENVIRONMENT));
    }

    if (Sick) 
        you_are("terminally sick from illness", "");
    if (FoodPoisoned)
        you_are("terminally sick from food poisoning", "");
    if (MummyRot)
        you_are("sick from mummy rot", "");
    if (Vomiting)
        you_are("nauseated", "");
    if (Stunned)
        you_are("stunned", "");
    if (Confusion)
        you_are("confused", "");
    if (Hallucination)
        you_are("hallucinating", "");
    if (Blind) {
        /* from_what() (currently wizard-mode only) checks !haseyes()
           before u.uroleplay.blind, so we should too */
        Sprintf(buf, "%s blind",
                !haseyes(youmonst.data) ? "innately"
                : u.uroleplay.blind ? "permanently"
                  /* better phrasing desperately wanted... */
                  : Blind_because_of_blindfold_only ? "deliberately"
                    : "temporarily");
        //if (wizard && (Blinded & TIMEOUT) != 0L
        //    && !u.uroleplay.blind && haseyes(youmonst.data))
        //    Sprintf(eos(buf), " (%ld)", (Blinded & TIMEOUT));
        /* !haseyes: avoid "you are innately blind innately" */
        you_are(buf, !haseyes(youmonst.data) || !(magic || is_innate(BLINDED) || cause_known(BLINDED)) ? "" : from_what(BLINDED));
    }
    if (Deaf)
        you_are("deaf", !(magic || is_innate(DEAF) || cause_known(DEAF)) ? "" : from_what(DEAF));

    /* external troubles, more or less */
    if (Punished) {
        if (uball) {
            Sprintf(buf, "chained to %s", ansimpleoname(uball));
        } else {
            impossible("Punished without uball?");
            Strcpy(buf, "punished");
        }
        you_are(buf, "");
    }
    if (u.utrap) {
        char predicament[BUFSZ];
        struct trap *t;
        boolean anchored = (u.utraptype == TT_BURIEDBALL);

        if (anchored) {
            Strcpy(predicament, "tethered to something buried");
        } else if (u.utraptype == TT_INFLOOR || u.utraptype == TT_LAVA) {
            Sprintf(predicament, "stuck in %s", the(surface(u.ux, u.uy)));
        } else {
            Strcpy(predicament, "trapped");
            if ((t = t_at(u.ux, u.uy)) != 0)
                Sprintf(eos(predicament), " in %s",
                        an(get_trap_explanation(t)));
        }
        if (u.usteed) { /* not `Riding' here */
            Sprintf(buf, "%s%s ", anchored ? "you and " : "", steedname);
            *buf = highc(*buf);
            enl_msg(buf, (anchored ? "are " : "is "),
                    (anchored ? "were " : "was "), predicament, "");
        } else
            you_are(predicament, "");
    } /* (u.utrap) */
    if (u.uswallow) {
        Sprintf(buf, "swallowed by %s", a_monnam(u.ustuck));
        if (wizard)
            Sprintf(eos(buf), " (%u)", u.uswldtim);
        you_are(buf, "");
    } else if (u.ustuck) {
        Sprintf(buf, "%s %s",
                (Upolyd && sticks(youmonst.data)) ? "holding" : "held by",
                a_monnam(u.ustuck));
        you_are(buf, "");
    }
    if (Riding) {
        struct obj *saddle = which_armor(u.usteed, W_SADDLE);

        if (saddle && is_obj_cursed(saddle)) {
            Sprintf(buf, "stuck to %s %s", s_suffix(steedname),
                    simpleonames(saddle));
            you_are(buf, "");
        }
    }
    if (Wounded_legs) {
        /* when mounted, Wounded_legs applies to steed rather than to
           hero; we only report steed's wounded legs in wizard mode */
        if (u.usteed) { /* not `Riding' here */
            if (wizard && steedname) {
                Strcpy(buf, steedname);
                *buf = highc(*buf);
                enl_msg(buf, " has", " had", " wounded legs", "");
            }
        } else {
            Sprintf(buf, "wounded %s", makeplural(body_part(LEG)));
            you_have(buf, "");
        }
    }
    if (Glib) {
        Sprintf(buf, "slippery %s", makeplural(body_part(FINGER)));
        you_have(buf, "");
    }
    if (Fumbling) {
        if (magic || cause_known(FUMBLING))
            enl_msg(You_, "fumble", "fumbled", "", from_what(FUMBLING));
    }
    if (Laughing) {
        if (magic || cause_known(LAUGHING))
            enl_msg(You_, "laugh uncontrollably", "laughed uncontrollably", "", from_what(LAUGHING));
    }
    if (Tottering) {
        if (magic || cause_known(TOTTERING))
            enl_msg(You_, "shake and totter", "shaked and tottered", "", from_what(TOTTERING));
    }
    if (OddIdeas) {
        if (magic || cause_known(ODD_IDEAS))
            enl_msg(You_, "get visionary ideas", "got visionary ideas", "", from_what(ODD_IDEAS));
    }
    if (Sleepy) {
        if (magic || cause_known(SLEEPY)) {
            Strcpy(buf, from_what(SLEEPY));
            if (wizard)
                Sprintf(eos(buf), " (%lld)", (long long)(HSleepy & TIMEOUT));
            enl_msg("You ", "fall", "fell", " asleep uncontrollably", buf);
        }
    }
    /* hunger/nutrition */
    if (Hunger) {
        if (magic || cause_known(HUNGER))
            enl_msg(You_, "hunger", "hungered", " rapidly",
                    from_what(HUNGER));
    }
    Strcpy(buf, hu_stat[u.uhs]); /* hunger status; omitted if "normal" */
    mungspaces(buf);             /* strip trailing spaces */
    if (*buf) {
        *buf = lowc(*buf); /* override capitalization */
        if (!strcmp(buf, "weak"))
            Strcat(buf, " from severe hunger");
        else if (!strncmp(buf, "faint", 5)) /* fainting, fainted */
            Strcat(buf, " due to starvation");
        you_are(buf, "");
    }
    /* encumbrance */
    if ((cap = near_capacity()) > UNENCUMBERED) {
        const char *adj = "?_?"; /* (should always get overridden) */

        Strcpy(buf, enc_stat[cap]);
        *buf = lowc(*buf);
        switch (cap) {
        case SLT_ENCUMBER:
            adj = "slightly";
            break; /* burdened */
        case MOD_ENCUMBER:
            adj = "moderately";
            break; /* stressed */
        case HVY_ENCUMBER:
            adj = "very";
            break; /* strained */
        case EXT_ENCUMBER:
            adj = "extremely";
            break; /* overtaxed */
        case OVERLOADED:
            adj = "not possible";
            break;
        }
        Sprintf(eos(buf), "; movement %s %s%s", !final ? "is" : "was", adj,
                (cap < OVERLOADED) ? " slowed" : "");
        you_are(buf, "");
    } else {
        /* last resort entry, guarantees Status section is non-empty
           (no longer needed for that purpose since weapon status added;
           still useful though) */
        you_are("unencumbered", "");
    }

    /* report being weaponless; distinguish whether gloves are worn */
    if (!uwep) 
    {
        if (!uarms)
        {
            you_are(uarmg ? "empty handed" /* gloves imply hands */
                : humanoid(youmonst.data)
                /* hands but no weapon and no gloves */
                ? "bare handed"
                /* alternate phrasing for paws or lack of hands */
                : "not wielding anything",
                "");
        }
        else
        {
            if (is_shield(uarms))
            {
                Sprintf(buf, "wielding a shield in your left %s", body_part(HAND));
                you_are(buf, "");
            }
            else
            {
                const char* what = weapon_descr(uarms);
                Sprintf(buf, "wielding %s in your left %s",
                    (uarms->quan == 1L) ? an(what) : makeplural(what), body_part(HAND));
                you_are(buf, "");
            }

        }
    /* two-weaponing implies hands (can't be polymorphed) and
       a weapon or wep-tool (not other odd stuff) in each hand */
    } else if (u.twoweap) {
        you_are("engaged in two-weapon fighting", "");
    /* report most weapons by their skill class (so a katana will be
       described as a long sword, for instance; mattock and hook are
       exceptions), or wielded non-weapon item by its object class */
    } else {
        const char *what = weapon_descr(uwep);

        if (!strcmpi(what, "armor") || !strcmpi(what, "food")
            || !strcmpi(what, "venom"))
            Sprintf(buf, "wielding some %s", what);
        else
            Sprintf(buf, "wielding %s",
                    (uwep->quan == 1L) ? an(what) : makeplural(what));

        if (uarms && is_shield(uarms))
            Strcat(buf, " and a shield");

        you_are(buf, "");
    }
    /*
     * Skill with current weapon.  Might help players who've never
     * noticed #enhance or decided that it was pointless.
     *
     * TODO?  Maybe merge wielding line and skill line into one sentence.
     */
    print_weapon_skill_line(uwep, TRUE, final);

    if (two_handed_bonus_applies(uwep))
        print_weapon_skill_line_core(P_TWO_HANDED_WEAPON, TRUE, final);

    if (!uwep && (P_SKILL_LEVEL(P_MARTIAL_ARTS) > P_UNSKILLED || Martial_prowess))
    {
        wtype = P_MARTIAL_ARTS;
        char sklvlbuf[20];
        int sklvl = P_SKILL_LEVEL(wtype);
        boolean hav = (sklvl != P_UNSKILLED && sklvl != P_SKILLED);

        if (sklvl == P_ISRESTRICTED)
            Strcpy(sklvlbuf, "no");
        else
            (void)lcase(skill_level_name(wtype, sklvlbuf, FALSE));
        /* "you have no/basic/expert/master/grand-master skill with <skill>"
           or "you are unskilled/skilled in <skill>" */

        int hitbonus = weapon_skill_hit_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */
        int dmgbonus = weapon_skill_dmg_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */

        Sprintf(buf, "%s %s %s%s (%s%d to hit and %s%d to damage)", sklvlbuf,
            hav ? "skill with" : "in", skill_name(wtype, TRUE), 
            Martial_prowess ? (final ? " and had martial prowess" : " and have martial prowess") : "",
            hitbonus >= 0 ? "+" : "", hitbonus, dmgbonus >= 0 ? "+" : "", dmgbonus);

        if (can_advance(wtype, FALSE))
            Sprintf(eos(buf), " and %s that",
                !final ? "can enhance" : "could have enhanced");
        if (hav)
            you_have(buf, "");
        else
            you_are(buf, "");
    }

    if (!uwep)
    {
        if (martial_bonus())
            wtype = P_MARTIAL_ARTS;
        else
            wtype = P_BARE_HANDED_COMBAT;

        char mbuf[BUFSZ];
        Strcpy(mbuf, "");
        if (martial_bonus())
        {
            int multihitchance = martial_arts_multishot_percentage_chance(adjusted_limited_skill_level(wtype, FALSE, TRUE, TRUE));
            Sprintf(mbuf, ", %d%% double-hit chance", multihitchance); // due to% s", multihitchance, skill_name(wtype, TRUE));
        }
        Sprintf(buf, "fighting weaponless (%s%s)", martial_bonus() ? "full strength bonus" : "half strength damage bonus", mbuf);
        you_are(buf, "");
    }

    if (uarms && (!uwep || (weapon_skill_type(uwep) != weapon_skill_type(uarms))))
        print_weapon_skill_line(uarms, u.twoweap && is_weapon(uarms), final);

    if (u.twoweap) 
    {
        wtype = P_DUAL_WEAPON_COMBAT;
        char sklvlbuf[20];
        int sklvl = effective_twoweap_skill_level(TRUE); // P_SKILL_LEVEL(wtype);
        boolean hav = (sklvl != P_UNSKILLED && sklvl != P_SKILLED);
        boolean eff_different = sklvl != P_SKILL_LEVEL(wtype);
        Strcpy(sklvlbuf, skill_level_name_core(sklvl));

        if (sklvl == P_ISRESTRICTED)
            Strcpy(sklvlbuf, "no");
        else
        {
            Strcpy(sklvlbuf, skill_level_name_core(sklvl));
            (void)lcase(sklvlbuf);
        }
        /* "you have no/basic/expert/master/grand-master skill with <skill>"
           or "you are unskilled/skilled in <skill>" */

        int hitbonus = weapon_skill_hit_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */
        int dmgbonus = weapon_skill_dmg_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */

        Sprintf(buf, "%s %s %s (%s%d to hit and %s%d to damage)", sklvlbuf,
            hav ? "skill with" : "in", skill_name(wtype, TRUE), hitbonus >= 0 ? "+" : "", hitbonus, dmgbonus >= 0 ? "+" : "", dmgbonus);

        if (!eff_different && can_advance(wtype, FALSE))
            Sprintf(eos(buf), " and %s that",
                !final ? "can enhance" : "could have enhanced");
        if (hav)
            you_have(buf, "");
        else
            you_are(buf, "");

        if (eff_different)
        {
            sklvl = effective_twoweap_skill_level(FALSE);
            if (sklvl == P_ISRESTRICTED)
                Strcpy(sklvlbuf, "no");
            else
            {
                Strcpy(sklvlbuf, skill_level_name_core(sklvl));
                (void)lcase(sklvlbuf);
            }

            hitbonus = weapon_skill_hit_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, FALSE); /* Gives only pure skill bonuses */
            dmgbonus = weapon_skill_dmg_bonus(uwep, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, FALSE); /* Gives only pure skill bonuses */

            Sprintf(buf, "latently %s %s %s (%s%d to hit and %s%d to damage)", sklvlbuf,
                hav ? "skill with" : "in", skill_name(wtype, TRUE), hitbonus >= 0 ? "+" : "", hitbonus, dmgbonus >= 0 ? "+" : "", dmgbonus);

            if (can_advance(wtype, FALSE))
                Sprintf(eos(buf), " and %s that",
                    !final ? "can enhance" : "could have enhanced");
            if (hav)
                you_have(buf, "");
            else
                you_are(buf, "");
        }
    }

    /* report 'nudity' */
    if (!uarm && !uarmu && !uarmc && !uarms && !uarmg && !uarmf && !uarmh && !uarmo && !uarmb) {
        if (u.uroleplay.nudist)
            enl_msg(You_, "do", "did", " not wear any armor", "");
        else
            you_are("not wearing any armor", "");
    }

    if (u.ublessed > 0)
    {
        char protbuf[BUFSZ];
        Sprintf(protbuf, "endowed with divine protection (-%d to AC and +%d to MC)", u.ublessed, u.ublessed / 3);
        you_are(protbuf, "");
    }
}

static
void
print_weapon_skill_line_core(enum p_skills wtype, boolean printweaponstats, int final)
{
    char buf[BUFSZ];
    if (wtype != P_NONE)
    {
        if (wtype == P_MARTIAL_ARTS)
            wtype = P_BARE_HANDED_COMBAT; /* Martial arts is separately below */

        char sklvlbuf[20];
        int sklvl = P_SKILL_LEVEL(wtype);
        boolean hav = (sklvl != P_UNSKILLED && sklvl != P_SKILLED);

        if (sklvl == P_ISRESTRICTED)
            Strcpy(sklvlbuf, "no");
        else
            (void)lcase(skill_level_name(wtype, sklvlbuf, FALSE));
        /* "you have no/basic/expert/master/grand-master skill with <skill>"
           or "you are unskilled/skilled in <skill>" */

        char ebuf[BUFSZ] = "";
        if (printweaponstats)
        {
            int hitbonus = weapon_skill_hit_bonus((struct obj*)0, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */
            int dmgbonus = weapon_skill_dmg_bonus((struct obj*)0, wtype, FALSE, FALSE, FALSE, 0, TRUE, FALSE, FALSE, TRUE); /* Gives only pure skill bonuses */
            Sprintf(ebuf, "%s%d to hit%s%s%d to damage",
                hitbonus >= 0 ? "+" : "", hitbonus,
                wtype == P_SHIELD ? ", " : " and ",
                dmgbonus >= 0 ? "+" : "", dmgbonus);
            if (wtype == P_TWO_HANDED_WEAPON)
            {
                int multishotchance = two_handed_weapon_multishot_percentage_chance(P_SKILL_LEVEL(wtype));
                Strcat(ebuf, ", ");
                Sprintf(eos(ebuf), "%d%% double-hit chance", multishotchance);
            }
        }
        if (wtype == P_SHIELD)
        {
            int acbonus = -shield_skill_ac_bonus(P_SKILL_LEVEL(wtype));
            int mcbonus = shield_skill_mc_bonus(P_SKILL_LEVEL(wtype));
            if (printweaponstats)
                Strcat(ebuf, ", ");
            Sprintf(eos(ebuf), "%s%d to AC and %s%d to MC", acbonus >= 0 ? "+" : "", acbonus, mcbonus >= 0 ? "+" : "", mcbonus);
        }
        char pbuf[BUFSZ] = "";
        if (*ebuf)
            Sprintf(pbuf, " (%s)", ebuf);

        Sprintf(buf, "%s %s %s%s%s", sklvlbuf, hav ? "skill with" : "in",
            skill_name(wtype, TRUE),
            (wtype == P_BARE_HANDED_COMBAT || wtype == P_MARTIAL_ARTS) && Martial_prowess ? (final ? " and had martial prowess" : " and have martial prowess") : "",
            pbuf);

        if (can_advance(wtype, FALSE))
            Sprintf(eos(buf), " and %s that",
                !final ? "can enhance" : "could have enhanced");
        if (hav)
            you_have(buf, "");
        else
            you_are(buf, "");
    }
}

static
void
print_weapon_skill_line(struct obj *wep, boolean printweaponstats, int final)
{
    if (!wep)
        return;
    enum p_skills wtype = weapon_skill_type(wep);
    print_weapon_skill_line_core(wtype, printweaponstats, final);
}


/* attributes: intrinsics and the like, other non-obvious capabilities */
void
attributes_enlightenment(int unused_mode UNUSED, int final)
{
    static NEARDATA const char if_surroundings_permitted[] =
        " if surroundings permitted";
    int ltmp;
    char buf[BUFSZ];

    /*\
     *  Attributes
    \*/
    enlght_out(" ", ATR_HALF_SIZE);
    enlght_out(final ? "Final Attributes:" : "Current Attributes:", ATR_SUBHEADING);

    if (u.uevent.uhand_of_elbereth) {
        you_are(hofe_titles[u.uevent.uhand_of_elbereth - 1], "");
    }

    Sprintf(buf, "%s", piousness(TRUE, "aligned"));
    if (u.ualign.record >= 0)
        you_are(buf, "");
    else
        you_have(buf, "");

    if (wizard) {
        Sprintf(buf, " %d", u.ualign.record);
        enl_msg("Your alignment ", "is", "was", buf, "");
    }

    /*** Resistances to troubles ***/
    if (Invulnerable)
        you_are("invulnerable", from_what(INVULNERABLE));
    if (Antimagic)
        you_are("magic-protected", from_what(ANTIMAGIC));

    if (Magic_missile_immunity)
        you_are("fully magic missile resistant", from_what(MAGIC_MISSILE_IMMUNITY));
    if (Improved_magic_missile_resistance)
    {
        if (Magic_missile_immunity)
            you_are("latently strongly (75%) magic missile resistant", from_what(IMPROVED_MAGIC_MISSILE_RESISTANCE));
        else
            you_are("strongly (75%) magic missile resistant", from_what(IMPROVED_MAGIC_MISSILE_RESISTANCE));
    }
    if (Magic_missile_resistance)
    {
        if (Magic_missile_immunity || Improved_magic_missile_resistance)
            you_are("latently weakly (50%) magic missile resistant", from_what(MAGIC_MISSILE_RESISTANCE));
        else
            you_are("weakly (50%) magic missile resistant", from_what(MAGIC_MISSILE_RESISTANCE));
    }

    if (Fire_immunity)
        you_are("fully fire resistant", from_what(FIRE_IMMUNITY));
    if (Improved_fire_resistance)
    {
        if (Fire_immunity)
            you_are("latently strongly (75%) fire resistant", from_what(IMPROVED_FIRE_RESISTANCE));
        else
            you_are("strongly (75%) fire resistant", from_what(IMPROVED_FIRE_RESISTANCE));
    }
    if (Fire_resistance)
    {
        if (Fire_immunity || Improved_fire_resistance)
            you_are("latently weakly (50%) fire resistant", from_what(FIRE_RESISTANCE));
        else
            you_are("weakly (50%) fire resistant", from_what(FIRE_RESISTANCE));
    }

    if (Cold_immunity)
        you_are("fully cold resistant", from_what(COLD_IMMUNITY));
    if (Improved_cold_resistance)
    {
        if (Cold_immunity)
            you_are("latently strongly (75%) cold resistant", from_what(IMPROVED_COLD_RESISTANCE));
        else
            you_are("strongly (75%) cold resistant", from_what(IMPROVED_COLD_RESISTANCE));
    }
    if (Cold_resistance)
    {
        if (Cold_immunity || Improved_cold_resistance)
            you_are("latently weakly (50%) cold resistant", from_what(COLD_RESISTANCE));
        else
            you_are("weakly (50%) cold resistant", from_what(COLD_RESISTANCE));
    }

    if (Shock_immunity)
        you_are("fully shock resistant", from_what(SHOCK_IMMUNITY));
    if (Improved_shock_resistance)
    {
        if (Shock_immunity)
            you_are("latently strongly (75%) shock resistant", from_what(IMPROVED_SHOCK_RESISTANCE));
        else
            you_are("strongly (75%) shock resistant", from_what(IMPROVED_SHOCK_RESISTANCE));
    }
    if (Shock_resistance)
    {
        if (Shock_immunity || Improved_shock_resistance)
            you_are("latently weakly (50%) shock resistant", from_what(SHOCK_RESISTANCE));
        else
            you_are("weakly (50%) shock resistant", from_what(SHOCK_RESISTANCE));
    }

    if (Sleep_resistance)
        you_are("sleep resistant", from_what(SLEEP_RESISTANCE));
    if (Disint_resistance)
        you_are("disintegration resistant", from_what(DISINTEGRATION_RESISTANCE));
    if (Death_resistance)
        you_are("immune to death attacks", from_what(DEATH_RESISTANCE));
    if (Charm_resistance)
        you_are("immune to charming", from_what(CHARM_RESISTANCE));
    if (Fear_resistance)
        you_are("immune to fear", from_what(FEAR_RESISTANCE));
    if (Mind_shielding)
        you_are("protected from mind control, ESP, and psionics", from_what(MIND_SHIELDING));
    if (Lycanthropy_resistance)
        you_are("immune to lycanthropy", from_what(LYCANTHROPY_RESISTANCE));
    if (Curse_resistance)
        you_are("protected from curses", from_what(CURSE_RESISTANCE));
    if (Poison_resistance)
        you_are("poison resistant", from_what(POISON_RESISTANCE));

    if (Acid_immunity)
        you_are("fully acid resistant", from_what(ACID_IMMUNITY));
    if (Improved_acid_resistance)
    {
        if(Acid_immunity)
            you_are("latently strongly (75%) acid resistant", from_what(IMPROVED_ACID_RESISTANCE));
        else
            you_are("strongly (75%) acid resistant", from_what(IMPROVED_ACID_RESISTANCE));
    }
    if (Acid_resistance)
    {
        if (Acid_immunity || Improved_acid_resistance)
            you_are("latently weakly (50%) acid resistant", from_what(ACID_RESISTANCE));
        else
            you_are("weakly (50%) acid resistant", from_what(ACID_RESISTANCE));
    }

    if (Drain_resistance)
        you_are("level-drain resistant", from_what(DRAIN_RESISTANCE));
    if (Sick_resistance)
        you_are("immune to sickness", from_what(SICK_RESISTANCE));
    if (Stone_resistance)
        you_are("petrification resistant", from_what(STONE_RESISTANCE));
    if (Stun_resistance)
        you_are("stun resistant", from_what(STUN_RESISTANCE));
    if (Slime_resistance)
        you_are("sliming resistant", from_what(SLIME_RESISTANCE));
    if (Polymorph_resistance)
        you_are("polymorph resistant", from_what(POLYMORPH_RESISTANCE));
    if (Bisection_resistance)
        you_cannot("be bisected", from_what(BISECTION_RESISTANCE));
    if (Halluc_resistance)
        enl_msg(You_, "resist", "resisted", " hallucinations", from_what(HALLUC_RES));
    if (Wounding_resistance)
        enl_msg(You_, "resist", "resisted", " wounding", from_what(WOUNDING_RESISTANCE));
    if (Protection_from_armor_destruction)
        you_are("protected from armor destruction", from_what(PROTECTION_FROM_ARMOR_DESTRUCTION));
    
    if (u.uedibility || u_innate_edibility_appraisal())
        you_can("recognize detrimental food", "");
    else if (Edibility_appraisal)
        you_can("recognize detrimental food", from_what(EDIBILITY_APPRAISAL));
    
    if (u_innate_corpse_appraisal())
        you_can("recognize corpse properties", "");
    else if (Corpse_property_appraisal)
        you_can("recognize corpse properties", from_what(CORPSE_PROPERTY_APPRAISAL));


    /*** Vision and senses ***/
    if (True_seeing)
        you_have("true seeing", from_what(TRUE_SEEING));
    if (See_invisible) 
    {
        if (True_seeing)
        {
            if (!Blind)
                enl_msg("You latently ", "see", "saw", " invisible", from_what(SEE_INVISIBLE));
            else
                enl_msg("You latently ", "will see", "would have seen",
                    " invisible when not blind", from_what(SEE_INVISIBLE));
        }
        else
        {
            if (!Blind)
                enl_msg(You_, "see", "saw", " invisible", from_what(SEE_INVISIBLE));
            else
                enl_msg(You_, "will see", "would have seen",
                    " invisible when not blind", from_what(SEE_INVISIBLE));
        }
    }
    if (Enhanced_vision)
        you_have("enhanced vision", from_what(ENHANCED_VISION));
    if (Eye_protection)
        you_are("protected from eye damage", from_what(EYE_PROTECTION));
    if (Blocks_Blindness)
        you_are("protected against blindness", from_what(BLOCKS_BLINDNESS));
    if (Flash_resistance)
        you_are("protected from bright light", from_what(FLASH_RESISTANCE));
    if (Brain_protection)
        you_are("protected from brain damage", from_what(BRAIN_PROTECTION));
    if (Unblind_telepat)
        you_are("telepathic", from_what(TELEPAT));
    if (Blind_telepat)
        you_are("telepathic when blind", from_what(BLIND_TELEPATHY));
    if (Astral_vision)
        you_have("astral vision", from_what(ASTRAL_VISION));
    if (XRay_vision)
    {
        if (Astral_vision)
            you_have("latently X-ray vision", from_what(XRAY_VISION));
        else
            you_have("X-ray vision", from_what(XRAY_VISION));
    }
    if (Warning)
        you_are("warned", from_what(WARNING));
    if (Warn_of_mon && context.warntype.obj) {
        Sprintf(buf, "aware of the presence of %s",
                (context.warntype.obj & M2_ORC) ? "orcs"
                : (context.warntype.obj & M2_ELF) ? "elves"
                : (context.warntype.obj & M2_ANGEL) ? "angels"
                : (context.warntype.obj & M2_DEMON) ? "demons" : something);
        you_are(buf, from_what(WARN_OF_MON));
    }
    if (Warn_of_mon && context.warntype.polyd) {
        Sprintf(buf, "aware of the presence of %s",
                ((context.warntype.polyd & (M2_HUMAN | M2_ELF))
                 == (M2_HUMAN | M2_ELF))
                    ? "humans and elves"
                    : (context.warntype.polyd & M2_HUMAN)
                          ? "humans"
                          : (context.warntype.polyd & M2_ELF)
                                ? "elves"
                                : (context.warntype.polyd & M2_ORC)
                                      ? "orcs"
                                      : (context.warntype.polyd & M2_DEMON)
                                            ? "demons"
                                      : (context.warntype.polyd & M2_ANGEL)
                                            ? "angels"
                                            : "certain monsters");
        you_are(buf, "");
    }
    if (Warn_of_mon && context.warntype.speciesidx >= LOW_PM) {
        Sprintf(buf, "aware of the presence of %s",
                pm_plural_name(&mons[context.warntype.speciesidx], 0));
        you_are(buf, from_what(WARN_OF_MON));
    }
    if (Undead_warning)
        you_are("warned of undead", from_what(WARN_UNDEAD));
    if (Demon_warning)
        you_are("warned of demons", from_what(WARN_DEMON));
    if (Orc_warning)
        you_are("warned of orcs", from_what(WARN_ORC));
    if (Troll_warning)
        you_are("warned of trolls", from_what(WARN_TROLL));
    if (Giant_warning)
        you_are("warned of giants", from_what(WARN_GIANT));
    if (Dragon_warning)
        you_are("warned of dragons", from_what(WARN_DRAGON));
    if (Elf_warning)
        you_are("warned of elves", from_what(WARN_ELF));
    if (Dwarf_warning)
        you_are("warned of dwarves", from_what(WARN_DWARF));
    if (Gnoll_warning)
        you_are("warned of gnolls", from_what(WARN_GNOLL));
    if (Gnome_warning)
        you_are("warned of gnomes", from_what(WARN_GNOME));
    if (Ogre_warning)
        you_are("warned of ogres", from_what(WARN_OGRE));
    if (Human_warning)
        you_are("warned of human beings", from_what(WARN_HUMAN));
    if (Lycanthrope_warning)
        you_are("warned of lycanthropes", from_what(WARN_LYCANTHROPE));
    if (Angel_warning)
        you_are("warned of angels", from_what(WARN_ANGEL));
    if (Searching)
        you_have("automatic searching", from_what(SEARCHING));
    if (Clairvoyant)
        you_are("clairvoyant", from_what(CLAIRVOYANT));
    if (Blocks_Clairvoyance)
        you_are("blocking clairvoyance", from_what(BLOCKS_CLAIRVOYANCE));
    if (Infravision)
        you_have("infravision", from_what(INFRAVISION));
    if (Detect_monsters)
        you_are("sensing the presence of monsters", "");
    if (Enhanced_untrap)
        you_have("enhanced untrapping", from_what(ENHANCED_UNTRAP));
    if (See_blessedness)
        you_can("see blessedness of items", from_what(SEE_BLESSEDNESS));
    if (u.umconf)
        you_are("going to confuse monsters", "");

    /*** Appearance and behavior ***/
    if (Adornment) {
        int adorn = 0;

        if (uleft && uleft->otyp == RIN_ADORNMENT)
            adorn += uleft->enchantment;
        if (uright && uright->otyp == RIN_ADORNMENT)
            adorn += uright->enchantment;
        /* the sum might be 0 (+0 ring or two which negate each other);
           that yields "you are charismatic" (which isn't pointless
           because it potentially impacts seduction attacks) */
        Sprintf(buf, "%scharismatic",
                (adorn > 0) ? "more " : (adorn < 0) ? "less " : "");
        you_are(buf, from_what(ADORNED));
    }
    /* normal and spell invisibility are reported as separate causes */
    char invisbuf[OBUFSZ] = "";
    if (Invisibility)
        append_enlightenment_cause(invisbuf, sizeof invisbuf, from_what(INVISIBILITY));
    if (Invisibility_from_spell)
        append_enlightenment_cause(invisbuf, sizeof invisbuf, from_what(INVISIBILITY_FROM_SPELL));
    if (Invisib)
        you_are("invisible", invisbuf);
    if (Blocks_Invisibility)
        you_are("blocking invisibility ", from_what(BLOCKS_INVISIBILITY));
    else if (Invis)
        you_are("invisible to others", invisbuf);
    /* ordinarily "visible" is redundant; this is a special case for
       the situation when invisibility would be an expected attribute */
    if (Displaced)
        you_are("displaced", from_what(DISPLACED));
    if (Stealth)
        you_are("stealthy", from_what(STEALTH));
    if (Magical_kicking)
        you_can("kick magically", from_what(MAGICAL_KICKING));
    if (Aggravate_monster)
        enl_msg("You aggravate", "", "d", " monsters",
                from_what(AGGRAVATE_MONSTER));
    if (Conflict)
        enl_msg("You cause", "", "d", " conflict", from_what(CONFLICT));

    /*** Transportation ***/
    if (Jumping)
        you_can("jump", from_what(JUMPING));
    if (Knight_jumping)
        you_can(Jumping ? "latently jump like a chess knight" : "jump like a chess knight",
                from_what(KNIGHT_JUMPING));
    if (Teleportation)
        you_can("teleport", from_what(TELEPORT));
    if (Teleport_control)
        you_have("teleport control", from_what(TELEPORT_CONTROL));
    /* actively levitating handled earlier as a status condition */
    if (Blocks_Levitation) { /* levitation is blocked */
        if (Levitation || Levitation_from_spell) {
            /* either trapped in the floor or inside solid rock
               (or both if chained to buried iron ball and have
               moved one step into solid rock somehow) */
            boolean trapped = (HBlocks_Levitation & I_SPECIAL) != 0L,
                    terrain = (HBlocks_Levitation & FROM_ACQUIRED) != 0L;

            Sprintf(buf, "%s%s%s",
                    trapped ? " if not trapped" : "",
                    (trapped && terrain) ? " and" : "",
                    terrain ? if_surroundings_permitted : "");
            enl_msg(You_, "would levitate", "would have levitated", buf, "");
        }
    }
    if (Levitation_control)
        you_have("levitation control", from_what(LEVITATION_CONTROL));
    if (Levitation_invocation)
        you_can("pause and resume levitation", from_what(LEVITATION_INVOCATION));
    if (Passes_walls_invocation)
        you_can("pause and resume passwall", from_what(PASSES_WALLS_INVOCATION));
    /* actively flying handled earlier as a status condition */
    if (Blocks_Flying) { /* flight is blocked */
        if (HFlying || EFlying) {
            enl_msg(You_, "would fly", "would have flown",
                    /* wording quibble: for past tense, "hadn't been"
                       would sound better than "weren't" (and
                       "had permitted" better than "permitted"), but
                       "weren't" and "permitted" are adequate so the
                       extra complexity to handle that isn't worth it */
                    Levitating
                       ? " if you weren't levitating"
                       : (HBlocks_Flying == I_SPECIAL)
                          /* this is an oversimpliction; being trapped
                             might also be blocking levitation so flight
                             would still be blocked after escaping trap */
                          ? " if you weren't trapped"
                          : (HBlocks_Flying == FROM_ACQUIRED)
                             ? if_surroundings_permitted
                             /* two or more of levitation, surroundings,
                                and being trapped in the floor */
                             : " if circumstances permitted",
                    "");
        }
    }
    /* actively walking on water handled earlier as a status condition */
    if (Wwalking)
        you_can("walk on water", from_what(WATER_WALKING));
    /* actively swimming (in water but not under it) handled earlier */
    if (Swimming && (Underwater || !u.uinwater))
        you_can("swim", from_what(SWIMMING));
    if (Breathless)
        you_can("survive without air", from_what(MAGICAL_BREATHING));
    else if (Amphibious)
        you_can("breathe water", from_what(MAGICAL_BREATHING));
    if (Passwall)
    {
        /* normal and spell passwall are reported as separate causes */
        char passwallbuf[OBUFSZ] = "";
        if (Passes_walls)
            append_enlightenment_cause(passwallbuf, sizeof passwallbuf, from_what(PASSES_WALLS));
        if (Passes_walls_from_spell)
            append_enlightenment_cause(passwallbuf, sizeof passwallbuf, from_what(PASSES_WALLS_FROM_SPELL));
        you_can("walk through walls", passwallbuf);
    }

    /*** Physical attributes ***/
    if (Divine_regeneration)
    {
        enl_msg("You extremely rapidly regenerate", "", "d", " hit points", from_what(DIVINE_REGENERATION));
    }
    if (Rapidest_regeneration)
    {
        if (Divine_regeneration)
            enl_msg("You latently very very rapidly regenerate", "", "d", " hit points", from_what(RAPIDEST_REGENERATION));
        else
            enl_msg("You very very rapidly regenerate", "", "d", " hit points", from_what(RAPIDEST_REGENERATION));
    }
    if (Rapider_regeneration)
    {
        if (Rapidest_regeneration || Divine_regeneration)
            enl_msg("You latently very rapidly regenerate", "", "d", " hit points", from_what(RAPIDER_REGENERATION));
        else
            enl_msg("You very rapidly regenerate", "", "d", " hit points", from_what(RAPIDER_REGENERATION));
    }
    if (Rapid_regeneration)
    {
        if (Rapider_regeneration || Rapidest_regeneration || Divine_regeneration)
            enl_msg("You latently rapidly regenerate", "", "d", " hit points", from_what(RAPID_REGENERATION));
        else
            enl_msg("You rapidly regenerate", "", "d", " hit points", from_what(RAPID_REGENERATION));
    }
    if (Regeneration)
    {
        if(Rapid_regeneration || Rapider_regeneration || Rapidest_regeneration || Divine_regeneration)
            enl_msg("You latently regenerate", "", "d", " hit points", from_what(REGENERATION));
        else
            enl_msg("You regenerate", "", "d", " hit points", from_what(REGENERATION));
    }

    if (Rapidest_energy_regeneration)
    {
        enl_msg("You very very rapidly regenerate", "", "d", " mana", from_what(RAPIDEST_ENERGY_REGENERATION));
    }
    if (Rapider_energy_regeneration)
    {
        if (Rapidest_energy_regeneration)
            enl_msg("You latently very rapidly regenerate", "", "d", " mana", from_what(RAPIDER_ENERGY_REGENERATION));
        else
            enl_msg("You very rapidly regenerate", "", "d", " mana", from_what(RAPIDER_ENERGY_REGENERATION));
    }
    if (Rapid_energy_regeneration)
    {
        if (Rapider_energy_regeneration || Rapidest_energy_regeneration)
            enl_msg("You latently rapidly regenerate", "", "d", " mana", from_what(RAPID_ENERGY_REGENERATION));
        else
            enl_msg("You rapidly regenerate", "", "d", " mana", from_what(RAPID_ENERGY_REGENERATION));
    }
    if (Energy_regeneration)
    {
        if (Rapid_energy_regeneration || Rapider_energy_regeneration || Rapidest_energy_regeneration)
            enl_msg("You latently regenerate", "", "d", " mana", from_what(ENERGY_REGENERATION));
        else
            enl_msg("You regenerate", "", "d", " mana", from_what(ENERGY_REGENERATION));
    }

    if (Slow_digestion)
        you_have("slower digestion", from_what(SLOW_DIGESTION));
    if (Half_slow_digestion)
    {
        if(Slow_digestion)
            enl_msg("You latently ", "have", "had", " half slower digestion", from_what(HALF_SLOW_DIGESTION));
        else
            you_have("half slower digestion", from_what(HALF_SLOW_DIGESTION));
    }
    if (u.ubasehitinc + u.uhitinc)
        you_have(enlght_combatinc("to hit", u.ubasehitinc + u.uhitinc, final, buf), "");
    if (u.ubasedaminc + u.udaminc)
        you_have(enlght_combatinc("damage", u.ubasedaminc + u.udaminc, final, buf), "");
    if (Super_heroism)
    {
        enl_msg("You cause", "", "d", " double damage", from_what(SUPER_HEROISM));
    }
    if (Heroism)
    {
        if (Super_heroism)
            enl_msg("You latently cause", "", "d", " 150% damage", from_what(HEROISM));
        else
            enl_msg("You cause", "", "d", " 150% damage", from_what(HEROISM));
    }

    int role_ac_bonus = get_role_AC_bonus();
    int role_mc_bonus = get_role_MC_bonus();
    char protbuf[BUFSZ];
    if (role_ac_bonus != 0 || role_mc_bonus != 0)
    {
        Sprintf(protbuf, "innate protection (-%d to AC and +%d to MC)", role_ac_bonus, role_mc_bonus);
        you_have(protbuf, "");
    }

    if (Magical_protection)
    {
        Sprintf(protbuf, "magical protection (%d to AC and +%d to MC)", -MAGICAL_PROTECTION_AC_BONUS, MAGICAL_PROTECTION_MC_BONUS);
        you_have(protbuf, from_what(MAGICAL_PROTECTION));
    }
    if (Magical_shielding)
    {
        Sprintf(protbuf, "magical shielding (%d to AC and +%d to MC)", -MAGICAL_SHIELDING_AC_BONUS, MAGICAL_SHIELDING_MC_BONUS);
        you_have(protbuf, from_what(MAGICAL_SHIELDING));
    }
    if (Magical_barkskin)
    {
        Sprintf(protbuf, "magical barkskin (%d to AC and +%d to MC)", -MAGICAL_BARKSKIN_AC_BONUS, MAGICAL_BARKSKIN_MC_BONUS);
        you_have(protbuf, from_what(MAGICAL_BARKSKIN));
    }
    if (Magical_stoneskin)
    {
        Sprintf(protbuf, "magical stoneskin (%d to AC and +%d to MC)", -MAGICAL_STONESKIN_AC_BONUS, MAGICAL_STONESKIN_MC_BONUS);
        you_have(protbuf, from_what(MAGICAL_STONESKIN));
    }
    if (Titan_strength)
        you_are("magically as strong as a titan", from_what(TITAN_STRENGTH));
    if (Divine_dexterity)
        you_have("your dexterity magically increased to equivalent that of a demigod", from_what(DIVINE_DEXTERITY));
    if (Divine_endurance)
        you_have("your constitution magically increased to equivalent that of a demigod", from_what(DIVINE_ENDURANCE));
    if (Divine_intellect)
        you_have("your intelligence magically increased to equivalent that of a demigod", from_what(DIVINE_INTELLECT));
    if (Divine_wisdom)
        you_have("your wisdom magically increased to equivalent that of a demigod", from_what(DIVINE_WISDOM));
    if (Divine_charisma)
        you_have("your charisma magically increased to equivalent that of a demigod", from_what(DIVINE_CHARISMA));

    if (Half_physical_damage)
        enlght_halfdmg(HALF_PHYSICAL_DAMAGE, final);
    if (Half_physical_damage_against_undead_and_demons)
        enlght_halfdmg(HALF_PHYSICAL_DAMAGE_AGAINST_UNDEAD_AND_DEMONS, final);
    if (Half_spell_damage)
        enlght_halfdmg(HALF_SPELL_DAMAGE, final);
    if (Fire_vulnerability)
        you_are("vulnerable to fire", from_what(FIRE_VULNERABILITY));
    if (Cold_vulnerability)
        you_are("vulnerable to cold", from_what(COLD_VULNERABILITY));
    if (Elec_vulnerability)
        you_are("vulnerable to electricity", from_what(SHOCK_VULNERABILITY));
    if (Magic_damage_vulnerability)
        you_are("vulnerable to magical damage", from_what(MAGIC_MISSILE_VULNERABILITY));
    if (Double_physical_damage)
        you_are("receiving double physical damage", from_what(DOUBLE_PHYSICAL_DAMAGE));
    if (Double_spell_damage)
        you_are("receiving double spell damage", from_what(DOUBLE_SPELL_DAMAGE));
    /* polymorph and other shape change */
    if (Protection_from_shape_changers)
        you_are("protected from shape changers", from_what(PROT_FROM_SHAPE_CHANGERS));
    if (Unchanging) {
        const char *what = 0;

        if (!Upolyd) /* Upolyd handled below after current form */
            you_can("not change from your current form",
                    from_what(UNCHANGING));
        /* blocked shape changes */
        if (Polymorph)
            what = !final ? "polymorph" : "have polymorphed";
        else if (u.ulycn >= LOW_PM)
            what = !final ? "change shape" : "have changed shape";
        if (what) {
            Sprintf(buf, "would %s periodically", what);
            /* omit from_what(UNCHANGING); too verbose */
            enl_msg(You_, buf, buf, " if not locked into your current form",
                    "");
        }
    } else if (Polymorph) {
        you_are("polymorphing periodically", from_what(POLYMORPH));
    }
    if (Polymorph_control)
        you_have("polymorph control", from_what(POLYMORPH_CONTROL));
    if (Upolyd && u.umonnum != u.ulycn
        /* if we've died from turning into slime, we're polymorphed
           right now but don't want to list it as a temporary attribute
           [we need a more reliable way to detect this situation] */
        && !(final == ENL_GAMEOVERDEAD
             && u.umonnum == PM_GREEN_SLIME && !Unchanging)) {
        /* foreign shape (except were-form which is handled below) */
        Sprintf(buf, "polymorphed into %s", an(pm_monster_name(youmonst.data, flags.female)));
        if (wizard)
            Sprintf(eos(buf), " (%d)", u.mtimedone);
        you_are(buf, "");
    }
    if (lays_eggs(youmonst.data) && flags.female) /* Upolyd */
        you_can("lay eggs", "");
    if (u.ulycn >= LOW_PM) {
        /* "you are a werecreature [in beast form]" */
        Strcpy(buf, an(pm_monster_name(&mons[u.ulycn], flags.female)));
        if (u.umonnum == u.ulycn) {
            Strcat(buf, " in beast form");
            if (wizard)
                Sprintf(eos(buf), " (%d)", u.mtimedone);
        }
        you_are(buf, "");
    }
    if (Unchanging && Upolyd) /* !Upolyd handled above */
        you_can("not change from your current form", from_what(UNCHANGING));
    if (Hate_silver)
        you_are("harmed by silver", "");
    /* movement and non-armor-based protection */
    if (Lightning_fast)
    {
        you_are("lightning fast", from_what(LIGHTNING_FAST));
    }
    if (Super_fast)
    {
        if (Lightning_fast)
            you_are("latently super fast", from_what(SUPER_FAST));
        else
            you_are("super fast", from_what(SUPER_FAST));
    }
    if (Ultra_fast)
    {
        if (Super_fast || Lightning_fast)
            you_are("latently ultra fast", from_what(ULTRA_FAST));
        else
            you_are("ultra fast", from_what(ULTRA_FAST));
    }
    if (Very_fast)
    {
        if (Ultra_fast || Super_fast || Lightning_fast)
            you_are("latently very fast", from_what(VERY_FAST));
        else
            you_are("very fast", from_what(VERY_FAST));
    }
    if (Fast)
    {
        if (Very_fast || Ultra_fast || Super_fast || Lightning_fast)
            you_are("latently fast", from_what(FAST));
        else
            you_are("fast", from_what(FAST));
    }
    if (Slowed)
        you_are("slowed", from_what(SLOWED));
    if (Silenced)
        you_are("silenced", from_what(SILENCED));
    if (Paralyzed)
        you_are("paralyzed", from_what(PARALYZED));
    if (Undead_immobility)
        you_are("magically held immobile when undead", from_what(UNDEAD_IMMOBILITY));
    if (Fearful)
        you_are("magically frightened", from_what(FEARFUL));
    if (Sleeping)
        you_are("in a magically induced sleep", from_what(SLEEPING));
    if (Cancelled)
        you_are("cancelled", from_what(CANCELLED));
    if (Cancellation_resistance)
    {
        if(Cancelled)
            you_cannot("be cancelled again", from_what(CANCELLATION_RESISTANCE));
        else
            you_cannot("be cancelled", from_what(CANCELLATION_RESISTANCE));
    }
    if (Summon_forbidden)
        you_have("summoning forbidden", from_what(SUMMON_FORBIDDEN));
    if (Crazed)
        you_are("crazed", from_what(CRAZED));

    if (No_magic_resistance)
        you_have("no magic resistance", from_what(NO_MAGIC_RESISTANCE));
    else if (One_fourth_magic_resistance)
        you_have("25% of normal magic resistance", from_what(ONE_FOURTH_MAGIC_RESISTANCE));
    else if (Half_magic_resistance)
        you_have("half normal magic resistance", from_what(HALVED_MAGIC_RESISTANCE));
    else if (Three_fourths_magic_resistance)
        you_have("75% of normal magic resistance", from_what(THREE_FOURTHS_MAGIC_RESISTANCE));

    if (Charmed)
        you_are("charmed", from_what(CHARMED));
    if (Undead_control)
    {
        if(is_undead(youmonst.data))
            you_are("under undead control", from_what(UNDEAD_CONTROL));
        else
            you_are("latently under undead control", from_what(UNDEAD_CONTROL));
    }

    if (Reflecting)
        you_have("reflection", from_what(REFLECTING));
    if (Free_action)
        you_have("paralysis resistance", from_what(FREE_ACTION));
    if (Fixed_abil)
        you_have("fixed abilities", from_what(FIXED_ABIL));
    if (Lifesaved)
        enl_msg("Your life ", "will be", "would have been", " saved", "");


    /*** Miscellany ***/
    if (Luck) {
        ltmp = abs((int) Luck);
        Sprintf(buf, "%s%slucky",
                ltmp >= 10 ? "extremely " : ltmp >= 5 ? "very " : "",
                Luck < 0 ? "un" : "");
        if (wizard)
            Sprintf(eos(buf), " (%d)", Luck);
        you_are(buf, "");
    } else if (wizard)
        enl_msg("Your luck ", "is", "was", " zero", "");
    if (u.moreluck > 0)
        you_have("extra luck", "");
    else if (u.moreluck < 0)
        you_have("reduced luck", "");
    if (u.unluck_does_not_timeout)
        enl_msg("Bad luck ", "does", "did", " not time out for you", "");
    if (u.luck_does_not_timeout)
        enl_msg("Good luck ", "does", "did", " not time out for you", "");

    if (u.ugangr) {
        Sprintf(buf, " %sangry with you",
                u.ugangr > 6 ? "extremely " : u.ugangr > 3 ? "very " : "");
        if (wizard)
            Sprintf(eos(buf), " (%d)", u.ugangr);
        enl_msg(u_gname(), " is", " was", buf, "");
    } else {
        /*
         * We need to suppress this when the game is over, because death
         * can change the value calculated by can_pray(), potentially
         * resulting in a false claim that you could have prayed safely.
         */
        if (!final) {
#if 0
            /* "can [not] safely pray" vs "could [not] have safely prayed" */
            Sprintf(buf, "%s%ssafely pray%s", can_pray(FALSE) ? "" : "not ",
                    final ? "have " : "", final ? "ed" : "");
#else
            Sprintf(buf, "safely pray");
#endif
            if (wizard)
                Sprintf(eos(buf), " (%d)", u.uprayer_timeout);

            if(can_pray(FALSE))
                you_can(buf, "");
            else
                you_cannot(buf, "");
        }
    }

#ifdef DEBUG
    /* named fruit debugging (doesn't really belong here...); to enable,
       include 'fruit' in DEBUGFILES list (even though it isn't a file...) */
    if (wizard && explicitdebug("fruit")) {
        struct fruit *f;

        reorder_fruit(TRUE); /* sort by fruit index, from low to high;
                              * this modifies the ffruit chain, so could
                              * possibly mask or even introduce a problem,
                              * but it does useful sanity checking */
        for (f = ffruit; f; f = f->nextf) {
            Sprintf(buf, "Fruit #%d ", f->fid);
            enl_msg(buf, "is ", "was ", f->fname, "");
        }
        enl_msg("The current fruit ", "is ", "was ", pl_fruit, "");
        Sprintf(buf, "%d", flags.made_fruit);
        enl_msg("The made fruit flag ", "is ", "was ", buf, "");
    }
#endif

    {
        const char *p;

        buf[0] = '\0';
        if (final < 2) { /* still in progress, or quit/escaped/ascended */
            p = "survived after being killed ";
            switch (u.umortality) {
            case 0:
                p = !final ? (char *) 0 : "survived";
                break;
            case 1:
                Strcpy(buf, "once");
                break;
            case 2:
                Strcpy(buf, "twice");
                break;
            case 3:
                Strcpy(buf, "thrice");
                break;
            default:
                Sprintf(buf, "%d times", u.umortality);
                break;
            }
        } else { /* game ended in character's death */
            p = "are dead";
            switch (u.umortality) {
            case 0:
                impossible("dead without dying?");
            case 1:
                break; /* just "are dead" */
            default:
                Sprintf(buf, " (%d%s time!)", u.umortality,
                        ordin(u.umortality));
                break;
            }
        }
        if (p)
            enl_msg(You_, "have been killed ", p, buf, "");
    }
}

#if 0  /* no longer used */
static boolean minimal_enlightenment(void);

/*
 * Courtesy function for non-debug, non-explorer mode players
 * to help refresh them about who/what they are.
 * Returns FALSE if menu cancelled (dismissed with ESC), TRUE otherwise.
 */
static boolean
minimal_enlightenment(void)
{
    winid tmpwin;
    menu_item *selected;
    anything any;
    int genidx, n;
    char buf[BUFSZ], buf2[BUFSZ];
    static const char untabbed_fmtstr[] = "%-15s: %-12s";
    static const char untabbed_deity_fmtstr[] = "%-17s%s";
    static const char tabbed_fmtstr[] = "%s:\t%-12s";
    static const char tabbed_deity_fmtstr[] = "%s\t%s";
    static const char *fmtstr;
    static const char *deity_fmtstr;

    fmtstr = iflags.menu_tab_sep ? tabbed_fmtstr : untabbed_fmtstr;
    deity_fmtstr = iflags.menu_tab_sep ? tabbed_deity_fmtstr
                                       : untabbed_deity_fmtstr;
    any = zeroany;
    buf[0] = buf2[0] = '\0';
    tmpwin = create_nhwindow(NHW_MENU);
    start_menu(tmpwin);
    add_extended_menu(tmpwin, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
             "Starting", FALSE, menu_heading_info());

    /* Starting name, race, role, gender */
    Sprintf(buf, fmtstr, "name", plname);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    Sprintf(buf, fmtstr, "race", urace.noun);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    Sprintf(buf, fmtstr, "role",
            (flags.initgend && urole.name.f) ? urole.name.f : urole.name.m);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    Sprintf(buf, fmtstr, "gender", genders[flags.initgend].adj);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    /* Starting alignment */
    Sprintf(buf, fmtstr, "alignment", align_str(u.ualignbase[A_ORIGINAL]));
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    /* Current name, race, role, gender */
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, "", FALSE);
    add_extended_menu(tmpwin, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
             "Current", FALSE, menu_heading_info());
    Sprintf(buf, fmtstr, "race", Upolyd ? youmonst.data->mname : urace.noun);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    if (Upolyd) {
        Sprintf(buf, fmtstr, "role (base)",
                (u.mfemale && urole.name.f) ? urole.name.f
                                            : urole.name.m);
        add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    } else {
        Sprintf(buf, fmtstr, "role",
                (flags.female && urole.name.f) ? urole.name.f
                                               : urole.name.m);
        add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    }
    /* don't want poly_gender() here; it forces `2' for non-humanoids */
    genidx = is_neuter(youmonst.data) ? 2 : flags.female;
    Sprintf(buf, fmtstr, "gender", genders[genidx].adj);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    if (Upolyd && (int) u.mfemale != genidx) {
        Sprintf(buf, fmtstr, "gender (base)", genders[u.mfemale].adj);
        add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);
    }

    /* Current alignment */
    Sprintf(buf, fmtstr, "alignment", align_str(u.ualign.type));
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    /* Deity list */
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, "", FALSE);
    add_extended_menu(tmpwin, NO_GLYPH, &any, 0, 0, iflags.menu_headings | ATR_HEADING, NO_COLOR,
             "Deities", FALSE, menu_heading_info());
    Sprintf(buf2, deity_fmtstr, align_gname(A_CHAOTIC),
            (u.ualignbase[A_ORIGINAL] == u.ualign.type
             && u.ualign.type == A_CHAOTIC)               ? " (s,c)"
                : (u.ualignbase[A_ORIGINAL] == A_CHAOTIC) ? " (s)"
                : (u.ualign.type   == A_CHAOTIC)          ? " (c)" : "");
    Sprintf(buf, fmtstr, "Chaotic", buf2);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    Sprintf(buf2, deity_fmtstr, align_gname(A_NEUTRAL),
            (u.ualignbase[A_ORIGINAL] == u.ualign.type
             && u.ualign.type == A_NEUTRAL)               ? " (s,c)"
                : (u.ualignbase[A_ORIGINAL] == A_NEUTRAL) ? " (s)"
                : (u.ualign.type   == A_NEUTRAL)          ? " (c)" : "");
    Sprintf(buf, fmtstr, "Neutral", buf2);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    Sprintf(buf2, deity_fmtstr, align_gname(A_LAWFUL),
            (u.ualignbase[A_ORIGINAL] == u.ualign.type
             && u.ualign.type == A_LAWFUL)                ? " (s,c)"
                : (u.ualignbase[A_ORIGINAL] == A_LAWFUL)  ? " (s)"
                : (u.ualign.type   == A_LAWFUL)           ? " (c)" : "");
    Sprintf(buf, fmtstr, "Lawful", buf2);
    add_menu(tmpwin, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, buf, FALSE);

    end_menu(tmpwin, "Base Attributes");
    n = select_menu(tmpwin, PICK_NONE, &selected);
    destroy_nhwindow(tmpwin);
    return (boolean) (n != -1);
}
#endif /*0*/


static int
dopolyformstatistics(void)
{
    issue_breadcrumb("dopolyformstatistics");
    return monsterdescription(&youmonst);
}

static int
doviewpetstatistics(struct monst* mon)
{
    issue_breadcrumb("doviewpetstatistics");
    return monsterdescription(mon);
}


/* ^X command */
static int
doattributes(void)
{
    int mode = BASICENLIGHTENMENT | GAMEENLIGHTENMENT;

    /* show more--as if final disclosure--for wizard and explore modes */
    if ((wizard && yn_query("Enforce magic enlightenment?") == 'y') || discover)
        mode |= MAGICENLIGHTENMENT;

    enlightenment(mode, ENL_GAMEINPROGRESS);
    return 0;
}

/*
 * doface()
 *
 * The #face command: turns the hero toward a direction without moving. It takes no time, and neither it nor its
 * direction is stored for the repeat key (see parse()). Only the east or west part of the direction shows, as the
 * side the hero's sprite faces.
 */
static int
doface(void)
{
    int res, saved_skip_savech = skip_savech;

    skip_savech = 1;
    res = getdir_ex((char *) 0, "Face", (const char *) 0, GETDIR_FLAGS_SKIP_CONTEXT_MENU);
    skip_savech = saved_skip_savech;
    if (res && !u.dz && (u.dx || u.dy))
        update_u_facing(2);
    return 0;
}

/*
 * doengage()
 *
 * The #engage command: acts on the square in a direction. A creature there that the hero can tell is peaceful or
 * tame is chatted with, as #chat toward it would. Anything else is attacked as the fight prefix (F) attacks: an
 * unseen monster is hit, a wielded pick-axe digs, and an empty square costs the move. A confused, stunned or
 * hallucinating hero cannot tell who is peaceful and attacks, as attack_checks() then asks no confirmation.
 */
static int
doengage(void)
{
    struct monst *mtmp;
    int x, y;

    if (!getdir((char *) 0, "Attack", (const char *) 0) || u.dz || (!u.dx && !u.dy))
        return 0;
    x = u.ux + u.dx;
    y = u.uy + u.dy;
    mtmp = (!u.uswallow && isok(x, y)) ? m_at(x, y) : (struct monst *) 0;
    if (mtmp && canspotmon(mtmp) && !is_undetected(mtmp) && M_AP_TYPE(mtmp) == M_AP_NOTHING
        && (is_peaceful(mtmp) || is_tame(mtmp))
        && !Confusion && !Hallucination && !Stunned)
    {
        update_u_facing(2);
        return dochatmon(mtmp);
    }
    /* The fight prefix's own steps in rhack() */
    context.forcefight = 1;
    domove_attempting |= DOMOVE_WALK;
    domove();
    context.forcefight = 0;
    return 1;
}

/* M('c') command */
int
docommandmenu(void)
{
    winid menuwin;
    menu_item* selected = (menu_item*)0;
    int n = 0;

    menuwin = create_nhwindow(NHW_MENU);
    start_menu_style(menuwin, GHMENU_STYLE_GENERAL_COMMAND);

    add_command_menu_items(menuwin, INCMDMENU);

    end_menu(menuwin, "Choose an action:");
    n = select_menu(menuwin, PICK_ONE, &selected);
    if (n > 0)
    {
        if (selected->item.a_nfunc)
        {
            (void)(selected->item.a_nfunc)();
        }
        free((genericptr_t)selected);
    }

    destroy_nhwindow(menuwin);
    return 0;

}


/* '+' command */
int
dospellmainmenu(void)
{
    winid menuwin;
    menu_item* selected = (menu_item*)0;
    int n = 0;

    menuwin = create_nhwindow(NHW_MENU);
    start_menu_style(menuwin, GHMENU_STYLE_GENERAL_COMMAND);

    add_command_menu_items(menuwin, INSPELLMENU);

    end_menu(menuwin, "Choose a command for spells:");
    n = select_menu(menuwin, PICK_ONE, &selected);
    if (n > 0)
    {
        if (selected->item.a_nfunc)
        {
            (void)(selected->item.a_nfunc)();
        }
        free((genericptr_t)selected);
    }

    destroy_nhwindow(menuwin);
    return 0;
}

static
void
add_command_menu_items(winid menuwin, int cmdflag)
{
    const struct ext_func_tab* efp;
    int n = 0;
    size_t maxcommandlength = 0;
    size_t maxdesclength = 0;

    for (efp = extcmdlist; efp->ef_txt; efp++)
    {
        if ((efp->flags & CMD_NOT_AVAILABLE) != 0 || (efp->flags & cmdflag) == 0)
            continue;

        if (strlen(efp->ef_txt) > maxcommandlength)
            maxcommandlength = strlen(efp->ef_txt);

        if (strlen(efp->ef_desc) > maxdesclength)
            maxdesclength = strlen(efp->ef_desc);
    }

    anything any;

    for (efp = extcmdlist; efp->ef_txt; efp++)
    {
        any = zeroany;
        char descbuf[BUFSZ] = "";
        char cmdbuf[BUFSZ] = "";
        char buf[BUFSZ] = "";

        int cmdchar = 'a' + n;
        size_t cmdlen = 0;

        any.a_nfunc = efp->ef_funct;

        Strcpy(cmdbuf, efp->ef_txt);
        cmdlen = strlen(cmdbuf);
        if (cmdlen < maxcommandlength)
        {
            size_t i;
            for (i = 0; i < (maxcommandlength - cmdlen); i++)
                Sprintf(eos(cmdbuf), " ");
        }

        if ((efp->flags & CMD_NOT_AVAILABLE) != 0 || (efp->flags & cmdflag) == 0)
            continue;

        Strcpy(descbuf, efp->ef_desc);
        *descbuf = highc(*descbuf);

#ifndef GNH_MOBILE
        char shortcutbuf[BUFSZ] = "";
        size_t desclen = 0;
        desclen = strlen(descbuf);
        if (desclen < maxdesclength)
        {
            for (size_t i = 0; i < (maxdesclength - desclen); i++)
                Sprintf(eos(descbuf), " ");
        }

        uchar altmask = 0x80;
        uchar ctrlmask = 0x20 | 0x40;

        if (efp->bound_key != '\0' && !(efp->bound_key >= (uchar)M(0) && efp->bound_key <= (uchar)M(9)))
            Sprintf(shortcutbuf, "  (%s%c)",
            (efp->bound_key & ctrlmask) == 0 ? "Ctrl-" : (efp->bound_key & altmask) == altmask ? "Alt-" : "",
                (efp->bound_key & ctrlmask) == 0 ? efp->bound_key | ctrlmask : (efp->bound_key & altmask) == altmask ? efp->bound_key & ~altmask : efp->bound_key);
        else
            Strcpy(shortcutbuf, "");
        Sprintf(buf, "%s  %s%s", cmdbuf, descbuf, shortcutbuf);
#else
        Sprintf(buf, "%s", descbuf);
#endif

        add_menu(menuwin, NO_GLYPH, &any, cmdchar, 0, ATR_INDENT_AT_DOUBLE_SPACE, NO_COLOR,
            buf, MENU_UNSELECTED);
        n++;
    }
}


/*
 * Parameters:
 *   via_enlghtmt: englightment line vs topl message
 *   msgflag: for variant message phrasing
 */
void
youhiding(boolean via_enlghtmt, int msgflag)
{
    char *bp, buf[BUFSZ];

    Strcpy(buf, "hiding");
    if (U_AP_TYPE != M_AP_NOTHING) {
        /* mimic; hero is only able to mimic a strange object or gold
           or hallucinatory alternative to gold, so we skip the details
           for the hypothetical furniture and monster cases */
        bp = eos(strcpy(buf, "mimicking"));
        if (U_AP_TYPE == M_AP_OBJECT) {
            Sprintf(bp, " %s", an(simple_typename(youmonst.mappearance)));
        } else if (U_AP_TYPE == M_AP_FURNITURE) {
            Strcpy(bp, " something");
        } else if (U_AP_TYPE == M_AP_MONSTER) {
            Strcpy(bp, " someone");
        } else {
            ; /* something unexpected; leave 'buf' as-is */
        }
    } else if (u.uundetected) {
        bp = eos(buf); /* points past "hiding" */
        if (youmonst.data->mlet == S_EEL) {
            if (is_pool(u.ux, u.uy))
                Sprintf(bp, " in the %s", waterbody_name(u.ux, u.uy));
        } else if (hides_under(youmonst.data)) {
            struct obj *o = level.objects[u.ux][u.uy];

            if (o)
                Sprintf(bp, " underneath %s", ansimpleoname(o));
        } else if (is_clinger(youmonst.data) || Flying) {
            /* Flying: 'lurker above' hides on ceiling but doesn't cling */
            Sprintf(bp, " on the %s", ceiling(u.ux, u.uy));
        } else {
            /* on floor; is_hider() but otherwise not special: 'trapper' */
            if (u.utrap && u.utraptype == TT_PIT) {
                struct trap *t = t_at(u.ux, u.uy);

                Sprintf(bp, " in a %spit",
                        (t && t->ttyp == SPIKED_PIT) ? "spiked " : "");
            } else
                Sprintf(bp, " on the %s", surface(u.ux, u.uy));
        }
    } else {
        ; /* shouldn't happen; will result in generic "you are hiding" */
    }

    if (via_enlghtmt) {
        int final = msgflag; /* 'final' is used by you_are() macro */

        you_are(buf, "");
    } else {
        /* for dohide(), when player uses '#monster' command */
        You("are %s %s.", msgflag ? "already" : "now", buf);
    }
}

int
dodeletesavedgame(void)
{
    if (wizard || discover || CasualMode)
    {
        boolean has_existing_save_file = check_existing_save_file();
        if (has_existing_save_file)
        {
            if (yn_query_ex(ATR_NONE, CLR_MSG_NEGATIVE, "Delete Save File", "Are you sure to delete the save file?") == 'y')
            {
                delete_character_savefiles();
                pline1("Save file has been deleted.");
            }
            else
                pline1(Never_mind);
        }
        else
        {
            pline1("There is no save file to delete.");
        }
    }
    else
        pline(unavailcmd, visctrl((int)cmd_from_func(dodeletesavedgame)));

    return 0;
}

/* KMH, #conduct
 * (shares enlightenment's tense handling)
 */
int
doconduct(void)
{
    show_conduct(0);
    return 0;
}

void
show_conduct(int final)
{
    char buf[BUFSZ];
    char goalbuf[BUFSZ];
    int dumpwin;

    /* Create the conduct window */
    en_win = create_nhwindow_ex(NHW_MENU, GHWINDOW_STYLE_SEMI_WIDE_LIST, NO_GLYPH, zerocreatewindowinfo);

#if defined (DUMPLOG) || defined(DUMPHTML)
    if(iflags.in_dumplog)
        dumpwin = NHW_DUMPTXT;
    else
        dumpwin = en_win;
#else
    dumpwin = en_win;
#endif
    boolean added_goals = FALSE;
    if (!is_uachieve_ascended() || !is_uachieve_amulet())
    {
        added_goals = TRUE;
        putstr(en_win, ATR_TITLE, "Goals:");
        if (!final && !iflags.in_dumplog)
            putstr(en_win, ATR_HALF_SIZE, " ");

        if (!is_uachieve_amulet())
        {
            Sprintf(goalbuf, "on a mission to recover the Amulet of Yendor for %s", u_gname());
            you_are(goalbuf, "");
        }
        else if (!is_uachieve_ascended())
        {
            Sprintf(goalbuf, "on a mission to sacrifice the Amulet of Yendor on the high altar to %s on the Astral Plane", u_gname());
            you_are(goalbuf, "");
            if (!is_uachieve_entered_elemental_planes() && !is_uachieve_entered_astral_plane())
            {
                Strcpy(goalbuf, "seeking to exit the Dungeons of Doom on level 1 in order to enter the Elemental Planes");
                you_are(goalbuf, "");
            }
        }
    }

    boolean looking_for_menorah = !is_uachieve_menorah() && (context.quest_flags & QUEST_FLAGS_HEARD_OF_MENORAH);
    boolean looking_for_bell = !is_uachieve_bell() && (context.quest_flags & QUEST_FLAGS_HEARD_OF_BELL);
    boolean looking_for_book = !is_uachieve_book() && (context.quest_flags & QUEST_FLAGS_HEARD_OF_BOOK);
    boolean seeking_to_enter_sanctum = !is_uevent_invoked() && ((context.quest_flags & QUEST_FLAGS_HEARD_OF_AMULET_IN_SANCTUM) || is_uevent_heard_of_invocation_ritual() || is_uevent_invocation_ritual_known());
    boolean seeking_to_enter_gehennom = !is_uevent_invoked() && !is_uevent_gehennom_entered() && (context.quest_flags & QUEST_FLAGS_HEARD_OF_AMULET_IN_GEHENNOM);
    boolean on_nh_quest = ((is_qstatus_got_quest() || is_qstatus_met_leader() || is_uevent_qcalled()) && !(is_uevent_qcompleted() || is_uevent_qexpelled() || is_qstatus_leader_is_dead()));
    boolean added_quests = FALSE;

    if (!final /* Do not print intermediate quests / related game hints / spoilers in dumplog */
        && (!is_uachieve_role_achievement() || looking_for_menorah || looking_for_bell || looking_for_book || seeking_to_enter_sanctum || seeking_to_enter_gehennom || on_nh_quest))
    {
        added_quests = TRUE;
        if(added_goals)
            putstr(dumpwin, ATR_NONE, "");
        putstr(en_win, ATR_TITLE, "Quests:");
        if (!final && !iflags.in_dumplog)
            putstr(en_win, ATR_HALF_SIZE, " ");

        if (!(is_uevent_qcompleted() || is_uevent_qexpelled() || is_qstatus_leader_is_dead() || is_qstatus_killed_leader()))
        {
            if (is_qstatus_got_quest())
            {
                if (is_qstatus_killed_nemesis() && is_qstatus_touched_artifact())
                {
                    Sprintf(goalbuf, "defeated %s and %s to return %s to %s", neminame(), final ? "needed" : "need", the(artiname(urole.questarti)), ldrname());
                    you_have(goalbuf, "");
                }
                else if (is_qstatus_killed_nemesis())
                {
                    Sprintf(goalbuf, "defeated %s and %s to recover %s", neminame(), final ? "needed" : "need", the(artiname(urole.questarti)));
                    you_have(goalbuf, "");
                }
                else if (is_qstatus_touched_artifact())
                {
                    Sprintf(goalbuf, "on a quest to defeat %s but already %s recovered %s", neminame(), final ? "had" : "have", the(artiname(urole.questarti)));
                    you_are(goalbuf, "");
                }
                else
                {
                    Sprintf(goalbuf, "on a quest to defeat %s and recover %s", neminame(), the(artiname(urole.questarti)));
                    you_are(goalbuf, "");
                }
            }
            else if (is_qstatus_met_leader())
            {
                if (is_pure(FALSE) <= 0)
                {
                    Strcpy(goalbuf, "seeking to convert yourself back to your original alignment to be admitted to your quest");
                    you_are(goalbuf, "");
                }
                else if (not_capable())
                {
                    Sprintf(goalbuf, "seeking to achieve the rank of %s at level %d to access your quest", rank_of(MIN_QUEST_LEVEL, Role_switch, flags.female), MIN_QUEST_LEVEL);
                    you_are(goalbuf, "");
                }
                else
                {
                    Sprintf(goalbuf, "achieved the rank of %s and %s to speak again with %s to start your quest", rank_of(MIN_QUEST_LEVEL, Role_switch, flags.female), final ? "needed" : "need", ldrname());
                    you_have(goalbuf, "");
                }
            }
            else if (is_uevent_qcalled())
            {
                Sprintf(goalbuf, "been summoned by %s to %s", ldrname(), urole.homebase);
                you_have(goalbuf, "");
            }
        }

        if (looking_for_menorah)
        {
            Strcpy(goalbuf, "searching for the Candelabrum of Invocation");
            you_are(goalbuf, "");
            if (context.quest_flags & QUEST_FLAGS_HEARD_OF_MENORAH_OWNER)
                putstr(en_win, ATR_INDENT_AT_DASH, "  - Rumored to be held by Vlad the Impaler in his tower in Gehennom.");
        }
        if (looking_for_bell)
        {
            Strcpy(goalbuf, "searching for the Silver Bell");
            you_are(goalbuf, "");
            if (context.quest_flags & QUEST_FLAGS_HEARD_OF_BELL_OWNER)
            {
                char heldbybuf[BUFSZ];
                Sprintf(heldbybuf, "  - Rumored to be held by %s near your home.", (context.quest_flags & QUEST_FLAGS_HEARD_OF_BELL_OWNER_IS_NEMESIS) ? neminame() : "a great enemy of yours");
                putstr(en_win, ATR_INDENT_AT_DASH, heldbybuf);
            }
        }
        if (looking_for_book)
        {
            Strcpy(goalbuf, "searching for the Book of the Dead");
            you_are(goalbuf, "");
            if (context.quest_flags & QUEST_FLAGS_HEARD_OF_BOOK_OWNER)
                putstr(en_win, ATR_INDENT_AT_DASH, "  - Rumored to be held by the Wizard of Yendor in his tower in Gehennom.");
        }
        if (seeking_to_enter_sanctum)
        {
            Sprintf(goalbuf, "seeking to access Moloch's Sanctum%s", (context.quest_flags & QUEST_FLAGS_HEARD_OF_AMULET_IN_GEHENNOM) ? " in Gehennom" : "");
            you_are(goalbuf, "");
            if (context.quest_flags & QUEST_FLAGS_HEARD_OF_RITUAL)
            {
                if (!is_uevent_invocation_ritual_known() && context.quest_flags & QUEST_FLAGS_HEARD_ORACLE_KNOWS_MORE_DETAILS)
                {
                    putstr(en_win, ATR_INDENT_AT_DASH, "  - Consult the Oracle of Delphi for details of the Ritual.");
                }

                char invocbuf[BUFSZ];
                Sprintf(invocbuf, "  - Perform the Invocation Ritual%s.", (context.quest_flags & QUEST_FLAGS_HEARD_OF_VIBRATING_SQUARE) ? " at the Vibrating Square at the bottom of Gehennom" : "");
                putstr(en_win, ATR_INDENT_AT_DASH, invocbuf);

                if (is_uevent_invocation_ritual_known())
                {
                    putstr(en_win, ATR_INDENT_AT_DASH, "  - Use the Candelabrum of Invocation, Silver Bell, and Book of the Dead to enter the Sanctum.");
                }

            }
        }
        else if (seeking_to_enter_gehennom)
        {
            Strcpy(goalbuf, "seeking to enter Gehennom at the bottom of the Dungeons of Doom");
            you_are(goalbuf, "");
        }

        if (!is_uachieve_role_achievement())
        {
            Sprintf(goalbuf, "an optional quest to %s", get_role_achievement_description(0));
            you_have(goalbuf, "");
        }
    }

    int num_achievements = 0;
    if(added_goals || added_quests)
        putstr(dumpwin, ATR_NONE, "");
    
    putstr(en_win, ATR_TITLE, "Achievements:");
    if (!final && !iflags.in_dumplog)
        putstr(en_win, ATR_HALF_SIZE, " ");
    
    /* Major achievements */
    if (is_uachieve_ascended())
    {
        you_have("ascended to demigodhood", "");
        num_achievements++;
    }
    if (is_uachieve_amulet())
    {
        you_have("found the Amulet of Yendor", "");
        num_achievements++;
    }
    if (is_uachieve_crowned() && u.uevent.uhand_of_elbereth > 0)
    {
        Sprintf(goalbuf, "become %s", hofe_titles[u.uevent.uhand_of_elbereth - 1]);
        you_have(goalbuf, "");
        num_achievements++;
    }
    if (is_uevent_qcompleted())
    {
        Sprintf(goalbuf, "completed your quest by defeating %s and recovering %s", neminame(), the(artiname(urole.questarti)));
        you_have(goalbuf, "");
        num_achievements++;
    }
    if (is_uachieve_role_achievement())
    {
        Sprintf(goalbuf, "completed your optional quest by %s", get_role_achievement_description(2));
        you_have(goalbuf, "");
        num_achievements++;
    }
    if (is_uachieve_bell())
    {
        you_have("found the Bell of Opening", "");
        num_achievements++;
    }
    if (is_uachieve_book())
    {
        you_have("found the Book of the Dead", "");
        num_achievements++;
    }
    if (is_uachieve_menorah())
    {
        you_have("found the Candelabrum of Invocation", "");
        num_achievements++;
    }
    if (is_uevent_invoked())
    {
        you_have("performed the Invocation Ritual", "");
        num_achievements++;
    }
    if (is_uachieve_prime_codex())
    {
        you_have("found the Prime Codex", "");
        num_achievements++;
    }
    if (is_uachieve_entered_astral_plane())
    {
        you_have("entered the Astral Plane", "");
        num_achievements++;
    }
    if (is_uachieve_entered_elemental_planes())
    {
        you_have("entered the Elemental Planes", "");
        num_achievements++;
    }
    if (is_uachieve_killed_medusa())
    {
        you_have("defeated Medusa", "");
        num_achievements++;
    }
    if (is_uachieve_learned_castle_tune())
    {
        you_have("solved the castle tune", "");
        num_achievements++;
    }
    if (is_uachieve_killed_demogorgon())
    {
        you_have("defeated Demogorgon, the Prince of Demons", "");
        num_achievements++;
    }

    /* Minor achievements + a couple of related major ones */
    if (is_uachieve_enter_gehennom())
    {
        you_have("entered Gehennom", "");
        num_achievements++;
    }
    if (is_uachieve_consulted_oracle())
    {
        you_have("consulted the Oracle", "");
        num_achievements++;
    }
    if (is_uachieve_read_discworld_novel())
    {
        you_have("read a Discworld novel", "");
        num_achievements++;
    }
    if (is_uachieve_entered_gnomish_mines())
    {
        you_have("descended to the Gnomish Mines", "");
        num_achievements++;
    }
    if (is_uachieve_entered_mine_town())
    {
        you_have("visited Mine Town", "");
        num_achievements++;
    }
    if (is_uachieve_mines_luckstone())
    {
        you_have("found the Gladstone", "");
        num_achievements++;
    }
    if (is_uachieve_entered_shop())
    {
        you_have("visited a shop", "");
        num_achievements++;
    }
    if (is_uachieve_entered_temple())
    {
        you_have("visited a temple", "");
        num_achievements++;
    }
    if (is_uachieve_entered_sokoban())
    {
        you_have("found Sokoban", "");
        num_achievements++;
    }
    if (is_uachieve_finish_sokoban())
    {
        you_have("solved Sokoban", "");
        num_achievements++;
    }
    if (is_uachieve_entered_bigroom())
    {
        you_have("found the Big Room", "");
        num_achievements++;
    }
    if (is_uachieve_entered_large_circular_dungeon())
    {
        you_have("entered the Large Circular Dungeon", "");
        num_achievements++;
    }
    if (is_uachieve_entered_plane_of_modron())
    {
        you_have("entered the Plane of the Modron", "");
        num_achievements++;
    }
    if (is_uachieve_entered_hellish_pastures())
    {
        you_have("entered Hellish Pastures", "");
        num_achievements++;
    }
    if (is_uachieve_killed_yacc())
    {
        you_have("defeated Yacc, the Demon Lord of Bovines", "");
        num_achievements++;
    }
    if (!num_achievements)
    {
        you_have_not("earned any achievements", "");
    }

    putstr(dumpwin, ATR_NONE, "");
    putstr(en_win, ATR_TITLE, "Voluntary challenges:");
    if(!final && !iflags.in_dumplog)
        putstr(en_win, ATR_HALF_SIZE, " ");

    if (u.uroleplay.blind)
        you_have_been("blind from birth");
    if (u.uroleplay.nudist)
        you_have_been("faithfully nudist");

    if (!u.uconduct.food)
        enl_msg(You_, "have gone", "went", " without food", "");
        /* but beverages are okay */
    else if (!u.uconduct.unvegan)
        you_have_X("followed a strict vegan diet");
    else if (!u.uconduct.unvegetarian)
        you_have_been("vegetarian");

    if (!u.uconduct.gnostic)
        you_have_been("an atheist");

    if (!u.uconduct.weaphit) {
        you_have_never("hit with a wielded weapon");
    } else if (wizard) {
        Sprintf(buf, "used a wielded weapon %lld time%s", (long long)u.uconduct.weaphit,
                plur(u.uconduct.weaphit));
        you_have_X(buf);
    }
    if (!u.uconduct.killer)
        you_have_been("a pacifist");

    if (!u.uconduct.literate) {
        you_have_been("illiterate");
    } else if (wizard) {
        Sprintf(buf, "read items or engraved %lld time%s", (long long)u.uconduct.literate,
                plur(u.uconduct.literate));
        you_have_X(buf);
    }

    if (!u.uconduct.genocides) {
        you_have_never("genocided any monsters");
    } else {
        Sprintf(buf, "genocided %lld type%s of monster%s", (long long)u.uconduct.genocides,
                plur(u.uconduct.genocides), plur(u.uconduct.genocides));
        you_have_X(buf);
    }

    if (!u.uconduct.polypiles) {
        you_have_never("polymorphed an object");
    } else if (wizard) {
        Sprintf(buf, "polymorphed %lld item%s", (long long)u.uconduct.polypiles,
                plur(u.uconduct.polypiles));
        you_have_X(buf);
    }

    if (!u.uconduct.polyselfs) {
        you_have_never("changed form");
    } else if (wizard) {
        Sprintf(buf, "changed form %lld time%s", (long long)u.uconduct.polyselfs,
                plur(u.uconduct.polyselfs));
        you_have_X(buf);
    }

    if (!u.uconduct.wishes) {
        you_have_X("used no wishes");
    } else {
        Sprintf(buf, "used %lld wish%s", (long long)u.uconduct.wishes,
                (u.uconduct.wishes > 1L) ? "es" : "");
        if (u.uconduct.wisharti) {
            /* if wisharti == wishes
             *  1 wish (for an artifact)
             *  2 wishes (both for artifacts)
             *  N wishes (all for artifacts)
             * else (N is at least 2 in order to get here; M < N)
             *  N wishes (1 for an artifact)
             *  N wishes (M for artifacts)
             */
            if (u.uconduct.wisharti == u.uconduct.wishes)
                Sprintf(eos(buf), " (%s",
                        (u.uconduct.wisharti > 2L) ? "all "
                          : (u.uconduct.wisharti == 2L) ? "both " : "");
            else
                Sprintf(eos(buf), " (%lld ", (long long)u.uconduct.wisharti);

            Sprintf(eos(buf), "for %s)",
                    (u.uconduct.wisharti == 1L) ? "an artifact"
                                                : "artifacts");
        }
        you_have_X(buf);

        if (!u.uconduct.wisharti)
            enl_msg(You_, "have not wished", "did not wish",
                    " for any artifacts", "");
    }

    if (is_uevent_elbereth_known())
    {
        if (!u.uconduct.elbereths) {
            you_have_never("engraved Elbereth");
        }
        else if (wizard) {
            Sprintf(buf, "engraved Elbereth %lld time%s", (long long)u.uconduct.elbereths,
                plur(u.uconduct.elbereths));
            you_have_X(buf);
        }
    }

    if (!u.uconduct.conflicts) {
        you_have_never("caused conflict");
    }
    else if (wizard) {
        Sprintf(buf, "caused conflict %lld time%s", (long long)u.uconduct.conflicts,
            plur(u.uconduct.conflicts));
        you_have_X(buf);
    }

    if (!u.uconduct.pets) {
        you_have_never("had a pet or ally");
    }
    else 
    {
        Sprintf(buf, "had %lld pet%s or %s", (long long)u.uconduct.pets,
            plur(u.uconduct.pets), u.uconduct.pets == 1 ? "ally" : "allies");
        you_have_X(buf);
    }

    if (final)
    {
        if (!u.uroleplay.numbones) {
            you_have_never("found a bones level");
        }
        else {
            Sprintf(buf, "found %lld bones level%s", (long long)u.uroleplay.numbones, plur(u.uroleplay.numbones));
            you_have_X(buf);
        }
    }

    putstr(dumpwin, ATR_NONE, "");
    putstr(en_win, ATR_TITLE, "Role score:");
    if (!final && !iflags.in_dumplog)
        putstr(en_win, ATR_HALF_SIZE, " ");

    if (is_uachieve_role_achievement())
    {
        you_have("completed your role's optional quest", "");
        if (Role_if(PM_KNIGHT) || Role_if(PM_TOURIST))
            putstr(en_win, ATR_HALF_SIZE, " ");
    }
    
    const char* chest_name = objects[MAGIC_CHEST].oc_name_known || !OBJ_DESCR(objects[MAGIC_CHEST]) ? OBJ_NAME(objects[MAGIC_CHEST]) : OBJ_DESCR(objects[MAGIC_CHEST]);
    if (Role_if(PM_ARCHAEOLOGIST))
    {
        struct item_score_count_result artifacts = count_artifacts(invent);
        struct item_score_count_result artifacts2 = count_artifacts(magic_objs);
        struct item_score_count_result statues = count_historic_statues(invent);
        struct item_score_count_result statues2 = count_historic_statues(magic_objs);
        struct item_score_count_result sarcophaguses = count_sarcophaguses(invent);
        struct item_score_count_result sarcophaguses2 = count_sarcophaguses(magic_objs); /* Should not fit in, but let's check anyway */
        struct item_score_count_result wrappings = count_mummy_wrappings(invent);
        struct item_score_count_result wrappings2 = count_mummy_wrappings(magic_objs);
        struct item_score_count_result artobjects = count_valuable_art_objects(invent);
        struct item_score_count_result artobjects2 = count_valuable_art_objects(magic_objs);
        int64_t score_percentage = ((artifacts.score + artifacts2.score + statues.score + statues2.score + (artobjects.score + artobjects2.score) * ARCHAEOLOGIST_ART_OBJECT_SCORE_MULTIPLIER + (int64_t)is_uachieve_role_achievement() * ARCHAEOLOGIST_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld %sartifact%s with you", (long long)artifacts.quantity, program_state.gameover ? "" : "known ", plur(artifacts.quantity));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %sartifact%s in your %s", (long long)artifacts2.quantity, program_state.gameover ? "" : "known ", plur(artifacts2.quantity), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld mummy wrapping%s with you", (long long)wrappings.quantity, plur(wrappings.quantity));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld mummy wrapping%s in your %s", (long long)wrappings2.quantity, plur(wrappings2.quantity), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld historic statue%s with you", (long long)statues.quantity, plur(statues.quantity));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld historic statue%s in your %s", (long long)statues2.quantity, plur(statues2.quantity), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld sarcophagus%s with you", (long long)sarcophaguses.quantity, plur_es(sarcophaguses.quantity));
        you_have(goalbuf, "");
        if (sarcophaguses2.quantity > 0)
        {
            Sprintf(goalbuf, "%lld sarcophagus%s in your %s", (long long)sarcophaguses2.quantity, plur_es(sarcophaguses2.quantity), chest_name);
            you_have(goalbuf, "");
        }
        Sprintf(goalbuf, "%lld %s worth of art objects with you", (long long)artobjects.score, currency(artobjects.score));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %s worth of art objects in your %s", (long long)artobjects2.score, currency(artobjects2.score), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_BARBARIAN))
    {
        struct item_score_count_result valuables = count_powerful_melee_weapon_score(invent);
        struct item_score_count_result valuables2 = count_powerful_melee_weapon_score(magic_objs);
        int64_t score_percentage = ((valuables.score + valuables2.score + (int64_t)is_uachieve_role_achievement() * BARBARIAN_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld %smelee weapon%s of artifact or legendary quality with you", (long long)valuables.quantity, program_state.gameover ? "" : "known ", plur(valuables.quantity));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %smelee weapon%s of artifact or legendary quality in your %s", (long long)valuables2.quantity, program_state.gameover ? "" : "known ", plur(valuables2.quantity), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_CAVEMAN))
    {
        struct amulet_count_result amulets = count_amulets(invent);
        struct amulet_count_result amulets2 = count_amulets(magic_objs);
        int64_t score_percentage = ((amulets.score + amulets2.score + (int64_t)is_uachieve_role_achievement() * CAVEMAN_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld amulet%s of life saving with you", (long long)amulets.amulets_of_life_saving, plur(amulets.amulets_of_life_saving));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld non-prediscovered amulet%s with you", (long long)amulets.other_amulets, plur(amulets.other_amulets));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld amulet%s of life saving in your %s", (long long)amulets2.amulets_of_life_saving, plur(amulets2.amulets_of_life_saving), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld non-prediscovered amulet%s in your %s", (long long)amulets2.other_amulets, plur(amulets2.other_amulets), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_KNIGHT) && u.ualign.type != A_NEUTRAL)
    { 
        putstr(en_win, ATR_SUBTITLE, u.ualign.type == A_LAWFUL ? " Demons, devils, and chaotic dragons slain:" : " Angels and lawful dragons slain:");
        if (!final && !iflags.in_dumplog)
            putstr(en_win, ATR_HALF_SIZE, " ");

        print_knight_slayings(en_win, final);
    }
    else if (Role_if(PM_RANGER))
    {
        struct item_score_count_result valuables = count_powerful_ranged_weapon_score(invent);
        struct item_score_count_result valuables2 = count_powerful_ranged_weapon_score(magic_objs);
        int64_t score_percentage = ((valuables.score + valuables2.score + (int64_t)is_uachieve_role_achievement() * RANGER_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld %sranged weapon%s of at least artifact, elite, or mythic quality with you", (long long)valuables.quantity_nonammo, program_state.gameover ? "" : "known ", plur(valuables.quantity_nonammo));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %sammo of at least artifact, elite, or mythic quality with you", (long long)valuables.quantity_ammo, program_state.gameover ? "" : "known ");
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %sranged weapon%s of at least artifact, elite, or mythic quality in your %s", (long long)valuables2.quantity_nonammo, program_state.gameover ? "" : "known ", plur(valuables2.quantity_nonammo), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %sammo of at least artifact, elite, or mythic quality in your %s", (long long)valuables2.quantity_ammo, program_state.gameover ? "" : "known ", chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_ROGUE))
    {
        struct item_score_count_result cnt = count_valuable_art_objects(invent);
        struct item_score_count_result cnt2 = count_valuable_art_objects(magic_objs);
        int64_t valuableworth = money_cnt(invent) + hidden_gold() + carried_gem_value() + cnt.score;
        int64_t valuableworth2 =  magic_gold() + magic_gem_value() + cnt2.score;
        int64_t score_percentage = ((ROGUE_PER_GOLD_SCORE * (valuableworth + valuableworth2) + (int64_t)is_uachieve_role_achievement() * ROGUE_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld %s worth of %svaluables with you", (long long)valuableworth, currency(valuableworth), program_state.gameover ? "" : "known ");
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld %s worth of %svaluables in your %s", (long long)valuableworth2, currency(valuableworth2), program_state.gameover ? "" : "known ", chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_SAMURAI))
    {
        struct item_score_count_result valuables = count_powerful_Japanese_item_score(invent);
        struct item_score_count_result valuables2 = count_powerful_Japanese_item_score(magic_objs);
        int64_t score_percentage = ((valuables.score + valuables2.score + (int64_t)is_uachieve_role_achievement() * SAMURAI_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld Japanese non-ammo item%s of at least artifact, exceptional, or mythic quality with you", (long long)valuables.quantity_nonammo, plur(valuables.quantity_nonammo));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld Japanese ammo of at least artifact, exceptional, or mythic quality with you", (long long)valuables.quantity_ammo);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld Japanese non-ammo item%s of at least artifact, exceptional, or mythic quality in your %s", (long long)valuables2.quantity_nonammo, plur(valuables2.quantity_nonammo), chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld Japanese ammo of at least artifact, exceptional, or mythic quality in your %s", (long long)valuables2.quantity_ammo, chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_TOURIST))
    {
        putstr(en_win, ATR_SUBTITLE, " Selfies taken with:");
        if (!final && !iflags.in_dumplog)
            putstr(en_win, ATR_HALF_SIZE, " ");

        print_selfies(en_win, final);
    }
    else if (Role_if(PM_VALKYRIE))
    {
        struct item_score_count_result valuables = count_powerful_valkyrie_item_score(invent);
        struct item_score_count_result valuables2 = count_powerful_valkyrie_item_score(magic_objs);
        int64_t score_percentage = ((valuables.score + valuables2.score + (int64_t)is_uachieve_role_achievement() * VALKYRIE_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "%lld non-ammo item%s of %s quality with you", (long long)valuables.quantity_nonammo, plur(valuables.quantity_nonammo), u.ualign.type == A_CHAOTIC ? "infernal" : u.ualign.type == A_LAWFUL ? "celestial" : "primordial");
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld ammo of %s quality with you", (long long)valuables.quantity_ammo, u.ualign.type == A_CHAOTIC ? "infernal" : u.ualign.type == A_LAWFUL ? "celestial" : "primordial");
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld non-ammo item%s of %s quality in your %s", (long long)valuables2.quantity_nonammo, plur(valuables2.quantity_nonammo), u.ualign.type == A_CHAOTIC ? "infernal" : u.ualign.type == A_LAWFUL ? "celestial" : "primordial", chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "%lld ammo of %s quality in your %s", (long long)valuables2.quantity_ammo, u.ualign.type == A_CHAOTIC ? "infernal" : u.ualign.type == A_LAWFUL ? "celestial" : "primordial", chest_name);
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_HEALER) || Role_if(PM_PRIEST) || Role_if(PM_WIZARD))
    {
        int64_t newspells = 0L;
        int64_t score_gained = 0L;
        int i;
        for (i = 0; i < MAXSPELL && spl_book[i].sp_id != NO_SPELL; i++)
        {
            if (!P_RESTRICTED(objects[spl_book[i].sp_id].oc_skill) && !objects[spl_book[i].sp_id].oc_pre_discovered)
            {
                newspells++;
                score_gained += (Role_if(PM_HEALER) ? HEALER_PER_SPELL_LEVEL_SCORE : Role_if(PM_PRIEST) ? PRIEST_PER_SPELL_LEVEL_SCORE : WIZARD_PER_SPELL_LEVEL_SCORE) * (int64_t)(spl_book[i].sp_lev + 2);
            }
        }
        int64_t score_percentage = ((score_gained + (int64_t)is_uachieve_role_achievement() * (Role_if(PM_HEALER) ? HEALER_ROLE_ACHIEVEMENT_SCORE : Role_if(PM_PRIEST) ? PRIEST_ROLE_ACHIEVEMENT_SCORE : WIZARD_ROLE_ACHIEVEMENT_SCORE)) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = min(100, score_percentage);
        Sprintf(goalbuf, "learnt %lld new spell%s in unrestricted schools", (long long)newspells, plur(newspells));
        you_have(goalbuf, "");
        Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
    }
    else if (Role_if(PM_MONK))
    {
        int64_t score_upon_ascension = get_conduct_score_upon_ascension() * MONK_EXTRA_CONDUCT_SCORE_MULTIPLIER;
        int64_t score_percentage = ((0L + (int64_t)is_uachieve_role_achievement() * MONK_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        int64_t score_percentage_upon_ascension = ((score_upon_ascension + (int64_t)is_uachieve_role_achievement() * MONK_ROLE_ACHIEVEMENT_SCORE) * 100) / MAXIMUM_ROLE_SCORE;
        score_percentage = max(0, min(100, score_percentage));
        score_percentage_upon_ascension = max(0, min(100, score_percentage_upon_ascension));
        if(is_uachieve_ascended())
            Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage_upon_ascension);
        else
            Sprintf(goalbuf, "gained %lld%% of your maximum role score", (long long)score_percentage);
        you_have(goalbuf, "");
        if (!is_uachieve_ascended())
        {
            Sprintf(goalbuf, "%lld%% of your maximum role score upon ascension with current conducts intact", (long long)score_percentage_upon_ascension);
            enl_msg(You_, "will gain ", "would have gained ", goalbuf, "");
        }
    }

    /* Pop up the window and wait for a key */
    display_nhwindow(en_win, TRUE);
    destroy_nhwindow(en_win);
    en_win = WIN_ERR;
}

/* ordered by command name */
/* The M(n) keys below are sent by on-screen buttons. The Key Bindings screen gives a command that has lost
   all its keys a free byte among M(31), M(16) and Alt with space or punctuation (GHInternalKeys.cs), and
   moves it when a default key takes that byte. No command can have M(17) to M(25), M(28) or M(30): rhack()
   tries movement before this table, and unctrl() turns them into '1' to '9', which run with number_pad,
   and into '<' and '>'. */
struct ext_func_tab extcmdlist[] = {
    { '#', "#", "perform an extended command", doextcmd, IFBURIED | GENERALCMD },
    { M('?'), "?", "list all extended commands", doextlist, IFBURIED | GENERALCMD },
    { 'A', "ability", "view and use skills and abilities", doability, IFBURIED | AUTOCOMPLETE },
    { M('a'), "adjust", "adjust inventory letters", doorganize, IFBURIED | AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_GENERAL | ALLOW_RETURN_TO_INVENTORY, ATR_NONE, NO_COLOR, 0, 0, "adjust inventory letter", "adjust inventory letter" },
    { M('A'), "annotate", "name current level", donamelevel, IFBURIED | AUTOCOMPLETE },
    { 'a', "apply", "apply (use) a tool (pick-axe, key, lamp...)", doapply, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, 0, "use or apply" },
    { M(2), "attributes", "show your attributes", doattributes, IFBURIED | AUTOCOMPLETE },
    { '@', "autopickup", "toggle the pickup option on/off", dotogglepickup, IFBURIED },
    { M(15), "autostash", "auto-stash specific item types", doautostash, AUTOCOMPLETE },
#if defined (USE_TILES) && !defined(GNH_MOBILE)
    { M('b'), "bars", "toggle tile hit point bars on/off", dotogglehpbars, IFBURIED | AUTOCOMPLETE },
#endif
    { C('b'), "break", "break something", dobreak, AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0, 0, "break" },
#if defined (USE_TILES) && !defined(GNH_MOBILE)
    { M('Y'), "bufftimers", "toggle tile buff timers on/off", dotogglebufftimers, IFBURIED | AUTOCOMPLETE },
#endif
    { C('c'), "call", "call (name) something", docallcmd, IFBURIED | AUTOCOMPLETE, ATR_NONE, NO_COLOR, 0, getobj_callable, "call" },
    { 'Z', "cast", "cast a spell", docast, AUTOCOMPLETE | IFBURIED | INSPELLMENU },
    { M(26), "castquick", "cast the quick spell", docastquick, AUTOCOMPLETE | IFBURIED | INSPELLMENU },
    { 'C', "chat", "talk to or interact with someone", dotalk, IFBURIED | AUTOCOMPLETE },
    { M(10), "chatsteed", "talk to steed", dotalksteed, IFBURIED },
    { M(11), "chatnearby", "talk to someone nearby", dotalknearby, IFBURIED },
    { M(13), "chronicle", "show journal of major events", do_gamelog, IFBURIED | AUTOCOMPLETE | GENERALCMD },
    { 'c', "close", "close a door", doclose },
    { M('c'), "commands", "list of additional actions", docommandmenu, IFBURIED | GENERALCMD | AUTOCOMPLETE },
    { M(3) /*M('c')*/, "conduct", "list voluntary challenges you have maintained", doconduct, IFBURIED | AUTOCOMPLETE },
#if defined(DEBUG)
    { '\0', "crashtest", "crash the game to test crash reporting", wiz_crashtest, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#endif
    { '\0', "decorations", "toggle display of decorations on and off", dotoggledecorations, IFBURIED | AUTOCOMPLETE },
    { M(6), "deletesavedgame", "delete saved game if it exists", dodeletesavedgame, IFBURIED | CASUALMODECMD | AUTOCOMPLETE },
    { C('g'), "dig", "dig the ground", dodig, INCMDMENU },
    { M('d'), "dip", "dip an object into something", dodip, AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0, getobj_allowall, "dip" },
    { '>', "down", "go down a staircase", dodown },
    { 'd', "drop", "drop an item", dodrop, SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0, getobj_drop_types, "drop"},
    { '%', "dropmany", "drop many items", dodropmany },
    { 'D', "droptype", "drop specific item types", doddrop },
    { 'e', "eat", "eat something", doeat, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_allobj, "eat" },
    { M('Z'), "effects", "pause, resume, or end spell effects", doeffects, IFBURIED | AUTOCOMPLETE | INSPELLMENU },
    { M(')'), "engage", "attack in a direction, or chat with a peaceful creature seen there", doengage, AUTOCOMPLETE },
    { 'E', "engrave", "engrave writing on the floor", doengrave, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_styluses, "write with" },
    { M('E'), "engravequick", "engrave the preset writing on the floor", doengravequick },
    { '\0', "enhance", "advance or check weapon and spell skills", enhance_weapon_skill, IFBURIED | AUTOCOMPLETE },
    { M('x'), "examine", "describe an item", 
        doitemdescriptions, IFBURIED | AUTOCOMPLETE | SINGLE_OBJ_CMD_INFO | ALLOW_RETURN_TO_INVENTORY | ALLOW_RETURN_TO_CMD_MENU | CMD_MENU_AUTO_CLICK_OK, ATR_NONE, NO_COLOR, 0,
        getobj_allobj, "examine" },
    { '\0', "exploremode", "enter explore (discovery) mode", enter_explore_mode, IFBURIED },
    { M('('), "face", "turn to face a direction without moving", doface, IFBURIED | AUTOCOMPLETE },
    { 'f', "fire", "fire ammunition from quiver", dofire, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_allowall, "fire" },
    { M('f'), "force", "force a lock", doforce, AUTOCOMPLETE | INCMDMENU },
    { M('g'), "genocided", "list genocided monsters", dogenocidedmonsters, IFBURIED },
    { '\'', "glance", "show what type of thing a map symbol corresponds to", doquickwhatis, IFBURIED | GENERALCMD },
#if defined (USE_TILES) && !defined(GNH_MOBILE)
    { M('_'), "grid", "toggle tile grid on/off", dotogglegrid, IFBURIED | AUTOCOMPLETE },
#endif
    { M('h'), "handedness", "toggle swap weapon handedness", doswaphandedness, IFBURIED | AUTOCOMPLETE | INCMDMENU },
    { '?', "help", "give a help message", dohelp, IFBURIED | GENERALCMD },
    { '\0', "herecmdmenu", "show menu of commands you can do here", doherecmdmenu, IFBURIED },
    { 'i', "inventory", "show your inventory", ddoinv, IFBURIED },
    { 'I', "inventtype", "inventory specific item types", dotypeinv, IFBURIED },
    { M('i'), "invoke", "invoke an object's special powers", 
        doinvoke, IFBURIED | AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_invoke_types, "invoke" },
    { 'B', "itemsin", "put items into a container", doputitemsin, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, 0, "put items in", "put items in" },
    { 'b', "itemsout", "take items out of a container", dotakeitemsout, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, 0, "take items out of", "take items out" },
    { M('j'), "jump", "jump to another location", dojump, AUTOCOMPLETE | INCMDMENU },
    { C('d'), "kick", "kick something", dokick, AUTOCOMPLETE | INCMDMENU },
    { M('k'), "killed", "list killed monsters", dokilledmonsters, IFBURIED },
    { '\\', "known", "show what object types have been discovered", dodiscovered, IFBURIED | GENERALCMD },
    { '`', "knownclass", "show discovered types for one class of objects", doclassdisco, IFBURIED | GENERALCMD },
    { M('<'), "lastpickeditem", "use the last picked item", dolastpickeditem, IFBURIED },
    { M(0), "levelchange", "change experience level", wiz_level_change, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { C('l'), "light", "light or snuff out something around you", dolight, AUTOCOMPLETE | INCMDMENU },
    { ':', "look", "look at what is here", dolook, IFBURIED },
    { 'L', "lookat", "show what type of thing a symbol corresponds to", dowhatis, IFBURIED | GENERALCMD },
    { M('l'), "loot", "loot a box on the floor", doloot, AUTOCOMPLETE },
    { 'Y', "lootin", "put items into a container on the floor", dolootin},
    { 'y', "lootout", "take items out of a container on the floor", dolootout },
    { '\0', "managespell", "manage spells", dospellmanage, AUTOCOMPLETE | IFBURIED | INSPELLMENU },
    { M(8), "favorite", "mark an item as favorite",
        dofavorite, SINGLE_OBJ_CMD_GENERAL | ALLOW_RETURN_TO_INVENTORY, ATR_NONE, NO_COLOR, 0,
        getobj_favorites, "mark as favorite", "mark as favorite" },
    { M(9), "unfavorite", "unmark an item as favorite",
        dounfavorite, SINGLE_OBJ_CMD_GENERAL | ALLOW_RETURN_TO_INVENTORY, ATR_NONE, NO_COLOR, 0,
        getobj_favorites, "unmark as favorite", "unmark as favorite" },
#ifdef DEBUG_MIGRATING_MONS
    { '\0', "migratemons", "migrate N random monsters", wiz_migrate_mons, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#endif
    { 'X', "mix", "prepare a spell from material components", domix, AUTOCOMPLETE | INSPELLMENU },
    { M('M'), "monster", "use monster ability or skill", domonsterability, IFBURIED | AUTOCOMPLETE },
    { 'N', "name", "name a monster or an object", docallcmd, IFBURIED | AUTOCOMPLETE },
    { '\0', "namespecificitem", "name a specific object",
            doname_specific_object, IFBURIED | AUTOCOMPLETE | SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0,
            getobj_callable, "name", "name this specific object" },
    { '\0', "nameitemtype", "name a type of object",
            doname_type_of_object, IFBURIED | AUTOCOMPLETE | SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0,
            getobj_callable, "name the type for", "name the type of this object" },
    { M('o'), "offer", "offer a sacrifice to the gods",
            dosacrifice, AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
            getobj_offerfodder, "sacrifice" },
    { 'o', "open", "open a door", doopen },
    { 'O', "options", "show option settings, possibly change them", doset, IFBURIED | GENERALCMD },
    { C('o'), "overview", "show a summary of the explored dungeon", dooverview, IFBURIED | AUTOCOMPLETE },
#if defined(DEBUG)
    { '\0', "panic", "test panic routine (fatal to game)", wiz_panic, IFBURIED },
#endif
    { 'p', "pay", "pay your shopping bill", dopay },
    { M('X'), "pickaxequick", "apply a pick-axe or another cutting tool", dopickaxe, AUTOCOMPLETE },
    { ';', "pickstash", "pick up things at the current location and stash them into a container", doput2bag },
    { ',', "pickup", "pick up things at the current location", dopickup },
    { M('P'), "pole", "strike with a polearm or lance", dopolearm, AUTOCOMPLETE },
    { M(1), "polyself", "polymorph self", wiz_polyself, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { M('p'), "pray", "pray to the gods for help", dopray, IFBURIED | AUTOCOMPLETE | INCMDMENU },
    { C('p'), "prevmsg", "view recent game messages", doprev_message, IFBURIED | GENERALCMD },
    { M('W'), "prevwep", "wield a previously wielded weapon", dowieldprevwep}, /* For wielding back weapons that were wielded before wielding a pick-axe or a saw */
    { 'P', "puton", "put on an accessory (ring, amulet, etc)", doputon, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_accessories, "put on", "put on" },
    { 'q', "quaff", "quaff (drink) something", dodrink, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_beverages, "drink", "drink" },
    { M('q'), "quit", "exit without saving current game", done2, IFBURIED | AUTOCOMPLETE | GENERALCMD },
    { 'Q', "quiver", "select ammunition for quiver", dowieldquiver, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, 0, "ready" },
    { 'r', "read", "read a scroll or spellbook", doread, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_readable, "read" },
    { C('r'), "redraw", "redraw screen", doredraw, IFBURIED | GENERALCMD },
    { 'R', "remove", "remove an accessory (ring, amulet, etc)", doremring, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_accessories, "remove" },
    { '\0', "reorderspells", "reorder known spells", dovspell, AUTOCOMPLETE | IFBURIED | INSPELLMENU },
    { M('R'), "ride", "mount or dismount a saddled steed", doride, AUTOCOMPLETE },
    { M(12), "ridenearby", "mount or dismount a saddled steed nearby", doridenearby, 0 },
    { M('r'), "rub", "rub a lamp or a stone", dorub, AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_cuddly, "rub" },
    { M('s'), "save", "save the game and exit", dosave, IFBURIED | AUTOCOMPLETE | GENERALCMD },
    { 's', "search", "search for traps and secret doors", dosearch, IFBURIED, ATR_NONE, CLR_MSG_ATTENTION, "searching" },
    { '*', "seeall", "show all equipment in use", doprinuse, IFBURIED },
    { AMULET_SYM, "seeamulet", "show the amulet currently worn", dopramulet, IFBURIED },
    { ARMOR_SYM, "seearmor", "show the armor currently worn", doprarm, IFBURIED },
    { GOLD_SYM, "seegold", "count your gold", doprgold, IFBURIED },
    { '\0', "seenv", "show seen vectors", wiz_show_seenv, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { RING_SYM, "seerings", "show the ring(s) currently worn", doprring, IFBURIED },
    { SPBOOK_SYM, "spellmenu", "spell main menu", dospellmainmenu, AUTOCOMPLETE | IFBURIED | INCMDMENU },
    { TOOL_SYM, "seetools", "show the tools currently in use", doprtool, IFBURIED },
    { '^', "seetrap", "show the type of adjacent trap", doidtrap, IFBURIED },
    { WEAPON_SYM, "seeweapon", "show the weapon currently wielded", doprwep, IFBURIED },
    { ILLOBJ_SYM, "seeworn", "show the currently worn items", doseeworn, IFBURIED },
    { '\0', "setquickbag", "set as quick bag",
        dosetquickbag, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_quick_bags, "set as quick bag", "set as quick bag" },
    { '\0', "setquickengrave", "set as quick engrave item",
        dosetquickengraveitem, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC | SPECIAL_SHOW_CONDITIONS, ATR_NONE, NO_COLOR, 0,
        getobj_styluses, "set as quick engrave item", "set as quick engrave item" },
    { '\0', "setquickpickaxe", "set as quick pick-axe",
        dosetquickpickaxeitem, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC | SPECIAL_SHOW_CONDITIONS, ATR_NONE, NO_COLOR, 0,
        getobj_quick_pickaxes, "set as quick pick-axe", "set as quick pick-axe" },
    { M(4), "setquickspell", "set quick spell", dosetquickspell, IFBURIED | AUTOCOMPLETE | INSPELLMENU },
    { '\0', "setquickwand", "set quick wand",
        dosetquickwand, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_zap_syms, "set as quick wand", "set as quick wand" },
    { '!', "shell", "do a shell escape", dosh_core, IFBURIED | GENERALCMD
#ifndef SHELL
                       | CMD_NOT_AVAILABLE
#endif /* SHELL */
    },
    { C('s'), "sit", "sit down", dosit, AUTOCOMPLETE | INCMDMENU },
    { 'S', "skill", "view and advance skills", doskill, IFBURIED | AUTOCOMPLETE },
#if defined (DUMPLOG) || defined (DUMPHTML)
    { M(29), "snapshot", "save a snapshot log", dosnapshot, IFBURIED
#if defined (ALLOW_SNAPSHOT)
        | AUTOCOMPLETE
#endif
    },
#endif
    { '\0', "sortspells", "sort known spells", dosortspell, AUTOCOMPLETE | IFBURIED | INSPELLMENU },
    { M(7), "stash", "stash an item into a container",
        dostash, SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0,
        getobj_stash_objs, "stash", "stash into a container" },
    { M(14), "stashfloor", "stash an item into a container on the floor", 
        dostashfloor, SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0,
        getobj_stash_objs, "stash into a container on the floor", "stash into a container on the floor" },
    { '\0', "stats", "show memory statistics", wiz_show_stats, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { C('z'), "suspend", "suspend the game", dosuspend_core, IFBURIED | GENERALCMD
#ifndef SUSPEND
                            | CMD_NOT_AVAILABLE
#endif /* SUSPEND */
    },
    { 'x', "swap", "swap wielded and secondary weapons", doswapweapon_right_or_both, INCMDMENU },
    { 'T', "takeoff", "take off one piece of armor", dotakeoff, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_clothes, "take off", "take off" },
    { M('t')/*'A'*/, "takeoffall", "remove all armor", doddoremarm },
#if defined (USE_TILES) && !defined(GNH_MOBILE)
    { M(';'), "targeting", "toggle tile targeting graphics on/off", dotogglemonstertargeting, IFBURIED | AUTOCOMPLETE },
#endif
    { C('t'), "teleport", "teleport around the level", dotelecmd, IFBURIED },
    { '\0', "terrain", "show map without obstructions", doterrain, IFBURIED | AUTOCOMPLETE },
    { '\0', "therecmdmenu",
            "menu of commands you can do from here to adjacent spot",
            dotherecmdmenu },
    { 't', "throw", "throw something", dothrow, SINGLE_OBJ_CMD_GENERAL, ATR_NONE, NO_COLOR, 0, getobj_toss_objs, "throw" },
    { '\0', "timeout", "look at timeout queue and hero's timed intrinsics", wiz_timeout_queue, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { M('T'), "tip", "empty a container", dotip, AUTOCOMPLETE | INCMDMENU | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_tippables, "tip" },
    { '_', "travel", "travel to a specific location on the map", dotravel },
 //   { M('t'), "turn", "turn undead away", doturn, IFBURIED | AUTOCOMPLETE }, //Replaced by holy symbol
    { C('x'), "twoweapon", "toggle two-weapon combat", dotwoweapon, AUTOCOMPLETE | INCMDMENU },
#if defined (USE_TILES) && !defined(GNH_MOBILE)
    { M(':'), "umark", "toggle tile player mark graphics on/off", dotoggleumark, IFBURIED | AUTOCOMPLETE },
#endif
    { '\0', "unsetquickbag", "unset as quick bag",
        dounsetquickbag, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_quick_bags, "unset as quick bag", "unset as quick bag" },
    { '\0', "unsetquickengrave", "unset as quick engrave item",
        dounsetquickengraveitem, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_styluses, "unset as quick engrave item", "unset as quick engrave item" },
    { '\0', "unsetquickpickaxe", "unset as quick pick-axe",
        dounsetquickpickaxeitem, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_quick_pickaxes, "unset as quick pick-axe", "unset as quick pick-axe" },
    { '\0', "unsetquickwand", "unset quick wand",
        dounsetquickwand, IFBURIED | SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0,
        getobj_zap_syms, "unset as quick wand", "unset as quick wand" },
    { M('u'), "untrap", "untrap something", dountrap, AUTOCOMPLETE },
    { '<', "up", "go up a staircase", doup },
    { '\0', "vanquished", "list vanquished monsters", dovanquished, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { M('v'), "version",
            "list compile time options for this version of GnollHack",
            doextversion, IFBURIED | AUTOCOMPLETE | GENERALCMD },
    { 'v', "versionshort", "show version", doversion, IFBURIED | GENERALCMD },
    { 'V', "history", "show long version and game history", dohistory, IFBURIED | GENERALCMD },
    { M('z'), "viewspell", "view spells", dospellview, IFBURIED | AUTOCOMPLETE | INSPELLMENU },
    { '\0', "vision", "show vision array", wiz_show_vision, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '.', "wait", "rest one move while doing nothing", donull, IFBURIED, ATR_NONE, CLR_MSG_ATTENTION, "waiting" },
    { 'W', "wear", "wear a piece of armor", dowear, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_clothes, "wear" },
    { M('w'), "wearall", "wear many pieces of armor", ddowear, AUTOCOMPLETE },
    { '&', "whatdoes", "tell what a command does", dowhatdoes, IFBURIED },
    { '/', "whatis", "show what type of thing a symbol corresponds to", dowhatis, IFBURIED | GENERALCMD },
    { 'w', "wield", "wield (put in use) a weapon", dowield, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_wield_objs, "wield" },
    { M('e'), "wipe", "wipe off your face", dowipe, AUTOCOMPLETE | INCMDMENU },
    { M(5), "unwield", "unwield a weapon", dounwield, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_unwield_objs, "unwield"},
    { C('y'), "yell", "yell for your companions", doyell, IFBURIED | AUTOCOMPLETE | INCMDMENU },
    { '}', "you", "describe your character", docharacterstatistics, IFBURIED | AUTOCOMPLETE },
    { 'z', "zap", "zap a wand", dozap, SINGLE_OBJ_CMD_SPECIFIC, ATR_NONE, NO_COLOR, 0, getobj_zap_syms, "zap" },
    { M(27), "zapquick", "zap the quick wand", dozapquick, 0, ATR_NONE, NO_COLOR, 0, getobj_zap_syms, "zap" },
#if defined (USE_TILES)
    { M('.'), "zoomnormal", "revert to normal zoom level", dozoomnormal, IFBURIED | AUTOCOMPLETE },
    { M('+'), "zoomin", "zoom map out", dozoomin, IFBURIED | AUTOCOMPLETE },
    { M('-'), "zoomout", "zoom map in", dozoomout, IFBURIED | AUTOCOMPLETE },
    { M(','), "zoommini", "zoom map to fit to screen", dozoommini, IFBURIED | AUTOCOMPLETE },
    { M('/'), "zoomhalf", "zoom map out to 50% of normal", dozoomhalf, IFBURIED | AUTOCOMPLETE },
#endif //USE_TILES
#ifdef GNH_MOBILE
    { '{', "viewpet", "view currently active pet", doviewpet, IFBURIED },
#endif

#ifdef DEBUG
    { '\0', "wizbury", "bury objs under and around you",
            wiz_debug_cmd_bury, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizdebug", "choose and execute a debug command",
            wiz_debug, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizdeleteitem", "delete an item from inventory",
            wiz_deleteitem, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#endif
    { C('e'), "wizdetect", "reveal hidden things within a small radius",
            wiz_detect, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { M('m'), "wizgenesis", "create a monster",
            wiz_genesis, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { C('i'), "wizidentify", "identify all items in inventory",
            wiz_identify, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizintrinsic", "set an intrinsic",
            wiz_intrinsic, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { C('v'), "wizlevelport", "teleport to another level",
            wiz_level_tele, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizlightsources", "show mobile light sources",
            wiz_light_sources, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#if defined (DUMPLOG) || defined (DUMPHTML)
    { '\0', "wizdumplog", "write the dumplog", wiz_dumplog, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#endif
    { '\0', "wizmakemap", "recreate the current level",
            wiz_makemap, IFBURIED | WIZMODECMD },
    { C('f'), "wizmap", "map the level",
            wiz_map, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#if !defined(GNH_MOBILE) && defined(DEBUG)
    { '\0', "wizsavemon", "save monsters into a csv file",
            wiz_save_monsters, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsaveenc", "save encounters into a csv file",
            wiz_save_encounters, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsavetiledata", "save tile data into a csv file",
            wiz_save_tiledata, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizcounttiles", "count the number of tiles",
            wiz_count_tiles, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsaveglyph2tiles", "save glyph2tile into a csv file",
            wiz_save_glyph2tiles, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsavequesttexts", "save quest texts into a txt file",
            wiz_save_quest_texts, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsavespells", "save spells into .md files",
            wiz_save_spells, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsavemonsters", "save monsters into .md files",
            wiz_save_monsters_md, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsaveitems", "save items into .md files",
            wiz_save_items_md, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
#endif
    { '\0', "wizcrown", "make the god crown you",
            wiz_crown, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizfiles", "browse through files in current directory",
            wiz_files, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizrumorcheck", "verify rumor boundaries",
            wiz_rumor_check, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizsmell", "smell monster",
            wiz_smell, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wizwhere", "show locations of special levels",
            wiz_where, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { C('w'), "wizwish", "wish for something",
            wiz_wish, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', "wmode", "show wall modes",
            wiz_show_wmodes, IFBURIED | AUTOCOMPLETE | WIZMODECMD },
    { '\0', (char *) 0, (char *) 0, donull, 0, ATR_NONE, NO_COLOR, (char *) 0 } /* sentinel */
};

int extcmdlist_length = SIZE(extcmdlist) - 1;

const char *
key2extcmddesc(uchar key)
{
    if (Cmd.commands[key] && Cmd.commands[key]->ef_txt)
        return Cmd.commands[key]->ef_desc;
    return (char *) 0;
}

uchar
cmd_from_txt(const char *command)
{
    if (!command)
        return '\0';

    int i;
    for (i = 0; i < 256; ++i)
        if (Cmd.commands[i] && Cmd.commands[i]->ef_txt && !strcmp(Cmd.commands[i]->ef_txt, command))
            return (uchar)i;

    return '\0';
}

int
ext_cmd_from_txt(const char *ext_command)
{
    if (!ext_command)
        return -1;

    int i;
    for (i = 0; extcmdlist[i].ef_txt != 0; i++)
        if (!strcmp(extcmdlist[i].ef_txt, ext_command))
            return i;

    return -1;
}


boolean
bind_key(uchar key, const char *command)
{
    if (!command)
        return FALSE;

    struct ext_func_tab *extcmd;

    /* special case: "nothing" is reserved for unbinding */
    if (!strcmp(command, "nothing")) {
        Cmd.commands[key] = (struct ext_func_tab *) 0;
        return TRUE;
    }

    for (extcmd = extcmdlist; extcmd->ef_txt; extcmd++) {
        if (strcmp(command, extcmd->ef_txt))
            continue;
        Cmd.commands[key] = extcmd;
#if 0 /* silently accept key binding for unavailable command (!SHELL,&c) */
        if ((extcmd->flags & CMD_NOT_AVAILABLE) != 0) {
            char buf[BUFSZ];

            Sprintf(buf, cmdnotavail, extcmd->ef_txt);
            config_error_add("%s", buf);
        }
#endif
        return TRUE;
    }

    return FALSE;
}

/* default keys bound by commands_init() in addition to each extcmdlist entry's own key, applied in this order */
static const struct default_key_binding {
    char key;
    const char *name;
} default_extra_bindings[] = {
    //{ C('l'), "redraw" }, /* if number_pad is set */
    /*       'b', 'B' : go sw */
    /*       'F' : fight (one time) */
    /*       'g', 'G' : multiple go */
    /*       'h', 'H' : go west */
    { 'h',    "help" }, /* if number_pad is set */
    { 'j',    "jump" }, /* if number_pad is on */
    /*       'j', 'J', 'k', 'K', 'l', 'L', 'm', 'M', 'n', 'N' move commands */
    { 'k',    "kick" }, /* if number_pad is on */
    { 'l',    "loot" }, /* if number_pad is on */
    { C('n'), "annotate" }, /* if number_pad is on */
    { M('N'), "name" },
    { 'u',    "untrap" }, /* if number_pad is on */
    { M('y'), "yell" }, /* if number_pad is on */

//#ifdef USE_TILES
//    { C('0'), "zoommini" },
//    { C('1'), "zoomnormal" },
//    { C('.'), "zoomnormal" },
//    { C('+'), "zoomin" },
//    { C('-'), "zoomout" },
//#endif

    /* alt keys: */
    { M('O'), "overview" },
    { M('1'), "handedness" },
    { M('2'), "twoweapon" },
#ifdef USE_TILES
    { M('3'), "bars" },
    { M('4'), "targeting" },
    { M('*'), "targeting" },
#endif
    /* M('A') is annotate */
    { M('B'), "break" }, /* backup for C('b') */
    { M('C'), "lootin" }, /* backup for 'Y' */
    { M('D'), "lootout" }, /* backup for 'y' */
    /* M('E') is engrave quick */
    { M('F'), "itemsin" }, /* backup for 'B' */
    { M('G'), "itemsout" }, /* backup for 'b' */
    { M('I'), "light" }, /* backup for C('l') */
    /* M('M') is monster ability */
    /* M('N') is name */
    /* M('O') is overview */
    /* M('P') is apply a polearm */
    /* M('R') is ride nearby */
    /* M('T') is tip */
    /* M('W') is previous weapon */
    /* M('X') is apply a pickaxe */
    /* M('Y') is toggle buff timers */
    /* M('Z') is effects */
    /* M('<') is last item */
};

/* initialize all keyboard commands */
void
commands_init(void)
{
    struct ext_func_tab *extcmd;
    int i;

    for (extcmd = extcmdlist; extcmd->ef_txt; extcmd++)
        if (extcmd->key)
            Cmd.commands[extcmd->key] = extcmd;

    for (i = 0; i < SIZE(default_extra_bindings); i++)
    {
        (void) bind_key((uchar) default_extra_bindings[i].key, default_extra_bindings[i].name);
    }

    update_bindings_list();
}

/*
 * Parameters:
 *   keys_used: boolean keys_used[256]
 */
int
dokeylist_putcmds(winid datawin, boolean docount, int cmdflags, int exflags, boolean *keys_used)
{
    int i;
    char buf[BUFSZ];
    char buf2[BUFSZ];
    int count = 0;

    for (i = 0; i < 256; i++) {
        const struct ext_func_tab *extcmd;
        uchar key = (uchar) i;

        if (keys_used[i])
            continue;
        if (key == ' ' && !flags.rest_on_space)
            continue;
        if ((extcmd = Cmd.commands[i]) != (struct ext_func_tab *) 0) {
            if ((cmdflags && !(extcmd->flags & cmdflags))
                || (exflags && (extcmd->flags & exflags)))
                continue;
            if (docount) {
                count++;
                continue;
            }
            Sprintf(buf, "%-8s %-12s %s", key2txt(key, buf2),
                    extcmd->ef_txt,
                    extcmd->ef_desc);
            putstr(datawin, 0, buf);
            keys_used[i] = TRUE;
        }
    }
    return count;
}

/* list all keys and their bindings, like dat/hh but dynamic */
void
dokeylist(void)
{
    char buf[BUFSZ], buf2[BUFSZ];
    uchar key;
    boolean keys_used[256] = {0};
    winid datawin;
    int i;
    static const char
        run_desc[] = "Prefix: run until something very interesting is seen",
        forcefight_desc[] =
                     "Prefix: force fight even if you don't see a monster";
    static const struct {
        int nhkf;
        const char *desc;
        boolean numpad;
    } misc_keys[] = {
        { NHKF_ESC, "escape from the current query/action", FALSE },
        { NHKF_RUSH,
          "Prefix: rush until something interesting is seen", FALSE },
        { NHKF_RUN, run_desc, FALSE },
        { NHKF_RUN2, run_desc, TRUE },
        { NHKF_FIGHT, forcefight_desc, FALSE },
        { NHKF_FIGHT2, forcefight_desc, TRUE } ,
        { NHKF_NOPICKUP,
          "Prefix: move without picking up objects/fighting", FALSE },
        { NHKF_RUN_NOPICKUP,
          "Prefix: run without picking up objects/fighting", FALSE },
        { NHKF_DOINV, "view inventory", TRUE },
        { NHKF_DOSEEWORN, "view worn items", TRUE },
        { NHKF_REQMENU, "Prefix: request a menu", FALSE },
#ifdef REDO
        { NHKF_DOAGAIN , "re-do: perform the previous command again", FALSE },
        { NHKF_DOAGAIN2 , "alternate re-do: perform the previous command again", FALSE },
#endif
        { 0, (const char *) 0, FALSE }
    };

    datawin = create_nhwindow(NHW_TEXT);
    putstr(datawin, 0, "");
    putstr(datawin, 0, "            Full Current Key Bindings List");

    /* directional keys */
    putstr(datawin, 0, "");
    putstr(datawin, 0, "Directional keys:");
    show_direction_keys(datawin, '.', FALSE); /* '.'==self in direction grid */

    keys_used[(uchar) Cmd.move_NW] = keys_used[(uchar) Cmd.move_N]
        = keys_used[(uchar) Cmd.move_NE] = keys_used[(uchar) Cmd.move_W]
        = keys_used[(uchar) Cmd.move_E] = keys_used[(uchar) Cmd.move_SW]
        = keys_used[(uchar) Cmd.move_S] = keys_used[(uchar) Cmd.move_SE]
        = TRUE;

    if (!iflags.num_pad) {
        keys_used[(uchar) highc(Cmd.move_NW)]
            = keys_used[(uchar) highc(Cmd.move_N)]
            = keys_used[(uchar) highc(Cmd.move_NE)]
            = keys_used[(uchar) highc(Cmd.move_W)]
            = keys_used[(uchar) highc(Cmd.move_E)]
            = keys_used[(uchar) highc(Cmd.move_SW)]
            = keys_used[(uchar) highc(Cmd.move_S)]
            = keys_used[(uchar) highc(Cmd.move_SE)] = TRUE;
        keys_used[(uchar) C(Cmd.move_NW)]
            = keys_used[(uchar) C(Cmd.move_N)]
            = keys_used[(uchar) C(Cmd.move_NE)]
            = keys_used[(uchar) C(Cmd.move_W)]
            = keys_used[(uchar) C(Cmd.move_E)]
            = keys_used[(uchar) C(Cmd.move_SW)]
            = keys_used[(uchar) C(Cmd.move_S)]
            = keys_used[(uchar) C(Cmd.move_SE)] = TRUE;
        putstr(datawin, 0, "");
        putstr(datawin, 0,
          "Shift-<direction> will move in specified direction until you hit");
        putstr(datawin, 0, "        a wall or run into something.");
        putstr(datawin, 0,
          "Ctrl-<direction> will run in specified direction until something");
        putstr(datawin, 0, "        very interesting is seen.");
    }

    putstr(datawin, 0, "");
    putstr(datawin, 0, "Miscellaneous keys:");
    for (i = 0; misc_keys[i].desc; i++) {
        key = Cmd.spkeys[misc_keys[i].nhkf];
        if (key && ((misc_keys[i].numpad && iflags.num_pad)
                    || !misc_keys[i].numpad)) {
            keys_used[(uchar) key] = TRUE;
            Sprintf(buf, "%-8s %s", key2txt(key, buf2), misc_keys[i].desc);
            putstr(datawin, 0, buf);
        }
    }
#ifndef NO_SIGNAL
    putstr(datawin, 0, "^c       break out of GnollHack (SIGINT)");
    keys_used[(uchar) C('c')] = TRUE;
#endif

    putstr(datawin, 0, "");
    show_menu_controls(datawin, TRUE);

    if (dokeylist_putcmds(datawin, TRUE, GENERALCMD, WIZMODECMD, keys_used)) {
        putstr(datawin, 0, "");
        putstr(datawin, 0, "General commands:");
        (void) dokeylist_putcmds(datawin, FALSE, GENERALCMD, WIZMODECMD | CASUALMODECMD,
                                 keys_used);
    }

    if (dokeylist_putcmds(datawin, TRUE, 0, WIZMODECMD, keys_used)) {
        putstr(datawin, 0, "");
        putstr(datawin, 0, "Game commands:");
        (void) dokeylist_putcmds(datawin, FALSE, 0, WIZMODECMD | CASUALMODECMD, keys_used);
    }

    if (wizard
        && dokeylist_putcmds(datawin, TRUE, WIZMODECMD, 0, keys_used)) {
        putstr(datawin, 0, "");
        putstr(datawin, 0, "Wizard-mode commands:");
        (void) dokeylist_putcmds(datawin, FALSE, WIZMODECMD, 0, keys_used);
    }

    if ((wizard || discover || CasualMode)
        && dokeylist_putcmds(datawin, TRUE, CASUALMODECMD, 0, keys_used)) {
        putstr(datawin, 0, "");
        putstr(datawin, 0, "Casual-mode commands:");
        (void)dokeylist_putcmds(datawin, FALSE, CASUALMODECMD, 0, keys_used);
    }

    display_nhwindow(datawin, FALSE);
    destroy_nhwindow(datawin);
}

char
cmd_from_func(int (*fn)(void))
{
    int i;

    for (i = 0; i < 256; ++i)
        if (Cmd.commands[i] && Cmd.commands[i]->ef_funct == fn)
            return (char) i;
    return '\0';
}

char
cmd_unctrl(char c)
{
    // C(c) (0x40 & (c) ? 0x1f & (c) : (0x80 | (0x1f & (c))))
    if (c > 0 && c < 32) /* 1-26 are letters, map them back to small letters */
        return c + 96;

    int i = (int)c;
    if (i <= -97) /*  char is signed char: 32-63 have been mapped to -128 - -97 */
        return (char)(c + 160);
    else if (i > 127 && i < 160) /* char is unsigned char: 32-63 have been mapped to 128-159  */
        return (char)(i - 96);

    return c;
}

char
nondir_cmd_from_func(int (*fn)(void))
{
    int i;

    for (i = 0; i < 256; ++i)
        if (Cmd.commands[i] && Cmd.commands[i]->ef_funct == fn && !index(Cmd.dirchars, lowc(cmd_unctrl((char)i))))
            return (char)i;
    return '\0';
}


/*
 * wizard mode sanity_check code
 */

static const char template[] = "%-27s  %4ld  %6zu";
static const char stats_hdr[] = "                             count  bytes";
static const char stats_sep[] = "---------------------------  ----- -------";

static size_t
size_obj(struct obj *otmp)
{
    size_t sz = sizeof (struct obj);

    if (otmp->oextra) {
        sz += sizeof (struct oextra);
        if (ONAME(otmp))
            sz += strlen(ONAME(otmp)) + 1;
        if (UONAME(otmp))
            sz += strlen(UONAME(otmp)) + 1;
        if (OMONST(otmp))
            sz += size_monst(OMONST(otmp), FALSE);
        if (OMID(otmp))
            sz += sizeof (unsigned);
        if (OLONG(otmp))
            sz += sizeof (int64_t);
        if (OMAILCMD(otmp))
            sz += strlen(OMAILCMD(otmp)) + 1;
    }
    return sz;
}

static void
count_obj(struct obj *chain, int64_t *total_count, size_t *total_size, boolean top, boolean recurse)
{
    int64_t count;
    size_t size;
    struct obj *obj;

    for (count = size = 0, obj = chain; obj; obj = obj->nobj) {
        if (top) {
            count++;
            size += size_obj(obj);
        }
        if (recurse && obj->cobj)
            count_obj(obj->cobj, total_count, total_size, TRUE, TRUE);
    }
    *total_count += count;
    *total_size += size;
}

static void
obj_chain(winid win, const char *src, struct obj *chain, boolean force, int64_t *total_count, size_t *total_size)
{
    char buf[BUFSZ];
    int64_t count = 0L;
    size_t size = 0;

    count_obj(chain, &count, &size, TRUE, FALSE);

    if (count || size || force) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, src, count, size);
        putstr(win, 0, buf);
    }
}

static void
mon_invent_chain(winid win, const char *src, struct monst *chain, int64_t *total_count, size_t *total_size)
{
    char buf[BUFSZ];
    int64_t count = 0;
    size_t size = 0;
    struct monst *mon;

    for (mon = chain; mon; mon = mon->nmon)
        count_obj(mon->minvent, &count, &size, TRUE, FALSE);

    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, src, count, size);
        putstr(win, 0, buf);
    }
}

static void
contained_stats(winid win, const char *src, int64_t *total_count, size_t *total_size)
{
    char buf[BUFSZ];
    int64_t count = 0;
    size_t size = 0;
    struct monst *mon;

    count_obj(invent, &count, &size, FALSE, TRUE);
    count_obj(fobj, &count, &size, FALSE, TRUE);
    count_obj(level.buriedobjlist, &count, &size, FALSE, TRUE);
    count_obj(magic_objs, &count, &size, FALSE, TRUE);
    count_obj(migrating_objs, &count, &size, FALSE, TRUE);
    /* DEADMONSTER check not required in this loop since they have no
     * inventory */
    for (mon = fmon; mon; mon = mon->nmon)
        count_obj(mon->minvent, &count, &size, FALSE, TRUE);
    for (mon = migrating_mons; mon; mon = mon->nmon)
        count_obj(mon->minvent, &count, &size, FALSE, TRUE);

    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, src, count, size);
        putstr(win, 0, buf);
    }
}

static size_t
size_monst(struct monst *mtmp, boolean incl_wsegs)
{
    size_t sz = sizeof (struct monst);

    if (mtmp->wormno && incl_wsegs)
        sz += size_wseg(mtmp);

    if (mtmp->mextra) {
        sz += sizeof (struct mextra);
        if (MNAME(mtmp))
            sz += strlen(MNAME(mtmp)) + 1;
        if (UMNAME(mtmp))
            sz += strlen(UMNAME(mtmp)) + 1;
        if (EGD(mtmp))
            sz += sizeof (struct egd);
        if (EPRI(mtmp))
            sz += sizeof (struct epri);
        if (ESMI(mtmp))
            sz += sizeof(struct esmi);
        if (ENPC(mtmp))
            sz += sizeof(struct enpc);
        if (ESHK(mtmp))
            sz += sizeof (struct eshk);
        if (EMIN(mtmp))
            sz += sizeof (struct emin);
        if (EDOG(mtmp))
            sz += sizeof (struct edog);
        if (MMONST(mtmp))
            sz += size_monst(MMONST(mtmp), FALSE);
        if (MOBJ(mtmp))
            sz += size_obj(MOBJ(mtmp));
        /* mextra->mcorpsenm doesn't point to more memory */
    }
    return sz;
}

static void
mon_chain(winid win, const char *src, struct monst *chain, boolean force, int64_t *total_count, size_t *total_size)
{
    char buf[BUFSZ];
    int64_t count = 0L;
    size_t size = 0;
    struct monst *mon;
    /* mon->wormno means something different for migrating_mons and mydogs */
    boolean incl_wsegs = !strcmpi(src, "fmon");

    for (mon = chain; mon; mon = mon->nmon) {
        count++;
        size += size_monst(mon, incl_wsegs);
    }
    if (count || size || force) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, src, count, size);
        putstr(win, 0, buf);
    }
}

static void
misc_stats(winid win, int64_t *total_count, size_t *total_size)
{
    char buf[BUFSZ], hdrbuf[QBUFSZ];
    int64_t count = 0L;
    size_t size = 0;
    int idx;
    struct trap *tt;
    struct damage *sd; /* shop damage */
    struct kinfo *k; /* delayed killer */
    struct cemetery *bi; /* bones info */

    /* traps and engravings are output unconditionally;
     * others only if nonzero
     */
    for (tt = ftrap; tt; tt = tt->ntrap) {
        ++count;
        size += sizeof *tt;
    }
    *total_count += count;
    *total_size += size;
    Sprintf(hdrbuf, "traps, size %ld", (long) sizeof (struct trap));
    Sprintf(buf, template, hdrbuf, count, size);
    putstr(win, 0, buf);

    count = 0L;
    size = 0;
    engr_stats("engravings, size %ld+text", hdrbuf, &count, &size);
    *total_count += count;
    *total_size += size;
    Sprintf(buf, template, hdrbuf, count, size);
    putstr(win, 0, buf);

    count = 0L;
    size = 0;
    light_stats("light sources, size %ld", hdrbuf, &count, &size);
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    sound_stats("sound sources, size %ld", hdrbuf, &count, &size);
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    timer_stats("timers, size %ld", hdrbuf, &count, &size);
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    for (sd = level.damagelist; sd; sd = sd->next) {
        ++count;
        size += sizeof *sd;
    }
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(hdrbuf, "shop damage, size %ld",
                (long) sizeof (struct damage));
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    region_stats("regions, size %ld+%ld*rect+N", hdrbuf, &count, &size);
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    for (k = killer.next; k; k = k->next) {
        ++count;
        size += sizeof *k;
    }
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(hdrbuf, "delayed killer%s, size %ld",
                plur(count), (long) sizeof (struct kinfo));
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    for (bi = level.bonesinfo; bi; bi = bi->next) {
        ++count;
        size += sizeof *bi;
    }
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Sprintf(hdrbuf, "bones history, size %ld",
                (long) sizeof (struct cemetery));
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }

    count = 0L;
    size = 0;
    for (idx = 0; idx < NUM_OBJECTS; ++idx)
        if (objects[idx].oc_uname) {
            ++count;
            size += strlen(objects[idx].oc_uname) + 1;
        }
    if (count || size) {
        *total_count += count;
        *total_size += size;
        Strcpy(hdrbuf, "object type names, text");
        Sprintf(buf, template, hdrbuf, count, size);
        putstr(win, 0, buf);
    }
}

/*
 * Display memory usage of all monsters and objects on the level.
 */
static int
wiz_show_stats(void)
{
    char buf[BUFSZ];
    winid win;
    int64_t total_obj_count, total_mon_count, total_ovr_count, total_misc_count;
    size_t total_obj_size, total_mon_size, total_ovr_size, total_misc_size;
    
    win = create_nhwindow(NHW_TEXT);
    putstr(win, 0, "Current memory statistics:");

    total_obj_count = total_obj_size = 0L;
    putstr(win, 0, stats_hdr);
    Sprintf(buf, "  Objects, base size %ld", (long) sizeof (struct obj));
    putstr(win, 0, buf);
    obj_chain(win, "invent", invent, TRUE, &total_obj_count, &total_obj_size);
    obj_chain(win, "fobj", fobj, TRUE, &total_obj_count, &total_obj_size);
    obj_chain(win, "buried", level.buriedobjlist, FALSE,
              &total_obj_count, &total_obj_size);
    obj_chain(win, "magic obj", magic_objs, FALSE,
        &total_obj_count, &total_obj_size);
    obj_chain(win, "migrating obj", migrating_objs, FALSE,
              &total_obj_count, &total_obj_size);
    obj_chain(win, "billobjs", billobjs, FALSE,
              &total_obj_count, &total_obj_size);
    obj_chain(win, "memoryobjs", memoryobjs, FALSE,
              &total_obj_count, &total_obj_size);
    mon_invent_chain(win, "minvent", fmon, &total_obj_count, &total_obj_size);
    mon_invent_chain(win, "migrating minvent", migrating_mons,
                     &total_obj_count, &total_obj_size);
    contained_stats(win, "contained", &total_obj_count, &total_obj_size);
    putstr(win, 0, stats_sep);
    Sprintf(buf, template, "  Obj total", total_obj_count, total_obj_size);
    putstr(win, 0, buf);

    total_mon_count = total_mon_size = 0L;
    putstr(win, 0, "");
    Sprintf(buf, "  Monsters, base size %ld", (long) sizeof (struct monst));
    putstr(win, 0, buf);
    mon_chain(win, "fmon", fmon, TRUE, &total_mon_count, &total_mon_size);
    mon_chain(win, "migrating", migrating_mons, FALSE,
              &total_mon_count, &total_mon_size);
    /* 'mydogs' is only valid during level change or end of game disclosure,
       but conceivably we've been called from within debugger at such time */
    if (mydogs) /* monsters accompanying hero */
        mon_chain(win, "mydogs", mydogs, FALSE,
                  &total_mon_count, &total_mon_size);
    putstr(win, 0, stats_sep);
    Sprintf(buf, template, "  Mon total", total_mon_count, total_mon_size);
    putstr(win, 0, buf);

    total_ovr_count = total_ovr_size = 0L;
    putstr(win, 0, "");
    putstr(win, 0, "  Overview");
    overview_stats(win, template, &total_ovr_count, &total_ovr_size);
    putstr(win, 0, stats_sep);
    Sprintf(buf, template, "  Over total", total_ovr_count, total_ovr_size);
    putstr(win, 0, buf);

    total_misc_count = total_misc_size = 0L;
    putstr(win, 0, "");
    putstr(win, 0, "  Miscellaneous");
    misc_stats(win, &total_misc_count, &total_misc_size);
    putstr(win, 0, stats_sep);
    Sprintf(buf, template, "  Misc total", total_misc_count, total_misc_size);
    putstr(win, 0, buf);

    putstr(win, 0, "");
    putstr(win, 0, stats_sep);
    Sprintf(buf, template, "  Grand total",
            (total_obj_count + total_mon_count
             + total_ovr_count + total_misc_count),
            (total_obj_size + total_mon_size
             + total_ovr_size + total_misc_size));
    putstr(win, 0, buf);

#if defined(__BORLANDC__) && !defined(_WIN32)
    show_borlandc_stats(win);
#endif

    display_nhwindow(win, FALSE);
    destroy_nhwindow(win);
    return 0;
}

void
sanity_check(void)
{
    obj_sanity_check();
    timer_sanity_check();
    mon_sanity_check();
    light_sources_sanity_check();
    sound_sources_sanity_check();
    bc_sanity_check();
}

#ifdef DEBUG_MIGRATING_MONS
static int
wiz_migrate_mons(void)
{
    int mcount = 0;
    char inbuf[BUFSZ] = DUMMY;
    struct permonst *ptr;
    struct monst *mtmp;
    d_level tolevel;

    getlin_ex(GETLINE_NUMBERS_ONLY, ATR_NONE, NO_COLOR, "How many random monsters to migrate?", inbuf, (char*)0, "[0]", (char*)0);
    if (*inbuf == '\033')
        return 0;
    mcount = atoi(inbuf);
    if (mcount < 0 || mcount > (COLNO * ROWNO) || Is_botlevel(&u.uz))
        return 0;
    while (mcount > 0) {
        if (Is_stronghold(&u.uz))
            assign_level(&tolevel, &valley_level);
        else
            get_level(&tolevel, depth(&u.uz) + 1);
        ptr = rndmonst();
        mtmp = makemon(ptr, 0, 0, NO_MM_FLAGS);
        if (mtmp)
            migrate_to_level(mtmp, ledger_no(&tolevel), MIGR_RANDOM,
                             (coord *) 0);
        mcount--;
    }
    return 0;
}
#endif

struct {
    int nhkf;
    char key;
    const char *name;
} const spkeys_binds[] = {
    { NHKF_ESC,              '\033', (char *) 0 }, /* no binding */
    { NHKF_DOAGAIN,          DOAGAIN, "repeat" },
    { NHKF_DOAGAIN2,         -89 /*'�'*/, "repeat.alternate" },
    { NHKF_REQMENU,          'm', "reqmenu" },
    { NHKF_RUN,              'G', "run" },
    { NHKF_RUN2,             '5', "run.numpad" },
    { NHKF_RUSH,             'g', "rush" },
    { NHKF_FIGHT,            'F', "fight" },
    { NHKF_FIGHT2,           '-', "fight.numpad" },
    { NHKF_NOPICKUP,         'm', "nopickup" },
    { NHKF_RUN_NOPICKUP,     'M', "run.nopickup" },
    { NHKF_DOINV,            '0', "doinv" },
    { NHKF_DOSEEWORN,        ']', "doseeworn" },
    { NHKF_TRAVEL,           CMD_TRAVEL, (char *) 0 }, /* no binding */
    { NHKF_TRAVEL_ATTACK,    CMD_TRAVEL_ATTACK, (char*)0 }, /* no binding */
    { NHKF_TRAVEL_WALK,      CMD_TRAVEL_WALK, (char*)0 }, /* no binding */
    { NHKF_CLICKFIRE,        CMD_CLICKFIRE, (char*)0 }, /* no binding */
    { NHKF_CLICKLOOK,        CMD_CLICKLOOK, (char *) 0 }, /* no binding */
    { NHKF_CLICKCAST,        CMD_CLICKCAST, (char*)0 }, /* no binding */
    { NHKF_CLICKZAP,         CMD_CLICKZAP, (char*)0 }, /* no binding */
    { NHKF_CLICKPOLE,        CMD_CLICKPOLE, (char*)0 }, /* no binding */
    { NHKF_REDRAW,           C('r'), "redraw" },
    { NHKF_REDRAW2,          C('l'), "redraw.numpad" },
    { NHKF_GETDIR_SELF,      '.', "getdir.self" },
    { NHKF_GETDIR_SELF2,     's', "getdir.self2" },
    { NHKF_GETDIR_HELP,      '?', "getdir.help" },
    { NHKF_COUNT,            'n', "count" },
    { NHKF_COUNT2,           M('n'), "count2" },
    { NHKF_GETPOS_SELF,      '@', "getpos.self" },
    { NHKF_GETPOS_PICK,      '.', "getpos.pick" },
    { NHKF_GETPOS_PICK_Q,    ',', "getpos.pick.quick" },
    { NHKF_GETPOS_PICK_O,    ';', "getpos.pick.once" },
    { NHKF_GETPOS_PICK_V,    ':', "getpos.pick.verbose" },
    { NHKF_GETPOS_SHOWVALID, '$', "getpos.valid" },
    { NHKF_GETPOS_AUTODESC,  '#', "getpos.autodescribe" },
    { NHKF_GETPOS_MON_NEXT,  'm', "getpos.mon.next" },
    { NHKF_GETPOS_MON_PREV,  'M', "getpos.mon.prev" },
    { NHKF_GETPOS_OBJ_NEXT,  'o', "getpos.obj.next" },
    { NHKF_GETPOS_OBJ_PREV,  'O', "getpos.obj.prev" },
    { NHKF_GETPOS_DOOR_NEXT, 'd', "getpos.door.next" },
    { NHKF_GETPOS_DOOR_PREV, 'D', "getpos.door.prev" },
    { NHKF_GETPOS_UNEX_NEXT, 'x', "getpos.unexplored.next" },
    { NHKF_GETPOS_UNEX_PREV, 'X', "getpos.unexplored.prev" },
    { NHKF_GETPOS_VALID_NEXT, 'z', "getpos.valid.next" },
    { NHKF_GETPOS_VALID_PREV, 'Z', "getpos.valid.prev" },
    { NHKF_GETPOS_INTERESTING_NEXT, 'a', "getpos.all.next" },
    { NHKF_GETPOS_INTERESTING_PREV, 'A', "getpos.all.prev" },
    { NHKF_GETPOS_HELP,      '?', "getpos.help" },
    { NHKF_GETPOS_LIMITVIEW, '"', "getpos.filter" },
    { NHKF_GETPOS_MOVESKIP,  '*', "getpos.moveskip" },
    { NHKF_GETPOS_MENU,      '!', "getpos.menu" }
};

boolean
bind_specialkey(char key, const char *command)
{
    if (!command)
        return FALSE;

    int i;
    for (i = 0; i < SIZE(spkeys_binds); i++) {
        if (!spkeys_binds[i].name || strcmp(command, spkeys_binds[i].name))
            continue;
        Cmd.spkeys[spkeys_binds[i].nhkf] = key;
        return TRUE;
    }
    return FALSE;
}

/* appends txt to the catalog buffer; counts every byte, writes only those that fit before the terminator,
   and writes a tab or newline as a space when is_field is set */
static void
append_catalog_text(char *buf, size_t bufsize, size_t *len, const char *txt, boolean is_field)
{
    const char *p;
    char ch;

    if (!txt)
        return;

    for (p = txt; *p; p++)
    {
        ch = *p;
        if (is_field && (ch == '\t' || ch == '\n' || ch == '\r'))
            ch = ' ';
        if (buf && *len + 1 < bufsize)
            buf[*len] = ch;
        (*len)++;
    }
}

/* writes the default key binding catalog as UTF-8 text, one tab-separated record per line:
     V <format version>
     C <command name> <flags hex> <default key decimal, 0 for none> <description>   (every extcmdlist entry)
     E <key decimal> <command name>                                                 (default_extra_bindings)
     S <name, empty if unnamed> <NHKF value> <default key decimal>                  (every spkeys_binds entry)
   never writes past bufsize; returns the size needed including the terminator */
size_t
get_key_binding_catalog(char *buf, size_t bufsize)
{
    size_t len = 0;
    char numbuf[BUFSZ];
    const struct ext_func_tab *extcmd;
    int i;

    append_catalog_text(buf, bufsize, &len, "V\t1\n", FALSE);

    for (extcmd = extcmdlist; extcmd->ef_txt; extcmd++)
    {
        append_catalog_text(buf, bufsize, &len, "C\t", FALSE);
        append_catalog_text(buf, bufsize, &len, extcmd->ef_txt, TRUE);
        Sprintf(numbuf, "\t%llx\t%u\t", (unsigned long long) extcmd->flags, (unsigned) extcmd->key);
        append_catalog_text(buf, bufsize, &len, numbuf, FALSE);
        append_catalog_text(buf, bufsize, &len, extcmd->ef_desc, TRUE);
        append_catalog_text(buf, bufsize, &len, "\n", FALSE);
    }

    for (i = 0; i < SIZE(default_extra_bindings); i++)
    {
        Sprintf(numbuf, "E\t%u\t", (unsigned) (uchar) default_extra_bindings[i].key);
        append_catalog_text(buf, bufsize, &len, numbuf, FALSE);
        append_catalog_text(buf, bufsize, &len, default_extra_bindings[i].name, TRUE);
        append_catalog_text(buf, bufsize, &len, "\n", FALSE);
    }

    for (i = 0; i < SIZE(spkeys_binds); i++)
    {
        append_catalog_text(buf, bufsize, &len, "S\t", FALSE);
        append_catalog_text(buf, bufsize, &len, spkeys_binds[i].name, TRUE);
        Sprintf(numbuf, "\t%d\t%u\n", spkeys_binds[i].nhkf, (unsigned) (uchar) spkeys_binds[i].key);
        append_catalog_text(buf, bufsize, &len, numbuf, FALSE);
    }

    if (buf && bufsize > 0)
        buf[len < bufsize ? len : bufsize - 1] = '\0';

    return len + 1;
}

/* returns the name of the command bound to key, or null for none or a key outside 0-255 */
const char *
get_bound_command_name(int key)
{
    if (key < 0 || key > 255)
        return (const char *) 0;
    if (!Cmd.commands[key])
        return (const char *) 0;
    return Cmd.commands[key]->ef_txt;
}

/* writes the key input state into 24 bytes of buf:
     [0]      prompt bits: 1 in_parse, 2 in_getpos, 4 in_getdir
     [1]      movement scheme bits: 1 num_pad, 2 gnh_layout, 4 pcHack_compat, 8 phone_layout, 16 swap_yz
     [2..11]  Cmd.dirchars
     [12..19] the first eight of Cmd.alphadirchars
     [20..23] Cmd.serialno, little-endian
   returns 24, or 0 when buf is null or bufsize is under 24 */
int
get_key_input_state(unsigned char *buf, int bufsize)
{
    int i;
    unsigned serialno;

    if (!buf || bufsize < 24)
        return 0;

    memset((genericptr_t) buf, 0, 24);

    if (iflags.in_parse)
        buf[0] |= 1;
    if (iflags.in_getpos)
        buf[0] |= 2;
    if (iflags.in_getdir)
        buf[0] |= 4;

    if (Cmd.num_pad)
        buf[1] |= 1;
    if (Cmd.gnh_layout)
        buf[1] |= 2;
    if (Cmd.pcHack_compat)
        buf[1] |= 4;
    if (Cmd.phone_layout)
        buf[1] |= 8;
    if (Cmd.swap_yz)
        buf[1] |= 16;

    if (Cmd.dirchars)
    {
        for (i = 0; i < 10 && Cmd.dirchars[i]; i++)
            buf[2 + i] = (unsigned char) Cmd.dirchars[i];
    }

    if (Cmd.alphadirchars)
    {
        for (i = 0; i < 8 && Cmd.alphadirchars[i]; i++)
            buf[12 + i] = (unsigned char) Cmd.alphadirchars[i];
    }

    serialno = Cmd.serialno;
    buf[20] = (unsigned char) (serialno & 0xFF);
    buf[21] = (unsigned char) ((serialno >> 8) & 0xFF);
    buf[22] = (unsigned char) ((serialno >> 16) & 0xFF);
    buf[23] = (unsigned char) ((serialno >> 24) & 0xFF);

    return 24;
}

/* returns a one-byte character from the text (it may massacre the txt
 * buffer) */
char
txt2key(char *txt)
{
    if (!txt)
        return '\0';

    txt = trimspaces(txt);
    if (!*txt)
        return '\0';

    /* simple character */
    if (!txt[1])
        return txt[0];

    /* a few special entries */
    if (!strcmp(txt, "<enter>"))
        return '\n';
    if (!strcmp(txt, "<space>"))
        return ' ';
    if (!strcmp(txt, "<esc>"))
        return '\033';

    /* control and meta keys */
    switch (*txt) {
    case 'm': /* can be mx, Mx, m-x, M-x */
    case 'M':
        txt++;
        if (*txt == '-' && txt[1])
            txt++;
        if (txt[1])
            return '\0';
        return M(*txt);
    case 'c': /* can be cx, Cx, ^x, c-x, C-x, ^-x */
    case 'C':
    case '^':
        txt++;
        if (*txt == '-' && txt[1])
            txt++;
        if (txt[1])
            return '\0';
        return C(*txt);
    }

    /* ascii codes: must be three-digit decimal */
    if (*txt >= '0' && *txt <= '9') {
        uchar key = 0;
        int i;

        for (i = 0; i < 3; i++) {
            if (txt[i] < '0' || txt[i] > '9')
                return '\0';
            key = 10 * key + txt[i] - '0';
        }
        return key;
    }

    return '\0';
}

/*
 * Parameters:
 *   txt: sufficiently long buffer
 */
/* returns the text for a one-byte encoding;
 * must be shorter than a tab for proper formatting */
char *
key2txt(uchar c, char *txt)
{
    /* should probably switch to "SPC", "ESC", "RET"
       since GnollHack's documentation uses ESC for <escape> */
    if (c == ' ')
        Sprintf(txt, "<space>");
    else if (c == '\033')
        Sprintf(txt, "<esc>");
    else if (c == '\n')
        Sprintf(txt, "<enter>");
    else if (c == '\177')
        Sprintf(txt, "<del>"); /* "<delete>" won't fit */
    else
        Strcpy(txt, visctrl((char) c));
    return txt;
}


void
parseautocomplete(char *autocomplete, boolean condition)
{
    struct ext_func_tab *efp;
    char *autoc;

    /* break off first autocomplete from the rest; parse the rest */
    if ((autoc = index(autocomplete, ',')) != 0
        || (autoc = index(autocomplete, ':')) != 0) {
        *autoc++ = '\0';
        parseautocomplete(autoc, condition);
    }

    /* strip leading and trailing white space */
    autocomplete = trimspaces(autocomplete);

    if (!*autocomplete)
        return;

    /* take off negation */
    if (*autocomplete == '!') {
        /* unlike most options, a leading "no" might actually be a part of
         * the extended command.  Thus you have to use ! */
        autocomplete++;
        autocomplete = trimspaces(autocomplete);
        condition = !condition;
    }

    /* find and modify the extended command */
    for (efp = extcmdlist; efp->ef_txt; efp++) {
        if (!strcmp(autocomplete, efp->ef_txt)) {
            if (condition)
                efp->flags |= AUTOCOMPLETE;
            else
                efp->flags &= ~AUTOCOMPLETE;
            return;
        }
    }

    /* not a real extended command */
    raw_printf("Bad autocomplete: invalid extended command '%s'.",
               autocomplete);
    wait_synch();
}

static boolean backed_dir_cmd = FALSE;

/* called at startup and after number_pad is twiddled */
void
reset_commands(boolean initial)
{
    static const char sdir[] = "hykulnjb><",
                      sdir_swap_yz[] = "hzkulnjb><",
                      ndir[] = "47896321><",
                      ndir_phone_layout[] = "41236987><",
                      gnhdir[] = "4y8u6j2h><";
    static const int ylist[] = {
        'y', 'Y', C('y'), M('y'), M('Y'), M(C('y'))
    };
    static struct ext_func_tab *back_dir_cmd[8];
    const struct ext_func_tab *cmdtmp;
    boolean flagtemp;
    int c, i, updated = 0;

    if (initial)
    {
#ifdef ALTMETA
        alt_esc = FALSE;
#endif
        escape_sequence_key_start_allowed = FALSE;
        last_multi = 0;
        phead = ptail = shead = stail = 0;
        backed_dir_cmd = FALSE;
        en_via_menu = FALSE;
        special_effect_shown = FALSE;
        timed_occ_fn = 0;
        readchar_queue = "";
        memset((genericptr_t)&clicklook_cc, 0, sizeof(clicklook_cc));
        memset((genericptr_t)&clickpole_cc, 0, sizeof(clickpole_cc));
        //memset((genericptr_t)&clickfire_cc, 0, sizeof(clickfire_cc));
        struct ext_func_tab* efp;
        for (efp = extcmdlist; efp->ef_txt; efp++)
            efp->bound_key = 0;
        Cmd.num_pad = FALSE;
        Cmd.pcHack_compat = Cmd.phone_layout = Cmd.swap_yz = FALSE;
        for (i = 0; i < SIZE(spkeys_binds); i++)
            Cmd.spkeys[spkeys_binds[i].nhkf] = spkeys_binds[i].key;
        commands_init();
        updated = 1;
    }
    else
    {

        if (backed_dir_cmd) 
        {
            for (i = 0; i < 8; i++)
            {
                Cmd.commands[(uchar) Cmd.dirchars[i]] = back_dir_cmd[i];
            }
        }

        /* basic num_pad */
        flagtemp = iflags.num_pad;
        if (flagtemp != Cmd.num_pad)
        {
            Cmd.num_pad = flagtemp;
            ++updated;
        }
        /* swap_yz mode (only applicable for !num_pad); intended for
           QWERTZ keyboard used in Central Europe, particularly Germany */
        flagtemp = (iflags.num_pad_mode & 1) ? !Cmd.num_pad : FALSE;
        if (flagtemp != Cmd.swap_yz)
        {
            Cmd.swap_yz = flagtemp;
            ++updated;
            /* Cmd.swap_yz has been toggled;
               perform the swap (or reverse previous one) */
            for (i = 0; i < SIZE(ylist); i++)
            {
                c = ylist[i] & 0xff;
                cmdtmp = Cmd.commands[c];              /* tmp = [y] */
                Cmd.commands[c] = Cmd.commands[c + 1]; /* [y] = [z] */
                Cmd.commands[c + 1] = cmdtmp;          /* [z] = tmp */
            }
        }

        flagtemp = (iflags.num_pad_mode & 4) ? !Cmd.num_pad : FALSE;
        if (flagtemp != Cmd.gnh_layout)
        {
            Cmd.gnh_layout = flagtemp;
            ++updated;
        }

        /* MSDOS compatibility mode (only applicable for num_pad) */
        flagtemp = (iflags.num_pad_mode & 1) ? Cmd.num_pad : FALSE;
        if (flagtemp != Cmd.pcHack_compat) 
        {
            Cmd.pcHack_compat = flagtemp;
            ++updated;
            /* pcHack_compat has been toggled */
            c = M('5') & 0xff;
            cmdtmp = Cmd.commands['5'];
            Cmd.commands['5'] = Cmd.commands[c];
            Cmd.commands[c] = cmdtmp;
            c = M('0') & 0xff;
            Cmd.commands[c] = Cmd.pcHack_compat ? Cmd.commands['I'] : 0;
        }
        /* phone keypad layout (only applicable for num_pad) */
        flagtemp = (iflags.num_pad_mode & 2) ? Cmd.num_pad : FALSE;
        if (flagtemp != Cmd.phone_layout) 
        {
            Cmd.phone_layout = flagtemp;
            ++updated;
            /* phone_layout has been toggled */
            for (i = 0; i < 3; i++) {
                c = '1' + i;             /* 1,2,3 <-> 7,8,9 */
                cmdtmp = Cmd.commands[c];              /* tmp = [1] */
                Cmd.commands[c] = Cmd.commands[c + 6]; /* [1] = [7] */
                Cmd.commands[c + 6] = cmdtmp;          /* [7] = tmp */
                c = (M('1') & 0xff) + i; /* M-1,M-2,M-3 <-> M-7,M-8,M-9 */
                cmdtmp = Cmd.commands[c];              /* tmp = [M-1] */
                Cmd.commands[c] = Cmd.commands[c + 6]; /* [M-1] = [M-7] */
                Cmd.commands[c + 6] = cmdtmp;          /* [M-7] = tmp */
            }
        }
    } /*?initial*/

    if (updated)
        Cmd.serialno++;
    Cmd.dirchars = !Cmd.num_pad
                       ? (Cmd.gnh_layout ? gnhdir : (!Cmd.swap_yz ? sdir : sdir_swap_yz))
                       : (!Cmd.phone_layout ? ndir : ndir_phone_layout);
    Cmd.alphadirchars = !Cmd.num_pad ? Cmd.dirchars : sdir;

    Cmd.move_W = Cmd.dirchars[0];
    Cmd.move_NW = Cmd.dirchars[1];
    Cmd.move_N = Cmd.dirchars[2];
    Cmd.move_NE = Cmd.dirchars[3];
    Cmd.move_E = Cmd.dirchars[4];
    Cmd.move_SE = Cmd.dirchars[5];
    Cmd.move_S = Cmd.dirchars[6];
    Cmd.move_SW = Cmd.dirchars[7];

    if (!initial)
    {
        for (i = 0; i < 8; i++)
        {
            back_dir_cmd[i] =
                (struct ext_func_tab *) Cmd.commands[(uchar) Cmd.dirchars[i]];
            Cmd.commands[(uchar) Cmd.dirchars[i]] = (struct ext_func_tab *) 0;
        }
        backed_dir_cmd = TRUE;
        for (i = 0; i < 8; i++)
            (void) bind_key(Cmd.dirchars[i], "nothing");

        update_bindings_list();
    }
}

void
update_bindings_list(void)
{
    struct ext_func_tab* efp;
    for (efp = extcmdlist; efp->ef_txt; efp++) 
    {
        efp->bound_key = 0;
        if (efp->key && Cmd.commands[efp->key] == efp)
        {
            efp->bound_key = efp->key;
            continue;
        }

        int i;
        for (i = 0; i < 256; i++)
        {
            if (Cmd.commands[i] == efp)
            {
                efp->bound_key = i;
                break;
            }
        }
    }
}

#if defined (DUMPLOG) || defined (DUMPHTML)
/* Spell 'key' the way the command menus do: "k", "Ctrl-d", "Alt-p".
   Returns FALSE for a key that has no such spelling. */
static boolean
ai_key_text(uchar key, char *outbuf)
{
    const uchar altmask = 0x80;
    const uchar ctrlmask = 0x20 | 0x40;
    const char *prefix = "";
    uchar ch = key;

    *outbuf = '\0';
    /* M(0)..M(9) are internal keypad codes, not keys */
    if (!key || (key >= (uchar) M(0) && key <= (uchar) M(9)))
        return FALSE;

    if ((key & ctrlmask) == 0)
    {
        prefix = "Ctrl-";
        ch = (uchar) (key | ctrlmask);
    }
    else if ((key & altmask) == altmask)
    {
        prefix = "Alt-";
        ch = (uchar) (key & ~altmask);
    }

    if (ch < 0x21 || ch > 0x7E)
        return FALSE;

    Sprintf(outbuf, "%s%c", prefix, (char) ch);
    return TRUE;
}

/* AI snapshot: one line naming the keys currently bound to a fixed list of
   common commands.  Read from Cmd.commands[], so number_pad and the player's
   own bindings are reflected.  A command with no key is left out. */
void
dump_key_bindings_ai(void)
{
    /* cmd is looked up with ext_cmd_from_txt(); note, if any, is printed
       after it in parentheses */
    static const struct ai_key_cmd {
        const char *cmd, *note;
    } ai_key_cmds[] = {
        { "ability", 0 }, { "apply", 0 }, { "cast", 0 }, { "engrave", 0 },
        { "invoke", 0 }, { "itemsin", "put items in a container" },
        { "itemsout", "take items out of a container" }, { "kick", 0 },
        { "light", 0 }, { "pray", 0 }, { "quaff", 0 }, { "read", 0 },
        { "zap", 0 }
    };
    char linebuf[BUFSZ * 2], piece[BUFSZ], keybuf[16];
    int i, key, idx, nkeys, ncmds = 0;

    Sprintf(linebuf,
            "Keys (for a player with a keyboard; on a touch screen use the"
            " command of the same name instead): number_pad is %s.",
            iflags.num_pad ? "on" : "off");

    for (i = 0; i < SIZE(ai_key_cmds); i++)
    {
        idx = ext_cmd_from_txt(ai_key_cmds[i].cmd);
        if (idx < 0)
            continue;

        Sprintf(piece, "%s %s", ncmds ? "," : "", ai_key_cmds[i].cmd);
        if (ai_key_cmds[i].note)
            Sprintf(eos(piece), " (%s)", ai_key_cmds[i].note);
        nkeys = 0;
        for (key = 1; key < 256; key++)
        {
            if (Cmd.commands[key] != &extcmdlist[idx]
                || !ai_key_text((uchar) key, keybuf))
                continue;
            if (strlen(piece) + strlen(keybuf) + 5 >= sizeof piece)
                break;
            Sprintf(eos(piece), "%s%s", nkeys ? " or " : " ", keybuf);
            nkeys++;
        }
        if (!nkeys)
            continue;
        /* room for the closing period */
        if (strlen(linebuf) + strlen(piece) + 2 >= sizeof linebuf)
            break;
        Strcat(linebuf, piece);
        ncmds++;
    }

    if (!ncmds)
        return;
    Strcat(linebuf, ".");
    putstr(0, ATR_NONE, linebuf);
}
#endif /* DUMPLOG || DUMPHTML */

/* non-movement commands which accept 'm' prefix to request menu operation */
static boolean
accept_menu_prefix(int (*cmd_func)(void))
{
    if (cmd_func == dopickup || cmd_func == doput2bag || cmd_func == dotip
        /* eat, #offer, and apply tinning-kit all use floorfood() to pick
           an item on floor or in invent; 'm' skips picking from floor
           (ie, inventory only) rather than request use of menu operation */
        || cmd_func == doeat || cmd_func == dosacrifice || cmd_func == doapply
        /* 'm' for removing saddle from adjacent monster without checking
           for containers at <u.ux,u.uy> */
        || cmd_func == doloot
        /* travel: pop up a menu of interesting targets in view */
        || cmd_func == dotravel
        /* wizard mode ^V and ^T */
        || cmd_func == wiz_level_tele || cmd_func == dotelecmd
        /* 'm' prefix allowed for some extended commands */
        || cmd_func == doextcmd || cmd_func == doextlist)
        return TRUE;
    return FALSE;
}

char
randomkey(void)
{
    static int i = 0;
    char c;

    switch (rn2(12)) {
    default: c = '\033'; break;
    case 0: c = '\n'; break;
    case 1:
    case 2:
    case 3:
    case 4: c = (char)(' ' + rn2((int)('~' - ' '))); break;
    case 5: c = '\t'; break;
    case 6: c = (char)('a' + rn2((int)('z' - 'a'))); break;
    case 7: c = (char)('A' + rn2((int)('Z' - 'A'))); break;
    case 8: c = extcmdlist[(i++) % SIZE(extcmdlist)].key; break;
    case 9: c = '#'; break;
    }

    return c;
}

void
random_response(char *buf, int sz)
{
    char c;
    int count = 0;

    for (;;) {
        c = randomkey();
        if (c == '\n')
            break;
        if (c == '\033') {
            count = 0;
            break;
        }
        if (count < sz - 1)
            buf[count++] = c;
    }
    buf[count] = '\0';
}

int
rnd_extcmd_idx(void)
{
    return rn2(extcmdlist_length + 1) - 1;
}

int
ch2spkeys(char c, int start, int end)
{
    int i;

    for (i = start; i <= end; i++)
        if (Cmd.spkeys[i] == c)
            return i;
    return NHKF_ESC;
}

void
rhack(char *cmd)
{
    int spkey;
    boolean prefix_seen, bad_command,
        firsttime = (cmd == 0);

    create_context_menu(CREATE_CONTEXT_MENU_NORMAL);
    update_here_window();
    issue_simple_gui_command(GUI_CMD_CLEAR_PET_DATA);

    check_gui_special_effect();
    check_mobbed_hint();
    check_closed_for_inventory_hint();

    if (context.save_checkpoint)
    {
        context.save_checkpoint = FALSE;
#ifdef INSURANCE
        save_currentstate();
#endif
    }

    context.is_click_looking = FALSE;
    iflags.menu_requested = FALSE;
#ifdef SAFERHANGUP
    if (program_state.done_hup)
        end_of_input();
#endif
    if (firsttime)
    {
        context.nopick = 0;
        cmd = parse();
    }

    reset_monster_origin_coordinates(&youmonst);
    reset_all_monster_origin_coordinates();
    reset_all_object_origin_coordinates();
    reset_found_this_turn();

    if (*cmd == Cmd.spkeys[NHKF_ESC]) {
#ifdef ANDROID
        quit_possible();
#endif
        context.move = FALSE;
        return;
    }
    if ((*cmd == Cmd.spkeys[NHKF_DOAGAIN] || *cmd == Cmd.spkeys[NHKF_DOAGAIN2]) && !in_doagain && saveq[0]) {
        in_doagain = TRUE;
        stail = 0;
        rhack((char *) 0); /* read and execute command */
        in_doagain = FALSE;
        return;
    }
    /* Special case of *cmd == ' ' handled better below */
    if (!*cmd || *cmd == (char) 0377) {
        nhbell();
        context.move = FALSE;
        return; /* probably we just had an interrupt */
    }

    /* handle most movement commands */
    prefix_seen = FALSE;
    clear_run_and_travel();
    spkey = ch2spkeys(*cmd, NHKF_RUN, NHKF_CLICKPOLE);

    if (flags.prefer_fast_move)
    {
        switch (spkey) {
        case NHKF_RUSH:
            spkey = NHKF_RUN;
            break;
        case NHKF_RUN:
            spkey = NHKF_RUSH;
            break;
        case NHKF_NOPICKUP:
            spkey = NHKF_RUN_NOPICKUP;
            break;
        case NHKF_RUN_NOPICKUP:
            spkey = NHKF_NOPICKUP;
            break;
        }
    }

    switch (spkey) {
    case NHKF_RUSH:
        if (movecmd(cmd[1])) {
            context.run = RUNCONTEXT_RUSH;
            mark_spotted_monsters_in_run();
            domove_attempting |= DOMOVE_RUSH;
        } else
            prefix_seen = TRUE;
        break;
    case NHKF_RUN2:
        if (!Cmd.num_pad)
            break;
        /*FALLTHRU*/
    case NHKF_RUN:
        if (movecmd(lowc(cmd[1]))) {
            context.run = RUNCONTEXT_RUN;
            mark_spotted_monsters_in_run();
            domove_attempting |= DOMOVE_RUSH;
        } else
            prefix_seen = TRUE;
        break;
    case NHKF_FIGHT2:
        if (!Cmd.num_pad)
            break;
        /*FALLTHRU*/
    /* Effects of movement commands and invisible monsters:
     * m: always move onto space (even if 'I' remembered)
     * F: always attack space (even if 'I' not remembered)
     * normal movement: attack if 'I', move otherwise.
     */
    case NHKF_FIGHT:
        if (movecmd(cmd[1])) {
            context.forcefight = 1;
            domove_attempting |= DOMOVE_WALK;
        } else
            prefix_seen = TRUE;
        break;
    case NHKF_NOPICKUP:
        if (movecmd(cmd[1]) || u.dz) {
            context.run = RUNCONTEXT_NONE;
            context.nopick = 1;
            if (!u.dz)
                domove_attempting |= DOMOVE_WALK;
            else
                cmd[0] = cmd[1]; /* "m<" or "m>" */
        } else
            prefix_seen = TRUE;
        break;
    case NHKF_RUN_NOPICKUP:
        if (movecmd(lowc(cmd[1]))) {
            context.run = RUNCONTEXT_DEFAULT;
            context.nopick = 1;
            mark_spotted_monsters_in_run();
            domove_attempting |= DOMOVE_RUSH;
        } else
            prefix_seen = TRUE;
        break;
    case NHKF_DOINV:
        if (!Cmd.num_pad)
            break;
        if (!ddoinv()) /* a convenience borrowed from the PC */
            context.move = FALSE;
        return;
    case NHKF_DOSEEWORN:
        if (!Cmd.num_pad)
            break;
        if (!doseeworn())
            context.move = FALSE;
        return;
    case NHKF_CLICKLOOK:
        context.move = FALSE;
        context.is_click_looking = TRUE;
        do_look(2, &clicklook_cc);
        return;
    case NHKF_CLICKPOLE:
    {
        struct obj* pole;

        if (!(uwep && is_appliable_pole_type_weapon(uwep)) && (uswapwep && is_appliable_pole_type_weapon(uswapwep)))
            (void)doswapweapon();
        pole = uwep && is_appliable_pole_type_weapon(uwep) ? uwep : carried_pole_type_weapon();
        if (pole)
        {
            if (!use_pole2(pole, &clickpole_cc))
            {
                context.move = FALSE;
                readchar_queue = ""; //Prevent movement if using polearm failed.
            }
        }
        return;
    }
    case NHKF_CLICKFIRE:
    {
        if (!(uwep && is_launcher(uwep)) && (uswapwep && is_launcher(uswapwep)))
            (void)doswapweapon();
        if (!dofire())
        {
            context.move = FALSE;
            readchar_queue = ""; //Prevent movement if firing failed.
        }
        return;
    }
    case NHKF_CLICKCAST:
    {
        boolean stop_readchar = FALSE;
        if (!docastquick_core(&stop_readchar))
            context.move = FALSE;
        if (stop_readchar)
            readchar_queue = ""; //Prevent movement if casting failed.
        return;
    }
    case NHKF_CLICKZAP:
    {
        boolean stop_readchar = FALSE;
        if (!dozapquick_core(&stop_readchar))
            context.move = FALSE;
        if (stop_readchar)
            readchar_queue = ""; //Prevent movement if zapping failed.
        return;
    }
    case NHKF_TRAVEL:
    case NHKF_TRAVEL_ATTACK:
    case NHKF_TRAVEL_WALK:
        if (flags.travelcmd) {
            context.travel = 1;
            context.travel1 = 1;
            context.run = RUNCONTEXT_TRAVEL;
            context.nopick = (spkey == NHKF_TRAVEL ? 1 : 0);
            domove_attempting |= DOMOVE_RUSH;
            context.travel_mode = (spkey == NHKF_TRAVEL_WALK) ? TRAVEL_MODE_WALK : TRAVEL_MODE_NORMAL;
            context.tmid = 0;
            context.toid = 0;
            mark_spotted_monsters_in_run();
            if (isok(u.tx, u.ty))
            {
                if (spkey == NHKF_TRAVEL_ATTACK)
                {
                    context.travel_mode = TRAVEL_MODE_ATTACK_AND_WALK;
                    struct monst* tmtmp = m_at(u.tx, u.ty);
                    if (tmtmp && canspotmon(tmtmp))
                    {
                        context.tmid = tmtmp->m_id;
                    }
                }
            }
            break;
        }
        /*FALLTHRU*/
    default:
        if (movecmd(*cmd))
        { /* ordinary movement */
            context.run = RUNCONTEXT_NONE; /* only matters here if it was 8 */
            domove_attempting |= DOMOVE_WALK;
        } 
        else if (Cmd.gnh_layout ? ((!digit(*cmd) && movecmd(lowc(*cmd))) || (digit(unmeta(*cmd)) && movecmd(unmeta(*cmd)))) :
            movecmd(Cmd.num_pad ? unmeta(*cmd) : lowc(*cmd))) 
        {
            context.run = RUNCONTEXT_DEFAULT;
            mark_spotted_monsters_in_run();
            domove_attempting |= DOMOVE_RUSH;
        } 
        else if (Cmd.gnh_layout ? (digit(unctrl(*cmd)) && movecmd(unctrl(*cmd))) :
            movecmd(unctrl(*cmd))) 
        {
            context.run = RUNCONTEXT_RUN;
            mark_spotted_monsters_in_run();
            domove_attempting |= DOMOVE_RUSH;
        }
        break;
    }

    /* some special prefix handling */
    /* overload 'm' prefix to mean "request a menu" */
    if (prefix_seen && cmd[0] == Cmd.spkeys[NHKF_REQMENU]) 
    {
        /* (for func_tab cast, see below) */
        const struct ext_func_tab *ft = Cmd.commands[cmd[1] & 0xff];
        int (*func)(void) = ft ? ((struct ext_func_tab *) ft)->ef_funct : 0;

        if (func && accept_menu_prefix(func)) 
        {
            iflags.menu_requested = TRUE;
            ++cmd;
        }
    }

    if (((domove_attempting & (DOMOVE_RUSH | DOMOVE_WALK)) != 0L)
                            && !context.travel && !dxdy_moveok()) {
        /* trying to move diagonally as a grid bug;
           this used to be treated by movecmd() as not being
           a movement attempt, but that didn't provide for any
           feedback and led to strangeness if the key pressed
           ('u' in particular) was overloaded for num_pad use */
        You_cant("get there from here...");
        clear_run_and_travel();
        context.nopick = context.forcefight = FALSE;
        multi = 0;
        return;
    }

    if ((domove_attempting & DOMOVE_WALK) != 0L) {
        if (multi)
            context.mv = TRUE;
        domove();
        context.forcefight = 0;
        return;
    } else if ((domove_attempting & DOMOVE_RUSH) != 0L) {
        if (firsttime) {
            if (!multi)
                multi = max(COLNO, ROWNO);
            u.last_str_turn = 0;
        }
        context.mv = TRUE;
        domove();
        return;
    } else if (prefix_seen && cmd[1] == Cmd.spkeys[NHKF_ESC]) {
        /* <prefix><escape> */
        /* don't report "unknown command" for change of heart... */
        bad_command = FALSE;
    }
    else if ((*cmd == ' ' && !flags.rest_on_space) || *cmd == 13) // )
    {
        bad_command = FALSE;//TRUE; /* skip cmdlist[] loop */

    /* handle all other commands */
    } 
    else
    {
        const struct ext_func_tab *tlist;
        int res = 0, (*func)(void);

        /* current - use *cmd to directly index cmdlist array */
        if ((tlist = Cmd.commands[(unsigned char)(*cmd & 0xff)]) != 0)
        {
            if (!wizard && (tlist->flags & WIZMODECMD))
            {
                play_sfx_sound(SFX_GENERAL_CANNOT);
                You_cant_ex(ATR_NONE, CLR_MSG_FAIL, "do that!");
                res = 0;
            }
            else if (!(wizard || discover || CasualMode) && (tlist->flags & CASUALMODECMD))
            {
                play_sfx_sound(SFX_GENERAL_CANNOT);
                You_cant_ex(ATR_NONE, CLR_MSG_FAIL, "do that!");
                res = 0;
            }
            else if (u.uburied && !(tlist->flags & IFBURIED))
            {
                play_sfx_sound(SFX_GENERAL_CANNOT);
                You_cant_ex(ATR_NONE, CLR_MSG_FAIL, "do that while you are buried!");
                res = 0;
            } 
            else 
            {
                /* we discard 'const' because some compilers seem to have
                   trouble with the pointer passed to set_occupation() */
                func = ((struct ext_func_tab *) tlist)->ef_funct;
                if (func)
                {
                    debugprint("cmd:%u=%s", tlist->key, tlist->ef_txt ? tlist->ef_txt : "?");
                    context.first_time_cmd = TRUE;
                    if (tlist->f_text && !occupation && multi)
                        set_occupation(func, tlist->f_text, tlist->attr, tlist->color, 0, 0, 0, multi);
                    res = (*func)(); /* perform the command */
                    context.first_time_cmd = FALSE;
                }
            }
            if (!res)
            {
                context.move = FALSE;
                multi = 0;
            }
            return;
        }
        /* if we reach here, cmd wasn't found in cmdlist[] */
        bad_command = TRUE;
    }

    if (bad_command)
    {
        char expcmd[20]; /* we expect 'cmd' to point to 1 or 2 chars */
        char c, c1 = cmd[1];

        expcmd[0] = '\0';
        while ((c = *cmd++) != '\0')
            Strcat(expcmd, visctrl(c)); /* add 1..4 chars plus terminator */

        if (!prefix_seen || !help_dir(c1, spkey, "Invalid direction key!"))
            Norep("Unknown command '%s'.", expcmd);
    }
    /* didn't move */
    context.move = FALSE;
    multi = 0;
    return;
}


static void
check_gui_special_effect(void)
{
    if (u.uz.dnum != mines_dnum && depth(&u.uz) > GUI_SPECIAL_EFFECT_LEVEL_DEPTH_THRESHOLD)
    {
        if (!special_effect_shown)
        {
            struct special_view_info info = { 0 };
            info.viewtype = SPECIAL_VIEW_SHOW_SPECIAL_EFFECT;
            info.text = 0;
            (void)open_special_view(info);
            special_effect_shown = TRUE;
        }
    }
}

/* convert an x,y pair into a direction code */
int
xytod(schar x, schar y)
{
    int dd;

    for (dd = 0; dd < 8; dd++)
        if (x == xdir[dd] && y == ydir[dd])
            return dd;
    return -1;
}

/* convert a direction code into an x,y pair */
void
dtoxy(coord *cc, int dd)
{
    cc->x = xdir[dd];
    cc->y = ydir[dd];
    return;
}

/* also sets u.dz, but returns false for <> */
int
movecmd(char sym)
{
    const char *dp = index(Cmd.dirchars, sym);

    u.dz = 0;
    if (!dp || !*dp)
        return 0;
    u.dx = xdir[dp - Cmd.dirchars];
    u.dy = ydir[dp - Cmd.dirchars];
    u.dz = zdir[dp - Cmd.dirchars];
#if 0 /* now handled elsewhere */
    if (u.dx && u.dy && NODIAG(u.umonnum)) {
        u.dx = u.dy = 0;
        return 0;
    }
#endif
    return !u.dz;
}

/* grid bug handling which used to be in movecmd() */
int
dxdy_moveok(void)
{
    if (u.dx && u.dy && NODIAG(u.umonnum))
        u.dx = u.dy = 0;
    return u.dx || u.dy;
}

/* decide whether a character (user input keystroke) requests screen repaint */
boolean
redraw_cmd(char c)
{
    return (boolean) (c == Cmd.spkeys[NHKF_REDRAW]
                      || (Cmd.num_pad && c == Cmd.spkeys[NHKF_REDRAW2]));
}

boolean
prefix_cmd(char c)
{
    return (c == Cmd.spkeys[NHKF_RUSH]
            || c == Cmd.spkeys[NHKF_RUN]
            || c == Cmd.spkeys[NHKF_NOPICKUP]
            || c == Cmd.spkeys[NHKF_RUN_NOPICKUP]
            || c == Cmd.spkeys[NHKF_FIGHT]
            || (Cmd.num_pad && (c == Cmd.spkeys[NHKF_RUN2]
                                || c == Cmd.spkeys[NHKF_FIGHT2])));
}

/*
 * uses getdir() but unlike getdir() it specifically
 * produces coordinates using the direction from getdir()
 * and verifies that those coordinates are ok.
 *
 * If the call to getdir() returns 0, Never_mind is displayed.
 * If the resulting coordinates are not okay, emsg is displayed.
 *
 * Returns non-zero if coordinates in cc are valid.
 */
int
get_adjacent_loc(const char *prompt, const char *emsg, xchar x, xchar y, coord *cc,
                 const char *cmdname, const char *objname)
{
    return get_adjacent_loc_ex(prompt, emsg, x, y, cc, cmdname, objname, GETDIR_FLAGS_NONE);
}

int
get_adjacent_loc_ex(const char *prompt, const char *emsg, xchar x, xchar y, coord *cc,
                    const char *cmdname, const char *objname, unsigned getdir_flags)
{
    xchar new_x, new_y;
    if (!getdir_ex(prompt, cmdname, objname, getdir_flags)) {
        pline1(Never_mind);
        return 0;
    }
    new_x = x + u.dx;
    new_y = y + u.dy;
    if (cc && isok(new_x, new_y)) {
        cc->x = new_x;
        cc->y = new_y;
    } else {
        if (emsg)
            pline1(emsg);
        return 0;
    }
    return 1;
}

int
getdir(const char *s, const char *cmdname, const char *objname)
{
    return getdir_ex(s, cmdname, objname, GETDIR_FLAGS_NONE);
}

/* getdir_flags: GETDIR_FLAGS_ bits. GETDIR_FLAGS_DOWN_IS_STEED only names the direction, and only while riding; the
   caller applies its effect to the steed. Without it the prompt offers Downwards, which is the floor or not known. */
int
getdir_ex(const char *s, const char *cmdname, const char *objname, unsigned getdir_flags)
{
    boolean self_always_ok = (getdir_flags & GETDIR_FLAGS_SELF_ALWAYS_OK) != 0;
    boolean skip_context_menu = (getdir_flags & GETDIR_FLAGS_SKIP_CONTEXT_MENU) != 0;
    boolean down_is_steed = (getdir_flags & GETDIR_FLAGS_DOWN_IS_STEED) != 0 && u.usteed != 0;
    char dirsym;
    int is_mov;
    boolean context_menu_shown = FALSE;
    char cmdbuf[BUFSZ], objbuf[BUFSZ];

    cmdbuf[0] = objbuf[0] = '\0';
    if (cmdname)
    {
        Strncpy(cmdbuf, cmdname, BUFSZ - 1);
        cmdbuf[BUFSZ - 1] = '\0';
    }
    if (objname)
    {
        Strncpy(objbuf, objname, BUFSZ - 1);
        objbuf[BUFSZ - 1] = '\0';
    }
    debugprint_pos();

retry:
    /* A repeated command and a map click have their direction ready, so no buttons are needed to give one */
    if (!skip_context_menu && !in_doagain && !*readchar_queue)
    {
        create_context_menu(down_is_steed ? CREATE_CONTEXT_MENU_IN_GETDIR_STEED : CREATE_CONTEXT_MENU_IN_GETDIR);
        context_menu_shown = TRUE;
    }
    escape_sequence_key_start_allowed = 1;
    if (in_doagain || *readchar_queue)
        dirsym = readchar();
    else
    {
        /* A direction prompt carries the command name as introline and the object name as resp_desc */
        iflags.in_getdir = TRUE;
        dirsym = yn_function_core(YN_STYLE_GENERAL, ATR_NONE, NO_COLOR, NO_GLYPH, (const char *) 0,
                                  (s && *s != '^') ? s : "In what direction?", (char *) 0, '\0',
                                  *objbuf ? objbuf : (const char *) 0,
                                  *cmdbuf ? cmdbuf : (const char *) 0, 0UL);
        iflags.in_getdir = FALSE;
    }
    
    escape_sequence_key_start_allowed = 0;
    /* remove the prompt string so caller won't have to */
    clear_nhwindow(WIN_MESSAGE);

    if (redraw_cmd(dirsym)) 
    { /* ^R */
        debugprint_pos();
        docrt();              /* redraw */
        goto retry;
    }
    savech(dirsym);

    if (dirsym == Cmd.spkeys[NHKF_GETDIR_SELF]
        || dirsym == Cmd.spkeys[NHKF_GETDIR_SELF2])
    {
        u.dx = u.dy = u.dz = 0;
    } 
    else if (!(is_mov = movecmd(dirsym)) && !u.dz) 
    {
        boolean did_help = FALSE, help_requested;

        if (!index(quitchars, dirsym))
        {
            help_requested = (dirsym == Cmd.spkeys[NHKF_GETDIR_HELP]);
            if (help_requested || iflags.cmdassist) 
            {
                did_help = help_dir((s && *s == '^') ? dirsym : '\0',
                                    NHKF_ESC,
                                    help_requested ? (const char *) 0
                                                  : "Invalid direction key!");
                if (help_requested)
                    goto retry;
            }
            if (!did_help)
                pline("What a strange direction!");
        }
        if (context_menu_shown)
            create_context_menu(CREATE_CONTEXT_MENU_NORMAL);
        return 0;
    } 
    else if (is_mov && !dxdy_moveok()) 
    {
        You_cant("orient yourself that direction.");
        if (context_menu_shown)
            create_context_menu(CREATE_CONTEXT_MENU_NORMAL);
        return 0;
    }

    if (!self_always_ok || (u.dx || u.dy || u.dz)) /* if self_always_ok then not all of dx/dy/dz can be zero to apply confdir */
    {
        if (!u.dz && (Stunned || (Confusion && !rn2(5))))
            confdir();
    }

    if (context_menu_shown)
        create_context_menu(CREATE_CONTEXT_MENU_NORMAL);
    return 1;
}

/* One object of obj, as a message names it: "an elven arrow", "the Longbow of Diana" */
char *
getdir_objname(struct obj *obj)
{
    if (!obj)
        return (char *) 0;
    if (obj->oartifact && is_obj_aknown(obj))
        return the(cxname_singular(obj));
    return an(cxname_singular(obj));
}

/*
 * Parameters:
 *   win: should specify a window which is using a fixed-width font...
 *   centerchar: '.' or '@' or ' '
 */
static void
show_direction_keys(winid win, char centerchar, boolean nodiag)
{
    char buf[BUFSZ];

    if (!centerchar)
        centerchar = ' ';

    if (nodiag) {
        Sprintf(buf, "             %c   ", Cmd.move_N);
        putstr(win, 0, buf);
        putstr(win, 0, "             |   ");
        Sprintf(buf, "          %c- %c -%c",
                Cmd.move_W, centerchar, Cmd.move_E);
        putstr(win, 0, buf);
        putstr(win, 0, "             |   ");
        Sprintf(buf, "             %c   ", Cmd.move_S);
        putstr(win, 0, buf);
    } else {
        Sprintf(buf, "          %c  %c  %c",
                Cmd.move_NW, Cmd.move_N, Cmd.move_NE);
        putstr(win, 0, buf);
        putstr(win, 0, "           \\ | / ");
        Sprintf(buf, "          %c- %c -%c",
                Cmd.move_W, centerchar, Cmd.move_E);
        putstr(win, 0, buf);
        putstr(win, 0, "           / | \\ ");
        Sprintf(buf, "          %c  %c  %c",
                Cmd.move_SW, Cmd.move_S, Cmd.move_SE);
        putstr(win, 0, buf);
    };
}

/*
 * Parameters:
 *   spkey: NHKF_ code for prefix key, if one was used, or for ESC
 */
/* explain choices if player has asked for getdir() help or has given
   an invalid direction after a prefix key ('F', 'g', 'm', &c), which
   might be bogus but could be up, down, or self when not applicable */
static boolean
help_dir(char sym, int spkey, const char *msg)
{
    static const char wiz_only_list[] = "EFGIVW";
    char ctrl;
    winid win;
    char buf[BUFSZ], buf2[BUFSZ], *explain;
    const char *dothat, *how;
    boolean prefixhandling, viawindow;

    /* NHKF_ESC indicates that player asked for help at getdir prompt */
    viawindow = (spkey == NHKF_ESC || iflags.cmdassist);
    prefixhandling = (spkey != NHKF_ESC);
    /*
     * Handling for prefix keys that don't want special directions.
     * Delivered via pline if 'cmdassist' is off, or instead of the
     * general message if it's on.
     */
    dothat = "do that";
    how = " at"; /* for "<action> at yourself"; not used for up/down */
    switch (spkey) 
    {
    case NHKF_NOPICKUP:
        dothat = "move";
        break;
    case NHKF_RUSH:
        dothat = "rush";
        break;
    case NHKF_RUN2:
        if (!Cmd.num_pad)
            break;
        /*FALLTHRU*/
    case NHKF_RUN:
    case NHKF_RUN_NOPICKUP:
        dothat = "run";
        break;
    case NHKF_FIGHT2:
        if (!Cmd.num_pad)
            break;
        /*FALLTHRU*/
    case NHKF_FIGHT:
        dothat = "fight";
        how = ""; /* avoid "fight at yourself" */
        break;
    default:
        prefixhandling = FALSE;
        break;
    }

    buf[0] = '\0';
    /* for movement prefix followed by '.' or (numpad && 's') to mean 'self';
       note: '-' for hands (inventory form of 'self') is not handled here */
    if (prefixhandling
        && (sym == Cmd.spkeys[NHKF_GETDIR_SELF]
            || (Cmd.num_pad && sym == Cmd.spkeys[NHKF_GETDIR_SELF2]))) 
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        Sprintf(buf, "You can't %s%s yourself.", dothat, how);
    /* for movement prefix followed by up or down */
    } 
    else if (prefixhandling && (sym == '<' || sym == '>')) 
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        Sprintf(buf, "You can't %s %s.", dothat,
                /* was "upwards" and "downwards", but they're considered
                   to be variants of canonical "upward" and "downward" */
                (sym == '<') ? "upward" : "downward");
    }

    /* if '!cmdassist', display via pline() and we're done (note: asking
       for help at getdir() prompt forces cmdassist for this operation) */
    if (!viawindow) 
    {
        if (prefixhandling) 
        {
            if (!*buf)
                Sprintf(buf, "Invalid direction for '%s' prefix.",
                        visctrl(Cmd.spkeys[spkey]));
            pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s", buf);
            return TRUE;
        }
        /* when 'cmdassist' is off and caller doesn't insist, do nothing */
        return FALSE;
    }

    /* open_special_view may open a more appropriate screen; if not, do a normal window */
    struct special_view_info info = { 0 };
    info.viewtype = SPECIAL_VIEW_HELP_DIR;
    info.text = *buf ? buf : msg;
    info.title = "Invalid Direction";
    if (!open_special_view(info))
    {

        win = create_nhwindow(NHW_TEXT);
        if (!win)
            return FALSE;

        if (*buf) 
        {
            /* show bad-prefix message instead of general invalid-direction one */
            putstr(win, 0, buf);
            putstr(win, 0, "");
        }
        else if (msg) 
        {
            Sprintf(buf, "cmdassist: %s", msg);
            putstr(win, 0, buf);
            putstr(win, 0, "");
        }

        if (!prefixhandling && (letter(sym) || sym == '[')) 
        {
            /* '[': old 'cmdhelp' showed ESC as ^[ */
            sym = highc(sym); /* @A-Z[ (note: letter() accepts '@') */
            ctrl = (sym - 'A') + 1; /* 0-27 (note: 28-31 aren't applicable) */
            if ((explain = dowhatdoes_core(ctrl, buf2)) != 0
                && (!index(wiz_only_list, sym) || wizard)) 
            {
                Sprintf(buf, "Are you trying to use ^%c%s?", sym,
                    index(wiz_only_list, sym) ? ""
                    : " as specified in the Guidebook");
                putstr(win, 0, buf);
                putstr(win, 0, "");
                putstr(win, 0, explain);
                putstr(win, 0, "");
                putstr(win, 0,
                    "To use that command, hold down the <Ctrl> key as a shift");
                Sprintf(buf, "and press the <%c> key.", sym);
                putstr(win, 0, buf);
                putstr(win, 0, "");
            }
        }

        Sprintf(buf, "Valid direction keys%s%s%s are:",
            prefixhandling ? " to " : "", prefixhandling ? dothat : "",
            NODIAG(u.umonnum) ? " in your current form" : "");
        putstr(win, 0, buf);
        show_direction_keys(win, !prefixhandling ? '.' : ' ', NODIAG(u.umonnum));

        if (!prefixhandling || spkey == NHKF_NOPICKUP) 
        {
            /* NOPICKUP: unlike the other prefix keys, 'm' allows up/down for
               stair traversal; we won't get here when "m<" or "m>" has been
               given but we include up and down for 'm'+invalid_direction;
               self is excluded as a viable direction for every prefix */
            putstr(win, 0, "");
            putstr(win, 0, "          <  up");
            putstr(win, 0, "          >  down");
            if (!prefixhandling) {
                int selfi = Cmd.num_pad ? NHKF_GETDIR_SELF2 : NHKF_GETDIR_SELF;

                Sprintf(buf, "       %4s  direct at yourself",
                    visctrl(Cmd.spkeys[selfi]));
                putstr(win, 0, buf);
            }
        }

        if (msg) 
        {
            /* non-null msg means that this wasn't an explicit user request */
            putstr(win, 0, "");
            putstr(win, 0,
                "(Suppress this message with !cmdassist in config file.)");
        }
        display_nhwindow(win, FALSE);
        destroy_nhwindow(win);
    }
    return TRUE;
}

void
confdir(void)
{
    int x = NODIAG(u.umonnum) ? 2 * rn2(4) : rn2(8);

    u.dx = xdir[x];
    u.dy = ydir[x];
    return;
}

const char *
directionname(int dir)
{
    static NEARDATA const char *const dirnames[] = {
        "west",      "northwest", "north",     "northeast", "east",
        "southeast", "south",     "southwest", "down",      "up",
    };

    static NEARDATA const char invalidname[] = "invalid";

    if (dir < 0 || dir >= SIZE(dirnames))
        return invalidname;
    return dirnames[dir];
}

int
isok(int x, int y)
{
    /* x corresponds to curx, so x==1 is the first column. Ach. %% */
    return x >= 1 && x <= COLNO - 1 && y >= 0 && y <= ROWNO - 1;
}

/* #herecmdmenu command */
static int
doherecmdmenu(void)
{
    char ch = here_cmd_menu(TRUE);

    return ch ? 1 : 0;
}

/* #therecmdmenu command, a way to test there_cmd_menu without mouse */
static int
dotherecmdmenu(void)
{
    char ch;

    debugprint_pos();
    if (!getdir((const char *) 0, (const char *) 0, (const char *) 0) || !isok(u.ux + u.dx, u.uy + u.dy))
        return 0;

    if (u.dx || u.dy)
        ch = there_cmd_menu(TRUE, u.ux + u.dx, u.uy + u.dy);
    else
        ch = here_cmd_menu(TRUE);

    return ch ? 1 : 0;
}

static void
add_herecmd_menuitem(winid win, int (*func)(void), const char *text)
{
    char ch;
    anything any;

    if ((ch = cmd_from_func(func)) != '\0') {
        any = zeroany;
        any.a_nfunc = func;
        add_menu(win, NO_GLYPH, &any, 0, 0, ATR_NONE, NO_COLOR, text, MENU_UNSELECTED);
    }
}

static char
there_cmd_menu(boolean doit, int x, int y)
{
    winid win;
    char ch;
    char buf[BUFSZ];
    schar typ = levl[x][y].typ;
    int npick, K = 0;
    menu_item *picks = (menu_item *) 0;
    struct trap *ttmp;
    struct monst *mtmp;

    win = create_nhwindow(NHW_MENU);
    start_menu_style(win, GHMENU_STYLE_CHOOSE_COMMAND);

    if (IS_DOOR(typ)) {
        boolean key_or_pick, card;
        int dm = levl[x][y].doormask;

        if ((dm & (D_CLOSED | D_LOCKED))) {
            add_herecmd_menuitem(win, doopen, "Open the door"), ++K;
            /* unfortunately there's no lknown flag for doors to
               remember the locked/unlocked state */
            key_or_pick = (carrying(SKELETON_KEY) || carrying(MASTER_KEY) || carrying(LOCK_PICK));
            card = (carrying(CREDIT_CARD) != 0);
            if (key_or_pick || card) {
                Sprintf(buf, "%sunlock the door",
                        key_or_pick ? "lock or " : "");
                add_herecmd_menuitem(win, doapply, upstart(buf)), ++K;
            }
            /* unfortunately there's no tknown flag for doors (or chests)
               to remember whether a trap had been found */
            add_herecmd_menuitem(win, dountrap,
                                 "Search the door for a trap"), ++K;
            /* [what about #force?] */
            add_herecmd_menuitem(win, dokick, "Kick the door"), ++K;
        } else if ((dm & D_ISOPEN)) {
            add_herecmd_menuitem(win, doclose, "Close the door"), ++K;
        }
    }

    if (typ <= SCORR)
        add_herecmd_menuitem(win, dosearch, "Search for secret doors"), ++K;

    if ((ttmp = t_at(x, y)) != 0 && ttmp->tseen) {
        char tbuf[BUFSZ];
        Sprintf(tbuf, "Examine %s", trap_type_definitions[ttmp->ttyp].type_name);
        add_herecmd_menuitem(win, doidtrap, tbuf), ++K;
        if (!(trap_type_definitions[ttmp->ttyp].tdflags & TRAPDEF_FLAGS_NOT_DISARMABLE))
        {
            Sprintf(tbuf, "Attempt to disarm the %s", trap_type_definitions[ttmp->ttyp].type_name);
            add_herecmd_menuitem(win, dountrap, tbuf), ++K;
        }
    }

    mtmp = m_at(x, y);
    if (mtmp && !canspotmon(mtmp))
        mtmp = 0;
    if (mtmp && which_armor(mtmp, W_SADDLE)) {
        char *mnam = x_monnam(mtmp, ARTICLE_THE, (char *) 0,
                              SUPPRESS_SADDLE, FALSE);

        if (!u.usteed) {
            Sprintf(buf, "Ride %s", mnam);
            add_herecmd_menuitem(win, doride, buf), ++K;
        }
        Sprintf(buf, "Remove saddle from %s", mnam);
        add_herecmd_menuitem(win, doloot, buf), ++K;
    }
    if (mtmp && can_saddle(mtmp) && !which_armor(mtmp, W_SADDLE)
        && carrying(SADDLE)) {
        Sprintf(buf, "Put saddle on %s", mon_nam(mtmp)), ++K;
        add_herecmd_menuitem(win, doapply, buf);
    }
#if 0
    if (mtmp || glyph_is_invisible(glyph_at(x, y))) {
        /* "Attack %s", mtmp ? mon_nam(mtmp) : "unseen creature" */
    } else {
        /* "Move %s", direction */
    }
#endif

    if (K) {
        end_menu(win, "What do you want to do?");
        npick = select_menu(win, PICK_ONE, &picks);
    } else {
        pline("No applicable actions.");
        npick = 0;
    }
    destroy_nhwindow(win);
    ch = '\0';
    if (npick > 0) {
        int (*func)(void) = picks->item.a_nfunc;
        free((genericptr_t) picks);

        if (doit) {
            int ret = (*func)();

            ch = (char) ret;
        } else {
            ch = cmd_from_func(func);
        }
    }
    return ch;
}

static char
here_cmd_menu(boolean doit)
{
    winid win;
    char ch;
    char buf[OBUFSZ];
    schar typ = levl[u.ux][u.uy].typ;
    int npick;
    menu_item *picks = (menu_item *) 0;

    win = create_nhwindow(NHW_MENU);
    start_menu_style(win, GHMENU_STYLE_CHOOSE_COMMAND);

    if (IS_FOUNTAIN(typ) || IS_SINK(typ)) 
    {
        //int ftyp = levl[u.ux][u.uy].subtyp; // (levl[u.ux][u.uy].fountainmask & FOUNTAIN_TYPE_MASK);
        Sprintf(buf, "Drink from the %s", IS_FOUNTAIN(typ) ? get_fountain_name(u.ux, u.uy) : defsyms[S_sink].explanation);
        add_herecmd_menuitem(win, dodrink, buf);
    }
    if (IS_FOUNTAIN(typ))
    {
        //int ftyp = levl[u.ux][u.uy].subtyp; //  (levl[u.ux][u.uy].fountainmask& FOUNTAIN_TYPE_MASK);
        Sprintf(buf, "Dip something into the %s", get_fountain_name(u.ux, u.uy));
        add_herecmd_menuitem(win, dodip, buf);
    }
    if (IS_THRONE(typ))
        add_herecmd_menuitem(win, dosit,
                             "Sit on the throne");

    if ((u.ux == xupstair && u.uy == yupstair)
        || (u.ux == sstairs.sx && u.uy == sstairs.sy && sstairs.up)
        || (u.ux == xupladder && u.uy == yupladder)) 
    {
        Sprintf(buf, "Go up the %s",
                (u.ux == xupladder && u.uy == yupladder)
                ? "ladder" : "stairs");
        add_herecmd_menuitem(win, doup, buf);
    }
    if ((u.ux == xdnstair && u.uy == ydnstair)
        || (u.ux == sstairs.sx && u.uy == sstairs.sy && !sstairs.up)
        || (u.ux == xdnladder && u.uy == ydnladder)) 
    {
        Sprintf(buf, "Go down the %s",
                (u.ux == xdnladder && u.uy == ydnladder)
                ? "ladder" : "stairs");
        add_herecmd_menuitem(win, dodown, buf);
    }
    if (u.usteed)
    { /* another movement choice */
        Sprintf(buf, "Dismount %s",
                x_monnam(u.usteed, ARTICLE_THE, (char *) 0, SUPPRESS_SADDLE, FALSE));
        add_herecmd_menuitem(win, doride, buf);
    }

#if 0
    if (Upolyd) { /* before objects */
        Sprintf(buf, "Use %s special ability",
                s_suffix(mons[u.umonnum].mname));
        add_herecmd_menuitem(win, domonability, buf);
    }
#endif

    struct obj* otmp = level.objects[u.ux][u.uy];
    if (otmp) 
    {
        Sprintf(buf, "Pick up %s", otmp->nexthere ? "items" : doname_with_weight_last(otmp, objects[LOADSTONE].oc_name_known, FALSE, 0));
        add_herecmd_menuitem(win, dopickup, buf);

        if (count_bags_for_stashing(invent, otmp, FALSE, TRUE) > 0)
        {
            Sprintf(buf, "Pick up and auto-stash %s", otmp->nexthere ? "items" : doname_with_weight_last(otmp, objects[LOADSTONE].oc_name_known, FALSE, 0));
            add_herecmd_menuitem(win, doput2bag, buf);
        }
        if (Is_container(otmp)) 
        {
            Sprintf(buf, "Loot %s", doname(otmp));
            add_herecmd_menuitem(win, doloot, buf);
        }
        if (otmp->oclass == FOOD_CLASS) 
        {
            Sprintf(buf, "Eat %s", doname(otmp));
            add_herecmd_menuitem(win, doeat, buf);
        }
    }

    if (invent)
        add_herecmd_menuitem(win, dodrop, "Drop items");

    add_herecmd_menuitem(win, donull, "Rest one turn");
    add_herecmd_menuitem(win, dosearch, "Search around you");
    add_herecmd_menuitem(win, dolook, "Look at what is here");

    end_menu(win, "What do you want to do?");
    npick = select_menu(win, PICK_ONE, &picks);
    destroy_nhwindow(win);
    ch = '\0';
    if (npick > 0) 
    {
        int (*func)(void) = picks->item.a_nfunc;
        free((genericptr_t) picks);

        if (doit) 
        {
            int ret = (*func)();

            ch = (char) ret;
        } 
        else 
        {
            ch = cmd_from_func(func);
        }
    }
    return ch;
}


/* convert a MAP window position into a direction key; the hero's own square means self */
static char
click_to_dirkey(int x, int y)
{
    x -= u.ux;
    y -= u.uy;
    if (!x && !y)
        return Cmd.spkeys[NHKF_GETDIR_SELF];
    /* the nearest of the eight directions */
    if (abs(y) <= (max(0, abs(x) - 1) / 2))
        y = 0;
    if (abs(x) <= (max(0, abs(y) - 1) / 2))
        x = 0;
    return Cmd.dirchars[xytod(sgn(x), sgn(y))];
}

/*
 * convert a MAP window position into a movecmd
 */
const char *
click_to_cmd(int x, int y, int mod)
{
    int dir;
    static char cmd[4];
    cmd[1] = 0;
    int target_x = x;
    int target_y = y;
    memset(cmd, 0, sizeof(cmd));

    char dbgbuf[BUFSZ];
    Sprintf(dbgbuf, "click_to_cmd: x=%d, y=%d, mod=%d, ux=%d, uy=%d, moves=%lld", x, y, mod, u.ux, u.uy, (long long)moves);
    issue_breadcrumb(dbgbuf);

    /* mod can be any value except CLICK_OFF */
    if (mod == CLICK_SECONDARY)
        mod = flags.right_click_command >= CLICK_OFF ? flags.right_click_command : iflags.clicklook ? CLICK_LOOK : CLICK_PRIMARY;
    else if (mod == CLICK_TERTIARY)
        mod = flags.middle_click_command >= CLICK_OFF ? flags.middle_click_command : CLICK_OFF;

    /* Nothing */
    if (mod == CLICK_OFF)
    {
        cmd[0] = '\0';
        return cmd;
    }

    /* Look */
    if (mod == CLICK_LOOK)
    {
        clicklook_cc.x = target_x;
        clicklook_cc.y = target_y;
        cmd[0] = Cmd.spkeys[NHKF_CLICKLOOK];
        return cmd;
    }

    /* Polearm */
    if (mod == CLICK_POLE)
    {
        clickpole_cc.x = target_x;
        clickpole_cc.y = target_y;
        cmd[0] = Cmd.spkeys[NHKF_CLICKPOLE];
        return cmd;
    }

    x -= u.ux;
    y -= u.uy;

    struct monst* mtmp = 0;
    if (isok(target_x, target_y))
    {
        mtmp = m_at(target_x, target_y);
    }

    boolean mon_mimic = FALSE;
    boolean sensed = FALSE;
    if (mtmp)
    {
        mon_mimic = (M_AP_TYPE(mtmp) != M_AP_NOTHING);
        sensed = (mon_mimic && Can_detect_mimic(mtmp));
    }
    boolean is_mtmp_spotted = mtmp && canspotmon(mtmp) && !is_peaceful(mtmp) && !is_tame(mtmp) && (!mon_mimic || sensed);

    /* Cast spell */
    if (mod == CLICK_CAST)
    {
        if (!context.quick_cast_spell_set || context.quick_cast_spell_no < 0 || context.quick_cast_spell_no > MAXSPELL
            || spl_book[context.quick_cast_spell_no].sp_id <= STRANGE_OBJECT || spl_book[context.quick_cast_spell_no].sp_id >= NUM_OBJECTS)
        {
            /* Quick cast handles error messaging */
            cmd[0] = Cmd.spkeys[NHKF_CLICKCAST];
            cmd[1] = '\0';
            return cmd;
        }
        
        int targeting_type = objects[spl_book[context.quick_cast_spell_no].sp_id].oc_dir;
        boolean is_directional = targeting_type > NODIR && targeting_type != TARGETED 
            && spl_book[context.quick_cast_spell_no].sp_id != SPE_METEOR_SWARM; /* This last check to fix this for ongoing games; can be removed later */
        if (!is_directional)
        {
            cmd[0] = Cmd.spkeys[NHKF_CLICKCAST];
            cmd[1] = '\0';
            return cmd;
        }
        else if (abs(x) <= 1 && abs(y) <= 1)
        {
            x = sgn(x), y = sgn(y);
            cmd[0] = Cmd.spkeys[NHKF_CLICKCAST];
            if (!x && !y)
            {
                if (is_corpse_animation_spell((int) spl_book[context.quick_cast_spell_no].sp_id)
                    && sobj_at(CORPSE, u.ux, u.uy))
                    cmd[1] = cmd_from_func(dodown);
                else
                    cmd[1] = Cmd.spkeys[NHKF_GETDIR_SELF];
            }
            else
            {
                dir = xytod(x, y);
                cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
            }
            cmd[2] = '\0';
            return cmd;
        }
        else
        {
            cmd[0] = cmd[1] = '\0';
            if (is_mtmp_spotted)
            {
                const char* spellnam = spl_book[context.quick_cast_spell_no].sp_id > STRANGE_OBJECT ? OBJ_NAME(objects[spl_book[context.quick_cast_spell_no].sp_id]) : "";
                if (!x || !y || abs(x) == abs(y)) /* straight line or diagonal */
                {
                    boolean path_is_clear = clear_path(u.ux, u.uy, target_x, target_y);
                    struct monst* mtmpinway = spotted_linedup_monster_in_way(u.ux, u.uy, target_x, target_y);
                    if (path_is_clear && !mtmpinway)
                    {
                        cmd[0] = Cmd.spkeys[NHKF_CLICKCAST];
                        x = sgn(x), y = sgn(y);
                        dir = xytod(x, y);
                        cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                        cmd[2] = '\0';
                    }
                    else if (!path_is_clear)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot cast \'%s\' at %s; the path to it is not clear.", spellnam, mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                    else if (mtmpinway)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot cast \'%s\' at %s; %s is in the way.", spellnam, mon_nam(mtmp), mon_nam(mtmpinway));
                        cmd[0] = '\0';
                    }
                    else
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot cast \'%s\' at %s; there is something in the way.", spellnam, mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                }
                else
                {
                    play_sfx_sound(SFX_GENERAL_CANNOT);
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot cast \'%s\' at %s; it is not lined up.", spellnam, mon_nam(mtmp));
                    cmd[0] = '\0';
                }
            }
            else
            {
                /* Normal cast */
                if (abs(y) <= (max(0, abs(x) - 1) / 2))
                    y = 0;

                if (abs(x) <= (max(0, abs(y) - 1) / 2))
                    x = 0;

                x = sgn(x), y = sgn(y);
                cmd[0] = Cmd.spkeys[NHKF_CLICKCAST];
                if (!x && !y)
                {
                    cmd[1] = Cmd.spkeys[NHKF_GETDIR_SELF];
                }
                else
                {
                    dir = xytod(x, y);
                    cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                }
                cmd[2] = '\0';
            }
            return cmd;
        }
    }

    /* Zap Wand */
    if (mod == CLICK_ZAP)
    {
        struct obj* obj;
        if (!context.quick_zap_wand_oid || !(obj = o_on_open_inventory(context.quick_zap_wand_oid)))
        {
            /* Quick zap handles error messaging */
            cmd[0] = Cmd.spkeys[NHKF_CLICKZAP];
            cmd[1] = '\0';
            return cmd;
        }

        int targeting_type = objects[obj->otyp].oc_dir;
        boolean is_directional = targeting_type > NODIR && targeting_type != TARGETED;
        if (!is_directional)
        {
            cmd[0] = Cmd.spkeys[NHKF_CLICKZAP];
            cmd[1] = '\0';
            return cmd;
        }
        else if (abs(x) <= 1 && abs(y) <= 1)
        {
            x = sgn(x), y = sgn(y);
            cmd[0] = Cmd.spkeys[NHKF_CLICKZAP];
            if (!x && !y)
            {
                cmd[1] = Cmd.spkeys[NHKF_GETDIR_SELF];
            }
            else
            {
                dir = xytod(x, y);
                cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
            }
            cmd[2] = '\0';
            return cmd;
        }
        else
        {
            cmd[0] = cmd[1] = '\0';
            if (is_mtmp_spotted)
            {
                if (!x || !y || abs(x) == abs(y)) /* straight line or diagonal */
                {
                    boolean path_is_clear = clear_path(u.ux, u.uy, target_x, target_y);
                    struct monst* mtmpinway = spotted_linedup_monster_in_way(u.ux, u.uy, target_x, target_y);
                    if (path_is_clear && !mtmpinway)
                    {
                        cmd[0] = Cmd.spkeys[NHKF_CLICKZAP];
                        x = sgn(x), y = sgn(y);
                        dir = xytod(x, y);
                        cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                        cmd[2] = '\0';
                    }
                    else if (!path_is_clear)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot zap %s at %s; the path to it is not clear.", yname(obj), mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                    else if (mtmpinway)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot zap %s at %s; %s is in the way.", yname(obj), mon_nam(mtmp), mon_nam(mtmpinway));
                        cmd[0] = '\0';
                    }
                    else
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot zap %s at %s; there is something in the way.", yname(obj), mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                }
                else
                {
                    play_sfx_sound(SFX_GENERAL_CANNOT);
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot zap %s at %s; it is not lined up.", yname(obj), mon_nam(mtmp));
                    cmd[0] = '\0';
                }
            }
            else
            {
                /* Normal zap */
                if (abs(y) <= (max(0, abs(x) - 1) / 2))
                    y = 0;

                if (abs(x) <= (max(0, abs(y) - 1) / 2))
                    x = 0;

                x = sgn(x), y = sgn(y);
                cmd[0] = Cmd.spkeys[NHKF_CLICKZAP];
                if (!x && !y)
                {
                    cmd[1] = Cmd.spkeys[NHKF_GETDIR_SELF];
                }
                else
                {
                    dir = xytod(x, y);
                    cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                }
                cmd[2] = '\0';
            }
            return cmd;
        }
    }

    boolean has_launcher = (uwep && is_launcher(uwep));
    boolean has_launcher_and_ammo = (has_launcher && ammo_and_launcher(uquiver, uwep));
    boolean has_swapped_launcher_and_ammo = (uswapwep && is_launcher(uswapwep) && ammo_and_launcher(uquiver, uswapwep));
    boolean has_throwing_weapon_quivered = (uquiver && throwing_weapon(uquiver) && !is_ammo(uquiver));
    boolean cursed_weapon_blocks_swap = (uswapwep && objects[uswapwep->otyp].oc_bimanual) || (uswapwep && uswapwep2 && !flags.swap_rhand_only) ? ((uwep && welded(uwep, &youmonst)) || (uarms && welded(uarms, &youmonst))) : (uwep && welded(uwep, &youmonst));
    boolean use_fire_verb = has_launcher_and_ammo || (iflags.autoswap_launchers && has_swapped_launcher_and_ammo);

    /* Fire a bow */
    if (mod == CLICK_FIRE)
    {
        if (has_launcher || (iflags.autoswap_launchers && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap) || has_throwing_weapon_quivered)
        {
            if (is_mtmp_spotted)
            {
                if (!x || !y || abs(x) == abs(y)) /* straight line or diagonal */
                {
                    boolean path_is_clear = clear_path(u.ux, u.uy, target_x, target_y);
                    struct monst* mtmpinway = spotted_linedup_monster_in_way(u.ux, u.uy, target_x, target_y);
                    if (path_is_clear && !mtmpinway)
                    {
                        if (iflags.autoswap_launchers && !has_launcher && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap)
                        {
                            if (uswapwep && objects[uswapwep->otyp].oc_bimanual)
                                (void)doswapweapon();
                            else
                                (void)doswapweapon_right_or_both();
                        }
                        cmd[0] = Cmd.spkeys[NHKF_CLICKFIRE];
                        x = sgn(x), y = sgn(y);
                        dir = xytod(x, y);
                        cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                        cmd[2] = '\0';
                    }
                    else if (!path_is_clear)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; the path to it is not clear.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                    else if (mtmpinway)
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; %s is in the way.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp), mon_nam(mtmpinway));
                        cmd[0] = '\0';
                    }
                    else
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; there is something in the way.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                }
                else
                {
                    play_sfx_sound(SFX_GENERAL_CANNOT);
                    pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; it is not lined up.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                    cmd[0] = '\0';
                }
            }
            else
            {
                if (iflags.autoswap_launchers && !has_launcher && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap)
                {
                    if (uswapwep && objects[uswapwep->otyp].oc_bimanual)
                        (void)doswapweapon();
                    else
                        (void)doswapweapon_right_or_both();
                }

                if (abs(y) <= (max(0, abs(x) - 1) / 2))
                    y = 0;

                if (abs(x) <= (max(0, abs(y) - 1) / 2))
                    x = 0;

                cmd[0] = Cmd.spkeys[NHKF_CLICKFIRE];
                x = sgn(x), y = sgn(y);
                dir = xytod(x, y);
                cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                cmd[2] = '\0';
            }
        }
        else
        {
            play_sfx_sound(SFX_GENERAL_CANNOT);
            if (iflags.autoswap_launchers && has_swapped_launcher_and_ammo) /* Cursed weapon blocks swap */
                pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot swap your weapons to %s; a cursed item blocks the swap.", "fire");
            else
                pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s; you have no throwing weapons quivered.", "throw");
            cmd[0] = '\0';
        }
        return cmd;
    }

    /* Travel, move, or attack */
    if (flags.travelcmd)
    {
        if (abs(x) <= 1 && abs(y) <= 1)
        {
            x = sgn(x), y = sgn(y);
        }
        else if (mod == CLICK_MOVE)
        {
            if (abs(y) <= (max(0, abs(x) - 1) / 2))
                y = 0;

            if (abs(x) <= (max(0, abs(y) - 1) / 2))
                x = 0;
            
            x = sgn(x), y = sgn(y);
        }
        else 
        {
            if (is_mtmp_spotted)
            {
                int distance2 = distu(target_x, target_y);
                boolean can_fire = iflags.clickfire && distance2 > 2 &&
                    (has_launcher || (iflags.autoswap_launchers && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap) || has_throwing_weapon_quivered);
                boolean can_fire2 = iflags.clickfire && distance2 > 2 &&
                    (has_launcher_and_ammo || (iflags.autoswap_launchers && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap) || has_throwing_weapon_quivered);
                boolean straight_or_diagonal = !x || !y || abs(x) == abs(y);
                boolean path_data_set = FALSE;
                boolean path_is_clear = FALSE;
                struct monst* mtmpinway = FALSE;

                if (iflags.clickpole && distance2 > 2)
                {
                    if (iflags.autoswap_polearms)
                    {
                        boolean has_already_wielded_pole = uwep && is_appliable_pole_type_weapon(uwep);
                        boolean already_wielded_pole_inrange = FALSE;
                        if (has_already_wielded_pole)
                        {
                            int max_range = 2, min_range = 1;
                            get_pole_type_weapon_min_max_distances(uwep, &youmonst, &min_range, &max_range);
                            if (distance2 >= min_range && distance2 <= max_range)
                                already_wielded_pole_inrange = TRUE;
                        }
                        if (!has_already_wielded_pole || !already_wielded_pole_inrange)
                        {
                            if (uswapwep && is_appliable_pole_type_weapon(uswapwep))
                            {
                                boolean swapped_pole_inrange = FALSE;
                                boolean swapped_too_far = FALSE;
                                int max_range = 2, min_range = 1;
                                get_pole_type_weapon_min_max_distances(uswapwep, &youmonst, &min_range, &max_range);
                                if (distance2 >= min_range && distance2 <= max_range)
                                    swapped_pole_inrange = TRUE;
                                else
                                    swapped_too_far = distance2 > max_range;

                                if (swapped_pole_inrange && !cursed_weapon_blocks_swap)
                                {
                                    boolean doswap; /* Check that you could not fire instead */
                                    if (!can_fire2 || !straight_or_diagonal)
                                    {
                                        doswap = TRUE;
                                    }
                                    else
                                    {
                                        path_is_clear = clear_path(u.ux, u.uy, target_x, target_y);
                                        mtmpinway = spotted_linedup_monster_in_way(u.ux, u.uy, target_x, target_y);
                                        path_data_set = TRUE;
                                        doswap = !path_is_clear || mtmpinway;
                                    }

                                    if (doswap)
                                    {
                                        if (uswapwep && objects[uswapwep->otyp].oc_bimanual)
                                            (void)doswapweapon();
                                        else
                                            (void)doswapweapon_right_or_both();
                                    }
                                }
                                else
                                {
                                    if (!can_fire2)
                                    {
                                        if (!swapped_pole_inrange)
                                        {
                                            play_sfx_sound(SFX_GENERAL_CANNOT);
                                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot swap and hit %s with %s; it is too %s.", mon_nam(mtmp), yname(uswapwep), swapped_too_far ? "far" : "close");
                                            cmd[0] = '\0';
                                            return cmd;
                                        }
                                        else if (cursed_weapon_blocks_swap)
                                        {
                                            play_sfx_sound(SFX_GENERAL_CANNOT);
                                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot swap and hit %s with %s; a cursed weapon blocks swapping.", mon_nam(mtmp), yname(uswapwep));
                                            cmd[0] = '\0';
                                            return cmd;
                                        }
                                    }
                                    else
                                    {
                                        if (!straight_or_diagonal)
                                        {
                                            if (!swapped_pole_inrange)
                                            {
                                                play_sfx_sound(SFX_GENERAL_CANNOT);
                                                pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot swap and hit %s with %s; it is too %s. Nor is it lined up for %s.", mon_nam(mtmp), yname(uswapwep), swapped_too_far ? "far" : "close", use_fire_verb ? "firing" : "throwing");
                                                cmd[0] = '\0';
                                                return cmd;
                                            }
                                            else if (cursed_weapon_blocks_swap)
                                            {
                                                play_sfx_sound(SFX_GENERAL_CANNOT);
                                                pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot swap and hit %s with %s; a cursed weapon blocks swapping. Nor is it lined up for %s.", mon_nam(mtmp), yname(uswapwep), use_fire_verb ? "firing" : "throwing");
                                                cmd[0] = '\0';
                                                return cmd;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    /* Polearm */
                    if (uwep && is_appliable_pole_type_weapon(uwep))
                    {
                        boolean pole_inrange = FALSE;
                        boolean too_far = FALSE;
                        int max_range = 2, min_range = 1;
                        get_pole_type_weapon_min_max_distances(uwep, &youmonst, &min_range, &max_range);
                        if (distance2 >= min_range && distance2 <= max_range)
                            pole_inrange = TRUE;
                        else
                            too_far = distance2 > max_range;

                        if (pole_inrange)
                        {
                            clickpole_cc.x = target_x;
                            clickpole_cc.y = target_y;
                            cmd[0] = Cmd.spkeys[NHKF_CLICKPOLE];
                            return cmd;
                        }
                        else if (!can_fire2)
                        {
                            play_sfx_sound(SFX_GENERAL_CANNOT);
                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot hit %s with %s; it is too %s.", mon_nam(mtmp), yname(uwep), too_far ? "far" : "close");
                            cmd[0] = '\0';
                            return cmd;
                        }
                    }
                }

                if (can_fire)
                {
                    if (straight_or_diagonal) /* straight line or diagonal */
                    {
                        if (!path_data_set)
                        {
                            path_is_clear = clear_path(u.ux, u.uy, target_x, target_y);
                            mtmpinway = spotted_linedup_monster_in_way(u.ux, u.uy, target_x, target_y);
                            path_data_set = TRUE;
                        }
                        if (path_is_clear && !mtmpinway)
                        {
                            if (iflags.autoswap_launchers && !has_launcher && has_swapped_launcher_and_ammo && !cursed_weapon_blocks_swap)
                            {
                                if(uswapwep && objects[uswapwep->otyp].oc_bimanual)
                                    (void)doswapweapon();
                                else
                                    (void)doswapweapon_right_or_both();
                            }
                            cmd[0] = Cmd.spkeys[NHKF_CLICKFIRE];
                            x = sgn(x), y = sgn(y);
                            dir = xytod(x, y);
                            cmd[1] = dir >= 0 ? Cmd.dirchars[dir] : '\0';
                            cmd[2] = '\0';
                        }
                        else if(!path_is_clear)
                        {
                            play_sfx_sound(SFX_GENERAL_CANNOT);
                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; the path to it is not clear.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                            cmd[0] = '\0';
                        }
                        else if (mtmpinway)
                        {
                            play_sfx_sound(SFX_GENERAL_CANNOT);
                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; %s is in the way.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp), mon_nam(mtmpinway));
                            cmd[0] = '\0';
                        }
                        else
                        {
                            play_sfx_sound(SFX_GENERAL_CANNOT);
                            pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; there is something in the way.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                            cmd[0] = '\0';
                        }
                    }
                    else
                    {
                        play_sfx_sound(SFX_GENERAL_CANNOT);
                        pline_ex(ATR_NONE, CLR_MSG_FAIL, "You cannot %s at %s; it is not lined up.", use_fire_verb ? "fire" : "throw", mon_nam(mtmp));
                        cmd[0] = '\0';
                    }
                }
                else
                {
                    u.tx = target_x;
                    u.ty = target_y;
                    cmd[0] = Cmd.spkeys[NHKF_TRAVEL_ATTACK];
                }
            }
            else
            {
                /* Normal travel */
                u.tx = target_x;
                u.ty = target_y;
                //struct obj* otmp = 0;
                cmd[0] = Cmd.spkeys[NHKF_TRAVEL_WALK];
            }
            return cmd;
        }

        if (x == 0 && y == 0)
        {
            if (!flags.self_click_action)
            {
                cmd[0] = '\0';
                return cmd;
            }

            if (u.uswallow)
            {
                cmd[0] = '\0';
                return cmd;
            }

            if (iflags.herecmd_menu) 
            {
                cmd[0] = here_cmd_menu(FALSE);
                return cmd;
            }

            /* here */
            if (IS_FOUNTAIN(levl[u.ux][u.uy].typ)
                || IS_SINK(levl[u.ux][u.uy].typ)) 
            {
                cmd[0] = cmd_from_func(mod == CLICK_PRIMARY || mod == CLICK_MOVE ? dodrink : dodip);
                return cmd;
            } 
            else if (IS_THRONE(levl[u.ux][u.uy].typ)) 
            {
                cmd[0] = cmd_from_func(dosit);
                return cmd;
            } 
            else if ((u.ux == xupstair && u.uy == yupstair)
                       || (u.ux == sstairs.sx && u.uy == sstairs.sy
                           && sstairs.up)
                       || (u.ux == xupladder && u.uy == yupladder)) 
            {
                cmd[0] = cmd_from_func(doup);
                return cmd;
            } 
            else if ((u.ux == xdnstair && u.uy == ydnstair)
                       || (u.ux == sstairs.sx && u.uy == sstairs.sy
                           && !sstairs.up)
                       || (u.ux == xdnladder && u.uy == ydnladder)) 
            {
                cmd[0] = cmd_from_func(dodown);
                return cmd;
            } 
            else if (OBJ_AT(u.ux, u.uy)) 
            {
                cmd[0] = cmd_from_func(Is_container(level.objects[u.ux][u.uy])
                                       ? doloot : dopickup);
                return cmd;
            }
            else 
            {
                cmd[0] = cmd_from_func(donull); /* just rest */
                return cmd;
            }
        }

        /* directional commands */

        dir = xytod(x, y);

        if (!u.uswallow && isok(u.ux + x, u.uy + y) && !m_at(u.ux + x, u.uy + y)
            && !test_move(u.ux, u.uy, x, y, TEST_MOVE)) 
        {
            cmd[1] = Cmd.dirchars[dir];
            cmd[2] = '\0';
            if (iflags.herecmd_menu)
            {
                cmd[0] = there_cmd_menu(FALSE, u.ux + x, u.uy + y);
                if (cmd[0] == '\0')
                    cmd[1] = '\0';
                return cmd;
            }

            if (IS_DOOR(levl[u.ux + x][u.uy + y].typ))
            {
                /* slight assistance to the player: choose kick/open for them
                    */
                struct rm* door = &levl[u.ux + x][u.uy + y];
                boolean has_fitting_key = FALSE;
                if (flags.autounlock)
                {
                    struct obj* carried_key = carrying_fitting_unlocking_tool_for_door(door);
                    if (carried_key)
                    {
                        has_fitting_key = TRUE;
                    }
                }
                if (door->doormask & D_LOCKED)
                {
                    if (has_fitting_key || !is_levl_click_kick_ok(door) || u.usteed)
                    {
                        if (!is_levl_click_kick_ok(door) && !u.usteed)
                            context.click_kick_query = 1;

                        cmd[0] = cmd_from_func(doopen);
                    }
                    else
                        cmd[0] = cmd_from_func(dokick);
                    return cmd;
                }
                if (door->doormask & D_CLOSED)
                {
                    cmd[0] = cmd_from_func(doopen);
                    return cmd;
                }
            }
            if (levl[u.ux + x][u.uy + y].typ <= SCORR)
            {
                cmd[0] = cmd_from_func(dosearch);
                cmd[1] = 0;
                return cmd;
            }
        }
    } 
    else 
    {
        /* convert without using floating point, allowing sloppy clicking */
        if (x > 2 * abs(y))
            x = 1, y = 0;
        else if (y > 2 * abs(x))
            x = 0, y = 1;
        else if (x < -2 * abs(y))
            x = -1, y = 0;
        else if (y < -2 * abs(x))
            x = 0, y = -1;
        else
            x = sgn(x), y = sgn(y);

        if (x == 0 && y == 0) 
        {
            /* map click on player to "rest" command */
            if (flags.self_click_action)
                cmd[0] = cmd_from_func(donull);
            else
                cmd[0] = '\0';
            return cmd;
        }
        dir = xytod(x, y);
    }

    /* move, attack, etc. */
    cmd[1] = '\0';
    if (mod == CLICK_PRIMARY || mod == CLICK_MOVE) 
    {
        cmd[0] = Cmd.dirchars[dir];
    } 
    else 
    {
        cmd[0] = (Cmd.num_pad
                     ? M(Cmd.dirchars[dir])
                     : (Cmd.dirchars[dir] - 'a' + 'A')); /* run command */
    }

    return cmd;
}

/*
 * Parameters:
 *   historical: whether to include in message history: True => yes
 */
char
get_count(char *allowchars, char inkey, int64_t maxcount, int64_t *count, boolean historical)
{
    char qbuf[QBUFSZ];
    int key;
    int64_t cnt = 0L;
    boolean backspaced = FALSE;
    /* this should be done in port code so that we have erase_char
       and kill_char available; we can at least fake erase_char */
#define STANDBY_erase_char '\177'

    for (;;) {
        if (inkey) {
            key = inkey;
            inkey = '\0';
        } else
            key = readchar();

        if (digit(key)) {
            cnt = 10L * cnt + (int64_t) (key - '0');
            if (cnt < 0)
                cnt = 0;
            else if (maxcount > 0 && cnt > maxcount)
                cnt = maxcount;
        } else if (cnt && (key == '\b' || key == STANDBY_erase_char)) {
            cnt = cnt / 10;
            backspaced = TRUE;
        } else if (key == Cmd.spkeys[NHKF_ESC]) {
            break;
        } else if (!allowchars || index(allowchars, key)) {
            *count = cnt;
            break;
        }

        if (cnt > 9 || backspaced) {
            clear_nhwindow(WIN_MESSAGE);
            if (backspaced && !cnt) {
                Sprintf(qbuf, "Count: ");
            } else {
                Sprintf(qbuf, "Count: %lld", (long long)cnt);
                backspaced = FALSE;
            }
            custompline(SUPPRESS_HISTORY, "%s", qbuf);
            mark_synch();
        }
    }

    if (historical) {
        Sprintf(qbuf, "Count: %lld ", (long long)*count);
        (void) key2txt((uchar) key, eos(qbuf));
        putmsghistory(qbuf, FALSE);
    }

    return key;
}


static char *
parse(void)
{
#ifdef LINT /* static char in_line[COLNO]; */
    char in_line[COLNO];
#else
    static char in_line[COLNO];
#endif
    /*register int*/ char foo = 0;

    iflags.in_parse = TRUE;
    multi = 0;
    context.move = 1;
    flush_screen(1); /* Flush screen buffer. Put the cursor on the hero. */
    maybe_post_crash_context();
    /* What a plain step in each direction would meet, for this command's key from the GUI's controller */
    if (!in_doagain)
        report_step_neighbors();

#ifdef ALTMETA
    alt_esc = iflags.altmeta; /* readchar() hack */
#endif
    escape_sequence_key_start_allowed = 1;

    if ((!Cmd.num_pad && !Cmd.gnh_layout) || ((foo = readchar()) != 0 && (foo == Cmd.spkeys[NHKF_COUNT] || foo == Cmd.spkeys[NHKF_COUNT2]))) 
    {
        int64_t tmpmulti = (int64_t)multi;
        foo = get_count((char *) 0, '\0', LARGEST_INT, &tmpmulti, FALSE);
        last_multi = multi = (int)tmpmulti;
    }
#ifdef ALTMETA
    alt_esc = FALSE; /* readchar() reset */
#endif
    escape_sequence_key_start_allowed = 0;

    if (iflags.debug_fuzzer /* if fuzzing, override '!' and ^Z */
        && (Cmd.commands[foo & 0x0ff]
            && (Cmd.commands[foo & 0x0ff]->ef_funct == dosuspend_core
                || Cmd.commands[foo & 0x0ff]->ef_funct == dosh_core)))
        foo = Cmd.spkeys[NHKF_ESC];

    if (foo == Cmd.spkeys[NHKF_ESC]) 
    { /* esc cancels count (TH) */
        clear_nhwindow(WIN_MESSAGE);
        multi = last_multi = 0;
    }
    else if (foo == Cmd.spkeys[NHKF_DOAGAIN] || foo == Cmd.spkeys[NHKF_DOAGAIN2] || in_doagain) {
        multi = last_multi;
    }
    else
    {
        const struct ext_func_tab *ft = Cmd.commands[foo & 0x0ff];

        /* #face leaves the repeat key's command and count as they are */
        if (!(ft && ft->ef_funct == doface))
        {
            last_multi = multi;
            if (!(foo == ' ' && !flags.rest_on_space) && foo != 13)
            {
                savech(0); /* reset input queue */
                savech((char)foo);
            }
        }
    }

    if (multi) {
        multi--;
        save_cm = in_line;
    } else {
        save_cm = (char *) 0;
    }
    /* in 3.4.3 this was in rhack(), where it was too late to handle M-5 */
    if (Cmd.pcHack_compat) {
        /* This handles very old inconsistent DOS/Windows behaviour
           in a different way: earlier, the keyboard handler mapped
           these, which caused counts to be strange when entered
           from the number pad. Now do not map them until here. */
        switch (foo) {
        case (char)'5':
            foo = Cmd.spkeys[NHKF_RUSH];
            break;
        case (char)M('5'):
            foo = Cmd.spkeys[NHKF_RUN];
            break;
        case (char)M('0'):
            foo = Cmd.spkeys[NHKF_DOINV];
            break;
        default:
            break; /* as is */
        }
    }

    in_line[0] = foo;
    in_line[1] = '\0';
    if (prefix_cmd(foo)) {
        escape_sequence_key_start_allowed = 1;
        foo = readchar();
        escape_sequence_key_start_allowed = 0;
        savech((char) foo);
        in_line[1] = foo;
        in_line[2] = 0;
    }
    clear_nhwindow(WIN_MESSAGE);

    iflags.in_parse = FALSE;
    return in_line;
}

#ifdef HANGUPHANDLING
/* some very old systems, or descendents of such systems, expect signal
   handlers to have return type `int', but they don't actually inspect
   the return value so we should be safe using `void' unconditionally */
/*ARGUSED*/
void
hangup(int sig_unused UNUSED) /* called as signal() handler, so sent at least one arg */
{
    if (program_state.exiting)
        program_state.in_moveloop = 0;
    nhwindows_hangup();
#ifdef SAFERHANGUP
    /* When using SAFERHANGUP, the done_hup flag it tested in rhack
       and a couple of other places; actual hangup handling occurs then.
       This is 'safer' because it disallows certain cheats and also
       protects against losing objects in the process of being thrown,
       but also potentially riskier because the disconnected program
       must continue running longer before attempting a hangup save. */
    program_state.done_hup++;
    /* defer hangup iff game appears to be in progress */
    if (program_state.in_moveloop && program_state.something_worth_saving)
        return;
#endif /* SAFERHANGUP */
    end_of_input();
}

void
end_of_input(void)
{
#ifdef NOSAVEONHANGUP
#ifdef INSURANCE
    if (flags.ins_chkpt && program_state.something_worth_saving)
        program_statue.preserve_locks = 1; /* keep files for recovery */
#endif
    program_state.something_worth_saving = 0; /* don't save */
#endif

#ifndef SAFERHANGUP
    if (!program_state.done_hup++)
#endif
        if (program_state.something_worth_saving)
        {
            issue_breadcrumb("end_of_input: Saving");
            int saveres = dosave0(TRUE);
            issue_breadcrumb2("end_of_input: Saved", saveres);
        }
    if (iflags.window_inited)
        exit_nhwindows((char *) 0);
    clearlocks();
    nh_terminate(EXIT_SUCCESS);
    /*NOTREACHED*/ /* not necessarily true for vms... */
    return;
}
#endif /* HANGUPHANDLING */

char
readchar(void)
{
    int sym;
    int x = u.ux, y = u.uy, mod = 0;

    if (iflags.debug_fuzzer)
        return randomkey();
    if (*readchar_queue)
        sym = *readchar_queue++;
    else if (in_doagain)
        sym = pgetchar();
    else
    {
        /* a map click gives a command or a direction; it does not answer any other question */
        do
        {
            sym = nh_poskey(&x, &y, &mod);
        } while (sym == 0 && !iflags.in_parse && !iflags.in_getdir);
    }

#ifdef NR_OF_EOFS
    if (sym == EOF) {
        int cnt = NR_OF_EOFS;
        /*
         * Some SYSV systems seem to return EOFs for various reasons
         * (?like when one hits break or for interrupted systemcalls?),
         * and we must see several before we quit.
         */
        do {
            clearerr(stdin); /* omit if clearerr is undefined */
            sym = pgetchar();
        } while (--cnt && sym == EOF);
    }
#endif /* NR_OF_EOFS */

    if (sym == EOF) {
#ifdef HANGUPHANDLING
        hangup(0); /* call end_of_input() or set program_state.done_hup */
#endif
        sym = '\033';
#ifdef ALTMETA
    }
    else if (sym == '\033' && alt_esc) {
        /* iflags.altmeta: treat two character ``ESC c'' as single `M-c' */
        sym = *readchar_queue ? *readchar_queue++ : pgetchar();
        if (sym == EOF || sym == 0)
            sym = '\033';
#ifdef UNIX
        else if (sym == 91 && tty_arrow_key_support_enabled())
            goto sym91here;
#endif
        else if (sym != '\033')
            sym |= 0200; /* force 8th bit on */
#endif /*ALTMETA*/

#ifdef UNIX
    } else if (sym == '\033' && tty_arrow_key_support_enabled()) {
        sym = *readchar_queue ? *readchar_queue++ : pgetchar();
        if (sym == EOF || sym == 0 || sym == '\033')
            sym = '\033';
        else if (sym == 91)
        {
        sym91here:
            sym = *readchar_queue ? *readchar_queue++ : pgetchar();
            switch (sym)
            {
            case 0: /* Alt+[ */
                sym = '['; //91
                sym |= 0200; /* force 8th bit on */
                break;
            case 65:
                sym = Cmd.move_N;
                break;
            case 66:
                sym = Cmd.move_S;
                break;
            case 67:
                sym = Cmd.move_E;
                break;
            case 68:
                sym = Cmd.move_W;
                break;
            default:
                sym = '\033';
                break;
            }
        }
        else
        {
            /* Extra handling here, but currently they all give ESC */
            sym = '\033';
        }
#endif
    } else if (sym == 0 && iflags.in_getdir) {
        /* click event while a direction is asked */
        sym = click_to_dirkey(x, y);
    } else if (sym == 0) {
        /* click event */
        readchar_queue = click_to_cmd(x, y, mod);
        sym = *readchar_queue++;
    }
    return (char) sym;
}

/* '_' command, #travel, via keyboard rather than mouse click */
static int
dotravel(void)
{
    static char cmd[2];
    coord cc;

    /* [FIXME?  Supporting the ability to disable traveling via mouse
       click makes some sense, depending upon overall mouse usage.
       Disabling '_' on a user by user basis makes no sense at all since
       even if it is typed by accident, aborting when picking a target
       destination is trivial.  Travel via mouse predates travel via '_',
       and this use of OPTION=!travel is probably just a mistake....] */
    if (!flags.travelcmd)
        return 0;

    cmd[1] = 0;
    cc.x = iflags.travelcc.x;
    cc.y = iflags.travelcc.y;
    if (cc.x == 0 && cc.y == 0) {
        /* No cached destination, start attempt from current position */
        cc.x = u.ux;
        cc.y = u.uy;
    }
    iflags.getloc_travelmode = TRUE;
    if (iflags.menu_requested) {
        int gf = iflags.getloc_filter;
        iflags.getloc_filter = GFILTER_VIEW;
        if (!getpos_menu(&cc, GLOC_INTERESTING)) {
            iflags.getloc_filter = gf;
            iflags.getloc_travelmode = FALSE;
            return 0;
        }
        iflags.getloc_filter = gf;
    } else {
        pline("Where do you want to travel to?");
        if (getpos(&cc, TRUE, "the desired destination", CURSOR_STYLE_TRAVEL_CURSOR) < 0) {
            /* user pressed ESC */
            iflags.getloc_travelmode = FALSE;
            return 0;
        }
    }
    iflags.getloc_travelmode = FALSE;
    iflags.travelcc.x = u.tx = cc.x;
    iflags.travelcc.y = u.ty = cc.y;
    cmd[0] = Cmd.spkeys[NHKF_TRAVEL];
    readchar_queue = cmd;
    return 0;
}

/*
 * Parameters:
 *   ynflags: 1 means use upper side for half-sized tile
 */
/*
 *   Parameter validator for generic yes/no function to prevent
 *   the core from sending too long a prompt string to the
 *   window port causing a buffer overflow there.
 */
char
yn_function_core(int style, int attr, int color, int glyph, const char *title, const char *query, const char *resp, char def, const char *resp_desc, const char *introline, uint64_t ynflags)
{
    char res, qbuf[QBUFSZ];
#if defined(DUMPLOG) || defined(DUMPHTML)
    extern unsigned saved_pline_index; /* pline.c */
    unsigned idx = saved_pline_index;
    /* buffer to hold query+space+formatted_single_char_response */
    char dumplog_buf[QBUFSZ + 1 + 15]; /* [QBUFSZ+1+7] should suffice */
#endif

    issue_breadcrumb3(query ? query : "yn_function_core: no query", (int)def, (int)moves);

    iflags.last_msg = PLNMSG_UNKNOWN; /* most recent pline is clobbered */

    /* maximum acceptable length is QBUFSZ-1 */
    if (query && strlen(query) >= QBUFSZ) 
    {
        /* caller shouldn't have passed anything this long */
        paniclog("Query truncated: ", query);
        Strncpy(qbuf, query, QBUFSZ - 1 - 3);
        Strcpy(&qbuf[QBUFSZ - 1 - 3], "...");
        query = qbuf;
    }
    res = (*windowprocs.win_yn_function_ex)(style, attr, color, glyph, title, query, resp, def, resp_desc, introline, ynflags);
#if defined(DUMPLOG) || defined(DUMPHTML)
    if (idx == saved_pline_index) 
    {
        /* when idx is still the same as saved_pline_index, the interface
           didn't put the prompt into saved_plines[]; we put a simplified
           version in there now (without response choices or default) */
        Sprintf(dumplog_buf, "%s ", query ? query : "null query");
        (void) key2txt((uchar) res, eos(dumplog_buf));
        dumplogmsg(dumplog_buf, (char*)0, (char*)0, attr, color);
    }
#endif
    return res;
}

char
yn_function(const char *query, const char *resp, char def, const char *resp_desc)
{
    return yn_function_core(YN_STYLE_GENERAL, ATR_NONE, NO_COLOR, NO_GLYPH, (const char*)0, query, resp, def, resp_desc, (const char*)0, 0UL);
}

char
yn_function_end(const char *query, const char *resp, char def, const char *resp_desc)
{
    return yn_function_core(YN_STYLE_END, ATR_NONE, NO_COLOR, NO_GLYPH, (const char*)0, query, resp, def, resp_desc, (const char*)0, 0UL);
}

char
yn_function_mon(struct monst *mtmp, const char *query, const char *chars, char def, const char *descs)
{
    if (!mtmp)
        return yn_query(query);

    int glyph = any_mon_to_glyph(mtmp, rn2_on_display_rng);
    char namebuf[BUFSZ];
    strcpy_capitalized_for_title(namebuf, Monnam(mtmp));

    return yn_function_core(YN_STYLE_MONSTER_QUESTION, ATR_NONE, NO_COLOR, glyph, namebuf, query, chars, def, descs, (const char*)0, 0UL);
}

char
yn_query_mon(struct monst *mtmp, const char *query)
{
    return yn_function_mon(mtmp, query, ynchars, 'n', yndescs);
}

char
ynq_mon(struct monst *mtmp, const char *query)
{
    return yn_function_mon(mtmp, query, ynqchars, 'q', ynqdescs);
}

char
ynaq_mon(struct monst *mtmp, const char *query)
{
    return yn_function_mon(mtmp, query, ynaqchars, 'q', ynaqdescs);
}

/* for paranoid_confirm:quit,die,attack prompting */
boolean
paranoid_query(boolean be_paranoid, const char *prompt)
{
    return paranoid_query_ex(ATR_NONE, CLR_MSG_WARNING, be_paranoid, (char*)0, prompt);
}

/* for paranoid_confirm:quit,die,attack prompting */
boolean
paranoid_query_ex(int attr, int color, boolean be_paranoid, const char *title, const char *prompt)
{
    boolean confirmed_ok;

    /* when paranoid, player must respond with "yes" rather than just 'y'
       to give the go-ahead for this query; default is "no" unless the
       ParanoidConfirm flag is set in which case there's no default */
    if (be_paranoid) {
        char qbuf[OBUFSZ + BUFSZ], ans[BUFSZ] = DUMMY;
        const char *promptprefix = "", *responsetype = ParanoidConfirm
                                                           ? "(yes|no)"
                                                           : "(yes) [no]";
        int trylimit = 6; /* 1 normal, 5 more with "Yes or No:" prefix */

        /* in addition to being paranoid about this particular
           query, we might be even more paranoid about all paranoia
           responses (ie, ParanoidConfirm is set) in which case we
           require "no" to reject in addition to "yes" to confirm
           (except we won't loop if response is ESC; it means no) */
        do {
            Sprintf(qbuf, "%s%s", promptprefix, prompt);
            getlin_ex(GETLINE_PARANOID, attr, color, qbuf, ans, (char*)0, responsetype, (char*)0);
            (void) mungspaces(ans);
            confirmed_ok = !strcmpi(ans, "yes");
            if (confirmed_ok || *ans == '\033')
                break;
            promptprefix = "\"Yes\" or \"No\": ";
        } while (ParanoidConfirm && strcmpi(ans, "no") && --trylimit);
    } else
        confirmed_ok = (yn_query_ex(attr, color, title, prompt) == 'y');

    return confirmed_ok;
}

/* ^Z command, #suspend */
static int
dosuspend_core(void)
{
#if defined(SUSPEND) && !defined(GNH_MOBILE)
    /* Does current window system support suspend? */
    if ((*windowprocs.win_can_suspend)()) {
        /* NB: SYSCF SHELLERS handled in port code. */
        dosuspend();
    } else
#endif
        Norep(cmdnotavail, "#suspend");
    return 0;
}

/* '!' command, #shell */
static int
dosh_core(void)
{
#ifdef SHELL
    /* access restrictions, if any, are handled in port code */
    dosh();
#else
    Norep(cmdnotavail, "#shell");
#endif
    return 0;
}


int
dozoomnormal(void)
{
    issue_simple_gui_command(GUI_CMD_ZOOM_NORMAL);
    stretch_window();
    return 0;
}

int
dozoomin(void)
{
    issue_simple_gui_command(GUI_CMD_ZOOM_IN);
    stretch_window();
    return 0;
}

int
dozoomout(void)
{
    issue_simple_gui_command(GUI_CMD_ZOOM_OUT);
    stretch_window();
    return 0;
}

int
dozoommini(void)
{
    issue_simple_gui_command(GUI_CMD_ZOOM_MINI);
    stretch_window();
    return 0;
}

int
dozoomhalf(void)
{
    issue_simple_gui_command(GUI_CMD_ZOOM_HALF);
    stretch_window();
    return 0;
}

void
zoomtoscale(double scale)
{
    issue_gui_command(GUI_CMD_ZOOM_TO_SCALE, (int)(scale * 10000), 0, (char*)0);
    stretch_window();
}

int
doviewpet(void)
{
    if (context.view_pet_mid > 0)
    {
        struct monst* mtmp;
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
        {
            if (mtmp->m_id == context.view_pet_mid && !DEADMONSTER(mtmp) && is_tame(mtmp))
            {
                if (abs(mtmp->mx - u.ux) <= 1 && abs(mtmp->my - u.uy) <= 1 && !mtmp->meating && mon_can_move(mtmp))
                    return dochatmon(mtmp);
                else
                {
                    int res = doviewpetstatistics(mtmp);
                    //if (!res)
                    //    issue_gui_command(GUI_CMD_COLLECT_GARBAGE, 1, 0, (char*)0);
                    return res;
                }
            }
        }
    }

    return 0;
}


static int
dolight(void)
{
    if (get_location_light_range(u.ux, u.uy) != 0)
    {
        if (!is_levl_lamplit(&levl[u.ux][u.uy]))
        {
            char qbuf[BUFSZ];
            if (levl[u.ux][u.uy].typ == ALTAR)
                Sprintf(qbuf, "The fires on the %s are unlit here. Light them up?", dfeature_at(u.ux, u.uy));
            else
               Sprintf(qbuf, "There is an unlit %s here. Light it up?", dfeature_at(u.ux, u.uy));

            char ans = yn_query(qbuf);
            if (ans == 'y')
            {
                play_simple_location_sound(u.ux, u.uy, LOCATION_SOUND_TYPE_APPLY);
                maybe_create_location_light_source(u.ux, u.uy);
                newsym(u.ux, u.uy);
                return 1;
            }
        }
        else
        {
            char qbuf[BUFSZ];

            if (levl[u.ux][u.uy].typ == ALTAR)
                Sprintf(qbuf, "The fires on the %s are lit here. Snuff them out?", dfeature_at(u.ux, u.uy));
            else
                Sprintf(qbuf, "There is a lit %s here. Snuff it out?", dfeature_at(u.ux, u.uy));

            char ans = yn_query(qbuf);
            if (ans == 'y')
            {
                debugprint("dolight1");
                set_levl_lamplit(&levl[u.ux][u.uy], FALSE);
                del_light_source(LS_LOCATION, xy_to_any(u.ux, u.uy));
                newsym(u.ux, u.uy);
                play_simple_location_sound(u.ux, u.uy, LOCATION_SOUND_TYPE_APPLY2);
                return 1;
            }
        }
    }
    else if(OBJ_AT(u.ux, u.uy))
    {
        struct obj* otmp;
        char qbuf[QBUFSZ];
        char c;
        int cnt = 0;

        for (otmp = level.objects[u.ux][u.uy]; otmp; otmp = otmp->nexthere)
            if (is_obj_ignitable(otmp))
                cnt++;

        if (cnt > 0)
        {
            c = 'y';
            if (cnt > 1)
            {
                Sprintf(qbuf, "There are several ignitable objects here. Do you want to light them up or snuff them out?");
                c = yn_function(qbuf, ynqchars, 'n', ynqdescs);
            }

            if (c == 'q')
                return  FALSE;
            else if (c == 'y')
            {
                for (otmp = level.objects[u.ux][u.uy]; otmp; otmp = otmp->nexthere)
                {
                    if (is_obj_ignitable(otmp))
                    {
                        char qsfx[QBUFSZ];
                        boolean one = (otmp->quan == 1L);
                        boolean snuffout = (is_obj_lamplit(otmp));

                        /* "There is <an object> here; <verb> it?" or
                            "There are <N objects> here; <verb> one?" */

                        Sprintf(qbuf, "There %s ", otense(otmp, "are"));
                        Sprintf(qsfx, " here; %s %s %s?", snuffout ? "snuff" : "light", one ? "it" : "them", snuffout ? "out" : "up");

                        (void)safe_qbuf(qbuf, qbuf, qsfx, otmp, doname_in_text, ansimpleoname,
                            one ? something : (const char*)"things");

                        if ((c = yn_function(qbuf, ynqchars, 'n', ynqdescs)) == 'y')
                        {
                            if (is_candle(otmp))
                                return use_candle(&otmp);
                            else if (is_torch(otmp))
                                return use_torch(&otmp);
                            else if (is_obj_candelabrum(otmp))
                                use_candelabrum(otmp);
                            else if (otmp->otyp == POT_OIL)
                                light_cocktail(&otmp);
                            else
                                use_lamp(otmp);
                            return TRUE;
                        }
                        else if (c == 'q')
                            return FALSE;
                    }
                }
            }
        }
    }


    /* Light in a direction */
    coord cc;
    if (!get_adjacent_loc((char*)0, (char*)0, u.ux, u.uy, &cc, "Light", (const char *) 0))
        return 0;

    if (get_location_light_range(cc.x, cc.y) != 0)
    {
        char ebuf[BUFSZ];
        Strcpy(ebuf, "");
        if(levl[cc.x][cc.y].typ == ALTAR)
            Strcpy(ebuf, "fires on the ");

        if (!is_levl_lamplit(&levl[cc.x][cc.y]))
        {
            maybe_create_location_light_source(cc.x, cc.y);
            newsym(cc.x, cc.y);
            play_simple_location_sound(cc.x, cc.y, LOCATION_SOUND_TYPE_APPLY);
            You("light the %s%s up.", ebuf, dfeature_at(cc.x, cc.y));
            return 1;
        }
        else
        {
            debugprint("dolight2");
            set_levl_lamplit(&levl[cc.x][cc.y], FALSE);
            del_light_source(LS_LOCATION, xy_to_any(cc.x, cc.y));
            newsym(cc.x, cc.y);
            play_simple_location_sound(cc.x, cc.y, LOCATION_SOUND_TYPE_APPLY2);
            You("snuff the %s%s out.", ebuf, dfeature_at(cc.x, cc.y));
            return 1;
        }
    }
    else
    {
        play_sfx_sound(SFX_GENERAL_NOTHING_THERE);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "There's nothing to light or snuff out.");
    }

    return 0;
}

void
reset_found_this_turn(void)
{
    /* Clear out finds from last turn */
    struct obj* otmp;
    for (otmp = fobj; otmp; otmp = otmp->nobj)
        obj_clear_found(otmp);
}

void
clear_found_this_turn_at(int x, int y)
{
    if (!isok(x, y))
        return;

    /* Clear out finds from last turn */
    struct obj* otmp;
    for (otmp = o_at(x, y); otmp; otmp = otmp->nexthere)
        obj_clear_found(otmp);
}


/* Whether the context menu offers to mount mtmp, a creature next to the hero */
static boolean
monster_invokes_context_mount(struct monst *mtmp)
{
    return !u.usteed && is_tame(mtmp) && is_steed(mtmp->data) && canspotmon(mtmp) && which_armor(mtmp, W_SADDLE) != 0;
}

/* Adds a context command that asks for a direction, for the neighboring square in sector */
static void
add_directional_command(int sector, int def_char, int (*func)(void), int glyph, const char *cmd_text,
                        const char *target_text)
{
    char cmd_char = nondir_cmd_from_func(func);

    if (cmd_char)
        add_context_menu(def_char, cmd_char, CONTEXT_MENU_STYLE_DIRECTIONAL_N + sector, glyph, cmd_text, target_text,
            0, NO_COLOR);
}

/* The commands that the squares around the hero call for, one entry per square and command, with the direction in its
   style: 0-7 for N, NE, E, SE, S, SW, W and NW, the GUI's controller sectors. The engine does not know which way the
   player faces; the GUI offers those of the faced square, or the CONTEXT_MENU_STYLE_NEARBY ones when it has no facing.
   A door is what the map shows there, so that a mimic or a door that has changed out of sight gives nothing away. */
static void
add_directional_context_menu(void)
{
    int sector;

    if (u.uswallow)
        return;

    for (sector = 0; sector < 8; sector++)
    {
        int dir = (sector + 2) & 7; /* xdir[] and ydir[] start from west */
        int x = u.ux + xdir[dir];
        int y = u.uy + ydir[dir];
        int glyph, sym;
        struct trap *t;
        struct monst *mtmp;

        if (!isok(x, y) || (xdir[dir] && ydir[dir] && NODIAG(u.umonnum)))
            continue;

        glyph = glyph_at(x, y);
        sym = glyph_is_cmap_or_cmap_variation(glyph) ? generic_glyph_to_cmap(glyph) : S_unexplored;
        if (sym == S_vcdoor || sym == S_hcdoor)
            add_directional_command(sector, 'o', doopen, glyph, "Open", "Door");
        else if (sym == S_vodoor || sym == S_hodoor)
            add_directional_command(sector, 'c', doclose, glyph, "Close", "Door");

        t = t_at(x, y);
        if (t && t->tseen && !(trap_type_definitions[t->ttyp].tdflags & TRAPDEF_FLAGS_NOT_DISARMABLE)
            && !u.utrap && can_reach_floor(FALSE) && !glyph_is_monster(glyph) && !glyph_is_invisible(glyph))
            add_directional_command(sector, M('u'), dountrap, glyph, "Untrap", get_trap_explanation(t));

        mtmp = Hallucination ? (struct monst *) 0 : m_at(x, y);
        if (mtmp && !DEADMONSTER(mtmp))
        {
            if (monster_invokes_context_chat(mtmp))
                add_directional_command(sector, 'C', dotalk, glyph, "Chat", Monnam(mtmp));
            if (monster_invokes_context_mount(mtmp))
                add_directional_command(sector, M('R'), doride, glyph, "Mount", Monnam(mtmp));
        }
    }
}

void
create_context_menu(enum create_context_menu_types menu_type)
{
    if (!clear_context_menu)
        return;

    clear_context_menu();

    switch (menu_type)
    {
    case CREATE_CONTEXT_MENU_IN_GETPOS_GENERAL:
        add_context_menu('a', Cmd.spkeys[NHKF_GETPOS_INTERESTING_NEXT], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Next",
            0, 0, NO_COLOR);

        add_context_menu('A', Cmd.spkeys[NHKF_GETPOS_INTERESTING_PREV], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Previous",
            0, 0, NO_COLOR);

        add_context_menu('.', Cmd.spkeys[NHKF_GETPOS_PICK], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Select",
            0, 0, NO_COLOR);
        break;
    case CREATE_CONTEXT_MENU_IN_GETPOS_MONSTER:
        add_context_menu('m', Cmd.spkeys[NHKF_GETPOS_MON_NEXT], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Next",
            0, 0, NO_COLOR);

        add_context_menu('M', Cmd.spkeys[NHKF_GETPOS_MON_PREV], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Previous",
            0, 0, NO_COLOR);

        add_context_menu('.', Cmd.spkeys[NHKF_GETPOS_PICK], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Select",
            0, 0, NO_COLOR);
        break;
    case CREATE_CONTEXT_MENU_IN_GETPOS_TRAVEL_MODE:
        add_context_menu('a', Cmd.spkeys[NHKF_GETPOS_INTERESTING_NEXT], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Next",
            0, 0, NO_COLOR);

        add_context_menu('A', Cmd.spkeys[NHKF_GETPOS_INTERESTING_PREV], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Previous",
            0, 0, NO_COLOR);

        add_context_menu('<', cmd_from_func(doup), CONTEXT_MENU_STYLE_GETPOS, cmap_to_glyph(S_upstair), "Stairs Up",
            "Stairs", 0, NO_COLOR);

        add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GETPOS, cmap_to_glyph(S_dnstair), "Stairs Down",
            "Stairs", 0, NO_COLOR);

        add_context_menu('.', Cmd.spkeys[NHKF_GETPOS_PICK], CONTEXT_MENU_STYLE_GETPOS, NO_GLYPH, "Select",
            0, 0, NO_COLOR);
        break;
    case CREATE_CONTEXT_MENU_IN_GETDIR:
    case CREATE_CONTEXT_MENU_IN_GETDIR_STEED:
        add_context_menu('<', cmd_from_func(doup), CONTEXT_MENU_STYLE_GETDIR, cmap_to_glyph(S_upstair), "Upwards",
            0, 0, NO_COLOR);

        if (menu_type == CREATE_CONTEXT_MENU_IN_GETDIR_STEED && u.usteed)
            add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GETDIR,
                any_mon_to_glyph(u.usteed, rn2_on_display_rng), "Steed", Monnam(u.usteed), 0, NO_COLOR);
        else
            add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GETDIR, cmap_to_glyph(S_dnstair),
                "Downwards", 0, 0, NO_COLOR);

        add_context_menu('.', Cmd.spkeys[NHKF_GETDIR_SELF], CONTEXT_MENU_STYLE_GETDIR, u_to_glyph(), "Self",
            0, 0, NO_COLOR);
        break;
    case CREATE_CONTEXT_MENU_BLOCKING_WINDOW:
        add_context_menu(27, Cmd.spkeys[NHKF_ESC], CONTEXT_MENU_STYLE_CLOSE_DISPLAY, NO_GLYPH, "Close",
            0, 0, NO_COLOR);
        break;
    default:
    case CREATE_CONTEXT_MENU_NORMAL:
    {

        /* Normal context menu */
        if (!isok(u.ux, u.uy))
            return;

        struct obj* otmp = level.objects[u.ux][u.uy];
        struct rm* lev = &levl[u.ux][u.uy];
        int levtyp = lev ? lev->typ : UNDEFINED_LOCATION;
        struct trap* t = t_at(u.ux, u.uy);

        struct obj* otmp_here;
        boolean showpickup = FALSE;
        for (otmp_here = otmp; otmp_here; otmp_here = otmp_here->nexthere)
            if (otmp_here != uchain)
            {
                showpickup = TRUE;
                break;
            }

        if (showpickup)
        {
            add_context_menu(',', nondir_cmd_from_func(dopickup), CONTEXT_MENU_STYLE_GENERAL, otmp->gui_glyph, "Pick Up", cxname(otmp), 0, NO_COLOR);
            if (count_bags_for_stashing(invent, otmp, FALSE, TRUE) > 0)
                add_context_menu(';', nondir_cmd_from_func(doput2bag), CONTEXT_MENU_STYLE_GENERAL, otmp->gui_glyph, "Pick & Stash", cxname(otmp), 0, NO_COLOR);
            boolean eat_added = FALSE;
            boolean loot_added = FALSE;
            boolean loot_out_added = FALSE;
            boolean loot_in_added = FALSE;
            for (otmp_here = otmp; otmp_here; otmp_here = otmp_here->nexthere)
            {
                if (!eat_added && is_obj_normally_edible(otmp_here))
                {
                    add_context_menu('e', nondir_cmd_from_func(doeat), CONTEXT_MENU_STYLE_GENERAL, otmp_here->gui_glyph, "Eat", cxname(otmp_here), 0, NO_COLOR);
                    eat_added = TRUE;
                }

                if (Is_container(otmp_here))
                {
                    if (!loot_added)
                    {
                        add_context_menu('l', nondir_cmd_from_func(doloot), CONTEXT_MENU_STYLE_GENERAL, otmp_here->gui_glyph, "Loot", cxname(otmp_here), 0, NO_COLOR);
                        loot_added = TRUE;
                    }

                    boolean is_known_improper = (objects[otmp_here->otyp].oc_name_known && !Is_proper_container(otmp_here));
                    if (!loot_out_added && !is_known_improper)
                    {
                        boolean isknownempty = FALSE;
                        if (is_obj_cknown(otmp_here) && (otmp_here->otyp == BAG_OF_TRICKS ? (otmp_here->charges == 0) : !Has_contained_contents(otmp_here)))
                            isknownempty = TRUE;

                        if (!isknownempty)
                        {
                            add_context_menu('b', nondir_cmd_from_func(dolootout), CONTEXT_MENU_STYLE_GENERAL, otmp_here->gui_glyph, "Take out", cxname(otmp_here), 0, NO_COLOR);
                            loot_out_added = TRUE;
                        }
                    }

                    if (!loot_in_added && invent && !is_known_improper)
                    {
                        add_context_menu('B', nondir_cmd_from_func(dolootin), CONTEXT_MENU_STYLE_GENERAL, otmp_here->gui_glyph, "Put in", cxname(otmp_here), 0, NO_COLOR);
                        loot_in_added = TRUE;
                    }
                }
            }
        }

        const char* dfeature = adjusted_dfeature_at(u.ux, u.uy);
        struct engr* ep = engr_at(u.ux, u.uy);
        int displ_style = here_window_display_style(dfeature, ep, otmp);

        if (Blind || displ_style == 2)
        {
            add_context_menu(':', nondir_cmd_from_func(dolook), CONTEXT_MENU_STYLE_GENERAL, NO_GLYPH, "Look Here", "", 0, NO_COLOR);
        }

        if (context.last_picked_obj_oid > 0 && context.last_picked_obj_show_duration_left > 0)
        {
            struct obj* lpobj;
            if ((lpobj = o_on_open_inventory(context.last_picked_obj_oid)) != 0)
                add_context_menu(M('<'), nondir_cmd_from_func(dolastpickeditem), CONTEXT_MENU_STYLE_GENERAL, lpobj ? lpobj->gui_glyph : 0, "Last Item", lpobj ? cxname(lpobj) : "", 0, NO_COLOR);
        }

        if (IS_ALTAR(levtyp))
        {
            add_context_menu(M('o'), nondir_cmd_from_func(dosacrifice), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Offer", 0, 0, NO_COLOR);
            add_context_menu(M('p'), nondir_cmd_from_func(dopray), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Pray", 0, 0, NO_COLOR);
        }
        else if (IS_FOUNTAIN(levtyp) || IS_SINK(levtyp))
        {
            add_context_menu('q', nondir_cmd_from_func(dodrink), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Drink", 0, 0, NO_COLOR);
            add_context_menu(M('d'), nondir_cmd_from_func(dodip), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Dip", 0, 0, NO_COLOR);
        }
        else if (IS_POOL(levtyp))
        {
            add_context_menu(M('d'), nondir_cmd_from_func(dodip), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Dip", 0, 0, NO_COLOR);
        }
        else if (IS_THRONE(levtyp))
        {
            add_context_menu(C('s'), nondir_cmd_from_func(dosit), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Sit", "on Throne", 0, NO_COLOR);
        }
        else if ((u.ux == xupstair && u.uy == yupstair)
            || (u.ux == sstairs.sx && u.uy == sstairs.sy && sstairs.up)
            || (u.ux == xupladder && u.uy == yupladder))
        {
            add_context_menu('<', cmd_from_func(doup), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Go Up",
                (u.ux == xupladder && u.uy == yupladder) ? "Ladder" : "Stairs", 0, NO_COLOR);
        }
        else if ((u.ux == xdnstair && u.uy == ydnstair)
            || (u.ux == sstairs.sx && u.uy == sstairs.sy && !sstairs.up)
            || (u.ux == xdnladder && u.uy == ydnladder))
        {
            add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Go Down",
                (u.ux == xdnladder && u.uy == ydnladder) ? "Ladder" : "Stairs", 0, NO_COLOR);
        }
        else if ((Flying || (Levitating && Levitation_control)) && t && t->tseen && is_hole(t->ttyp)
            && Can_fall_thru(&u.uz))
        {
            add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Go Down",
                t->ttyp == HOLE ? "Hole" : "Trap Door", 0, NO_COLOR);
        }
        else if (t && t->tseen && is_pit(t->ttyp))
        {
            if (u.utrap > 0)
            {
                /* Climb out of the pit */
                add_context_menu('<', cmd_from_func(doup), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), 
                    Flying ? "Fly out" : (Levitating && Levitation_control) ? "Levitate out" : "Climb out",
                    "Pit", 0, NO_COLOR);
            }
            else
            {
                /* Go down to the pit */
                add_context_menu('>', cmd_from_func(dodown), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy),
                    Flying ? "Fly down" : (Levitating && Levitation_control) ? "Levitate down" : has_pitwalk(youmonst.data) ? "Climb down" : "Jump down",
                    "Pit", 0, NO_COLOR);
            }
        }
        else if (t && t->tseen && is_lever(t->ttyp))
        {
            add_context_menu('a', nondir_cmd_from_func(doapply), CONTEXT_MENU_STYLE_GENERAL, back_to_glyph(u.ux, u.uy), "Apply", "the Lever", 0, NO_COLOR);
        }

        struct monst* shkp = can_pay_to_shkp();
        if (shkp && has_eshk(shkp))
        {
            struct eshk* eshkp = ESHK(shkp);
            if (eshkp->robbed || eshkp->debit || eshkp->billct)
            {
                add_context_menu('p', nondir_cmd_from_func(dopay), CONTEXT_MENU_STYLE_GENERAL, any_mon_to_glyph(shkp, rn2_on_display_rng), "Pay", 0, 0, NO_COLOR);
            }
        }

        int x, y;
        boolean addchatmenu = FALSE;
        boolean addridemenu = FALSE;
        //boolean addkickmenu = FALSE;
        struct monst* mtmp = 0;
        struct monst* steedmtmp = 0;
        struct monst* chatmtmp = 0;
        //struct obj* kickotmp = 0;
        if (!Hallucination)
        {
            for (x = u.ux - 1; x <= u.ux + 1; x++)
            {
                for (y = u.uy - 1; y <= u.uy + 1; y++)
                    if (!(x == u.ux && y == u.uy) && isok(x, y))
                    {
                        mtmp = m_at(x, y);
                        if (mtmp && !DEADMONSTER(mtmp))
                        {
                            if (monster_invokes_context_chat(mtmp))
                            {
                                chatmtmp = mtmp;
                                addchatmenu = TRUE;
                            }
                            if (monster_invokes_context_mount(mtmp))
                            {
                                steedmtmp = mtmp;
                                addridemenu = TRUE;
                            }
                        }
                        //otmp = level.objects[x][y];
                        //if (otmp)
                        //{
                        //    if (Is_proper_container(otmp) && is_obj_olocked(otmp) && !is_obj_obroken(otmp) && is_obj_lknown(otmp))
                        //    {
                        //        kickotmp = otmp;
                        //        addkickmenu = TRUE;
                        //    }
                        //}
                    }
            }
        }

        if (addchatmenu && chatmtmp)
        {
            add_context_menu('C', nondir_cmd_from_func(dotalknearby), CONTEXT_MENU_STYLE_NEARBY, any_mon_to_glyph(chatmtmp, rn2_on_display_rng), "Chat", Monnam(chatmtmp), 0, NO_COLOR);
        }
        if (addridemenu && steedmtmp)
        {
            add_context_menu(M('R'), nondir_cmd_from_func(doridenearby), CONTEXT_MENU_STYLE_NEARBY, any_mon_to_glyph(steedmtmp, rn2_on_display_rng), "Mount", Monnam(steedmtmp), 0, NO_COLOR);
        }
        //if (addkickmenu)
        //{
        //    if(kickotmp)
        //        add_context_menu(C('d'), nondir_cmd_from_func(dokicknearby), CONTEXT_MENU_STYLE_GENERAL, obj_to_glyph(kickotmp, rn2_on_display_rng), "Kick", The(cxname(kickotmp)), 0, NO_COLOR);
        //}

        if (u.usteed)
        {
            add_context_menu(M('R'), nondir_cmd_from_func(doride), CONTEXT_MENU_STYLE_GENERAL, any_mon_to_glyph(u.usteed, rn2_on_display_rng), "Dismount", Monnam(u.usteed), 0, NO_COLOR);
            add_context_menu('C', nondir_cmd_from_func(dotalksteed), CONTEXT_MENU_STYLE_GENERAL, any_mon_to_glyph(u.usteed, rn2_on_display_rng), "Steed", Monnam(u.usteed), 0, NO_COLOR);
        }

        add_directional_context_menu();

        break;
    }
    }
}

int
dofavorite(void)
{
    struct obj* obj = getobj(getobj_favorites, "mark as favorite", 0, "");
    if (!obj)
        return 0;

    if (obj->oclass != COIN_CLASS)
    {
        if (obj->speflags & SPEFLAGS_FAVORITE)
        {
            pline("%s is already a favorite.", The(cxname(obj)));
        }
        else
        {
            obj->speflags |= SPEFLAGS_FAVORITE;
            pline("%s is now marked as a favorite.", The(cxname(obj)));
            update_inventory();
        }
    }
    else
    {
        pline("%s is not an item that can be marked as a favorite.", The(cxname(obj)));
    }

    return 0;
}

int
dounfavorite(void)
{
    struct obj* obj = getobj(getobj_favorites, "unmark as favorite", 0, "");
    if (!obj)
        return 0;

    if (!(obj->speflags & SPEFLAGS_FAVORITE))
    {
        pline("%s is not a favorite.", The(cxname(obj)));
    }
    else
    {
        obj->speflags &= ~SPEFLAGS_FAVORITE;
        pline("%s was unmarked as a favorite.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dosetquickengraveitem(void)
{
    struct obj* obj = getobj(getobj_styluses, "set as quick engrave item", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id == context.quick_engrave_obj_oid)
    {
        pline("%s is already the quick engrave item.", The(cxname(obj)));
    }
    else
    {
        context.quick_engrave_obj_oid = obj->o_id;
        pline("%s was marked as the quick engrave item.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dounsetquickengraveitem(void)
{
    struct obj* obj = getobj(getobj_styluses, "unset as quick engrave item", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id != context.quick_engrave_obj_oid)
    {
        pline("%s is not the quick engrave item.", The(cxname(obj)));
    }
    else
    {
        context.quick_engrave_obj_oid = 0;
        pline("%s was unmarked as the quick engrave item.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dosetquickpickaxeitem(void)
{
    struct obj* obj = getobj(getobj_quick_pickaxes, "set as quick pick-axe", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id == context.quick_pickaxe_obj_oid)
    {
        pline("%s is already the quick pick-axe.", The(cxname(obj)));
    }
    else if (!(is_pick(obj) || is_saw(obj) || is_axe(obj)))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s is not a digging or cutting tool.", The(cxname(obj)));
    }
    else
    {
        context.quick_pickaxe_obj_oid = obj->o_id;
        pline("%s was marked as the quick pick-axe.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dounsetquickpickaxeitem(void)
{
    struct obj* obj = getobj(getobj_quick_pickaxes, "unset as quick pick-axe", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id != context.quick_pickaxe_obj_oid)
    {
        pline("%s is not the quick pick-axe.", The(cxname(obj)));
    }
    else
    {
        context.quick_pickaxe_obj_oid = 0;
        pline("%s was unmarked as the quick pick-axe.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dosetquickbag(void)
{
    struct obj* obj = getobj(getobj_quick_bags, "set as quick bag", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id == context.quick_bag_obj_oid)
    {
        pline("%s is already the quick bag.", The(cxname(obj)));
    }
    else if (!Is_container(obj))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s is not a container.", The(cxname(obj)));
    }
    else if (Is_box(obj) && !is_obj_lknown(obj))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s cannot be set as a quick bag without first knowing whether it is locked.", The(cxname(obj)));
    }
    else if (Is_box(obj) && is_obj_lknown(obj) && is_obj_olocked(obj))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s cannot be set as a quick bag; it is locked!", The(cxname(obj)));
    }
    else if (Is_specialized_container(obj))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s cannot be set as a quick bag.", The(cxname(obj)));
    }
    else if (Is_container_with_closed_lid(obj))
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s cannot be set as a quick bag without opening its lid first.", The(cxname(obj)));
    }
    else if (!objects[obj->otyp].oc_name_known && !is_obj_cknown(obj)) /* This should prevent checking out which are non-containers */
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s cannot be set as a quick bag without investigating its contents or determining its nature first.", The(cxname(obj)));
    }
    else if (!Is_proper_container(obj)) /* Insurance */
    {
        play_sfx_sound(SFX_GENERAL_CANNOT);
        pline_ex(ATR_NONE, CLR_MSG_FAIL, "%s is not a proper container.", The(cxname(obj)));
    }
    else
    {
        context.quick_bag_obj_oid = obj->o_id;
        pline("%s was marked as the quick bag.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}

int
dounsetquickbag(void)
{
    struct obj* obj = getobj(getobj_quick_bags, "unset as quick bag", 0, "");
    if (!obj)
    {
        pline1(Never_mind);
        return 0;
    }

    if (obj->o_id != context.quick_bag_obj_oid)
    {
        pline("%s is not the quick bag.", The(cxname(obj)));
    }
    else
    {
        context.quick_bag_obj_oid = 0;
        pline("%s was unmarked as the quick bag.", The(cxname(obj)));
        update_inventory();
    }
    return 0;
}


struct monst*
spotted_linedup_monster_in_way(int x1, int y1, int x2, int y2)
{
    if(!isok(x1, y1) || !isok(x2,y2))
        return 0;

    if (x1 == x2 && y1 == y2)
        return 0;

    int dx = x2 - x1;
    int dy = y2 - y1;
    if (!(!dx || !dy || abs(dx) == abs(dy)))
        return 0;

    int sx = sgn(dx);
    int sy = sgn(dy);

    int x = x1;
    int y = y1;
    struct monst* mtmp = 0;

    while(TRUE)
    {
        x += sx;
        y += sy;
        if (x == x2 && y == y2)
            break;
        if (!isok(x, y))
            break;

        mtmp = m_at(x, y);
        if (mtmp && canspotmon(mtmp))
        {
            return mtmp;
        }
    };

    return 0;
}

/* #chronicle command */
int
do_gamelog(void)
{
    if (gamelog) {
        show_gamelog(ENL_GAMEINPROGRESS);
    }
    else {
        pline1("No chronicled events.");
    }
    return 0;
}

/*cmd.c*/
