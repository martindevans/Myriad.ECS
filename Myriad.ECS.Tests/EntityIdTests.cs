using Myriad.ECS.Command;
using Myriad.ECS.IDs;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Tests;

[TestClass]
public class EntityIdTests
{
    [TestMethod]
    public void GetComponentRef_ReturnsExistingComponent()
    {
        var w = new WorldBuilder().Build();
        var b = new CommandBuffer(w);

        var e = b.Create().Set(new ComponentInt16(7));
        using var resolver = b.Playback();
        var entity = e.Resolve();

        ref var c = ref entity.ID.GetComponentRef<ComponentInt16>(w);
        Assert.AreEqual(7, c.Value);
    }

    [TestMethod]
    public void GetComponentRef_WritesThrough()
    {
        var w = new WorldBuilder().Build();
        var b = new CommandBuffer(w);

        var e = b.Create().Set(new ComponentInt16(7));
        using var resolver = b.Playback();
        var entity = e.Resolve();

        ref var c = ref entity.ID.GetComponentRef<ComponentInt16>(w);
        c.Value = 42;

        // The ref must point at the actual component storage
        Assert.AreEqual(42, entity.GetComponentRef<ComponentInt16>().Value);

        // ...and writing through the entity is visible via the id
        entity.GetComponentRef<ComponentInt16>().Value = -1;
        Assert.AreEqual(-1, entity.ID.GetComponentRef<ComponentInt16>(w).Value);
    }

    [TestMethod]
    public void GetComponentRef_EntitiesAreIndependent()
    {
        var w = new WorldBuilder().Build();
        var b = new CommandBuffer(w);

        var e1 = b.Create().Set(new ComponentInt16(1));
        var e2 = b.Create().Set(new ComponentInt16(2));
        using var resolver = b.Playback();
        var entity1 = e1.Resolve();
        var entity2 = e2.Resolve();

        ref var c1 = ref entity1.ID.GetComponentRef<ComponentInt16>(w);
        c1.Value = 10;

        Assert.AreEqual(10, entity1.ID.GetComponentRef<ComponentInt16>(w).Value);
        Assert.AreEqual(2, entity2.ID.GetComponentRef<ComponentInt16>(w).Value);
    }

    [TestMethod]
    public void GetComponentRef_MissingComponent_Throws()
    {
        var w = new WorldBuilder().Build();
        var b = new CommandBuffer(w);

        var e = b.Create().Set(new ComponentInt16(7));
        using var resolver = b.Playback();
        var entity = e.Resolve();

        Assert.Throws<IndexOutOfRangeException>(() =>
        {
            // ReSharper disable once UnusedVariable
            var c = entity.ID.GetComponentRef<ComponentInt32>(w);
        });
    }

    [TestMethod]
    public void GetComponentRef_DeadEntity_Throws()
    {
        var w = new WorldBuilder().Build();
        var b = new CommandBuffer(w);

        var e = b.Create().Set(new ComponentInt16(7));
        var resolver = b.Playback();
        var entity = e.Resolve();
        resolver.Dispose();

        b.Delete(entity);
        b.Playback().Dispose();

        Assert.Throws<ArgumentException>(() =>
        {
            // ReSharper disable once UnusedVariable
            var c = entity.ID.GetComponentRef<ComponentInt16>(w);
        });
    }
}