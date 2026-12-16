using System;
using System.Collections.Generic;

namespace GnollHackX
{
    /* The pool of internal keys: bytes no keyboard key of the default bindings produces, given to a command that has
       lost every byte it can run from, so that its buttons and frontend entries still reach it. Candidates in order:
       0x9F, 0x90, 0xA0-0xAB, 0xAD-0xAF, 0xBB-0xC0, 0xDB-0xDF. 0xAC (M-,) and 0xBA (M-:) are not candidates:
       keybindings.gnh writes them in three digits like an internal key, and a user's binding there must not read back
       as one. A candidate is skipped when it is a default key of any catalog row (commands, extra defaults, special
       keys named or not), when its unctrl() or unmeta() is '<' or '>' (rhack() passes it to movecmd(), which sets
       u.dz), or when the effective table binds it. */
    public static class GHInternalKeys
    {
        private static readonly int[] _candidates = BuildCandidates();

        private static int[] BuildCandidates()
        {
            List<int> list = new List<int>();
            list.Add(0x9F);
            list.Add(0x90);
            int b;
            for (b = 0xA0; b <= 0xAF; b++)
            {
                if (b != 0xAC)
                    list.Add(b);
            }
            for (b = 0xBB; b <= 0xC0; b++)
                list.Add(b);
            for (b = 0xDB; b <= 0xDF; b++)
                list.Add(b);
            return list.ToArray();
        }

        /* Every candidate in allocation order */
        public static IReadOnlyList<int> Candidates
        {
            get { return _candidates; }
        }

        public static bool IsCandidate(int b)
        {
            return Array.IndexOf(_candidates, b) >= 0;
        }

        /* Whether rhack() would take the byte as an up or down movement: unctrl() or unmeta() is '<' or '>' */
        public static bool IsUpDownByte(int b)
        {
            int uc = GHKeyCode.Unctrl(b);
            int um = GHKeyCode.Unmeta(b);
            return uc == '<' || uc == '>' || um == '<' || um == '>';
        }

        /* Whether the byte is bound to anything in the table: a command or a special key */
        private static bool IsBound(GHEngineKeyTable table, int b)
        {
            return table != null && (table.GetCommand(b) != null || table.IsSpecialKeyByte(b));
        }

        /* The candidates that are free in an effective table, in allocation order; bytes in alsoTaken are left out */
        public static List<int> FreeKeys(GHKeyBindingCatalog catalog, GHEngineKeyTable effective, ICollection<int> alsoTaken = null)
        {
            List<int> result = new List<int>();
            ICollection<int> defaults = catalog != null ? catalog.AllDefaultKeyBytes() : new HashSet<int>();
            foreach (int b in _candidates)
            {
                if (defaults.Contains(b) || IsUpDownByte(b) || IsBound(effective, b))
                    continue;
                if (alsoTaken != null && alsoTaken.Contains(b))
                    continue;
                result.Add(b);
            }
            return result;
        }

        /* The first free candidate; 0 when none is left */
        public static int Allocate(GHKeyBindingCatalog catalog, GHEngineKeyTable effective, ICollection<int> alsoTaken = null)
        {
            List<int> free = FreeKeys(catalog, effective, alsoTaken);
            return free.Count > 0 ? free[0] : 0;
        }
    }
}
