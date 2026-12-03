using System;

namespace GnollHackX
{
    /* Which of the game's forced collections run while an Android replay plays */
    public enum GHReplayCollectionMode
    {
        Engine = 0, /* those the engine requests, at a level change; not the ones at an overlay's close */
        All = 1,    /* both, as in live play */
        None = 2    /* neither */
    }

    /* The GNOLLHACK_REPLAY_COLLECTIONS environment variable and the name of each mode, which is also
       its code.replayCollections fingerprint value. Pure functions of strings: no GHApp, GHConstants,
       MAUI or Xamarin types. Must compile under C# 7.3 (the legacy netstandard2.0 project). */
    public static class GHReplayCollectionModes
    {
        public const string EnvironmentVariable = "GNOLLHACK_REPLAY_COLLECTIONS";

        public const string EngineName = "engine";
        public const string AllName = "all";
        public const string NoneName = "none";

        /* The mode a variable value names, ignoring case and surrounding white space; Engine for null
           and for any other text */
        public static GHReplayCollectionMode Parse(string value)
        {
            string text = value != null ? value.Trim() : "";
            if (string.Equals(text, AllName, StringComparison.OrdinalIgnoreCase))
                return GHReplayCollectionMode.All;
            if (string.Equals(text, NoneName, StringComparison.OrdinalIgnoreCase))
                return GHReplayCollectionMode.None;
            return GHReplayCollectionMode.Engine;
        }

        public static string NameOf(GHReplayCollectionMode mode)
        {
            switch (mode)
            {
                case GHReplayCollectionMode.All:
                    return AllName;
                case GHReplayCollectionMode.None:
                    return NoneName;
                default:
                    return EngineName;
            }
        }
    }
}
