using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Net.Http;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Collections;
using System.Data;
using System.Xml.Linq;
using GnollHackX.Performance;

#if GNH_MAUI
using GnollHackX;
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using Microsoft.Maui.Controls;
using System.Security.AccessControl;
using Microsoft.Maui.Graphics;

//#if IOS || MACCATALYST
//using CoreAnimation;
//using CoreGraphics;
//using UIKit;
//#endif
#if WINDOWS
using Windows.UI.Core;
using Windows.System;
using GnollHackM.Platforms.Windows;
using GnollHackM.WinUI;
#endif

namespace GnollHackM
#else
using Xamarin.Forms;
using Xamarin.Forms.Xaml;
using Xamarin.Essentials;
using GnollHackX.Controls;
using Xamarin.Forms.PlatformConfiguration;
using Xamarin.Forms.PlatformConfiguration.iOSSpecific;
using Xamarin.Forms.PlatformConfiguration.AndroidSpecific;
using SkiaSharp.Views.Forms;
using static Xamarin.Essentials.Permissions;
using Xamarin.Forms.PlatformConfiguration.TizenSpecific;

namespace GnollHackX.Pages.Game
#endif
{
    /* The main canvas: map and status drawing helpers, color filters, autodraws, item twinkles, map offsets,
       clipping and zoom, floating texts and effects, and touch, mouse and hover input on the map. */
    public partial class GamePage
    {
        private readonly object _canvasButtonLock = new object();
        private SKRect _canvasButtonRect = new SKRect(0, 0, 0, 0);

        private int[] _statusmarkorder = { (int)game_ui_status_mark_types.STATUS_MARK_TOWNGUARD_PEACEFUL, (int)game_ui_status_mark_types.STATUS_MARK_TOWNGUARD_HOSTILE, (int)game_ui_status_mark_types.STATUS_MARK_HIGH_LEVEL, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, (int)game_ui_status_mark_types.STATUS_MARK_EATING, (int)game_ui_status_mark_types.STATUS_MARK_FROZEN };
        public string[] _condition_names = new string[(int)bl_conditions.NUM_BL_CONDITIONS] {
            "Petrifying",
            "Slimed",
            "Being strangled",
            "Suffocating",
            "Food poisoned",
            "Terminally ill",
            "Blind",
            "Deaf",
            "Stun",
            "Confused",
            "Hallucinating",
            "Levitating",
            "Flying",
            "Riding",
            "Slowed",
            "Paralyzed",
            "Frightened",
            "Sleeping",
            "Cancelled",
            "Silenced",
            "Grabbed",
            "Mummy rot",
            "Lycanthropy",
            "Wounded legs",
        };

        public string[] _status_names = new string[(int)game_ui_status_mark_types.MAX_STATUS_MARKS] {
            "Pet",
            "Peaceful",
            "Detected",
            "Bounty",
            "Satiated",
            "Hungry",
            "Weak",
            "Fainting",
            "Burdened",
            "Stressed",
            "Strained",
            "Overtaxed",
            "Overloaded",
            "Two-weapon fighting",
            "Skill available",
            "Saddled",
            "Low hit points",
            "Critical hit points",
            "Cooldown",
            "Trapped",
            "Grabber",
            "Carrying object",
            "Peaceful townguard",
            "Hostile townguard",
            "Eating",
            "Busy",
            "High level",
        };

        private SKPoint[] _hoverAnimation = new SKPoint[]
        {
            new SKPoint(1f, 2f),
            new SKPoint(1.5f, 1.75f),
            new SKPoint(2f, 1.5f),
            new SKPoint(2.5f, 1.25f),
            new SKPoint(3f, 1f),
            new SKPoint(3.5f, 0.75f),
            new SKPoint(4f, 0.5f),
            new SKPoint(4.25f, 0.25f),
            new SKPoint(4.5f, 0f),
            new SKPoint(4.25f, 0.25f),
            new SKPoint(4f, 0.5f),
            new SKPoint(3.5f, 0.75f),
            new SKPoint(3f, 1f),
            new SKPoint(2.5f, 1.25f),
            new SKPoint(2f, 1.5f),
            new SKPoint(1.5f, 1.75f),
            new SKPoint(1f, 2f),
            new SKPoint(0.5f, 2.25f),
            new SKPoint(0f, 2.5f),
            new SKPoint(-0.5f, 2.25f),
            new SKPoint(-1f, 2f),
            new SKPoint(-1.5f, 1.75f),
            new SKPoint(-2f, 1.5f),
            new SKPoint(-2.5f, 1.25f),
            new SKPoint(-3f, 1f),
            new SKPoint(-3.5f, 0.75f),
            new SKPoint(-4f, 0.5f),
            new SKPoint(-4.25f, 0.25f),
            new SKPoint(-4.5f, 0f),
            new SKPoint(-4.25f, 0.25f),
            new SKPoint(-4f, 0.5f),
            new SKPoint(-3.5f, 0.75f),
            new SKPoint(-3f, 1f),
            new SKPoint(-2.5f, 1.25f),
            new SKPoint(-2f, 1.5f),
            new SKPoint(-1.5f, 1.75f),
            new SKPoint(-1f, 2f),
            new SKPoint(-0.5f, 2.25f),
            new SKPoint(0f, 2.5f),
        };

        private SKPoint[] _flyingAnimation = new SKPoint[]
        {
            new SKPoint(0f, 0f),
            new SKPoint(0f, 0.1f),
            new SKPoint(0f, 0.25f),
            new SKPoint(0f, 0.5f),
            new SKPoint(0f, 1f),
            new SKPoint(0f, 1.5f),
            new SKPoint(0f, 2f),
            new SKPoint(0f, 2.5f),
            new SKPoint(0f, 3f),
            new SKPoint(0f, 3.5f),
            new SKPoint(0f, 4f),
            new SKPoint(0f, 4.5f),
            new SKPoint(0f, 4.75f),
            new SKPoint(0f, 4.9f),
            new SKPoint(0f, 5f),
            new SKPoint(0f, 4.9f),
            new SKPoint(0f, 4.75f),
            new SKPoint(0f, 4.5f),
            new SKPoint(0f, 4f),
            new SKPoint(0f, 3.5f),
            new SKPoint(0f, 3f),
            new SKPoint(0f, 2.5f),
            new SKPoint(0f, 2f),
            new SKPoint(0f, 1.5f),
            new SKPoint(0f, 1f),
            new SKPoint(0f, 0.5f),
            new SKPoint(0f, 0.25f),
            new SKPoint(0f, 0.1f),
        };

        private SKPoint[] _blobAnimation = new SKPoint[]
        {
            new SKPoint(1.00000f, 0.9800f),
            new SKPoint(0.99625f, 0.9820f),
            new SKPoint(0.99250f, 0.9840f),
            new SKPoint(0.98500f, 0.9860f),
            new SKPoint(0.97750f, 0.9880f),
            new SKPoint(0.97000f, 0.9900f),
            new SKPoint(0.96250f, 0.9920f),
            new SKPoint(0.95500f, 0.9940f),
            new SKPoint(0.94750f, 0.9960f),
            new SKPoint(0.94000f, 0.9970f),
            new SKPoint(0.93250f, 0.9980f),
            new SKPoint(0.92875f, 0.9990f),
            new SKPoint(0.92688f, 0.9995f),
            new SKPoint(0.92500f, 1.0000f),
            new SKPoint(0.92688f, 0.9995f),
            new SKPoint(0.92875f, 0.9990f),
            new SKPoint(0.93250f, 0.9980f),
            new SKPoint(0.94000f, 0.9970f),
            new SKPoint(0.94750f, 0.9960f),
            new SKPoint(0.95500f, 0.9940f),
            new SKPoint(0.96250f, 0.9920f),
            new SKPoint(0.97000f, 0.9900f),
            new SKPoint(0.97750f, 0.9880f),
            new SKPoint(0.98500f, 0.9860f),
            new SKPoint(0.99250f, 0.9840f),
            new SKPoint(0.99625f, 0.9820f),
            new SKPoint(1.00000f, 0.9800f),
        };

        private SKPoint[] _swimAnimation = new SKPoint[]
        {
            new SKPoint(0f, -0f),
            new SKPoint(0f, -0.1f),
            new SKPoint(0f, -0.2f),
            new SKPoint(0f, -0.4f),
            new SKPoint(0f, -0.6f),
            new SKPoint(0f, -0.8f),
            new SKPoint(0f, -1f),
            new SKPoint(0f, -1.2f),
            new SKPoint(0f, -1.4f),
            new SKPoint(0f, -1.6f),
            new SKPoint(0f, -1.8f),
            new SKPoint(0f, -2f),
            new SKPoint(0f, -2.2f),
            new SKPoint(0f, -2.4f),
            new SKPoint(0f, -2.6f),
            new SKPoint(0f, -2.8f),
            new SKPoint(0f, -2.9f),
            new SKPoint(0f, -3f),
            new SKPoint(0f, -2.9f),
            new SKPoint(0f, -2.8f),
            new SKPoint(0f, -2.6f),
            new SKPoint(0f, -2.4f),
            new SKPoint(0f, -2.2f),
            new SKPoint(0f, -2f),
            new SKPoint(0f, -1.8f),
            new SKPoint(0f, -1.6f),
            new SKPoint(0f, -1.4f),
            new SKPoint(0f, -1.2f),
            new SKPoint(0f, -1.0f),
            new SKPoint(0f, -0.8f),
            new SKPoint(0f, -0.6f),
            new SKPoint(0f, -0.4f),
            new SKPoint(0f, -0.2f),
            new SKPoint(0f, -0.1f),
            new SKPoint(0f, 0f),
        };

        private SKPoint[] _sharkAnimation = new SKPoint[]
        {
            new SKPoint(0f, 0f),
            new SKPoint(0f, 0.1f),
            new SKPoint(0f, 0.25f),
            new SKPoint(0f, 0.5f),
            new SKPoint(0f, 1f),
            new SKPoint(0f, 1.5f),
            new SKPoint(0f, 2f),
            new SKPoint(0f, 2.5f),
            new SKPoint(0f, 3f),
            new SKPoint(0f, 3.5f),
            new SKPoint(0f, 4f),
            new SKPoint(0f, 4.5f),
            new SKPoint(0f, 4.75f),
            new SKPoint(0f, 4.9f),
            new SKPoint(0f, 5f),
            new SKPoint(0f, 4.9f),
            new SKPoint(0f, 4.75f),
            new SKPoint(0f, 4.5f),
            new SKPoint(0f, 4f),
            new SKPoint(0f, 3.5f),
            new SKPoint(0f, 3f),
            new SKPoint(0f, 2.5f),
            new SKPoint(0f, 2f),
            new SKPoint(0f, 1.5f),
            new SKPoint(0f, 1f),
            new SKPoint(0f, 0.5f),
            new SKPoint(0f, 0.25f),
            new SKPoint(0f, 0.1f),
        };

        private SKPoint[] _humanBreatheAnimation = new SKPoint[]
        {
            new SKPoint(0.99000f, 1.000f),
            new SKPoint(0.99025f, 0.9995f),
            new SKPoint(0.99050f, 0.9990f),
            new SKPoint(0.99100f, 0.9980f),
            new SKPoint(0.99200f, 0.9960f),
            new SKPoint(0.99300f, 0.9940f),
            new SKPoint(0.99400f, 0.9920f),
            new SKPoint(0.99500f, 0.9900f),
            new SKPoint(0.99600f, 0.9880f),
            new SKPoint(0.99700f, 0.9860f),
            new SKPoint(0.99800f, 0.9840f),
            new SKPoint(0.99900f, 0.9820f),
            new SKPoint(0.99950f, 0.9810f),
            new SKPoint(0.99975f, 0.9805f),
            new SKPoint(1.00000f, 0.9800f),
            new SKPoint(1.00000f, 0.9800f),
            new SKPoint(0.99975f, 0.9805f),
            new SKPoint(0.99950f, 0.9810f),
            new SKPoint(0.99900f, 0.9820f),
            new SKPoint(0.99800f, 0.9840f),
            new SKPoint(0.99700f, 0.9860f),
            new SKPoint(0.99600f, 0.9880f),
            new SKPoint(0.99500f, 0.9900f),
            new SKPoint(0.99400f, 0.9920f),
            new SKPoint(0.99300f, 0.9940f),
            new SKPoint(0.99200f, 0.9960f),
            new SKPoint(0.99100f, 0.9980f),
            new SKPoint(0.99050f, 0.9990f),
            new SKPoint(0.99025f, 0.9995f),
        };

        private SKPoint[] _animalBreatheAnimation = new SKPoint[]
        {
            new SKPoint(1.0000f, 0.9800f),
            new SKPoint(0.9995f, 0.9805f),
            new SKPoint(0.9990f, 0.9810f),
            new SKPoint(0.9980f, 0.9820f),
            new SKPoint(0.9960f, 0.9840f),
            new SKPoint(0.9940f, 0.9860f),
            new SKPoint(0.9920f, 0.9880f),
            new SKPoint(0.9900f, 0.9900f),
            new SKPoint(0.9880f, 0.9920f),
            new SKPoint(0.9860f, 0.9940f),
            new SKPoint(0.9840f, 0.9960f),
            new SKPoint(0.9820f, 0.9980f),
            new SKPoint(0.9810f, 0.9990f),
            new SKPoint(0.9805f, 0.9995f),
            new SKPoint(0.9800f, 1.0000f),
            new SKPoint(0.9800f, 1.0000f),
            new SKPoint(0.9805f, 0.9995f),
            new SKPoint(0.9810f, 0.9990f),
            new SKPoint(0.9820f, 0.9980f),
            new SKPoint(0.9840f, 0.9960f),
            new SKPoint(0.9860f, 0.9940f),
            new SKPoint(0.9880f, 0.9920f),
            new SKPoint(0.9900f, 0.9900f),
            new SKPoint(0.9920f, 0.9880f),
            new SKPoint(0.9940f, 0.9860f),
            new SKPoint(0.9960f, 0.9840f),
            new SKPoint(0.9980f, 0.9820f),
            new SKPoint(0.9990f, 0.9810f),
            new SKPoint(0.9995f, 0.9805f),
            new SKPoint(1.0000f, 0.9800f),
        };

        private bool _show_cursor_on_u;

        private ObjectDataItem _uChain = null;
        private ObjectDataItem _uBall = null;


        /* Persistent temporary bitmap */
        SKBitmap _tempBitmap = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight, SKImageInfo.PlatformColorType, SKAlphaType.Unpremul);

        //private readonly object _skillRectLock = new object();
        //private SKRect _skillRect = new SKRect();
        //public SKRect SkillRect { get { lock (_skillRectLock) { return _skillRect; } } set { lock (_skillRectLock) { _skillRect = value; } } }

        //private readonly object _prevWepRectLock = new object();
        //private SKRect _prevWepRect = new SKRect();
        //public SKRect PrevWepRect { get { lock (_prevWepRectLock) { return _prevWepRect; } } set { lock (_prevWepRectLock) { _prevWepRect = value; } } }

        //private readonly object _healthRectLock = new object();
        //private SKRect _healthRect = new SKRect();
        //public SKRect HealthRect { get { lock (_healthRectLock) { return _healthRect; } } set { lock (_healthRectLock) { _healthRect = value; } } }

        //private readonly object _manaRectLock = new object();
        //private SKRect _manaRect = new SKRect();
        //public SKRect ManaRect { get { lock (_manaRectLock) { return _manaRect; } } set { lock (_manaRectLock) { _manaRect = value; } } }

        //private readonly object _statusBarRectLock = new object();
        //private SKRect _statusBarRect = new SKRect();
        //public SKRect StatusBarRect { get { lock (_statusBarRectLock) { return _statusBarRect; } } set { lock (_statusBarRectLock) { _statusBarRect = value; } } }
        //private readonly object _youRectLock = new object();
        //private SKRect _youRect = new SKRect();
        //public SKRect YouRect { get { lock (_youRectLock) { return _youRect; } } set { lock (_youRectLock) { _youRect = value; } } }

        private float _originMapOffsetWithNewClipX;
        private float _originMapOffsetWithNewClipY;
        private bool _targetClipOn;
        private long _targetClipStartCounterValue;
        private double _targetClipPanTime;

        private int _clipX;
        private int _clipY;
        private readonly object _clipLock = new object();

        private int _mapNoClipMode = 0;
        public bool MapNoClipMode { get { return Interlocked.CompareExchange(ref _mapNoClipMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapNoClipMode, value ? 1 : 0); } }

        private int _mapLookMode = 0;
        public bool MapLookMode { get { return Interlocked.CompareExchange(ref _mapLookMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapLookMode, value ? 1 : 0); } }

        private bool _savedMapTravelMode = false;
        private bool _savedMapTravelModeOnLevel = false;
        private int _mapTravelMode = 0;
        public bool MapTravelMode { get { return Interlocked.CompareExchange(ref _mapTravelMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapTravelMode, value ? 1 : 0); } }
        public bool MapWalkMode { get { return (!MapTravelMode && !MapLookMode); } }
        private int _mapIgnoreMode = 0;
        public bool MapIgnoreMode { get { return Interlocked.CompareExchange(ref _mapIgnoreMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapIgnoreMode, value ? 1 : 0); } }
        private int _mapAutoDig = 0;
        public bool MapAutoDig { get { return Interlocked.CompareExchange(ref _mapAutoDig, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapAutoDig, value ? 1 : 0); } }

        private int _mapMiniMode = 0;
        public bool ZoomMiniMode { get { return Interlocked.CompareExchange(ref _mapMiniMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapMiniMode, value ? 1 : 0); } }

        private int _mapAlternateMode = 0;
        public bool ZoomAlternateMode { get { return Interlocked.CompareExchange(ref _mapAlternateMode, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapAlternateMode, value ? 1 : 0); } }

        private float _defaultMapFontSize = GHConstants.MapFontDefaultSize;
        private float _mapFontSize = GHConstants.MapFontDefaultSize;
        private float _mapFontAlternateSize = GHConstants.MapFontDefaultSize * GHConstants.MapFontRelativeAlternateSize;
        private float _mapFontMiniRelativeSize = 1.0f;
        private int _mapFontShowPercentageDecimal = 0;

        public float DefaultMapFontSize 
        { 
            get 
            { 
                float res = Interlocked.CompareExchange(ref _defaultMapFontSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            } 
            set { Interlocked.Exchange(ref _defaultMapFontSize, value); } }
        public float MapFontSize 
        {
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontSize, value); } 
        }
        public float MapFontAlternateSize 
        {
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontAlternateSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontAlternateSize, value); } 
        }
        public float MapFontMiniRelativeSize 
        {            
            get
            {
                float res = Interlocked.CompareExchange(ref _mapFontMiniRelativeSize, 0.0f, 0.0f);
                return res == 0.0f ? 1.0f : res;
            }
            set { Interlocked.Exchange(ref _mapFontMiniRelativeSize, value); } 
        }
        public bool MapFontShowPercentageDecimal { get { return Interlocked.CompareExchange(ref _mapFontShowPercentageDecimal, 0, 0) != 0; } set { Interlocked.Exchange(ref _mapFontShowPercentageDecimal, value ? 1 : 0); } }

        private readonly object _tileSizeLock = new object();
        private float _usedTileWidth;
        private float _usedTileHeight;
        private float _mapWidth;
        private float _mapHeight;
        /* Tile size and font ascent per unit of map font size, from the last paint; 0 until the first paint */
        private float _tileWidthPerFontSize;
        private float _tileHeightPerFontSize;
        private float _mapFontAscentPerFontSize;

        private float _mapFontAscent = 0.0f;
        private float UsedMapFontAscent { get { return Interlocked.CompareExchange(ref _mapFontAscent, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _mapFontAscent, value); } }
        public SKImage[] TileMap { get { return GHApp._tileMap; } }

        /* Item twinkles; everything below is used on the map's paint thread only */
        private struct ItemTwinkleState { public long Cycle; public byte Count; public bool Drawing; }
        private struct ItemSpriteRecord { public ObjectDataItem Item; public bool HFlip, VFlip; public int Sheet; public SKRect Source; public SKRect Dest; }
        private struct ItemTwinkleCandidate { public uint Key; public int MapX, MapY; public SKRect Opaque; public long Cycle; public int Phase; public bool IsNew; public byte Count; }

        private readonly Dictionary<uint, ItemTwinkleState> _itemTwinkleStates = new Dictionary<uint, ItemTwinkleState>(1024);
        private readonly Dictionary<long, TileOpacity> _itemTileOpacity = new Dictionary<long, TileOpacity>(512);
        private readonly ItemTwinkleCandidate[] _itemTwinkleCandidates = new ItemTwinkleCandidate[128];
        private readonly List<uint> _itemTwinkleEvictKeys = new List<uint>(256);
        private readonly SKImage[] _itemPixmapSources = new SKImage[GHConstants.MaxTileSheets];
        private readonly SKPixmap[] _itemPixmaps = new SKPixmap[GHConstants.MaxTileSheets];
        private readonly bool[] _itemPixmapUsable = new bool[GHConstants.MaxTileSheets];
        private SKPaint _itemTwinklePaint = null;
        private int _itemTwinkleCandidateCount = 0;
        private GHGame _itemTwinkleGame = null;
        private long _itemTwinkleLastMainCounter = -1;
        private double _itemTwinkleClock = 0;
        private long _lastItemTwinkleStartTick = long.MinValue / 2;
        private int _itemAckX = -1, _itemAckY = -1, _itemAckCount = -1;
        private ObjectDataItem _itemAckTop = null;

        private const int ItemTwinkleStateLimit = 8192;

        private void ResetItemTwinkleGameState(GHGame curGame)
        {
            _itemTwinkleStates.Clear();
            _itemTwinkleGame = curGame;
            _itemTwinkleLastMainCounter = -1;
            _itemTwinkleClock = 0;
            _lastItemTwinkleStartTick = long.MinValue / 2;
            _itemAckX = -1;
            _itemAckY = -1;
            _itemAckCount = -1;
            _itemAckTop = null;
        }

        private void TrimItemTwinkleStates()
        {
            if (_itemTwinkleStates.Count <= ItemTwinkleStateLimit)
                return;

            /* Acknowledged and spent items stay; the rest restart their budgets */
            _itemTwinkleEvictKeys.Clear();
            foreach (KeyValuePair<uint, ItemTwinkleState> kvp in _itemTwinkleStates)
            {
                if (kvp.Value.Count < GHItemTwinkle.MaxTwinklesPerItem)
                    _itemTwinkleEvictKeys.Add(kvp.Key);
            }
            for (int i = 0; i < _itemTwinkleEvictKeys.Count; i++)
                _itemTwinkleStates.Remove(_itemTwinkleEvictKeys[i]);
            _itemTwinkleEvictKeys.Clear();
            if (_itemTwinkleStates.Count > ItemTwinkleStateLimit)
                _itemTwinkleStates.Clear();
        }

        /* A missing entry is a fresh item, never cycle 0 */
        private void GetItemTwinkleState(uint key, out ItemTwinkleState st)
        {
            if (!_itemTwinkleStates.TryGetValue(key, out st))
            {
                st.Cycle = -1;
                st.Count = 0;
                st.Drawing = false;
            }
        }

        /* False when the sheet's pixels cannot be read; otherwise the cached or new measurement */
        private bool GetTileOpacity(int sheet, SKRect source, out TileOpacity result)
        {
            result = default(TileOpacity);
            if (sheet < 0 || sheet >= GHConstants.MaxTileSheets)
                return false;

            SKImage img = TileMap[sheet];
            if (!ReferenceEquals(img, _itemPixmapSources[sheet]))
            {
                if (_itemPixmaps[sheet] != null)
                    _itemPixmaps[sheet].Dispose();
                SKPixmap pixmap = img?.PeekPixels();
                _itemPixmaps[sheet] = pixmap;
                _itemPixmapSources[sheet] = img;
                _itemPixmapUsable[sheet] = pixmap != null
                    && (pixmap.ColorType == SKColorType.Rgba8888 || pixmap.ColorType == SKColorType.Bgra8888);
                _itemTileOpacity.Clear();
            }
            if (!_itemPixmapUsable[sheet])
                return false;

            int left = (int)source.Left, top = (int)source.Top, srcWidth = (int)source.Width, srcHeight = (int)source.Height;
            long key = ((long)sheet << 48) | ((long)left << 28) | ((long)top << 8) | (long)(srcHeight & 0xFF);
            if (_itemTileOpacity.TryGetValue(key, out result))
                return true;

            SKPixmap pm = _itemPixmaps[sheet];
            if (left < 0 || top < 0 || srcWidth <= 0 || srcHeight <= 0 || left + srcWidth > pm.Width || top + srcHeight > pm.Height)
            {
                result = default(TileOpacity);
            }
            else
            {
                unsafe
                {
                    result = GHItemTwinkle.MeasureOpaque((byte*)pm.GetPixels(), pm.RowBytes, left, top, srcWidth, srcHeight);
                }
            }
            _itemTileOpacity[key] = result;
            return true;
        }

        private void CollectItemTwinkleCandidate(int mapx, int mapy, ref LayerInfo currentLayerInfo, ObjectData currentObjCell, ref ItemSpriteRecord spriteRecord,
            bool itemTwinkles, bool zoomMiniMode, long twinkleTick, float width)
        {
            ulong layerFlags = currentLayerInfo.layer_flags;
            if ((layerFlags & (ulong)LayerFlags.LFLAGS_CAN_SEE) == 0
                || (layerFlags & (ulong)(LayerFlags.LFLAGS_SHOWING_MEMORY | LayerFlags.LFLAGS_SHOWING_DETECTION)) != 0)
                return;

            List<ObjectDataItem> list = currentObjCell == null ? null : currentObjCell.FloorObjectList;
            if (list == null || list.Count == 0)
                return;

            ObjectDataItem top = list[0];
            if ((layerFlags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
            {
                /* A resent square has new items, so an unchanged top item means an unchanged pile */
                if (mapx == _itemAckX && mapy == _itemAckY && list.Count == _itemAckCount && ReferenceEquals(top, _itemAckTop))
                    return;

                ItemTwinkleState ack = new ItemTwinkleState { Cycle = -1, Count = GHItemTwinkle.MaxTwinklesPerItem, Drawing = false };
                for (int i = 0, cnt = list.Count; i < cnt; i++)
                {
                    ObjectDataItem item = list[i];
                    if (item != null && item.TwinkleEligible)
                        _itemTwinkleStates[GHItemTwinkle.GetKey(item.ObjData.o_id, mapx, mapy)] = ack;
                }
                _itemAckX = mapx;
                _itemAckY = mapy;
                _itemAckCount = list.Count;
                _itemAckTop = top;
                return;
            }

            if (!itemTwinkles || zoomMiniMode)
                return;

            unsafe
            {
                if (currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_MONSTER] != GHApp.NoGlyph)
                    return;
            }

            if (top == null || !top.TwinkleEligible || !ReferenceEquals(spriteRecord.Item, top))
                return;

            uint key = GHItemTwinkle.GetKey(top.ObjData.o_id, mapx, mapy);
            bool always = top.TwinkleAlways;
            long cycle;
            int phase;
            ItemTwinkleState st;
            bool continuing;
            if (always && top.TwinkleKnown)
            {
                /* Known always-twinkle items stay on the slow rhythm */
                if (!GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
                    return;
                GetItemTwinkleState(key, out st);
                continuing = st.Drawing && st.Cycle == cycle;
            }
            else if (GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, false, out cycle, out phase))
            {
                GetItemTwinkleState(key, out st);
                continuing = st.Drawing && st.Cycle == cycle;
                if (st.Count >= GHItemTwinkle.MaxTwinklesPerItem && !continuing)
                {
                    /* Spent or stood on: an always-twinkle item continues slowly, others stop */
                    if (!always || !GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
                        return;
                    continuing = st.Drawing && st.Cycle == cycle;
                }
            }
            else if (always && GHItemTwinkle.TryGetActiveTwinkle(key, twinkleTick, true, out cycle, out phase))
            {
                GetItemTwinkleState(key, out st);
                if (st.Count < GHItemTwinkle.MaxTwinklesPerItem)
                    return;
                continuing = st.Drawing && st.Cycle == cycle;
            }
            else
            {
                return;
            }
            if (st.Cycle == cycle && !st.Drawing)
                return;

            if (_itemTwinkleCandidateCount >= _itemTwinkleCandidates.Length)
                return;

            SKRect dest = spriteRecord.Dest;
            SKRect source = spriteRecord.Source;
            if (dest.Width <= 0 || dest.Height <= 0 || source.Width <= 0 || source.Height <= 0 || width <= 0)
                return;

            bool small;
            SKRect opaque;
            TileOpacity opacity;
            if (!GetTileOpacity(spriteRecord.Sheet, source, out opacity))
            {
                small = always || GHItemTwinkle.IsFallbackSmall(top.ObjData.oclass);
                opaque = dest;
            }
            else if (!opacity.Valid)
            {
                if (!always)
                    return;
                small = true;
                opaque = dest;
            }
            else
            {
                float s = dest.Width * GHItemTwinkle.NativeTileWidth / (width * source.Width);
                int opaqueW = opacity.MaxX - opacity.MinX + 1;
                int opaqueH = opacity.MaxY - opacity.MinY + 1;
                /* Always-twinkle items skip the size rule */
                small = always || GHItemTwinkle.IsSmallSize(opacity.Area * s * s, Math.Max(opaqueW, opaqueH) * s);
                float kx = dest.Width / source.Width;
                float ky = dest.Height / source.Height;
                float oLeft = spriteRecord.HFlip ? dest.Right - (opacity.MaxX + 1) * kx : dest.Left + opacity.MinX * kx;
                float oTop = spriteRecord.VFlip ? dest.Bottom - (opacity.MaxY + 1) * ky : dest.Top + opacity.MinY * ky;
                opaque = new SKRect(oLeft, oTop, oLeft + opaqueW * kx, oTop + opaqueH * ky);
            }

            if (!small)
                return;

            ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[_itemTwinkleCandidateCount++];
            c.Key = key;
            c.MapX = mapx;
            c.MapY = mapy;
            c.Opaque = opaque;
            c.Cycle = cycle;
            c.Phase = phase;
            c.IsNew = !continuing;
            c.Count = st.Count;
        }

        private void DrawItemTwinkles(SKCanvas canvas, long twinkleTick, float width, double ticksPerFrame)
        {
            int cnt = _itemTwinkleCandidateCount;
            if (cnt == 0)
                return;

            int active = 0;
            int nearest = -1;
            int nearestDistance = int.MaxValue;
            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (!c.IsNew)
                {
                    active++;
                }
                else if (GHItemTwinkle.IsAdmissionPhase(c.Phase, ticksPerFrame))
                {
                    int d = Math.Max(Math.Abs(c.MapX - _local_ux), Math.Abs(c.MapY - _local_uy));
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearest = i;
                    }
                }
            }

            int admitted = -1;
            if (nearest >= 0 && active < GHItemTwinkle.MaxActiveTwinkles
                && twinkleTick - _lastItemTwinkleStartTick >= GHItemTwinkle.MinStartSpacingTicks)
            {
                admitted = nearest;
                _lastItemTwinkleStartTick = twinkleTick;
            }

            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (!c.IsNew)
                    continue;
                /* A new candidate that is not admitted waits for its next slot */
                bool isAdmitted = i == admitted;
                _itemTwinkleStates[c.Key] = new ItemTwinkleState
                {
                    Cycle = c.Cycle,
                    Drawing = isAdmitted,
                    Count = isAdmitted ? GHItemTwinkle.IncrementCount(c.Count) : c.Count,
                };
                if (isAdmitted)
                    c.IsNew = false;
            }

            if (_itemTwinklePaint == null)
            {
                _itemTwinklePaint = new SKPaint();
                _itemTwinklePaint.Color = SKColors.White;
                _itemTwinklePaint.Style = SKPaintStyle.Fill;
                _itemTwinklePaint.BlendMode = SKBlendMode.SrcOver;
                _itemTwinklePaint.IsAntialias = true;
            }

            for (int i = 0; i < cnt; i++)
            {
                ref ItemTwinkleCandidate c = ref _itemTwinkleCandidates[i];
                if (c.IsNew)
                    continue;
                float fx, fy;
                GHItemTwinkle.GetAnchor(c.Key, c.Cycle, out fx, out fy);
                SKRect r = c.Opaque;
                UIUtils.DrawItemTwinkle(canvas, _itemTwinklePaint, r.Left + fx * r.Width, r.Top + fy * r.Height,
                    GHItemTwinkle.GetPeakRadius(r.Width, width), GHItemTwinkle.GetEnvelope(c.Phase),
                    GHItemTwinkle.GetRotationDegrees(c.Phase));
            }
        }

        public readonly object _floatingTextLock = new object();
        public readonly List<GHFloatingText> _floatingTexts = new List<GHFloatingText>();
        public readonly object _screenTextLock = new object();
        public GHScreenText _screenText = null;
        public readonly object _conditionTextLock = new object();
        public readonly List<GHConditionText> _conditionTexts = new List<GHConditionText>();
        public readonly object _screenFilterLock = new object();
        public readonly List<GHScreenFilter> _screenFilters = new List<GHScreenFilter>();
        public readonly object _guiEffectLock = new object();
        public readonly List<GHGUIEffect> _guiEffects = new List<GHGUIEffect>();

        /* Preferences may hold a value from a corrupt or hand-edited store, which the
           matching saves never produce */
        private static float ClampLoadedFontSize(float storedSize, float defaultSize, float minSize, float maxSize)
        {
            if (float.IsNaN(storedSize))
                return defaultSize;
            if (storedSize > maxSize)
                return maxSize;
            if (storedSize < minSize)
                return minSize;
            return storedSize;
        }

        private float GetDefaultMapFontSize()
        {
            float c_numerator = 1.0f;
            float c_denominator = 1.0f;
            var mainDisplayInfo = DeviceDisplay.MainDisplayInfo;
            float density = (float)mainDisplayInfo.Density;
#if GNH_MAUI
            DeviceIdiom ti = DeviceInfo.Idiom;
            if (ti == DeviceIdiom.Tablet || ti == DeviceIdiom.Phone)
            {
                c_numerator = 2.0f;
                c_denominator = 3.0f;
            }
#else
            TargetIdiom ti = Device.Idiom;
            switch (ti)
            {
                case TargetIdiom.Tablet:
                case TargetIdiom.Phone:
                    c_numerator = 2.0f;
                    c_denominator = 3.0f;
                    break;
                default:
                    break;
            }
#endif
            return GHConstants.MapFontDefaultSize * (density * c_numerator) / c_denominator;
        }

        public void UpdateMainCanvas(int refreshRateStyle)
        {
            FrameTimeProfiler.StampUpdate();
            if (GHFrameTimeline.IsEnabled)
            {
                GHGame timelineGame = GHApp.CurrentGHGame;
                if (timelineGame != null)
                    GHFrameTimeline.StampUpdate(timelineGame.MainCounterValue, timelineGame.GeneralAnimationCounter);
            }
            bool resizing = IsResizing;
            if (resizing)
            {
                GHApp.MaybeWriteScreenLog("UpdateMainCanvas: Resizing");
                GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.Resizing);
            }
            else if (!RefreshScreen)
            {
                GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.RefreshOff);
            }
            if (RefreshScreen && !resizing)
            {
                if (!MainCanvasView.ThreadSafeIsVisible)
                {
                    GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.NotVisible);
                }
                else
                {
                    if (ForceAllMessages)
                    {
                        float timePassed = 0;
                        if (!_mapUpdateStopWatch.IsRunning)
                        {
                            timePassed = 1.0f / UIUtils.GetMainCanvasAnimationFrequency(refreshRateStyle);
                            _mapUpdateStopWatch.Restart();
                        }
                        else
                        {
                            _mapUpdateStopWatch.Stop();
                            timePassed = (float)_mapUpdateStopWatch.ElapsedMilliseconds / 1000f;
                            _mapUpdateStopWatch.Restart();
                        }

                        //float canvasheight = MainCanvasView.ThreadSafeCanvasSize.Height;
                        float canvasheight;
                        lock (_savedCanvasLock)
                        {
                            canvasheight = _savedCanvasHeight;
                        }
                        if (canvasheight <= 0)
                        {
                            GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.NoCanvasSize);
                            return;
                        }

                        lock (_messageScrollLock)
                        {
                            if (_messageScrollSpeedOn)
                            {
                                float speed = _messageScrollSpeed; /* pixels per second */
                                float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                int sgn = Math.Sign(_messageScrollSpeed);
                                float delta = speed * timePassed; /* pixels */
                                _messageScrollOffset += delta;
                                if (_messageScrollOffset < topScrollLimit && _messageScrollOffset - delta > topScrollLimit)
                                {
                                    _messageScrollOffset = topScrollLimit;
                                    _messageScrollSpeed = 0;
                                    _messageScrollSpeedOn = false;
                                }
                                else if (_messageScrollOffset > 0 && _messageScrollOffset - delta < 0)
                                {
                                    _messageScrollOffset = 0;
                                    _messageScrollSpeed = 0;
                                    _messageScrollSpeedOn = false;
                                }
                                else if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                {
                                    float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration * GHConstants.ScrollConstantDecelerationOverEdgeMultiplier;
                                    float deceleration2 = Math.Abs(_messageScrollSpeed) * GHConstants.ScrollSpeedDeceleration * GHConstants.ScrollSpeedDecelerationOverEdgeMultiplier;
                                    float deceleration_per_second = deceleration1 + deceleration2;
                                    float distance_from_edge = _messageScrollOffset > topScrollLimit ? _messageScrollOffset - topScrollLimit : _messageScrollOffset - 0;
                                    float deceleration3 = (distance_from_edge + (float)Math.Sign(distance_from_edge) * GHConstants.ScrollDistanceEdgeConstant * canvasheight) * GHConstants.ScrollOverEdgeDeceleration;
                                    float distance_anchor_distance = canvasheight * GHConstants.ScrollDistanceAnchorFactor;
                                    float close_anchor_distance = canvasheight * GHConstants.ScrollCloseAnchorFactor;
                                    float target_speed_at_distance = GHConstants.ScrollTargetSpeedAtDistanceAnchor;
                                    float target_speed_at_close = GHConstants.ScrollTargetSpeedAtCloseAnchor;
                                    float target_speed_at_edge = GHConstants.ScrollTargetSpeedAtEdge;
                                    float dist_factor = (Math.Abs(distance_from_edge) - close_anchor_distance) / (distance_anchor_distance - close_anchor_distance);
                                    float close_factor = Math.Abs(distance_from_edge) / close_anchor_distance;
                                    float target_speed = -1.0f * (float)Math.Sign(distance_from_edge)
                                        * (
                                        Math.Max(0f, dist_factor) * (target_speed_at_distance - target_speed_at_close)
                                        + Math.Min(1f, close_factor) * (target_speed_at_close - target_speed_at_edge)
                                        + target_speed_at_edge
                                        )
                                        * canvasheight;
                                    if (_messageScrollOffset > topScrollLimit ? _messageScrollSpeed <= 0 : _messageScrollSpeed >= 0)
                                    {
                                        float target_factor = Math.Abs(distance_from_edge) / distance_anchor_distance;
                                        _messageScrollSpeed += (-1.0f * deceleration3) * timePassed;
                                        if (target_factor < 1.0f)
                                        {
                                            _messageScrollSpeed = _messageScrollSpeed * target_factor + target_speed * (1.0f - target_factor);
                                        }
                                    }
                                    else
                                        _messageScrollSpeed += (-1.0f * (float)sgn * deceleration_per_second - deceleration3) * timePassed;
                                }
                                else
                                {
                                    //if (_messageScrollSpeedReleaseStamp != null)
                                    {
                                        long millisecs_elapsed = (DateTime.Now.Ticks - _messageScrollSpeedReleaseStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                        if (millisecs_elapsed > GHConstants.FreeScrollingTime)
                                        {
                                            float deceleration1 = canvasheight * GHConstants.ScrollConstantDeceleration;
                                            float deceleration2 = Math.Abs(_messageScrollSpeed) * GHConstants.ScrollSpeedDeceleration;
                                            float deceleration_per_second = deceleration1 + deceleration2;
                                            _messageScrollSpeed += -1.0f * (float)sgn * (deceleration_per_second * timePassed);
                                            if (sgn == 0 || (sgn > 0 && _messageScrollSpeed < 0) || (sgn < 0 && _messageScrollSpeed > 0))
                                                _messageScrollSpeed = 0;
                                        }
                                    }
                                }
                                InterlockedMessageScrollOffset = _messageScrollOffset;
                            }
                        }
                    }
                    /* Callers run on the UI thread: the platform render loop and the animation counter */
                    GHFrameTimeline.StampInvalidate(GHInvalidateOutcome.Invalidated);
                    MainCanvasView.InvalidateSurface();
                }
            }
        }

        private void StartMainCanvasAnimation(bool settingToggled = false)
        {
            if (!settingToggled && GHApp.UsePlatformRenderLoop)
                return;
            uint mainAnimationLength = GHConstants.MainCanvasAnimationTime / UIUtils.GetMainCanvasAnimationInterval(MapRefreshRate);
            Animation canvasAnimation = new Animation(v => MainCanvasView.GeneralAnimationCounter = (long)v, 1, mainAnimationLength);
            canvasAnimation.Commit(MainCanvasView, "GeneralAnimationCounter", length: GHConstants.MainCanvasAnimationTime,
                rate: UIUtils.GetMainCanvasAnimationInterval(MapRefreshRate), repeat: () => true /* MainGrid.IsVisible */);
            _mapUpdateStopWatch.Restart();
        }

        private void StopMainCanvasAnimation(bool settingToggled = false)
        {
            if (!settingToggled && GHApp.UsePlatformRenderLoop)
                return;
            if (MainCanvasView.AnimationIsRunning("GeneralAnimationCounter"))
                MainCanvasView.AbortAnimation("GeneralAnimationCounter");
            if (_mapUpdateStopWatch.IsRunning)
                _mapUpdateStopWatch.Stop();
        }

        public void DisplayFloatingText(DisplayFloatingTextData data)
        {
            lock (_floatingTextLock)
            {
                bool foundanother = false;
                long highestcounter = 0;
                SKPoint speedvector = new SKPoint(0, -1);
                foreach (GHFloatingText fl in _floatingTexts)
                {
                    if (fl.X == data.x && fl.Y == data.y)
                    {
                        foundanother = true;
                        if (fl.CreatedAt > highestcounter)
                        {
                            highestcounter = fl.CreatedAt;
                            speedvector = fl.GetVelocity(highestcounter);
                        }
                    }
                }

                long counter = 0;
                //lock (AnimationTimerLock)
                //{
                //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
                //}
                //lock (_mainCounterLock)
                {
                    counter = GHApp.CurrentGHGame?.MainCounterValue ?? 0; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
                }

                if (foundanother)
                {
                    float YSpeed = Math.Abs(speedvector.Y);
                    float secs = 0.5f / YSpeed;
                    long ticks = (long)(secs * UIUtils.GetMainCanvasAnimationFrequency(MapRefreshRate));
                    if (counter - highestcounter >= -ticks * 10 && counter - highestcounter < ticks)
                    {
                        counter += ticks - (counter - highestcounter);
                    }
                }

                _floatingTexts.Add(new GHFloatingText(data, counter, this));
            }
        }

        public void DisplayScreenText(DisplayScreenTextData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long countervalue;
            //lock (AnimationTimerLock)
            //{
            //    countervalue = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                countervalue = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }
            lock (_screenTextLock)
            {
                _screenText = new GHScreenText(data, countervalue, this);
            }

            curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.DisplayScreenText));
        }

        public void DisplayConditionText(DisplayConditionTextData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_conditionTextLock)
            {
                long highestcounter = 0;
                foreach (GHConditionText fl in _conditionTexts)
                {
                    long finishcount = fl.GetFinishCounterValue();
                    if (finishcount > highestcounter)
                    {
                        highestcounter = finishcount;
                    }
                }

                if (highestcounter > 0 && highestcounter > counter)
                {
                    counter = highestcounter;
                }

                _conditionTexts.Add(new GHConditionText(data, counter, this));
            }
        }

        public void DisplayScreenFilter(DisplayScreenFilterData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_screenFilterLock)
            {
                long highestcounter = 0;
                foreach (GHScreenFilter fl in _screenFilters)
                {
                    long finishcount = fl.GetFinishCounterValue();
                    if (finishcount > highestcounter)
                    {
                        highestcounter = finishcount;
                    }
                }

                if (highestcounter > 0 && highestcounter > counter)
                {
                    counter = highestcounter;
                }

                _screenFilters.Add(new GHScreenFilter(data, counter, this));
            }
        }

        public void DisplayGUIEffect(DisplayGUIEffectData data)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame == null)
                return;

            long counter = 0;
            //lock (AnimationTimerLock)
            //{
            //    counter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
            //}
            //lock (_mainCounterLock)
            {
                counter = curGame.MainCounterValue; // Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            }

            lock (_guiEffectLock)
            {
                foreach (GHGUIEffect eff in _guiEffects)
                {
                    if (eff.X == data.x && eff.Y == data.y)
                    {
                        _guiEffects.Remove(eff);
                        break;
                    }
                }

                _guiEffects.Add(new GHGUIEffect(data, counter, this));
            }
        }


        private readonly SKMaskFilter _blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3.4f);
        private readonly SKMaskFilter _lookBlur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 20.0f);

        public struct layer_draw_order_definition
        {
            public int layer;
            public int enlargement_position;
            public bool darken;
        }

        private readonly object _drawOrderLock = new object();
        private List<layer_draw_order_definition> _draw_order = new List<layer_draw_order_definition>();

        private void SetLayerDrawOrder()
        {
            lock (_drawOrderLock)
            {
                _draw_order.Clear();

                layer_draw_order_definition dodfloor = new layer_draw_order_definition();
                dodfloor.layer = (int)layer_types.LAYER_FLOOR;
                dodfloor.enlargement_position = -1;
                _draw_order.Add(dodfloor);

                layer_draw_order_definition dodcarpet = new layer_draw_order_definition();
                dodcarpet.layer = (int)layer_types.LAYER_CARPET;
                dodcarpet.enlargement_position = -1;
                _draw_order.Add(dodcarpet);

                for (int partition = 0; partition <= 1; partition++)
                {
                    int[] partition_start = { (int)layer_types.LAYER_CARPET + 1, (int)layer_types.LAYER_GENERAL_UI, (int)layer_types.MAX_LAYERS };
                    for (int enl_round = 0; enl_round <= 1; enl_round++)
                    {
                        for (int i = partition_start[partition]; i < partition_start[partition + 1]; i++)
                        {
                            for (int j = 0; j < 3; j++)
                            {
                                int[] pos0 = { 3, -1, 4 };
                                int[] pos1 = { 0, 1, 2 };
                                layer_draw_order_definition dod = new layer_draw_order_definition();
                                dod.layer = i;
                                dod.enlargement_position = enl_round == 0 ? pos0[j] : pos1[j];
                                if (i == partition_start[partition + 1] - 1 && dod.enlargement_position == -1)
                                    dod.darken = true;
                                _draw_order.Add(dod);
                            }
                        }
                    }
                }
                layer_draw_order_definition dodmax = new layer_draw_order_definition();
                dodmax.layer = (int)layer_types.MAX_LAYERS;
                dodmax.enlargement_position = -1;
                _draw_order.Add(dodmax);

                layer_draw_order_definition dodmax1 = new layer_draw_order_definition();
                dodmax1.layer = (int)layer_types.MAX_LAYERS + 1;
                dodmax1.enlargement_position = -1;
                _draw_order.Add(dodmax1);
            }
        }

        private SKBitmap _paintBitmap = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);
        private bool _mainCanvasThreadChecked = false;
        /* Touched only on the main canvas's paint thread */
        private long _lastGpuCacheUsageSampleTimestamp = 0L;

        /* Content counters the current map paint drew; written and read on the paint thread */
        private long _paintedMainCounterValue = 0;
        private long _paintedGeneralCounterValue = 0;

        private void canvasView_PaintSurface(object sender, SKPaintSurfaceEventArgs e)
        {
            bool isCanvasOnMainThread = MainThread.IsMainThread;
            if (!_mainCanvasThreadChecked && !isCanvasOnMainThread)
            {
                _mainCanvasThreadChecked = true;
                GHApp.MaybeWriteGHLog("canvasView_PaintSurface not on main thread!");
            }

            /* The early returns record their outcome without taking over the frame of a paint
               that may still be in progress */
            if (MenuGrid.ThreadSafeIsVisible || TextGrid.ThreadSafeIsVisible || MoreCommandsGrid.ThreadSafeIsVisible || !IsGameOn)
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.OverlayVisible);
                return;
            }

            if (Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) != 0) /* Resources have been disposed */
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.CleanedUp);
                return;
            }

            if (IsMainCanvasDrawingAndSetTrue) /* In the case of some sort of reentrancy or new draw before previous is finished */
            {
                GHFrameTimeline.SkipPaint(isCanvasOnMainThread, GHPaintOutcome.Reentrant);
                return;
            }

            long paintFrameId = 0;

            SKCanvas canvas = e.Surface.Canvas;
            /* Save count of the state the canvas is handed over in */
            int paintSaveCount = canvas.SaveCount;
            _paintedMainCounterValue = 0;
            _paintedGeneralCounterValue = 0;

            try
            {
                paintFrameId = GHFrameTimeline.BeginPaint(isCanvasOnMainThread);
                GHPresentFeedback.PaintBegin(paintFrameId);

                FrameTimeProfiler.StampPaintStart();

                PaintMainGamePage(sender, e, isCanvasOnMainThread);

                long gpuSampleNow = Stopwatch.GetTimestamp();
                if (gpuSampleNow - _lastGpuCacheUsageSampleTimestamp >= GHConstants.GpuCacheUsageSampleIntervalSeconds * Stopwatch.Frequency)
                {
                    _lastGpuCacheUsageSampleTimestamp = gpuSampleNow;
                    GHApp.CurrentGPUCacheUsage = MainCanvasView.ResourceCacheUsage;
                }

                if (Interlocked.Increment(ref _mainFPSCounterValue) == long.MaxValue)
                    Interlocked.Exchange(ref _mainFPSCounterValue, 0L);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                GHFrameTimeline.SetPaintOutcome(paintFrameId, GHPaintOutcome.Failed);
            }
            finally
            {
                /* The canvas is reused between frames, so a save left on the stack would carry
                   its clip and matrix over into the next one */
                if (canvas.SaveCount > paintSaveCount)
                {
                    Debug.WriteLine("canvasView_PaintSurface: unbalanced canvas save stack");
                    canvas.RestoreToCount(paintSaveCount);
                }

                GHFrameTimeline.StampDrawEnd(paintFrameId);
                GHPresentFeedback.FlushBegin(paintFrameId);

                /* Finally, flush */
                canvas.Flush();

                FrameTimeProfiler.StampPaintEnd();
                if (paintFrameId != 0)
                {
                    GHGame paintedGame = GHApp.CurrentGHGame;
                    GHFrameTimeline.EndPaint(paintFrameId, _paintedMainCounterValue, _paintedGeneralCounterValue,
                        paintedGame != null ? paintedGame.MapDataGeneration : 0);
                    GHPresentFeedback.PaintEnd(paintFrameId);
                }

                IsMainCanvasDrawing = false;
            }
        }

        public CanvasTypes GetActiveCanvas()
        {
            CanvasTypes canvasType;
            if (TextGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.TextCanvas;
            else if (MenuGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.MenuCanvas;
            else if (MoreCommandsGrid.ThreadSafeIsVisible)
                canvasType = CanvasTypes.CommandCanvas;
            else
                canvasType = CanvasTypes.MainCanvas;

            return canvasType;
        }

        public void RenderCanvas()
        {
            RenderCanvasByCanvasType(GetActiveCanvas());
        }

        public void RenderCanvasByCanvasType(CanvasTypes canvasType)
        {
            int refreshRateStyle = MapRefreshRate;
            switch (canvasType)
            {
                case CanvasTypes.MainCanvas:
                    {
                        IncrementCounters(refreshRateStyle, true);
                        UpdateMainCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.CommandCanvas:
                    {
                        UpdateCommandCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.MenuCanvas:
                    {
                        IncrementCounters(refreshRateStyle, false);
                        UpdateMenuCanvas(refreshRateStyle);
                        break;
                    }
                case CanvasTypes.TextCanvas:
                    {
                        IncrementCounters(refreshRateStyle, false);
                        UpdateTextCanvas(refreshRateStyle);
                        break;
                    }
                default:
                    break;
            }
        }

#if GNH_MAUI && GNH_AVALONIA
        /* Shows the active canvas's last frame again on a tick that skips rendering; true when a
           frame was asked for. The conditions are those of the matching Update*Canvas method. */
        public bool PresentCanvasByCanvasType(CanvasTypes canvasType)
        {
            switch (canvasType)
            {
                case CanvasTypes.MainCanvas:
                    /* PresentSurface checks the canvas's own visibility */
                    if (RefreshScreen && !IsResizing)
                        return MainCanvasView.PresentSurface();
                    break;
                case CanvasTypes.CommandCanvas:
                    if (MoreCommandsGrid.ThreadSafeIsVisible && !IsResizing)
                        return CommandCanvas.PresentSurface();
                    break;
                case CanvasTypes.MenuCanvas:
                    if (MenuRefresh && !IsResizing && MenuGrid.ThreadSafeIsVisible)
                        return MenuCanvas.PresentSurface();
                    break;
                case CanvasTypes.TextCanvas:
                    if (TextGrid.ThreadSafeIsVisible && !IsResizing)
                        return TextCanvas.PresentSurface();
                    break;
                default:
                    break;
            }
            return false;
        }
#endif

        //public float GetTextScale()
        //{
        //    return UIUtils.CalculateTextScale();
        //}
        //public float GetTextScale()
        //{
        //    //return (float)((StandardReferenceButton.Width <= 0 ? StandardReferenceButton.WidthRequest : StandardReferenceButton.Width) / 50.0f) * GetInverseCanvasScale();
        //    return GetTextScaleEx(MainCanvasView.Width, MainCanvasView.Height, DesktopButtons, UseSimpleCmdLayout);
        //}

        //public float GetTextScaleEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout)
        //{
        //    return GetTextScaleEx(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, GHApp.DisplayDensity, GHApp.CustomScreenScale);
        //}

        //public float GetTextScaleEx(double canvasViewWidth, double canvasViewHeight, bool usingDesktopButtons, bool usingSimpleCmdLayout, float inverseCanvasScale, float customScale)
        //{
        //    return ((float)UIUtils.CalculateButtonSideWidth(canvasViewWidth, canvasViewHeight, usingDesktopButtons, usingSimpleCmdLayout, inverseCanvasScale, customScale, 0, 0, false) / 50.0f) * inverseCanvasScale;
        //}

        //public float GetTextScaleEx2(float inverseCanvasScale, float customScale)
        //{
        //    return UIUtils.CalculateTextScale(customScale, inverseCanvasScale);
        //}

#if MAP_PROFILING
        private static Stopwatch _profilingStopwatchBmp = new Stopwatch();
        private static Stopwatch _profilingStopwatchText = new Stopwatch();
        private static Stopwatch _profilingStopwatchRect = new Stopwatch();
#endif

        private enum GHProfilingStyle
        {
            Bitmap,
            Text,
            Rect
        }

        [Conditional("MAP_PROFILING")]
        private void StartProfiling(GHProfilingStyle style)
        {
#if MAP_PROFILING
            lock(GHApp.ProfilingStopwatchLock)
            {
                switch (style)
                {
                    case GHProfilingStyle.Bitmap:
                        _profilingStopwatchBmp.Start();
                        break;
                    case GHProfilingStyle.Text:
                        _profilingStopwatchText.Start();
                        break;
                    case GHProfilingStyle.Rect:
                        _profilingStopwatchRect.Start();
                        break;
                }
            }
#endif
        }

        [Conditional("MAP_PROFILING")]
        private void StopProfiling(GHProfilingStyle style)
        {
#if MAP_PROFILING
            lock (GHApp.ProfilingStopwatchLock)
            {
                switch(style)
                {
                    case GHProfilingStyle.Bitmap:
                        _profilingStopwatchBmp.Stop();
                        break;
                    case GHProfilingStyle.Text:
                        _profilingStopwatchText.Stop();
                        break;
                    case GHProfilingStyle.Rect:
                        _profilingStopwatchRect.Stop();
                        break;
                }
            }
#endif
        }

        private void PaintMapUIElements(SKCanvas canvas, GHSkiaFontPaint textPaint, SKPaint paint, SKPathEffect pathEffect, ref MapData currentCell, ref LayerInfo currentLayerInfo, int mapx, int mapy, float width, float height, float offsetX, float offsetY, float usedOffsetX, float usedOffsetY, float base_move_offset_x, float base_move_offset_y, float targetscale, long generalcountervalue, float usedFontSize, float mapFontAscent, int monster_height, bool loc_is_you, bool canspotself, bool usingGL, bool fixRects, bool fixFiltering, bool mapGrid, int gridOpacity, bool hitPointBars, bool playerMark, bool monsterTargeting, bool targetingAreaShown)
        {
            float scaled_y_height_change = 0;
            //float mapFontAscent = UsedMapFontAscent;
            float tx = 0, ty = 0;
            if (monster_height > 0)
                scaled_y_height_change = (float)-monster_height * height / (float)GHConstants.TileHeight;

            /* Grid */
            if (mapGrid)
            {
                tx = (offsetX + usedOffsetX + width * (float)mapx);
                ty = (offsetY + usedOffsetY + mapFontAscent + height * (float)mapy);

                textPaint.Style = SKPaintStyle.Stroke;
                textPaint.StrokeWidth = 2.0f;
                textPaint.Color = _gridColorArray[gridOpacity];
                textPaint.PathEffect = pathEffect;
                SKPoint p0 = new SKPoint(tx, ty);
                SKPoint p1 = new SKPoint(tx, ty + height);
                canvas.DrawLine(p0, p1, textPaint.Paint);
                SKPoint p2 = new SKPoint(tx + width, ty + height);
                canvas.DrawLine(p1, p2, textPaint.Paint);
                textPaint.PathEffect = null;
                textPaint.Style = SKPaintStyle.Fill;
            }

            /* Chain */
            if(loc_is_you && _uBall != null && _uChain != null)
            {
                tx = (offsetX + usedOffsetX + base_move_offset_x + width * (float)mapx);
                ty = (offsetY + usedOffsetY + base_move_offset_y + mapFontAscent + height * (float)mapy); /* No scaled_y_height_change */
                DrawChain(canvas, paint, ref currentLayerInfo, 0, true, width, height, ty, tx, 1.0f, targetscale, usingGL, false, fixRects, fixFiltering);
            }

            /* Cursor */
            bool cannotseeself = (loc_is_you && !canspotself);
            if ((!loc_is_you || (loc_is_you && (cannotseeself || _show_cursor_on_u)))
                && (mapx == _localMapCursorX && mapy == _localMapCursorY)
                )
            {
                game_cursor_types ctype = CursorType;
                int cidx = (cannotseeself && ctype == game_cursor_types.CURSOR_STYLE_GENERIC_CURSOR ?
                    (int)game_cursor_types.CURSOR_STYLE_INVISIBLE :
                    (int)ctype);
                int cglyph = cidx + GHApp.CursorOff;
                int ctile = GHApp.Glyph2Tile[cglyph];
                int animation = GHApp.Tile2Animation[ctile];
                int autodraw = GHApp.Tile2Autodraw[ctile];
                int anim_frame_idx = 0, main_tile_idx = 0;
                sbyte mapAnimated = 0;
                int tile_animation_idx = _gnollHackService.GetTileAnimationIndexFromGlyph(cglyph);
                ctile = _gnollHackService.GetAnimatedTile(ctile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_ALWAYS, generalcountervalue, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
                int sheet_idx = GHApp.TileSheetIdx(ctile);
                //int tile_x = GHApp.TileSheetX(ctile, sheet_idx);
                //int tile_y = GHApp.TileSheetY(ctile, sheet_idx);
                int tile_x, tile_y;
                GHApp.TileSheetXY(ctile, out tile_x, out tile_y);

                tx = (offsetX + usedOffsetX + (loc_is_you ? base_move_offset_x : 0) + width * (float)mapx);
                ty = (offsetY + usedOffsetY + (loc_is_you ? base_move_offset_y : 0) + scaled_y_height_change + mapFontAscent + height * (float)mapy);
                SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                SKRect sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                StartProfiling(GHProfilingStyle.Bitmap);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );
                StopProfiling(GHProfilingStyle.Bitmap);
            }

            /* General tx, ty for all others, except cursors */
            tx = (offsetX + usedOffsetX + base_move_offset_x + width * (float)mapx);
            ty = (offsetY + usedOffsetY + base_move_offset_y + scaled_y_height_change + mapFontAscent + height * (float)mapy);

            if (hitPointBars)
            {
                /* Draw hit point bars */
                if (((currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_YOU | LayerMonsterFlags.LMFLAGS_CANSPOTMON)) != 0 || (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
                && (currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_WORM_TAIL)) == 0
                && currentLayerInfo.monster_maxhp > 0)
                {
                    int hp = currentLayerInfo.monster_hp;
                    int hpmax = currentLayerInfo.monster_maxhp;
                    float fraction = (hpmax == 0 ? 0 : Math.Max(0, Math.Min(1, (float)hp / (float)hpmax)));
                    float r_mult = fraction <= 0.25f ? fraction * 2.0f + 0.5f : fraction <= 0.5f ? 1.0f : (1.0f - fraction) * 2.0f;
                    float g_mult = fraction <= 0.25f ? 0 : fraction <= 0.5f ? (fraction - 0.25f) * 4.0f : 1.0f;
                    SKColor clr = new SKColor((byte)(255.0f * r_mult), (byte)(255.0f * g_mult), 0);
                    SKRect smaller_rect = new SKRect();
                    SKRect even_smaller_rect = new SKRect();
                    smaller_rect.Bottom = ty + height;
                    smaller_rect.Top = ty + height - Math.Max(1f, (height) / 12);
                    smaller_rect.Left = tx;
                    smaller_rect.Right = tx + width;
                    even_smaller_rect.Bottom = smaller_rect.Bottom - 1 * targetscale;
                    even_smaller_rect.Top = smaller_rect.Top + 1 * targetscale;
                    even_smaller_rect.Left = smaller_rect.Left + 1 * targetscale;
                    even_smaller_rect.Right = even_smaller_rect.Left + (fraction * (smaller_rect.Right - 1 * targetscale - even_smaller_rect.Left));

                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = SKColors.Black;
                    canvas.DrawRect(smaller_rect, paint);
                    paint.Color = clr;
                    canvas.DrawRect(even_smaller_rect, paint);
                }
            }

            /* Chain lock mark */
            if (loc_is_you && _uBall != null && _uChain != null)
            {
                int mglyph = (int)game_ui_tile_types.ITEM_AUTODRAW_GRAPHICS + GHApp.UITileOff;
                int mtile = GHApp.Glyph2Tile[mglyph];
                int m_sheet_idx = GHApp.TileSheetIdx(mtile);
                int source_x = GHApp.TileSheetX(mtile, m_sheet_idx) + 0;
                int source_y = GHApp.TileSheetY(mtile, m_sheet_idx) + 64;
                int source_width = 32;
                int source_height = 32;
                float target_x = tx + 2.0f * targetscale;
                float target_y = ty + height - (float)(source_height + 2) * targetscale;
                float target_width = (float)source_width * targetscale;
                float target_height = (float)source_height * targetscale;
                SKRect sourcerect = new SKRect(source_x, source_y, source_x + source_width, source_y + source_height);
                SKRect targetrect = new SKRect(target_x, target_y, target_x + target_width, target_y + target_height);
                StartProfiling(GHProfilingStyle.Bitmap);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[m_sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );
                StopProfiling(GHProfilingStyle.Bitmap);
            }

            bool draw_character = false;
            /* Player mark */
            if (playerMark && loc_is_you)
            {
                int cglyph = (int)game_ui_tile_types.U_TILE_MARK + GHApp.UITileOff;
                int ctile = GHApp.Glyph2Tile[cglyph];
                int animation = GHApp.Tile2Animation[ctile];
                int autodraw = GHApp.Tile2Autodraw[ctile];
                int anim_frame_idx = 0, main_tile_idx = 0;
                sbyte mapAnimated = 0;
                int tile_animation_idx = _gnollHackService.GetTileAnimationIndexFromGlyph(cglyph);
                ctile = _gnollHackService.GetAnimatedTile(ctile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_ALWAYS, generalcountervalue, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
                int sheet_idx = GHApp.TileSheetIdx(ctile);
                //int tile_x = GHApp.TileSheetX(ctile, sheet_idx);
                //int tile_y = GHApp.TileSheetY(ctile, sheet_idx);
                int tile_x, tile_y;
                GHApp.TileSheetXY(ctile, out tile_x, out tile_y);

                SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                SKRect sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );

                if (currentCell.CodePoint != 0)
                {
                    draw_character = true;
                }
            }

            /* Monster targeting mark */
            if (monsterTargeting && !loc_is_you && (currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_CANSPOTMON)) != 0)
            {
                int cglyph = (int)game_ui_tile_types.MAIN_TILE_MARK + GHApp.UITileOff;
                int ctile = GHApp.Glyph2Tile[cglyph];
                int animation = GHApp.Tile2Animation[ctile];
                int autodraw = GHApp.Tile2Autodraw[ctile];
                int anim_frame_idx = 0, main_tile_idx = 0;
                sbyte mapAnimated = 0;
                int tile_animation_idx = _gnollHackService.GetTileAnimationIndexFromGlyph(cglyph);
                ctile = _gnollHackService.GetAnimatedTile(ctile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_ALWAYS, generalcountervalue, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
                int sheet_idx = GHApp.TileSheetIdx(ctile);
                //int tile_x = GHApp.TileSheetX(ctile, sheet_idx);
                //int tile_y = GHApp.TileSheetY(ctile, sheet_idx);
                int tile_x, tile_y;
                GHApp.TileSheetXY(ctile, out tile_x, out tile_y);

                SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                SKRect sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );

                if (currentCell.CodePoint != 0)
                {
                    draw_character = true;
                }
            }

            if (draw_character)
            {
                textPaint.TextSize = usedFontSize / 4;
                textPaint.Typeface = GHApp.DejaVuSansMonoTypeface;
                textPaint.Color = currentCell.Color;
                //textPaint.TextAlign = SKTextAlign.Center;
                float textheight = textPaint.FontSpacing; // FontMetrics.Descent - textPaint.FontMetrics.Ascent;
                float texttx = tx + width / 2;
                float textty = ty + height / 2 - textheight / 2 - textPaint.FontMetrics.Ascent - 1f / 96f * height;
                //canvas.DrawText(currentCell.Symbol, texttx, textty, textPaint);
                textPaint.DrawTextOnCanvas(canvas, MapData.CodePointToSymbol(currentCell.CodePoint), texttx, textty, SKTextAlign.Center);
                //textPaint.TextAlign = SKTextAlign.Left;
            }

            /* Friendly-fire warning: the hero, a pet or a peaceful inside a harmful targeting area */
            if (targetingAreaShown
                && (currentLayerInfo.layer_flags & (ulong)(LayerFlags.LFLAGS_V_TARGET_AREA | LayerFlags.LFLAGS_V_TARGET_AREA_CHARM)) == (ulong)LayerFlags.LFLAGS_V_TARGET_AREA
                && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_TAIL) == 0
                && (loc_is_you
                    || ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_CANSPOTMON) != 0
                        && (currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_PET | LayerMonsterFlags.LMFLAGS_PEACEFUL)) != 0)))
            {
                DrawTargetingWarningBadge(canvas, textPaint, tx, ty, width, height);
            }

            if (((currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_YOU | LayerMonsterFlags.LMFLAGS_CANSPOTMON)) != 0 || (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
                && (currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_WORM_TAIL)) == 0)
            {
                /* Draw condition and status marks */
                float x_scaling_factor = width / (float)(GHConstants.TileWidth);
                float y_scaling_factor = height / (float)(GHConstants.TileHeight);
                int max_fitted_rows = (GHConstants.TileHeight - 4) / (GHConstants.StatusMarkHeight + 2);
                int status_count = 0;

                ulong status_bits = currentLayerInfo.status_bits;
                if (status_bits != 0)
                {
                    foreach (int status_mark in _statusmarkorder)
                    {
                        if (status_count >= max_fitted_rows)
                            break;

                        ulong statusbit = 1UL << status_mark;
                        if ((status_bits & statusbit) != 0)
                        {
                            int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                            int mglyph = (int)game_ui_tile_types.STATUS_MARKS + status_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                            int mtile = GHApp.Glyph2Tile[mglyph];
                            int sheet_idx = GHApp.TileSheetIdx(mtile);
                            //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                            //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                            int tile_x, tile_y;
                            GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                            int within_tile_x = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                            int within_tile_y = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                            int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                            int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                            SKRect source_rt = new SKRect();
                            source_rt.Left = c_x;
                            source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                            source_rt.Top = c_y;
                            source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                            /* Define draw location in target */
                            int unscaled_left = GHConstants.TileWidth - 2 - GHConstants.StatusMarkWidth;
                            int unscaled_right = unscaled_left + GHConstants.StatusMarkWidth;
                            int unscaled_top = 2 + (2 + GHConstants.StatusMarkWidth) * status_count;
                            int unscaled_bottom = unscaled_top + GHConstants.StatusMarkHeight;

                            SKRect target_rt = new SKRect();
                            target_rt.Left = tx + (int)(x_scaling_factor * (double)unscaled_left);
                            target_rt.Right = tx + (int)(x_scaling_factor * (double)unscaled_right);
                            target_rt.Top = ty + (int)(y_scaling_factor * (double)unscaled_top);
                            target_rt.Bottom = ty + (int)(y_scaling_factor * (double)unscaled_bottom);
                            StartProfiling(GHProfilingStyle.Bitmap);
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                            , SKSamplingOptions.Default
#endif
                            );
                            StopProfiling(GHProfilingStyle.Bitmap);
                            status_count++;
                        }
                    }
                }

                ulong condition_bits = currentLayerInfo.condition_bits;
                if (condition_bits != 0)
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    for (int condition_mark = 0; condition_mark < (int)bl_conditions.NUM_BL_CONDITIONS; condition_mark++)
                    {
                        if (status_count >= max_fitted_rows)
                            break;

                        ulong conditionbit = 1UL << condition_mark;
                        if ((condition_bits & conditionbit) != 0)
                        {
                            int mglyph = (int)game_ui_tile_types.CONDITION_MARKS + condition_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                            int mtile = GHApp.Glyph2Tile[mglyph];
                            int sheet_idx = GHApp.TileSheetIdx(mtile);
                            //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                            //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                            int tile_x, tile_y;
                            GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                            int within_tile_x = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                            int within_tile_y = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                            int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                            int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                            SKRect source_rt = new SKRect();
                            source_rt.Left = c_x;
                            source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                            source_rt.Top = c_y;
                            source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                            /* Define draw location in target */
                            int unscaled_left = GHConstants.TileWidth - 2 - GHConstants.StatusMarkWidth;
                            int unscaled_right = unscaled_left + GHConstants.StatusMarkWidth;
                            int unscaled_top = 2 + (2 + GHConstants.StatusMarkWidth) * status_count;
                            int unscaled_bottom = unscaled_top + GHConstants.StatusMarkHeight;

                            SKRect target_rt = new SKRect();
                            target_rt.Left = tx + (int)(x_scaling_factor * (double)unscaled_left);
                            target_rt.Right = tx + (int)(x_scaling_factor * (double)unscaled_right);
                            target_rt.Top = ty + (int)(y_scaling_factor * (double)unscaled_top);
                            target_rt.Bottom = ty + (int)(y_scaling_factor * (double)unscaled_bottom);
                            StartProfiling(GHProfilingStyle.Bitmap);
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                            , SKSamplingOptions.Default
#endif
                            );
                            StopProfiling(GHProfilingStyle.Bitmap);
                            status_count++;
                        }
                    }
                }

                for (int buff_ulong = 0; buff_ulong < GHConstants.NUM_BUFF_BIT_ULONGS; buff_ulong++)
                {
                    if (status_count >= max_fitted_rows)
                        break;

                    ulong buff_bits;
                    unsafe
                    {
                        buff_bits = currentLayerInfo.buff_bits[buff_ulong];
                    }
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    if (buff_bits != 0)
                    {
                        for (int buff_idx = 0; buff_idx < 32; buff_idx++)
                        {
                            if (status_count >= max_fitted_rows)
                                break;

                            ulong buffbit = 1UL << buff_idx;
                            if ((buff_bits & buffbit) != 0)
                            {
                                int propidx = buff_ulong * 32 + buff_idx;
                                if (propidx > GHConstants.LAST_PROP)
                                    break;
                                int mglyph = (propidx - 1) / GHConstants.BUFFS_PER_TILE + GHApp.BuffTileOff;
                                int mtile = GHApp.Glyph2Tile[mglyph];
                                int sheet_idx = GHApp.TileSheetIdx(mtile);
                                //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                                //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                                int tile_x, tile_y;
                                GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                                int buff_mark = (propidx - 1) % GHConstants.BUFFS_PER_TILE;
                                int within_tile_x = buff_mark % tiles_per_row;
                                int within_tile_y = buff_mark / tiles_per_row;
                                int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                                int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                                SKRect source_rt = new SKRect();
                                source_rt.Left = c_x;
                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                source_rt.Top = c_y;
                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                /* Define draw location in target */
                                int unscaled_left = GHConstants.TileWidth - 2 - GHConstants.StatusMarkWidth;
                                int unscaled_right = unscaled_left + GHConstants.StatusMarkWidth;
                                int unscaled_top = 2 + (2 + GHConstants.StatusMarkWidth) * status_count;
                                int unscaled_bottom = unscaled_top + GHConstants.StatusMarkHeight;

                                SKRect target_rt = new SKRect();
                                target_rt.Left = tx + (int)(x_scaling_factor * (double)unscaled_left);
                                target_rt.Right = tx + (int)(x_scaling_factor * (double)unscaled_right);
                                target_rt.Top = ty + (int)(y_scaling_factor * (double)unscaled_top);
                                target_rt.Bottom = ty + (int)(y_scaling_factor * (double)unscaled_bottom);

                                StartProfiling(GHProfilingStyle.Bitmap);
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                );
                                StopProfiling(GHProfilingStyle.Bitmap);
                                status_count++;
                            }
                        }
                    }
                }
            }

            /* Draw death and hit markers */
            if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) != 0)
            {
                int mglyph = (int)general_tile_types.GENERAL_TILE_DEATH + GHApp.GeneralTileOff;
                int mtile = GHApp.Glyph2Tile[mglyph];
                int sheet_idx = GHApp.TileSheetIdx(mtile);
                //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                int tile_x, tile_y;
                GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                SKRect sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );
            }
            else if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_BEING_HIT) != 0)
            {
                short hit_text_num = currentLayerInfo.hit_tile;
                int mglyph = Math.Max(0, Math.Min((int)hit_tile_types.MAX_HIT_TILES - 1, (int)hit_text_num)) + GHApp.HitTileOff;
                int mtile = GHApp.Glyph2Tile[mglyph];
                int sheet_idx = GHApp.TileSheetIdx(mtile);
                //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                int tile_x, tile_y;
                GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
                SKRect sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                );
            }

            /* Aim and Confirm's square, on the grid's rectangle */
            if (mapx == _localGamepadAimX && mapy == _localGamepadAimY)
            {
                float aimTx = offsetX + usedOffsetX + width * (float)mapx;
                float aimTy = offsetY + usedOffsetY + mapFontAscent + height * (float)mapy;
                ulong monsterFlags = currentLayerInfo.monster_flags;
                bool hostile = (monsterFlags & (ulong)LayerMonsterFlags.LMFLAGS_CANSPOTMON) != 0
                    && (monsterFlags & (ulong)(LayerMonsterFlags.LMFLAGS_PET | LayerMonsterFlags.LMFLAGS_PEACEFUL)) == 0;
                DrawGamepadAimOutline(canvas, textPaint, new SKRect(aimTx, aimTy, aimTx + width, aimTy + height), hostile);
            }
        }

        private static readonly SKColor GamepadAimStrokeColor = new SKColor(255, 255, 255, 230);
        private static readonly SKColor GamepadAimFillColor = new SKColor(255, 255, 255, 48);
        private static readonly SKColor GamepadAimHostileStrokeColor = new SKColor(255, 80, 64, 235);
        private static readonly SKColor GamepadAimHostileFillColor = new SKColor(255, 80, 64, 48);

        /* The Aim and Confirm outline on one square, red over a hostile monster in view */
        private void DrawGamepadAimOutline(SKCanvas canvas, GHSkiaFontPaint textPaint, SKRect rect, bool hostile)
        {
            float oldStrokeWidth = textPaint.StrokeWidth;
            float stroke = Math.Max(2f, rect.Width * 0.07f);
            float corner = rect.Width * 0.12f;
            SKRect inner = new SKRect(rect.Left + stroke / 2, rect.Top + stroke / 2, rect.Right - stroke / 2, rect.Bottom - stroke / 2);
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = hostile ? GamepadAimHostileFillColor : GamepadAimFillColor;
            canvas.DrawRoundRect(inner, corner, corner, textPaint.Paint);
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = stroke;
            textPaint.Color = hostile ? GamepadAimHostileStrokeColor : GamepadAimStrokeColor;
            canvas.DrawRoundRect(inner, corner, corner, textPaint.Paint);
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.StrokeWidth = oldStrokeWidth;
        }

        /* One square of a targeting area: the fill, and, when shown, the edges whose neighbor is outside the area */
        private void DrawTargetingAreaCell(SKCanvas canvas, SKPaint paint, SKRect rect, int mapx, int mapy, ulong layerFlags)
        {
            bool charm = (layerFlags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA_CHARM) != 0;
            SKBlendMode oldBlendMode = paint.BlendMode;
            SKPaintStyle oldStyle = paint.Style;
            float oldStrokeWidth = paint.StrokeWidth;

            paint.BlendMode = SKBlendMode.SrcOver;
            paint.Style = SKPaintStyle.Fill;
            paint.Color = charm ? UIUtils.TargetingAreaCharmFillColor : UIUtils.TargetingAreaHarmfulFillColor;
            canvas.DrawRect(rect, paint);

            if (UIUtils.TargetingAreaEdgesShown)
            {
                float stroke = Math.Max(2f, rect.Width * 0.07f);
                float half = stroke / 2;
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = stroke;
                paint.Color = charm ? UIUtils.TargetingAreaCharmEdgeColor : UIUtils.TargetingAreaHarmfulEdgeColor;
                if (!IsTargetingAreaCell(mapx - 1, mapy))
                    canvas.DrawLine(rect.Left + half, rect.Top, rect.Left + half, rect.Bottom, paint);
                if (!IsTargetingAreaCell(mapx, mapy - 1))
                    canvas.DrawLine(rect.Left, rect.Top + half, rect.Right, rect.Top + half, paint);
                if (!IsTargetingAreaCell(mapx + 1, mapy))
                    canvas.DrawLine(rect.Right - half, rect.Top, rect.Right - half, rect.Bottom, paint);
                if (!IsTargetingAreaCell(mapx, mapy + 1))
                    canvas.DrawLine(rect.Left, rect.Bottom - half, rect.Right, rect.Bottom - half, paint);
            }

            paint.Style = oldStyle;
            paint.StrokeWidth = oldStrokeWidth;
            paint.BlendMode = oldBlendMode;
        }

        private bool IsTargetingAreaCell(int mapx, int mapy)
        {
            if (mapx < 1 || mapx >= GHConstants.MapCols || mapy < 0 || mapy >= GHConstants.MapRows)
                return false;
            return (_mapData[mapx, mapy].Layers.layer_flags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA) != 0;
        }

        /* Tint filters for a creature on a targeting area square, or null when the area does not affect it */
        private static SKColorFilter[] GetTargetingTintFilters(ref LayerInfo layerInfo, bool locIsYou)
        {
            ulong mflags = layerInfo.monster_flags;
            bool isYou = locIsYou || (mflags & (ulong)LayerMonsterFlags.LMFLAGS_YOU) != 0;
            bool isPet = (mflags & (ulong)LayerMonsterFlags.LMFLAGS_PET) != 0;
            if ((layerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA_CHARM) != 0)
                return isYou || isPet ? null : UIUtils.TargetingCharmColorFilters;

            bool isPeaceful = (mflags & (ulong)LayerMonsterFlags.LMFLAGS_PEACEFUL) != 0;
            return isYou || isPet || isPeaceful ? UIUtils.TargetingFriendlyColorFilters : UIUtils.TargetingHostileColorFilters;
        }

        /* Unit triangle; the badge scales it to the tile */
        private static SKPath CreateWarningTrianglePath()
        {
#if GNH_MAUI && !SKIASHARP_3119
            using (SKPathBuilder path = new SKPathBuilder())
            {
                path.MoveTo(0.5f, 0f);
                path.LineTo(1f, 0.9f);
                path.LineTo(0f, 0.9f);
                path.Close();
                return path.Snapshot();
            }
#else
            SKPath path = new SKPath();
            path.MoveTo(0.5f, 0f);
            path.LineTo(1f, 0.9f);
            path.LineTo(0f, 0.9f);
            path.Close();
            return path;
#endif
        }

        /* Yellow warning triangle with an exclamation mark in the tile's top-left quarter */
        private void DrawTargetingWarningBadge(SKCanvas canvas, GHSkiaFontPaint textPaint, float tx, float ty, float width, float height)
        {
            float size = Math.Min(width, height) * 0.42f;
            float oldStrokeWidth = textPaint.StrokeWidth;

            canvas.Save();
            canvas.Translate(tx + width * 0.04f, ty + height * 0.04f);
            canvas.Scale(size);
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = UIUtils.TargetingWarningBadgeColor;
            canvas.DrawPath(_warningTrianglePath, textPaint.Paint);
            textPaint.Style = SKPaintStyle.Stroke;
            textPaint.StrokeWidth = 0.08f;
            textPaint.Color = UIUtils.TargetingWarningBadgeInkColor;
            canvas.DrawPath(_warningTrianglePath, textPaint.Paint);
            textPaint.StrokeWidth = 0.12f;
            canvas.DrawLine(0.5f, 0.32f, 0.5f, 0.6f, textPaint.Paint);
            textPaint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle(0.5f, 0.75f, 0.065f, textPaint.Paint);
            canvas.Restore();
            textPaint.StrokeWidth = oldStrokeWidth;
        }


        private void PaintMapTile(SKCanvas canvas, bool delayedDraw, GHSkiaFontPaint textPaint, SKPaint paint, ref MapData currentCell, ref LayerInfo currentLayerInfo, int layer_idx, int mapx, int mapy, int draw_map_x, int draw_map_y, int dx, int dy, int ntile, float width, float height, 
            float offsetX, float offsetY, float usedOffsetX, float usedOffsetY, float base_move_offset_x, float base_move_offset_y, float object_move_offset_x, float object_move_offset_y,
            float scaled_y_height_change, float pit_border,
            float targetscale, long generalcountervalue, float usedFontSize, float mapFontAscent, int monster_height, 
            bool is_monster_like_layer, bool is_object_like_layer, bool obj_in_pit, int obj_height, bool is_missile_layer, int missile_height,
            bool loc_is_you, bool canspotself, bool tileflag_halfsize, bool tileflag_normalobjmissile, bool tileflag_fullsizeditem, bool tileflag_floortile, bool tileflag_height_is_clipping,
            bool hflip_glyph, bool vflip_glyph,
            ObjectDataItem otmp_round, int autodraw, bool drawwallends, bool breatheanimations, long generalcounterdiff, float canvaswidth, float canvasheight, int enlargement, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering,
            bool pointerIsHoveringOnTile, bool mapLookMode, bool lighterDarkening, bool alternativeLayerDrawing, bool tileBatching, bool targetingAreaShown, int targetingPulseStep, ref ItemSpriteRecord spriteRecord) //, ref float minDrawX, ref float maxDrawX, ref float minDrawY, ref float maxDrawY,
            //ref float enlMinDrawX, ref float enlMaxDrawX, ref float enlMinDrawY, ref float enlMaxDrawY)
        {
            if (!GHUtils.isok(draw_map_x, draw_map_y))
                return;

            float tx = 0, ty = 0;
            if(_draw_shadow != null)
            {
                if (dx != 0 || dy != 0)
                {
                    _draw_shadow[draw_map_x, draw_map_y] |= 1;
                }
            }

            int sheet_idx = GHApp.TileSheetIdx(ntile);
            //int tile_x = GHApp.TileSheetX(ntile, sheet_idx);
            //int tile_y = GHApp.TileSheetY(ntile, sheet_idx);
            int tile_x, tile_y;
            GHApp.TileSheetXY(ntile, out tile_x, out tile_y);

            SKRect sourcerect;
            float scaled_tile_width = width;
            float scaled_tile_height = tileflag_halfsize || (tileflag_normalobjmissile && !tileflag_fullsizeditem) ? height / 2 : height;
            float scaled_x_padding = 0;
            float scaled_y_padding = 0;
            int source_y_added = 0;
            int source_height_deducted = 0;
            int source_height = tileflag_halfsize ? GHConstants.TileHeight / 2 : GHConstants.TileHeight;
            //float mapFontAscent = UsedMapFontAscent;

            float scale = 1.0f;
            if (tileflag_halfsize && !tileflag_normalobjmissile)
            {
                if ((layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT))
                {
                    if (obj_in_pit)
                        scale *= GHConstants.OBJECT_PIT_SCALING_FACTOR;
                }

                if (monster_height < 0 && is_monster_like_layer)
                {
                    scale *= Math.Min(1.0f, Math.Max(0.1f, 1.0f - (1.0f - (float)GHConstants.OBJECT_PIT_SCALING_FACTOR) * (float)monster_height / (float)GHConstants.SPECIAL_HEIGHT_IN_PIT));
                }

                if (tileflag_floortile || tileflag_height_is_clipping)
                {
                    if (layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_OBJECT)
                    {
                        source_y_added = tileflag_floortile ? 0 : GHConstants.TileHeight / 2;
                        if (obj_height > 0 && obj_height < 48)
                        {
                            source_y_added += (GHConstants.TileHeight / 2 - obj_height) / 2;
                            source_height_deducted = GHConstants.TileHeight / 2 - obj_height;
                            source_height = GHConstants.TileHeight / 2 - source_height_deducted;
                            scaled_tile_width = scale * width;
                            scaled_x_padding = (width - scaled_tile_width) / 2;
                            scaled_tile_height = scale * (float)source_height * height / (float)GHConstants.TileHeight;
                            scaled_y_padding = Math.Max(0, scale * (float)source_height_deducted * height / (float)GHConstants.TileHeight - pit_border);
                        }
                    }
                    sourcerect = new SKRect(tile_x, tile_y + source_y_added, tile_x + GHConstants.TileWidth, tile_y + source_y_added + source_height);
                }
                else
                {
                    if ((layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT))
                    {
                        if (obj_height > 0 && obj_height < 48)
                            scale *= ((float)obj_height) / 48.0f;
                    }
                    scaled_tile_width = scale * width;
                    scaled_tile_height = scale * height / 2;
                    scaled_x_padding = (width - scaled_tile_width) / 2;
                    scaled_y_padding = Math.Max(0, height / 2 - scaled_tile_height - pit_border);
                    sourcerect = new SKRect(tile_x, tile_y + GHConstants.TileHeight / 2, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                }
            }
            else
            {
                if (tileflag_normalobjmissile && !tileflag_fullsizeditem)
                {
                    if (tileflag_floortile)
                    {
                        sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight / 2);
                    }
                    else if (tileflag_height_is_clipping)
                    {
                        sourcerect = new SKRect(tile_x, tile_y + GHConstants.TileHeight / 2, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                    }
                    else
                    {
                        if (missile_height > 0 && missile_height < 48)
                        {
                            scale = ((float)missile_height) / 48.0f;
                        }
                        scaled_tile_width = scale * width;
                        scaled_tile_height = scale * height / 2;
                        scaled_x_padding = (width - scaled_tile_width) / 2;
                        scaled_y_padding = (height / 2 - scaled_tile_height) / 2;

                        sourcerect = new SKRect(tile_x, tile_y + GHConstants.TileHeight / 2, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                    }
                }
                else
                {
                    if (monster_height < 0 && dy == 0 && is_monster_like_layer)
                    {
                        sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight + monster_height);
                        source_height_deducted = -monster_height;
                        source_height = GHConstants.TileHeight - source_height_deducted;
                        scaled_tile_height = (float)source_height * height / (float)GHConstants.TileHeight;
                    }
                    else
                    {
                        sourcerect = new SKRect(tile_x, tile_y, tile_x + GHConstants.TileWidth, tile_y + GHConstants.TileHeight);
                        if (is_missile_layer && !tileflag_floortile && !tileflag_height_is_clipping)
                        {
                            if (missile_height > 0 && missile_height < 48)
                            {
                                scale = ((float)missile_height) / 48.0f;
                            }
                            scaled_tile_width = scale * width;
                            scaled_tile_height = scale * height;
                            scaled_x_padding = (width - scaled_tile_width) / 2;
                            scaled_y_padding = (height - scaled_tile_height) / 2;
                        }
                    }
                }
            }

            float move_offset_x = 0, move_offset_y = 0;
            float opaqueness = 1.0f;
            bool supportsRadialTransparency = true; // !(GHApp.IsMaui && GHApp.IsAndroid && !GHApp.IsDebug); // Problem with LLVM
            if (is_monster_like_layer)
            {
                move_offset_x = base_move_offset_x;
                move_offset_y = base_move_offset_y;
                if (layer_idx == (int)layer_types.MAX_LAYERS)
                {
                    if((_draw_shadow[mapx, mapy] & 2) != 0)
                        opaqueness = ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_RADIAL_TRANSPARENCY) != 0 ? (supportsRadialTransparency ? 1.0f : 0.5f) : 
                            (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_SLIGHT_TRANSPARENCY) != 0 ? 0.75f : 
                            (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_GLASS_TRANSPARENCY) != 0 ? 0.65f :
                            (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_SEMI_TRANSPARENT) != 0 ? 0.5f :
                            1.0f) * ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_INVISIBLE_TRANSPARENT) != 0 ? 0.5f : 1.0f);
                    else
                        opaqueness = 0.5f;
                }
                else if ((currentLayerInfo.monster_flags & (ulong)(LayerMonsterFlags.LMFLAGS_INVISIBLE_TRANSPARENT | LayerMonsterFlags.LMFLAGS_SEMI_TRANSPARENT | LayerMonsterFlags.LMFLAGS_GLASS_TRANSPARENCY | LayerMonsterFlags.LMFLAGS_SLIGHT_TRANSPARENCY | LayerMonsterFlags.LMFLAGS_RADIAL_TRANSPARENCY)) != 0)
                {
                    _draw_shadow[mapx, mapy] |= 2;
                    return; /* Draw only the transparent shadow in the max_layers shadow layer; otherwise, if drawn twice, the result will be nontransparent */
                }

                /* Death transparency */
                if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) != 0 
                    && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_STONED) == 0
                    && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_FADES_UPON_DEATH) != 0)
                {
                    opaqueness = opaqueness * ((float)(20L - Math.Min(20L, generalcounterdiff))) / 20;
                }

                /* Hovering effect */
                if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) == 0)
                {
                    if((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_LEVITATING) != 0)
                    {
                        long animationframe = generalcountervalue % _hoverAnimation.Length;
                        move_offset_x += _hoverAnimation[animationframe].X * scale * targetscale;
                        move_offset_y += (-2.5f + _hoverAnimation[animationframe].Y) * scale * targetscale;
                    }
                    else if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_FLYING) != 0)
                    {
                        long animationframe = generalcountervalue % _flyingAnimation.Length;
                        move_offset_x += _flyingAnimation[animationframe].X * scale * targetscale;
                        move_offset_y += (-5f + _flyingAnimation[animationframe].Y) * scale * targetscale;
                    }
                    else if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_SWIM_ANIMATION) != 0)
                    {
                        if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_SPECIAL_ANIMATION) != 0)
                        {
                            long animationframe = generalcountervalue % _sharkAnimation.Length;
                            float target_y_change = _sharkAnimation[animationframe].Y * scale * targetscale;
                            move_offset_x += _sharkAnimation[animationframe].X * scale * targetscale;
                            move_offset_y += target_y_change;
                            if (mapy == draw_map_y)
                            {
                                scaled_tile_height -= target_y_change;
                                sourcerect = new SKRect(sourcerect.Left, sourcerect.Top, sourcerect.Right, sourcerect.Bottom - _sharkAnimation[animationframe].Y);
                            }
                        }
                        else
                        {
                            long animationframe = generalcountervalue % _swimAnimation.Length;
                            move_offset_x += _swimAnimation[animationframe].X * scale * targetscale;
                            move_offset_y += _swimAnimation[animationframe].Y * scale * targetscale;
                        }
                    }
                }
            }
            else if (is_object_like_layer && otmp_round != null)
            {
                move_offset_x = object_move_offset_x;
                move_offset_y = object_move_offset_y;
                /* Object transparency */
                if (otmp_round.OtypData.semitransparent != 0)
                    opaqueness = 0.5f;
            }
            else if (layer_idx == (int)layer_types.LAYER_COVER_TRAP)
            {
                opaqueness = 0.5f;
            }
            else if (layer_idx == (int)layer_types.LAYER_BACKGROUND_EFFECT)
            {
                if((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_E_BKG_FADE_IN) != 0)
                {
                    opaqueness = opaqueness * ((float)(Math.Min(20L, generalcounterdiff))) / 20;
                }
                else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_E_BKG_FADE_OUT) != 0)
                {
                    opaqueness = opaqueness * ((float)(20L - Math.Min(20L, generalcounterdiff))) / 20;
                }
            }
            else if (layer_idx == (int)layer_types.LAYER_GENERAL_EFFECT)
            {
                if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_E_GEN_FADE_OUT) != 0)
                {
                    opaqueness = opaqueness * ((float)(20L - Math.Min(20L, generalcounterdiff))) / 20;
                }
            }
            else if (layer_idx == (int)layer_types.LAYER_ENVIRONMENT)
            {
                if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_ENV_QUARTER_STRENGTH) != 0)
                    opaqueness = 0.25f;
                else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_ENV_HALF_STRENGTH) != 0)
                    opaqueness = 0.5f;
            }

            bool targetingTinted = false;
            if (targetingAreaShown && layer_idx == (int)layer_types.LAYER_MONSTER
                && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_V_TARGET_AREA) != 0)
            {
                SKColorFilter[] tintFilters = GetTargetingTintFilters(ref currentLayerInfo, loc_is_you);
                if (tintFilters != null)
                {
                    paint.ColorFilter = tintFilters[targetingPulseStep];
                    targetingTinted = true;
                }
            }

            if (pointerIsHoveringOnTile && !targetingTinted)
            {
                if (mapLookMode && layer_idx > (int)layer_types.LAYER_CARPET && layer_idx < (int)layer_types.LAYER_ZAP)
                    paint.ColorFilter = UIUtils.LookHighlightColorFilter;
                else if (is_monster_like_layer || is_object_like_layer || layer_idx == (int)layer_types.LAYER_TRAP || layer_idx == (int)layer_types.LAYER_COVER_TRAP)
                    paint.ColorFilter = UIUtils.MapHighlightColorFilter;
            }

            bool darken = (layer_idx <= (int)layer_types.LAYER_OBJECT) && DarkenedPos(ref currentLayerInfo);
            if (darken)
            {
                int darken_percentage = GetDarkenPercentage(ref currentLayerInfo, lighterDarkening);
                if (paint.ColorFilter != null)
                {
                    paint.ColorFilter = GetCompositeColorFilter(paint.ColorFilter, darken_percentage);
                }
                else
                {
                    paint.ColorFilter = GetDarkeningColorFilter(darken_percentage);
                }
            }

            float dscalex = 1.0f;
            float dscaley = 1.0f;
            float correction_x = 0f;
            float correction_y = 0f;
            if (is_monster_like_layer)
            {
                if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) != 0
                    && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_STONED) == 0
                    && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_FADES_UPON_DEATH) == 0)
                {
                    if (enlargement > 0)
                    {
                        int enlarea = Math.Max(1, GHApp._enlargementDefs[enlargement].width_in_tiles * GHApp._enlargementDefs[enlargement].height_in_tiles);
                        int maxenltiles = Math.Max(1, (int)Math.Max(GHApp._enlargementDefs[enlargement].width_in_tiles, GHApp._enlargementDefs[enlargement].height_in_tiles));
                        long param = Math.Max(1L, enlarea > 0 ? 180L / enlarea : 60L);
                        long param2 = (param * (maxenltiles - 1)) / maxenltiles;
                        dscalex = dscaley = ((float)(param - Math.Min(param2 - 1, generalcounterdiff))) / (float)param;
                    }
                    else
                        dscalex = dscaley = ((float)(90 - Math.Min(44L, generalcounterdiff))) / 90;
                }

                if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) == 0)                   
                {
                    if((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_BLOBBY_ANIMATION) != 0)
                    {
                        long animationframe = generalcountervalue % _blobAnimation.Length;
                        dscalex *= _blobAnimation[animationframe].X;
                        dscaley *= _blobAnimation[animationframe].Y;
                    }
                    else if(breatheanimations)
                    {
                        if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_HUMAN_BREATHE_ANIMATION) != 0)
                        {
                            long animationframe = generalcountervalue % _humanBreatheAnimation.Length;
                            dscalex *= _humanBreatheAnimation[animationframe].X;
                            dscaley *= _humanBreatheAnimation[animationframe].Y;
                        }
                        else if ((currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_ANIMAL_BREATHE_ANIMATION) != 0)
                        {
                            long animationframe = generalcountervalue % _animalBreatheAnimation.Length;
                            dscalex *= _animalBreatheAnimation[animationframe].X;
                            dscaley *= _animalBreatheAnimation[animationframe].Y;
                        }
                    }
                }

                correction_x = width * (mapx - draw_map_x) + width * dscalex * (draw_map_x - mapx) + width * (1.0f - dscalex) / 2;
                correction_y = height * (mapy - draw_map_y) + height * dscaley * (draw_map_y - mapy) + height * (1.0f - dscaley);
            }

            tx = (offsetX + usedOffsetX + move_offset_x + width * (float)draw_map_x + correction_x);
            ty = (offsetY + usedOffsetY + move_offset_y + scaled_y_height_change + mapFontAscent + height * (float)draw_map_y + correction_y);
            float splitY = -(move_offset_y + scaled_y_height_change + correction_y);
            float dx2 = dx * (hflip_glyph ? -1 : 1) * width * dscalex;
            float dy2 = dy * (vflip_glyph ? -1 : 1) * height * dscaley;

            /* The floor and carpet layers draw as plain full-tile blits into their own cell,
               so they batch into DrawAtlas. Autodraw and the flips are the only variations
               reachable there, and autodraw can also arrive from an animation frame. The
               layer test comes first because it rejects every other layer. */
            if (tileBatching
                && layer_idx <= (int)layer_types.LAYER_CARPET
                && autodraw == 0
                && !hflip_glyph
                && !vflip_glyph
                //&& !pointerIsHoveringOnTile
                /* Inert on these layers: the highlight block above selects neither filter below
                   LAYER_CARPET + 1. The test is needed only if floor or carpet ever highlight on
                   hover -- CreateLighting adds a constant term, which a per-sprite Modulate colour
                   cannot express, so such a tile has to take the DrawImage path instead. */
                //&& !tileflag_halfsize
                /* No floor or carpet glyph carries GLYPH_TILE_FLAG_HALF_SIZED_TILE. One that did
                   would need the partial source rect and offset destination that the batch does not
                   build. */
                && !alternativeLayerDrawing /* last: never true in practice, and the cell-major loop has no flush of its own */
                )
            {
                /* Same reject test DrawSplitBitmap applies per tile; DrawAtlas culls only the
                   whole call, not individual sprites */
                if (tx + width > 0 && tx < canvaswidth && ty + height > 0 && ty < canvasheight)
                {
                    int darken_percentage = darken ? GetDarkenPercentage(ref currentLayerInfo, lighterDarkening) : 100;
                    byte greyVal = (byte)((darken_percentage * 255) / 100);
                    _tileBatch.Add(sheet_idx, tile_x, tile_y, tx, ty, greyVal, (byte)(0xFF * opaqueness));
                }

                if (paint.ColorFilter != null)
                    paint.ColorFilter = null;
                return;
            }

            canvas.Save();
            try
            {
                float tr_x = tx + (hflip_glyph ? width * dscalex : 0);
                float tr_y = ty + (vflip_glyph ? height * dscaley : 0);
                float sc_x = hflip_glyph ? -1 : 1;
                float sc_y = vflip_glyph ? -1 : 1;
                TranslateAndScaleCanvas(canvas, tr_x, tr_y, sc_x, sc_y, is_monster_like_layer, ref currentLayerInfo,
                    dx2, dy2, dscalex, dscaley, width, height, generalcounterdiff);
                //SKAutoCanvasRestore enlRestore = null;
                //if (enlCanvas != canvas)
                //{
                //    enlRestore = new SKAutoCanvasRestore(enlCanvas, true);
                //    TranslateAndScaleCanvas(enlCanvas, tr_x, tr_y, sc_x, sc_y, is_monster_like_layer, currentLayerInfo,
                //        dx2, dy2, dscalex, dscaley, width, height, generalcounterdiff);
                //}
                SKRect targetrect;
                if (tileflag_halfsize && !tileflag_normalobjmissile)
                {
                    targetrect = new SKRect(scaled_x_padding, height / 2 + scaled_y_padding, scaled_x_padding + scaled_tile_width, height / 2 + scaled_y_padding + scaled_tile_height);
                }
                else
                {
                    if (tileflag_normalobjmissile && !tileflag_fullsizeditem)
                        targetrect = new SKRect(scaled_x_padding, height / 4 + scaled_y_padding, scaled_x_padding + scaled_tile_width, height / 4 + scaled_y_padding + scaled_tile_height);
                    else
                        targetrect = new SKRect(scaled_x_padding, scaled_y_padding, scaled_x_padding + scaled_tile_width, scaled_y_padding + scaled_tile_height);
                }

                /* The drawn object sprite, in canvas coordinates, for item twinkles. Object padding is
                   centred horizontally, so a horizontal flip maps the rectangle onto itself. */
                if (is_object_like_layer && otmp_round != null && dx == 0 && dy == 0)
                {
                    spriteRecord.Item = otmp_round;
                    spriteRecord.HFlip = hflip_glyph;
                    spriteRecord.VFlip = vflip_glyph;
                    spriteRecord.Sheet = sheet_idx;
                    spriteRecord.Source = sourcerect;
                    spriteRecord.Dest = vflip_glyph
                        ? new SKRect(tx + targetrect.Left, ty + height - targetrect.Bottom, tx + targetrect.Right, ty + height - targetrect.Top)
                        : new SKRect(tx + targetrect.Left, ty + targetrect.Top, tx + targetrect.Right, ty + targetrect.Bottom);
                }

                //SKRect baseUpdateRect = new SKRect();
                //SKRect enlUpdateRect = new SKRect();
                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                if (supportsRadialTransparency && is_monster_like_layer && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_RADIAL_TRANSPARENCY) != 0)
                {
                    DrawTileWithRadialTransparency(canvas, delayedDraw, TileMap[sheet_idx], sourcerect, targetrect, ref currentLayerInfo, splitY, opaqueness, paint, sheet_idx, mapx, mapy, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering);
                }
                else
                {
                    StartProfiling(GHProfilingStyle.Bitmap);
                    DrawSplitBitmap(canvas, delayedDraw, splitY, TileMap[sheet_idx], sourcerect, targetrect, paint, sheet_idx, mapx, mapy, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering); //, ref baseUpdateRect, ref enlUpdateRect);
                    StopProfiling(GHProfilingStyle.Bitmap);
                }

                //SKRect mBaseUpdateRect = canvas.TotalMatrix.MapRect(baseUpdateRect);
                //SKRect mEnlUpdateRect = enlCanvas.TotalMatrix.MapRect(enlUpdateRect);
                //UpdateDrawBounds(mBaseUpdateRect, ref minDrawX, ref maxDrawX, ref minDrawY, ref maxDrawY);
                //if(canvas != enlCanvas)
                //    UpdateDrawBounds(mEnlUpdateRect, ref enlMinDrawX, ref enlMaxDrawX, ref enlMinDrawY, ref enlMaxDrawY);

                //if (enlRestore != null)
                //    enlRestore.Dispose();
            }
            finally
            {
                canvas.Restore();
            }

            DrawAutoDraw(autodraw, canvas, delayedDraw, paint, otmp_round,
                layer_idx, mapx, mapy,
                tileflag_halfsize, tileflag_normalobjmissile, tileflag_fullsizeditem,
                tx, ty, width, height,
                scale, targetscale, scaled_x_padding, scaled_y_padding, scaled_tile_height,
                false, drawwallends, usingGL, false, fixRects, false);

            if (paint.ColorFilter != null)
            {
                paint.ColorFilter = null;
            }
        }

        public void UpdateDrawBounds(SKRect mUpdateRect, ref float minDrawX, ref float maxDrawX, ref float minDrawY, ref float maxDrawY)
        {
            if (mUpdateRect.Left < minDrawX)
                minDrawX = mUpdateRect.Left;
            if (mUpdateRect.Right > maxDrawX)
                maxDrawX = mUpdateRect.Right;
            if (mUpdateRect.Top < minDrawY)
                minDrawY = mUpdateRect.Top;
            if (mUpdateRect.Bottom > maxDrawY)
                maxDrawY = mUpdateRect.Bottom;
        }

        //private readonly object _saveRectLock = new object();
        Dictionary<int, SKImage> _savedRects = new Dictionary<int, SKImage>();
        public void DrawTileWithRadialTransparency(SKCanvas canvas, bool delayedDraw, SKImage tileSheet, SKRect sourcerect, SKRect targetrect, ref LayerInfo layers, float destSplitY, float opaqueness, SKPaint paint, int sheetIdx, int mapX, int mapY, float canvaswidth, float canvasheight, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering)
        {
            bool cache = false;
            if (sourcerect.Left % GHConstants.TileWidth == 0 && sourcerect.Top % GHConstants.TileHeight == 0
                && sourcerect.Width == GHConstants.TileWidth && sourcerect.Height == GHConstants.TileHeight)
                cache = true;

            if (cache && RetrieveCachedRadialTile(canvas, delayedDraw, tileSheet, sourcerect, targetrect, ref layers, destSplitY, opaqueness, paint, sheetIdx, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering))
                return;

            int copywidth, copyheight;
            if (!ProcessRadialTile(canvas, delayedDraw, tileSheet, sourcerect, targetrect, ref layers, destSplitY, opaqueness, paint, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering, out copywidth, out copyheight))
                return;

            SetRadialTileExtraTransparency(ref layers, paint, opaqueness);

            SKRect tempsourcerect = new SKRect(0, 0, copywidth, copyheight);
            if (cache)
                CacheRadialTileAndDraw(canvas, delayedDraw, tileSheet, sourcerect, targetrect, ref layers, destSplitY, opaqueness, paint, sheetIdx, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering, tempsourcerect);
            else
            {
                using (var tempImage = SKImage.FromBitmap(_tempBitmap))
                    DrawSplitBitmap(canvas, delayedDraw, destSplitY, tempImage, tempsourcerect, targetrect, paint, sheetIdx, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering);
            }
        }

        private void SetRadialTileExtraTransparency(ref LayerInfo layers, SKPaint paint, float opaqueness)
        {
            if ((layers.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_INVISIBLE_TRANSPARENT) != 0)
                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
        }

        /* Bit-packed cache key: sheetIdx[2] | srcLeft[13] | srcTop[13] = 28 bits */
        private static int ComputeRadialTileCacheKey(int sheetIdx, SKRect sourceRect)
        {
            return (sheetIdx << 26)
                 | ((int)sourceRect.Left << 13)
                 | (int)sourceRect.Top;
        }

        private bool RetrieveCachedRadialTile(SKCanvas canvas, bool delayedDraw, SKImage tileSheet, SKRect sourcerect, SKRect targetrect, ref LayerInfo layers, float destSplitY, float opaqueness, SKPaint paint, int sheetIdx, int mapX, int mapY, float canvaswidth, float canvasheight, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering)
        {
            int sr = ComputeRadialTileCacheKey(sheetIdx, sourcerect);
            if (_savedRects.TryGetValue(sr, out SKImage bmp) && bmp != null)
            {
                SKRect bmpsourcerect = new SKRect(0, 0, (float)bmp.Width, (float)bmp.Height);
                DrawSplitBitmap(canvas, delayedDraw, destSplitY, bmp, bmpsourcerect, targetrect, paint, sheetIdx, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering);
                return true;
            }
            return false;
        }

        private void CacheRadialTileAndDraw(SKCanvas canvas, bool delayedDraw, SKImage tileSheet, SKRect sourcerect, SKRect targetrect, ref LayerInfo layers, float destSplitY, float opaqueness, SKPaint paint, int sheetIdx, int mapX, int mapY, float canvaswidth, float canvasheight, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering, SKRect tempsourcerect)
        {
            int sr = ComputeRadialTileCacheKey(sheetIdx, sourcerect);
            bool containskey;
            //lock (_saveRectLock)
            {
                containskey = _savedRects.ContainsKey(sr);
            }
            if (!containskey)
            {
                try
                {
                    SKBitmap newbmp = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight, _tempBitmap.ColorType, _tempBitmap.AlphaType);
                    _tempBitmap.CopyTo(newbmp);
                    newbmp.SetImmutable();
                    SKImage newimg = SKImage.FromBitmap(newbmp);
                    //lock (_saveRectLock)
                    {
                        if (_savedRects.Count >= GHConstants.MaxBitmapCacheSize)
                        {
                            foreach (SKImage bmp in _savedRects.Values)
                                bmp.Dispose();
                            _savedRects.Clear(); /* Clear the whole dictionary for the sake of ease; should almost never happen normally anyway */
                        }
                        _savedRects.Add(sr, newimg);
                    }
                    DrawSplitBitmap(canvas, delayedDraw, destSplitY, newimg, tempsourcerect, targetrect, paint, sheetIdx, mapX, mapY, canvaswidth, canvasheight, targetscale, usingGL, usingMipMap, fixRects, fixFiltering); //, ref baseUpdateRect, ref enlUpdateRect);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        private bool ProcessRadialTile(SKCanvas canvas, bool delayedDraw, SKImage tileSheet, SKRect sourcerect, SKRect targetrect, ref LayerInfo layers, float destSplitY, float opaqueness, SKPaint paint, int mapX, int mapY, float canvaswidth, float canvasheight, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering, out int copywidth, out int copyheight)
        {
            SKPixmap pixmapTile = tileSheet.PeekPixels();
            if (pixmapTile == null)
            {
                copywidth = 0;
                copyheight = 0;
                return false;
            }
            IntPtr tempptraddr = _tempBitmap.GetPixels();
            IntPtr tileptraddr = pixmapTile.GetPixels();
            double mid_x = (double)GHConstants.TileWidth / 2.0 - 0.5;
            double mid_y = (double)GHConstants.TileHeight / 2.0 - 0.5;
            double r = 0, semi_transparency = 0;
            byte radial_opacity = 0x00;
            //int bytesperpixel = tileSheet.BytesPerPixel;
            int bytesperpixel = pixmapTile.BytesPerPixel;
            copywidth = Math.Min((int)sourcerect.Width, _tempBitmap.Width);
            copyheight = Math.Min((int)sourcerect.Height, _tempBitmap.Height);
            int tilemapwidth = tileSheet.Width;
            unsafe
            {
                byte* tempptr = (byte*)tempptraddr.ToPointer();
                byte* tileptr = (byte*)tileptraddr.ToPointer();
                tileptr += ((int)sourcerect.Left + (int)sourcerect.Top * tilemapwidth) * bytesperpixel;

                for (int row = 0; row < copyheight; row++)
                {
                    for (int col = 0; col < copywidth; col++)
                    {
                        r = Math.Sqrt(Math.Pow((double)col - mid_x, 2.0) + Math.Pow((double)row - mid_y, 2.0));
                        semi_transparency = r * 0.0375; //r_constant
                        if (semi_transparency > 0.98)
                            semi_transparency = 0.98;

                        *tempptr++ = *tileptr;       // red
                        tileptr++;
                        *tempptr++ = *tileptr;       // green
                        tileptr++;
                        *tempptr++ = *tileptr;       // blue
                        tileptr++;
                        radial_opacity = (byte)((double)0xFF * (1.0 - semi_transparency) * ((double)(*tileptr) / (double)0xFF));
                        *tempptr++ = radial_opacity; // alpha
                        tileptr++;
                    }
                    tileptr += (tilemapwidth - copywidth) * bytesperpixel;
                }
            }
            return true;
        }

        /* GHRefList rather than List: the command struct is large, and a GHRefList element
           can be read and passed on by reference, where a list indexer copies the whole struct */
        private readonly GHRefList<GHDrawCommand> _drawCommands = new GHRefList<GHDrawCommand>(GHConstants.DefaultDrawCommandListSize);

        /* Counts tile sheet changes between consecutive tile draws. Autodraw components,
           rectangles and text bypass the tile draw path and are not counted, so the figure
           is comparable between runs of the same scene but is not an absolute total. */
        private int _drawSheetIdx = -1;
        private int _sheetSwitchCount = 0;

        private GHTileBatch _tileBatch = new GHTileBatch(GHConstants.DefaultTileBatchCapacity);

        /* Cached SKPaint instances to avoid per-frame heap allocations */
        private readonly SKPaint _mapPaint = new SKPaint();
        private readonly SKPaint _mapUiPaint = new SKPaint();
        private readonly SKPaint _mapOrbPaint = new SKPaint();

        /* Cached GHSkiaFontPaint instances (each wraps SKPaint + SKFont) */
        /* The map takes the long text length: message rows and engravings occasionally
           exceed the default. The menu takes the large entry bound: a long item list
           produces many distinct short strings within one frame. */
        private readonly GHSkiaFontPaint _mapTextPaint = new GHSkiaFontPaint(GHConstants.MaxMapTextBlobCacheSize, GHConstants.MaxMapCachedTextLength, GHConstants.MaxCachedTotalChars);

        private readonly GHSkiaFontPaint _dashboardTextPaint = new GHSkiaFontPaint(GHConstants.MaxDashboardTextBlobCacheSize, GHConstants.MaxDashboardCachedTextLength, GHConstants.MaxDashboardCachedTotalChars);
        private readonly GHDebugDashboard _debugDashboard = new GHDebugDashboard(GHDashboardSurface.Main);

        private static void ResetPaint(SKPaint paint)
        {
            paint.Color = new SKColor(0, 0, 0, 255);
            paint.Style = SKPaintStyle.Fill;
            paint.StrokeWidth = 0;
            paint.IsAntialias = false;
            paint.BlendMode = SKBlendMode.SrcOver;
            paint.ColorFilter = null;
            paint.Shader = null;
            paint.MaskFilter = null;
            paint.PathEffect = null;
        }

        public void DrawSplitBitmap(SKCanvas canvas, bool delayedDraw, float destSplitY, SKImage bitmap, SKRect source, SKRect dest, SKPaint paint, int sheetIdx, int mapX, int mapY, float canvaswidth, float canvasheight, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering) //, ref SKRect baseUpdateRect, ref SKRect enlUpdateRect)
        {
            if (dest.Bottom <= 0 || dest.Top >= canvasheight || dest.Right < 0 || dest.Left >= canvaswidth)
                return;

            if (bitmap == null)
                return;

            if (delayedDraw)
            {
                _drawCommands.Add(new GHDrawCommand(canvas.TotalMatrix, source, dest, bitmap, paint.Color, paint.ColorFilter, sheetIdx, mapX, mapY));
                return;
            }

            /* The part above destSplitY overhangs the row above and waits for the end of
               the frame; the rest is drawn now. */
            if (destSplitY <= dest.Top)
            {
                UIUtils.MaybeFixRects(ref source, ref dest, targetscale, usingGL, fixRects, fixFiltering);
                CountSheetDraw(sheetIdx);
                canvas.DrawImage(bitmap, source, dest,
#if GNH_MAUI
                    new SKSamplingOptions(SKFilterMode.Nearest, usingGL && usingMipMap ? SKMipmapMode.Nearest: SKMipmapMode.None),
#endif
                    paint);
            }
            else if (destSplitY >= dest.Bottom)
            {
                _drawCommands.Add(new GHDrawCommand(canvas.TotalMatrix, source, dest, bitmap, paint.Color, paint.ColorFilter, sheetIdx, mapX, mapY));
            }
            else
            {
                float destHeight = dest.Bottom - dest.Top;
                if (destHeight <= 0)
                    return;
                SKRect enlDest = new SKRect(dest.Left, dest.Top, dest.Right, destSplitY);
                SKRect baseDest = new SKRect(dest.Left, destSplitY, dest.Right, dest.Bottom);
                float topDestScale = (destSplitY - dest.Top) / destHeight;
                float sourceSplitY = source.Top + (source.Bottom - source.Top) * topDestScale;
                SKRect enlSource = new SKRect(source.Left, source.Top, source.Right, sourceSplitY);
                SKRect baseSource = new SKRect(source.Left, sourceSplitY, source.Right, source.Bottom);
                UIUtils.MaybeFixRects(ref baseSource, ref baseDest, targetscale, usingGL, fixRects, fixFiltering);
                CountSheetDraw(sheetIdx);
                canvas.DrawImage(bitmap, baseSource, baseDest,
#if GNH_MAUI
                    new SKSamplingOptions(SKFilterMode.Nearest, usingGL && usingMipMap ? SKMipmapMode.Nearest : SKMipmapMode.None),
#endif
                    paint);
                _drawCommands.Add(new GHDrawCommand(canvas.TotalMatrix, enlSource, enlDest, bitmap, paint.Color, paint.ColorFilter, sheetIdx, mapX, mapY));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void CountSheetDraw(int sheetIdx)
        {
            if (sheetIdx != _drawSheetIdx)
            {
                _drawSheetIdx = sheetIdx;
                _sheetSwitchCount++;
            }
        }

        /* dc may alias the list element being replayed, which holds as long as the replay
           itself queues no new commands: it draws with the delay turned off */
        private void ReplayDrawCommand(SKCanvas canvas, SKPaint paint, in GHDrawCommand dc, float targetscale, bool usingGL, bool usingMipMap, bool fixRects, bool fixFiltering)
        {
            paint.Color = dc.PaintColor;
            paint.ColorFilter = dc.PaintColorFilter;
#if GNH_MAUI
            canvas.SetMatrix(in dc.Matrix);
#else
            canvas.SetMatrix(dc.Matrix);
#endif
            if (dc.IsAutoDraw)
            {
                DrawAutoDraw(dc.AutoDrawParameters.autodraw, canvas, false, paint, dc.AutoDrawParameters.otmp_round,
                    dc.AutoDrawParameters.layer_idx, dc.MapX, dc.MapY, dc.AutoDrawParameters.tileflag_halfsize,
                    dc.AutoDrawParameters.tileflag_normalobjmissile, dc.AutoDrawParameters.tileflag_fullsizeditem, dc.AutoDrawParameters.tx, dc.AutoDrawParameters.ty,
                    dc.AutoDrawParameters.width, dc.AutoDrawParameters.height, dc.AutoDrawParameters.scale, dc.AutoDrawParameters.targetscale,
                    dc.AutoDrawParameters.scaled_x_padding, dc.AutoDrawParameters.scaled_y_padding, dc.AutoDrawParameters.scaled_tile_height, dc.AutoDrawParameters.is_inventory,
                    dc.AutoDrawParameters.drawwallends, usingGL, false, fixRects, fixFiltering);
            }
            else
            {
                SKRect dcSrcRect = dc.SourceRect;
                SKRect dcDstRect = dc.DestinationRect;
                UIUtils.MaybeFixRects(ref dcSrcRect, ref dcDstRect, targetscale, usingGL, fixRects, fixFiltering);
                CountSheetDraw(dc.SheetIdx);
                canvas.DrawImage(dc.SourceBitmap, dcSrcRect, dcDstRect
#if GNH_MAUI
                    , new SKSamplingOptions(SKFilterMode.Nearest, usingGL && usingMipMap ? SKMipmapMode.Nearest : SKMipmapMode.None)
#endif
                    , paint);
            }
            paint.ColorFilter = null;
        }

        public void TranslateAndScaleCanvas(SKCanvas canvas, float tr_x, float tr_y, float sc_x, float sc_y, bool is_monster_like_layer, ref LayerInfo layers,
                    float dx2, float dy2, float dscalex, float dscaley, float width, float height, long generalcounterdiff)
        {
            canvas.Translate(tr_x, tr_y);
            canvas.Scale(sc_x, sc_y, 0, 0);
            if (is_monster_like_layer)
            {
                if ((layers.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_KILLED) != 0
                    && (layers.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_STONED) == 0
                    && (layers.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_FADES_UPON_DEATH) == 0)
                {
                    /* Death rotation */
                    float rotateheight = 0.5f * height * dscaley; //((float)(enlargement > 0 ? GHApp._enlargementDefs[enlargement].height_in_tiles - 1 : 0) * -0.5f + 0.75f)
                    canvas.Translate(-dx2 + 0.5f * width * dscalex, -dy2 + rotateheight);
                    canvas.RotateDegrees(generalcounterdiff * 15);
                    canvas.Translate(dx2 - 0.5f * width * dscalex, dy2 - rotateheight);
                }
                if (dscalex != 1.0f || dscaley != 1.0f)
                    canvas.Scale(dscalex, dscaley, 0, 0);
            }
        }
    
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int GetSubLayerCount(ref MapData currentCell, ref LayerInfo currentLayerInfo, ObjectData currentObjCell, int layer_idx, out bool is_source_dir)
        {
            int sub_layer_cnt = 1;
            switch (layer_idx)
            {
                case (int)layer_types.LAYER_OBJECT:
                    if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_MEMORY) != 0)
                        sub_layer_cnt = currentObjCell.MemoryObjectList == null ? 0 : Math.Min(GHConstants.MaxObjectsDrawn, currentObjCell.MemoryObjectList.Count);
                    else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
                        sub_layer_cnt = currentObjCell.FloorObjectList == null ? 0 : Math.Min(GHConstants.MaxObjectsDrawn, currentObjCell.FloorObjectList.Count);
                    else
                        sub_layer_cnt = 1; /* As a backup, show layer glyph (probably often NoGlyph) */
                    is_source_dir = false;
                    break;
                case (int)layer_types.LAYER_COVER_OBJECT:
                    if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_MEMORY) != 0)
                        sub_layer_cnt = currentObjCell.CoverMemoryObjectList == null ? 0 : Math.Min(GHConstants.MaxObjectsDrawn, currentObjCell.CoverMemoryObjectList.Count);
                    else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
                        sub_layer_cnt = currentObjCell.CoverFloorObjectList == null ? 0 : Math.Min(GHConstants.MaxObjectsDrawn, currentObjCell.CoverFloorObjectList.Count);
                    else
                        sub_layer_cnt = 1; /* As a backup, show layer glyph (probably often NoGlyph) */
                    is_source_dir = false;
                    break;
                case (int)layer_types.LAYER_MONSTER:
                    sub_layer_cnt = GHConstants.NUM_WORM_SOURCE_DIRS + 1;
                    is_source_dir = true;
                    break;
                case (int)layer_types.LAYER_CHAIN:
                    sub_layer_cnt = GHConstants.NUM_CHAIN_SOURCE_DIRS + 1;
                    is_source_dir = true;
                    break;
                case (int)layer_types.LAYER_ZAP:
                    sub_layer_cnt = GHConstants.NUM_ZAP_SOURCE_DIRS + 1;
                    is_source_dir = true;
                    break;
                default:
                    is_source_dir = false;
                    break;
            }
            return sub_layer_cnt;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int GetSourceDirIndex(int layer_idx, int source_dir_main_idx)
        {
            int source_dir_idx = source_dir_main_idx;
            switch (layer_idx)
            {
                case (int)layer_types.LAYER_CHAIN:
                case (int)layer_types.LAYER_MONSTER:
                    source_dir_idx = source_dir_main_idx * 2;
                    break;
            }
            return source_dir_idx;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int GetUsedEnlargementIndex(int enlarg_idx)
        {
            int used_enl_idx = -1;
            switch(enlarg_idx)
            {
                default:
                case -1:
                    break;
                case 0:
                    used_enl_idx = 4;
                    break;
                case 1:
                    used_enl_idx = 3;
                    break;
                case 2:
                    used_enl_idx = 2;
                    break;
                case 3:
                    used_enl_idx = 1;
                    break;
                case 4:
                    used_enl_idx = 0;
                    break;
            }
            return used_enl_idx;
        }

        private bool GetEnlargementTile(int enlargement, int enlarg_idx, bool hflip_glyph, bool vflip_glyph, int main_tile_idx, int anim_frame_idx, ref int ntile, ref int autodraw, ref int dx, ref int dy)
        {
            if (enlargement == 0 && enlarg_idx >= 0)
                return false;

            int position_index = -1;
            int orig_position_index = -1;
            if (enlargement > 0)
            {
                orig_position_index = -1;
                /* Set position_index */
                if (enlarg_idx == -1)
                {
                    if (vflip_glyph)
                        position_index = 1;
                    else
                        position_index = -1;
                }
                else if (enlarg_idx == 0)
                {
                    orig_position_index = 4;
                    if (vflip_glyph)
                        position_index = hflip_glyph ? 0 : 2;
                    else
                        position_index = hflip_glyph ? 3 : 4;
                }
                else if (enlarg_idx == 1)
                {
                    orig_position_index = 3;
                    if (vflip_glyph)
                        position_index = hflip_glyph ? 2 : 0;
                    else
                        position_index = hflip_glyph ? 4 : 3;
                }
                else if (enlarg_idx == 2)
                {
                    orig_position_index = 2;
                    if (vflip_glyph)
                        position_index = hflip_glyph ? 3 : 4;
                    else
                        position_index = hflip_glyph ? 0 : 2;
                }
                else if (enlarg_idx == 3)
                {
                    orig_position_index = 1;
                    if (vflip_glyph)
                        position_index = -1;
                    else
                        position_index = 1;
                }
                else if (enlarg_idx == 4)
                {
                    orig_position_index = 0;
                    if (vflip_glyph)
                        position_index = hflip_glyph ? 4 : 3;
                    else
                        position_index = hflip_glyph ? 2 : 0;
                }

            }

            if (enlargement > 0 && orig_position_index >= 0)
            {
                int enl_tile_idx = GHApp._enlargementDefs[enlargement].position2tile[orig_position_index];
                if (enl_tile_idx >= 0)
                {
                    int addedindex = 0;
                    if (GHApp._enlargementDefs[enlargement].number_of_animation_frames > 0)
                    {
                        if (main_tile_idx == -1
                            && anim_frame_idx >= 0
                            && anim_frame_idx < GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            )
                        {
                            addedindex = anim_frame_idx * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                        else if (main_tile_idx == 0
                            && anim_frame_idx > 0
                            && anim_frame_idx <= GHApp._enlargementDefs[enlargement].number_of_animation_frames)
                        {
                            addedindex = (anim_frame_idx - 1) * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                        else if (main_tile_idx == GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            && anim_frame_idx >= 0
                            && anim_frame_idx < GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            )
                        {
                            addedindex = anim_frame_idx * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                    }
                    int enl_glyph = enl_tile_idx + addedindex + GHApp.EnlargementOffsets[enlargement] + GHApp.EnlargementOff;
                    ntile = GHApp.Glyph2Tile[enl_glyph]; /* replace */
                    autodraw = GHApp.Tile2Autodraw[ntile];
                }
                else
                    return false;
            }

            switch (position_index)
            {
                case 0:
                    dx = -1;
                    dy = -1;
                    break;
                case 1:
                    dx = 0;
                    dy = -1;
                    break;
                case 2:
                    dx = 1;
                    dy = -1;
                    break;
                case 3:
                    dx = -1;
                    dy = 0;
                    break;
                case 4:
                    dx = 1;
                    dy = 0;
                    break;
            }
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool GetEnlargementTileB(int enlargement, int enlarg_idx, bool hflip_glyph, bool vflip_glyph, int main_tile_idx, int anim_frame_idx, ref int ntile, ref int autodraw, ref int dx, ref int dy)
        {
            if (enlargement == 0 && enlarg_idx >= 0)
                return false;

            int position_index = -1;
            if (enlargement > 0)
            {
                /* Set position_index */
                switch(enlarg_idx)
                {
                    default:
                    case -1:
                        if (vflip_glyph)
                            position_index = 1;
                        else
                            position_index = -1;
                        break;
                    case 0:
                        if (vflip_glyph)
                            position_index = hflip_glyph ? 4 : 3;
                        else
                            position_index = hflip_glyph ? 2 : 0;
                        break;
                    case 1:
                        if (vflip_glyph)
                            position_index = -1;
                        else
                            position_index = 1;
                        break;
                    case 2:
                        if (vflip_glyph)
                            position_index = hflip_glyph ? 3 : 4;
                        else
                            position_index = hflip_glyph ? 0 : 2;

                        break;
                    case 3:
                        if (vflip_glyph)
                            position_index = hflip_glyph ? 2 : 0;
                        else
                            position_index = hflip_glyph ? 4 : 3;
                        break;
                    case 4:
                        if (vflip_glyph)
                            position_index = hflip_glyph ? 0 : 2;
                        else
                            position_index = hflip_glyph ? 3 : 4;
                        break;
                }
            }

            if (enlargement > 0 && position_index >= 0)
            {
                int enl_tile_idx = GHApp._enlargementDefs[enlargement].position2tile[position_index];
                if (enl_tile_idx >= 0)
                {
                    int addedindex = 0;
                    if (GHApp._enlargementDefs[enlargement].number_of_animation_frames > 0)
                    {
                        if (main_tile_idx == -1
                            && anim_frame_idx >= 0
                            && anim_frame_idx < GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            )
                        {
                            addedindex = anim_frame_idx * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                        else if (main_tile_idx == 0
                            && anim_frame_idx > 0
                            && anim_frame_idx <= GHApp._enlargementDefs[enlargement].number_of_animation_frames)
                        {
                            addedindex = (anim_frame_idx - 1) * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                        else if (main_tile_idx == GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            && anim_frame_idx >= 0
                            && anim_frame_idx < GHApp._enlargementDefs[enlargement].number_of_animation_frames
                            )
                        {
                            addedindex = anim_frame_idx * GHApp._enlargementDefs[enlargement].number_of_enlargement_tiles;
                        }
                    }
                    int enl_glyph = enl_tile_idx + addedindex + GHApp.EnlargementOffsets[enlargement] + GHApp.EnlargementOff;
                    ntile = GHApp.Glyph2Tile[enl_glyph]; /* replace */
                    autodraw = GHApp.Tile2Autodraw[ntile];
                }
                else
                    return false;
            }

            switch (enlarg_idx)
            {
                case 0:
                    dx = -1;
                    dy = -1;
                    break;
                case 1:
                    dx = 0;
                    dy = -1;
                    break;
                case 2:
                    dx = 1;
                    dy = -1;
                    break;
                case 3:
                    dx = -1;
                    dy = 0;
                    break;
                case 4:
                    dx = 1;
                    dy = 0;
                    break;
            }
            return true;
        }

        private bool GetLayerGlyph(int mapx, int mapy, ref MapData currentCell, ref LayerInfo currentLayerInfo, ObjectData currentObjCell, int layer_idx, int sub_layer_idx, int source_dir_idx,
            ref int signed_glyph, ref int adj_x, ref int adj_y, ref bool manual_hflip, ref bool manual_vflip,
            ref ObjectDataItem otmp_round, ref short obj_height, ref sbyte object_origin_x, ref sbyte object_origin_y, ref bool foundthisturn)
        {
            if (layer_idx == (int)layer_types.LAYER_OBJECT)
            {
                if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_MEMORY) != 0)
                {
                    otmp_round = currentObjCell.MemoryObjectList[sub_layer_idx];
                    signed_glyph = currentObjCell.MemoryObjectList[sub_layer_idx].ObjData.gui_glyph;
                    obj_height = currentObjCell.MemoryObjectList[sub_layer_idx].TileHeight;
                    object_origin_x = currentObjCell.MemoryObjectList[sub_layer_idx].ObjData.ox0;
                    object_origin_y = currentObjCell.MemoryObjectList[sub_layer_idx].ObjData.oy0;
                    foundthisturn = currentObjCell.MemoryObjectList[sub_layer_idx].FoundThisTurn;
                }
                else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
                {
                    otmp_round = currentObjCell.FloorObjectList[sub_layer_idx];
                    signed_glyph = currentObjCell.FloorObjectList[sub_layer_idx].ObjData.gui_glyph;
                    obj_height = currentObjCell.FloorObjectList[sub_layer_idx].TileHeight;
                    object_origin_x = currentObjCell.FloorObjectList[sub_layer_idx].ObjData.ox0;
                    object_origin_y = currentObjCell.FloorObjectList[sub_layer_idx].ObjData.oy0;
                    foundthisturn = currentObjCell.FloorObjectList[sub_layer_idx].FoundThisTurn;
                }
                else
                {
                    unsafe
                    {
                        signed_glyph = currentLayerInfo.layer_gui_glyphs[layer_idx];
                    }
                }
            }
            else if (layer_idx == (int)layer_types.LAYER_COVER_OBJECT)
            {
                if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_MEMORY) != 0)
                {
                    otmp_round = currentObjCell.CoverMemoryObjectList[sub_layer_idx];
                    signed_glyph = currentObjCell.CoverMemoryObjectList[sub_layer_idx].ObjData.gui_glyph;
                    obj_height = currentObjCell.CoverMemoryObjectList[sub_layer_idx].TileHeight;
                    object_origin_x = currentObjCell.CoverMemoryObjectList[sub_layer_idx].ObjData.ox0;
                    object_origin_y = currentObjCell.CoverMemoryObjectList[sub_layer_idx].ObjData.oy0;
                }
                else if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
                {
                    otmp_round = currentObjCell.CoverFloorObjectList[sub_layer_idx];
                    signed_glyph = currentObjCell.CoverFloorObjectList[sub_layer_idx].ObjData.gui_glyph;
                    obj_height = currentObjCell.CoverFloorObjectList[sub_layer_idx].TileHeight;
                    object_origin_x = currentObjCell.CoverFloorObjectList[sub_layer_idx].ObjData.ox0;
                    object_origin_y = currentObjCell.CoverFloorObjectList[sub_layer_idx].ObjData.oy0;
                }
                else
                {
                    unsafe
                    {
                        signed_glyph = currentLayerInfo.layer_gui_glyphs[layer_idx];
                    }
                }
            }
            else if (source_dir_idx > 0)
            {
                switch ((source_dir_idx - 1) % GHConstants.NUM_ZAP_SOURCE_BASE_DIRS + 1)
                {
                    case 1:
                        adj_x = mapx + 1;
                        adj_y = mapy + 1;
                        break;
                    case 2:
                        adj_x = mapx;
                        adj_y = mapy + 1;
                        break;
                    case 3:
                        adj_x = mapx - 1;
                        adj_y = mapy + 1;
                        break;
                    case 4:
                        adj_x = mapx - 1;
                        adj_y = mapy;
                        break;
                    case 5:
                        adj_x = mapx - 1;
                        adj_y = mapy - 1;
                        break;
                    case 6:
                        adj_x = mapx;
                        adj_y = mapy - 1;
                        break;
                    case 7:
                        adj_x = mapx + 1;
                        adj_y = mapy - 1;
                        break;
                    case 8:
                        adj_x = mapx + 1;
                        adj_y = mapy;
                        break;
                    default:
                        break;

                }

                switch (layer_idx)
                {
                    case (int)layer_types.LAYER_ZAP:
                        {
                            int adjacent_zap_glyph;
                            unsafe
                            {
                                adjacent_zap_glyph = currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_ZAP];
                            }
                            ulong adjacent_layer_flags = (ulong)currentLayerInfo.layer_flags;

                            if (adjacent_zap_glyph == GHApp.NoGlyph) // || !glyph_is_zap(adjacent_zap_glyph))
                                signed_glyph = GHApp.NoGlyph;
                            else
                                signed_glyph = _gnollHackService.ZapGlyphToCornerGlyph(adjacent_zap_glyph, adjacent_layer_flags, source_dir_idx);
                            break;
                        }
                    case (int)layer_types.LAYER_MONSTER:
                        {
                            /* Worm */
                            uint worm_id_stored = currentLayerInfo.m_id;
                            if (worm_id_stored == 0)
                                return false;

                            bool is_tailed_long_worm = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_LONG_WORM_WITH_TAIL) != 0;
                            bool is_long_worm_tail = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_LONG_WORM_TAIL) != 0;
                            bool is_adj_worm_tail = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_TAIL) != 0;
                            bool is_adj_worm_seen = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_SEEN) != 0;
                            bool worm = !is_adj_worm_tail ? false : is_adj_worm_seen ? (worm_id_stored > 0 ? true : false) : true;
                            signed_glyph = GHApp.NoGlyph;

                            if (worm && (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_SEEN) != 0
                                && ((
                                currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0
                                || is_adj_worm_seen || (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_SEEN) != 0))
                            {
                                if (is_tailed_long_worm && !is_adj_worm_tail)
                                {
                                    signed_glyph = GHApp.NoGlyph;
                                }
                                else if (is_long_worm_tail || (is_tailed_long_worm && is_adj_worm_tail))
                                {
                                    int signed_main_glyph;
                                    unsafe
                                    {
                                        signed_main_glyph = currentLayerInfo.layer_gui_glyphs[layer_idx];
                                    }
                                    int main_glyph = Math.Abs(signed_main_glyph);
                                    //int tile_animation_index = _gnollHackService.GetTileAnimationIndexFromGlyph(main_glyph);
                                    int main_tile = GHApp.Glyph2Tile[main_glyph];
                                    int wormautodraw = GHApp.Tile2Autodraw[main_tile];
                                    int base_source_glyph = GHApp.NoGlyph;
                                    if (wormautodraw > 0)
                                    {
                                        base_source_glyph = GHApp._autodraws[wormautodraw].source_glyph4;
                                    }

                                    int wdir = currentLayerInfo.wsegdir;
                                    int tilenum = -1;
                                    if (wdir % 2 == 1)
                                    {
                                        switch (source_dir_idx)
                                        {
                                            case 2:
                                                if (wdir == 7)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_UP_GOING_DOWN_LEFT;
                                                    tilenum = 1; //GENERAL_TILE_WORM_IS_DOWN_GOING_UP_LEFT;
                                                    manual_vflip = true;
                                                }
                                                else if (wdir == 5)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_UP_GOING_DOWN_RIGHT;
                                                    tilenum = 3; // GENERAL_TILE_WORM_IS_UP_GOING_DOWN_RIGHT;
                                                    manual_hflip = false;
                                                    manual_vflip = false;
                                                }
                                                break;
                                            case 4:
                                                if (wdir == 1)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_RIGHT_GOING_UP_LEFT;
                                                    tilenum = 0;  //GENERAL_TILE_WORM_IS_RIGHT_GOING_UP_LEFT;
                                                    manual_hflip = false;
                                                    manual_vflip = false;
                                                }
                                                else if (wdir == 7)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_RIGHT_GOING_DOWN_LEFT;
                                                    tilenum = 0; // GENERAL_TILE_WORM_IS_RIGHT_GOING_UP_LEFT;
                                                    manual_hflip = false;
                                                    manual_vflip = true;
                                                }
                                                break;
                                            case 6:
                                                if (wdir == 1)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_DOWN_GOING_UP_LEFT;
                                                    tilenum = 1; // GENERAL_TILE_WORM_IS_DOWN_GOING_UP_LEFT;
                                                    manual_hflip = false;
                                                    manual_vflip = false;
                                                }
                                                else if (wdir == 3)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_DOWN_GOING_UP_RIGHT;
                                                    tilenum = 3; // GENERAL_TILE_WORM_IS_UP_GOING_DOWN_RIGHT;
                                                    manual_hflip = false;
                                                    manual_vflip = true;
                                                }
                                                break;
                                            case 8:
                                                if (wdir == 3)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_LEFT_GOING_UP_RIGHT;
                                                    tilenum = 2; // GENERAL_TILE_WORM_IS_LEFT_GOING_DOWN_RIGHT;
                                                    manual_hflip = false;
                                                    manual_vflip = true;
                                                }
                                                else if (wdir == 5)
                                                {
                                                    //tilenum = GENERAL_TILE_WORM_IS_LEFT_GOING_DOWN_RIGHT;
                                                    tilenum = 2; // GENERAL_TILE_WORM_IS_LEFT_GOING_DOWN_RIGHT;
                                                    manual_hflip = false;
                                                    manual_vflip = false;
                                                }
                                                break;
                                            default:
                                                break;
                                        }
                                        if (tilenum > -1)
                                            signed_glyph = tilenum + base_source_glyph;
                                    }
                                }
                            }
                            break;
                        }
                    case (int)layer_types.LAYER_CHAIN:
                        {
                            /* Chain */
                            if ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_O_CHAIN) != 0)
                            {
                                signed_glyph = (source_dir_idx / 2 - 1) + (int)general_tile_types.GENERAL_TILE_CHAIN_IS_UP + GHApp.GeneralTileOff;
                            }
                            else
                                signed_glyph = GHApp.NoGlyph;
                            break;
                        }
                }
            }
            else
            {
                int used_layer_idx = layer_idx;
                if (layer_idx == (int)layer_types.MAX_LAYERS)
                    used_layer_idx = (int)layer_types.LAYER_MONSTER;
                unsafe
                {
                    signed_glyph = currentLayerInfo.layer_gui_glyphs[used_layer_idx];
                }
            }

            if (signed_glyph == GHApp.NoGlyph)
                return false;

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float GetScaledYHeightChange(int layer_idx, int sub_layer_idx, int sub_layer_cnt, float height, int monster_height, int feature_doodad_height, float targetscale, bool is_monster_like_layer, bool tileflag_halfsize, ObjectDataItem otmp_round)
        {
            float scaled_y_height_change = 0;
            if ((!tileflag_halfsize || monster_height > 0) && is_monster_like_layer)
            {
                scaled_y_height_change = (float)-monster_height * height / (float)GHConstants.TileHeight;
                if (monster_height < 0)
                    scaled_y_height_change -= GHConstants.PIT_BOTTOM_BORDER * targetscale;
            }
            else if (tileflag_halfsize && (layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT))
            {
                if(otmp_round != null && (otmp_round.OtypData.is_uball != 0 || otmp_round.OtypData.is_uchain != 0))
                    scaled_y_height_change = 0;
                else
                    scaled_y_height_change = (float)(-(sub_layer_cnt - 1 - sub_layer_idx) * GHConstants.OBJECT_PILE_HEIGHT_DIFFERENCE - GHConstants.OBJECT_PILE_START_HEIGHT) * targetscale;
            }
            else if (feature_doodad_height != 0 && layer_idx == (int)layer_types.LAYER_FEATURE_DOODAD)
            {
                scaled_y_height_change = (float)-feature_doodad_height * height / (float)GHConstants.TileHeight;
            }
            return scaled_y_height_change;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GetFlips(int signed_glyph, bool manual_hflip, bool manual_vflip, ref bool hflip_glyph, ref bool vflip_glyph)
        {
            int glyph = Math.Abs(signed_glyph);
            /* Tile flips */
            bool tileflag_hflip = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FLIP_HORIZONTALLY) != 0;
            bool tileflag_vflip = (GHApp.GlyphTileFlags[glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FLIP_VERTICALLY) != 0;

            /* Base flips */
            bool hflip = (signed_glyph < 0);

            /* Final glyph flips */
            if ((hflip != tileflag_hflip) != manual_hflip) /* XOR */
                hflip_glyph = true;
            else
                hflip_glyph = false;

            if (tileflag_vflip != manual_vflip) /* XOR */
                vflip_glyph = true;
            else
                vflip_glyph = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void CheckShowingDetection(bool showing_detection, ref short obj_height, ref bool tileflag_floortile, ref bool tileflag_height_is_clipping)
        {
            if (showing_detection)
            {
                obj_height = 0;
                tileflag_floortile = false;
                tileflag_height_is_clipping = false;
            }
        }

        SKColor _dustColor = new SKColor(64, 64, 64, 127);
        SKColor _engraveOutlineColor = new SKColor(96, 96, 96, 63);
        SKColor _engraveFillColor = new SKColor(64, 64, 64, 191);
        SKColor _burnOutlineColor = SKColors.Black.WithAlpha(63);
        SKColor _burnFillColor = SKColors.Black.WithAlpha(191);
        SKColor _bloodOutlineColor = SKColors.Red.WithAlpha(63);
        SKColor _bloodFillColor = SKColors.Red.WithAlpha(191);
        SKColor _headStoneFillColor = new SKColor(96, 96, 96, 191);
        SKColor _headStoneOutlineColor = new SKColor(160, 160, 160, 191);
        SKColor _signPostFillColor = SKColors.Brown.WithAlpha(191);
        SKColor _signPostOutlineColor = SKColors.SandyBrown.WithAlpha(191);
        SKColor _magicShineOutlineColor = SKColors.Cyan;
        float[] _shineAnimation = new float[]
        {
            0.0f,
            0.0f,
            0.0f,
            0.0f,
            0.0025f,
            0.005f,
            0.0075f,
            0.01f,
            0.0125f,
            0.015f,
            0.0175f,
            0.02f,
            0.0275f,
            0.035f,
            0.0425f,
            0.05f,
            0.0625f,
            0.0750f,
            0.0875f,
            0.1f,
            0.125f,
            0.15f,
            0.175f,
            0.2f,
            0.225f,
            0.25f,
            0.275f,
            0.3f,
            0.325f,
            0.35f,
            0.375f,
            0.4f,
            0.425f,
            0.45f,
            0.475f,
            0.5f,
            0.525f,
            0.55f,
            0.575f,
            0.6f,
            0.625f,
            0.65f,
            0.675f,
            0.7f,
            0.725f,
            0.75f,
            0.775f,
            0.8f,
            0.825f,
            0.875f,
            0.875f,
            0.9f,
            0.9125f,
            0.925f,
            0.9375f,
            0.95f,
            0.9575f,
            0.965f,
            0.9725f,
            0.98f,
            0.9825f,
            0.985f,
            0.9875f,
            0.99f,
            0.9925f,
            0.995f,
            0.9975f,
            1.0f,
            0.9975f,
            0.995f,
            0.9925f,
            0.99f,
            0.9875f,
            0.985f,
            0.9825f,
            0.98f,
            0.9725f,
            0.965f,
            0.9575f,
            0.95f,
            0.9375f,
            0.925f,
            0.9125f,
            0.9f,
            0.875f,
            0.875f,
            0.825f,
            0.8f,
            0.775f,
            0.775f,
            0.725f,
            0.7f,
            0.675f,
            0.675f,
            0.625f,
            0.6f,
            0.575f,
            0.575f,
            0.525f,
            0.5f,
            0.475f,
            0.475f,
            0.425f,
            0.4f,
            0.375f,
            0.375f,
            0.325f,
            0.3f,
            0.275f,
            0.275f,
            0.225f,
            0.2f,
            0.175f,
            0.175f,
            0.125f,
            0.1f,
            0.0875f,
            0.0750f,
            0.0625f,
            0.05f,
            0.0425f,
            0.035f,
            0.0275f,
            0.02f,
            0.0175f,
            0.015f,
            0.0125f,
            0.01f,
            0.0075f,
            0.005f,
            0.0025f,
            0.0f,
            0.0f,
            0.0f,
            0.0f,
        };

        void DrawEngraving(SKCanvas canvas, GHSkiaFontPaint textPaint, ref MapData currentCell, int mapx, int mapy, float offsetX, float offsetY, float usedOffsetX, float usedOffsetY, float mapFontAscent,
            float width, float height, long generalcountervalue)
        {
            ref EngravingInfo engraving = ref currentCell.Engraving;
            /* Skip drawing certain engravings */
            switch (engraving.EngrType)
            {
                case (int)EngravingType.ENGR_HEADSTONE:
                case (int)EngravingType.ENGR_SIGNPOST:
                    return;
                default:
                    break;
            }

            /* Draw engraving */
            if (engraving.Text != null && engraving.Text != "" && engraving.RowSplit != null)
            {
                int len = engraving.Text.Length;
                SKColor oldcolor = textPaint.Color;
                SKTypeface oldtypeface = textPaint.Typeface;
                float oldtextsize = textPaint.TextSize;
                textPaint.TextSize = 10;
                if ((engraving.GeneralFlags & 1) != 0)
                    textPaint.Typeface = GHApp.EndorTypeface;
                else
                    textPaint.Typeface = GHApp.EndorTypeface;

                SKColor outlineColor = SKColors.Black;
                SKColor fillColor = SKColors.Black;
                bool hasOutline = false;
                switch (engraving.EngrType)
                {
                    case (int)EngravingType.DUST:
                        fillColor = _dustColor;
                        break;
                    case (int)EngravingType.ENGRAVE:
                        hasOutline = true;
                        fillColor = _engraveFillColor;
                        outlineColor = _engraveOutlineColor;
                        break;
                    case (int)EngravingType.BURN:
                        hasOutline = true;
                        fillColor = _burnFillColor;
                        outlineColor = _burnOutlineColor;
                        break;
                    case (int)EngravingType.ENGR_BLOOD:
                        hasOutline = true;
                        fillColor = _bloodFillColor;
                        outlineColor = _bloodOutlineColor;
                        break;
                    case (int)EngravingType.ENGR_HEADSTONE:
                        hasOutline = true;
                        fillColor = _headStoneFillColor;
                        outlineColor = _headStoneOutlineColor;
                        break;
                    case (int)EngravingType.ENGR_SIGNPOST:
                        hasOutline = true;
                        fillColor = _signPostFillColor;
                        outlineColor = _signPostOutlineColor;
                        break;
                    default:
                        textPaint.Color = SKColors.Black;
                        break;
                }

                float atwidth = textPaint.MeasureText("A");
                if (atwidth > 0)
                {
                    float wpadding = width / 32;
                    float stwidth = atwidth * 4;
                    int rowcnt = engraving.RowSplit.Length;
                    float rscale = (width - 2 * wpadding) / stwidth;
                    float prerowheight = textPaint.FontSpacing * rscale;
                    float rowhscale = prerowheight * rowcnt > height ? height / Math.Max(0.01f, prerowheight * rowcnt) : 1.0f;
                    float rowheight = prerowheight * rowhscale;
                    for (int rowidx = 0, num_s = engraving.RowSplit.Length; rowidx < num_s; rowidx++)
                    {
                        string str = engraving.RowSplit[rowidx];
                        textPaint.TextSize = 10;
                        float twidth = textPaint.MeasureText(str);
                        float usedtwidth = twidth > stwidth ? twidth : stwidth;
                        if (usedtwidth == 0f)
                            usedtwidth = 1f;
                        float tscale = rowhscale * (width - 2 * wpadding) / usedtwidth;
                        textPaint.TextSize = tscale * 10;
                        float act_text_width = twidth * tscale;
                        float tx = offsetX + usedOffsetX + width * (float)mapx + wpadding + (width - act_text_width) / 2;
                        float ty = offsetY + usedOffsetY + height * (float)mapy + mapFontAscent - textPaint.FontMetrics.Ascent
                            + (height - rowheight * rowcnt) / 2 + rowidx * rowheight + (rowheight - textPaint.FontSpacing) / 2;
                        textPaint.Style = SKPaintStyle.Fill;
                        textPaint.Color = fillColor;
                        //canvas.DrawText(str, tx, ty, textPaint);
                        textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        if (hasOutline)
                        {
                            textPaint.Style = SKPaintStyle.Stroke;
                            textPaint.Color = outlineColor;
                            textPaint.StrokeWidth = textPaint.TextSize / 5;
                            //canvas.DrawText(str, tx, ty, textPaint);
                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        }
                        if ((engraving.GeneralFlags & 1) != 0)
                        {
                            textPaint.Style = SKPaintStyle.Fill;
                            int alen = _shineAnimation.Length;
                            textPaint.Color = _magicShineOutlineColor.WithAlpha((byte)(_shineAnimation[generalcountervalue % alen] * 255));
                            //canvas.DrawText(str, tx, ty, textPaint);
                            textPaint.DrawTextOnCanvas(canvas, str, tx, ty);
                        }
                    }
                }
                textPaint.Color = oldcolor;
                textPaint.Typeface = oldtypeface;
                textPaint.TextSize = oldtextsize;
                textPaint.Style = SKPaintStyle.Fill;
            }
        }

        /* Main-counter frames per millisecond of a run step: the map frame rate, sped up by the replay speed */
        private float GetRunStepFramesPerMs(int mapRefreshRate)
        {
            double framesPerMs = (double)UIUtils.GetMainCanvasAnimationFrequency(mapRefreshRate) / 1000.0;
            if (PlayingReplay)
            {
                double replaySpeed = GHApp.ReplaySpeed;
                if (replaySpeed > 0)
                    framesPerMs /= replaySpeed;
            }
            return (float)framesPerMs;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GetBaseMoveOffsets(int mapx, int mapy, sbyte monster_origin_x, sbyte monster_origin_y, float width, float height, long maincounterdiff, float moveFrames, ref float base_move_offset_x, ref float base_move_offset_y)
        {
            int movediffx = (int)monster_origin_x - mapx;
            int movediffy = (int)monster_origin_y - mapy;
            if (GHUtils.isok(monster_origin_x, monster_origin_y)
                && (movediffx != 0 || movediffy != 0)
                && maincounterdiff >= 0 && maincounterdiff < moveFrames && moveFrames > 0)
            {
                float remaining = (moveFrames - (float)maincounterdiff) / moveFrames;
                base_move_offset_x = width * (float)movediffx * remaining;
                base_move_offset_y = height * (float)movediffy * remaining;
            }

        }

        //private float[] _foundAnimationNormal = { 10f, 20f, 30f, 40f, 45f, 50f, 55f, 57.5f, 60f, 57.5f, 55f, 50f, 45f, 40f, 30f, 20f, 10f, 0f };
        //private float[] _foundAnimationHigh = { 10f, 20f, 30f, 40f, 50f, 60f, 70f, 80f, 88f, 96f, 102f, 108f, 114f, 118f, 120f, 118f, 114f, 108f, 102f, 96f, 88f, 80f, 70f, 60f, 50f, 40f, 30f, 20f, 10f, 0f };
        private float[] _foundAnimationFactor = { 0.10f, 0.20f, 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.80f, 0.88f, 0.94f, 0.98f, 1.0f, 0.98f, 0.94f, 0.88f, 0.80f, 0.70f, 0.60f, 0.50f, 0.40f, 0.30f, 0.20f, 0.10f, 0f };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void GetObjectMoveOffsets(int mapx, int mapy, ref MapData currentCell, ref LayerInfo currentLayerInfo, sbyte object_origin_x, sbyte object_origin_y, float width, float height, long objectcounterdiff, float moveFrames, long generalcounterdiff, bool foundthisturn, int sub_layer_idx, int sub_layer_cnt, float targetscale, bool loc_is_you, float obj_height, ObjectDataItem otmp_round, ref float object_move_offset_x, ref float object_move_offset_y)
        {
            if(GHUtils.isok(object_origin_x, object_origin_y))
            {
                int objectmovediffx = (int)object_origin_x - mapx;
                int objectmovediffy = (int)object_origin_y - mapy;

                if (objectmovediffx != 0 || objectmovediffy != 0)
                {
                    bool use_objcounter = otmp_round == null || (otmp_round.ObjData.o_id > 0 && otmp_round.ObjData.o_id == currentLayerInfo.o_id);
                    long usedcounterdiff = use_objcounter ? objectcounterdiff : generalcounterdiff;
                    if (usedcounterdiff >= 0 && usedcounterdiff < moveFrames && moveFrames > 0)
                    {
                        float remaining = (moveFrames - (float)usedcounterdiff) / moveFrames;
                        object_move_offset_x = width * (float)objectmovediffx * remaining;
                        object_move_offset_y = height * (float)objectmovediffy * remaining;
                    }
                }
            }
            if (foundthisturn)
            {
                long usedcounterdiff = generalcounterdiff - 3L * sub_layer_idx;
                float usedobjheight = obj_height == 0 ? GHConstants.TileHeight / 2 : obj_height;
                float highestpoint = (loc_is_you ? 1.5f : 1.0f) * GHConstants.TileHeight - usedobjheight - (sub_layer_cnt - 1 - sub_layer_idx) * GHConstants.OBJECT_PILE_HEIGHT_DIFFERENCE - GHConstants.OBJECT_PILE_START_HEIGHT;
                if (usedcounterdiff >= 0 && usedcounterdiff < _foundAnimationFactor.Length)
                    object_move_offset_y -= highestpoint * _foundAnimationFactor[usedcounterdiff] * targetscale;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int GetTileFromAnimation(GHAnimationTimerList localTimers, int ntile, int glyph, int mapx, int mapy, ref MapData currentCell, ref LayerInfo currentLayerInfo, int layer_idx, long generalcountervalue, bool is_monster_or_shadow_layer,
            ref int anim_frame_idx, ref int main_tile_idx, ref int autodraw)
        {
            sbyte mapAnimated = 0;
            int tile_animation_idx = _gnollHackService.GetTileAnimationIndexFromGlyph(glyph);
            bool is_dropping_piercer = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_DROPPING_PIERCER) != 0;
            if (localTimers.u_action_animation_counter_on && is_monster_or_shadow_layer && ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0))
                ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY, localTimers.u_action_animation_counter, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
            else if (localTimers.m_action_animation_counter_on && ((!is_dropping_piercer && is_monster_or_shadow_layer) || (is_dropping_piercer && layer_idx == (int)layer_types.LAYER_MISSILE)) && localTimers.m_action_animation_x == mapx && localTimers.m_action_animation_y == mapy)
                ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY, localTimers.m_action_animation_counter, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
            else if (_gnollHackService.GlyphIsExplosion(glyph))
                ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY, localTimers.explosion_animation_counter, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
            else if (_gnollHackService.GlyphIsZap(glyph))
            {
                for (int zap_anim_idx = 0; zap_anim_idx < GHConstants.MaxPlayedZapAnimations; zap_anim_idx++)
                {
                    if (localTimers.zap_animation_counter_on[zap_anim_idx]
                        && mapx == localTimers.zap_animation_x[zap_anim_idx]
                        && mapy == localTimers.zap_animation_y[zap_anim_idx])
                    {
                        ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY, localTimers.zap_animation_counter[zap_anim_idx], out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
                        break;
                    }
                }
            }
            else
            {
                /* Check for special effect animations */
                bool spef_found = false;
                for (int spef_idx = 0; spef_idx < GHConstants.MaxPlayedSpecialEffects; spef_idx++)
                {
                    if (localTimers.special_effect_animation_counter_on[spef_idx]
                        && layer_idx == (int)localTimers.spef_action_animation_layer[spef_idx]
                        && mapx == localTimers.spef_action_animation_x[spef_idx]
                        && mapy == localTimers.spef_action_animation_y[spef_idx])
                    {
                        ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_PLAYED_SEPARATELY, localTimers.special_effect_animation_counter[spef_idx], out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
                        spef_found = true;
                        break;
                    }
                }

                /* Otherwise, normal animation check */
                if (!spef_found)
                    ntile = _gnollHackService.GetAnimatedTile(ntile, tile_animation_idx, (int)animation_play_types.ANIMATION_PLAY_TYPE_ALWAYS, generalcountervalue, out anim_frame_idx, out main_tile_idx, out mapAnimated, ref autodraw);
            }
            return ntile;
        }

        private void GetMapOffsetsLocal(float canvaswidth, float canvasheight, float mapwidth, float mapheight, float width, float height, out float offsetX, out float offsetY, out float usedOffsetX, out float usedOffsetY, bool zoomMiniMode)
        {
            offsetX = (canvaswidth - mapwidth) / 2;
            offsetY = (canvasheight - mapheight) / 2;
            usedOffsetX = _localMapOffsetX;
            usedOffsetY = _localMapOffsetY;

            if (zoomMiniMode)
            {
                usedOffsetX = _localMapMiniOffsetX;
                usedOffsetY = _localMapMiniOffsetY;
            }
            else
            {
                if (_localClipX > 0 && (mapwidth > canvaswidth || mapheight > canvasheight))
                {
                    offsetX -= (_localClipX - (GHConstants.MapCols - 1) / 2) * width;
                    offsetY -= (_localClipY - GHConstants.MapRows / 2) * height;
                }
            }
        }

        private void GetMapOffsets(float canvaswidth, float canvasheight, float mapwidth, float mapheight, float width, float height, out float offsetX, out float offsetY, out float usedOffsetX, out float usedOffsetY)
        {
            offsetX = (canvaswidth - mapwidth) / 2;
            offsetY = (canvasheight - mapheight) / 2;
            lock (_mapOffsetLock)
            {
                usedOffsetX = _mapOffsetX;
                usedOffsetY = _mapOffsetY;
            }
            if (ZoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    usedOffsetX = _mapMiniOffsetX;
                    usedOffsetY = _mapMiniOffsetY;
                }
            }
            else
            {
                lock (_clipLock)
                {
                    if (_clipX > 0 && (mapwidth > canvaswidth || mapheight > canvasheight))
                    {
                        offsetX -= (_clipX - (GHConstants.MapCols - 1) / 2) * width;
                        offsetY -= (_clipY - GHConstants.MapRows / 2) * height;
                    }
                }
            }
        }

        private readonly string[] _attributeStrings = new string[6] { "Strength:", "Dexterity:", "Constitution:", "Intelligence:", "Wisdom:", "Charisma:" };

        private static readonly SKPath _warningTrianglePath = CreateWarningTrianglePath();

        private readonly object _savedCanvasLock = new object();
        private float _savedCanvasWidth = 0;
        private float _savedCanvasHeight = 0;

        private readonly SKColor[] _gridColorArray = new SKColor[21]
        {
            SKColors.Black,
            SKColors.Black.WithAlpha((255 * 5) / 100),
            SKColors.Black.WithAlpha((255 * 10) / 100),
            SKColors.Black.WithAlpha((255 * 15) / 100),
            SKColors.Black.WithAlpha((255 * 20) / 100),
            SKColors.Black.WithAlpha((255 * 25) / 100),
            SKColors.Black.WithAlpha((255 * 30) / 100),
            SKColors.Black.WithAlpha((255 * 35) / 100),
            SKColors.Black.WithAlpha((255 * 40) / 100),
            SKColors.Black.WithAlpha((255 * 45) / 100),
            SKColors.Black.WithAlpha((255 * 50) / 100),
            SKColors.Black.WithAlpha((255 * 55) / 100),
            SKColors.Black.WithAlpha((255 * 60) / 100),
            SKColors.Black.WithAlpha((255 * 65) / 100),
            SKColors.Black.WithAlpha((255 * 70) / 100),
            SKColors.Black.WithAlpha((255 * 75) / 100),
            SKColors.Black.WithAlpha((255 * 80) / 100),
            SKColors.Black.WithAlpha((255 * 85) / 100),
            SKColors.Black.WithAlpha((255 * 90) / 100),
            SKColors.Black.WithAlpha((255 * 95) / 100),
            SKColors.Black,
        };

        private SKColorFilter[] _localDarkeningColorFilters = new SKColorFilter[101];
        private SKColorFilter[] _localCompositeLookColorFilters = new SKColorFilter[101];
        private SKColorFilter[] _localCompositeMapColorFilters = new SKColorFilter[101];
        private Dictionary<long, SKColorFilter> _localCompositeColorFiltersFallback = new Dictionary<long, SKColorFilter>();

        private void DrawExtendedStatusBar(SKCanvas canvas, GHSkiaFontPaint textPaint, float canvaswidth, float canvasheight, float inverse_canvas_scale, float statusBarSkiaHeight,
            double canvasViewWidth, double canvasViewHeight, double stdButtonWidth, double stdButtonHeight, double usedButtonRowStackHeight, bool usingGL, bool fixRects, bool fixFiltering,
            ref SKRect youRect)
        {
            ButtonGridStats btnGridSize = CalculateStoneButtonGridSize(canvasViewWidth, canvasViewHeight);

            float box_left = canvaswidth < canvasheight ? (btnGridSize.Buttons > 7 ? 2.25f : 1.25f) * inverse_canvas_scale * (float)stdButtonWidth :
                (btnGridSize.Columns * 1.125f) * inverse_canvas_scale * (float)stdButtonWidth;
            float box_right = canvaswidth - box_left;
            if (canvaswidth < canvasheight && box_right - box_left < GHConstants.StatusScreenWidthThresholdMultiplierPortrait * canvaswidth)
            {
                //if (btnGridSize.Buttons > 7)
                box_left = Math.Max((0.75f) * inverse_canvas_scale * (float)stdButtonWidth, box_right - GHConstants.StatusScreenWidthThresholdMultiplierPortrait * canvaswidth);
            }
            else if (box_right - box_left < GHConstants.StatusScreenWidthThresholdMultiplierLandscape * canvaswidth)
            {
                //if (btnGridSize.Columns > 3)
                //    box_left = (3.375f) * inverse_canvas_scale * (float)stdButtonWidth;
                //if (btnGridSize.Columns > 2 && box_right - box_left < GHConstants.StatusScreenWidthThresholdMultiplierLandscape * canvaswidth)
                //    box_left = (2.25f) * inverse_canvas_scale * (float)stdButtonWidth;
                //if (box_right - box_left < GHConstants.StatusScreenWidthThresholdMultiplierLandscape * canvaswidth)
                //    box_left = (1.50f) * inverse_canvas_scale * (float)stdButtonWidth;
                box_left = Math.Max((1.50f) * inverse_canvas_scale * (float)stdButtonWidth, box_right - GHConstants.StatusScreenWidthThresholdMultiplierLandscape * canvaswidth);
            }
            if (box_right < box_left)
                box_left = box_right;
            float box_top = canvaswidth < canvasheight ? statusBarSkiaHeight + 1.25f * inverse_canvas_scale * (float)stdButtonHeight :
                statusBarSkiaHeight + 0.25f * inverse_canvas_scale * (float)stdButtonHeight;
            float box_bottom = canvasheight - 1.25f * inverse_canvas_scale * (float)usedButtonRowStackHeight;
            if (box_bottom < box_top)
                box_bottom = box_top;

            /* Window Background */
            textPaint.Color = SKColors.Black;
            SKRect bkgrect = new SKRect(box_left, box_top, box_right, box_bottom);
            float youmargin = Math.Min((box_right - box_left), (box_bottom - box_top)) / 14;
            float yousize = Math.Min((box_right - box_left), (box_bottom - box_top)) / 8;
            float youtouchsize = Math.Min((box_right - box_left), (box_bottom - box_top)) / 6;
            float youtouchmargin = Math.Max(0, (youtouchsize - yousize) / 2);
            SKRect urect = new SKRect(box_right - youmargin - yousize, box_top + youmargin, box_right - youmargin, box_top + youmargin + yousize);
            SKRect utouchrect = new SKRect(urect.Left - youtouchmargin, urect.Top - youtouchmargin, urect.Right + youtouchmargin, urect.Bottom + youtouchmargin);

            youRect = utouchrect;
            //youRectDrawn = true;

            /* Background first */
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Color = SKColors.Black.WithAlpha(200);
            canvas.DrawRect(0, 0, canvaswidth, canvasheight, textPaint.Paint);
            textPaint.Color = SKColors.Black;
            canvas.DrawImage(GHApp.ScrollBitmap, bkgrect
#if GNH_MAUI
            , SKSamplingOptions.Default
#endif
            );
            canvas.DrawImage(GHApp.YouBitmap, urect
#if GNH_MAUI
            , SKSamplingOptions.Default
#endif
            );

            /* Then the status contents */
            textPaint.Style = SKPaintStyle.Fill;
            textPaint.Typeface = GHApp.UnderwoodTypeface;
            textPaint.Color = SKColors.Black;
            textPaint.TextSize = 36;

            float twidth = textPaint.MeasureText("Strength");
            float theight = textPaint.FontSpacing;
            if (twidth == 0f)
                twidth = 1f;
            if (theight == 0f)
                theight = 1f;
            float tscale_one_column = Math.Max(0.1f, Math.Min((bkgrect.Width * (1 - 2f / 12.6f) / 4) / twidth, (bkgrect.Height * (1 - 2f / 8.5f) / 22) / theight));
            float tscale_two_columns = Math.Max(0.1f, Math.Min((bkgrect.Width * (1 - 2f / 12.6f) / 4) / twidth, (bkgrect.Height * (1 - 2f / 8.5f) / 19) / theight));
            //float strwidth_one_column = twidth * tscale_one_column;
            float strwidth_two_columns = twidth * tscale_two_columns;
            //float indentation_one_column = strwidth_one_column * 20f / 8f;
            float indentation_two_columns = strwidth_two_columns * 20f / 8f;
            bool use_two_columns = bkgrect.Width - bkgrect.Width * 2f / 12.6f >= indentation_two_columns * 2.5f;

            float tscale = use_two_columns ? tscale_two_columns : tscale_one_column;
            float basefontsize = textPaint.TextSize * tscale;
            textPaint.TextSize = basefontsize;
            float strwidth = twidth * tscale;
            float indentation = strwidth * 20f / 8f;

            float tx;
            float ty = bkgrect.Top + bkgrect.Height / 8.5f - textPaint.FontMetrics.Ascent;
            string valtext, valtext2;
            float base_ty = ty;
            float box_bottom_draw_threshold = box_bottom - bkgrect.Height / 8.5f;
            float box_top_draw_threshold = box_top + bkgrect.Height / 8.5f;
            float icon_height = textPaint.FontSpacing * 0.85f;
            float icon_max_width = icon_height * 2f;
            float icon_base_left = bkgrect.Left - icon_max_width; //bkgrect.Right - bkgrect.Width * 1f / 12.6f - icon_max_width
            float icon_tx = icon_base_left;
            float icon_ty;
            icon_ty = ty + textPaint.FontMetrics.Ascent + (textPaint.FontSpacing - icon_height) / 2;
            float icon_width = icon_height;
            SKRect icon_rect;
            int valcolor = (int)NhColor.CLR_WHITE;

            valtext = "";
            if (_localStatusFields[(int)NhStatusFields.BL_TITLE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_TITLE].Text != null)
            {
                valtext = _localStatusFields[(int)NhStatusFields.BL_TITLE].Text.Trim();
            }
            if (valtext != "")
            {
                textPaint.Typeface = GHApp.ImmortalTypeface;
                textPaint.TextSize = basefontsize * 1.1f;
                tx = (bkgrect.Left + bkgrect.Right) / 2;
                //textPaint.TextAlign = SKTextAlign.Center;
                textPaint.DrawTextOnCanvas(canvas, valtext, tx, ty, SKTextAlign.Center);
                //textPaint.TextAlign = SKTextAlign.Left;
                textPaint.Typeface = GHApp.UnderwoodTypeface;
                textPaint.TextSize = basefontsize;
                ty += textPaint.FontSpacing;
                box_top_draw_threshold = ty;
                ty += textPaint.FontSpacing * 0.5f;
            }

            canvas.Save();
            try
            {
                tx = bkgrect.Left + bkgrect.Width / 12.6f;

                SKRect cliprect = new SKRect(0, ty + textPaint.FontMetrics.Ascent, canvaswidth, bkgrect.Bottom - bkgrect.Height / 8.5f);
                // WORKAROUND(WA-SKIASHARP-0006): ClipRect sometimes malfunctions on iOS SKGLView
                //canvas.ClipRect(cliprect); // Note this ClipRect sometimes malfunctions on iOS with SKGLView

                //lock (_statusOffsetLock)
                {
                    ty += _localStatusOffsetY;
                    _localStatusClipBottom = cliprect.Bottom;
                    _localStatusLargestBottom = 0;
                }
                base_ty = ty;
                box_bottom_draw_threshold = _localStatusClipBottom;

                for (int i = 0; i < 6; i++)
                {
                    valtext = "";
                    if (_localStatusFields[(int)NhStatusFields.BL_STR + i].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_STR + i].Text != null)
                    {
                        valtext = _localStatusFields[(int)NhStatusFields.BL_STR + i].Text;
                        valcolor = _localStatusFields[(int)NhStatusFields.BL_STR + i].Color;
                    }
                    if (valtext != "")
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                        if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                        {
                            string printtext = _attributeStrings[i];
                            textPaint.DrawTextOnCanvas(canvas, printtext, tx, ty);
                            textPaint.Color = UIUtils.NHColor2SKColorCore(valcolor, 0, true, false);
                            textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                            textPaint.Color = SKColors.Black;
                            SKImage statIcon = GetStatIcon(i);
                            icon_width = icon_height * (float)statIcon.Width / (float)statIcon.Height;
                            icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                            icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                            icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                            canvas.DrawImage(statIcon, icon_rect
#if GNH_MAUI
                            , SKSamplingOptions.Default
#endif
                            );
                        }
                        ty += textPaint.FontSpacing;
                    }
                }
                ty += textPaint.FontSpacing * 0.5f;

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_XP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_XP].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_XP].Text;
                }
                if (valtext != "")
                {
                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Level:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusXPLevelBitmap.Width / (float)Math.Max(1, GHApp._statusXPLevelBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusXPLevelBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_EXP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_EXP].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_EXP].Text;
                }
                if (valtext != "")
                {
                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Experience:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusXPPointsBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_HD].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_HD].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_HD].Text;
                }
                if (valtext != "")
                {
                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Hit dice:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusHDBitmap.Width / (float)Math.Max(1, GHApp._statusHDBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusHDBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_ALIGN].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_ALIGN].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_ALIGN].Text;
                }
                if (valtext != "")
                {
                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Alignment:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GetAlignmentIcon(valtext), icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_SCORE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_SCORE].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_SCORE].Text;
                }
                if (valtext != "")
                {
                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Score:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusScoreBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                ty += textPaint.FontSpacing * 0.5f;

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_AC].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_AC].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_AC].Text;
                }
                if (valtext != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Armor class:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusACBitmap.Width / (float)Math.Max(1, GHApp._statusACBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusACBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                valtext2 = "";
                if (_localStatusFields[(int)NhStatusFields.BL_MC_LVL].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MC_LVL].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_MC_LVL].Text;
                }
                if (_localStatusFields[(int)NhStatusFields.BL_MC_PCT].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MC_PCT].Text != null)
                {
                    valtext2 = _localStatusFields[(int)NhStatusFields.BL_MC_PCT].Text;
                }
                if (valtext != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Magic cancellation:", tx, ty);
                        string printtext = valtext2 != "" ? valtext + "/" + valtext2 + "%" : valtext;
                        textPaint.DrawTextOnCanvas(canvas, printtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusMCBitmap.Width / (float)Math.Max(1, GHApp._statusMCBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusMCBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_MOVE].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_MOVE].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_MOVE].Text;
                }
                if (valtext != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Move:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusMoveBitmap.Width / (float)Math.Max(1, GHApp._statusMoveBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusMoveBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                valtext2 = "";
                string valtext3 = "";
                if (_localStatusFields[(int)NhStatusFields.BL_UWEP].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UWEP].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_UWEP].Text;
                }
                if (_localStatusFields[(int)NhStatusFields.BL_UWEP2].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UWEP2].Text != null)
                {
                    valtext2 = _localStatusFields[(int)NhStatusFields.BL_UWEP2].Text;
                }
                if (_localStatusFields[(int)NhStatusFields.BL_UQUIVER].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_UQUIVER].Text != null)
                {
                    valtext3 = _localStatusFields[(int)NhStatusFields.BL_UQUIVER].Text;
                }
                if (valtext != "" || valtext2 != "" || valtext3 != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Weapon style:", tx, ty);
                        string printtext = valtext;
                        if (valtext2 != "")
                            printtext += "/" + valtext2;
                        if (valtext3 != "")
                            printtext += "/" + valtext3;
                        textPaint.DrawTextOnCanvas(canvas, printtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusWeaponStyleBitmap.Width / (float)Math.Max(1, GHApp._statusWeaponStyleBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusWeaponStyleBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                ty += textPaint.FontSpacing * 0.5f;

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_GOLD].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_GOLD].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_GOLD].Text;
                }
                if (valtext != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        GHSubstring printtext = valtext.Length > 11 && valtext[0] == '\\' ? new GHSubstring(valtext, 11) : new GHSubstring(valtext);
                        textPaint.DrawTextOnCanvas(canvas, "Gold:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, printtext.Value, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusGoldBitmap.Width / (float)Math.Max(1, GHApp._statusGoldBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusGoldBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                valtext = "";
                if (_localStatusFields[(int)NhStatusFields.BL_TIME].IsEnabled && _localStatusFields[(int)NhStatusFields.BL_TIME].Text != null)
                {
                    valtext = _localStatusFields[(int)NhStatusFields.BL_TIME].Text;
                }
                if (valtext != "")
                {
                    //lock (_statusOffsetLock)
                    {
                        _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                    }
                    if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                    {
                        textPaint.DrawTextOnCanvas(canvas, "Turns:", tx, ty);
                        textPaint.DrawTextOnCanvas(canvas, valtext, tx + indentation, ty);
                        icon_width = icon_height * (float)GHApp._statusTurnsBitmap.Width / (float)Math.Max(1, GHApp._statusTurnsBitmap.Height);
                        icon_tx = icon_base_left + (icon_max_width - icon_width) / 2f;
                        icon_ty = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - icon_height) / 2;
                        icon_rect = new SKRect(icon_tx, icon_ty, icon_tx + icon_width, icon_ty + icon_height);
                        canvas.DrawImage(GHApp._statusTurnsBitmap, icon_rect
#if GNH_MAUI
                        , SKSamplingOptions.Default
#endif
                        );
                    }
                    ty += textPaint.FontSpacing;
                }

                ty += textPaint.FontSpacing * 0.5f;

                /* Condition, status and buff marks */
                if (use_two_columns)
                {
                    tx += indentation * 1.75f;
                    ty = base_ty;
                }

                float marksize = textPaint.FontSpacing * 0.85f;
                float markpadding = marksize / 4;
                if (_local_u_status_bits != 0)
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    foreach (int status_mark in _statusmarkorder)
                    {
                        ulong statusbit = 1UL << status_mark;
                        if ((_local_u_status_bits & statusbit) != 0)
                        {
                            string statusname = _status_names[status_mark];
                            int mglyph = (int)game_ui_tile_types.STATUS_MARKS + status_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                            int mtile = GHApp.Glyph2Tile[mglyph];
                            int sheet_idx = GHApp.TileSheetIdx(mtile);
                            //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                            //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                            int tile_x, tile_y;
                            GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                            int within_tile_x = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                            int within_tile_y = (status_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                            int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                            int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                            SKRect source_rt = new SKRect();
                            source_rt.Left = c_x;
                            source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                            source_rt.Top = c_y;
                            source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                            SKRect target_rt = new SKRect();
                            target_rt.Left = tx;
                            target_rt.Right = target_rt.Left + marksize;
                            target_rt.Top = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - marksize) / 2;
                            target_rt.Bottom = target_rt.Top + marksize;

                            if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                            {
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                );
                                textPaint.DrawTextOnCanvas(canvas, statusname, tx + marksize + markpadding, ty);
                            }
                            //lock (_statusOffsetLock)
                            {
                                _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                            }
                            ty += textPaint.FontSpacing;
                        }
                    }
                }

                if (_local_u_condition_bits != 0)
                {
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    for (int condition_mark = 0; condition_mark < (int)bl_conditions.NUM_BL_CONDITIONS; condition_mark++)
                    {
                        ulong conditionbit = 1UL << condition_mark;
                        if ((_local_u_condition_bits & conditionbit) != 0)
                        {
                            string conditionname = _condition_names[condition_mark];
                            int mglyph = (int)game_ui_tile_types.CONDITION_MARKS + condition_mark / GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS + GHApp.UITileOff;
                            int mtile = GHApp.Glyph2Tile[mglyph];
                            int sheet_idx = GHApp.TileSheetIdx(mtile);
                            //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                            //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                            int tile_x, tile_y;
                            GHApp.TileSheetXY(mtile, out tile_x, out tile_y);
                            int within_tile_x = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) % tiles_per_row;
                            int within_tile_y = (condition_mark % GHConstants.MAX_UI_TILE_16_x_16_COMPONENTS) / tiles_per_row;
                            int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                            int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                            SKRect source_rt = new SKRect();
                            source_rt.Left = c_x;
                            source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                            source_rt.Top = c_y;
                            source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                            SKRect target_rt = new SKRect();
                            target_rt.Left = tx;
                            target_rt.Right = target_rt.Left + marksize;
                            target_rt.Top = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - marksize) / 2;
                            target_rt.Bottom = target_rt.Top + marksize;

                            if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                            {
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                , SKSamplingOptions.Default
#endif
                                );
                                textPaint.DrawTextOnCanvas(canvas, conditionname, tx + marksize + markpadding, ty);
                            }
                            //lock (_statusOffsetLock)
                            {
                                _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                            }
                            ty += textPaint.FontSpacing;
                        }
                    }
                }

                ulong buff_bits;
                for (int buff_ulong = 0; buff_ulong < GHConstants.NUM_BUFF_BIT_ULONGS; buff_ulong++)
                {
                    buff_bits = _local_u_buff_bits[buff_ulong];
                    int tiles_per_row = GHConstants.TileWidth / GHConstants.StatusMarkWidth;
                    if (buff_bits != 0)
                    {
                        for (int buff_idx = 0; buff_idx < 32; buff_idx++)
                        {
                            ulong buffbit = 1UL << buff_idx;
                            if ((buff_bits & buffbit) != 0)
                            {
                                int propidx = buff_ulong * 32 + buff_idx;
                                if (propidx > GHConstants.LAST_PROP)
                                    break;
                                string propname = GHApp.GnollHackService.GetPropertyName(propidx);
                                if (propname != null && propname.Length > 0)
                                    propname = propname[0].ToString().ToUpper() + (propname.Length == 1 ? "" : propname.Substring(1));

                                int mglyph = (propidx - 1) / GHConstants.BUFFS_PER_TILE + GHApp.BuffTileOff;
                                int mtile = GHApp.Glyph2Tile[mglyph];
                                int sheet_idx = GHApp.TileSheetIdx(mtile);
                                //int tile_x = GHApp.TileSheetX(mtile, sheet_idx);
                                //int tile_y = GHApp.TileSheetY(mtile, sheet_idx);
                                int tile_x, tile_y;
                                GHApp.TileSheetXY(mtile, out tile_x, out tile_y);

                                int buff_mark = (propidx - 1) % GHConstants.BUFFS_PER_TILE;
                                int within_tile_x = buff_mark % tiles_per_row;
                                int within_tile_y = buff_mark / tiles_per_row;
                                int c_x = tile_x + within_tile_x * GHConstants.StatusMarkWidth;
                                int c_y = tile_y + within_tile_y * GHConstants.StatusMarkHeight;

                                SKRect source_rt = new SKRect();
                                source_rt.Left = c_x;
                                source_rt.Right = c_x + GHConstants.StatusMarkWidth;
                                source_rt.Top = c_y;
                                source_rt.Bottom = c_y + GHConstants.StatusMarkHeight;

                                SKRect target_rt = new SKRect();
                                target_rt.Left = tx;
                                target_rt.Right = target_rt.Left + marksize;
                                target_rt.Top = ty + textPaint.FontMetrics.Ascent - textPaint.FontMetrics.Descent / 2 + (textPaint.FontSpacing - marksize) / 2;
                                target_rt.Bottom = target_rt.Top + marksize;

                                if (ty <= box_bottom_draw_threshold && ty >= box_top_draw_threshold)
                                {
                                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, 1.0f, usingGL, fixRects, fixFiltering);
                                    canvas.DrawImage(TileMap[sheet_idx], source_rt, target_rt
#if GNH_MAUI
                                    , SKSamplingOptions.Default
#endif
                                    );
                                    if (propname != null)
                                        textPaint.DrawTextOnCanvas(canvas, propname, tx + marksize + markpadding, ty);
                                }
                                //lock (_statusOffsetLock)
                                {
                                    _localStatusLargestBottom = Math.Max(_localStatusLargestBottom, ty + textPaint.FontMetrics.Descent);
                                }
                                ty += textPaint.FontSpacing;
                            }
                        }
                    }
                }
            }
            finally
            {
                canvas.Restore();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool DarkenedPos(ref LayerInfo currentLayerInfo)
        {
            bool darken;
            int floorGlyph;
            unsafe
            {
                floorGlyph = currentLayerInfo.layer_gui_glyphs[(int)layer_types.LAYER_FLOOR];
            }
            if (floorGlyph == GHApp.UnexploredGlyph || floorGlyph == GHApp.NoGlyph)
            {
                darken = false;
            }
            else
            {
                bool showing_detection = (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_SHOWING_DETECTION) != 0;
                darken = (!showing_detection && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) == 0);
            }
            return darken;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int GetDarkenPercentage(ref LayerInfo currentLayerInfo, bool lighterDarkening)
        {
            bool uloc = ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0);
            bool unlit = ((currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_APPEARS_UNLIT) != 0);
            // Get values from XAML controls
            int darken_percentage = lighterDarkening ? (uloc ? 90 : unlit ? 65 : 80) : (uloc ? 85 : unlit ? 40 : 65);
            return darken_percentage;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void DoDarkening(SKCanvas canvas, SKPaint paint, float tx, float ty, float width, float height, int darken_percentage)
        {
            int val = (darken_percentage * 255) / 100;
            SKColor color = new SKColor((byte)val, (byte)val, (byte)val);
            paint.Color = color;
            SKBlendMode old_bm = paint.BlendMode;
            paint.BlendMode = SKBlendMode.Modulate;
            SKRect targetrect = new SKRect(tx, ty, tx + width, ty + height);
            canvas.DrawRect(targetrect, paint);
            paint.BlendMode = old_bm;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private SKColorFilter GetDarkeningColorFilter(int darken_percentage)
        {
            if (darken_percentage < 0) darken_percentage = 0;
            if (darken_percentage > 100) darken_percentage = 100;

            if (_localDarkeningColorFilters == null)
            {
                _localDarkeningColorFilters = new SKColorFilter[101];
            }

            var filter = _localDarkeningColorFilters[darken_percentage];
            if (filter != null)
            {
                return filter;
            }

            int val = (darken_percentage * 255) / 100;
            SKColor color = new SKColor((byte)val, (byte)val, (byte)val);
            var newFilter = SKColorFilter.CreateBlendMode(color, SKBlendMode.Modulate);
            _localDarkeningColorFilters[darken_percentage] = newFilter;
            return newFilter;
        }

        private SKColorFilter GetCompositeColorFilter(SKColorFilter highlightFilter, int darken_percentage)
        {
            if (darken_percentage < 0) darken_percentage = 0;
            if (darken_percentage > 100) darken_percentage = 100;

            if (highlightFilter == UIUtils.LookHighlightColorFilter)
            {
                if (_localCompositeLookColorFilters == null)
                    _localCompositeLookColorFilters = new SKColorFilter[101];
                var filter = _localCompositeLookColorFilters[darken_percentage];
                if (filter != null) return filter;

                var darkeningFilter = GetDarkeningColorFilter(darken_percentage);
                var newFilter = SKColorFilter.CreateCompose(highlightFilter, darkeningFilter);
                _localCompositeLookColorFilters[darken_percentage] = newFilter;
                return newFilter;
            }
            else if (highlightFilter == UIUtils.MapHighlightColorFilter)
            {
                if (_localCompositeMapColorFilters == null)
                    _localCompositeMapColorFilters = new SKColorFilter[101];
                var filter = _localCompositeMapColorFilters[darken_percentage];
                if (filter != null) return filter;

                var darkeningFilter = GetDarkeningColorFilter(darken_percentage);
                var newFilter = SKColorFilter.CreateCompose(highlightFilter, darkeningFilter);
                _localCompositeMapColorFilters[darken_percentage] = newFilter;
                return newFilter;
            }
            else
            {
                if (_localCompositeColorFiltersFallback == null)
                {
                    _localCompositeColorFiltersFallback = new Dictionary<long, SKColorFilter>();
                }

                long key = ComputeColorFilterCacheKey(highlightFilter, darken_percentage);
                if (_localCompositeColorFiltersFallback.TryGetValue(key, out var filter))
                {
                    return filter;
                }

                if (_localCompositeColorFiltersFallback.Count >= GHConstants.MaxColorFilterCacheSize)
                {
                    foreach (var oldFilter in _localCompositeColorFiltersFallback.Values)
                    {
                        oldFilter?.Dispose();
                    }
                    _localCompositeColorFiltersFallback.Clear();
                    _localCompositeFilterCachePruned = true;
                }

                var darkeningFilter = GetDarkeningColorFilter(darken_percentage);
                var newFilter = SKColorFilter.CreateCompose(highlightFilter, darkeningFilter);
                _localCompositeColorFiltersFallback[key] = newFilter;
                return newFilter;
            }
        }

        private void ClearColorFilterCaches()
        {
            if (_localDarkeningColorFilters != null)
            {
                for (int i = 0; i < _localDarkeningColorFilters.Length; i++)
                {
                    _localDarkeningColorFilters[i]?.Dispose();
                    _localDarkeningColorFilters[i] = null;
                }
            }
            if (_localCompositeLookColorFilters != null)
            {
                for (int i = 0; i < _localCompositeLookColorFilters.Length; i++)
                {
                    _localCompositeLookColorFilters[i]?.Dispose();
                    _localCompositeLookColorFilters[i] = null;
                }
            }
            if (_localCompositeMapColorFilters != null)
            {
                for (int i = 0; i < _localCompositeMapColorFilters.Length; i++)
                {
                    _localCompositeMapColorFilters[i]?.Dispose();
                    _localCompositeMapColorFilters[i] = null;
                }
            }
            if (_localCompositeColorFiltersFallback != null)
            {
                foreach (var filter in _localCompositeColorFiltersFallback.Values)
                    filter?.Dispose();
                _localCompositeColorFiltersFallback.Clear();
            }
        }

        private bool IsNoWallEndAutoDraw(int x, int y)
        {
            if (!GHUtils.isok(x, y))
                return true;

            ref LayerInfo layers = ref _mapData[x, y].Layers;
            int floorGlyph;
            unsafe
            {
                floorGlyph = layers.layer_gui_glyphs[(int)layer_types.LAYER_FLOOR];
            }
            if (floorGlyph == GHApp.UnexploredGlyph || floorGlyph == GHApp.NoGlyph)
                return true;

            if ((layers.layer_flags & (ulong)LayerFlags.LFLAGS_NO_WALL_END_AUTODRAW) != 0)
                return true;

            return false;
        }

        /* Bit-packed cache key: filterHash[32] | darkenPct[7] = 39 bits */
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long ComputeColorFilterCacheKey(SKColorFilter filter, int darkenPercentage)
        {
            return ((long)RuntimeHelpers.GetHashCode(filter) << 7)
                 | (long)(darkenPercentage & 0x7F);
        }

        /* Bit-packed cache key: autodraw[8] | fillPct[7] | stage[2] = 17 bits */
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ComputeAutodrawCacheKey(int autodraw, double fillPercentage, int stage)
        {
            return (autodraw << 9)
                 | ((int)(fillPercentage * 100) << 2)
                 | (stage & 0x3);
        }

        /* Guards _savedAutoDrawBitmaps and _paintBitmap, which the map, menu and glyph image paints use from
           different threads. Paints only TryEnter it and fall back to a bitmap of their own; only
           DisposePaintResources, on the UI thread, waits for it. Held until a cached bitmap has been drawn. */
        private readonly object _saveAutoDrawLock = new object();
        /* Set when a memory-warning clear found the lock busy; the next holder clears the cache */
        private int _autoDrawClearRequested = 0;
        Dictionary<int, SKBitmap> _savedAutoDrawBitmaps = new Dictionary<int, SKBitmap>();

        /* Caller holds _saveAutoDrawLock */
        private void ClearAutoDrawCache()
        {
            foreach (SKBitmap bmp in _savedAutoDrawBitmaps.Values)
                bmp?.Dispose();
            _savedAutoDrawBitmaps.Clear();
        }

        public void DrawAutoDraw(int autodraw, SKCanvas canvas, bool delayedDraw, SKPaint paint, ObjectDataItem otmp_round,
            int layer_idx, int mapx, int mapy,
            bool tileflag_halfsize, bool tileflag_normalobjmissile, bool tileflag_fullsizeditem,
            float tx, float ty, float width, float height,
            float scale, float targetscale, float scaled_x_padding, float scaled_y_padding, float scaled_tile_height,
            bool is_inventory, bool drawwallends, bool usingGL, bool highFilterQuality, bool fixRects, bool fixFiltering)
        {
            ref MapData currentCell = ref _mapData[mapx, mapy];
            ref LayerInfo currentLayerInfo = ref currentCell.Layers;

            if (delayedDraw)
            {
                _drawCommands.Add(new GHDrawCommand(canvas.TotalMatrix, paint.Color, paint.ColorFilter, mapx, mapy, new AutoDrawParameterDefinition(autodraw, otmp_round, layer_idx,
                     tileflag_halfsize, tileflag_normalobjmissile, tileflag_fullsizeditem,
                     tx, ty, width, height, scale, targetscale, scaled_x_padding, scaled_y_padding, scaled_tile_height,
                     is_inventory, drawwallends)));
                return;
            }

            /******************/
            /* AUTODRAW START */
            /******************/
            if (GHApp._autodraws != null && autodraw != 0)
            {
                float opaqueness = 1;
                int sheet_idx = 0;
                float extra_y_padding = 0;
                if (!is_inventory)
                {
                    if (tileflag_normalobjmissile)
                    {
                        if (!tileflag_fullsizeditem)
                            extra_y_padding += (height - scaled_tile_height) / 2;
                    }
                    else if (tileflag_halfsize)
                    {
                        extra_y_padding += height / 2;
                    }
                }

                if (drawwallends && GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_REPLACE_WALL_ENDS)
                {
                    Span<int> corner_x = stackalloc int[2] { 0, 0 };
                    Span<int> corner_y = stackalloc int[2] { 0, 0 };
                    for (byte dir = 0; dir < 4; dir++)
                    {
                        byte dir_bit = (byte)(1 << dir);
                        if ((GHApp._autodraws[autodraw].flags & dir_bit) != 0)
                        {
                            int rx = 0;
                            int ry = 0;
                            switch (dir)
                            {
                                case 0:
                                    rx = mapx - 1;
                                    ry = mapy;
                                    corner_x[0] = mapx;
                                    corner_y[0] = mapy - 1;
                                    corner_x[1] = mapx;
                                    corner_y[1] = mapy + 1;
                                    break;
                                case 1:
                                    rx = mapx + 1;
                                    ry = mapy;
                                    corner_x[0] = mapx;
                                    corner_y[0] = mapy - 1;
                                    corner_x[1] = mapx;
                                    corner_y[1] = mapy + 1;
                                    break;
                                case 2:
                                    rx = mapx;
                                    ry = mapy - 1;
                                    corner_x[0] = mapx - 1;
                                    corner_y[0] = mapy;
                                    corner_x[1] = mapx + 1;
                                    corner_y[1] = mapy;
                                    break;
                                case 3:
                                    rx = mapx;
                                    ry = mapy + 1;
                                    corner_x[0] = mapx - 1;
                                    corner_y[0] = mapy;
                                    corner_x[1] = mapx + 1;
                                    corner_y[1] = mapy;
                                    break;
                                default:
                                    break;
                            }

                            if (IsNoWallEndAutoDraw(rx, ry)) // NO_WALL_END_AUTODRAW(rx, ry))
                            {
                                /* No action */
                            }
                            else
                            {
                                for (int corner = 0; corner <= 1; corner++)
                                {
                                    int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                                    int atile = GHApp.Glyph2Tile[source_glyph];
                                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                    int at_x, at_y;
                                    GHApp.TileSheetXY(atile, out at_x, out at_y);

                                    SKRect source_rt = new SKRect();
                                    switch (dir)
                                    {
                                        case 0: /* left */
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner])) // NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph2; /* S_vwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            source_rt.Left = at_x;
                                            source_rt.Right = source_rt.Left + 12;
                                            if (corner == 0)
                                            {
                                                source_rt.Top = at_y;
                                                source_rt.Bottom = at_y + 18;
                                            }
                                            else
                                            {
                                                source_rt.Top = at_y + 18;
                                                source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            }
                                            break;
                                        case 1: /* right */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph2; /* S_vwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            source_rt.Right = at_x + GHConstants.TileWidth;
                                            source_rt.Left = source_rt.Right - 12;
                                            if (corner == 0)
                                            {
                                                source_rt.Top = at_y;
                                                source_rt.Bottom = at_y + 18;
                                            }
                                            else
                                            {
                                                source_rt.Top = at_y + 18;
                                                source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            }
                                            break;
                                        case 2: /* up */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph3; /* S_hwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            if (corner == 0)
                                            {
                                                source_rt.Left = at_x;
                                                source_rt.Right = at_x + GHConstants.TileWidth / 2;
                                            }
                                            else
                                            {
                                                source_rt.Left = at_x + GHConstants.TileWidth / 2;
                                                source_rt.Right = at_x + GHConstants.TileWidth;
                                            }
                                            source_rt.Top = at_y;
                                            source_rt.Bottom = source_rt.Top + 12;
                                            break;
                                        case 3: /* down */
                                            //if (NO_WALL_END_AUTODRAW(corner_x[corner], corner_y[corner]))
                                            if (IsNoWallEndAutoDraw(corner_x[corner], corner_y[corner]))
                                            {
                                                source_glyph = GHApp._autodraws[autodraw].source_glyph3; /* S_hwall */
                                                atile = GHApp.Glyph2Tile[source_glyph];
                                                a_sheet_idx = GHApp.TileSheetIdx(atile);
                                                //at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                                                //at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                                                //int at_x, at_y;
                                                GHApp.TileSheetXY(atile, out at_x, out at_y);
                                            }
                                            if (corner == 0)
                                            {
                                                source_rt.Left = at_x;
                                                source_rt.Right = at_x + GHConstants.TileWidth / 2;
                                            }
                                            else
                                            {
                                                source_rt.Left = at_x + GHConstants.TileWidth / 2;
                                                source_rt.Right = at_x + GHConstants.TileWidth;
                                            }
                                            source_rt.Top = at_y + 12;
                                            source_rt.Bottom = at_y + GHConstants.TileHeight;
                                            break;
                                        default:
                                            break;
                                    }

                                    SKRect target_rt = new SKRect();
                                    target_rt.Left = tx + (targetscale * (float)(source_rt.Left - at_x));
                                    target_rt.Right = tx + (targetscale * (float)(source_rt.Right - at_x));
                                    target_rt.Top = ty + (targetscale * (float)(source_rt.Top - at_y));
                                    target_rt.Bottom = ty + (targetscale * (float)(source_rt.Bottom - at_y));
                                    StartProfiling(GHProfilingStyle.Bitmap);
                                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                    canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                        new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                        paint);
                                    StopProfiling(GHProfilingStyle.Bitmap);
                                }
                            }
                        }
                    }
                }
                else if (
                    ((GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CHAIN || GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_BALL) 
                      && (otmp_round == null || otmp_round.OtypData.is_uchain != 0 || otmp_round.OtypData.is_uball != 0) /* Currently a small kludge to ensure that the autodraw applies only to uchain and uball */
                    )
                    /*|| autodraw_u_punished*/)
                {
                    DrawChain(canvas, paint, ref currentLayerInfo, autodraw, false, width, height, ty, tx, scale, targetscale, usingGL, highFilterQuality, fixRects, fixFiltering);
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_LONG_WORM)
                {
                    /* Long worm here */

                    int source_glyph_seg_end = GHApp._autodraws[autodraw].source_glyph;
                    int source_glyph_seg_dir_out = GHApp._autodraws[autodraw].source_glyph2;
                    int source_glyph_seg_dir_in = GHApp._autodraws[autodraw].source_glyph2 + 4;
                    int source_glyph_seg_layer = GHApp._autodraws[autodraw].source_glyph3;
                    int drawing_tail = GHApp._autodraws[autodraw].flags;
                    int wdir_out = currentLayerInfo.wsegdir;
                    int wdir_in = currentLayerInfo.reverse_prev_wsegdir;
                    bool is_head = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_HEAD) != 0;
                    bool is_tailend = (currentLayerInfo.monster_flags & (ulong)LayerMonsterFlags.LMFLAGS_WORM_TAILEND) != 0;
                    for (int wlayer = 0; wlayer < 5; wlayer++)
                    {
                        int source_glyph = GHApp.NoGlyph;
                        bool hflip_seg = false;
                        bool vflip_seg = false;
                        switch (wlayer)
                        {
                            case 0:
                            case 2:
                            case 4:
                                if (is_head || is_tailend)
                                    continue;
                                source_glyph = source_glyph_seg_layer + wlayer / 2;
                                break;
                            case 1:
                                source_glyph = is_tailend ? GHApp.NoGlyph : is_head ? source_glyph_seg_end : source_glyph_seg_dir_in;
                                break;
                            case 3:
                                source_glyph = is_tailend ? source_glyph_seg_end : is_head ? GHApp.NoGlyph : source_glyph_seg_dir_out;
                                break;
                            default:
                                break;
                        }

                        if (source_glyph != GHApp.NoGlyph)
                        {
                            int wdir = (wlayer == 1 ? wdir_in : wlayer == 3 ? wdir_out : 0);
                            switch (wdir)
                            {
                                case 1:
                                    source_glyph += 2;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 2:
                                    source_glyph += 0;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 3:
                                    source_glyph += 3;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 4:
                                    source_glyph += 1;
                                    hflip_seg = true;
                                    vflip_seg = false;
                                    break;
                                case 5:
                                    source_glyph += 3;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                case 6:
                                    source_glyph += 0;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 7:
                                    source_glyph += 2;
                                    hflip_seg = false;
                                    vflip_seg = true;
                                    break;
                                case 8:
                                    source_glyph += 1;
                                    hflip_seg = false;
                                    vflip_seg = false;
                                    break;
                                default:
                                    break;
                            }

                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            int worm_source_x = at_x;
                            int worm_source_y = at_y;
                            int worm_source_width = GHConstants.TileWidth;
                            int worm_source_height = GHConstants.TileHeight;
                            SKRect sourcerect = new SKRect(worm_source_x, worm_source_y, worm_source_x + worm_source_width, worm_source_y + worm_source_height);

                            float target_x = tx;
                            float target_y = ty;
                            float target_width = ((float)worm_source_width * targetscale);
                            float target_height = ((float)worm_source_height * targetscale);
                            SKRect targetrect;
                            targetrect = new SKRect(0, 0, target_width, target_height);

                            canvas.Save();
                            try
                            {
                                canvas.Translate(target_x + (hflip_seg ? width : 0), target_y + (vflip_seg ? height : 0));
                                canvas.Scale(hflip_seg ? -1 : 1, vflip_seg ? -1 : 1, 0, 0);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_BOOKSHELF_CONTENTS && otmp_round != null && otmp_round.HasContainedObjs)
                {
                    int num_shelves = 4;
                    int y_to_first_shelf = 49;
                    int shelf_start = 8;
                    int shelf_width = 50;
                    int shelf_height = 10;
                    int shelf_border_height = 2;
                    int shelf_item_width = 5;
                    int src_book_x = 0;
                    int src_book_y = 0;
                    int src_scroll_x = 5;
                    int src_scroll_y = 0;
                    int cnt = 0;
                    int items_per_row = shelf_width / shelf_item_width;
                    foreach (ObjectDataItem contained_obj in otmp_round.ContainedObjsEnumerable)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (contained_obj.ObjData.oclass == (int)obj_class_types.SPBOOK_CLASS)
                        {
                            src_x = src_book_x;
                            src_y = src_book_y;
                        }
                        else if (contained_obj.ObjData.oclass == (int)obj_class_types.SCROLL_CLASS)
                        {
                            src_x = src_scroll_x;
                            src_y = src_scroll_y;
                        }
                        else
                            continue;

                        for (int item_idx = 0; item_idx < contained_obj.ObjData.quan; item_idx++)
                        {
                            int item_row = cnt / items_per_row;
                            int item_xpos = cnt % items_per_row;

                            if (item_row >= num_shelves)
                                break;

                            dest_y = (y_to_first_shelf + item_row * (shelf_height + shelf_border_height)) * scale * targetscale;
                            dest_x = (shelf_start + item_xpos * shelf_item_width) * scale * targetscale;

                            int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            SKRect source_rt = new SKRect();
                            source_rt.Left = at_x + src_x;
                            source_rt.Right = source_rt.Left + shelf_item_width;
                            source_rt.Top = at_y + src_y;
                            source_rt.Bottom = source_rt.Top + shelf_height;

                            float target_x = tx + dest_x;
                            float target_y = ty + dest_y;
                            float target_width = targetscale * scale * source_rt.Width;
                            float target_height = targetscale * scale * source_rt.Height;
                            SKRect target_rt;
                            target_rt = new SKRect(0, 0, target_width, target_height);

                            canvas.Save();
                            try
                            {
                                canvas.Translate(target_x, target_y);
                                canvas.Scale(1, 1, 0, 0);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                            cnt++;
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_WEAPON_RACK_CONTENTS && otmp_round != null && otmp_round.HasContainedObjs)
                {
                    int y_to_rack_top = 31;
                    int rack_start = 0; /* Assume weapons are drawn reasonably well in the center */
                    int rack_width = 48;
                    int rack_height = GHConstants.TileHeight - y_to_rack_top;
                    int rack_item_spacing = 6;
                    int cnt = 0;
                    foreach (ObjectDataItem contained_obj in otmp_round.ContainedObjsEnumerable)
                    {
                        int source_glyph = Math.Abs(contained_obj.ObjData.gui_glyph);
                        if (source_glyph <= 0 || source_glyph == GHApp.NoGlyph)
                            continue;
                        bool has_floor_tile = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HAS_FLOOR_TILE) != 0; // artidx > 0 ? has_artifact_floor_tile(artidx) : has_obj_floor_tile(contained_obj);
                        bool is_height_clipping = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_HEIGHT_IS_CLIPPING) != 0;
                        bool fullsizeditem = (GHApp.GlyphTileFlags[source_glyph] & (byte)glyph_tile_flags.GLYPH_TILE_FLAG_FULL_SIZED_ITEM) != 0;
                        int cobj_height = contained_obj.OtypData.tile_height; // artidx ? artilist[artidx].tile_floor_height : OBJ_TILE_HEIGHT(contained_obj->otyp);
                        int artidx = contained_obj.ObjData.oartifact;
                        float dest_x = 0, dest_y = 0;
                        int src_x = 0, src_y = fullsizeditem || has_floor_tile ? 0 : GHConstants.TileHeight / 2;
                        int item_width = has_floor_tile || is_height_clipping ? GHConstants.TileHeight / 2 : cobj_height > 0 ? cobj_height : GHConstants.TileHeight / 2;
                        int item_height = has_floor_tile || is_height_clipping ? GHConstants.TileWidth : (item_width * GHConstants.TileWidth) / (GHConstants.TileHeight / 2);
                        int padding = (GHConstants.TileHeight / 2 - item_width) / 2;
                        int vertical_padding = (GHConstants.TileWidth - item_height) / 2;
                        if (contained_obj.ObjData.oclass != (int)obj_class_types.WEAPON_CLASS)
                            continue;

                        int item_xpos = cnt / 2 * rack_item_spacing;
                        if (item_xpos >= rack_width / 2)
                            break;

                        dest_y = (y_to_rack_top + vertical_padding) * scale * targetscale;
                        dest_x = (cnt % 2 == 0 ? rack_start + item_xpos + padding : GHConstants.TileWidth - item_width - rack_start - item_xpos - padding) * scale * targetscale;

                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + (fullsizeditem ? GHConstants.TileHeight : GHConstants.TileHeight / 2);

                        float original_width = source_rt.Right - source_rt.Left;
                        float original_height = source_rt.Bottom - source_rt.Top;
                        float rotated_width = original_height;
                        float rotated_height = original_width;

                        float content_scale = fullsizeditem || has_floor_tile || is_height_clipping ? 1.0f : item_width / 48.0f;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * content_scale * original_width; //(float)item_width;
                        float target_height = targetscale * scale * content_scale * original_height; //((float)item_width * rotated_height) / rotated_width;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            canvas.RotateDegrees(-90);
                            canvas.Translate(-target_width, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                        cnt++;
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CANDELABRUM_CANDLES && (otmp_round != null || layer_idx == (int)layer_types.LAYER_MISSILE))
                {
                    float y_start = scaled_y_padding + extra_y_padding;
                    float x_start = scaled_x_padding;
                    int x_padding = 13;
                    int item_width = 6;
                    int item_height = 13;
                    int src_unlit_x = 0;
                    int src_unlit_y = 10;
                    int src_lit_x = 6 * (1 + (int)GHApp._autodraws[autodraw].flags);
                    int src_lit_y = 10;
                    short missile_special_quality = currentLayerInfo.missile_special_quality;
                    bool missile_lamplit = (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_LIT) != 0;

                    for (int cidx = 0; cidx < Math.Min((short)7, otmp_round != null ? otmp_round.ObjData.special_quality : missile_special_quality); cidx++)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (otmp_round != null ? otmp_round.LampLit : missile_lamplit)
                        {
                            src_x = src_lit_x;
                            src_y = src_lit_y;
                        }
                        else
                        {
                            src_x = src_unlit_x;
                            src_y = src_unlit_y;
                        }

                        int item_xpos = cidx;

                        dest_y = y_start;
                        dest_x = x_start + ((float)(x_padding + item_xpos * item_width) * scale * targetscale);

                        int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + item_width;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + item_height;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * source_rt.Width;
                        float target_height = targetscale * scale * source_rt.Height;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_LARGE_FIVE_BRANCHED_CANDELABRUM_CANDLES && (otmp_round != null || layer_idx == (int)layer_types.LAYER_MISSILE))
                {
                    float y_start = scaled_y_padding;
                    float x_start = scaled_x_padding;
                    int item_width = 9;
                    int item_height = 31;
                    int src_unlit_x = 0;
                    int src_unlit_y = 0;
                    int src_lit_x = 9 * (1 + (int)GHApp._autodraws[autodraw].flags);
                    int src_lit_y = 0;
                    int cnt = 0;
                    short missile_special_quality = currentLayerInfo.missile_special_quality;
                    bool missile_lamplit = (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_LIT) != 0;

                    for (int cidx = 0; cidx < (otmp_round != null ? Math.Min((short)otmp_round.OtypData.special_quality, otmp_round.ObjData.special_quality) : missile_special_quality); cidx++)
                    {
                        int src_x = 0, src_y = 0;
                        float dest_x = 0, dest_y = 0;
                        if (otmp_round != null ? otmp_round.LampLit : missile_lamplit)
                        {
                            src_x = src_lit_x;
                            src_y = src_lit_y;
                        }
                        else
                        {
                            src_x = src_unlit_x;
                            src_y = src_unlit_y;
                        }

                        switch (cidx)
                        {
                            case 0:
                                dest_x = x_start + ((float)(29) * scale * targetscale);
                                dest_y = y_start + ((float)(0) * scale * targetscale);
                                break;
                            case 1:
                                dest_x = x_start + ((float)(18) * scale * targetscale);
                                dest_y = y_start + ((float)(4) * scale * targetscale);
                                break;
                            case 2:
                                dest_x = x_start + ((float)(40) * scale * targetscale);
                                dest_y = y_start + ((float)(3) * scale * targetscale);
                                break;
                            case 3:
                                dest_x = x_start + ((float)(8) * scale * targetscale);
                                dest_y = y_start + ((float)(14) * scale * targetscale);
                                break;
                            case 4:
                                dest_x = x_start + ((float)(50) * scale * targetscale);
                                dest_y = y_start + ((float)(15) * scale * targetscale);
                                break;
                            default:
                                break;
                        }

                        int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                        int atile = GHApp.Glyph2Tile[source_glyph];
                        int a_sheet_idx = GHApp.TileSheetIdx(atile);
                        //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                        //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                        int at_x, at_y;
                        GHApp.TileSheetXY(atile, out at_x, out at_y);

                        SKRect source_rt = new SKRect();
                        source_rt.Left = at_x + src_x;
                        source_rt.Right = source_rt.Left + item_width;
                        source_rt.Top = at_y + src_y;
                        source_rt.Bottom = source_rt.Top + item_height;

                        float target_x = tx + dest_x;
                        float target_y = ty + dest_y;
                        float target_width = targetscale * scale * source_rt.Width;
                        float target_height = targetscale * scale * source_rt.Height;
                        SKRect target_rt;
                        target_rt = new SKRect(0, 0, target_width, target_height);

                        canvas.Save();
                        try
                        {
                            canvas.Translate(target_x, target_y);
                            canvas.Scale(1, 1, 0, 0);
                            paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                            UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                            canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
#if GNH_MAUI
                                new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                paint);
                        }
                        finally
                        {
                            canvas.Restore();
                        }
                        cnt++;
                    }
                }
                else if (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_JAR_CONTENTS && otmp_round != null)
                {
                    short max_charge = otmp_round.OtypData.max_charges;
                    double fill_percentage = (max_charge > 0 ? (double)otmp_round.ObjData.charges / (double)max_charge : 0.0);
                    if (fill_percentage >= 0.0)
                    {
                        bool cacheLockTaken = false;
                        SKBitmap ownScratch = null;
                        try
                        {
#if GNH_FORCE_AUTODRAW_FALLBACK
                            cacheLockTaken = false;
#else
                            Monitor.TryEnter(_saveAutoDrawLock, ref cacheLockTaken);
#endif
                            /* Without the lock, or after cleanup, this jar is drawn through its own bitmap and not cached */
                            bool useCache = cacheLockTaken && Interlocked.CompareExchange(ref _isCleanedUp, 0, 0) == 0;
                            if (useCache && Interlocked.Exchange(ref _autoDrawClearRequested, 0) != 0)
                                ClearAutoDrawCache();
                            SKBitmap scratch = useCache ? _paintBitmap : (ownScratch = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight));

                            SKRect source_rt = new SKRect();
                            SKRect target_rt = new SKRect();
                            float jar_width = GHConstants.TileWidth;
                            float jar_height = GHConstants.TileHeight / 2;

                            float dest_x, dest_y;
                            dest_x = tx + scaled_x_padding;
                            dest_y = ty + scaled_y_padding + extra_y_padding;

                            /* First, background */
                            int source_glyph = GHApp._autodraws[autodraw].source_glyph;
                            int atile = GHApp.Glyph2Tile[source_glyph];
                            int a_sheet_idx = GHApp.TileSheetIdx(atile);
                            //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                            //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                            int at_x, at_y;
                            GHApp.TileSheetXY(atile, out at_x, out at_y);

                            int source_glyph2 = GHApp._autodraws[autodraw].source_glyph2;
                            int atile2 = GHApp.Glyph2Tile[source_glyph2];
                            int a2_sheet_idx = GHApp.TileSheetIdx(atile2);
                            //int a2t_x = GHApp.TileSheetX(atile2, a2_sheet_idx);
                            //int a2t_y = GHApp.TileSheetY(atile2, a2_sheet_idx);
                            int a2t_x, a2t_y;
                            GHApp.TileSheetXY(atile2, out a2t_x, out a2t_y);

                            source_rt.Left = at_x;
                            source_rt.Right = source_rt.Left + jar_width;
                            source_rt.Top = at_y;
                            source_rt.Bottom = source_rt.Top + jar_height;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height * scale * targetscale;

                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                paint.Color = paint.Color.WithAlpha((byte)(0xFF * opaqueness));
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }

                            /* Color */
                            ulong draw_color = GHApp._autodraws[autodraw].parameter1;
                            byte blue = (byte)(draw_color & 0xFFUL);
                            byte green = (byte)((draw_color & 0xFF00UL) >> 8);
                            byte red = (byte)((draw_color & 0xFF0000UL) >> 16);
                            SKColor fillcolor = new SKColor(red, green, blue);

                            double semi_transparency;
                            SKBlendMode oldbm;
                            SKColorFilter oldcf;
                            if (fill_percentage > 0.0)
                            {
                                /* Second, contents */
                                source_rt.Left = at_x;
                                source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                                source_rt.Top = at_y + GHConstants.TileHeight / 2;
                                source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;
                                float source_width = source_rt.Right - source_rt.Left;
                                float source_height = source_rt.Bottom - source_rt.Top;

                                target_rt.Left = 0;
                                target_rt.Right = source_width;
                                target_rt.Top = 0;
                                target_rt.Bottom = source_height;

                                /* Draw to the scratch bitmap */
                                semi_transparency = 0.0;

                                int cachekey = ComputeAutodrawCacheKey(autodraw, fill_percentage, 0);
                                SKBitmap usedContentsBitmap = null;
                                SKBitmap cachedBitmap = null;
                                bool getsuccessful1;
                                getsuccessful1 = useCache && _savedAutoDrawBitmaps.TryGetValue(cachekey, out cachedBitmap);
                                if (getsuccessful1 && cachedBitmap != null)
                                {
                                    usedContentsBitmap = cachedBitmap;
                                }
                                else
                                {
                                    oldbm = paint.BlendMode;
                                    /* The intermediate is cached without darkening or highlighting; the cache key
                                       carries neither, and the filter is applied when it is drawn to the canvas. */
                                    oldcf = paint.ColorFilter;
                                    paint.ColorFilter = null;
                                    using (SKCanvas _paintCanvas = new SKCanvas(scratch))
                                    {
                                        _paintCanvas.Clear(SKColors.Transparent);
                                        paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                        _paintCanvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                            paint);
                                        if ((GHApp._autodraws[autodraw].parameter3 & 1) != 0)
                                        {
                                            paint.BlendMode = SKBlendMode.Modulate;
                                            paint.Color = fillcolor;
                                            _paintCanvas.DrawRect(target_rt, paint);
                                        }
                                    }
                                    paint.BlendMode = oldbm;
                                    paint.ColorFilter = oldcf;
                                    paint.Color = SKColors.Black;
                                    bool containskey1;
                                    containskey1 = !useCache || _savedAutoDrawBitmaps.ContainsKey(cachekey);
                                    if (!containskey1)
                                    {
                                        SKBitmap newbmp = null;
                                        try
                                        {
                                            newbmp = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);
                                            scratch.CopyTo(newbmp);
                                            newbmp.SetImmutable();
                                            usedContentsBitmap = newbmp;
                                            if (_savedAutoDrawBitmaps.Count >= GHConstants.MaxBitmapCacheSize)
                                            {
                                                ClearAutoDrawCache(); /* Clear the whole dictionary for the sake of ease; should almost never happen normally anyway */
                                            }
                                            _savedAutoDrawBitmaps.Add(cachekey, newbmp);
                                            newbmp = null; /* Ownership transferred to cache */
                                        }
                                        catch (Exception ex)
                                        {
                                            newbmp?.Dispose();
                                            Debug.WriteLine(ex.Message);
                                            usedContentsBitmap = scratch;
                                        }
                                    }
                                    else
                                        usedContentsBitmap = scratch;
                                }

                                /* Bottom contents */
                                int bottom_x = 20; // 21;
                                int bottom_y = 40; // 38;
                                int bottom_width = 23; // 21;
                                int bottom_height = 7; // 10;

                                int bottom_tx = 20; // 21;
                                int bottom_ty = 38; // 35;

                                source_rt.Left = bottom_x;
                                source_rt.Right = source_rt.Left + bottom_width;
                                source_rt.Top = bottom_y;
                                source_rt.Bottom = source_rt.Top + bottom_height;

                                target_rt.Left = bottom_tx * scale * targetscale;
                                target_rt.Right = (bottom_tx + bottom_width) * scale * targetscale;
                                target_rt.Top = bottom_ty * scale * targetscale;
                                target_rt.Bottom = (bottom_ty + bottom_height) * scale * targetscale;

                                semi_transparency = 0.0;
                                paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                canvas.Save();
                                try
                                {
                                    canvas.Translate(dest_x, dest_y);
                                    canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                        , SKSamplingOptions.Default
    #endif
                                        , paint);
                                }
                                finally
                                {
                                    canvas.Restore();
                                }

                                /* Middle contents */
                                int full_y = 17; // 11;
                                int empty_y = 38; // 35;
                                int fill_pixel_top = (int)((double)(empty_y - full_y) * (1.0 - fill_percentage)) + full_y;
                                int fill_pixels = empty_y - fill_pixel_top;
                                if (fill_pixels > 0)
                                {
                                    int middle_x = 18; // 21;
                                    int middle_y = 15; // 15;
                                    int middle_width = 27; //  21;
                                    int middle_height = 22; // 17;

                                    int middle_tx = 18; // 21;
                                    int middle_ty = fill_pixel_top + 4;
                                    int middle_twidth = middle_width;
                                    int middle_theight = fill_pixels + 1;

                                    source_rt.Left = middle_x;
                                    source_rt.Right = source_rt.Left + middle_width;
                                    source_rt.Top = middle_y;
                                    source_rt.Bottom = source_rt.Top + middle_height;

                                    target_rt.Left = middle_tx * scale * targetscale;
                                    target_rt.Right = (middle_tx + middle_twidth) * scale * targetscale;
                                    target_rt.Top = middle_ty * scale * targetscale;
                                    target_rt.Bottom = (middle_ty + middle_theight) * scale * targetscale;

                                    semi_transparency = 0.2;
                                    paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(dest_x, dest_y);
                                        canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                            , SKSamplingOptions.Default
    #endif
                                            , paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }

                                    /* Top contents */
                                    int top_x = 18; // 21;
                                    int top_y = 4; // 0;
                                    int top_width = 27; // 21;
                                    int top_height = 8; // 8;

                                    float top_tx_full = 17; // 21;
                                    float top_tx_empty = bottom_tx; // 21;
                                    float top_tx = top_tx_empty + (float)(top_tx_full - top_tx_empty) * (float)fill_percentage;

                                    float top_twidth_full = top_width;
                                    float top_twidth_empty = bottom_width; ;
                                    float top_twidth = top_twidth_empty + (float)(top_twidth_full - top_twidth_empty) * (float)fill_percentage;

                                    float top_ty = fill_pixel_top;
                                    float top_theight_full = top_height;
                                    float top_theight_empty = bottom_height;
                                    float top_theight = top_theight_empty + (float)(top_theight_full - top_theight_empty) * (float)fill_percentage;

                                    source_rt.Left = top_x;
                                    source_rt.Right = source_rt.Left + top_width;
                                    source_rt.Top = top_y;
                                    source_rt.Bottom = source_rt.Top + top_height;

                                    target_rt.Left = top_tx * scale * targetscale;
                                    target_rt.Right = (top_tx + top_twidth) * scale * targetscale;
                                    target_rt.Top = top_ty * scale * targetscale;
                                    target_rt.Bottom = (top_ty + top_theight) * scale * targetscale;

                                    semi_transparency = 0.0;
                                    paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(dest_x, dest_y);
                                        canvas.DrawBitmap(usedContentsBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                            , SKSamplingOptions.Default
    #endif
                                            , paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }

                            /* Third, transparent foreground */
                            source_rt.Left = a2t_x;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = a2t_y;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = GHConstants.TileWidth * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = GHConstants.TileHeight / 2 * scale * targetscale;

                            /* Draw */
                            semi_transparency = 0.70;
                            paint.Color = SKColors.Black.WithAlpha((byte)(0xFF * (1 - semi_transparency)));
                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                                canvas.DrawImage(TileMap[a2_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                    new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                    paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }

                            /* Fourth, opaque foreground */
                            paint.Color = SKColors.Black;

                            source_rt.Left = a2t_x;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = a2t_y + GHConstants.TileHeight / 2;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height;

                            /* Draw to the scratch bitmap */
                            int cachekey2 = ComputeAutodrawCacheKey(autodraw, fill_percentage, 1);
                            SKBitmap usedForegroundBitmap;
                            SKBitmap cachedFGBitmap = null;
                            bool getsuccessful2;
                            getsuccessful2 = useCache && _savedAutoDrawBitmaps.TryGetValue(cachekey2, out cachedFGBitmap);
                            if (getsuccessful2 && cachedFGBitmap != null)
                            {
                                usedForegroundBitmap = cachedFGBitmap;
                            }
                            else
                            {
                                oldbm = paint.BlendMode;
                                /* The intermediate is cached without darkening or highlighting; the cache key
                                   carries neither, and the filter is applied when it is drawn to the canvas. */
                                oldcf = paint.ColorFilter;
                                paint.ColorFilter = null;
                                draw_color = GHApp._autodraws[autodraw].parameter2;
                                blue = (byte)(draw_color & 0xFFUL);
                                green = (byte)((draw_color & 0xFF00UL) >> 8);
                                red = (byte)((draw_color & 0xFF0000UL) >> 16);
                                SKColor capcolor = new SKColor(red, green, blue);
                                using (SKCanvas _paintCanvas = new SKCanvas(scratch))
                                {
                                    _paintCanvas.Clear(SKColors.Transparent);
                                    _paintCanvas.DrawImage(TileMap[a2_sheet_idx], source_rt, target_rt,
    #if GNH_MAUI
                                        new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
    #endif
                                        paint);
                                    paint.Color = capcolor;
                                    paint.BlendMode = SKBlendMode.Modulate;
                                    _paintCanvas.DrawRect(target_rt, paint);
                                }
                                paint.BlendMode = oldbm;
                                paint.ColorFilter = oldcf;
                                paint.Color = SKColors.Black;
                                bool containskey2;
                                containskey2 = !useCache || _savedAutoDrawBitmaps.ContainsKey(cachekey2);
                                if (!containskey2)
                                {
                                    SKBitmap newbmp = null;
                                    try
                                    {
                                        newbmp = new SKBitmap(GHConstants.TileWidth, GHConstants.TileHeight);
                                        scratch.CopyTo(newbmp);
                                        newbmp.SetImmutable();
                                        usedForegroundBitmap = newbmp;
                                        if (_savedAutoDrawBitmaps.Count >= GHConstants.MaxBitmapCacheSize)
                                        {
                                            ClearAutoDrawCache(); /* Clear the whole dictionary for the sake of ease; should almost never happen normally anyway */
                                        }
                                        _savedAutoDrawBitmaps.Add(cachekey2, newbmp);
                                        newbmp = null; /* Ownership transferred to cache */
                                    }
                                    catch (Exception ex)
                                    {
                                        newbmp?.Dispose();
                                        Debug.WriteLine(ex.Message);
                                        usedForegroundBitmap = scratch;
                                    }
                                }
                                else
                                    usedForegroundBitmap = scratch;
                            }

                            source_rt.Left = 0;
                            source_rt.Right = source_rt.Left + GHConstants.TileWidth;
                            source_rt.Top = 0;
                            source_rt.Bottom = source_rt.Top + GHConstants.TileHeight / 2;

                            target_rt.Left = 0;
                            target_rt.Right = jar_width * scale * targetscale;
                            target_rt.Top = 0;
                            target_rt.Bottom = jar_height * scale * targetscale;

                            canvas.Save();
                            try
                            {
                                canvas.Translate(dest_x, dest_y);
                                canvas.DrawBitmap(usedForegroundBitmap, source_rt, target_rt
    #if GNH_MAUI && !SKIASHARP_3119
                                    , SKSamplingOptions.Default
    #endif
                                    , paint);
                            }
                            finally
                            {
                                canvas.Restore();
                            }
                        }
                        finally
                        {
                            if (cacheLockTaken)
                                Monitor.Exit(_saveAutoDrawLock);
                            ownScratch?.Dispose();
                        }
                    }
                    paint.Color = SKColors.Black;
                }

                /*
                * AUTODRAW END
                */
            }

            /* Item property marks */
            if (((layer_idx == (int)layer_types.LAYER_OBJECT || layer_idx == (int)layer_types.LAYER_COVER_OBJECT) && otmp_round != null &&
            (otmp_round.Poisoned || otmp_round.ElementalEnchantment > 0 || otmp_round.MythicPrefix > 0 || otmp_round.MythicSuffix > 0 || otmp_round.Eroded != 0 || otmp_round.Eroded2 != 0 || otmp_round.Exceptionality > 0))
            ||
            ((layer_idx == (int)layer_types.LAYER_MISSILE) &&
                (currentLayerInfo.missile_poisoned != 0 || currentLayerInfo.missile_elemental_enchantment > 0
                    || currentLayerInfo.missile_eroded != 0 || currentLayerInfo.missile_eroded2 != 0 ||
                    currentLayerInfo.missile_exceptionality > 0 || currentLayerInfo.missile_mythic_prefix > 0 || currentLayerInfo.missile_mythic_suffix > 0))
            )
            {
                float y_start = scaled_y_padding;
                if (!is_inventory)
                {
                    if (tileflag_halfsize)
                    {
                        y_start += height / 2;
                    }
                    else
                    {
                        if (tileflag_normalobjmissile && !tileflag_fullsizeditem)
                            y_start += height / 4;
                        else
                            y_start += 0;
                    }
                }
                float x_start = scaled_x_padding;
                int mark_width = 8;
                int marks_per_row = GHConstants.TileWidth / mark_width;
                int mark_height = 24;
                int src_x = 0;
                int src_y = 0;
                int cnt = 0;
                bool poisoned = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_poisoned != 0 : otmp_round.Poisoned);
                byte elemental_enchantment = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_elemental_enchantment : otmp_round.ElementalEnchantment);
                byte exceptionality = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_exceptionality : otmp_round.Exceptionality);
                byte mythic_prefix = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_mythic_prefix : otmp_round.MythicPrefix);
                byte mythic_suffix = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_mythic_suffix : otmp_round.MythicSuffix);
                byte eroded = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_eroded : otmp_round.Eroded);
                byte eroded2 = (layer_idx == (int)layer_types.LAYER_MISSILE ? currentLayerInfo.missile_eroded2 : otmp_round.Eroded2);
                bool corrodeable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_CORRODEABLE) != 0 : otmp_round.OtypData.corrodeable != 0);
                bool rottable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_ROTTABLE) != 0 : otmp_round.OtypData.rottable != 0);
                bool flammable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_FLAMMABLE) != 0 : otmp_round.OtypData.flammable != 0);
                bool rustprone = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_RUSTPRONE) != 0 : otmp_round.OtypData.rustprone != 0);
                bool poisonable = (layer_idx == (int)layer_types.LAYER_MISSILE ? (currentLayerInfo.missile_flags & (ulong)LayerMissileFlags.MISSILE_FLAGS_POISONABLE) != 0 : otmp_round.OtypData.poisonable != 0);
                float dest_x = 0, dest_y = 0;

                for (item_property_mark_types ipm_idx = 0; ipm_idx < item_property_mark_types.MAX_ITEM_PROPERTY_MARKS; ipm_idx++)
                {
                    if (cnt >= 8)
                        break;

                    switch (ipm_idx)
                    {
                        case item_property_mark_types.ITEM_PROPERTY_MARK_POISONED:
                            if (!(poisoned && poisonable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_DEATH_MAGICAL:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.DEATH_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_FLAMING:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.FIRE_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_FREEZING:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.COLD_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ELECTRIFIED:
                            if (elemental_enchantment != (byte)elemental_enchantment_types.LIGHTNING_ENCHANTMENT)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_EXCEPTIONAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_EXCEPTIONAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ELITE:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_ELITE)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_CELESTIAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_CELESTIAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_PRIMORDIAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_PRIMORDIAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_INFERNAL:
                            if (exceptionality != (byte)exceptionality_types.EXCEPTIONALITY_INFERNAL)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_MYTHIC:
                            if ((mythic_prefix == 0 && mythic_suffix == 0) || (mythic_prefix > 0 && mythic_suffix > 0))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_LEGENDARY:
                            if (mythic_prefix == 0 || mythic_suffix == 0)
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_CORRODED:
                            if (!(eroded2 == 1 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_ROTTED:
                            if (!(eroded2 == 1 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_BURNT:
                            if (!(eroded == 1 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_RUSTY:
                            if (!(eroded == 1 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_CORRODED:
                            if (!(eroded2 == 2 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_ROTTED:
                            if (!(eroded2 == 2 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_BURNT:
                            if (!(eroded == 2 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_VERY_RUSTY:
                            if (!(eroded == 2 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_CORRODED:
                            if (!(eroded2 == 3 && corrodeable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_ROTTED:
                            if (!(eroded2 == 3 && rottable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_BURNT:
                            if (!(eroded == 3 && flammable))
                                continue;
                            break;
                        case item_property_mark_types.ITEM_PROPERTY_MARK_THOROUGHLY_RUSTY:
                            if (!(eroded == 3 && rustprone))
                                continue;
                            break;
                        case item_property_mark_types.MAX_ITEM_PROPERTY_MARKS:
                        default:
                            continue;
                    }

                    int src_tile = (int)game_ui_tile_types.ITEM_PROPERTY_MARKS + (int)ipm_idx / GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS;
                    src_x = (((int)ipm_idx % GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS) % marks_per_row) * mark_width;
                    src_y = (((int)ipm_idx % GHConstants.MAX_UI_TILE_8_x_24_COMPONENTS) / marks_per_row) * mark_height;
                    dest_x = 0;
                    dest_y = 0;

                    int item_xpos = ((int)GHConstants.TileWidth) / 2 - mark_width + (cnt % 2 != 0 ? 1 : -1) * ((cnt + 1) / 2) * mark_width;

                    dest_y = y_start + scaled_tile_height / 2 - (targetscale * scale * (float)(mark_height / 2));
                    dest_x = x_start + (targetscale * scale * (float)item_xpos);

                    int source_glyph = src_tile + GHApp.UITileOff;
                    int atile = GHApp.Glyph2Tile[source_glyph];
                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                    int at_x, at_y;
                    GHApp.TileSheetXY(atile, out at_x, out at_y);

                    SKRect source_rt = new SKRect();
                    source_rt.Left = at_x + src_x;
                    source_rt.Right = source_rt.Left + mark_width;
                    source_rt.Top = at_y + src_y;
                    source_rt.Bottom = source_rt.Top + mark_height;

                    SKRect target_rt = new SKRect();

                    target_rt.Left = tx + dest_x;
                    target_rt.Right = target_rt.Left + targetscale * scale * source_rt.Width;
                    target_rt.Top = ty + dest_y;
                    target_rt.Bottom = target_rt.Top + targetscale * scale * source_rt.Height;

                    StartProfiling(GHProfilingStyle.Bitmap);
                    UIUtils.MaybeFixRects(ref source_rt, ref target_rt, targetscale, usingGL, fixRects, fixFiltering);
                    canvas.DrawImage(TileMap[a_sheet_idx], source_rt, target_rt
#if GNH_MAUI
                        , new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest)
#endif
                    );
                    StopProfiling(GHProfilingStyle.Bitmap);

                    cnt++;
                }
            }
        }

        private void DrawChain(SKCanvas canvas, SKPaint paint, ref LayerInfo currentLayerInfo, int autodraw, bool autodraw_u_punished, float width, float height, float ty, float tx, float scale, float targetscale, bool usingGL, bool highFilterQuality, bool fixRects, bool fixFiltering)
        {
            int u_x = _local_ux;
            int u_y = _local_uy;
            if (_uChain != null && _uBall != null && (currentLayerInfo.layer_flags & (ulong)LayerFlags.LFLAGS_CAN_SEE) != 0)
            {
                int chain_x = _uChain.OtypData.obj_loc_x;
                int chain_y = _uChain.OtypData.obj_loc_y;
                int ball_x = _uBall.OtypData.obj_loc_x;
                int ball_y = _uBall.OtypData.obj_loc_y;
                if (GHUtils.isok(u_x, u_y) && GHUtils.isok(chain_x, chain_y) && GHUtils.isok(ball_x, ball_y))
                {
                    bool is_chain = (GHApp._autodraws[autodraw].draw_type == (int)autodraw_drawing_types.AUTODRAW_DRAW_CHAIN);
                    int chain_u_dx = (int)(u_x - chain_x);
                    int chain_u_dy = (int)(u_y - chain_y);
                    int chain_ball_dx = (int)(ball_x - chain_x);
                    int chain_ball_dy = (int)(ball_y - chain_y);
                    int u_ball_dx = (int)(u_x - chain_x);
                    int u_ball_dy = (int)(u_y - chain_y);

                    int source_glyph = autodraw_u_punished || autodraw == 0 ? (int)game_ui_tile_types.ITEM_AUTODRAW_GRAPHICS + GHApp.UITileOff : GHApp._autodraws[autodraw].source_glyph;
                    int dir_idx = GHApp._autodraws[autodraw].flags;
                    int atile = GHApp.Glyph2Tile[source_glyph];
                    int a_sheet_idx = GHApp.TileSheetIdx(atile);
                    //int at_x = GHApp.TileSheetX(atile, a_sheet_idx);
                    //int at_y = GHApp.TileSheetY(atile, a_sheet_idx);
                    int at_x, at_y;
                    GHApp.TileSheetXY(atile, out at_x, out at_y);
                    float adscale = scale * targetscale;
                    if (adscale == 0f)
                        adscale = 1f;

                    for (int n = 0; n < 2; n++)
                    {
                        int relevant_dx = autodraw_u_punished ? Math.Sign(n == 0 ? -chain_u_dx : 0) : is_chain ? Math.Sign(n == 0 ? chain_u_dx : chain_ball_dx) : Math.Sign(n == 0 ? 0 : -chain_ball_dx);
                        int relevant_dy = autodraw_u_punished ? Math.Sign(n == 0 ? -chain_u_dy : 0) : is_chain ? Math.Sign(n == 0 ? chain_u_dy : chain_ball_dy) : Math.Sign(n == 0 ? 1 : -chain_ball_dy);
                        bool hflip_link = !((relevant_dx > 0) != (relevant_dy > 0));
                        bool vflip_link = false;
                        int link_source_width = 16;
                        int link_source_height = 16;
                        float link_diff_x = relevant_dx != 0 && relevant_dy != 0 ? 5.35f : 10.0f;
                        float link_diff_y = relevant_dx != 0 && relevant_dy != 0 ? link_diff_x * 1.5f : 10.0f;
                        int mid_x = GHConstants.TileWidth / 2;
                        int mid_y = GHConstants.TileHeight / 2;
                        int dist_x = relevant_dx > 0 ? GHConstants.TileWidth - mid_x : mid_x;
                        int dist_y = relevant_dy > 0 ? GHConstants.TileHeight - mid_y : mid_y;
                        int ball_scale_additional_dist_y = (int)((float)(GHConstants.TileHeight / 2) * (1.0f - scale));
                        int ball_additional_scale_links = (int)Math.Ceiling((float)ball_scale_additional_dist_y / (float)(link_source_height / 2));
                        int links = 2 + 1 + ball_additional_scale_links + (int)Math.Min((float)(dist_y - link_source_height / 2) / link_diff_y, (float)(dist_x - link_source_width / 2) / link_diff_x);

                        if (!is_chain && !autodraw_u_punished && n == 0 && links > 1)
                            links = 1 + ball_additional_scale_links;
                        else if (autodraw_u_punished && n == 1 && links > 1)
                            links = 1;

                        if (dir_idx == 0)
                        {
                            if (relevant_dx != 0 || relevant_dy != 0)
                            {
                                for (int m = 0; m < links; m++)
                                {
                                    bool used_hflip_link = hflip_link;
                                    if (m >= links && (relevant_dx < 0 || relevant_dy < 0))
                                        used_hflip_link = !((-relevant_dx > 0) != (-relevant_dy > 0));

                                    int source_width = link_source_width;
                                    int source_height = link_source_height;
                                    int within_tile_source_x = relevant_dx != 0 && relevant_dy != 0 ? 32 : relevant_dy != 0 ? 16 : 0;
                                    int within_tile_source_y = 23 + ((m % 2) == 1 ? link_source_height : 0);
                                    float target_left_added = width / 2 - ((float)source_width * adscale / 2.0f) + (((float)relevant_dx * link_diff_x * (float)m) * adscale);
                                    float target_top_added = height / 2 - ((float)source_height * adscale / 2.0f) + (((float)relevant_dy * link_diff_y * (float)m) * adscale);
                                    if (target_left_added < 0)
                                    {
                                        /* Cut off from left ==> Move source x right and reduce width to fix, flipped: just reduce width */
                                        if (!used_hflip_link)
                                            within_tile_source_x += (int)((float)-target_left_added / adscale);

                                        source_width -= (int)(-target_left_added / adscale);
                                        if (source_width <= 0)
                                            continue;
                                        target_left_added = 0;
                                    }
                                    if (target_top_added < 0)
                                    {
                                        within_tile_source_y += (int)((float)-target_top_added / adscale);
                                        source_height -= (int)((float)-target_top_added / adscale);
                                        if (source_height <= 0)
                                            continue;
                                        target_top_added = 0;
                                    }
                                    float target_x = tx + target_left_added;
                                    float target_y = ty + target_top_added;
                                    float target_width = ((float)source_width * adscale);
                                    float target_height = ((float)source_height * adscale);
                                    if (target_x + target_width > tx + width)
                                    {
                                        /* Cut off from right ==>Just reduce width to fix, flipped: Move source x right and reduce width to fix */
                                        int source_diff = (int)((target_x + target_width - (tx + width)) / adscale);
                                        if (used_hflip_link)
                                            within_tile_source_x += source_diff;

                                        source_width -= source_diff;
                                        if (source_width <= 0)
                                            continue;
                                        target_width -= (target_x + target_width - (tx + width));
                                    }
                                    if (target_y + target_height > (ty + height))
                                    {
                                        int source_diff = (int)((target_y + target_height - (ty + height)) / adscale);
                                        source_height -= source_diff;
                                        if (source_height <= 0)
                                            continue;
                                        target_height -= (target_y + target_height - (ty + height));
                                    }

                                    int source_x = at_x + within_tile_source_x;
                                    int source_y = at_y + within_tile_source_y;
                                    SKRect sourcerect = new SKRect(source_x, source_y, source_x + source_width, source_y + source_height);
                                    SKRect targetrect = new SKRect(0, 0, target_width, target_height);
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(target_x + (hflip_link ? target_width : 0), target_y + (vflip_link ? target_height : 0));
                                        canvas.Scale(hflip_link ? -1 : 1, vflip_link ? -1 : 1, 0, 0);
                                        UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                        canvas.DrawImage(TileMap[a_sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                            paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }
                        }
                        else if (dir_idx > 0)
                        {
                            if (relevant_dx != 0 && relevant_dy != 0)
                            {
                                int added_source_x = 0, added_source_y = 0;
                                float added_target_x = 0, added_target_y = 0;
                                bool draw_link = false;

                                if (relevant_dx < 0 && relevant_dy < 0)
                                {
                                    if (dir_idx == 2)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 3)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = 0;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx > 0 && relevant_dy < 0)
                                {
                                    if (dir_idx == 4)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = 0;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 3)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx < 0 && relevant_dy > 0)
                                {
                                    if (dir_idx == 2)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 1)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = 0;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                }
                                else if (relevant_dx > 0 && relevant_dy > 0)
                                {
                                    if (dir_idx == 4)
                                    {
                                        added_source_x = 0;
                                        added_source_y = 0;
                                        added_target_x = 0;
                                        added_target_y = GHConstants.TileHeight - 8;
                                        draw_link = true;
                                    }
                                    else if (dir_idx == 1)
                                    {
                                        added_source_x = 8;
                                        added_source_y = 8;
                                        added_target_x = GHConstants.TileWidth - 8;
                                        added_target_y = 0;
                                        draw_link = true;
                                    }
                                }
                                if (draw_link)
                                {
                                    int source_width = 8;
                                    int source_height = 8;
                                    int within_tile_source_x = 32 + added_source_x;
                                    int within_tile_source_y = 23 + ((links + 1 % 2) == 1 ? link_source_height : 0) + added_source_y;
                                    float target_x = tx + ((float)(added_target_x) * adscale);
                                    float target_y = ty + ((float)(added_target_y) * adscale);
                                    float target_width = ((float)source_width * adscale);
                                    float target_height = ((float)source_height * adscale);
                                    int source_x = at_x + within_tile_source_x;
                                    int source_y = at_y + within_tile_source_y;

                                    SKRect sourcerect = new SKRect(source_x, source_y, source_x + source_width, source_y + source_height);
                                    SKRect targetrect = new SKRect(0, 0, target_width, target_height);
                                    canvas.Save();
                                    try
                                    {
                                        canvas.Translate(target_x + (hflip_link ? target_width : 0), target_y + (vflip_link ? target_height : 0));
                                        canvas.Scale(hflip_link ? -1 : 1, vflip_link ? -1 : 1, 0, 0);
                                        UIUtils.MaybeFixRects(ref sourcerect, ref targetrect, targetscale, usingGL, fixRects, fixFiltering);
                                        canvas.DrawImage(TileMap[a_sheet_idx], sourcerect, targetrect,
#if GNH_MAUI
                                            new SKSamplingOptions(highFilterQuality ? SKFilterMode.Linear : SKFilterMode.Nearest),
#endif
                                            paint);
                                    }
                                    finally
                                    {
                                        canvas.Restore();
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        private SKImage GetStatIcon(int i)
        {
            SKImage statIcon;
            switch (i)
            {
                default:
                case 0:
                    statIcon = GHApp._statusStrBitmap;
                    break;
                case 1:
                    statIcon = GHApp._statusDexBitmap;
                    break;
                case 2:
                    statIcon = GHApp._statusConBitmap;
                    break;
                case 3:
                    statIcon = GHApp._statusIntBitmap;
                    break;
                case 4:
                    statIcon = GHApp._statusWisBitmap;
                    break;
                case 5:
                    statIcon = GHApp._statusChaBitmap;
                    break;
            }
            return statIcon;
        }

        private SKImage GetAlignmentIcon(string alignment)
        {
            return GHApp._statusAlignmentLawfulBitmap;
            //if (alignment == null || alignment.Length < 3)
            //    return GHApp._statusAlignmentUnknownBitmap;
            //else
            //{
            //    string lcAlign = alignment.Substring(0, 3).ToLower();
            //    if (lcAlign == "law")
            //        return GHApp._statusAlignmentLawfulBitmap;
            //    else if (lcAlign == "neu")
            //        return GHApp._statusAlignmentNeutralBitmap;
            //    else if (lcAlign == "cha")
            //        return GHApp._statusAlignmentChaoticBitmap;
            //    else
            //        return GHApp._statusAlignmentUnknownBitmap;
            //}
        }

        private ConcurrentDictionary<long, TouchEntry> TouchDictionary = new ConcurrentDictionary<long, TouchEntry>();
        private readonly object _mapOffsetLock = new object();
        public float _mapOffsetX = 0;
        public float _mapOffsetY = 0;
        public float _mapMiniOffsetX = 0;
        public float _mapMiniOffsetY = 0;
        private readonly object _statusOffsetLock = new object();
        public float _statusOffsetY = 0;
        public float _statusLargestBottom = 0;
        public float _statusClipBottom = 0;
        private bool _touchMoved = false;
        private bool _touchWithinSkillButton = false;
        private bool _touchWithinPoleButton = false;
        private bool _touchWithinPrevWepButton = false;
        private bool _touchWithinMonsterButton = false;
        private bool _touchWithinEffectsButton = false;
        private bool _touchWithinHealthOrb = false;
        private bool _touchWithinManaOrb = false;
        private bool _touchWithinStatusBar = false;
        private uint _touchWithinPet = 0;
        private bool _touchWithinYouButton = false;
        private int _touchWithinContextButton = 0;
        private bool _touchWithinButtonDeadZone = false;
        private bool _touchWithinDashboardToggle = false;
        private bool _touchWithinDashboardLogToggle = false;
        private object _savedSender = null;
        private SKTouchEventArgs _savedEventArgs = null;


        private float _interlockedMessageScrollOffset = 0;
        private float InterlockedMessageScrollOffset { get { return Interlocked.CompareExchange(ref _interlockedMessageScrollOffset, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMessageScrollOffset, value); } }
        public float _interlockedMessageSmallestTop = 0;
        private float InterlockedMessageSmallestTop { get { return Interlocked.CompareExchange(ref _interlockedMessageSmallestTop, 0.0f, 0.0f); } set { Interlocked.Exchange(ref _interlockedMessageSmallestTop, value); } }
        private readonly object _messageScrollLock = new object();
        public float _messageScrollOffset = 0;
        private float _messageScrollSpeed = 0; /* pixels per second */
        private bool _messageScrollSpeedRecordOn = false;
        private DateTime _messageScrollSpeedStamp;
        List<TouchSpeedRecord> _messageScrollSpeedRecords = new List<TouchSpeedRecord>();
        private bool _messageScrollSpeedOn = false;
        private DateTime _messageScrollSpeedReleaseStamp;


        private void canvasView_Touch(object sender, SKTouchEventArgs e)
        {
            canvasView_Touch_MainPage(sender, e);
        }

        private readonly object _uiRectLock = new object();
        private SKRect _uiStatusBarRect;
        private SKRect _uiHealthRect;
        private SKRect _uiManaRect;
        private SKRect _uiSkillRect;
        private SKRect _uiPoleRect;
        private SKRect _uiPrevWepRect;
        private SKRect _uiMonsterRect;
        private SKRect _uiEffectsRect;
        private SKRect _uiYouRect;
        private SKRect _uiDashboardPanelToggleRect;
        private SKRect _uiDashboardLogToggleRect;
        private SKRect _uiLeftButtonsDeadZoneRect;
        private SKRect _uiContextFullColumnsDeadZoneRect;
        private SKRect _uiContextPartialColumnDeadZoneRect;
        private int _uiMapCursorX = -1;
        private int _uiMapCursorY = -1;

        private SKRect _uiLocalStatusBarRect;
        private SKRect _uiLocalHealthRect;
        private SKRect _uiLocalManaRect;
        private SKRect _uiLocalSkillRect;
        private SKRect _uiLocalPoleRect;
        private SKRect _uiLocalPrevWepRect;
        private SKRect _uiLocalMonsterRect;
        private SKRect _uiLocalEffectsRect;
        private SKRect _uiLocalYouRect;
        private SKRect _uiLocalDashboardPanelToggleRect;
        private SKRect _uiLocalDashboardLogToggleRect;
        private SKRect _uiLocalLeftButtonsDeadZoneRect;
        private SKRect _uiLocalContextFullColumnsDeadZoneRect;
        private SKRect _uiLocalContextPartialColumnDeadZoneRect;
        private int _uiLocalMapCursorX = -1;
        private int _uiLocalMapCursorY = -1;

        private void canvasView_Touch_MainPage(object sender, SKTouchEventArgs e)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            if (curGame != null)
            {
                bool lockTaken = false;
                //lock (_uiRectLock)
                try
                {
                    Monitor.TryEnter(_uiRectLock, ref lockTaken);
                    if (lockTaken)
                    {
                        _uiLocalStatusBarRect = _uiStatusBarRect;
                        _uiLocalHealthRect = _uiHealthRect;
                        _uiLocalManaRect = _uiManaRect;
                        _uiLocalSkillRect = _uiSkillRect;
                        _uiLocalPoleRect = _uiPoleRect;
                        _uiLocalPrevWepRect = _uiPrevWepRect;
                        _uiLocalMonsterRect = _uiMonsterRect;
                        _uiLocalEffectsRect = _uiEffectsRect;
                        _uiLocalYouRect = _uiYouRect;
                        _uiLocalDashboardPanelToggleRect = _uiDashboardPanelToggleRect;
                        _uiLocalDashboardLogToggleRect = _uiDashboardLogToggleRect;
                        _uiLocalLeftButtonsDeadZoneRect = _uiLeftButtonsDeadZoneRect;
                        _uiLocalContextFullColumnsDeadZoneRect = _uiContextFullColumnsDeadZoneRect;
                        _uiLocalContextPartialColumnDeadZoneRect = _uiContextPartialColumnDeadZoneRect;
                        _uiLocalMapCursorX = _uiMapCursorX;
                        _uiLocalMapCursorY = _uiMapCursorY;
                    }
                }
                finally
                {
                    if (lockTaken)
                        Monitor.Exit(_uiRectLock);
                }
                lockTaken = false;

                switch (e?.ActionType)
                {
                    case SKTouchAction.Entered:
                        break;
                    case SKTouchAction.Pressed:
                        _savedSender = null;
                        _savedEventArgs = null;
                        _touchWithinSkillButton = false;
                        _touchWithinPoleButton = false;
                        _touchWithinPrevWepButton = false;
                        _touchWithinMonsterButton = false;
                        _touchWithinEffectsButton = false;
                        _touchWithinHealthOrb = false;
                        _touchWithinManaOrb = false;
                        _touchWithinStatusBar = false;
                        _touchWithinPet = 0;
                        _touchWithinYouButton = false;
                        _touchWithinContextButton = 0;
                        _touchWithinButtonDeadZone = false;
                        _touchWithinDashboardToggle = false;
                        _touchWithinDashboardLogToggle = false;

                        if (TouchDictionary.ContainsKey(e.Id))
                            TouchDictionary[e.Id] = new TouchEntry(e.Location, DateTime.Now);
                        else
                            TouchDictionary.TryAdd(e.Id, new TouchEntry(e.Location, DateTime.Now));

                        if (TouchDictionary.Count > 1)
                            _touchMoved = true;
                        else if (!ForceAllMessages && !ShowExtendedStatusBar)
                        {
                            uint m_id = 0;
                            int cmd = 0;
                            /* The dashboard overlays the pet row, so its toggles are
                               tested first; an undrawn toggle has an empty rect */
                            if (_uiLocalDashboardPanelToggleRect.Contains(e.Location))
                            {
                                _touchWithinDashboardToggle = true;
                            }
                            else if (_uiLocalDashboardLogToggleRect.Contains(e.Location))
                            {
                                _touchWithinDashboardLogToggle = true;
                            }
                            else if (_uiLocalSkillRect.Contains(e.Location))
                            {
                                _touchWithinSkillButton = true;
                            }
                            else if (_uiLocalPoleRect.Contains(e.Location))
                            {
                                _touchWithinPoleButton = true;
                            }
                            else if (_uiLocalPrevWepRect.Contains(e.Location))
                            {
                                _touchWithinPrevWepButton = true;
                            }
                            else if (_uiLocalMonsterRect.Contains(e.Location))
                            {
                                _touchWithinMonsterButton = true;
                            }
                            else if (_uiLocalEffectsRect.Contains(e.Location))
                            {
                                _touchWithinEffectsButton = true;
                            }
                            else if (_uiLocalHealthRect.Contains(e.Location))
                            {
                                _touchWithinHealthOrb = true;
                            }
                            else if (_uiLocalManaRect.Contains(e.Location))
                            {
                                _touchWithinManaOrb = true;
                            }
                            else if (_uiLocalStatusBarRect.Contains(e.Location))
                            {
                                _touchWithinStatusBar = true;
                            }
                            else if ((cmd = PointWithinContextMenuButton(e.Location)) != 0)
                            {
                                _touchWithinContextButton = cmd;
                            }
                            else if (!ShowDirections && !ShowNumberPad && ShowPets && (m_id = PetRectContains(e.Location)) != 0)
                            {
                                _touchWithinPet = m_id;
                            }
                            else if (!ShowDirections && !ShowNumberPad
                                && (_uiLocalLeftButtonsDeadZoneRect.Contains(e.Location)
                                    || _uiLocalContextFullColumnsDeadZoneRect.Contains(e.Location)
                                    || _uiLocalContextPartialColumnDeadZoneRect.Contains(e.Location)))
                            {
                                _touchWithinButtonDeadZone = true;
                            }
                            else if (!MapLookMode && !MapTravelMode)
                            {
                                _savedSender = sender;
                                _savedEventArgs = e;
#if GNH_MAUI
                                var timer = Microsoft.Maui.Controls.Application.Current.Dispatcher.CreateTimer();
                                timer.Interval = TimeSpan.FromSeconds(GHConstants.MoveByHoldingDownThreshold);
                                timer.IsRepeating = true;
                                timer.Tick += (s, e) => { if(!DoMoveByHoldingDown()) timer.Stop(); };
                                timer.Start();
#else
                                Device.StartTimer(TimeSpan.FromSeconds(GHConstants.MoveByHoldingDownThreshold), () =>
                                {
                                    return DoMoveByHoldingDown();
                                });
#endif
                            }
                        }
                        else if (ShowExtendedStatusBar)
                        {
                            if (_uiLocalYouRect.Contains(e.Location))
                            {
                                _touchWithinYouButton = true;
                            }
                        }
                        else if (ForceAllMessages)
                        {
                            lock (_messageScrollLock)
                            {
                                _messageScrollSpeed = 0;
                                _messageScrollSpeedOn = false;
                                _messageScrollSpeedRecordOn = false;
                                _messageScrollSpeedRecords.Clear();
                            }
                        }
                        e.Handled = true;
                        break;
                    case SKTouchAction.Moved:
                        {
                            TouchEntry entry;
                            bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                            if (res)
                            {
                                SKPoint anchor = entry.Location;

                                float diffX = e.Location.X - anchor.X;
                                float diffY = e.Location.Y - anchor.Y;
                                if (float.IsNaN(diffX) || float.IsNaN(diffY) || float.IsInfinity(diffX) || float.IsInfinity(diffY))
                                    break;
                                float dist = (float)Math.Sqrt((Math.Pow(diffX, 2) + Math.Pow(diffY, 2)));

                                if (TouchDictionary.Count == 1)
                                {
                                    if (_touchWithinSkillButton || _touchWithinPoleButton || _touchWithinPrevWepButton || _touchWithinMonsterButton || _touchWithinEffectsButton || _touchWithinHealthOrb || _touchWithinManaOrb || _touchWithinStatusBar || (_touchWithinPet > 0 && !ShowDirections && !ShowNumberPad) || _touchWithinYouButton || _touchWithinContextButton != 0 || _touchWithinButtonDeadZone || _touchWithinDashboardToggle || _touchWithinDashboardLogToggle)
                                    {
                                        /* Do nothing */
                                    }
                                    else if (!MapLookMode && !MapTravelMode && !ForceAllMessages && !ShowExtendedStatusBar)
                                    {
                                        /* Move the save location */
                                        _savedSender = sender;
                                        _savedEventArgs = e;
                                    }
                                    else if (/*!ZoomMiniMode && */ (dist > GHConstants.MoveDistanceThreshold ||
                                        (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond > GHConstants.MoveOrPressTimeThreshold
                                           ))
                                    {
                                        /* Just one finger => Move the map */
                                        if (diffX != 0 || diffY != 0)
                                        {
                                            if (ShowExtendedStatusBar)
                                            {
                                                lock (_statusOffsetLock)
                                                {
                                                    if (diffY < 0)
                                                    {
                                                        if (_statusLargestBottom > _statusClipBottom)
                                                        {
                                                            _statusOffsetY += -Math.Min(_statusLargestBottom - _statusClipBottom, -diffY);
                                                        }
                                                    }
                                                    else
                                                        _statusOffsetY += diffY;

                                                    if (_statusOffsetY > 0)
                                                    {
                                                        _statusOffsetY = 0;
                                                    }
                                                }
                                            }
                                            else if (ForceAllMessages)
                                            {
                                                //lock (_messageScrollLock)
                                                //{
                                                //    if (diffY > 0)
                                                //    {
                                                //        if (_messageSmallestTop < 0)
                                                //        {
                                                //            _messageScrollOffset += Math.Min(-_messageSmallestTop, diffY);
                                                //        }
                                                //    }
                                                //    else
                                                //        _messageScrollOffset += diffY;

                                                //    if (_messageScrollOffset < 0)
                                                //    {
                                                //        _messageScrollOffset = 0;
                                                //    }
                                                //}

                                                DateTime now = DateTime.Now;
                                                /* Do not scroll within button press time threshold, unless large move */
                                                long millisecs_elapsed = (now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                                if (dist > GHConstants.MoveDistanceThreshold || millisecs_elapsed > GHConstants.MoveOrPressTimeThreshold)
                                                {
                                                    float canvasheight;
                                                    lock (_savedCanvasLock)
                                                    {
                                                        canvasheight = _savedCanvasHeight;
                                                    }
                                                    if (canvasheight == 0f)
                                                        canvasheight = 1f;
                                                    lock (_messageScrollLock)
                                                    {
                                                        float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                                        float stretchLimit = GHConstants.ScrollStretchLimit * canvasheight;
                                                        float stretchConstant = GHConstants.ScrollConstantStretch * canvasheight;
                                                        float stretchLimitPlusConstant = stretchLimit + stretchConstant;
                                                        if (stretchLimitPlusConstant == 0f)
                                                            stretchLimitPlusConstant = 1f;
                                                        float adj_factor = 1.0f;
                                                        if (_messageScrollOffset > topScrollLimit)
                                                            adj_factor = _messageScrollOffset >= topScrollLimit + stretchLimit ? 0 : (1 - ((_messageScrollOffset - topScrollLimit + stretchConstant) / stretchLimitPlusConstant));
                                                        else if (_messageScrollOffset < 0)
                                                            adj_factor = _messageScrollOffset < 0 - stretchLimit ? 0 : (1 - ((0 - (_messageScrollOffset - stretchConstant)) / stretchLimitPlusConstant));

                                                        float adj_diffY = diffY * adj_factor;
                                                        _messageScrollOffset += adj_diffY;

                                                        if (_messageScrollOffset > stretchLimit + topScrollLimit)
                                                            _messageScrollOffset = stretchLimit;
                                                        else if (_messageScrollOffset < 0 - stretchLimit)
                                                            _messageScrollOffset = 0 - stretchLimit;
                                                        else
                                                        {
                                                            /* Calculate duration since last touch move */
                                                            float duration = 0;
                                                            if (!_messageScrollSpeedRecordOn)
                                                            {
                                                                duration = (float)millisecs_elapsed / 1000f;
                                                                _messageScrollSpeedRecordOn = true;
                                                            }
                                                            else
                                                            {
                                                                duration = ((float)(now.Ticks - _messageScrollSpeedStamp.Ticks) / TimeSpan.TicksPerMillisecond) / 1000f;
                                                            }
                                                            _messageScrollSpeedStamp = now;

                                                            /* Discard speed records to the opposite direction */
                                                            if (_messageScrollSpeedRecords.Count > 0)
                                                            {
                                                                int prevsgn = Math.Sign(_messageScrollSpeedRecords[0].Distance);
                                                                if (diffY != 0 && prevsgn != 0 && Math.Sign(diffY) != prevsgn)
                                                                    _messageScrollSpeedRecords.Clear();
                                                            }

                                                            /* Add a new speed record */
                                                            _messageScrollSpeedRecords.Insert(0, new TouchSpeedRecord(diffY, duration, now));

                                                            /* Discard too old records */
                                                            while (_messageScrollSpeedRecords.Count > 0)
                                                            {
                                                                long lastrecord_ms = (now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                                                    _messageScrollSpeedRecords.RemoveAt(_messageScrollSpeedRecords.Count - 1);
                                                                else
                                                                    break;
                                                            }

                                                            /* Sum up the distances and durations of current records to get an average */
                                                            float totaldistance = 0;
                                                            float totalsecs = 0;
                                                            foreach (TouchSpeedRecord r in _messageScrollSpeedRecords)
                                                            {
                                                                totaldistance += r.Distance;
                                                                totalsecs += r.Duration;
                                                            }
                                                            _messageScrollSpeed = totaldistance / Math.Max(0.001f, totalsecs);
                                                            _messageScrollSpeedOn = false;
                                                        }
                                                        InterlockedMessageScrollOffset = _messageScrollOffset;
                                                    }
                                                }
                                            }
                                            else if (!_performanceSuiteMode)
                                            {
                                                float mapWidth;
                                                float mapHeight;
                                                lock (_tileSizeLock)
                                                {
                                                    mapWidth = _mapWidth;
                                                    mapHeight = _mapHeight;
                                                }
                                                lock (_mapOffsetLock)
                                                {
                                                    if (ZoomMiniMode)
                                                    {
                                                        _mapMiniOffsetX += diffX;
                                                        _mapMiniOffsetY += diffY;
                                                        if (mapWidth > 0 && Math.Abs(_mapMiniOffsetX) > 1 * mapWidth)
                                                        {
                                                            _mapMiniOffsetX = 1 * mapWidth * Math.Sign(_mapMiniOffsetX);
                                                        }
                                                        if (mapHeight > 0 && Math.Abs(_mapMiniOffsetY) > 1 * mapHeight)
                                                        {
                                                            _mapMiniOffsetY = 1 * mapHeight * Math.Sign(_mapMiniOffsetY);
                                                        }
                                                    }
                                                    else
                                                    {
                                                        _mapOffsetX += diffX;
                                                        _mapOffsetY += diffY;
                                                        if (mapWidth > 0 && Math.Abs(_mapOffsetX) > 10 * mapWidth)
                                                        {
                                                            _mapOffsetX = 10 * mapWidth * Math.Sign(_mapOffsetX);
                                                        }
                                                        if (mapHeight > 0 && Math.Abs(_mapOffsetY) > 10 * mapHeight)
                                                        {
                                                            _mapOffsetY = 10 * mapHeight * Math.Sign(_mapOffsetY);
                                                        }
                                                    }
                                                }
                                            }

                                            entry.Location = e.Location;
                                            _touchMoved = true;
                                        }
                                    }

                                }
                                else /* Two or more fingers */
                                {
                                    _savedSender = null;
                                    _savedEventArgs = null;
                                    _touchWithinSkillButton = false;
                                    _touchWithinPoleButton = false;
                                    _touchWithinPrevWepButton = false;
                                    _touchWithinMonsterButton = false;
                                    _touchWithinEffectsButton = false;
                                    _touchWithinHealthOrb = false;
                                    _touchWithinManaOrb = false;
                                    _touchWithinStatusBar = false;
                                    _touchWithinPet = 0;
                                    _touchWithinYouButton = false;
                                    _touchWithinContextButton = 0;
                                    _touchWithinButtonDeadZone = false;
                                    _touchWithinDashboardToggle = false;
                                    _touchWithinDashboardLogToggle = false;

                                    SKPoint prevloc = entry.Location;
                                    SKPoint curloc = e.Location;

                                    /* The pinch pair is the two fingers that touched down first, so an
                                       extra finger or a resting palm neither changes nor stops the gesture */
                                    long first_key = 0, second_key = 0;
                                    TouchEntry first_entry = null, second_entry = null;
                                    foreach (KeyValuePair<long, TouchEntry> kvp in TouchDictionary)
                                    {
                                        TouchEntry te = kvp.Value;
                                        if (te == null)
                                            continue;
                                        if (first_entry == null || te.PressTime < first_entry.PressTime
                                            || (te.PressTime == first_entry.PressTime && kvp.Key < first_key))
                                        {
                                            second_key = first_key;
                                            second_entry = first_entry;
                                            first_key = kvp.Key;
                                            first_entry = te;
                                        }
                                        else if (second_entry == null || te.PressTime < second_entry.PressTime
                                            || (te.PressTime == second_entry.PressTime && kvp.Key < second_key))
                                        {
                                            second_key = kvp.Key;
                                            second_entry = te;
                                        }
                                    }

                                    /* Pointer id 0 is an ordinary id on Android, so pair membership is
                                       decided by identity rather than by a sentinel key */
                                    TouchEntry other_entry = null;
                                    if (first_entry != null && second_entry != null)
                                    {
                                        if (e.Id == first_key)
                                            other_entry = second_entry;
                                        else if (e.Id == second_key)
                                            other_entry = first_entry;
                                    }

                                    /* Two-finger zoom applies to the map only; the message and status
                                       overlays own the screen while they are up */
                                    if (other_entry != null && !ForceAllMessages && !ShowExtendedStatusBar && !_performanceSuiteMode /* && !ZoomMiniMode */)
                                    {
                                        SKPoint otherloc = other_entry.Location;
                                        float prevdist = (float)Math.Sqrt((Math.Pow((double)otherloc.X - (double)prevloc.X, 2) + Math.Pow((double)otherloc.Y - (double)prevloc.Y, 2)));
                                        float curdist = (float)Math.Sqrt((Math.Pow((double)otherloc.X - (double)curloc.X, 2) + Math.Pow((double)otherloc.Y - (double)curloc.Y, 2)));
                                        /* Below this separation the ratio is dominated by noise; NaN
                                           coordinates fail both comparisons and are skipped here */
                                        if (prevdist > GHConstants.MinimumPinchDistance && curdist > GHConstants.MinimumPinchDistance)
                                        {
                                            float ratio = curdist / prevdist;
                                            if (ratio > GHConstants.MaximumPinchRatioPerEvent)
                                                ratio = GHConstants.MaximumPinchRatioPerEvent;
                                            else if (ratio < 1.0f / GHConstants.MaximumPinchRatioPerEvent)
                                                ratio = 1.0f / GHConstants.MaximumPinchRatioPerEvent;
                                            AdjustZoomByRatio(ratio, curloc, prevloc, otherloc);
                                            MapFontShowPercentageDecimal = false;
                                        }
                                    }

                                    /* Updated for every finger, so no stored location goes stale while a
                                       third finger rests on the screen */
                                    entry.Location = e.Location;
                                    _touchMoved = true;
                                }
                            }
                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Released:
                        {
                            _savedSender = null;
                            _savedEventArgs = null;

                            if(ForceAllMessages)
                            {
                                TouchEntry entry;
                                bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                                if (res)
                                {
                                    long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;
                                    if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_touchMoved)
                                    {
                                        ToggleMessageNumberButton_Clicked(sender, e);
                                    }
                                    else if (TouchDictionary.Count == 1) /* Not removed yet */
                                    {
                                        float canvasheight;
                                        lock (_savedCanvasLock)
                                        {
                                            canvasheight = _savedCanvasHeight;
                                        }
                                        lock (_messageScrollLock)
                                        {
                                            float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                            long lastrecord_ms = 0;
                                            if (_messageScrollSpeedRecords.Count > 0)
                                            {
                                                lastrecord_ms = (DateTime.Now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                            }

                                            if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                            {
                                                if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                                    || Math.Abs(_messageScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                                    _messageScrollSpeed = 0;

                                                _messageScrollSpeedOn = true;
                                                _messageScrollSpeedReleaseStamp = DateTime.Now;
                                            }
                                            else if (lastrecord_ms > GHConstants.ScrollRecordThreshold)
                                            {
                                                _messageScrollSpeedOn = false;
                                                _messageScrollSpeed = 0;
                                            }
                                            else if (Math.Abs(_messageScrollSpeed) >= GHConstants.ScrollSpeedThreshold * canvasheight)
                                            {
                                                _messageScrollSpeedOn = true;
                                                _messageScrollSpeedReleaseStamp = DateTime.Now;
                                            }
                                            else
                                            {
                                                _messageScrollSpeedOn = false;
                                                _messageScrollSpeed = 0;
                                            }
                                            _messageScrollSpeedRecordOn = false;
                                            _messageScrollSpeedRecords.Clear();
                                        }
                                        _touchMoved = false;
                                    }
                                }
                            }
                            else if (_performanceSuiteMode)
                            {
                                /* The view is fixed during a performance suite */
                            }
                            else if (_touchWithinDashboardToggle)
                            {
                                DebugDashboardCollapsed = !DebugDashboardCollapsed;
                                Preferences.Set("DebugDashboardCollapsed", DebugDashboardCollapsed);
                            }
                            else if (_touchWithinDashboardLogToggle)
                            {
                                DebugDashboardLogCollapsed = !DebugDashboardLogCollapsed;
                                Preferences.Set("DebugDashboardLogCollapsed", DebugDashboardLogCollapsed);
                            }
                            else if (_touchWithinSkillButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, (int)'S');
                            }
                            else if (_touchWithinPoleButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('P'));
                            }
                            else if (_touchWithinPrevWepButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('W'));
                            }
                            else if (_touchWithinMonsterButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('M'));
                            }
                            else if (_touchWithinEffectsButton && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, GHUtils.Meta('Z'));
                            }
                            else if (_touchWithinContextButton != 0 && !PlayingReplay)
                            {
                                GenericButton_Clicked(sender, e, _touchWithinContextButton);
                            }
                            else if (_touchWithinHealthOrb)
                            {
                                ShowMaxHealthInOrb = !ShowMaxHealthInOrb;
                            }
                            else if (_touchWithinManaOrb)
                            {
                                ShowMaxManaInOrb = !ShowMaxManaInOrb;
                            }
                            else if (_touchWithinStatusBar)
                            {
                                ShowExtendedStatusBar = !ShowExtendedStatusBar;
                                //if (ShowExtendedStatusBar)
                                //    ToggleShowUI();
                                lock (_statusOffsetLock)
                                {
                                    _statusOffsetY = 0.0f;
                                }
                            }
                            else if (_touchWithinYouButton && !PlayingReplay)
                            {
                                ShowExtendedStatusBar = false;
                                GenericButton_Clicked(sender, e, (int)'}');
                            }
                            else if (_touchWithinPet > 0 && !ShowDirections && !ShowNumberPad && !PlayingReplay)
                            {
                                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.SetPetMID, _touchWithinPet));
                                curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, (int)'{'));
                            }
                            else if (_touchWithinButtonDeadZone)
                            {
                                /* Missed touch near a canvas button group */
                            }
                            else if (!PlayingReplay || ShowExtendedStatusBar)
                            {
                                TouchEntry entry;
                                bool res = TouchDictionary.TryGetValue(e.Id, out entry);
                                if (res)
                                {
                                    long elapsedms = (DateTime.Now.Ticks - entry.PressTime.Ticks) / TimeSpan.TicksPerMillisecond;

                                    if (elapsedms <= GHConstants.MoveOrPressTimeThreshold && !_touchMoved)
                                    {
                                        if (ShowExtendedStatusBar)
                                        {
                                            ShowExtendedStatusBar = false;
                                            lock (_statusOffsetLock)
                                            {
                                                _statusOffsetY = 0.0f;
                                            }
                                        }
                                        else
                                            IssueNHCommandViaTouch(sender, e);
                                    }
                                }
                            }
                            if (TouchDictionary.ContainsKey(e.Id))
                            {
                                TouchEntry removedEntry;
                                TouchDictionary.TryRemove(e.Id, out removedEntry);
                            }
                            else
                                TouchDictionary.Clear(); /* Something's wrong; reset the touch dictionary */

                            if (TouchDictionary.Count == 0)
                                _touchMoved = false;

                            e.Handled = true;
                        }
                        break;
                    case SKTouchAction.Cancelled:
                        // WORKAROUND(WA-SKIASHARP-0010): Android touch cancel reaches only one pointer
                        /* Android reports a cancelled gesture once, for ActionIndex only, so the
                           other pointers never receive an event of their own */
                        ResetMainCanvasTouchState();

                        if(ForceAllMessages)
                        {
                            float canvasheight;
                            lock (_savedCanvasLock)
                            {
                                canvasheight = _savedCanvasHeight;
                            }
                            lock (_messageScrollLock)
                            {
                                float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                                if (_messageScrollOffset > topScrollLimit || _messageScrollOffset < 0)
                                {
                                    long lastrecord_ms = 0;
                                    if (_messageScrollSpeedRecords.Count > 0)
                                    {
                                        lastrecord_ms = (DateTime.Now.Ticks - _messageScrollSpeedRecords[_messageScrollSpeedRecords.Count - 1].TimeStamp.Ticks) / TimeSpan.TicksPerMillisecond;
                                    }

                                    if (lastrecord_ms > GHConstants.ScrollRecordThreshold
                                        || Math.Abs(_messageScrollSpeed) < GHConstants.ScrollSpeedThreshold * canvasheight)
                                        _messageScrollSpeed = 0;

                                    _messageScrollSpeedOn = true;
                                    _messageScrollSpeedReleaseStamp = DateTime.Now;
                                }
                            }
                        }
                        e.Handled = true;
                        break;
                    case SKTouchAction.Exited:
                        break;
                    case SKTouchAction.WheelChanged:
                        break;
                    default:
                        break;
                }
            }
        }

        private readonly object _uiContextMenuRectLock = new object();
        private List<ContextMenuButton> _uiContextMenuData = new List<ContextMenuButton>(10);
        private List<SKRect> _uiContextMenuRects = new List<SKRect>(10);

        private int PointWithinContextMenuButton(SKPoint point)
        {
            lock (_uiContextMenuRectLock)
            {
                int cbIdx = -1;
                foreach (ContextMenuButton cmb in _uiContextMenuData)
                {
                    cbIdx++;
                    if (cbIdx < _uiContextMenuRects.Count && _uiContextMenuRects[cbIdx].Contains(point))
                        return cmb?.BtnCommand ?? 0;
                }
            }
            return 0;

        }

        /* Bounding box of the non-empty rects; undrawn buttons keep an empty rect at the origin */
        private static void AddToBoundingRect(ref SKRect bounds, SKRect rect)
        {
            if (rect.IsEmpty)
                return;
            bounds = bounds.IsEmpty ? rect : SKRect.Union(bounds, rect);
        }

        private static void InflateNonEmptyRect(ref SKRect rect, float margin)
        {
            if (!rect.IsEmpty)
                rect.Inflate(margin, margin);
        }

        private void AdjustZoomByRatio(float ratio, SKPoint curloc, SKPoint prevloc, SKPoint otherloc)
        {
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0)
                return;

            float curfontsize = ZoomMiniMode ? MapFontMiniRelativeSize : ZoomAlternateMode ? MapFontAlternateSize : MapFontSize;
            float newfontsize = curfontsize * ratio;
            SetZoomFontSize(newfontsize, curloc, prevloc, otherloc);
        }

        private void SetZoomFontSize(float newfontsize, SKPoint curloc, SKPoint prevloc, SKPoint otherloc)
        {
            bool zoomMiniMode = ZoomMiniMode;
            bool zoomAlternateMode = ZoomAlternateMode;
            float curfontsize = zoomMiniMode ? MapFontMiniRelativeSize : zoomAlternateMode ? MapFontAlternateSize : MapFontSize;
            if (zoomMiniMode)
            {
                if (newfontsize > GHConstants.MaximumMapMiniRelativeFontSize)
                    newfontsize = GHConstants.MaximumMapMiniRelativeFontSize;
                if (newfontsize < GHConstants.MinimumMapMiniRelativeFontSize)
                    newfontsize = GHConstants.MinimumMapMiniRelativeFontSize;
            }
            else
            {
                if (newfontsize > GHConstants.MaximumMapFontSize)
                    newfontsize = GHConstants.MaximumMapFontSize;
                if (newfontsize < GHConstants.MinimumMapFontSize)
                    newfontsize = GHConstants.MinimumMapFontSize;
            }

            float newratio = newfontsize / Math.Max(0.0001f, curfontsize);

            /* Tile size for curfontsize; the last paint may have used an older font size */
            float usedTileWidth;
            float usedTileHeight;
            float mapFontAscent;
            float mapWidth;
            float mapHeight;
            lock (_tileSizeLock)
            {
                if (!zoomMiniMode && _tileWidthPerFontSize > 0 && _tileHeightPerFontSize > 0)
                {
                    usedTileWidth = _tileWidthPerFontSize * curfontsize;
                    usedTileHeight = _tileHeightPerFontSize * curfontsize;
                    mapFontAscent = _mapFontAscentPerFontSize * curfontsize;
                }
                else
                {
                    usedTileWidth = _usedTileWidth;
                    usedTileHeight = _usedTileHeight;
                    mapFontAscent = UsedMapFontAscent;
                }
                mapWidth = _mapWidth;
                mapHeight = _mapHeight;
            }

            /* The font size and the map offset change together under _mapOffsetLock, which the paint snapshots */
            if (zoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    MapFontMiniRelativeSize = newfontsize;
                    _mapMiniOffsetX *= newratio;
                    _mapMiniOffsetY *= newratio;
                    if (mapWidth > 0 && Math.Abs(_mapMiniOffsetX) > 1 * mapWidth)
                    {
                        _mapMiniOffsetX = 1 * mapWidth * Math.Sign(_mapMiniOffsetX);
                    }
                    if (mapHeight > 0 && Math.Abs(_mapMiniOffsetY) > 1 * mapHeight)
                    {
                        _mapMiniOffsetY = 1 * mapHeight * Math.Sign(_mapMiniOffsetY);
                    }
                }
            }
            else
            {
                float width = usedTileWidth;
                float height = usedTileHeight;
                float mapwidth = width * (GHConstants.MapCols - 1);
                float mapheight = height * (GHConstants.MapRows);
                float canvaswidth;
                float canvasheight;
                lock (_savedCanvasLock)
                {
                    canvaswidth = _savedCanvasWidth;
                    canvasheight = _savedCanvasHeight;
                }
                if (canvaswidth <= 0 || canvasheight <= 0)
                {
                    lock (_mapOffsetLock)
                    {
                        if (zoomAlternateMode)
                            MapFontAlternateSize = newfontsize;
                        else
                            MapFontSize = newfontsize;
                    }
                    return;
                }

                float offsetX, offsetY, usedOffsetX, usedOffsetY;
                GetMapOffsets(canvaswidth, canvasheight, mapwidth, mapheight, width, height, out offsetX, out offsetY, out usedOffsetX, out usedOffsetY);
                float totalOffsetX = offsetX + usedOffsetX;
                float totalOffsetY = offsetY + usedOffsetY + mapFontAscent;
                SKPoint oldLoc = new SKPoint((prevloc.X + otherloc.X) / 2, (prevloc.Y + otherloc.Y) / 2);
                SKPoint newLoc = new SKPoint((curloc.X + otherloc.X) / 2, (curloc.Y + otherloc.Y) / 2);
                float newTotalOffsetX = newLoc.X - (oldLoc.X - totalOffsetX) * newratio;
                float newTotalOffsetY = newLoc.Y - (oldLoc.Y - totalOffsetY) * newratio;
                float newWidth = width * newratio;
                float newHeight = height * newratio;
                float newMapwidth = newWidth * (GHConstants.MapCols - 1);
                float newMapheight = newHeight * (GHConstants.MapRows);
                float newMapFontAscent = mapFontAscent * newratio;
                float newOffsetX, newOffsetY, newUsedOffsetX, newUsedOffsetY;
                GetMapOffsets(canvaswidth, canvasheight, newMapwidth, newMapheight, newWidth, newHeight, out newOffsetX, out newOffsetY, out newUsedOffsetX, out newUsedOffsetY);

                lock (_mapOffsetLock)
                {
                    if (zoomAlternateMode)
                        MapFontAlternateSize = newfontsize;
                    else
                        MapFontSize = newfontsize;
                    _mapOffsetX = newTotalOffsetX - newOffsetX;
                    _mapOffsetY = newTotalOffsetY - newOffsetY - newMapFontAscent;
                    if (mapWidth > 0 && Math.Abs(_mapOffsetX) > 10 * mapWidth)
                    {
                        _mapOffsetX = 10 * mapWidth * Math.Sign(_mapOffsetX);
                    }
                    if (mapHeight > 0 && Math.Abs(_mapOffsetY) > 10 * mapHeight)
                    {
                        _mapOffsetY = 10 * mapHeight * Math.Sign(_mapOffsetY);
                    }
                }
            }
        }

        private void canvasView_MouseWheel(object sender, GHMouseWheelEventArgs e)
        {
            if (_performanceSuiteMode)
                return;
            if(e.MouseWheelDelta != 0)
            {
                if (ForceAllMessages)
                {
                    ScrollMessages(e.MouseWheelDelta);
                }
                else
                {
                    /* 1.1x per 120-unit notch; fractional smooth-scroll deltas zoom proportionally in the same direction */
                    float ratio = (float)Math.Pow(1.1, e.MouseWheelDelta / 120.0);
                    float canvaswidth;
                    float canvasheight;
                    lock (_savedCanvasLock)
                    {
                        canvaswidth = _savedCanvasWidth;
                        canvasheight = _savedCanvasHeight;
                    }
                    if (canvaswidth <= 0 || canvasheight <= 0)
                        return;
                    SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                    AdjustZoomByRatio(ratio, point, point, point);
                    MapFontShowPercentageDecimal = false;
                }
            }
        }

#if WINDOWS || GNH_AVALONIA
        private readonly object _canvasPointerLock = new object();
        private bool _isCanvasHovering = false;
        private SKPoint _canvasHoverLocation = new SKPoint();
        private bool _canvasHoverIsMouse = false;
#endif

        private void canvasView_MousePointer(object sender, SKTouchEventArgs e)
        {
#if WINDOWS || GNH_AVALONIA
            lock (_canvasPointerLock)
            {
                _canvasHoverLocation = e.Location;
                _canvasHoverIsMouse = e.DeviceType == SKTouchDeviceType.Mouse;
                switch (e.ActionType)
                {
                    case SKTouchAction.Entered:
                    case SKTouchAction.Moved:
                        _isCanvasHovering = true;
                        break;
                    case SKTouchAction.Exited:
                    case SKTouchAction.Cancelled:
                        _isCanvasHovering = false;
                        break;
                }
            }
#endif
        }

        private void ScrollMessages(int delta)
        {
            if (delta != 0)
            {
                float canvasheight;
                lock (_savedCanvasLock)
                {
                    canvasheight = _savedCanvasHeight;
                }
                if (canvasheight <= 0)
                    return;

                lock (_messageScrollLock)
                {
                    float topScrollLimit = Math.Max(0, -InterlockedMessageSmallestTop);
                    float scrollAmount = (canvasheight * delta) / (10 * 120);
                    _messageScrollOffset += scrollAmount;

                    if (_messageScrollOffset > topScrollLimit)
                        _messageScrollOffset = topScrollLimit;
                    else if (_messageScrollOffset < 0)
                        _messageScrollOffset = 0;

                    _messageScrollSpeedOn = false;
                    _messageScrollSpeed = 0;
                    _messageScrollSpeedRecordOn = false;
                    _messageScrollSpeedRecords.Clear();
                    InterlockedMessageScrollOffset = _messageScrollOffset;
                }
            }
        }


        private bool DoMoveByHoldingDown()
        {
            if (_savedSender == null || _savedEventArgs == null)
                return false;

            /* Aiming an area without hovering takes clicks and taps only; holding neither aims nor casts */
            GHGame curGame = GHApp.CurrentGHGame;
            if (!GHApp.HoverInGetPosition && curGame != null && curGame.IsTargetingAreaActive && IsGetPosCursor())
                return true;

            IssueNHCommandViaTouch(_savedSender, _savedEventArgs);
            return true; /* Continue until cancelled */
        }

        private readonly object _uiPetRectLock = new object();
        private List<GHPetDataItem> _uiPetData = new List<GHPetDataItem>(8);
        private List<SKRect> _uiPetRects = new List<SKRect>(8);

        public uint PetRectContains(SKPoint p)
        {
            lock(_uiPetRectLock)
            {
                int pdiIdx = -1;
                foreach (GHPetDataItem pdi in _uiPetData)
                {
                    pdiIdx++;
                    if (pdiIdx < _uiPetRects.Count && _uiPetRects[pdiIdx].Contains(p))
                        return pdi?.Data.m_id ?? 0;
                }
            }
            return 0;
        }

        public void IssueNHCommandViaTouch(object sender, SKTouchEventArgs e)
        {
            GHGame curGame = GHApp.CurrentGHGame;
            int x = 0, y = 0, mod = 0;
            float canvaswidth;
            float canvasheight;
            lock(_savedCanvasLock)
            {
                canvaswidth = _savedCanvasWidth;
                canvasheight = _savedCanvasHeight;
            }
            if (canvaswidth <= 0 || canvasheight <= 0)
                return;

            float usedTileWidth;
            float usedTileHeight;
            float mapWidth;
            float mapHeight;
            lock (_tileSizeLock)
            {
                usedTileWidth = _usedTileWidth;
                usedTileHeight = _usedTileHeight;
                mapWidth = _mapWidth;
                mapHeight = _mapHeight;
            }
            float offsetX = (canvaswidth - mapWidth) / 2;
            float offsetY = (canvasheight - mapHeight) / 2;

            if (ZoomMiniMode)
            {
                lock (_mapOffsetLock)
                {
                    offsetX -= _mapOffsetX;
                    offsetY -= _mapOffsetY;
                    offsetX += _mapMiniOffsetX;
                    offsetY += _mapMiniOffsetY;
                }
            }
            else
            {
                lock (_clipLock)
                {
                    if (_clipX > 0 && (mapWidth > canvaswidth || mapHeight > canvasheight))
                    {
                        offsetX -= (_clipX - (GHConstants.MapCols - 1) / 2) * usedTileWidth;
                        offsetY -= (_clipY - GHConstants.MapRows / 2) * usedTileHeight;
                    }
                }
            }

            lock (_mapOffsetLock)
            {
                offsetX += _mapOffsetX;
                offsetY += _mapOffsetY + UsedMapFontAscent;
            }

            if (usedTileWidth > 0)
                x = (int)((e.Location.X - offsetX) / usedTileWidth);
            if (usedTileHeight > 0)
                y = (int)((e.Location.Y - offsetY) / usedTileHeight);

            if (!ShowDirections && !ShowNumberPad && !(MapWalkMode && WalkArrows))
            {
                if (x > 0 && x < GHConstants.MapCols && y >= 0 && y < GHConstants.MapRows)
                {
                    if (MapLookMode)
                        mod = (int)NhGetPosMods.ClickLook;
                    else if (e.MouseButton == SKMouseButton.Right)
                        mod = (int)NhGetPosMods.ClickSecondary;
                    else if (e.MouseButton == SKMouseButton.Middle)
                        mod = (int)NhGetPosMods.ClickTertiary;
                    else if (MapTravelMode)
                        mod = (int)NhGetPosMods.ClickPrimary;
                    else
                        mod = (int)NhGetPosMods.ClickMove;

                    /* Aiming an area without hovering: a click or tap off the cursor's square only moves the cursor there; one on it casts */
                    if (!GHApp.HoverInGetPosition
                        && (mod == (int)NhGetPosMods.ClickPrimary || mod == (int)NhGetPosMods.ClickMove || mod == (int)NhGetPosMods.ClickLook)
                        && curGame != null && curGame.IsTargetingAreaActive && IsGetPosCursor()
                        && (x != _uiLocalMapCursorX || y != _uiLocalMapCursorY))
                    {
                        mod = (int)NhGetPosMods.ClickMoveCursor;
                    }

                    curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.Location, x, y, mod));
                }
            }
            else
            {
                float buttonsize = ShowNumberPad ? GHConstants.NumberButtonSize : ShowDirections ? GHConstants.ArrowButtonSize : GHConstants.MoveArrowButtonSize;
                SKRect canvasRect;
                lock (_canvasButtonLock)
                {
                    canvasRect = _canvasButtonRect;
                }
                //lock (_canvasButtonLock)
                {
                    if (e.Location.X >= canvasRect.Left && e.Location.X <= canvasRect.Right && e.Location.Y >= canvasRect.Top && e.Location.Y <= canvasRect.Bottom)
                    {
                        int resp = 0;
                        SKPoint RectLoc = new SKPoint(e.Location.X - canvasRect.Left, e.Location.Y - canvasRect.Top);

                        if (RectLoc.Y < canvasRect.Height * buttonsize && RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -7;
                        else if (RectLoc.Y < canvasRect.Height * buttonsize && RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -9;
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize) && RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -1;
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize) && RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -3;
                        else if (RectLoc.Y < canvasRect.Height * buttonsize)
                            resp += -8; //ch = "k";
                        else if (RectLoc.Y > canvasRect.Height * (1.0f - buttonsize))
                            resp += -2; // ch = "j";
                        else if (RectLoc.X < canvasRect.Width * buttonsize)
                            resp += -4; // ch = "h";
                        else if (RectLoc.X > canvasRect.Width * (1.0f - buttonsize))
                            resp += -6; // ch = "l";
                        else
                        {
                            int ux, uy;
                            lock (_uLock)
                            {
                                ux = _ux;
                                uy = _uy;
                            }
                            if (ShowDirections && GHUtils.isok(ux, uy) && GHUtils.isok(x, y))
                            {
                                int dx = x - ux;
                                int dy = y - uy;
                                if (Math.Abs(x - ux) <= 1 && Math.Abs(y - uy) <= 1)
                                {
                                    int dres = -1 * (5 + dx - 3 * dy);
                                    if (dres == -5)
                                        resp = GHConstants.SelfChar; /* '.', or self */
                                    else
                                        resp += dres;
                                }
                                else
                                    return;
                            }
                            else
                            {
                                if (ShowNumberPad)
                                    resp += -5;
                                else
                                    resp = GHConstants.SelfChar; /* '.', or self */
                            }
                        }

                        if (ShowNumberPad && resp <= -1 && resp >= -9)
                            resp -= 10;

                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
                    }
                    else if (ShowNumberPad && e.Location.X < canvasRect.Left
                        && e.Location.Y >= canvasRect.Top + canvasRect.Height * (1.0f - buttonsize)
                        && e.Location.Y <= canvasRect.Top + canvasRect.Height)
                    {
                        int resp = -10;
                        curGame?.ResponseQueue.Enqueue(new GHResponse(curGame, GHRequestType.GetChar, resp));
                    }
                }
            }
        }

        private bool GetMapTileHoverLocation(float hoverX, float hoverY, out int tileX, out int tileY, 
            float usedTileWidth, float usedTileHeight, float mapWidth, float mapHeight, float mapOffsetX, float mapOffsetY,
            float mapMiniOffsetX, float mapMiniOffsetY, int clipX, int clipY,
            float canvaswidth, float canvasheight, float usedMapFontAscent,
            bool showDirections, bool showNumberPad, bool zoomMiniMode, bool mapWalkMode, bool walkArrows)
        {
            if (canvaswidth <= 0 || canvasheight <= 0)
            {
                tileX = tileY = 0;
                return false;
            }

            int x = 0, y = 0;
            float offsetX = (canvaswidth - mapWidth) / 2;
            float offsetY = (canvasheight - mapHeight) / 2;

            if (zoomMiniMode)
            {
                offsetX -= mapOffsetX;
                offsetY -= mapOffsetY;
                offsetX += mapMiniOffsetX;
                offsetY += mapMiniOffsetY;
            }
            else
            {
                if (clipX > 0 && (mapWidth > canvaswidth || mapHeight > canvasheight))
                {
                    offsetX -= (clipX - (GHConstants.MapCols - 1) / 2) * usedTileWidth;
                    offsetY -= (clipY - GHConstants.MapRows / 2) * usedTileHeight;
                }
            }

            offsetX += mapOffsetX;
            offsetY += mapOffsetY + usedMapFontAscent;

            if (usedTileWidth > 0)
                x = (int)((hoverX - offsetX) / usedTileWidth);
            if (usedTileHeight > 0)
                y = (int)((hoverY - offsetY) / usedTileHeight);

            if (!GHUtils.isok(x, y))
            {
                tileX = tileY = 0;
                return false;
            }

            if (!showDirections && !showNumberPad && !(mapWalkMode && walkArrows))
            {
                tileX = x;
                tileY = y;
                return true;
            }
            else
            {
                tileX = tileY = 0;
                return false;
            }
        }

        bool DetermineHasEnlargementOrAnimationOrSpecialHeight(ref LayerInfo layers)
        {
            int gui_glyph, ntile;
            for (int i = 0; i < (int)layer_types.MAX_LAYERS; i++)
            {
                if (layers.special_monster_layer_height != 0 || layers.special_feature_doodad_layer_height != 0)
                    return true;
                unsafe
                {
                    gui_glyph = Math.Abs(layers.layer_gui_glyphs[i]);
                }
                if(gui_glyph != GHApp.NoGlyph)
                {
                    ntile = GHApp.Glyph2Tile[gui_glyph];
                    if (GHApp.Tile2Enlargement[ntile] > 0 || GHApp.Tile2Animation[ntile] > 0)
                        return true;
                }
            }
            return false;
        }

        //public void SetMapSymbol(int x, int y, int glyph, int bkglyph, int c, int color, uint special, ref LayerInfo layers)
        //{
        //    long generalCounter;
        //    long mainCounter;
        //    lock (AnimationTimerLock)
        //    {
        //        generalCounter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
        //    }
        //    lock (_mainCounterLock)
        //    {
        //        mainCounter = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
        //    }
        //    lock (_mapDataLock)
        //    {
        //        SetMapSymbolOnTimerUnlocked(x, y, glyph, bkglyph, c, color, special, ref layers, generalCounter, mainCounter);
        //        ClearAllObjectDataUnlocked(x, y);
        //        ClearEngravingDataUnlocked(x, y);
        //    }
        //}

        //private void SetMapSymbolOnTimerUnlocked(int x, int y, int glyph, int bkglyph, int c, int color, uint special, ref LayerInfo layers, long generalCounter, long mainCounter)
        //{
        //    if (((layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0 && (_mapData[x, y].Layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) == 0) ||
        //        (layers.m_id != 0 && layers.m_id != _mapData[x, y].Layers.m_id))
        //    {
        //        /* Update counter value only if the monster just moved here, not, e.g. if it changes action in the same square,
        //         * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
        //         */
        //        _mapData[x, y].GlyphPrintAnimationCounterValue = generalCounter;
        //        _mapData[x, y].GlyphPrintMainCounterValue = mainCounter;
        //    }
        //    if ((layers.layer_flags & (ulong)LayerFlags.LFLAGS_UXUY) != 0)
        //    {
        //        lock (_uLock)
        //        {
        //            _ux = x;
        //            _uy = y;
        //            _u_condition_bits = layers.condition_bits;
        //            _u_status_bits = layers.status_bits;
        //            if (layers.buff_bits != null)
        //            {
        //                for (int i = 0; i < GHConstants.NUM_BUFF_BIT_ULONGS; i++)
        //                {
        //                    _u_buff_bits[i] = layers.buff_bits[i];
        //                }
        //            }
        //        }
        //    }
        //    if (layers.o_id != 0 && layers.o_id != _mapData[x, y].Layers.o_id)
        //    {
        //        /* Update counter value only if the object just moved here, not, e.g. if it changes action in the same square,
        //         * or is printed in the same square again with the same origin coordinates. This way, the movement action is played only once. 
        //         */
        //        _mapData[x, y].GlyphObjectPrintAnimationCounterValue = generalCounter;
        //        _mapData[x, y].GlyphObjectPrintMainCounterValue = mainCounter;
        //    }

        //    /* General counter that gets always set */
        //    _mapData[x, y].GlyphGeneralPrintAnimationCounterValue = generalCounter;
        //    _mapData[x, y].GlyphGeneralPrintMainCounterValue = mainCounter;
        //    _mapData[x, y].Glyph = glyph;
        //    _mapData[x, y].BkGlyph = bkglyph;
        //    _mapData[x, y].Symbol = Char.ConvertFromUtf32(c);
        //    _mapData[x, y].Color = UIUtils.NHColor2SKColor(color, (special & 0x00002000UL) != 0 ? (int)MenuItemAttributes.AltColors : 0);
        //    _mapData[x, y].Special = special;
        //    _mapData[x, y].Layers = layers;

        //    _mapData[x, y].NeedsUpdate = true;
        //    _mapData[x, y].HasEnlargementOrAnimationOrSpecialHeight = AlternativeLayerDrawing ? DetermineHasEnlargementOrAnimationOrSpecialHeight(ref layers) : false;
        //}

        //public void ProcessPrintGlyphCallList(List<SavedPrintGlyphCall> list, List<SavedSendObjectDataCall> olist, List<SavedSendMonsterDataCall> mlist, List<SavedSendEngravingDataCall> elist)
        //{
        //    long generalCounter;
        //    long mainCounter;
        //    lock (AnimationTimerLock)
        //    {
        //        generalCounter = Interlocked.CompareExchange(ref AnimationTimers.general_animation_counter, 0L, 0L);;
        //    }
        //    lock (_mainCounterLock)
        //    {
        //        mainCounter = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
        //    }
        //    lock (_mapDataLock)
        //    {
        //        for (int i = 0; i < list.Count; i++)
        //        {
        //            SavedPrintGlyphCall pg = list[i];
        //            SetMapSymbolOnTimerUnlocked(pg.X, pg.Y, pg.Glyph, pg.Bkglyph, pg.Symbol, pg.Ocolor, pg.Special, ref pg.Layers, generalCounter, mainCounter);
        //            if (GHUtils.isok(pg.X, pg.Y))
        //                _mapData[pg.X, pg.Y].Engraving = new EngravingInfo();
        //        }
        //        for (int i = 0; i < elist.Count; i++)
        //        {
        //            SavedSendEngravingDataCall e = elist[i];
        //            if (e.cmdtype == 0)

        //                if (GHUtils.isok(e.x, e.y))
        //                    _mapData[e.x, e.y].Engraving = new EngravingInfo(e.engraving_text, e.etype, e.eflags, e.gflags);
        //        }
        //    }

        //    lock (_mapDataLock)
        //    {
        //        for (int i = 0; i < list.Count; i++)
        //        {
        //            SavedPrintGlyphCall pg = list[i];
        //            int x = pg.X;
        //            int y = pg.Y;
        //            if (_objectData[x, y] != null)
        //            {
        //                if (_objectData[x, y].FloorObjectList != null)
        //                    _objectData[x, y].FloorObjectList.Clear();
        //                if (_objectData[x, y].CoverFloorObjectList != null)
        //                    _objectData[x, y].CoverFloorObjectList.Clear();
        //                if (_objectData[x, y].MemoryObjectList != null)
        //                    _objectData[x, y].MemoryObjectList.Clear();
        //                if (_objectData[x, y].CoverMemoryObjectList != null)
        //                    _objectData[x, y].CoverMemoryObjectList.Clear();
        //            }
        //        }
        //        for (int i = 0; i < olist.Count; i++)
        //        {
        //            SavedSendObjectDataCall o = olist[i];
        //            AddObjectData(o.x, o.y, o.otmp, o.cmdtype, o.where, o.otypdata, o.oflags);
        //        }
        //    }

        //    lock (_petDataLock)
        //    {
        //        for (int i = 0; i < mlist.Count; i++)
        //        {
        //            SavedSendMonsterDataCall m = mlist[i];
        //            if(m.cmdtype == 0)
        //                _petData.Add(new GHPetDataItem(m.monster_data));
        //        }
        //    }
        //}

        //public void SetMapCursor(int x, int y)
        //{
        //    lock (_mapDataLock)
        //    {
        //        _localMapCursorX = x;
        //        _localMapCursorY = y;
        //    }
        //}
        //public void UpdateCursor(int style, int force_paint, int show_on_u)
        //{
        //    lock (_mapDataLock)
        //    {
        //        _cursorType = (game_cursor_types)style;
        //        _force_paint_at_cursor = (force_paint != 0);
        //        _show_cursor_on_u = (show_on_u != 0);
        //    }
        //}

        //public void ClearMap()
        //{
        //    lock (_mapDataLock)
        //    {
        //        for (int x = 1; x < GHConstants.MapCols; x++)
        //        {
        //            for (int y = 0; y < GHConstants.MapRows; y++)
        //            {
        //                _mapData[x, y].Glyph = GHApp.UnexploredGlyph;
        //                _mapData[x, y].BkGlyph = GHApp.NoGlyph;
        //                _mapData[x, y].Symbol = "";
        //                _mapData[x, y].Color = SKColors.Black;// default(MapData);
        //                _mapData[x, y].Special = 0;
        //                _mapData[x, y].NeedsUpdate = true;
        //                _mapData[x, y].GlyphPrintAnimationCounterValue = 0;
        //                _mapData[x, y].GlyphPrintMainCounterValue = 0;
        //                _mapData[x, y].GlyphObjectPrintAnimationCounterValue = 0;
        //                _mapData[x, y].GlyphObjectPrintMainCounterValue = 0;
        //                _mapData[x, y].GlyphGeneralPrintMainCounterValue = 0;

        //                _mapData[x, y].Layers = new LayerInfo();
        //                _mapData[x, y].Layers.layer_glyphs = new int[(int)layer_types.MAX_LAYERS];
        //                _mapData[x, y].Layers.layer_gui_glyphs = new int[(int)layer_types.MAX_LAYERS];
        //                _mapData[x, y].Layers.leash_mon_x = new sbyte[GHConstants.MaxLeashed + 1];
        //                _mapData[x, y].Layers.leash_mon_y = new sbyte[GHConstants.MaxLeashed + 1];

        //                _mapData[x, y].Layers.layer_glyphs[0] = GHApp.UnexploredGlyph;
        //                _mapData[x, y].Layers.layer_gui_glyphs[0] = GHApp.UnexploredGlyph;
        //                for (int i = 1; i < (int)layer_types.MAX_LAYERS; i++)
        //                {
        //                    _mapData[x, y].Layers.layer_glyphs[i] = GHApp.NoGlyph;
        //                    _mapData[x, y].Layers.layer_gui_glyphs[i] = GHApp.NoGlyph;
        //                }

        //                _mapData[x, y].Layers.glyph = GHApp.UnexploredGlyph;
        //                _mapData[x, y].Layers.bkglyph = GHApp.NoGlyph;
        //            }
        //        }
        //    }
        //}


        public void SetTargetClip(int x, int y, bool immediate_pan, long curtimervalue, int runStepIntervalMs = 0)
        {
            int mapRefreshRate = MapRefreshRate;
            double pantime = Math.Max(2, Math.Ceiling((double)UIUtils.GetMainCanvasAnimationFrequency(mapRefreshRate) / 8.0));

            /* Copy some values to local variables to avoid nested locks */
            bool forceAscii = ForceAscii;
            GHGraphicsStyle graphicsStyle = GraphicsStyle;
            //long curtimervalue = 0;
            float usedTileWidth;
            float usedTileHeight;
            int clipX;
            int clipY;

            //lock (_mainCounterLock)
            //{
            //    curtimervalue = Interlocked.CompareExchange(ref _mainCounterValue, 0L, 0L);
            //}
            lock (_tileSizeLock)
            {
                usedTileWidth = _usedTileWidth;
                usedTileHeight = _usedTileHeight;
            }
            lock (_clipLock)
            {
                clipX = _clipX;
                clipY = _clipY;

                /* Can set these here already a bit in advance */
                _clipX = x;
                _clipY = y;
            }

            /* A run step pans over the step's own interval, as its slide does */
            if (runStepIntervalMs > 0 && (x != clipX || y != clipY))
                pantime = Math.Max(1.0, runStepIntervalMs * (double)GetRunStepFramesPerMs(mapRefreshRate));

            /* While the gamepad pans the map, the view stays where it is: the offset absorbs the clip change */
            bool gamepadPanHold = !immediate_pan && GamepadPanHold;
            float holdShiftX = 0;
            float holdShiftY = 0;
            if (gamepadPanHold)
            {
                float mapWidth;
                float mapHeight;
                float canvasWidth;
                float canvasHeight;
                lock (_tileSizeLock)
                {
                    mapWidth = _mapWidth;
                    mapHeight = _mapHeight;
                }
                lock (_savedCanvasLock)
                {
                    canvasWidth = _savedCanvasWidth;
                    canvasHeight = _savedCanvasHeight;
                }
                bool largeMap = mapWidth > canvasWidth || mapHeight > canvasHeight;
                holdShiftX = GetClipTermX(x, largeMap, usedTileWidth) - GetClipTermX(clipX, largeMap, usedTileWidth);
                holdShiftY = GetClipTermY(x, y, largeMap, usedTileHeight) - GetClipTermY(clipX, clipY, largeMap, usedTileHeight);
            }

            float newClipX;
            float newClipY;
            lock (_mapOffsetLock)
            {
                if (gamepadPanHold)
                {
                    _targetClipOn = false;
                    newClipX = _mapOffsetX + holdShiftX;
                    newClipY = _mapOffsetY + holdShiftY;
                }
                else if (immediate_pan || graphicsStyle == GHGraphicsStyle.ASCII || forceAscii)
                {
                    _targetClipOn = false;
                    newClipX = 0;
                    newClipY = 0;
                }
                else
                {
                    _targetClipOn = true;
                    newClipX = _mapOffsetX + (float)(x - clipX) * usedTileWidth;
                    newClipY = _mapOffsetY + (float)(y - clipY) * usedTileHeight;
                    _targetClipStartCounterValue = curtimervalue;
                    _targetClipPanTime = pantime; // GHConstants.DefaultPanTime;
                }

                _originMapOffsetWithNewClipX = newClipX;
                _originMapOffsetWithNewClipY = newClipY;
                _mapOffsetX = newClipX;
                _mapOffsetY = newClipY;
            }
        }

        //public void ClearAllObjectDataUnlocked(int x, int y)
        //{
        //    if (_objectData[x, y] != null)
        //    {
        //        if (_objectData[x, y].FloorObjectList != null)
        //            _objectData[x, y].FloorObjectList.Clear();
        //        if (_objectData[x, y].CoverFloorObjectList != null)
        //            _objectData[x, y].CoverFloorObjectList.Clear();
        //        if (_objectData[x, y].MemoryObjectList != null)
        //            _objectData[x, y].MemoryObjectList.Clear();
        //        if (_objectData[x, y].CoverMemoryObjectList != null)
        //            _objectData[x, y].CoverMemoryObjectList.Clear();
        //    }
        //}

        //public void AddObjectData(int x, int y, Obj otmp, int cmdtype, int where, ObjClassData otypdata, ulong oflags)
        //{
        //    bool is_uwep = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP) != 0UL;
        //    bool is_uwep2 = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UWEP2) != 0UL;
        //    bool is_uquiver = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UQUIVER) != 0UL;
        //    bool is_equipped = is_uwep | is_uwep2 | is_uquiver;
        //    bool hallucinated = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_HALLUCINATION) != 0UL;
        //    bool foundthisturn = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_FOUND_THIS_TURN) != 0UL;
        //    bool isuchain = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UCHAIN) != 0UL;
        //    bool isuball = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_UBALL) != 0UL;

        //    if (is_equipped)
        //    {
        //        AddEquippedObjectData(x, y, otmp, cmdtype, where, otypdata, oflags);
        //    }
        //    else
        //    {
        //        lock (_mapDataLock)
        //        {
        //            if (_objectData[x, y] != null)
        //            {
        //                bool is_memoryobj = (where == (int)obj_where_types.OBJ_MEMORY);
        //                bool is_drawn_in_front = (oflags & (ulong)objdata_flags.OBJDATA_FLAGS_DRAWN_IN_FRONT) != 0UL;
        //                List<ObjectDataItem> objectList = is_memoryobj ? (is_drawn_in_front ? _objectData[x, y].CoverMemoryObjectList : _objectData[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectData[x, y].CoverFloorObjectList : _objectData[x, y].FloorObjectList);
        //                ObjectDataItem newItem;
        //                switch (cmdtype)
        //                {
        //                    case 1: /* Clear */
        //                        if (objectList != null)
        //                            objectList.Clear();
        //                        break;
        //                    case 2: /* Add item */
        //                        if (objectList == null)
        //                        {
        //                            if (is_memoryobj)
        //                            {
        //                                if (is_drawn_in_front)
        //                                    _objectData[x, y].CoverMemoryObjectList = new List<ObjectDataItem>(4);
        //                                else
        //                                    _objectData[x, y].MemoryObjectList = new List<ObjectDataItem>(16);
        //                            }
        //                            else
        //                            {
        //                                if (is_drawn_in_front)
        //                                    _objectData[x, y].CoverFloorObjectList = new List<ObjectDataItem>(4);
        //                                else
        //                                    _objectData[x, y].FloorObjectList = new List<ObjectDataItem>(16);
        //                            }

        //                            objectList = is_memoryobj ? (is_drawn_in_front ? _objectData[x, y].CoverMemoryObjectList : _objectData[x, y].MemoryObjectList) : (is_drawn_in_front ? _objectData[x, y].CoverFloorObjectList : _objectData[x, y].FloorObjectList);
        //                        }
        //                        newItem = new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn);
        //                        objectList.Add(newItem);
        //                        break;
        //                    case 3: /* Add container item to previous item */
        //                        if (objectList == null || objectList.Count == 0)
        //                            break;
        //                        if (objectList[objectList.Count - 1].ContainedObjs == null)
        //                            objectList[objectList.Count - 1].ContainedObjs = new List<ObjectDataItem>(16);
        //                        objectList[objectList.Count - 1].ContainedObjs.Add(new ObjectDataItem(otmp, otypdata, hallucinated));
        //                        break;
        //                    case 4: /* Clear uchain and uball */
        //                        _uChain = null;
        //                        _uBall = null;
        //                        break;
        //                    case 5: /* Add uchain or uball */
        //                        if (!is_memoryobj && (isuchain || isuball))
        //                        {
        //                            newItem = new ObjectDataItem(otmp, otypdata, hallucinated, foundthisturn);
        //                            if (isuchain)
        //                                _uChain = newItem;
        //                            if (isuball)
        //                                _uBall = newItem;
        //                        }
        //                        break;
        //                }
        //            }
        //        }
        //    }
        //}

        //public void ClearEngravingDataUnlocked(int x, int y)
        //{
        //    if (GHUtils.isok(x, y))
        //        _mapData[x, y].Engraving = new EngravingInfo();
        //}

        //public void AddEngravingData(int x, int y, string engraving_text, int etype, ulong eflags, ulong gflags)
        //{
        //    lock(_mapDataLock)
        //    {
        //        if (GHUtils.isok(x, y))
        //            _mapData[x, y].Engraving = new EngravingInfo(engraving_text, etype, eflags, gflags);
        //    }
        //}

        public void ClearConditionTexts()
        {
            lock (_conditionTextLock)
            {
                _conditionTexts.Clear();
            }
        }

        public void ClearFloatingTexts()
        {
            lock (_floatingTextLock)
            {
                _floatingTexts.Clear();
            }
        }

        public void ClearGuiEffects()
        {
            lock (_guiEffectLock)
            {
                _guiEffects.Clear();
            }
        }

        //private readonly object _mainFPSCounterLock = new object();
        private long _mainFPSCounterValue = 0;
        public long MainFPSCounterValue { get { return Interlocked.CompareExchange(ref _mainFPSCounterValue, 0L, 0L); } private set { Interlocked.Exchange(ref _mainFPSCounterValue, value); } }

        /// <summary>
        /// True when the render loop should be producing main canvas frames: a game is on,
        /// the map canvas is on and visible, screen refreshing is enabled and no resize
        /// pause is in effect. The paint stall watchdog uses this to avoid false positives.
        /// </summary>
        public bool IsMainCanvasPaintExpected
        {
            get
            {
                return IsGameOn && IsMainCanvasOn && RefreshScreen && !IsResizing
                    && MainCanvasView.ThreadSafeIsVisible && !LoadingGrid.ThreadSafeIsVisible;
            }
        }

        /* The text and fill of the health orb, or of the mana orb when mana is true */
        private static void GetOrbValues(GHStatusField[] fields, bool mana, out string val, out string maxval, out float orbfillpercentage)
        {
            int valIndex = mana ? (int)NhStatusFields.BL_ENE : (int)NhStatusFields.BL_HP;
            int maxIndex = mana ? (int)NhStatusFields.BL_ENEMAX : (int)NhStatusFields.BL_HPMAX;
            orbfillpercentage = 0.0f;
            val = "";
            maxval = "";
            if (!string.IsNullOrEmpty(fields[valIndex].Text) && !string.IsNullOrEmpty(fields[maxIndex].Text))
            {
                val = fields[valIndex].Text;
                maxval = fields[maxIndex].Text;
                int cur = 0, curmax = 1;
                if (int.TryParse(val, out cur) && int.TryParse(maxval, out curmax) && curmax > 0)
                    orbfillpercentage = (float)cur / (float)curmax;
                else if (!mana)
                    orbfillpercentage = ((float)fields[valIndex].Percent) / 100.0f;
            }
        }

        private void DrawOrb(SKCanvas canvas, GHSkiaFontPaint textPaint, SKRect orbBorderDest, SKColor fillcolor, string val, string maxval, float orbfillpercentage, bool showmax, bool isHighlighted)
        {
            DrawOrb(canvas, _mapOrbPaint, textPaint, orbBorderDest, fillcolor, val, maxval, orbfillpercentage, showmax, isHighlighted);
        }

        private void DrawOrb(SKCanvas canvas, SKPaint paint, GHSkiaFontPaint textPaint, SKRect orbBorderDest, SKColor fillcolor, string val, string maxval, float orbfillpercentage, bool showmax, bool isHighlighted)
        {
            float orbwidth = Math.Max(0.01f, orbBorderDest.Width / 230.0f * 210.0f);
            float orbheight = Math.Max(0.01f, orbBorderDest.Width / 230.0f * 210.0f);
            SKRect orbDest = new SKRect(orbBorderDest.Left + (orbBorderDest.Width - orbwidth) / 2,
                orbBorderDest.Top + (orbBorderDest.Height - orbheight) / 2,
                orbBorderDest.Left + (orbBorderDest.Width - orbwidth) / 2 + orbwidth,
                orbBorderDest.Top + (orbBorderDest.Height - orbheight) / 2 + orbheight);
            textPaint.Color = SKColors.White;
            //textPaint.TextAlign = SKTextAlign.Center;
            StartProfiling(GHProfilingStyle.Bitmap);
            {
                ResetPaint(paint);
#if !GNH_MAUI
                paint.FilterQuality = SKFilterQuality.High;
#endif
                if (isHighlighted)
                    paint.ColorFilter = UIUtils.HighlightColorFilter;
                canvas.DrawImage(GHApp._orbBorderBitmap, orbBorderDest
#if GNH_MAUI
                , SKSamplingOptions.Default
#endif
                , paint);
                if (orbfillpercentage < 0)
                    orbfillpercentage = 0;
                if (orbfillpercentage > 1)
                    orbfillpercentage = 1;
                SKImage fillBitmap = fillcolor == SKColors.Red ? GHApp._orbFillBitmapRed : fillcolor == SKColors.Blue ? GHApp._orbFillBitmapBlue : GHApp._orbFillBitmap;
                SKRect orbFillSrc = new SKRect(0.0f, (float)fillBitmap.Height * (1.0f - orbfillpercentage), (float)fillBitmap.Width, (float)fillBitmap.Height);
                SKRect orbFillDest = new SKRect(orbDest.Left, orbDest.Top + orbDest.Height * (1.0f - orbfillpercentage), orbDest.Right, orbDest.Bottom);
                canvas.DrawImage(fillBitmap, orbFillSrc, orbFillDest,
#if GNH_MAUI
                    new SKSamplingOptions(SKFilterMode.Linear),
#endif
                    paint);
                canvas.DrawImage(GHApp._orbGlassBitmap, orbDest,
#if GNH_MAUI
                    new SKSamplingOptions(SKFilterMode.Linear),
#endif
                    paint);
            }
            StopProfiling(GHProfilingStyle.Bitmap);
            if (val != null && val != "")
            {
                textPaint.TextSize = 36;
                textPaint.Typeface = GHApp.LatoBold;
                SKRect bounds = new SKRect();
                textPaint.MeasureText(val.Length > 4 ? val : "9999", ref bounds);
                float scale = bounds.Width / orbwidth;
                if (scale > 0)
                    textPaint.TextSize = textPaint.TextSize * 0.90f / scale;

                float tx = orbDest.Left + orbDest.Width / 2;
                float ty = orbDest.Top + (orbDest.Height - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent)) / 2 - textPaint.FontMetrics.Ascent;
                textPaint.Style = SKPaintStyle.Stroke;
                textPaint.StrokeWidth = textPaint.TextSize / 10;
                textPaint.Color = SKColors.Black;
                StartProfiling(GHProfilingStyle.Text);
                textPaint.DrawTextOnCanvas(canvas, val, tx, ty, SKTextAlign.Center);
                textPaint.Style = SKPaintStyle.Fill;
                textPaint.Color = SKColors.White;
                textPaint.DrawTextOnCanvas(canvas, val, tx, ty, SKTextAlign.Center);
                StopProfiling(GHProfilingStyle.Text);
            }

            if (showmax && maxval != null && maxval != "")
            {
                textPaint.TextSize = 36;
                textPaint.Typeface = GHApp.LatoBold;
                SKRect bounds = new SKRect();
                textPaint.MeasureText(maxval.Length > 4 ? maxval : "9999", ref bounds);
                float scale = bounds.Width / orbwidth;
                if (scale > 0)
                    textPaint.TextSize = textPaint.TextSize * 0.50f / scale;

                float tx = orbDest.Left + orbDest.Width / 2;
                float ty = orbDest.Bottom - 0.07f * orbDest.Height - (textPaint.FontMetrics.Descent - textPaint.FontMetrics.Ascent) - textPaint.FontMetrics.Ascent;
                textPaint.Style = SKPaintStyle.Stroke;
                textPaint.StrokeWidth = textPaint.TextSize / 10;
                textPaint.Color = SKColors.Black;
                StartProfiling(GHProfilingStyle.Text);
                textPaint.DrawTextOnCanvas(canvas, maxval, tx, ty, SKTextAlign.Center);
                textPaint.Style = SKPaintStyle.Fill;
                textPaint.Color = SKColors.White;
                textPaint.DrawTextOnCanvas(canvas, maxval, tx, ty, SKTextAlign.Center);
                StopProfiling(GHProfilingStyle.Text);
            }
            //textPaint.TextAlign = SKTextAlign.Left;
        }

        /* A gesture that ends without a release leaves no pending press: the hold-to-move
           and long-tap timers stop once the saved event is null */
        private void ResetMainCanvasTouchState()
        {
            TouchDictionary.Clear();
            _touchMoved = false;
            _savedSender = null;
            _savedEventArgs = null;
            _touchWithinSkillButton = false;
            _touchWithinPoleButton = false;
            _touchWithinPrevWepButton = false;
            _touchWithinMonsterButton = false;
            _touchWithinEffectsButton = false;
            _touchWithinHealthOrb = false;
            _touchWithinManaOrb = false;
            _touchWithinStatusBar = false;
            _touchWithinPet = 0;
            _touchWithinYouButton = false;
            _touchWithinContextButton = 0;
            _touchWithinButtonDeadZone = false;
            _touchWithinDashboardToggle = false;
            _touchWithinDashboardLogToggle = false;
        }

        public void SetZoomNormal()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            MapFontSize = DefaultMapFontSize;
        }

        public void SetZoomNormalInCurrentMode()
        {
            if (ZoomAlternateMode)
                MapFontAlternateSize = DefaultMapFontSize * GHConstants.MapFontRelativeAlternateSize;
            else if (ZoomMiniMode)
                MapFontMiniRelativeSize = 1.0f;
            else
                MapFontSize = DefaultMapFontSize;
        }

        public void ZoomIn()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            ZoomInOutInCurrentMode(false, false);
        }

        public void ZoomOut()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
            ZoomInOutInCurrentMode(true, false);
        }

        public void ZoomInOutInCurrentMode(bool isOut, bool isSmallChange)
        {
            bool isMeta = isSmallChange;
            float canvaswidth;
            float canvasheight;
            lock (_savedCanvasLock)
            {
                canvaswidth = _savedCanvasWidth;
                canvasheight = _savedCanvasHeight;
            }
            if (canvaswidth <= 0 || canvasheight <= 0)
                return;

            if (ZoomMiniMode)
            {
                SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                float ratio = !isOut ? (1 + (isMeta ? 0.001f : 0.01f)) : 1 / (1 + (isMeta ? 0.001f : 0.01f));
                AdjustZoomByRatio(ratio, point, point, point);
            }
            else
            {
                float multiplier = isOut ? -1.0f : 1.0f;
                float newfontsize;
                if (ZoomAlternateMode)
                    newfontsize = MapFontAlternateSize + multiplier * (isMeta ? 0.001f : 0.01f) * DefaultMapFontSize;
                else
                    newfontsize = MapFontSize + multiplier * (isMeta ? 0.001f : 0.01f) * DefaultMapFontSize;

                SKPoint point = new SKPoint(canvaswidth / 2, canvasheight / 2);
                SetZoomFontSize(newfontsize, point, point, point);
            }
            MapFontShowPercentageDecimal = isMeta;
        }

        public void SetZoomMini()
        {
            if (!ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
        }
        /* Leaves minimap mode without touching the normal-mode map font size */
        public void ExitZoomMini()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
        }
        public void SetZoomHalf()
        {
            if (ZoomMiniMode)
                ToggleZoomMiniButton_Clicked(null, null);
            if (!ZoomAlternateMode)
                ToggleZoomAlternateButton_Clicked(null, null);
        }
    }
}
