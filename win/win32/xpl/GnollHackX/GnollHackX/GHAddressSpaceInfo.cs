using System;
using System.Globalization;

namespace GnollHackX
{
    /* How much of the process's virtual address space is still free. iOS limits it to a few gigabytes that
       depend on the device, whatever physical memory is left. */
    public struct GHAddressSpaceInfo
    {
        private const ulong BytesPerMegabyte = 1024UL * 1024UL;

        public ulong MaxAddress;
        public ulong FreeBytes;
        public ulong LargestFreeBytes;
        public int RegionCount;
        /* False when the walk stopped before the end of the address space, so the free sizes are too small */
        public bool IsComplete;

        public string GetLimitText()
        {
            return "0x" + MaxAddress.ToString("X", CultureInfo.InvariantCulture);
        }

        /* A size bucket, so that the tag stays searchable */
        public string GetLargestFreeBucket()
        {
            if (!IsComplete)
                return "unknown";
            ulong megabytes = LargestFreeBytes / BytesPerMegabyte;
            if (megabytes < 64UL)
                return "<64 MB";
            if (megabytes < 256UL)
                return "64-256 MB";
            if (megabytes < 512UL)
                return "256-512 MB";
            if (megabytes < 1024UL)
                return "512-1024 MB";
            return "1024 MB+";
        }

        /* The figures that matter most come first: the Sentry MCP cuts long messages */
        public string ToLogText(string moment, long elapsedMilliseconds)
        {
            return "Address space (" + moment + "): free " + (FreeBytes / BytesPerMegabyte).ToString(CultureInfo.InvariantCulture)
                + " MB, largest gap " + (LargestFreeBytes / BytesPerMegabyte).ToString(CultureInfo.InvariantCulture)
                + " MB, limit " + GetLimitText()
                + ", " + RegionCount.ToString(CultureInfo.InvariantCulture) + " regions, "
                + elapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms"
                + (IsComplete ? "" : ", incomplete");
        }
    }

    /* Adds up the gaps between mapped regions, given in ascending address order */
    public struct GHAddressSpaceWalk
    {
        private readonly ulong _maxAddress;
        private ulong _nextAddress;
        private ulong _freeBytes;
        private ulong _largestFreeBytes;
        private int _regionCount;

        public GHAddressSpaceWalk(ulong minAddress, ulong maxAddress)
        {
            _maxAddress = maxAddress;
            _nextAddress = minAddress;
            _freeBytes = 0UL;
            _largestFreeBytes = 0UL;
            _regionCount = 0;
        }

        /* Where the search for the next region starts */
        public ulong NextAddress { get { return _nextAddress; } }
        public int RegionCount { get { return _regionCount; } }

        /* False when the region is past the end or does not advance the walk */
        public bool AddRegion(ulong address, ulong size)
        {
            if (address >= _maxAddress)
                return false;
            ulong end = address + size;
            if (end <= _nextAddress)
                return false;
            if (address > _nextAddress)
                AddGap(address - _nextAddress);
            _nextAddress = end;
            _regionCount++;
            return true;
        }

        public GHAddressSpaceInfo Finish(bool isComplete)
        {
            if (isComplete && _maxAddress > _nextAddress)
                AddGap(_maxAddress - _nextAddress);
            GHAddressSpaceInfo info = new GHAddressSpaceInfo();
            info.MaxAddress = _maxAddress;
            info.FreeBytes = _freeBytes;
            info.LargestFreeBytes = _largestFreeBytes;
            info.RegionCount = _regionCount;
            info.IsComplete = isComplete;
            return info;
        }

        private void AddGap(ulong bytes)
        {
            _freeBytes += bytes;
            if (bytes > _largestFreeBytes)
                _largestFreeBytes = bytes;
        }
    }
}
