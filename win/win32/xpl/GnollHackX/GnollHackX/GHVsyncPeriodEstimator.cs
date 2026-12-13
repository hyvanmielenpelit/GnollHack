using System;

namespace GnollHackX
{
    /* Display refresh rate from frame times on the vsync grid, such as Android Choreographer's frameTimeNanos:
       the lower-quartile delta of the last WindowSize. Skipped vsyncs and repeated frame times do not move it,
       and it is always a whole number of refreshes, never a blend of two. Free of platform types, so that the
       unit tests compile it; not thread-safe. */
    public sealed class GHVsyncPeriodEstimator
    {
        public const int WindowSize = 32;
        public const int MinimumCount = 16;
        public const float ChangeThresholdHz = 1.0f;

        private readonly long[] _deltas = new long[WindowSize];
        private readonly long[] _scratch = new long[WindowSize];
        private int _index = 0;
        private int _count = 0;
        private bool _hasLastFrame = false;
        private long _lastFrameNanos = 0;
        private bool _hasPublished = false;
        private float _published = 0.0f;

        /* In Hz; 0 until MinimumCount deltas exist */
        public float Published
        {
            get { return _published; }
        }

        /* Returns true when Published changed. A frame time not later than the previous one is ignored. */
        public bool AddFrame(long frameTimeNanos)
        {
            if (_hasLastFrame && frameTimeNanos <= _lastFrameNanos)
                return false;
            long delta = _hasLastFrame ? frameTimeNanos - _lastFrameNanos : 0L;
            _lastFrameNanos = frameTimeNanos;
            if (!_hasLastFrame)
            {
                _hasLastFrame = true;
                return false;
            }

            _deltas[_index] = delta;
            _index = (_index + 1) % WindowSize;
            if (_count < WindowSize)
                _count++;
            if (_count < MinimumCount)
                return false;

            int n = _count;
            Array.Copy(_deltas, _scratch, n);
            Array.Sort(_scratch, 0, n);
            long periodNanos = _scratch[(n - 1) / 4];
            if (periodNanos <= 0)
                return false;

            float hz = (float)(1000000000.0 / periodNanos);
            if (_hasPublished && Math.Abs(hz - _published) <= ChangeThresholdHz)
                return false;
            _hasPublished = true;
            _published = hz;
            return true;
        }

        public void Reset()
        {
            _index = 0;
            _count = 0;
            _hasLastFrame = false;
            _lastFrameNanos = 0;
            _hasPublished = false;
            _published = 0.0f;
        }
    }
}
