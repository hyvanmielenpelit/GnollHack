using System;
using System.Globalization;
using System.Text;
using System.Threading;

namespace GnollHackX
{
    /* Finds long gaps between consecutive frame callbacks of the UI thread. OnFrame and TryCount run on the UI
       thread; Restart and Stop may run on any thread. */
    public sealed class GHUiStallDetector
    {
        public const long ThresholdMilliseconds = 2000L;
        /* A longer gap is a lifecycle change the app was not told about, not a stall */
        public const long MaxGapMilliseconds = 600000L;
        public const int MaxReports = 20;

        private long _lastFrameNanos = 0L;  /* 0: no baseline */
        private int _reports = 0;

        /* The longest counted gap in this process */
        public long LongestMilliseconds { get; private set; }

        /* The next frame measures from nowNanos, on the frame callback's clock (System.nanoTime) */
        public void Restart(long nowNanos)
        {
            Interlocked.Exchange(ref _lastFrameNanos, nowNanos);
        }

        /* The next frame only sets a baseline */
        public void Stop()
        {
            Interlocked.Exchange(ref _lastFrameNanos, 0L);
        }

        /* The gap in milliseconds when it is a stall, otherwise -1. Counts nothing: the caller counts a gap it
           reports with TryCount. */
        public long OnFrame(long frameTimeNanos)
        {
            long last = Interlocked.Exchange(ref _lastFrameNanos, frameTimeNanos);
            if (last == 0L || frameTimeNanos <= last)
                return -1L;
            long gapMs = (frameTimeNanos - last) / 1000000L;
            if (gapMs < ThresholdMilliseconds || gapMs > MaxGapMilliseconds)
                return -1L;
            return gapMs;
        }

        /* False once MaxReports gaps have been counted */
        public bool TryCount(long gapMs)
        {
            if (_reports >= MaxReports)
                return false;
            _reports++;
            if (gapMs > LongestMilliseconds)
                LongestMilliseconds = gapMs;
            return true;
        }

        public static string Bucket(long gapMs)
        {
            if (gapMs < 5000L)
                return "2-5 s";
            if (gapMs < 10000L)
                return "5-10 s";
            return "10 s+";
        }

        /* collectionSite null: no forced collection on record. Negative counts read "?". */
        public static string Format(long gapMs, string collectionSite, long collectionMillisecondsAgo,
            long jniGlobals, long jniWeakGlobals, string state)
        {
            StringBuilder sb = new StringBuilder(160);
            sb.Append("UI stall: no frame for ").Append(Number(gapMs)).Append(" ms; ");
            if (collectionSite == null)
                sb.Append("no forced collection on record");
            else
                sb.Append("last forced collection ").Append(collectionSite).Append(" returned ")
                  .Append(Number(collectionMillisecondsAgo)).Append(" ms before");
            sb.Append("; .NET JNI refs ").Append(Number(jniGlobals)).Append(" (weak ").Append(Number(jniWeakGlobals))
              .Append(")");
            if (!string.IsNullOrEmpty(state))
                sb.Append("; ").Append(state);
            return sb.ToString();
        }

        private static string Number(long value)
        {
            return value < 0 ? "?" : value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
