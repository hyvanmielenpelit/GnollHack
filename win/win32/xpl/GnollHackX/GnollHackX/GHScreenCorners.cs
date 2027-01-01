using System;

namespace GnollHackX
{
    /* The display's rounded corners as seen from a page's content rectangle, in dp. All zero when none are reported. */
    public struct GHDisplayCornerInfo
    {
        public GHCornerCircle TopLeft;
        public GHCornerCircle TopRight;
        public GHCornerCircle BottomRight;
        public GHCornerCircle BottomLeft;

        /* True when the radius is assumed because the device reports no corners */
        public bool IsEstimated;

        public float MaxRadius
        {
            get { return Math.Max(Math.Max(TopLeft.R, TopRight.R), Math.Max(BottomRight.R, BottomLeft.R)); }
        }

        public bool HasCorners { get { return MaxRadius > 0f; } }

        public GHCornerCircle Get(ScreenCornerPosition position)
        {
            switch (position)
            {
            case ScreenCornerPosition.TopLeft:
                return TopLeft;
            case ScreenCornerPosition.TopRight:
                return TopRight;
            case ScreenCornerPosition.BottomRight:
                return BottomRight;
            default:
                return BottomLeft;
            }
        }
    }

    /* Fills info for the given page (a MAUI Page) and returns true when the platform reports rounded corners. */
    public delegate bool DisplayCornerInfoProvider(object page, out GHDisplayCornerInfo info);

    /* The corners a layout avoids; immutable, so the paint thread can read a published reference without a lock. */
    public sealed class GHScreenCornerModel : IEquatable<GHScreenCornerModel>
    {
        public static readonly GHScreenCornerModel Empty = new GHScreenCornerModel(new GHDisplayCornerInfo());

        private readonly GHDisplayCornerInfo _corners;

        public GHScreenCornerModel(GHDisplayCornerInfo corners)
        {
            _corners = corners;
        }

        public bool IsEmpty { get { return !_corners.HasCorners; } }
        public float MaxRadius { get { return _corners.MaxRadius; } }

        public GHCornerCircle Get(ScreenCornerPosition position)
        {
            return _corners.Get(position);
        }

        /* Shift of content away from the corner's vertical edge; see GHScreenCornerGeometry.ShiftAlongX. */
        public float ShiftAlongX(ScreenCornerPosition position, float distanceFromHorizontalEdge, float existingInset)
        {
            return GHScreenCornerGeometry.ShiftAlongX(_corners.Get(position), distanceFromHorizontalEdge, existingInset);
        }

        /* Equal inset on both axes for content tucked into the corner, safety margin included; 0 for a square corner. */
        public float DiagonalShift(ScreenCornerPosition position)
        {
            float clearance = GHScreenCornerGeometry.DiagonalClearance(_corners.Get(position));
            return clearance > 0f ? clearance + GHScreenCornerGeometry.CornerSafetyMarginDp : 0f;
        }

        public bool Equals(GHScreenCornerModel other)
        {
            if (ReferenceEquals(this, other))
                return true;
            if (other == null)
                return false;
            return SameCircle(_corners.TopLeft, other._corners.TopLeft)
                && SameCircle(_corners.TopRight, other._corners.TopRight)
                && SameCircle(_corners.BottomRight, other._corners.BottomRight)
                && SameCircle(_corners.BottomLeft, other._corners.BottomLeft);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as GHScreenCornerModel);
        }

        public override int GetHashCode()
        {
            int hash = 17;
            hash = hash * 31 + _corners.TopLeft.R.GetHashCode();
            hash = hash * 31 + _corners.TopRight.R.GetHashCode();
            hash = hash * 31 + _corners.BottomRight.R.GetHashCode();
            hash = hash * 31 + _corners.BottomLeft.R.GetHashCode();
            return hash;
        }

        private static bool SameCircle(GHCornerCircle a, GHCornerCircle b)
        {
            return a.A == b.A && a.B == b.B && a.R == b.R;
        }
    }

    /* Rounded display corner detection. References no MAUI type and no GHApp, so the unit tests can link it. */
    public static class GHScreenCorners
    {
        /* Assumed corner radius on Android devices that report no rounded corners, calibrated on a Galaxy A52s, and on
           iPads whose model is not in _iPadCornerRadii */
        public const float EstimatedCornerRadiusDp = 32f;

        /* A range of iPad model identifiers, such as iPad13,16 to iPad13,17, and its display's corner radius in points */
        private struct IPadCornerRadius
        {
            public readonly int Major;
            public readonly int FirstMinor;
            public readonly int LastMinor;
            public readonly float Radius;

            public IPadCornerRadius(int major, int firstMinor, int lastMinor, float radius)
            {
                Major = major;
                FirstMinor = firstMinor;
                LastMinor = lastMinor;
                Radius = radius;
            }
        }

        /* Every iPad with a rounded display in Xcode 27.2, from DeviceCornerRadius in the capabilities.plist of its simulator
           device type; WA-IOS-0006 in DEVEL/workarounds/ios.md says where to find a new model's */
        private static readonly IPadCornerRadius[] _iPadCornerRadii =
        {
            new IPadCornerRadius(8, 1, 12, 18f),    /* Pro 11-inch 1st-2nd, Pro 12.9-inch 3rd-4th generation */
            new IPadCornerRadius(13, 1, 2, 18f),    /* Air 4th generation */
            new IPadCornerRadius(13, 4, 11, 18f),   /* Pro 11-inch 3rd, Pro 12.9-inch 5th generation */
            new IPadCornerRadius(13, 16, 17, 18f),  /* Air 5th generation */
            new IPadCornerRadius(13, 18, 19, 25f),  /* iPad 10th generation */
            new IPadCornerRadius(14, 1, 2, 21.5f),  /* mini 6th generation */
            new IPadCornerRadius(14, 3, 6, 18f),    /* Pro 11-inch 4th, Pro 12.9-inch 6th generation */
            new IPadCornerRadius(14, 8, 11, 18f),   /* Air M2 */
            new IPadCornerRadius(15, 3, 6, 18f),    /* Air M3 */
            new IPadCornerRadius(15, 7, 8, 25f),    /* iPad A16 */
            new IPadCornerRadius(16, 1, 2, 21.5f),  /* mini A17 Pro */
            new IPadCornerRadius(16, 3, 6, 30f),    /* Pro M4 */
            new IPadCornerRadius(16, 8, 11, 18f),   /* Air M4 */
            new IPadCornerRadius(17, 1, 4, 30f),    /* Pro M5 */
            new IPadCornerRadius(19, 1, 2, 47f),    /* mini A20 Pro */
        };

        /* The corner radius in points of an iPad with a rounded display, by its model identifier, such as iPad13,17;
           EstimatedCornerRadiusDp for a model not in the table */
        public static float GetIPadCornerRadius(string model)
        {
            const string prefix = "iPad";
            if (model == null || !model.StartsWith(prefix, StringComparison.Ordinal))
                return EstimatedCornerRadiusDp;
            string[] parts = model.Substring(prefix.Length).Split(',');
            int major, minor;
            if (parts.Length != 2 || !int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor))
                return EstimatedCornerRadiusDp;
            foreach (IPadCornerRadius entry in _iPadCornerRadii)
            {
                if (major == entry.Major && minor >= entry.FirstMinor && minor <= entry.LastMinor)
                    return entry.Radius;
            }
            return EstimatedCornerRadiusDp;
        }

        /* How much larger a length on an iPad's display is in points than without Display Zoom, when every iPad has two
           pixels to a point; from the long side of the screen in points and in pixels */
        public static float GetIPadDisplayZoomFactor(double longSidePoints, double longSidePixels)
        {
            if (longSidePoints <= 0 || longSidePixels <= 0)
                return 1f;
            return (float)(2.0 * longSidePoints / longSidePixels);
        }

        /* Set once at startup to the platform service's GetDisplayCornerInfo */
        public static DisplayCornerInfoProvider CornerInfoProvider;

#if DEBUG
        /* When above 0, the Android and iOS platform services report this radius at all four corners instead of the real
           ones */
        public static float DebugSimulatedRadiusDp = 0f;
#endif

        private static GHDisplayCornerInfo _lastDetected;

        /* The corners from the most recent TryGetDisplayCornerInfo call; UI thread only */
        public static GHDisplayCornerInfo LastDetected { get { return _lastDetected; } }

        /* UI thread only */
        public static bool TryGetDisplayCornerInfo(object page, out GHDisplayCornerInfo info)
        {
            info = new GHDisplayCornerInfo();
            DisplayCornerInfoProvider provider = CornerInfoProvider;
            bool found = false;
            if (provider != null && page != null)
            {
                try
                {
                    found = provider(page, out info);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("GetDisplayCornerInfo: " + ex.Message);
                    info = new GHDisplayCornerInfo();
                    found = false;
                }
            }
            if (!found)
                info = new GHDisplayCornerInfo();
            _lastDetected = info;
            return found && info.HasCorners;
        }

        public static GHScreenCornerModel BuildModel(GHDisplayCornerInfo info, bool enabled)
        {
            if (!enabled || !info.HasCorners)
                return GHScreenCornerModel.Empty;
            return new GHScreenCornerModel(info);
        }
    }
}
