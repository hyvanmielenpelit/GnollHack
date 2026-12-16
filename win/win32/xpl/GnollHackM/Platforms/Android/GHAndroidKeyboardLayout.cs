using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Android.Content;
using Android.Views;
using Android.Views.InputMethods;
using GnollHackX;

namespace GnollHackM;

/* Reads the hardware keyboard's layout from its KeyCharacterMap: the base, Shift, AltGr (right Alt) and AltGr+Shift
   characters of each key of the alphanumeric block, a combining accent marking a dead key. The keyboard is the device
   of the latest hardware key event, else the first non-virtual alphabetic keyboard. A key's key code is the one the
   latest event from that device reported for its scan code, else on Android 13 and later the code the layout gives the
   key's US QWERTY location, else that location code; the key beside left Shift has no location code and is read only
   once it has been pressed. A key event from another device starts over. Every read is fresh. */
internal sealed class GHAndroidKeyboardLayout : IGHKeyboardLayoutReader
{
    private const string IdPrefix = "android-";
    private const int IdDescriptorLength = 12;
    private const int NoDevice = int.MinValue;
    private const int MaxLocationKeyCode = 320;

    private static readonly object _lock = new object();
    private static int _deviceId = NoDevice;
    private static readonly Dictionary<GHPhysicalKey, Keycode> _observedKeyCodes = new Dictionary<GHPhysicalKey, Keycode>();
    private static readonly Dictionary<GHPhysicalKey, Keycode> _locationKeyCodes = BuildLocationKeyCodes();

    /* The language of the current input method subtype, else of the system locale */
    public string CurrentLanguage
    {
        get
        {
            try
            {
                InputMethodManager manager = Android.App.Application.Context.GetSystemService(Context.InputMethodService) as InputMethodManager;
                string tag = manager?.CurrentInputMethodSubtype?.LanguageTag;
                if (!string.IsNullOrEmpty(tag))
                    return tag;
                string locale = Java.Util.Locale.Default?.ToLanguageTag();
                return string.IsNullOrEmpty(locale) ? null : locale;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHAndroidKeyboardLayout: " + ex.Message);
                return null;
            }
        }
    }

    /* Read-only; null when no hardware keyboard is found or its map gives no characters */
    public GHKeyboardLayout ReadCurrentLayout()
    {
        try
        {
            Dictionary<GHPhysicalKey, Keycode> observed;
            InputDevice device = FindKeyboard(out observed);
            if (device == null)
                return null;
            KeyCharacterMap map = device.KeyCharacterMap;
            if (map == null)
                return null;

            string name = device.Name;
            GHKeyboardLayout layout = new GHKeyboardLayout(MakeId(device), "Detected (" + (string.IsNullOrEmpty(name) ? "keyboard" : name) + ")",
                GHKeyboardFormFactor.Ansi, true);
            int levelCount = 0;
            foreach (GHPhysicalKey key in GHKeyboardLayout.CharacterKeys)
            {
                Keycode keyCode = KeyCodeOf(device, key, observed);
                if (keyCode == Keycode.Unknown)
                    continue;
                string[] texts = new string[GHKeyboardLayout.LevelCount];
                int level;
                for (level = 0; level < GHKeyboardLayout.LevelCount; level++)
                {
                    int value = map.Get(keyCode, MetaStateOf(level));
                    bool isDead = (value & KeyCharacterMap.CombiningAccent) != 0;
                    int codePoint = isDead ? (int)(value & KeyCharacterMap.CombiningAccentMask) : value;
                    string text = TextOf(codePoint);
                    if (text == null)
                        continue;
                    /* A map with no AltGr level for the key repeats the level below */
                    if (level >= (int)GHKeyboardLevel.AltGr && text == texts[level - (int)GHKeyboardLevel.AltGr])
                        continue;
                    texts[level] = text;
                    /* For a dead key the map gives the spacing accent */
                    layout.SetLevel(key, (GHKeyboardLevel)level, text, isDead);
                    levelCount++;
                }
            }
            if (levelCount == 0)
                return null;

            layout = layout.Clone(null, null, layout.GuessFormFactor(), layout.HasLatinLetters());
            layout.MakeReadOnly();
            return layout;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("GHAndroidKeyboardLayout: " + ex.Message);
            return null;
        }
    }

    /* From each hardware key down; an on-screen keyboard's events and fallback events are skipped. Main thread. */
    public static void NoteKeyEvent(KeyEvent e)
    {
        try
        {
            if (e == null || e.ScanCode == 0 || (e.Flags & (KeyEventFlags.SoftKeyboard | KeyEventFlags.Fallback)) != 0)
                return;
            int deviceId = e.DeviceId;
            if (deviceId == (int)KeyboardType.VirtualKeyboard)
                return;
            GHPhysicalKey key = GHPhysicalKeys.FromLinuxKeyCode(e.ScanCode);
            lock (_lock)
            {
                if (deviceId != _deviceId)
                {
                    _deviceId = deviceId;
                    _observedKeyCodes.Clear();
                }
                if (GHPhysicalKeys.IsAlphanumericBlock(key) && e.KeyCode != Keycode.Unknown)
                    _observedKeyCodes[key] = e.KeyCode;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("GHAndroidKeyboardLayout: " + ex.Message);
        }
    }

    /* The device of the latest hardware key event when it is an alphabetic keyboard, with the key codes it reported;
       else the first non-virtual alphabetic keyboard, with none */
    private static InputDevice FindKeyboard(out Dictionary<GHPhysicalKey, Keycode> observed)
    {
        int deviceId;
        lock (_lock)
        {
            deviceId = _deviceId;
            observed = new Dictionary<GHPhysicalKey, Keycode>(_observedKeyCodes);
        }

        if (deviceId != NoDevice)
        {
            InputDevice device = InputDevice.GetDevice(deviceId);
            if (device != null && IsAlphabeticKeyboard(device))
                return device;
        }

        observed.Clear();
        int[] ids = InputDevice.GetDeviceIds();
        if (ids == null)
            return null;
        foreach (int id in ids)
        {
            InputDevice device = InputDevice.GetDevice(id);
            if (device != null && !device.IsVirtual && IsAlphabeticKeyboard(device))
                return device;
        }
        return null;
    }

    private static bool IsAlphabeticKeyboard(InputDevice device)
    {
        return (int)device.KeyboardType == (int)InputKeyboardType.Alphabetic && device.SupportsSource(InputSourceType.Keyboard);
    }

    private static Keycode KeyCodeOf(InputDevice device, GHPhysicalKey key, Dictionary<GHPhysicalKey, Keycode> observed)
    {
        Keycode keyCode;
        if (observed.TryGetValue(key, out keyCode))
            return keyCode;
        Keycode location;
        if (!_locationKeyCodes.TryGetValue(key, out location))
            return Keycode.Unknown;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            int mapped = (int)device.GetKeyCodeForKeyLocation((int)location);
            if (mapped != (int)Keycode.Unknown)
                return (Keycode)mapped;
        }
        return location;
    }

    /* The key code of each physical key's US QWERTY location */
    private static Dictionary<GHPhysicalKey, Keycode> BuildLocationKeyCodes()
    {
        Dictionary<GHPhysicalKey, Keycode> result = new Dictionary<GHPhysicalKey, Keycode>();
        int code;
        for (code = 1; code <= MaxLocationKeyCode; code++)
        {
            GHPhysicalKey key = GHPhysicalKeys.FromAndroidKeyCode(code);
            if (GHPhysicalKeys.IsAlphanumericBlock(key) && !result.ContainsKey(key))
                result[key] = (Keycode)code;
        }
        return result;
    }

    private static MetaKeyStates MetaStateOf(int level)
    {
        MetaKeyStates metaState = MetaKeyStates.None;
        if ((level & 1) != 0)
            metaState |= MetaKeyStates.ShiftOn | MetaKeyStates.ShiftLeftOn;
        if ((level & 2) != 0)
            metaState |= MetaKeyStates.AltOn | MetaKeyStates.AltRightOn;
        return metaState;
    }

    /* Null for no character, a control character or an invalid code point */
    private static string TextOf(int codePoint)
    {
        if (codePoint < 0x20 || codePoint == 0x7F || codePoint > 0x10FFFF || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
            return null;
        return char.ConvertFromUtf32(codePoint);
    }

    /* "android-" and the start of the device descriptor, which stays the same across reconnections */
    private static string MakeId(InputDevice device)
    {
        string descriptor = device.Descriptor;
        if (string.IsNullOrEmpty(descriptor))
            return IdPrefix + device.Id.ToString(CultureInfo.InvariantCulture);
        return IdPrefix + descriptor.Substring(0, Math.Min(IdDescriptorLength, descriptor.Length));
    }
}
