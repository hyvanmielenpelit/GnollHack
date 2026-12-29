/*
 * libproc.c  
 * Copyright (c) Janne Gustafsson, 2022
 */

#include "hack.h"
#include "libproc.h"
#include "callback.h"
#include "dlb.h"
#include <stdarg.h>

struct window_procs lib_procs = {
    "LIB",
    WC_COLOR | WC_HILITE_PET | WC_ALIGN_MESSAGE | WC_ALIGN_STATUS | WC_INVERSE
        | WC_TILE_WIDTH | WC_TILE_HEIGHT | WC_TILE_FILE
        | WC_VARY_MSGCOUNT | WC_WINDOWCOLORS | WC_PLAYER_SELECTION
        | WC_SPLASH_SCREEN | WC_POPUP_DIALOG | WC_MOUSE_SUPPORT,
#ifdef STATUS_HILITES
    WC2_HITPOINTBAR | WC2_FLUSH_STATUS | WC2_RESET_STATUS | WC2_HILITE_STATUS |
#endif
    WC2_SELECTSAVED | WC2_STATUSLINES | WC2_HEREWINDOW | WC2_SCREEN_TEXT |
    WC2_ANIMATIONS | WC2_LIBRARY | WC2_SPECIAL_SYMBOLS | WC2_MENU_SUFFIXES |
    WC2_FADING_ANIMATIONS | WC2_MENU_SHOWS_OK_CANCEL | WC2_MENU_IS_FULL_SCREEN | WC2_MENU_PROPER_SUBTITLE |
    WC2_SPELL_HOTBAR | WC2_SUPPRESS_HIST,
    lib_init_nhwindows, lib_player_selection, lib_askname,
    lib_get_nh_event, lib_exit_nhwindows, lib_suspend_nhwindows,
    lib_resume_nhwindows, lib_create_nhwindow_ex, lib_clear_nhwindow,
    lib_display_nhwindow, lib_destroy_nhwindow, lib_curs, lib_putstr_ex, lib_putstr_ex2,
    genl_putmixed_ex, lib_display_file, lib_start_menu_ex, lib_add_menu, lib_add_extended_menu,
    lib_end_menu_ex, lib_select_menu,
    genl_message_menu, /* no need for X-specific handling */
    lib_update_inventory, lib_mark_synch, lib_wait_synch,
#ifdef CLIPPING
    lib_cliparound,
#endif
#ifdef POSITIONBAR
    donull,
#endif
    lib_print_glyph, lib_issue_gui_command, lib_raw_print, lib_raw_print_bold, lib_nhgetch,
    lib_nh_poskey, lib_nhbell, lib_doprev_message, lib_yn_function_ex,
    lib_getlin_ex, lib_get_ext_cmd, lib_number_pad, lib_delay_output, lib_delay_output_milliseconds, lib_delay_output_intervals,
#ifdef CHANGE_COLOR /* only a Mac option currently */
    lib_change_color, 
#ifdef MAC
    lib_change_background,
    lib_set_font_name,
#endif
    lib_get_color_string,
#endif
    /* other defs that really should go away (they're tty specific) */
    lib_start_screen, lib_end_screen, lib_outrip,
    lib_preference_update, lib_getmsghistory_ex, lib_putmsghistory_ex,
    lib_status_init, lib_status_finish, lib_status_enablefield,
    lib_status_update,
    genl_can_suspend_yes,
    lib_stretch_window,
    lib_set_animation_timer_interval,
    lib_open_special_view,
    lib_stop_all_sounds,
    lib_play_immediate_ghsound,
    lib_play_ghsound_occupation_ambient,
    lib_play_ghsound_effect_ambient,
    lib_set_effect_ambient_volume,
    lib_play_ghsound_music,
    lib_play_ghsound_level_ambient,
    lib_play_ghsound_environment_ambient,
    lib_adjust_ghsound_general_volumes,
    lib_add_ambient_ghsound,
    lib_delete_ambient_ghsound,
    lib_set_ambient_ghsound_volume,
    lib_clear_context_menu,
    lib_add_context_menu,
    lib_update_status_button,
    lib_toggle_animation_timer,
    lib_display_floating_text,
    lib_display_screen_text,
    lib_display_popup_text,
    lib_display_gui_effect,
    lib_update_cursor,
    lib_ui_has_input,
    lib_exit_hack,
};

struct callback_procs lib_callbacks = { 0 }; /* To be set by RunGnollHack in gnhapi.c */

char convert_gnhch(int ch);
void __lib_status_update(int idx, genericptr_t ptr, int chg, int percent, int color, uint64_t* colormasks);
void monst_to_info(struct monst*, struct monst_info*);
int get_condition_color(int cond_mask);

/* Moved these outside of function so that they do not take stack space */
static char _buf[UTF8BUFSZ] = "";
static char _buf2[UTF8BUFSZ] = "";
static char _qbuf[UTF8QBUFSZ] = "";
static char _qtbuf[UTF8QBUFSZ] = "";
static char _ibuf[UTF8IBUFSZ] = "";
static char _bigbuf[UTF8BUFSZ * 4] = "";
static char _utf8buf[UTF8BUFSZ] = "";
static char _superutf8buf[UTF8BUFSZ] = "";
static char _subutf8buf[UTF8BUFSZ] = "";
static char _titleutf8buf[UTF8BUFSZ] = "";


/* Function definitions */
void lib_init_nhwindows(int* argc, char **argv)
{
    lib_callbacks.callback_init_nhwindows();
    iflags.window_inited = 1;
    iflags.using_gui_sounds = 1;
    iflags.using_gui_tiles = 1;
}

void lib_player_selection(void)
{
    struct ghsound_music_info mi = { 0 };
    mi.ghsound = GHSOUND_MUSIC_PLAYER_SELECTION;
    mi.volume = 1.0f;
    play_ghsound_music(mi);

    int res = common_player_selection();
    if (res == 1)
    {
        res = lib_callbacks.callback_player_selection();
        if (res != 0)
            lib_bail((char*)0);
    }
    else if (res == 2)
    {
        lib_bail((char*)0);
    }
}

/* Checks plname against the existing saves before a new character takes it; allow_load offers
   to load the existing character, and include_running refuses the name of a crashed game of this
   mode. Returns 0 when the name is free or its saves were deleted on Yes, 'l' to load the existing
   character, 'n' to ask for another name, and 'q' to quit. */
static char
lib_check_existing_character(boolean allow_load, boolean include_running)
{
    char qbuf[BUFSZ + PL_NSIZ] = "";
    char ans;
    boolean load_error = FALSE, load_imported = FALSE;
    int matches;

    plname_from_error_savefile = FALSE;
    plname_from_imported_savefile = FALSE;

    if (game_in_progress_elsewhere(plname))
    {
        show_game_already_running("This character is being played in another "
                                  "GnollHack window. Choose another name, or "
                                  "save or exit the game there first.");
        return 'n';
    }

    matches = check_same_name_saves(include_running, &load_error, &load_imported);

    if (matches & SAME_NAME_SAVE_OTHER_MODE)
    {
        if (TournamentMode && (matches & SAME_NAME_SAVE_OTHER_MODE_IMPORTED))
            Sprintf(qbuf, "There is already an imported character named \'%s\'. Imported games cannot be played in tournament mode, so choose another name.", plname);
        else
            Sprintf(qbuf, "There is already a %s character named \'%s\'. Tournament and regular characters cannot share a name, so choose another name.",
                TournamentMode ? "regular" : "tournament", plname);
        show_save_name_message("Name Already in Use", qbuf);
        return 'n';
    }
    if (matches & SAME_NAME_SAVE_RUNNING)
    {
        Sprintf(qbuf, "A game for a character named \'%s\' did not end properly and can still be recovered. Choose another name, or recover that game from the saved games list.", plname);
        show_save_name_message("Name Already in Use", qbuf);
        return 'n';
    }
    if (!(matches & (SAME_NAME_SAVE_REGULAR | SAME_NAME_SAVE_IMPORTED)))
        return 0;

    if (!(matches & SAME_NAME_SAVE_IMPORTED))
        Sprintf(qbuf, "There is already a saved game for a character named \'%s\'. Do you want to overwrite the save file and delete the existing character?", plname);
    else if (!(matches & SAME_NAME_SAVE_REGULAR))
        Sprintf(qbuf, "There is already an imported saved game for a character named \'%s\'. Do you want to overwrite the save file and delete the existing character?", plname);
    else
    {
        Sprintf(qbuf, "There are already saved games for characters named \'%s\', one of them imported. Do you want to overwrite the save files and delete the existing characters?", plname);
        if (allow_load)
            Strcat(qbuf, " Load continues the one that was not imported.");
    }

    if (allow_load)
        ans = lib_yn_function_ex(YN_STYLE_GENERAL, ATR_NONE, CLR_RED, NO_GLYPH, "Overwrite Existing Character?",
            qbuf, "ynql", 'n', "Yes\nNo\nQuit\nLoad", (const char*)0, 0UL);
    else
        ans = lib_yn_function_ex(YN_STYLE_GENERAL, ATR_NONE, CLR_RED, NO_GLYPH, "Overwrite Existing Character?",
            qbuf, "ynq", 'n', "Yes\nNo\nQuit", (const char*)0, 0UL);

    switch (ans)
    {
    case 'y':
        delete_same_name_savefiles();
        return 0;
    case 'l':
        plname_from_error_savefile = load_error;
        plname_from_imported_savefile = load_imported;
        set_savefile_name(TRUE);
        if (load_imported && !confirm_imported_load())
        {
            plname_from_error_savefile = FALSE;
            plname_from_imported_savefile = FALSE;
            set_savefile_name(TRUE);
            return 'n';
        }
        return 'l';
    case 'q':
        return 'q';
    default:
        return 'n';
    }
}

void lib_askname(void)
{
    char mdbuf[BUFSZ] = "";
    char modenamebuf[BUFSZ] = "";
    char modedescbuf[BUFSZ] = "";
    char utf8buf[PL_NSIZ * 4 + UTF8BUFSZ] = "";
    Sprintf(mdbuf, "%s mode", get_game_mode_text(FALSE));
    strcpy_capitalized_for_title(modenamebuf, mdbuf);
    Strcpy(modedescbuf, get_game_mode_description());
    *modedescbuf = highc(*modedescbuf);
    int res = 0;

    struct ghsound_music_info mi = { 0 };
    mi.ghsound = GHSOUND_MUSIC_PLAYER_SELECTION;
    mi.volume = 1.0f;
    play_ghsound_music(mi);

#ifdef SELECTSAVED
    if (iflags.wc2_selectsaved && !iflags.renameinprogress)
    {
        do
        {
            boolean repeataskname = FALSE;
            int menures = restore_menu(WIN_ERR);
            switch (menures)
            {
            case -1:
                lib_bail((char*)0); // "Until next time then..."); /* quit */
                /*NOTREACHED*/
                return;
            case 2:
            case 0: /* no game chosen; start new game */
                do
                {
                    repeataskname = FALSE;
                    *utf8buf = 0;
                    res = lib_callbacks.callback_askname(modenamebuf, modedescbuf, utf8buf);
                    if (res)
                    {
                        char ansbuf[PL_NSIZ + BUFSZ] = "";
                        copyUTF8toCP437(ansbuf, sizeof(ansbuf), utf8buf, sizeof(utf8buf));
                        ansbuf[sizeof(ansbuf) - 1] = 0;
                        int i, len = (int)strlen(ansbuf);
                        for (i = 0; i < len; i++)
                            if (ansbuf[i] > 127 || ansbuf[i] < 0)
                                ansbuf[i] = '_';

                        Strncpy(plname, ansbuf, PL_NSIZ - 1);
                        plname[PL_NSIZ - 1] = '\0';
                        char ans = lib_check_existing_character(TRUE, TRUE);
                        if (ans == 'l')
                        {
                            return;
                        }
                        else if (ans == 0)
                        {
                            if(!wizard)
                                iflags.renameallowed = TRUE;
                            return;
                        }
                        else
                        {
                            *utf8buf = 0;
                            *plname = 0;
                            if (ans == 'n')
                                repeataskname = TRUE;
                        }
                    }
                    else
                    {
                        if (menures == 2)
                            lib_bail((char*)0); // Cannot return to restore_menu, so terminate the program; otherwise the game will repeat askname until a name is given, which is not the intention
                    }
                } while (repeataskname);
                break;
            case 1:
                return; /* plname[] has been set */
            }
        } while (*utf8buf == 0);
        return;
    }
#endif /* SELECTSAVED */

    boolean askagain;
    do
    {
        askagain = FALSE;
        *utf8buf = 0;
        res = lib_callbacks.callback_askname(modenamebuf, modedescbuf, utf8buf);
        if (!res)
            lib_bail((char*)0); /* quit */
        else
        {
            char ansbuf[PL_NSIZ + BUFSZ] = "";
            copyUTF8toCP437(ansbuf, sizeof(ansbuf), utf8buf, sizeof(utf8buf));
            ansbuf[sizeof(ansbuf) - 1] = 0;
            int i, len = (int)strlen(ansbuf);
            for (i = 0; i < len; i++)
                if (ansbuf[i] > 127 || ansbuf[i] < 0)
                    ansbuf[i] = '_';

            Strncpy(plname, ansbuf, PL_NSIZ - 1);
            plname[PL_NSIZ - 1] = '\0';

            /* A rename during role selection can neither load nor recover the existing character */
            char ans = lib_check_existing_character(!iflags.renameinprogress, iflags.renameinprogress);
            if (ans == 'q')
                lib_bail((char*)0); /* quit */
            else if (ans == 'n')
            {
                *plname = 0;
                askagain = TRUE;
            }
        }
    } while (askagain);
    if (!wizard)
        iflags.renameallowed = TRUE;
}

void lib_get_nh_event(void)
{
    lib_callbacks.callback_get_nh_event();
}

void lib_exit_nhwindows(const char* param)
{
    lib_callbacks.callback_exit_nhwindows(param);
    iflags.window_inited = 0;
}

void lib_suspend_nhwindows(const char* param)
{
    lib_callbacks.callback_suspend_nhwindows(param);
}

void lib_resume_nhwindows(void)
{
    lib_callbacks.callback_resume_nhwindows();
}

winid lib_create_nhwindow_ex(int type, int style, int glyph, struct extended_create_window_info info)
{
    struct objclassdata ocdata = get_objclassdata(info.object);
    return lib_callbacks.callback_create_nhwindow_ex(type, style, glyph,
        (uchar)((info.object ? 1 : 0) | (info.monster ? 2 : 0) | (Hallucination ? 4 : 0) | (info.create_flags & WINDOW_CREATE_FLAGS_ACTIVE ? 8 : 0)
        | (info.create_flags & WINDOW_CREATE_FLAGS_USE_SPECIAL_SYMBOLS ? 16 : 0) | (info.create_flags & WINDOW_CREATE_FLAGS_ASCENDED ? 32 : 0)),
        info.object, &ocdata);
}

void lib_clear_nhwindow(winid wid)
{
    lib_callbacks.callback_clear_nhwindow(wid);
}

void lib_display_nhwindow(winid wid, boolean block)
{
    lib_callbacks.callback_display_nhwindow(wid, (uchar)block);
}

void lib_destroy_nhwindow(winid wid)
{
    lib_callbacks.callback_destroy_nhwindow(wid);
    return;
}

void lib_curs(winid wid, int x, int y)
{
    lib_callbacks.callback_curs(wid, x, y);
}

/* text is supposed to be in CP437; if text is UTF8 encoding, call callback_putstr_ex directly */
void lib_putstr_ex(winid wid, const char* text, int attr, int color, int append)
{
    *_buf = 0;
    if (text)
        write_text2buf_utf8(_buf, UTF8BUFSZ, text);
    lib_callbacks.callback_putstr_ex(wid, text ? _buf : 0, attr, color, append);
}

void lib_putstr_ex2(winid wid, const char* text, const char* attrs, const char* colors, int attr, int color, int append)
{
    *_buf = 0;
    if (text)
        write_text2buf_utf8(_buf, UTF8BUFSZ, text);
    //lib_callbacks.callback_putstr_ex(wid, attrs ? attrs[0] : attr, text ? buf : 0, append, colors ? colors[0] : color);
    lib_callbacks.callback_putstr_ex2(wid, text ? _buf : 0, attrs, colors, attr, color, append);
}

void lib_display_file(const char* filename, boolean must_exist)
{
    dlb* f;
    //lib_callbacks.callback_display_file(filename, must_exist);

    f = dlb_fopen(filename, RDTMODE);
    if (!f) 
    {
        if (must_exist) 
        {
            char message[BUFSZ];
            Sprintf(message, "Warning! Could not find file: %s", filename);
            raw_print(message);
        }
    }
    else 
    {
        winid textwin;
#define LLEN 128
        char line[LLEN];

        textwin = lib_create_nhwindow_ex(NHW_TEXT, GHWINDOW_STYLE_DISPLAY_FILE, NO_GLYPH, zerocreatewindowinfo);

        while (dlb_fgets(line, LLEN, f)) 
        {
            size_t len;
            len = strlen(line);
            if (line[len - 1] == '\n')
                line[len - 1] = '\x0';

            /* The files are already in UTF8 encoding, so do not convert again by using lib_putstr_ex */
            lib_callbacks.callback_putstr_ex(textwin, line, ATR_NONE, NO_COLOR, 0);
        }
        (void)dlb_fclose(f);

        lib_display_nhwindow(textwin, 1);
        lib_destroy_nhwindow(textwin);
    }

}

static int last_menu_style = 0;
void lib_start_menu_ex(winid wid, int style, int glyph, uint64_t mflags)
{
    last_menu_style = style;
    lib_callbacks.callback_start_menu_ex(wid, style, glyph, mflags);
}

void lib_add_menu(winid wid, int glyph, const ANY_P* identifier, char accelerator, char group_accel, int attr, int color, const char* str, boolean presel)
{
    if (!str)
        return;

    *_buf = 0;
    if (str)
        write_text2buf_utf8(_buf, UTF8BUFSZ, str);
#ifdef TEXTCOLOR
    if(iflags.use_menu_color && menu_style_allows_menu_coloring(last_menu_style))
        get_menu_coloring(str, &color, &attr);
#endif
    lib_callbacks.callback_add_menu(wid, glyph, identifier->a_int64, (cschar)accelerator, (cschar)group_accel, attr, color, str ? _buf : 0, (uchar)presel);
}

void lib_add_extended_menu(winid wid, int glyph, const ANY_P* identifier, char accelerator, char group_accel, int attr, int color, const char* str, boolean presel, struct extended_menu_info info)
{
    if (!str)
        return;

    *_buf = 0;
    if(str)
        write_text2buf_utf8(_buf, UTF8BUFSZ, str);

#ifdef TEXTCOLOR
    if (iflags.use_menu_color && menu_style_allows_menu_coloring(last_menu_style))
        get_menu_coloring(str, &color, &attr);
#endif
    if (info.object)
        set_obj_glyph(info.object);

    struct objclassdata ocdata = get_objclassdata(info.object);
    lib_callbacks.callback_add_extended_menu(wid, glyph, identifier->a_int64, (cschar)accelerator, (cschar)group_accel, attr, color, str ? _buf : 0, (uchar)presel,
        (info.object ? (!(info.menu_flags & MENU_FLAGS_COUNT_DISALLOWED) ? (int)info.object->quan : 0) : ((info.menu_flags & MENU_FLAGS_USE_NUM_ITEMS) ? info.num_items : 0)),
        (uint64_t)(info.object ? info.object->o_id : 0), 
        (uint64_t)(info.monster ? info.monster->m_id : 0),
        (cschar)info.heading_for_group_accelerator, (cschar)info.special_mark,
        (uint64_t)info.menu_flags,
        (uchar)((info.object ? MENU_DATAFLAGS_HAS_OBJECT_DATA : 0) | (info.monster ? MENU_DATAFLAGS_HAS_MONSTER_DATA : 0) | (Hallucination ? MENU_DATAFLAGS_HALLUCINATED : 0) | (info.monster && is_mon_female(info.monster) ? MENU_DATAFLAGS_FEMALE : 0)),
        (info.menu_flags & MENU_FLAGS_CONTENTS_KNOWN) ? info.num_items : info.style, info.object, &ocdata, info.attrs, info.colors);
}

void lib_end_menu_ex(winid wid, const char* prompt, const char* subtitle)
{
    *_buf = *_buf2 = 0;
    if (prompt)
        write_text2buf_utf8(_buf, UTF8BUFSZ, prompt);
    if (subtitle)
        write_text2buf_utf8(_buf2, UTF8BUFSZ, subtitle);

    lib_callbacks.callback_end_menu_ex(wid, prompt ? _buf : 0, subtitle ? _buf2 : 0);
}

int lib_select_menu(winid wid, int how, MENU_ITEM_P** selected)
{
    int64_t* picklist = 0;
    int picklistsize = 0;
    int cnt = lib_callbacks.callback_select_menu(wid, how, &picklist, &picklistsize);
    int i;

    if (!selected)
    {
        if (picklist)
            lib_callbacks.callback_free_memory(picklist);
        return 0;
    }

    *selected = 0;

    if (cnt > 0)
    {
        if (!picklist)
            return -1;

        /* Three values per selected row: identifier, count and MENU_ITEMFLAGS_* */
        if (picklistsize < cnt * 3)
        {
            lib_callbacks.callback_free_memory(picklist);
            return -1;
        }

        *selected = (MENU_ITEM_P*)malloc(sizeof(MENU_ITEM_P) * cnt);
        if (!*selected)
        {
            lib_callbacks.callback_free_memory(picklist);
            return -1;
        }
        for (i = 0; i < cnt; i++)
        {
            (*selected)[i].item.a_int64 = picklist[3 * i];
            (*selected)[i].count = picklist[3 * i + 1];
            (*selected)[i].itemflags = (uint64_t)picklist[3 * i + 2];
        }
    }

    if (picklist)
        lib_callbacks.callback_free_memory(picklist);

    return cnt;
}

void lib_update_inventory(void)
{
    lib_callbacks.callback_update_inventory();
}

void lib_mark_synch(void)
{
    lib_callbacks.callback_mark_synch();
}

void lib_wait_synch(void)
{
    libdef_wait_synch();
}

void lib_cliparound(int x, int y, boolean force)
{
    lib_callbacks.callback_cliparound(x, y, (uchar)force);
}

extern const nhsym cp437toUnicode[256];

void lib_print_glyph(winid wid, xchar x, xchar y, struct layer_info layers)
{
    int32_t symbol;
    nhsym sym = 0;
    int ocolor = 0;
    uint64_t special = 0UL;

    (void)mapglyph(layers, &sym, &ocolor, &special, x, y);
    symbol = SYMHANDLING(H_IBM) && sym >= 0 && sym < 256 ? (int32_t)cp437toUnicode[sym] : (int32_t)sym;

    if (((special & MG_PET) && iflags.hilite_pet)
        || ((special & MG_OBJPILE) && iflags.hilite_pile)
        || ((special & MG_DETECT) && iflags.use_inverse)
        || ((special & MG_BW_LAVA) && iflags.use_inverse)
        || ((special & MG_STONE_INVERSE) && iflags.use_inverse))
    {
        special |= MG_INVERSE;
    }

    if ((special & MG_PEACEFUL) && flags.underline_peaceful)
    {
        special |= MG_UNDERLINE;
    }

    lib_callbacks.callback_print_glyph(wid, x, y, layers.glyph, layers.bkglyph, symbol, ocolor, special, &layers);

    if (program_state.in_bones || program_state.in_tricked)
        return;

    /* Now send all object data */
    /* Note: print_glyph clears all object data */
    boolean showing_detection = !!(layers.layer_flags & LFLAGS_SHOWING_DETECTION);

    int i;
    for (i = 0; i <= 1; i++)
    {
        int basewhere = 0;
        boolean use_nexthere = FALSE;
        struct obj* otmp = 0;
        struct obj mimic_obj = zeroobj;

        switch (i)
        {
        case 0:
        {
            if(!covers_objects(x, y))
                otmp = level.objects[x][y];

            /* Object mimic handling */
            boolean has_obj_mimic = FALSE;
            struct monst* mtmp = m_at(x, y);
            if (mtmp && (M_AP_TYPE(mtmp) == M_AP_OBJECT))
            {
                int sensed = (Can_detect_mimic(mtmp));
                if (!sensed)
                {
                    has_obj_mimic = TRUE;
                    if (has_mobj(mtmp))
                        mimic_obj = *MOBJ(mtmp);
                    else
                    {
                        mimic_obj.otyp = (short)mtmp->mappearance;
                        mimic_obj.oclass = objects[mimic_obj.otyp].oc_class;
                        mimic_obj.corpsenm = has_mcorpsenm(mtmp) ? MCORPSENM(mtmp) : PM_TENGU;
                        mimic_obj.quan = 1L;
                        mimic_obj.material = objects[mimic_obj.otyp].oc_material;
                    }
                    mimic_obj.ox = x;
                    mimic_obj.oy = y;
                    if (M_AP_FLAG(mtmp) & M_AP_F_DKNOWN)
                        set_obj_dknown(&mimic_obj, 1);
                    mimic_obj.glyph = obj_to_glyph(&mimic_obj, newsym_rn2);
                    mimic_obj.gui_glyph = maybe_get_replaced_glyph(mimic_obj.glyph, x, y, data_to_replacement_info(mimic_obj.glyph,
                        is_obj_drawn_in_front(&mimic_obj) ? LAYER_COVER_OBJECT : LAYER_OBJECT, &mimic_obj, (struct monst*)0, 0UL, 0UL, 0UL, MAT_NONE, 0));
                }
            }
            if (has_obj_mimic)
            {
                mimic_obj.nexthere = otmp;
                otmp = &mimic_obj;
            }

            use_nexthere = TRUE;
            basewhere = OBJ_FLOOR;
            break;
        }
        case 1:
            /* A possible mimic has been added to memory objects */
            otmp = level.locations[x][y].hero_memory_layers.memory_objchn;
            use_nexthere = TRUE;
            basewhere = OBJ_MEMORY;
            break;
        }

        for (; otmp; otmp = (use_nexthere ? otmp->nexthere : otmp->nobj))
        {
            if (showing_detection && !(otmp->speflags & SPEFLAGS_DETECTED))
                continue;

            uint64_t oflags = 0UL;
            if(is_obj_drawn_in_front(otmp))
                oflags |= OBJDATA_FLAGS_DRAWN_IN_FRONT;
            if (Hallucination)
                oflags |= OBJDATA_FLAGS_HALLUCINATION;
            if (uchain && otmp == uchain)
                oflags |= OBJDATA_FLAGS_UCHAIN;
            if (uball && otmp == uball)
                oflags |= OBJDATA_FLAGS_UBALL;
            if (is_obj_found_this_turn(otmp))
                oflags |= OBJDATA_FLAGS_FOUND_THIS_TURN;
            set_obj_glyph(otmp);

            struct objclassdata ocdata = get_objclassdata(otmp);
            lib_callbacks.callback_send_object_data(x, y, otmp, 2, basewhere, &ocdata, oflags);
            if (otmp->cobj)
            {
                struct obj* cotmp;
                for (cotmp = otmp->cobj; cotmp; cotmp = cotmp->nobj)
                {
                    uint64_t coflags = 0UL;
                    if (is_obj_drawn_in_front(otmp)) /* otmp to find the right object chain */
                        coflags |= OBJDATA_FLAGS_DRAWN_IN_FRONT;
                    if (Hallucination)
                        coflags |= OBJDATA_FLAGS_HALLUCINATION;
                    if (uchain && cotmp == uchain)
                        coflags |= OBJDATA_FLAGS_UCHAIN;
                    if (uball && cotmp == uball)
                        coflags |= OBJDATA_FLAGS_UBALL;

                    set_obj_glyph(cotmp);

                    struct objclassdata cocdata = get_objclassdata(cotmp);
                    lib_callbacks.callback_send_object_data(x, y, cotmp, 3, basewhere, &cocdata, (uint64_t)coflags);
                }
            }
        }
    }

    /* Add engravings */
    /* Note: print_glyph clears engraving data */
    struct engr* en;
    if ((layers.layer_flags & LFLAGS_L_ENGRAVING) != 0 && (en = engr_at(x, y)) != 0 && (en->engr_flags & ENGR_FLAGS_SEEN) != 0 && en->engr_txt && *en->engr_txt)
    {
        uint64_t gflags = 0UL;
        if (((!strcmp(en->engr_txt, Elbereth_word) || !strcmp(en->engr_txt, Gilthoniel_word)) && !Inhell) || (!strcmp(en->engr_txt, Morgoth_word) && Inhell))
            gflags |= 1;
        lib_callbacks.callback_send_engraving_data(0, x, y, en->engr_txt, (int)en->engr_type, (uint64_t)en->engr_flags, (uint64_t)gflags);
    }
}

void lib_issue_gui_command(int cmd_id, int cmd_param, int cmd_param2, const char* cmd_str)
{
    char* utf8buf = 0;
    if (cmd_str)
    {
        size_t utf8bufsize = strlen(cmd_str) * 4 + 1;
        utf8buf = (char*)alloc(utf8bufsize); 
        if (!utf8buf)
            return;
        if (!*cmd_str)
            *utf8buf = 0;
        else
            write_text2buf_utf8(utf8buf, utf8bufsize, cmd_str);
    }

    lib_callbacks.callback_issue_gui_command(cmd_id, cmd_param, cmd_param2, utf8buf);
    if (utf8buf)
        free((genericptr_t)utf8buf);

    switch (cmd_id)
    {
    case GUI_CMD_START_FLUSH:
    {
        lib_callbacks.callback_send_object_data(0, 0, 0, 4, 0, 0, 0UL); /* Clear out uchain and uball */
        if (uchain)
        {
            uint64_t oflags = 0UL;
            if (Hallucination)
                oflags |= OBJDATA_FLAGS_HALLUCINATION;
            oflags |= OBJDATA_FLAGS_UCHAIN;
            set_obj_glyph(uchain);

            struct objclassdata ocdata = get_objclassdata(uchain);
            lib_callbacks.callback_send_object_data(uchain->ox, uchain->oy, uchain, 5, uchain->where, &ocdata, (uint64_t)oflags);
        }
        if (uball)
        {
            uint64_t oflags = 0UL;
            if (Hallucination)
                oflags |= OBJDATA_FLAGS_HALLUCINATION;
            oflags |= OBJDATA_FLAGS_UBALL;
            set_obj_glyph(uball);

            struct objclassdata ocdata = get_objclassdata(uball);
            lib_callbacks.callback_send_object_data(uball->ox, uball->oy, uball, 5, uball->where, &ocdata, (uint64_t)oflags);
        }
        break;
    }
    case GUI_CMD_CLEAR_PET_DATA:
    {
        struct monst_info mi = { 0 };
        struct monst* mtmp;
        for (mtmp = fmon; mtmp; mtmp = mtmp->nmon)
        {
            if (!DEADMONSTER(mtmp) && is_tame(mtmp))
            {
                monst_to_info(mtmp, &mi);
                lib_callbacks.callback_send_monster_data(0, 0, 0, &mi, 0UL); /* Add a pet */
            }
        }
        break;
    }
    case GUI_CMD_REPORT_PLAY_TIME:
    {
        if (!context.game_started)
            break;
        int64_t timePassed = urealtime.finish_time - urealtime.start_timing;
        int64_t realtime = urealtime.realtime;
        lib_callbacks.callback_report_play_time(timePassed, realtime);
        break;
    }
    case GUI_CMD_GAME_START:
    {
        lib_callbacks.callback_report_player_name(plname);
        break;
    }
    case GUI_CMD_GAME_ENDED:
        break;
    default:
        break;
    }
}

void lib_raw_print(const char* str)
{
    *_buf = 0;
    if(str)
        write_text2buf_utf8(_buf, UTF8BUFSZ, str);
    lib_callbacks.callback_raw_print(str ? _buf : 0);
}

void lib_raw_print_bold(const char* str)
{
    *_buf = 0;
    if(str)
        write_text2buf_utf8(_buf, UTF8BUFSZ, str);
    lib_callbacks.callback_raw_print_bold(str ? _buf : 0);
}

int lib_nhgetch(void)
{
    return (int)convert_gnhch(lib_callbacks.callback_nhgetch());
}

int lib_nh_poskey(int* x, int* y, int* mod)
{
    return (int)convert_gnhch(lib_callbacks.callback_nh_poskey(x, y, mod));
}

void lib_nhbell(void)
{
    lib_callbacks.callback_nhbell();
}

int lib_doprev_message(void)
{
    return lib_callbacks.callback_doprev_message();
}

static char _defs[16] = { 0 };

char lib_yn_function_ex(int style, int attr, int color, int glyph, const char* title, const char* question, const char* choices, char def, const char* resp_desc, const char* introline, uint64_t ynflags)
{
    reset_found_this_turn(); /* Otherwise, after user input, the animation might play again upon flush_screen */

    *_qbuf = *_qtbuf = *_buf = *_buf2 = *_ibuf = 0;
    if(question)
        write_text2buf_utf8(_qbuf, UTF8QBUFSZ, question);
    if (title)
        write_text2buf_utf8(_qtbuf, UTF8QBUFSZ, title);
    if (introline)
        write_text2buf_utf8(_ibuf, UTF8IBUFSZ, introline);
    if (choices)
        write_text2buf_utf8(_buf, UTF8BUFSZ, choices);
    if (resp_desc)
        write_text2buf_utf8(_buf2, UTF8BUFSZ, resp_desc);
    _defs[0] = (char)def;
    _defs[1] = (char)0;
    int res = lib_callbacks.callback_yn_function_ex(style, attr, color, glyph, title ? _qtbuf : 0, question ? _qbuf : 0, choices ? _buf : 0, _defs, resp_desc ? _buf2 : 0, introline ? _ibuf : 0, ynflags);
    return convert_gnhch(res);
}

void lib_getlin_ex(int style, int attr, int color, const char* question, char* input, const char* placeholder, const char* linesuffix, const char* introline)
{
    reset_found_this_turn(); /* Otherwise, after user input, the animation might play again upon flush_screen */

    *_qbuf = *_buf = *_buf2 = *_ibuf = *_utf8buf = 0;
    if (question)
        write_text2buf_utf8(_qbuf, UTF8QBUFSZ, question);
    if (placeholder)
        write_text2buf_utf8(_buf, UTF8BUFSZ, placeholder);
    if (linesuffix)
        write_text2buf_utf8(_buf2, UTF8BUFSZ, linesuffix);
    if (introline)
        write_text2buf_utf8(_ibuf, UTF8IBUFSZ, introline);
    if ((style == GETLINE_GENERAL_PREFILLED || style == GETLINE_GENERAL_PREFILLED_SELECTED || style == GETLINE_PACKORDER
         || style == GETLINE_LABEL_NAME_PREFILLED_SELECTED) && input && *input)
        write_text2buf_utf8(_utf8buf, UTF8BUFSZ, input);

    int res = lib_callbacks.callback_getlin_ex(style, attr, color, _qbuf, placeholder ? _buf : 0, linesuffix ? _buf2 : 0, introline ? _ibuf : 0, _utf8buf);
    if (res && input)
    {
        char msgbuf[BUFSZ] = "";
        copyUTF8toCP437(msgbuf, sizeof(msgbuf), _utf8buf, sizeof(_utf8buf));
        Strncpy(input, msgbuf, BUFSZ - 1);
        input[BUFSZ - 1] = '\0';
    }
}

int lib_get_ext_cmd(void)
{
    *_utf8buf = 0;
    int res = lib_callbacks.callback_getlin_ex(GETLINE_EXTENDED_COMMAND, ATR_NONE, NO_COLOR, "Type an Extended Command", 0, 0, 0, _utf8buf);
    if (!res)
        return -1;

    if(*_utf8buf == 27 || *_utf8buf == 0)
        return -1;

    char buf[BUFSZ];
    copyUTF8toCP437(buf, sizeof(buf), _utf8buf, sizeof(_utf8buf));
    buf[BUFSZ - 1] = 0;
    mungspaces(buf);
    int extcmd = ext_cmd_from_txt(buf);
    if (extcmd == -1)
        pline("'%s' is an invalid extended command.", buf);

    return extcmd;
}


void lib_number_pad(int state)
{
    return;
}


void lib_delay_output(void)
{
    lib_callbacks.callback_delay_output();
    reduce_counters_intervals(2);
}

void lib_delay_output_milliseconds(int interval)
{
    lib_callbacks.callback_delay_output_milliseconds(interval);
    reduce_counters(interval);
}


void lib_delay_output_intervals(int intervals)
{
    lib_callbacks.callback_delay_output_intervals(intervals);
    reduce_counters_intervals(intervals);
}

#ifdef CHANGE_COLOR
void lib_change_color(int param1, int64_t param2, int param3)
{
    return;
}

#ifdef MAC
/*ARGUSED*/
static void
lib_change_background(int arg UNUSED)
{
    return;
}

/*ARGSUSED*/
static short
lib_set_font_name(winid window, char *fontname)
{
    return 0;
}
#endif /* MAC */

char* lib_get_color_string(void)
{
    return "";
}
#endif

void lib_start_screen(void)
{
    return;
}

void lib_end_screen(void)
{
    return;
}

void lib_outrip(winid wid, int how, time_t when)
{
    char kbuf[BUFSZ];
    formatkiller(kbuf, sizeof kbuf, how, FALSE);

    char tbuf[BUFSZ];
    int64_t year = yyyymmdd(when) / 10000L;
    Sprintf(tbuf, "%4lld", (long long)year);

    int points = (int)u.u_gamescore;

    lib_callbacks.callback_outrip(wid, plname, points, kbuf, tbuf);
}

void lib_preference_update(const char* pref)
{
    lib_callbacks.callback_preference_update(pref);
    if (!strcmp(pref, "statuslines"))
    {
        context.botl = context.botlx = 1;
    }
}

char* lib_getmsghistory_ex(char **attrs_ptr, char **colors_ptr, boolean init)
{
    static char buf[BUFSZ * 4] = "";
    static char attrs[BUFSZ * 4] = "";
    static char colors[BUFSZ * 4] = "";
    *_utf8buf = 0;
    int res = lib_callbacks.callback_getmsghistory(_utf8buf, attrs, colors, (uchar)init);
    if (res)
    {
        copyUTF8toCP437(buf, sizeof(buf), _utf8buf, sizeof(_utf8buf));
        buf[sizeof(buf) - 1] = 0; /* Insurance */

        if (attrs_ptr)
        {
            *attrs_ptr = attrs;
        }
        if (colors_ptr)
        {
            *colors_ptr = colors;
        }
    }
    return res ? buf : 0;
}

void lib_putmsghistory_ex(const char* msg, const char* attrs, const char* colors, boolean is_restoring)
{
    *_bigbuf = 0;
    if (msg)
        write_text2buf_utf8(_bigbuf, sizeof(_bigbuf), msg);

#if defined (DUMPLOG) || defined (DUMPHTML)
    /* saved_plines[] is not saved, so it is refilled from the history */
    if (msg)
        dumplogmsg(msg, attrs, colors, ATR_NONE, NO_COLOR);
#endif

    lib_callbacks.callback_putmsghistory(msg ? _bigbuf : 0, attrs, colors, (uchar)is_restoring);
}




extern const char* status_fieldnm[MAXBLSTATS];
extern const char* status_fieldfmt[MAXBLSTATS];
extern boolean status_activefields[MAXBLSTATS];
extern char* status_vals[MAXBLSTATS];
static int status_colors[MAXBLSTATS];
static uint64_t* cond_hilites;
static uint64_t active_conditions;
static const char* cond_names[NUM_BL_CONDITIONS] = {
    "Stone", "Slime", "Strngl", "Suffoc", "FoodPois", "TermIll", "Blind",
    "Deaf", "Stun", "Conf", "Hallu", "Lev", "Fly", "Ride", "Slow", "Paral",
    "Fear", "Sleep", "Cancl", "Silent", "Grab", "Rot", "Lyca", "Legs"
};

void lib_status_init(int reassessment)
{
    lib_callbacks.callback_status_init(reassessment);
    genl_status_init(reassessment);

}

void lib_status_finish(void)
{
    lib_callbacks.callback_status_finish();
    genl_status_finish();
}

void lib_status_enablefield(int fieldidx, const char* nm, const char* fmt, boolean enable)
{
    lib_callbacks.callback_status_enablefield(fieldidx, nm, fmt, (uchar)enable);
    genl_status_enablefield(fieldidx, nm, fmt, enable);

    if (!enable)
    {
        if (fieldidx == BL_UWEP || fieldidx == BL_UWEP2 || fieldidx == BL_UQUIVER)
        {
            uint64_t owepflags = 0UL;
            if (fieldidx == BL_UWEP)
                owepflags |= OBJDATA_FLAGS_UWEP;
            else if (fieldidx == BL_UWEP2)
                owepflags |= OBJDATA_FLAGS_UWEP2;
            else if (fieldidx == BL_UQUIVER)
                owepflags |= OBJDATA_FLAGS_UQUIVER;

            lib_callbacks.callback_send_object_data(0, 0, 0, 1, 0, 0, owepflags);
        }
    }
}


static short condcolors[NUM_BL_CONDITIONS] = { 0 };

void lib_status_update(int idx, genericptr_t ptr, int chg, int percent, int color, uint64_t* colormasks)
{
    __lib_status_update(idx, ptr, chg, percent, color, colormasks);

    char* txt = (char*)0;
    int64_t condbits = 0L;
    *_utf8buf = 0;
    if (ptr)
    {
        if (idx != BL_CONDITION)
        {
            txt = ptr;
        }
        else
        {
            int64_t* bits_ptr = (int64_t*)ptr;
            condbits = *bits_ptr;
        }
    }

    if (idx == BL_CONDITION)
    {
        int i;
        for (i = 0; i < NUM_BL_CONDITIONS; i++)
        {
            int cond_mask = 1 << i;
            short color = get_condition_color(cond_mask);
            condcolors[i] = color;
        }
    }

    if (txt)
        write_text2buf_utf8(_utf8buf, sizeof(_utf8buf), txt);

    lib_callbacks.callback_status_update(idx, txt ? _utf8buf : 0, (int64_t)condbits, chg, percent, color, !colormasks ? NULL : condcolors);

    if (idx == BL_UWEP || idx == BL_UWEP2 || idx == BL_UQUIVER)
    {
        struct obj* wep = idx == BL_UQUIVER ? uquiver : idx == BL_UWEP ? (uwep ? uwep : uarmg) : (uwep2 ? uwep2 : uarmg);
        uint64_t oflags = 0UL;
        if (Hallucination)
            oflags |= OBJDATA_FLAGS_HALLUCINATION;

        uint64_t owepflags = 0UL;
        boolean islauncher = wep && wep != uquiver && is_launcher(wep);
        struct obj* ammo = idx == BL_UQUIVER ? (struct obj*)0 : idx == BL_UWEP ? uquiver : uquiver;

        if (idx == BL_UWEP)
        {
            owepflags |= OBJDATA_FLAGS_UWEP;
            if (uwep && (is_pick(uwep) || is_saw(uwep) || is_axe(uwep) || is_whip(uwep) || is_hook(uwep) || is_appliable_pole_type_weapon(uwep) || is_lamp(uwep)))
            {
                if (uwep->speflags & SPEFLAGS_NO_PREVIOUS_WEAPON)
                {
                    owepflags |= OBJDATA_FLAGS_PREV_UNWIELD;
                }
                else
                {
                    struct obj* prevwep;
                    for (prevwep = invent; prevwep; prevwep = prevwep->nobj)
                    {
                        if (prevwep->speflags & SPEFLAGS_PREVIOUSLY_WIELDED)
                        {
                            owepflags |= OBJDATA_FLAGS_PREV_WEP_FOUND;
                            break;
                        }
                    }
                }
            }
        }
        else if (idx == BL_UWEP2)
        {
            owepflags |= OBJDATA_FLAGS_UWEP2;
            if(wep && (is_weapon(wep) && !is_shield(wep)) && !u.twoweap)
                owepflags |= OBJDATA_FLAGS_NOT_BEING_USED2;
            if (wep && !is_weapon(wep) && u.twoweap)
                owepflags |= OBJDATA_FLAGS_NOT_WEAPON2;
        }
        else if (idx == BL_UQUIVER)
        {
            islauncher = FALSE;
            owepflags |= OBJDATA_FLAGS_UQUIVER;
            if (wep && is_ammo(wep))
                owepflags |= OBJDATA_FLAGS_IS_AMMO;
            if (wep && throwing_weapon(wep))
                owepflags |= OBJDATA_FLAGS_THROWING_WEAPON;

        }
        if (islauncher)
        {
            if (!ammo)
                owepflags |= (idx == BL_UWEP ? OBJDATA_FLAGS_OUT_OF_AMMO1 : OBJDATA_FLAGS_OUT_OF_AMMO2);
            else if (!ammo_and_launcher(ammo, wep))
                owepflags |= (idx == BL_UWEP ? OBJDATA_FLAGS_WRONG_AMMO_TYPE1 : OBJDATA_FLAGS_WRONG_AMMO_TYPE2);
        }

        if (wep)
            set_obj_glyph(wep);

        struct objclassdata ocdata = get_objclassdata(wep);
        lib_callbacks.callback_send_object_data(0, 0, wep, wep ? 2 : 1, wep ? wep->where : 0, &ocdata, (uint64_t)(oflags | owepflags));
    }
}

void monst_to_info(struct monst* mtmp, struct monst_info* mi_ptr)
{
    if (!mtmp || !mi_ptr)
        return;

    mi_ptr->glyph = any_mon_to_glyph(mtmp, rn2_on_display_rng);
    mi_ptr->gui_glyph = maybe_get_replaced_glyph(mi_ptr->glyph, mtmp->mx, mtmp->my, data_to_replacement_info(mi_ptr->glyph, LAYER_MONSTER, (struct obj*)0, mtmp, 0UL, 0UL, 0UL, MAT_NONE, 0));

    char tempbuf[BUFSZ * 2] = "";
    if (has_umname(mtmp))
    {
        char umnbuf[BUFSZ * 2];
        Strcpy(umnbuf, UMNAME(mtmp));
        umnbuf[16] = '\0'; /* Limit the length of the name */
        Strcat(tempbuf, umnbuf);
    }
    else if (has_mname(mtmp) && is_mon_u_know_mname(mtmp))
    {
        char mnbuf[BUFSZ * 2];
        Strcpy(mnbuf, MNAME(mtmp));
        mnbuf[16] = '\0'; /* Limit the length of the name */
        Strcat(tempbuf, mnbuf);
    }
    else
    {
        char buf[BUFSZ];
        Strcpy(buf, mon_monster_name(mtmp));
        *buf = highc(*buf);
        Strcat(tempbuf, buf);
    }
    write_text2buf_utf8(mi_ptr->name, sizeof(mi_ptr->name), tempbuf);
    //Strncpy(mi_ptr->name, tempbuf, BUFSZ - 1);
    mi_ptr->name[sizeof(mi_ptr->name) - 1] = '\0';

    mi_ptr->m_id = mtmp->m_id;
    mi_ptr->mhp = mtmp->mhp;
    mi_ptr->mhpmax = mtmp->mhpmax;

    mi_ptr->status_bits = get_m_status_bits(mtmp, FALSE, appears_peaceful(mtmp) && !is_tame(mtmp), is_tame(mtmp), FALSE);
    mi_ptr->condition_bits = get_m_condition_bits(mtmp);
    get_m_buff_bits(mtmp, mi_ptr->buff_bits, FALSE);

    mi_ptr->monster_flags = 0UL;
}

void lib_set_health_color(int nhcolor)
{
    //Callback set health color    
}

void lib_bot_updated(void)
{
    //Callback redraw status??    
}


int get_condition_color(int cond_mask)
{
    if (!cond_hilites)
        return CLR_WHITE;

    int i;
    for (i = 0; i < CLR_MAX; i++)
        if (cond_hilites[i] & cond_mask)
            return i;
    return CLR_WHITE;
}

int get_condition_attr(int cond_mask)
{
    int i;
    int attr = 0;
    for (i = CLR_MAX; i < BL_ATTCLR_MAX; i++)
        if (cond_hilites[i] & cond_mask)
            attr |= hl_attridx_to_attrmask(i);
    return attr;
}

void lib_print_conditions(const char **names)
{
    int i;
    for (i = 0; i < NUM_BL_CONDITIONS; i++) 
    {
        int cond_mask = 1 << i;
        if (active_conditions & cond_mask)
        {
            const char* name = names[i];
            int color = get_condition_color(cond_mask);
            int attr = get_condition_attr(cond_mask);
            lib_putstr_ex(WIN_STATUS, " ", ATR_NONE, CLR_WHITE, 0);
            lib_putstr_ex(WIN_STATUS, name, hl_attrmask_to_atr(attr), color, 0);
        }
    }
}

void print_status_field(int idx, boolean first_field)
{
    if (!status_activefields[idx])
        return;

    const char* val = status_vals[idx];

    if (first_field && *val == ' ')
    {
        // Remove leading space of first field
        val++;
    }
    else if (!strcmp(val, " "))
    {
        // No extra spaces if the field is just a space
        val++;
    }
    else if (idx == BL_MODE && !first_field)
    {
        /* game mode has no leading space, so if we've moved
           it past the first position, provide one */
        lib_putstr_ex(WIN_STATUS, " ", ATR_NONE, CLR_WHITE, 0);
    }
    //else if (iflags.wc2_statuslines >= 3)
    //{
    //    /* looks like first field */
    //    if (idx == BL_SKILL && *val == ' ')
    //    {
    //        if (!strcmp(status_vals[BL_2WEP], " "))
    //            val++;
    //    }
    //    else if (idx == BL_HUNGER && *val == ' ')
    //    {
    //        if (!strcmp(status_vals[BL_2WEP], " ") && !strcmp(status_vals[BL_SKILL], " "))
    //            val++;
    //    }
    //    else if (idx == BL_CAP && *val == ' ')
    //    {
    //        if (!strcmp(status_vals[BL_2WEP], " ") && !strcmp(status_vals[BL_SKILL], " ") && !strcmp(status_vals[BL_HUNGER], " "))
    //            val++;
    //    }
    //    else if (idx == BL_CONDITION && *val == ' ')
    //    {
    //        if (!strcmp(status_vals[BL_2WEP], " ") && !strcmp(status_vals[BL_SKILL], " ") && !strcmp(status_vals[BL_HUNGER], " ") && !strcmp(status_vals[BL_CAP], " "))
    //            val++;
    //    }
    //}

    // Don't want coloring on leading spaces (ATR_INVERSE would show), so print those first
    while (*val == ' ')
    {
        lib_putstr_ex(WIN_STATUS, " ", ATR_NONE, CLR_WHITE, 0);
        val++;
    }

    if (idx == BL_CONDITION)
    {
        lib_print_conditions(cond_names);
    }
    else
    {
        int attr = (status_colors[idx] >> 8) & 0xFF;
        int color = status_colors[idx] & 0xFF;
        if (idx == BL_HP)
        {
            lib_set_health_color(color);
        }
        else if (idx == BL_HPMAX)
        {
            // Set hp-max to same color as hp if it's not explicitly defined
            if (color == NO_COLOR && attr == ATR_NONE && status_activefields[BL_HP])
            {
                attr = (status_colors[BL_HP] >> 8) & 0xFF;
                color = status_colors[BL_HP] & 0xFF;
            }
        }
        else if (idx == BL_ENEMAX)
        {
            // Set power-max to same color as power if it's not explicitly defined
            if (color == NO_COLOR && attr == ATR_NONE && status_activefields[BL_ENE])
            {
                attr = (status_colors[BL_ENE] >> 8) & 0xFF;
                color = status_colors[BL_ENE] & 0xFF;
            }
        }
        lib_putstr_ex(WIN_STATUS, val, hl_attrmask_to_atr(attr), color, 0);
    }
}

void lib_status_flush(void)
{
    enum statusfields idx;
    int i, j;

    const enum statusfields** fieldorder = iflags.wc2_statuslines < 3 ? fieldorders_2statuslines : flags.fullstatuslineorder ? fieldorders_alt : fieldorders;

    for (j = 0; fieldorder[j] != NULL && j < iflags.wc2_statuslines; j++)
    {
        curs(WIN_STATUS, 1, j);
        for (i = 0; i < MAX_STATUS_LINE_ITEMS && (idx = fieldorder[j][i]) != BL_FLUSH; i++)
            print_status_field(idx, i == 0);
    }

    lib_bot_updated();
}

void __lib_status_update(int idx, genericptr_t ptr, int chg, int percent, int color, uint64_t* colormasks)
{
    int64_t *condptr = (int64_t*)ptr;
    char *text = (char*)ptr;

    if (idx == BL_FLUSH || idx == BL_RESET)
    {
//        if (cond_hilites)
            lib_status_flush();
    }
    else if (status_activefields[idx])
    {
        if (idx == BL_CONDITION)
        {
            cond_hilites = colormasks;
            active_conditions = condptr ? *condptr : 0L;
            *status_vals[idx] = 0;
        }
        else
        {
            // Remove encoded glyph value. (This might break in the future if the format is changed in botl.c)
            if (idx == BL_GOLD && *text == '\\' && strlen(text) > 10)
            {
                char gbuf[BUFSZ];
                text += 10;
                Sprintf(gbuf, "$%s", text);
                Sprintf(status_vals[idx], status_fieldfmt[idx] ? status_fieldfmt[idx] : "%s", gbuf);
            }
            else
            {
                Sprintf(status_vals[idx], status_fieldfmt[idx] ? status_fieldfmt[idx] : "%s", text ? text : "");
            }
            status_colors[idx] = color;
        }
    }
}




void lib_stretch_window(void)
{
    return;
}

void lib_set_animation_timer_interval(unsigned int param)
{
    lib_callbacks.callback_set_animation_timer_interval((uint64_t)param);
    return;
}

int lib_open_special_view(struct special_view_info info)
{
    *_buf = *_buf2 = 0;
    if (info.text)
        write_text2buf_utf8(_buf, UTF8BUFSZ, info.text);
    if (info.title)
        write_text2buf_utf8(_buf2, UTF8BUFSZ, info.title);

    return lib_callbacks.callback_open_special_view(info.viewtype, info.text ? _buf : 0, info.title ? _buf2 : 0, info.attr, info.color, info.time_stamp);
}

void lib_stop_all_sounds(struct stop_all_info info)
{
    unsigned int saflags = info.stop_flags;
    unsigned int dialogue_mid = info.dialogue_mid;
    (void)lib_callbacks.callback_stop_all_sounds(saflags, dialogue_mid);
}

void lib_play_immediate_ghsound(struct ghsound_immediate_info info)
{
    if (info.ghsound == GHSOUND_NONE)
        return;

    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;
    const char **parameter_names = info.parameter_names;
    float* parameter_values = info.parameter_values;
    int parameterarraysize = MAX_SOUND_PARAMETERS;
    int sound_type = info.sound_type;
    int play_group = info.play_group;
    unsigned int dialogue_mid = info.dialogue_mid;
    unsigned int play_flags = info.play_flags;

    (void)lib_callbacks.callback_play_immediate_ghsound(ghsound, eventPath, eventBank, eventVolume, soundVolume,
        parameter_names, parameter_values, parameterarraysize, sound_type, play_group, dialogue_mid, play_flags);

}

void lib_play_ghsound_occupation_ambient(struct ghsound_occupation_ambient_info info)
{
    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;

    if (lib_callbacks.callback_play_ghsound_occupation_ambient(ghsound, eventPath, eventBank, eventVolume, soundVolume) != 0)
    {
        /* Error */
    }
}

void lib_play_ghsound_effect_ambient(struct ghsound_effect_ambient_info info)
{
    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;

    if (lib_callbacks.callback_play_ghsound_effect_ambient(ghsound, eventPath, eventBank, eventVolume, soundVolume) != 0)
    {
        /* Error */
    }
}

void lib_set_effect_ambient_volume(struct effect_ambient_volume_info info)
{
    if (lib_callbacks.callback_set_effect_ambient_volume((double)info.volume) != 0)
    {
        /* Error */
    }
}

void lib_play_ghsound_music(struct ghsound_music_info info)
{
    if (info.ghsound == GHSOUND_NONE)
        return;

    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;

    if (lib_callbacks.callback_play_ghsound_music(ghsound, eventPath, eventBank, eventVolume, soundVolume) != 0)
    {
        /* Error */
    }
}

void lib_play_ghsound_level_ambient(struct ghsound_level_ambient_info info)
{
    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;

    if (lib_callbacks.callback_play_ghsound_level_ambient(ghsound, eventPath, eventBank, eventVolume, soundVolume) != 0)
    {
        /* Error */
    }
}

void lib_play_ghsound_environment_ambient(struct ghsound_environment_ambient_info info)
{
    int ghsound = info.ghsound;
    const char* eventPath = ghsound2event[info.ghsound].eventPath;
    int eventBank = ghsound2event[info.ghsound].bank_id;
    double eventVolume = (double)ghsound2event[info.ghsound].volume;
    double soundVolume = (double)info.volume;

    if (lib_callbacks.callback_play_ghsound_environment_ambient(ghsound, eventPath, eventBank, eventVolume, soundVolume))
    {
        /* Error */
    }
}

void lib_adjust_ghsound_general_volumes(void)
{
    return;
}

void lib_add_ambient_ghsound(struct soundsource_t* soundsource)
{
    if (!soundsource)
        return;

    int ghsound = soundsource->ghsound;
    const char* eventPath = ghsound2event[ghsound].eventPath;
    int eventBank = ghsound2event[ghsound].bank_id;
    double eventVolume = (double)ghsound2event[ghsound].volume;
    double soundVolume = (double)soundsource->heard_volume;
    uint64_t idptr = 0;

    if (lib_callbacks.callback_add_ambient_ghsound(ghsound, eventPath, eventBank, eventVolume, (double)soundVolume, &idptr))
    {
        /* Error */
    }

    soundsource->ambient_ghsound_ptr = (void*)idptr;
}

void lib_delete_ambient_ghsound(struct soundsource_t* soundsource)
{
    if (!soundsource)
        return;

    lib_callbacks.callback_delete_ambient_ghsound((uint64_t)soundsource->ambient_ghsound_ptr);

}

void lib_set_ambient_ghsound_volume(struct soundsource_t* soundsource)
{
    if (!soundsource)
        return;
    lib_callbacks.callback_set_ambient_ghsound_volume((uint64_t)soundsource->ambient_ghsound_ptr, (double)soundsource->heard_volume);

    return;
}

void lib_exit_hack(int status)
{
    lib_callbacks.callback_exit_hack(status);
    lib_exit_platform(status);
}


void
lib_clear_context_menu(void)
{
    lib_callbacks.callback_clear_context_menu();
}

void
lib_add_context_menu(int cmd_def_char, int cmd_cur_char, int style, int glyph, const char* cmd_text, const char* target_text, int attr, int color)
{
    *_buf = *_buf2 = 0;
    if (cmd_text)
        write_text2buf_utf8(_buf, sizeof(_buf), cmd_text);
    if (target_text)
        write_text2buf_utf8(_buf2, sizeof(_buf2), target_text);
    lib_callbacks.callback_add_context_menu(cmd_def_char, cmd_cur_char, style, glyph, cmd_text ? _buf : 0, target_text ? _buf2 : 0, attr, color);
}

void
lib_update_status_button(int cmd, int btn, int val, uint64_t bflags)
{
    lib_callbacks.callback_update_status_button(cmd, btn, val, bflags);
}

void
lib_toggle_animation_timer(int timertype, int timerid, int state, int x, int y, int layer, uint64_t tflags)
{
    lib_callbacks.callback_toggle_animation_timer(timertype, timerid, state, x, y, layer, tflags);
}

void
lib_display_floating_text(int x, int y, const char* text, int style, int attr, int color, uint64_t tflags)
{
    *_utf8buf = 0;
    if (text)
        write_text2buf_utf8(_utf8buf, sizeof(_utf8buf), text);
    lib_callbacks.callback_display_floating_text(x, y, text ? _utf8buf : 0, style, attr, color, tflags);
}

void
lib_display_screen_text(const char* text, const char* supertext, const char* subtext, int style, int attr, int color, uint64_t tflags)
{
    *_utf8buf = *_superutf8buf = *_subutf8buf = 0;
    if (text)
        write_text2buf_utf8(_utf8buf, sizeof(_utf8buf), text);
    if (supertext)
        write_text2buf_utf8(_superutf8buf, sizeof(_superutf8buf), supertext);
    if (subtext)
        write_text2buf_utf8(_subutf8buf, sizeof(_subutf8buf), subtext);
    lib_callbacks.callback_display_screen_text(text ? _utf8buf : 0, supertext ? _superutf8buf : 0, subtext ? _subutf8buf : 0, style, attr, color, tflags);
}

void
lib_display_popup_text(const char* text, const char* title, int style, int attr, int color, int glyph, uint64_t tflags)
{
    *_utf8buf = *_titleutf8buf = 0;
    if (text)
        write_text2buf_utf8(_utf8buf, sizeof(_utf8buf), text);
    if (title)
        write_text2buf_utf8(_titleutf8buf, sizeof(_titleutf8buf), title);
    lib_callbacks.callback_display_popup_text(text ? _utf8buf : 0, title ? _titleutf8buf : 0, style, attr, color, glyph, tflags);
}

void
lib_display_gui_effect(int style, int subtype, int x, int y, int x2, int y2, uint64_t tflags)
{
    lib_callbacks.callback_display_gui_effect(style, subtype, x, y, x2, y2, tflags);
}

void
lib_update_cursor(int style, int cursor_flags, int show_on_u)
{
    lib_callbacks.callback_update_cursor(style, cursor_flags, show_on_u);
}

int
lib_ui_has_input(void)
{
    return lib_callbacks.callback_ui_has_input();
}


/* Helper functions */
void lib_bail(const char* mesg)
{
    nh_bail(EXIT_SUCCESS, mesg, TRUE);
}

void lib_init_platform(void)
{
    thread_lock_init();
    /* Tiles */
#ifdef USE_TILES
    process_tiledata(1, (const char*)0, glyph2tile, glyphtileflags);
#endif

}

void lib_exit_platform(int status)
{
    thread_lock_destroy();
}

/* Calls one callback of each delegate type that the start of a game can leave uncalled, so that its first call
   during play does not compile its native-to-managed stub. The arguments do nothing, or the callback returns at
   once between the start and end commands */
void lib_warm_up_callbacks(void)
{
    struct obj warmup_obj = zeroobj;
    struct objclassdata warmup_ocdata = { 0 };
    struct monst_info warmup_mi = { 0 };
    uint64_t warmup_sound_id = 0UL;

    if (!lib_callbacks.callback_issue_gui_command)
        return;

    lib_callbacks.callback_issue_gui_command(GUI_CMD_CALLBACK_WARM_UP_START, 0, 0, (const char*)0);

    lib_callbacks.callback_add_extended_menu(-1, NO_GLYPH, 0, 0, 0, ATR_NONE, NO_COLOR, (const char*)0, 0, 0,
        0UL, 0UL, 0, 0, 0UL, 0, 0, &warmup_obj, &warmup_ocdata, (const char*)0, (const char*)0);
    (void)lib_callbacks.callback_open_special_view(SPECIAL_VIEW_HELP_DIR, (const char*)0, (const char*)0, ATR_NONE, NO_COLOR, 0);
    lib_callbacks.callback_send_monster_data(1, 0, 0, &warmup_mi, 0UL);
    lib_callbacks.callback_send_engraving_data(1, 0, 0, (const char*)0, 0, 0UL, 0UL);
    (void)lib_callbacks.callback_add_ambient_ghsound(0, (const char*)0, 0, 0.0, 0.0, &warmup_sound_id);
    (void)lib_callbacks.callback_set_ambient_ghsound_volume(0UL, 0.0);
    (void)lib_callbacks.callback_delete_ambient_ghsound(0UL);
    (void)lib_callbacks.callback_stop_all_sounds(STOP_SOUNDS_FLAGS_ONLY_DIALOGUE_MID, 0);
    (void)lib_callbacks.callback_play_ghsound_occupation_ambient(0, (const char*)0, 0, 0.0, 0.0);
    (void)lib_callbacks.callback_play_ghsound_effect_ambient(0, (const char*)0, 0, 0.0, 0.0);
    (void)lib_callbacks.callback_set_effect_ambient_volume(0.0);
    lib_callbacks.callback_toggle_animation_timer(ANIMATION_TIMER_GENERAL, 0, 0, 0, 0, 0, 0UL);
    (void)lib_callbacks.callback_play_immediate_ghsound(0, (const char*)0, 0, 0.0, 0.0, (const char**)0, (float*)0, 0, 0, 0, 0U, 0U);
    lib_callbacks.callback_display_screen_text((const char*)0, (const char*)0, (const char*)0, 0, 0, 0, 0UL);
    lib_callbacks.callback_display_floating_text(0, 0, (const char*)0, 0, 0, 0, 0UL);
    lib_callbacks.callback_display_gui_effect(0, 0, 0, 0, 0, 0, 0UL);
    lib_callbacks.callback_update_cursor(0, 0, 0);
    lib_callbacks.callback_add_context_menu(0, 0, 0, 0, (const char*)0, (const char*)0, 0, 0);
    (void)lib_callbacks.callback_yn_function_ex(0, 0, 0, 0, (const char*)0, (const char*)0, (const char*)0, (const char*)0,
        (const char*)0, (const char*)0, 0UL);
    (void)lib_callbacks.callback_getlin_ex(0, 0, 0, (const char*)0, (const char*)0, (const char*)0, (const char*)0, (char*)0);
    lib_callbacks.callback_display_popup_text((const char*)0, (const char*)0, 0, 0, 0, 0, 0UL);

    lib_callbacks.callback_issue_gui_command(GUI_CMD_CALLBACK_WARM_UP_END, 0, 0, (const char*)0);
}







#ifdef USER_SOUNDS

void play_usersound(const char* filename, int volume)
{
    return;
}

#endif

void
libdef_raw_print(const char* s)
{
    puts(s);
}

void
libdef_raw_print_bold(const char* s)
{
    puts(s);
}

void
libdef_wait_synch(void)
{
    /* Config file error handling routines
     * call wait_sync() without checking to
     * see if it actually has a value,
     * leading to spectacular violations
     * when you try to execute address zero.
     * The existence of this allows early
     * processing to have something to execute
     * even though it essentially does nothing
     */
    return;
}


void
set_wincaps(uint64_t wincap1, uint64_t wincap2)
{
    if(wincap1 > 0)
        lib_procs.wincap = wincap1;
    if (wincap2 > 0)
        lib_procs.wincap2 = wincap2;
}

char convert_gnhch(int ch)
{
    char key = 0;
    switch (ch)
    {
    case -1:
        key = Cmd.move_SW;
        break;
    case -2:
        key = Cmd.move_S;
        break;
    case -3:
        key = Cmd.move_SE;
        break;
    case -4:
        key = Cmd.move_W;
        break;
    case -5:
        key = Cmd.spkeys[NHKF_RUN2];
        break;
    case -6:
        key = Cmd.move_E;
        break;
    case -7:
        key = Cmd.move_NW;
        break;
    case -8:
        key = Cmd.move_N;
        break;
    case -9:
        key = Cmd.move_NE;
        break;
    case -10:
        key = (char)'0';
        break;
    default:
        if (ch >= -19 && ch <= -10)
            key = (char)(abs(ch) - 10 + '0');
        else if (ch <= -100 && ch > -100 - NUM_NHKF)
            key = Cmd.spkeys[-ch - 100];
        else
            key = (char)ch;
        break;
    }

    return key;
}

#if 0
/* Unused: nothing calls this and it has no prototype. fatal_error(),
   nonfatal_error() and silent_nonfatal_error() cover these cases. */
void debuglog(const char* fmt, ...)
{
    char buf[256];

    if (fmt != 0)
    {
        va_list args;
        va_start(args, fmt);
        vsnprintf(buf, sizeof(buf), fmt, args);
        va_end(args);
    }
    else
    {
        Strcpy(buf, "(null)");
    }

    if(lib_callbacks.callback_issue_gui_command)
        lib_issue_gui_command(GUI_CMD_DEBUGLOG, DEBUGLOG_GENERAL, 0, buf);
    else if (lib_callbacks.callback_raw_print)
        lib_raw_print(buf);
}
#endif

