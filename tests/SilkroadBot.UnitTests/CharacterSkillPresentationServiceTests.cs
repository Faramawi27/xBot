using SilkroadBot.Application.Skills;

namespace SilkroadBot.UnitTests;

public sealed class CharacterSkillPresentationServiceTests
{
    [Fact]
    public void GetCurrent_EnrichesOnlyObservedSessionSkills()
    {
        var state = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        var service = new CharacterSkillPresentationService(
            state, catalogStore, new CharacterSkillSnapshotEnricher());
        var sessionId = Guid.NewGuid();
        state.Publish(sessionId, new CharacterSkillSnapshot(
            "TestChar",
            [new CharacterSkill(10, 5), new CharacterSkill(99, 1)],
            DateTimeOffset.UnixEpoch));
        Assert.True(SkillReferenceCatalog.TryCreate(
            [
                new SkillReferenceMetadata(10, "Fire Bolt", "fire.ddj"),
                new SkillReferenceMetadata(20, "Not Learned", "not_learned.ddj")
            ],
            out var catalog,
            out var error), error);
        catalogStore.Publish(catalog!);

        var result = service.GetCurrent(sessionId);

        Assert.NotNull(result);
        Assert.Equal(2, result.Skills.Count);
        Assert.Equal("Fire Bolt", result.Skills.Single(skill => skill.SkillId == 10).Name);
        Assert.Null(result.Skills.Single(skill => skill.SkillId == 99).Name);
        Assert.DoesNotContain(result.Skills, skill => skill.SkillId == 20);
    }

    [Fact]
    public void CatalogChange_NotifiesConsumersWithRefreshedEnrichedSnapshot()
    {
        var state = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        var service = new CharacterSkillPresentationService(
            state, catalogStore, new CharacterSkillSnapshotEnricher());
        var sessionId = Guid.NewGuid();
        CharacterSkillSnapshot? notified = null;
        service.SnapshotChanged += (id, snapshot) =>
        {
            Assert.Equal(sessionId, id);
            notified = snapshot;
        };
        state.Publish(sessionId, new CharacterSkillSnapshot(
            "TestChar", [new CharacterSkill(10, 2)], DateTimeOffset.UnixEpoch));
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(10, "Ice Bolt", "ice.ddj")],
            out var catalog,
            out var error), error);

        catalogStore.Publish(catalog!);

        Assert.NotNull(notified);
        Assert.Equal("Ice Bolt", Assert.Single(notified.Skills).Name);
    }

    [Fact]
    public void StateChange_NotifiesConsumersWithEnrichedSnapshot()
    {
        var state = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        Assert.True(SkillReferenceCatalog.TryCreate(
            [new SkillReferenceMetadata(10, "Fire Bolt", "fire.ddj")],
            out var catalog,
            out var error), error);
        catalogStore.Publish(catalog!);
        var service = new CharacterSkillPresentationService(
            state, catalogStore, new CharacterSkillSnapshotEnricher());
        var sessionId = Guid.NewGuid();
        CharacterSkillSnapshot? notified = null;
        service.SnapshotChanged += (_, snapshot) => notified = snapshot;

        state.Publish(sessionId, new CharacterSkillSnapshot(
            "TestChar", [new CharacterSkill(10, 3)], DateTimeOffset.UnixEpoch));

        Assert.NotNull(notified);
        Assert.Equal("Fire Bolt", Assert.Single(notified.Skills).Name);
    }

    [Fact]
    public void ClearingSession_NotifiesConsumersWithNullSnapshot()
    {
        var state = new CharacterSkillStateStore();
        var catalogStore = new SkillReferenceCatalogStore();
        var service = new CharacterSkillPresentationService(
            state, catalogStore, new CharacterSkillSnapshotEnricher());
        var sessionId = Guid.NewGuid();
        CharacterSkillSnapshot? notified = new CharacterSkillSnapshot(
            "Initial", [], DateTimeOffset.UnixEpoch);
        service.SnapshotChanged += (_, snapshot) => notified = snapshot;
        state.Publish(sessionId, new CharacterSkillSnapshot(
            "TestChar", [new CharacterSkill(10, 1)], DateTimeOffset.UnixEpoch));

        state.Clear(sessionId);

        Assert.Null(notified);
    }

    [Fact]
    public void GetCurrent_ReturnsNullForUnknownSession()
    {
        var service = new CharacterSkillPresentationService(
            new CharacterSkillStateStore(),
            new SkillReferenceCatalogStore(),
            new CharacterSkillSnapshotEnricher());

        Assert.Null(service.GetCurrent(Guid.NewGuid()));
    }
}
