using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
#if GNH_MAUI
using GnollHackM;
#else
using GnollHackX.Controls;
#endif

namespace GnollHackX
{
    public static class GHUtils
    {
        public static int Ctrl(int c)
        {
            return (0x1f & c); // (0x40 & c) != 0 ? (0x1f & c) : (0x80 | (0x1f & c));
        }
        public static bool IsCtrl(int c)
        {
            return c > 0 && (c & ~0x1f) == 0 && !IsMeta(c);
        }
        public static int UnCtrl(int c)
        {
            return !IsCtrl(c) ? c : (c | 0x60); // (c & 0x80) != 0 ? ((c & ~0x80) | 0x20) : (c | 0x60);
        }
        public static int UnMetaCtrl(int c)
        {
            return UnMeta(UnCtrl(c));
        }

        public static int Meta(int c)
        {
            return (0x80 | c);
        }
        public static bool IsMeta(int c)
        {
            return (c & 0x80) != 0; // && (c & ~0x1f) != 0
        }
        public static int UnMeta(int c)
        {
            return !IsMeta(c) ? c : (c & ~0x80);
        }

        /* Called from both the UI thread and the game thread, so it must not share a buffer between calls */
        private static string GetShortcutPrefix(bool btnCtrl, bool btnMeta)
        {
            if (btnMeta)
                return btnCtrl ? "Alt+Ctrl+" : "Alt+";
            return btnCtrl ? "Ctrl+" : "";
        }
        public static string ConstructShortcutText(char btnLetter, bool btnCtrl, bool btnMeta)
        {
            if (btnLetter == (char)0)
                return GHApp.IsiOS ? " " : "";
            return GetShortcutPrefix(btnCtrl, btnMeta) + btnLetter.ToString();
        }
        public static string ConstructShortcutText(string btnLetterString, bool btnCtrl, bool btnMeta)
        {
            if (string.IsNullOrEmpty(btnLetterString))
                return GHApp.IsiOS ? " " : "";
            return GetShortcutPrefix(btnCtrl, btnMeta) + btnLetterString;
        }

        public static string ConstructShortcutText(int command)
        {
            if (command < 0)
                return GHApp.IsiOS ? " " : "";
            string frontendText;
            if (TryConstructFrontendShortcutText(command, out frontendText))
                return frontendText;
            int btnAsciiCode = UnMetaCtrl(command);
            if (!(btnAsciiCode >= 32 && btnAsciiCode <= 123))
                return GHApp.IsiOS ? " " : "";
            return ConstructShortcutText((char)btnAsciiCode, IsCtrl(command), IsMeta(command));
        }
        public static string ConstructShortcutText(LabeledImageButton btn)
        {
            if (btn == null)
                return GHApp.IsiOS ? " " : "";
            int command = btn.MappedBtnCommand;
            if (command < 0)
                return GHApp.IsiOS ? " " : "";
            string frontendText;
            if (TryConstructFrontendShortcutText(command != 0 ? command : btn.MappedGHCommand, out frontendText))
                return frontendText;
            if (command == 0)
                return ConstructShortcutText(btn.MappedBtnLetter, btn.MappedBtnCtrl, btn.MappedBtnMeta);
            int btnAsciiCode = UnMetaCtrl(command);
            if (!(btnAsciiCode >= 32 && btnAsciiCode <= 123))
                return GHApp.IsiOS ? " " : "";
            return ConstructShortcutText((char)btnAsciiCode, IsCtrl(command), IsMeta(command));
        }

        /* The label of a mapped byte whose own key does not reach its command while playing: an internal key, a key
           that a keymap.gnh entry takes while playing, or a byte no key types. It is the key of the first keymap.gnh
           entry that names the byte's command in the running game ("Alt+W", "F5"), or empty when none does; a byte no
           key types and no entry names keeps its usual label. False when the byte's own key text applies. */
        private static bool TryConstructFrontendShortcutText(int command, out string text)
        {
            text = null;
            if (command <= 0 || command > 255 || !GHApp.KeyBindingsEngineSupport)
                return false;
            GHLiveCommandTable table = GHApp.LiveCommandTable;
            if (table == null)
                return false;

            GHKeyMapResolver map = GHKeyMapResolver.Current;
            bool typable = GHKeyIdentity.FromClassicByte(command).IsClassic;
            bool isInternal = !typable && GHInternalKeys.IsCandidate(command);
            bool hidden = GHKeyBindingResolver.IsClassicByteHiddenInPlay(map, command);
            if (typable && !hidden)
                return false;

            GHKeyIdentity key = GHKeyBindingResolver.FirstFrontendKeyForCommand(map, table.GetCommandName(command));
            if (key.IsEmpty)
            {
                if (!isInternal && !hidden)
                    return false;
                text = GHApp.IsiOS ? " " : "";
                return true;
            }
            text = GHKeyBindingCommandText.KeyDisplayText(key, GHApp.IsMacOS);
            return true;
        }

        public static bool isok(int x, int y)
        {
            if (x < 1 || x >= GHConstants.MapCols)
                return false;
            if (y < 0 || y >= GHConstants.MapRows)
                return false;

            return true;
        }

        /* Milliseconds between the displayed steps of the run or travel that printed these flags; 0 when not running */
        public static int GetRunStepIntervalMs(ulong monster_flags)
        {
            return (int)((monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_RUN_STEP_INTERVAL_MASK) >> GHConstants.RunStepIntervalShift);
        }

        //public static string GetIndentationString(string usedtext, int usedattributes)
        //{
        //    if (string.IsNullOrEmpty(usedtext))
        //        return "";

        //    string str = usedtext;

        //    int indentation_bits = (usedattributes & (int)MenuItemAttributes.IndentMask);
        //    if (indentation_bits != 0)
        //    {
        //        string cstr = " ", cstr2 = "";
        //        switch(indentation_bits)
        //        {
        //            case (int)MenuItemAttributes.IndentBracketOrDoubleSpace:
        //                cstr = "]";
        //                cstr2 = "  ";
        //                break;
        //            case (int)MenuItemAttributes.IndentDoubleSpace:
        //                cstr = "  ";
        //                break;
        //            case (int)MenuItemAttributes.IndentPeriod:
        //                cstr = ".";
        //                break;
        //            case (int)MenuItemAttributes.IndentDash:
        //                cstr = "-";
        //                break;
        //            case (int)MenuItemAttributes.IndentColon:
        //                cstr = ":";
        //                break;
        //            case (int)MenuItemAttributes.IndentAstr:
        //                cstr = "*";
        //                break;
        //            case (int)MenuItemAttributes.IndentSpace:
        //                cstr = " ";
        //                break;
        //            case (int)MenuItemAttributes.IndentBracket:
        //                cstr = "]";
        //                break;
        //            default:
        //                break;
        //        }

        //        int idx = str.IndexOf(cstr);
        //        if (idx < 0 && cstr2 != "")
        //            idx = str.IndexOf(cstr2);
        //        if (idx >= 0)
        //        {
        //            int spacepos = idx + cstr.Length;
        //            if (spacepos < str.Length)
        //            {
        //                string searchstr = str.Substring(spacepos);
        //                int numberOfSpaces = searchstr.TakeWhile(c => c == ' ').Count();
        //                if (spacepos + numberOfSpaces < str.Length)
        //                    return str.Substring(0, spacepos + numberOfSpaces);

        //            }
        //            return str;
        //        }
        //    }

        //    return "";
        //}

        public static void GetIndentationSpan(string str, int usedattributes, out ReadOnlySpan<char> outSpan)
        {
            if (string.IsNullOrEmpty(str))
            {
                outSpan = ReadOnlySpan<char>.Empty;
                return;
            }

            int indentation_bits = (usedattributes & (int)MenuItemAttributes.IndentMask);
            if (indentation_bits != 0)
            {
                string cstr = " ", cstr2 = "";
                switch (indentation_bits)
                {
                    case (int)MenuItemAttributes.IndentBracketOrDoubleSpace:
                        cstr = "]";
                        cstr2 = "  ";
                        break;
                    case (int)MenuItemAttributes.IndentDoubleSpace:
                        cstr = "  ";
                        break;
                    case (int)MenuItemAttributes.IndentPeriod:
                        cstr = ".";
                        break;
                    case (int)MenuItemAttributes.IndentPlus:
                        cstr = "+";
                        break;
                    case (int)MenuItemAttributes.IndentDash:
                        cstr = "-";
                        break;
                    case (int)MenuItemAttributes.IndentColon:
                        cstr = ":";
                        break;
                    case (int)MenuItemAttributes.IndentAstr:
                        cstr = "*";
                        break;
                    case (int)MenuItemAttributes.IndentSpace:
                        cstr = " ";
                        break;
                    case (int)MenuItemAttributes.IndentBracket:
                        cstr = "]";
                        break;
                    default:
                        break;
                }

                int idx = str.IndexOf(cstr);
                if (idx < 0 && cstr2 != "")
                    idx = str.IndexOf(cstr2);
                if (idx >= 0)
                {
                    int spacepos = idx + cstr.Length;
                    if (spacepos < str.Length)
                    {
                        ReadOnlySpan<char> searchSpan = str.AsSpan(spacepos);
                        int cnt = 0, len = searchSpan.Length;
                        while (cnt < len && searchSpan[cnt] == ' ')
                            cnt++;
                        if (spacepos + cnt < str.Length)
                        {
                            outSpan = str.AsSpan(0, spacepos + cnt);
                            return;
                        }
                    }
                    outSpan = str.AsSpan();
                    return;
                }
            }

            outSpan = ReadOnlySpan<char>.Empty;
            return;
        }

        /* Engine text is UTF-8; GHConstants.GHStringMarshallingType says the same for delegate parameters */
        public static string PtrToEngineString(IntPtr ptr)
        {
#if GNH_MAUI
            return Marshal.PtrToStringUTF8(ptr);
#else
            return Marshal.PtrToStringAnsi(ptr);
#endif
        }

        public static List<string> GetAllStringsFromZeroTerminatedArray(IntPtr ptr)
        {
            return GetAllStringsFromZeroTerminatedArray(ptr, 0);
        }

        public static List<string> GetAllStringsFromZeroTerminatedArray(IntPtr ptr, int maxsize)
        {
            var list = new List<string>();
            int cnt = 0;
            if(ptr != IntPtr.Zero)
            {
                IntPtr strPtr;
                while((strPtr = (IntPtr)Marshal.PtrToStructure(ptr, typeof(IntPtr))) != IntPtr.Zero)
                {
                    if (maxsize > 0 && cnt >= maxsize)
                        break;
                    list.Add(PtrToEngineString(strPtr));
                    ptr = new IntPtr(ptr.ToInt64() + IntPtr.Size);
                    cnt++;
                }
            }
            return list;
        }

        public static List<string> GetAllStringsFromFixedArray(IntPtr ptr, int size)
        {
            var list = new List<string>();
            if (ptr != IntPtr.Zero)
            {
                for (int i = 0; i < size; i++)
                {
                    IntPtr strPtr = (IntPtr)Marshal.PtrToStructure(ptr, typeof(IntPtr));
                    if (strPtr != IntPtr.Zero)
                    {
                        list.Add(PtrToEngineString(strPtr));
                    }
                    ptr = new IntPtr(ptr.ToInt64() + IntPtr.Size);
                }
            }
            return list;
        }

        /// <summary>
        /// Renders a secret safe to write to a log or the debug output, revealing only
        /// whether it is set and how long it is.
        /// </summary>
        /// <param name="secret">The secret to mask. Never appears in the result.</param>
        /// <returns>A placeholder describing the secret without disclosing it.</returns>
        public static string MaskSecret(string secret)
        {
            if (secret == null)
                return "(null)";
            if (secret.Length == 0)
                return "(empty)";
            return "***(len=" + secret.Length + ")";
        }

        public static string EncryptString(string key, string plainText)
        {
            if (key == null || plainText == null || key == "" || plainText == "") return "";

            byte[] iv = new byte[16];
            byte[] array;

            using (Aes aes = Aes.Create())
            {
                aes.Key = Encoding.UTF8.GetBytes(key);
                aes.IV = iv;

                ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, aes.IV);

                using (MemoryStream memoryStream = new MemoryStream())
                {
                    using (CryptoStream cryptoStream = new CryptoStream((Stream)memoryStream, encryptor, CryptoStreamMode.Write))
                    {
                        using (StreamWriter streamWriter = new StreamWriter((Stream)cryptoStream))
                        {
                            streamWriter.Write(plainText);
                        }

                        array = memoryStream.ToArray();
                    }
                }
            }

            return Convert.ToBase64String(array);
        }

        public static string StrToKey(string str)
        {
            if (string.IsNullOrWhiteSpace(str))
                return "";
            else
            {
                str = str.Replace("M", "X");
                int idx = str.IndexOf('=');
                if (idx >= 0)
                {
                    int idx2 = str.IndexOf(',', idx);
                    if (idx2 >= 0)
                    {
                        int len = idx2 - idx - 1;
                        if (len > 0 && idx + 1 + len < str.Length)
                        {
                            string strinb = str.Substring(idx + 1, len);
                            string defstr = "";
                            for (int i = 0; i < 4; i++)
                            {
                                if(defstr != "")
                                    defstr += ((char)(47 + idx + len - idx2)).ToString();
                                defstr += ((i == 0 ? 2 : 1) + idx + len - idx2).ToString();
                            }
                            str = str.Replace(strinb, defstr);
                        }
                    }
                }
            }

            string key = "";
            int cnt = 0;
            for(int i = 0; i < str.Length && cnt < 32; i += 2, cnt++)
            {
                if (i >= str.Length)
                    break;

                key += str.Substring(i, 1);
            }
            if (key.Length < 32)
            {
                int missingLength = 32 - key.Length;
                for(int i = 0; i < missingLength; i++)
                {
                    key = key + (char)(i + 32);
                }
            }
            return key;
        }

        public static string DecryptString(string key, string cipherText)
        {
            if (key == null || cipherText == null || key == "" || cipherText == "") return "";

            try
            {
                byte[] iv = new byte[16];
                byte[] buffer = Convert.FromBase64String(cipherText);

                using (Aes aes = Aes.Create())
                {
                    aes.Key = Encoding.UTF8.GetBytes(key);
                    aes.IV = iv;
                    ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, aes.IV);

                    using (MemoryStream memoryStream = new MemoryStream(buffer))
                    {
                        using (CryptoStream cryptoStream = new CryptoStream((Stream)memoryStream, decryptor, CryptoStreamMode.Read))
                        {
                            using (StreamReader streamReader = new StreamReader((Stream)cryptoStream))
                            {
                                return streamReader.ReadToEnd();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("DecryptString: " + ex.Message);
            }
            return "";
        }

        public static bool IsValidRegex(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return false;

            try
            {
                Regex.Match("", pattern);
            }
            catch (Exception)
            {
                return false;
            }

            return true;
        }


    }
}
