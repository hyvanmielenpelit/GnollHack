using System;
using Android.OS;
using Android.Views;
using GnollHackX;

namespace GnollHackM;

/* Notes the first key and joystick events a starting process receives before its main menu, as the
   startup.input tag, the Startup Input extra and "Startup input:" breadcrumbs, and tags whether a hardware
   keyboard and game controllers are attached. NoteKey and NoteMotion run on the UI thread, from Java
   callbacks, so nothing may escape them: the first failure closes the notes for the process. Only the class
   of a key is recorded, never the key of a keyboard. */
internal static class AndroidStartupInput
{
    private static bool _closed = false;
    private static bool _motionNoted = false;
    private static int _noted = 0;

    /* Tags whether a hardware keyboard and game controllers are attached. The device scan runs on a pool thread. */
    public static void TagInputDevices(bool hardKeyboard)
    {
        Task.Run(() =>
        {
            try
            {
                GHApp.SetSentryTag(GHConstants.SentryTagInputKeyboard, hardKeyboard ? "yes" : "no");
                int count = 0;
                int[] ids = InputDevice.GetDeviceIds();
                if (ids != null)
                {
                    foreach (int id in ids)
                    {
                        if (GHAndroidGamepadBackend.IsEligible(InputDevice.GetDevice(id)))
                            count++;
                    }
                }
                GHApp.SetSentryTag(GHConstants.SentryTagInputGamepads, GHStartupInput.GamepadCountBucket(count));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("AndroidStartupInput devices: " + ex.Message);
            }
        });
    }

    /* Never consumes the event */
    public static void NoteKey(KeyEvent e)
    {
        if (_closed)
            return;
        try
        {
            if (e == null || !IsOpen())
                return;
            string action = e.Action == KeyEventActions.Down ? "key down"
                : (e.Action == KeyEventActions.Up ? "key up" : "key multiple");
            bool fromGamepad = e.IsFromSource(InputSourceType.Gamepad) || e.IsFromSource(InputSourceType.Joystick);
            string inputClass = GHStartupInput.KeyClass((int)e.KeyCode, KeyEvent.IsGamepadButton(e.KeyCode),
                fromGamepad, e.IsSystem);
            Note(inputClass, action, e.EventTime, e.DeviceId, e.Device);
        }
        catch (Exception ex)
        {
            _closed = true;
            System.Diagnostics.Debug.WriteLine("AndroidStartupInput key: " + ex.Message);
        }
    }

    /* Never consumes the event. Pointer events are routed by position and are not noted. */
    public static void NoteMotion(MotionEvent e)
    {
        if (_closed || _motionNoted)
            return;
        try
        {
            if (e == null || e.IsFromSource(InputSourceType.ClassPointer) || !IsOpen())
                return;
            _motionNoted = true;
            string inputClass = e.IsFromSource(InputSourceType.Joystick) ? "joystick" : "motion";
            Note(inputClass, "event", e.EventTime, e.DeviceId, e.Device);
        }
        catch (Exception ex)
        {
            _closed = true;
            System.Diagnostics.Debug.WriteLine("AndroidStartupInput motion: " + ex.Message);
        }
    }

    private static bool IsOpen()
    {
        if (GHStartupTimeline.Current.HasReached(GHStartupMilestone.MainMenu))
        {
            _closed = true;
            return false;
        }
        return true;
    }

    /* An event's time and SystemClock.UptimeMillis share one time base, so their difference is how long it waited */
    private static void Note(string inputClass, string action, long eventTime, int deviceId, InputDevice device)
    {
        long age = SystemClock.UptimeMillis() - eventTime;
        string text = GHStartupInput.Describe(inputClass, action, age, DeviceKind(deviceId, device),
            GHStartupTimeline.Current.ProcessAgeMilliseconds);
        if (_noted == 0)
        {
            GHApp.SetSentryTag(GHConstants.SentryTagStartupInput, inputClass);
            GHApp.SetSentryExtra(GHConstants.SentryExtraStartupInput, text);
        }
        GHApp.MaybeWriteGHLog("Startup input: " + text, true, GHConstants.SentryGnollHackGeneralCategoryName);
        _noted++;
        if (_noted >= GHStartupInput.MaxNotedEvents)
            _closed = true;
    }

    private static string DeviceKind(int deviceId, InputDevice device)
    {
        if (deviceId == (int)KeyboardType.VirtualKeyboard || (device != null && device.IsVirtual))
            return "virtual";
        if (device == null)
            return "unknown";
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            return device.IsExternal ? "external" : "built-in";
        return "physical";
    }
}
