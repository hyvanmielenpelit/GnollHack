using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;
using Newtonsoft.Json;
#if GNH_MAUI
using GnollHackM;
#else
using Xamarin.Essentials;
using Xamarin.Forms;
using GnollHackX.Pages.Game;
#endif

namespace GnollHackX
{
    /* The network: connectivity state, server addresses, xlog credentials, posting to the server, and cloud
       storage */
    public static partial class GHApp
    {
        private static readonly object _networkAccessLock = new object();
#if GNH_MAUI
        private static Microsoft.Maui.Networking.NetworkAccess _networkAccessState = Microsoft.Maui.Networking.NetworkAccess.None;
        public static bool HasInternetAccess { get { lock (_networkAccessLock) { return _networkAccessState == Microsoft.Maui.Networking.NetworkAccess.Internet; } } }
#else
        private static NetworkAccess _networkAccessState = NetworkAccess.None;
        public static bool HasInternetAccess { get { lock (_networkAccessLock) { return _networkAccessState == NetworkAccess.Internet; } } }
#endif

        public static void InitializeConnectivity()
        {
            try
            {
                Connectivity.ConnectivityChanged += Connectivity_ConnectivityChanged;
                lock (_networkAccessLock)
                {
                    _networkAccessState = Connectivity.NetworkAccess;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        private static void Connectivity_ConnectivityChanged(object sender, ConnectivityChangedEventArgs e)
        {
            try
            {
                lock (_networkAccessLock)
                {
                    _networkAccessState = e.NetworkAccess;
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
        }

        public static string CustomGameStatusLink { get; set; }
        public static string CustomXlogAccountLink { get; set; }
        public static string CustomXlogPostLink { get; set; }
        public static string CustomCloudStorageConnectionString { get; set; }

        public static string GameStatusPostAddress
        {
            get
            {
                if (CustomGameStatusLink != null && CustomGameStatusLink != "" && !TournamentMode)
                {
                    return CustomGameStatusLink;
                }
                else
                {
                    return ForumPostRelayAddress ?? "";
                }
            }
        }
        public static string DiagnosticDataPostAddress
        {
            get
            {
                return ForumPostRelayAddress ?? "";
            }
        }

        /* The game API server's Discord relay; null when the xlog post address does not end with /xlogfile */
        public static string ForumPostRelayAddress
        {
            get { return GHCloudRules.TryDeriveEndpoint(XlogPostAddress, GHConstants.ForumPostRelayPath); }
        }

        private static bool HasUsableCustomCloudStorage
        {
            get { return !string.IsNullOrWhiteSpace(CustomCloudStorageConnectionString) && !TournamentMode; }
        }

        public static bool IsCloudStorageAvailable(GHCloudArea area)
        {
            if (HasUsableCustomCloudStorage)
                return true;
            if (GHCloudRules.TryDeriveEndpoint(XlogPostAddress, GHConstants.CloudReplayListPath) == null)
                return false;
            return area != GHCloudArea.SaveTransfer || HasXlogCredentials;
        }

        /* A custom connection string outside tournament mode, otherwise the game API server; may throw on a malformed custom string */
        public static IGHCloudContainer GetCloudContainer(GHCloudArea area)
        {
            if (HasUsableCustomCloudStorage)
            {
                string containerName = area == GHCloudArea.SaveTransfer ? GetAzureBlobStorageSaveTransferContainerName() : GetAzureBlobStorageReplayContainerName();
                return new ConnectionStringCloudContainer(area, CustomCloudStorageConnectionString, containerName, XlogUserName);
            }
            return new ServerGrantCloudContainer(area, area == GHCloudArea.SaveTransfer ? GHVersionCompatibility : GHReplayCompatibility);
        }

        public static bool CanUploadReplays
        {
            get { return GHCloudRules.CanUploadReplays(CustomCloudStorageConnectionString, TournamentMode, XlogUserName, XlogPassword); }
        }

        public static bool AutoUploadReplaysEffective
        {
            get { return AutoUploadReplays && CanUploadReplays; }
        }

        public static void ClearCloudGrantCache()
        {
            ServerGrantCloudContainer.ClearCache();
        }

        public static Task<T> WithCloudGrantRetryAsync<T>(IGHCloudContainer container, string path, GHCloudAccess access,
            BlobClient granted, Func<BlobClient, Task<T>> operation, CancellationToken token)
        {
            return GHCloudStorage.WithGrantRetryAsync(container, path, access, granted, operation, token);
        }

        public static Task WithCloudGrantRetryAsync(IGHCloudContainer container, string path, GHCloudAccess access,
            BlobClient granted, Func<BlobClient, Task> operation, CancellationToken token)
        {
            return GHCloudStorage.WithGrantRetryAsync(container, path, access, granted, operation, token);
        }

        public static string OverseerAddress
        {
            get
            {
                string address = GHConstants.GnollHackOverseerPage;
#if DEBUG
                if (OverseerUseLocalAddress && !string.IsNullOrEmpty(LocalOverseerAddress))
                {
                    string localAddr = GHApp.LocalOverseerAddress;
                    if (!string.IsNullOrWhiteSpace(localAddr))
                        return localAddr.TrimEnd('/');
                }
                if (XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogPostAddress
        {
            get
            {
                string address;
                if (!string.IsNullOrWhiteSpace(CustomXlogPostLink) && !TournamentMode)
                {
                    address = CustomXlogPostLink;
                }
                else
                {
                    address = CurrentUserSecrets?.DefaultXlogPostAddress;
                }
                if (address == null)
                    return "";
#if DEBUG
                if(XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogAccountAddress
        {
            get
            {
                string address;
                if (CustomXlogAccountLink != null && CustomXlogAccountLink != "" && !TournamentMode)
                {
                    address = CustomXlogAccountLink;
                }
                else
                {
                    address = CurrentUserSecrets?.DefaultXlogAccountLink;
                }
#if DEBUG
                if (XlogReleaseAccount)
                    return address;
                else
                    return address?.Replace("https://", "https://test-");
#else
                if (UseDebugPostChannel)
                    return address?.Replace("https://", "https://test-");
                else
                    return address;
#endif
            }
        }

        public static string XlogTopScoreAddress
        {
            get
            {
                string address = XlogPostAddress;
                string shortened_address;
                if (address.Length > 8)
                    shortened_address = address.Substring(0, address.Length - 8);
                else
                    shortened_address = "";

                string final_address = shortened_address + GHConstants.XlogTopScorePage;
                return final_address;
            }
        }

        public static string BonesPostAddress
        {
            get
            {
                string address = XlogPostAddress;
                string shortened_address;
                if (address.Length > 8)
                    shortened_address = address.Substring(0, address.Length - 8);
                else
                    shortened_address = "";

                string final_address = shortened_address + GHConstants.BonesPostPage;
                return final_address;
            }
        }

        private static int _forcePostBones = 0;
        public static bool ForcePostBones { get { return Interlocked.CompareExchange(ref _forcePostBones, 0, 0) != 0; } set { Interlocked.Exchange(ref _forcePostBones, value ? 1 : 0); } }

        private static string _bonesAllowedUsers = "";
        public static string BonesAllowedUsers
        {
            get { return Interlocked.CompareExchange(ref _bonesAllowedUsers, null, null); }
            set { Interlocked.Exchange(ref _bonesAllowedUsers, value); }
        }

        private static int _saveFileTracking = 0;
        public static bool SaveFileTracking
        {
            get { return TournamentMode || Interlocked.CompareExchange(ref _saveFileTracking, 0, 0) != 0; }
            set { Interlocked.Exchange(ref _saveFileTracking, value ? 1 : 0); }
        }

        public static bool IsSaveFileTrackingNeeded { get { return IsDesktop || IsMobileRunningOnDesktop; } }

        private static string _xlogUserName = "";
        private static string _xlogPassword = "";

        public static string XlogUserName { get { return Interlocked.CompareExchange(ref _xlogUserName, null, null); } set { Interlocked.Exchange(ref _xlogUserName, value); } }
        public static string XlogPassword { get { return Interlocked.CompareExchange(ref _xlogPassword, null, null); } set { Interlocked.Exchange(ref _xlogPassword, value); } }
        /* The tracking and xlog endpoints require both fields; the server rejects a
           blank or whitespace-only value with 400 before checking anything else. */
        public static bool HasXlogCredentials { get { return !string.IsNullOrWhiteSpace(XlogUserName) && !string.IsNullOrWhiteSpace(XlogPassword); } }
        public static string XlogAntiForgeryToken
        {
            get
            {
                return CurrentUserSecrets?.DefaultXlogAntiForgeryToken;
            }
        }

        private static int _xlogReleaseAccount = 0;
        public static bool XlogReleaseAccount { get { return Interlocked.CompareExchange(ref _xlogReleaseAccount, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogReleaseAccount, value ? 1 : 0); } }

        private static string _verifiedUserName;
        public static string VerifiedUserName { get { return Interlocked.CompareExchange(ref _verifiedUserName, null, null); } set { Interlocked.Exchange(ref _verifiedUserName, value); } }
        private static string _verifiedPassword;
        public static string VerifiedPassword { get { return Interlocked.CompareExchange(ref _verifiedPassword, null, null); } set { Interlocked.Exchange(ref _verifiedPassword, value); } }
        private static int _xlogUserNameVerified = 0;
        public static bool XlogUserNameVerified { get { return Interlocked.CompareExchange(ref _xlogUserNameVerified, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogUserNameVerified, value ? 1 : 0); } }

        private static int _xlogCredentialsIncorrect = 0;
        public static bool XlogCredentialsIncorrect { get { return Interlocked.CompareExchange(ref _xlogCredentialsIncorrect, 0, 0) != 0; } set { Interlocked.Exchange(ref _xlogCredentialsIncorrect, value ? 1 : 0); } }

        public static void SetXlogUserNameVerified(bool isverified, string username, string password)
        {
            //lock(_xlogCreditialLock)
            {
                XlogUserNameVerified = isverified;
                VerifiedUserName = username;
                VerifiedPassword = password;
            }
        }

        /// <summary>
        /// Moves any credentials left in plaintext Preferences by an older build into the
        /// platform secure store, then loads all of them into memory.
        /// </summary>
        /// <remarks>
        /// The plaintext preference is removed only after its secure write has succeeded,
        /// and the migration-done flag is set only when every attempted write succeeded, so
        /// a partial failure retries on the next launch instead of logging the player out.
        /// Called from <see cref="Initialize"/> before the SaveFileTracking default, which
        /// depends on the user name and password being loaded.
        /// </remarks>
        private static void MigrateAndLoadSecureCredentials()
        {
            /* Old plaintext Preferences key -> secure store key. The two LocalOverseer
               entries are only ever written by DEBUG builds, but a device that once ran one
               may still have them, so they are migrated unconditionally -- a release build
               cleans them up too. */
            string[,] migrations = new string[,]
            {
                { "XlogUserName", GHConstants.SecureXlogUserNameKey },
                { "XlogPassword", GHConstants.SecureXlogPasswordKey },
                { "CustomCloudStorageConnectionString", GHConstants.SecureCloudStorageConnectionStringKey },
                { "LocalOverseerUserName", GHConstants.SecureLocalOverseerUserNameKey },
                { "LocalOverseerPassword", GHConstants.SecureLocalOverseerPasswordKey },
            };

            if (!Preferences.Get(GHConstants.CredentialMigrationDoneKey, false))
            {
                int migrated = 0, failed = 0, cleared = 0;
                int i;
                for (i = 0; i < migrations.GetLength(0); i++)
                {
                    string oldKey = migrations[i, 0];
                    string secureKey = migrations[i, 1];
                    try
                    {
                        if (!Preferences.ContainsKey(oldKey))
                            continue;

                        string plainValue = Preferences.Get(oldKey, "");
                        if (string.IsNullOrEmpty(plainValue))
                        {
                            /* Nothing worth keeping; just get rid of the entry. */
                            Preferences.Remove(oldKey);
                            cleared++;
                        }
                        else if (!GHSecureStore.HasTimedOut && GHSecureStore.Set(secureKey, plainValue))
                        {
                            Preferences.Remove(oldKey);
                            migrated++;
                        }
                        else
                        {
                            /* Leave the plaintext in place so the player is not logged out;
                               the migration is retried on the next launch. */
                            failed++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        MaybeWriteGHLog("MigrateAndLoadSecureCredentials: migrating " + oldKey + " failed: " + ex.Message);
                    }
                }

                if (failed == 0)
                    Preferences.Set(GHConstants.CredentialMigrationDoneKey, true);

                if (migrated > 0 || cleared > 0 || failed > 0)
                    MaybeWriteGHLog("Credential migration to the secure store: " + migrated + " moved, " + cleared + " empty entries removed, " + failed + " failed.");
            }

            XlogUserName = ReadSecureCredentialAtStartup(GHConstants.SecureXlogUserNameKey) ?? "";
            XlogPassword = ReadSecureCredentialAtStartup(GHConstants.SecureXlogPasswordKey) ?? "";
            CustomCloudStorageConnectionString = ReadSecureCredentialAtStartup(GHConstants.SecureCloudStorageConnectionStringKey) ?? "";
#if DEBUG
            LocalOverseerUserName = ReadSecureCredentialAtStartup(GHConstants.SecureLocalOverseerUserNameKey);
            LocalOverseerPassword = ReadSecureCredentialAtStartup(GHConstants.SecureLocalOverseerPasswordKey);
#endif

            if (!GHSecureStore.IsAvailable)
                MaybeWriteGHLog("The platform secure store is unavailable; credentials will not be saved between sessions. Last error: " + (GHSecureStore.LastError ?? "unknown"));
        }

        /* Secure-store keys whose stored value could not be read at startup; their in-memory values are blank */
        private static readonly HashSet<string> _secureCredentialsNotLoaded = new HashSet<string>();

        public static bool IsSecureCredentialNotLoaded(string key)
        {
            lock (_secureCredentialsNotLoaded)
            {
                return _secureCredentialsNotLoaded.Contains(key);
            }
        }

        /* Each read blocks the main thread for up to SecureStoreTimeoutMs, so none is made after a timeout */
        private static string ReadSecureCredentialAtStartup(string key)
        {
            string value;
            if (GHSecureStore.HasTimedOut || !GHSecureStore.TryGet(key, out value))
            {
                lock (_secureCredentialsNotLoaded)
                {
                    _secureCredentialsNotLoaded.Add(key);
                }
                return null;
            }
            return value;
        }

        public static bool AreCredentialsVerified(string username, string password)
        {
            if (!XlogUserNameVerified)
                return false;
            string verifiedUserName = VerifiedUserName;
            string verifiedPassword = VerifiedPassword;
            return verifiedUserName != null && verifiedPassword != null && username == verifiedUserName && password == verifiedPassword;
        }

        public static void TryVerifyXlogUserName()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    try
                    {
                        await TryVerifyXlogUserNameAsync();
                    }
                    catch (Exception ex)
                    {
                        ReportCaughtException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public static async Task TryVerifyXlogUserNameAsync(bool force = false)
        {
            if (!force && !PostingXlogEntries && !PostingReplays && !PostingBonesFiles && !AutoUploadReplays)
            {
                //SetXlogUserNameVerified(false, null, null);
                return;
            }
            if (XlogUserNameVerified)
                return;

            string username = XlogUserName;
            string password = XlogPassword;
            if (!string.IsNullOrEmpty(username))
            {
                string verifiedUserName = VerifiedUserName;
                string verifiedPassword = VerifiedPassword;
                if (verifiedUserName != null && verifiedPassword != null && username == verifiedUserName && password == verifiedPassword)
                {
                    XlogUserNameVerified = true;
                }
                else
                {
                    if (!HasInternetAccess)
                        return;
                    SendResult res = await SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                    if (res.IsSuccess)
                        Debug.WriteLine("XLog user name successfully verified.");
                    else
                        Debug.WriteLine("XLog user name verification failed.");
                }
            }
        }

        public static async Task<SendResult> SendXLogEntry(string xlogentry_string, int status_type, int status_datatype, List<GHPostAttachment> xlogattachments, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = XlogPostAddress;
                Debug.WriteLine("XlogPostAddress: " + postaddress);
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                        string username = XlogUserName;
                        string password = XlogPassword;
                        StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                        cdhv1.Name = "UserName";
                        content1.Headers.ContentDisposition = cdhv1;
                        multicontent.Add(content1);
                        Debug.WriteLine("UserName: " + username);

                        StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                        cdhv3.Name = "Password";
                        content3.Headers.ContentDisposition = cdhv3;
                        multicontent.Add(content3);
                        Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                        StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                        cdhv4.Name = "AntiForgeryToken";
                        content4.Headers.ContentDisposition = cdhv4;
                        multicontent.Add(content4);
                        Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                        string adjusted_entry_string = "";
                        if (!string.IsNullOrWhiteSpace(xlogentry_string))
                        {
                            adjusted_entry_string = xlogentry_string
                                    + "\tplatform=" + DeviceInfo.Platform.ToString()?.ToLower()
                                    + "\tplatformversion=" + DeviceInfo.VersionString?.ToLower()
                                    + "\tport=" + GHConstants.PortName?.ToLower()
                                    + "\tportversion=" + AppUtils.GetPortVersionString()?.ToLower()
                                    + "\tportbuild=" + AppUtils.GetPortBuildString()?.ToLower()
                                    + "\tportseclvl=" + GetPortSecurityLevel()
                                    + "\tstore=" + GetStoreString()
                                    + Environment.NewLine;
                        }

                        StringContent content2 = new StringContent(adjusted_entry_string, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                        cdhv2.Name = "XLogEntry";
                        content2.Headers.ContentDisposition = cdhv2;
                        multicontent.Add(content2);
                        Debug.WriteLine("XLogEntry: " + adjusted_entry_string);

                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();

                        if (xlogattachments != null)
                        {
                            foreach (GHPostAttachment attachment in xlogattachments)
                            {
                                string fullFilePath = attachment.FullPath;
                                bool fileexists = File.Exists(fullFilePath);
                                if (fileexists)
                                {
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    FileStream stream = new FileStream(fullFilePath, FileMode.Open);
                                    StreamContent content5 = new StreamContent(stream);
                                    filestreams.Add(stream);
                                    contents.Add(content5);
                                    ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                                    cdhv5.Name = attachment.ContentType == "text/plain" ? "PlainTextDumpLog" : attachment.ContentType == "text/html" ? "HtmlDumpLog" : "GameData";
                                    cdhv5.FileName = filename;
                                    content5.Headers.ContentDisposition = cdhv5;
                                    multicontent.Add(content5);
                                    Debug.WriteLine("XLog entry, file added: " + cdhv5.Name + ", " + fullFilePath);
                                }
                            }
                        }
                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(string.IsNullOrEmpty(xlogentry_string) ? 15000 : xlogattachments == null || xlogattachments.Count == 0 ? 10000 : 120000);
                            string responseContent = "";
                            //string htmlrequest = await multicontent.ReadAsStringAsync();
                            //Debug.WriteLine(htmlrequest);

                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                {
                                    responseContent = await response.Content.ReadAsStringAsync();
                                    Debug.WriteLine("XLog entry response content:");
                                    Debug.WriteLine(responseContent);
                                    try
                                    {
                                        LogPostResponseInfo resInfo = JsonConvert.DeserializeObject<LogPostResponseInfo>(responseContent);
                                        res.PostResponseInfo = resInfo;
                                    }
                                    catch (Exception ex)
                                    {
                                        Debug.WriteLine(ex.Message);
                                    }
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine("Exception occurred while sending XLog entry: " + ex.Message);
                                res.IsSuccess = false;
                                res.IsException = true;
                                res.Message = ex.Message;
                            }

                            XlogCredentialsIncorrect = false;
                            if (res.IsSuccess)
                            {
                                SetXlogUserNameVerified(true, username, password);
                                MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication successful" : "XLog entry successfully sent") + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + ")");
                            }
                            else
                            {
                                Debug.WriteLine("Sending " + (string.IsNullOrEmpty(xlogentry_string) ? "server authentication" : "XLog entry") + " failed. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                    SetXlogUserNameVerified(false, null, null);
                                if (res.StatusCode == HttpStatusCode.Forbidden)
                                    XlogCredentialsIncorrect = true;
                            }

                            if (!res.IsSuccess && !is_from_queue && !string.IsNullOrWhiteSpace(xlogentry_string))
                            {
                                MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication failed." : "Sending XLog entry failed.") + " Writing the send request to disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveXLogEntryToDisk(status_type, status_datatype, xlogentry_string, xlogattachments);
                            }
                        }
                        content1.Dispose();
                        content2.Dispose();
                        content3.Dispose();
                        content4.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                        multicontent.Dispose();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.IsSuccess = false;
                res.IsException = true;
                res.Message = e.Message;
            }
            if (xlogattachments != null)
            {
                if (res.IsSuccess)
                {
                    foreach (var attachment in xlogattachments)
                    {
                        if (attachment.IsTemporary)
                        {
                            try
                            {
                                File.Delete(attachment.FullPath);
                            }
                            catch (Exception e)
                            {
                                Debug.WriteLine(e.Message);
                            }
                        }
                    }
                }
                xlogattachments.Clear();
            }
            return res;
        }

        public const string SilentMessageValue = "";
        public static async Task<SendResult> SendSaveFileTrackingSaveRequest(Page displayPage, long timeStamp, string fileName, long fileLength, string sha256hash, string specialConflictMessage = null, string specialConflictTitle = null)
        {
            SendResult res;
            bool tryAgain;
            do
            {
                tryAgain = false;
                res = new SendResult();
                try
                {
                    string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/create");
                    Debug.WriteLine("Save File Tracking address: " + postaddress);
                    if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                    {
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            string username = XlogUserName;
                            string password = XlogPassword;
                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            StringContent content2 = new StringContent(timeStamp.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "TimeStamp";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("TimeStamp: " + timeStamp);

                            StringContent content5 = new StringContent(fileLength.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "FileLength";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("FileLength: " + fileLength);

                            StringContent content6 = new StringContent(sha256hash, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "Sha256";
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Sha256: " + sha256hash);

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                string responseContent = "";

                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        responseContent = await response.Content.ReadAsStringAsync();
                                        Debug.WriteLine("Save file tracking on save, entry response content:");
                                        Debug.WriteLine(responseContent);
                                        res.Message = responseContent;
                                        res.IsSuccess = response.IsSuccessStatusCode;
                                        res.HasHttpStatusCode = true;
                                        res.StatusCode = response.StatusCode;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending save file tracking information to the server after saving the game: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                    res.IsSuccess = false;
                                    res.IsException = true;
                                    res.Message = ex.Message;
                                }

                                XlogCredentialsIncorrect = false;
                                if (res.IsSuccess)
                                {
                                    SetXlogUserNameVerified(true, username, password);
                                    MaybeWriteGHLog("Save file tracking on save successfully sent");
                                    bool writeAgain = false;
                                    do
                                    {
                                        try
                                        {
                                            File.WriteAllText(fileName + GHConstants.SaveFileTrackingSuffix, res.Message);
                                        }
                                        catch (Exception ex)
                                        {
                                            Debug.WriteLine(ex.Message);
                                            writeAgain = await AppUtils.DisplayMessageBox(displayPage, "Tracking File Write Exception", "Could not write the tracking file \'" + fileName + GHConstants.SaveFileTrackingSuffix + "\'. Please check that you have enough disk space available. Exception: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                            res.IsSuccess = false;
                                            res.IsException = true;
                                            res.Message = ex.Message;
                                        }
                                    } while (writeAgain);
                                }
                                else
                                {
                                    if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.NotFound)
                                        tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Server Unavailable", "Save file tracking server is not available for recording save file information.\n\nTry again?", "Yes", "No");
                                    else
                                    {
                                        if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                            SetXlogUserNameVerified(false, null, null);
                                        if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Forbidden)
                                            XlogCredentialsIncorrect = true;

                                        if (!XlogCredentialsIncorrect && XlogUserNameVerified)
                                        {
                                            if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Conflict)
                                            {
                                                if (specialConflictMessage != null)
                                                {
                                                    if (specialConflictMessage != SilentMessageValue) /* Not silent */
                                                        await AppUtils.DisplayMessageBox(displayPage, specialConflictTitle ?? "Save File Recorded Before", specialConflictMessage, "OK");
                                                }
                                                else
                                                {
                                                    await AppUtils.DisplayMessageBox(displayPage, "Save File Recorded Before", "Information of this save file has already been recorded on the server before and cannot be recorded more than once. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                }
                                            }
                                            else
                                                tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Error", "Sending save file tracking information to the server failed. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                        }
                                        else if (XlogCredentialsIncorrect)
                                            await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Credentials Error", "Sending save file tracking information to the server failed, likely due to incorrect credentials. Please check your user name and password. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                        else
                                            await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Error", "Sending save file tracking information to the server failed. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                    }
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content6.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                    await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending save file tracking information to the server after saving the game: " + ex.Message, "OK");
                    res.IsSuccess = false;
                    res.IsException = true;
                    res.Message = ex.Message;
                }
            } while (tryAgain);
            return res;
        }

        public static async Task<SendResult> SendSaveFileTrackingLoadRequest(Page displayPage, long timeStamp, string fileName, long fileLength, string sha256hash, string specialConflictMessage = null, string specialConflictTitle = null)
        {
            SendResult res;
            bool tryAgain;
            do
            {
                tryAgain = false;
                res = new SendResult();
                try
                {
                    string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/use");
                    Debug.WriteLine("Save File Tracking address: " + postaddress);
                    if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                    {
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            string encryptedId = "";
                            encryptedId = File.ReadAllText(fileName + GHConstants.SaveFileTrackingSuffix);
                            StringContent content0 = new StringContent(encryptedId, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv0 = new ContentDispositionHeaderValue("form-data");
                            cdhv0.Name = "EncryptedId";
                            content0.Headers.ContentDisposition = cdhv0;
                            multicontent.Add(content0);
                            Debug.WriteLine("EncryptedId: " + encryptedId);

                            string username = XlogUserName;
                            string password = XlogPassword;
                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            StringContent content2 = new StringContent(timeStamp.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "TimeStamp";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("TimeStamp: " + timeStamp);

                            StringContent content5 = new StringContent(fileLength.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "FileLength";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("FileLength: " + fileLength);

                            StringContent content6 = new StringContent(sha256hash, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "Sha256";
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Sha256: " + sha256hash);

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                string responseContent = "";

                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        responseContent = await response.Content.ReadAsStringAsync();
                                        Debug.WriteLine("Save file tracking on save, entry response content:");
                                        Debug.WriteLine(responseContent);
                                        res.Message = responseContent;
                                        res.IsSuccess = response.IsSuccessStatusCode;
                                        res.HasHttpStatusCode = true;
                                        res.StatusCode = response.StatusCode;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending a save file tracking request upon loading a saved game: " + ex.Message + "\n\nTry again?", "Yes", "No");
                                    res.IsSuccess = false;
                                    res.IsException = true;
                                    res.Message = ex.Message;
                                }

                                XlogCredentialsIncorrect = false;
                                if (res.IsSuccess)
                                {
                                    SetXlogUserNameVerified(true, username, password);
                                    MaybeWriteGHLog("Save file tracking on load successful");
                                }
                                else
                                {
                                    if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.NotFound)
                                        tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Server Unavailable", "Save file tracking server is not available for verifying the save file.\n\nTry again?", "Yes", "No");
                                    else if (res.HasHttpStatusCode && GHSaveFileTrackingResults.IsRejection(res.StatusCode))
                                    {
                                        bool isSilent = specialConflictMessage == SilentMessageValue;
                                        SendResult check = new SendResult();
                                        if (GHSaveFileTrackingResults.NeedsCredentialCheck(res.StatusCode))
                                        {
                                            MaybeWriteGHLog("Save file tracking on load answered " + (int)res.StatusCode + " (" + res.Message + "); checking the credentials");
                                            /* Sets the credential flags from its own result */
                                            check = await SendXLogEntry("", 1, 0, new List<GHPostAttachment>(), true);
                                        }

                                        SaveFileTrackingRejection outcome = GHSaveFileTrackingResults.Decide(res.StatusCode, check.IsSuccess, check.HasHttpStatusCode, check.StatusCode, isSilent);
                                        MaybeWriteGHLog("Save file tracking on load: " + outcome + ": " + res.Message);
                                        switch (outcome)
                                        {
                                            case SaveFileTrackingRejection.SaveFileNotAccepted:
                                                await AppUtils.DisplayMessageBox(displayPage, "Save File Not Accepted",
                                                    "The server did not accept this save file. Your user name and password are correct, but the save file does not match what the server recorded when the game was saved. This happens when the save file was changed or replaced after saving, or when the game was saved while you were signed in with another GnollHack account."
                                                    + "\n\nTo keep this save file tracked, answer No to the next question. You will return to the main menu. If you saved the game with another account, switch to that account in Settings, then load the game again."
                                                    + "\n\nStatus Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                break;
                                            case SaveFileTrackingRejection.SaveFileNotAcceptedSilently:
                                                break;
                                            case SaveFileTrackingRejection.CredentialsRefused:
                                                await AppUtils.DisplayMessageBox(displayPage, "Credentials Error", "Sending a save file tracking verification request to the server upon loading a saved game failed, likely due to incorrect credentials provided to the server. Please check your user name and password. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                break;
                                            case SaveFileTrackingRejection.CheckFailed:
                                            default:
                                                tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                                break;
                                        }
                                    }
                                    else
                                    {
                                        if (!XlogCredentialsIncorrect && XlogUserNameVerified)
                                        {
                                            if (res.HasHttpStatusCode && res.StatusCode == HttpStatusCode.Conflict)
                                            {
                                                if (specialConflictMessage != null)
                                                {
                                                    if (specialConflictMessage != "") /* Not silent */
                                                        await AppUtils.DisplayMessageBox(displayPage, "Save File Loaded Before", specialConflictMessage, "OK");
                                                }
                                                else
                                                {
                                                    await AppUtils.DisplayMessageBox(displayPage, "Save File Loaded Before", "This save file has already been loaded before and cannot be loaded more than once. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                                }
                                            }
                                            else
                                                tryAgain = await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message + "\n\nTry again?", "Yes", "No");
                                        }
                                        else
                                            await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Error", "Save file tracking verification failed upon loading a saved game. Status Code: " + (int)res.StatusCode + ", Error: " + res.Message, "OK");
                                    }
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content6.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex.Message);
                    await AppUtils.DisplayMessageBox(displayPage, "Save File Tracking Exception", "Exception occurred while sending a save file tracking verification request upon loading a saved game: " + ex.Message, "OK");
                    res.IsSuccess = false;
                    res.IsException = true;
                    res.Message = ex.Message;
                }
            } while (tryAgain);
            return res;
        }

        /* Sends api/savefiletracking/use with no message box and no retry; leaves the credential flags as they are */
        public static async Task<SendResult> SendSaveFileTrackingUseSilentlyAsync(long timeStamp, string fileName, long fileLength, string sha256hash)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = XlogPostAddress?.Replace("/xlogfile", "/api/savefiletracking/use");
                if (postaddress == null || postaddress.Length <= 8 || postaddress.Substring(0, 8) != "https://" || !Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    res.Message = "Save file tracking address is not available.";
                    return res;
                }

                string encryptedId = File.ReadAllText(fileName + GHConstants.SaveFileTrackingSuffix);
                using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                using (MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary"))
                {
                    AddSaveFileTrackingFormField(multicontent, "EncryptedId", encryptedId);
                    AddSaveFileTrackingFormField(multicontent, "UserName", XlogUserName);
                    AddSaveFileTrackingFormField(multicontent, "Password", XlogPassword);
                    AddSaveFileTrackingFormField(multicontent, "AntiForgeryToken", XlogAntiForgeryToken);
                    AddSaveFileTrackingFormField(multicontent, "TimeStamp", timeStamp.ToString());
                    AddSaveFileTrackingFormField(multicontent, "FileLength", fileLength.ToString());
                    AddSaveFileTrackingFormField(multicontent, "Sha256", sha256hash);

                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent))
                    {
                        res.Message = await response.Content.ReadAsStringAsync();
                        res.IsSuccess = response.IsSuccessStatusCode;
                        res.HasHttpStatusCode = true;
                        res.StatusCode = response.StatusCode;
                    }
                }
            }
            catch (Exception ex)
            {
                res.IsSuccess = false;
                res.IsException = true;
                res.Message = ex.Message;
            }
            return res;
        }

        private static void AddSaveFileTrackingFormField(MultipartFormDataContent multicontent, string name, string value)
        {
            StringContent content = new StringContent(value ?? "", Encoding.UTF8, "text/plain");
            ContentDispositionHeaderValue cdhv = new ContentDispositionHeaderValue("form-data");
            cdhv.Name = name;
            content.Headers.ContentDisposition = cdhv;
            multicontent.Add(content);
        }

        public static int GetPortSecurityLevel()
        {
            if (IsiOS || IsAndroid)
            {
                return 10;
            }
            else
            {
                return 0;
            }
        }

        public static string GetStoreString()
        {
            if (IsAndroid)
                return "google";
            else if (IsiOS)
                return "apple";
            else if (IsWindows)
            {
                if (IsPackaged)
                {
                    if (IsNoStore)
                        return "packaged";
                    else
                        return "microsoft";
                }
                else
                {
                    if (IsSteam)
                    {
                        if (IsPlaytest)
                            return "steam-playtest";
                        else
                            return "steam";
                    }
                    else if (IsNoStore)
                        return "unpackaged";
                    else
                        return "none";
                }
            }
            else if (IsLinux)
            {
                if (IsPlaytest)
                    return "steam-playtest";
                else if (IsSteam)
                    return "steam";
                else if (IsAppImage)
                    return "packaged";
                else
                    return "unpackaged";
            }
            else if (IsMacOS)
            {
                if (IsPlaytest)
                    return "steam-playtest";
                else if (IsSteam)
                    return "steam";
                else if (IsMacAppBundle)
                    return "packaged";
                else
                    return "unpackaged";
            }
            return "unknown";
        }

        public static void SaveXLogEntryToDisk(int status_type, int status_datatype, string xlogentry_string, List<GHPostAttachment> xlogattachments)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.XlogPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                AppUtils.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.XlogPostFileNamePrefix + id + GHConstants.XlogPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(1, true, status_type, status_datatype, xlogentry_string, xlogattachments != null ? xlogattachments : new List<GHPostAttachment>(), false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                        MaybeWriteGHLog((string.IsNullOrEmpty(xlogentry_string) ? "Server authentication request" : "XLog entry send request") + " written to the queue on disk: " + targetfilepath);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the " + (string.IsNullOrEmpty(xlogentry_string) ? "server authentication request" : "XLog entry send request") + " to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static async Task<SendResult> SendForumPost(bool is_game_status, string message, int status_type, int status_datatype, List<GHPostAttachment> forumpostattachments, bool forcesend, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                string postaddress = is_game_status ? GHApp.GameStatusPostAddress : GHApp.DiagnosticDataPostAddress;
                string relayaddress = ForumPostRelayAddress;
                bool viaRelay = relayaddress != null && postaddress == relayaddress;
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        HttpContent content = null;
                        StringContent content1 = null;
                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();
                        bool hasAttachments = forumpostattachments != null && forumpostattachments.Count > 0;
                        if (hasAttachments || viaRelay)
                        {
                            string json;
                            if (hasAttachments)
                            {
                                DiscordWebHookPostWithAttachment post = new DiscordWebHookPostWithAttachment(message);
                                foreach (GHPostAttachment attachment in forumpostattachments)
                                {
                                    string fullFilePath = attachment.FullPath;
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    if (File.Exists(fullFilePath))
                                        post.AddAttachment(attachment.Description, filename);
                                }
                                json = JsonConvert.SerializeObject(post);
                            }
                            else
                            {
                                json = JsonConvert.SerializeObject(new DiscordWebHookPost(message));
                            }
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");
                            if (viaRelay)
                            {
                                /* The relay takes no credentials */
                                AddSaveFileTrackingFormField(multicontent, "Kind", is_game_status ? "game" : "diagnostic");
                                AddSaveFileTrackingFormField(multicontent, "AntiForgeryToken", XlogAntiForgeryToken);
                            }
                            content1 = new StringContent(json, Encoding.UTF8, "application/json");
                            ContentDispositionHeaderValue cdhv = new ContentDispositionHeaderValue("form-data");
                            cdhv.Name = "payload_json";
                            content1.Headers.ContentDisposition = cdhv;
                            multicontent.Add(content1);
                            int aidx = 0;
                            foreach (GHPostAttachment attachment in hasAttachments ? forumpostattachments : new List<GHPostAttachment>())
                            {
                                string fullFilePath = attachment.FullPath;
                                bool fileexists = File.Exists(fullFilePath);
                                if (fileexists)
                                {
                                    FileInfo fileinfo = new FileInfo(fullFilePath);
                                    string filename = fileinfo.Name;
                                    var stream = new FileStream(fullFilePath, FileMode.Open);
                                    StreamContent content2 = new StreamContent(stream);
                                    filestreams.Add(stream);
                                    contents.Add(content2);
                                    ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                                    cdhv2.Name = "files[" + aidx + "]";
                                    cdhv2.FileName = filename;
                                    content2.Headers.ContentDisposition = cdhv2;
                                    content2.Headers.ContentType = new MediaTypeHeaderValue(attachment.ContentType);
                                    multicontent.Add(content2);
                                    aidx++;
                                }
                            }
                            content = multicontent;
                        }
                        else
                        {
                            DiscordWebHookPost post = new DiscordWebHookPost(message);
                            string json = JsonConvert.SerializeObject(post);
                            content = new StringContent(json, Encoding.UTF8, "application/json");
                        }

                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(is_game_status || forumpostattachments == null || forumpostattachments.Count == 0 ? 10000 : 120000);
                            string responseContent = "";

                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, content, cts.Token))
                                {
                                    responseContent = await response.Content.ReadAsStringAsync();
                                    Debug.WriteLine(responseContent);
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine(ex.Message);
                                res.IsSuccess = false;
                                res.Message = ex.Message;
                            }

                            if (res.IsSuccess)
                            {
                                MaybeWriteGHLog("Forum post successfully sent" + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + ")");
                            }

                            if (!res.IsSuccess && !is_from_queue)
                            {
                                MaybeWriteGHLog("Forum post send request redirected to the queue on disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveForumPostToDisk(is_game_status, status_type, status_datatype, message, forumpostattachments, forcesend);
                            }
                        }
                        if (content1 != null)
                            content1.Dispose();
                        if (content != null)
                            content.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                    }
                }
                else if (is_from_queue)
                {
                    /* Without an address the post could never be sent, so the queue entry is dropped */
                    MaybeWriteGHLog("Forum post dropped from the post queue: no post address is available.");
                    res.IsSuccess = true;
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.Message = e.Message;
            }

            if (forumpostattachments != null)
            {
                if (res.IsSuccess)
                {
                    foreach (var attachment in forumpostattachments)
                    {
                        if (attachment.IsTemporary)
                        {
                            try
                            {
                                File.Delete(attachment.FullPath);
                            }
                            catch (Exception e)
                            {
                                Debug.WriteLine(e.Message);
                            }
                        }
                    }
                }
                forumpostattachments.Clear();
            }

            return res;
        }

        public static void SaveForumPostToDisk(bool is_game_status, int status_type, int status_datatype, string message, List<GHPostAttachment> forumpostattachments, bool forcesend)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.ForumPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                AppUtils.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.ForumPostFileNamePrefix + id + GHConstants.ForumPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(0, is_game_status, status_type, status_datatype, message, forumpostattachments != null ? forumpostattachments : new List<GHPostAttachment>(), forcesend);
                        string json = JsonConvert.SerializeObject(fp);
                        sw.Write(json);
                        MaybeWriteGHLog("Forum post send request written to the queue on disk: " + targetfilepath);
                    }
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the forum post send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }
        public static void SaveBonesDeletionToDisk(string bones_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.GeneralTaskQueueDirectory);
            if (!Directory.Exists(targetpath))
                AppUtils.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.BonesDeleteFileNamePrefix + id + GHConstants.BonesDeleteFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHBonesDeletion bd = new GHBonesDeletion(bones_filename);
                        string json = JsonConvert.SerializeObject(bd);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Bones file deletion request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the bones file deletion request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static async Task<SendResult> SendBonesFile(string bones_filename, int status_type, int status_datatype, bool is_from_queue)
        {
            SendResult res = new SendResult();
            bool didReceiveBonesFile = false;
            bool didWriteBonesFileSuccessfully = false;
            string receivedBonesServerFilePath = null;
            try
            {
                string username = XlogUserName;
                string password = XlogPassword;
                string postaddress = BonesPostAddress;
                Debug.WriteLine("BonesPostAddress: " + postaddress);
                if (postaddress != null && postaddress.Length > 8 && postaddress.Substring(0, 8) == "https://" && Uri.IsWellFormedUriString(postaddress, UriKind.Absolute))
                {
                    using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                    {
                        MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                        StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                        cdhv1.Name = "UserName";
                        content1.Headers.ContentDisposition = cdhv1;
                        multicontent.Add(content1);
                        Debug.WriteLine("UserName: " + username);

                        StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                        cdhv3.Name = "Password";
                        content3.Headers.ContentDisposition = cdhv3;
                        multicontent.Add(content3);
                        Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                        StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                        cdhv4.Name = "AntiForgeryToken";
                        content4.Headers.ContentDisposition = cdhv4;
                        multicontent.Add(content4);
                        Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                        string convertedUsers = (BonesUserListIsBlack ? "!" : "") + BonesAllowedUsers.Trim();
                        StringContent content7 = new StringContent(convertedUsers, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv7 = new ContentDispositionHeaderValue("form-data");
                        cdhv7.Name = "AllowedUsers";
                        content7.Headers.ContentDisposition = cdhv7;
                        multicontent.Add(content7);
                        Debug.WriteLine("AllowedUsers: " + convertedUsers);

                        StringContent content2 = new StringContent("SendBonesFile", Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                        cdhv2.Name = "Command";
                        content2.Headers.ContentDisposition = cdhv2;
                        multicontent.Add(content2);
                        Debug.WriteLine("Command: SendBonesFile");

                        StringContent content5 = new StringContent(status_type.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                        cdhv5.Name = "Data";
                        content5.Headers.ContentDisposition = cdhv5;
                        multicontent.Add(content5);
                        Debug.WriteLine("Data: " + status_type.ToString());

                        StringContent contentE1 = new StringContent(DeviceInfo.Platform.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve1 = new ContentDispositionHeaderValue("form-data");
                        cdhve1.Name = "Platform";
                        contentE1.Headers.ContentDisposition = cdhve1;
                        multicontent.Add(contentE1);
                        Debug.WriteLine("Platform: " + DeviceInfo.Platform.ToString());

                        StringContent contentE2 = new StringContent(DeviceInfo.VersionString, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve2 = new ContentDispositionHeaderValue("form-data");
                        cdhve2.Name = "PlatformVersion";
                        contentE2.Headers.ContentDisposition = cdhve2;
                        multicontent.Add(contentE2);
                        Debug.WriteLine("PlatformVersion: " + DeviceInfo.VersionString);

                        StringContent contentE3 = new StringContent(GHConstants.PortName, Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve3 = new ContentDispositionHeaderValue("form-data");
                        cdhve3.Name = "Port";
                        contentE3.Headers.ContentDisposition = cdhve3;
                        multicontent.Add(contentE3);
                        Debug.WriteLine("Port: " + GHConstants.PortName);

                        StringContent contentE4 = new StringContent(AppUtils.GetPortVersionString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve4 = new ContentDispositionHeaderValue("form-data");
                        cdhve4.Name = "PortVersion";
                        contentE4.Headers.ContentDisposition = cdhve4;
                        multicontent.Add(contentE4);
                        Debug.WriteLine("PortVersion: " + AppUtils.GetPortVersionString());

                        StringContent contentE5 = new StringContent(AppUtils.GetPortBuildString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve5 = new ContentDispositionHeaderValue("form-data");
                        cdhve5.Name = "PortBuild";
                        contentE5.Headers.ContentDisposition = cdhve5;
                        multicontent.Add(contentE5);
                        Debug.WriteLine("PortBuild: " + AppUtils.GetPortBuildString());

                        StringContent contentE6 = new StringContent(GHApp.GHVersionNumber.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve6 = new ContentDispositionHeaderValue("form-data");
                        cdhve6.Name = "VersionNumber";
                        contentE6.Headers.ContentDisposition = cdhve6;
                        multicontent.Add(contentE6);
                        Debug.WriteLine("VersionNumber: " + GHApp.GHVersionNumber.ToString());

                        StringContent contentE7 = new StringContent(GHApp.GHVersionCompatibility.ToString(), Encoding.UTF8, "text/plain");
                        ContentDispositionHeaderValue cdhve7 = new ContentDispositionHeaderValue("form-data");
                        cdhve7.Name = "VersionCompatibilityNumber";
                        contentE7.Headers.ContentDisposition = cdhve7;
                        multicontent.Add(contentE7);
                        Debug.WriteLine("VersionCompatibilityNumber: " + GHApp.GHVersionCompatibility.ToString());

                        List<FileStream> filestreams = new List<FileStream>();
                        List<StreamContent> contents = new List<StreamContent>();

                        string full_filepath = Path.Combine(GHPath, bones_filename);
                        bool fileexists = File.Exists(full_filepath);
                        if (fileexists)
                        {
                            FileInfo fileinfo = new FileInfo(full_filepath);
                            string filename = fileinfo.Name;
                            FileStream stream = new FileStream(full_filepath, FileMode.Open);
                            StreamContent content6 = new StreamContent(stream);
                            filestreams.Add(stream);
                            contents.Add(content6);
                            ContentDispositionHeaderValue cdhv6 = new ContentDispositionHeaderValue("form-data");
                            cdhv6.Name = "BonesFile";
                            cdhv6.FileName = filename;
                            content6.Headers.ContentDisposition = cdhv6;
                            multicontent.Add(content6);
                            Debug.WriteLine("Bones file added: " + cdhv6.Name + ", " + bones_filename);
                        }
                        using (var cts = new CancellationTokenSource())
                        {
                            cts.CancelAfter(string.IsNullOrEmpty(bones_filename) ? 10000 : 120000);
                            byte[] bytearray = null;
                            try
                            {
                                using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                {
                                    if (response.Content.Headers.ContentType.MediaType == "application/octet-stream")
                                        bytearray = await response.Content.ReadAsByteArrayAsync();
                                    res.IsSuccess = response.IsSuccessStatusCode;
                                    res.HasHttpStatusCode = true;
                                    res.StatusCode = response.StatusCode;
                                    if (res.IsSuccess)
                                    {
                                        MaybeWriteGHLog("Bones file successfully sent" + (is_from_queue ? " from the post queue" : "") + ". (" + (int)res.StatusCode + "): " + full_filepath);
                                        if (res.StatusCode == HttpStatusCode.OK)
                                        {
                                            // Delete sent file first on OK status code
                                            try
                                            {
                                                File.Delete(full_filepath);
                                                MaybeWriteGHLog("Deleted the sent bones file: " + full_filepath);
                                            }
                                            catch (Exception ex)
                                            {
                                                MaybeWriteGHLog("Deleting the sent bones file from client failed: " + ex.Message);
                                                SaveBonesDeletionToDisk(bones_filename);
                                            }
                                        }
                                        else
                                        {
                                            Debug.WriteLine("Not deleting the sent bones file because status code was " + (int)res.StatusCode + " (" + res.StatusCode.ToString() + ")");
                                        }

                                        //We may or may not have received another bones file in return
                                        if (bytearray != null && bytearray.Length > 0)
                                        {
                                            MaybeWriteGHLog("Bones file received from the server. Writing the bones file to disk.");
                                            didReceiveBonesFile = true;
                                            Debug.WriteLine("Response Headers: " + response.Headers.ToString());
                                            if (response.Headers.TryGetValues("X-GH-OriginalFileName", out IEnumerable<string> origFileNames))
                                            {
                                                if (origFileNames != null)
                                                {
                                                    List<string> list = origFileNames.ToList();
                                                    if (list.Count > 0)
                                                    {
                                                        string filename = list[0];
                                                        if (!string.IsNullOrWhiteSpace(filename))
                                                        {
                                                            string savepath = GHBonesFiles.GetSavePathInside(GHPath, filename);
                                                            if (savepath == null)
                                                                MaybeWriteGHLog("Received bones file name is not a valid bones file name: " + GHBonesFiles.FormatForLog(filename) + ". Ignoring the received bones file.");
                                                            else if (!File.Exists(savepath))
                                                            {
                                                                Debug.WriteLine("Starting writing bones byte array into file: " + savepath);
                                                                try
                                                                {
                                                                    await GHBonesFiles.WriteNewFileAsync(savepath, bytearray);
                                                                    didWriteBonesFileSuccessfully = true;

                                                                    if (response.Headers.TryGetValues("X-GH-BonesFilePath", out IEnumerable<string> bonesfilepathienum))
                                                                    {
                                                                        var bonesfilepathlist = bonesfilepathienum.ToList();
                                                                        if (bonesfilepathlist.Count > 0)
                                                                            receivedBonesServerFilePath = bonesfilepathlist[0];
                                                                    }
                                                                }
                                                                catch (Exception ex)
                                                                {
                                                                    MaybeWriteGHLog("Writing the received bones file " + savepath + " to disk failed: " + ex.Message);
                                                                }
                                                            }
                                                            else
                                                                MaybeWriteGHLog("Bones file already exists: " + savepath + ". Ignoring the received bones file.");
                                                        }
                                                        else
                                                            MaybeWriteGHLog("Bones file name is null or empty.");
                                                    }
                                                    else
                                                        MaybeWriteGHLog("Bones original file name list is empty in the server response.");
                                                }
                                                else
                                                    MaybeWriteGHLog("Bones original file name list is null in the server response.");
                                            }
                                            else
                                                MaybeWriteGHLog("Bones original file name header could not be found in the server response.");
                                        }
                                        else
                                        {
                                            MaybeWriteGHLog("No bones file received from the server: Bones byte array was null or empty.");
                                            string str = "";
                                            try
                                            {
                                                str = await response.Content.ReadAsStringAsync();
                                            }
                                            catch (Exception ex)
                                            {
                                                MaybeWriteGHLog("Reading bones response content failed: " + ex.Message);
                                            }
                                            MaybeWriteGHLog("Bones response content: " + str);
                                        }
                                    }
                                    else
                                    {
                                        MaybeWriteGHLog("Sending the bones file " + full_filepath + " failed. No bones file received in exchange. (" + (int)res.StatusCode + ", Message: " + res.Message + ")");
                                        string str = "";
                                        try
                                        {
                                            str = await response.Content.ReadAsStringAsync();
                                        }
                                        catch (Exception ex)
                                        {
                                            MaybeWriteGHLog("Reading bones response content failed: " + ex.Message);
                                        }
                                        Debug.WriteLine("Bones response content: " + str);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine("Exception occurred while sending bones file: " + ex.Message);
                                res.IsSuccess = false;
                                res.Message = ex.Message;
                            }

                            XlogCredentialsIncorrect = false;
                            if (res.IsSuccess)
                            {
                                SetXlogUserNameVerified(true, username, password);
                                MaybeWriteGHLog("Bones file exchange successfully completed. (" + (int)res.StatusCode + ")");
                            }
                            else
                            {
                                Debug.WriteLine("Sending bones file failed. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                if (XlogUserNameVerified && res.HasHttpStatusCode && (res.StatusCode == HttpStatusCode.Forbidden /* 403 */)) // || res.StatusCode == HttpStatusCode.Locked /* 423 */
                                    SetXlogUserNameVerified(false, null, null);
                                if (res.StatusCode == HttpStatusCode.Forbidden)
                                    XlogCredentialsIncorrect = true;
                            }

                            if (!res.IsSuccess && !is_from_queue && !string.IsNullOrWhiteSpace(bones_filename))
                            {
                                MaybeWriteGHLog("Bones file send request redirected to the queue on disk. Status Code: " + (int)res.StatusCode + ", Message: " + res.Message);
                                SaveBonesPostToDisk(status_type, status_datatype, bones_filename);
                            }
                        }
                        content1.Dispose();
                        content2.Dispose();
                        content3.Dispose();
                        content4.Dispose();
                        content5.Dispose();
                        content7.Dispose();
                        contentE1.Dispose();
                        contentE2.Dispose();
                        contentE3.Dispose();
                        contentE4.Dispose();
                        contentE5.Dispose();
                        contentE6.Dispose();
                        contentE7.Dispose();
                        foreach (FileStream fs in filestreams)
                        {
                            fs.Dispose();
                        }
                        filestreams.Clear();
                        foreach (StreamContent cnt in contents)
                        {
                            cnt.Dispose();
                        }
                        contents.Clear();
                        multicontent.Dispose();
                    }
                }
                if (didReceiveBonesFile)
                {
                    if (didWriteBonesFileSuccessfully && receivedBonesServerFilePath != null)
                    {
                        // Confirm with server that the file was successfully written to disk
                        Debug.WriteLine("Starting confirming received bones file");
                        using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromDays(1) })
                        {
                            MultipartFormDataContent multicontent = new MultipartFormDataContent("-------------------boundary");

                            StringContent content1 = new StringContent(username, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv1 = new ContentDispositionHeaderValue("form-data");
                            cdhv1.Name = "UserName";
                            content1.Headers.ContentDisposition = cdhv1;
                            multicontent.Add(content1);
                            Debug.WriteLine("UserName: " + username);

                            StringContent content3 = new StringContent(password, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv3 = new ContentDispositionHeaderValue("form-data");
                            cdhv3.Name = "Password";
                            content3.Headers.ContentDisposition = cdhv3;
                            multicontent.Add(content3);
                            Debug.WriteLine("Password: " + GHUtils.MaskSecret(password));

                            StringContent content4 = new StringContent(XlogAntiForgeryToken, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv4 = new ContentDispositionHeaderValue("form-data");
                            cdhv4.Name = "AntiForgeryToken";
                            content4.Headers.ContentDisposition = cdhv4;
                            multicontent.Add(content4);
                            Debug.WriteLine("AntiForgeryToken: " + GHUtils.MaskSecret(XlogAntiForgeryToken));

                            string convertedUsers = (BonesUserListIsBlack ? "!" : "") + BonesAllowedUsers;
                            StringContent content7 = new StringContent(convertedUsers, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv7 = new ContentDispositionHeaderValue("form-data");
                            cdhv7.Name = "AllowedUsers";
                            content7.Headers.ContentDisposition = cdhv7;
                            multicontent.Add(content7);
                            Debug.WriteLine("AllowedUsers: " + convertedUsers);

                            StringContent content2 = new StringContent("ConfirmReceipt", Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv2 = new ContentDispositionHeaderValue("form-data");
                            cdhv2.Name = "Command";
                            content2.Headers.ContentDisposition = cdhv2;
                            multicontent.Add(content2);
                            Debug.WriteLine("Command: ConfirmReceipt");

                            StringContent content5 = new StringContent(receivedBonesServerFilePath, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhv5 = new ContentDispositionHeaderValue("form-data");
                            cdhv5.Name = "Data";
                            content5.Headers.ContentDisposition = cdhv5;
                            multicontent.Add(content5);
                            Debug.WriteLine("Data: " + receivedBonesServerFilePath);

                            StringContent contentE1 = new StringContent(DeviceInfo.Platform.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve1 = new ContentDispositionHeaderValue("form-data");
                            cdhve1.Name = "Platform";
                            contentE1.Headers.ContentDisposition = cdhve1;
                            multicontent.Add(contentE1);
                            Debug.WriteLine("Platform: " + DeviceInfo.Platform.ToString());

                            StringContent contentE2 = new StringContent(DeviceInfo.VersionString, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve2 = new ContentDispositionHeaderValue("form-data");
                            cdhve2.Name = "PlatformVersion";
                            contentE2.Headers.ContentDisposition = cdhve2;
                            multicontent.Add(contentE2);
                            Debug.WriteLine("PlatformVersion: " + DeviceInfo.VersionString);

                            StringContent contentE3 = new StringContent(GHConstants.PortName, Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve3 = new ContentDispositionHeaderValue("form-data");
                            cdhve3.Name = "Port";
                            contentE3.Headers.ContentDisposition = cdhve3;
                            multicontent.Add(contentE3);
                            Debug.WriteLine("Port: " + GHConstants.PortName);

                            StringContent contentE4 = new StringContent(AppUtils.GetPortVersionString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve4 = new ContentDispositionHeaderValue("form-data");
                            cdhve4.Name = "PortVersion";
                            contentE4.Headers.ContentDisposition = cdhve4;
                            multicontent.Add(contentE4);
                            Debug.WriteLine("PortVersion: " + AppUtils.GetPortVersionString());

                            StringContent contentE5 = new StringContent(AppUtils.GetPortBuildString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve5 = new ContentDispositionHeaderValue("form-data");
                            cdhve5.Name = "PortBuild";
                            contentE5.Headers.ContentDisposition = cdhve5;
                            multicontent.Add(contentE5);
                            Debug.WriteLine("PortBuild: " + AppUtils.GetPortBuildString());

                            StringContent contentE6 = new StringContent(GHApp.GHVersionNumber.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve6 = new ContentDispositionHeaderValue("form-data");
                            cdhve6.Name = "VersionNumber";
                            contentE6.Headers.ContentDisposition = cdhve6;
                            multicontent.Add(contentE6);
                            Debug.WriteLine("VersionNumber: " + GHApp.GHVersionNumber.ToString());

                            StringContent contentE7 = new StringContent(GHApp.GHVersionCompatibility.ToString(), Encoding.UTF8, "text/plain");
                            ContentDispositionHeaderValue cdhve7 = new ContentDispositionHeaderValue("form-data");
                            cdhve7.Name = "VersionCompatibilityNumber";
                            contentE7.Headers.ContentDisposition = cdhve7;
                            multicontent.Add(contentE7);
                            Debug.WriteLine("VersionCompatibilityNumber: " + GHApp.GHVersionCompatibility.ToString());

                            using (var cts = new CancellationTokenSource())
                            {
                                cts.CancelAfter(10000);
                                try
                                {
                                    using (HttpResponseMessage response = await client.PostAsync(postaddress, multicontent, cts.Token))
                                    {
                                        if (response.IsSuccessStatusCode)
                                        {
                                            MaybeWriteGHLog("Bones receipt confirmation of server bones file " + receivedBonesServerFilePath + " sent successfully (" + (int)response.StatusCode + ").");
                                        }
                                        else
                                        {
                                            Debug.WriteLine("Sending bones receipt confirmation failed. Status code: " + (int)response.StatusCode + " (" + response.StatusCode.ToString() + ")");
                                            string str = "";
                                            try
                                            {
                                                str = await response.Content.ReadAsStringAsync();
                                            }
                                            catch (Exception ex)
                                            {
                                                Debug.WriteLine("Reading the response content for the bones receipt confirmation failed: " + ex.Message);
                                            }
                                            Debug.WriteLine("Bones receipt confirmation response content: " + str);
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Debug.WriteLine("Exception occurred while confirming received bones file (" + receivedBonesServerFilePath + "): " + ex.Message);
                                }
                            }
                            content1.Dispose();
                            content2.Dispose();
                            content3.Dispose();
                            content4.Dispose();
                            content5.Dispose();
                            content7.Dispose();
                            contentE1.Dispose();
                            contentE2.Dispose();
                            contentE3.Dispose();
                            contentE4.Dispose();
                            contentE5.Dispose();
                            contentE6.Dispose();
                            contentE7.Dispose();
                            multicontent.Dispose();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine(e.Message);
                res.Message = e.Message;
            }
            return res;
        }

        public static void SaveBonesPostToDisk(int status_type, int status_datatype, string bones_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.BonesPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                AppUtils.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.BonesPostFileNamePrefix + id + GHConstants.BonesPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(2, true, status_type, status_datatype, bones_filename, null, false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Bones file send request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the bones file send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static string GetAzureBlobStorageReplayContainerName()
        {
            ulong verCompat = GHReplayCompatibility;
            if (verCompat == 0)
                return GHConstants.AzureBlobStorageReplayContainerNamePrefix;
            return GHConstants.AzureBlobStorageReplayContainerNamePrefix + "-" + verCompat.ToString();
        }

        public static string GetAzureBlobStorageSaveTransferContainerName()
        {
            ulong verCompat = GHVersionCompatibility;
            if (verCompat == 0)
                return GHConstants.AzureBlobStorageSaveTransferContainerNamePrefix;
            return GHConstants.AzureBlobStorageSaveTransferContainerNamePrefix + "-" + verCompat.ToString();
        }

        private static CancellationTokenSource _uploadCts = null;
        public static async Task<SendResult> SendReplayFile(string replay_filename, int status_type, int status_datatype, bool is_from_queue)
        {
            SendResult res = new SendResult();
            try
            {
                if (!CanUploadReplays)
                {
                    /* Nothing can ever receive it, so the queue entry is dropped */
                    MaybeWriteGHLog("SendReplayFile: No GnollHack account or custom cloud storage; not uploading " + replay_filename);
                    res.IsSuccess = true;
                    return res;
                }

                string full_filepath = replay_filename;
                bool fileexists = File.Exists(full_filepath);
                if (fileexists)
                {
                    IGHCloudContainer container = GetCloudContainer(GHCloudArea.Replay);
                    string fileName = Path.GetFileName(full_filepath);
                    if (_uploadCts == null)
                        _uploadCts = new CancellationTokenSource();

                    try
                    {
                        MaybeWriteGHLog("SendReplayFile: UploadFromFileAsync: " + full_filepath);
                        await UploadFromFileAsync(container, null, fileName, full_filepath, _uploadCts.Token);
                        res.IsSuccess = true;
                    }
                    catch (GHCloudRefusedException ex)
                    {
                        res.HasHttpStatusCode = true;
                        res.StatusCode = (HttpStatusCode)ex.Status;
                        res.Message = ex.Message;
                        MaybeWriteGHLog("SendReplayFile: The server refused the upload (" + ex.Status + "): " + ex.Message);
                    }
                    catch (RequestFailedException ex)
                    {
                        res.HasHttpStatusCode = true;
                        res.StatusCode = (HttpStatusCode)ex.Status;
                        MaybeWriteGHLog("SendReplayFile: Storage request failed (" + ex.Status + ", " + ex.ErrorCode + ")");
                    }
                    catch (Exception ex)
                    {
                        MaybeWriteGHLog(ex.Message);
                    }

                    if (_uploadCts != null)
                    {
                        _uploadCts.Dispose();
                        _uploadCts = null;
                    }
                }
            }
            catch (Exception ex)
            {
                MaybeWriteGHLog(ex.Message);
            }
            return res;
        }

        public static void SaveReplayPostToDisk(int status_type, int status_datatype, string replay_filename)
        {
            string targetpath = Path.Combine(GHPath, GHConstants.ReplayPostQueueDirectory);
            if (!Directory.Exists(targetpath))
                AppUtils.CheckCreateDirectory(targetpath);
            if (Directory.Exists(targetpath))
            {
                string targetfilename;
                string targetfilepath;
                int id = 0;
                do
                {
                    targetfilename = GHConstants.ReplayPostFileNamePrefix + id + GHConstants.ReplayPostFileNameSuffix;
                    targetfilepath = Path.Combine(targetpath, targetfilename);
                    id++;
                } while (File.Exists(targetfilepath));

                try
                {
                    using (StreamWriter sw = File.CreateText(targetfilepath))
                    {
                        GHPost fp = new GHPost(3, true, status_type, status_datatype, replay_filename, null, false);
                        string json = JsonConvert.SerializeObject(fp);
                        Debug.WriteLine(json);
                        sw.Write(json);
                    }
                    MaybeWriteGHLog("Replay file send request written to the queue on disk: " + targetfilepath);
                }
                catch (Exception ex)
                {
                    MaybeWriteGHLog("Writing the replay file send request to the queue on disk using path " + targetfilepath + " failed: " + ex.Message);
                }
            }
        }

        public static string AddForumPostInfo(string message)
        {
            if (message == null)
                message = "";

            bool isCustomXlogServerLink = !string.IsNullOrWhiteSpace(CustomXlogPostLink) && !TournamentMode;
            string username = XlogUserName;
            if (PostingXlogEntries && !string.IsNullOrWhiteSpace(username) && XlogUserNameVerified)
                message = message + (isCustomXlogServerLink ? " {" : " [") + username + (isCustomXlogServerLink ? "}" : "]");

            string portver = AppUtils.GetPortVersionString();
            DevicePlatform platform = DeviceInfo.Platform;
            string platstr = platform.ToString();
            if (platstr == null)
                platstr = "";
            string platid;
            if (platstr.Length > 0)
                platid = platstr.Substring(0, 1).ToLower();
            else
                platid = "";

            if (IsWindows)
            {
                if (IsPackaged)
                {
                    if (IsNoStore)
                        platid += "p";
                    else
                        platid += "m";
                }
                else if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsNoStore)
                    platid += "u";
                else
                    platid += "n";
            }
            else if (IsLinux)
            {
                if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsAppImage)
                    platid += "p";
                else
                    platid += "u";
            }
            else if (IsMacOS)
            {
                if (IsPlaytest)
                    platid += "t";
                else if (IsSteam)
                    platid += "s";
                else if (IsMacAppBundle)
                    platid += "p";
                else
                    platid += "u";
            }

            message = message + " [" + portver + platid + "]";
            return message;
        }

        public static string AddDiagnosticInfo(string info_str, int status_type)
        {
            if (info_str == null)
                info_str = "";

            string ver = GHApp.GHVersionString + " / " + AppUtils.GetPortVersionString() + " / " + AppUtils.GetPortBuildString();
            string manufacturer = DeviceInfo.Manufacturer;
            if (manufacturer.Length > 0)
                manufacturer = manufacturer.Substring(0, 1).ToUpper() + manufacturer.Substring(1);
            string device_model = manufacturer + " " + DeviceInfo.Model;
            string platform_with_version = DeviceInfo.Platform + " " + DeviceInfo.VersionString;
            if (IsPlaytest)
                platform_with_version += " Playtest";
            else if (IsSteam)
                platform_with_version += " Steam";

            ulong totalMemInBytes = TotalMemory;
            ulong totalMemInMB = (totalMemInBytes / 1024) / 1024;
            ulong freeDiskSpaceInBytes = PlatformService?.GetDeviceFreeDiskSpaceInBytes() ?? 0;
            ulong freeDiskSpaceInGB = ((freeDiskSpaceInBytes / 1024) / 1024) / 1024;
            ulong totalDiskSpaceInBytes = PlatformService?.GetDeviceTotalDiskSpaceInBytes() ?? 0;
            ulong totalDiskSpaceInGB = ((totalDiskSpaceInBytes / 1024) / 1024) / 1024;

            string totmem = totalMemInMB + " MB";
            string diskspace = freeDiskSpaceInGB + " GB" + " / " + totalDiskSpaceInGB + " GB";

            string player_name = TournamentMode ? LastUsedTournamentPlayerName : LastUsedPlayerName;
            if (string.IsNullOrEmpty(player_name))
                player_name = "Unknown player";
            string info = ver + ", " + platform_with_version + ", " + device_model + ", " + totmem + ", " + diskspace;

            switch (status_type)
            {
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_PANIC:
                    info_str = player_name + " - Panic: " + info_str + " [" + info + "]";
                    break;
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_IMPOSSIBLE:
                    info_str = player_name + " - Impossible: " + info_str + " [" + info + "]";
                    break;
                case (int)diagnostic_data_types.DIAGNOSTIC_DATA_CRITICAL:
                    info_str = player_name + " - Critical:\n" + info_str + "\n[" + info + "]";
                    break;
                default:
                    info_str = player_name + " - Diagnostics: " + info_str + " [" + info + "]";
                    break;
            }
            return info_str;
        }

        //public static async Task ListBlobPrefixes(BlobContainerClient container,
        //                                       string prefix,
        //                                       int? segmentSize)
        //{
        //    Debug.WriteLine("Listing All Blob Prefixes under " + (prefix != null ? prefix : "root"));
        //    try
        //    {
        //        // Call the listing operation and return pages of the specified size.
        //        var resultSegment = container.GetBlobsByHierarchyAsync(prefix: prefix, delimiter: GHConstants.AzureBlobStorageDelimiter)
        //            .AsPages(default, segmentSize);

        //        var enumer = resultSegment.GetAsyncEnumerator();

        //        try
        //        {
        //            // Enumerate the blobs returned for each page.
        //            while (await enumer.MoveNextAsync())
        //            {
        //                Page<BlobHierarchyItem> blobPage = enumer.Current;
        //                // A hierarchical listing may return both virtual directories and blobs.
        //                foreach (BlobHierarchyItem blobhierarchyItem in blobPage.Values)
        //                {
        //                    if (blobhierarchyItem.IsPrefix)
        //                    {
        //                        // Write out the prefix of the virtual directory.
        //                        Debug.WriteLine("Virtual directory prefix: " + blobhierarchyItem.Prefix);
        //                    }
        //                }
        //            }
        //        }
        //        catch (Exception e)
        //        {
        //            Debug.WriteLine(e.Message);
        //        }
        //        finally
        //        {
        //            if (enumer != null)
        //                await enumer.DisposeAsync();
        //        }
        //    }
        //    catch (Exception e)
        //    {
        //        Debug.WriteLine(e.Message);
        //    }
        //}

        //public static async Task ListBlobsFlatListing(BlobContainerClient blobContainerClient, string prefix, int? segmentSize)
        //{
        //    try
        //    {
        //        // Call the listing operation and return pages of the specified size.
        //        var blobs = blobContainerClient.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix);
        //        var resultSegment = blobs.AsPages(default, segmentSize);

        //        // Enumerate the blobs returned for each page.
        //        var enumer = resultSegment.GetAsyncEnumerator();
        //        try
        //        {
        //            while (await enumer.MoveNextAsync())
        //            {
        //                foreach (BlobItem blobItem in enumer.Current.Values)
        //                {
        //                    Debug.WriteLine(blobItem.Name);
        //                }
        //            }
        //        }
        //        catch (Exception e)
        //        {
        //            Debug.WriteLine(e.Message);
        //        }
        //        finally
        //        {
        //            if (enumer != null)
        //                await enumer.DisposeAsync();
        //        }
        //    }
        //    catch (Exception e)
        //    {
        //        Debug.WriteLine(e.Message);
        //    }
        //}

        /* Uploads a replay file under the player's folder, replacing a blob of the same name; granted may be null */
        public static async Task UploadFromFileAsync(IGHCloudContainer container, BlobClient granted, string fileName, string localFilePath, CancellationToken cancellationToken)
        {
            MaybeWriteGHLog("UploadFromFileAsync: UploadAsync: " + fileName + ", " + localFilePath);
            await WithCloudGrantRetryAsync(container, fileName, GHCloudAccess.Write, granted,
                c => c.UploadAsync(localFilePath, true, cancellationToken), cancellationToken);
        }

        /* Downloads a replay blob by its full name into the cloud download directory; granted may be null */
        public static async Task DownloadFileAsync(IGHCloudContainer container, BlobClient granted, string prefix, string blobName, long fileLength, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(blobName))
                return;

            string baseDir = Path.Combine(GHApp.GHPath, GHConstants.ReplayDownloadFromCloudDirectory);
            if (!Directory.Exists(baseDir))
                AppUtils.CheckCreateDirectory(baseDir);
            string targetDir = baseDir;
            if (!string.IsNullOrWhiteSpace(prefix) && prefix.Length > 0)
            {
                string modPrefix = prefix[prefix.Length - 1] == GHConstants.AzureBlobStorageDelimiter[0] ? prefix.Substring(0, prefix.Length - 1) : prefix;
                targetDir = Path.Combine(targetDir, modPrefix);
                if (!Directory.Exists(targetDir))
                    AppUtils.CheckCreateDirectory(targetDir);
            }
            string targetFile;
            if (string.IsNullOrWhiteSpace(prefix) || blobName.Length <= prefix.Length)
                targetFile = blobName;
            else
                targetFile = blobName.Substring(prefix.Length);
            string targetPath = Path.Combine(targetDir, targetFile);
            if (File.Exists(targetPath))
            {
                FileInfo fi = new FileInfo(targetPath);
                if (fi.Length != fileLength || fileLength <= 0)
                    File.Delete(targetPath);
                else /* Skip files with the right length */
                    return;
            }
            MaybeWriteGHLog("DownloadFileAsync: DownloadToAsync: " + targetPath);
            await WithCloudGrantRetryAsync(container, blobName, GHCloudAccess.Read, granted,
                c => c.DownloadToAsync(targetPath, cancellationToken), cancellationToken);
        }

        private static int _isSystemBrowserOpen = 0;
        public static bool IsSystemBrowserOpen { get { return Interlocked.CompareExchange(ref _isSystemBrowserOpen, 0, 0) != 0; } set { Interlocked.Exchange(ref _isSystemBrowserOpen, value ? 1 : 0); } }

        /* Whether a WebView can show web pages; on Linux it needs WebKitGTK */
        public static bool IsWebViewAvailable
        {
            get
            {
#if GNH_AVALONIA
                return GnollHackM.GHAvaloniaWebView.IsAvailable;
#else
                return true;
#endif
            }
        }

        public static async Task OpenBrowser(ContentPage page, string title, Uri uri, ForceBrowserOptions forceBrowser = ForceBrowserOptions.None)
        {
            if (!HasInternetAccess)
            {
                await AppUtils.DisplayMessageBox(page, "No Internet Connection", "An internet connection is required to open " + title + ".", "OK");
                return;
            }

            try
            {
                if (forceBrowser == ForceBrowserOptions.WebViewBrowser || (IsDesktop && IsWebViewAvailable && forceBrowser == ForceBrowserOptions.None))
                {
                    var wikiPage = new WikiPage(title, uri.ToString());
                    await Navigation.PushModalAsync(wikiPage);
                }
                else /* forceBrowser == ForceBrowserOptions.SystemBrowser || (!IsDesktop || !IsWebViewAvailable || forceBrowser != ForceBrowserOptions.None) */
                {
                    IsSystemBrowserOpen = true;
                    await Browser.OpenAsync(uri, BrowserLaunchMode.SystemPreferred);
                    IsSystemBrowserOpen = false;
                }
            }
            catch (Exception ex)
            {
                await AppUtils.DisplayMessageBox(page, "Cannot Open Web Page", "GnollHack cannot open the webpage at " + uri.OriginalString + ". Error: " + ex.Message, "OK");
            }
        }
    }

    public class GHBonesDeletion
    {
        public string BonesFileName { get; set; }

        public GHBonesDeletion()
        {
        }

        public GHBonesDeletion(string bonesFileName)
        {
            BonesFileName = bonesFileName;
        }
    }

    public class LogPostResponseInfo
    {
        public long DatabaseRowId { get; set; }
        public long TopScoreDisplayIndex { get; set; }
        public long TopScoreIndex { get; set; }
        public string TopScorePageUrl { get; set; }
    }

    public struct SendResult
    {
        public bool IsSuccess;
        public bool IsException;
        public bool HasHttpStatusCode;
        public HttpStatusCode StatusCode;
        public string Message;
        public LogPostResponseInfo PostResponseInfo;
    }
}
