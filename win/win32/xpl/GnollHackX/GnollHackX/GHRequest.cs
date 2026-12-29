using System;
using System.Collections.Generic;
using System.Text;

#if GNH_MAUI
using GnollHackM;
#endif
namespace GnollHackX
{
    public enum GHRequestType
    {
        None,
        GetChar,
        Location,
        PosKey,
        GetLine,
        HideGetLine,
        EnterGetLineText,
        PrintTopLine,
        PrintHistory,
        AskName,
        HideAskNamePage,
        ReturnToMainMenu,
        ShowMenuPage,
        HideMenuPage,
        ShowYnResponses,
        HideYnResponses,
        ShowDirections,
        HideDirections,
        DestroyWindowView,
        DisplayWindowView,
        HideTextWindow,
        HideLoadingScreen,
        ClearContextMenu,
        AddContextMenu,
        DisplayFloatingText,
        DisplayScreenText,
        DisplayPopupText,
        HidePopupText,
        DisplayGUIEffect,
        ShowSkillButton,
        HideSkillButton,
        ShowOutRipPage,
        HideOutRipPage,
        FadeToBlack,
        FadeFromBlack,
        ShowGUITips,
        CrashReport,
        Panic,
        Message,
        DisplayConditionText,
        DisplayDamageFlash,
        SetPetMID,
        SaveAndDisableTravelMode,
        RestoreTravelMode,
        SaveAndDisableTravelModeOnLevel,
        RestoreTravelModeOnLevel,
        SaveGameAndWaitForResume,
        StopWaitAndRestoreSavedGame,
        TallyRealTime,
        YnConfirmation,
        PostGameStatus,
        PostDiagnosticData,
        PostXlogEntry,
        PostBonesFile,
        PostReplayFile,
        RestartGame,
        DebugLog,
        CloseAllDialogs,
        UseLongerMessageHistory,
        SaveInsuranceCheckPoint,
        EndReplayFile,
        InformRecordingWentOff,
        RestartReplay,
        ToggleMenuPositionSaving,
        SetCharacterClickAction,
        ClipAround,
        SetToBlack,
        SetRightMouseCommand,
        SetMiddleMouseCommand,
        GameEnded,
        PrintHistoryItem,
        UseHideMessageHistory,
        SetDiceAsRanges,
        ZoomNormal,
        ZoomIn,
        ZoomOut,
        ZoomMini,
        ZoomHalf,
        ZoomToScale,
        SaveZoom,
        RestoreZoom,
        SetGetPositionArrows,
        SetGetPositionLookArrows,
        SaveFileTrackingSave,
        SaveFileTrackingLoad,
        ClearPetData,
        AddPetData,
        UpdateGHWindow,
        UpdateGHWindowVisibility,
        KeyboardFocus,
        SetAutoDig,
        SetIgnoreStopping,
        StopAllGameSounds,
        SetVolume,
        RestartGameAfterPageDestruction,
        ForceExitThread,
        TerminateGnollHackAndRestartGameInNewGamePage,
        ToggleZoomMini,
        SetWornShowsEquipment,
        SetNoPetsPreference,
        UpdateShortcutLabels,
        PlayButtonClickSound,
        PlayMenuSelectSound,
        GameEnteredMoveloop,
        ProcessPendingAchievements,
        SetEngraveQuickText,
        SetEngraveQuickStyle,
        SetMetricSystem,
        SetDamageFormula,
        PlayMusic,
        UpdateGameMusic,
        PlayRadialTickSound,
        SetSpellHotbarAutoAdd,
        SetSpellHotbarAutoAddInitial,
        PrintTransientMessage,
        DrainPendingAmbientDeletes,
        KeyboardKey,    /* response only: a key press by its identity, resolved when the game thread reads it */
        ToggleMessageHistory,
    }

    public struct AddContextMenuData
    {
        public int cmd_def_char;
        public int cmd_cur_char;
        public int style;
        public int glyph;
        public string cmd_text;
        public string target_text;
        public int attr;
        public int color;
    }

    public struct DisplayFloatingTextData
    {
        public int x;
        public int y;
        public string text;
        public int style;
        public int attr;
        public int color;
        public ulong tflags;
    }

    public struct DisplayGUIEffectData
    {
        public int style;
        public int subtype;
        public int x;
        public int y;
        public int x2;
        public int y2;
        public ulong tflags;
    }

    public struct DisplayScreenTextData
    {
        public string text;
        public string supertext;
        public string subtext;
        public int style;
        public int attr;
        public int color;
        public int glyph;
        public ulong tflags;
    }

    public struct DisplayConditionTextData
    {
        public string text;
        public int style;
        public int attr;
        public int color;
        public ulong tflags;
    }

    public struct DisplayDamageFlashData
    {
        public int damage;
        public int hit_points_left;
        public int levels_lost; /* over 0 for a level loss, which has no damage of its own */
    }

    public sealed class GHRequest
    {
        public GHGame RequestingGame { get; }
        public GHRequestType RequestType { get; set; }
        public GHPublishedWindow RequestingGHWindow { get; set; }
        public GHMenuInfo RequestMenuInfo { get; set; }
        public GHOutRipInfo RequestOutRipInfo { get; set; }
        public string RequestString { get; set; }
        public string RequestString2 { get; set; }
        public string RequestString3 { get; set; }
        public string PlaceHolderString { get; set; }
        public string DefValueString { get; set; }
        public string IntroLineString { get; set; }
        public string InitialTextString { get; set; }
        public string TitleString { get; set; }
        public uint RequestStringAttributes { get; set; }
        public bool RequestBool { get; set; }
        public int RequestInt { get; set; }
        public int RequestInt2 { get; set; }
        public int RequestInt3 { get; set; }
        public long RequestLong { get; set; }
        public long RequestLong2 { get; set; }
        public int RequestAttr { get; set; }
        public int RequestNhColor { get; set; }
        public int RequestGlyph { get; set; }
        public ulong RequestFlags { get; set; }
        public int RequestDefaultResponse { get; set; }   /* ShowYnResponses: the default answer character, 0 = none */
        public GHMsgHistorySpan MessageHistory { get; set; } = null;
        public GHMsgHistoryItem MessageHistoryItem { get; set; } = null;
        public string Responses { get; set; }
        public string ResponseDescriptions { get; set; }
        public List<GHPublishedWindowRow> RequestPutStrItems { get; set; }

        public AddContextMenuData ContextMenuData { get; set; }
        public monst_info MonstInfoData { get; set; }
        public DisplayFloatingTextData FloatingTextData { get; set; }
        public DisplayScreenTextData ScreenTextData { get; set; }
        public DisplayConditionTextData ConditionTextData { get; set; }
        public DisplayDamageFlashData DamageFlashData { get; set; }
        public DisplayGUIEffectData GUIEffectData { get; set; }

        public GHRequest()
        {

        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, bool requestbool)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestBool = requestbool;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, bool requestbool)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestBool = requestbool;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, int requestint2)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestInt2 = requestint2;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, int requestint2, int requestint3)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestInt2 = requestint2;
            RequestInt3 = requestint3;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, int requestint2, bool requestbool)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestInt2 = requestint2;
            RequestBool = requestbool;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, string requeststring)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestString = requeststring;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, long requestlong, string requeststring, long requestlong2, string requeststring2)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestLong = requestlong;
            RequestLong2 = requestlong2;
            RequestString = requeststring;
            RequestString2 = requeststring2;
        }


        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, int requestint2, string requeststring)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestInt2 = requestint2;
            RequestString = requeststring;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, string requeststring, string requeststring2)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestString = requeststring;
            RequestString2 = requeststring2;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, List<GHPublishedWindowRow> strs)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestPutStrItems = strs;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int requestint, GHPublishedWindow window)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestInt = requestint;
            RequestingGHWindow = window;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, GHPublishedWindow requestingGHWindow, GHMenuInfo menuinfo)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestingGHWindow = requestingGHWindow;
            RequestMenuInfo = menuinfo;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, GHPublishedWindow requestingGHWindow, GHOutRipInfo outripinfo)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestingGHWindow = requestingGHWindow;
            RequestOutRipInfo = outripinfo;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, string requeststring2)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            RequestString2 = requeststring2;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, string requeststring2, string requeststring3)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            RequestString2 = requeststring2;
            RequestString3 = requeststring3;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string titlestring, string requeststring, string acceptstring, string cancelstring)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            TitleString = titlestring;
            RequestString = requeststring;
            RequestString2 = acceptstring;
            DefValueString = cancelstring;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, int requestint, int requestint2)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            RequestInt = requestint;
            RequestInt2 = requestint2;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, int style, int attr, int color)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            RequestInt = style;
            RequestAttr = attr;
            RequestNhColor = color;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, string placeholderstring, string defvaluestring, string introlinestring, int style, int attr, int color)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            PlaceHolderString = placeholderstring;
            DefValueString = defvaluestring;
            IntroLineString = introlinestring;
            RequestInt = style;
            RequestAttr = attr;
            RequestNhColor = color;
        }

        public GHRequest(GHGame ghGame, GHRequestType requesttype, string requeststring, uint attributes)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            RequestString = requeststring;
            RequestStringAttributes = attributes;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, GHMsgHistorySpan msgHistory)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            MessageHistory = msgHistory;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, GHMsgHistoryItem msgHistoryItem)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            MessageHistoryItem = msgHistoryItem;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int style, int attr, int color, int glyph, string titlestring, string requeststring, string responses, string descriptions, string introline, ulong ynflags)
        {
            RequestingGame = ghGame;
            RequestInt = style;
            RequestAttr = attr;
            RequestNhColor = color;
            RequestGlyph = glyph;
            TitleString = titlestring;
            RequestType = requesttype;
            RequestString = requeststring;
            Responses = responses;
            ResponseDescriptions = descriptions;
            IntroLineString = introline;
            RequestFlags = ynflags;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, int style, int attr, int color, int glyph, string titlestring, string requeststring, string responses, string descriptions, string introline, ulong ynflags, int defresponse)
            : this(ghGame, requesttype, style, attr, color, glyph, titlestring, requeststring, responses, descriptions, introline, ynflags)
        {
            RequestDefaultResponse = defresponse;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, AddContextMenuData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ContextMenuData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, monst_info data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            MonstInfoData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, DisplayFloatingTextData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            FloatingTextData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, DisplayScreenTextData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ScreenTextData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, DisplayConditionTextData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            ConditionTextData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, DisplayDamageFlashData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            DamageFlashData = data;
        }
        public GHRequest(GHGame ghGame, GHRequestType requesttype, DisplayGUIEffectData data)
        {
            RequestingGame = ghGame;
            RequestType = requesttype;
            GUIEffectData = data;
        }
    }
}
