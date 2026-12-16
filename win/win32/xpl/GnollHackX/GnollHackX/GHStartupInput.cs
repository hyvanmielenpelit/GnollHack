using System;
using System.Globalization;
using System.Text;

namespace GnollHackX
{
    /* Names for the input events an Android process receives before its main menu. Key codes are
       android.view.KeyEvent's. */
    public static class GHStartupInput
    {
        public const int MaxNotedEvents = 3;

        private const int KeyCodeBack = 4;                  /* KEYCODE_BACK */
        private const int KeyCodeVolumeUp = 24;             /* KEYCODE_VOLUME_UP */
        private const int KeyCodeVolumeDown = 25;           /* KEYCODE_VOLUME_DOWN */
        private const int KeyCodeVolumeMute = 164;          /* KEYCODE_VOLUME_MUTE */
        private const int KeyCodeHeadsetHook = 79;          /* KEYCODE_HEADSETHOOK */
        private const int KeyCodeMediaPlayPause = 85;       /* KEYCODE_MEDIA_PLAY_PAUSE */
        private const int KeyCodeMediaStop = 86;            /* KEYCODE_MEDIA_STOP */
        private const int KeyCodeMediaNext = 87;            /* KEYCODE_MEDIA_NEXT */
        private const int KeyCodeMediaPrevious = 88;        /* KEYCODE_MEDIA_PREVIOUS */
        private const int KeyCodeMediaRewind = 89;          /* KEYCODE_MEDIA_REWIND */
        private const int KeyCodeMediaFastForward = 90;     /* KEYCODE_MEDIA_FAST_FORWARD */
        private const int KeyCodeMute = 91;                 /* KEYCODE_MUTE */
        private const int KeyCodeMediaPlay = 126;           /* KEYCODE_MEDIA_PLAY */
        private const int KeyCodeMediaPause = 127;          /* KEYCODE_MEDIA_PAUSE */
        private const int KeyCodeMediaClose = 128;          /* KEYCODE_MEDIA_CLOSE */
        private const int KeyCodeMediaEject = 129;          /* KEYCODE_MEDIA_EJECT */
        private const int KeyCodeMediaRecord = 130;         /* KEYCODE_MEDIA_RECORD */
        private const int KeyCodeMediaAudioTrack = 222;     /* KEYCODE_MEDIA_AUDIO_TRACK */

        /* The key's class: back, volume, media, gamepad, system or keyboard, tested in that order. A letter key's
           code is never part of the result. */
        public static string KeyClass(int keyCode, bool isGamepadButton, bool fromGamepadSource, bool isSystemKey)
        {
            if (keyCode == KeyCodeBack)
                return "back";
            if (keyCode == KeyCodeVolumeUp || keyCode == KeyCodeVolumeDown || keyCode == KeyCodeVolumeMute)
                return "volume";
            if (IsMediaKey(keyCode))
                return "media";
            if (isGamepadButton || fromGamepadSource)
                return "gamepad";
            if (isSystemKey)
                return "system";
            return "keyboard";
        }

        private static bool IsMediaKey(int keyCode)
        {
            switch (keyCode)
            {
            case KeyCodeHeadsetHook:
            case KeyCodeMediaPlayPause:
            case KeyCodeMediaStop:
            case KeyCodeMediaNext:
            case KeyCodeMediaPrevious:
            case KeyCodeMediaRewind:
            case KeyCodeMediaFastForward:
            case KeyCodeMute:
            case KeyCodeMediaPlay:
            case KeyCodeMediaPause:
            case KeyCodeMediaClose:
            case KeyCodeMediaEject:
            case KeyCodeMediaRecord:
            case KeyCodeMediaAudioTrack:
                return true;
            default:
                return false;
            }
        }

        /* "volume key up, 12.4 s old, built-in device, process 17.6 s"; the process part is left out when its age
           is unknown, and a negative event age reads 0.0 */
        public static string Describe(string inputClass, string action, long eventAgeMilliseconds, string device,
            long processAgeMilliseconds)
        {
            StringBuilder sb = new StringBuilder(80);
            sb.Append(inputClass).Append(' ').Append(action).Append(", ")
              .Append(Seconds(Math.Max(0L, eventAgeMilliseconds))).Append(" s old, ")
              .Append(device).Append(" device");
            if (processAgeMilliseconds >= 0)
                sb.Append(", process ").Append(Seconds(processAgeMilliseconds)).Append(" s");
            return sb.ToString();
        }

        public static string GamepadCountBucket(int count)
        {
            if (count <= 0)
                return "0";
            if (count == 1)
                return "1";
            return "2+";
        }

        private static string Seconds(long milliseconds)
        {
            return (milliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
