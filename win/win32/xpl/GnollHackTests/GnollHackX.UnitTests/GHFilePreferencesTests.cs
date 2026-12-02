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
       format is read, an empty or NUL-filled file is kept aside and reported, a write-through Set is on disk
       when it returns, and concurrent write-through writers neither throw nor lose values. Each test works in
       its own directory under the system temp directory. */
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
