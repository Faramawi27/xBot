using System.Text.Json;

namespace SilkroadBot.Application.Training;

public sealed class TrainingArea
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Training Area";
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public bool HasCoordinates { get; set; }
    public int Radius { get; set; } = 50;
    public int PickRadius { get; set; } = 50;
    public string AreaType { get; set; } = "Radius";
    public bool IsEnabled { get; set; } = true;
    public int? MinimumLevel { get; set; }
    public int? MaximumLevel { get; set; }
    public string? ScriptPath { get; set; }
    public List<TrainingAreaPoint> PolygonPoints { get; set; } = new();
}

public sealed record TrainingAreaPoint(int X, int Y);

public sealed class TrainingAreaOptions
{
    public bool DontWalkAround { get; set; }
    public bool UseTreasureBoxes { get; set; }
    public bool UseEventNpcs { get; set; }
    public bool EquipBetterItems { get; set; }
    public bool SummonFlowers { get; set; }
    public bool UseRepairHammer { get; set; }
    public bool UseBerserkRegeneration { get; set; }
    public bool UseEnergyOfLife { get; set; }
    public bool UseEnergyOfLifeForBerserk { get; set; }
    public bool ReverseOnDeath { get; set; }
    public bool ReverseAfterReturn { get; set; }
    public bool UseSummonScrolls { get; set; }
    public bool WaitForStrongMonsters { get; set; }
    public bool UseSpeedDrugs { get; set; }
    public bool SpeedDrugsOnlyInScript { get; set; }
    public bool EnableCollisionDetection { get; set; }
    public bool NavigateAroundObstacles { get; set; }
    public bool NavigateToDrops { get; set; }
    public bool DisableSamarkand { get; set; }
    public bool DisableAlexandria { get; set; }
    public bool DisableGuideNpcs { get; set; }
    public bool IgnoreTeleportLevel { get; set; }
    public bool SkipTownScript { get; set; }
    public bool ContinueTownScript { get; set; }
    public bool ReturnWhenScriptCannotContinue { get; set; }
    public bool AvoidStatueOfJustice { get; set; }
    public int ScriptWalkDelayMs { get; set; } = 1000;
    public bool GoBackCoordinateWhenStuck { get; set; } = true;
    public int GoBackWhenStuckSeconds { get; set; } = 15;
    public bool ReturnWhenStuck { get; set; }
    public int ReturnWhenStuckSeconds { get; set; } = 90;
    public bool RideFellowPet { get; set; }
    public bool RemountInCaves { get; set; }
    public bool UseNpcTeleportForRecall { get; set; }
    public bool UseNpcTeleportForDeath { get; set; }
}

public sealed class TrainingAreaService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _storagePath;
    private readonly string _optionsPath;
    private readonly object _sync = new();

    public TrainingAreaService()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SilkroadBot", "training-areas.json"))
    {
    }

    public TrainingAreaService(string storagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storagePath);
        _storagePath = Path.GetFullPath(storagePath);
        _optionsPath = Path.Combine(Path.GetDirectoryName(_storagePath)!, "training-area-options.json");
    }

    public IReadOnlyList<TrainingArea> GetAreas()
    {
        lock (_sync)
            return Read().Select(Clone).ToArray();
    }

    public IReadOnlyList<TrainingArea> GetEligibleAreas(int characterLevel)
    {
        if (characterLevel is < 1 or > 140)
            throw new ArgumentOutOfRangeException(nameof(characterLevel), "Character level must be between 1 and 140.");

        lock (_sync)
        {
            return Read()
                .Where(area => area.IsEnabled && area.HasCoordinates)
                .Where(area => !area.MinimumLevel.HasValue || characterLevel >= area.MinimumLevel.Value)
                .Where(area => !area.MaximumLevel.HasValue || characterLevel <= area.MaximumLevel.Value)
                .Select(Clone)
                .ToArray();
        }
    }

    public TrainingArea SaveArea(TrainingArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        var name = area.Name?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 80)
            throw new ArgumentException("Area name must contain 1 to 80 characters.", nameof(area));
        if (area.Radius is < 1 or > 5000 || area.PickRadius is < 1 or > 5000)
            throw new ArgumentOutOfRangeException(nameof(area), "Radius and pick radius must be between 1 and 5000.");
        if (area.AreaType is not ("Radius" or "Polygon"))
            throw new ArgumentException("Area type must be Radius or Polygon.", nameof(area));
        if (area.MinimumLevel is < 1 or > 140 || area.MaximumLevel is < 1 or > 140 ||
            (area.MinimumLevel.HasValue && area.MaximumLevel.HasValue && area.MinimumLevel > area.MaximumLevel))
            throw new ArgumentException("Level conditions must be between 1 and 140 and minimum cannot exceed maximum.", nameof(area));
        if (area.HasCoordinates && (area.X is < -100000 or > 100000 || area.Y is < -100000 or > 100000))
            throw new ArgumentOutOfRangeException(nameof(area), "Coordinates are outside the supported range.");

        var polygonPoints = area.PolygonPoints ?? new List<TrainingAreaPoint>();
        if (polygonPoints.Any(point => point.X is < -100000 or > 100000 || point.Y is < -100000 or > 100000))
            throw new ArgumentOutOfRangeException(nameof(area), "Polygon coordinates are outside the supported range.");
        if (area.AreaType == "Polygon")
        {
            if (polygonPoints.Count < 3 || polygonPoints.Distinct().Count() < 3)
                throw new ArgumentException("A polygon training area requires at least three distinct points.", nameof(area));
            if (polygonPoints.Zip(polygonPoints.Skip(1).Append(polygonPoints[0]), (a, b) => a == b).Any(equal => equal))
                throw new ArgumentException("Consecutive polygon points cannot be identical.", nameof(area));
            long twiceArea = 0;
            for (var i = 0; i < polygonPoints.Count; i++)
            {
                var current = polygonPoints[i];
                var next = polygonPoints[(i + 1) % polygonPoints.Count];
                twiceArea += (long)current.X * next.Y - (long)next.X * current.Y;
            }
            if (twiceArea == 0)
                throw new ArgumentException("Polygon points must enclose a non-zero area.", nameof(area));
        }
        else if (polygonPoints.Count > 0)
        {
            throw new ArgumentException("Radius training areas cannot contain polygon points.", nameof(area));
        }

        lock (_sync)
        {
            var areas = Read();
            var existing = areas.FindIndex(x => x.Id == area.Id);
            if (existing >= 0 && areas.Where((_, i) => i != existing)
                    .Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A training area with this name already exists.");
            if (existing < 0 && areas.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A training area with this name already exists.");

            var saved = Clone(area);
            saved.Id = area.Id == Guid.Empty ? Guid.NewGuid() : area.Id;
            saved.Name = name;
            if (existing >= 0) areas[existing] = saved;
            else areas.Add(saved);
            Write(areas);
            return Clone(saved);
        }
    }

    public bool DeleteArea(Guid id)
    {
        lock (_sync)
        {
            var areas = Read();
            var removed = areas.RemoveAll(x => x.Id == id) > 0;
            if (removed) Write(areas);
            return removed;
        }
    }

    public TrainingAreaOptions GetOptions()
    {
        lock (_sync)
        {
            if (!File.Exists(_optionsPath)) return new TrainingAreaOptions();
            try
            {
                return JsonSerializer.Deserialize<TrainingAreaOptions>(File.ReadAllText(_optionsPath), JsonOptions)
                    ?? new TrainingAreaOptions();
            }
            catch (JsonException)
            {
                throw new InvalidDataException("Training options are invalid and were not overwritten: " + _optionsPath);
            }
        }
    }

    public void SaveOptions(TrainingAreaOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.ScriptWalkDelayMs is < 0 or > 60000 ||
            options.GoBackWhenStuckSeconds is < 1 or > 3600 ||
            options.ReturnWhenStuckSeconds is < 1 or > 3600)
            throw new ArgumentOutOfRangeException(nameof(options), "Script timing values are outside the supported range.");

        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_optionsPath)!);
            var temp = _optionsPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(options, JsonOptions));
            File.Move(temp, _optionsPath, true);
        }
    }

    private List<TrainingArea> Read()
    {
        if (!File.Exists(_storagePath)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<TrainingArea>>(File.ReadAllText(_storagePath), JsonOptions) ?? new();
        }
        catch (JsonException)
        {
            throw new InvalidDataException($"Training area data is invalid and was not overwritten: {_storagePath}");
        }
    }

    private void Write(List<TrainingArea> areas)
    {
        var directory = Path.GetDirectoryName(_storagePath)!;
        Directory.CreateDirectory(directory);
        var temp = _storagePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(areas, JsonOptions));
        File.Move(temp, _storagePath, true);
    }

    private static TrainingArea Clone(TrainingArea x) => new()
    {
        Id = x.Id, Name = x.Name, X = x.X, Y = x.Y, Z = x.Z,
        HasCoordinates = x.HasCoordinates, Radius = x.Radius, PickRadius = x.PickRadius,
        AreaType = x.AreaType, IsEnabled = x.IsEnabled, MinimumLevel = x.MinimumLevel,
        MaximumLevel = x.MaximumLevel, ScriptPath = x.ScriptPath,
        PolygonPoints = x.PolygonPoints?.ToList() ?? new List<TrainingAreaPoint>()
    };
}
