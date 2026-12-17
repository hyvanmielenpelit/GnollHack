using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using GnollHackM;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Covers GHFilePreferences: values survive a new instance in both write modes, MAUI's unpackaged Windows
       format is read, an empty or NUL-filled file is kept aside and reported, a write-through Set, Remove and
       Clear are on disk when they return, an unchanged Set does not rewrite, a missing file is no failure, a
       briefly locked file still loads, a file that stays locked is copied aside before it is replaced, an
       undeletable unparsable file is copied aside, and concurrent write-through writers neither throw nor lose
       values. Sharing-mode tests run on Windows only. Each test works in its own directory under the system
       temp directory. */
    public class GHFilePreferencesTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _path;

        public GHFilePreferencesTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "GnollHackFilePreferencesTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "preferences.dat");
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch
            {
                /* Left for the system's temp cleanup */
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Values_SurviveANewInstance(bool writeThrough)
        {
            DateTime when = new DateTime(2026, 12, 2, 15, 19, 0, DateTimeKind.Utc);
            GHFilePreferences first = new GHFilePreferences(_path, writeThrough);
            first.Set("Name", "Sutekh");
            first.Set("Count", 42);
            first.Set("Flag", true);
            first.Set("Big", 1234567890123L);
            first.Set("Ratio", 0.25);
            first.Set("When", when);
            first.Set("Shared", "yes", "other");
            if (!writeThrough)
                first.Flush();

            GHFilePreferences second = new GHFilePreferences(_path, writeThrough);

            Assert.Equal("Sutekh", second.Get("Name", ""));
            Assert.Equal(42, second.Get("Count", 0));
            Assert.True(second.Get("Flag", false));
            Assert.Equal(1234567890123L, second.Get("Big", 0L));
            Assert.Equal(0.25, second.Get("Ratio", 0.0));
            Assert.Equal(when, second.Get("When", DateTime.MinValue));
            Assert.Equal("yes", second.Get("Shared", "", "other"));
            Assert.False(second.ContainsKey("Shared"));
            Assert.Null(second.LoadFailure);
        }

        [Fact]
        public void Load_ReadsMauisFormat()
        {
            File.WriteAllText(_path, "{\"\":{\"VersionId\":\"abc\",\"NumberOfGames\":\"5\",\"ResetAtStart\":\"False\"}}");

            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            Assert.Equal("abc", preferences.Get("VersionId", ""));
            Assert.Equal(5L, preferences.Get("NumberOfGames", 0L));
            Assert.False(preferences.Get("ResetAtStart", true));
            Assert.Null(preferences.LoadFailure);
        }

        [Fact]
        public void Load_EmptyFile_IsKeptAsideAndReported()
        {
            File.WriteAllBytes(_path, new byte[0]);

            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            Assert.True(preferences.Get("ResetAtStart", true));
            Assert.True(File.Exists(_path + ".corrupt"));
            Assert.False(File.Exists(_path));
            Assert.Equal("JsonException (0 bytes)", preferences.LoadFailure);
        }

        [Fact]
        public void Load_NulFilledFile_IsKeptAsideAndReported()
        {
            File.WriteAllBytes(_path, new byte[64]);

            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            Assert.True(preferences.Get("ResetAtStart", true));
            Assert.Equal(64, new FileInfo(_path + ".corrupt").Length);
            Assert.Equal("JsonException (64 bytes)", preferences.LoadFailure);
        }

        [Fact]
        public void WriteThrough_SetIsOnDiskWhenItReturns()
        {
            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            preferences.Set("ResetAtStart", false);

            Dictionary<string, Dictionary<string, string>> onDisk =
                JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(_path));
            Assert.Equal("False", onDisk[""]["ResetAtStart"]);
            Assert.False(File.Exists(_path + ".tmp"));
        }

        [Fact]
        public void WriteThrough_RemoveAndClear_Persist()
        {
            GHFilePreferences preferences = new GHFilePreferences(_path, true);
            preferences.Set("A", 1);
            preferences.Set("B", 2);
            preferences.Set("C", 3, "other");

            preferences.Remove("A");
            preferences.Clear("other");

            GHFilePreferences reread = new GHFilePreferences(_path, true);
            Assert.False(reread.ContainsKey("A"));
            Assert.Equal(2, reread.Get("B", 0));
            Assert.False(reread.ContainsKey("C", "other"));
        }

        [Fact]
        public void Set_Unchanged_DoesNotRewrite()
        {
            DateTime old = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            GHFilePreferences preferences = new GHFilePreferences(_path, true);
            preferences.Set("A", 1);
            File.SetLastWriteTimeUtc(_path, old);

            preferences.Set("A", 1);

            Assert.Equal(old, File.GetLastWriteTimeUtc(_path));
        }

        [Fact]
        public void Load_MissingFileIsNotAFailure()
        {
            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            Assert.Null(preferences.LoadFailure);
            Assert.Equal(7, preferences.Get("A", 7));
            Assert.False(File.Exists(_path + ".corrupt"));
            Assert.False(File.Exists(_path + ".unread"));
        }

        [Fact]
        public void Load_TransientLock_Loads()
        {
            if (!OperatingSystem.IsWindows())
                return;
            new GHFilePreferences(_path, true).Set("A", 1);

            GHFilePreferences preferences;
            FileStream hold = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            int waits = 0;
            try
            {
                preferences = new GHFilePreferences(_path, true, retry =>
                {
                    waits++;
                    hold.Dispose();
                });
            }
            finally
            {
                hold.Dispose();
            }

            Assert.Equal(1, preferences.Get("A", 0));
            Assert.Null(preferences.LoadFailure);
            Assert.Equal(1, waits);
        }

        [Fact]
        public void Load_PersistentLock_KeepsFileAndCopiesBeforeWrite()
        {
            if (!OperatingSystem.IsWindows())
                return;
            new GHFilePreferences(_path, true).Set("A", 1);

            GHFilePreferences preferences;
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                preferences = new GHFilePreferences(_path, true);
            }

            Assert.StartsWith("IOException (", preferences.LoadFailure);
            Assert.True(File.Exists(_path));
            Assert.False(File.Exists(_path + ".corrupt"));

            preferences.Set("B", 2);

            GHFilePreferences unread = new GHFilePreferences(_path + ".unread", true);
            Assert.Equal(1, unread.Get("A", 0));
            GHFilePreferences current = new GHFilePreferences(_path, true);
            Assert.Equal(2, current.Get("B", 0));
            Assert.False(current.ContainsKey("A"));
        }

        [Fact]
        public void Load_UnparsableUndeletable_IsCopiedAside()
        {
            if (!OperatingSystem.IsWindows())
                return;
            File.WriteAllBytes(_path, new byte[64]);

            GHFilePreferences preferences;
            using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                preferences = new GHFilePreferences(_path, true);
            }

            Assert.Equal("JsonException (64 bytes)", preferences.LoadFailure);
            Assert.Equal(64, new FileInfo(_path + ".corrupt").Length);
            Assert.True(File.Exists(_path));
        }

        [Fact]
        public async Task WriteThrough_ConcurrentWriters_LoseNothing()
        {
            const int threads = 4;
            const int perThread = 200;
            GHFilePreferences preferences = new GHFilePreferences(_path, true);

            Task[] tasks = new Task[threads];
            for (int t = 0; t < threads; t++)
            {
                int thread = t;
                tasks[t] = Task.Run(() =>
                {
                    for (int i = 0; i < perThread; i++)
                        preferences.Set("Key_" + thread + "_" + i, i);
                });
            }
            await Task.WhenAll(tasks);

            GHFilePreferences reread = new GHFilePreferences(_path, true);
            for (int t = 0; t < threads; t++)
            {
                for (int i = 0; i < perThread; i++)
                    Assert.Equal(i, reread.Get("Key_" + t + "_" + i, -1));
            }
            Assert.Null(reread.LoadFailure);
        }
    }
}
