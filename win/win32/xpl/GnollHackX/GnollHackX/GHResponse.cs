using System;
using System.Collections.Generic;
using System.Text;

namespace GnollHackX
{
    public sealed class GHResponse
    {
        public readonly GHRequestType RequestType;
        public readonly string ResponseStringValue;
        public readonly int ResponseIntValue;
        public readonly uint ResponseUIntValue;
        public readonly bool ResponseBoolValue;
        public readonly List<GHMenuItem> SelectedMenuItems;
        public GHGame RequestingGame { get; }
        public GHWindow RequestingGHWindow { get; }
        public readonly int X;
        public readonly int Y;
        public readonly int Mod;

        public readonly float GeneralVolume, MusicVolume, AmbientVolume, DialogueVolume, EffectsVolume, GameUIVolume;

        /* KeyboardKey only: the key press, resolved into codes when the game thread reads it */
        public readonly GHKeyIdentity KeyIdentity;

        /* GetChar, KeyboardKey and Location only. 0: untagged, consumed by whatever wait reads it. Positive: the key wait serial
           this answer is for, dropped unless that wait is current and still unanswered. Negative: the rest of a
           sequence whose first key carried the positive serial, dropped when that first key was dropped. */
        public int WaitSerial;

        public GHResponse()
        {

        }

        public GHResponse(GHGame ghGame, GHRequestType requesttype)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
        }

        public GHResponse(GHGame ghGame, GHRequestType requesttype, string responsestringvalue)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ResponseStringValue = responsestringvalue;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, int responseintvalue)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ResponseIntValue = responseintvalue;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, uint responseuintvalue)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ResponseUIntValue = responseuintvalue;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, bool responseboolvalue)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ResponseBoolValue = responseboolvalue;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, GHKeyIdentity keyIdentity)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            KeyIdentity = keyIdentity;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, GHWindow window, List<GHMenuItem> responselist, bool wasCancelled, int responseIntValue = 0)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestingGHWindow = window;
            SelectedMenuItems = responselist;
            ResponseBoolValue = wasCancelled;
            ResponseIntValue = responseIntValue;
        }
        public GHResponse(GHGame ghGame, GHRequestType requesttype, int x, int y, int mod)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            X = x;
            Y = y;
            Mod = mod;
        }

        public GHResponse(GHGame ghGame, GHRequestType requesttype, float generalVolume, float musicVolume, float ambientVolume, float dialogueVolume, float effectsVolume, float gameUIVolume)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            GeneralVolume = generalVolume;
            MusicVolume = musicVolume;
            AmbientVolume = ambientVolume;
            DialogueVolume = dialogueVolume;
            EffectsVolume = effectsVolume;
            GameUIVolume = gameUIVolume;
        }
        public GHResponse(GHGame ghGame, GHRequestType requestType, int ghSound, string eventPath, int bankId, float eventVolume, float soundVolume)
        {
            RequestingGame = ghGame;
            RequestType = requestType;
            ResponseIntValue = ghSound;
            ResponseStringValue = eventPath;
            X = bankId;
            GeneralVolume = eventVolume;
            MusicVolume = soundVolume;
        }
    }
}
