using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GnollHackX.Performance;

namespace GnollHackX
{
    /* The custom key binding templates in their folder, one <id>.gnh file each, where the id is 32 lower-case
       hexadecimal characters. The name is inside the file, so renaming never renames a file. Methods throw on I/O
       failure, and ArgumentException on an invalid id before any path is built from it. */
    public sealed class GHKeyBindingUserTemplateStore
    {
        public const int MaxTemplates = 100;
        public const string FileExtension = ".gnh";
        public const int IdLength = 32;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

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

        /* Writes a new template with a new id, saved now; name is trimmed */
        public GHKeyBindingUserTemplate Create(string name, GHKeyBindingSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string trimmed = (name ?? "").Trim();
            DateTime saved = Now();
            string text = GHKeyBindingUserTemplateFile.Format(trimmed, saved, snapshot, Environment.NewLine);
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
            return new GHKeyBindingUserTemplate(id, trimmed, saved, snapshot);
        }

        /* Replaces a template's snapshot; keeps NAME and sets SAVED to now */
        public void Save(string id, GHKeyBindingSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            string path = PathOf(id);
            GHKeyBindingUserTemplate existing = ReadExisting(id, path);
            GHAtomicFile.WriteAllText(path, GHKeyBindingUserTemplateFile.Format(existing.Name, Now(), snapshot,
                Environment.NewLine), null);
        }

        /* Gives a template another name; keeps the snapshot and SAVED */
        public void Rename(string id, string newName)
        {
            string path = PathOf(id);
            GHKeyBindingUserTemplate existing = ReadExisting(id, path);
            GHAtomicFile.WriteAllText(path, GHKeyBindingUserTemplateFile.Format(newName, existing.SavedUtc,
                existing.Snapshot, Environment.NewLine), null);
        }

        public void Delete(string id)
        {
            string path = PathOf(id);
            if (File.Exists(path))
                File.Delete(path);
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

        /* A readable template that Save and Rename can rewrite; throws FileNotFoundException when there is no file and
           InvalidDataException when it cannot be parsed */
        private GHKeyBindingUserTemplate ReadExisting(string id, string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("The template file does not exist.", path);
            string text = File.ReadAllText(path, Utf8NoBom);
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
