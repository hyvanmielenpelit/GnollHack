using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
#endif

namespace GnollHackX
{
    /* Achievements, discovered music, and the user data file that keeps both */
    public static partial class GHApp
    {
        private static readonly object _discoveredMusicLock = new object();
        private static List<DiscoveredMusic> _discoveredMusicList = new List<DiscoveredMusic>();
        private static long _discoveredMusicBits = 0L;
        private static bool _discoveredMusicFound = false;
        private static int _discoveredMusicSaveIndex = -1;
        public static long DiscoveredMusicBits { get { lock (_discoveredMusicLock) { return _discoveredMusicBits; } } set { lock (_discoveredMusicLock) { _discoveredMusicBits = value; } } }
        public static bool DiscoveredMusicFound { get { lock (_discoveredMusicLock) { return _discoveredMusicFound; } } }

        private static int _ghSoundCache = -1; /* PlayMusic generally calls with the same music every turn until the music changes, so it makes sense to check first if the ghsound is the same as previous one */
        public static void AddDiscoveredMusic(int ghsound)
        {
            if (ghsound == _ghSoundCache)
                return;
            _ghSoundCache = ghsound;

            lock (_discoveredMusicLock)
            {

                foreach (DiscoveredMusic discoveredMusic in _discoveredMusicList)
                {
                    if (discoveredMusic.ghsound == ghsound)
                        return;
                }
                _discoveredMusicList.Add(new DiscoveredMusic(ghsound));
                _discoveredMusicFound = true;
            }
        }

        public static void AddPreDiscoveredMusic()
        {
            lock (_discoveredMusicLock)
            {
                long bits = _discoveredMusicBits;
                for (int i = 0; i < GHSoundTrack.GnollHackSoundTracks.Count && i < 64; i++)
                {
                    long bit = 1L << i;
                    if ((bits & bit) != 0)
                    {
                        GHSoundTrack track = GHSoundTrack.GnollHackSoundTracks[i];
                        if (track.GHSoundList.Count > 0)
                        {
                            for (int k = 0; k < track.GHSoundList.Count; k++)
                            {
                                AddDiscoveredMusic(track.GHSoundList[k]);
                            }
                        }
                    }
                }
            }
        }

        public static void ProcessDiscoveredMusic()
        {
            bool changed = false;
            long bits = 0L;
            lock (_discoveredMusicLock)
            {
                if (!_discoveredMusicFound)
                    return;

                bits = _discoveredMusicBits;
                for (int j = _discoveredMusicSaveIndex + 1; j < _discoveredMusicList.Count; j++)
                {
                    DiscoveredMusic discoveredMusic = _discoveredMusicList[j];
                    for (int i = 0; i < GHSoundTrack.GnollHackSoundTracks.Count && i < 64; i++)
                    {
                        long bit = 1L << i;
                        if ((bits & bit) == 0)
                        {
                            /* Note: Several soundtracks can be present in the same ghsound */
                            GHSoundTrack track = GHSoundTrack.GnollHackSoundTracks[i];
                            if (track.GHSoundList.Contains(discoveredMusic.ghsound))
                            {
                                bits |= bit;
                                changed = true;
                            }
                        }
                    }
                }
                if (changed)
                {
                    _discoveredMusicBits = bits;
                }
                _discoveredMusicFound = false;
                _discoveredMusicSaveIndex = _discoveredMusicList.Count - 1;
            }
            if (changed)
            {
                SetDiscoveredTracks(bits, true, false);
            }
        }

        /* The DiscoveredMusicBits preference and its user-data copy only ever gain bits, so they are reconciled to
           their union. Returns the union of the copies that exist. setPreference: the preference must be set to it.
           setUserData: the user data must be set to it. saveUserData: that change must also be written to disk;
           false when the user data had no value, which is set in memory only. */
        private static long MergeDiscoveredMusic(bool preferenceExists, long preferenceBits, bool userDataExists,
            long userDataBits, out bool setPreference, out bool setUserData, out bool saveUserData)
        {
            long merged = (preferenceExists ? preferenceBits : 0L) | (userDataExists ? userDataBits : 0L);
            setPreference = userDataExists && (!preferenceExists || merged != preferenceBits);
            setUserData = preferenceExists && (!userDataExists || merged != userDataBits);
            saveUserData = setUserData && userDataExists;
            return merged;
        }

        public static void CheckUserData()
        {
            try
            {
                bool preferenceExists = Preferences.ContainsKey("DiscoveredMusicBits");
                long preferenceBits = preferenceExists ? Preferences.Get("DiscoveredMusicBits", 0L) : 0L;
                bool userDataExists = UserDataContainsDiscoveredTracks();
                long userDataBits = GetDiscoveredTracks();
                bool setPreference, setUserData, saveUserData;
                long mergedBits = MergeDiscoveredMusic(preferenceExists, preferenceBits,
                    userDataExists, userDataBits, out setPreference, out setUserData, out saveUserData);
                if (setUserData)
                    AddUserData("DiscoveredMusicBits", mergedBits, !saveUserData, out long changedBits);
                if (setPreference)
                    Preferences.Set("DiscoveredMusicBits", mergedBits);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static bool UserDataContainsDiscoveredTracks()
        {
            return _userData != null && _userData.LongDictionary.ContainsKey("DiscoveredMusicBits");
        }

        public static long GetDiscoveredTracks()
        {
            return GetUserData("DiscoveredMusicBits", 0L);
        }

        public static long GetUserData(string key, long defVal)
        {
            if (string.IsNullOrEmpty(key))
                return defVal;
            if (_userData == null)
                return defVal;
            if (_userData.LongDictionary.TryGetValue(key, out long res))
                return res;
            return defVal;
        }

        public static void SetDiscoveredTracks(long val, bool preferencesToo, bool initial)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (preferencesToo)
                        Preferences.Set("DiscoveredMusicBits", val);
                    AddUserData("DiscoveredMusicBits", val, initial, out long changedBits);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                }
            });
        }

        public static void AddGainedAchievements()
        {
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                long val = GetUserData(GHConstants.AchievementLongPrefix + i, 0L);
                _achievements[i] = val;
            }
        }

        public static void CalculateAchievementsInCategory(int categoryId, out int gainedCount, out int visibleCount)
        {
            int achievementLongIdx;
            int achievementBitIdx;
            long achievementBit;
            var achievementList = AchievementDefinitions;
            gainedCount = visibleCount = 0;
            for (int i = 0; i < achievementList.Length; i++)
            {
                Achievement achievement = achievementList[i];
                if (achievement == null)
                    continue;
                if (categoryId >= 0 && achievement.CategoryId != categoryId)
                    continue;
                achievementLongIdx = i / 64;
                achievementBitIdx = i % 64;
                achievementBit = 1L << achievementBitIdx;
                if (!IsAchievementVisible(i))
                    continue;
                visibleCount++;
                if ((_achievements[achievementLongIdx] & achievementBit) != 0L)
                    gainedCount++;
            }
        }

        public static void InitAchievements()
        {
            /* Most important ones, starting and main quests */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR] =
                new Achievement("The Amulet of Yendor", "Find and obtain the possession of the fabled Amulet of Yendor",
                (int)gui_achievement_categories.Playthrough, -1);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE] =
                new Achievement("Bottom of the Dungeon", "Reach the bottom of the Dungeons of Doom",
                (int)gui_achievement_categories.Exploration, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_OPTIONAL_QUEST] =
                new Achievement("Optional Quest", "Complete the optional quest with any character",
                (int)gui_achievement_categories.Playthrough, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_THE_QUEST] =
                new Achievement("The Quest", "Complete the Quest branch",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BELL_OF_OPENING] =
                new Achievement("The Bell of Opening", "Find and obtain the possession of the Bell of Opening",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_CANDELABRUM_OF_INVOCATION] =
                new Achievement("The Candelabrum of Invocation", "Find and obtain the possession of the Candelarbrum of Invocation",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BOOK_OF_THE_DEAD] =
                new Achievement("The Book of the Dead", "Find and obtain the possession of the Book of the Dead",
                (int)gui_achievement_categories.Playthrough, 0, false);


            /* Gameplay */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PLAYED_GAME_IN_CLASSIC_MODE] =
                new Achievement("Play in Classic Mode", "Start a game in classic mode",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_IDENTIFIED_AN_ITEM] =
                new Achievement("Identify an Item", "Use any of the identification means in the game",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_USED_WAND_OF_PROBING] =
                new Achievement("Probing", "Use a wand or spell of probing to probe something",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_MADE_A_WISH] =
                new Achievement("Make a Wish", "Wish for an object using any means in the game",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CONSULTED_ORACLE] =
                new Achievement("Consult the Oracle", "Locate the Oracle and buy a consultation",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENGRAVED_ELBERETH] =
                new Achievement("Engrave Elbereth", "Engrave the name of Elbereth on the ground to protect you",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SOLVED_CASTLE_TUNE] =
                new Achievement("Castle Tune", "Solve the castle tune to control the drawbridge",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_GENOCIDED_MONSTERS] =
                new Achievement("Genocide", "Genocide a type of monsters using any means available in the game",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_BROKE_CHEST_LOCK_BY_KICKING] =
                new Achievement("Kick Chest Lock", "Break the lock on a locked chest or box by kicking",
                (int)gui_achievement_categories.Gameplay, 0);
            //AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_KICKED_IN_LOCKED_DOOR] =
            //    new Achievement("Kick In Locked Door", "Break a locked door by kicking",
            //    (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_SECRET_DOOR_OR_PASSAGE] =
                new Achievement("Secret Door or Passage", "Find a secret door or passage by searching or other means",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_POLYMORPHED_FORM] =
                new Achievement("Polymorph Self", "Polymorphed one's own form",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DISARMED_TRAP] =
                new Achievement("Disarm Trap", "Disarm any trap in the game",
                (int)gui_achievement_categories.Gameplay, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_IDENTIFIED_BLESSEDNESS_ON_ALTAR] =
                new Achievement("Blessedness on Altar", "Determine an object's blessed or cursed status by dropping it on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PRAYED] =
                new Achievement("Praying", "Pray successfully to your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SACRIFICED] =
                new Achievement("Sacrifice", "Sacrifice a suitable corpse to your god on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_WAS_GIFTED_ARTIFACT] =
                new Achievement("Gift of God", "Receive an item gifted by your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_WAS_CROWNED] =
                new Achievement("Crowning", "Become crowned by your god",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CREATED_HOLY_WATER_ON_ALTAR] =
                new Achievement("Create Holy Water", "Create holy water by praying on an altar",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_CONVERTED_ALTAR] =
                new Achievement("Convert an Altar", "Convert an altar to your alignment by sacrificing a corpse on it",
                (int)gui_achievement_categories.Gameplay, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DETERMINED_CURSED_STATUS_WITH_PET] =
                new Achievement("Cursed Item Eschewed", "Observe a pet reluctantly step over a cursed item on the floor",
                (int)gui_achievement_categories.Gameplay, 0, false);

            /* Experience levels */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5] =
                new Achievement("Experience Level 5", "Reach experience level 5 with any character", "Experience Level 05",
                (int)gui_achievement_categories.Gameplay, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10] =
                new Achievement("Experience Level 10", "Reach experience level 10 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15] =
                new Achievement("Experience Level 15", "Reach experience level 15 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20] =
                new Achievement("Experience Level 20", "Reach experience level 20 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25] =
                new Achievement("Experience Level 25", "Reach experience level 25 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_30] =
                new Achievement("Experience Level 30", "Reach experience level 30 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_35] =
                new Achievement("Experience Level 35", "Reach experience level 35 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_30);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_40] =
                new Achievement("Experience Level 40", "Reach experience level 40 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_35);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_45] =
                new Achievement("Experience Level 45", "Reach experience level 45 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_40);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_50] =
                new Achievement("Experience Level 50", "Reach experience level 50 with any character",
                (int)gui_achievement_categories.Gameplay, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_45);

            /* Combat */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_WIZARD_OF_YENDOR] =
                new Achievement("Defeat the Wizard", "Defeat the Wizard of Yendor",
                (int)gui_achievement_categories.Combat, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MEDUSA] =
                new Achievement("Defeat Medusa", "Defeat Medusa, a legendary monster with a petrifying gaze",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_QUEST_NEMESIS] =
                new Achievement("Defeat Quest Nemesis", "Defeat a quest nemesis",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_VLAD_THE_IMPALER] =
                new Achievement("Defeat Vlad the Impaler", "Defeat Vlad the Impaler, Lord of the Vampires",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_HIGH_PRIEST_OF_MOLOCH] =
                new Achievement("Defeat High Priest of Moloch", "Defeat the High Priest of Moloch at the Sanctum",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_SANCTUM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YACC] =
                new Achievement("Defeat Yacc", "Defeat Yacc, the Demon Lord of Bovines",
                (int)gui_achievement_categories.Combat, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MODRON_PRIMUS] =
                new Achievement("Defeat Modron Primus", "Defeat the Modron Primus, Ruler of the Modrons",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_PROTONUS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEMOGORGON] =
                new Achievement("Defeat Demogorgon", "Defeat Demogorgon, the Prince of Demons",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ASMODEUS] =
                new Achievement("Defeat Asmodeus", "Defeat Asmodeus, Arch-Devil and Ruler of Nine Hells",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DISPATER] =
                new Achievement("Defeat Dispater", "Defeat Dispater, Arch-Devil and ruler of Dis",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAALZEBUB] =
                new Achievement("Defeat Baalzebub", "Defeat Baalzebub, Arch-Devil and Lord of Lies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORCUS] =
                new Achievement("Defeat Orcus", "Defeat Orcus, the Demon Prince of the Undead",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YEENAGHU] =
                new Achievement("Defeat Yeenaghu", "Defeat Yeenaghu, the Demon Lord of Gnolls",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_JUBILEX] =
                new Achievement("Defeat Jubilex", "Defeat Jubilex, the Faceless Lord, Demon Lord of Slimes",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GERYON] =
                new Achievement("Defeat Geryon", "Defeat Geryon, the Arch-Devil",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAPHOMET] =
                new Achievement("Defeat Baphomet", "Defeat Baphomet, the Demon Prince of Minotaurs",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_DEMON_PRINCES] =
                new Achievement("Defeat Lords of Gehennom", "Defeat all arch-devils, demon lords, and demon princes",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TARRASQUE] =
                new Achievement("Defeat Tarrasque", "Defeat the Tarrasque, the great reptilian punisher",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEATH] =
                new Achievement("Defeat Death", "Defeat Death, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_PESTILENCE] =
                new Achievement("Defeat Pestilence", "Defeat Pestilence, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_FAMINE] =
                new Achievement("Defeat Famine", "Defeat Famine, one of the horsemen of the apocalypse",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_RIDERS] =
                new Achievement("Defeat All Horsemen", "Defeat Death, Famine, and Pestilence",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_CERBERUS] =
                new Achievement("Defeat Cerberus", "Defeat Cerberus, the three-headed hell hound",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_AMONKET] =
                new Achievement("Defeat Amonket", "Defeat Amonket, the ruler of the Greater Mummies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_CROESUS] =
                new Achievement("Defeat Croesus", "Defeat Croesus, the ruler of Fort Ludious",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GARGANTUAN_MIMIC] =
                new Achievement("Defeat Gargantuan Mimic", "Defeat the Gargantuan Mimic, the largest and meanest mimic in the Dungeons of Doom",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_XAN] =
                new Achievement("Defeat Xan", "Defeat a xan, a troublesome insect",
                (int)gui_achievement_categories.Combat, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORC_AND_A_PIE] =
                new Achievement("Orc and a Pie", "Defeat the orc guarding a pie",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORC_CAPTAIN_AND_A_PIE] =
                new Achievement("Orc Captain and Many Pies", "Defeat the orc captain guarding a box full of pies",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_LICH] =
                new Achievement("Defeat Lich", "Defeat any type of lich, a high-level undead wizard",
                (int)gui_achievement_categories.Combat, 0);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MASTER_LICH] =
                new Achievement("Defeat Master Lich", "Defeat a lich of at least master level",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_LICH);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ARCH_LICH] =
                new Achievement("Defeat Arch-Lich", "Defeat an arch-lich, the most powerful type of lich",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_MASTER_LICH);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TENTACLED_ONE] =
                new Achievement("Defeat Tentacled One", "Defeat any type of a tentacled one, a brain-eating horror",
                (int)gui_achievement_categories.Combat, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ELDER_TENTACLED_ONE] =
                new Achievement("Defeat Elder Tentacled One", "Defeat an elder tentacled one, a powerful brain-eating horror",
                (int)gui_achievement_categories.Combat, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_TENTACLED_ONE);


            /* Exploration */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5] =
                new Achievement("Dungeon Level 5", "Reach dungeon level 5 with any character", "Dungeon Level 05",
                (int)gui_achievement_categories.Exploration, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10] =
                new Achievement("Dungeon Level 10", "Reach dungeon level 10 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15] =
                new Achievement("Dungeon Level 15", "Reach dungeon level 15 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_20] =
                new Achievement("Dungeon Level 20", "Reach dungeon level 20 with any character",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MEDUSA_ISLAND] =
                new Achievement("Medusa Level", "Reach the Medusa's Island in the Dungeons of Doom",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES] =
                new Achievement("Gnomish Mines", "Find and enter the Gnomish Mines",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MINE_TOWN] =
                new Achievement("Visit Mine Town", "Find and visit Mine Town",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_MINES_END] =
                new Achievement("Reach Mines' End", "Descend to the bottom of the Gnomish Mines",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_GLADSTONE] =
                new Achievement("Find Gladstone", "Find and obtain the possession of the Gladstone",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GNOMISH_MINES);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN] =
                new Achievement("Sokoban", "Find Sokoban, a tower with a boulder puzzle",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_TOP_OF_SOKOBAN] =
                new Achievement("Reach the Top of Sokoban", "Reach the top level of Sokoban",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_SOLVED_SOKOBAN] =
                new Achievement("Solve Sokoban", "Solve the Sokoban puzzles",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_SOKOBAN);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_LARGE_CIRCULAR_DUNGEON] =
                new Achievement("Large Circular Dungeon", "Find the Large Circular Dungeon",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_QUANTUM_CORE] =
                new Achievement("Reach Quantum Core", "Find and enter the Quantum Core",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_LARGE_CIRCULAR_DUNGEON);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_FORT_LUDIOUS] =
                new Achievement("Fort Ludious", "Find Fort Ludious",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_HELLISH_PASTURES] =
                new Achievement("Hellish Pastures", "Locate and enter the Hellish Pastures, a special branch of Gehennom",
                (int)gui_achievement_categories.Exploration, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_PLANE_OF_THE_MODRON] =
                new Achievement("Plane of the Modron", "Locate and enter the Plane of Modron",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_PROTONUS] =
                new Achievement("Protonus", "Enter the final level to the Plane of the Modron",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_PRIME_CODEX] =
                new Achievement("The Prime Codex", "Find and obtain the possession of the Prime Codex",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM] =
                new Achievement("Gehennom", "Reach Gehennom",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_BOTTOM_OF_GEHENNOM] =
                new Achievement("Invocation Level", "Reach the bottom of Gehennom",
                (int)gui_achievement_categories.Exploration, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_VALLEY_OF_THE_DEAD] =
                new Achievement("Valley of the Dead", "Reach the Valley of the Dead",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_WIZARD_TOWER] =
                new Achievement("Wizard's Tower", "Reach the Tower of the Wizard of Yendor",
                (int)gui_achievement_categories.Exploration, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_VLAD_TOWER] =
                new Achievement("Vlad's Tower", "Reach the Tower of the Vlad the Impaler",
                (int)gui_achievement_categories.Exploration, 0, false);


            /* Playthrough */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST] =
                new Achievement("Enter the Quest", "Locate and enter the Quest branch",
                (int)gui_achievement_categories.Playthrough, 0, false);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_FINAL_QUEST_LEVEL] =
                new Achievement("Lair of Quest Nemesis", "Enter the final quest level to face the quest nemesis",
                (int)gui_achievement_categories.Playthrough, 0, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_VIBRATING_SQUARE] =
                new Achievement("Vibrating Square", "Find the vibrating square at the bottom of Gehennom",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_BOTTOM_OF_GEHENNOM);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_PERFORMED_THE_RITUAL] =
                new Achievement("Invocation Ritual", "Perform the Invocation Ritual",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_VIBRATING_SQUARE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_SANCTUM] =
                new Achievement("Sanctum of Moloch", "Enter the Sanctum of Moloch",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_PERFORMED_THE_RITUAL);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_ELEMENTAL_PLANES] =
                new Achievement("Elemental Planes", "Reach the end game",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_ASTRAL_PLANE] =
                new Achievement("Astral Plane", "Reach the final level of the end game",
                (int)gui_achievement_categories.Playthrough, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR);

            /* Ascension */
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED] =
                new Achievement("Ascended", "Win the game by ascending a character to demigodhood",
                (int)gui_achievement_categories.Ascension, 0);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE] =
                new Achievement("Ascended in Classic Mode", "Ascended a character in classic mode",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended at Expert", "Ascended a character at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended at Master", "Ascended a character at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended at Grand Master", "Ascended a character at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_ONE_MILLION_POINTS] =
                new Achievement("Ascended with Million Points", "Ascended a character with at least a million points", "Ascended with 001 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIVE_MILLION_POINTS] =
                new Achievement("Ascended with 5 Million Points", "Ascended a character with at least 5 million points", "Ascended with 005 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_ONE_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_TEN_MILLION_POINTS] =
                new Achievement("Ascended with 10 Million Points", "Ascended a character with at least 10 million points", "Ascended with 010 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIVE_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIFTY_MILLION_POINTS] =
                new Achievement("Ascended with 50 Million Points", "Ascended a character with at least 50 million points", "Ascended with 050 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_TEN_MILLION_POINTS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_HUNDRED_MILLION_POINTS] =
                new Achievement("Ascended with 100 Million Points", "Ascended a character with at least 100 million points", "Ascended with 100 Million Points",
                (int)gui_achievement_categories.Ascension, 0, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WITH_AT_LEAST_FIFTY_MILLION_POINTS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Expert", "Ascended an archaeologist at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Expert", "Ascended a barbarian at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Expert", "Ascended a caveman/woman at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Healer at Expert", "Ascended a healer at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Knight at Expert", "Ascended a knight at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Monk at Expert", "Ascended a monk at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Priest at Expert", "Ascended a priest at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Ranger at Expert", "Ascended a ranger at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Rogue at Expert", "Ascended a rogue at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Samurai at Expert", "Ascended a samurai at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Expert", "Ascended a valkyrie at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Tourist at Expert", "Ascended a tourist at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended Wizard at Expert", "Ascended a wizard at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_EXPERT_DIFFICULTY] =
                new Achievement("Ascended All Roles at Expert", "Ascended all roles at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -11, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Expert", "Ascended a character within 40,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Expert", "Ascended a character within 35,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Expert", "Ascended a character within 30,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Expert", "Ascended a character within 25,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Expert", "Ascended a character within 20,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Expert", "Ascended a character within 15,000 turns at expert difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -1, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY_WITHIN_20000_TURNS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Master", "Ascended an archaeologist at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Master", "Ascended a barbarian at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Master", "Ascended a caveman/woman at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Healer at Master", "Ascended a healer at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Knight at Master", "Ascended a knight at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Monk at Master", "Ascended a monk at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Priest at Master", "Ascended a priest at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Ranger at Master", "Ascended a ranger at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Rogue at Master", "Ascended a rogue at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Samurai at Master", "Ascended a samurai at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Master", "Ascended a valkyrie at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Tourist at Master", "Ascended a tourist at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended Wizard at Master", "Ascended a wizard at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_MASTER_DIFFICULTY] =
                new Achievement("Ascended All Roles at Master", "Ascended all roles at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -12, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Master", "Ascended a character within 40,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Master", "Ascended a character within 35,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Master", "Ascended a character within 30,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Master", "Ascended a character within 25,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Master", "Ascended a character within 20,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Master", "Ascended a character within 15,000 turns at master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -2, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY_WITHIN_20000_TURNS);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Archaeologist at Grand Master", "Ascended an archaeologist at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Barbarian at Grand Master", "Ascended a barbarian at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Caveman/woman at Grand Master", "Ascended a caveman/woman at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Healer at Grand Master", "Ascended a healer at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Knight at Grand Master", "Ascended a knight at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Monk at Grand Master", "Ascended a monk at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Priest at Grand Master", "Ascended a priest at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Ranger at Grand Master", "Ascended a ranger at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Rogue at Grand Master", "Ascended a rogue at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Samurai at Grand Master", "Ascended a samurai at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Valkyrie at Grand Master", "Ascended a valkyrie at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Tourist at Grand Master", "Ascended a tourist at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended Wizard at Grand Master", "Ascended a wizard at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_GRAND_MASTER_DIFFICULTY] =
                new Achievement("Ascended All Roles at Grand Master", "Ascended all roles at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -13, false);

            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_40000_TURNS] =
                new Achievement("Ascended within 40000 turns at Grand Master", "Ascended a character within 40,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_35000_TURNS] =
                new Achievement("Ascended within 35000 turns at Grand Master", "Ascended a character within 35,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_40000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_30000_TURNS] =
                new Achievement("Ascended within 30000 turns at Grand Master", "Ascended a character within 30,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_35000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_25000_TURNS] =
                new Achievement("Ascended within 25000 turns at Grand Master", "Ascended a character within 25,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_30000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_20000_TURNS] =
                new Achievement("Ascended within 20000 turns at Grand Master", "Ascended a character within 20,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_25000_TURNS);
            AchievementDefinitions[(int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_15000_TURNS] =
                new Achievement("Ascended within 15000 turns at Grand Master", "Ascended a character within 15,000 turns at grand master difficulty in classic mode",
                (int)gui_achievement_categories.Ascension, -3, (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY_WITHIN_20000_TURNS);

        }


        private static GHUserData _userData = null;
        private static int _userDataNeedsSavingToDisk = 0;
        public static bool UserDataNeedsSavingToDisk { get { return Interlocked.CompareExchange(ref _userDataNeedsSavingToDisk, 0, 0) != 0; } set { Interlocked.Exchange(ref _userDataNeedsSavingToDisk, value ? 1 : 0); } }
        public static void ReadUserData()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            if (File.Exists(filePath))
            {
                bool readSuccessful = false;
                try
                {
                    using (FileStream fs = File.OpenRead(filePath))
                    {
                        using (StreamReader sr = new StreamReader(fs))
                        {
                            string json = sr.ReadToEnd();
                            _userData = JsonConvert.DeserializeObject<GHUserData>(json);
                            readSuccessful = true;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
                if (!readSuccessful)
                {
                    try
                    {
                        File.Delete(filePath);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }

            if (_userData == null)
                _userData = new GHUserData();
        }

        public static void DeleteUserData()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            if (_userData != null)
                _userData.Clear();
        }

        public static bool AddUserData(string key, long val, bool initial, out long changedVal, bool addBit = false)
        {
            bool addSuccessful = false;
            if (_userData == null)
                _userData = new GHUserData();
            changedVal = 0;
            if (_userData != null)
            {
                /* Add first */
                if (key != null)
                {
                    if (_userData.LongDictionary.ContainsKey(key))
                    {
                        try
                        {
                            if (addBit)
                            {
                                long oldVal = _userData.LongDictionary[key];
                                long newVal = oldVal | val;
                                if (newVal != oldVal)
                                {
                                    _userData.LongDictionary[key] = newVal;
                                    changedVal = newVal & ~oldVal;
                                    addSuccessful = true;
                                }
                            }
                            else
                            {
                                if (_userData.LongDictionary[key] != val)
                                {
                                    _userData.LongDictionary[key] = val;
                                    changedVal = val;
                                    addSuccessful = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                    }
                    else
                    {
#if GNH_MAUI
                        addSuccessful = _userData.LongDictionary.TryAdd(key, val);
                        if (addSuccessful)
                            changedVal = val;
#else
                        try
                        {
                            _userData.LongDictionary.Add(key, val);
                            addSuccessful = true;
                            changedVal = val;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
#endif
                    }
                }

                /* Then queue for writing to disk (and only if the value did change) */
                if (addSuccessful && !initial)
                {
                    UserDataNeedsSavingToDisk = true;
                }
            }
            return addSuccessful;
        }

        public static bool AddUserData(string key, bool val, bool initial = false)
        {
            bool addSuccessful = false;
            if (_userData == null)
                _userData = new GHUserData();
            if (_userData != null)
            {
                /* Add first */
                if (key != null)
                {
                    if (_userData.BoolDictionary.ContainsKey(key))
                    {
                        try
                        {
                            if (_userData.BoolDictionary[key] != val)
                            {
                                _userData.BoolDictionary[key] = val;
                                addSuccessful = true;
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
                    }
                    else
                    {
#if GNH_MAUI
                        addSuccessful = _userData.BoolDictionary.TryAdd(key, val);
#else
                        try
                        {
                            _userData.BoolDictionary.Add(key, val);
                            addSuccessful = true;
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine(ex.Message);
                        }
#endif
                    }
                }

                /* Then queue for writing to disk (and only if the value did change) */
                if (addSuccessful && !initial)
                {
                    UserDataNeedsSavingToDisk = true;
                }
            }
            return addSuccessful;
        }

        public static void CheckWriteUserDataToDisk()
        {
            if (UserDataNeedsSavingToDisk)
            {
                try
                {
                    WriteUserDataToDisk();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static void WriteUserDataToDisk()
        {
            string dirPath = Path.Combine(GHPath, GHConstants.UserDataDirectory);
            string filePath = Path.Combine(dirPath, GHConstants.UserDataFileName);
            try
            {
                if (File.Exists(filePath))
                    File.Delete(filePath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            try
            {
                if (!Directory.Exists(dirPath))
                    AppUtils.CheckCreateDirectory(dirPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
            if (_userData == null)
                return;
            try
            {
                using (FileStream fs = File.OpenWrite(filePath))
                {
                    using (StreamWriter sr = new StreamWriter(fs))
                    {
                        string json = JsonConvert.SerializeObject(_userData);
                        sr.Write(json);
                    }
                }
                UserDataNeedsSavingToDisk = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public static readonly AchievementCategory[] AchievementCategories =
        {
            new AchievementCategory("Gameplay"),
            new AchievementCategory("Combat"),
            new AchievementCategory("Exploration"),
            new AchievementCategory("Playthrough"),
            new AchievementCategory("Ascension"),
        };

        public static readonly AchievementTier[] AchievementTiers =
        {
            new AchievementTier("Novice", 0),
            new AchievementTier("Explorer", 
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_5 },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_5 },
                }),
            new AchievementTier("Dungeoneer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_10, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_10 },
                }),
            new AchievementTier("Venturer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_15, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_DUNGEON_LEVEL_15 },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_THE_QUEST },
                }),
            new AchievementTier("Adventurer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_20, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_CASTLE },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BELL_OF_OPENING },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_COMPLETED_THE_QUEST },
                }),
            new AchievementTier("Grand Adventurer",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_REACHED_EXPERIENCE_LEVEL_25, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ENTERED_GEHENNOM, },
                }),
            new AchievementTier("Hero",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_CANDELABRUM_OF_INVOCATION, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_VLAD_THE_IMPALER, },
                }),
            new AchievementTier("Grand Hero",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_BOOK_OF_THE_DEAD, },
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_WIZARD_OF_YENDOR, },
                }),
            new AchievementTier("Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_FOUND_AMULET_OF_YENDOR, },
                }),
            new AchievementTier("Ascended Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED, },
                }),
            new AchievementTier("Ascended Grand Hero of Yendor",
                new List<List<int>>()
                {
                    new List<int>() { (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_IN_CLASSIC_MODE, },
                }),
            new AchievementTier("Ascended Grand Hero of Yendor", "Expert Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_EXPERT_DIFFICULTY),
            new AchievementTier("Ascended Grand Hero of Yendor", "Master Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_MASTER_DIFFICULTY),
            new AchievementTier("Ascended Grand Hero of Yendor", "Grand Master Class", (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_AT_GRAND_MASTER_DIFFICULTY),
        };

        public static readonly AchievementBundle[] AchievementBundles =
        {
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_EXPERT_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_EXPERT_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_EXPERT_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_MASTER_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_MASTER_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ALL_ROLES_AT_GRAND_MASTER_DIFFICULTY,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ARCHAEOLOGIST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_BARBARIAN_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_CAVEMAN_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_HEALER_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_KNIGHT_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_MONK_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_PRIEST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_RANGER_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_ROGUE_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_SAMURAI_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_VALKYRIE_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_TOURIST_AT_GRAND_MASTER_DIFFICULTY,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_ASCENDED_WIZARD_AT_GRAND_MASTER_DIFFICULTY,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_RIDERS,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEATH,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_FAMINE,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_PESTILENCE,
                }),
            new AchievementBundle((int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ALL_DEMON_PRINCES,
                new List<int>{
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DEMOGORGON,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ASMODEUS,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_DISPATER,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAALZEBUB,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_ORCUS,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YEENAGHU,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_JUBILEX,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_GERYON,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_BAPHOMET,
                    (int)gui_achievement_types.GUI_ACHIEVEMENT_DEFEATED_YACC,
                }),
        };

        public static readonly Achievement[] AchievementDefinitions = new Achievement[(int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS];

        /* Access only from the main thread */
        private static long[] _achievements = new long[GHConstants.NumGuiAchievementLongs];
        /* Access from any thread */
        public static readonly ConcurrentQueue<int> AchievementQueue = new ConcurrentQueue<int>();

        public static bool IsAchievementGained(int achievementId)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;

            int achievementLongIdx = achievementId / 64;
            int achievementBitIdx = achievementId % 64;
            long achievementBit = 1L << achievementBitIdx;
            return (_achievements[achievementLongIdx] & achievementBit) != 0L;
        }

        public static bool IsAchievementGainedWithNewBits(int achievementId, long[] newBitArray)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;

            int achievementLongIdx = achievementId / 64;
            int achievementBitIdx = achievementId % 64;
            long achievementBit = 1L << achievementBitIdx;
            return ((_achievements[achievementLongIdx] | newBitArray[achievementLongIdx]) & achievementBit) != 0L;
        }

        public static bool IsAchievementVisible(int achievementId)
        {
            if (achievementId < 0 || achievementId >= (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS)
                return false;
            Achievement achivement = AchievementDefinitions[achievementId];
            if (achivement == null)
                return false;
            if (achivement.IsVisible)
                return true;
            if (IsAchievementGained(achievementId))
                return true;
            if (achivement.MadeVisibleById > 0)
                return IsAchievementGained(achivement.MadeVisibleById);
            return false;
        }

        public static List<int> GetAchievementsGained()
        {
            List<int> achievementsGained = new List<int>();
            if (_userData == null)
                return achievementsGained;
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                if (_userData.LongDictionary.TryGetValue(GHConstants.GainedAchievementLongPrefix + i, out long bits))
                {
                    if (bits != 0)
                    {
                        for (int j = 0; j < 64; j++)
                        {
                            long bit = 1L << j;
                            if ((bits & bit) != 0)
                            {
                                achievementsGained.Add(i * 64 + j);
                            }
                        }
                    }
                }
            }
            return achievementsGained;
        }

        public static List<int> GetAchievementsUnlocked(List<int> achievementsGained)
        {
            List<int> achievementsUnlocked = new List<int>();
            if (achievementsGained != null && achievementsGained.Count > 0)
            {
                foreach (int achievementId in achievementsGained)
                {
                    for (int i = 0; i < (int)gui_achievement_types.NUM_GUI_ACHIEVEMENTS; i++)
                    {
                        Achievement achievement = AchievementDefinitions[i];
                        if (achievement == null || achievement.IsVisible || achievement.MadeVisibleById != achievementId)
                            continue;
                        if (!achievementsUnlocked.Contains(i) && !achievementsGained.Contains(i))
                            achievementsUnlocked.Add(i);
                    }
                }
            }
            return achievementsUnlocked;
        }

        public static void ClearAchievementsFromMemory()
        {
            Array.Clear(_achievements, 0, _achievements.Length);
        }

        public static void ClearAchievementsGained()
        {
            if (_userData == null)
                return;

            bool didSomething = false;
            for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
            {
                if (_userData.LongDictionary.ContainsKey(GHConstants.GainedAchievementLongPrefix + i))
                {
                    _userData.LongDictionary.Remove(GHConstants.GainedAchievementLongPrefix + i);
                    didSomething = true;
                }
            }
            if (didSomething)
            {
                WriteUserDataToDisk();
                UserDataNeedsSavingToDisk = false;
            }
        }

        public static bool IsNewAchievementTierGained()
        {
            if (_userData == null)
                return false;
            if (_userData.BoolDictionary.ContainsKey(GHConstants.GainedAchievementTierKey))
                return true;
            else return false;
        }

        public static void ClearAchievementTierGained()
        {
            if (_userData == null)
                return;

            bool didSomething = false;
            if (_userData.BoolDictionary.ContainsKey(GHConstants.GainedAchievementTierKey))
            {
                _userData.BoolDictionary.Remove(GHConstants.GainedAchievementTierKey);
                didSomething = true;
            }
            if (didSomething)
            {
                WriteUserDataToDisk();
                UserDataNeedsSavingToDisk = false;
            }
        }

        public static void AddPendingAchievement(int achievementId)
        {
            AchievementQueue.Enqueue(achievementId);
        }

        public static void ProcessPendingAchievements()
        {
            if (AchievementQueue.IsEmpty)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                long[] resultBits = new long[GHConstants.NumGuiAchievementLongs];
                Array.Clear(resultBits, 0, resultBits.Length);
                bool didDoSomething = false;
                while (AchievementQueue.TryDequeue(out int achievementId))
                {
                    didDoSomething = true;
                    int achievementLongIdx = achievementId / 64;
                    int achievementBitIdx = achievementId % 64;
                    long achievementBit = 1L << achievementBitIdx;
                    resultBits[achievementLongIdx] |= achievementBit;
                }
                if (!didDoSomething)
                    return;

                /* Check bundles and mark their achievements gained */
                foreach (var bundle in AchievementBundles)
                {
                    if (IsAchievementGained(bundle.AchievementId))
                        continue;
                    bool areAllComponentAchievementsGained = true;
                    foreach(int componentAchievementId in bundle.BundleAchievements)
                    {
                        if (!IsAchievementGainedWithNewBits(componentAchievementId, resultBits))
                        {
                            areAllComponentAchievementsGained = false;
                            break;
                        }
                    }
                    if (areAllComponentAchievementsGained)
                    {
                        int achievementLongIdx = bundle.AchievementId / 64;
                        int achievementBitIdx = bundle.AchievementId % 64;
                        long achievementBit = 1L << achievementBitIdx;
                        resultBits[achievementLongIdx] |= achievementBit;
                    }
                }

                /* Record old tier */
                AchievementTier oldTier = GetAchievementTier();

                for (int i = 0; i < GHConstants.NumGuiAchievementLongs; i++)
                {
                    if (resultBits[i] == 0)
                        continue;

                    /* Write achievements to memory */
                    _achievements[i] |= resultBits[i];

                    /* Write achievements to user data, which will be marked to be written to disk later */
                    try
                    {
                        if (AddUserData(GHConstants.AchievementLongPrefix + i, resultBits[i], false, out long changedBits, true))
                            AddUserData(GHConstants.GainedAchievementLongPrefix + i, changedBits, false, out long changedGainedBits, true);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }

                /* Check new tier */
                AchievementTier newTier = GetAchievementTier();
                if (oldTier != newTier)
                    AddUserData(GHConstants.GainedAchievementTierKey, true);
            });
        }

        public static bool IsTierAchieved(AchievementTier tier)
        {
            if (tier == null)
                return false;
            if (tier.UnlockAchievements.Count == 0)
                return true;

            foreach(List<int> unlockOrList in tier.UnlockAchievements)
            {
                bool areAllAchived = true;
                foreach(int unlockAchievement in unlockOrList)
                {
                    if (!IsAchievementGained(unlockAchievement))
                    {
                        areAllAchived = false;
                        break;
                    }
                }
                if (areAllAchived)
                    return true;
            }
            return false;
        }

        public static AchievementTier GetAchievementTier()
        {
            int numTiers = AchievementTiers.Length;
            for (int i = numTiers - 1; i >= 1; i--)
            {
                if (IsTierAchieved(AchievementTiers[i]))
                    return AchievementTiers[i];
            }

            return AchievementTiers[0];
        }


        //public static void AddAchievement(int achievementId)
        //{
        //    MainThread.BeginInvokeOnMainThread(() =>
        //    {
        //        int achievementLongIdx = achievementId / 64;
        //        int achievementBitIdx = achievementId % 64;
        //        long achievementBit = 1L << achievementBitIdx;
        //        string key = GHConstants.AchievementLongPrefix + achievementLongIdx;
        //        string gainedkey = GHConstants.GainedAchievementLongPrefix + achievementLongIdx;

        //        /* Write achievements to memory */
        //        _achievements[achievementLongIdx] |= achievementBit;

        //        /* Write achievements to user data, which will be marked to be written to disk later */
        //        try
        //        {
        //            if (AddUserData(key, achievementBit, false, true))
        //                AddUserData(gainedkey, achievementBit, false, true);
        //        }
        //        catch (Exception ex)
        //        {
        //            Debug.WriteLine(ex.Message);
        //        }
        //    });
        //}

        public static ulong FoundManuals { get; set; }

        public static void PopulateManuals(Dictionary<int, StoredManual> manuals)
        {
            PopulateHints(manuals, GHConstants.ManualFilePrefix);
        }

        public static void PopulateHints(Dictionary<int, StoredManual> manuals, string hintPrefix)
        {
            if (manuals == null)
                return;
            manuals.Clear();
            if (string.IsNullOrEmpty(hintPrefix))
                return;

            string datadir = Path.Combine(GHApp.GHPath, GHConstants.UserDataDirectory);
            if (Directory.Exists(datadir))
            {
                string[] files = Directory.GetFiles(datadir);
                foreach (string file in files)
                {
                    bool fileexists = File.Exists(file);
                    FileInfo fileinfo = new FileInfo(file);
                    if (fileinfo.Name.Length > hintPrefix.Length &&
                        fileinfo.Name.Substring(0, hintPrefix.Length) == hintPrefix &&
                        fileexists)
                    {
                        StoredManual sm = null;
                        try
                        {
                            using (FileStream fs = File.OpenRead(file))
                            {
                                using (StreamReader sr = new StreamReader(fs))
                                {
                                    string json = sr.ReadToEnd();
                                    sm = JsonConvert.DeserializeObject<StoredManual>(json);
                                }
                            }
                        }
                        catch
                        {

                        }
                        if (sm != null)
                            manuals.Add(sm.Id, sm);
                    }
                }
            }
        }

        public static void CalculateFoundManuals()
        {
            Dictionary<int, StoredManual> manuals = new Dictionary<int, StoredManual>();
            PopulateManuals(manuals);
            ulong manualBits = 0UL;
            List<StoredManual> manuallist = manuals.Values.ToList();
            if (manuallist.Count > 0)
            {
                foreach (StoredManual sm in manuallist)
                {
                    ulong bit = 1UL << sm.Id;
                    manualBits |= bit;
                }
            }
            FoundManuals = manualBits;
        }
    }

    public class DiscoveredMusic
    {
        public int ghsound;

        public DiscoveredMusic(int ghsound)
        {
            this.ghsound = ghsound;
        }
    }
}
