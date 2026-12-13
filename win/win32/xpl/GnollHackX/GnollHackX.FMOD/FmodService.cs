using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FMOD;
using FMOD.Studio;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;

#if GNH_MAUI
using GnollHackX;
using GnollHackM;
using Microsoft.Maui.Graphics;
#else
using Xamarin.Forms;
using GnollHackX;
#endif

#if __IOS__
using Foundation;
using AVFoundation;

#if GNH_MAUI
namespace GnollHackM
#else
[assembly: Dependency(typeof(GnollHackX.iOS.FmodService))]
namespace GnollHackX.iOS
#endif
#elif __ANDROID__
using Android.Content.Res;
using Java.Util.Zip;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;

#if GNH_MAUI
namespace GnollHackM
#else
[assembly: Dependency(typeof(GnollHackX.Droid.FmodService))]
namespace GnollHackX.Droid
#endif
#else
#if GNH_MAUI
namespace GnollHackM
#else
[assembly: Dependency(typeof(GnollHackX.Unknown.FmodService))]
namespace GnollHackX.Unknown
#endif
#endif
{
    public class GHSoundInstance
    {
        public FMOD.Studio.EventInstance instance;
        public UInt64 guid;
        public int ghsound;
        public float normalEventVolume;
        public float normalSoundVolume;
        public immediate_sound_types sound_type;
        public uint dialogue_mid;
        public bool queued;
        public bool stopped;

        public GHSoundInstance()
        {

        }
    };

    public class LoadedBank
    {
        public readonly Bank Bank;
        public readonly int SubType;

        public LoadedBank(Bank bank, int subType)
        {
            Bank = bank;
            SubType = subType;
        }
    }

    public class LoadableBank
    {
        public readonly string FullPathName;
        public readonly int SubType;
        public readonly bool IsResource;
        public readonly bool ReadToMemory;
        public readonly byte[] ByteBuffer;
        public LoadableBank(string path, int subType, bool isResource, bool readToMemory, byte[] byteBuffer)
        {
            FullPathName = path;
            SubType = subType;
            IsResource = isResource;
            ReadToMemory = readToMemory;
            ByteBuffer = byteBuffer;
        }
    }


    class FmodService : IFmodService
    {
        public static FmodService _latestService = null;
        private static FMOD.Studio.System _system = new FMOD.Studio.System();
        private static FMOD.System _coresystem = new FMOD.System();

        //private byte[] _bankBuffer1;
        //private byte[] _bankBuffer2;

        /* _banksLock is a leaf lock: it is never held across an FMOD call, and no other
           lock is taken while it is held. */
        private readonly object _banksLock = new object();
        private readonly List<LoadedBank> _banks = new List<LoadedBank>();

        EventInstance? _testEventInstance;

        private float _generalVolume = 1.0f;
        private float _musicVolume = 1.0f;
        private float GeneralVolume /* Called from both UI and game thread */
        {
            get { return Interlocked.CompareExchange(ref _generalVolume, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _generalVolume, value); }
        }
        private float MusicVolume /* Called from both UI and game thread */
        {
            get { return Interlocked.CompareExchange(ref _musicVolume, 0.0f, 0.0f); }
            set { Interlocked.Exchange(ref _musicVolume, value); }
        }

        private float _ambientVolume = 1.0f; /* Called from game thread */
        private float _dialogueVolume = 1.0f; /* Called from game thread */
        private float _effectsVolume = 1.0f; /* Called from game thread */

        private float _uiVolume = 1.0f; /* Called from UI thread */
        private float _gameUiVolume = 1.0f; /* Called from game thread */

        private bool _quieterMode = false;
        private const float _quietModeMultiplier = 0.35f;

        public FmodService()
        {
            _latestService = this;
        }

#if __ANDROID__
        private static void LoadNativeLibrary(string libName)
        {
            Java.Lang.JavaSystem.LoadLibrary(libName);
        }

        public static void AndroidInit(Context p0)
        {
            LoadNativeLibrary("fmod");
            LoadNativeLibrary("fmodstudio");
            Org.Fmod.FMOD.Init(p0);
        }
#endif

        private int _initialized = 0;
        private bool Initialized { get { return Interlocked.CompareExchange(ref _initialized, 0, 0) != 0; } set { Interlocked.Exchange(ref _initialized, value ? 1 : 0); } }

        /* Read once by InitializeFmod, so that a suspended mixer does not hide the version */
        private volatile uint _versionCode = 0;

        /* 1 from an initialization made while the app was in the background on Android until the
           first resume reopens the output */
        private int _outputOpenedInBackground = 0;

        /* FMOD stores the marshalled function pointer, so the delegate must outlive the system */
        private static readonly FMOD.SYSTEM_CALLBACK _systemCallback = GNHSystemCallback;
        private static int _outputUnderrunCount = 0;

        /* Called from the Studio update thread, and from the mixer thread for OUTPUTUNDERRUN.
           Makes no FMOD calls. */
        public static RESULT GNHSystemCallback(IntPtr system, FMOD.SYSTEM_CALLBACK_TYPE type, IntPtr commanddata1, IntPtr commanddata2, IntPtr userdata)
        {
            try
            {
                if (type == FMOD.SYSTEM_CALLBACK_TYPE.OUTPUTUNDERRUN)
                    Interlocked.Increment(ref _outputUnderrunCount);
                else
                    GHApp.MaybeWriteGHLog("FmodService.SystemCallback: " + type.ToString() + " at " + DateTime.UtcNow.ToString("HH:mm:ss.fff"), true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
            catch (Exception)
            {
                /* An exception must not unwind into FMOD's thread */
            }
            return RESULT.OK;
        }

        /* True while FMOD is in its background state: mixer suspended, or master group paused */
        private int _mixerSuspended = 0;
        private bool MixerSuspended { get { return Interlocked.CompareExchange(ref _mixerSuspended, 0, 0) != 0; } set { Interlocked.Exchange(ref _mixerSuspended, value ? 1 : 0); } }

        // WORKAROUND(WA-FMOD-0001): mixerSuspend can crash on a freed semaphore on Android
        /* True when backgrounding pauses the master channel group instead of suspending the mixer */
        private static bool UseMasterPauseForSuspend
        {
            get
            {
#if __ANDROID__
                return GHConstants.FmodAndroidPauseInsteadOfMixerSuspend;
#else
                return false;
#endif
            }
        }

        private static string SuspendedTagValue { get { return UseMasterPauseForSuspend ? "paused" : "suspended"; } }
        private static string SuspendingTagValue { get { return UseMasterPauseForSuspend ? "pausing" : "suspending"; } }
        private static string ResumingTagValue { get { return UseMasterPauseForSuspend ? "unpausing" : "resuming"; } }

        /* Records that a suspend was requested even if FMOD was not yet initialized and
           the suspend could therefore not be carried out. Without this, an OnSleep that
           arrives before InitializeFmod leaves the mixer running, and FMOD comes up as a
           fully live mixer while the app is already in the background. */
        private int _suspendRequested = 0;
        private bool SuspendRequested { get { return Interlocked.CompareExchange(ref _suspendRequested, 0, 0) != 0; } set { Interlocked.Exchange(ref _suspendRequested, value ? 1 : 0); } }

        /* FMOD APIs must not be entered from other threads while the mixer is being
           suspended or resumed, or the system shut down. _lifecycleTransition and
           _activeCalls enforce that together: TryEnterFmodMonitor() counts the caller into
           _activeCalls and only then tests the flag, backing out if it is set, while a
           transition sets the flag and only then waits for _activeCalls to drain to zero.
           Both sides go through Interlocked, so either the caller sees the flag or the
           transition sees the caller. The flag is set only inside Suspend, Resume and
           ShutdownFmod, never before FMOD is initialized, so InitializeFmod can still
           apply the mute state while a suspend is pending. */
        private int _lifecycleTransition = 0;
        private bool InLifecycleTransition { get { return Interlocked.CompareExchange(ref _lifecycleTransition, 0, 0) != 0; } }
        private bool TryBeginLifecycleTransition() { return Interlocked.CompareExchange(ref _lifecycleTransition, 1, 0) == 0; }
        private void EndLifecycleTransition() { Interlocked.Exchange(ref _lifecycleTransition, 0); }

        /* Number of calls currently between a successful enter and ExitFmodMonitor(). Entry is
           re-entrant; every successful enter is paired with one ExitFmodMonitor(). */
        private int _activeCalls = 0;

        private bool TryEnterFmodMonitor()
        {
            Interlocked.Increment(ref _activeCalls);
            if (Initialized && !MixerSuspended && !InLifecycleTransition && GHApp.LoadBanks)
                return true;

            Interlocked.Decrement(ref _activeCalls);
            return false;
        }

        /* Bank loading and unloading and instance release are legal while the mixer is
           suspended and whatever GHApp.LoadBanks says. */
        private bool TryEnterFmodForBanks()
        {
            Interlocked.Increment(ref _activeCalls);
            if (Initialized && !InLifecycleTransition)
                return true;

            Interlocked.Decrement(ref _activeCalls);
            return false;
        }

        /* Waits out a transition in flight rather than being refused by it. A failed
           attempt has already left _activeCalls, so the waiter is not counted while it
           sleeps and the transition's drain does not wait for it. */
        private bool EnterFmodForBanksWaiting()
        {
            System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
            while (!TryEnterFmodForBanks())
            {
                if (!Initialized)
                    return false;

                if (stopwatch.ElapsedMilliseconds >= GHConstants.FmodBankEnterTimeoutMs)
                {
                    GHApp.MaybeWriteGHLog("FmodService.EnterFmodForBanksWaiting: lifecycle transition still in flight after " + GHConstants.FmodBankEnterTimeoutMs + " ms; entry refused.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return false;
                }
                System.Threading.Thread.Sleep(GHConstants.PollingInterval);
            }
            return true;
        }

        private void ExitFmodMonitor()
        {
            Interlocked.Decrement(ref _activeCalls);
        }

        /* Called by a transition after it has set _lifecycleTransition. The transition
           proceeds whatever this returns. */
        private bool WaitForActiveCallsToDrain(int timeoutMs, string transitionName)
        {
            System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
            int activeCalls;
            while ((activeCalls = Interlocked.CompareExchange(ref _activeCalls, 0, 0)) != 0)
            {
                if (stopwatch.ElapsedMilliseconds >= timeoutMs)
                {
                    GHApp.MaybeWriteGHLog("FmodService." + transitionName + ": " + activeCalls + " active FMOD call(s) did not drain in " + timeoutMs + " ms; proceeding.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return false;
                }
                System.Threading.Thread.Sleep(1);
            }
            return true;
        }

        public void InitializeFmod()
        {
            if (Initialized)
            {
                /* Creating a second Studio system would overwrite _system and _coresystem
                   without releasing the old ones, leaking an entire audio system and its
                   mixer thread, and would orphan every Bank handle in _banks, which belongs
                   to the previous system. It would also hand the app a fresh, unmuted master
                   channel group. Today the single call site (MainPage.TryInitializeFMOD) can
                   only run once per process, but that is an accident of control flow in
                   another file, so guard it here and report it if it ever happens.
                   Symmetric with the !Initialized guard in ShutdownFmod. */
                GHApp.MaybeWriteGHLog("FmodService.InitializeFmod: FMOD is already initialized; ignoring.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }

            RESULT res;

            //uint ver;
            //res = Factory.System_Create(out _coresystem);
            //if (res != RESULT.OK)
            //    return;

            //res = _coresystem.getVersion(out ver);
            //if (res != RESULT.OK)
            //    return;

            res = FMOD.Studio.System.create(out _system);
            if (res != RESULT.OK)
                return;

            res = _system.getCoreSystem(out _coresystem);
            if (res != RESULT.OK)
                return;

            res = _coresystem.setSoftwareFormat(0, SPEAKERMODE.DEFAULT, 0);
            if (res != RESULT.OK)
                return;

            _coresystem.getSoftwareFormat(out int systemSampleRate, out _, out _);
            _coresystem.getDSPBufferSize(out uint systemDSPBufferLength, out _);
            SetAudioSessionSettings(systemSampleRate, systemDSPBufferLength);
            res = _system.initialize(GHConstants.MaxChannels, FMOD.Studio.INITFLAGS.NORMAL, FMOD.INITFLAGS.NORMAL, IntPtr.Zero);
            if (res != RESULT.OK)
                return;

            Initialized = true;
            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, "running");
            if (_coresystem.getOutput(out OUTPUTTYPE outputType) == RESULT.OK)
                GHApp.SetSentryTag(GHConstants.SentryTagFmodOutput, outputType.ToString());
            if (_coresystem.getVersion(out uint fmodVersion, out uint fmodBuild) == RESULT.OK)
            {
                _versionCode = fmodVersion;
                GHApp.SetSentryTag(GHConstants.SentryTagFmodVersion, $"{(fmodVersion >> 16) & 0xFFFF:X}.{(fmodVersion >> 8) & 0xFF:X2}.{fmodVersion & 0xFF:X2}+{fmodBuild}");
            }
            GHApp.MaybeWriteGHLog("FMOD initialized successfully.");
            res = _coresystem.setCallback(_systemCallback, FMOD.SYSTEM_CALLBACK_TYPE.DEVICELISTCHANGED | FMOD.SYSTEM_CALLBACK_TYPE.DEVICEREINITIALIZE | FMOD.SYSTEM_CALLBACK_TYPE.OUTPUTUNDERRUN);
            if (res != RESULT.OK)
                GHApp.MaybeWriteGHLog("FmodService.InitializeFmod: setCallback failed with result " + res, true, GHConstants.SentryGnollHackGeneralCategoryName);
            if (SuspendRequested && UseMasterPauseForSuspend)
                Interlocked.Exchange(ref _outputOpenedInBackground, 1);
            LogAudioDiagnostics("after initialization");

            /* A newly created system's master channel group is always unmuted. Re-apply
               the app's mute state before anything can be played, and before honouring a
               suspend that arrived while FMOD was still down. Order matters:
               TryEnterFmodMonitor() refuses to act once the mixer is suspended. */
            GHApp.ApplyCurrentMuteState(this);
            if (SuspendRequested)
                Suspend();
        }

        public void ShutdownFmod()
        {
            if (!Initialized)
                return;

            SuspendRequested = false;

            /* A Suspend or Resume in flight owns the transition until it ends */
            System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
            while (!TryBeginLifecycleTransition())
            {
                if (stopwatch.ElapsedMilliseconds >= GHConstants.FmodDrainTimeoutMs)
                {
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: lifecycle transition not claimed in " + GHConstants.FmodDrainTimeoutMs + " ms; FMOD left as it is.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    return;
                }
                System.Threading.Thread.Sleep(1);
            }

            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, "shutting_down");
            try
            {
                WaitForActiveCallsToDrain(GHConstants.FmodDrainTimeoutMs, "ShutdownFmod");

                /* FMOD docs: must call mixerResume before release to avoid deadlock */
                if (MixerSuspended)
                    ResumeMixer();

                if (MixerSuspended && !UseMasterPauseForSuspend)
                {
                    /* release() deadlocks against a suspended mixer, so nothing is released;
                       the process is exiting. */
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: mixer still suspended; skipping release", true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
                else
                {
                    RESULT res;

                    // 1. Stop all events
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: flushCommands", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    _system.flushCommands(); // Make sure any queued commands finish
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: update", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    _system.update(); // Apply any changes

                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: releasing UI sound instances", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    ReleaseAllUISoundInstancesCore(true); // Normally called from UI thread

                    // 2. Unload all banks
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: unloading banks", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    List<LoadedBank> unloadedBanks = new List<LoadedBank>();
                    lock (_banksLock)
                    {
                        for (int i = _banks.Count - 1; i >= 0; i--)
                        {
                            unloadedBanks.Add(_banks[i]);
                            _banks.RemoveAt(i);
                        }
                    }
                    foreach (LoadedBank loadedBank in unloadedBanks)
                    {
                        res = loadedBank.Bank.unload();
                        loadedBank.Bank.clearHandle();
                    }

                    // 3. Release the Studio system
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: releasing studio system", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    _system.release();

                    // 4. Close & release the core system
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: closing core system", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    _coresystem.close();
                    GHApp.MaybeWriteGHLog("FmodService.ShutdownFmod: releasing core system", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    _coresystem.release();
                }
            }
            finally
            {
                Initialized = false;
                EndLifecycleTransition();
            }
            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, "shut_down");
            GHApp.MaybeWriteGHLog("FMOD shut down successfully.");
        }

        public void Suspend()
        {
            SuspendRequested = true;
            if (!Initialized || MixerSuspended)
                return;

            if (!TryBeginLifecycleTransition())
                return; /* The transition in flight reconciles with SuspendRequested when it ends */

            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, SuspendingTagValue);
            try
            {
                bool drained = WaitForActiveCallsToDrain(GHConstants.FmodDrainTimeoutMs, "Suspend");
                SuspendMixer(drained);
            }
            finally
            {
                EndLifecycleTransition();
            }
            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, MixerSuspended ? SuspendedTagValue : "running");
            LogAudioDiagnostics("after suspend");

            if (!SuspendRequested && MixerSuspended)
                Resume();
        }

        /* drained is false when active FMOD calls outlasted the drain timeout */
        private void SuspendMixer(bool drained)
        {
            try
            {
                /* A suspended mixer or a paused master group advances no event, so a
                   STOPPED callback still owed when the mixer stops is delivered only after
                   the next resume. The dialogue queue advances one entry per callback and
                   quieter mode is refcounted, so a late delivery stalls the queue and
                   leaves the game quieter. The first pass delivers the owed callbacks, the
                   second executes the start() calls those callbacks queue in turn. */
                if (_system.hasHandle())
                {
                    // WORKAROUND(WA-FMOD-0002): Studio flushCommands can hang while Android backgrounds the app
                    /* flushCommands waits for the Studio update thread, which can hang in the
                       platform audio service, so the caller waits for it only for a bounded time.
                       On timeout the mixer is left running and the worker stays inside FMOD.
                       An undrained call may itself be stuck there, and the drain has already
                       spent its timeout, so the flush then gets only a short wait. */
                    int flushTimeoutMs = drained ? GHConstants.FmodSuspendFlushTimeoutMs : GHConstants.FmodSuspendFlushAfterDrainTimeoutMs;
                    Task flushTask = Task.Run(() =>
                    {
                        for (int i = 0; i < GHConstants.FmodSuspendFlushPasses; i++)
                            _system.flushCommands();
                    });
                    if (!flushTask.Wait(flushTimeoutMs))
                    {
                        GHApp.MaybeWriteGHLog("FmodService.Suspend: flushCommands did not finish in " + flushTimeoutMs + " ms" + (drained ? "" : " after an undrained call") + "; mixer left running.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        return;
                    }
                    GHApp.MaybeWriteGHLog("FmodService.Suspend: flushCommands completed", true, GHConstants.SentryGnollHackGeneralCategoryName);
                }

                if (_coresystem.hasHandle())
                {
                    if (UseMasterPauseForSuspend)
                    {
                        GHApp.MaybeWriteGHLog("FmodService.Suspend: pausing master channel group", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        RESULT res = _coresystem.getMasterChannelGroup(out ChannelGroup masterChannelGroup);
                        if (res == RESULT.OK)
                            res = masterChannelGroup.setPaused(true);
                        if (res == RESULT.OK)
                        {
                            MixerSuspended = true;
                            GHApp.MaybeWriteGHLog("FmodService.Suspend: master channel group paused.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                        else
                        {
                            GHApp.MaybeWriteGHLog($"FmodService.Suspend: pausing master channel group failed with result {res}", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                    else
                    {
                        GHApp.MaybeWriteGHLog("FmodService.Suspend: calling mixerSuspend", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        RESULT res = _coresystem.mixerSuspend();
                        if (res == RESULT.OK)
                        {
                            MixerSuspended = true;
                            GHApp.MaybeWriteGHLog("FmodService.Suspend: mixer suspended successfully.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                        else
                        {
                            GHApp.MaybeWriteGHLog($"FmodService.Suspend: mixerSuspend failed with result {res}", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("FmodService.Suspend exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
        }

        public void Resume()
        {
            LogAudioDiagnostics("before resume");
            LogAudioDiagnosticsLater(ResumeDiagnosticsDelayMs + " ms after resume", ResumeDiagnosticsDelayMs);
            SuspendRequested = false;
            if (!Initialized || !MixerSuspended)
                return;

            if (!TryBeginLifecycleTransition())
                return; /* The transition in flight reconciles with SuspendRequested when it ends */

            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, ResumingTagValue);
            bool resumed;
            try
            {
                WaitForActiveCallsToDrain(GHConstants.FmodDrainTimeoutMs, "Resume");
                resumed = ResumeMixer();
                if (resumed)
                    RestartOutputOpenedInBackground();
            }
            finally
            {
                EndLifecycleTransition();
            }
            GHApp.SetSentryTag(GHConstants.SentryTagFmodMixer, MixerSuspended ? SuspendedTagValue : "running");

            /* Any mute change made while the mixer was suspended was refused
               by TryEnterFmodMonitor(); apply it now that FMOD is back. */
            if (resumed)
                GHApp.RetryMuteStateIfDirty();

            if (SuspendRequested && !MixerSuspended)
                Suspend();
        }

        private bool ResumeMixer()
        {
            try
            {
                if (_coresystem.hasHandle())
                {
                    RESULT res;
                    if (UseMasterPauseForSuspend)
                    {
                        res = _coresystem.getMasterChannelGroup(out ChannelGroup masterChannelGroup);
                        if (res == RESULT.OK)
                            res = masterChannelGroup.setPaused(false);
                    }
                    else
                    {
                        res = _coresystem.mixerResume();
                    }

                    if (res == RESULT.OK)
                    {
                        MixerSuspended = false;
                        GHApp.MaybeWriteGHLog(UseMasterPauseForSuspend ? "FmodService.Resume: master channel group unpaused." : "FmodService.Resume: mixer resumed successfully.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                        return true;
                    }
                    else
                    {
                        GHApp.MaybeWriteGHLog($"FmodService.Resume: {(UseMasterPauseForSuspend ? "unpausing master channel group" : "mixerResume")} failed with result {res}", true, GHConstants.SentryGnollHackGeneralCategoryName);
                    }
                }
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("FmodService.Resume exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
            return false;
        }

        // WORKAROUND(WA-FMOD-0003): an output opened while Android has the app in the background can stay inaudible
        /* Runs inside the resume transition. setDriver after initialization shuts the driver down
           and starts it again. */
        private void RestartOutputOpenedInBackground()
        {
            if (Interlocked.Exchange(ref _outputOpenedInBackground, 0) == 0)
                return;

            try
            {
                if (!_coresystem.hasHandle())
                    return;

                RESULT res = _coresystem.getDriver(out int driver);
                if (res == RESULT.OK)
                {
                    GHApp.MaybeWriteGHLog("FmodService.Resume: output was opened in the background; restarting driver " + driver, true, GHConstants.SentryGnollHackGeneralCategoryName);
                    res = _coresystem.setDriver(driver);
                }
                GHApp.MaybeWriteGHLog("FmodService.Resume: output restart result " + res, true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("FmodService.Resume: output restart exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
            }
        }

        private const int ResumeDiagnosticsDelayMs = 3000;

        /* Logs one line of FMOD's audible state. The parent DSP clock advances only while the
           output device pulls the mixer, and the Studio command queue stall count rises while
           the Studio update thread is stuck. */
        private void LogAudioDiagnostics(string context)
        {
            if (!GHApp.IsDebug && !GHApp.DebugLogMessages)
                return;

            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("FmodService.Diagnostics (").Append(context).Append(") at ").Append(DateTime.UtcNow.ToString("HH:mm:ss.fff"));
                sb.Append(": initialized=").Append(Initialized ? 1 : 0);
                sb.Append(", suspended=").Append(MixerSuspended ? 1 : 0);
                sb.Append(", suspendRequested=").Append(SuspendRequested ? 1 : 0);
                sb.Append(", muted=").Append(GHApp.IsMuted ? 1 : 0);
                sb.Append(", muteDirty=").Append(GHApp.MuteStateDirty ? 1 : 0);

                if (!TryEnterFmodForBanks())
                {
                    sb.Append(", FMOD entry refused");
                    GHApp.MaybeWriteGHLog(sb.ToString(), true, GHConstants.SentryGnollHackGeneralCategoryName, GHApp.IsDebug);
                    return;
                }
                try
                {
                    /* FMOD calls are not made against a suspended mixer */
                    if (MixerSuspended && !UseMasterPauseForSuspend)
                    {
                        sb.Append(", mixer suspended; no FMOD calls made");
                    }
                    else
                    {
                        if (_coresystem.hasHandle())
                        {
                            if (_coresystem.getOutput(out OUTPUTTYPE outputType) == RESULT.OK)
                                sb.Append(", output=").Append(outputType.ToString());
                            if (_coresystem.getSoftwareFormat(out int sampleRate, out _, out _) == RESULT.OK)
                                sb.Append(", rate=").Append(sampleRate);
                            if (_coresystem.getMasterChannelGroup(out ChannelGroup masterChannelGroup) == RESULT.OK)
                            {
                                if (masterChannelGroup.getPaused(out bool paused) == RESULT.OK)
                                    sb.Append(", masterPaused=").Append(paused ? 1 : 0);
                                if (masterChannelGroup.getMute(out bool mute) == RESULT.OK)
                                    sb.Append(", masterMute=").Append(mute ? 1 : 0);
                                if (masterChannelGroup.getDSPClock(out ulong dspClock, out ulong parentClock) == RESULT.OK)
                                    sb.Append(", dspClock=").Append(dspClock).Append(", parentClock=").Append(parentClock);
                            }
                            if (_coresystem.getChannelsPlaying(out int channels, out int realChannels) == RESULT.OK)
                                sb.Append(", channels=").Append(channels).Append('/').Append(realChannels);
                            if (_coresystem.getCPUUsage(out FMOD.CPU_USAGE coreUsage) == RESULT.OK)
                                sb.Append(", dspCpu=").Append(coreUsage.dsp.ToString("F1"));
                            if (_coresystem.getDriver(out int driver) == RESULT.OK)
                                sb.Append(", driver=").Append(driver);
                            sb.Append(", underruns=").Append(Interlocked.CompareExchange(ref _outputUnderrunCount, 0, 0));
                        }
                        if (_system.hasHandle())
                        {
                            if (_system.getBankCount(out int bankCount) == RESULT.OK)
                                sb.Append(", banks=").Append(bankCount);
                            if (_system.getBufferUsage(out FMOD.Studio.BUFFER_USAGE bufferUsage) == RESULT.OK)
                                sb.Append(", commandQueue=").Append(bufferUsage.studiocommandqueue.currentusage).Append('/').Append(bufferUsage.studiocommandqueue.capacity)
                                  .Append(", commandQueueStalls=").Append(bufferUsage.studiocommandqueue.stallcount);
                            if (_system.getCPUUsage(out FMOD.Studio.CPU_USAGE studioUsage, out FMOD.CPU_USAGE _) == RESULT.OK)
                                sb.Append(", studioUpdateCpu=").Append(studioUsage.update.ToString("F1"));
                        }
                    }
                }
                finally
                {
                    ExitFmodMonitor();
                }
                GHApp.MaybeWriteGHLog(sb.ToString(), true, GHConstants.SentryGnollHackGeneralCategoryName, GHApp.IsDebug);
            }
            catch (Exception ex)
            {
                GHApp.MaybeWriteGHLog("FmodService.Diagnostics (" + context + ") exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName, GHApp.IsDebug);
            }
        }

        private void LogAudioDiagnosticsLater(string context, int delayMs)
        {
            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delayMs);
                    LogAudioDiagnostics(context);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("FmodService.Diagnostics (" + context + ") exception: " + ex.Message, true, GHConstants.SentryGnollHackGeneralCategoryName);
                }
            });
        }

        private void SetAudioSessionSettings(double rate, double blockSize)
        {
#if __IOS__ || (GNH_MAUI && IOS)
            AVAudioSession si = AVAudioSession.SharedInstance();
            if (si != null)
            {
                GHApp.MaybeWriteGHLog("SetAudioSessionSettings: rate is " + rate + ", blockSize is " + blockSize);
                try
                {
                    NSError audioSessionError;
                    double bufferDuration = blockSize / rate;
                    si.SetPreferredIOBufferDuration(bufferDuration, out audioSessionError);
                    si.SetPreferredSampleRate(rate, out audioSessionError);
                    si.SetCategory(AVAudioSessionCategory.Ambient);
                    si.SetActive(true);
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("Exception occurred with AVAudioSession: " + ex.Message);
                }
            }
#endif
        }


        public void UnloadBanks(sound_bank_loading_type loadingType)
        {
            if (!EnterFmodForBanksWaiting())
            {
                /* Nothing to report when FMOD is simply down */
                if (Initialized)
                    GHApp.MaybeWriteGHLog("FmodService.UnloadBanks: FMOD entry refused; banks of type " + loadingType.ToString() + " not unloaded.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }
            try
            {
                try
                {
                    int subType = (int)loadingType;
                    RESULT res;
                    List<LoadedBank> unloadedBanks = new List<LoadedBank>();
                    lock (_banksLock)
                    {
                        for (int i = _banks.Count - 1; i >= 0; i--)
                        {
                            if (_banks[i].SubType == subType)
                            {
                                unloadedBanks.Add(_banks[i]);
                                _banks.RemoveAt(i);
                            }
                        }
                    }
                    foreach (LoadedBank loadedBank in unloadedBanks)
                    {
                        res = loadedBank.Bank.unload();
                        loadedBank.Bank.clearHandle();
                    }
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("Unload Banks: "+ ex.Message);
                }
            }
            finally
            {
                ExitFmodMonitor();
            }

            //RESULT res;
            ////res = _system.unloadAll();
            //foreach(var loadedBank in _banks)
            //{
            //    res = loadedBank.Bank.unload();
            //    loadedBank.Bank.clearHandle();
            //}
            //_banks.Clear();
        }

        public void LoadBanks(sound_bank_loading_type loadingType)
        {
            try
            {
                int subType = (int)loadingType;
                RESULT res;
                foreach (LoadableBank loadableBank in _loadableSoundBanks)
                {
                    if (loadableBank.SubType == subType)
                    {
                        if (loadableBank.ReadToMemory)
                        {
                            if (loadableBank.ByteBuffer != null)
                            {
                                /* Entered per bank, so a transition waits for one bank at most */
                                if (!EnterFmodForBanksWaiting())
                                {
                                    if (Initialized)
                                        GHApp.MaybeWriteGHLog("LoadBanks, ReadToMemory: FMOD entry refused; bank skipped, bank_path: " + loadableBank.FullPathName, true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    continue;
                                }
                                try
                                {
                                    Bank tmpbank = new Bank();
                                    res = _system.loadBankMemory(loadableBank.ByteBuffer, LOAD_BANK_FLAGS.NORMAL, out tmpbank);
                                    if (res == RESULT.OK)
                                    {
                                        lock (_banksLock)
                                        {
                                            _banks.Add(new LoadedBank(tmpbank, loadableBank.SubType));
                                        }
                                    }
                                    else
                                        GHApp.MaybeWriteGHLog("LoadBanks, ReadToMemory: Result: " + ((int)res).ToString() + "(" + res.ToString() + ") , bank_path: " + loadableBank.FullPathName);
                                }
                                finally
                                {
                                    ExitFmodMonitor();
                                }
                            }
                        }
                        else
                        {
                            string bank_path = loadableBank.FullPathName;
                            if (loadableBank.IsResource || File.Exists(bank_path))
                            {
                                if (!EnterFmodForBanksWaiting())
                                {
                                    if (Initialized)
                                        GHApp.MaybeWriteGHLog("LoadBanks, Non-ReadToMemory: FMOD entry refused; bank skipped, bank_path: " + bank_path, true, GHConstants.SentryGnollHackGeneralCategoryName);
                                    continue;
                                }
                                try
                                {
                                    Bank tmpbank = new Bank();
                                    res = _system.loadBankFile(bank_path, LOAD_BANK_FLAGS.NORMAL, out tmpbank);
                                    if (res == RESULT.OK)
                                    {
                                        lock (_banksLock)
                                        {
                                            _banks.Add(new LoadedBank(tmpbank, loadableBank.SubType));
                                        }
                                    }
                                    else
                                        GHApp.MaybeWriteGHLog("LoadBanks, Non-ReadToMemory: Result: " + ((int)res).ToString() + "(" + res.ToString() + ") , bank_path: " + bank_path);
                                }
                                finally
                                {
                                    ExitFmodMonitor();
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex) 
            {
                GHApp.MaybeWriteGHLog("LoadBanks: " + ex.Message);
            }
        }

        private readonly List<LoadableBank> _loadableSoundBanks = new List<LoadableBank>();

        public void ClearLoadableSoundBanks()
        {
            _loadableSoundBanks.Clear();
        }


        public async Task AddLoadableSoundBank(string fullfilepath, int subType, bool isResource, bool readToMemory)
        {
            byte[] data = null;
            if (readToMemory)
            {
                try
                {
                    if (isResource)
                    {
#if __IOS__
                        using(FileStream fs = File.OpenRead(fullfilepath))
#elif __ANDROID__
                        AssetManager assets = MainActivity.StaticAssets;
                        using (Stream fs = assets.Open(fullfilepath))
#elif WINDOWS
                        using Stream fs = await FileSystem.Current.OpenAppPackageFileAsync(fullfilepath);
#else
                        using (FileStream fs = File.OpenRead(fullfilepath))
#endif
                        {
                            using (var ms = new MemoryStream())
                            {
                                try
                                {
                                    await fs.CopyToAsync(ms);
                                    data = ms.ToArray();
                                }
                                catch (Exception ex)
                                {
                                    GHApp.MaybeWriteGHLog("AddLoadableSoundBank, MemoryStream: Path: " + fullfilepath + ", Exception: " + ex.Message);  ;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (File.Exists(fullfilepath))
                        {
                            using (FileStream fs = File.OpenRead(fullfilepath))
                            {
                                using (BinaryReader br = new BinaryReader(fs))
                                {
                                    long length = fs.Length;
                                    data = br.ReadBytes((int)length);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    GHApp.MaybeWriteGHLog("AddLoadableSoundBank: Path: " + fullfilepath + ", Exception: " + ex.Message); ;
                }
            }
            _loadableSoundBanks.Add(new LoadableBank(fullfilepath, subType, isResource, readToMemory, data));
        }

        public void LoadIntroSoundBank()
        {
            LoadBanks(sound_bank_loading_type.Intro);
        }

        public void UnloadIntroSoundBank()
        {
            UnloadBanks(sound_bank_loading_type.Intro);
        }

        public void PlayTestSound()
        {
            if (!TryEnterFmodMonitor())
                return;
            try
            {
                string eventPath = "event:/Music/Main Screen/Splash";
                EventDescription eventDescription;
                RESULT res = _system.getEvent(eventPath, out eventDescription);
                EventInstance testEventInstance;
                res = eventDescription.createInstance(out testEventInstance);
                _testEventInstance = testEventInstance;
                res = _testEventInstance.Value.setVolume(1.0f);
                res = _testEventInstance.Value.start();
                res = _system.update();
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public void StopTestSound()
        {
            if (!TryEnterFmodMonitor())
                return;
            try
            {
                if (_testEventInstance.HasValue)
                {
                    var res = _testEventInstance.Value.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    res = _system.update();
                }
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        //public readonly object _eventInstanceLock = new object();
        /* Modified from the game thread */
        public List<GHSoundInstance> musicInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> immediateInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> longImmediateInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> levelAmbientInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> environmentAmbientInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> occupationAmbientInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> effectAmbientInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> ambientList = new List<GHSoundInstance>();

        /* Sound-source deletes that arrived while every FMOD entry was refused */
        private readonly ConcurrentQueue<UInt64> _pendingAmbientDeletes = new ConcurrentQueue<UInt64>();

        /* Modified from the UI thread */
        public List<GHSoundInstance> uiMusicInstances = new List<GHSoundInstance>();
        public List<GHSoundInstance> uiInstances = new List<GHSoundInstance>();

        public void ReleaseAllGameSoundInstances(bool doUpdate = true)
        {
            if (!EnterFmodForBanksWaiting())
            {
                if (Initialized)
                    GHApp.MaybeWriteGHLog("FmodService.ReleaseAllGameSoundInstances: FMOD entry refused; instances not released.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }
            try
            {
                ReleaseAllGameSoundInstancesCore(doUpdate);
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        private void ReleaseAllGameSoundInstancesCore(bool doUpdate)
        {
            List<GHSoundInstance>[] listoflists =
            {
                musicInstances, immediateInstances, longImmediateInstances, levelAmbientInstances,
                environmentAmbientInstances, occupationAmbientInstances, effectAmbientInstances, ambientList
            };

            //lock (_eventInstanceLock)
            {
                foreach (List<GHSoundInstance> list in listoflists)
                {
                    foreach (GHSoundInstance instance in list)
                    {
                        if (!instance.stopped)
                            instance.instance.stop(STOP_MODE.IMMEDIATE);
                        instance.instance.release();
                    }
                    list.Clear();
                }
            }
            if (doUpdate)
            {
                _ = _system.update();
            }
        }

        public void ReleaseAllUISoundInstances(bool doUpdate = true)
        {
            if (!EnterFmodForBanksWaiting())
            {
                if (Initialized)
                    GHApp.MaybeWriteGHLog("FmodService.ReleaseAllUISoundInstances: FMOD entry refused; instances not released.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }
            try
            {
                ReleaseAllUISoundInstancesCore(doUpdate);
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        /* Called directly by ShutdownFmod, which owns the transition */
        private void ReleaseAllUISoundInstancesCore(bool doUpdate)
        {
            List<GHSoundInstance>[] listoflists =
            {
                uiMusicInstances, uiInstances
            };

            //lock (_eventInstanceLock)
            {
                foreach (List<GHSoundInstance> list in listoflists)
                {
                    foreach (GHSoundInstance instance in list)
                    {
                        if (!instance.stopped)
                            instance.instance.stop(STOP_MODE.IMMEDIATE);
                        instance.instance.release();
                    }
                    list.Clear();
                }
            }
            if (doUpdate)
            {
                _ = _system.update();
            }
        }

        /* FMOD stores the marshalled function pointer, so the delegate must outlive
           every event instance it is set on. */
        private static readonly EVENT_CALLBACK _uiEventCallback = GNHUIEventCallback;
        private static readonly EVENT_CALLBACK _immediateEventCallback = GNHImmediateEventCallback;
        private static readonly EVENT_CALLBACK _dialogueEventCallback = GNHDialogueEventCallback;

        /* Returns to UI thread */
        public static RESULT GNHUIEventCallback(EVENT_CALLBACK_TYPE type, IntPtr _event, IntPtr parameters)
        {
            FmodService service = _latestService;

            if (service == null)
                return RESULT.ERR_UNSUPPORTED;

            EventInstance instance = new FMOD.Studio.EventInstance(_event);

            if (type == EVENT_CALLBACK_TYPE.STOPPED || type == EVENT_CALLBACK_TYPE.START_FAILED)
            {
                for (int i = 0; i < GHConstants.MaxUISoundInstances; i++)
                {
                    if (i >= service.uiInstances.Count)
                        break;

                    if (service.uiInstances[i].instance.handle == instance.handle)
                    {
                        service.uiInstances[i].stopped = true;
                        return RESULT.OK;
                    }
                }
            }
            return RESULT.OK;
        }

        /* Returns to game thread */
        public static RESULT GNHImmediateEventCallback(EVENT_CALLBACK_TYPE type, IntPtr _event, IntPtr parameters)
        {
            FmodService service = _latestService;

            if (service == null)
                return RESULT.ERR_UNSUPPORTED;

            EventInstance instance = new FMOD.Studio.EventInstance(_event);

            if (type == EVENT_CALLBACK_TYPE.STOPPED || type == EVENT_CALLBACK_TYPE.START_FAILED)
            {
                //lock (service._eventInstanceLock)
                {
                    for (int i = 0; i < GHConstants.MaxNormalImmediateSoundInstances; i++)
                    {
                        if (i >= service.immediateInstances.Count)
                            break;

                        if (service.immediateInstances[i].instance.handle == instance.handle)
                        {
                            service.immediateInstances[i].stopped = true;
                            return RESULT.OK;
                        }
                    }
                    for (int i = 0; i < GHConstants.MaxLongImmediateSoundInstances; i++)
                    {
                        if (i >= service.longImmediateInstances.Count)
                            break;

                        if (service.longImmediateInstances[i].instance.handle == instance.handle)
                        {
                            service.longImmediateInstances[i].stopped = true;
                            return RESULT.OK;
                        }
                    }
                }
            }
            return RESULT.OK;
        }

        /* Returns to game thread */
        public static RESULT GNHDialogueEventCallback(EVENT_CALLBACK_TYPE type, IntPtr _event, IntPtr parameters)
        {
            RESULT result;
            FmodService service = _latestService;
            EventInstance instance = new FMOD.Studio.EventInstance(_event);
            if (service == null)
                return RESULT.ERR_UNSUPPORTED;

            if (type == EVENT_CALLBACK_TYPE.STOPPED || type == EVENT_CALLBACK_TYPE.START_FAILED)
            {
                //lock (service._eventInstanceLock)
                {
                    for (int i = 0; i < GHConstants.MaxNormalImmediateSoundInstances; i++)
                    {
                        if (i >= service.immediateInstances.Count)
                            break;

                        if (service.immediateInstances[i].instance.handle == instance.handle)
                        {
                            service.immediateInstances[i].stopped = true;
                            if (service.immediateInstances[i].sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                            {
                                for (int j = i - 1; j >= 0; j--)
                                {
                                    if (service.immediateInstances[j].queued)
                                    {
                                        service.immediateInstances[j].queued = false;
                                        result = service.immediateInstances[j].instance.start();
                                        return RESULT.OK;
                                    }
                                }
                                service.SetQuieterMode(false);
                                break;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                    for (int i = 0; i < GHConstants.MaxLongImmediateSoundInstances; i++)
                    {
                        if (i >= service.longImmediateInstances.Count)
                            break;

                        if (service.longImmediateInstances[i].instance.handle == instance.handle)
                        {
                            service.longImmediateInstances[i].stopped = true;
                            if (service.longImmediateInstances[i].sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                            {
                                for (int j = i - 1; j >= 0; j--)
                                {
                                    if (service.longImmediateInstances[j].queued)
                                    {
                                        service.longImmediateInstances[j].queued = false;
                                        result = service.longImmediateInstances[j].instance.start();
                                        return RESULT.OK;
                                    }
                                }
                                service.SetQuieterMode(false);
                                break;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                }
            }
            return RESULT.OK;
        }

        /* Called from UI thread, no need for locking */
        public int PlayUISound(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                EventDescription eventDescription;
                RESULT res = _system.getEvent(eventPath, out eventDescription);
                if (res != RESULT.OK)
                    return (int)res;
                EventInstance eventInstance;
                res = eventDescription.createInstance(out eventInstance);
                if (res != RESULT.OK)
                    return (int)res;

                res = eventInstance.setCallback(_uiEventCallback, EVENT_CALLBACK_TYPE.STOPPED | EVENT_CALLBACK_TYPE.START_FAILED);
                if (res != RESULT.OK)
                    return (int)res;
                res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * GeneralVolume * _uiVolume)));
                if (res != RESULT.OK)
                    return (int)res;

                GHSoundInstance ghinstance = new GHSoundInstance();
                ghinstance.instance = eventInstance;
                ghinstance.ghsound = ghsound;
                ghinstance.normalEventVolume = eventVolume;
                ghinstance.normalSoundVolume = soundVolume;
                ghinstance.sound_type = immediate_sound_types.IMMEDIATE_SOUND_UI;
                ghinstance.dialogue_mid = 0;
                ghinstance.queued = false;
                ghinstance.stopped = false;
                uiInstances.Insert(0, ghinstance);

                if (uiInstances.Count > GHConstants.MaxUISoundInstances)
                {
                    GHSoundInstance ghsi = uiInstances[uiInstances.Count - 1];
                    if (ghsi != null)
                    {
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        ghsi.instance.release();
                    }
                    uiInstances.RemoveAt(uiInstances.Count - 1);
                }

                res = eventInstance.start();
                if (res != RESULT.OK)
                    return (int)res;
                res = _system.update();
                if (res != RESULT.OK)
                    return (int)res;

                return 0;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        /* Called from game thread */
        public int PlayImmediateSound(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume, string[] parameterNames, float[] parameterValues, int arraysize, int sound_type, int play_group, uint dialogue_mid, uint play_flags)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                bool queue_sound = false;
                //lock (_eventInstanceLock)
                {
                    /* Decline to play if no play play_flag is set and the sound is playing */
                    if ((play_flags & (uint)sound_play_flags.PLAY_FLAGS_NO_PLAY_IF_ALREADY_PLAYING_OR_QUEUED) != 0)
                    {
                        List<GHSoundInstance> soundlist = play_group == (uint)sound_play_groups.SOUND_PLAY_GROUP_LONG ? longImmediateInstances : immediateInstances;
                        bool include_playing = (play_flags & (uint)sound_play_flags.PLAY_FLAGS_NO_PLAY_IF_ALREADY_PLAYING) != 0;
                        bool include_queued = (play_flags & (uint)sound_play_flags.PLAY_FLAGS_NO_PLAY_IF_ALREADY_QUEUED) != 0;
                        foreach (GHSoundInstance ghsi in soundlist)
                        {
                            if (!ghsi.stopped && ghsi.normalSoundVolume > 0.0f && ghsi.ghsound == ghsound
                                && ghsi.dialogue_mid == dialogue_mid && (int)ghsi.sound_type == sound_type
                                && ((include_queued && ghsi.queued) || (include_playing && !ghsi.queued)))
                            {
                                return 0;
                            }
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = (immediate_sound_types)sound_type;
                    ghinstance.dialogue_mid = dialogue_mid;
                    ghinstance.queued = false;
                    ghinstance.stopped = false;

                    float relevant_volume = sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_UI ? _gameUiVolume : sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE ? _dialogueVolume : _effectsVolume;

                    if (play_group == (int)sound_play_groups.SOUND_PLAY_GROUP_LONG)
                    {
                        queue_sound = false;
                        for (int j = 0; j < longImmediateInstances.Count; j++)
                        {
                            if (sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE && longImmediateInstances[j].sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE && !longImmediateInstances[j].stopped)
                            {
                                queue_sound = true;
                                break;
                            }
                        }
                        longImmediateInstances.Insert(0, ghinstance);

                        if (sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                            res = longImmediateInstances[0].instance.setCallback(_dialogueEventCallback, EVENT_CALLBACK_TYPE.STOPPED | EVENT_CALLBACK_TYPE.START_FAILED);
                        else
                            res = longImmediateInstances[0].instance.setCallback(_immediateEventCallback, EVENT_CALLBACK_TYPE.STOPPED | EVENT_CALLBACK_TYPE.START_FAILED);

                        /* Fallback if queued for too long */
                        if (longImmediateInstances.Count >= GHConstants.MaxLongImmediateSoundInstances && longImmediateInstances[GHConstants.MaxLongImmediateSoundInstances - 1] != null && longImmediateInstances[GHConstants.MaxLongImmediateSoundInstances - 1].queued && !longImmediateInstances[GHConstants.MaxLongImmediateSoundInstances - 1].stopped)
                        {
                            longImmediateInstances[GHConstants.MaxLongImmediateSoundInstances - 1].queued = false;
                            res = longImmediateInstances[GHConstants.MaxLongImmediateSoundInstances - 1].instance.start();
                        }
                    }
                    else
                    {
                        queue_sound = false;
                        for (int j = 0; j < immediateInstances.Count; j++)
                        {
                            if (sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE && immediateInstances[j].sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE && !immediateInstances[j].stopped)
                            {
                                queue_sound = true;
                                break;
                            }
                        }

                        immediateInstances.Insert(0, ghinstance);

                        if (sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                            res = immediateInstances[0].instance.setCallback(_dialogueEventCallback, EVENT_CALLBACK_TYPE.STOPPED | EVENT_CALLBACK_TYPE.START_FAILED);
                        else
                            res = immediateInstances[0].instance.setCallback(_immediateEventCallback, EVENT_CALLBACK_TYPE.STOPPED | EVENT_CALLBACK_TYPE.START_FAILED);

                        /* Fallback if queued for too long */
                        if (immediateInstances.Count >= GHConstants.MaxNormalImmediateSoundInstances && immediateInstances[GHConstants.MaxNormalImmediateSoundInstances - 1] != null && immediateInstances[GHConstants.MaxNormalImmediateSoundInstances - 1].queued && !immediateInstances[GHConstants.MaxNormalImmediateSoundInstances - 1].stopped)
                        {
                            immediateInstances[GHConstants.MaxNormalImmediateSoundInstances - 1].queued = false;
                            res = immediateInstances[GHConstants.MaxNormalImmediateSoundInstances - 1].instance.start(); ;
                        }
                    }

                    ghinstance.queued = queue_sound;

                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * GeneralVolume * relevant_volume)));
                    for (int i = 0; i < arraysize; i++)
                    {
                        if (i < parameterNames.Length && i < parameterValues.Length)
                        {
                            string str = parameterNames[i];
                            if (str != null && str != "")
                                eventInstance.setParameterByName(str, parameterValues[i]);
                            else
                                break;
                        }
                    }

                    if (play_group == (int)sound_play_groups.SOUND_PLAY_GROUP_LONG)
                    {
                        if (longImmediateInstances.Count > GHConstants.MaxLongImmediateSoundInstances)
                        {
                            GHSoundInstance ghsi = longImmediateInstances[longImmediateInstances.Count - 1];
                            if (ghsi != null)
                            {
                                if (ghsi.stopped == false)
                                {
                                    ghsi.stopped = true;
                                    ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                                }
                                ghsi.instance.release();
                            }
                            longImmediateInstances.RemoveAt(longImmediateInstances.Count - 1);
                        }
                    }
                    else
                    {
                        if (immediateInstances.Count > GHConstants.MaxNormalImmediateSoundInstances)
                        {
                            GHSoundInstance ghsi = immediateInstances[immediateInstances.Count - 1];
                            if (ghsi != null)
                            {
                                if (ghsi.stopped == false)
                                {
                                    ghsi.stopped = true;
                                    ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                                }
                                ghsi.instance.release();
                            }
                            immediateInstances.RemoveAt(immediateInstances.Count - 1);
                        }
                    }

                }

                if (!queue_sound)
                {
                    if (sound_type == (int)immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                        SetQuieterMode(true);
                    res = eventInstance.start();
                }

                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public void StopAllUISounds()
        {
            if (!TryEnterFmodMonitor())
                return;
            try
            {
                foreach (GHSoundInstance ghsi in uiInstances)
                {
                    if (ghsi.stopped == false)
                    {
                        ghsi.stopped = true;
                        ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    }
                    ghsi.instance.release();
                }
                uiInstances.Clear();

                foreach (GHSoundInstance ghsi in uiMusicInstances)
                {
                    if (ghsi.stopped == false)
                    {
                        ghsi.stopped = true;
                        ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    }
                    ghsi.instance.release();
                }
                uiMusicInstances.Clear();
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int StopAllGameSounds(ulong flags, uint dialogue_mid)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res = 0;
                if (flags == 0)
                    flags = (ulong)StopSoundFlags.All;

                bool only_mid = (flags & (ulong)StopSoundFlags.OnlyDialogueMid) != 0;
                //lock (_eventInstanceLock)
                {
                    if ((flags & (ulong)StopSoundFlags.ImmediateNormal) != 0)
                    {
                        foreach (GHSoundInstance ghsi in immediateInstances)
                        {
                            if (!only_mid || (only_mid && dialogue_mid == ghsi.dialogue_mid))
                            {
                                if (ghsi.stopped == false)
                                {
                                    ghsi.stopped = true;
                                    ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                                    if (ghsi.sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                                        SetQuieterMode(false);
                                }
                                ghsi.instance.release();
                            }
                        }

                        for (int i = immediateInstances.Count - 1; i >= 0; i--)
                        {
                            if (immediateInstances[i].stopped)
                                immediateInstances.RemoveAt(i);
                        }
                        immediateInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.ImmediateLong) != 0)
                    {
                        foreach (GHSoundInstance ghsi in longImmediateInstances)
                        {
                            if (!only_mid || (only_mid && dialogue_mid == ghsi.dialogue_mid))
                            {
                                if (ghsi.stopped == false)
                                {
                                    ghsi.stopped = true;
                                    ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                                    if (ghsi.sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE)
                                        SetQuieterMode(false);
                                }
                                ghsi.instance.release();
                            }
                        }
                        for (int i = longImmediateInstances.Count - 1; i >= 0; i--)
                        {
                            if (longImmediateInstances[i].stopped)
                                longImmediateInstances.RemoveAt(i);
                        }
                        longImmediateInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.Music) != 0)
                    {
                        foreach (GHSoundInstance ghsi in musicInstances)
                        {
                            if (ghsi.stopped == false)
                            {
                                ghsi.stopped = true;
                                ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            }
                            ghsi.instance.release();
                        }
                        musicInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.LevelAmbient) != 0)
                    {
                        foreach (GHSoundInstance ghsi in levelAmbientInstances)
                        {
                            if (ghsi.stopped == false)
                            {
                                ghsi.stopped = true;
                                ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            }
                            ghsi.instance.release();
                        }
                        levelAmbientInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.EnvironmentAmbient) != 0)
                    {
                        foreach (GHSoundInstance ghsi in environmentAmbientInstances)
                        {
                            if (ghsi.stopped == false)
                            {
                                ghsi.stopped = true;
                                ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            }
                            ghsi.instance.release();
                        }
                        environmentAmbientInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.OccupationAmbient) != 0)
                    {
                        foreach (GHSoundInstance ghsi in occupationAmbientInstances)
                        {
                            if (ghsi.stopped == false)
                            {
                                ghsi.stopped = true;
                                ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            }
                            ghsi.instance.release();
                        }
                        occupationAmbientInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.EffectAmbient) != 0)
                    {
                        foreach (GHSoundInstance ghsi in effectAmbientInstances)
                        {
                            if (ghsi.stopped == false)
                            {
                                ghsi.stopped = true;
                                ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            }
                            ghsi.instance.release();
                        }
                        effectAmbientInstances.Clear();
                    }

                    if ((flags & (ulong)StopSoundFlags.SoundSources) != 0)
                    {
                        foreach (GHSoundInstance ghsi in ambientList)
                        {
                            if (!only_mid || (only_mid && dialogue_mid == ghsi.dialogue_mid))
                            {
                                if (!ghsi.stopped && ghsi.normalSoundVolume > 0.0f)
                                {
                                    SetAmbientSoundVolume(ghsi.guid, 0.0f);
                                }
                            }
                        }
                    }
                }

                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int PlayUIMusic(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            return PlayMusicCore(uiMusicInstances, ghsound, eventPath, bankid, eventVolume, soundVolume);
        }

        public int PlayMusic(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            return PlayMusicCore(musicInstances, ghsound, eventPath, bankid, eventVolume, soundVolume);
        }

        private int PlayMusicCore(List<GHSoundInstance> musicList, int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                //lock (_eventInstanceLock)
                {
                    if (musicList.Count > 0 && musicList[0].ghsound == ghsound && musicList[0].stopped == false)
                        return (int)RESULT.OK;

                    if (musicList.Count > 0)
                    {
                        if (musicList[0].stopped == false)
                        {
                            musicList[0].stopped = true;
                            musicList[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;

                    musicList.Insert(0, ghinstance);
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * GeneralVolume * MusicVolume * ModeVolume)));

                    if (musicList.Count >= 2)
                    {
                        GHSoundInstance ghsi = musicList[musicList.Count - 1];
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        musicList.RemoveAt(musicList.Count - 1);
                    }
                }
                res = eventInstance.start();
                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int PlayLevelAmbient(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                //lock (_eventInstanceLock)
                {
                    if (ghsound <= 0)
                    {
                        if (levelAmbientInstances.Count > 0 && levelAmbientInstances[0].stopped == false)
                        {
                            /* Stop ambient sound */
                            levelAmbientInstances[0].stopped = true;
                            res = levelAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            if (res != RESULT.OK)
                                return (int)res;
                            res = _system.update();
                            return (int)res;
                        }

                        /* Nothing to do */
                        return (int)RESULT.OK;
                    }

                    /* Check if the ambient is the same as before */
                    if (levelAmbientInstances.Count > 0 && levelAmbientInstances[0].ghsound == ghsound && levelAmbientInstances[0].stopped == false)
                    {
                        /* Check if the volume is different */
                        if (levelAmbientInstances[0].normalSoundVolume != soundVolume)
                        {
                            res = levelAmbientInstances[0].instance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * GeneralVolume * _ambientVolume * ModeVolume)));
                            levelAmbientInstances[0].normalSoundVolume = soundVolume;
                            res = _system.update();
                            return (int)res;
                        }
                        return (int)RESULT.OK;
                    }

                    /* Different ambient; stop the previous one */
                    if (levelAmbientInstances.Count > 0)
                    {
                        if (levelAmbientInstances[0].stopped == false)
                        {
                            levelAmbientInstances[0].stopped = true;
                            levelAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;

                    levelAmbientInstances.Insert(0, ghinstance);
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));

                    if (levelAmbientInstances.Count >= 2)
                    {
                        GHSoundInstance ghsi = levelAmbientInstances[levelAmbientInstances.Count - 1];
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        levelAmbientInstances.RemoveAt(levelAmbientInstances.Count - 1);
                    }
                }

                res = eventInstance.start();
                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int PlayEnvironmentAmbient(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                //lock (_eventInstanceLock)
                {
                    if (ghsound <= 0)
                    {
                        if (environmentAmbientInstances.Count > 0 && environmentAmbientInstances[0].stopped == false)
                        {
                            /* Stop ambient sound */
                            environmentAmbientInstances[0].stopped = true;
                            res = environmentAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            if (res != RESULT.OK)
                                return (int)res;
                            res = _system.update();
                            return (int)res;
                        }

                        /* Nothing to do */
                        return (int)RESULT.OK;
                    }

                    /* Check if the ambient is the same as before */
                    if (environmentAmbientInstances.Count > 0 && environmentAmbientInstances[0].ghsound == ghsound && environmentAmbientInstances[0].stopped == false)
                    {
                        /* Check if the volume is different */
                        if (environmentAmbientInstances[0].normalSoundVolume != soundVolume)
                        {
                            res = environmentAmbientInstances[0].instance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));
                            environmentAmbientInstances[0].normalSoundVolume = soundVolume;
                            res = _system.update();
                            return (int)res;
                        }
                        return (int)RESULT.OK;
                    }

                    /* Different ambient; stop the previous one */
                    if (environmentAmbientInstances.Count > 0)
                    {
                        if (environmentAmbientInstances[0].stopped == false)
                        {
                            environmentAmbientInstances[0].stopped = true;
                            environmentAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;

                    environmentAmbientInstances.Insert(0, ghinstance);
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));

                    if (environmentAmbientInstances.Count >= 2)
                    {
                        GHSoundInstance ghsi = environmentAmbientInstances[environmentAmbientInstances.Count - 1];
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        environmentAmbientInstances.RemoveAt(environmentAmbientInstances.Count - 1);
                    }
                }

                res = eventInstance.start();
                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int PlayOccupationAmbient(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                //lock (_eventInstanceLock)
                {
                    if (ghsound <= 0)
                    {
                        if (occupationAmbientInstances.Count > 0 && occupationAmbientInstances[0].stopped == false)
                        {
                            /* Stop ambient sound */
                            occupationAmbientInstances[0].stopped = true;
                            res = occupationAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            if (res != RESULT.OK)
                                return (int)res;
                            res = _system.update();
                            return (int)res;
                        }

                        /* Nothing to do */
                        return (int)RESULT.OK;
                    }

                    /* Check if the ambient is the same as before */
                    if (occupationAmbientInstances.Count > 0 && occupationAmbientInstances[0].ghsound == ghsound && occupationAmbientInstances[0].stopped == false)
                    {
                        /* Check if the volume is different */
                        if (occupationAmbientInstances[0].normalSoundVolume != soundVolume)
                        {
                            res = occupationAmbientInstances[0].instance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));
                            occupationAmbientInstances[0].normalSoundVolume = soundVolume;
                            res = _system.update();
                            return (int)res;
                        }
                        return (int)RESULT.OK;
                    }

                    /* Different ambient; stop the previous one */
                    if (occupationAmbientInstances.Count > 0)
                    {
                        if (occupationAmbientInstances[0].stopped == false)
                        {
                            occupationAmbientInstances[0].stopped = true;
                            occupationAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;

                    occupationAmbientInstances.Insert(0, ghinstance);
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));

                    if (occupationAmbientInstances.Count >= 2)
                    {
                        GHSoundInstance ghsi = occupationAmbientInstances[occupationAmbientInstances.Count - 1];
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        occupationAmbientInstances.RemoveAt(occupationAmbientInstances.Count - 1);
                    }
                }

                res = eventInstance.start();
                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int PlayEffectAmbient(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                RESULT res;
                EventInstance eventInstance;
                //lock (_eventInstanceLock)
                {
                    if (ghsound <= 0)
                    {
                        if (effectAmbientInstances.Count > 0 && effectAmbientInstances[0].stopped == false)
                        {
                            /* Stop ambient sound */
                            effectAmbientInstances[0].stopped = true;
                            res = effectAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                            if (res != RESULT.OK)
                                return (int)res;
                            res = _system.update();
                            return (int)res;
                        }

                        /* Nothing to do */
                        return (int)RESULT.OK;
                    }

                    /* Check if the ambient is the same as before */
                    if (effectAmbientInstances.Count > 0 && effectAmbientInstances[0].ghsound == ghsound && effectAmbientInstances[0].stopped == false)
                    {
                        /* Check if the volume is different */
                        if (effectAmbientInstances[0].normalSoundVolume != soundVolume)
                        {
                            res = effectAmbientInstances[0].instance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));
                            effectAmbientInstances[0].normalSoundVolume = soundVolume;
                            res = _system.update();
                            return (int)res;
                        }
                        return (int)RESULT.OK;
                    }

                    /* Different ambient; stop the previous one */
                    if (effectAmbientInstances.Count > 0)
                    {
                        if (effectAmbientInstances[0].stopped == false)
                        {
                            effectAmbientInstances[0].stopped = true;
                            effectAmbientInstances[0].instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                    }

                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    GHSoundInstance ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;

                    effectAmbientInstances.Insert(0, ghinstance);
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));

                    if (effectAmbientInstances.Count >= 2)
                    {
                        GHSoundInstance ghsi = effectAmbientInstances[effectAmbientInstances.Count - 1];
                        if (ghsi.stopped == false)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                        }
                        effectAmbientInstances.RemoveAt(effectAmbientInstances.Count - 1);
                    }
                }

                res = eventInstance.start();
                res = _system.update();
                return (int)res;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }


        public int SetEffectAmbientVolume(float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                /* Check if the ambient is the same as before */
                //lock (_eventInstanceLock)
                {
                    if (effectAmbientInstances.Count > 0 && effectAmbientInstances[0].stopped == false)
                    {
                        RESULT res;
                        /* Check if the volume is different */
                        if (effectAmbientInstances[0].normalSoundVolume != soundVolume)
                        {
                            float eventVolume = effectAmbientInstances[0].normalEventVolume;
                            res = effectAmbientInstances[0].instance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));
                            effectAmbientInstances[0].normalSoundVolume = soundVolume;
                            res = _system.update();
                            return (int)res;
                        }
                        return (int)RESULT.OK;
                    }
                }

                return (int)RESULT.OK;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        private UInt64 _lastAmbientId = 0;

        private UInt64 GetNewAmbientId()
        {
            _lastAmbientId++;
            if (_lastAmbientId == 0)
                _lastAmbientId++;

            return _lastAmbientId;
        }

        public int AddAmbientSound(int ghsound, string eventPath, int bankid, float eventVolume, float soundVolume, out UInt64 soundSourceId)
        {
            if (!TryEnterFmodMonitor())
            {
                soundSourceId = 0;
                return 1;
            }
            try
            {
                DrainPendingAmbientDeletesCore();
                if (eventPath == null || eventPath == "")
                {
                    soundSourceId = 0;
                    return 1;
                }

                RESULT res = RESULT.OK;
                EventInstance eventInstance;
                GHSoundInstance ghinstance;
                //lock (_eventInstanceLock)
                {
                    EventDescription eventDescription;
                    res = _system.getEvent(eventPath, out eventDescription);
                    res = eventDescription.createInstance(out eventInstance);

                    /* Set volume */
                    res = eventInstance.setVolume(Math.Max(0.0f, Math.Min(1.0f, eventVolume * soundVolume * _ambientVolume * GeneralVolume * ModeVolume)));
                    //ambientInstance->setVolume(fmod_volume* event_volume * general_ambient_volume* general_volume);

                    /* Create new GHSoundInstance */
                    ghinstance = new GHSoundInstance();
                    ghinstance.instance = eventInstance;
                    ghinstance.ghsound = ghsound;
                    ghinstance.normalEventVolume = eventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                    ghinstance.sound_type = 0;
                    ghinstance.dialogue_mid = 0;
                    ghinstance.guid = GetNewAmbientId();

                    ambientList.Insert(0, ghinstance);
                }

                /* Play sound */
                res = eventInstance.start();
                res = _system.update();

                soundSourceId = ghinstance.guid;

                return (int)res;

            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        /* The instance must not outlive its engine sound source, so a delete is also made while the mixer
           is suspended, and one refused during a lifecycle transition is queued */
        public int DeleteAmbientSound(UInt64 soundSourceId)
        {
            if (soundSourceId == 0)
                return 1;

            if (!TryEnterFmodMonitor() && !TryEnterFmodForBanks())
            {
                if (!Initialized)
                    return 1;
                _pendingAmbientDeletes.Enqueue(soundSourceId);
                return 0;
            }
            try
            {
                DrainPendingAmbientDeletesCore();
                return DeleteAmbientSoundCore(soundSourceId);
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        /* Called only while an FMOD entry is held */
        private int DeleteAmbientSoundCore(UInt64 soundSourceId)
        {
            bool found = false;
            GHSoundInstance ghinstance = null;
            int listidx = -1;
            //lock (_eventInstanceLock)
            {
                for (int i = 0; i < ambientList.Count; i++)
                {
                    if (ambientList[i].guid == soundSourceId)
                    {
                        found = true;
                        listidx = i;
                        ghinstance = ambientList[i];
                        break;
                    }
                }
                if (!found || ghinstance == null || listidx == -1)
                    return 1;
                ambientList.RemoveAt(listidx);
                if (ghinstance.stopped == false)
                {
                    ghinstance.stopped = true;
                    ghinstance.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                }
            }

            /* While suspended, the stop and release wait in the command buffer for the first update after the resume */
            if (!MixerSuspended)
                _system.update();
            ghinstance.instance.release();
            return 0;
        }

        /* Called only on the engine thread, which alone touches ambientList, while an FMOD entry is held */
        private void DrainPendingAmbientDeletesCore()
        {
            UInt64 pendingId;
            while (_pendingAmbientDeletes.TryDequeue(out pendingId))
                DeleteAmbientSoundCore(pendingId);
        }

        public bool HasPendingAmbientDeletes { get { return !_pendingAmbientDeletes.IsEmpty; } }

        /* Called only on the engine thread */
        public void DrainPendingAmbientDeletes()
        {
            if (_pendingAmbientDeletes.IsEmpty)
                return;
            if (!TryEnterFmodMonitor() && !TryEnterFmodForBanks())
                return;
            try
            {
                DrainPendingAmbientDeletesCore();
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        /* Releases the sound sources and the occupation and effect loops, which only the engine's own calls end */
        public void ReleaseEngineTrackedSoundInstances()
        {
            if (!EnterFmodForBanksWaiting())
            {
                if (Initialized)
                    GHApp.MaybeWriteGHLog("FmodService.ReleaseEngineTrackedSoundInstances: FMOD entry refused; instances not released.", true, GHConstants.SentryGnollHackGeneralCategoryName);
                return;
            }
            int sourceCount = 0;
            int loopCount = 0;
            try
            {
                /* The instances of pending deletes are in ambientList and are released below */
                UInt64 pendingId;
                while (_pendingAmbientDeletes.TryDequeue(out pendingId))
                {
                }

                sourceCount = ambientList.Count;
                List<GHSoundInstance>[] listoflists = { ambientList, occupationAmbientInstances, effectAmbientInstances };
                foreach (List<GHSoundInstance> list in listoflists)
                {
                    foreach (GHSoundInstance ghsi in list)
                    {
                        if (list != ambientList && !ghsi.stopped && ghsi.normalSoundVolume > 0.0f)
                            loopCount++;
                        if (!ghsi.stopped)
                        {
                            ghsi.stopped = true;
                            ghsi.instance.stop(STOP_MODE.IMMEDIATE);
                        }
                        ghsi.instance.release();
                    }
                    list.Clear();
                }

                if (!MixerSuspended)
                    _system.update();
            }
            finally
            {
                ExitFmodMonitor();
            }

            if (sourceCount + loopCount > 0)
                GHApp.MaybeWriteGHLog("FmodService.ReleaseEngineTrackedSoundInstances: released " + sourceCount + " sound-source and " + loopCount + " occupation or effect instance(s).", true, GHConstants.SentryGnollHackGeneralCategoryName);
        }

        public int SetAmbientSoundVolume(UInt64 soundSourceId, float soundVolume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                DrainPendingAmbientDeletesCore();
                if (soundSourceId == 0)
                    return 1;

                if (soundVolume < 0.0f || soundVolume > 1.0f)
                    return 1;

                RESULT res;
                GHSoundInstance ghinstance = null;
                float event_volume;
                //lock (_eventInstanceLock)
                {
                    for (int i = 0; i < ambientList.Count; i++)
                    {
                        if (ambientList[i].guid == soundSourceId)
                        {
                            ghinstance = ambientList[i];
                            break;
                        }
                    }
                    if (ghinstance == null)
                        return 1;
                    event_volume = ghinstance.normalEventVolume;
                    ghinstance.normalSoundVolume = soundVolume;
                }

                float old_volume;
                res = ghinstance.instance.getVolume(out old_volume);
                res = ghinstance.instance.setVolume(event_volume * soundVolume  * _ambientVolume * GeneralVolume * ModeVolume);

                if (old_volume == 0.0f && soundVolume > 0.0f)
                    res = ghinstance.instance.start();
                else if (old_volume > 0.0f && soundVolume == 0.0f)
                    res = ghinstance.instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);

                res = _system.update();

                return 0;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int AdjustGameVolumes(float new_general_volume, float new_general_music_volume, float new_general_ambient_volume, float new_general_dialogue_volume, float new_general_sfx_volume, float new_general_game_ui_volume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                /* No need to set again, since AdjustUIVolumes has been called before, setting GeneralVolume and MusicVolume */
                //GeneralVolume = new_general_volume;
                //MusicVolume = new_general_music_volume;

                _ambientVolume = new_general_ambient_volume;
                _dialogueVolume = new_general_dialogue_volume;
                _effectsVolume = new_general_sfx_volume;
                _gameUiVolume = new_general_game_ui_volume;

                RESULT result;
                //lock (_eventInstanceLock)
                {
                    result = SetGameMusicAndAmbientVolumesWithoutUpdate(new_general_volume, new_general_music_volume, new_general_ambient_volume);
                    result = AdjustImmediateVolumeType(immediateInstances, new_general_volume);
                    result = AdjustImmediateVolumeType(longImmediateInstances, new_general_volume);
                }
                result = _system.update();
                return (int)result;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public int AdjustUIVolumes(float new_general_volume, float new_general_music_volume, float new_general_ui_volume)
        {
            if (!TryEnterFmodMonitor())
                return 1;
            try
            {
                GeneralVolume = new_general_volume;
                MusicVolume = new_general_music_volume;

                _uiVolume = new_general_ui_volume;

                RESULT result;
                result = AdjustVolumeType(uiMusicInstances, new_general_music_volume, ModeVolume, new_general_volume);
                foreach (GHSoundInstance si in uiInstances)
                {
                    if (!si.stopped)
                    {
                        result = si.instance.setVolume(Math.Min(1.0f, si.normalSoundVolume * si.normalEventVolume * _uiVolume * new_general_volume));
                    }
                }
                result = _system.update();
                return (int)result;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public bool ToggleMuteSounds(bool mute)
        {
            if (!TryEnterFmodMonitor())
                return false; /* FMOD APIs must not be called while the mixer is
                                 suspended, so the caller has to defer this. */
            try
            {
                RESULT res = _coresystem.getMasterChannelGroup(out ChannelGroup masterChannelGroup);
                if (res != RESULT.OK)
                    return false;

                GHApp.MaybeWriteGHLog("FmodService.ToggleMuteSounds: calling setMute", true, GHConstants.SentryGnollHackGeneralCategoryName);
                res = masterChannelGroup.setMute(mute);
                return res == RESULT.OK;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        private RESULT AdjustVolumeType(List<GHSoundInstance> soundList, float typeVolume, float modeVolume, float generalVolume)
        {
            RESULT result = RESULT.OK;
            foreach (GHSoundInstance si in soundList)
            {
                if (!si.stopped)
                {
                    result = si.instance.setVolume(Math.Min(1.0f, si.normalSoundVolume * si.normalEventVolume * typeVolume * generalVolume * modeVolume));
                }
            }
            return result;
        }

        private RESULT AdjustImmediateVolumeType(List<GHSoundInstance> soundList, float generalVolume)
        {
            RESULT result = RESULT.OK;
            foreach (GHSoundInstance si in soundList)
            {
                if (!si.stopped)
                {
                    float relevant_volume = si.sound_type == immediate_sound_types.IMMEDIATE_SOUND_UI ? _gameUiVolume : si.sound_type == immediate_sound_types.IMMEDIATE_SOUND_DIALOGUE ? _dialogueVolume : _effectsVolume;
                    result = si.instance.setVolume(Math.Min(1.0f, si.normalSoundVolume * si.normalEventVolume * relevant_volume * generalVolume));
                }
            }
            return result;
        }

        private RESULT SetGameMusicAndAmbientVolumesWithoutUpdate(float generalVolume, float musicVolume, float ambientVolume)
        {
            RESULT result;
            float modeVolume = ModeVolume;
            result = AdjustVolumeType(musicInstances, musicVolume, modeVolume, generalVolume);
            result = AdjustVolumeType(levelAmbientInstances, ambientVolume, modeVolume, generalVolume);
            result = AdjustVolumeType(environmentAmbientInstances, ambientVolume, modeVolume, generalVolume);
            result = AdjustVolumeType(occupationAmbientInstances, ambientVolume, modeVolume, generalVolume);
            result = AdjustVolumeType(effectAmbientInstances, ambientVolume, modeVolume, generalVolume);
            result = AdjustVolumeType(ambientList, ambientVolume, modeVolume, generalVolume);
            return result;
        }

        private int AdjustMusicAndAmbientVolumes()
        {
            RESULT result;
            //lock (_eventInstanceLock)
            {
                result = SetGameMusicAndAmbientVolumesWithoutUpdate(GeneralVolume, MusicVolume, _ambientVolume);
            }
            result = _system.update();
            return (int)result;
        }

        //private int ReadjustAllVolumes()
        //{
        //    return AdjustVolumes(_generalVolume, _musicVolume, _ambientVolume, _dialogueVolume, _effectsVolume, _uiVolume);
        //}

        private const int _maxModeFadeCounter = 10;
        private float ModeVolume
        {
            get { return (_quieterMode ? _quietModeMultiplier : 1.0f) + (_quieterMode ? 1.0f : -1.0f) * (1.0f - _quietModeMultiplier) * (float)(_maxModeFadeCounter - ModeFadeCounter) / _maxModeFadeCounter; }
        }

        //private readonly object _modeFadeLock = new object();
        private int _modeFadeCounter = _maxModeFadeCounter;
        private int ModeFadeCounter { get { return Interlocked.CompareExchange(ref _modeFadeCounter, 0, 0); } set { Interlocked.Exchange(ref _modeFadeCounter, value); } }

        private int _quieterModeRequestNumber = 0;

        public void ResetGameState()
        {
            _quieterModeRequestNumber = 0;
            ModeFadeCounter = _maxModeFadeCounter;
            _soundTasks.Clear();
        }

        public int SetQuieterMode(bool state)
        {
            bool prevState = _quieterModeRequestNumber > 0;
            _quieterModeRequestNumber = _quieterModeRequestNumber + (state ? 1 : -1);
            if (_quieterModeRequestNumber < 0)
                _quieterModeRequestNumber = 0;
            bool newState = _quieterModeRequestNumber > 0;

            //if (_quieterMode == state)
            if (prevState == newState)
                return (int)RESULT.OK;

            _quieterMode = newState; // state;
            ModeFadeCounter = 0;
            _soundTasks.Enqueue(new GHSoundTask(GHSoundTaskType.IncreaseModeFadeCounter));

            //ModeFadeCounter = _maxModeFadeCounter;
            //AdjustMusicAndAmbientVolumes();
            //ModeFadeCounter = 0;
            //Task.Run(() => 
            //{
            //    for (int i = 0; i < _maxModeFadeCounter; i++)
            //    {
            //        //lock (_modeFadeLock)
            //        {
            //            if (ModeFadeCounter >= _maxModeFadeCounter)
            //            {
            //                ModeFadeCounter = _maxModeFadeCounter;
            //                break;
            //            }
            //        }
            //        Interlocked.Increment(ref _modeFadeCounter);
            //        AdjustMusicAndAmbientVolumes();
            //        System.Threading.Thread.Sleep(25);
            //    }
            //});

            return (int)RESULT.OK; // AdjustMusicAndAmbientVolumes();
        }

        enum GHSoundTaskType
        {
            IncreaseModeFadeCounter,
        }

        private class GHSoundTask
        {
            public GHSoundTaskType TaskType;
            public GHSoundTask(GHSoundTaskType taskType)
            {
                TaskType = taskType;
            }
        }

        private ConcurrentQueue<GHSoundTask> _soundTasks = new ConcurrentQueue<GHSoundTask>();
        private ConcurrentQueue<GHSoundTask> _addedSoundTasks = new ConcurrentQueue<GHSoundTask>();

        public void PollTasks()
        {
            if (!TryEnterFmodMonitor())
                return;
            try
            {
                _addedSoundTasks.Clear();
                while (_soundTasks.TryDequeue(out GHSoundTask ghst))
                {
                    switch(ghst.TaskType)
                    {
                        case GHSoundTaskType.IncreaseModeFadeCounter:
                            {
                                int modeFadeCounter = ModeFadeCounter;
                                if (modeFadeCounter < _maxModeFadeCounter)
                                {
                                    modeFadeCounter = Interlocked.Increment(ref _modeFadeCounter);
                                    AdjustMusicAndAmbientVolumes();
                                    if (modeFadeCounter < _maxModeFadeCounter)
                                    {
                                        _addedSoundTasks.Enqueue(new GHSoundTask(GHSoundTaskType.IncreaseModeFadeCounter));
                                    }
                                }
                            }
                            break;
                        default:
                            break;
                    }
                }

                if (_addedSoundTasks.Count > 0)
                {
                    while (_addedSoundTasks.TryDequeue(out GHSoundTask ghst))
                    {
                        _soundTasks.Enqueue(ghst);
                    }
                }
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public uint GetVersionCode()
        {
            uint cachedVersion = _versionCode;
            if (cachedVersion != 0)
                return cachedVersion;

            if (!TryEnterFmodMonitor())
                return 0;
            try
            {
                uint ver = 0;
                RESULT res = _coresystem.getVersion(out ver);
                if (res != RESULT.OK)
                    return 0;

                return ver;
            }
            finally
            {
                ExitFmodMonitor();
            }
        }

        public string GetVersionString()
        {
            uint ver = GetVersionCode();
            if (ver == 0)
                return "";

            uint majorversion = (ver >> 16) & 0xFFFFU;
            uint minorversion = (ver >> 8) & 0xFFU;
            uint patchversion = ver & 0xFFU;

            string str = majorversion.ToString("X") + "." + minorversion.ToString("X") + "." + patchversion.ToString("X");
            return str;
        }

        public void GetStats(out int current, out int max)
        {
            try
            {
                Memory.GetStats(out current, out max, false);
            }
            catch
            {
                current = max = -1;
            }
        }
    }
}
