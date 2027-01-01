namespace SilkroadBot.Application.Training;

public static class TrainingAreaGeometry
{
    public static bool ContainsPosition(TrainingArea area, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(area);

        if (!area.HasCoordinates)
            return false;

        if (area.AreaType == "Radius")
        {
            var dx = (double)x - area.X;
            var dy = (double)y - area.Y;
            var radius = (double)area.Radius;
            return area.Radius > 0 && dx * dx + dy * dy <= radius * radius;
        }

        if (area.AreaType != "Polygon" || area.PolygonPoints is not { Count: >= 3 })
            return false;

        var inside = false;
        for (var i = 0; i < area.PolygonPoints.Count; i++)
        {
            var a = area.PolygonPoints[i];
            var b = area.PolygonPoints[(i + 1) % area.PolygonPoints.Count];

            if (IsOnSegment(a, b, x, y))
                return true;

            if ((a.Y > y) != (b.Y > y))
            {
                var intersectionX = a.X + ((double)b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
                if (x < intersectionX)
                    inside = !inside;
            }
        }

        return inside;
    }

    private static bool IsOnSegment(TrainingAreaPoint a, TrainingAreaPoint b, int x, int y)
    {
        var cross = ((long)x - a.X) * ((long)b.Y - a.Y)
                    - ((long)y - a.Y) * ((long)b.X - a.X);
        if (cross != 0)
            return false;

        return x >= Math.Min(a.X, b.X) && x <= Math.Max(a.X, b.X)
            && y >= Math.Min(a.Y, b.Y) && y <= Math.Max(a.Y, b.Y);
    }
}
