/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    save.c    $NHDT-Date: 1554591225 2019/04/06 22:53:45 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.117 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Michael Allison, 2009. */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"
#include "lev.h"

#ifndef NO_SIGNAL
#include <signal.h>
#endif
#if !defined(LSC) && !defined(O_WRONLY) && !defined(AZTEC_C)
#include <fcntl.h>
#endif

#ifdef MFLOPPY
int64_t bytes_counted;
static int count_only;
#endif

#ifdef MICRO
int dotcnt, dotrow; /* also used in restore */
#endif

static boolean precheck_save_file_tracking(const char*);
#ifdef GNH_MOBILE
static void offer_unsaveable_game_choices(void);
static void restore_backup_after_failed_save(void);
#endif

static void savelevchn(int, int);
static void savedamage(int, int);
static void saveobj(int, struct obj *);
static void saveobjchn(int, struct obj *, int);
static void savemon(int, struct monst *);
static void savemonchn(int, struct monst *, int);
static void savetrapchn(int, struct trap *, int);
static void savegamestate(int, int, int64_t);
static void save_msghistory(int, int);
static void save_gamelog(int, int);
static void check_steed_on_level(const char *);
#ifdef MFLOPPY
static void savelev0(int, xchar, int);
static boolean swapout_oldest(void);
static void copyfile(char *, char *);
#endif /* MFLOPPY */
static void savelevl(int fd, boolean);
static void def_bufon(int);
static void def_bufoff(int);
static void def_bflush(int);
static void def_bwrite(int, genericptr_t, size_t);
#ifdef ZEROCOMP
static void zerocomp_bufon(int);
static void zerocomp_bufoff(int);
static void zerocomp_bflush(int);
static void zerocomp_bwrite(int, genericptr_t, size_t);
static void zerocomp_bputc(int);
#endif

static struct save_procs {
    const char *name;
    void (*save_bufon)(int);
    void (*save_bufoff)(int);
    void (*save_bflush)(int);
    void (*save_bwrite)(int, genericptr_t, size_t);
    void (*save_bclose)(int);
} saveprocs = {
#if !defined(ZEROCOMP) || (defined(COMPRESS) || defined(ZLIB_COMP))
    "externalcomp", def_bufon, def_bufoff, def_bflush, def_bwrite, def_bclose,
#else
    "zerocomp",      zerocomp_bufon,  zerocomp_bufoff,
    zerocomp_bflush, zerocomp_bwrite, zerocomp_bclose,
#endif
};

#if defined(UNIX) || defined(VMS) || defined(__EMX__) || defined(WIN32)
#define HUP if (!program_state.done_hup)
#else
#define HUP
#endif

/* need to preserve these during save to avoid accessing freed memory */
static unsigned ustuck_id = 0, usteed_id = 0;
/* one report per game; a steed that is off the level stays off it at every later save */
static boolean steed_off_level_reported = FALSE;
static boolean save_precheck_failed = FALSE; /* the last dosave0() was refused by its precheck */
boolean saving = FALSE;
boolean check_pointing = FALSE;
boolean ignore_onsleep_autosave = FALSE;

int
dosave(void)
{
    if (iflags.debug_fuzzer)
        return 0;
    clear_nhwindow(WIN_MESSAGE);
    boolean confirm_save = TRUE;
    issue_breadcrumb("dosave");

#ifdef CONTINUE_PLAYING_AFTER_SAVING
    if (CasualMode) 
        confirm_save = FALSE; // 'q' in "Continue playing after saving?" cancels save instead
#endif

    if (confirm_save && yn_query("Really save?") == 'n')
    {
        clear_nhwindow(WIN_MESSAGE);
        if (multi > 0)
            nomul(0);
    } 
    else
    {
        boolean contplay = FALSE;
#ifdef CONTINUE_PLAYING_AFTER_SAVING
        if (CasualMode)
        {
            clear_nhwindow(WIN_MESSAGE);
            char ans = ynq("Continue playing after saving?");
            switch (ans)
            {
            case 'q':
                clear_nhwindow(WIN_MESSAGE);
                if (multi > 0)
                    nomul(0);
                return 0;
            case 'y':
                contplay = TRUE;
                break;
            default:
                break;
            }
        }
#endif
        clear_nhwindow(WIN_MESSAGE);
        pline("Saving...");
#if defined(UNIX) || defined(VMS) || defined(__EMX__)
        program_state.done_hup = 0;
#endif
        issue_breadcrumb("dosave: Saving");
        int saveres = dosave0(FALSE);
        issue_breadcrumb2("dosave: Saved", saveres);
        if (saveres)
        {
            if (contplay)
            {
                exit_hack_code = EXITHACK_RESTART_EXISTING;
                //    display_popup_text("Game was saved successfully.", "Game Saved", POPUP_TEXT_GENERAL, ATR_NONE, NO_COLOR, NO_GLYPH, 0UL);
            }
            u.uhp = -1; /* universal game's over indicator */
            /* make sure they see the Saving message */
            display_nhwindow(WIN_MESSAGE, TRUE);
            exit_nhwindows(contplay ? (char*)0 : "Be seeing you...");
            nh_terminate(EXIT_SUCCESS);
        }
        else
        {
#ifdef GNH_MOBILE
            if (save_precheck_failed)
                offer_unsaveable_game_choices(); /* returns only if the player keeps playing */
#endif
            (void) doredraw();
        }
    }
    return 0;
}

#ifdef GNH_MOBILE
/* After the precheck has refused to save, offers the ways out of a game that can be neither
   saved nor closed: quitting, or, outside tournament mode, continuing later from the backup as
   a non-scoring game. Each is confirmed; returns if the player keeps playing. */
static void
offer_unsaveable_game_choices(void)
{
    boolean can_restore;
    char ans;

    /* Only classic and modern games lack a save file here; casual, wizard and explore keep theirs */
    can_restore = !TournamentMode && !check_existing_save_file() && check_has_backup_savefile();
    if (can_restore)
        ans = yn_function_core(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, NO_GLYPH, "Cannot Save",
                               "Some of this game's level files are missing, so it cannot be saved. "
                               "You can keep playing, quit, or continue later from the backup made "
                               "when you last loaded the game, as a non-scoring game.",
                               "nqr", 'n', "Keep Playing\nQuit\nRestore Backup", (const char *) 0, 0UL);
    else
        ans = yn_function_core(YN_STYLE_GENERAL, ATR_NONE, CLR_MSG_NEGATIVE, NO_GLYPH, "Cannot Save",
                               "Some of this game's level files are missing, so it cannot be saved. "
                               "You can keep playing or quit.",
                               "nq", 'n', "Keep Playing\nQuit", (const char *) 0, 0UL);

    if (ans == 'q')
    {
        issue_breadcrumb("dosave: quit chosen after a failed save");
        (void) done2(); /* asks "Confirm Quit"; returns if declined */
    }
    else if (ans == 'r')
    {
        restore_backup_after_failed_save();
    }
}

/* Ends the session without saving and leaves the backup as an imported, non-scoring save, after
   a confirmation. Returns if the player declines or the backup cannot be moved. */
static void
restore_backup_after_failed_save(void)
{
    int res;

    if (!paranoid_query_ex(ATR_NONE, CLR_MSG_NEGATIVE, ParanoidQuit, "Restore Backup",
                           "This ends the session without saving. The game continues later from the "
                           "backup made when you last loaded it, and it stays non-scoring for good. "
                           "Continue?"))
        return;

    res = restore_backup_as_imported_savefile();
    if (res != 0)
    {
        debugprint("dosave: backup restore failed (%d)", res);
        pline("The backup could not be restored.");
        return;
    }
    debugprint("dosave: backup restored as a non-scoring imported save");
    issue_breadcrumb("dosave: backup restored as a non-scoring imported save");
    clearlocks();
    u.uhp = -1; /* universal game's over indicator */
    exit_nhwindows((char *) 0);
    nh_terminate(EXIT_SUCCESS);
}
#endif

char saved_dgnlvl_name_buf[BUFSZ * 2] = "";

/* report a u.usteed that is not on the level's monster chain; compares
   pointers only, since such a steed may already have been freed */
static void
check_steed_on_level(const char *caller)
{
    struct monst *mtmp;
    const char *where = "nowhere";

    if (!u.usteed || program_state.panicking)
        return;

    for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
    {
        if (mtmp == u.usteed)
            return;
    }
    for (mtmp = mydogs; mtmp; mtmp = mtmp->nmon)
    {
        if (mtmp == u.usteed)
            where = "mydogs";
    }
    for (mtmp = migrating_mons; mtmp; mtmp = mtmp->nmon)
    {
        if (mtmp == u.usteed)
            where = "migrating_mons";
    }

    debugprint("%s: usteed not on fmon (%s), uz=%d/%d, u=<%d,%d>, moves=%lld, chkpt=%d",
               caller, where, (int) u.uz.dnum, (int) u.uz.dlevel, (int) u.ux, (int) u.uy,
               (long long) moves, (int) check_pointing);
    if (!steed_off_level_reported)
    {
        steed_off_level_reported = TRUE;
        silent_impossible("Saving with a steed that is not on the level");
    }
}

/* returns 1 if save successful */
int
dosave0(boolean quietly)
{
    const char *fq_save;
    int fd, ofd;
    xchar ltmp;
    d_level uz_save;
    char whynot[BUFSZ] = "";
    Strcpy(saved_dgnlvl_name_buf, "");
    debugprint("dosave0");
    issue_breadcrumb("Start dosave0");
    save_precheck_failed = FALSE;

#ifdef WHEREIS_FILE
    delete_whereis();
#endif

    /* we may get here via hangup signal, in which case we want to fix up
       a few of things before saving so that they won't be restored in
       an improper state; these will be no-ops for normal save sequence */
    u.uinvulnerable = 0;
    if (iflags.save_uswallow)
        u.uswallow = 1, iflags.save_uswallow = 0;
    if (iflags.save_uinwater)
        u.uinwater = 1, iflags.save_uinwater = 0;
    if (iflags.save_uburied)
        u.uburied = 1, iflags.save_uburied = 0;

    if (!program_state.something_worth_saving || !SAVEF[0])
        return 0;
    fq_save = fqname(SAVEF, SAVEPREFIX, 1); /* level files take 0 */
    if (!precheck_save_file_tracking(fq_save))
        return 0;

#if !defined(ANDROID) && !defined(GNH_MOBILE)
#if defined(UNIX) || defined(VMS)
    sethanguphandler((void (*)(int)) SIG_IGN);
#endif
#endif
#ifndef NO_SIGNAL
    (void) signal(SIGINT, SIG_IGN);
#endif

#if defined(MICRO) && defined(MFLOPPY)
    if (!saveDiskPrompt(0))
        return 0;
#endif

    saving = TRUE;

#ifndef ANDROID
    HUP if (iflags.window_inited)
    {
        nh_uncompress(fq_save);
        fd = open_savefile();
        if (fd > 0) {
            (void) nhclose(fd);
            clear_nhwindow(WIN_MESSAGE);
            if (!quietly && !CasualMode)
            {
                There("seems to be an old save file.");
                if (yn_query("Overwrite the old file?") == 'n') {
                    nh_compress(fq_save);
                    saving = FALSE;
                    return 0;
                }
            }
        }
    }
#endif

    HUP mark_synch(); /* flush any buffered screen output */

    /* Every other level file is folded into the save after the in-core level
       and game state have been released, so a file that cannot be opened at
       that point leaves nothing to return to. Check them while the game is
       still intact. */
    {
        xchar chklev;
        xchar chkmax = maxledgerno();
        int chkfd, n_missing = 0, first_missing = 0;
        char missbuf[BUFSZ * 2] = "";

        for (chklev = (xchar) 1; chklev <= chkmax; chklev++)
        {
            if (chklev == ledger_no(&u.uz))
                continue;
            if (!(level_info[chklev].flags & LFILE_EXISTS))
                continue;
            chkfd = open_levelfile(chklev, n_missing ? (char *) 0 : whynot);
            if (chkfd >= 0)
            {
                (void) nhclose(chkfd);
                continue;
            }
            if (!n_missing)
                first_missing = (int) chklev;
            if (strlen(missbuf) < sizeof missbuf - 8)
                Sprintf(eos(missbuf), " %d", (int) chklev);
            n_missing++;
        }
        if (n_missing)
        {
            char diagbuf[BUFSZ] = "";

#ifdef GNH_MOBILE
            Sprintf(diagbuf, "; level 0 %s, save %s, instance lock %s", describe_level0_file(),
                    describe_savefile_recoveries(), describe_game_instance_lock());
#endif
            debugprint("dosave0 precheck: %s Missing:%s of max %d", whynot, missbuf, (int) chkmax);
            HUP pline1(whynot);
            if (quietly)
                silent_nonfatal_error(
                    "dosave0 precheck: %d level file(s) cannot be opened (first ledger %d, player on %d/%d)%s",
                    n_missing, first_missing, (int) u.uz.dnum, (int) u.uz.dlevel, diagbuf);
            else
                nonfatal_error(
                    "dosave0 precheck: %d level file(s) cannot be opened (first ledger %d, player on %d/%d)%s",
                    n_missing, first_missing, (int) u.uz.dnum, (int) u.uz.dlevel, diagbuf);
            save_precheck_failed = TRUE;
            saving = FALSE;
            return 0;
        }
    }

    fd = create_savefile();
    if (fd < 0) {
        HUP pline("Cannot open save file.");
        (void) delete_savefile(); /* ab@unido */
        saving = FALSE;
        return 0;
    }

    if(!quietly)
        display_screen_text("Saving...", (const char*)0, (const char*)0, SCREEN_TEXT_SAVING, ATR_NONE, NO_COLOR, 0UL);

    print_current_dgnlvl(saved_dgnlvl_name_buf);
    debugprint_pos();
    vision_recalc(2); /* shut down vision to prevent problems
                         in the event of an impossible() call */

    /* undo date-dependent luck adjustments made at startup time */
    if (flags.moonphase == FULL_MOON) /* ut-sally!fletcher */
        change_luck(-1, FALSE);              /* and unido!ab */
    if (flags.friday13)
        change_luck(1, FALSE);
    if (iflags.window_inited)
        HUP clear_nhwindow(WIN_MESSAGE);

    int64_t time_stamp = (int64_t)getnow();
#ifdef MICRO
    dotcnt = 0;
    dotrow = 2;
    curs(WIN_MAP, 1, 1);
    if (!WINDOWPORT("X11"))
        putstr(WIN_MAP, 0, "Saving:");
#endif
#ifdef MFLOPPY
    /* make sure there is enough disk space */
    if (iflags.checkspace) {
        int64_t fds, needed;

        savelev(fd, ledger_no(&u.uz), COUNT_SAVE);
        savegamestate(fd, COUNT_SAVE, time_stamp);
        needed = bytes_counted;

        for (ltmp = 1; ltmp <= maxledgerno(); ltmp++)
            if (ltmp != ledger_no(&u.uz) && level_info[ltmp].where)
                needed += level_info[ltmp].size + (sizeof ltmp);
        fds = freediskspace(fq_save);
        if (needed > fds) {
            HUP
            {
                There("is insufficient space on SAVE disk.");
                pline("Require %ld bytes but only have %ld.", needed, fds);
            }
            flushout();
            (void) nhclose(fd);
            (void) delete_savefile();
            saving = FALSE;
            return 0;
        }

        co_false();
    }
#endif /* MFLOPPY */

    store_version(fd);
    store_savefileinfo(fd);
    store_plname_in_file(fd);
    store_save_game_stats_in_file(fd, time_stamp);
    check_steed_on_level("dosave0");
    ustuck_id = (u.ustuck ? u.ustuck->m_id : 0);
    usteed_id = (u.usteed ? u.usteed->m_id : 0);
    /* Guard for a spurious u.usteed location */
    if (u.usteed)
    {
        u.usteed->mx = u.ux;
        u.usteed->my = u.uy;
    }
    savelev(fd, ledger_no(&u.uz), WRITE_SAVE | FREE_SAVE);
    savegamestate(fd, WRITE_SAVE | FREE_SAVE, time_stamp);

    /* While copying level files around, zero out u.uz to keep
     * parts of the restore code from completely initializing all
     * in-core data structures, since all we're doing is copying.
     * This also avoids at least one nasty core dump.
     */
    uz_save = u.uz;
    u.uz.dnum = u.uz.dlevel = 0;
    /* these pointers are no longer valid, and at least u.usteed
     * may mislead place_monster() on other levels
     */
    u.ustuck = (struct monst *) 0;
    u.usteed = (struct monst *) 0;

    xchar maxnoofledgers = maxledgerno();
    for (ltmp = (xchar) 1; ltmp <= maxnoofledgers; ltmp++) {
        if (ltmp == ledger_no(&uz_save))
            continue;
        if (!(level_info[ltmp].flags & LFILE_EXISTS))
            continue;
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
        debugprint("dosave0: opening level %d", (int)ltmp);
        ofd = open_levelfile(ltmp, whynot);
        if (ofd < 0)
        {
            /* The in-core level and game state were released above, so there
               is nothing to return to. whynot names the level and the errno;
               on mobile open_levelfile has already appended the descriptor
               limits to it if the failure was EMFILE. */
            HUP pline1(whynot);
            /* fd was handed to fdopen() by def_bufon() via store_version()
               above, so it belongs to bw_FILE. Closing it with a plain
               close() is a fatal fdsan violation on Android; bclose()
               routes it to fclose() instead. */
            bclose(fd);
            (void) delete_savefile();
#ifdef GNH_MOBILE
            fatal_error("dosave0: %s (ledger %d of %d, player on %d/%d)",
                        whynot, (int) ltmp, (int) maxnoofledgers,
                        (int) uz_save.dnum, (int) uz_save.dlevel);
#else
            HUP Strcpy(killer.name, whynot);
            HUP done(TRICKED);
#endif
            saving = FALSE;
            return 0;
        }
        minit(); /* ZEROCOMP */
        getlev(ofd, hackpid, ltmp, FALSE);
        (void) nhclose(ofd);
        bwrite(fd, (genericptr_t) &ltmp, sizeof ltmp); /* level number*/
        savelev(fd, ltmp, WRITE_SAVE | FREE_SAVE);     /* actual level*/
    }
    bclose(fd);
    track_new_save_file(fq_save, time_stamp);
    nh_compress(fq_save);

    u.uz = uz_save;

    /* get rid of all the level files after all is done --jgm and JG */
    /* level 0 first: recover_savefile() rebuilds a save from it and whichever
       level files remain, so it must not outlive any of them */
    delete_levelfile(0);
    for (ltmp = (xchar)1; ltmp <= maxnoofledgers; ltmp++)
    {
        if (ltmp == ledger_no(&u.uz))
            continue;
        if (!(level_info[ltmp].flags & LFILE_EXISTS))
            continue;
        delete_levelfile(ltmp);
    }
    delete_levelfile(ledger_no(&u.uz));
    set_levelfile_name(lock, 0);

    /* this should probably come sooner... */
    program_state.something_worth_saving = 0;
    saving = FALSE;

    post_to_forum_printf(LL_GAME_SAVE, "saved %s game %s", uhis(), saved_dgnlvl_name_buf);
    Strcpy(saved_dgnlvl_name_buf, "");
    issue_breadcrumb("Finish dosave0");
    return 1;
}

static boolean
precheck_save_file_tracking(const char *fq_save)
{
    if (wizard || discover || CasualMode || flags.non_scoring || iflags.save_file_secure || !iflags.save_file_tracking_supported)
        return TRUE;

    if (!flags.save_file_tracking_migrated) /* Migrate older versions; this should already be handled in restore, but here just in case */
    {
        flags.save_file_tracking_migrated = TRUE;
        flags.save_file_tracking_value = SAVEFILETRACK_VALID;
        impossible("Handling tracking for a non-migrated save file?");
    }
    else if(flags.save_file_tracking_value == SAVEFILETRACK_VALID)
    {
        if (iflags.save_file_tracking_needed && !iflags.save_file_tracking_on) /* This should not happen since tracking cannot be currently be switched off in the middle of the game */
        {
            char ans = yn_query("Save file tracking has been turned off. Do you want to mark this save file unsuccessfully tracked?");
            if (ans == 'y')
            {
                flags.save_file_tracking_value = SAVEFILETRACK_INVALID;
                issue_gui_command(GUI_CMD_DELETE_TRACKING_FILE, 0, 0, fq_save);
            }
            else
                return FALSE; /* Abort save */
        }
    }
    return TRUE;
}

void 
track_new_save_file(const char *filename, int64_t time_stamp)
{
    if (wizard || discover || CasualMode || flags.non_scoring || iflags.save_file_secure || !iflags.save_file_tracking_supported)
        return;

    if (iflags.save_file_tracking_needed && iflags.save_file_tracking_on && flags.save_file_tracking_value == SAVEFILETRACK_VALID)
    {
        //Inform GUI of the new save file
        struct special_view_info info = { 0 };
        info.viewtype = SPECIAL_VIEW_SAVE_FILE_TRACKING_SAVE;
        info.text = filename;
        info.time_stamp = time_stamp;
        int errorcode = open_special_view(info);
        if (errorcode)
        {
            //issue_debuglog(errorcode, "Save file tracking encountered a problem upon save.");
        }
    }
}

static void
save_gamelog(int fd, int mode)
{
    struct gamelog_line* tmp = gamelog, * tmp2;
    int slen;

    while (tmp) {
        tmp2 = tmp->next;
        if (perform_bwrite(mode)) {
            slen = (int)strlen(tmp->text);
            bwrite(fd, (genericptr_t)&slen, sizeof slen);
            bwrite(fd, (genericptr_t)tmp->text, (size_t)slen);
            bwrite(fd, (genericptr_t)tmp,
                sizeof(struct gamelog_line));
        }
        if (release_data(mode)) {
            free((genericptr_t)tmp->text);
            free((genericptr_t)tmp);
        }
        tmp = tmp2;
    }
    if (perform_bwrite(mode)) {
        slen = -1;
        bwrite(fd, (genericptr_t)&slen, sizeof slen);
    }
    if (release_data(mode))
        gamelog = 0;
}

static void
savegamestate(int fd, int mode, int64_t time_stamp)
{
    uint64_t uid;

#ifdef MFLOPPY
    count_only = (mode & COUNT_SAVE);
#endif
    uid = (uint64_t) getuid();
    bwrite(fd, (genericptr_t) &uid, sizeof uid);
    bwrite(fd, (genericptr_t) &context, sizeof(struct context_info));
    bwrite(fd, (genericptr_t) &flags, sizeof(struct flag));
#ifdef SYSFLAGS
    bwrite(fd, (genericptr_t) &sysflags, sizeof(struct sysflag));
#endif
    bwrite(fd, (genericptr_t)&spl_orderindx, sizeof(spl_orderindx));
    urealtime.finish_time = time_stamp;
    urealtime.realtime += (urealtime.finish_time
                                  - urealtime.start_timing);
    bwrite(fd, (genericptr_t) &u, sizeof(struct you));
    bwrite(fd, yyyymmddhhmmss(ubirthday), 14);
    bwrite(fd, (genericptr_t) &urealtime, sizeof urealtime);
    //bwrite(fd, yyyymmddhhmmss(urealtime.start_timing), 14);  /** Why? **/

    save_killers(fd, mode);

    /* must come before migrating_objs and migrating_mons are freed */
    save_timers(fd, mode, RANGE_GLOBAL);
    save_light_sources(fd, mode, RANGE_GLOBAL);
    save_sound_sources(fd, mode, RANGE_GLOBAL);

    saveobjchn(fd, invent, mode);

    if (BALL_IN_MON) {
        /* prevent loss of ball & chain when swallowed */
        uball->nobj = uchain;
        uchain->nobj = (struct obj *) 0;
        saveobjchn(fd, uball, mode);
    } else {
        saveobjchn(fd, (struct obj *) 0, mode);
    }

    saveobjchn(fd, magic_objs, mode);
    saveobjchn(fd, migrating_objs, mode);
    savemonchn(fd, migrating_mons, mode);
    if (release_data(mode)) {
        invent = 0;
        magic_objs = 0;
        migrating_objs = 0;
        migrating_mons = 0;
    }
    bwrite(fd, (genericptr_t) mvitals, sizeof(mvitals));

    save_dungeon(fd, (boolean) !!perform_bwrite(mode),
                 (boolean) !!release_data(mode));
    savelevchn(fd, mode);
    bwrite(fd, (genericptr_t) &moves, sizeof moves);
    bwrite(fd, (genericptr_t) &monstermoves, sizeof monstermoves);
    bwrite(fd, (genericptr_t) &quest_status, sizeof(struct q_score));
    bwrite(fd, (genericptr_t) spl_book,
           sizeof(struct spell) * (MAXSPELL + 1));
    save_artifacts(fd);
    save_oracles(fd, mode);
    if (ustuck_id)
        bwrite(fd, (genericptr_t) &ustuck_id, sizeof ustuck_id);
    if (usteed_id)
        bwrite(fd, (genericptr_t) &usteed_id, sizeof usteed_id);
    bwrite(fd, (genericptr_t) pl_character, sizeof pl_character);
    bwrite(fd, (genericptr_t) pl_fruit, sizeof pl_fruit);
    savefruitchn(fd, mode);
    savenames(fd, mode);
    save_waterlevel(fd, mode);
    save_msghistory(fd, mode);
    save_gamelog(fd, mode);
    bflush(fd);

    issue_simple_gui_command(GUI_CMD_REPORT_PLAY_TIME);
    /* this is the value to use for the next update of urealtime.realtime */
    urealtime.start_timing = urealtime.finish_time;
}

boolean
tricked_fileremoved(int fd, char *whynot)
{
    if (fd < 0) {
#ifndef GNH_MOBILE
        program_state.in_tricked = 1;
        pline1(whynot);
        pline("Probably someone removed it.");
        Strcpy(killer.name, whynot);
        done(TRICKED);
        program_state.in_tricked = 0;
#else
        fatal_error("Cannot continue this game: %s Probably someone removed it.", whynot);
#endif
        return TRUE;
    }
    return FALSE;
}

static boolean havestate = TRUE;

#ifdef INSURANCE
/* Writes level 0's temporary file; FALSE if there is none to move into place */
static boolean
write_state_to_level0_temp(void)
{
    int fd, hpid;
    char whynot[BUFSZ];

    /* When checkpointing is on, the full state needs to be written
     * on each checkpoint.  When checkpointing is off, only the pid
     * needs to be in the level.0 file, so it does not need to be
     * constantly rewritten.  When checkpointing is turned off during
     * a game, however, the file has to be rewritten once to truncate
     * it and avoid restoring from outdated information.
     *
     * Restricting havestate to this routine means that an additional
     * noop pid rewriting will take place on the first "checkpoint" after
     * the game is started or restored, if checkpointing is off.
     */
    /* save the rest of the current game state in the lock file,
     * following the original int pid, the current level number,
     * and the current savefile name, which should not be subject
     * to any internal compression schemes since they must be
     * readable by an external utility
     */
    fd = open_levelfile(0, whynot);
    if (tricked_fileremoved(fd, whynot))
        return FALSE;

    IGNORE_RESULT read(fd, (genericptr_t) &hpid, (readLenType)sizeof(hpid));
    if (hackpid != hpid)
    {
        Sprintf(whynot, "Level #0 pid (%d) doesn't match ours (%d)!",
                hpid, hackpid);
        pline1(whynot);
#ifdef GNH_MOBILE
        debugprint("savestateinlock: %s", whynot);
        nonfatal_error("savestateinlock: level 0 belongs to another process");
        (void)nhclose(fd);
        return FALSE;
#else
        Strcpy(killer.name, whynot);
        done(TRICKED);
#endif
    }
    (void) nhclose(fd);

    fd = create_levelfile_temp(0, whynot);
    if (fd < 0)
    {
        pline1(whynot);
#ifdef GNH_MOBILE
        nonfatal_error("savestateinlock: %s", whynot);
        return FALSE;
#else
        Strcpy(killer.name, whynot);
        done(TRICKED);
        return FALSE;
#endif
    }
    IGNORE_RESULT write(fd, (genericptr_t) &hackpid, sizeof(hackpid));
    if (flags.ins_chkpt)
    {
        int currlev = ledger_no(&u.uz);
        int64_t time_stamp = (int64_t)getnow();

        IGNORE_RESULT write(fd, (genericptr_t) &currlev, sizeof(currlev));
        save_savefile_name(fd);
        store_version(fd);
        store_savefileinfo(fd);
        store_plname_in_file(fd);
        store_save_game_stats_in_file(fd, time_stamp);
        check_steed_on_level("savestateinlock");
        ustuck_id = (u.ustuck ? u.ustuck->m_id : 0);
        usteed_id = (u.usteed ? u.usteed->m_id : 0);
        savegamestate(fd, WRITE_SAVE, time_stamp);
    }
    bclose(fd);
    return TRUE;
}

/* Moves the current level's temporary file, if pending_ledger names one, and level 0's over their
   files one right after the other. Level 0 stays as it was if the current level could not be stored,
   because a checkpoint must not name a level whose latest state is not on disk. */
void
savestateinlock(int pending_ledger)
{
    boolean write_state = (boolean) (flags.ins_chkpt || havestate);
    boolean written = write_state && write_state_to_level0_temp();

    if (pending_ledger > 0 && !commit_levelfile_temp(pending_ledger))
    {
        if (written)
            delete_levelfile_temp(0);
        return;
    }
    if (written)
        (void) commit_levelfile_temp(0);
    if (written || !write_state)
        havestate = flags.ins_chkpt;
}
#endif

#ifdef MFLOPPY
boolean
savelev(int fd, xchar lev, int mode)
{
    if (mode & COUNT_SAVE) {
        bytes_counted = 0;
        savelev0(fd, lev, COUNT_SAVE);
        /* probably bytes_counted will be filled in again by an
         * immediately following WRITE_SAVE anyway, but we'll
         * leave it out of checkspace just in case */
        if (iflags.checkspace) {
            while (bytes_counted > freediskspace(levels))
                if (!swapout_oldest())
                    return FALSE;
        }
    }
    if (mode & (WRITE_SAVE | FREE_SAVE)) {
        bytes_counted = 0;
        savelev0(fd, lev, mode);
    }
    if (mode != FREE_SAVE) {
        level_info[lev].where = ACTIVE;
        level_info[lev].time = moves;
        level_info[lev].size = bytes_counted;
    }
    return TRUE;
}

static void
savelev0(int fd, xchar lev, int mode)
#else
void
savelev(int fd, xchar lev, int mode)
#endif
{
#ifdef TOS
    short tlev;
#endif
    int64_t timestamp;

    /* purge any dead monsters (necessary if we're starting
       a panic save rather than a normal one, or sometimes
       when changing levels without taking time -- e.g.
       create statue trap then immediately level teleport) */
    /* a checkpoint can be made in the middle of a turn, when callers may
       still use them; they stay on fmon until the end of the turn */
    if (iflags.purge_monsters && !check_pointing)
        dmonsfree();

    /* if we're tearing down the current level without saving anything
       (which happens upon entrance to the endgame or after an aborted
       restore attempt) then we don't want to do any actual I/O */
    if (mode == FREE_SAVE)
        goto skip_lots;

    if (fd < 0)
    {
        panic("Save on bad file!"); /* impossible */
        return;
    }
#ifdef MFLOPPY
    count_only = (mode & COUNT_SAVE);
#endif
    if (lev >= 0 && lev <= maxledgerno())
        level_info[lev].flags |= VISITED;
    bwrite(fd, (genericptr_t) &hackpid, sizeof(hackpid));
#ifdef TOS
    tlev = lev;
    tlev &= 0x00ff;
    bwrite(fd, (genericptr_t) &tlev, sizeof(tlev));
#else
    bwrite(fd, (genericptr_t) &lev, sizeof(lev));
#endif
    savecemetery(fd, mode, &level.bonesinfo);
    savelevl(fd,
             (boolean) ((sfsaveinfo.sfi1 & SFI1_RLECOMP) == SFI1_RLECOMP));
    bwrite(fd, (genericptr_t) lastseentyp, sizeof(lastseentyp));
    /* a level that is only being copied keeps the time it was last active */
    timestamp = u.uz.dlevel ? monstermoves : omoves;
    bwrite(fd, (genericptr_t) &timestamp, sizeof(timestamp));
    bwrite(fd, (genericptr_t) &upstair, sizeof(stairway));
    bwrite(fd, (genericptr_t) &dnstair, sizeof(stairway));
    bwrite(fd, (genericptr_t) &upladder, sizeof(stairway));
    bwrite(fd, (genericptr_t) &dnladder, sizeof(stairway));
    bwrite(fd, (genericptr_t) &sstairs, sizeof(stairway));
    bwrite(fd, (genericptr_t) &updest, sizeof(dest_area));
    bwrite(fd, (genericptr_t) &dndest, sizeof(dest_area));
    bwrite(fd, (genericptr_t) &noteledest, sizeof(dest_area));
    bwrite(fd, (genericptr_t) &level.flags, sizeof(level.flags));
    bwrite(fd, (genericptr_t) doors, sizeof(doors));
    save_rooms(fd); /* no dynamic memory to reclaim */

/* from here on out, saving also involves allocated memory cleanup */
skip_lots:
    /* this comes before the map, so need cleanup here if we skipped */
    if (mode == FREE_SAVE)
        savecemetery(fd, mode, &level.bonesinfo);
    /* must be saved before mons, objs, and buried objs */
    save_timers(fd, mode, RANGE_LEVEL);
    save_light_sources(fd, mode, RANGE_LEVEL);
    save_sound_sources(fd, mode, RANGE_LEVEL);

    savemonchn(fd, fmon, mode);
    save_worm(fd, mode); /* save worm information */
    savetrapchn(fd, ftrap, mode);
    saveobjchn(fd, fobj, mode);
    saveobjchn(fd, level.buriedobjlist, mode);
    saveobjchn(fd, billobjs, mode);
    saveobjchn(fd, memoryobjs, mode);
    if (release_data(mode))
    {
        int x,y;

        for (y = 0; y < ROWNO; y++)
            for (x = 0; x < COLNO; x++)
                level.monsters[x][y] = 0;
        fmon = 0;
        ftrap = 0;
        fobj = 0;
        level.buriedobjlist = 0;
        billobjs = 0;
        memoryobjs = 0;
        lastmemoryobj = 0;
        /* level.bonesinfo = 0; -- handled by savecemetery() */
    }
    save_engravings(fd, mode);
    savedamage(fd, mode);
    save_regions(fd, mode);
    if (mode != FREE_SAVE)
        bflush(fd);
}

static void
savelevl(int fd, boolean rlecomp)
{
#ifdef RLECOMP
    struct rm *prm, *rgrm;
    int x, y;
    uchar match;

    if (rlecomp) {
        /* perform run-length encoding of rm structs */

        rgrm = &levl[0][0]; /* start matching at first rm */
        match = 0;

        for (y = 0; y < ROWNO; y++) {
            for (x = 0; x < COLNO; x++) {
                prm = &levl[x][y];
                if (prm->glyph == rgrm->glyph && prm->typ == rgrm->typ
                    && prm->seenv == rgrm->seenv
                    && is_levl_horizontal(prm) == is_levl_horizontal(rgrm)
                    && prm->flags == rgrm->flags && is_levl_lit(prm) == is_levl_lit(rgrm)
                    && is_levl_waslit(prm) == is_levl_waslit(rgrm)
                    && prm->roomno == rgrm->roomno && is_levl_edge(prm) == is_levl_edge(rgrm)
                    && is_levl_candig(prm) == is_levl_candig(rgrm)) {
                    match++;
                    if (match > 254) {
                        match = 254; /* undo this match */
                        goto writeout;
                    }
                } else {
                /* the run has been broken,
                 * write out run-length encoding */
                writeout:
                    bwrite(fd, (genericptr_t) &match, sizeof(uchar));
                    bwrite(fd, (genericptr_t) rgrm, sizeof(struct rm));
                    /* start encoding again. we have at least 1 rm
                     * in the next run, viz. this one. */
                    match = 1;
                    rgrm = prm;
                }
            }
        }
        if (match > 0) {
            bwrite(fd, (genericptr_t) &match, sizeof(uchar));
            bwrite(fd, (genericptr_t) rgrm, sizeof(struct rm));
        }
        return;
    }
#else /* !RLECOMP */
    nhUse(rlecomp);
#endif /* ?RLECOMP */
    bwrite(fd, (genericptr_t) levl, sizeof levl);
}

/*ARGSUSED*/
void
bufon(int fd)
{
    (*saveprocs.save_bufon)(fd);
    return;
}

/*ARGSUSED*/
void
bufoff(int fd)
{
    (*saveprocs.save_bufoff)(fd);
    return;
}

/* flush run and buffer */
void
bflush(int fd)
{
    (*saveprocs.save_bflush)(fd);
    return;
}

void
bwrite(int fd, genericptr_t loc, size_t num)
{
    (*saveprocs.save_bwrite)(fd, loc, num);
    return;
}

void
bclose(int fd)
{
    (*saveprocs.save_bclose)(fd);
    return;
}

static int bw_fd = -1;
static FILE *bw_FILE = 0;
static boolean buffering = FALSE;

static void
def_bufon(int fd)
{
#ifdef UNIX
    if (bw_fd != fd) {
        if (bw_fd >= 0)
        {
            program_state.panic_handling = 1;
            panic("double buffering unexpected: bw_fd=%d, fd=%d", bw_fd, fd);
        }
        bw_fd = fd;
        if ((bw_FILE = fdopen(fd, "w")) == 0)
        {
            program_state.panic_handling = 1;
            panic("buffering of file %d failed", fd);
        }
    }
#endif
    buffering = TRUE;
}

static void
def_bufoff(int fd)
{
    def_bflush(fd);
    buffering = FALSE;
}

static void
def_bflush(int fd)
{
#ifdef UNIX
    if (fd == bw_fd) {
        if (fflush(bw_FILE) == EOF)
            panic("flush of savefile failed!");
    }
#endif
    return;
}

static void
def_bwrite(int fd, genericptr_t loc, size_t num)
{
    boolean failed;

#ifdef MFLOPPY
    bytes_counted += num;
    if (count_only)
        return;
#endif

#ifdef UNIX
    if (buffering) {
        if (fd != bw_fd)
            panic("unbuffered write to fd %d (!= %d)", fd, bw_fd);

        failed = (fwrite(loc, (int) num, 1, bw_FILE) != 1);
    } else
#endif /* UNIX */
    {
        /* lint wants 3rd arg of write to be an int; lint -p an unsigned */
#if defined(BSD) || defined(ULTRIX) || defined(WIN32) || defined(_MSC_VER)
        failed = ((int64_t) write(fd, loc, (int) num) != (int64_t) num);
#else /* e.g. SYSV, __TURBOC__ */
        failed = ((int64_t) write(fd, loc, num) != (int64_t) num);
#endif
    }

    if (failed) {
#if defined(UNIX) || defined(VMS) || defined(__EMX__)
        if (program_state.done_hup)
            nh_terminate(EXIT_FAILURE);
        else
#endif
            panic("cannot write %zu bytes to file #%d", num, fd);
    }
}

void
def_bclose(int fd)
{
    bufoff(fd);
#ifdef UNIX
    if (fd == bw_fd) {
        (void) fclose(bw_FILE);
        bw_fd = -1;
        bw_FILE = 0;
    } else
#endif
        (void) nhclose(fd);
    return;
}

#ifdef ZEROCOMP
/* The runs of zero-run compression are flushed after the game state or a
 * level is written out.  This adds a couple bytes to a save file, where
 * the runs could be mashed together, but it allows gluing together game
 * state and level files to form a save file, and it means the flushing
 * does not need to be specifically called for every other time a level
 * file is written out.
 */

#define RLESC '\0' /* Leading character for run of LRESC's */
#define flushoutrun(ln) (zerocomp_bputc(RLESC), zerocomp_bputc(ln), ln = -1)

#ifndef ZEROCOMP_BUFSIZ
#define ZEROCOMP_BUFSIZ BUFSZ
#endif
static NEARDATA unsigned char outbuf[ZEROCOMP_BUFSIZ];
static NEARDATA unsigned short outbufp = 0;
static NEARDATA short outrunlength = -1;
static NEARDATA int bwritefd;
static NEARDATA boolean compressing = FALSE;

/*dbg()
{
    HUP printf("outbufp %d outrunlength %d\n", outbufp,outrunlength);
}*/

static void
zerocomp_bputc(int c)
{
#ifdef MFLOPPY
    bytes_counted++;
    if (count_only)
        return;
#endif
    if (outbufp >= sizeof outbuf) {
        (void) write(bwritefd, outbuf, sizeof outbuf);
        outbufp = 0;
    }
    outbuf[outbufp++] = (unsigned char) c;
}

/*ARGSUSED*/
static void
zerocomp_bufon(int fd)
{
    compressing = TRUE;
    return;
}

/*ARGSUSED*/
static void
zerocomp_bufoff(int fd)
{
    if (outbufp) {
        outbufp = 0;
        panic("closing file with buffered data still unwritten");
    }
    outrunlength = -1;
    compressing = FALSE;
    return;
}

/* flush run and buffer */
static void
zerocomp_bflush(int fd)
{
    bwritefd = fd;
    if (outrunlength >= 0) { /* flush run */
        flushoutrun(outrunlength);
    }
#ifdef MFLOPPY
    if (count_only)
        outbufp = 0;
#endif

    if (outbufp) {
        if (write(fd, outbuf, outbufp) != outbufp) {
#if defined(UNIX) || defined(VMS) || defined(__EMX__)
            if (program_state.done_hup)
                nh_terminate(EXIT_FAILURE);
            else
#endif
                zerocomp_bclose(fd); /* panic (outbufp != 0) */
        }
        outbufp = 0;
    }
}

static void
zerocomp_bwrite(int fd, genericptr_t loc, size_t num)
{
    unsigned char *bp = (unsigned char *) loc;

    if (!compressing) {
#ifdef MFLOPPY
        bytes_counted += num;
        if (count_only)
            return;
#endif
        if ((size_t) write(fd, loc, num) != num) {
#if defined(UNIX) || defined(VMS) || defined(__EMX__)
            if (program_state.done_hup)
                nh_terminate(EXIT_FAILURE);
            else
#endif
                panic("cannot write %u bytes to file #%d", num, fd);
        }
    } else {
        bwritefd = fd;
        for (; num; num--, bp++) {
            if (*bp == RLESC) { /* One more char in run */
                if (++outrunlength == 0xFF) {
                    flushoutrun(outrunlength);
                }
            } else {                     /* end of run */
                if (outrunlength >= 0) { /* flush run */
                    flushoutrun(outrunlength);
                }
                zerocomp_bputc(*bp);
            }
        }
    }
}

void
zerocomp_bclose(int fd)
{
    zerocomp_bufoff(fd);
    (void) nhclose(fd);
    return;
}
#endif /* ZEROCOMP */

static void
savelevchn(int fd, int mode)
{
    s_level *tmplev, *tmplev2;
    int cnt = 0;

    for (tmplev = sp_levchn; tmplev; tmplev = tmplev->next)
        cnt++;
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &cnt, sizeof(int));

    for (tmplev = sp_levchn; tmplev; tmplev = tmplev2) {
        tmplev2 = tmplev->next;
        if (perform_bwrite(mode))
            bwrite(fd, (genericptr_t) tmplev, sizeof(s_level));
        if (release_data(mode))
            free((genericptr_t) tmplev);
    }
    if (release_data(mode))
        sp_levchn = 0;
}

/* used when saving a level and also when saving dungeon overview data */
void
savecemetery(int fd, int mode, struct cemetery **cemeteryaddr)
{
    struct cemetery *thisbones, *nextbones;
    int flag;

    flag = *cemeteryaddr ? 0 : -1;
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &flag, sizeof flag);
    nextbones = *cemeteryaddr;
    while ((thisbones = nextbones) != 0) {
        nextbones = thisbones->next;
        if (perform_bwrite(mode))
            bwrite(fd, (genericptr_t) thisbones, sizeof *thisbones);
        if (release_data(mode))
            free((genericptr_t) thisbones);
    }
    if (release_data(mode))
        *cemeteryaddr = 0;
}

static void
savedamage(int fd, int mode)
{
    struct damage *damageptr, *tmp_dam;
    unsigned int xl = 0;

    damageptr = level.damagelist;
    for (tmp_dam = damageptr; tmp_dam; tmp_dam = tmp_dam->next)
        xl++;
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &xl, sizeof(xl));

    while (xl--) {
        if (perform_bwrite(mode))
            bwrite(fd, (genericptr_t) damageptr, sizeof(*damageptr));
        tmp_dam = damageptr;
        damageptr = damageptr->next;
        if (release_data(mode))
            free((genericptr_t) tmp_dam);
    }
    if (release_data(mode))
        level.damagelist = 0;
}

static void
saveobj(int fd, struct obj *otmp)
{
    size_t buflen, zerobuf = 0;

    buflen = sizeof(struct obj);
    bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
    bwrite(fd, (genericptr_t) otmp, buflen);
    if (otmp->oextra) {
        if (ONAME(otmp))
            buflen = strlen(ONAME(otmp)) + 1;
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) ONAME(otmp), buflen);

        if (UONAME(otmp))
            buflen = strlen(UONAME(otmp)) + 1;
        else
            buflen = 0;
        bwrite(fd, (genericptr_t)&buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t)UONAME(otmp), buflen);

        /* defer to savemon() for this one */
        if (OMONST(otmp))
            savemon(fd, OMONST(otmp));
        else
            bwrite(fd, (genericptr_t) &zerobuf, sizeof zerobuf);

        if (OMID(otmp))
            buflen = sizeof(unsigned);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) OMID(otmp), buflen);

        if (OLONG(otmp))
            buflen = sizeof(int64_t);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) OLONG(otmp), buflen);

        if (OMAILCMD(otmp))
            buflen = strlen(OMAILCMD(otmp)) + 1;
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) OMAILCMD(otmp), buflen);
    }
}

static void
saveobjchn(int fd, struct obj *otmp, int mode)
{
    struct obj *otmp2;
    //int minusone = -1;
    size_t zero = 0;

    while (otmp) {
        otmp2 = otmp->nobj;
        if (perform_bwrite(mode)) {
            saveobj(fd, otmp);
        }
        if (Has_contents(otmp))
            saveobjchn(fd, otmp->cobj, mode);
        if (release_data(mode)) {
            /*
             * If these are on the floor, the discarding could be
             * due to game save, or we could just be changing levels.
             * Always invalidate the pointer, but ensure that we have
             * the o_id in order to restore the pointer on reload.
             */
            if (otmp == context.victual.piece) {
                context.victual.o_id = otmp->o_id;
                context.victual.piece = (struct obj *) 0;
            }
            if (otmp == context.tin.tin) {
                context.tin.o_id = otmp->o_id;
                context.tin.tin = (struct obj *) 0;
            }
            if (otmp == context.spbook.book) {
                context.spbook.o_id = otmp->o_id;
                context.spbook.book = (struct obj *) 0;
            }
            otmp->where = OBJ_FREE; /* set to free so dealloc will work */
            otmp->nobj = NULL;      /* nobj saved into otmp2 */
            otmp->cobj = NULL;      /* contents handled above */
            otmp->timed = 0;        /* not timed any more */
            set_obj_lamplit(otmp, 0);      /* caller handled lights */
            set_obj_makingsound(otmp, 0);  /* caller handled sounds */
            dealloc_obj(otmp);
        }
        otmp = otmp2;
    }
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &zero, sizeof(zero));
}

static void
savemon(int fd, struct monst *mtmp)
{
    size_t buflen, zerobuf = 0;

    buflen = sizeof(struct monst);
    bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
    bwrite(fd, (genericptr_t) mtmp, buflen);
    if (mtmp->mextra) 
    {
        if (MNAME(mtmp))
            buflen = strlen(MNAME(mtmp)) + 1;
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) MNAME(mtmp), buflen);

        if (UMNAME(mtmp))
            buflen = strlen(UMNAME(mtmp)) + 1;
        else
            buflen = 0;
        bwrite(fd, (genericptr_t)&buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t)UMNAME(mtmp), buflen);
        
        if (EGD(mtmp))
            buflen = sizeof(struct egd);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) EGD(mtmp), buflen);

        if (EPRI(mtmp))
            buflen = sizeof(struct epri);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) EPRI(mtmp), buflen);

        if (ESMI(mtmp))
            buflen = sizeof(struct esmi);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t)&buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t)ESMI(mtmp), buflen);

        if (ENPC(mtmp))
            buflen = sizeof(struct enpc);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t)&buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t)ENPC(mtmp), buflen);

        if (ESHK(mtmp))
            buflen = sizeof(struct eshk);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) ESHK(mtmp), buflen);

        if (EMIN(mtmp))
            buflen = sizeof(struct emin);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) EMIN(mtmp), buflen);

        if (EDOG(mtmp))
            buflen = sizeof(struct edog);
        else
            buflen = 0;
        bwrite(fd, (genericptr_t) &buflen, sizeof buflen);
        if (buflen > 0)
            bwrite(fd, (genericptr_t) EDOG(mtmp), buflen);

        if (MMONST(mtmp))
            savemon(fd, MMONST(mtmp));
        else
            bwrite(fd, (genericptr_t)&zerobuf, sizeof zerobuf);

        if (MOBJ(mtmp))
            saveobj(fd, MOBJ(mtmp));
        else
            bwrite(fd, (genericptr_t)&zerobuf, sizeof zerobuf);

        /* mcorpsenm is inline int rather than pointer to something,
           so doesn't need to be preceded by a length field */
        bwrite(fd, (genericptr_t) &MCORPSENM(mtmp), sizeof MCORPSENM(mtmp));
    }
}

static void
savemonchn(int fd, struct monst *mtmp, int mode)
{
    struct monst *mtmp2;
    //int minusone = -1;
    size_t zero = 0;

    while (mtmp) {
        mtmp2 = mtmp->nmon;
        /* a checkpoint leaves out monsters which have died and left the map;
           one still on the map may have a light source or timer to go with it */
        boolean skipmon = (check_pointing && DEADMONSTER(mtmp) && !is_mon_isgd(mtmp)
                           && mtmp != u.usteed && m_at(mtmp->mx, mtmp->my) != mtmp);
        if (perform_bwrite(mode) && !skipmon) {
            mtmp->mnum = monsndx(mtmp->data);
            if (is_mon_ispriest(mtmp))
                forget_temple_entry(mtmp); /* EPRI() */
            if (is_mon_issmith(mtmp))
                forget_smithy_entry(mtmp); /* ESMI() */
            if (is_mon_isnpc(mtmp))
                forget_npc_entry(mtmp); /* ENPC() */
            savemon(fd, mtmp);
        }
        if (mtmp->minvent && !skipmon)
            saveobjchn(fd, mtmp->minvent, mode);
        if (release_data(mode)) {
            if (mtmp == context.polearm.hitmon) {
                context.polearm.m_id = mtmp->m_id;
                context.polearm.hitmon = NULL;
            }
            mtmp->nmon = NULL;  /* nmon saved into mtmp2 */
            dealloc_monst(mtmp);
        }
        mtmp = mtmp2;
    }
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &zero, sizeof(zero));
}




/* save traps; ftrap is the only trap chain so the 2nd arg is superfluous */
static void
savetrapchn(int fd, struct trap *trap, int mode)
{
    static const struct trap zerotrap;
    struct trap *trap2;

    while (trap) {
        trap2 = trap->ntrap;
        if (perform_bwrite(mode))
            bwrite(fd, (genericptr_t) trap, sizeof (struct trap));
        if (release_data(mode))
            dealloc_trap(trap);
        trap = trap2;
    }
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &zerotrap, sizeof zerotrap);
}

/* save all the fruit names and ID's; this is used only in saving whole games
 * (not levels) and in saving bones levels.  When saving a bones level,
 * we only want to save the fruits which exist on the bones level; the bones
 * level routine marks nonexistent fruits by making the fid negative.
 */
void
savefruitchn(int fd, int mode)
{
    static const struct fruit zerofruit = { { 0 }, 0, 0 };
    struct fruit *f2, *f1;

    f1 = ffruit;
    while (f1) {
        f2 = f1->nextf;
        if (f1->fid >= 0 && perform_bwrite(mode))
            bwrite(fd, (genericptr_t) f1, sizeof (struct fruit));
        if (release_data(mode))
            dealloc_fruit(f1);
        f1 = f2;
    }
    if (perform_bwrite(mode))
        bwrite(fd, (genericptr_t) &zerofruit, sizeof zerofruit);
    if (release_data(mode))
        ffruit = 0;
}

void
reset_fruitchn(void)
{
    savefruitchn(0, FREE_SAVE);

}

void
store_plname_in_file(int fd)
{
    int plsiztmp = PL_NSIZ;

    bufoff(fd);
    /* bwrite() before bufon() uses plain write() */
    bwrite(fd, (genericptr_t) &plsiztmp, sizeof(plsiztmp));
    bwrite(fd, (genericptr_t) plname, plsiztmp);
    //debugprint("store_plname_in_file (fd=%d)", fd);
    bufon(fd);
    return;
}


void
store_save_game_stats_in_file(int fd, int64_t time_stamp)
{
    struct save_game_stats gamestats = { 0 };
    gamestats.glyph = abs(u_to_glyph());
    gamestats.gui_glyph = maybe_get_replaced_glyph(gamestats.glyph, u.ux, u.uy, data_to_replacement_info(gamestats.glyph, LAYER_MONSTER, (struct obj*)0, &youmonst, 0UL, 0UL, 0UL, MAT_NONE, 0));
    gamestats.rolenum = urole.rolenum;
    gamestats.racenum = urace.racenum;
    gamestats.gender = Ufemale;
    gamestats.alignment = u.ualign.type;
    gamestats.ulevel = (short)u.ulevel;
    Strcpy(gamestats.dgn_name, dungeons[u.uz.dnum].dname);

    s_level* slev = Is_special(&u.uz);
    mapseen* mptr = 0;
    if (slev)
        mptr = find_mapseen(&u.uz);

    if (slev && mptr && is_msflag_special_level_true_nature_known(&mptr->flags))
    {
        Sprintf(gamestats.level_name, "%s", slev->name);
    }
    gamestats.dnum = u.uz.dnum;
    gamestats.dlevel = u.uz.dlevel;
    gamestats.depth = depth(&u.uz);
    gamestats.game_difficulty = context.game_difficulty;
    gamestats.umoves = moves;
    gamestats.debug_mode = wizard;
    gamestats.explore_mode = discover;
    gamestats.modern_mode = ModernMode;
    gamestats.casual_mode = CasualMode;
    gamestats.save_flags = 
        (flags.non_scoring ? SAVEFLAGS_NON_SCORING : 0) | (TournamentMode ? SAVEFLAGS_TOURNAMENT_MODE : 0) |
        (flags.save_file_tracking_value ? SAVEFLAGS_FILETRACK_VALID : 0);
    gamestats.time_stamp = time_stamp;
    gamestats.num_recoveries = n_game_recoveries;

    bufoff(fd);
    /* bwrite() before bufon() uses plain write() */
    bwrite(fd, (genericptr_t)&gamestats, sizeof gamestats);
    //debugprint("store_save_game_stats_in_file (fd=%d)", fd);
    bufon(fd);
    return;
}

static void
save_msghistory(int fd, int mode)
{
    char *msg, *attrs, *colors;
    //int msgcount = 0;
    int msglen = 0;
    int minusone = -1;
    boolean init = TRUE;

    if (perform_bwrite(mode)) {
        /* ask window port for each message in sequence */
        while ((msg = getmsghistory_ex(&attrs, &colors, init)) != 0) {
            init = FALSE;
            msglen = (int)strlen(msg);
            if (msglen < 1)
                continue;
            /* sanity: truncate if necessary (shouldn't happen);
               no need to modify msg[] since terminator isn't written */
            if (msglen > BUFSZ - 1)
                msglen = BUFSZ - 1;
            bwrite(fd, (genericptr_t) &msglen, sizeof(msglen));
            bwrite(fd, (genericptr_t) msg, msglen);
            bwrite(fd, (genericptr_t) attrs, msglen);
            bwrite(fd, (genericptr_t) colors, msglen);
            //++msgcount;
        }
        bwrite(fd, (genericptr_t) &minusone, sizeof(int));
    }
    //debugpline1("Stored %d messages into savefile.", msgcount);
    /* note: we don't attempt to handle release_data() here */
}

void
store_savefileinfo(int fd)
{
    /* sfcap (decl.c) describes the savefile feature capabilities
     * that are supported by this port/platform build.
     *
     * sfsaveinfo (decl.c) describes the savefile info that actually
     * gets written into the savefile, and is used to determine the
     * save file being written.

     * sfrestinfo (decl.c) describes the savefile info that is
     * being used to read the information from an existing savefile.
     *
     */

    bufoff(fd);
    /* bwrite() before bufon() uses plain write() */
    bwrite(fd, (genericptr_t) &sfsaveinfo, sizeof sfsaveinfo);
    //debugprint("store_savefileinfo (fd=%d)", fd);
    bufon(fd);
    return;
}

void
set_savepref(const char *suitename)
{
    if (!strcmpi(suitename, "externalcomp")) {
        saveprocs.name = "externalcomp";
        saveprocs.save_bufon = def_bufon;
        saveprocs.save_bufoff = def_bufoff;
        saveprocs.save_bflush = def_bflush;
        saveprocs.save_bwrite = def_bwrite;
        saveprocs.save_bclose = def_bclose;
        sfsaveinfo.sfi1 |= SFI1_EXTERNALCOMP;
        sfsaveinfo.sfi1 &= ~SFI1_ZEROCOMP;
    }
    if (!strcmpi(suitename, "!rlecomp")) {
        sfsaveinfo.sfi1 &= ~SFI1_RLECOMP;
    }
#ifdef ZEROCOMP
    if (!strcmpi(suitename, "zerocomp")) {
        saveprocs.name = "zerocomp";
        saveprocs.save_bufon = zerocomp_bufon;
        saveprocs.save_bufoff = zerocomp_bufoff;
        saveprocs.save_bflush = zerocomp_bflush;
        saveprocs.save_bwrite = zerocomp_bwrite;
        saveprocs.save_bclose = zerocomp_bclose;
        sfsaveinfo.sfi1 |= SFI1_ZEROCOMP;
        sfsaveinfo.sfi1 &= ~SFI1_EXTERNALCOMP;
    }
#endif
#ifdef RLECOMP
    if (!strcmpi(suitename, "rlecomp")) {
        sfsaveinfo.sfi1 |= SFI1_RLECOMP;
    }
#endif
}

/* also called by prscore(); this probably belongs in dungeon.c... */
void
free_dungeons(void)
{
#ifdef FREE_ALL_MEMORY
    savelevchn(0, FREE_SAVE);
    save_dungeon(0, FALSE, TRUE);
#endif
    return;
}

void
free_dynamic_data_A(void)
{
#if defined(UNIX) && defined(MAIL)
    free_maildata();
#endif
    unload_qtlist();
    free_menu_coloring();
    free_invbuf();           /* let_to_name (invent.c) */
    free_youbuf();           /* You_buf,&c (pline.c) */
    msgtype_free();

}

void
free_dynamic_data_B(void)
{
#define free_animals() mon_animal_list(FALSE)
    free_animals();
    /* some pointers in iflags */
    if (iflags.wc_font_map)
        free(iflags.wc_font_map);
    if (iflags.wc_font_message)
        free(iflags.wc_font_message);
    if (iflags.wc_font_text)
        free(iflags.wc_font_text);
    if (iflags.wc_font_menu)
        free(iflags.wc_font_menu);
    if (iflags.wc_font_status)
        free(iflags.wc_font_status);
    for (int i = 0; i < MAX_TILE_SHEETS; i++)
    {
        if (iflags.wc_tile_file[i])
            free(iflags.wc_tile_file[i]);
    }
    free_autopickup_exceptions();

    /* miscellaneous */
    /* free_pickinv_cache();  --  now done from really_done()... */
    free_symsets();

}

void
free_dynamic_data_C(void)
{
#if defined (DUMPLOG) || defined (DUMPHTML)
    dumplogfreemessages();
#endif

    /* last, because it frees data that might be used by panic() to provide
       feedback to the user; conceivably other freeing might trigger panic */
    sysopt_release(); /* SYSCF strings */
}

void
freedynamicdata(void)
{
    free_dynamic_data_A();
    tmp_at(DISP_FREEMEM, 0); /* temporary display effects */
#ifdef FREE_ALL_MEMORY
#define freeobjchn(X) (saveobjchn(0, X, FREE_SAVE), X = 0)
#define freemonchn(X) (savemonchn(0, X, FREE_SAVE), X = 0)
#define freetrapchn(X) (savetrapchn(0, X, FREE_SAVE), X = 0)
#define freefruitchn() savefruitchn(0, FREE_SAVE)
#define freenames() savenames(0, FREE_SAVE)
#define free_killers() save_killers(0, FREE_SAVE)
#define free_oracles() save_oracles(0, FREE_SAVE)
#define free_waterlevel() save_waterlevel(0, FREE_SAVE)
#define free_worm() save_worm(0, FREE_SAVE)
#define free_timers(R) save_timers(0, FREE_SAVE, R)
#define free_light_sources(R) save_light_sources(0, FREE_SAVE, R);
#define free_sound_sources(R) save_sound_sources(0, FREE_SAVE, R);
#define free_engravings() save_engravings(0, FREE_SAVE)
#define freedamage() savedamage(0, FREE_SAVE)
#define free_gamelog() save_gamelog(0, FREE_SAVE)

    /* move-specific data */
    dmonsfree(); /* release dead monsters */

    /* level-specific data */
    free_timers(RANGE_LEVEL);
    free_light_sources(RANGE_LEVEL);
    free_sound_sources(RANGE_LEVEL);
    clear_regions();
    freemonchn(fmon);
    free_worm(); /* release worm segment information */
    freetrapchn(ftrap);
    freeobjchn(fobj);
    freeobjchn(level.buriedobjlist);
    freeobjchn(billobjs);
    freeobjchn(memoryobjs);
    memoryobjs = 0;
    lastmemoryobj = 0;
    free_engravings();
    freedamage();

    /* game-state data */
    free_killers();
    free_timers(RANGE_GLOBAL);
    free_light_sources(RANGE_GLOBAL);
    free_sound_sources(RANGE_GLOBAL);
    freeobjchn(invent);
    freeobjchn(magic_objs);
    freeobjchn(migrating_objs);
    freemonchn(migrating_mons);
    freemonchn(mydogs); /* ascension or dungeon escape */
    /* freelevchn();  --  [folded into free_dungeons()] */
    free_oracles();
    freefruitchn();
    freenames();
    free_waterlevel();
    free_gamelog();
    free_dungeons();

    free_dynamic_data_B();
#endif /* FREE_ALL_MEMORY */
    if (VIA_WINDOWPORT())
        status_finish();

    free_dynamic_data_C();
    return;
}

void
reset_save(void)
{
    havestate = TRUE;

    bw_fd = -1;
    bw_FILE = 0;
    buffering = FALSE;

    ustuck_id = 0;
    usteed_id = 0;
    steed_off_level_reported = FALSE;

#ifdef MFLOPPY
    bytes_counted = 0;
    count_only = 0;
#endif

#ifdef MICRO
    dotcnt = 0;
    dotrow = 0; /* also used in restore */
#endif

#ifdef ZEROCOMP
    *outbuf = 0;
    outbufp = 0;
    outrunlength = -1;
    bwritefd = 0;
    compressing = FALSE;
#endif
}

#ifdef MFLOPPY
boolean
swapin_file(int lev)
{
    char to[PATHLEN], from[PATHLEN];

    Sprintf(from, "%s%s", permbones, alllevels);
    Sprintf(to, "%s%s", levels, alllevels);
    set_levelfile_name(from, lev);
    set_levelfile_name(to, lev);
    if (iflags.checkspace) {
        while (level_info[lev].size > freediskspace(to))
            if (!swapout_oldest())
                return FALSE;
    }
    if (wizard) {
        pline("Swapping in `%s'.", from);
        wait_synch();
    }
    copyfile(from, to);
    (void) unlink(from);
    level_info[lev].where = ACTIVE;
    return TRUE;
}

static boolean
swapout_oldest(void)
{
    char to[PATHLEN], from[PATHLEN];
    int i, oldest;
    int64_t oldtime;

    if (!ramdisk)
        return FALSE;
    for (i = 1, oldtime = 0, oldest = 0; i <= maxledgerno(); i++)
        if (level_info[i].where == ACTIVE
            && (!oldtime || level_info[i].time < oldtime)) {
            oldest = i;
            oldtime = level_info[i].time;
        }
    if (!oldest)
        return FALSE;
    Sprintf(from, "%s%s", levels, alllevels);
    Sprintf(to, "%s%s", permbones, alllevels);
    set_levelfile_name(from, oldest);
    set_levelfile_name(to, oldest);
    if (wizard) {
        pline("Swapping out `%s'.", from);
        wait_synch();
    }
    copyfile(from, to);
    (void) unlink(from);
    level_info[oldest].where = SWAPPED;
    return TRUE;
}

static void
copyfile(char *from, char *to)
{
#ifdef TOS
    if (_copyfile(from, to))
        panic("Can't copy %s to %s", from, to);
#else
    char buf[BUFSIZ]; /* this is system interaction, therefore
                       * BUFSIZ instead of GnollHack's BUFSZ */
    int nfrom, nto, fdfrom, fdto;

    if ((fdfrom = open(from, O_RDONLY | O_BINARY, FCMASK)) < 0)
        panic("Can't copy from %s !?", from);
    if ((fdto = open(to, O_WRONLY | O_BINARY | O_CREAT | O_TRUNC, FCMASK)) < 0)
        panic("Can't copy to %s", to);
    do {
        nfrom = (int)read(fdfrom, buf, BUFSIZ);
        nto = (int)write(fdto, buf, nfrom);
        if (nto != nfrom)
            panic("Copyfile failed!");
    } while (nfrom == BUFSIZ);
    (void) nhclose(fdfrom);
    (void) nhclose(fdto);
#endif /* TOS */
}

/* see comment in bones.c */
void
co_false(void)
{
    count_only = FALSE;
    return;
}

#endif /* MFLOPPY */

/*save.c*/
