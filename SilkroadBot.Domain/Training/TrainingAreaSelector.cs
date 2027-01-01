namespace SilkroadBot.Application.Training;

public static class TrainingAreaSelector
{
    public static TrainingArea? SelectBestArea(
        IEnumerable<TrainingArea> areas, int characterLevel, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (characterLevel is < 1 or > 140)
            throw new ArgumentOutOfRangeException(nameof(characterLevel));

        return areas
            .Where(area => area is not null && area.IsEnabled && area.HasCoordinates)
            .Where(area => !area.MinimumLevel.HasValue || characterLevel >= area.MinimumLevel.Value)
            .Where(area => !area.MaximumLevel.HasValue || characterLevel <= area.MaximumLevel.Value)
            .OrderByDescending(area => TrainingAreaGeometry.ContainsPosition(area, x, y))
            .ThenBy(area => DistanceSquaredToArea(area, x, y))
            .ThenBy(area => area.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static double DistanceSquaredToArea(TrainingArea area, int x, int y)
    {
        if (area.AreaType == "Radius")
        {
            var dx = (double)x - area.X;
            var dy = (double)y - area.Y;
            return dx * dx + dy * dy;
        }

        var points = area.PolygonPoints;
        if (points is not { Count: >= 3 })
            return double.PositiveInfinity;

        var minimum = double.PositiveInfinity;
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            var dx = (double)b.X - a.X;
            var dy = (double)b.Y - a.Y;
            var lengthSquared = dx * dx + dy * dy;
            var t = lengthSquared == 0
                ? 0
                : Math.Clamp(((x - (double)a.X) * dx + (y - (double)a.Y) * dy) / lengthSquared, 0, 1);
            var nearestX = a.X + t * dx;
            var nearestY = a.Y + t * dy;
            var offsetX = x - nearestX;
            var offsetY = y - nearestY;
            minimum = Math.Min(minimum, offsetX * offsetX + offsetY * offsetY);
        }

        return minimum;
    }
}
