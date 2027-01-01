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
        /* Assumed corner radius on Android devices that report no rounded corners, calibrated on a Galaxy A52s, and on iPads */
        public const float EstimatedCornerRadiusDp = 32f;

        /* Assumed corner radius of the iPad mini (A20 Pro), the one iPad known to be rounder than the estimate; on iOS a dp
           is a point */
        public const float IPadMiniA20ProCornerRadiusDp = 47f;

        /* The corner radius in dp to assume on an iPad with a rounded display, whose native size in pixels tells the
           rounder iPad mini apart; the order of the two sides does not matter */
        public static float GetAssumedIPadCornerRadius(double nativeWidthPx, double nativeHeightPx)
        {
            double shortSide = Math.Min(nativeWidthPx, nativeHeightPx);
            double longSide = Math.Max(nativeWidthPx, nativeHeightPx);
            return shortSide == 1512.0 && longSide == 2316.0 ? IPadMiniA20ProCornerRadiusDp : EstimatedCornerRadiusDp;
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
