using Myriad.ECS.Command;
using Myriad.ECS.Components;
using Myriad.ECS.Queries;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Tests;

/// <summary>
/// Regression tests for cross-world validation in <see cref="CommandBuffer"/>.
/// </summary>
/// <remarks>
/// <para>
/// Entity IDs are scoped per world: two fresh worlds both allocate <c>1v1</c>, <c>2v1</c>, and so on.
/// If an <see cref="Entity"/> from world B is passed to a <see cref="CommandBuffer"/> for world A, the
/// buffer only keeps the bare <see cref="EntityId"/> and resolves it against world A at playback time.
/// The operation is then either silently dropped (when world A has no entity with that ID/version), or -
/// worse - silently applied to an unrelated entity in world A which happens to share the same ID and
/// version. Neither outcome is acceptable; the operation must be rejected when it is enqueued.
/// </para>
/// <para>
/// <see cref="CommandBuffer.Delete(QueryDescription)"/> already rejects queries from another world with
/// an <see cref="ArgumentException"/>. These tests require the entity-based overloads to behave the same
/// way. Note that <see cref="CommandBuffer.Delete(EntityId)"/> and
/// <see cref="CommandBuffer.Delete(List{EntityId})"/> cannot be validated (an <see cref="EntityId"/>
/// carries no world) and are deliberately not covered here.
/// </para>
/// </remarks>
[TestClass]
public class CommandBufferCrossWorldTests
{
    /// <summary>
    /// Create an entity with no components in the given world
    /// </summary>
    private static Entity CreateEntity(World world)
    {
        var cmd = new CommandBuffer(world);
        cmd.Create();
        using var resolver = cmd.Playback();
        return resolver[0];
    }

    /// <summary>
    /// Create an entity with a single component in the given world
    /// </summary>
    private static Entity CreateEntity<T>(World world, T component)
        where T : IComponent
    {
        var cmd = new CommandBuffer(world);
        cmd.Create().Set(component);
        using var resolver = cmd.Playback();
        return resolver[0];
    }

    [TestMethod]
    public void SetWithEntityFromAnotherWorldThrows()
    {
        // Both worlds are fresh, so the first entity in each is allocated the same
        // EntityId (1v1). The operation must be rejected rather than silently mutating
        // the unrelated entity in world A which shares that ID.
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Set(eB, new ComponentFloat(1f)));

        // A rejected operation must not leave any state behind in the buffer
        using var resolver = cmd.Playback();
        Assert.IsFalse(eA.HasComponent<ComponentFloat>());
    }

    [TestMethod]
    public void SetWithEntityFromAnotherWorldWithNoMatchThrows()
    {
        // World B has one more entity than world A, so the entity passed below has no
        // counterpart in world A at all. Today this is silently dropped at playback
        // time; it must be rejected when enqueued, exactly like the matching-ID case.
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        CreateEntity(worldA);              // 1v1 in A
        CreateEntity(worldB);              // 1v1 in B
        var eB2 = CreateEntity(worldB);    // 2v1 in B - no counterpart in A

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Set(eB2, new ComponentFloat(1f)));
    }

    [TestMethod]
    public void SetRelationWithTargetFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        // The entity being modified comes from world B
        Assert.Throws<ArgumentException>(() => cmd.Set(eB, new Relational1(), eA));
    }

    [TestMethod]
    public void SetRelationWithRelationFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        // The relation target comes from world B
        Assert.Throws<ArgumentException>(() => cmd.Set(eA, new Relational1(), eB));
    }

    [TestMethod]
    public void SetBufferedRelationWithEntityFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);
        var bufferedTarget = cmd.Create();

        // The entity being modified comes from world B, while the relation target
        // is a BufferedEntity created in world A's buffer
        Assert.Throws<ArgumentException>(() => cmd.Set(eB, new Relational1(), bufferedTarget));
    }

    [TestMethod]
    public void BufferedEntitySetRelationWithRelationFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);
        var eb = cmd.Create();

        // The relation target comes from world B
        Assert.Throws<ArgumentException>(() => eb.Set(new Relational1(), eB));
    }

    [TestMethod]
    public void RemoveWithEntityFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA, new ComponentFloat(1f));
        var eB = CreateEntity(worldB, new ComponentFloat(2f));

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Remove<ComponentFloat>(eB));

        // A rejected operation must not leave any state behind in the buffer
        using var resolver = cmd.Playback();
        Assert.AreEqual(1f, eA.GetComponentRef<ComponentFloat>().Value);
    }

    [TestMethod]
    public void DeleteWithEntityFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Delete(eB));

        // A rejected operation must not delete anything in world A
        using var resolver = cmd.Playback();
        Assert.IsTrue(eA.Exists());

        // ...nor in world B
        Assert.IsTrue(eB.Exists());
    }

    [TestMethod]
    public void DeleteWithEntitiesFromAnotherWorldThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Delete(new List<Entity> { eB }));

        // A rejected operation must not delete anything in world A
        using var resolver = cmd.Playback();
        Assert.IsTrue(eA.Exists());
    }

    [TestMethod]
    public void DeleteWithEntitiesFromMixedWorldsThrows()
    {
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var eA = CreateEntity(worldA);
        var eB = CreateEntity(worldB);

        var cmd = new CommandBuffer(worldA);

        // A list containing even a single entity from a foreign world must be rejected
        Assert.Throws<ArgumentException>(() => cmd.Delete(new List<Entity> { eA, eB }));
    }

    [TestMethod]
    public void DeleteQueryFromAnotherWorldThrows()
    {
        // Control test - this guard already exists today in
        // CommandBuffer.Delete(QueryDescription). The entity-based overloads above
        // must be brought in line with this behaviour.
        var worldA = new WorldBuilder().Build();
        var worldB = new WorldBuilder().Build();

        var query = new QueryBuilder().Include<ComponentFloat>().Build(worldB);

        var cmd = new CommandBuffer(worldA);

        Assert.Throws<ArgumentException>(() => cmd.Delete(query));
    }
}