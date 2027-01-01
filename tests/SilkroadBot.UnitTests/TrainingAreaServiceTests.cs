using SilkroadBot.Application.Training;

namespace SilkroadBot.UnitTests;

public sealed class TrainingAreaServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "xBot-training-tests", Guid.NewGuid().ToString("N"));
    private string StoragePath => Path.Combine(_directory, "training-areas.json");

    [Fact]
    public void GetAreas_WhenNoFileExists_ReturnsEmpty()
    {
        Assert.Empty(new TrainingAreaService(StoragePath).GetAreas());
    }

    [Fact]
    public void SaveArea_PersistsAndReloadsArea()
    {
        var service = new TrainingAreaService(StoragePath);
        var saved = service.SaveArea(new TrainingArea { Name = "Hotan Spot", X = -100, Y = 250, Z = 10, HasCoordinates = true });

        var loaded = Assert.Single(new TrainingAreaService(StoragePath).GetAreas());
        Assert.Equal(saved.Id, loaded.Id);
        Assert.Equal("Hotan Spot", loaded.Name);
        Assert.Equal(-100, loaded.X);
        Assert.True(loaded.HasCoordinates);
    }

    [Fact]
    public void SaveArea_PersistsPolygonPoints()
    {
        var service = new TrainingAreaService(StoragePath);
        service.SaveArea(new TrainingArea
        {
            Name = "Polygon Spot",
            AreaType = "Polygon",
            PolygonPoints = new List<TrainingAreaPoint>
            {
                new(10, 10), new(100, 10), new(100, 100), new(10, 100)
            }
        });

        var loaded = Assert.Single(new TrainingAreaService(StoragePath).GetAreas());
        Assert.Equal("Polygon", loaded.AreaType);
        Assert.Equal(4, loaded.PolygonPoints.Count);
        Assert.Equal(new TrainingAreaPoint(100, 100), loaded.PolygonPoints[2]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void SaveArea_RejectsPolygonWithTooFewPoints(int pointCount)
    {
        var points = new List<TrainingAreaPoint>
        {
            new(0, 0), new(10, 0)
        }.Take(pointCount).ToList();

        var service = new TrainingAreaService(StoragePath);
        Assert.Throws<ArgumentException>(() => service.SaveArea(new TrainingArea
        {
            Name = "Invalid Polygon",
            AreaType = "Polygon",
            PolygonPoints = points
        }));
    }

    [Fact]
    public void SaveArea_RejectsCollinearPolygonPoints()
    {
        var service = new TrainingAreaService(StoragePath);
        Assert.Throws<ArgumentException>(() => service.SaveArea(new TrainingArea
        {
            Name = "Flat Polygon",
            AreaType = "Polygon",
            PolygonPoints = new List<TrainingAreaPoint> { new(0, 0), new(10, 10), new(20, 20) }
        }));
    }

    [Fact]
    public void ContainsPosition_RadiusIncludesBoundaryAndExcludesOutside()
    {
        var area = new TrainingArea { HasCoordinates = true, X = 100, Y = 100, Radius = 50 };

        Assert.True(TrainingAreaGeometry.ContainsPosition(area, 100, 100));
        Assert.True(TrainingAreaGeometry.ContainsPosition(area, 150, 100));
        Assert.False(TrainingAreaGeometry.ContainsPosition(area, 151, 100));
    }

    [Fact]
    public void ContainsPosition_PolygonIncludesInteriorAndBoundary()
    {
        var area = new TrainingArea
        {
            HasCoordinates = true,
            AreaType = "Polygon",
            PolygonPoints = new List<TrainingAreaPoint>
            {
                new(10, 10), new(100, 10), new(100, 100), new(10, 100)
            }
        };

        Assert.True(TrainingAreaGeometry.ContainsPosition(area, 50, 50));
        Assert.True(TrainingAreaGeometry.ContainsPosition(area, 10, 50));
        Assert.False(TrainingAreaGeometry.ContainsPosition(area, 150, 50));
    }

    [Fact]
    public void ContainsPosition_ReturnsFalseWhenCoordinatesAreUnavailable()
    {
        var area = new TrainingArea { HasCoordinates = false, Radius = 100 };

        Assert.False(TrainingAreaGeometry.ContainsPosition(area, 0, 0));
    }

    [Fact]
    public void SelectBestArea_PrefersAreaContainingCurrentPosition()
    {
        var areas = new[]
        {
            new TrainingArea { Name = "Nearby but outside", HasCoordinates = true, X = 110, Y = 50, Radius = 5 },
            new TrainingArea { Name = "Current area", HasCoordinates = true, X = 50, Y = 50, Radius = 20 }
        };

        var selected = TrainingAreaSelector.SelectBestArea(areas, 30, 50, 50);

        Assert.NotNull(selected);
        Assert.Equal("Current area", selected.Name);
    }

    [Fact]
    public void SelectBestArea_WhenOutsideAllAreas_SelectsNearestEligibleArea()
    {
        var areas = new[]
        {
            new TrainingArea { Name = "Far", HasCoordinates = true, X = 500, Y = 500, Radius = 20 },
            new TrainingArea { Name = "Near", HasCoordinates = true, X = 120, Y = 100, Radius = 20 }
        };

        var selected = TrainingAreaSelector.SelectBestArea(areas, 30, 100, 100);

        Assert.NotNull(selected);
        Assert.Equal("Near", selected.Name);
    }

    [Fact]
    public void SelectBestArea_ExcludesDisabledAndLevelIneligibleAreas()
    {
        var areas = new[]
        {
            new TrainingArea { Name = "Disabled", HasCoordinates = true, X = 0, Y = 0, IsEnabled = false },
            new TrainingArea { Name = "Wrong level", HasCoordinates = true, X = 0, Y = 0, MinimumLevel = 50 },
            new TrainingArea { Name = "Valid", HasCoordinates = true, X = 300, Y = 300 }
        };

        var selected = TrainingAreaSelector.SelectBestArea(areas, 30, 0, 0);

        Assert.NotNull(selected);
        Assert.Equal("Valid", selected.Name);
    }

    [Fact]
    public void SelectBestArea_ReturnsNullWhenNoAreaIsEligible()
    {
        var selected = TrainingAreaSelector.SelectBestArea(
            new[] { new TrainingArea { Name = "No coordinates" } }, 30, 0, 0);

        Assert.Null(selected);
    }

    [Fact]
    public void SaveArea_UpdatesExistingArea()
    {
        var service = new TrainingAreaService(StoragePath);
        var saved = service.SaveArea(new TrainingArea { Name = "Spot A" });
        saved.Radius = 120;
        service.SaveArea(saved);
        var loaded = Assert.Single(service.GetAreas());
        Assert.Equal(120, loaded.Radius);
    }

    [Fact]
    public void SaveArea_RejectsDuplicateNamesIgnoringCase()
    {
        var service = new TrainingAreaService(StoragePath);
        service.SaveArea(new TrainingArea { Name = "Spot A" });
        Assert.Throws<InvalidOperationException>(() => service.SaveArea(new TrainingArea { Name = "spot a" }));
    }

    [Fact]
    public void SaveArea_RejectsInvalidRadiusAndLevelRange()
    {
        var service = new TrainingAreaService(StoragePath);
        Assert.Throws<ArgumentOutOfRangeException>(() => service.SaveArea(new TrainingArea { Name = "Bad", Radius = 0 }));
        Assert.Throws<ArgumentException>(() => service.SaveArea(new TrainingArea { Name = "Bad", MinimumLevel = 80, MaximumLevel = 20 }));
    }

    [Fact]
    public void DeleteArea_RemovesOnlyRequestedArea()
    {
        var service = new TrainingAreaService(StoragePath);
        var first = service.SaveArea(new TrainingArea { Name = "First" });
        service.SaveArea(new TrainingArea { Name = "Second" });
        Assert.True(service.DeleteArea(first.Id));
        Assert.False(service.DeleteArea(first.Id));
        Assert.Equal("Second", Assert.Single(service.GetAreas()).Name);
    }

    [Fact]
    public void SaveOptions_PersistsAndReloadsAllSettings()
    {
        var service = new TrainingAreaService(StoragePath);
        service.SaveOptions(new TrainingAreaOptions
        {
            DontWalkAround = true,
            EnableCollisionDetection = true,
            ScriptWalkDelayMs = 1500,
            ReturnWhenStuckSeconds = 120
        });

        var loaded = new TrainingAreaService(StoragePath).GetOptions();
        Assert.True(loaded.DontWalkAround);
        Assert.True(loaded.EnableCollisionDetection);
        Assert.Equal(1500, loaded.ScriptWalkDelayMs);
        Assert.Equal(120, loaded.ReturnWhenStuckSeconds);
    }

    [Fact]
    public void SaveOptions_RejectsInvalidTiming()
    {
        var service = new TrainingAreaService(StoragePath);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            service.SaveOptions(new TrainingAreaOptions { ScriptWalkDelayMs = 70000 }));
    }

    [Fact]
    public void MalformedFile_IsNotOverwritten()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(StoragePath, "{ broken");
        var service = new TrainingAreaService(StoragePath);
        Assert.Throws<InvalidDataException>(() => service.GetAreas());
        Assert.Equal("{ broken", File.ReadAllText(StoragePath));
    }

    [Fact]
    public void GetEligibleAreas_FiltersDisabledMissingCoordinatesAndLevelMismatch()
    {
        var service = new TrainingAreaService(StoragePath);
        service.SaveArea(new TrainingArea
        {
            Name = "Eligible",
            HasCoordinates = true,
            MinimumLevel = 20,
            MaximumLevel = 40
        });
        service.SaveArea(new TrainingArea
        {
            Name = "Too low",
            HasCoordinates = true,
            MinimumLevel = 41
        });
        service.SaveArea(new TrainingArea
        {
            Name = "Disabled",
            HasCoordinates = true,
            IsEnabled = false
        });
        service.SaveArea(new TrainingArea
        {
            Name = "No coordinates",
            HasCoordinates = false
        });

        var eligible = Assert.Single(service.GetEligibleAreas(30));

        Assert.Equal("Eligible", eligible.Name);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(141)]
    public void GetEligibleAreas_RejectsInvalidCharacterLevel(int level)
    {
        var service = new TrainingAreaService(StoragePath);

        Assert.Throws<ArgumentOutOfRangeException>(() => service.GetEligibleAreas(level));
    }

    [Fact]
    public void TrainingDecision_WaitsWhenTelemetryIsUnavailable()
    {
        var decision = TrainingDecisionEngine.Evaluate(
            Array.Empty<TrainingArea>(),
            new CharacterTelemetry(false, null, null, null));

        Assert.Equal(TrainingDecisionStatus.WaitingForTelemetry, decision.Status);
        Assert.False(decision.CanStartTraining);
        Assert.Null(decision.SelectedArea);
    }

    [Fact]
    public void TrainingDecision_RejectsInvalidCharacterLevel()
    {
        var decision = TrainingDecisionEngine.Evaluate(
            Array.Empty<TrainingArea>(),
            new CharacterTelemetry(true, 0, 10, 10));

        Assert.Equal(TrainingDecisionStatus.InvalidTelemetry, decision.Status);
        Assert.False(decision.CanStartTraining);
    }

    [Fact]
    public void TrainingDecision_ReportsNoEligibleArea()
    {
        var decision = TrainingDecisionEngine.Evaluate(
            new[] { new TrainingArea { Name = "Disabled", HasCoordinates = true, IsEnabled = false } },
            new CharacterTelemetry(true, 20, 10, 10));

        Assert.Equal(TrainingDecisionStatus.NoEligibleArea, decision.Status);
        Assert.Null(decision.SelectedArea);
    }

    [Fact]
    public void TrainingDecision_AllowsTrainingOnlyWhenInsideSelectedArea()
    {
        var area = new TrainingArea
        {
            Name = "Hotan Spot",
            HasCoordinates = true,
            X = 100,
            Y = 100,
            Radius = 30
        };

        var inside = TrainingDecisionEngine.Evaluate(
            new[] { area }, new CharacterTelemetry(true, 30, 110, 100));
        var outside = TrainingDecisionEngine.Evaluate(
            new[] { area }, new CharacterTelemetry(true, 30, 200, 100));

        Assert.Equal(TrainingDecisionStatus.InsideSelectedArea, inside.Status);
        Assert.True(inside.CanStartTraining);
        Assert.Equal("Hotan Spot", inside.SelectedArea?.Name);

        Assert.Equal(TrainingDecisionStatus.OutsideSelectedArea, outside.Status);
        Assert.False(outside.CanStartTraining);
        Assert.Equal("Hotan Spot", outside.SelectedArea?.Name);
    }

    [Fact]
    public void TrainingDecision_WaitsWhenAnyRequiredTelemetryFieldIsMissing()
    {
        var decision = TrainingDecisionEngine.Evaluate(
            Array.Empty<TrainingArea>(),
            new CharacterTelemetry(true, 20, null, 10));

        Assert.Equal(TrainingDecisionStatus.WaitingForTelemetry, decision.Status);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
