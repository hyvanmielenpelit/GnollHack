#if !ANDROID && !IOS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Maui.Storage;

using PreferencesDictionary =
    System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>;

namespace GnollHackM
{
    /* IPreferences kept in memory and stored in one JSON file, in the format of MAUI's unpackaged Windows
       implementation: values are strings formatted with the invariant culture (DateTime as ToBinary(),
       DateTimeOffset as round-trip "O"), keyed by shared name, so either implementation reads the other's file.
       With writeThrough, Set, Remove and Clear return after the file is written; otherwise changes are flushed
       400 ms after the last one, and on process exit. A write goes to a temporary file that then replaces the
       old one, writers are serialized, and a failed write is retried after 5 s. An unparsable file is kept as
       <file>.corrupt, and LoadFailure says why. A file that could not be read is left in place and copied to
       <file>.unread before the first write replaces it. */
    public sealed class GHFilePreferences : IPreferences
    {
        private const int FlushDelayMilliseconds = 400;
        private const int RetryDelayMilliseconds = 5000;
        private const int ReadRetries = 10;
        private const int ReadRetryDelayMilliseconds = 50;

        /* MAUI's Preferences.SupportedTypes, which is internal */
        private static readonly Type[] _supportedTypes =
        {
            typeof(string),
            typeof(int),
            typeof(bool),
            typeof(long),
            typeof(double),
            typeof(float),
            typeof(DateTime),
            typeof(DateTimeOffset)
        };

        private readonly object _lock = new object();
        private readonly object _flushLock = new object();
        private readonly PreferencesDictionary _preferences = new PreferencesDictionary(StringComparer.Ordinal);
        private readonly string _filePath;
        private readonly bool _writeThrough;
        private readonly Action<int> _waitBeforeReadRetry;
        private readonly System.Threading.Timer _flushTimer;
        private bool _dirty = false;
        /* Set by Load, cleared by Flush under _flushLock */
        private bool _unreadFilePending = false;

        /* The LoadFailure of the most recently created instance that had one */
        public static string LastLoadFailure { get; private set; } = null;

        /* Why the file could not be read, as "<exception type> (<file length> bytes)", or null. No path or
           exception message, which could hold the user's name. */
        public string LoadFailure { get; private set; } = null;

        public GHFilePreferences(string filePath, bool writeThrough)
            : this(filePath, writeThrough, null)
        {
        }

        /* waitBeforeReadRetry runs before each read retry with the 1-based retry number; null sleeps
           ReadRetryDelayMilliseconds */
        internal GHFilePreferences(string filePath, bool writeThrough, Action<int> waitBeforeReadRetry)
        {
            _filePath = filePath;
            _writeThrough = writeThrough;
            _waitBeforeReadRetry = waitBeforeReadRetry;
            _flushTimer = new System.Threading.Timer(OnFlushTimer, null, Timeout.Infinite, Timeout.Infinite);
            Load();
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        public bool ContainsKey(string key, string sharedName = null)
        {
            lock (_lock)
            {
                Dictionary<string, string> inner;
                if (_preferences.TryGetValue(CleanSharedName(sharedName), out inner))
                    return inner.ContainsKey(key);
                return false;
            }
        }

        public void Remove(string key, string sharedName = null)
        {
            bool changed = false;
            lock (_lock)
            {
                Dictionary<string, string> inner;
                if (_preferences.TryGetValue(CleanSharedName(sharedName), out inner) && inner.Remove(key))
                {
                    MarkDirty();
                    changed = true;
                }
            }
            if (changed && _writeThrough)
                Flush();
        }

        public void Clear(string sharedName = null)
        {
            bool changed = false;
            lock (_lock)
            {
                Dictionary<string, string> inner;
                if (_preferences.TryGetValue(CleanSharedName(sharedName), out inner) && inner.Count > 0)
                {
                    inner.Clear();
                    MarkDirty();
                    changed = true;
                }
            }
            if (changed && _writeThrough)
                Flush();
        }

        public void Set<T>(string key, T value, string sharedName = null)
        {
            CheckIsSupportedType<T>();

            string formatted;
            if (value == null)
                formatted = null;
            else if (value is DateTime dt)
                formatted = string.Format(CultureInfo.InvariantCulture, "{0}", dt.ToBinary());
            else if (value is DateTimeOffset dto)
                formatted = dto.ToString("O", CultureInfo.InvariantCulture);
            else
                formatted = string.Format(CultureInfo.InvariantCulture, "{0}", value);

            bool changed = false;
            lock (_lock)
            {
                string name = CleanSharedName(sharedName);
                Dictionary<string, string> inner;
                if (!_preferences.TryGetValue(name, out inner))
                {
                    inner = new Dictionary<string, string>(StringComparer.Ordinal);
                    _preferences[name] = inner;
                }

                if (formatted == null)
                {
                    if (inner.Remove(key))
                    {
                        MarkDirty();
                        changed = true;
                    }
                }
                else
                {
                    string existing;
                    if (!inner.TryGetValue(key, out existing)
                        || !string.Equals(existing, formatted, StringComparison.Ordinal))
                    {
                        inner[key] = formatted;
                        MarkDirty();
                        changed = true;
                    }
                }
            }
            /* Outside _lock: Flush takes _flushLock before _lock */
            if (changed && _writeThrough)
                Flush();
        }

        public T Get<T>(string key, T defaultValue, string sharedName = null)
        {
            lock (_lock)
            {
                Dictionary<string, string> inner;
                string value;
                if (!_preferences.TryGetValue(CleanSharedName(sharedName), out inner)
                    || !inner.TryGetValue(key, out value) || value == null)
                    return defaultValue;

                if (defaultValue is DateTime)
                {
                    long binary;
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out binary))
                        return (T)(object)DateTime.FromBinary(binary);
                    DateTime parsedDateTime;
                    if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDateTime))
                        return (T)(object)parsedDateTime;
                }
                else if (defaultValue is DateTimeOffset)
                {
                    DateTimeOffset parsedDateTimeOffset;
                    if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None,
                        out parsedDateTimeOffset))
                        return (T)(object)parsedDateTimeOffset;
                }

                try
                {
                    return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
                }
                catch (FormatException)
                {
                    return defaultValue;
                }
                catch (InvalidCastException)
                {
                    return defaultValue;
                }
                catch (OverflowException)
                {
                    return defaultValue;
                }
            }
        }

        /* Writes pending changes now; safe from any thread */
        public void Flush()
        {
            lock (_flushLock)
            {
                byte[] bytes;
                lock (_lock)
                {
                    if (!_dirty)
                        return;
                    bytes = JsonSerializer.SerializeToUtf8Bytes(_preferences,
                        GHFilePreferencesJsonContext.Default.PreferencesDictionary);
                    _dirty = false;
                }

                try
                {
                    if (_unreadFilePending)
                    {
                        /* Keep the file that could not be read before replacing it */
                        if (File.Exists(_filePath))
                            File.Copy(_filePath, _filePath + ".unread", true);
                        _unreadFilePending = false;
                    }
                    WriteAtomically(bytes);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("GHFilePreferences: writing " + _filePath + " failed: " + ex.Message);
                    lock (_lock)
                    {
                        _dirty = true;
                        _flushTimer.Change(RetryDelayMilliseconds, Timeout.Infinite);
                    }
                }
            }
        }

        /* Called with _lock held */
        private void MarkDirty()
        {
            _dirty = true;
            if (!_writeThrough)
                _flushTimer.Change(FlushDelayMilliseconds, Timeout.Infinite);
        }

        private void OnFlushTimer(object state)
        {
            try
            {
                Flush();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHFilePreferences: flush failed: " + ex.Message);
            }
        }

        private void OnProcessExit(object sender, EventArgs e)
        {
            try
            {
                Flush();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHFilePreferences: flush on exit failed: " + ex.Message);
            }
        }

        private void WriteAtomically(byte[] bytes)
        {
            string directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string tempPath = _filePath + ".tmp";
            using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            File.Move(tempPath, _filePath, true);
        }

        private void Load()
        {
            if (!File.Exists(_filePath))
                return;

            byte[] bytes;
            try
            {
                bytes = ReadWithRetry();
            }
            catch (Exception ex)
            {
                /* Possibly a valid file that another process holds: leave it in place */
                RecordLoadFailure(ex);
                _unreadFilePending = true;
                Debug.WriteLine("GHFilePreferences: " + _filePath + " could not be read (" + ex.Message
                    + "); it will be copied to " + _filePath + ".unread before it is replaced");
                return;
            }
            if (bytes == null)
                return;

            try
            {
                PreferencesDictionary loaded = JsonSerializer.Deserialize(bytes,
                    GHFilePreferencesJsonContext.Default.PreferencesDictionary);
                if (loaded == null)
                    throw new JsonException("The preferences file holds no object.");

                foreach (KeyValuePair<string, Dictionary<string, string>> pair in loaded)
                {
                    if (pair.Key == null || pair.Value == null)
                        continue;
                    Dictionary<string, string> inner = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, string> entry in pair.Value)
                    {
                        if (entry.Key != null && entry.Value != null)
                            inner[entry.Key] = entry.Value;
                    }
                    _preferences[pair.Key] = inner;
                }
            }
            catch (Exception ex)
            {
                _preferences.Clear();
                PreserveCorruptFile(ex);
            }
        }

        /* A reader such as a virus scanner may hold the file for a moment. Returns null if the file is gone. */
        private byte[] ReadWithRetry()
        {
            int attempt = 0;
            while (true)
            {
                try
                {
                    return File.ReadAllBytes(_filePath);
                }
                catch (FileNotFoundException)
                {
                    return null;
                }
                catch (DirectoryNotFoundException)
                {
                    return null;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException) || attempt >= ReadRetries)
                        throw;
                }
                attempt++;
                if (_waitBeforeReadRetry != null)
                    _waitBeforeReadRetry(attempt);
                else
                    Thread.Sleep(ReadRetryDelayMilliseconds);
            }
        }

        private void RecordLoadFailure(Exception reason)
        {
            long length = -1;
            try
            {
                length = new FileInfo(_filePath).Length;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHFilePreferences: reading the length of the unreadable file failed: " + ex.Message);
            }
            LoadFailure = reason.GetType().Name + " (" + length.ToString(CultureInfo.InvariantCulture) + " bytes)";
            LastLoadFailure = LoadFailure;
        }

        private void PreserveCorruptFile(Exception reason)
        {
            RecordLoadFailure(reason);

            string corruptPath = _filePath + ".corrupt";
            Debug.WriteLine("GHFilePreferences: " + _filePath + " is unreadable (" + reason.Message
                + "); keeping it as " + corruptPath);
            try
            {
                File.Move(_filePath, corruptPath, true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GHFilePreferences: renaming the unreadable file failed: " + ex.Message);
                try
                {
                    File.Copy(_filePath, corruptPath, true);
                }
                catch (Exception ex2)
                {
                    Debug.WriteLine("GHFilePreferences: copying the unreadable file failed: " + ex2.Message);
                }
            }
        }

        private static void CheckIsSupportedType<T>()
        {
            Type type = typeof(T);
            if (Array.IndexOf(_supportedTypes, type) < 0)
                throw new NotSupportedException($"Preferences using '{type}' type is not supported");
        }

        private static string CleanSharedName(string sharedName)
        {
            return string.IsNullOrEmpty(sharedName) ? string.Empty : sharedName;
        }
    }

    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(PreferencesDictionary), TypeInfoPropertyName = "PreferencesDictionary")]
    internal partial class GHFilePreferencesJsonContext : JsonSerializerContext
    {
    }
}
#endif
