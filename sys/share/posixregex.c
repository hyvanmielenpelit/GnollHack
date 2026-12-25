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
 *   copies_ptr: how many times regcomp() builds what comes right after it; more than once after "^" or "\\b"
 *   front_ptr: how much of it regcomp() builds that often after such a part: what can come first in it
 */
/* regcomp() can use up gigabytes of memory for a short pattern; returns an error code for such a pattern, or 0 */
static int
check_regex(const char **sp, int depth, long *length_ptr, boolean *empty_ptr, long *copies_ptr, long *front_ptr)
{
    const char *s = *sp;
    long length = 0L, part, most, n;
    long copies = 1L, other_copies = 0L, part_copies, front = 0L, other_front = 0L, part_front;
    boolean empty = TRUE, any_empty = FALSE, after_empty = FALSE, part_empty, can_skip, again;
    int err;

    if (depth > MAX_REGEX_DEPTH)
        return REGEX_TOO_BIG;

    while (*s && !(*s == ')' && depth > 0))
    {
        /* one character, set or group */
        part = 1L;
        part_empty = FALSE;
        part_copies = 1L;
        part_front = 1L;
        if (*s == '|')
        {
            other_front = min(other_front + front + 1L, MAX_REGEX_LENGTH);
            front = 0L;
            any_empty |= empty;
            empty = TRUE;
            after_empty = FALSE;
            other_copies = min(other_copies + copies - 1L, MAX_REGEX_LENGTH);
            copies = 1L;
            length++;
            s++;
            continue;
        }
        else if (*s == '(')
        {
            s++;
            if ((err = check_regex(&s, depth + 1, &part, &part_empty, &part_copies, &part_front)) != 0)
                return err;
            part++;
            part_front++;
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
            {
                part_empty = TRUE;
                part_copies = 2L;
            }
            else if (*s == '\\' && s[1])
            {
                s++;
                /* a reference to a group can take minutes to match */
                if (*s >= '1' && *s <= '9')
                    return REG_ESUBREG;
                /* the start or end of a word or line */
                part_empty = index("bB<>`'", *s) != 0;
                /* regcomp() makes two parts of "\\b" and of "\\B" */
                if (index("bB", *s) != 0)
                    part_copies = 3L;
                else if (index("<>`'", *s) != 0)
                    part_copies = 2L;
            }
            s++;
            /* the other bytes of a character of several bytes; a repetition is for all of them */
            if (!part_empty)
                for (; ((uchar) *s & 0xC0) == 0x80; s++)
                    part++;
        }

        /* its repetitions */
        while (*s == '*' || *s == '+' || *s == '?' || (*s == '{' && (digit(s[1]) || s[1] == ',')))
        {
            most = 1L;
            can_skip = (*s == '*' || *s == '?');
            /* whether the part can come right after itself */
            again = (*s == '*' || *s == '+');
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
                    {
                        most = n + 1L;
                        again = TRUE;
                    }
                    else
                        for (most = 0L; digit(*s); s++)
                            most = min(most * 10L + (long) (*s - '0'), MAX_REGEX_LENGTH);
                }
                while (*s && *s != '}')
                    s++;
                if (most > 1L)
                    again = TRUE;
            }
            /* "a+" is written out as "aa*" */
            else if (*s == '+')
                most = 2L;
            /* there are very many ways to match nothing many times */
            if (part_empty && again)
                return REG_BADRPT;
            if (*s)
                s++;
            part = part * max(most, 1L) + 1L;
            if (part > MAX_REGEX_LENGTH)
                return REGEX_TOO_BIG;
            if (again)
                part *= part_copies;
            if (part > MAX_REGEX_LENGTH)
                return REGEX_TOO_BIG;
            part_empty |= can_skip;
            part_front++;
        }

        /* the front of this part is built once more for each way to reach it past a "^", "\\b" or the like */
        part_front = min(part_front, part);
        part += (copies - 1L) * part_front;
        if (part > MAX_REGEX_LENGTH)
            return REGEX_TOO_BIG;
        if (empty)
            front = min(front + part_front, MAX_REGEX_LENGTH);
        if (part_empty && after_empty)
            part += EMPTY_AFTER_EMPTY_LENGTH;
        copies = part_empty ? min(copies * part_copies, MAX_REGEX_LENGTH) : part_copies;
        after_empty = part_empty;
        empty &= part_empty;
        length += part;
        if (length > MAX_REGEX_LENGTH)
            return REGEX_TOO_BIG;
    }

    *sp = s;
    *length_ptr = length;
    *empty_ptr = empty || any_empty;
    *copies_ptr = min(copies + other_copies, MAX_REGEX_LENGTH);
    *front_ptr = min(front + other_front, MAX_REGEX_LENGTH);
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
    long length, copies, front;
    boolean empty;

    if (!re)
        return FALSE;
    if ((re->err = check_regex(&pattern, 0, &length, &empty, &copies, &front)) != 0)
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
