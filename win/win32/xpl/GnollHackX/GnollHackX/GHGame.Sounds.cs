using System;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* Sounds: the sound, music and ambient sound callbacks, which pass the engine's requests to the FMOD
       service. */
    public sealed partial class GHGame
    {
        public int ClientCallback_PlayImmediateSound(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume, string[] parameterNames, float[] parameterValues, int arraysize, int sound_type, int play_group, uint dialogue_mid, uint play_flags)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayImmediateSound, ghsound, eventPath, bankid, eventVolume, soundVolume, parameterNames, parameterValues, arraysize, sound_type, play_group, dialogue_mid, play_flags);
            }
            if (!PlayingReplay && (play_flags & (uint)playsound_play_flags.PLAY_FLAGS_SONG) != 0)
                GHApp.AddDiscoveredMusic(ghsound);

            if (GHApp.FmodService != null && !GHApp.IsMuted)
            {
                return GHApp.FmodService.PlayImmediateSound(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume, parameterNames, parameterValues, arraysize, sound_type, play_group, dialogue_mid, play_flags);
            }

            return 1;
        }

        public int ClientCallback_PlayMusic(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayMusic, ghsound, eventPath, bankid, eventVolume, soundVolume);
            }
            if (!PlayingReplay)
                GHApp.AddDiscoveredMusic(ghsound);

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.PlayMusic(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume);
            }

            return 1;
        }
        public int ClientCallback_PlayLevelAmbient(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayLevelAmbient, ghsound, eventPath, bankid, eventVolume, soundVolume);
            }

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.PlayLevelAmbient(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume);
            }

            return 1;
        }

        public int ClientCallback_PlayEnvironmentAmbient(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayEnvironmentAmbient, ghsound, eventPath, bankid, eventVolume, soundVolume);
            }

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.PlayEnvironmentAmbient(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume);
            }

            return 1;
        }

        public int ClientCallback_PlayOccupationAmbient(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayOccupationAmbient, ghsound, eventPath, bankid, eventVolume, soundVolume);
            }

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.PlayOccupationAmbient(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume);
            }

            return 1;
        }

        public int ClientCallback_PlayEffectAmbient(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayEffectAmbient, ghsound, eventPath, bankid, eventVolume, soundVolume);
            }

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.PlayEffectAmbient(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume);
            }

            return 1;
        }

        public int ClientCallback_SetEffectAmbientVolume(double soundVolume)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SetEffectAmbientVolume, soundVolume);
            }

            if (GHApp.FmodService != null)
            {
                return GHApp.FmodService.SetEffectAmbientVolume((float)soundVolume);
            }

            return 1;
        }

        public int ClientCallback_AddAmbientSound(int ghsound, string eventPath, int bankid, double eventVolume, double soundVolume, out UInt64 soundSourceId)
        {
            if (_isWarmingUpCallbacks)
            {
                soundSourceId = 0;
                return 1;
            }

            if (GHApp.FmodService != null)
            {
                int res = GHApp.FmodService.AddAmbientSound(ghsound, eventPath, bankid, (float)eventVolume, (float)soundVolume, out soundSourceId);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.AddAmbientSound, ghsound, eventPath, bankid, eventVolume, soundVolume, soundSourceId, res);
                }
                return res;
            }
            soundSourceId = 0;
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.AddAmbientSound, ghsound, eventPath, bankid, eventVolume, soundVolume, soundSourceId, 1);
            }
            return 1;
        }
        public int ClientCallback_DeleteAmbientSound(UInt64 soundSourceId)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (GHApp.FmodService != null)
            {
                int res = GHApp.FmodService.DeleteAmbientSound(soundSourceId);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.DeleteAmbientSound, soundSourceId, res);
                }
                return res;
            }

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.DeleteAmbientSound, soundSourceId, 1);
            }
            return 1;
        }
        public int ClientCallback_SetAmbientSoundVolume(UInt64 soundSourceId, double soundVolume)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (GHApp.FmodService != null)
            {
                int res = GHApp.FmodService.SetAmbientSoundVolume(soundSourceId, (float)soundVolume);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.SetAmbientSoundVolume, soundSourceId, soundVolume, res);
                }
                return res;
            }

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.SetAmbientSoundVolume, soundSourceId, soundVolume, 1);
            }
            return 1;
        }

        public int ClientCallback_StopAllSounds(uint flags, uint dialogue_mid)
        {
            if (_isWarmingUpCallbacks)
                return 1;

            if (GHApp.FmodService != null)
            {
                int res = GHApp.FmodService.StopAllGameSounds(flags, dialogue_mid);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.StopAllSounds, flags, dialogue_mid, res);
                }
                return res;
            }

            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.StopAllSounds, flags, dialogue_mid, 1);
            }
            return 1;
        }

        public byte ClientCallback_AdjustGeneralVolumes(double value1, double value2, double value3, double value4, double value5, double value6)
        {
            /* Unused; handled on the GUI side completely */
            return 0;
        }
    }
}
