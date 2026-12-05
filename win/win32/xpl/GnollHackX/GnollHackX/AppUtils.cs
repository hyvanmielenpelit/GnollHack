using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
#if GNH_MAUI
using GnollHackM;
#endif

namespace GnollHackX
{
    /* App-level helpers with no better home: directories and the files in them, archives and version strings. Game
       engine helpers are in GHUtils, and drawing and UI helpers in UIUtils. */
    public static class AppUtils
    {
        public static string VersionNumberToString(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver + "." + minorver + "." + patchver + (editver > 0 ? (" (Build " + editver + ")") : "");
            return verstr;
        }

        public static string VersionNumberToFileNameSuffix(ulong vernum)
        {
            if (vernum == 0UL)
                return "";

            ulong majorver = (vernum >> 24) & 0xFFUL;
            ulong minorver = (vernum >> 16) & 0xFFUL;
            ulong patchver = (vernum >> 8) & 0xFFUL;
            ulong editver = (vernum) & 0xFFUL;
            string verstr = majorver.ToString() + minorver.ToString() + patchver.ToString() + "-" + editver;
            return verstr;
        }

        public static string ParseSkiaSharpVersionString(string fullverid)
        {
            if (fullverid == null)
                return "Null";

            string res;

            int pluspos = fullverid.IndexOf("+");
            if (pluspos >= 0)
            {
                res = fullverid.Substring(0, pluspos);
#if !WINDOWS
                int previewpos = fullverid.IndexOf("preview", StringComparison.InvariantCultureIgnoreCase);
                if (previewpos >= 0)
                {
                    int lastdashpos = fullverid.LastIndexOf("-");
                    int lastdotpos = fullverid.LastIndexOf(".");
                    if (lastdotpos > lastdashpos && lastdashpos > 0 && lastdashpos < fullverid.Length - 1)
                    {
                        int previewLen = lastdotpos - lastdashpos;
                        if (previewLen > 1) //More than just the dash
                            res += fullverid.Substring(lastdashpos, previewLen);
                    }
                }
#endif
            }
            else
            {
                int dashpos = fullverid.IndexOf("-");
                if (dashpos >= 0)
                    res = fullverid.Substring(0, dashpos);
                else
                    res = fullverid;
            }
            return res;
        }

        public static bool IsValidHttpsURL(string uriString)
        {
            try
            {
                bool wellformed = Uri.IsWellFormedUriString(uriString, UriKind.Absolute);
                if (wellformed)
                {
                    Uri uri = new Uri(uriString);
                    if (uri.Scheme == Uri.UriSchemeHttps)
                        return true;
                    else
                        return false;
                }
                else
                    return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void CheckCreateDirectory(string targetpath)
        {
            if (!Directory.Exists(targetpath))
                Directory.CreateDirectory(targetpath);

            try
            {
                GHApp.GnollHackService?.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            //DirectoryInfo dinfo = new DirectoryInfo(targetpath);
            bool writesuccessful = false;
            string testfilepath = Path.Combine(targetpath, "test.txt");
            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);

                File.WriteAllText(testfilepath, "Hello World!");

                writesuccessful = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            try
            {
                if (File.Exists(testfilepath))
                    File.Delete(testfilepath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }

            if (!writesuccessful)
            {
                try
                {
                    if (Directory.Exists(targetpath))
                    {
                        foreach (string subfilename in Directory.GetFiles(targetpath))
                        {
                            string subfilepath = Path.Combine(targetpath, subfilename);
                            File.Delete(subfilepath);
                        }
                        Directory.Delete(targetpath);
                    }
                    if (!Directory.Exists(targetpath))
                        Directory.CreateDirectory(targetpath);

                    GHApp.GnollHackService?.Chmod(targetpath, (uint)ChmodPermissions.S_IALL);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                }
            }
        }

        public static string CreateGameZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "crash_report-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                foreach (var fPath in files)
                {
                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                }
                string[] ghsubdirlist = { GHConstants.SaveDirectory, GHConstants.DumplogDirectory, GHConstants.SnapshotDirectory, GHConstants.AiDirectory, GHConstants.UserDataDirectory,
                    GHConstants.ForumPostQueueDirectory, GHConstants.XlogPostQueueDirectory, GHConstants.BonesPostQueueDirectory, GHConstants.ReplayPostQueueDirectory,
                    GHConstants.AppLogDirectory, GHConstants.GeneralTaskQueueDirectory };
                //These may be too large: GHConstants.ReplayDirectory, GHConstants.ReplayDownloadFromCloudDirectory
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    if (Directory.Exists(subdirpath))
                    {
                        string[] subfiles = Directory.GetFiles(subdirpath);
                        if (subfiles != null)
                        {
                            foreach (var fPath in subfiles)
                            {
                                if (fPath != null)
                                    archive.CreateEntryFromFile(fPath, Path.Combine(ghsubdir, Path.GetFileName(fPath)));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static string CreateDumplogZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "dumplogs-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.GenericZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.DumplogDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateSavedGamesZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, "savedgames-" + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.SavedGameSharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            string[] files = Directory.GetFiles(ghdir);

            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.SaveDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                    }
                }

            }
            return zipFile;
        }

        public static string CreateReplayZipArchive()
        {
            string ghdir = GHApp.GnollHackService.GetGnollHackPath();
            string targetpath = Path.Combine(ghdir, GHConstants.ArchiveDirectory);

            CheckCreateDirectory(targetpath);

            string filepath = Path.Combine(targetpath, GHConstants.ReplayAllSharedZipFileNamePrefix + VersionNumberToFileNameSuffix(GHApp.GHVersionNumber) + GHConstants.ReplaySharedZipFileNameSuffix);
            if (File.Exists(filepath))
                File.Delete(filepath);

            string zipFile = filepath;
            using (ZipArchive archive = ZipFile.Open(zipFile, ZipArchiveMode.Create))
            {
                string[] ghsubdirlist = { GHConstants.ReplayDirectory };
                foreach (string ghsubdir in ghsubdirlist)
                {
                    string subdirpath = Path.Combine(ghdir, ghsubdir);
                    string[] subfiles = Directory.GetFiles(subdirpath);
                    foreach (var fPath in subfiles)
                    {
                        if (!string.IsNullOrWhiteSpace(fPath))
                        {
                            FileInfo fi = new FileInfo(fPath);
                            if (!string.IsNullOrWhiteSpace(fi.Name))
                            {
                                if (!fi.Name.StartsWith(GHConstants.ReplaySharedZipFileNamePrefix))
                                    archive.CreateEntryFromFile(fPath, Path.GetFileName(fPath));
                            }
                        }
                    }
                }
            }
            return zipFile;
        }

        public static void ClearAllFilesInMainDirectory()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                file.Delete();
            }
        }

        public static void ClearCoreFiles()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                bool found = false;
                foreach (string txtfile in GHApp.TxtFilesList)
                {
                    if (file.Name == txtfile)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    foreach (string binfile in GHApp.BinFilesList)
                    {
                        if (file.Name == binfile)
                        {
                            found = true;
                            break;
                        }
                    }
                }
                if (found)
                {
                    if (file.Name != "logfile" && file.Name != "xlogfile" && file.Name != "record" && file.Name != "defaults.gnh")
                        file.Delete();
                }
            }
        }

        public static void ClearTopScores()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name == "logfile" || file.Name == "xlogfile")
                    file.Delete();
            }
        }

        public static void ClearSavedGames()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SaveDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    file.Delete();
                }
            }
        }

        public static void ClearDumplogs()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.DumplogDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearSnapshots()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearAiFiles()
        {
            string filesdir = GHApp.GHPath;
            string fulldirepath = Path.Combine(filesdir, GHConstants.AiDirectory);
            if (Directory.Exists(fulldirepath))
            {
                DirectoryInfo disave = new DirectoryInfo(fulldirepath);
                foreach (FileInfo file in disave.GetFiles())
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        public static void ClearAiFilesFromSnapshot()
        {
            string filesdir = GHApp.GHPath;
            /* AI files that a sysconf pointing at the snapshot directory leaves there; the rest of that directory belongs to SnapshotPage */
            string snapshotdirpath = Path.Combine(filesdir, GHConstants.SnapshotDirectory);
            if (Directory.Exists(snapshotdirpath))
            {
                DirectoryInfo disnap = new DirectoryInfo(snapshotdirpath);
                foreach (FileInfo file in disnap.GetFiles())
                {
                    if (!file.Name.EndsWith(AiSnapshotHtmlSuffix, StringComparison.OrdinalIgnoreCase)
                        && !file.Name.EndsWith(AiSnapshotNativeTextSuffix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }

        private const string AiSnapshotHtmlSuffix = ".ai.html";
        private const string AiSnapshotNativeTextSuffix = ".ai.txt"; /* AIFILE in sysconf */

        public static void ClearBones()
        {
            string filesdir = GHApp.GHPath;
            DirectoryInfo di = new DirectoryInfo(filesdir);
            foreach (FileInfo file in di.GetFiles())
            {
                if (file.Name.Length > 4 && file.Name.Substring(0, 4) == "bon-")
                {
                    try
                    {
                        file.Delete();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine(ex);
                    }
                }
            }
        }
    }
}
