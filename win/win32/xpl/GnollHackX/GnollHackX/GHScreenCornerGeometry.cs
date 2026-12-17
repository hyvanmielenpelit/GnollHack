using System;

namespace GnollHackX
{
    public enum ScreenCornerPosition
    {
        TopLeft = 0,
        TopRight,
        BottomRight,
        BottomLeft,
    }

    /* A rounded display corner seen from one corner of a page's content, in dp. A and B are the distances of the arc's
       center from that corner along the content's horizontal and vertical edges, measured inward; they are less than R,
       possibly negative, when the content starts inside the display. R is 0 for a square corner. */
    public struct GHCornerCircle
    {
        public float A;
        public float B;
        public float R;

        public GHCornerCircle(float a, float b, float r)
        {
            A = a;
            B = b;
            R = r;
        }

        public bool IsSquare { get { return R <= 0f; } }
    }

    /* Geometry of content near a rounded display corner, modeled as a quarter circle as Android's RoundedCorner does. */
    public static class GHScreenCornerGeometry
    {
        /* Added to every non-zero shift, for the difference between the circle and the real curve */
        public const float CornerSafetyMarginDp = 2.0f;

        /* Inset from the content's vertical edge that a point needs to be visible when it lies distanceFromHorizontalEdge
           from the content's horizontal edge next to the corner. */
        public static float ClearanceAlongX(GHCornerCircle c, float distanceFromHorizontalEdge)
        {
            if (c.IsSquare || distanceFromHorizontalEdge >= c.B)
                return 0f;
            double dy = (double)c.B - distanceFromHorizontalEdge;
            double halfChord = Math.Sqrt(Math.Max(0.0, (double)c.R * c.R - dy * dy));
            return (float)Math.Max(0.0, c.A - halfChord);
        }

        /* Inset from the content's horizontal edge that a point needs when it lies distanceFromVerticalEdge from the
           content's vertical edge next to the corner. */
        public static float ClearanceAlongY(GHCornerCircle c, float distanceFromVerticalEdge)
        {
            return ClearanceAlongX(new GHCornerCircle(c.B, c.A, c.R), distanceFromVerticalEdge);
        }

        /* Equal inset on both axes that brings the point nearest to the corner onto the arc, or out of the arc's quadrant
           when that comes first; 0 when that point is already visible. */
        public static float DiagonalClearance(GHCornerCircle c)
        {
            if (!IsHidden(c, 0f, 0f))
                return 0f;
            double limit = Math.Min((double)c.A, c.B);
            double s = (double)c.A + c.B;
            double q = (double)c.A * c.A + (double)c.B * c.B - (double)c.R * c.R;
            double disc = s * s - 2.0 * q;
            if (disc < 0)
                return (float)limit;
            return (float)Math.Min(limit, Math.Max(0.0, (s - Math.Sqrt(disc)) / 2.0));
        }

        /* How far content must move away from the vertical edge: its visible part lies distanceFromHorizontalEdge from the
           horizontal edge and already existingInset from the vertical edge. */
        public static float ShiftAlongX(GHCornerCircle c, float distanceFromHorizontalEdge, float existingInset)
        {
            float clearance = ClearanceAlongX(c, distanceFromHorizontalEdge);
            if (clearance <= 0f)
                return 0f;
            return Math.Max(0f, clearance + CornerSafetyMarginDp - existingInset);
        }

        /* True when the point at the given inward distances from the corner's two edges is outside the arc. */
        public static bool IsHidden(GHCornerCircle c, float x, float y)
        {
            if (c.IsSquare || x >= c.A || y >= c.B)
                return false;
            double dx = (double)c.A - x;
            double dy = (double)c.B - y;
            return dx * dx + dy * dy > (double)c.R * c.R;
        }
    }
}
