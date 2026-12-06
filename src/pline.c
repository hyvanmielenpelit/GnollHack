/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2024-08-11 */

/* GnollHack 4.0    pline.c    $NHDT-Date: 1549327495 2019/02/05 00:44:55 $  $NHDT-Branch: GnollHack-3.6.2-beta01 $:$NHDT-Revision: 1.73 $ */
/* Copyright (c) Stichting Mathematisch Centrum, Amsterdam, 1985. */
/*-Copyright (c) Robert Patrick Rankin, 2018. */
/* GnollHack may be freely redistributed.  See license for details. */

#define NEED_VARARGS /* Uses ... */ /* comment line for pre-compiled headers */
#include "hack.h"

#define BIGBUFSZ (5 * BUFSZ) /* big enough to format a 4*BUFSZ string (from
                              * config file parsing) with modest decoration;
                              * result will then be truncated to BUFSZ-1 */
#define VERYBIGBUFSZ (BIGBUFSZ + 11 * BUFSZ) /* Equals 4096, so it is the same size as GNH_FILEPATH_SIZ */


                              /* `prefix' must be a string literal, not a pointer */
#define YouPrefix(pointer, prefix, text) \
    Strcpy((pointer = You_buf(strlen(text) + sizeof prefix)), prefix)

#define YouMessage(pointer, prefix, text) \
    strcat((YouPrefix(pointer, prefix, text), pointer), text)


static int pline_attr = 0;
static int pline_color = NO_COLOR;
static unsigned pline_flags = 0;
static int pline_prefix_attr = 0;
static int pline_prefix_color = NO_COLOR;
static const char* pline_prefix_text = 0;
static int pline_separator_attr = 0;
static int pline_separator_color = NO_COLOR;
static const char* pline_separator_text = 0;
static const int* pline_multiattrs = 0;
static const int* pline_multicolors = 0;
static const char* pline_title = 0;
static int pline_dopopup = 0;

static char prevmsg[BUFSZ];

static void putmesg(const char *);
static void putmesg_ex2(const char*, const char*, const char*);
static char *You_buf(size_t);
#if defined(MSGHANDLER) && (defined(POSIX_TYPES) || defined(__GNUC__))
static void execplinehandler(const char *);
#endif

#if defined (DUMPLOG) || defined (DUMPHTML)
/* also used in end.c */
unsigned saved_pline_index = 0; /* slot in saved_plines[] to use next */
char *saved_plines[SAVED_PLINE_COUNT] = { (char *) 0 };
char* saved_pline_attrs[SAVED_PLINE_COUNT] = { (char*)0 };
char* saved_pline_colors[SAVED_PLINE_COUNT] = { (char*)0 };

/* keep the most recent SAVED_PLINE_COUNT messages */
void
dumplogmsg(const char *line, const char *attrs, const char *colors, int attr, int color)
{
    /*
     * TODO:
     *  This essentially duplicates message history, which is
     *  currently implemented in an interface-specific manner.
     *  The core should take responsibility for that and have
     *  this share it.
     */
    unsigned indx = saved_pline_index; /* next slot to use */
    char *oldest = saved_plines[indx]; /* current content of that slot */
    char* oldest_attrs = saved_pline_attrs[indx]; /* current attrs of that slot */
    char* oldest_colors = saved_pline_colors[indx]; /* current attrs of that slot */

    size_t len = strlen(line);
    if (oldest && strlen(oldest) >= len) {
        /* this buffer will gradually shrink until the 'else' is needed;
           there's no pressing need to track allocation size instead */
        Strcpy(oldest, line);
        if (attrs)
        {
            memcpy(oldest_attrs, attrs, len + 1);
            memcpy(oldest_colors, colors, len + 1);
        }
        else
        {
            memset(oldest_attrs, attr, len);
            memset(oldest_colors, color, len);
            oldest_attrs[len] = 0;
            oldest_colors[len] = 0;
        }
    } else {
        if (oldest)
        {
            free((genericptr_t)oldest);
            free((genericptr_t)oldest_attrs);
            free((genericptr_t)oldest_colors);
        }
        saved_plines[indx] = dupstr(line);
        if(attrs)
            saved_pline_attrs[indx] = cpystr(line, attrs);
        else
            saved_pline_attrs[indx] = setstr(line, (char)attr);
        if (colors)
            saved_pline_colors[indx] = cpystr(line, colors);
        else
            saved_pline_colors[indx] = setstr(line, (char)color);
    }
    saved_pline_index = (indx + 1) % SAVED_PLINE_COUNT;
}

/* called during save (unlike the interface-specific message history,
   this data isn't saved and restored); end-of-game releases saved_pline[]
   while writing its contents to the final dump log */
void
dumplogfreemessages(void)
{
    unsigned indx;

    for (indx = 0; indx < SAVED_PLINE_COUNT; ++indx)
    {
        if (saved_plines[indx])
            free((genericptr_t)saved_plines[indx]), saved_plines[indx] = 0;
        if (saved_pline_attrs[indx])
            free((genericptr_t)saved_pline_attrs[indx]), saved_pline_attrs[indx] = 0;
        if (saved_pline_colors[indx])
            free((genericptr_t)saved_pline_colors[indx]), saved_pline_colors[indx] = 0;
    }
    saved_pline_index = 0;
}
#endif

/* keeps windowprocs usage out of pline() */
static void
putmesg(const char *line)
{
    if (!line)
        return;

    int attr = ATR_NONE, color = NO_COLOR;

    if ((pline_flags & URGENT_MESSAGE) != 0
        && (windowprocs.wincap2 & WC2_URGENT_MESG) != 0)
        attr |= ATR_URGENT;
    if ((pline_flags & SUPPRESS_HISTORY) != 0
        && (windowprocs.wincap2 & WC2_SUPPRESS_HIST) != 0)
        attr |= ATR_NOHISTORY;
    if ((pline_flags & STAY_ON_LINE) != 0)
        attr |= ATR_STAY_ON_LINE;

    attr |= pline_attr;
    color = pline_color;

    putstr_ex(WIN_MESSAGE, line, attr, color, 0);
}

static void
putmesg_ex2(const char *line, const char *attrs, const char *colors)
{
    if (!line)
        return;

    int attr = ATR_NONE, color = NO_COLOR;

    if ((pline_flags & URGENT_MESSAGE) != 0
        && (windowprocs.wincap2 & WC2_URGENT_MESG) != 0)
        attr |= ATR_URGENT;
    if ((pline_flags & SUPPRESS_HISTORY) != 0
        && (windowprocs.wincap2 & WC2_SUPPRESS_HIST) != 0)
        attr |= ATR_NOHISTORY;
    if ((pline_flags & STAY_ON_LINE) != 0)
        attr |= ATR_STAY_ON_LINE;

    putstr_ex2(WIN_MESSAGE, line, attrs, colors, attr, color, 0);
}

/* Note that these declarations rely on knowledge of the internals
 * of the variable argument handling stuff in "tradstdc.h"
 */

static void vpline(const char *line, va_list the_args);

/*VARARGS1*/
void
pline(const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    vpline(line, the_args);
    va_end(the_args);
}

static int in_pline = 0;

static void
vpline(const char *line, va_list the_args)
{
    static char pbuf[VERYBIGBUFSZ], combined_line[VERYBIGBUFSZ]; /* will get chopped down to BUFSZ-1 if longer */
    char multi_line[BIGBUFSZ], attrs[BIGBUFSZ], colors[BIGBUFSZ];
    int ln;
    int msgtyp;
    boolean no_repeat;
    pbuf[0] = 0;
    multi_line[0] = 0;
    combined_line[0] = 0;
    attrs[0] = 0;
    colors[0] = 0;

    if (!line || !*line)
        return;
#ifdef HANGUPHANDLING
    if (program_state.done_hup)
        return;
#endif
    if (program_state.wizkit_wishing)
        return;

    const char* used_line = line;
    boolean domulti = FALSE;
    if (index(used_line, '%'))
    {
        if (pline_multiattrs && pline_multicolors)
        {
            domulti = TRUE;
            const char* echars = "cdieEfgGosuxXpn%";
            const char* sp = used_line;
            const char* p, * ep;
            char cbuf[BIGBUFSZ];
            char sbuf[BIGBUFSZ];
            int pos = 0;
            int idx = -1;
            do
            {
                p = index(sp, '%');
                if (!p)
                {
                    p = ep = eos((char*)sp);
                }
                else
                {
                    ep = p + 1;
                    idx++;
                }

                char typechar = '\0';
                char* cptr;
                while (*ep)
                {
                    cptr = index(echars, *ep);
                    if (!cptr)
                        ep++;
                    else
                    {
                        typechar = *cptr;
                        break;
                    }
                }
                int len1 = (int)(p - sp);
                int len2 = (int)(ep - p);
                if (len1 < 0)
                    len1 = 0;
                if (len2 < 0)
                    len2 = 0;

                if (len1 > 0)
                {
                    Strncpy(cbuf, sp, len1);
                    cbuf[len1] = 0;
                    Strcat(multi_line, cbuf);
                    memset(&attrs[pos], pline_attr, (size_t)len1);
                    memset(&colors[pos], pline_color, (size_t)len1);
                    pos += len1;
                }

                if (len2 > 0)
                {
                    Strncpy(sbuf, p, len2 + 1); /* +1 for including % */
                    sbuf[len2 + 1] = 0;
                    switch (typechar)
                    {
                    case 'c':
                        Sprintf(cbuf, sbuf, (char) va_arg(the_args, int)); /* int represents the char type promoted to int */
                        break;
                    case 'f':
                        Sprintf(cbuf, sbuf, va_arg(the_args, double));
                        break;
                    default:
                    case 'i':
                    case 'd':
                        if (ep > p && *(ep - 1) == 'h')
                            Sprintf(cbuf, sbuf, (short) va_arg(the_args, int)); /* int represents the short type promoted to int */
                        else if (ep > p && *(ep - 1) == 'l')
                        {
                            if (ep > p + 1 && *(ep - 2) == 'l')
                                Sprintf(cbuf, sbuf, va_arg(the_args, long long));
                            else
                                Sprintf(cbuf, sbuf, va_arg(the_args, long));
                        }
                        else
                            Sprintf(cbuf, sbuf, va_arg(the_args, int));
                        break;
                    case 's':
                        Sprintf(cbuf, sbuf, va_arg(the_args, const char*));
                        break;
                    case 'p':
                        Sprintf(cbuf, sbuf, va_arg(the_args, void*));
                        break;
                    case 'x':
                    case 'X':
                    case 'u':
                        if(ep > p && *(ep - 1) == 'h')
                            Sprintf(cbuf, sbuf, (unsigned short) va_arg(the_args, int)); /* int represents the unsigned short type promoted to int */
                        else if (ep > p && *(ep - 1) == 'l')
                        {
                            if (ep > p + 1 && *(ep - 2) == 'l')
                                Sprintf(cbuf, sbuf, va_arg(the_args, unsigned long long));
                            else
                                Sprintf(cbuf, sbuf, va_arg(the_args, unsigned long));
                        }
                        else
                            Sprintf(cbuf, sbuf, va_arg(the_args, unsigned int));
                        break;
                    case '%':
                        Strncpy(cbuf, sbuf, len2);
                        cbuf[len2] = 0;
                        break;
                    }
                    size_t clen = strlen(cbuf);
                    Strcat(multi_line, cbuf);
                    memset(&attrs[pos], idx >= 0 && pline_multiattrs[idx] != ATR_NONE ? pline_multiattrs[idx] : pline_attr, clen);
                    memset(&colors[pos], idx >= 0 && pline_multicolors[idx] != NO_COLOR ? pline_multicolors[idx] : pline_color, clen);
                    pos += clen;
                }

                sp = ep + 1;
            } while (p && *p);

            multi_line[pos] = 0;
            attrs[pos] = 0;
            colors[pos] = 0;
            used_line = multi_line;
        }
        else
        {
            Vsprintf(pbuf, used_line, the_args);
            used_line = pbuf;
        }
    }

    const char* original_line = used_line;
    Sprintf(combined_line, "%s%s%s", pline_prefix_text ? pline_prefix_text : "", pline_separator_text ? pline_separator_text : "", original_line);
    boolean truncated = FALSE;
    if ((ln = (int)strlen(combined_line)) > BIGBUFSZ - 1) 
    {
        //if (original_line != line)                          /* no '%' was present */
        Strncpy(pbuf, combined_line, BIGBUFSZ - 1); /* caveat: unterminated */
        /* truncate, preserving the final 3 characters:
           "___ extremely long text" -> "___ extremely l...ext"
           (this may be suboptimal if overflow is less than 3) */
        Strncpy(pbuf + BIGBUFSZ - 1 - 6, "...", 3);
        /* avoid strncpy; buffers could overlap if excess is small */
        pbuf[BIGBUFSZ - 1 - 3] = combined_line[ln - 3];
        pbuf[BIGBUFSZ - 1 - 2] = combined_line[ln - 2];
        pbuf[BIGBUFSZ - 1 - 1] = combined_line[ln - 1];
        pbuf[BIGBUFSZ - 1] = '\0';
        truncated = TRUE;
        used_line = pbuf;
    }
    else
        used_line = combined_line;

    /* use raw_print() if we're called too early (or perhaps too late
       during shutdown) or if we're being called recursively (probably
       via debugpline() in the interface code) */
    if (in_pline++ || !iflags.window_inited) {
        /* [we should probably be using raw_printf("\n%s", line) here] */
        raw_print(used_line);
        iflags.last_msg = PLNMSG_UNKNOWN;
        goto pline_done;
    }

    msgtyp = MSGTYP_NORMAL;
    no_repeat = (pline_flags & PLINE_NOREPEAT) ? TRUE : FALSE;
    if ((pline_flags & OVERRIDE_MSGTYPE) == 0) {
        msgtyp = msgtype_type(used_line, no_repeat);
        if ((pline_flags & URGENT_MESSAGE) == 0
            && (msgtyp == MSGTYP_NOSHOW
                || (msgtyp == MSGTYP_NOREP && !strcmp(used_line, prevmsg))))
            /* FIXME: we need a way to tell our caller that this message
             * was suppressed so that caller doesn't set iflags.last_msg
             * for something that hasn't been shown, otherwise a subsequent
             * message which uses alternate wording based on that would be
             * doing so out of context and probably end up seeming silly.
             * (Not an issue for no-repeat but matters for no-show.)
             */
            goto pline_done;
    }

    if (!saving && !restoring && !reseting && !check_pointing && !program_state.in_tricked && !program_state.in_impossible && iflags.window_inited && WIN_MAP != WIN_ERR)
    {
        debugprint_pos();
        if (vision_full_recalc)
            vision_recalc(0);
    }
    if (u.ux && !program_state.in_bones && !program_state.in_tricked && !saving && !restoring && !reseting && !check_pointing && iflags.window_inited && WIN_MAP != WIN_ERR)
        flush_screen(!flags.show_cursor_on_u); // show_cursor_on_u actually indicates that there is a getpos going on, in which case the cursor should not be returned to the player

    boolean usemulti = pline_prefix_text || pline_separator_text || domulti;
    if (usemulti)
    {
        size_t line_len = strlen(original_line);
        size_t prefix_len = pline_prefix_text ? strlen(pline_prefix_text) : 0;
        size_t separator_len = pline_separator_text ? strlen(pline_separator_text) : 0;
        if (truncated)
        {
            size_t used_len = strlen(used_line);
            int truncatedlen = (int)used_len - (int)prefix_len - (int)separator_len;
            line_len = truncatedlen >= 0 ? (size_t)truncatedlen : 0UL;
        }
        
        if (domulti && (prefix_len > 0 || separator_len > 0))
        {
            int offset = (int)prefix_len + (int)separator_len;
            int j;
            for (j = (int)line_len; j >= 0; j--) //also copy ending zero
            {
                attrs[j + offset] = attrs[j];
                colors[j + offset] = colors[j];
            }
            for (j = 0; j < offset; j++)
            {
                attrs[j] = 0;
                colors[j] = 0;
            }
        }

        char* attr_p = attrs;
        char* color_p = colors;
        if (prefix_len > 0)
        {
            memset(attr_p, pline_prefix_attr, prefix_len);
            attr_p += prefix_len;
            memset(color_p, pline_prefix_color, prefix_len);
            color_p += prefix_len;
        }
        if (separator_len > 0)
        {
            memset(attr_p, pline_separator_attr, separator_len);
            attr_p += separator_len;
            memset(color_p, pline_separator_color, separator_len);
            color_p += separator_len;
        }
        if (!domulti)
        {
            memset(attr_p, pline_attr, line_len);
            attr_p += line_len;
            *attr_p = 0;
            memset(color_p, pline_color, line_len);
            color_p += line_len;
            *color_p = 0;
        }
        putmesg_ex2(combined_line, attrs, colors);
    }
    else
        putmesg(used_line);

#if defined (DUMPLOG) || defined (DUMPHTML)
    /* We hook here early to have options-agnostic output.
     * Unfortunately, that means Norep() isn't honored (general issue) and
     * that short lines aren't combined into one longer one (tty behavior).
     */
    if ((pline_flags & SUPPRESS_HISTORY) == 0)
        dumplogmsg(used_line, usemulti ? attrs : 0, usemulti ? colors : 0, pline_attr, pline_color);
#endif

#if defined(MSGHANDLER) && (defined(POSIX_TYPES) || defined(__GNUC__))
    execplinehandler(used_line);
#endif

    /* this gets cleared after every pline message */
    iflags.last_msg = PLNMSG_UNKNOWN;
    Strncpy(prevmsg, used_line, BUFSZ), prevmsg[BUFSZ - 1] = '\0';
    if (msgtyp == MSGTYP_STOP && iflags.window_inited)
        display_nhwindow(WIN_MESSAGE, TRUE); /* --more-- */

    if (pline_dopopup && display_popup_text)
        display_popup_text(used_line, pline_title, POPUP_TEXT_GENERAL, pline_attr, pline_color, NO_GLYPH, 0);

 pline_done:
    --in_pline;
    return;

#if !(defined(USE_STDARG) || defined(USE_VARARGS))
    /* provide closing brace for the nested block
       which immediately follows USE_OLDARGS's (...) */
    va_end(the_args);
#endif
}


void
pline1_multi_ex(const char *line, const char *attrs, const char *colors, int attr, int color)
{

    if (!line || !*line)
        return;
#ifdef HANGUPHANDLING
    if (program_state.done_hup)
        return;
#endif
    if (program_state.wizkit_wishing)
        return;

    if (!saving && !restoring && !reseting && !check_pointing && !program_state.in_tricked && !program_state.in_impossible && iflags.window_inited && WIN_MAP != WIN_ERR)
    {
        debugprint_pos();
        if (vision_full_recalc)
            vision_recalc(0);
    }

    if (u.ux && !program_state.in_bones && !program_state.in_tricked && !saving && !restoring && !reseting && !check_pointing && iflags.window_inited && WIN_MAP != WIN_ERR)
        flush_screen(!flags.show_cursor_on_u);

    putstr_ex2(WIN_MESSAGE, line, attrs, colors, attr, color, 0);

#if defined (DUMPLOG) || defined (DUMPHTML)
    dumplogmsg(line, attrs, colors, attr, color);
#endif
}


/* pline() variant which can override MSGTYPE handling or suppress
   message history (tty interface uses pline() to issue prompts and
   they shouldn't be blockable via MSGTYPE=hide) */
/*VARARGS2*/
void custompline
(unsigned pflags, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_flags = pflags;
    vpline(line, the_args);
    pline_flags = 0;
    va_end(the_args);
    return;
}

void custompline_ex
(int attr, int color, unsigned pflags, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_flags = pflags;
    vpline(line, the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    pline_flags = 0;
    va_end(the_args);
    return;
}

void custompline_ex_prefix
(int prefix_attr, int prefix_color, const char *prefix_line, int separator_attr, int separator_color, const char *separator_line, int attr, int color, unsigned pflags, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_prefix_attr = prefix_attr;
    pline_prefix_color = prefix_color;
    pline_prefix_text = prefix_line;
    pline_separator_attr = separator_attr;
    pline_separator_color = separator_color;
    pline_separator_text = separator_line;
    pline_attr = attr;
    pline_color = color;
    pline_flags = pflags;
    vpline(line, the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    pline_flags = 0;
    pline_prefix_attr = ATR_NONE;
    pline_prefix_color = NO_COLOR;
    pline_prefix_text = 0;
    pline_separator_attr = ATR_NONE;
    pline_separator_color = NO_COLOR;
    pline_separator_text = 0;
    va_end(the_args);
    return;
}


void pline_ex
(int attr, int color, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(line, the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
    return;
}

void pline_multi_ex
(int attr, int color, const int *multiattrs, const int *multicolors, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    pline_attr = attr;
    pline_color = color;
    vpline(line, the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
    return;
}

void pline_multi_ex_popup
(int attr, int color, const int *multiattrs, const int *multicolors, const char *title, int dopopup, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    pline_attr = attr;
    pline_color = color;
    pline_dopopup = dopopup;
    pline_title = title;
    vpline(line, the_args);
    pline_dopopup = 0;
    pline_title = 0;
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
    return;
}

void pline_multi_ex_flags
(int attr, int color, const int *multiattrs, const int *multicolors, unsigned pflags, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    pline_attr = attr;
    pline_color = color;
    pline_flags = pflags;
    vpline(line, the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    pline_flags = 0;
    va_end(the_args);
    return;
}

/*VARARGS1*/
void You_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(YouMessage(tmp, "You ", line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

void You_multi_ex
(int attr, int color, const int *multiattrs, const int *multicolors, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    vpline(YouMessage(tmp, "You ", line), the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void Your_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(YouMessage(tmp, "Your ", line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void Your_multi_ex
(int attr, int color, const int *multiattrs, const int *multicolors, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    vpline(YouMessage(tmp, "Your ", line), the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void You_feel_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    if (Unaware)
        YouPrefix(tmp, "You dream that you feel ", line);
    else
        YouPrefix(tmp, "You feel ", line);
    vpline(strcat(tmp, line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void You_cant_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(YouMessage(tmp, "You can't ", line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void pline_The_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(YouMessage(tmp, "The ", line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void pline_The_multi_ex
(int attr, int color, const int *multiattrs, const int *multicolors, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    vpline(YouMessage(tmp, "The ", line), the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}


/*VARARGS1*/
void There_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    vpline(YouMessage(tmp, "There ", line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

void There_multi_ex
(int attr, int color, const int *multiattrs, const int *multicolors, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_multiattrs = multiattrs;
    pline_multicolors = multicolors;
    vpline(YouMessage(tmp, "There ", line), the_args);
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void You_hear_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    if (Deaf || !flags.acoustics)
        return;
    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    if (Underwater)
        YouPrefix(tmp, "You barely hear ", line);
    else if (Unaware)
        YouPrefix(tmp, "You dream that you hear ", line);
    else
        YouPrefix(tmp, "You hear ", line);
    vpline(strcat(tmp, line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void You_see_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    if (Unaware)
        YouPrefix(tmp, "You dream that you see ", line);
    else if (Blind) /* caller should have caught this... */
        YouPrefix(tmp, "You sense ", line);
    else
        YouPrefix(tmp, "You see ", line);
    vpline(strcat(tmp, line), the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}

/*VARARGS1*/
void verbalize_ex
(int attr, int color, const char *line, ...)
{
    char* tmp;

    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    tmp = You_buf(strlen(line) + sizeof "\"\"");
    Strcpy(tmp, "\"");
    Strcat(tmp, line);
    Strcat(tmp, "\"");
    vpline(tmp, the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    va_end(the_args);
}



/*VARARGS1*/
void Norep
(const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_flags = PLINE_NOREPEAT;
    vpline(line, the_args);
    pline_flags = 0;
    va_end(the_args);
    return;
}

void Norep_ex
(int attr, int color, const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    pline_attr = attr;
    pline_color = color;
    pline_flags = PLINE_NOREPEAT;
    vpline(line, the_args);
    pline_attr = ATR_NONE;
    pline_color = NO_COLOR;
    pline_flags = 0;
    va_end(the_args);
    return;
}

/* work buffer for You(), &c and verbalize_ex(ATR_NONE, CLR_MSG_TALK_NORMAL, ) */
static char *you_buf = 0;
static size_t you_buf_siz = 0;

static char *
You_buf(size_t siz)
{
    if (siz > you_buf_siz) {
        if (you_buf)
            free((genericptr_t) you_buf);
        you_buf_siz = siz + 10;
        you_buf = (char *) alloc(you_buf_siz);
    }
    return you_buf;
}

void
free_youbuf(void)
{
    if (you_buf)
        free((genericptr_t) you_buf), you_buf = (char *) 0;
    you_buf_siz = 0;
}



/*VARARGS1*/
void You
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    vpline(YouMessage(tmp, "You ", line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void Your
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    vpline(YouMessage(tmp, "Your ", line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void You_feel
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    if (Unaware)
        YouPrefix(tmp, "You dream that you feel ", line);
    else
        YouPrefix(tmp, "You feel ", line);
    vpline(strcat(tmp, line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void You_cant
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    vpline(YouMessage(tmp, "You can't ", line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void pline_The
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    vpline(YouMessage(tmp, "The ", line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void There
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    vpline(YouMessage(tmp, "There ", line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void You_hear
(const char *line, ...)
{
    char *tmp;

    if (Deaf || !flags.acoustics)
        return;
    va_list the_args;
    va_start(the_args, line);
    if (Underwater)
        YouPrefix(tmp, "You barely hear ", line);
    else if (Unaware)
        YouPrefix(tmp, "You dream that you hear ", line);
    else
        YouPrefix(tmp, "You hear ", line);
    vpline(strcat(tmp, line), the_args);
    va_end(the_args);
}

/*VARARGS1*/
void You_see
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    if (Unaware)
        YouPrefix(tmp, "You dream that you see ", line);
    else if (Blind) /* caller should have caught this... */
        YouPrefix(tmp, "You sense ", line);
    else
        YouPrefix(tmp, "You see ", line);
    vpline(strcat(tmp, line), the_args);
    va_end(the_args);
}

/* Print a message inside double-quotes.
 * The caller is responsible for checking deafness.
 * Gods can speak directly to you in spite of deafness.
 */
/*VARARGS1*/
void verbalize
(const char *line, ...)
{
    char *tmp;

    va_list the_args;
    va_start(the_args, line);
    tmp = You_buf(strlen(line) + sizeof "\"\"");
    Strcpy(tmp, "\"");
    Strcat(tmp, line);
    Strcat(tmp, "\"");
    vpline(tmp, the_args);
    va_end(the_args);
}

/*VARARGS1*/
/* Note that these declarations rely on knowledge of the internals
 * of the variable argument handling stuff in "tradstdc.h"
 */

static void vraw_printf(const char *line, va_list the_args);

void raw_printf
(const char *line, ...)
{
    va_list the_args;
    va_start(the_args, line);
    vraw_printf(line, the_args);
    va_end(the_args);
}

static void
vraw_printf(const char *line, va_list the_args)
{
    char pbuf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */

    if (index(line, '%')) {
        Vsprintf(pbuf, line, the_args);
        line = pbuf;
    }
    if ((int) strlen(line) > BUFSZ - 1) {
        if (line != pbuf)
            line = strncpy(pbuf, line, BUFSZ - 1);
        /* unlike pline, we don't futz around to keep last few chars */
        pbuf[BUFSZ - 1] = '\0'; /* terminate strncpy or truncate vsprintf */
    }
    raw_print(line);
#if defined(MSGHANDLER) && (defined(POSIX_TYPES) || defined(__GNUC__))
    execplinehandler(line);
#endif
}

/*VARARGS1*/
void impossible
(const char *s, ...)
{
    char pbuf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */

    va_list the_args;
    va_start(the_args, s);
    if (program_state.in_impossible)
    {
        Vsnprintf(pbuf, BUFSZ, s, the_args);
        pbuf[BUFSZ - 1] = '\0';
        panic("impossible called impossible: %s", pbuf);
        return;
    }

    program_state.in_impossible = 1;
    Vsnprintf(pbuf, BUFSZ, s, the_args);
    pbuf[BUFSZ - 1] = '\0'; /* sanity */
    paniclog("impossible", pbuf);
    if (iflags.debug_fuzzer)
    {
        panic("%s", pbuf);
        return;
    }
    if (issue_gui_command)
    {
        char* dbufs = allocate_buffer_with_debug_buffers(pbuf);
        if (dbufs)
        {
            issue_debuglog_impossible(0, dbufs);
            //issue_gui_command(GUI_CMD_POST_DIAGNOSTIC_DATA, DIAGNOSTIC_DATA_IMPOSSIBLE, 0, dbufs);
            free(dbufs);
        }
    }

    pline_ex(ATR_NONE, CLR_MSG_ERROR, "impossible: %s", pbuf);

    /* reuse pbuf[] */
    Strcpy(pbuf, "Program in disorder!");
    if (program_state.something_worth_saving)
        Strcat(pbuf, "  (Saving and reloading may fix this problem.)");
    pline_ex(ATR_NONE, CLR_MSG_ERROR, "%s", pbuf);

    program_state.in_impossible = 0;
    va_end(the_args);
}

/*VARARGS1*/
void silent_impossible
(const char *s, ...)
{
    if (iflags.debug_fuzzer || program_state.in_impossible)
        return;

    va_list the_args;
    va_start(the_args, s);
    char pbuf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */
    Vsnprintf(pbuf, BUFSZ, s, the_args);
    pbuf[BUFSZ - 1] = '\0'; /* sanity */

#ifndef DEBUG
    if (wizard)
#endif
        paniclog("impossible (silent)", pbuf);

    /* Report to GUI */
    if (issue_gui_command)
    {
        char* dbufs = allocate_buffer_with_debug_buffers(pbuf);
        if (dbufs)
        {
            issue_debuglog_impossible(1, dbufs);
            free(dbufs);
        }
    }

    /* Print into internal debuglog after reporting it above */
    debugprint("%s", pbuf);

#ifndef DEBUG
    if (wizard)
#endif
        pline_ex(ATR_NONE, CLR_MSG_ERROR, "impossible (silent): %s", pbuf);

    va_end(the_args);
}


#ifdef GNH_MOBILE
static boolean in_nonfatal_error = FALSE;

/* Reports a serious but survivable condition: a Sentry event carrying the
   debug buffers and game state, plus a modal notice to the player. Unlike
   panic(), it returns; the caller decides how to continue. */
/*VARARGS1*/
void nonfatal_error
(const char *s, ...)
{
    char pbuf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */
    char bbuf[BUFSZ * 2];

    va_list the_args;
    va_start(the_args, s);
    Vsnprintf(pbuf, BUFSZ, s, the_args);
    pbuf[BUFSZ - 1] = '\0'; /* sanity */
    va_end(the_args);

    Sprintf(bbuf, "Nonfatal error: %s", pbuf);
    issue_breadcrumb(bbuf);

    if (in_nonfatal_error)
    {
        debugprint("%s", pbuf);
        return;
    }
    in_nonfatal_error = TRUE;

    paniclog("error", pbuf);

    /* Report to GUI */
    if (issue_gui_command)
    {
        char* dbufs = allocate_buffer_with_debug_buffers(pbuf);
        if (dbufs)
        {
            issue_debuglog_error(DEBUGLOG_ERROR_NONFATAL, dbufs);
            free(dbufs);
        }
    }

    if (open_special_view && iflags.window_inited && !iflags.debug_fuzzer)
    {
        struct special_view_info info = { 0 };
        info.viewtype = SPECIAL_VIEW_MESSAGE;
        info.title = "Error";
        info.text = pbuf;
        (void) open_special_view(info);
    }

    in_nonfatal_error = FALSE;
}

/* nonfatal_error() without the notice to the player, for conditions there is
   nothing for them to act on. */
/*VARARGS1*/
void silent_nonfatal_error
(const char *s, ...)
{
    char pbuf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */
    char bbuf[BUFSZ * 2];

    va_list the_args;
    va_start(the_args, s);
    Vsnprintf(pbuf, BUFSZ, s, the_args);
    pbuf[BUFSZ - 1] = '\0'; /* sanity */
    va_end(the_args);

    Sprintf(bbuf, "Silent error: %s", pbuf);
    issue_breadcrumb(bbuf);

    if (in_nonfatal_error)
    {
        debugprint("%s", pbuf);
        return;
    }
    in_nonfatal_error = TRUE;

    paniclog("error (silent)", pbuf);

    /* Report to GUI */
    if (issue_gui_command)
    {
        char* dbufs = allocate_buffer_with_debug_buffers(pbuf);
        if (dbufs)
        {
            issue_debuglog_error(DEBUGLOG_ERROR_SILENT, dbufs);
            free(dbufs);
        }
    }

    /* Print into internal debuglog after reporting it above */
    debugprint("%s", pbuf);

    in_nonfatal_error = FALSE;
}
#endif /* GNH_MOBILE */


const char* basefilename(const char *filepath)
{
    if (!filepath)
        return 0;
    size_t length = strlen(filepath);
    if (length == 0)
        return filepath;
    const char* p = filepath + length;
    do
    {
        p--;
        if (*p == '\\' || *p == '/')
            return p + 1;
    } while (p > filepath);
    return filepath;
}

/*VARARGS1*/
void debugprint
(const char *s, ...)
{
    char tmpbuf[DEBUGBUFSIZ];
    int debug_buf_idx;

    va_list the_args;
    va_start(the_args, s);
    Vsnprintf(tmpbuf, DEBUGBUFSIZ, s, the_args);
    tmpbuf[DEBUGBUFSIZ - 1] = '\0'; /* sanity */
    va_end(the_args);

    if (debug_buf_count > 0 
        && (debug_buf_idx = (debug_buf_start + debug_buf_count - 1) % NUM_DEBUGBUFS) >= 0 
        && !strcmp(tmpbuf, debug_buf_array[debug_buf_idx]))
    {
        if (debug_buf_repeats[debug_buf_idx] < 32000)
            debug_buf_repeats[debug_buf_idx]++;
        return;
    }

    if (debug_buf_count < NUM_DEBUGBUFS)
    {
        debug_buf_count++;
    }
    else
    {
        debug_buf_start = (debug_buf_start + 1) % NUM_DEBUGBUFS;
    }
    debug_buf_idx = (debug_buf_start + debug_buf_count - 1) % NUM_DEBUGBUFS;
    debug_buf_repeats[debug_buf_idx] = 0;
    char* pbuf = debug_buf_array[debug_buf_idx];
    Strcpy(pbuf, tmpbuf);
}

char*
allocate_buffer_with_debug_buffers(const char *message)
{
    char* long_buffer = (char*)alloc((message ? strlen(message) + 3 : 0) + (DEBUGBUFSIZ + 5 + 9) * NUM_DEBUGBUFS + 1 + BUFSZ * 3 + PL_NSIZ + MAX_DGN_NAME_LENGTH + MAX_LVL_NAME_LENGTH);
    if (!long_buffer)
        return 0;

    char* p = long_buffer;
    *p = 0;

    int chars_written;
    chars_written = sprintf(p, "%s|", message ? message : "");
    if (chars_written >= 0)
        p += chars_written;

    int i, j = 0;
    for (i = debug_buf_count - 1; i >= 0; i--)
    {
        int idx = (debug_buf_start + i) % NUM_DEBUGBUFS;
        if (!*debug_buf_array[idx])
            continue;
        else
        {
            j++;
            if (debug_buf_repeats[idx] > 0)
                chars_written = sprintf(p, "%s%d:%s (x%d)", j == 1 ? "" : "; ", j, debug_buf_array[idx], debug_buf_repeats[idx] + 1);
            else
                chars_written = sprintf(p, "%s%d:%s", j == 1 ? "" : "; ", j, debug_buf_array[idx]);
            if (chars_written >= 0)
                p += chars_written;
            else
                break;
        }
    }

    char curbuf[BUFSZ * 3 + PL_NSIZ + MAX_DGN_NAME_LENGTH + MAX_LVL_NAME_LENGTH];
    if (!youmonst.data || !*plname || !context.game_started)
    {
        Sprintf(curbuf, "|gamestart:%d, gameover:%d, mklev:%d, bones:%d, restoring:%d, saving:%d, reseting:%d, chkpt:%d, panic:%d, impossible:%d, dumplog:%d, exit:%d, freedata:%d",
            context.game_started, program_state.gameover, in_mklev, program_state.in_bones,
            restoring, saving, reseting, check_pointing, program_state.panicking, program_state.in_impossible, iflags.in_dumplog, program_state.exiting, program_state.freeing_dynamic_data);
        Strcat(long_buffer, curbuf);
    }
    else
    {
        s_level* slev = Is_special(&u.uz);
        Sprintf(curbuf, "|plname:%s, ux:%d, uy:%d, dnum,level:%d,%d (%s, %s), typ:%d, moves:%lld, role:%d, race:%d, wiz:%d, explore:%d, nonscoring:%d, modern:%d, casual:%d, tourn:%d, diff:%d, recoveries:%llu, gamestart:%d, gameover:%d, mklev:%d, bones:%d, hallu:%d, blind:%d, conflict:%d, poly:%d, umonnum:%d, shops:%d, restoring:%d, saving:%d, reseting:%d, chkpt:%d, panic:%d, impossible:%d, dumplog:%d, exit:%d, freedata:%d, steed:%d",
            plname, u.ux, u.uy, u.uz.dnum, u.uz.dlevel, dungeons[u.uz.dnum].dname, slev ? slev->name : "normal", isok(u.ux, u.uy) ? (int)level.locations[u.ux][u.uy].typ : -1, (long long)moves, urole.rolenum, urace.racenum,
            wizard, discover, flags.non_scoring, ModernMode, CasualMode, TournamentMode, (int)context.game_difficulty, (unsigned long long)n_game_recoveries,
            context.game_started, program_state.gameover, in_mklev, program_state.in_bones,
            Hallucination, Blind, Conflict, Upolyd, u.umonnum, *u.ushops, restoring, saving, reseting, check_pointing, program_state.panicking, program_state.in_impossible, iflags.in_dumplog, program_state.exiting, program_state.freeing_dynamic_data,
            u.usteed ? (int)u.usteed->mnum : NON_PM);
        Strcat(long_buffer, curbuf);
    }

    return long_buffer;
}

#define CRASH_CONTEXT_MOVE_INTERVAL 50

static int64_t crash_context_moves = -1; /* moves at the last post; -1 = none in this game */
static boolean in_post_crash_context = FALSE;

/*
 * Push a fresh debug-buffer and game-state snapshot to the crash reporter's
 * scope, so that a hard native crash -- which never runs any managed code --
 * still carries them. Ordinary impossible() and panic() events attach their own,
 * fresher, copy to the event itself, and that copy takes precedence.
 *
 * Call this only from points where the game is about to block for user input.
 * The work is free there, because the player is reading the screen while it
 * happens. Callers must be on the game thread: this reads debug_buf_array, u,
 * moves and program_state.
 */
void
post_crash_context(void)
{
    char* dbufs;

    if (in_post_crash_context)
        return;
    if (program_state.panicking || program_state.in_impossible)
        return; /* those paths post their own, fresher, event */
    if (!windowprocs.win_issue_gui_command)
        return;

    in_post_crash_context = TRUE;
    dbufs = allocate_buffer_with_debug_buffers("");
    if (dbufs)
    {
        issue_debuglog_crash_context(dbufs);
        crash_context_moves = moves;
        free(dbufs);
    }
    in_post_crash_context = FALSE;
}

/*
 * Main command prompt only: refreshes the crash-context snapshot once
 * CRASH_CONTEXT_MOVE_INTERVAL moves have passed since the last post.
 */
void
maybe_post_crash_context(void)
{
    if (crash_context_moves >= 0 && moves >= crash_context_moves
        && moves - crash_context_moves < CRASH_CONTEXT_MOVE_INTERVAL)
        return;

    post_crash_context();
}


#if defined(MSGHANDLER) && (defined(POSIX_TYPES) || defined(__GNUC__))
static boolean use_pline_handler = TRUE;

static void
execplinehandler(const char *line)
{
    int f;
    const char *args[3];
    char *env;

    if (!use_pline_handler)
        return;

    if (!(env = nh_getenv("NETHACK_MSGHANDLER"))) {
        use_pline_handler = FALSE;
        return;
    }

    f = fork();
    if (f == 0) { /* child */
        args[0] = env;
        args[1] = line;
        args[2] = NULL;
        (void) setgid(getgid());
        (void) setuid(getuid());
        (void) execv(args[0], (char *const *) args);
        perror((char *) 0);
        (void) fprintf(stderr, "Exec to message handler %s failed.\n", env);
        nh_terminate(EXIT_FAILURE);
    } else if (f > 0) {
        int status;

        waitpid(f, &status, 0);
    } else if (f == -1) {
        perror((char *) 0);
        use_pline_handler = FALSE;
        pline("%s", "Fork to message handler failed.");
    }
}
#endif /* MSGHANDLER && (POSIX_TYPES || __GNUC__) */

/*
 * varargs handling for files.c
 */
static void vconfig_error_add(const char *str, va_list the_args);

/*VARARGS1*/
void
config_error_add
(const char *str, ...)
{
    va_list the_args;
    va_start(the_args, str);
    vconfig_error_add(str, the_args);
    va_end(the_args);
}

static void
vconfig_error_add(const char *str, va_list the_args)
{
    char buf[BIGBUFSZ]; /* will be chopped down to BUFSZ-1 if longer */
    Vsprintf(buf, str, the_args);
    buf[BUFSZ - 1] = '\0';
    config_erradd(buf);
}

void
reset_pline(void)
{
    pline_attr = 0;
    pline_color = NO_COLOR;
    pline_flags = 0;
    pline_prefix_attr = 0;
    pline_prefix_color = NO_COLOR;
    pline_prefix_text = 0;
    pline_separator_attr = 0;
    pline_separator_color = NO_COLOR;
    pline_separator_text = 0;
    pline_multiattrs = 0;
    pline_multicolors = 0;
    pline_title = 0;
    pline_dopopup = 0;

    prevmsg[0] = 0;
    crash_context_moves = -1;
    in_post_crash_context = FALSE;
    in_pline = 0;

#if defined(MSGHANDLER) && (defined(POSIX_TYPES) || defined(__GNUC__))
    use_pline_handler = TRUE;
#endif
#ifdef GNH_MOBILE
    in_nonfatal_error = FALSE;
#endif
}

int*
get_colorless_multicolor_buffer(void)
{
    int i;
    int buflen = SIZE(multicolor_buffer);
    for (i = 0; i < buflen; i++)
        multicolor_buffer[i] = NO_COLOR;

    return multicolor_buffer;
}

void
concatenate_colored_text(const char *prefix, const char *suffix, int attr, int color, char *text_buf, char *attrs_buf, char *colors_buf)
{
    if (!prefix || !suffix || !text_buf || !attrs_buf || !colors_buf)
        return;

    char saved_text[OBUFSZ];
    char saved_attrs[OBUFSZ];
    char saved_colors[OBUFSZ];

    size_t len = strlen(text_buf);
    memcpy(saved_text, text_buf, len);
    memcpy(saved_attrs, attrs_buf, len);
    memcpy(saved_colors, colors_buf, len);
    saved_text[len] = 0;
    saved_attrs[len] = 0;
    saved_colors[len] = 0;

    size_t prefix_len = strlen(prefix);
    size_t suffix_len = strlen(suffix);

    text_buf[0] = 0;
    Strcat(text_buf, prefix);
    Strcat(text_buf, saved_text);
    Strcat(text_buf, suffix);

    memset(attrs_buf, attr, prefix_len);
    memcpy(attrs_buf + prefix_len, saved_attrs, len);
    memset(attrs_buf + prefix_len + len, attr, suffix_len);

    memset(colors_buf, color, prefix_len);
    memcpy(colors_buf + prefix_len, saved_colors, len);
    memset(colors_buf + prefix_len + len, color, suffix_len);

    size_t total_len = prefix_len + len + suffix_len;
    text_buf[total_len] = 0;
    attrs_buf[total_len] = 0;
    colors_buf[total_len] = 0;
}

/*pline.c*/
