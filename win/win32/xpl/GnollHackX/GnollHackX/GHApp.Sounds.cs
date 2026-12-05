using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Sounds: the mute state and its modes, loading the sound banks, and the main screen music flag. The
       sound bank settings and the FMOD service are in GHApp.cs */
    public static partial class GHApp
    {
        private static int _mainScreenMusicStarted = 0;
        public static bool MainScreenMusicStarted { get { return Interlocked.CompareExchange(ref _mainScreenMusicStarted, 0, 0) != 0; } set { Interlocked.Exchange(ref _mainScreenMusicStarted, value ? 1 : 0); } }

        public static bool IsMuted { get { lock (_muteLock) { return _gameMuteMode || _silentMode || _sleepMuteMode || _unfocusedMuteMode; } } }
        private static readonly object _muteLock = new object();
        private static readonly object _muteApplyLock = new object();

        private static int _muteStateDirty = 0;
        /* True when a mute change could not be pushed to FMOD (FMOD not initialized,
           mixer suspended, or banks not loaded) and is still waiting to be applied. */
        public static bool MuteStateDirty
        {
            get { return Interlocked.CompareExchange(ref _muteStateDirty, 0, 0) != 0; }
            private set { Interlocked.Exchange(ref _muteStateDirty, value ? 1 : 0); }
        }

        /* Pushes the current mute state to FMOD unconditionally. This is level triggered
           on purpose: ChannelGroup::setMute is idempotent, whereas an edge triggered
           version silently loses any change made while FMOD is unavailable, leaving the
           app audibly unmuted while IsMuted reports true.

           Lock ordering is _muteApplyLock -> _muteLock and never the reverse; the mute
           setters below release _muteLock before calling this. */
        public static void ApplyCurrentMuteState(IFmodService fmod = null)
        {
            if (fmod == null)
                fmod = _fmodService;
            lock (_muteApplyLock)
            {
                bool muted = IsMuted;
                bool applied = fmod != null && fmod.ToggleMuteSounds(muted);
                MuteStateDirty = !applied;
            }
        }

        /* Called from places where FMOD may just have become available again. */
        public static void RetryMuteStateIfDirty()
        {
            if (MuteStateDirty)
                ApplyCurrentMuteState();
        }

        private static bool _gameMuteMode = false;
        public static bool GameMuteMode /* Muteness due to game state */
        {
            get
            {
                lock (_muteLock)
                {
                    return _gameMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _gameMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _silentMode = false;
        public static bool SilentMode /* Manual mute by user  */
        {
            get
            {
                lock (_muteLock)
                {
                    return _silentMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _silentMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _sleepMuteMode = false;
        public static bool SleepMuteMode /* Muteness because switched apps */
        {
            get
            {
                lock (_muteLock)
                {
                    return _sleepMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _sleepMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        private static bool _unfocusedMuteMode = false;
        public static bool UnfocusedMuteMode /* Muteness due to window being unfocused  */
        {
            get
            {
                lock (_muteLock)
                {
                    return _unfocusedMuteMode;
                }
            }
            set
            {
                lock (_muteLock)
                {
                    _unfocusedMuteMode = value;
                }
                ApplyCurrentMuteState();
            }
        }

        public static bool IsReadToMemoryBank(SecretsFile sf)
        {
            return sf.streaming_asset != 0 && sf.on_demand == 0 && IsAndroid && ReadStreamingBankToMemory;
        }

        public static async Task SetSoundBanksUpForLoading()
        {
            FmodService.ClearLoadableSoundBanks();
            await AddLoadableSoundBanks();
            DeleteBanksFromDisk();
        }

        public static async Task AddLoadableSoundBanks()
        {
            foreach (SecretsFile sf in CurrentSettings.files)
            {
                if (sf.type == "sound_bank")
                {
                    if (IsSecretsFileAndroidOnDemand(sf)) //In asset pack directory
                    {
                        string rfile = Path.Combine(sf.source_directory, sf.name);
                        string afile = PlatformService.GetAbsoluteOnDemandAssetPath(GHConstants.OnDemandPackName, rfile);
                        await FmodService.AddLoadableSoundBank(afile, sf.subtype_id, false, false);
                    }
                    else if (IsSecretsFileSavedToDisk(sf)) //In gnollhack directory's bank subdirectory
                    {
                        string ghdir = GnollHackService.GetGnollHackPath();
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory); ;
                        string sfile = Path.Combine(sdir, sf.name);
                        await FmodService.AddLoadableSoundBank(sfile, sf.subtype_id, false, false);
                    }
                    else //In assets directory
                    {
                        /* Assetpacks in .NET MAUI Android Release configuration work as in Xamarin */
                        //#if GNH_MAUI && !(ANDROID && !DEBUG)
                        //                        string sdir = Path.Combine(PlatformService.GetAssetsPath(), "Platforms", GHApp.IsAndroid ? "Android" : GHApp.IsiOS ? "iOS" : "Unknown", sf.source_directory);
                        //                        string rfile = Path.Combine("Platforms", GHApp.IsAndroid ? "Android" : GHApp.IsiOS ? "iOS" : "Unknown", sf.source_directory, sf.name);
                        //#else
                        string sdir = Path.Combine(PlatformService.GetAssetsPath(), sf.source_directory);
                        string rfile = Path.Combine(sf.source_directory, sf.name);
                        //#endif
                        string sfile = Path.Combine(sdir, sf.name);

                        if (IsReadToMemoryBank(sf))  //Read to memory first and use from there
                            await FmodService.AddLoadableSoundBank(rfile, sf.subtype_id, true, true);
                        else
                            await FmodService.AddLoadableSoundBank(sfile, sf.subtype_id, true, false);
                    }
                }
            }
        }

        public static void DeleteBanksFromDisk()
        {
            string ghdir = GHPath;

            foreach (SecretsFile sf in CurrentSettings.files)
            {
                if (!IsSecretsFileSavedToDisk(sf))
                {
                    try
                    {
                        string sdir = string.IsNullOrWhiteSpace(sf.target_directory) ? ghdir : Path.Combine(ghdir, sf.target_directory); ;
                        string sfile = Path.Combine(sdir, sf.name);
                        if (File.Exists(sfile))
                            File.Delete(sfile);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }
            foreach (SecretsDirectory sd in CurrentSettings.directories)
            {
                if (string.IsNullOrWhiteSpace(sd.name))
                    continue;

                if (CountSecretsFilesSavedToDirectory(CurrentSettings, sd) > 0)
                    continue;

                string sdir = Path.Combine(ghdir, sd.name);

                if (Directory.Exists(sdir))
                {
                    try
                    {
                        Directory.Delete(sdir);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }
            //foreach (string dir in target_directories)
            //{
            //    try
            //    {
            //        if (Directory.Exists(dir))
            //        {
            //            Directory.Delete(dir, true);
            //        }
            //    }
            //    catch (Exception ex)
            //    {
            //        Debug.WriteLine(ex.Message);
            //    }
            //}
        }
    }
}
