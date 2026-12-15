using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GnollHackX.Performance;

namespace GnollHackX
{
    /* Why a shared file was not imported */
    public enum GHKeyBindingImportFailure
    {
        None = 0,
        TooLarge,
        NotATemplate,
        LimitReached,
    }

    /* One shared file's import: the new template, or null and the reason, and how many bindings were left out */
    public sealed class GHKeyBindingImportResult
    {
        /* Null on failure */
        public GHKeyBindingUserTemplate Template { get; }

        public GHKeyBindingImportFailure Failure { get; }

        public int SkippedBindings { get; }

        public GHKeyBindingImportResult(GHKeyBindingUserTemplate template, GHKeyBindingImportFailure failure,
            int skippedBindings)
        {
            Template = template;
            Failure = failure;
            SkippedBindings = skippedBindings;
        }
    }

    /* The custom key binding templates in their folder, one <id>.gnh file each, where the id is 32 lower-case
       hexadecimal characters. The name is inside the file, so renaming never renames a file. Rename and the shared
       copy keep the lines this version does not understand. Methods throw on I/O failure, and ArgumentException on
       an invalid id before any path is built from it. */
    public sealed class GHKeyBindingUserTemplateStore
    {
        public const int MaxTemplates = 100;
        public const string FileExtension = ".gnh";
        public const int IdLength = 32;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly string _directory;
        private readonly GHKeyBindingCatalog _catalog;

        public GHKeyBindingUserTemplateStore(string directory, GHKeyBindingCatalog catalog)
        {
            if (string.IsNullOrEmpty(directory))
                throw new ArgumentException("The template folder is not set.", nameof(directory));
            _directory = directory;
            _catalog = catalog;
        }

        /* 32 characters 0-9 and a-f */
        public static bool IsValidId(string id)
        {
            if (id == null || id.Length != IdLength)
                return false;
            foreach (char c in id)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                    return false;
            }
            return true;
        }

        /* Sorted by name, ignoring case and then ordinal; unreadable files after them, by id. A missing folder lists
           empty; files whose name is not <valid id>.gnh, and GHAtomicFile.IsTransientName files, are skipped. A file
           that cannot be read or parsed is listed as unreadable. diagnostics collects parser messages. */
        public List<GHKeyBindingUserTemplate> List(List<string> diagnostics)
        {
            GHAtomicFile.DeleteStaleTemps(_directory, DateTime.UtcNow, TimeSpan.FromHours(1));
            List<GHKeyBindingUserTemplate> result = new List<GHKeyBindingUserTemplate>();
            if (!Directory.Exists(_directory))
                return result;
            foreach (string path in Directory.GetFiles(_directory))
            {
                string fileName = Path.GetFileName(path);
                if (GHAtomicFile.IsTransientName(fileName))
                    continue;
                string id = IdOf(fileName);
                if (id == null)
                    continue;
                result.Add(Read(id, path, diagnostics));
            }
            result.Sort(CompareTemplates);
            return result;
        }

        /* Null when there is no file; an unreadable template when it cannot be read or parsed */
        public GHKeyBindingUserTemplate Find(string id, List<string> diagnostics)
        {
            string path = PathOf(id);
            if (!File.Exists(path))
                return null;
            return Read(id, path, diagnostics);
        }

        /* Writes a new template with a new id, saved now, named NormalizeName(name); ArgumentException when that is
           empty */
        public GHKeyBindingUserTemplate Create(string name, GHKeyBindingSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string normalized = NormalizedName(name);
            DateTime saved = Now();
            string text = GHKeyBindingUserTemplateFile.Format(normalized, saved, snapshot, Environment.NewLine);
            Directory.CreateDirectory(_directory);
            string id;
            string path;
            do
            {
                id = Guid.NewGuid().ToString("N");
                path = Path.Combine(_directory, id + FileExtension);
            }
            while (File.Exists(path));
            GHAtomicFile.WriteAllText(path, text, null);
            return new GHKeyBindingUserTemplate(id, normalized, saved, snapshot);
        }

        /* Replaces a template's snapshot, rewriting the whole file; keeps NAME and sets SAVED to now */
        public void Save(string id, GHKeyBindingSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string path = PathOf(id);
            string text;
            GHKeyBindingUserTemplate existing = ReadExisting(id, path, out text);
            GHAtomicFile.WriteAllText(path, GHKeyBindingUserTemplateFile.Format(existing.Name, Now(), snapshot,
                Environment.NewLine), null);
        }

        /* Names a readable template NormalizeName(newName) by changing its NAME line only: SAVED and every other line,
           including those this version does not understand, stay as they were read. ArgumentException when the name
           is empty. */
        public void Rename(string id, string newName)
        {
            string path = PathOf(id);
            string normalized = NormalizedName(newName);
            string text;
            ReadExisting(id, path, out text);
            GHAtomicFile.WriteAllText(path, GHKeyBindingUserTemplateFile.ReplaceName(text, normalized), null);
        }

        private static string NormalizedName(string name)
        {
            string normalized = GHKeyBindingUserTemplateFile.NormalizeName(name);
            if (normalized.Length == 0)
                throw new ArgumentException("The template name is empty.", nameof(name));
            return normalized;
        }

        public void Delete(string id)
        {
            string path = PathOf(id);
            if (File.Exists(path))
                File.Delete(path);
        }

        /* Writes the stored template's text, with "\n" line ends and its NAME line set to the name it is read with,
           to directory/ExportFileName(name) with GHAtomicFile.WriteAllText, replacing a file of that name, and returns
           its path. Lines this version does not understand are kept. The directory must exist. Throws for an invalid
           id, a missing or unreadable template, or an I/O failure. */
        public string WriteExportCopy(string id, string directory)
        {
            string path = PathOf(id);
            if (string.IsNullOrEmpty(directory))
                throw new ArgumentException("The folder is not set.", nameof(directory));
            string text;
            GHKeyBindingUserTemplate existing = ReadExisting(id, path, out text);
            string target = Path.Combine(directory, GHKeyBindingUserTemplateFile.ExportFileName(existing.Name));
            GHAtomicFile.WriteAllText(target, GHKeyBindingUserTemplateFile.ReplaceName(text.Replace("\r\n", "\n"),
                existing.Name), null);
            return target;
        }

        /* Imports one shared file's bytes as a new custom template and appends it to existing: TooLarge for null or
           above MaxImportBytes; NotATemplate when the bytes (after a leading EF BB BF, which is skipped) contain NUL,
           are not UTF-8, have no VERSION line equal to CurrentVersion, or TryParse fails; LimitReached when
           existing.Count is MaxTemplates or more; else Create(ImportName(...), snapshot), saved now. The reason and
           the parsers' messages are added to diagnostics. Throws only on an I/O failure. */
        public GHKeyBindingImportResult ImportBytes(byte[] bytes, List<GHKeyBindingUserTemplate> existing,
            IEnumerable<string> builtInNames, List<string> diagnostics)
        {
            if (existing == null)
                throw new ArgumentNullException(nameof(existing));
            if (bytes == null || bytes.Length > GHKeyBindingUserTemplateFile.MaxImportBytes)
                return ImportFailure(GHKeyBindingImportFailure.TooLarge,
                    bytes == null ? "the file has no content" : "the file is too large", diagnostics);

            int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            int i;
            for (i = start; i < bytes.Length; i++)
            {
                if (bytes[i] == 0)
                    return ImportFailure(GHKeyBindingImportFailure.NotATemplate, "the file is not text", diagnostics);
            }
            string text;
            try
            {
                text = StrictUtf8.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                return ImportFailure(GHKeyBindingImportFailure.NotATemplate, "the file is not UTF-8 text", diagnostics);
            }
            if (!HasCurrentVersionLine(text))
                return ImportFailure(GHKeyBindingImportFailure.NotATemplate, "the file has no VERSION="
                    + GHKeyBindingUserTemplateFile.CurrentVersion.ToString(CultureInfo.InvariantCulture) + " line",
                    diagnostics);

            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            int skipped;
            if (!GHKeyBindingUserTemplateFile.TryParse(text, _catalog, out name, out saved, out snapshot, diagnostics,
                out skipped))
                return new GHKeyBindingImportResult(null, GHKeyBindingImportFailure.NotATemplate, 0);
            if (existing.Count >= MaxTemplates)
                return ImportFailure(GHKeyBindingImportFailure.LimitReached, "there are already "
                    + MaxTemplates.ToString(CultureInfo.InvariantCulture) + " templates", diagnostics);

            GHKeyBindingUserTemplate created = Create(GHKeyBindingUserTemplateFile.ImportName(name, existing,
                builtInNames), snapshot);
            existing.Add(created);
            return new GHKeyBindingImportResult(created, GHKeyBindingImportFailure.None, skipped);
        }

        private static GHKeyBindingImportResult ImportFailure(GHKeyBindingImportFailure failure, string message,
            List<string> diagnostics)
        {
            if (diagnostics != null)
                diagnostics.Add(message);
            return new GHKeyBindingImportResult(null, failure, 0);
        }

        /* Whether a line, read as TryParse reads it, is VERSION=CurrentVersion */
        private static bool HasCurrentVersionLine(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r').Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;
                if (!line.StartsWith(GHKeyBindingUserTemplateFile.VersionPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                int version;
                string value = line.Substring(GHKeyBindingUserTemplateFile.VersionPrefix.Length).Trim();
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out version)
                    && version == GHKeyBindingUserTemplateFile.CurrentVersion)
                    return true;
            }
            return false;
        }

        /* The current UTC time to the second, as SAVED keeps it */
        private static DateTime Now()
        {
            DateTime now = DateTime.UtcNow;
            return new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, DateTimeKind.Utc);
        }

        private string PathOf(string id)
        {
            if (!IsValidId(id))
                throw new ArgumentException("Not a template id: " + (id ?? "null"), nameof(id));
            return Path.Combine(_directory, id + FileExtension);
        }

        /* The id of a file name <valid id>.gnh; null for any other name */
        private static string IdOf(string fileName)
        {
            if (fileName == null || !fileName.EndsWith(FileExtension, StringComparison.Ordinal))
                return null;
            string id = fileName.Substring(0, fileName.Length - FileExtension.Length);
            return IsValidId(id) ? id : null;
        }

        /* The template of a file; unreadable when reading or parsing fails. SAVED falls back to the file's last write
           time. */
        private GHKeyBindingUserTemplate Read(string id, string path, List<string> diagnostics)
        {
            string fileName = Path.GetFileName(path);
            List<string> messages = new List<string>();
            GHKeyBindingUserTemplate result;
            try
            {
                string text = File.ReadAllText(path, Utf8NoBom);
                string name;
                DateTime? saved;
                GHKeyBindingSnapshot snapshot;
                if (GHKeyBindingUserTemplateFile.TryParse(text, _catalog, out name, out saved, out snapshot, messages))
                    result = new GHKeyBindingUserTemplate(id, name, saved ?? LastWriteTimeUtc(path), snapshot);
                else
                    result = new GHKeyBindingUserTemplate(id, null, LastWriteTimeUtc(path), null);
            }
            catch (Exception ex)
            {
                messages.Add(ex.Message);
                result = new GHKeyBindingUserTemplate(id, null, LastWriteTimeUtc(path), null);
            }
            if (diagnostics != null)
            {
                foreach (string m in messages)
                    diagnostics.Add(fileName + ": " + m);
            }
            return result;
        }

        /* A readable template that Save, Rename and WriteExportCopy can rewrite, and the text it was read from; throws
           FileNotFoundException when there is no file and InvalidDataException when it cannot be parsed */
        private GHKeyBindingUserTemplate ReadExisting(string id, string path, out string text)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("The template file does not exist.", path);
            text = File.ReadAllText(path, Utf8NoBom);
            string name;
            DateTime? saved;
            GHKeyBindingSnapshot snapshot;
            List<string> messages = new List<string>();
            if (!GHKeyBindingUserTemplateFile.TryParse(text, _catalog, out name, out saved, out snapshot, messages))
                throw new InvalidDataException("The template could not be read"
                    + (messages.Count > 0 ? ": " + messages[0] : "."));
            return new GHKeyBindingUserTemplate(id, name, saved ?? LastWriteTimeUtc(path), snapshot);
        }

        private static DateTime LastWriteTimeUtc(string path)
        {
            try
            {
                return File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        private static int CompareTemplates(GHKeyBindingUserTemplate a, GHKeyBindingUserTemplate b)
        {
            bool ar = a.Name != null;
            bool br = b.Name != null;
            if (ar != br)
                return ar ? -1 : 1;
            int c;
            if (ar)
            {
                c = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                if (c != 0)
                    return c;
                c = string.CompareOrdinal(a.Name, b.Name);
                if (c != 0)
                    return c;
            }
            return string.CompareOrdinal(a.Id, b.Id);
        }
    }
}
