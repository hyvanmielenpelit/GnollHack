using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* StartGame: the callbacks that start a game, in the order the engine calls them: InitWindows, which takes
       the tile arrays and offsets from the engine or the replay, player selection, asking the name, and the
       player name the engine reports once the game has started. */
    public sealed partial class GHGame
    {
        public void ClientCallback_InitWindows()
        {
            Debug.WriteLine("ClientCallback_InitWindows");
            _isWarmingUpCallbacks = false; /* The warm-up has ended by the first callback of the game */
            int animoff = 0, enloff = 0, reoff = 0, general_tile_off = 0, hit_tile_off = 0, ui_tile_off = 0, spell_tile_off = 0, skill_tile_off = 0, command_tile_off = 0, buff_tile_off = 0, cursor_off = 0;

            if (!PlayingReplay)
            {
                /* In replay, the arrays are not initialized by the game, so should not fetch them, but read them from the replay file. */
                /* Initialize now glyph2tile and other relevant arrays */
                IntPtr ti2an_ptr;
                int ti2an_size;
                IntPtr ti2en_ptr;
                int ti2en_size;
                IntPtr ti2ad_ptr;
                int ti2ad_size;
                IntPtr anoff_ptr;
                int anoff_size;
                IntPtr enoff_ptr;
                int enoff_size;
                IntPtr reoff_ptr;
                int reoff_size;
                GHApp.GnollHackService.GetTileArrays(out ti2an_ptr, out ti2an_size, out ti2en_ptr, out ti2en_size, out ti2ad_ptr, out ti2ad_size,
                    out anoff_ptr, out anoff_size, out enoff_ptr, out enoff_size, out reoff_ptr, out reoff_size);
                lock (GHApp.Glyph2TileLock)
                {
                    if (ti2an_ptr != IntPtr.Zero && ti2an_size > 0)
                    {
                        GHApp.Tile2Animation = new short[ti2an_size];
                        Marshal.Copy(ti2an_ptr, GHApp.Tile2Animation, 0, ti2an_size);
                    }
                    if (ti2en_ptr != IntPtr.Zero && ti2en_size > 0)
                    {
                        GHApp.Tile2Enlargement = new short[ti2en_size];
                        Marshal.Copy(ti2en_ptr, GHApp.Tile2Enlargement, 0, ti2en_size);
                    }
                    if (ti2ad_ptr != IntPtr.Zero && ti2ad_size > 0)
                    {
                        GHApp.Tile2Autodraw = new short[ti2ad_size];
                        Marshal.Copy(ti2ad_ptr, GHApp.Tile2Autodraw, 0, ti2ad_size);
                    }
                    if (anoff_ptr != IntPtr.Zero && anoff_size > 0)
                    {
                        GHApp.AnimationOffsets = new int[anoff_size];
                        Marshal.Copy(anoff_ptr, GHApp.AnimationOffsets, 0, anoff_size);
                    }
                    if (enoff_ptr != IntPtr.Zero && enoff_size > 0)
                    {
                        GHApp.EnlargementOffsets = new int[enoff_size];
                        Marshal.Copy(enoff_ptr, GHApp.EnlargementOffsets, 0, enoff_size);
                    }
                    if (reoff_ptr != IntPtr.Zero && reoff_size > 0)
                    {
                        GHApp.ReplacementOffsets = new int[reoff_size];
                        Marshal.Copy(reoff_ptr, GHApp.ReplacementOffsets, 0, reoff_size);
                    }
                    GHApp.GnollHackService.GetOffs(out animoff, out enloff, out reoff, out general_tile_off, out hit_tile_off, out ui_tile_off, out spell_tile_off, out skill_tile_off, out command_tile_off, out buff_tile_off,
                        out cursor_off);
                    GHApp.AnimationOff = animoff;
                    GHApp.EnlargementOff = enloff;
                    GHApp.ReplacementOff = reoff;
                    GHApp.GeneralTileOff = general_tile_off;
                    GHApp.HitTileOff = hit_tile_off;
                    GHApp.UITileOff = ui_tile_off;
                    GHApp.SpellTileOff = spell_tile_off;
                    GHApp.SkillTileOff = skill_tile_off;
                    GHApp.CommandTileOff = command_tile_off;
                    GHApp.BuffTileOff = buff_tile_off;
                    GHApp.CursorOff = cursor_off;
                }

                int total_tiles_used = GHApp.GnollHackService?.GetTotalTiles() ?? 0;
                int total_sheets_used = Math.Min(GHConstants.MaxTileSheets, (total_tiles_used - 1) / GHConstants.NumberOfTilesPerSheet + 1);

                lock (GHApp.Glyph2TileLock)
                {
                    GHApp.UsedTileSheets = total_sheets_used;
                    GHApp.TotalTiles = total_tiles_used;
                    //for (int i = 0; i < total_sheets_used; i++)
                    //{
                    //    GHApp.TilesPerRow[i] = GHApp._tileMap[i].Width / GHConstants.TileWidth;
                    //}
                }
            }

            int[] gl2ti = null;
            byte[] gltifl = null;
            short[] ti2an = null;
            short[] ti2en = null;
            short[] ti2ad = null;
            int[] anoffs = null;
            int[] enoffs = null;
            int[] reoffs = null;
            int nosheets = 0;
            int notiles = 0;
            int[] tilesperrow = null;
            lock (GHApp.Glyph2TileLock)
            {
                ti2an = GHApp.Tile2Animation;
                ti2en = GHApp.Tile2Enlargement;
                ti2ad = GHApp.Tile2Autodraw;
                anoffs = GHApp.AnimationOffsets;
                enoffs = GHApp.EnlargementOffsets;
                reoffs = GHApp.ReplacementOffsets;
                nosheets = GHApp.UsedTileSheets;
                notiles = GHApp.TotalTiles;
                tilesperrow = GHApp.DummyTilesPerRow; // For compatibility
            }
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.InitializeWindows, gl2ti, gltifl, ti2an, ti2en, ti2ad, anoffs, enoffs, reoffs, nosheets, notiles, tilesperrow,
                    animoff, enloff, reoff, general_tile_off, hit_tile_off, ui_tile_off, spell_tile_off, skill_tile_off, command_tile_off, buff_tile_off, cursor_off);
            }
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideLoadingScreen));
        }

        public int ClientCallback_PlayerSelection()
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.PlayerSelection);
            }

            Debug.WriteLine("ClientCallback_PlayerSelection");
            return 0;
        }

        public int Replay_AskName(string modeName, string modeDescription, string enteredPlayerName)
        {
            /* A search skips the wait between showing and hiding the name page, so the hide
               would pop the modal stack while the name page's push is still in progress */
            if (GHApp.IsReplaySearching)
                return 0;
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.AskName, modeName, modeDescription, enteredPlayerName));
            WaitAndCheckPauseReplay(GHConstants.ReplayAskNameDelay2);
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.HideAskNamePage));
            return 0;
        }

        public int ClientCallback_AskName(string modeName, string modeDescription, IntPtr out_string_ptr)
        {
            Debug.WriteLine("ClientCallback_AskName");

            _characternameSet = false;
            CharacterName = "";
            RequestQueue.Enqueue(new GHRequest(this, GHRequestType.AskName, modeName, modeDescription));
            int savedKeyWait = BeginKeyWait(GHKeyWaitKind.UiWait);
            while (!_characternameSet)
            {
                Thread.Sleep(GHConstants.PollingInterval);
                PollResponseQueue();
            }
            EndKeyWait(savedKeyWait);

            if (out_string_ptr != IntPtr.Zero && CharacterName != "")
            {
                byte[] utf8text = Encoding.UTF8.GetBytes(CharacterName);
                Marshal.Copy(utf8text, 0, out_string_ptr, utf8text.Length);
                Marshal.WriteByte(out_string_ptr, utf8text.Length, 0);
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.AskName, modeName, modeDescription, CharacterName);
                }
                return 1;
            }
            else
            {
                if (IsRecording)
                {
                    RecordFunctionCall(RecordedFunctionID.AskName, modeName, modeDescription, "");
                }
                return 0;
            }
        }

        public void ClientCallback_ReportPlayerName(string used_player_name)
        {
            if (IsRecording)
            {
                RecordFunctionCall(RecordedFunctionID.ReportPlayerName, used_player_name);
            }
            _knownPlayerName = used_player_name;
            if (used_player_name != null && used_player_name != "")
            {
                if(GHApp.TournamentMode && !PlayingReplay)
                    GHApp.SaveLastUsedTournamentPlayerName(used_player_name);
                else
                    GHApp.SaveLastUsedPlayerName(used_player_name);
            }
            GHApp.AddSentryBreadcrumb("Used player name reported: " + used_player_name, GHConstants.SentryGnollHackGeneralCategoryName);
        }
    }
}
