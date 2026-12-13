using Myriad.ECS.Command;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Tests.Components;

[TestClass]
public class DisposableComponentTests
{
    [TestMethod]
    public void DoNotDisposeWhileAlive()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);
        cmd.Create().Set(new ComponentInt32(7)).Set(new TestDisposable(box));
        cmd.Playback().Dispose();

        cmd.Playback().Dispose();

        Assert.AreEqual(0, box.Value);
    }

    [TestMethod]
    public void DisposeWhenDead()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentInt32(7)).Set(new TestDisposable(box));
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // Delete entity
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // Check the entity was disposed
        Assert.AreEqual(1, box.Value);
        Assert.IsFalse(entity.IsPhantom());
        Assert.IsFalse(entity.IsAlive());
    }

    [TestMethod]
    public void CombinedPhantomDispose()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestDisposablePhantom(box));
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // Delete entity
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // Entity should be a phantom, so disposal should not yet have run
        Assert.AreEqual(0, box.Value);
        Assert.IsTrue(entity.IsPhantom());
        Assert.IsFalse(entity.IsAlive());

        // Delete it for real this time
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // Check the entity was disposed
        Assert.AreEqual(1, box.Value);
        Assert.IsFalse(entity.IsPhantom());
        Assert.IsFalse(entity.IsAlive());
    }

    [TestMethod]
    public void DisposeWhenRemoved()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new ComponentInt32(7)).Set(new TestDisposable(box));
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // Remove component
        cmd.Remove<TestDisposable>(entity);
        cmd.Playback().Dispose();

        // Check the component was disposed
        Assert.AreEqual(1, box.Value);
        Assert.IsFalse(entity.IsPhantom());
        Assert.IsTrue(entity.IsAlive());
    }

    [TestMethod]
    public void DisposeWhenWorldDisposed()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);
        cmd.Create().Set(new ComponentInt32(7)).Set(new TestDisposable(box));
        cmd.Create().Set(new TestDisposable(box));
        cmd.Create().Set(new Component0()).Set(new TestDisposable(box));
        cmd.Playback().Dispose();

        // Destroy world
        w.Dispose();

        // Check the component was disposed 3 times
        Assert.AreEqual(3, box.Value);
    }

    [TestMethod]
    public void DisposableMakesBufferedChanges()
    {
        var w = new WorldBuilder().Build();

        // Create an entity with a disposable test component. boxed integer will be incrmented every time it is disposed
        var box = new BoxedInt();
        var cmd = new CommandBuffer(w);

        // Create two entities. Entity b is setup to delet entity a when it is disposed
        var ab = cmd.Create().Set(new TestDisposable(box));
        var bb = cmd.Create().Set(new TestDisposableParent(), ab);
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        var b = bb.Resolve();
        resolver.Dispose();

        cmd.Delete(b);
        cmd.Playback().Dispose();

        Assert.IsFalse(a.IsAlive());
        Assert.IsFalse(b.IsAlive());
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferSetDeleteConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // Delete the entity
        cmd.Delete(entity);

        // Enqueue attachment of a disposal component... but that entity is already going to be deleted!
        cmd.Set(entity, new TestDisposable(box));

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // Ensure the component was disposed, even though it wasn't ever really even applied!
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferSetDoubleDeleteConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // Enqueue deletion of entity in one command buffer
        cmd.Delete(entity);

        // Setup a disposable in another buffer
        var cmd2 = new CommandBuffer(w);
        cmd2.Set(entity, new TestDisposable(box));

        // Delete entity
        cmd.Playback().Dispose();

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Execute the second buffer
        cmd2.Playback().Dispose();

        // Ensure the component was disposed, even though it wasn't ever really even applied!
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void NoDoubleDisposeWhenSetAndDeleteOnAlreadyDeadEntity()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // destroy the entity
        cmd.Delete(entity);
        cmd.Playback().Dispose();
        Assert.IsFalse(entity.IsAlive());

        // Set and Delete on the same buffer, for an already-dead entity
        cmd.Set(entity, new TestDisposable(box));
        cmd.Delete(entity);

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // The component was never applied, so it must be disposed exactly once
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void NoDoubleDisposeWhenSetAndDeleteOnPhantomEntity()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity with a phantom component
        var eb = cmd.Create().Set(new TestPhantom0());
        var resolver1 = cmd.Playback();
        var entity = eb.Resolve();
        resolver1.Dispose();

        // Disposable Set and Delete on the same buffer. The entity has phantom
        // components, so the delete turns it into a phantom and the pending Set
        // should be attached to the surviving phantom entity, not disposed yet.
        cmd.Set(entity, new TestDisposable(box));
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // The entity survived as a phantom, with the component attached and not disposed
        Assert.AreEqual(0, box.Value);
        Assert.IsTrue(entity.IsPhantom());
        Assert.IsTrue(entity.HasComponent<TestDisposable>());

        // Delete the phantom entity for real
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // The component should be disposed exactly once, when the entity is finally destroyed
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void DeleteThenSet_RealDelete()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity with no phantom components
        var eb = cmd.Create().Set(new ComponentInt32(7));
        var resolver1 = cmd.Playback();
        var entity = eb.Resolve();
        resolver1.Dispose();

        // Delete the entity, then enqueue a set for the same entity. The delete
        // must really delete (no phantom components), so the pending set is
        // silently discarded and its value disposed exactly once.
        cmd.Delete(entity);
        cmd.Set(entity, new TestDisposable(box));

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // The entity must be dead and the never-applied value disposed exactly once
        Assert.IsFalse(entity.Exists());
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void DeleteThenSet_BecomesPhantom()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity with a phantom component (not yet a phantom itself)
        var eb = cmd.Create().Set(new TestPhantom0());
        var resolver1 = cmd.Playback();
        var entity = eb.Resolve();
        resolver1.Dispose();

        // Delete the entity, then enqueue a set for the same entity. The entity
        // has phantom components, so the delete turns it into a phantom and the
        // pending set is attached to the surviving phantom entity, not disposed.
        cmd.Delete(entity);
        cmd.Set(entity, new TestDisposable(box));

        // Execute the buffer
        cmd.Playback().Dispose();

        // The entity must survive as a phantom, carrying the new component
        Assert.IsTrue(entity.IsPhantom());
        Assert.IsTrue(entity.HasComponent<TestDisposable>());

        // The value must not be disposed while the entity is a phantom
        Assert.AreEqual(0, box.Value);
    }

    [TestMethod]
    public void NoDoubleDisposeWhenSetRemoveAllPhantomComponentsAndDelete()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity with two phantom components (not yet a phantom)
        var eb = cmd.Create().Set(new TestPhantom0()).Set(new TestPhantom1());
        var resolver1 = cmd.Playback();
        var entity = eb.Resolve();
        resolver1.Dispose();

        // In one buffer: set a disposable, remove both phantom components, and delete.
        // Removing the last phantom component means the entity is auto-deleted rather
        // than becoming a phantom, so the pending disposable is never applied to the
        // entity - but it must still be disposed.
        cmd.Set(entity, new TestDisposable(box));
        cmd.Remove<TestPhantom0>(entity);
        cmd.Remove<TestPhantom1>(entity);
        cmd.Delete(entity);
        cmd.Playback().Dispose();

        // Entity is fully destroyed
        Assert.IsFalse(entity.Exists());

        // The pending disposable must be disposed exactly once
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferSetSetConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box1 = new BoxedInt();
        var box2 = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // Enqueue attachment of a disposal component, twice
        cmd.Set(entity, new TestDisposable(box1));
        cmd.Set(entity, new TestDisposable(box2));

        // Nothing has been disposed yet
        Assert.AreEqual(0, box1.Value);
        Assert.AreEqual(0, box2.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // Ensure the first one was disposed
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(0, box2.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferSetRemoveConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // Attach a disposable component, then remove it again, both in the same buffer.
        // The value is never applied to the entity, so it must still be disposed.
        cmd.Set(entity, new TestDisposable(box));
        cmd.Remove<TestDisposable>(entity);

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // Ensure the component was disposed, even though it was never really even applied!
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void DoubleDisposeAfterSetRemoveAndClear()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();
        var resolver1 = cmd.Playback();
        var entity = be.Resolve();
        resolver1.Dispose();

        // Attach a disposable component, then remove it again, both in the same buffer.
        // The value is never applied to the entity, so it must still be disposed... exactly once.
        cmd.Set(entity, new TestDisposable(box));
        cmd.Remove<TestDisposable>(entity);

        // Nothing has been disposed yet
        Assert.AreEqual(0, box.Value);

        // Clear the buffer instead of playing it back
        cmd.Clear();

        // Ensure the component was disposed exactly once!
        Assert.AreEqual(1, box.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferBufferedSetSetConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box1 = new BoxedInt();
        var box2 = new BoxedInt();

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();

        // Enqueue attachment of a disposal component, twice. To an entity that doesn't exist yet.
        be.Set(new TestDisposable(box1));
        be.Set(new TestDisposable(box2), CommandBuffer.DuplicateSet.Overwrite);

        // Nothing has been disposed yet
        Assert.AreEqual(0, box1.Value);
        Assert.AreEqual(0, box2.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // Ensure the first one was disposed
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(0, box2.Value);
    }

    [TestMethod]
    public void LeakFromCommandBufferBufferedSetSetDiscardConflict()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box1 = new BoxedInt { ID = "box1" };
        var box2 = new BoxedInt { ID = "box2" };

        var cmd = new CommandBuffer(w);

        // Create an entity
        var be = cmd.Create();

        // Enqueue attachment of a disposal component, twice. To an entity that doesn't exist yet.
        // The second one will be discarded because there's already one attached to the entity
        be.Set(new TestDisposable(box1));
        be.Set(new TestDisposable(box2), CommandBuffer.DuplicateSet.Discard);

        // Nothing has been disposed yet
        Assert.AreEqual(0, box1.Value);
        Assert.AreEqual(0, box2.Value);

        // Execute the buffer
        cmd.Playback().Dispose();

        // Ensure the second one was disposed
        Assert.AreEqual(0, box1.Value);
        Assert.AreEqual(1, box2.Value);
    }

    [TestMethod]
    public void OverwriteExistingDisposableOnEntityDisposesOldValue()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box1 = new BoxedInt();
        var box2 = new BoxedInt();

        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestDisposable(box1));
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // Overwrite the disposable component on the live entity. The entity already
        // has this component, so no structural change occurs and the setter is
        // written directly into the chunk.
        cmd.Set(entity, new TestDisposable(box2));
        cmd.Playback().Dispose();

        // The overwritten value must be disposed, the new value must still be alive
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(0, box2.Value);

        // When the entity is finally destroyed the new value is disposed exactly once
        cmd.Delete(entity);
        cmd.Playback().Dispose();
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(1, box2.Value);
    }

    [TestMethod]
    public void OverwriteExistingDisposableOnEntityWhileAddingComponentDisposesOldValue()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var box1 = new BoxedInt();
        var box2 = new BoxedInt();

        var cmd = new CommandBuffer(w);
        var eb = cmd.Create().Set(new TestDisposable(box1));
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // Overwrite the disposable and add a new component in the same buffer. The new
        // component forces the entity to migrate to a new archetype, but the disposable
        // is overwritten in place at the destination.
        cmd.Set(entity, new TestDisposable(box2));
        cmd.Set(entity, new ComponentInt32(42));
        cmd.Playback().Dispose();

        // The overwritten value must be disposed, the new value must still be alive
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(0, box2.Value);

        // When the entity is finally destroyed the new value is disposed exactly once
        cmd.Delete(entity);
        cmd.Playback().Dispose();
        Assert.AreEqual(1, box1.Value);
        Assert.AreEqual(1, box2.Value);
    }

    [TestMethod]
    public void OverwriteDisposableViaQueryDisposesOldValues()
    {
        var w = new WorldBuilder().Build();

        // boxed int will be incremented when dispose happens
        var oldBox = new BoxedInt();
        var newBox = new BoxedInt();

        // Create 3 entities, all with old box attached
        var cmd = new CommandBuffer(w);
        var ebs = new List<CommandBuffer.BufferedEntity>(3);
        for (var i = 0; i < 3; i++)
            ebs.Add(cmd.Create().Set(new TestDisposable(oldBox)));
        using var resolver = cmd.Playback();
        var entities = ebs.Select(e => e.Resolve()).ToArray();

        // Bulk overwrite replaces the disposable on every matching entity
        Assert.AreEqual(3, w.Overwrite(new TestDisposable(newBox)));

        // Every overwritten value must be disposed, none of the new values yet
        Assert.AreEqual(3, oldBox.Value);
        Assert.AreEqual(0, newBox.Value);

        // When the entities are destroyed the new values are disposed exactly once each
        foreach (var entity in entities)
            cmd.Delete(entity);
        cmd.Playback().Dispose();
        Assert.AreEqual(3, oldBox.Value);
        Assert.AreEqual(3, newBox.Value);
    }
}