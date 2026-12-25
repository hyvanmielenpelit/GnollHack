/* GnollHack File Change Notice: This file has been changed from the original. Date of last change: 2022-06-05 */

/* GnollHack 4.0  posixregex.c	$NHDT-Date: 1434446947 2015/06/16 09:29:07 $  $NHDT-Branch: master $:$NHDT-Revision: 1.5 $ */
/* Copyright (c) Sean Hunt  2015.                                 */
/* GnollHack may be freely redistributed.  See license for details. */

#include "hack.h"

#include <regex.h>

/* The nhregex interface is implemented by several source files. The
 * file to be used can be linked in by the build.
 *
 * The regex standard implemented should be POSIX extended regular
 * expressions, see:
 *   http://pubs.opengroup.org/onlinepubs/009696899/basedefs/xbd_chap09.html
 * If an implementation uses an alternate expression format, this should
 * be clearly noted; this will result in incompatibility of config files
 * when NetHack is compiled with that implementation.
 *
 * struct nhregex
 * The nhregex structure is an opaque structure type containing the
 * information about a compiled regular expression.
 *
 * struct nhregex *regex_init(void)
 * Used to create a new instance of the nhregex structure. It is
 * uninitialized and can only safely be passed to regex_compile.
 *
 * boolean regex_compile(const char *s, struct nhregex *re)
 * Used to compile s into a regex and store it in re. Returns TRUE if
 * successful and FALSE otherwise. re is invalidated regardless of
 * success.
 *
 * const char *regex_error_desc(struct nhregex *re)
 * Used to retrieve an error description from an error created involving
 * re. Returns NULL if no description can be retrieved. The returned
 * string may be a static buffer and so is only valid until the next
 * call to regex_error_desc.
 *
 * boolean regex_match(const char *s, struct nhregex *re)
 * Used to determine if s (or any substring) matches the regex compiled
 * into re. Only valid if the most recent call to regex_compile on re
 * succeeded.
 *
 * void regex_free(struct nhregex *re)
 * Deallocate a regex object.
 */

const char regex_id[] = "posixregex";

/* the longest that a pattern may be when its repetitions are written out: "(ab){3}" is 6 characters */
#define MAX_REGEX_LENGTH 5000L
#define MAX_REGEX_DEPTH 100
/* what a part that can match nothing counts for right after another one, as in "\\b\\b" or "a?b?" */
#define EMPTY_AFTER_EMPTY_LENGTH 200L

#ifdef REG_ESIZE
#define REGEX_TOO_BIG REG_ESIZE
#else
#define REGEX_TOO_BIG REG_ESPACE
#endif

struct nhregex {
    regex_t re;
    int err;
};

/*
 * Parameters:
 *   sp: the start of the pattern or group; on return, its end
 *   length_ptr: its length with the repetitions written out
 *   empty_ptr: whether it can match nothing at all, like "a*"
 */
/* regcomp() can use up gigabytes of memory for a short pattern; returns an error code for such a pattern, or 0 */
static int
check_regex(const char **sp, int depth, long *length_ptr, boolean *empty_ptr)
{
    const char *s = *sp;
    long length = 0L, part, most, n;
    boolean empty = TRUE, any_empty = FALSE, after_empty = FALSE, part_empty, can_skip;
    int err;

    if (depth > MAX_REGEX_DEPTH)
        return REGEX_TOO_BIG;

    while (*s && !(*s == ')' && depth > 0))
    {
        /* one character, set or group */
        part = 1L;
        part_empty = FALSE;
        if (*s == '|')
        {
            any_empty |= empty;
            empty = TRUE;
            after_empty = FALSE;
            length++;
            s++;
            continue;
        }
        else if (*s == '(')
        {
            s++;
            if ((err = check_regex(&s, depth + 1, &part, &part_empty)) != 0)
                return err;
            part++;
            if (*s)
                s++;
        }
        else if (*s == '[')
        {
            s++;
            if (*s == '^')
                s++;
            if (*s == ']')
                s++;
            while (*s && *s != ']')
            {
                /* a class in the set, such as "[:alpha:]" */
                if (*s == '[' && (s[1] == ':' || s[1] == '.' || s[1] == '='))
                {
                    char c = s[1];

                    for (s += 2; *s && !(*s == c && s[1] == ']'); s++)
                        continue;
                    if (*s)
                        s++;
                }
                if (*s)
                    s++;
            }
            if (*s)
                s++;
        }
        else
        {
            if (*s == '^' || *s == '$')
                part_empty = TRUE;
            else if (*s == '\\' && s[1])
            {
                s++;
                /* the start or end of a word or line, or a reference to a group */
                part_empty = index("bB<>`'123456789", *s) != 0;
            }
            s++;
        }

        /* its repetitions */
        while (*s == '*' || *s == '+' || *s == '?' || (*s == '{' && (digit(s[1]) || s[1] == ',')))
        {
            most = 1L;
            can_skip = (*s == '*' || *s == '?');
            if (*s == '{')
            {
                s++;
                for (n = 0L; digit(*s); s++)
                    n = min(n * 10L + (long) (*s - '0'), MAX_REGEX_LENGTH);
                can_skip = (n == 0L);
                most = n;
                if (*s == ',')
                {
                    s++;
                    /* "{2,}" is written out as "aaa*" */
                    if (!digit(*s))
                        most = n + 1L;
                    else
                        for (most = 0L; digit(*s); s++)
                            most = min(most * 10L + (long) (*s - '0'), MAX_REGEX_LENGTH);
                }
                while (*s && *s != '}')
                    s++;
                /* there are very many ways to match nothing many times */
                if (part_empty && most > 1L)
                    return REG_BADRPT;
            }
            else if (*s != '?')
            {
                if (part_empty)
                    return REG_BADRPT;
                /* "a+" is written out as "aa*" */
                if (*s == '+')
                    most = 2L;
            }
            if (*s)
                s++;
            part = part * max(most, 1L) + 1L;
            if (part > MAX_REGEX_LENGTH)
                return REGEX_TOO_BIG;
            part_empty |= can_skip;
        }

        if (part_empty && after_empty)
            part += EMPTY_AFTER_EMPTY_LENGTH;
        after_empty = part_empty;
        empty &= part_empty;
        length += part;
        if (length > MAX_REGEX_LENGTH)
            return REGEX_TOO_BIG;
    }

    *sp = s;
    *length_ptr = length;
    *empty_ptr = empty || any_empty;
    return 0;
}

struct nhregex *
regex_init(void)
{
    return (struct nhregex *) alloc(sizeof(struct nhregex));
}

boolean
regex_compile(const char *s, struct nhregex *re)
{
    const char *pattern = s;
    long length;
    boolean empty;

    if (!re)
        return FALSE;
    if ((re->err = check_regex(&pattern, 0, &length, &empty)) != 0)
    {
        (void) memset((genericptr_t) &re->re, 0, sizeof re->re); /* regex_free() may be called next */
        return FALSE;
    }
    if ((re->err = regcomp(&re->re, s, REG_EXTENDED | REG_NOSUB)))
        return FALSE;
    return TRUE;
}

const char *
regex_error_desc(struct nhregex *re)
{
    static char buf[BUFSZ];

    if (!re || !re->err)
        return (const char *) 0;

    /* FIXME: Using a static buffer here is not ideal, but avoids memory
     * leaks. Consider the allocation more carefully. */
    regerror(re->err, &re->re, buf, BUFSZ);

    return buf;
}

boolean
regex_match(const char *s, struct nhregex *re)
{
    int result;

    if (!re || !s)
        return FALSE;

    if ((result = regexec(&re->re, s, 0, (genericptr_t) 0, 0))) {
        if (result != REG_NOMATCH)
            re->err = result;
        return FALSE;
    }
    return TRUE;
}

void
regex_free(struct nhregex *re)
{
#if defined(ANDROID) || defined(GNH_MOBILE)
	/* If an error occured the struct is already freed internally
	 * in the Bionic implementation (which is based on NetBSD)
	 * https://android.googlesource.com/platform/bionic/+/master/libc/upstream-netbsd/lib/libc/regex/regcomp.c (331)
	 */
	if (!re->err)
#endif
	regfree(&re->re);
    free(re);
}
