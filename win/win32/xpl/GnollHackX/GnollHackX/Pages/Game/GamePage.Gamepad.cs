using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using GnollHackX;
using SkiaSharp;

#if GNH_MAUI
namespace GnollHackM
#else
using Xamarin.Forms;

namespace GnollHackX.Pages.Game
#endif
{
    /* Where gamepad input goes on GamePage, in the order ResolveGamepadContext tests them. Replay and the contexts
       after it are map level, handled here; Radial and Dialog belong to the radial host and the dialog navigation. */
    internal enum GHGamepadMapContext
    {
        Inactive = 0,
        Radial,
        Dialog,
        Replay,
        NumberPad,
        GetPos,
        GetDir,
        Normal,
        Busy,
        UnknownWait,
    }

    /* Gameplay routing for the gamepad: context resolution, press ownership, the command gate and its pending slot,
       left-stick and D-pad walking, D-pad zoom, getpos cursor, the getdir radial, right-stick panning and overlay
       scrolling, the button tables, the Actions, Toggles, Quick and direction radial definitions and the hint strip's
       content. Everything runs on the UI thread. */
    public partial class GamePage : IGHGamepadHandlingPage, IGHGamepadPopupPage, IGHGamepadFrameTickPage, IGHGamepadPointerPage
    {
        /* A discrete command for the game: keys, the first tagged and the rest continuations */
        private sealed class GamepadCommand
        {
            public GHGamepadMapContext Target;  /* Normal, GetPos or GetDir */
            public int[] Keys;
        }

        /* A direction's state for the left stick or the D-pad: hysteresis, settle, repeat and the getpos jump */
        private sealed class GamepadStickDirection
        {
            public int Family;                  /* 0 none, 1 walk, 2 getpos cursor */
            public bool Active;
            public int Sector = -1;             /* 0-7 clockwise from north */
            public long SectorSinceTicks;
            public long NextStepTicks;
            public bool FirstStep = true;
            public bool RunSent;
            public long FullPushSinceTicks;     /* 0 while not at full push */

            public void Reset()
            {
                Family = 0;
                Active = false;
                Sector = -1;
                SectorSinceTicks = 0;
                NextStepTicks = 0;
                FirstStep = true;
                RunSent = false;
                FullPushSinceTicks = 0;
            }
        }

        private const int GamepadFamilyNone = 0;
        private const int GamepadFamilyWalk = 1;
        private const int GamepadFamilyCursor = 2;

        /* Per sector N, NE, E, SE, S, SW, W, NW: the direction key and the getpos 8-tile jump letter */
        private static readonly int[] GamepadSectorDirections = { -8, -9, -6, -3, -2, -1, -4, -7 };
        private static readonly int[] GamepadSectorJumpLetters = { 'K', 'U', 'L', 'N', 'J', 'B', 'H', 'Y' };
        /* The answer of each facing to a direction prompt, by GHGamepadFacing's numbers: the eight step codes, then
           self, up and down, as the direction radial answers them */
        private static readonly int[] GamepadFacingKeys = { -8, -9, -6, -3, -2, -1, -4, -7, MapK(nh_keyfunc.NHKF_GETDIR_SELF), '<', '>' };
        /* Per sector N, NE, E, SE, S, SW, W, NW: the map offset of the square in that direction */
        private static readonly int[] GamepadSectorDx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] GamepadSectorDy = { -1, -1, 0, 1, 1, 1, 0, -1 };
        /* The GHCommands of Rest, Search 20 and Extended, as GHApp identifies them, in their commands radial order */
        private static readonly int[] GamepadLeadingCommands = { -103, -102, (int)'#' };
        /* The direction radial's slots, in the order of GamepadSectorDirections */
        private static readonly string[] GamepadDirectionRadialLabels = { "North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest" };
        private static readonly string[] GamepadDirectionRadialIcons = { "arrow_up.png", "arrow_upright.png", "arrow_right.png", "arrow_downright.png", "arrow_down.png", "arrow_downleft.png", "arrow_left.png", "arrow_upleft.png" };
        /* The direction radial's center items, numbered from GHGamepadFacing.Self as the facings are */
        private static readonly string[] GamepadDirectionRadialCenterLabels = { "Self", "Upwards", "Downwards" };
        private static readonly string[] GamepadDirectionRadialCenterIcons = { "target-self.png", "target-upwards.png", "target-downwards.png" };
        private static readonly char[] GamepadDirectionRadialCenterCommands = { '.', '<', '>' }; /* the default commands of the engine's buttons for them */

        /* Bits of the held D-pad directions */
        private const int GamepadDPadUpBit = GHGamepadDPad.UpBit;
        private const int GamepadDPadDownBit = GHGamepadDPad.DownBit;
        private const int GamepadDPadLeftBit = GHGamepadDPad.LeftBit;
        private const int GamepadDPadRightBit = GHGamepadDPad.RightBit;

        private readonly GHGamepadMapContext[] _gamepadButtonOwner = new GHGamepadMapContext[(int)GHGamepadButton.Count];
        private GHGamepadMapContext _gamepadContext = GHGamepadMapContext.Inactive;
        private bool _gamepadLeftModifierHeld = false;     /* L1: the layer of A, B, X, Y, Menu and the triggers */
        private bool _gamepadRightModifierHeld = false;    /* R1: the layer of the D-pad, the left stick, View and the triggers, and of B's tap in the Facing style */
        private GHGamepadButton _gamepadFirstShoulder = GHGamepadButton.Count; /* the shoulder that went down while the other was up; Count for none */
        private bool _gamepadShoulderChord = false;         /* both shoulders are down and nothing else was pressed since */
        private bool _gamepadViewWithRightModifier = false; /* R1 was held when View went down */
        private bool _gamepadViewWithLeftModifier = false;  /* L1 was held when View went down */
        private bool _gamepadViewTogglesLine = false;       /* View went down while X was held: it switched the facing line, and its tap does nothing */
        private bool _gamepadBWithRightModifier = false;    /* Facing: R1 was held when B went down, so its tap opens the equipment */
        private bool _gamepadRunArmed = false;              /* L3 was pressed: the next direction runs */
        private int _gamepadDPadHeld = 0;                   /* walking D-pad directions pressed in Normal or Busy */
        private int _gamepadDPadPrevHeld = 0;               /* _gamepadDPadHeld at the previous UpdateGamepadDPadWalk */
        private int _gamepadDPadOwed = 0;                   /* walking D-pad directions pressed since the last D-pad step */
        private int _gamepadDPadZoomHeld = 0;               /* D-pad directions pressed with R1 */
        private long _gamepadDPadZoomSinceTicks = 0;        /* when the last vertical one of them went down */
        private int _gamepadDPadTurnHeld = 0;               /* D-pad directions pressed while X was held without R1 */
        private GHGamepadButton _gamepadDirectionRadialTrigger = GHGamepadButton.Count; /* the held trigger whose command may ask a direction; Count for none */
        private long _gamepadDirectionRadialArmedTicks = 0; /* when it went down */
        private readonly GHGamepadDirectionRadialPad _gamepadDirectionRadialPad = new GHGamepadDirectionRadialPad(); /* the direction radial's R1 and D-pad; UI thread */
        private string _directionPromptVerb = null;         /* the command asking the shown direction prompt; null for none */
        private string _directionPromptObject = null;       /* the object it uses; null for none */
        private GHGamepadSticks _gamepadLastSticks;         /* as of the last UpdateGamepadSticks */
        private readonly GamepadStickDirection _gamepadDPadDirection = new GamepadStickDirection();
        private string _gamepadHintContextLabel = null;     /* the only context button's label when it is for the faced square, else null */
        private int _gamepadHintContextCount = 0;           /* the context buttons as the hint strip last read them: 0, 1 or 2 for more */
        private int _gamepadLastSentSerial = -1;
        private long _gamepadBusySinceTicks = 0;
        private bool _gamepadInterruptSent = false;
        private GamepadCommand _gamepadPending = null;
        private long _gamepadPendingDeadline = 0;
        private readonly GamepadStickDirection _gamepadLeftDirection = new GamepadStickDirection();
        /* The right stick moving the cursor of a look it started */
        private readonly GamepadStickDirection _gamepadRightDirection = new GamepadStickDirection();
        private long _gamepadWalkExitHoldUntil = 0;          /* the left stick that ended that look walks from this tick on; 0 for none */
        /* A far look that L1 + right stick started; UI thread */
        private readonly GHGamepadLookStick _gamepadLookStick = new GHGamepadLookStick(GamepadMsToTicks(GHConstants.GamepadLookStartTimeoutMs));
        /* Aim and Confirm: the aimed sector and A's steps; UI thread */
        private readonly GHGamepadAimStepper _gamepadAimStepper = new GHGamepadAimStepper(
            GamepadMsToTicks(GHConstants.GamepadWalkFirstRepeatDelayMs), GamepadMsToTicks(GHConstants.GamepadWalkRepeatIntervalMs));
        /* The aimed sector for the map paint, -1 for none; read on the paint thread */
        private int _gamepadAimSectorShown = -1;
        /* The Facing control style: the faced direction, the X, B and L1 holds, A's wait for a turn and the held A + B;
           UI thread */
        private readonly GHGamepadFacing _gamepadFacing = new GHGamepadFacing();
        private readonly GHGamepadHoldTap _gamepadTurnHold = new GHGamepadHoldTap();    /* X: turns in place; a tap repeats */
        private readonly GHGamepadHoldTap _gamepadDashHold = new GHGamepadHoldTap();    /* B: runs; a tap opens the inventory, or with R1 the equipment */
        private readonly GHGamepadHoldTap _gamepadFireTap = new GHGamepadHoldTap();     /* L1: its layer; a tap fires */
        private long _gamepadEngageWaitingSince = 0;        /* the Stopwatch time of an A press that waits for a turn to the next creature; 0 for none */
        private bool _gamepadBClosedOverlay = false;        /* the B press still down closed an overlay; A and Y alone, and what B held ignores, then do nothing */
        private readonly GHGamepadHoldRepeat _gamepadStepRepeat = new GHGamepadHoldRepeat(
            GamepadMsToTicks(GHConstants.GamepadWalkFirstRepeatDelayMs), GamepadMsToTicks(GHConstants.GamepadWalkRepeatIntervalMs));
        private bool _gamepadDirectionPromptHidden = false; /* a direction prompt is up whose UI was skipped because the facing answers it */
        private int _gamepadFaceWantedSide = 0;             /* the sprite side a turn asked for and the engine has not been sent: -1 west, +1 east, 0 none */
        private int _gamepadFaceSentSide = 0;               /* the side the sprite has by the current X hold's #face, or by a step or attack since; 0 for unknown */
        private uint _gamepadBumpStopId = 0;                /* the m_id of the peaceful creature the last step stopped at; 0 for none */
        private bool _gamepadNeighborTurnWaiting = false;   /* a turn to the next creature waits for the game's next command wait */
        private bool _gamepadNeighborTurned = false;        /* the current X hold has faced a creature, so the next tap goes on from the faced one */
        private WeakReference<GHGame> _gamepadFacingGame = null; /* the game the facing belongs to */
        private int _gamepadHintFacingState = -1;           /* the Facing state the hint strip shows: bits for the style, X held, B held, A's Talk label, a compass direction faced, the line switched on and a creature next to the hero */
        /* The facing marker for the map paint; read on the paint thread */
        private int _gamepadFacingShown = -1;               /* the faced direction, -1 for none */
        private int _gamepadFacedDirectionShown = -1;       /* GetGamepadFacedDirection() for the context buttons on the map */
        private int _gamepadFacingLineShown = 0;            /* X is held with the line switched on and a compass direction faced */
        private long _gamepadDiagonalLockSince = 0;         /* the Stopwatch time the diagonal lock's arrows appeared, 0 while hidden */
        private float _gamepadTurnGridOpacity = 0f;         /* the opacity of the grid of a held X, 0 while hidden */
        private readonly GHGamepadHoldFade _gamepadTurnGridFade = new GHGamepadHoldFade(GamepadMsToTicks(GHConstants.GamepadTurnGridDelayMs),
            GamepadMsToTicks(GHConstants.GamepadTurnGridFadeInMs), GamepadMsToTicks(GHConstants.GamepadTurnGridFadeOutMs)); /* UI thread */
        /* Written by the map paint: the faced square shows a peaceful creature or pet in view; read for A's hint only */
        private int _gamepadFacedTalkShown = 0;
        private bool _gamepadLeftStickDisarmed = false;
        private bool _gamepadRightStickDisarmed = false;
        private float _gamepadMessageScrollRemainder = 0f;
        private GHGamepadMapContext _gamepadRadialOpenedIn = GHGamepadMapContext.Normal;
        private GHRadialSlotMemory _gamepadSlotMemory = null;
        private WeakReference<GHGame> _gamepadSlotMemoryGame = null;
        private bool _gamepadStateSubscribed = false;
        private bool _gamepadHintsDirty = true;
        private int _gamepadHintKey = -1;
        private bool _gamepadHintShown = false;
        private List<GHGamepadHint> _gamepadHints = new List<GHGamepadHint>();          /* the strip's hints, read by its paint */
        private List<GHGamepadHint> _gamepadHintsBuild = new List<GHGamepadHint>();     /* built here, swapped in when it differs */
        private GHGamepadStyle _gamepadHintStyle = GHGamepadStyle.SteamDeck;            /* the style of _gamepadHints */
        private int _gamepadHintLTCommand = int.MinValue;   /* the trigger commands the strip's L2 and R2 labels show */
        private int _gamepadHintRTCommand = int.MinValue;
        private int _gamepadHintLTSecondaryCommand = int.MinValue; /* the secondary commands the R1 and L1 layers show */
        private int _gamepadHintRTSecondaryCommand = int.MinValue;
        private string _gamepadHintQuickSpellName = null;   /* the quick spell a Cast Quick label names */
        private GHGamepadHintRenderer _gamepadHintRenderer;
        private float _gamepadHintRowCenterDips = 0f;       /* the bar's center above the hint canvas bottom; 0: bottom */
        private int _gamepadCommandBarHidden = 0;      /* the command bar's buttons are transparent, ignore input; also read by the paint */
        private bool GamepadCommandBarHidden { get { return Interlocked.CompareExchange(ref _gamepadCommandBarHidden, 0, 0) != 0; } }
        private int _gamepadStoneButtonsHidden = 0;         /* the stone buttons are transparent, ignore input; also read by the paint */
        private bool GamepadStoneButtonsHidden { get { return Interlocked.CompareExchange(ref _gamepadStoneButtonsHidden, 0, 0) != 0; } }
        private bool _gamepadHintDefaultMarginSaved = false;
        private Thickness _gamepadHintDefaultMargin;        /* the strip's margin from the XAML, used outside the bar */

        /* Read by SetTargetClip on the game thread and by the paint thread */
        private int _gamepadPanHold = 0;
        private int _gamepadDirectionRadialShown = 0;   /* the direction radial is on the canvas, its closing fade included */
        private int _gamepadStickLook = 0;              /* _gamepadLookStick is active; read by ClientCallback_Cliparound */

        /* The direction radial replaces the map's direction arrows */
        private bool GamepadDirectionRadialShown { get { return Interlocked.CompareExchange(ref _gamepadDirectionRadialShown, 0, 0) != 0; } }

        /* The right stick is panning: auto-center keeps the view where it is */
        private bool GamepadPanHold { get { return Interlocked.CompareExchange(ref _gamepadPanHold, 0, 0) != 0; } }

        /* A look that L1 + right stick started is requested or up: the view follows its cursor even with auto-center off */
        public bool GamepadStickLookActive { get { return Interlocked.CompareExchange(ref _gamepadStickLook, 0, 0) != 0; } }

        /* The clip's share of the map's screen position, as the map paint and IssueNHCommandViaTouch compute it: zero
           unless a clip is set and the map is larger than the canvas */
        private static float GetClipTermX(int clipX, bool largeMap, float tileWidth)
        {
            return clipX > 0 && largeMap ? (clipX - (GHConstants.MapCols - 1) / 2) * tileWidth : 0f;
        }

        private static float GetClipTermY(int clipX, int clipY, bool largeMap, float tileHeight)
        {
            return clipX > 0 && largeMap ? (clipY - GHConstants.MapRows / 2) * tileHeight : 0f;
        }

        private static long GamepadMsToTicks(int milliseconds)
        {
            return Stopwatch.Frequency * milliseconds / 1000;
        }

        private static bool IsGamepadGetPosCursor(game_cursor_types ctype)
        {
            return ctype > game_cursor_types.CURSOR_STYLE_GENERIC_CURSOR && ctype < game_cursor_types.CURSOR_STYLE_INVISIBLE;
        }

        private static bool IsGamepadMapLevel(GHGamepadMapContext ctx)
        {
            return ctx >= GHGamepadMapContext.Replay;
        }

        /* Normal and Busy alternate between every step, so a press that began in one may end in the other */
        private static GHGamepadMapContext GetGamepadOwnerFamily(GHGamepadMapContext ctx)
        {
            return ctx == GHGamepadMapContext.Busy ? GHGamepadMapContext.Normal : ctx;
        }

        private static int MapK(nh_keyfunc f)
        {
            return -100 - (int)f;
        }

        /* Context resolution */

        private GHGamepadMapContext ResolveGamepadContext()
        {
            GHGame game = GHApp.CurrentGHGame;
            if (game == null || !IsGameOn || _performanceSuiteMode || CanvasViewsShutDown || GHApp.PushingModalPage
                || !GHApp.IsPageOnTopOfModalNavigationStack(this) || LoadingGrid.IsVisible)
                return GHGamepadMapContext.Inactive;
            if (IsRadialMenuOpen)
                return GHGamepadMapContext.Radial;
            if (GetGamepadDialogContext() != GHGamepadDialogContext.None)
                return GHGamepadMapContext.Dialog;
            if (PlayingReplay)
                return GHGamepadMapContext.Replay;
            if (ShowNumberPad)
                return GHGamepadMapContext.NumberPad;

            switch (game.KeyWaitKind)
            {
                case GHKeyWaitKind.PosKey:
                    if (IsGamepadGetPosCursor(game.CursorTypeNow))
                        return GHGamepadMapContext.GetPos;
                    return GameEnteredMoveloop ? GHGamepadMapContext.Normal : GHGamepadMapContext.UnknownWait;
                case GHKeyWaitKind.Direction:
                    return GHGamepadMapContext.GetDir;
                case GHKeyWaitKind.None:
                    return GHGamepadMapContext.Busy;
                default:
                    return GHGamepadMapContext.UnknownWait;
            }
        }

        private void NoteGamepadContext(GHGamepadMapContext ctx, long now)
        {
            GHGamepadMapContext prev = _gamepadContext;
            if (ctx == prev)
                return;
            _gamepadContext = ctx;
            _gamepadHintsDirty = true;
            if (ctx != GHGamepadMapContext.Normal && ctx != GHGamepadMapContext.Busy && ctx != GHGamepadMapContext.GetDir)
                _gamepadDirectionRadialTrigger = GHGamepadButton.Count;

            if (ctx == GHGamepadMapContext.Inactive)
            {
                ResetGamepadRoutingState(false);
                return;
            }

            bool wasMapLevel = IsGamepadMapLevel(prev);
            bool isMapLevel = IsGamepadMapLevel(ctx);
            /* A held stick never walks or pans into or out of a dialog or a radial */
            if (prev == GHGamepadMapContext.Radial || (wasMapLevel && !isMapLevel))
                DisarmGamepadSticks();
            if (!isMapLevel)
            {
                StopGamepadPanning();
                _gamepadLeftDirection.Reset();
                ClearGamepadAim();
            }
            if (ctx != GHGamepadMapContext.Normal && ctx != GHGamepadMapContext.Busy)
            {
                _gamepadLeftModifierHeld = false;
                _gamepadRightModifierHeld = false;
                _gamepadFirstShoulder = GHGamepadButton.Count;
                _gamepadShoulderChord = false;
                _gamepadViewWithRightModifier = false;
                _gamepadViewWithLeftModifier = false;
                _gamepadViewTogglesLine = false;
                _gamepadBWithRightModifier = false;
                _gamepadRunArmed = false;
                _gamepadDPadZoomHeld = 0;
                ClearGamepadDPadWalk();
                /* Facing: the X and B holds follow their buttons through a prompt, so that the stick turns or runs
                   again afterward instead of walking; their release is then no tap */
                _gamepadTurnHold.NoteUsed();
                _gamepadDashHold.NoteUsed();
                _gamepadFireTap.Cancel();
                _gamepadEngageWaitingSince = 0;
                _gamepadStepRepeat.Stop();
                _gamepadNeighborTurnWaiting = false;
                _gamepadFaceWantedSide = 0;
                _gamepadFaceSentSide = 0;
            }
            if (ctx == GHGamepadMapContext.Busy)
            {
                _gamepadBusySinceTicks = now;
                _gamepadInterruptSent = false;
            }
            if (_gamepadPending != null && !CanGamepadPendingSurvive(_gamepadPending, ctx))
                _gamepadPending = null;
        }

        /* Clears every press, stick, layer and pending state; the radial closes and the hint strip hides */
        private void ResetGamepadRoutingState(bool unsubscribe)
        {
            if (IsRadialMenuOpen)
                DismissRadialMenu(GHRadialCloseReason.PageHidden);
            int i;
            for (i = 0; i < _gamepadButtonOwner.Length; i++)
                _gamepadButtonOwner[i] = GHGamepadMapContext.Inactive;
            _gamepadContext = GHGamepadMapContext.Inactive;
            _gamepadLeftModifierHeld = false;
            _gamepadRightModifierHeld = false;
            _gamepadFirstShoulder = GHGamepadButton.Count;
            _gamepadShoulderChord = false;
            _gamepadViewWithRightModifier = false;
            _gamepadViewWithLeftModifier = false;
            _gamepadViewTogglesLine = false;
            _gamepadBWithRightModifier = false;
            _gamepadRunArmed = false;
            _gamepadDPadZoomHeld = 0;
            _gamepadDirectionRadialTrigger = GHGamepadButton.Count;
            ClearGamepadDPadWalk();
            _gamepadPending = null;
            _gamepadInterruptSent = false;
            _gamepadMessageScrollRemainder = 0f;
            EndGamepadTurnHold(true);
            _gamepadDashHold.Cancel();
            _gamepadFireTap.Cancel();
            _gamepadEngageWaitingSince = 0;
            _gamepadBClosedOverlay = false;
            _gamepadStepRepeat.Stop();
            _gamepadNeighborTurnWaiting = false;
            _gamepadFaceWantedSide = 0;
            _gamepadFaceSentSide = 0;
            _gamepadBumpStopId = 0;
            if (_gamepadDirectionPromptHidden)
            {
                /* The facing's answer is dropped with the pending slot: the prompt becomes an ordinary one */
                _gamepadDirectionPromptHidden = false;
                DoShowDirections();
            }
            DisarmGamepadSticks();
            _gamepadLookStick.Reset();
            _gamepadRightDirection.Reset();
            _gamepadWalkExitHoldUntil = 0;
            Interlocked.Exchange(ref _gamepadStickLook, 0);
            _gamepadHintsDirty = true;
            SetGamepadHintStripVisible(false);
            if (unsubscribe && _gamepadStateSubscribed)
            {
                GHGamepadService.StateChanged -= GamepadService_StateChanged;
                _gamepadStateSubscribed = false;
            }
        }

        private void DisarmGamepadSticks()
        {
            _gamepadLeftStickDisarmed = true;
            _gamepadRightStickDisarmed = true;
            _gamepadLeftDirection.Reset();
            ClearGamepadAim();
            StopGamepadPanning();
        }

        /* The aimed sector, -1 for none; the strip and the map follow */
        private void SetGamepadAim(int sector, long now)
        {
            if (_gamepadAimStepper.SetAim(sector, now))
            {
                Interlocked.Exchange(ref _gamepadAimSectorShown, _gamepadAimStepper.Sector);
                _gamepadHintsDirty = true;
            }
        }

        private void ClearGamepadAim()
        {
            bool wasAiming = _gamepadAimStepper.IsAiming;
            _gamepadAimStepper.Reset();
            Interlocked.Exchange(ref _gamepadAimSectorShown, -1);
            if (wasAiming)
                _gamepadHintsDirty = true;
        }

        /* The Facing control style */

        /* Ends a hold at its button's release, as a tap when it was not cancelled; the strip follows */
        private void EndGamepadHold(GHGamepadHoldTap hold, bool cancelled)
        {
            if (hold.IsHeld)
                _gamepadHintsDirty = true;
            if (cancelled)
                hold.Cancel();
            else
                hold.Release();
        }

        /* Ends X's turn hold. A direction still held then waits to be let go before it walks, because a turn must
           never step: the stick re-arms at its center, and a D-pad direction must be pressed again. */
        private void EndGamepadTurnHold(bool cancelled)
        {
            bool wasHeld = _gamepadTurnHold.IsHeld;
            EndGamepadHold(_gamepadTurnHold, cancelled);
            if (wasHeld)
            {
                _gamepadLeftStickDisarmed = true;
                _gamepadLeftDirection.Reset();
                ClearGamepadDPadWalk();
            }
        }

        /* X held and a direction: the hero faces it at no cost. The east or west part of a compass direction is asked
           of the engine through #face, unless that side is the one this hold already sent; then a turn still waiting
           is dropped. */
        private void TurnGamepadFacing(int direction)
        {
            _gamepadTurnHold.NoteUsed();
            _gamepadNeighborTurnWaiting = false;
            _gamepadFacing.Set(direction);
            int side = GHGamepadFacing.HorizontalSide(direction);
            if (side != 0)
                _gamepadFaceWantedSide = side != _gamepadFaceSentSide ? side : 0;
        }

        /* A step, run or attack of the controller turns the hero that way, and forgets the creature a step stopped at.
           The engine turns the sprite to its side itself, so a turn still waiting to be sent is dropped, and that side
           counts as sent. */
        private void NoteGamepadFacingStep(int sector)
        {
            _gamepadFacing.Set(sector);
            _gamepadNeighborTurnWaiting = false;
            _gamepadFaceWantedSide = 0;
            _gamepadBumpStopId = 0;
            int side = GHGamepadFacing.HorizontalSide(sector);
            if (side != 0)
                _gamepadFaceSentSide = side;
        }

        /* X held + L1: the hero faces the first creature next to it, and with each further tap of the same hold the
           next one, by GHGamepadNeighborOrder and at no cost. Nothing changes when there is none. */
        private void TurnGamepadToNextNeighbor()
        {
            _gamepadTurnHold.NoteUsed();
            _gamepadNeighborTurnWaiting = true;
            ResolveGamepadNeighborTurn();
        }

        /* Does the waiting turn once the game waits for a command that has not been answered yet. Commands wait for
           it, so that one after the tap goes the new way. */
        private void ResolveGamepadNeighborTurn()
        {
            if (!_gamepadNeighborTurnWaiting)
                return;
            GHGame game = GHApp.CurrentGHGame;
            if (game == null)
            {
                _gamepadNeighborTurnWaiting = false;
                return;
            }
            bool waiting;
            GHNeighborReport report = game.GetNeighborReport(out waiting);
            if (!waiting || (report != null && report.WaitSerial == _gamepadLastSentSerial))
                return;
            _gamepadNeighborTurnWaiting = false;
            int sector = report == null ? -1 : report.GetNextCreature(_gamepadNeighborTurned ? _gamepadFacing.Direction : -1);
            if (sector < 0)
                return;
            TurnGamepadFacing(sector);
            _gamepadNeighborTurned = true;
            _gamepadHintsDirty = true;
        }

        private enum GamepadStepCheck
        {
            Go,
            Stopped,
            Retry
        }

        /* Facing style: a step or run of the controller toward sector, by what the engine reported a plain step
           there would meet. A creature it would attack or a remembered unseen one stops it, a peaceful creature
           stops the first push and lets the next through, which displaces it, and a pet never stops it. A stopped
           hero faces the square at no cost, and the caller waits for the stick or the D-pad to be let go. Retry
           while the game is busy: the caller sends nothing and tries again on a later frame. The step goes ahead
           as in NetHack when the engine sends no reports, when the wait has none, such as a prefix's second key,
           and while the hero hallucinates. */
        private GamepadStepCheck CheckGamepadFacingStep(int sector)
        {
            GHGame game = GHApp.CurrentGHGame;
            if (GHApp.GamepadControlStyle != GHGamepadControlStyle.Facing || game == null || !game.ReportsNeighbors)
                return GamepadStepCheck.Go;
            bool waiting;
            GHNeighborReport report = game.GetNeighborReport(out waiting);
            if (!waiting)
                return GamepadStepCheck.Retry;
            if (report == null || report.Hallucinating)
                return GamepadStepCheck.Go;
            gui_neighbor_kinds kind = report.GetKind(sector);
            uint id = report.GetMonsterId(sector);
            if (GHGamepadBump.StepGoesAhead(kind, id, _gamepadBumpStopId))
                return GamepadStepCheck.Go;
            /* B held with a direction is a run even when it stops, so its release is no tap */
            _gamepadDashHold.NoteUsed();
            _gamepadBumpStopId = GHGamepadBump.IsPeaceful(kind) ? id : 0;
            TurnGamepadFacing(sector);
            _gamepadHintsDirty = true;
            return GamepadStepCheck.Stopped;
        }

        /* A in the Facing style: the engine chats with a peaceful creature it sees on the faced square and attacks
           anything else. Nothing happens while the hero faces itself, up or down. */
        private void EngageGamepadFacing(GHGamepadMapContext ctx, long now)
        {
            if (!GHGamepadFacing.IsCompass(_gamepadFacing.Direction))
                return;
            SignalGamepadBusyInput(ctx);
            SubmitGamepadKeys(GHGamepadMapContext.Normal, now, GHApp.MapCommand(GHApp.GamepadEngageCommand),
                GamepadFacingKeys[_gamepadFacing.Direction]);
            NoteGamepadFacingStep(_gamepadFacing.Direction);
        }

        /* A with B held waits a turn, and keeps waiting while both stay held */
        private void StepGamepadInPlace(GHGamepadMapContext ctx, long now)
        {
            SignalGamepadBusyInput(ctx);
            SubmitGamepadKeys(GHGamepadMapContext.Normal, now, GHApp.MapCommand('.'));
            _gamepadDashHold.NoteUsed();
            _gamepadStepRepeat.Start(now);
            _gamepadHintsDirty = true;
        }

        /* Y with B held shows or hides the message history, as More Messages in the Toggles radial does. It ends a
           held A + B, so that no turns pass behind the history. */
        private void ToggleGamepadMessageHistory()
        {
            _gamepadDashHold.NoteUsed();
            _gamepadStepRepeat.Stop();
            ToggleMessageNumberButton_Clicked(null, EventArgs.Empty);
            _gamepadHintsDirty = true;
        }

        /* The facing belongs to one game: a new game starts facing south */
        private void NoteGamepadFacingGame()
        {
            GHGame game = GHApp.CurrentGHGame;
            GHGame facingGame = null;
            if (_gamepadFacingGame == null ? game == null
                : _gamepadFacingGame.TryGetTarget(out facingGame) && ReferenceEquals(facingGame, game))
                return;
            _gamepadFacing.Reset();
            _gamepadNeighborTurnWaiting = false;
            _gamepadFaceWantedSide = 0;
            _gamepadFaceSentSide = 0;
            _gamepadBumpStopId = 0;
            _gamepadFacingGame = game == null ? null : new WeakReference<GHGame>(game);
        }

        /* R1's diagonal lock on the left stick and the D-pad, for their steps and turns and for the arrows on the map */
        private bool IsGamepadDiagonalLockOn
        {
            get { return GHGamepadFacing.IsDiagonalLockOn(GHApp.GamepadControlStyle, _gamepadLeftModifierHeld, _gamepadRightModifierHeld); }
        }

        /* UI thread: the direction the context commands go by: the faced one, Self, Up and Down included, in the Facing
           style while the controller is the active input. -1 for no facing: in the Standard style, with any other input
           or no controller, and in a replay. */
        private int GetGamepadFacedDirection()
        {
            return GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing && GHGamepadService.IsActive && !PlayingReplay
                ? _gamepadFacing.Direction : -1;
        }

        /* The state of the facing marker, of the diagonal lock's arrows and of the grid of a held X for the map
           paint: shown in the Facing style at the map's command level while the controller is the active input, the
           arrows while the lock is on, and the grid while X is held, unless Grid While Turning is off, and until it
           has faded out.
           The context is the one last noted, since this runs before it is resolved. */
        private void UpdateGamepadFacingShown()
        {
            bool shown = GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing && GHGamepadService.IsActive
                && (_gamepadContext == GHGamepadMapContext.Normal || _gamepadContext == GHGamepadMapContext.Busy);
            int direction = _gamepadFacing.Direction;
            Interlocked.Exchange(ref _gamepadFacingShown, shown ? direction : -1);
            Interlocked.Exchange(ref _gamepadFacedDirectionShown, GetGamepadFacedDirection());
            Interlocked.Exchange(ref _gamepadFacingLineShown,
                shown && _gamepadTurnHold.IsHeld && GHApp.GamepadFacingLine && GHGamepadFacing.IsCompass(direction) ? 1 : 0);
            if (!shown || !IsGamepadDiagonalLockOn)
                Interlocked.Exchange(ref _gamepadDiagonalLockSince, 0);
            else if (Interlocked.Read(ref _gamepadDiagonalLockSince) == 0)
                Interlocked.Exchange(ref _gamepadDiagonalLockSince, Stopwatch.GetTimestamp());
            Interlocked.Exchange(ref _gamepadTurnGridOpacity,
                _gamepadTurnGridFade.Update(shown && _gamepadTurnHold.IsHeld && GHApp.GamepadTurnGrid, Stopwatch.GetTimestamp()));
        }

        /* Every frame tick in the Facing style: A's action once the turn it waits for is over, the next turn of a held
           A + B, a turn's sprite side for the engine, and an armed direction answer that no prompt took */
        private void TickGamepadFacing(GHGamepadMapContext ctx, long now)
        {
            bool commandLevel = ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy;
            if (_gamepadEngageWaitingSince != 0)
            {
                /* A waits for a turn that still waits for the game, as long as a pending command may */
                if (!_gamepadNeighborTurnWaiting)
                {
                    _gamepadEngageWaitingSince = 0;
                    if (commandLevel)
                        EngageGamepadFacing(ctx, now);
                }
                else if (now - _gamepadEngageWaitingSince >= GamepadMsToTicks(GHConstants.GamepadPendingCommandMs))
                    _gamepadEngageWaitingSince = 0;
            }
            if (commandLevel && _gamepadStepRepeat.IsDue(now))
            {
                /* A due turn that the gate holds back signals the busy game, as a held direction does */
                if (TrySendGamepadKey(GHGamepadMapContext.Normal, GHApp.MapCommand('.')))
                    _gamepadStepRepeat.NoteSent(now);
                else
                    SignalGamepadBusyInput(ctx);
            }
            /* A turn waits for the game and sends no busy signal; the direction is east or west only, so a form
               that cannot move diagonally is never asked a diagonal */
            int side = _gamepadFaceWantedSide;
            if (side != 0 && ctx == GHGamepadMapContext.Normal && _gamepadPending == null
                && TrySendGamepadKeyPair(GHGamepadMapContext.Normal, GHApp.MapCommand(GHApp.GamepadFaceCommand),
                    GamepadSectorDirections[side > 0 ? 2 : 6]))
            {
                _gamepadFaceSentSide = side;
                _gamepadFaceWantedSide = 0;
            }
        }

        /* In the Facing style, with the controller as the active input, every direction prompt is answered with the
           faced direction, with no radial and no direction arrows. False otherwise, and the prompt is then shown. */
        private bool TryAnswerGamepadDirectionPromptByFacing()
        {
            if (GHApp.GamepadControlStyle != GHGamepadControlStyle.Facing || !GHGamepadService.IsActive)
                return false;
            _gamepadDirectionPromptHidden = true;
            _gamepadDirectionRadialTrigger = GHGamepadButton.Count;
            SubmitGamepadKeys(GHGamepadMapContext.GetDir, Stopwatch.GetTimestamp(), GamepadFacingKeys[_gamepadFacing.Direction]);
            return true;
        }

        /* The hero is confused or stunned, by the status line's condition bits: A then attacks, and does not chat */
        private static bool IsGamepadHeroConfusedOrStunned()
        {
            GHGame game = GHApp.CurrentGHGame;
            if (game == null)
                return false;
            long bits;
            lock (game.StatusFieldLock)
            {
                bits = game.StatusFields[(int)NhStatusFields.BL_CONDITION].Bits;
            }
            return (bits & ((1L << (int)bl_conditions.BL_COND_CONF) | (1L << (int)bl_conditions.BL_COND_STUN))) != 0;
        }

        /* IGHGamepadHandlingPage, IGHGamepadPopupPage, IGHGamepadFrameTickPage, IGHGamepadPointerPage */

        /* The map is in front and takes the presses. A replay's canvas buttons do nothing, so there a press ends controller mode. */
        public bool MayClaimPointerPress
        {
            get
            {
                GHGamepadMapContext ctx = ResolveGamepadContext();
                return IsGamepadMapLevel(ctx) && ctx != GHGamepadMapContext.Replay;
            }
        }

        public bool HandleGamepadButton(GHGamepadButtonEvent e)
        {
            long now = Stopwatch.GetTimestamp();
            GHGamepadMapContext ctx = ResolveGamepadContext();
            NoteGamepadContext(ctx, now);
            int b = (int)e.Button;
            if (b < 0 || b >= _gamepadButtonOwner.Length)
                return false;

            /* Releases end the layers, the held D-pad directions, and the direction radial's held R1 and D-pad wherever the
               press went; a shoulder released from an unused chord opens the Quick radial that the first shoulder down picks */
            if (e.Kind == GHGamepadButtonEventKind.Released)
            {
                if (e.Button == _gamepadDirectionRadialTrigger)
                    _gamepadDirectionRadialTrigger = GHGamepadButton.Count;
                _gamepadDirectionRadialPad.NoteReleased(e.Button);
                /* The Facing style's holds end here too, so that none is left held by a release another context took */
                if (e.Button == GHGamepadButton.X)
                    EndGamepadTurnHold(e.IsCancelled);
                else if (e.Button == GHGamepadButton.B)
                {
                    EndGamepadHold(_gamepadDashHold, e.IsCancelled);
                    _gamepadBClosedOverlay = false;
                }
                else if (e.Button == GHGamepadButton.LB)
                    EndGamepadHold(_gamepadFireTap, e.IsCancelled);
                if ((e.Button == GHGamepadButton.A || e.Button == GHGamepadButton.B) && _gamepadStepRepeat.IsActive)
                {
                    _gamepadStepRepeat.Stop();
                    _gamepadHintsDirty = true;
                }
                bool shoulder = (e.Button == GHGamepadButton.LB && _gamepadLeftModifierHeld)
                    || (e.Button == GHGamepadButton.RB && _gamepadRightModifierHeld);
                if (shoulder)
                {
                    bool chord = _gamepadShoulderChord && !e.IsCancelled;
                    GHGamepadButton first = _gamepadFirstShoulder;
                    _gamepadShoulderChord = false;
                    if (e.Button == GHGamepadButton.LB)
                        _gamepadLeftModifierHeld = false;
                    else
                        _gamepadRightModifierHeld = false;
                    if (!_gamepadLeftModifierHeld && !_gamepadRightModifierHeld)
                        _gamepadFirstShoulder = GHGamepadButton.Count;
                    _gamepadHintsDirty = true;
                    if (chord && (ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy) && !IsRadialMenuOpen)
                        OpenRadialMenu(BuildGamepadQuickRadial(first == GHGamepadButton.RB ? GHGamepadButton.LT : GHGamepadButton.RT));
                }
                else
                {
                    int dpadBit = GetGamepadDPadBit(e.Button);
                    _gamepadDPadHeld &= ~dpadBit;
                    _gamepadDPadZoomHeld &= ~dpadBit;
                    _gamepadDPadTurnHeld &= ~dpadBit;
                }
            }

            /* Later events of a press go only to the context that got its Pressed */
            GHGamepadMapContext family = GetGamepadOwnerFamily(ctx);
            if (e.Kind == GHGamepadButtonEventKind.Pressed)
            {
                _gamepadButtonOwner[b] = family;
            }
            else if (_gamepadButtonOwner[b] != family)
            {
                if (e.Kind == GHGamepadButtonEventKind.Released)
                    _gamepadButtonOwner[b] = GHGamepadMapContext.Inactive;
                return ctx != GHGamepadMapContext.Inactive;
            }

            bool handled = true;
            switch (ctx)
            {
                case GHGamepadMapContext.Inactive:
                    handled = false;
                    break;
                case GHGamepadMapContext.Radial:
                    if (!HandleRadialGamepadButton(e) && e.Button == GHGamepadButton.Menu && e.Kind == GHGamepadButtonEventKind.Pressed)
                    {
                        /* The radial closed itself; Menu then opens the game menu as on the map */
                        GHGamepadMapContext after = ResolveGamepadContext();
                        NoteGamepadContext(after, now);
                        if (IsGamepadMapLevel(after))
                        {
                            _gamepadButtonOwner[b] = GetGamepadOwnerFamily(after);
                            OpenGamepadGameMenu();
                        }
                    }
                    break;
                case GHGamepadMapContext.Dialog:
                    handled = TryHandleDialogGamepadButton(e);
                    break;
                default:
                    HandleMapLevelGamepadButton(ctx, e, now);
                    break;
            }
            UpdateGamepadHintStrip(_gamepadContext);
            return handled;
        }

        public void UpdateGamepadSticks(GHGamepadSticks sticks, double dtSeconds)
        {
            _gamepadLastSticks = sticks;
            long now = Stopwatch.GetTimestamp();
            GHGamepadMapContext ctx = ResolveGamepadContext();
            NoteGamepadContext(ctx, now);

            if (_gamepadLeftStickDisarmed && sticks.LeftMagnitude < GHConstants.GamepadStickReleaseMagnitude)
                _gamepadLeftStickDisarmed = false;
            if (_gamepadRightStickDisarmed && sticks.RightMagnitude < GHConstants.GamepadStickReleaseMagnitude)
                _gamepadRightStickDisarmed = false;

            switch (ctx)
            {
                case GHGamepadMapContext.Inactive:
                    break;
                case GHGamepadMapContext.Radial:
                    UpdateRadialSticks(sticks, dtSeconds);
                    break;
                case GHGamepadMapContext.Dialog:
                    UpdateDialogGamepadSticks(sticks, dtSeconds);
                    break;
                default:
                    UpdateMapGamepadSticks(ctx, sticks, dtSeconds, now);
                    break;
            }
        }

        public bool SendGamepadButtonToPopup(GHGamepadButtonEvent e)
        {
            return MessagePopup.HandleGamepadButton(e);
        }

        /* Every Poll, whatever the render loop, the setting or the window focus */
        public void GamepadFrameTick(long nowTicks)
        {
            TickRadialMenu();
            /* An aim never outlives the controller as the active input */
            if (_gamepadAimStepper.IsAiming && !GHGamepadService.IsActive)
                ClearGamepadAim();
            /* Before the return below, so that a controller that went away leaves no facing marker */
            UpdateGamepadFacingShown();
            if (!GHGamepadService.IsAvailable && _gamepadPending == null && !_gamepadHintShown
                && !GamepadCommandBarHidden && !GamepadStoneButtonsHidden)
                return;

            if (!_gamepadStateSubscribed)
            {
                GHGamepadService.StateChanged += GamepadService_StateChanged;
                _gamepadStateSubscribed = true;
            }

            GHGamepadMapContext ctx = ResolveGamepadContext();
            NoteGamepadContext(ctx, nowTicks);
            if (_gamepadAimStepper.IsAiming && (!GHApp.GamepadAimAndConfirmActive
                || (ctx != GHGamepadMapContext.Normal && ctx != GHGamepadMapContext.Busy)))
                ClearGamepadAim();
            NoteGamepadFacingGame();
            if (ctx == GHGamepadMapContext.Radial && GetGamepadDialogContext() != GHGamepadDialogContext.None)
            {
                /* A dialog that appears over the radial wins */
                DismissRadialMenu(GHRadialCloseReason.Superseded);
                ctx = ResolveGamepadContext();
                NoteGamepadContext(ctx, nowTicks);
            }
            ResolveGamepadNeighborTurn();
            FlushGamepadPending(ctx, nowTicks);
            if (GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing)
                TickGamepadFacing(ctx, nowTicks);
            ReopenGamepadDirectionRadial(ctx);
            UpdateGamepadHintStrip(ctx);
        }

        private void GamepadService_StateChanged()
        {
            _gamepadHintsDirty = true;
            UpdateGamepadHintStrip(_gamepadContext);
            /* The Status Screen's columns follow the active input; it returns to its top when the input changes */
            if (ShowExtendedStatusBar)
            {
                lock (_statusOffsetLock)
                {
                    _statusOffsetY = 0.0f;
                }
            }
        }

        /* The command gate and the pending slot */

        /* Whether the game waits for a key of the target context that the gamepad has not answered yet */
        private bool CanSendGamepadKey(GHGamepadMapContext target, out GHGame game, out int serial)
        {
            game = GHApp.CurrentGHGame;
            serial = 0;
            if (game == null || PlayingReplay)
                return false;
            int state = game.KeyWaitState;
            GHKeyWaitKind kind = GHGame.GetKeyWaitKind(state);
            serial = GHGame.GetKeyWaitSerial(state);
            if (serial == 0 || serial == _gamepadLastSentSerial)
                return false;
            switch (target)
            {
                case GHGamepadMapContext.Normal:
                    if (kind != GHKeyWaitKind.PosKey || !GameEnteredMoveloop || IsGamepadGetPosCursor(game.CursorTypeNow))
                        return false;
                    break;
                case GHGamepadMapContext.GetPos:
                    if (kind != GHKeyWaitKind.PosKey || !IsGamepadGetPosCursor(game.CursorTypeNow))
                        return false;
                    break;
                case GHGamepadMapContext.GetDir:
                    if (kind != GHKeyWaitKind.Direction)
                        return false;
                    break;
                case GHGamepadMapContext.UnknownWait:
                    if (kind != GHKeyWaitKind.GetChar && kind != GHKeyWaitKind.YnFunction)
                        return false;
                    break;
                default:
                    return false;
            }
            return !ShowNumberPad && GetGamepadDialogContext() == GHGamepadDialogContext.None;
        }

        /* One response per key, the first tagged with the wait's serial and the rest as its continuations */
        private void SendGamepadKeys(GHGame game, int serial, int[] keys)
        {
            _gamepadLastSentSerial = serial;
            int i;
            for (i = 0; i < keys.Length; i++)
            {
                GHResponse response = new GHResponse(game, GHRequestType.GetChar, keys[i]);
                response.WaitSerial = i == 0 ? serial : -serial;
                game.ResponseQueue.Enqueue(response);
            }
        }

        private bool TrySendGamepadKey(GHGamepadMapContext target, int key)
        {
            GHGame game;
            int serial;
            if (!CanSendGamepadKey(target, out game, out serial))
                return false;
            SendGamepadKeys(game, serial, new int[] { key });
            return true;
        }

        private bool TrySendGamepadKeyPair(GHGamepadMapContext target, int key1, int key2)
        {
            GHGame game;
            int serial;
            if (!CanSendGamepadKey(target, out game, out serial))
                return false;
            SendGamepadKeys(game, serial, new int[] { key1, key2 });
            return true;
        }

        /* Sends the command now when the gate is open; true also when it was dropped as unsendable. A command waits
           for a turn to a neighbor that waits for the game, because it may ask for the direction faced. */
        private bool TrySendGamepadCommand(GamepadCommand cmd)
        {
            if (_gamepadNeighborTurnWaiting && cmd.Target == GHGamepadMapContext.Normal)
                return false;
            GHGame game;
            int serial;
            if (!CanSendGamepadKey(cmd.Target, out game, out serial))
                return false;
            if (cmd.Keys != null && cmd.Keys.Length > 0)
                SendGamepadKeys(game, serial, cmd.Keys);
            return true;
        }

        /* A discrete button: sent now, else held in the pending slot, replacing any older pending command */
        private void SubmitGamepadCommand(GamepadCommand cmd, long now)
        {
            if (TrySendGamepadCommand(cmd))
            {
                _gamepadPending = null;
                return;
            }
            _gamepadPending = cmd;
            _gamepadPendingDeadline = now + GamepadMsToTicks(GHConstants.GamepadPendingCommandMs);
        }

        private void SubmitGamepadKeys(GHGamepadMapContext target, long now, params int[] keys)
        {
            GamepadCommand cmd = new GamepadCommand();
            cmd.Target = target;
            cmd.Keys = keys;
            SubmitGamepadCommand(cmd, now);
        }

        /* A pending command lives through Busy gaps and a closing radial, and dies in any other context */
        private static bool CanGamepadPendingSurvive(GamepadCommand cmd, GHGamepadMapContext ctx)
        {
            return ctx == cmd.Target || ctx == GHGamepadMapContext.Busy || ctx == GHGamepadMapContext.Radial;
        }

        private void FlushGamepadPending(GHGamepadMapContext ctx, long now)
        {
            GamepadCommand cmd = _gamepadPending;
            if (cmd == null)
                return;
            if (now >= _gamepadPendingDeadline || !CanGamepadPendingSurvive(cmd, ctx))
                _gamepadPending = null;
            else if (TrySendGamepadCommand(cmd))
                _gamepadPending = null;
        }

        /* B while the game is busy: one untagged Escape per busy period, read by the next wait, which stops running,
           traveling and occupations. True when the busy period is long enough to interrupt, whether this press sent
           the Escape or an earlier one of the period did. */
        private bool InterruptGamepadBusy(long now)
        {
            if (now - _gamepadBusySinceTicks < GamepadMsToTicks(GHConstants.GamepadInterruptMinBusyMs))
                return false;
            if (_gamepadInterruptSent)
                return true;
            GHGame game = GHApp.CurrentGHGame;
            if (game == null || PlayingReplay)
                return false;
            game.ResponseQueue.Enqueue(new GHResponse(game, GHRequestType.GetChar, GHConstants.CancelChar));
            _gamepadInterruptSent = true;
            return true;
        }

        /* Map-level buttons */

        private void HandleMapLevelGamepadButton(GHGamepadMapContext ctx, GHGamepadButtonEvent e, long now)
        {
            switch (ctx)
            {
                case GHGamepadMapContext.Normal:
                case GHGamepadMapContext.Busy:
                    HandleNormalGamepadButton(ctx, e, now);
                    break;
                case GHGamepadMapContext.GetPos:
                    HandleGetPosGamepadButton(e, now);
                    break;
                case GHGamepadMapContext.GetDir:
                    HandleGetDirGamepadButton(e, now);
                    break;
                case GHGamepadMapContext.Replay:
                    HandleReplayGamepadButton(e);
                    break;
                case GHGamepadMapContext.NumberPad:
                    if (e.Button == GHGamepadButton.B && e.Kind == GHGamepadButtonEventKind.Pressed)
                        GenericButton_Clicked(this, EventArgs.Empty, GHConstants.CancelChar); /* also hides the pad */
                    break;
                case GHGamepadMapContext.UnknownWait:
                    if (e.Button == GHGamepadButton.B && e.Kind == GHGamepadButtonEventKind.Pressed)
                        TrySendGamepadKey(GHGamepadMapContext.UnknownWait, GHConstants.CancelChar);
                    break;
                default:
                    break;
            }
        }

        /* Normal and Busy. L1 and R1 are hold modifiers sampled when another button goes down: L1 for A, B, X, Y,
           Menu and the triggers, R1 for the D-pad, the left stick, View and the triggers. A trigger alone runs its
           command, and with its own side's modifier (L1 + R2, R1 + L2) its secondary command; a direction prompt
           either raises while the trigger is held opens the direction radial. With the other side's modifier, or
           both, a trigger does nothing, and a back grip does nothing with either. Both shoulders held and released
           with nothing pressed in between open a Quick radial: Right Quick when L1 went down first, Left Quick when
           R1 did. L3 arms a run for the next direction, and any other command button disarms it, B doing nothing
           else. With Aim and Confirm, the left stick aims and A, or R1 + A to run, moves to the aimed square. In Busy,
           game input signals the game, which the command gate would otherwise hold back unseen.
           The Facing control style changes the unmodified buttons and R1. The hero faces a compass direction, itself,
           up or down; every step, run and attack of the controller faces its way, and every direction prompt is
           answered with the facing. A engages a faced compass square at once: the engine chats with a peaceful
           creature it sees there and attacks anything else. With B held, A waits a turn, and held keeps doing so,
           Y shows or hides the message history, and L1, L2, R2, L3 and the grips do nothing. Y alone picks up. X, B
           and L1 are holds that act as a tap when released within the long-press time, L1 within
           GamepadFireTapMaxMs, with nothing done meanwhile:
           X held turns in place with the stick at no cost, and its tap runs the context action, or opens the Actions
           radial on its commands; B held runs and its tap opens the inventory, or the equipment when R1 was held at
           the press; and L1's tap fires the way the hero faces. While X is held, L1 faces the next creature beside
           the hero, L3, or L1 with R1, the hero itself, the D-pad faces up and down and rotates through every facing,
           and View switches the facing line. Under L1, A opens the commands, B searches, X repeats and Y is Pick and
           Stash; under L1 + R1, A opens the context page, B is Search 20, X rests and Y waits. View's tap toggles the
           minimap, and R1 + View the alternative zoom. R1 held locks the stick and the D-pad to diagonals, and the
           D-pad zooms with L1 + R1. R1 + A does nothing. */
        private void HandleNormalGamepadButton(GHGamepadMapContext ctx, GHGamepadButtonEvent e, long now)
        {
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            bool mod = _gamepadLeftModifierHeld;
            bool rightMod = _gamepadRightModifierHeld;
            bool facing = GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing;
            GHGamepadMapContext normal = GHGamepadMapContext.Normal;
            /* An ignored press counts as none, so B's tap stays a tap */
            if (facing && (_gamepadDashHold.IsHeld || _gamepadBClosedOverlay)
                && GHGamepadFacing.IsIgnoredWithDash(e.Button, _gamepadTurnHold.IsHeld))
                return;
            /* Nor does one under L1 or R1 end L1's tap or the shoulders' Quick radial */
            if (GHGamepadFacing.IsIgnoredWithModifiers(e.Button, mod, rightMod))
                return;
            if (pressed && _gamepadShoulderChord && e.Button != GHGamepadButton.LB && e.Button != GHGamepadButton.RB)
            {
                _gamepadShoulderChord = false;
                _gamepadHintsDirty = true;
            }
            if (pressed && facing)
            {
                /* A hold that another button used is no tap */
                if (e.Button != GHGamepadButton.X)
                    _gamepadTurnHold.NoteUsed();
                if (e.Button != GHGamepadButton.B)
                    _gamepadDashHold.NoteUsed();
                if (e.Button != GHGamepadButton.LB)
                    _gamepadFireTap.NoteUsed();
            }
            if (pressed && _gamepadRunArmed && !KeepsGamepadRunArmed(e.Button)
                && !(e.Button == GHGamepadButton.A && _gamepadAimStepper.IsAiming && !mod))
            {
                SetGamepadRunArmed(false);
                if (e.Button == GHGamepadButton.B)
                    return;
            }
            switch (e.Button)
            {
                case GHGamepadButton.LB:
                    if (facing && _gamepadTurnHold.IsHeld)
                    {
                        /* X held: L1 faces the next creature beside the hero, or with R1 the hero itself, and is
                           neither the L1 layer nor a Fire tap */
                        if (pressed && rightMod)
                            TurnGamepadFacing(GHGamepadFacing.Self);
                        else if (pressed)
                            TurnGamepadToNextNeighbor();
                        break;
                    }
                    if (pressed)
                    {
                        NoteGamepadShoulderPressed(GHGamepadButton.LB, rightMod);
                        _gamepadLeftModifierHeld = true;
                        _gamepadHintsDirty = true;
                        if (facing && !rightMod)
                            _gamepadFireTap.Press();
                    }
                    else if (facing && e.Kind == GHGamepadButtonEventKind.ShortPressed
                        && _gamepadFireTap.TakeTap(e.HeldSeconds, GHConstants.GamepadFireTapMaxMs))
                    {
                        /* Fire may first ask which item to fire, where a direction key would pick an inventory
                           letter: its direction prompt, when it comes, gets the facing as every prompt does */
                        SignalGamepadBusyInput(ctx);
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand('f'));
                    }
                    break;
                case GHGamepadButton.RB:
                    if (pressed)
                    {
                        /* The D-pad zooms while R1 is held, and a walking direction must be pressed again */
                        NoteGamepadShoulderPressed(GHGamepadButton.RB, mod);
                        _gamepadRightModifierHeld = true;
                        _gamepadHintsDirty = true;
                        ClearGamepadDPadWalk();
                    }
                    break;
                case GHGamepadButton.A:
                    if (e.Kind == GHGamepadButtonEventKind.Released)
                        _gamepadAimStepper.ReleaseConfirm();
                    if (!pressed)
                        break;
                    if (mod && rightMod)
                    {
                        /* The Actions radial on its context page, running nothing */
                        OpenRadialMenu(BuildGamepadActionsRadial(ctx, false));
                    }
                    else if (mod)
                    {
                        /* The commands radial */
                        OpenRadialMenu(BuildGamepadActionsRadial(ctx, true));
                    }
                    else if (facing)
                    {
                        /* With B held A waits a turn; alone it engages at once, or after a turn to the next creature
                           that still waits for the game, so that it goes the new way */
                        if (rightMod)
                        {
                            /* Unused */
                        }
                        else if (_gamepadDashHold.IsHeld)
                            StepGamepadInPlace(ctx, now);
                        else if (_gamepadBClosedOverlay)
                        {
                            /* Nothing: the B held closed an overlay */
                        }
                        else if (_gamepadNeighborTurnWaiting)
                            _gamepadEngageWaitingSince = now;
                        else
                            EngageGamepadFacing(ctx, now);
                    }
                    else if (_gamepadAimStepper.IsAiming)
                        StepGamepadAim(ctx, now, rightMod || _gamepadRunArmed);
                    else
                        RunGamepadContextOrCommands(ctx);
                    break;
                case GHGamepadButton.B:
                    if (!pressed)
                    {
                        if (facing && e.Kind == GHGamepadButtonEventKind.ShortPressed && _gamepadDashHold.TakeTap())
                        {
                            SignalGamepadBusyInput(ctx);
                            SubmitGamepadKeys(normal, now, GHApp.MapCommand(_gamepadBWithRightModifier ? ']' : 'i')); /* Equipment or Inventory */
                        }
                        break;
                    }
                    if (mod && rightMod)
                    {
                        /* The Facing style's Search 20; unused in the Standard style */
                        if (facing)
                        {
                            SignalGamepadBusyInput(ctx);
                            SubmitGamepadKeys(normal, now, GetCommandButtonKeySequence(-102)); /* Search 20 */
                        }
                    }
                    else if (mod && !facing)
                    {
                        SignalGamepadBusyInput(ctx);
                        SubmitGamepadKeys(normal, now, GetCommandButtonKeySequence(-102)); /* Search 20 */
                    }
                    else if (CloseGamepadOverlay())
                    {
                        /* Closed the Extended Status Bar or the message history; an A waiting for a turn does nothing,
                           nor does an A or a Y pressed while this B is down */
                        _gamepadEngageWaitingSince = 0;
                        _gamepadBClosedOverlay = true;
                    }
                    else if (facing && !mod)
                    {
                        _gamepadBWithRightModifier = rightMod;
                        if (ctx == GHGamepadMapContext.Busy)
                        {
                            /* A press that interrupted is no tap; one in a busy moment too short to interrupt is */
                            SignalGamepadBusyInput(ctx);
                            bool interrupted = InterruptGamepadBusy(now);
                            _gamepadDashHold.Press();
                            if (interrupted)
                                _gamepadDashHold.NoteUsed();
                        }
                        else
                            _gamepadDashHold.Press();
                        _gamepadHintsDirty = true;
                    }
                    else if (ctx == GHGamepadMapContext.Busy)
                    {
                        SignalGamepadBusyInput(ctx);
                        InterruptGamepadBusy(now);
                    }
                    else
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand('s'));
                    break;
                case GHGamepadButton.X:
                    if (facing && e.Kind == GHGamepadButtonEventKind.ShortPressed)
                    {
                        if (_gamepadTurnHold.TakeTap())
                        {
                            /* The context action, or the Actions radial on its commands when there is none */
                            RunGamepadContextOrCommands(ctx);
                        }
                        break;
                    }
                    if (!pressed)
                        break;
                    if (facing && !mod)
                    {
                        /* The turn hold; a new hold's first turn always reaches the engine, whatever has turned
                           the sprite since */
                        _gamepadTurnHold.Press();
                        _gamepadNeighborTurned = false;
                        _gamepadFaceSentSide = 0;
                        _gamepadHintsDirty = true;
                        break;
                    }
                    /* The Facing style has Repeat under L1, and Rest under L1 + R1; the Standard style has Pick up
                       alone, and Pick and Stash under L1 */
                    SignalGamepadBusyInput(ctx);
                    if (facing && rightMod)
                        SubmitGamepadKeys(normal, now, GetCommandButtonKeySequence(-103)); /* Rest */
                    else if (facing)
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand(GHUtils.Ctrl('a'))); /* Repeat */
                    else
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand(mod ? ';' : ','));
                    break;
                case GHGamepadButton.Y:
                    if (!pressed)
                        break;
                    if (facing && !mod && _gamepadDashHold.IsHeld)
                    {
                        ToggleGamepadMessageHistory();
                        break;
                    }
                    if (facing && !mod && _gamepadBClosedOverlay)
                        break;
                    SignalGamepadBusyInput(ctx);
                    if (facing) /* Pick up at once, with no wait for B; Wait, or Pick and Stash */
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand(!mod ? ',' : rightMod ? '.' : ';'));
                    else if (mod && rightMod)
                        SubmitGamepadKeys(normal, now, GetCommandButtonKeySequence(-103)); /* Rest */
                    else if (mod)
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand('.'));
                    else
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand(GHUtils.Ctrl('a'))); /* Repeat */
                    break;
                case GHGamepadButton.RT:
                    if (!pressed)
                        break;
                    if (mod && !rightMod)
                        RunGamepadTriggerSecondaryCommand(ctx, GHGamepadButton.RT, now);
                    else if (rightMod && !mod)
                    {
                        /* Unused */
                    }
                    else
                        RunGamepadTriggerCommand(ctx, GHGamepadButton.RT, now);
                    break;
                case GHGamepadButton.LT:
                    if (!pressed)
                        break;
                    if (rightMod && !mod)
                        RunGamepadTriggerSecondaryCommand(ctx, GHGamepadButton.LT, now);
                    else if (mod && !rightMod)
                    {
                        /* Unused */
                    }
                    else
                        RunGamepadTriggerCommand(ctx, GHGamepadButton.LT, now);
                    break;
                case GHGamepadButton.View:
                    /* A tap acts on release; L1 and R1 count as they were when View went down. With X held in the
                       Facing style View switches the facing line at its press, and its tap does nothing. In the
                       Facing style its tap toggles the minimap, or with R1 the alternative zoom, and does nothing
                       with L1. */
                    if (pressed)
                    {
                        _gamepadViewTogglesLine = facing && _gamepadTurnHold.IsHeld;
                        if (_gamepadViewTogglesLine)
                        {
                            GHApp.ToggleGamepadFacingLine();
                            _gamepadHintsDirty = true;
                        }
                        else
                        {
                            _gamepadViewWithRightModifier = rightMod;
                            _gamepadViewWithLeftModifier = mod;
                        }
                    }
                    else if (e.Kind == GHGamepadButtonEventKind.ShortPressed && !_gamepadViewTogglesLine)
                    {
                        if (!facing)
                        {
                            SignalGamepadBusyInput(ctx);
                            SubmitGamepadKeys(normal, now, GHApp.MapCommand(_gamepadViewWithRightModifier ? ']' : 'i'));
                        }
                        else if (_gamepadViewWithLeftModifier)
                        {
                            /* Unused */
                        }
                        else if (_gamepadViewWithRightModifier)
                            ToggleZoomAlternateButton_Clicked(ToggleZoomAlternateButton, EventArgs.Empty);
                        else
                            ToggleZoomMiniButton_Clicked(ToggleZoomMiniButton, EventArgs.Empty);
                    }
                    break;
                case GHGamepadButton.Menu:
                    if (!pressed)
                        break;
                    if (mod)
                    {
                        SignalGamepadBusyInput(ctx);
                        SubmitGamepadKeys(normal, now, GHApp.MapCommand('A'));
                    }
                    else
                        OpenGamepadGameMenu();
                    break;
                case GHGamepadButton.L3:
                    if (!pressed)
                        break;
                    if (facing && _gamepadTurnHold.IsHeld)
                        TurnGamepadFacing(GHGamepadFacing.Self);
                    else if (rightMod && !mod)
                        CenterGamepadMapOnHero();
                    else if (!rightMod && !mod)
                        SetGamepadRunArmed(!_gamepadRunArmed);
                    break;
                case GHGamepadButton.R3:
                    if (pressed)
                        OpenRadialMenu(BuildGamepadTogglesRadial());
                    break;
                case GHGamepadButton.DPadUp:
                case GHGamepadButton.DPadDown:
                case GHGamepadButton.DPadLeft:
                case GHGamepadButton.DPadRight:
                    /* The D-pad zooms with R1, and in the Facing style, where R1 locks diagonals, with L1 + R1 */
                    HandleNormalGamepadDPad(e, facing ? mod && rightMod : rightMod, now);
                    break;
                case GHGamepadButton.L4:
                case GHGamepadButton.L5:
                case GHGamepadButton.R4:
                case GHGamepadButton.R5:
                    if (pressed)
                        ExecuteGamepadBoundCommand(ctx, GHApp.GetGamepadGripCommand(e.Button));
                    break;
                default:
                    break;
            }
        }

        /* A shoulder going down: the first of the two, or the second, which starts a chord */
        private void NoteGamepadShoulderPressed(GHGamepadButton shoulder, bool otherHeld)
        {
            if (otherHeld)
                _gamepadShoulderChord = true;
            else
            {
                _gamepadFirstShoulder = shoulder;
                _gamepadShoulderChord = false;
            }
        }

        private void SetGamepadRunArmed(bool armed)
        {
            if (_gamepadRunArmed == armed)
                return;
            _gamepadRunArmed = armed;
            _gamepadHintsDirty = true;
        }

        /* Directions use the armed run, and L1 and R1 only change layers; the virtual stick directions are not presses */
        private static bool KeepsGamepadRunArmed(GHGamepadButton button)
        {
            switch (button)
            {
                case GHGamepadButton.L3:
                case GHGamepadButton.LB:
                case GHGamepadButton.RB:
                case GHGamepadButton.DPadUp:
                case GHGamepadButton.DPadDown:
                case GHGamepadButton.DPadLeft:
                case GHGamepadButton.DPadRight:
                    return true;
                default:
                    return button >= GHGamepadButton.LeftStickUp;
            }
        }

        /* Aim and Confirm: A steps in the aimed direction, or runs there once; the first step goes through the
           pending slot, so a press during a busy turn is kept */
        private void StepGamepadAim(GHGamepadMapContext ctx, long now, bool run)
        {
            if (!_gamepadAimStepper.PressConfirm(now, !run))
                return;
            SignalGamepadBusyInput(ctx);
            int dir = GamepadSectorDirections[_gamepadAimStepper.Sector];
            if (run)
            {
                SubmitGamepadKeys(GHGamepadMapContext.Normal, now, MapK(nh_keyfunc.NHKF_RUN), dir);
                SetGamepadRunArmed(false);
            }
            else
                SubmitGamepadKeys(GHGamepadMapContext.Normal, now, dir);
        }

        /* The offered context buttons: none does nothing here, one runs as its radial pick would, and several open the
           Actions radial on its context page, as does Untrap alone, which can set the trap off. Returns how many there
           are, or -1 while a direction prompt has replaced them. */
        private int RunGamepadContextCommand(GHGamepadMapContext ctx)
        {
            ContextMenuButton first;
            int count = CountGamepadContextCommands(GHApp.CurrentGHGame, GetGamepadFacedDirection(), false, out first);
            if (count == 1 && first.DefCommand != GHUtils.Meta('u'))
            {
                SignalGamepadBusyInput(ctx);
                ExecuteRadialCommand(first.BtnCommand, GHGamepadMapContext.Normal);
            }
            else if (count > 0)
                OpenRadialMenu(BuildGamepadActionsRadial(ctx, false));
            return count;
        }

        /* The context command, or the Actions radial on its commands when there is none: A in the Standard style
           and X's tap in the Facing style */
        private void RunGamepadContextOrCommands(GHGamepadMapContext ctx)
        {
            if (RunGamepadContextCommand(ctx) == 0)
                OpenRadialMenu(BuildGamepadActionsRadial(ctx, true));
        }

        /* How many context buttons are offered with facedDirection faced, and the first one; -1 when tryOnly finds the
           lock taken, and while the buttons are those of a direction prompt */
        private static int CountGamepadContextCommands(GHGame game, int facedDirection, bool tryOnly, out ContextMenuButton first)
        {
            first = null;
            if (game == null)
                return 0;
            int count = 0;
            bool lockTaken = false;
            try
            {
                if (tryOnly)
                    Monitor.TryEnter(game._contextMenuDataLock, ref lockTaken);
                else
                    Monitor.Enter(game._contextMenuDataLock, ref lockTaken);
                if (!lockTaken)
                    return -1;
                foreach (ContextMenuButton button in game._contextMenuData)
                {
                    if (button == null || !GHGamepadFacing.IsContextButtonOffered(button.Sector, facedDirection))
                        continue;
                    if (button.IsDirectionPrompt)
                        return -1;
                    if (count == 0)
                        first = button;
                    count++;
                }
            }
            finally
            {
                if (lockTaken)
                    Monitor.Exit(game._contextMenuDataLock);
            }
            return count;
        }

        /* The D-pad in Normal and Busy. Pressed with its zoom modifier, R1, or L1 + R1 in the Facing style, it zooms,
           Up and Down one step here and on through UpdateGamepadDPadZoom while held; with X held in the Facing style
           it turns the hero; Up and Down scroll the message history while it is shown; otherwise its press joins the
           walking set that UpdateGamepadDPadWalk steps with. */
        private void HandleNormalGamepadDPad(GHGamepadButtonEvent e, bool zoom, long now)
        {
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            bool repeat = e.Kind == GHGamepadButtonEventKind.Repeat;
            int bit = GetGamepadDPadBit(e.Button);
            bool vertical = e.Button == GHGamepadButton.DPadUp || e.Button == GHGamepadButton.DPadDown;
            if (pressed && zoom)
                _gamepadDPadZoomHeld |= bit;
            if ((_gamepadDPadZoomHeld & bit) != 0)
            {
                if (vertical && pressed)
                {
                    _gamepadDPadZoomSinceTicks = now;
                    ZoomGamepadMap(e.Button == GHGamepadButton.DPadDown ? 1f / GHConstants.GamepadZoomPressRatio : GHConstants.GamepadZoomPressRatio);
                }
                else if (pressed && e.Button == GHGamepadButton.DPadLeft)
                    ToggleZoomMiniButton_Clicked(ToggleZoomMiniButton, EventArgs.Empty);
                else if (pressed && e.Button == GHGamepadButton.DPadRight)
                    SetZoomNormalInCurrentMode();
                return;
            }
            if (GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing && _gamepadTurnHold.IsHeld)
            {
                /* X held: with R1, Up and Down face upward and downward, and Left and Right rotate through the
                   facings, on while held; without it, a press faces the compass direction of the D-pad directions
                   pressed under X, and a release turns nothing. None joins the walking set. */
                if (_gamepadRightModifierHeld)
                {
                    if (vertical)
                    {
                        if (pressed)
                            TurnGamepadFacing(e.Button == GHGamepadButton.DPadUp ? GHGamepadFacing.Up : GHGamepadFacing.Down);
                    }
                    else if (pressed || repeat)
                        TurnGamepadFacing(GHGamepadFacing.Step(_gamepadFacing.Direction, e.Button == GHGamepadButton.DPadRight ? 1 : -1));
                }
                else if (pressed)
                {
                    _gamepadDPadTurnHeld |= bit;
                    int sector = GetGamepadDPadSector(_gamepadDPadTurnHeld);
                    if (sector >= 0)
                        TurnGamepadFacing(sector);
                }
                return;
            }
            if (vertical && ForceAllMessages && (_gamepadDPadHeld & bit) == 0)
            {
                if (pressed || repeat)
                    ScrollMessages(e.Button == GHGamepadButton.DPadDown ? -GHConstants.GamepadMessageScrollStep : GHConstants.GamepadMessageScrollStep);
                return;
            }
            if (pressed)
            {
                _gamepadDPadHeld |= bit;
                _gamepadDPadOwed |= bit;
            }
        }

        /* Scales the zoom of the current mode about the canvas center */
        private void ZoomGamepadMap(float ratio)
        {
            float canvasWidth, canvasHeight;
            lock (_savedCanvasLock)
            {
                canvasWidth = _savedCanvasWidth;
                canvasHeight = _savedCanvasHeight;
            }
            if (canvasWidth <= 0 || canvasHeight <= 0)
                return;
            SKPoint center = new SKPoint(canvasWidth / 2, canvasHeight / 2);
            AdjustZoomByRatio(ratio, center, center, center);
            MapFontShowPercentageDecimal = false;
        }

        /* A held D-pad Up or Down with R1 zooms at a constant rate; both together cancel */
        private void UpdateGamepadDPadZoom(long now, double dtSeconds)
        {
            int vertical = _gamepadDPadZoomHeld & (GamepadDPadUpBit | GamepadDPadDownBit);
            if ((vertical != GamepadDPadUpBit && vertical != GamepadDPadDownBit)
                || now - _gamepadDPadZoomSinceTicks < GamepadMsToTicks(GHConstants.GamepadZoomHoldDelayMs))
                return;
            float ratio = GHGamepadMath.GetZoomRatio(dtSeconds, GHConstants.GamepadZoomDoublingSeconds);
            if (ratio != 1f)
                ZoomGamepadMap(vertical == GamepadDPadUpBit ? ratio : 1f / ratio);
        }

        private static int GetGamepadDPadBit(GHGamepadButton button)
        {
            return GHGamepadDPad.GetBit(button);
        }

        /* The compass sector 0-7 of a set of D-pad bits; opposite directions cancel, and -1 is no direction */
        private static int GetGamepadDPadSector(int bits)
        {
            return GHGamepadDPad.GetSector(bits);
        }

        private void ClearGamepadDPadWalk()
        {
            _gamepadDPadHeld = 0;
            _gamepadDPadPrevHeld = 0;
            _gamepadDPadOwed = 0;
            _gamepadDPadTurnHeld = 0;
            _gamepadDPadDirection.Reset();
        }

        /* D-pad walking, one step per press and per repeat in the direction of the held set, through the same gate as
           the left stick. A press waits the stick's settle time, so two presses a moment apart give one diagonal
           step. A press released before its step steps at once, through the pending slot, in the direction of the set
           it was part of. A release that leaves a direction held continues after the first repeat delay. An armed
           run sends its prefix with the direction, once per direction. The deflected left stick wins.
           In the Facing style R1 does not stop the D-pad but locks it to diagonals, so that one direction is no
           direction; the D-pad stops for the zoom with L1 + R1. X held turns the hero in HandleNormalGamepadDPad
           instead of stepping, and B held runs like an armed run. In the Facing style a step toward a creature the
           hero sees may stop at it instead; see CheckGamepadFacingStep. */
        private void UpdateGamepadDPadWalk(GHGamepadMapContext ctx, long now)
        {
            GamepadStickDirection d = _gamepadDPadDirection;
            int held = _gamepadDPadHeld;
            int prevHeld = _gamepadDPadPrevHeld;
            _gamepadDPadPrevHeld = held;
            bool facing = GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing;
            bool zoomModifier = facing ? _gamepadRightModifierHeld && _gamepadLeftModifierHeld : _gamepadRightModifierHeld;
            if ((ctx != GHGamepadMapContext.Normal && ctx != GHGamepadMapContext.Busy) || zoomModifier
                || _gamepadLeftDirection.Active)
            {
                d.Reset();
                _gamepadDPadOwed = 0;
                return;
            }
            bool diagonalLock = IsGamepadDiagonalLockOn;

            if (facing && _gamepadTurnHold.IsHeld)
            {
                /* X held: the D-pad's presses turn in HandleNormalGamepadDPad, and none is owed a step */
                _gamepadDPadOwed = 0;
                d.Reset();
                return;
            }

            int sector = GetGamepadDPadSector(held);
            if (diagonalLock && !GHGamepadFacing.IsDiagonal(sector))
                sector = -1;
            if (facing && sector >= 0)
                _gamepadFireTap.NoteUsed();
            bool run = _gamepadRunArmed || (facing && _gamepadDashHold.IsHeld);
            if ((_gamepadDPadOwed & ~held) != 0)
            {
                int paidSector = GetGamepadDPadSector(prevHeld | _gamepadDPadOwed);
                if (diagonalLock && !GHGamepadFacing.IsDiagonal(paidSector))
                    paidSector = -1;
                if (paidSector >= 0)
                {
                    GamepadStepCheck paidCheck = CheckGamepadFacingStep(paidSector);
                    if (paidCheck == GamepadStepCheck.Retry)
                    {
                        /* The game is busy: the press stays owed, and the busy game is signaled */
                        SignalGamepadBusyInput(ctx);
                        return;
                    }
                    if (paidCheck == GamepadStepCheck.Stopped)
                    {
                        ClearGamepadDPadWalk();
                        d.Reset();
                        return;
                    }
                    SignalGamepadBusyInput(ctx);
                    if (run)
                    {
                        SubmitGamepadKeys(GHGamepadMapContext.Normal, now, MapK(nh_keyfunc.NHKF_RUN), GamepadSectorDirections[paidSector]);
                        SetGamepadRunArmed(false);
                    }
                    else
                        SubmitGamepadKeys(GHGamepadMapContext.Normal, now, GamepadSectorDirections[paidSector]);
                    if (facing)
                    {
                        NoteGamepadFacingStep(paidSector);
                        _gamepadFireTap.NoteUsed();
                        _gamepadDashHold.NoteUsed();
                    }
                }
                _gamepadDPadOwed = 0;
                if (sector >= 0)
                {
                    d.Family = GamepadFamilyWalk;
                    d.Active = true;
                    d.Sector = sector;
                    d.SectorSinceTicks = now;
                    d.FirstStep = false;
                    d.NextStepTicks = now + GamepadMsToTicks(GHConstants.GamepadWalkFirstRepeatDelayMs);
                }
            }
            if (sector < 0)
            {
                d.Reset();
                return;
            }

            if (sector != d.Sector)
            {
                bool fresh = d.Sector < 0 || _gamepadDPadOwed != 0;
                d.Family = GamepadFamilyWalk;
                d.Active = true;
                d.Sector = sector;
                d.SectorSinceTicks = now;
                d.FirstStep = fresh;
                d.RunSent = false;
                d.NextStepTicks = fresh ? now : now + GamepadMsToTicks(GHConstants.GamepadWalkFirstRepeatDelayMs);
            }
            bool settled = !d.FirstStep || now - d.SectorSinceTicks >= GamepadMsToTicks(GHConstants.GamepadWalkSettleMs);
            if (!settled || d.RunSent || now < d.NextStepTicks)
                return;
            GamepadStepCheck heldCheck = CheckGamepadFacingStep(sector);
            if (heldCheck == GamepadStepCheck.Retry)
            {
                SignalGamepadBusyInput(ctx);
                return;
            }
            if (heldCheck == GamepadStepCheck.Stopped)
            {
                /* Stopped at a creature: a direction walks again once it is pressed again */
                ClearGamepadDPadWalk();
                d.Reset();
                return;
            }
            if (run)
            {
                /* B held with a direction is a run, not a tap, also while the gate holds the run back */
                if (facing)
                    _gamepadDashHold.NoteUsed();
                if (TrySendGamepadKeyPair(GHGamepadMapContext.Normal, MapK(nh_keyfunc.NHKF_RUN), GamepadSectorDirections[sector]))
                {
                    d.RunSent = true;
                    _gamepadDPadOwed = 0;
                    SetGamepadRunArmed(false);
                    if (facing)
                        NoteGamepadFacingStep(sector);
                }
                else
                    SignalGamepadBusyInput(ctx);
            }
            else if (TrySendGamepadKey(GHGamepadMapContext.Normal, GamepadSectorDirections[sector]))
            {
                d.NextStepTicks = now + GamepadMsToTicks(d.FirstStep ? GHConstants.GamepadWalkFirstRepeatDelayMs : GHConstants.GamepadWalkRepeatIntervalMs);
                d.FirstStep = false;
                _gamepadDPadOwed = 0;
                if (facing)
                    NoteGamepadFacingStep(sector);
            }
            else
            {
                /* A due step that the gate holds back signals the busy game */
                SignalGamepadBusyInput(ctx);
            }
        }

        private void HandleGetPosGamepadButton(GHGamepadButtonEvent e, long now)
        {
            bool pressed = e.Kind == GHGamepadButtonEventKind.Pressed;
            GHGamepadMapContext getPos = GHGamepadMapContext.GetPos;
            switch (e.Button)
            {
                case GHGamepadButton.A:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_PICK));
                    break;
                case GHGamepadButton.B:
                    if (pressed && !CloseGamepadOverlay())
                        SubmitGamepadKeys(getPos, now, GHConstants.CancelChar);
                    break;
                case GHGamepadButton.X:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_OBJ_NEXT));
                    break;
                case GHGamepadButton.Y:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_SELF));
                    break;
                case GHGamepadButton.LB:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_INTERESTING_PREV));
                    break;
                case GHGamepadButton.RB:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_INTERESTING_NEXT));
                    break;
                case GHGamepadButton.LT:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_MON_PREV));
                    break;
                case GHGamepadButton.RT:
                    if (pressed)
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_MON_NEXT));
                    break;
                case GHGamepadButton.View:
                    /* Details: a look's verbose pick, which opens the encyclopedia entry without asking */
                    if (pressed && IsGamepadLookCursorNow())
                        SubmitGamepadKeys(getPos, now, MapK(nh_keyfunc.NHKF_GETPOS_PICK_V));
                    break;
                case GHGamepadButton.DPadUp:
                case GHGamepadButton.DPadDown:
                case GHGamepadButton.DPadLeft:
                case GHGamepadButton.DPadRight:
                    /* Cursor movement is never buffered */
                    if (pressed || e.Kind == GHGamepadButtonEventKind.Repeat)
                        TrySendGamepadKey(getPos, GetGamepadDPadDirection(e.Button));
                    break;
                case GHGamepadButton.Menu:
                    if (pressed)
                        OpenGamepadGameMenu();
                    break;
                case GHGamepadButton.L3:
                    if (pressed)
                        OpenRadialMenu(BuildGamepadActionsRadial(GHGamepadMapContext.GetPos, false));
                    break;
                case GHGamepadButton.R3:
                    if (pressed)
                        OpenRadialMenu(BuildGamepadTogglesRadial());
                    break;
                default:
                    break;
            }
        }

        /* A press with no direction radial up, whose frame tick brings the radial back; B and Menu also act on it, as they do there */
        private void HandleGetDirGamepadButton(GHGamepadButtonEvent e, long now)
        {
            if (e.Kind != GHGamepadButtonEventKind.Pressed)
                return;
            if (e.Button == GHGamepadButton.B)
            {
                if (!CloseGamepadOverlay())
                    SubmitGamepadKeys(GHGamepadMapContext.GetDir, now, GHConstants.CancelChar);
            }
            else if (e.Button == GHGamepadButton.Menu)
                OpenGamepadGameMenu();
        }

        /* Mirrors the replay keyboard controls */
        private void HandleReplayGamepadButton(GHGamepadButtonEvent e)
        {
            if (e.Kind != GHGamepadButtonEventKind.Pressed)
                return;
            if (GotoTurnGrid.IsVisible)
            {
                if (e.Button == GHGamepadButton.A && GotoTurnOkButton.IsEnabled)
                    GotoTurnOkButton_Clicked(null, null);
                else if (e.Button == GHGamepadButton.B && GotoTurnCancelButton.IsEnabled)
                    GotoTurnCancelButton_Clicked(null, null);
                return;
            }
            switch (e.Button)
            {
                case GHGamepadButton.A:
                    if (ReplayPauseButton.IsEnabled)
                        ReplayPauseButton_Clicked(null, null);
                    break;
                case GHGamepadButton.B:
                    if (ReplayQuitButton.IsEnabled)
                        ReplayQuitButton_Clicked(null, null);
                    break;
                case GHGamepadButton.LB:
                case GHGamepadButton.LT:
                    if (ReplaySlowerButton.IsEnabled)
                        ReplaySlowerButton_Clicked(null, null);
                    break;
                case GHGamepadButton.RB:
                case GHGamepadButton.RT:
                    if (ReplayFasterButton.IsEnabled)
                        ReplayFasterButton_Clicked(null, null);
                    break;
                case GHGamepadButton.DPadRight:
                    if (ReplayNextButton.IsEnabled)
                        ReplayNextButton_Clicked(null, null);
                    break;
                case GHGamepadButton.Y:
                    if (ReplayGotoButton.IsVisible && ReplayGotoButton.IsEnabled)
                        ReplayGotoButton_Clicked(null, null);
                    break;
                default:
                    break;
            }
        }

        private static int GetGamepadDPadDirection(GHGamepadButton button)
        {
            switch (button)
            {
                case GHGamepadButton.DPadUp:
                    return -8;
                case GHGamepadButton.DPadDown:
                    return -2;
                case GHGamepadButton.DPadLeft:
                    return -4;
                default:
                    return -6;
            }
        }

        /* Closes the Extended Status Bar, else the message history; false when neither is open */
        private bool CloseGamepadOverlay()
        {
            if (ShowExtendedStatusBar)
            {
                ToggleExtendedStatusBar();
                return true;
            }
            if (ForceAllMessages)
            {
                ToggleMessageNumberButton_Clicked(null, EventArgs.Empty);
                return true;
            }
            return false;
        }

        /* The game menu, posted (R13); not in replays */
        private void OpenGamepadGameMenu()
        {
            if (PlayingReplay || !GameMenuButton.IsEnabled)
                return;
            GameMenuButton.IsEnabled = false;
            OpenGameMenu();
        }

        /* A back grip's, a trigger's or a Quick radial item's GHCommand from the Settings pickers; Normal and Busy only */
        private void ExecuteGamepadBoundCommand(GHGamepadMapContext ctx, int ghCommand)
        {
            if (ghCommand == 0 || PlayingReplay)
                return;
            long now = Stopwatch.GetTimestamp();
            if (ghCommand < 0)
            {
                int[] keys = GetCommandButtonKeySequence(ghCommand);
                if (keys != null)
                {
                    SignalGamepadBusyInput(ctx);
                    SubmitGamepadKeys(GHGamepadMapContext.Normal, now, keys);
                }
                else if (ghCommand == -104)
                    OpenGamepadGameMenu();
                else if (ghCommand == -105 && TryStartGamepadCount())
                    DoShowNumberPad();
                return;
            }
            SignalGamepadBusyInput(ctx);
            SubmitGamepadKeys(GHGamepadMapContext.Normal, now, GHApp.MapCommand(ghCommand));
        }

        /* Whether the game takes a count now, whose digits the number pad gives; the count key is sent when the movement
           scheme uses it */
        private bool TryStartGamepadCount()
        {
            if (CountUsesKey)
                return TrySendGamepadKey(GHGamepadMapContext.Normal, MapK(nh_keyfunc.NHKF_COUNT2));
            GHGame game;
            int serial;
            return CanSendGamepadKey(GHGamepadMapContext.Normal, out game, out serial);
        }

        /* A trigger's command, which may raise the prompt that OpenGamepadDirectionRadialForPrompt answers */
        private void RunGamepadTriggerCommand(GHGamepadMapContext ctx, GHGamepadButton trigger, long now)
        {
            RunGamepadTriggerBoundCommand(ctx, trigger, now, GHApp.ResolveGamepadCommand(GHApp.GetGamepadTriggerCommand(trigger)));
        }

        /* A trigger's secondary command, with its own side's modifier held; None does nothing */
        private void RunGamepadTriggerSecondaryCommand(GHGamepadMapContext ctx, GHGamepadButton trigger, long now)
        {
            int command = GHApp.ResolveGamepadSecondaryCommand(GHApp.GetGamepadTriggerSecondaryCommand(trigger));
            if (command != 0)
                RunGamepadTriggerBoundCommand(ctx, trigger, now, command);
        }

        private void RunGamepadTriggerBoundCommand(GHGamepadMapContext ctx, GHGamepadButton trigger, long now, int command)
        {
            _gamepadDirectionRadialTrigger = trigger;
            _gamepadDirectionRadialArmedTicks = now;
            ExecuteGamepadBoundCommand(ctx, command);
        }

        /* Game input in Busy, which the gate holds back: animations and output delays end early and running and
           traveling stop, as they do for queued touch input */
        private static void SignalGamepadBusyInput(GHGamepadMapContext ctx)
        {
            if (ctx != GHGamepadMapContext.Busy)
                return;
            GHGame game = GHApp.CurrentGHGame;
            if (game != null)
                game.SignalGamepadInput();
        }

        /* A command picked in the Actions radial, or A's only context command, gated for the context it came from */
        private void ExecuteRadialCommand(int cmd, GHGamepadMapContext openedIn)
        {
            GHGamepadMapContext target = openedIn == GHGamepadMapContext.GetPos ? openedIn : GHGamepadMapContext.Normal;
            long now = Stopwatch.GetTimestamp();
            if (cmd < 0)
            {
                if (target != GHGamepadMapContext.Normal)
                    return;
                int[] keys = GetCommandButtonKeySequence(cmd);
                if (keys != null)
                    SubmitGamepadKeys(target, now, keys);
                else if (cmd == -104)
                    OpenGamepadGameMenu();
                return;
            }
            if (cmd != 0)
                SubmitGamepadKeys(target, now, cmd);
        }

        /* Sticks at map level */

        private void UpdateMapGamepadSticks(GHGamepadMapContext ctx, GHGamepadSticks sticks, double dtSeconds, long now)
        {
            /* First, so that a look that has just ended disarms both sticks before either acts */
            UpdateGamepadStickLook(ctx, now);

            /* Left stick: walk or aim, run with R1, getpos cursor, except that in a look the right stick started a
               firm push ends the look to walk; then D-pad walking */
            if (_gamepadLeftStickDisarmed)
            {
                _gamepadLeftDirection.Reset();
                ClearGamepadAim();
            }
            else if (_gamepadLookStick.IsSteering && ctx == GHGamepadMapContext.GetPos
                && sticks.LeftMagnitude >= GHConstants.GamepadStickActivateMagnitude)
                ExitGamepadStickLookToWalk(now);
            else
                UpdateGamepadLeftStick(ctx, sticks, now);
            UpdateGamepadDPadWalk(ctx, now);
            UpdateGamepadDPadZoom(now, dtSeconds);

            /* Right stick: scroll an open overlay, else move the cursor of a look it started, else start a look with
               L1 alone, else pan the map */
            bool rightActive = !_gamepadRightStickDisarmed && sticks.RightMagnitude > 0f;
            bool overlayOpen = ShowExtendedStatusBar || ForceAllMessages;
            bool rightCursor = false;
            if (rightActive && overlayOpen)
            {
                StopGamepadPanning();
                ScrollGamepadOverlay(sticks, dtSeconds);
            }
            else if (_gamepadLookStick.IsSteering)
            {
                _gamepadMessageScrollRemainder = 0f;
                StopGamepadPanning();
                if (rightActive)
                {
                    UpdateGamepadRightStickCursor(sticks, now);
                    rightCursor = true;
                }
            }
            else if (_gamepadLookStick.IsActive)
            {
                /* The look key was sent and its prompt has not appeared yet */
                _gamepadMessageScrollRemainder = 0f;
                StopGamepadPanning();
            }
            else if ((ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy)
                && _gamepadLeftModifierHeld && !_gamepadRightModifierHeld)
            {
                /* L1 alone: no panning; an engaged push starts a far look when the game waits for a command */
                _gamepadMessageScrollRemainder = 0f;
                StopGamepadPanning();
                /* Facing: L1 with the right stick is the look, not the Fire tap */
                if (rightActive)
                    _gamepadFireTap.NoteUsed();
                if (rightActive
                    && _gamepadLookStick.ShouldStart(_gamepadLeftModifierHeld, _gamepadRightModifierHeld,
                        ctx == GHGamepadMapContext.Normal, overlayOpen, sticks.RightMagnitude >= GHConstants.GamepadStickActivateMagnitude)
                    && TrySendGamepadKey(GHGamepadMapContext.Normal, GHApp.MapCommand('\'')))
                {
                    _gamepadLookStick.NoteStarted(now);
                    SetGamepadStickLookActive(true);
                }
            }
            else if (rightActive)
            {
                _gamepadMessageScrollRemainder = 0f;
                PanGamepadMap(sticks, dtSeconds);
            }
            else
            {
                _gamepadMessageScrollRemainder = 0f;
                StopGamepadPanning();
            }
            /* A right stick not moving the cursor starts over with the settle time on its next push */
            if (!rightCursor)
                _gamepadRightDirection.Reset();
        }

        /* The look that L1 + right stick started follows the game: its prompt turns the request into steering, and
           leaving the prompt for another context ends the look and disarms both sticks, or only the right one when
           the left stick's Escape ended it, so that its held push walks. The game is Busy between the prompt's keys,
           after every cursor step, so Busy and an unmodeled wait do not end it. */
        private void UpdateGamepadStickLook(GHGamepadMapContext ctx, long now)
        {
            bool lookPrompt = ctx == GHGamepadMapContext.GetPos && IsGamepadLookCursorNow();
            bool gameBusy = ctx == GHGamepadMapContext.Busy || ctx == GHGamepadMapContext.UnknownWait;
            if (_gamepadLookStick.NoteContext(lookPrompt, gameBusy, now))
            {
                if (_gamepadLookStick.EndedByWalkExit)
                {
                    _gamepadRightStickDisarmed = true;
                    StopGamepadPanning();
                }
                else
                {
                    DisarmGamepadSticks();
                    _gamepadWalkExitHoldUntil = 0;
                }
                _gamepadRightDirection.Reset();
            }
            SetGamepadStickLookActive(_gamepadLookStick.IsActive);
        }

        /* A firm left-stick push in a look the right stick started: Escape ends the look, once, and the push walks
           when it is still held after GamepadLookWalkExitHoldMs; a refused Escape is retried on the next update */
        private void ExitGamepadStickLookToWalk(long now)
        {
            _gamepadLeftDirection.Reset();
            if (!_gamepadLookStick.WalkExitSent && TrySendGamepadKey(GHGamepadMapContext.GetPos, GHConstants.CancelChar))
            {
                _gamepadLookStick.NoteWalkExitSent();
                _gamepadWalkExitHoldUntil = now + GamepadMsToTicks(GHConstants.GamepadLookWalkExitHoldMs);
            }
        }

        private void SetGamepadStickLookActive(bool active)
        {
            int value = active ? 1 : 0;
            if (Interlocked.Exchange(ref _gamepadStickLook, value) != value)
                _gamepadHintsDirty = true;
        }

        /* The game's cursor is a look's: glance, whatis on the map, or a look the radial started */
        private static bool IsGamepadLookCursorNow()
        {
            GHGame game = GHApp.CurrentGHGame;
            return game != null && game.CursorTypeNow == game_cursor_types.CURSOR_STYLE_LOOK_CURSOR;
        }

        private void UpdateGamepadLeftStick(GHGamepadMapContext ctx, GHGamepadSticks sticks, long now)
        {
            GamepadStickDirection d = _gamepadLeftDirection;
            int family = ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy ? GamepadFamilyWalk
                : ctx == GHGamepadMapContext.GetPos ? GamepadFamilyCursor : GamepadFamilyNone;
            float m = sticks.LeftMagnitude;
            int sector;
            bool settled;
            bool facing = GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing;
            /* Facing: R1 alone locks the walking stick to diagonals, where a push along an axis is no direction */
            bool diagonalLock = family == GamepadFamilyWalk && IsGamepadDiagonalLockOn;
            if (family == GamepadFamilyNone
                || !TrackGamepadStickDirection(d, family, sticks.LeftX, sticks.LeftY, m, now, diagonalLock, out sector, out settled))
            {
                d.Reset();
                ClearGamepadAim();
                _gamepadWalkExitHoldUntil = 0;
                return;
            }
            if (family != GamepadFamilyWalk)
                ClearGamepadAim();
            int dir = GamepadSectorDirections[sector];

            switch (family)
            {
                case GamepadFamilyWalk:
                    if (facing)
                    {
                        _gamepadFireTap.NoteUsed();
                        if (_gamepadTurnHold.IsHeld)
                        {
                            /* X held turns in place and never steps; it comes before B's run and an armed run */
                            if (settled)
                                TurnGamepadFacing(sector);
                            break;
                        }
                    }
                    if (GHApp.GamepadAimAndConfirmActive)
                    {
                        /* Aim and Confirm: the stick only aims, and a held A steps */
                        SetGamepadAim(sector, now);
                        UpdateGamepadAimSteps(ctx, now);
                        break;
                    }
                    /* The push that ended a far look walks only once held long enough */
                    if (now < _gamepadWalkExitHoldUntil)
                        break;
                    if (!settled || d.RunSent || now < d.NextStepTicks)
                        break;
                    GamepadStepCheck stepCheck = CheckGamepadFacingStep(sector);
                    if (stepCheck == GamepadStepCheck.Retry)
                    {
                        SignalGamepadBusyInput(ctx);
                        break;
                    }
                    if (stepCheck == GamepadStepCheck.Stopped)
                    {
                        /* Stopped at a creature: the stick walks again once it has been let go */
                        _gamepadLeftStickDisarmed = true;
                        d.Reset();
                        break;
                    }
                    /* A due step or run that the gate holds back signals the busy game */
                    if (facing ? _gamepadDashHold.IsHeld || _gamepadRunArmed : _gamepadRightModifierHeld || _gamepadRunArmed)
                    {
                        /* Run: once per engaged direction. Facing: B held with a direction is a run, not a tap,
                           also while the gate holds the run back. */
                        if (facing)
                            _gamepadDashHold.NoteUsed();
                        if (TrySendGamepadKeyPair(GHGamepadMapContext.Normal, MapK(nh_keyfunc.NHKF_RUN), dir))
                        {
                            d.RunSent = true;
                            SetGamepadRunArmed(false);
                            if (facing)
                                NoteGamepadFacingStep(sector);
                        }
                        else
                            SignalGamepadBusyInput(ctx);
                    }
                    else if (TrySendGamepadKey(GHGamepadMapContext.Normal, dir))
                    {
                        d.NextStepTicks = now + GamepadMsToTicks(d.FirstStep ? GHConstants.GamepadWalkFirstRepeatDelayMs : GHConstants.GamepadWalkRepeatIntervalMs);
                        d.FirstStep = false;
                        if (facing)
                            NoteGamepadFacingStep(sector);
                    }
                    else
                        SignalGamepadBusyInput(ctx);
                    break;
                case GamepadFamilyCursor:
                    StepGamepadCursor(d, sector, m, settled, now);
                    break;
                default:
                    break;
            }
        }

        /* The right stick in a look it started: the getpos cursor, as the left stick moves it */
        private void UpdateGamepadRightStickCursor(GHGamepadSticks sticks, long now)
        {
            GamepadStickDirection d = _gamepadRightDirection;
            float m = sticks.RightMagnitude;
            int sector;
            bool settled;
            if (!TrackGamepadStickDirection(d, GamepadFamilyCursor, sticks.RightX, sticks.RightY, m, now, false, out sector, out settled))
            {
                d.Reset();
                return;
            }
            StepGamepadCursor(d, sector, m, settled, now);
        }

        /* A stick's engagement with hysteresis, its sector and the settle time; false when it is not engaged, and the
           caller resets d. diagonalOnly takes the sector from the diagonal lock, where a push along an axis counts
           as not engaged. */
        private static bool TrackGamepadStickDirection(GamepadStickDirection d, int family, float x, float y, float m, long now,
            bool diagonalOnly, out int sector, out bool settled)
        {
            sector = -1;
            settled = false;
            bool engaged = d.Active ? m >= GHConstants.GamepadStickReleaseMagnitude : m >= GHConstants.GamepadStickActivateMagnitude;
            if (!engaged)
                return false;
            if (family != d.Family)
            {
                /* A new use of the stick starts over with the settle time */
                d.Reset();
                d.Family = family;
            }
            int tracked = diagonalOnly
                ? GHGamepadFacing.SnapToDiagonal(x, y, d.Sector, GHConstants.GamepadDiagonalLockAxisDeadDegrees, GHConstants.GamepadSectorHysteresisDegrees)
                : GetGamepadStickSector(x, y, d.Sector);
            if (tracked < 0)
                return false;
            d.Active = true;

            sector = tracked;
            if (sector != d.Sector)
            {
                d.Sector = sector;
                d.SectorSinceTicks = now;
                d.NextStepTicks = now;
                d.FirstStep = true;
                d.RunSent = false;
                d.FullPushSinceTicks = 0;
            }
            settled = !d.FirstStep || m >= GHConstants.GamepadStickSettleBypassMagnitude
                || now - d.SectorSinceTicks >= GamepadMsToTicks(GHConstants.GamepadWalkSettleMs);
            return true;
        }

        /* A getpos cursor step in the stick's sector, or an 8-square jump after a held full push */
        private void StepGamepadCursor(GamepadStickDirection d, int sector, float m, bool settled, long now)
        {
            if (m >= GHConstants.GamepadCursorJumpMagnitude)
            {
                if (d.FullPushSinceTicks == 0)
                    d.FullPushSinceTicks = now;
            }
            else
            {
                d.FullPushSinceTicks = 0;
            }
            if (!settled || now < d.NextStepTicks)
                return;
            if (d.FullPushSinceTicks != 0 && now - d.FullPushSinceTicks >= GamepadMsToTicks(GHConstants.GamepadCursorJumpHoldMs))
            {
                if (TrySendGamepadKey(GHGamepadMapContext.GetPos, GamepadSectorJumpLetters[sector]))
                {
                    d.NextStepTicks = now + GamepadMsToTicks(GHConstants.GamepadCursorJumpIntervalMs);
                    d.FirstStep = false;
                }
            }
            else if (TrySendGamepadKey(GHGamepadMapContext.GetPos, GamepadSectorDirections[sector]))
            {
                d.NextStepTicks = now + GamepadMsToTicks(d.FirstStep ? GHConstants.GamepadCursorFirstRepeatDelayMs : GHConstants.GamepadCursorRepeatIntervalMs);
                d.FirstStep = false;
            }
        }

        /* Aim and Confirm: a held A's due step, through the gate; a held-back step signals the busy game */
        private void UpdateGamepadAimSteps(GHGamepadMapContext ctx, long now)
        {
            if (!_gamepadAimStepper.IsStepDue(now))
                return;
            if (TrySendGamepadKey(GHGamepadMapContext.Normal, GamepadSectorDirections[_gamepadAimStepper.Sector]))
                _gamepadAimStepper.NoteStepSent(now);
            else
                SignalGamepadBusyInput(ctx);
        }

        /* Compass sector 0-7 (N, NE, E, SE, S, SW, W, NW) of a stick vector with +Y down. Cardinal sectors are
           narrower than diagonal ones, and the current sector holds a little past its edges. */
        private static int GetGamepadStickSector(float x, float y, int currentSector)
        {
            double angle = Math.Atan2(x, -y) * 180.0 / Math.PI;
            if (angle < 0)
                angle += 360.0;
            if (currentSector >= 0 && currentSector < 8)
            {
                double holdHalfWidth = GetGamepadSectorHalfWidth(currentSector) + GHConstants.GamepadSectorHysteresisDegrees;
                if (Math.Abs(GetGamepadAngleDelta(angle, currentSector * 45.0)) <= holdHalfWidth)
                    return currentSector;
            }
            int sector;
            for (sector = 0; sector < 8; sector++)
            {
                if (Math.Abs(GetGamepadAngleDelta(angle, sector * 45.0)) <= GetGamepadSectorHalfWidth(sector))
                    return sector;
            }
            return 0;
        }

        private static double GetGamepadSectorHalfWidth(int sector)
        {
            return (sector % 2 == 0 ? GHConstants.GamepadCardinalSectorDegrees : 90.0 - GHConstants.GamepadCardinalSectorDegrees) / 2.0;
        }

        /* a - b in -180..180 degrees */
        private static double GetGamepadAngleDelta(double a, double b)
        {
            double d = (a - b) % 360.0;
            if (d > 180.0)
                d -= 360.0;
            else if (d < -180.0)
                d += 360.0;
            return d;
        }

        /* The stick moves the camera at a constant number of tiles per second whatever the zoom. The view keeps the
           screen center over the map, and auto-center does not move it while the stick is held. */
        private void PanGamepadMap(GHGamepadSticks sticks, double dtSeconds)
        {
            float m = sticks.RightMagnitude;
            if (m <= 0f || dtSeconds <= 0)
                return;
            float tilesPerSecond = GHConstants.GamepadPanBaseTilesPerSecond + GHConstants.GamepadPanExtraTilesPerSecond * m * m;
            float tileWidth, tileHeight, mapWidth, mapHeight;
            lock (_tileSizeLock)
            {
                tileWidth = _usedTileWidth;
                tileHeight = _usedTileHeight;
                mapWidth = _mapWidth;
                mapHeight = _mapHeight;
            }
            if (tileWidth <= 0f || tileHeight <= 0f)
                return;
            float dx = -(float)(sticks.RightX / m * tilesPerSecond * tileWidth * dtSeconds);
            float dy = -(float)(sticks.RightY / m * tilesPerSecond * tileHeight * dtSeconds);

            if (ZoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    _mapMiniOffsetX = ClampGamepadPan(_mapMiniOffsetX, _mapMiniOffsetX + dx, -mapWidth, mapWidth);
                    _mapMiniOffsetY = ClampGamepadPan(_mapMiniOffsetY, _mapMiniOffsetY + dy, -mapHeight, mapHeight);
                }
                return;
            }

            int clipX, clipY;
            lock (_clipLock)
            {
                clipX = _clipX;
                clipY = _clipY;
            }
            float canvasWidth, canvasHeight;
            lock (_savedCanvasLock)
            {
                canvasWidth = _savedCanvasWidth;
                canvasHeight = _savedCanvasHeight;
            }
            bool largeMap = mapWidth > canvasWidth || mapHeight > canvasHeight;
            float termX = GetClipTermX(clipX, largeMap, tileWidth);
            float termY = GetClipTermY(clipX, clipY, largeMap, tileHeight);

            Interlocked.Exchange(ref _gamepadPanHold, 1);
            lock (_mapOffsetLock)
            {
                _targetClipOn = false;
                _mapOffsetX = ClampGamepadPan(_mapOffsetX, _mapOffsetX + dx, termX - mapWidth / 2, termX + mapWidth / 2);
                _mapOffsetY = ClampGamepadPan(_mapOffsetY, _mapOffsetY + dy, termY - mapHeight / 2, termY + mapHeight / 2);
            }
        }

        /* Within [low, high]; an offset already outside, from touch panning, may only move back toward the range */
        private static float ClampGamepadPan(float current, float next, float low, float high)
        {
            if (next > high)
                return current > high ? Math.Min(current, next) : high;
            if (next < low)
                return current < low ? Math.Max(current, next) : low;
            return next;
        }

        private void StopGamepadPanning()
        {
            Interlocked.Exchange(ref _gamepadPanHold, 0);
        }

        /* The right stick's vertical axis scrolls the Extended Status Bar or the message history */
        private void ScrollGamepadOverlay(GHGamepadSticks sticks, double dtSeconds)
        {
            if (dtSeconds <= 0)
                return;
            if (ShowExtendedStatusBar)
            {
                float diffY = -(float)(sticks.RightY * GHConstants.GamepadStatusScrollPixelsPerSecond * dtSeconds);
                lock (_statusOffsetLock)
                {
                    if (diffY < 0)
                    {
                        if (_statusLargestBottom > _statusClipBottom)
                            _statusOffsetY += -Math.Min(_statusLargestBottom - _statusClipBottom, -diffY);
                    }
                    else
                    {
                        _statusOffsetY += diffY;
                    }
                    if (_statusOffsetY > 0)
                        _statusOffsetY = 0;
                }
            }
            else if (ForceAllMessages)
            {
                _gamepadMessageScrollRemainder += -(float)(sticks.RightY * GHConstants.GamepadMessageScrollUnitsPerSecond * dtSeconds);
                int whole = (int)_gamepadMessageScrollRemainder;
                if (whole != 0)
                {
                    _gamepadMessageScrollRemainder -= whole;
                    ScrollMessages(whole);
                }
            }
        }

        /* Recenters the map on the hero, as turning auto-center back on does */
        private void CenterGamepadMapOnHero()
        {
            StopGamepadPanning();
            int ux, uy;
            lock (_uLock)
            {
                ux = _ux;
                uy = _uy;
            }
            if (GHUtils.isok(ux, uy))
                SetTargetClip(ux, uy, false, GHApp.CurrentGHGame?.MainCounterValue ?? 0);
        }

        /* Radial definitions */

        private static string GetGamepadUIIconPath(string fileName)
        {
            return "resource://" + GHApp.AppResourceName + ".Assets.UI." + fileName;
        }

        private static GHRadialItem CreateGamepadToggleItem(string id, string label, string description, string iconOff, string iconOn,
            double angle, Func<bool> isOn, Action toggle, bool playsOwnSound, bool closesOnActivate, bool isEnabled)
        {
            GHRadialItem item = new GHRadialItem();
            item.Id = id;
            item.Label = label;
            item.Description = description;
            item.IconPath = GetGamepadUIIconPath(iconOff);
            item.IconPathOn = iconOn == null ? null : GetGamepadUIIconPath(iconOn);
            item.Kind = GHRadialItemKind.Toggle;
            item.IsOnGetter = isOn;
            item.PreferredAngle = angle;
            item.PlaysOwnSound = playsOwnSound;
            item.ClosesOnActivate = closesOnActivate;
            item.IsEnabled = isEnabled;
            item.Tag = toggle;
            return item;
        }

        /* A one-shot action among the toggles: it runs and closes the radial, with the confirm sound */
        private static GHRadialItem CreateGamepadActionItem(string id, string label, string description, string icon,
            double angle, Action action)
        {
            GHRadialItem item = new GHRadialItem();
            item.Id = id;
            item.Label = label;
            item.Description = description;
            item.IconPath = GetGamepadUIIconPath(icon);
            item.Kind = GHRadialItemKind.Command;
            item.PreferredAngle = angle;
            item.ClosesOnActivate = true;
            item.Tag = action;
            return item;
        }

        private const string GamepadMaxHitPointsToggleId = "l3:maxhp";
        private const string GamepadMaxManaToggleId = "l3:maxmana";

        /* R3: two pages of items at fixed directions, opening on View; L1/R1 change the page. View has the display
           toggles and Center on Hero, an action that centers the map as R1 + L3 does and closes the radial; Map
           Clicks & Moving has the toggles of map clicks and moving. Minimap, Alternative Zoom and Travel Mode run their
           command bar buttons' handlers. The orb toggles are disabled when the orbs are not shown, and like an orb tap
           they are not saved; their icons are drawn orbs (DrawRadialOrbIcon), with the image as a fallback. */
        private GHRadialMenuDefinition BuildGamepadTogglesRadial()
        {
            bool orbsShown = ShowOrbs || !ClassicStatusBar;
            List<GHRadialItem> view = new List<GHRadialItem>(8);
            view.Add(CreateGamepadToggleItem("l3:statusbar", "Status Screen", "Shows the full status of your character",
                "you.png", null, GHRadialTuning.ExtendedStatusBarAngle,
                () => ShowExtendedStatusBar, ToggleExtendedStatusBar, false, false, true));
            view.Add(CreateGamepadToggleItem("l3:autocenter", "Auto-Center", "Keeps the map centered on your character",
                "stone-autocenter-off.png", "stone-autocenter-on.png", GHRadialTuning.AutoCenterAngle,
                () => !MapNoClipMode, ToggleAutoCenterMode, true, false, true));
            view.Add(CreateGamepadToggleItem(GamepadMaxHitPointsToggleId, "Max Hit Points", "Shows your maximum hit points in the health orb",
                "symbol-spell-healing.png", null, GHRadialTuning.MaxHitPointsAngle,
                () => ShowMaxHealthInOrb, () => ShowMaxHealthInOrb = !ShowMaxHealthInOrb, false, false, orbsShown));
            view.Add(CreateGamepadToggleItem("l3:minimap", "Minimap", "Shows the entire level",
                "stone-minimap-off.png", "stone-minimap-on.png", GHRadialTuning.MinimapAngle,
                () => ZoomMiniMode, () => ToggleZoomMiniButton_Clicked(ToggleZoomMiniButton, EventArgs.Empty), true, false, true));
            view.Add(CreateGamepadToggleItem("l3:moremessages", "More Messages", "Shows the message history; the right stick scrolls it",
                "messages.png", null, GHRadialTuning.MoreMessagesAngle,
                () => ForceAllMessages, () => ToggleMessageNumberButton_Clicked(null, EventArgs.Empty), false, false, true));
            view.Add(CreateGamepadToggleItem("l3:altzoom", "Alternative Zoom", "Switches the map to the secondary zoom",
                "stone-altmap-off.png", "stone-altmap-on.png", GHRadialTuning.AlternativeZoomAngle,
                () => ZoomAlternateMode, () => ToggleZoomAlternateButton_Clicked(ToggleZoomAlternateButton, EventArgs.Empty), true, false, true));
            view.Add(CreateGamepadToggleItem(GamepadMaxManaToggleId, "Max Mana", "Shows your maximum mana in the mana orb",
                "symbol-mana.png", null, GHRadialTuning.MaxManaAngle,
                () => ShowMaxManaInOrb, () => ShowMaxManaInOrb = !ShowMaxManaInOrb, false, false, orbsShown));
            view.Add(CreateGamepadActionItem("l3:centeronhero", "Center on Hero", "Centers the map on your character",
                "stone-autocenter-on.png", GHRadialTuning.CenterOnHeroAngle, CenterGamepadMapOnHero));

            List<GHRadialItem> moving = new List<GHRadialItem>(4);
            moving.Add(CreateGamepadToggleItem("l3:travelmode", "Travel Mode", "Map clicks travel to the square instead of stepping",
                "stone-travel-off.png", "stone-travel-on.png", GHRadialTuning.TravelModeAngle,
                () => MapTravelMode, () => ToggleTravelModeButton_Clicked(ToggleTravelModeButton, EventArgs.Empty), true, false, true));
            moving.Add(CreateGamepadToggleItem("l3:lookmode", "Look Mode", "Map clicks look instead of acting",
                "stone-look-off.png", "stone-look-on.png", GHRadialTuning.LookModeAngle,
                () => MapLookMode, () => LookModeButton_Clicked(LookModeButton, EventArgs.Empty), true, false, true));
            moving.Add(CreateGamepadToggleItem("l3:ignorestopping", "Ignore Stopping", "Traveling is not interrupted by items, doors or engravings",
                "stone-ignore-off.png", "stone-ignore-on.png", GHRadialTuning.IgnoreStoppingAngle,
                () => MapIgnoreMode, () => ToggleIgnoreModeButton_BtnClicked(null, EventArgs.Empty), true, false, true));
            moving.Add(CreateGamepadToggleItem("l3:autodig", "Auto-Dig", "Moving digs when you wield a digging tool",
                "stone-autodig-off.png", "stone-autodig-on.png", GHRadialTuning.AutoDigAngle,
                () => MapAutoDig, () => ToggleAutoDigButton_BtnClicked(null, EventArgs.Empty), true, false, !PlayingReplay));

            GHRadialMenuDefinition def = new GHRadialMenuDefinition();
            def.MenuId = "R3";
            def.OwningStick = 1;
            def.Pages.Add(GHRadialSlotAssigner.BuildFixedPage("View", 0, view));
            def.Pages.Add(GHRadialSlotAssigner.BuildFixedPage("Map Clicks & Moving", 0, moving));
            def.ConfirmHint = "Toggle";
            def.CancelHint = "Close";
            def.OnActivate = OnGamepadRadialActivate;
            def.OnClosed = OnGamepadRadialClosed;
            ApplyGamepadRadialGlyphs(def);
            return def;
        }

        /* The name of a trigger in its Quick radial's item ids */
        private static string GetGamepadTriggerName(GHGamepadButton trigger)
        {
            return trigger == GHGamepadButton.LT ? "L2" : "R2";
        }

        /* A trigger's Quick radial: its eight slots, slot n at (n - 1) * 45 degrees from north; a None slot is disabled.
           The radial (gold) runs the picked slot's action, and pressing the trigger again closes it. */
        private GHRadialMenuDefinition BuildGamepadQuickRadial(GHGamepadButton trigger)
        {
            string triggerName = GetGamepadTriggerName(trigger);
            List<GHRadialItem> items = new List<GHRadialItem>(GHApp.GamepadTriggerSlotCount);
            int slot;
            for (slot = 0; slot < GHApp.GamepadTriggerSlotCount; slot++)
            {
                int command = GHApp.GetGamepadTriggerSlotCommand(trigger, slot);
                SelectableShortcutButton shortcut = GHApp.GetGamepadCommandItem(command);
                GHRadialItem item = new GHRadialItem();
                item.Id = "quick:" + triggerName + ":" + slot.ToString();
                item.PreferredAngle = slot * 45.0;
                item.ClosesOnActivate = true;
                if (command == 0 || shortcut == null)
                {
                    item.Label = "None";
                    item.Kind = GHRadialItemKind.Command;
                    item.IsEnabled = false;
                    items.Add(item);
                    continue;
                }
                item.Label = shortcut.Label;
                item.Description = GetGamepadCommandDescription(command, shortcut.Name, shortcut.Label);
                item.IconPath = string.IsNullOrEmpty(shortcut.ImageSourcePath) ? null : "resource://" + shortcut.ImageSourcePath;
                int slotCommand = command;
                item.Kind = GHRadialItemKind.Command;
                item.ShortcutText = command > 0 ? GHUtils.ConstructShortcutText(GHApp.MapCommand(command)) : null;
                item.Tag = (Action)(() => ExecuteGamepadQuickRadialCommand(slotCommand));
                items.Add(item);
            }

            GHRadialMenuDefinition def = new GHRadialMenuDefinition();
            def.MenuId = trigger == GHGamepadButton.LT ? "LT" : "RT";
            def.OwningStick = trigger == GHGamepadButton.LT ? 0 : 1;
            def.Pages.Add(GHRadialSlotAssigner.BuildFixedPage(trigger == GHGamepadButton.LT ? "Left Quick" : "Right Quick", 0, items));
            def.Accent = GHRadialAccent.Gold;
            def.ConfirmHint = "Use";
            def.CancelHint = "Close";
            def.OnActivate = OnGamepadRadialActivate;
            def.OnClosed = OnGamepadRadialClosed;
            ApplyGamepadRadialGlyphs(def);
            return def;
        }

        /* A Quick radial's pick; the radial has closed by now, so the context is the map's again */
        private void ExecuteGamepadQuickRadialCommand(int command)
        {
            GHGamepadMapContext ctx = ResolveGamepadContext();
            ExecuteGamepadBoundCommand(ctx == GHGamepadMapContext.Busy ? GHGamepadMapContext.Busy : GHGamepadMapContext.Normal, command);
        }

        /* A direction prompt: while the trigger whose command raised it is held, the radial its release confirms; else,
           with the controller active, the radial A confirms */
        private void OpenGamepadDirectionRadialForPrompt()
        {
            GHGamepadButton trigger = _gamepadDirectionRadialTrigger;
            _gamepadDirectionRadialTrigger = GHGamepadButton.Count;
            if (trigger != GHGamepadButton.Count
                && Stopwatch.GetTimestamp() - _gamepadDirectionRadialArmedTicks <= GamepadMsToTicks(GHConstants.GamepadDirectionRadialWindowMs))
            {
                OpenGamepadDirectionRadial(trigger);
                return;
            }
            if (GHGamepadService.IsActive)
                OpenGamepadDirectionRadial(GHGamepadButton.Count);
        }

        /* trigger is the held trigger, or Count for none. The press of a held trigger belongs to the radial from here on,
           so that its release reaches the radial, and a stick already pushed selects before that release can arrive. An
           R1 or a D-pad direction already down does not count in it. */
        private void OpenGamepadDirectionRadial(GHGamepadButton trigger)
        {
            _gamepadDirectionRadialPad.Reset();
            OpenRadialMenu(BuildGamepadDirectionRadial(trigger));
            if (!IsRadialMenuOpen)
                return;
            Interlocked.Exchange(ref _gamepadDirectionRadialShown, 1);
            if (trigger != GHGamepadButton.Count)
            {
                _gamepadButtonOwner[(int)trigger] = GHGamepadMapContext.Radial;
                UpdateRadialSticks(_gamepadLastSticks, 0.0);
            }
        }

        /* A prompt still unanswered gets its radial back once the controller is active in the window. ShowDirections is set
           when its request has been processed, which opens the radial itself; the game menu's button is disabled while the
           menu opens. */
        private void ReopenGamepadDirectionRadial(GHGamepadMapContext ctx)
        {
            GHGame game;
            int serial;
            if (_gamepadDirectionPromptHidden && ctx == GHGamepadMapContext.GetDir && _gamepadPending == null
                && CanSendGamepadKey(GHGamepadMapContext.GetDir, out game, out serial))
            {
                /* The facing's answer did not reach the game: the prompt becomes an ordinary one, for every input */
                _gamepadDirectionPromptHidden = false;
                DoShowDirections();
            }
            if (ctx == GHGamepadMapContext.GetDir && ShowDirections && GameMenuButton.IsEnabled && _gamepadPending == null
                && GHGamepadService.IsActive && GHGamepadService.IsWindowActive
                && CanSendGamepadKey(GHGamepadMapContext.GetDir, out game, out serial))
                OpenGamepadDirectionRadial(GHGamepadButton.Count);
        }

        /* The button the engine offers for a direction prompt's answer, by its default command; null for none */
        private static ContextMenuButton GetDirectionPromptButton(GHGame game, int defCommand)
        {
            if (game == null)
                return null;
            lock (game._contextMenuDataLock)
            {
                foreach (ContextMenuButton button in game._contextMenuData)
                {
                    if (button != null && button.IsDirectionPrompt && button.DefCommand == defCommand)
                        return button;
                }
            }
            return null;
        }

        /* The eight directions at their compass angles; a held trigger confirms on release, and with no trigger A does.
           The center items Self, Upwards and Downwards are selected by L1 and R1 + D-pad Up and Down and confirmed like
           a direction. They take their names and icons from the prompt's buttons, where Steed replaces Downwards when
           down is the steed. The hint bar names the prompt's other answers. */
        private GHRadialMenuDefinition BuildGamepadDirectionRadial(GHGamepadButton trigger)
        {
            bool held = trigger != GHGamepadButton.Count;
            List<GHRadialItem> items = new List<GHRadialItem>(GamepadSectorDirections.Length);
            int sector;
            for (sector = 0; sector < GamepadSectorDirections.Length; sector++)
            {
                int key = GamepadSectorDirections[sector];
                GHRadialItem item = new GHRadialItem();
                item.Id = "dir:" + sector.ToString();
                item.Label = GamepadDirectionRadialLabels[sector];
                item.IconPath = GetGamepadUIIconPath(GamepadDirectionRadialIcons[sector]);
                item.Kind = GHRadialItemKind.Command;
                item.PreferredAngle = sector * 45.0;
                item.Tag = (Action)(() => SubmitGamepadKeys(GHGamepadMapContext.GetDir, Stopwatch.GetTimestamp(), key));
                items.Add(item);
            }

            GHRadialItem[] centerItems = new GHRadialItem[GamepadDirectionRadialCenterLabels.Length];
            int c;
            for (c = 0; c < centerItems.Length; c++)
            {
                int key = GamepadFacingKeys[GHGamepadFacing.Self + c];
                GHRadialItem item = new GHRadialItem();
                item.Id = "dir:center:" + c.ToString();
                ContextMenuButton button = GetDirectionPromptButton(GHApp.CurrentGHGame, GamepadDirectionRadialCenterCommands[c]);
                item.Label = button != null ? button.LblText : GamepadDirectionRadialCenterLabels[c];
                item.Description = button != null ? GetGamepadItemDescription(button.TargetText, button.LblText) : null;
                item.IconPath = button != null ? button.ImgSourcePath : GetGamepadUIIconPath(GamepadDirectionRadialCenterIcons[c]);
                item.Kind = GHRadialItemKind.Command;
                item.Tag = (Action)(() => SubmitGamepadKeys(GHGamepadMapContext.GetDir, Stopwatch.GetTimestamp(), key));
                centerItems[c] = item;
            }

            GHRadialMenuDefinition def = new GHRadialMenuDefinition();
            def.MenuId = "DIR";
            def.CenterItems = centerItems;
            def.OwningStick = 0;
            def.Pages.Add(GHRadialSlotAssigner.BuildFixedPage("Direction", 0, items));
            def.Accent = GHRadialAccent.Violet;
            def.ReleaseConfirms = held;
            def.StickArmedAtOpen = held;
            def.SeeThrough = true;
            if (held)
                def.ConfirmButton = trigger;
            def.ConfirmHint = held ? "Release to select" : "Select";
            def.CancelHint = "Cancel";
            def.NoHighlightStickText = "Tilt to aim";
            def.PromptVerb = _directionPromptVerb;
            def.PromptObject = _directionPromptObject;
            def.ExtraHints = new GHGamepadHint[]
            {
                GHGamepadHint.Pair(GHGamepadButton.RB, GHGamepadButton.DPadUp, "Up"),
                GHGamepadHint.Pair(GHGamepadButton.RB, GHGamepadButton.DPadDown, "Down"),
                GHGamepadHint.Triple(GHGamepadButton.RB, GHGamepadButton.DPadLeft, GHGamepadButton.DPadRight, "Rotate"),
                new GHGamepadHint(GHGamepadButton.Y, "Self", false),
            };
            def.OnActivate = OnGamepadRadialActivate;
            def.OnClosed = OnGamepadDirectionRadialClosed;
            ApplyGamepadRadialGlyphs(def);
            return def;
        }

        /* The direction radial's own buttons, decided by _gamepadDirectionRadialPad: the D-pad highlights, L1 and R1 +
           D-pad Up and Down select a center item, R1 + D-pad Left and Right rotate through the directions and the center
           items, and Y answers self at once. False for every other button, and for releases, which
           HandleRadialGamepadButton swallows. */
        private bool TryHandleGamepadDirectionRadialButton(GHGamepadButtonEvent e)
        {
            switch (_gamepadDirectionRadialPad.Handle(e.Button, e.Kind))
            {
                case GHGamepadDirectionRadialAction.None:
                    return false;
                case GHGamepadDirectionRadialAction.Highlight:
                    HighlightGamepadDirectionRadialSector(_gamepadDirectionRadialPad.Sector);
                    return true;
                case GHGamepadDirectionRadialAction.StepClockwise:
                    RotateGamepadDirectionRadial(1);
                    return true;
                case GHGamepadDirectionRadialAction.StepCounterClockwise:
                    RotateGamepadDirectionRadial(-1);
                    return true;
                case GHGamepadDirectionRadialAction.SelectSelf:
                    SelectGamepadDirectionRadialCenter(GHGamepadFacing.Self);
                    return true;
                case GHGamepadDirectionRadialAction.SelectUp:
                    SelectGamepadDirectionRadialCenter(GHGamepadFacing.Up);
                    return true;
                case GHGamepadDirectionRadialAction.SelectDown:
                    SelectGamepadDirectionRadialCenter(GHGamepadFacing.Down);
                    return true;
                case GHGamepadDirectionRadialAction.AnswerSelf:
                    AnswerGamepadDirectionRadial(MapK(nh_keyfunc.NHKF_GETDIR_SELF));
                    return true;
                default:
                    return true;
            }
        }

        /* Closes the direction radial as confirmed and sends the prompt's answer */
        private void AnswerGamepadDirectionRadial(int key)
        {
            DismissRadialMenu(GHRadialCloseReason.Confirmed);
            SubmitGamepadKeys(GHGamepadMapContext.GetDir, Stopwatch.GetTimestamp(), key);
            AppUtils.PlayButtonClickedSound();
        }

        /* The direction radial's slot n is sector n (BuildGamepadDirectionRadial) */
        private void HighlightGamepadDirectionRadialSector(int sector)
        {
            if (sector < 0)
                return;
            long now = Stopwatch.GetTimestamp();
            PlayRadialSounds(_radialState.GoToPageAndSlot(_radialState.PageIndex, sector, now), now);
        }

        /* The radial's place in the Facing style's order: its highlighted sector (slot n is sector n), Self, Up or Down
           for a center item, or -1 */
        private int GetGamepadDirectionRadialPosition()
        {
            int center = _radialState.CenterIndex;
            return center >= 0 ? GHGamepadFacing.Self + center : _radialState.HighlightedSlot;
        }

        /* R1 + D-pad Left and Right: on through the directions and the center items, in the Facing style's order */
        private void RotateGamepadDirectionRadial(int steps)
        {
            int next = GHGamepadDirectionRadialPad.GetRotatedPosition(GetGamepadDirectionRadialPosition(), steps);
            if (GHGamepadFacing.IsCompass(next))
                HighlightGamepadDirectionRadialSector(next);
            else
                SelectGamepadDirectionRadialCenter(next);
        }

        /* facing is GHGamepadFacing.Self, Up or Down */
        private void SelectGamepadDirectionRadialCenter(int facing)
        {
            long now = Stopwatch.GetTimestamp();
            PlayRadialSounds(_radialState.SelectCenter(facing - GHGamepadFacing.Self, now), now);
        }

        /* Cancel answers the prompt too, so nothing is left waiting; the reasons from outside leave the ordinary prompt up */
        private void OnGamepadDirectionRadialClosed(GHRadialCloseReason reason)
        {
            OnGamepadRadialClosed(reason);
            if (reason == GHRadialCloseReason.Cancelled)
                SubmitGamepadKeys(GHGamepadMapContext.GetDir, Stopwatch.GetTimestamp(), GHConstants.CancelChar);
        }

        /* The Actions radial: the context buttons, then the Quick Commands page and the alphabetical commands pages
           (Normal and Busy only: in getpos their letters would be misread). openOnCommands opens it on the Quick
           Commands page. */
        private GHRadialMenuDefinition BuildGamepadActionsRadial(GHGamepadMapContext ctx, bool openOnCommands)
        {
            GHGamepadMapContext openedIn = ctx == GHGamepadMapContext.GetPos ? ctx : GHGamepadMapContext.Normal;
            _gamepadRadialOpenedIn = openedIn;
            bool withCommands = openedIn == GHGamepadMapContext.Normal;
            GHGame game = GHApp.CurrentGHGame;

            List<GHRadialItem> contextItems = new List<GHRadialItem>();
            if (game != null)
            {
                int facedDirection = GetGamepadFacedDirection();
                lock (game._contextMenuDataLock)
                {
                    foreach (ContextMenuButton button in game._contextMenuData)
                    {
                        if (button == null || !GHGamepadFacing.IsContextButtonOffered(button.Sector, facedDirection))
                            continue;
                        GHRadialSourceItem source = new GHRadialSourceItem();
                        source.Id = GHRadialSlotAssigner.GetContextItemId(button.BtnCommand, button.LblText);
                        source.Label = button.LblText;
                        source.Description = GetGamepadItemDescription(button.TargetText, button.LblText);
                        source.IconPath = button.ImgSourcePath;
                        source.Command = button.BtnCommand;
                        source.Page = -1;
                        source.Column = -1;
                        source.Row = -1;
                        source.ShortcutText = button.ShortcutText;
                        contextItems.Add(GHRadialSlotAssigner.CreateCommandItem(source));
                    }
                }
            }

            string title = openedIn == GHGamepadMapContext.GetPos ? "Targeting" : "Context";
            GHRadialMenuDefinition def = new GHRadialMenuDefinition();
            def.MenuId = "L3";
            def.OwningStick = 0;
            def.Pages.AddRange(GHRadialSlotAssigner.AssignContextPages(title, 0, null, contextItems, GetGamepadSlotMemory(game)));
            if (def.Pages.Count > 0 && def.Pages[0].FilledCount == 0)
                def.Pages[0].EmptyText = "Nothing to do here";

            if (withCommands)
            {
                bool wizardMode = EnableWizardMode;
                List<GHRadialSourceItem> commands = new List<GHRadialSourceItem>();
                /* The Quick Commands page: Rest, Search 20 and Extended, which the list keeps at its end, then Skills,
                   Polearm and Wield Last, and Monster and Effects in slots 6 and 7, West and Northwest, each in its own
                   slot whether or not the others are shown */
                GHRadialSourceItem[] quick = new GHRadialSourceItem[GHRadialTuning.CommandPageSlotCount];
                HashSet<int> listed = new HashSet<int>();
                lock (GHApp._moreBtnLock)
                {
                    int i;
                    for (i = 0; i < GHApp._moreBtnList.Count; i++)
                    {
                        GHCommandButtonRect buttonRect = GHApp._moreBtnList[i];
                        GHCommandButtonItem cbi = buttonRect.CommandButtonItem;
                        /* Back to Game and the count pad have no gamepad use */
                        if (cbi == null || cbi.GHCommand == -101 || cbi.GHCommand == -105 || (buttonRect.IsWizardModeCommand && !wizardMode))
                            continue;
                        GHRadialSourceItem source = new GHRadialSourceItem();
                        source.Id = "cmd:" + cbi.GHCommand.ToString() + ":" + cbi.Text;
                        source.Label = cbi.Text;
                        source.Description = GHApp.GetCommandDescription(cbi.GHCommand, game);
                        source.IconPath = "resource://" + cbi.ImageSourcePath;
                        source.Command = cbi.MappedGHCommand;
                        source.Page = -1;
                        source.Column = -1;
                        source.Row = -1;
                        source.ShortcutText = cbi.ShortcutText;
                        listed.Add(cbi.GHCommand);
                        AddGamepadCommandSource(source, cbi.GHCommand, commands, quick);
                    }
                }

                /* The touch command bar's commands, which the More list leaves out */
                foreach (SelectableShortcutButton button in UseSimpleCmdLayout ? GHApp.GetSimpleBarButtons() : GHApp.GetFullBarButtons())
                {
                    if (button == null || button.GHCommand == 0 || !listed.Add(button.GHCommand))
                        continue;
                    int mapped = GHApp.MapCommand(button.GHCommand);
                    GHRadialSourceItem source = new GHRadialSourceItem();
                    source.Id = "cmd:" + button.GHCommand.ToString() + ":" + button.Label;
                    source.Label = button.Label;
                    source.Description = GHApp.GetCommandDescription(button.GHCommand, game);
                    source.IconPath = string.IsNullOrEmpty(button.ImageSourcePath) ? null : "resource://" + button.ImageSourcePath;
                    source.Command = mapped;
                    source.Page = -1;
                    source.Column = -1;
                    source.Row = -1;
                    source.ShortcutText = button.GHCommand > 0 ? GHUtils.ConstructShortcutText(mapped) : null;
                    AddGamepadCommandSource(source, button.GHCommand, commands, quick);
                }
                commands.Sort((a, b) =>
                {
                    if (a.Label == null)
                        return -1;
                    if (b.Label == null)
                        return 1;
                    return a.Label.CompareTo(b.Label);
                });
                if (game != null)
                    AddGamepadLeftSideItems(game, quick, GamepadLeadingCommands.Length);

                /* Group index 1 only tells the commands pages from the context pages, since the radial host sends no
                   group inputs */
                List<GHRadialPage> commandPages = new List<GHRadialPage>();
                GHRadialPage quickPage = new GHRadialPage("Quick Commands", quick.Length);
                quickPage.GroupIndex = 1;
                int slot;
                for (slot = 0; slot < quick.Length; slot++)
                {
                    if (quick[slot] != null)
                        quickPage.Slots[slot] = GHRadialSlotAssigner.CreateCommandItem(quick[slot]);
                }
                if (quickPage.FilledCount > 0)
                    commandPages.Add(quickPage);
                commandPages.AddRange(GHRadialSlotAssigner.BuildPackedPages(commands, "Commands", GHRadialTuning.CommandPageSlotCount, 1));
                if (commandPages.Count > 0)
                {
                    def.SwitchSetPageIndex = def.Pages.Count;
                    def.Pages.AddRange(commandPages);
                    def.SecondaryHintOnSwitchedSet = "Context";
                    if (openOnCommands)
                        def.InitialPageIndex = def.SwitchSetPageIndex;
                    /* X returns to Context, Y goes to Quick Commands, L2 to Commands 1 and R2 to the last page */
                    int quickPages = quickPage.FilledCount > 0 ? 1 : 0;
                    def.SwitchSetReturnOnly = true;
                    def.QuickPageIndex = def.SwitchSetPageIndex;
                    def.QuickPageHint = quickPages > 0 ? "Quick" : "Commands";
                    def.FirstJumpPageIndex = def.SwitchSetPageIndex + (commandPages.Count > quickPages ? quickPages : 0);
                    def.LastJumpPageIndex = def.Pages.Count - 1;
                    def.JumpPagesHint = "First/Last";
                }
            }

            def.ConfirmHint = "Select";
            def.CancelHint = "Close";
            def.GroupHint = null;
            def.OnActivate = OnGamepadRadialActivate;
            def.OnClosed = OnGamepadRadialClosed;
            ApplyGamepadRadialGlyphs(def);
            return def;
        }

        /* Rest, Search 20 and Extended lead the Quick Commands page, the first of each; every other command goes to the
           Commands pages */
        private static void AddGamepadCommandSource(GHRadialSourceItem source, int ghCommand, List<GHRadialSourceItem> commands, GHRadialSourceItem[] quick)
        {
            int lead = Array.IndexOf(GamepadLeadingCommands, ghCommand);
            if (lead < 0)
                commands.Add(source);
            else if (quick[lead] == null)
                quick[lead] = source;
        }

        /* A command's description for a radial item: the description table's, else the item's name when it says more than
           the label */
        private static string GetGamepadCommandDescription(int ghCommand, string name, string label)
        {
            string description = GHApp.GetCommandDescription(ghCommand, GHApp.CurrentGHGame);
            return description ?? GetGamepadItemDescription(name, label);
        }

        /* A radial item's description, or null when it would only repeat the label */
        private static string GetGamepadItemDescription(string description, string label)
        {
            if (string.IsNullOrWhiteSpace(description))
                return null;
            if (label != null && string.Equals(description.Trim(), label.Trim(), StringComparison.Ordinal))
                return null;
            return description;
        }

        /* Monster, Polearm, Effects, Wield Last / Unwield and Skills in slots firstSlot to firstSlot + 4, the game page's
           left-side order; each set when the command is available */
        private static void AddGamepadLeftSideItems(GHGame game, GHRadialSourceItem[] slots, int firstSlot)
        {
            bool skillsAvailable;
            bool monsterAvailable;
            bool effectsAvailable;
            lock (game.StatusFieldLock)
            {
                string skillText = game.StatusFields[(int)NhStatusFields.BL_SKILL].Text;
                skillsAvailable = skillText != null && skillText == "Skill";
                monsterAvailable = game.StatusButtonValues[(int)status_button_types.STATUS_BUTTON_MONSTER_ABILITIES] != 0;
                effectsAvailable = game.StatusButtonValues[(int)status_button_types.STATUS_BUTTON_EFFECTS] != 0;
            }
            if (skillsAvailable && GHApp.ShowSkillContextButton)
                slots[firstSlot + 4] = CreateGamepadLeftSideSource("left:skills", "Skills", "View and advance your skills", "skill.png", 'S');

            ObjectDataItem weapon;
            lock (game._weaponStyleObjDataItemLock)
            {
                weapon = game._weaponStyleObjDataItem[0];
            }
            if (weapon != null)
            {
                if (weapon.IsAppliablePolearm && GHApp.ShowPolearmContextButton)
                    slots[firstSlot + 1] = CreateGamepadLeftSideSource("left:polearm", "Polearm", "Apply your polearm at a target", "polearm.png", GHUtils.Meta('P'));
                if (weapon.PreviousWeaponFound || weapon.PreviousUnwield)
                {
                    bool unwield = weapon.PreviousUnwield;
                    slots[firstSlot + 3] = CreateGamepadLeftSideSource("left:wieldlast", unwield ? "Unwield" : "Wield Last",
                        unwield ? "Empty your hands" : "Wield your previous weapon", unwield ? "unwield.png" : "wield.png",
                        GHUtils.Meta('W'));
                }
            }

            if (monsterAvailable)
                slots[firstSlot] = CreateGamepadLeftSideSource("left:monster", "Monster", "Use a monster ability of your current form", "monster.png", GHUtils.Meta('M'));
            if (effectsAvailable)
                slots[firstSlot + 2] = CreateGamepadLeftSideSource("left:effects", "Effects", "Pause, resume or end spell effects", "effects.png", GHUtils.Meta('Z'));
        }

        /* A left-side button's command; it is sent as the touch button sends it */
        private static GHRadialSourceItem CreateGamepadLeftSideSource(string id, string label, string description, string iconFile, int command)
        {
            GHRadialSourceItem source = new GHRadialSourceItem();
            source.Id = id;
            source.Label = label;
            source.Description = description;
            source.IconPath = GetGamepadUIIconPath(iconFile);
            source.Command = command;
            source.Page = -1;
            source.Column = -1;
            source.Row = -1;
            source.ShortcutText = GHUtils.ConstructShortcutText(command);
            return source;
        }

        /* One slot memory per game session */
        private GHRadialSlotMemory GetGamepadSlotMemory(GHGame game)
        {
            GHGame rememberedGame = null;
            if (_gamepadSlotMemory == null || _gamepadSlotMemoryGame == null || !_gamepadSlotMemoryGame.TryGetTarget(out rememberedGame)
                || !ReferenceEquals(rememberedGame, game))
            {
                _gamepadSlotMemory = new GHRadialSlotMemory();
                _gamepadSlotMemoryGame = game == null ? null : new WeakReference<GHGame>(game);
            }
            return _gamepadSlotMemory;
        }

        private static void ApplyGamepadRadialGlyphs(GHRadialMenuDefinition def)
        {
            def.Style = GHGamepadService.Style;
        }

        /* Toggles items carry an Action, Actions items their GHRadialSourceItem */
        private void OnGamepadRadialActivate(GHRadialItem item)
        {
            if (item == null)
                return;
            Action action = item.Tag as Action;
            if (action != null)
            {
                action();
                return;
            }
            GHRadialSourceItem source = item.Tag as GHRadialSourceItem;
            if (source != null)
                ExecuteRadialCommand(source.Command, _gamepadRadialOpenedIn);
        }

        /* Both sticks wait for the center before they walk or pan again */
        private void OnGamepadRadialClosed(GHRadialCloseReason reason)
        {
            DisarmGamepadSticks();
            _gamepadHintsDirty = true;
        }

        /* Hint strip */

        /* Shown while the gamepad is the active input, outside radials and the loading screen; the hints change only
           with the context, the L1 and R1 layers and their chord, the controller style, the dialog kind, the triggers'
           primary and secondary commands, the quick spell, a look's cursor and a stick-started look or, on the map,
           whether there are none, one or several context buttons, and the Facing style with its holds and A's
           label. The canvas repaints only
           when the hints differ from the shown ones. The command bar, the stone buttons and the strip's position follow
           on every call. */
        private void UpdateGamepadHintStrip(GHGamepadMapContext ctx)
        {
            UpdateGamepadCommandBar();
            UpdateGamepadStoneButtons();
            bool show = GHGamepadService.IsActive && ctx != GHGamepadMapContext.Inactive && ctx != GHGamepadMapContext.Radial
                && !IsRadialMenuOpen && !LoadingGrid.IsVisible;
            if (!show)
            {
                SetGamepadHintStripVisible(false);
                return;
            }

            /* An unmodeled wait is often a moment before a dialog appears: keep the current text */
            if (ctx != GHGamepadMapContext.UnknownWait)
            {
                GHGamepadStyle style = GHGamepadService.Style;
                GHGamepadDialogContext dialog = ctx == GHGamepadMapContext.Dialog ? GetGamepadDialogContext() : GHGamepadDialogContext.None;
                int layers = (_gamepadLeftModifierHeld ? 1 : 0) + (_gamepadRightModifierHeld ? 2 : 0);
                if (ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy)
                {
                    /* A lock the game thread holds keeps the last count */
                    ContextMenuButton firstButton;
                    int contextCount = CountGamepadContextCommands(GHApp.CurrentGHGame, GetGamepadFacedDirection(), true, out firstButton);
                    if (contextCount >= 0)
                    {
                        _gamepadHintContextCount = Math.Min(contextCount, 2);
                        string contextLabel = contextCount == 1 && firstButton.Sector >= 0 ? firstButton.LblText : null;
                        if (!string.Equals(contextLabel, _gamepadHintContextLabel, StringComparison.Ordinal))
                        {
                            _gamepadHintContextLabel = contextLabel;
                            _gamepadHintsDirty = true;
                        }
                    }
                }
                /* Settings, the game's role and its quick spell change the triggers' commands */
                int ltCommand = GHApp.ResolveGamepadCommand(GHApp.GetGamepadTriggerCommand(GHGamepadButton.LT));
                int rtCommand = GHApp.ResolveGamepadCommand(GHApp.GetGamepadTriggerCommand(GHGamepadButton.RT));
                int ltSecondary = GHApp.ResolveGamepadSecondaryCommand(GHApp.GetGamepadTriggerSecondaryCommand(GHGamepadButton.LT));
                int rtSecondary = GHApp.ResolveGamepadSecondaryCommand(GHApp.GetGamepadTriggerSecondaryCommand(GHGamepadButton.RT));
                GHGame hintGame = GHApp.CurrentGHGame;
                string quickSpellName = hintGame?.QuickCastSpellName;
                if (ltCommand != _gamepadHintLTCommand || rtCommand != _gamepadHintRTCommand
                    || ltSecondary != _gamepadHintLTSecondaryCommand || rtSecondary != _gamepadHintRTSecondaryCommand
                    || !string.Equals(quickSpellName, _gamepadHintQuickSpellName, StringComparison.Ordinal))
                {
                    _gamepadHintLTCommand = ltCommand;
                    _gamepadHintRTCommand = rtCommand;
                    _gamepadHintLTSecondaryCommand = ltSecondary;
                    _gamepadHintRTSecondaryCommand = rtSecondary;
                    _gamepadHintQuickSpellName = quickSpellName;
                    _gamepadHintsDirty = true;
                }
                /* The Facing style, its X and B holds, A's Talk label: a peaceful creature or pet in front of a hero
                   who is neither confused nor stunned, a compass direction faced, which A engages, the line, and a
                   creature next to the hero, which X held + L1 faces */
                int facingState = 0;
                if (GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing)
                {
                    facingState = 1 + (_gamepadTurnHold.IsHeld ? 2 : 0) + (_gamepadDashHold.IsHeld ? 4 : 0)
                        + (GHGamepadFacing.IsCompass(_gamepadFacing.Direction) ? 16 : 0) + (GHApp.GamepadFacingLine ? 32 : 0);
                    GHNeighborReport hintReport = hintGame?.LatestNeighborReport;
                    if (hintReport != null && hintReport.GetNextCreature(-1) >= 0)
                        facingState += 64;
                    if ((ctx == GHGamepadMapContext.Normal || ctx == GHGamepadMapContext.Busy)
                        && Interlocked.CompareExchange(ref _gamepadFacedTalkShown, 0, 0) != 0 && !IsGamepadHeroConfusedOrStunned())
                        facingState += 8;
                }
                if (facingState != _gamepadHintFacingState)
                {
                    _gamepadHintFacingState = facingState;
                    _gamepadHintsDirty = true;
                }
                bool lookCursor = ctx == GHGamepadMapContext.GetPos && IsGamepadLookCursorNow();
                int key = (((((((int)GetGamepadOwnerFamily(ctx) * 64 + (int)dialog) * 16 + (int)style) * 4 + layers) * 4 + _gamepadHintContextCount) * 2
                    + (_gamepadAimStepper.IsAiming ? 1 : 0)) * 2 + (_gamepadLookStick.IsSteering ? 1 : 0)) * 2 + (lookCursor ? 1 : 0);
                if (_gamepadHintsDirty || key != _gamepadHintKey)
                {
                    _gamepadHintsDirty = false;
                    _gamepadHintKey = key;
                    List<GHGamepadHint> built = _gamepadHintsBuild;
                    built.Clear();
                    BuildGamepadHints(built, ctx);
                    if (style != _gamepadHintStyle || !AreGamepadHintsEqual(built, _gamepadHints))
                    {
                        _gamepadHintsBuild = _gamepadHints;
                        _gamepadHints = built;
                        _gamepadHintStyle = style;
                        if (!CanvasViewsShutDown)
                            GamepadHintCanvas.InvalidateSurface();
                    }
                }
            }
            SetGamepadHintStripVisible(_gamepadHints.Count > 0);
        }

        private static bool AreGamepadHintsEqual(List<GHGamepadHint> a, List<GHGamepadHint> b)
        {
            if (a.Count != b.Count)
                return false;
            int i;
            for (i = 0; i < a.Count; i++)
            {
                GHGamepadHint x = a[i];
                GHGamepadHint y = b[i];
                if (x.Button != y.Button || x.Hold != y.Hold || x.HasButton2 != y.HasButton2 || x.Button2 != y.Button2
                    || x.HasButton3 != y.HasButton3 || x.Button3 != y.Button3 || x.Symbol != y.Symbol || x.Highlight != y.Highlight || x.LineBreakBefore != y.LineBreakBefore
                    || !string.Equals(x.Label, y.Label, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private void SetGamepadHintStripVisible(bool visible)
        {
            if (_gamepadHintShown == visible)
                return;
            _gamepadHintShown = visible;
            GamepadHintGrid.IsVisible = visible;
        }

        /* While the gamepad is the active input outside replays and Hide Command Bar is on, the bottom command bar's
           buttons and the menus' OK and Cancel buttons are transparent and ignore input but keep their space, so the bar's height, and the messages
           and context buttons the map paint places above it, do not change between touch and controller; the hint
           strip draws its own backing, so the bar's dimmed background becomes transparent. A touch there lands on the
           bar's background, which swallows it, and ends controller mode, which brings everything back. */
        private void UpdateGamepadCommandBar()
        {
            bool hide = GHGamepadService.IsActive && !PlayingReplay && GHApp.GamepadHideCommandBar;
            if (hide != GamepadCommandBarHidden)
            {
                Interlocked.Exchange(ref _gamepadCommandBarHidden, hide ? 1 : 0);
                SetGamepadCommandBarViewHidden(ButtonRowStack, hide);
                SetGamepadCommandBarViewHidden(SimpleButtonRowStack, hide);
                SetGamepadCommandBarViewHidden(lRowAbilitiesButton, hide);
                SetGamepadCommandBarViewHidden(lRowWornItemsButton, hide);
                SetGamepadCommandBarViewHidden(MenuCloseGrid, hide);
                ButtonRowGrid.BackgroundColor = hide ? GHColors.Transparent : GHColors.ButtonGridBackgroundColor;
            }
            UpdateGamepadHintStripPosition();
        }

        /* While the gamepad is the active input outside replays and Hide Stone Buttons is on, the stone buttons are
           transparent and ignore input but keep their space, which the map paint measures and gives to the context
           buttons. The grid is always input-transparent itself, so the cascade alone decides whether its buttons take
           input. */
        private void UpdateGamepadStoneButtons()
        {
            bool hide = GHGamepadService.IsActive && !PlayingReplay && GHApp.GamepadHideStoneButtons;
            if (hide == GamepadStoneButtonsHidden)
                return;
            Interlocked.Exchange(ref _gamepadStoneButtonsHidden, hide ? 1 : 0);
            StoneButtonGrid.Opacity = hide ? 0.0 : 1.0;
            StoneButtonGrid.CascadeInputTransparent = hide;
        }

        /* Whether a canvas point is in the area of hidden stone buttons. The canvas resolves a press before it ends
           controller mode, so that press still finds the buttons hidden. */
        private bool IsPointWithinHiddenStoneButtons(SKPoint p)
        {
            if (!GamepadStoneButtonsHidden || !UIGrid.IsVisible)
                return false;
            SKRect gridRect = GetThreadSafeViewScreenRect(StoneButtonGrid);
            SKRect canvasRect = GetThreadSafeViewScreenRect(MainCanvasView);
            gridRect.Offset(-canvasRect.Left, -canvasRect.Top);
            return gridRect.Contains(p);
        }

        private static void SetGamepadCommandBarViewHidden(VisualElement view, bool hide)
        {
            view.Opacity = hide ? 0.0 : 1.0;
            view.InputTransparent = hide;
        }

        /* With the command bar hidden, the strip's row area is centered vertically in the bar's area, spilling
           evenly above and below it when taller, but never below the page, and the paint centers the row on the
           bar. With the bar shown while the gamepad is the active input outside replays, the strip sits on the
           bar's top edge, over the map's lowest messages, and the row at its bottom. Otherwise the strip keeps its
           XAML margin and the row sits at its bottom. The canvas height follows Hint Size, so none depends on the
           hints. The margin is set only when it changes by a whole DIP, and it does not affect the bar's bounds. It also
           updates the text and menu canvases' bottom reserves. */
        private void UpdateGamepadHintStripPosition()
        {
            if (!_gamepadHintDefaultMarginSaved)
            {
                _gamepadHintDefaultMargin = GamepadHintGrid.Margin;
                _gamepadHintDefaultMarginSaved = true;
            }
            float hintScale = GHApp.GamepadHintScale;
            if (hintScale != _gamepadHintScaleApplied)
            {
                _gamepadHintScaleApplied = hintScale;
                _gamepadHintCanvasHeightDips = GetGamepadHintCanvasHeightDips(hintScale);
                GamepadHintCanvas.HeightRequest = _gamepadHintCanvasHeightDips;
                if (!CanvasViewsShutDown)
                    GamepadHintCanvas.InvalidateSurface();
            }
            Thickness margin = _gamepadHintDefaultMargin;
            float rowCenter = 0f;
            bool aboveBar = !GamepadCommandBarHidden && GHGamepadService.IsActive && !PlayingReplay;
            double barBottomGap, barHeight;
            if ((GamepadCommandBarHidden || aboveBar) && TryGetGamepadCommandBarArea(out barBottomGap, out barHeight))
            {
                if (aboveBar)
                {
                    margin.Bottom = Math.Max(0.0, Math.Round(barBottomGap + barHeight));
                }
                else
                {
                    double barCenter = barBottomGap + barHeight * 0.5;
                    double areaHeight = _gamepadHintCanvasHeightDips - GamepadHintExtraHeightDips;
                    margin.Bottom = Math.Max(0.0, Math.Round(barCenter - areaHeight * 0.5));
                    rowCenter = (float)(barCenter - margin.Bottom);
                }
            }
            Thickness current = GamepadHintGrid.Margin;
            if (Math.Abs(current.Bottom - margin.Bottom) >= 1.0 || Math.Abs(current.Top - margin.Top) >= 1.0
                || Math.Abs(current.Left - margin.Left) >= 1.0 || Math.Abs(current.Right - margin.Right) >= 1.0)
                GamepadHintGrid.Margin = margin;
            if (Math.Abs(rowCenter - _gamepadHintRowCenterDips) >= 0.5f)
            {
                _gamepadHintRowCenterDips = rowCenter;
                if (!CanvasViewsShutDown)
                    GamepadHintCanvas.InvalidateSurface();
            }
            UpdateGamepadDialogBottomReserves();
        }

        /* The command bar's height and the distance from its bottom to the bottom of RootGrid, which holds the strip;
           false when the bar is not shown or not laid out */
        private bool TryGetGamepadCommandBarArea(out double bottomGap, out double height)
        {
            bottomGap = 0;
            height = 0;
            if (!MainGrid.IsVisible || !UIGrid.IsVisible || !ButtonRowGrid.IsVisible)
                return false;
            height = ButtonRowGrid.Height;
            double rootHeight = RootGrid.Height;
            if (height <= 0 || rootHeight <= 0)
                return false;
            double top = 0;
            Element element = ButtonRowGrid;
            while (element != null && element != RootGrid)
            {
                VisualElement visual = element as VisualElement;
                if (visual != null)
                    top += visual.Y + visual.TranslationY;
                element = element.Parent;
            }
            if (element == null)
                return false;
            bottomGap = rootHeight - (top + height);
            return true;
        }

        /* The strip's hints for a context; dialog hints come from the dialog navigation */
        private void BuildGamepadHints(List<GHGamepadHint> hints, GHGamepadMapContext ctx)
        {
            switch (ctx)
            {
                case GHGamepadMapContext.Dialog:
                    GetDialogGamepadHints(hints);
                    break;
                case GHGamepadMapContext.Normal:
                case GHGamepadMapContext.Busy:
                    bool aimMode = GHApp.GamepadAimAndConfirmActive;
                    /* The Facing style's branches replace the Standard ones; a held shoulder's layer shows even
                       while X or B is held, because the layer is what the next press does */
                    bool facing = GHApp.GamepadControlStyle == GHGamepadControlStyle.Facing;
                    string engageLabel = (_gamepadHintFacingState & 8) != 0 ? "Talk" : "Attack";
                    if (_gamepadRunArmed)
                    {
                        /* With Aim and Confirm, A runs to the aimed square instead of the stick */
                        GHGamepadHint runHint = aimMode ? new GHGamepadHint(GHGamepadButton.A, "Run", false)
                            : GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Run");
                        runHint.Highlight = true;
                        hints.Add(runHint);
                        runHint = GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Run");
                        runHint.Highlight = true;
                        hints.Add(runHint);
                        hints.Add(new GHGamepadHint(GHGamepadButton.L3, "Cancel", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.B, "Cancel", false));
                    }
                    else if (_gamepadLeftModifierHeld && _gamepadRightModifierHeld)
                    {
                        AddGamepadHeldModifierHint(hints, GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RB, null));
                        if (facing)
                        {
                            /* A as under L1 + R1 in the Standard style, B and Y as under L1 there, and X as Y under
                               L1 + R1 there */
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, "Context", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.B, "Search 20", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.X, "Rest", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Wait", false));
                            hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Zoom"));
                        }
                        else
                        {
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, "Context", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Rest", false));
                        }
                        /* Releasing a shoulder from the unused chord opens the Quick radial */
                        if (_gamepadShoulderChord)
                        {
                            bool rightQuick = _gamepadFirstShoulder != GHGamepadButton.RB;
                            hints.Add(new GHGamepadHint(rightQuick ? GHGamepadButton.RB : GHGamepadButton.LB,
                                rightQuick ? "Release: Right Quick" : "Release: Left Quick", false));
                        }
                    }
                    else if (_gamepadLeftModifierHeld)
                    {
                        AddGamepadHeldModifierHint(hints, new GHGamepadHint(GHGamepadButton.LB, null, true));
                        if (facing)
                        {
                            /* A as under L1 in the Standard style, B as alone there, and Y as X under L1 there */
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, "Commands", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.B, "Search", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.X, "Repeat", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Stash", false));
                        }
                        else
                        {
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, "Commands", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.B, "Search 20", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.X, "Stash", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Wait", false));
                        }
                        AddGamepadTriggerHint(hints, GHGamepadButton.RT, _gamepadHintRTSecondaryCommand, _gamepadHintQuickSpellName);
                        hints.Add(new GHGamepadHint(GHGamepadButton.RB, facing ? "Quick, Zoom" : "Quick", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Menu, "Abilities", false));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.RightStick, "Look"));
                    }
                    else if (_gamepadRightModifierHeld && facing)
                    {
                        if (_gamepadTurnHold.IsHeld)
                        {
                            /* X and R1 held: X's layer with R1's diagonal turns, rotation and up and down. L1, L3
                               and View act under X, not as R1's layer. */
                            AddGamepadHeldModifierHint(hints, GHGamepadHint.Pair(GHGamepadButton.X, GHGamepadButton.RB, null));
                            hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Diagonal"));
                            hints.Add(GHGamepadHint.Pair(GHGamepadButton.DPadLeft, GHGamepadButton.DPadRight, "Rotate"));
                            hints.Add(new GHGamepadHint(GHGamepadButton.DPadUp, "Up", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.DPadDown, "Down", false));
                            hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.L3, "Self"));
                            hints.Add(new GHGamepadHint(GHGamepadButton.View, (_gamepadHintFacingState & 32) != 0 ? "Hide line" : "Show line", false));
                            if (!_gamepadDashHold.IsHeld)
                                AddGamepadTriggerHint(hints, GHGamepadButton.LT, _gamepadHintLTSecondaryCommand, _gamepadHintQuickSpellName);
                            if ((_gamepadHintFacingState & 16) != 0)
                                hints.Add(new GHGamepadHint(GHGamepadButton.A, engageLabel, false));
                        }
                        else
                        {
                            AddGamepadHeldModifierHint(hints, new GHGamepadHint(GHGamepadButton.RB, null, true));
                            hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Diagonal"));
                            hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Diagonal"));
                            if (!_gamepadDashHold.IsHeld)
                                hints.Add(new GHGamepadHint(GHGamepadButton.B, "Equipment", false));
                            hints.Add(new GHGamepadHint(GHGamepadButton.View, "Zoom", false));
                            if (!_gamepadDashHold.IsHeld)
                            {
                                AddGamepadTriggerHint(hints, GHGamepadButton.LT, _gamepadHintLTSecondaryCommand, _gamepadHintQuickSpellName);
                                hints.Add(new GHGamepadHint(GHGamepadButton.L3, "Center", false));
                                hints.Add(new GHGamepadHint(GHGamepadButton.LB, "Quick, Zoom", false));
                            }
                        }
                    }
                    else if (_gamepadRightModifierHeld)
                    {
                        AddGamepadHeldModifierHint(hints, new GHGamepadHint(GHGamepadButton.RB, null, true));
                        hints.Add(new GHGamepadHint(GHGamepadButton.View, "Equipment", false));
                        AddGamepadTriggerHint(hints, GHGamepadButton.LT, _gamepadHintLTSecondaryCommand, _gamepadHintQuickSpellName);
                        hints.Add(new GHGamepadHint(GHGamepadButton.LB, "Quick", false));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Zoom"));
                        hints.Add(aimMode ? new GHGamepadHint(GHGamepadButton.A, "Run", false)
                            : GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Run"));
                        hints.Add(new GHGamepadHint(GHGamepadButton.L3, "Center", false));
                    }
                    else if (facing && _gamepadTurnHold.IsHeld)
                    {
                        AddGamepadHeldModifierHint(hints, new GHGamepadHint(GHGamepadButton.X, null, true));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Turn"));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Turn"));
                        hints.Add(new GHGamepadHint(GHGamepadButton.RB, "Up, Down, Rotate", false));
                        if ((_gamepadHintFacingState & 64) != 0)
                            hints.Add(new GHGamepadHint(GHGamepadButton.LB, "Next creature", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.L3, "Self", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.View, (_gamepadHintFacingState & 32) != 0 ? "Hide line" : "Show line", false));
                        if ((_gamepadHintFacingState & 16) != 0)
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, engageLabel, false));
                    }
                    else if (facing && _gamepadDashHold.IsHeld)
                    {
                        /* Also while a held A + B keeps waiting */
                        AddGamepadHeldModifierHint(hints, new GHGamepadHint(GHGamepadButton.B, null, true));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Run"));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.DPad, "Run"));
                        hints.Add(new GHGamepadHint(GHGamepadButton.A, "Wait", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Messages", false));
                    }
                    else if (facing)
                    {
                        /* The taps and A on the first line, the holds on the second. L3 Run is left out, since B
                           covers it. A engages only a compass direction. */
                        if ((_gamepadHintFacingState & 16) != 0)
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, engageLabel, false));
                        hints.Add(GHGamepadHint.Pair(GHGamepadButton.B, GHGamepadButton.A, "Wait"));
                        hints.Add(new GHGamepadHint(GHGamepadButton.X, _gamepadHintContextLabel != null ? _gamepadHintContextLabel :
                            _gamepadHintContextCount == 1 ? "Act" : _gamepadHintContextCount > 1 ? "Actions" : "Commands", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Pick up", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.B, "Inventory", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.LB, "Fire", false));
                        AddGamepadTriggerHint(hints, GHGamepadButton.LT, _gamepadHintLTCommand, _gamepadHintQuickSpellName);
                        AddGamepadTriggerHint(hints, GHGamepadButton.RT, _gamepadHintRTCommand, _gamepadHintQuickSpellName);
                        /* While R2 casts the quick spell, its secondary command, the full spell list for casters */
                        if (_gamepadHintRTCommand == GHUtils.Meta(26))
                        {
                            string facingSecondaryLabel = GetGamepadTriggerHintLabel(_gamepadHintRTSecondaryCommand, _gamepadHintQuickSpellName);
                            if (facingSecondaryLabel != null)
                                hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RT, facingSecondaryLabel));
                        }
                        GHGamepadHint turnHold = new GHGamepadHint(GHGamepadButton.X, "Turn", true);
                        turnHold.LineBreakBefore = true;
                        hints.Add(turnHold);
                        hints.Add(new GHGamepadHint(GHGamepadButton.B, "Run", true));
                        hints.Add(new GHGamepadHint(GHGamepadButton.RB, "Diagonal", true));
                        hints.Add(new GHGamepadHint(GHGamepadButton.LB, "More", true));
                        hints.Add(new GHGamepadHint(GHGamepadButton.R3, "Toggles", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.View, "Minimap", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Menu, "Game menu", false));
                    }
                    else
                    {
                        if (aimMode && _gamepadAimStepper.IsAiming)
                            hints.Add(new GHGamepadHint(GHGamepadButton.A, "Move", false));
                        else
                            hints.Add(new GHGamepadHint(GHGamepadButton.A,
                                _gamepadHintContextCount == 1 ? "Act" : _gamepadHintContextCount > 1 ? "Actions" : "Commands", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.B, "Search", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.X, "Pick up", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Repeat", false));
                        AddGamepadTriggerHint(hints, GHGamepadButton.LT, _gamepadHintLTCommand, _gamepadHintQuickSpellName);
                        AddGamepadTriggerHint(hints, GHGamepadButton.RT, _gamepadHintRTCommand, _gamepadHintQuickSpellName);
                        /* While R2 casts the quick spell, its secondary command, the full spell list for casters */
                        if (_gamepadHintRTCommand == GHUtils.Meta(26))
                        {
                            string secondaryLabel = GetGamepadTriggerHintLabel(_gamepadHintRTSecondaryCommand, _gamepadHintQuickSpellName);
                            if (secondaryLabel != null)
                                hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RT, secondaryLabel));
                        }
                        GHGamepadHint leftModifier = new GHGamepadHint(GHGamepadButton.LB, "More", true);
                        leftModifier.LineBreakBefore = true;
                        hints.Add(leftModifier);
                        hints.Add(new GHGamepadHint(GHGamepadButton.RB, "More", true));
                        hints.Add(new GHGamepadHint(GHGamepadButton.L3, "Run", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.R3, "Toggles", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.Menu, "Game menu", false));
                        hints.Add(new GHGamepadHint(GHGamepadButton.View, "Inventory", false));
                    }
                    break;
                case GHGamepadMapContext.GetPos:
                    hints.Add(new GHGamepadHint(GHGamepadButton.A, "Select", false));
                    hints.Add(new GHGamepadHint(GHGamepadButton.B, "Cancel", false));
                    hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RB, "Interesting"));
                    hints.Add(GHGamepadHint.Pair(GHGamepadButton.LT, GHGamepadButton.RT, "Monsters"));
                    hints.Add(new GHGamepadHint(GHGamepadButton.Y, "Self", false));
                    if (_gamepadLookStick.IsSteering)
                    {
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.RightStick, "Cursor"));
                        hints.Add(GHGamepadHint.ForSymbol(GHGamepadHintSymbol.LeftStick, "Walk"));
                    }
                    if (IsGamepadLookCursorNow())
                        hints.Add(new GHGamepadHint(GHGamepadButton.View, "Details", false));
                    break;
                case GHGamepadMapContext.GetDir:
                    hints.Add(new GHGamepadHint(GHGamepadButton.B, "Cancel", false));
                    break;
                case GHGamepadMapContext.Replay:
                    hints.Add(new GHGamepadHint(GHGamepadButton.A, "Pause", false));
                    hints.Add(GHGamepadHint.Pair(GHGamepadButton.LB, GHGamepadButton.RB, "Speed"));
                    hints.Add(new GHGamepadHint(GHGamepadButton.B, "Quit", false));
                    break;
                case GHGamepadMapContext.NumberPad:
                    hints.Add(new GHGamepadHint(GHGamepadButton.B, "Cancel", false));
                    break;
                default:
                    break;
            }
        }

        /* The held modifier's badges and hold mark, highlighted and without a label, first */
        private static void AddGamepadHeldModifierHint(List<GHGamepadHint> hints, GHGamepadHint hint)
        {
            hint.Hold = true;
            hint.Highlight = true;
            hints.Add(hint);
        }

        /* A trigger and the label of its command; nothing when the command is None */
        private static void AddGamepadTriggerHint(List<GHGamepadHint> hints, GHGamepadButton trigger, int command, string quickSpellName)
        {
            string label = GetGamepadTriggerHintLabel(command, quickSpellName);
            if (label != null)
                hints.Add(new GHGamepadHint(trigger, label, false));
        }

        /* A trigger command's label, Cast and the quick spell's name for Cast Quick; null for None */
        private static string GetGamepadTriggerHintLabel(int command, string quickSpellName)
        {
            if (command == 0)
                return null;
            if (command == GHUtils.Meta(26) && !string.IsNullOrEmpty(quickSpellName))
                return "Cast " + ToGamepadTitleCase(quickSpellName);
            SelectableShortcutButton item = GHApp.GetGamepadCommandItem(command);
            if (item == null || item.GHCommand == 0 || string.IsNullOrEmpty(item.Label))
                return null;
            return item.Label;
        }

        /* "minor healing" as "Minor Healing" */
        private static string ToGamepadTitleCase(string text)
        {
            char[] chars = text.ToCharArray();
            bool wordStart = true;
            int i;
            for (i = 0; i < chars.Length; i++)
            {
                if (char.IsWhiteSpace(chars[i]))
                    wordStart = true;
                else
                {
                    if (wordStart)
                        chars[i] = char.ToUpperInvariant(chars[i]);
                    wordStart = false;
                }
            }
            return new string(chars);
        }
    }
}
