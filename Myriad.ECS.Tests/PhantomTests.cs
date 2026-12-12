using Myriad.ECS.Command;
using Myriad.ECS.Components;
using Myriad.ECS.IDs;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Tests;

[TestClass]
public class PhantomTests
{
    [TestMethod]
    public void CannotExplicitlyAttachPhantomBuffered()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);

        var eb = cmd.Create().Set(new TestPhantom0()).Set(new ComponentInt32(42));

        Assert.Throws<InvalidOperationException>(() =>
        {
            eb.Set(new Phantom());
        });
    }

    [TestMethod]
    public void CannotExplicitlyAttachPhantom()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);

        cmd.Create().Set(new TestPhantom0()).Set(new ComponentInt32(42));
        var e = cmd.Playback()[0];

        Assert.Throws<InvalidOperationException>(() =>
        {
            cmd.Set(e, new Phantom());
        });
    }

    [TestMethod]
    public void CannotExplicitlyRemovePhantom()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);

        cmd.Create().Set(new TestPhantom0()).Set(new ComponentInt32(42));
        var e = cmd.Playback()[0];

        // Delete it, so it becomes a phantom
        cmd.Delete(e);
        cmd.Playback().Dispose();

        Assert.Throws<InvalidOperationException>(() =>
        {
            cmd.Remove<Phantom>(e);
        });
    }

    [TestMethod]
    public void DeletePhantom()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new ComponentInt32(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());

        // Delete it
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());

        // Delete it again
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Entity should no longer exist at all
        Assert.IsFalse(e.Exists());
    }

    [TestMethod]
    public void CanRemoveNonPhantomComponents()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new TestPhantom1()).Set(new ComponentInt32(42)).Set(new ComponentFloat(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());

        // Delete it
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsTrue(e.HasComponent<ComponentInt32>());

        // Remove one of the non-phantom components
        cmd.Remove<ComponentInt32>(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsFalse(e.HasComponent<ComponentInt32>());
    }

    [TestMethod]
    public void AutoDeletePhantom()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new TestPhantom1()).Set(new ComponentInt32(42)).Set(new ComponentFloat(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());

        // Delete it
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsTrue(e.HasComponent<ComponentInt32>());

        // Remove one phantom component
        cmd.Remove<TestPhantom1>(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsFalse(e.HasComponent<TestPhantom1>());

        // Remove one more phantom component, this is the final one so it should be auto deleted.
        cmd.Remove<TestPhantom0>(e);
        cmd.Playback().Dispose();

        // Entity should no longer exist at all
        Assert.IsFalse(e.Exists());
    }

    [TestMethod]
    public void AddPhantomComponentAndDelete()
    {
        var w = new WorldBuilder().Build();

        // Create an entity without a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentFloat(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());

        // Add a phantom component and then delete it
        cmd.Set(e, new TestPhantom0());
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsTrue(e.HasComponent<ComponentFloat>());
    }

    [TestMethod]
    public void DeleteAndAddPhantomComponent()
    {
        var w = new WorldBuilder().Build();

        // Create an entity without a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentFloat(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());

        // Delete it and also add a phantom component
        cmd.Delete(e);
        cmd.Set(e, new TestPhantom0());
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.IsTrue(e.HasComponent<ComponentFloat>());
    }

    [TestMethod]
    public void DeleteExistingPhantomAndAddPhantomComponent()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new ComponentInt32(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Delete it, so it becomes a phantom
        cmd.Delete(e);
        cmd.Playback().Dispose();

        Assert.IsTrue(e.IsPhantom());

        // Now delete it again, while also adding *another* phantom component in the
        // same buffer. The entity is already a phantom, so deleting it must really
        // destroy it - adding another phantom component must not prevent that. This
        // matches the documented `Phantom` semantics ("If an entity with a `Phantom`
        // entity is destroyed, it will actually be destroyed") and the playback
        // ordering, where deletes are processed before structural changes: at the
        // point of deletion the pending phantom component has not been attached yet,
        // so the entity is just a phantom and must be destroyed. The pending set is
        // then discarded, exactly as it would be for any other dead entity.
        cmd.Set(e, new TestPhantom1());
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // The entity must be really destroyed, not left behind as a zombie phantom
        Assert.IsFalse(e.Exists());
        Assert.IsFalse(e.IsPhantom());
        Assert.IsFalse(e.IsAlive());
    }

    [TestMethod]
    public void DeleteEntityAfterRemovingPendingPhantomComponent()
    {
        var w = new WorldBuilder().Build();

        // Create an entity whose current archetype has no phantom components
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentInt32(42));
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        Assert.IsFalse(e.IsPhantom());

        // In the same buffer: add a phantom component, then cancel it by removing
        // it again, then delete the entity. At playback time the entity *is* in the
        // "maybe adding a phantom component" set, but its pending sets contain no
        // phantom component any more (it was removed), so `IsAddingPhantomComponent`
        // must fall through its foreach and hit the final `return false`. The delete
        // must therefore really destroy the entity rather than turn it into a phantom.
        cmd.Set(e, new ComponentFloat(1f));  // a pending, non-phantom component
        cmd.Set(e, new TestPhantom0());      // a pending phantom component
        cmd.Remove<TestPhantom0>(e);         // cancel the pending phantom component
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // The entity must be really deleted - the cancelled phantom component must
        // not have protected it.
        Assert.IsFalse(e.Exists());
        Assert.IsFalse(e.IsPhantom());
        Assert.IsFalse(e.IsAlive());
    }

    [TestMethod]
    public void SimultaneousRemoveAndDelete()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a phantom component
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentFloat(42)).Set(new TestPhantom0());
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Delete entity and remove phantom in one go
        cmd.Remove<TestPhantom0>(e);
        cmd.Delete(e);
        cmd.Playback().Dispose();

        Assert.IsFalse(e.IsAlive());
        Assert.IsFalse(e.Exists());
        Assert.IsFalse(e.IsPhantom());
    }

    [TestMethod]
    public void PhantomNotification()
    {
        var w = new WorldBuilder().Build();

        Assert.IsTrue(ComponentID<PhantomNotifier>.ID.IsPhantomNotifierComponent);
        Assert.IsFalse(ComponentID<PhantomNotifier>.ID.IsPhantomComponent);

        // Create an entity with a phantom component
        var list = new List<EntityId>();
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new TestPhantom1()).Set(new PhantomNotifier { CalledWith = list });
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());
        Assert.AreEqual(0, list.Count);

        // Triggering a migration, without becoming a phantom
        cmd.Set(e, new ComponentInt32());
        cmd.Playback().Dispose();

        // Is the entity valid and non-notified
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsAlive());
        Assert.AreEqual(0, list.Count);

        // Delete it
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity valid but no longer alive
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.AreEqual(1, list.Count);
        Assert.AreEqual(e.ID, list.Single());

        // Remove a component, triggering a migration
        cmd.Remove<TestPhantom1>(e);
        cmd.Playback().Dispose();

        // Check that it did not receive a second notification
        Assert.IsTrue(e.Exists());
        Assert.IsTrue(e.IsPhantom());
        Assert.AreEqual(1, list.Count);
        Assert.AreEqual(e.ID, list.Single());

        // Delete it again
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Entity should no longer exist at all
        Assert.IsFalse(e.Exists());
        Assert.AreEqual(1, list.Count);
        Assert.AreEqual(e.ID, list.Single());
    }

    [TestMethod]
    public void NoNotification()
    {
        var w = new WorldBuilder().Build();

        Assert.IsTrue(ComponentID<PhantomNotifier>.ID.IsPhantomNotifierComponent);
        Assert.IsFalse(ComponentID<PhantomNotifier>.ID.IsPhantomComponent);

        // Create an entity **without** a phantom component
        var list = new List<EntityId>();
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentInt32()).Set(new PhantomNotifier { CalledWith = list });
        var resolver = cmd.Playback();
        var e = eb.Resolve();
        resolver.Dispose();

        // Is the entity valid
        Assert.IsTrue(e.Exists());
        Assert.IsFalse(e.IsPhantom());
        Assert.AreEqual(0, list.Count);

        // Delete it
        cmd.Delete(e);
        cmd.Playback().Dispose();

        // Is the entity dead
        Assert.IsFalse(e.Exists());
        Assert.IsFalse(e.IsPhantom());
        Assert.AreEqual(0, list.Count);

        // Delete it again
        cmd.Delete(e);
        cmd.Playback().Dispose();
    }
}