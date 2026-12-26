using Myriad.ECS.Collections;
using Myriad.ECS.Command;
using Myriad.ECS.Components;
using Myriad.ECS.IDs;
using Myriad.ECS.Queries;
using Myriad.ECS.Tests.Queries;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Tests;

[TestClass]
public class CommandBufferTests
{
    [TestMethod]
    public void CreateCommandBuffer()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);
        Assert.IsNotNull(buffer);
    }

    [TestMethod]
    public void DisposeResolverTwiceThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var r = buffer.Playback();
        r.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            r.Dispose();
        });
    }

    [TestMethod]
    public void AccessDisposedResolverThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        buffer.Create().Set(new ComponentInt32(1));
        var resolver = buffer.Playback();

        // Sanity: while the resolver is alive the public surface works
        Assert.AreEqual(1, resolver.Count);
        Assert.AreSame(world, resolver.World);
        Assert.IsTrue(resolver[0].Exists());

        resolver.Dispose();

        // After disposal the public surface must report ObjectDisposedException,
        // not NullReferenceException/ArgumentOutOfRangeException from the nulled
        // Parent and cleared Lookup
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var _ = resolver.World;
        });
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var _ = resolver[0];
        });
    }

    [TestMethod]
    public void RemoveOnAlreadyDeadEntityIsDroppedAtPlayback()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity, then delete it in a first playback
        var eb = buffer.Create().Set(new ComponentFloat(1f));
        var resolver = buffer.Playback();
        var entity = eb.Resolve();
        resolver.Dispose();

        buffer.Delete(entity);
        buffer.Playback().Dispose();
        Assert.IsFalse(entity.Exists());

        // Modifications to a dead entity are valid no-ops, but the delete must
        // still discard any pending modifications (including pending removes)
        buffer.Remove<ComponentFloat>(entity);
        buffer.Delete(entity);

        using var finalResolver = buffer.Playback();
        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void CreateEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var eb = buffer.Create();
        Assert.AreEqual(buffer, eb.CommandBuffer);

        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        Assert.IsTrue(entity.Exists());
        Assert.HasCount(1, world.Archetypes);
        Assert.AreEqual(0, world.Archetypes.Single().Components.Count);
    }

    [TestMethod]
    public void CreateManyEntities()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create lots of entities
        var buffered = new List<CommandBuffer.BufferedEntity>();
        for (var i = 0; i < 50000; i++)
            buffered.Add(buffer.Create().Set(new ComponentInt32(i)));

        // Execute buffer
        using var resolver = buffer.Playback();

        // Resolve results
        var entities = new List<Entity>();
        foreach (var b in buffered)
            entities.Add(b.Resolve());

        for (var i = 0; i < entities.Count; i++)
        {
            var entity = entities[i];
            Assert.IsTrue(entity.Exists());
            Assert.HasCount(1, world.Archetypes);
            Assert.AreEqual(1, world.Archetypes.Single().Components.Count);
            Assert.AreEqual(i, entity.GetComponentRef<ComponentInt32>().Value);
        }
    }

    [TestMethod]
    public void ChurnCreateDestroy()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var rng = new Random(46576);

        // keep track ofevery single entity ever created
        var alive = new List<Entity>();
        var dead = new List<Entity>();

        // Do lots of rounds of creation and destruction
        for (var i = 0; i < 20; i++)
        {
            // Create lots of entities
            var buffered = new List<CommandBuffer.BufferedEntity>();
            for (var j = 0; j < 10000; j++)
            {
                var b = buffer.Create().Set(new ComponentInt32(j));
                buffered.Add(b);

                for (int k = 0; k < 3; k++)
                {
                    switch (rng.Next(0, 6))
                    {
                        case 0: b.Set(new ComponentByte((byte)i), CommandBuffer.DuplicateSet.Overwrite); break;
                        case 1: b.Set(new ComponentInt16((short)i), CommandBuffer.DuplicateSet.Overwrite); break;
                        case 2: b.Set(new ComponentFloat(i), CommandBuffer.DuplicateSet.Overwrite); break;
                        case 3: b.Set(new ComponentInt32(i), CommandBuffer.DuplicateSet.Overwrite); break;
                        case 4: b.Set(new ComponentInt64(i), CommandBuffer.DuplicateSet.Overwrite); break;
                    }
                }
            }

            // Destroy some random entities
            for (var j = 0; j < 1000; j++)
            {
                if (alive.Count == 0)
                    break;
                var idx = rng.Next(0, alive.Count);
                var ent = alive[idx];
                Assert.IsTrue(ent.Exists());
                buffer.Delete(ent);
                alive.RemoveAt(idx);
                dead.Add(ent);
            }

            // Execute
            using (buffer.Playback())
            {
                // Resolve results
                foreach (var b in buffered)
                    alive.Add(b.Resolve());
            }

            // Check all the entities
            for (var j = 0; j < alive.Count; j++)
            {
                var entity = alive[j];
                Assert.IsTrue(entity.Exists());
            }
            for (var j = 0; j < dead.Count; j++)
            {
                var entity = dead[j];
                Assert.IsFalse(entity.Exists());
            }

            // Check archetypes
            Assert.AreEqual(alive.Count, world.Archetypes.Select(a => a.EntityCount).Sum());
        }
    }

    [TestMethod]
    public void ChurnStructural()
    {
        var world = new WorldBuilder().Build();
        var entities = new List<Entity>();
        using (var setupResolver = TestHelpers.SetupRandomEntities(world, 10_000).Playback())
        {
            for (var i = 0; i < setupResolver.Count; i++)
                entities.Add(setupResolver[i]);
        }

        var buffer = new CommandBuffer(world);
        var rng = new Random(551514);
        for (var i = 0; i < 16; i++)
        {
            foreach (var entity in entities)
            {
                // Apply to 10% of entities
                if (rng.NextSingle() > 0.1f)
                    continue;

                // Do some random ops
                var count = rng.Next(1, 5);
                var update = rng.NextSingle() > 0.5;
                for (var j = 0; j < count; j++)
                {
                    switch (rng.Next(7))
                    {
                        case 0:
                            ChangeComponent<ComponentByte>(entity, buffer, update);
                            break;
                        case 1:
                            ChangeComponent<ComponentInt16>(entity, buffer, update);
                            break;
                        case 2:
                            ChangeComponent<ComponentFloat>(entity, buffer, update);
                            break;
                        case 3:
                            ChangeComponent<ComponentInt32>(entity, buffer, update);
                            break;
                        case 4:
                            ChangeComponent<ComponentInt64>(entity, buffer, update);
                            break;
                        case 5:
                            ChangeComponent<Component0>(entity, buffer, update);
                            break;
                        case 6:
                            ChangeComponent<Component1>(entity, buffer, update);
                            break;
                    }
                }
            }

            buffer.Playback().Dispose();
        }

        static void ChangeComponent<T>(Entity e, CommandBuffer b, bool update)
            where T : struct, IComponent
        {
            if (e.HasComponent<T>() && !update)
                b.Remove<T>(e);
            else
                b.Set(e, default(T));
        }
    }

    [TestMethod]
    public void CreateEntityLateResolveThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var eb = buffer.Create();

        var resolver = buffer.Playback();
        resolver.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            eb.Resolve();
        });
    }

    [TestMethod]
    public void CreateEntityCannotResolveFromAnotherBuffer()
    {
        var world = new WorldBuilder().Build();
        var buffer1 = new CommandBuffer(world);
        var buffer2 = new CommandBuffer(world);

        // Create the entity
        var eb1 = buffer1.Create();
        buffer1.Playback().Dispose();

        // Also run the other buffer to get another resolver
        using var resolver2 = buffer2.Playback();

        // Resolve the entity ID using the wrong resolver
        Assert.Throws<InvalidOperationException>(() =>
        {
            eb1.Resolve();
        });
    }

    [TestMethod]
    public void CreateEntityCannotResolveFromPreviousPlayback()
    {
        var world = new WorldBuilder().Build();
        var buffer1 = new CommandBuffer(world);

        // Create the entity
        var eb1 = buffer1.Create();
        buffer1.Playback().Dispose();

        // Re-use that buffer
        using var resolver2 = buffer1.Playback();

        // Resolve the entity ID using the wrong resolver
        Assert.Throws<ObjectDisposedException>(() =>
        {
            eb1.Resolve();
        });
    }

    [TestMethod]
    public void ResolveAfterResolverRecycledThroughPoolThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity and play it back, then dispose the resulting resolver
        var a = buffer.Create().Set(new ComponentInt32(1));
        var resolver1 = buffer.Playback();

        // Sanity: while the resolver is alive, `a` resolves to the correct entity
        var entityA = a.Resolve();
        Assert.IsTrue(entityA.Exists());
        Assert.AreEqual(1, entityA.GetComponentRef<ComponentInt32>().Value);

        resolver1.Dispose();

        // Play the buffer again, create another entity, and play back again. The new
        // entity reuses the same buffered slot as `a`, and the resolver from the first
        // playback is reused somewhere along the way.
        var resolver2 = buffer.Playback();
        var b = buffer.Create().Set(new ComponentInt32(2));
        var resolver3 = buffer.Playback();

        var entityB = resolver3[0];
        Assert.IsTrue(entityB.Exists());
        Assert.AreNotEqual(entityA, entityB);

        // Dispose the resolver once more. Resolving `a` must now throw rather than
        // silently handing back the unrelated entity created in the meantime.
        resolver3.Dispose();
        Assert.Throws<ObjectDisposedException>(() => a.Resolve());
    }

    [TestMethod]
    public void ResolveAfterBufferClearAndRecycleThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity, then clear the buffer, discarding the pending creation
        var a = buffer.Create().Set(new ComponentInt32(1));
        buffer.Clear();

        // Create another entity - it takes the same buffered slot as `a` - and play back.
        // The recycled resolver is then disposed.
        var b = buffer.Create().Set(new ComponentInt32(2));
        var resolver = buffer.Playback();
        Assert.IsTrue(resolver[0].Exists());

        resolver.Dispose();

        // Resolving `a` must throw rather than hand back the entity created after the
        // clear.
        Assert.Throws<ObjectDisposedException>(() => a.Resolve());
    }

    [TestMethod]
    public void ModifyBufferedEntityAfterPlaybackThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer1 = new CommandBuffer(world);

        // Create the entity
        var eb1 = buffer1.Create();
        using var resolver = buffer1.Playback();

        // Try to modify the buffered entity
        Assert.Throws<InvalidOperationException>(() =>
        {
            eb1.Set(new ComponentFloat(8)); 
        });
    }

    [TestMethod]
    public void UseStaleBufferedEntityAsRelationTargetThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Generation 0 - create the entity which will later be used as a relation target
        var staleTarget = buffer.Create();
        buffer.Playback().Dispose();

        // Generation 1 - `staleTarget` is no longer valid, but is still accepted as a relation target.
        // It should be rejected here rather than being silently bound to the entity from the previous
        // playback (or throwing part way through a later `Playback`).
        var eb = buffer.Create();
        Assert.Throws<InvalidOperationException>(() =>
        {
            eb.Set(new Relational1(), staleTarget);
        });
    }

    [TestMethod]
    public void UseStaleBufferedEntityAsRelationTargetOnExistingEntityThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Generation 0 - create the entity we'll set the relation onto, along with one that will go stale
        var subject = buffer.Create();
        var staleTarget = buffer.Create();
        var resolver = buffer.Playback();
        var subjectEntity = resolver[0];
        resolver.Dispose();

        // Generation 1 - `staleTarget` is no longer valid, but is still accepted as a relation target
        Assert.Throws<InvalidOperationException>(() =>
        {
            buffer.Set(subjectEntity, new Relational1(), staleTarget);
        });
    }

    [TestMethod]
    public void CreateEntityAndSet()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var eb = buffer
                .Create()
                .Set(new ComponentFloat(17));

        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        Assert.IsTrue(entity.Exists());
        Assert.HasCount(1, world.Archetypes);
        Assert.AreEqual(1, world.Archetypes.Single().Components.Count);
        Assert.IsTrue(world.Archetypes.Single().Components.Contains(ComponentID<ComponentFloat>.ID));
    }

    [TestMethod]
    public void SetTwiceOnNewEntityThrows()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var eb = buffer.Create();

        eb.Set(new ComponentFloat(1));

        Assert.Throws<InvalidOperationException>(() =>
        {
            eb.Set(new ComponentFloat(2));
        });
    }

    [TestMethod]
    public void SetTwiceOnNewEntityWithOverwrite()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var eb = buffer.Create();

        eb.Set(new ComponentFloat(1));
        eb.Set(new ComponentFloat(2), CommandBuffer.DuplicateSet.Overwrite);
    }

    [TestMethod]
    public void DeleteEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = new[]
        {
            buffer.Create().Set(new ComponentFloat(1)),
            buffer.Create().Set(new ComponentFloat(2)),
            buffer.Create().Set(new ComponentFloat(3))
        };

        using var resolver = buffer.Playback();

        var entities = new[]
        {
            buffered[0].Resolve(),
            buffered[1].Resolve(),
            buffered[2].Resolve(),
        };

        foreach (var entity in entities)
            Assert.IsTrue(entity.Exists());

        buffer.Delete(entities[1]);
        buffer.Playback();

        Assert.IsTrue(entities[0].Exists());
        Assert.IsFalse(entities[1].Exists());
        Assert.IsTrue(entities[2].Exists());

        Assert.AreEqual(1, entities[0].GetComponentRef<ComponentFloat>().Value);
        Assert.AreEqual(3, entities[2].GetComponentRef<ComponentFloat>().Value);
    }

    [TestMethod]
    public void DeleteEntityTwice()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = buffer.Create().Set(new ComponentFloat(1));
        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();
        Assert.IsTrue(entity.Exists());

        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Playback();

        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void DeleteEntityTwice_TwoBuffers()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = buffer.Create().Set(new ComponentFloat(1));
        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();
        Assert.IsTrue(entity.Exists());

        var buffer2 = new CommandBuffer(world);

        // Delete in both buffers, at this point the entity is alive
        buffer.Delete(entity);
        buffer2.Delete(entity);

        Assert.IsTrue(entity.Exists());

        buffer.Playback().Dispose();

        Assert.IsFalse(entity.Exists());

        buffer2.Playback().Dispose();

        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void DeleteEntityTwice_Phantom()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = buffer.Create().Set(new TestPhantom0());
        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();
        Assert.IsTrue(entity.Exists());

        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Playback().Dispose();

        Assert.IsTrue(entity.IsPhantom());

        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Delete(entity);
        buffer.Playback().Dispose();

        Assert.IsFalse(entity.IsPhantom());
        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void DeleteDeadEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity
        var buffered = buffer.Create().Set(new ComponentFloat(1));
        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();
        Assert.IsTrue(entity.Exists());

        // Setup deletion for that entity
        buffer.Delete(entity);

        // Delete that entity before playing back the first buffer
        var buffer2 = new CommandBuffer(world);
        buffer2.Delete(entity);
        buffer2.Playback().Dispose();
        Assert.IsFalse(entity.Exists());

        // Now play the first buffer back
        buffer.Playback().Dispose();

        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void DeleteEntities()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = new[]
        {
            buffer.Create().Set(new ComponentFloat(1)),
            buffer.Create().Set(new ComponentFloat(2)),
            buffer.Create().Set(new ComponentFloat(3))
        };

        using var resolver = buffer.Playback();

        var entities = new[]
        {
            buffered[0].Resolve(),
            buffered[1].Resolve(),
            buffered[2].Resolve(),
        };

        foreach (var entity in entities)
            Assert.IsTrue(entity.Exists());

        buffer.Delete(new List<Entity> { entities[0], entities[1] });
        buffer.Playback();

        Assert.IsFalse(entities[0].Exists());
        Assert.IsFalse(entities[1].Exists());
        Assert.IsTrue(entities[2].Exists());

        Assert.AreEqual(3, entities[2].GetComponentRef<ComponentFloat>().Value);
    }

    [TestMethod]
    public void DeleteEntitiesListById()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        var buffered = new[]
        {
            buffer.Create().Set(new ComponentFloat(1)),
            buffer.Create().Set(new ComponentFloat(2)),
            buffer.Create().Set(new ComponentFloat(3))
        };

        using var resolver = buffer.Playback();

        var entities = new[]
        {
            buffered[0].Resolve(),
            buffered[1].Resolve(),
            buffered[2].Resolve(),
        };

        foreach (var entity in entities)
            Assert.IsTrue(entity.Exists());

        buffer.Delete([ entities[0].ID, entities[1].ID ]);
        buffer.Playback();

        Assert.IsFalse(entities[0].Exists());
        Assert.IsFalse(entities[1].Exists());
        Assert.IsTrue(entities[2].Exists());

        Assert.AreEqual(3, entities[2].GetComponentRef<ComponentFloat>().Value);
    }

    [TestMethod]
    public void DeleteByQueryMixedWorlds()
    {
        var world1 = new WorldBuilder().Build();
        var world2 = new WorldBuilder().Build();

        var cmd = new CommandBuffer(world1);

        var q = new QueryBuilder().Include<Component0>().Build(world2);

        Assert.Throws<ArgumentException>(() =>
        {
            cmd.Delete(q);
        });
    }

    [TestMethod]
    public void DeleteByQuery()
    {
        var world = new WorldBuilder().Build();

        TestHelpers.SetupRandomEntities(world, count: 100000).Playback().Dispose();

        // Get the archetypes we're about to delete
        var deleting = (from archetype in world.Archetypes
                        where archetype.Components.Contains(ComponentID<Component0>.ID)
                        where archetype.Components.Contains(ComponentID<Component1>.ID)
                        where !archetype.Components.Contains(ComponentID<ComponentInt32>.ID)
                        select archetype).ToArray();

        // Get all other archetypes
        var others = (from archetype in world.Archetypes
                      where !deleting.Contains(archetype)
                      select (archetype, archetype.EntityCount)).ToArray();

        // Query to delete
        var q = new QueryBuilder().Include<Component0, Component1>().Exclude<ComponentInt32>().Build(world);

        // Get an entity we're going to delete
        var dead = q.FirstOrDefault()!.Value;

        // Delete it
        var buffer = new CommandBuffer(world);
        buffer.Delete(q);
        buffer.Playback().Dispose();

        // Check the archetypes
        foreach (var archetype in deleting)
            Assert.AreEqual(0, archetype.EntityCount);
        foreach (var (archetype, count) in others)
            Assert.AreEqual(count, archetype.EntityCount);

        // Check it's dead
        Assert.IsFalse(dead.IsAlive());
    }

    [TestMethod]
    public void DeleteByQueryWithDisposable()
    {
        var world = new WorldBuilder().Build();

        TestHelpers.SetupRandomEntities(world, count: 100000).Playback().Dispose();

        // Attach a disposable thing to a load of entities, some we're deleting and some we're not
        var shouldDispose = new List<BoxedInt>();
        var shouldNotDispose = new List<BoxedInt>();
        var buffer = new CommandBuffer(world);
        foreach (var (e, _, _) in world.Query<Component0, Component1>())
        {
            var box = new BoxedInt();
            if (e.HasComponent<ComponentInt32>())
                shouldNotDispose.Add(box);
            else
                shouldDispose.Add(box);

            buffer.Set(e, new TestDisposable(box));
        }
        buffer.Playback().Dispose();

        // Get the archetypes we're about to delete
        var deleting = (from archetype in world.Archetypes
                        where archetype.Components.Contains(ComponentID<Component0>.ID)
                        where archetype.Components.Contains(ComponentID<Component1>.ID)
                        where !archetype.Components.Contains(ComponentID<ComponentInt32>.ID)
                        select archetype).ToArray();

        // Get all other archetypes
        var others = (from archetype in world.Archetypes
                      where !deleting.Contains(archetype)
                      select (archetype, archetype.EntityCount)).ToArray();

        // Delete it
        buffer.Delete(new QueryBuilder().Include<Component0, Component1>().Exclude<ComponentInt32>().Build(world));
        buffer.Playback().Dispose();

        // Check the archetypes
        foreach (var archetype in deleting)
            Assert.AreEqual(0, archetype.EntityCount);
        foreach (var (archetype, count) in others)
            Assert.AreEqual(count, archetype.EntityCount);

        // Check the disposables
        foreach (var boxedInt in shouldNotDispose)
            Assert.AreEqual(0, boxedInt.Value);
        foreach (var boxedInt in shouldDispose)
            Assert.AreEqual(1, boxedInt.Value);
    }

    [TestMethod]
    public void DeleteByQueryWithPhantom()
    {
        var world = new WorldBuilder().Build();

        TestHelpers.SetupRandomEntities(world, count: 100000).Playback().Dispose();

        // Attach a phantom to a load of entities
        var buffer = new CommandBuffer(world);
        foreach (var (e, _, _) in world.Query<Component0, Component1>())
            buffer.Set(e, new TestPhantom0());
        buffer.Playback().Dispose();

        // Get the archetypes we're about to delete
        var deleting = (from archetype in world.Archetypes
                        where archetype.Components.Contains(ComponentID<Component0>.ID)
                        where archetype.Components.Contains(ComponentID<Component1>.ID)
                        where !archetype.Components.Contains(ComponentID<ComponentInt32>.ID)
                        where !archetype.Components.Contains(ComponentID<Phantom>.ID)
                        select archetype).ToArray();

        // Get all other archetypes
        var others = (from archetype in world.Archetypes
                      where !deleting.Contains(archetype)
                      where !archetype.Components.Contains(ComponentID<Phantom>.ID)
                      select (archetype, archetype.EntityCount)).ToList();

        // Get archetypes that are being deleted, and add their phantom partners to the list to check
        var phantomsDeleting = (from archetype in world.Archetypes
                                where archetype.Components.Contains(ComponentID<Component0>.ID)
                                where archetype.Components.Contains(ComponentID<Component1>.ID)
                                where archetype.Components.Contains(ComponentID<TestPhantom0>.ID)
                                where !archetype.Components.Contains(ComponentID<ComponentInt32>.ID)
                                where !archetype.Components.Contains(ComponentID<Phantom>.ID)
                                select archetype).ToArray();
        foreach (var archetype in phantomsDeleting)
        {
            var c = new OrderedListSet<ComponentID>(archetype.Components);
            c.Add(ComponentID<Phantom>.ID);
            var pa = world.GetOrCreateArchetype(c);

            // All entities from the original archetype should be transferred to the phantom one.
            others.Add((pa, archetype.EntityCount));
        }

        // Delete it
        buffer.Delete(new QueryBuilder().Include<Component0, Component1>().Exclude<ComponentInt32>().Build(world));
        buffer.Playback().Dispose();

        // Check the archetypes
        foreach (var archetype in deleting)
            Assert.AreEqual(0, archetype.EntityCount);
        foreach (var (archetype, count) in others)
            Assert.AreEqual(count, archetype.EntityCount);
    }

    [TestMethod]
    public void DeleteByQueryOfPhantomArchetype()
    {
        var world = new WorldBuilder().Build();

        // Create some entities with a phantom component
        var create = new CommandBuffer(world);
        for (var i = 0; i < 10; i++)
            create.Create().Set(new TestPhantom0()).Set(new ComponentInt32(i));

        var entities = new List<Entity>();
        using (var resolver = create.Playback())
            for (var i = 0; i < 10; i++)
                entities.Add(resolver[i]);

        // Delete them individually, so they become phantoms
        var phantom = new CommandBuffer(world);
        foreach (var e in entities)
            phantom.Delete(e);
        phantom.Playback().Dispose();

        foreach (var e in entities)
            Assert.IsTrue(e.IsPhantom());

        // Now query-delete the (already) phantom archetype. Note that we must
        // explicitly include Phantom, otherwise queries auto-exclude it.
        var query = new QueryBuilder().Include<Phantom>().Build(world);
        var delete = new CommandBuffer(world);
        delete.Delete(query);
        delete.Playback().Dispose();

        // The entities must be really deleted, not left behind as zombies with
        // version-valid handles which report Exists() == true forever.
        foreach (var e in entities)
            Assert.IsFalse(e.Exists());
    }

    [TestMethod]
    public void CreateThenDeleteByQuery()
    {
        var world = new WorldBuilder().Build();

        // Query which matches the entity we're about to create
        var query = new QueryBuilder().Include<Component0>().Build(world);

        var buffer = new CommandBuffer(world);
        var buffered = buffer.Create().Set(new Component0());
        buffer.Delete(query);

        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();

        // The entity was created in the same buffer as the query delete.
        // Query deletes operate on the world state as of playback start, so
        // they must not delete entities created by the same buffer.
        Assert.IsTrue(entity.IsAlive());
        Assert.IsTrue(entity.HasComponent<Component0>());
    }

    [TestMethod]
    public void ModifyThenDelete()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create entity
        var buffered = buffer.Create().Set(new ComponentFloat(1));
        using var resolver = buffer.Playback();
        var entity = buffered.Resolve();
        Assert.IsTrue(entity.Exists());

        // Modify it _and_ delete it
        buffer.Set(entity, new ComponentInt64(7));
        buffer.Remove<ComponentFloat>(entity);
        buffer.Delete(entity);

        buffer.Playback().Dispose();

        // Check it's dead
        Assert.IsFalse(entity.Exists());
        Assert.AreEqual(0, world.Count<ComponentFloat>());
        Assert.AreEqual(0, world.Count<ComponentInt16>());
        Assert.AreEqual(0, world.Count<ComponentInt32>());
        Assert.AreEqual(0, world.Count<ComponentInt64>());
        Assert.AreEqual(0, world.Count<ComponentFloat>());
    }

    [TestMethod]
    public void RemoveFromEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Remove a component
        buffer.Remove<ComponentInt16>(entity);
        buffer.Playback();

        Assert.AreEqual(123, entity.GetComponentRef<ComponentFloat>().Value);
        Assert.IsFalse(entity.HasComponent<ComponentInt16>());
    }

    [TestMethod]
    public void RemoveFromDeadEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Delete entity
        buffer.Delete(entity);
        buffer.Playback().Dispose();

        // Remove a component
        buffer.Remove<ComponentInt16>(entity);
        buffer.Playback();

        // Check it's dead
        Assert.IsFalse(entity.IsAlive());
        Assert.IsFalse(entity.Exists());
    }

    [TestMethod]
    public void AddToEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Add a third
        buffer.Set(entity, new ComponentInt32(789));
        buffer.Playback();

        // Check they are all present
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsTrue(entity.HasComponent<ComponentInt16>());
        Assert.IsTrue(entity.HasComponent<ComponentInt32>());
    }

    [TestMethod]
    public void SetOnEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Overwrite one
        buffer.Set(entity, new ComponentInt16(789));
        buffer.Playback();

        // Check the value has changed
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsTrue(entity.HasComponent<ComponentInt16>());
        Assert.AreEqual(789, entity.GetComponentRef<ComponentInt16>().Value);
    }

    [TestMethod]
    public void SetTwiceOnEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Overwrite one, twice
        buffer.Set(entity, new ComponentInt16(789));
        buffer.Set(entity, new ComponentInt16(987));
        buffer.Playback();

        // Check the value has changed to the latest value
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsTrue(entity.HasComponent<ComponentInt16>());
        Assert.AreEqual(987, entity.GetComponentRef<ComponentInt16>().Value);
    }

    [TestMethod]
    public void SetBufferedInvalidMode()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            buffer.Create()
                  .Set(new ComponentFloat(2))
                  .Set(new ComponentFloat(3), (CommandBuffer.DuplicateSet)999);
        });
    }

    [TestMethod]
    public void SetThenRemoveOnEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Overwrite one
        buffer.Set(entity, new ComponentInt16(789));

        // Then remove it
        buffer.Remove<ComponentInt16>(entity);

        buffer.Playback();

        // Check the value is gone
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsFalse(entity.HasComponent<ComponentInt16>());
    }

    [TestMethod]
    public void RemoveInvalidComponent()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Remove a component that isn't on the entity
        buffer.Remove<ComponentInt32>(entity);

        buffer.Playback();

        // Check entity is unchanged
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsTrue(entity.HasComponent<ComponentInt16>());
        Assert.IsFalse(entity.HasComponent<ComponentInt32>());
    }

    [TestMethod]
    public void RemoveAndSetComponent()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity with 2 components
        var eb = buffer
                .Create()
                .Set(new ComponentFloat(123))
                .Set(new ComponentInt16(456));
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Remove a component
        buffer.Remove<ComponentInt16>(entity);

        // Then set the same component!
        buffer.Set(entity, new ComponentInt16(789));

        buffer.Playback();

        // Check entity structure is unchanged
        Assert.IsTrue(entity.HasComponent<ComponentFloat>());
        Assert.IsTrue(entity.HasComponent<ComponentInt16>());
        Assert.IsFalse(entity.HasComponent<ComponentInt32>());

        // Check value is correct
        Assert.AreEqual(789, entity.GetComponentRef<ComponentInt16>().Value);
    }

    [TestMethod]
    public void CreateManyArchetypes()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create entities in lots of different archetypes. The idea is to
        // create so many the entity runs out of aggregation buffers.

        var buffered = new List<CommandBuffer.BufferedEntity>();
        var rng = new Random(17);
        for (var i = 0; i < 1024; i++)
        {
            var eb = buffer.Create();
            buffered.Add(eb);

            for (var j = 0; j < 4; j++)
            {
                switch (rng.Next(18))
                {
                    case 0: eb.Set(new Component0(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 1: eb.Set(new Component1(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 2: eb.Set(new Component2(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 3: eb.Set(new Component3(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 4: eb.Set(new Component4(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 5: eb.Set(new Component5(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 6: eb.Set(new Component6(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 7: eb.Set(new Component7(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 8: eb.Set(new Component8(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 9: eb.Set(new Component9(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 10: eb.Set(new Component10(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 11: eb.Set(new Component11(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 12: eb.Set(new Component12(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 13: eb.Set(new Component13(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 14: eb.Set(new Component14(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 15: eb.Set(new Component15(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 16: eb.Set(new Component16(), CommandBuffer.DuplicateSet.Overwrite); break;
                    case 17: eb.Set(new Component17(), CommandBuffer.DuplicateSet.Overwrite); break;
                }
            }
        }

        using var resolver = buffer.Playback();
        Assert.AreEqual(1024, resolver.Count);

        // Ensure this is identical to the loop above!
        rng = new Random(17);
        for (var i = 0; i < buffered.Count; i++)
        {
            var entity = buffered[i].Resolve();

            for (var j = 0; j < 4; j++)
            {
                switch (rng.Next(18))
                {
                    case 0: Assert.IsTrue(entity.HasComponent<Component0>()); break;
                    case 1: Assert.IsTrue(entity.HasComponent<Component1>()); break;
                    case 2: Assert.IsTrue(entity.HasComponent<Component2>()); break;
                    case 3: Assert.IsTrue(entity.HasComponent<Component3>()); break;
                    case 4: Assert.IsTrue(entity.HasComponent<Component4>()); break;
                    case 5: Assert.IsTrue(entity.HasComponent<Component5>()); break;
                    case 6: Assert.IsTrue(entity.HasComponent<Component6>()); break;
                    case 7: Assert.IsTrue(entity.HasComponent<Component7>()); break;
                    case 8: Assert.IsTrue(entity.HasComponent<Component8>()); break;
                    case 9: Assert.IsTrue(entity.HasComponent<Component9>()); break;
                    case 10: Assert.IsTrue(entity.HasComponent<Component10>()); break;
                    case 11: Assert.IsTrue(entity.HasComponent<Component11>()); break;
                    case 12: Assert.IsTrue(entity.HasComponent<Component12>()); break;
                    case 13: Assert.IsTrue(entity.HasComponent<Component13>()); break;
                    case 14: Assert.IsTrue(entity.HasComponent<Component14>()); break;
                    case 15: Assert.IsTrue(entity.HasComponent<Component15>()); break;
                    case 16: Assert.IsTrue(entity.HasComponent<Component16>()); break;
                    case 17: Assert.IsTrue(entity.HasComponent<Component17>()); break;
                }
            }
        }
    }

    [TestMethod]
    public void StructuralChanges()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create some entities
        buffer.Create().Set(new Component0()).Set(new Component1()).Set(new Component2());
        buffer.Create().Set(new Component0()).Set(new Component1()).Set(new Component2());
        buffer.Create().Set(new Component0()).Set(new Component1()).Set(new Component2());
        buffer.Create().Set(new Component0()).Set(new Component1()).Set(new Component2());
        var resolver = buffer.Playback();
        var entity0 = resolver[0];
        var entity1 = resolver[1];
        var entity2 = resolver[2];
        var entity3 = resolver[3];
        resolver.Dispose();

        // Add component to 0
        buffer.Set(entity0, new Component3());

        // Remove component from 1
        buffer.Remove<Component0>(entity1);

        // Add and remove 2
        buffer.Remove<Component0>(entity2);
        buffer.Set(entity2, new Component4());

        // Do nothing to 3

        // Apply all that
        buffer.Playback().Dispose();

        // Check 1 has everything expected
        Assert.AreEqual(4, entity0.ComponentTypes.Count);
        entity0.GetComponentRef<Component0>();
        entity0.GetComponentRef<Component1>();
        entity0.GetComponentRef<Component2>();
        entity0.GetComponentRef<Component3>();

        // Check 2 has everything expected
        Assert.AreEqual(2, entity1.ComponentTypes.Count);
        entity1.GetComponentRef<Component1>();
        entity1.GetComponentRef<Component2>();

        // Check 3 has everything expected
        Assert.AreEqual(3, entity2.ComponentTypes.Count);
        entity2.GetComponentRef<Component1>();
        entity2.GetComponentRef<Component2>();
        entity2.GetComponentRef<Component4>();

        // Check other is unchanged
        Assert.AreEqual(3, entity3.ComponentTypes.Count);
        entity3.GetComponentRef<Component0>();
        entity3.GetComponentRef<Component1>();
        entity3.GetComponentRef<Component2>();
    }

    [TestMethod]
    public void AvrilRelationalBug()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var p1 = cmd.Create();
        cmd.Create().Set(default(Relational1), p1);

        var p2 = cmd.Create();
        cmd.Create().Set(default(Relational1), p2);

        cmd.Playback().Dispose();
    }

    [TestMethod]
    public void EntityRelationId()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var p1 = cmd.Create();
        var p2 = cmd.Create().Set(default(Relational1), p1);
        var p3 = cmd.Create().Set(default(RelationalId1), p1);

        using var _ = cmd.Playback();

        var e1 = p1.Resolve();
        var e2 = p2.Resolve();
        var e3 = p3.Resolve();

        Assert.AreEqual(e1, e2.GetComponentRef<Relational1>().Target);
        Assert.AreEqual(e1.ID, e3.GetComponentRef<RelationalId1>().TargetId);
    }

    [TestMethod]
    public void ClearSet()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Set value, then clear buffer
        cmd.Set(e, new Component1());
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsFalse(e.HasComponent<Component1>());
    }

    [TestMethod]
    public void ClearBufferedSet()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0());
        var r = cmd.Playback();
        eb.Resolve();
        r.Dispose();

        // Create another entity then clear
        cmd.Create().Set(new Component0());
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.AreEqual(1, new QueryBuilder().Include<Component0>().Build(world).Count());
    }

    [TestMethod]
    public void ResolveClearedEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0());
        cmd.Clear();
        cmd.Playback();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            eb.Resolve();
        });
    }

    [TestMethod]
    public void ClearBufferSetDisposable()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Set value, then clear buffer
        var counter = new BoxedInt();
        cmd.Set(e, new TestDisposable(counter));
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsFalse(e.HasComponent<Component1>());
        Assert.AreEqual(1, counter.Value);
    }

    [TestMethod]
    public void ClearBufferSetOverwriteDisposable()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Set value, then overwrite with another of the same value, then clear
        var counter1 = new BoxedInt();
        cmd.Set(e, new TestDisposable(counter1));
        var counter2 = new BoxedInt();
        cmd.Set(e, new TestDisposable(counter2));
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsFalse(e.HasComponent<Component1>());
        Assert.AreEqual(1, counter1.Value);
        Assert.AreEqual(1, counter2.Value);
    }

    [TestMethod]
    public void ClearDisposesPendingAndDiscardsLazyFollowUp()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);
        var box = new BoxedInt();

        // Create an entity
        var eb = cmd.Create();
        using var resolver = cmd.Playback();
        var entity = eb.Resolve();

        // A pending disposable which, on disposal, bumps the counter and enqueues
        // a delete onto the lazy buffer. Clear() must run the disposal but discard
        // the enqueued follow-up work (exercising the lazy-buffer cleanup path).
        cmd.Set(entity, new TestDisposableLazy(box) { Target = entity });

        cmd.Clear();

        // Disposal ran exactly once...
        Assert.AreEqual(1, box.Value);
        // ...and the follow-up delete was discarded, not executed
        Assert.IsTrue(entity.IsAlive());

        // The buffer is still usable afterwards
        cmd.Playback().Dispose();
    }

    [TestMethod]
    public void ClearBufferRemove()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0()).Set(new Component1());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Remove value, then clear buffer
        cmd.Remove<Component1>(e);
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsTrue(e.HasComponent<Component1>());
    }

    [TestMethod]
    public void ClearBufferDelete()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0()).Set(new Component1());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Delete entity, then clear buffer
        cmd.Delete(e);
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.IsAlive());
        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsTrue(e.HasComponent<Component1>());
    }

    [TestMethod]
    public void ClearBufferDeleteArchetype()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        var eb = cmd.Create().Set(new Component0()).Set(new Component1());
        var r = cmd.Playback();
        var e = eb.Resolve();
        r.Dispose();

        // Delete archetypes, then clear buffer
        cmd.Delete(new QueryBuilder().Include<Component0>().Build(world));
        cmd.Clear();
        cmd.Playback().Dispose();

        Assert.IsTrue(e.IsAlive());
        Assert.IsTrue(e.HasComponent<Component0>());
        Assert.IsTrue(e.HasComponent<Component1>());
    }

    [TestMethod]
    public void ClearBufferDelayedResolve()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var list0 = new List<Entity>();
        var list1 = new List<Entity>();
        var list2 = new List<Entity>();

        // The second binding of each kind forces the pooled-list path in BufferedEntityData
        var eb = cmd.Create();
        eb.DelayedResolve(list0);
        eb.DelayedResolve(list1);
        eb.DelayedResolve(new DelayedResolveListWrapper(list2));
        eb.DelayedResolve(new DelayedResolveListWrapper(list2));

        cmd.Clear();
        cmd.Playback().Dispose();

        // The buffered entity was never created, so nothing should have been added to any collection
        Assert.HasCount(0, list0);
        Assert.HasCount(0, list1);
        Assert.HasCount(0, list2);

        // The buffer should still be usable after being cleared
        var list3 = new List<Entity>();
        var list4 = new List<Entity>();
        var eb2 = cmd.Create();
        eb2.DelayedResolve(list3);
        eb2.DelayedResolve(list4);

        using var _ = cmd.Playback();

        Assert.HasCount(1, list3);
        Assert.HasCount(1, list4);
        Assert.Contains(eb2.Resolve(), list3);
        Assert.Contains(eb2.Resolve(), list4);

        // Check the original lists are still empty
        Assert.HasCount(0, list0);
        Assert.HasCount(0, list1);
        Assert.HasCount(0, list2);
    }

    [TestMethod]
    public void RelationshipWithDeadEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        cmd.Create();
        var dead = cmd.Playback()[0];
        cmd.Delete(dead);
        cmd.Playback();

        // Create an entity, set a relation to a dead entity
        var eb = cmd.Create().Set(new Relational1(), dead);
        cmd.Playback();
        var e = eb.Resolve();

        Assert.IsFalse(e.GetComponentRef<Relational1>().Target.IsAlive());
    }

    [TestMethod]
    public void RelationshipWithDefaultEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity, set a relation to a default entity
        Assert.Throws<ArgumentException>(() =>
        {
            cmd.Create().Set(new Relational1(), default(Entity));
        });
    }

    [TestMethod]
    public void RelationshipFromDeadEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create 2 entities
        cmd.Create();
        cmd.Create();
        var resolver = cmd.Playback();
        var a = resolver[0];
        var b = resolver[1];
        cmd.Playback();

        // Create relation from a -> b
        cmd.Set(a, new Relational1(), b);

        // Delete A in the same pass
        cmd.Delete(a);

        // This should not throw
        cmd.Playback();
    }

    [TestMethod]
    public void RelationshipWithDeadEntityDeletedInBuffer()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create an entity
        cmd.Create();
        var dead = cmd.Playback()[0];

        // Create an entity
        var eb = cmd.Create().Set(new Relational1(), dead);

        // Delete the entity we're referring to in the same buffer
        cmd.Delete(dead);

        cmd.Playback();
        var e = eb.Resolve();

        Assert.IsFalse(e.GetComponentRef<Relational1>().Target.IsAlive());
    }

    [TestMethod]
    public void UnbufferedRelationToBufferedTargetWithSourceDeletedInBuffer()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` in a previous playback
        var ab = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        // Relation target is a BufferedEntity created in the *current* buffer.
        // Using the BufferedEntity overload creates an UnbufferedRelationBinder
        // entry keyed on `a`.
        var targetBuffered = cmd.Create();

        // Set a relation on `a`, then delete `a` in the same buffer
        cmd.Set(a, new Relational1(), targetBuffered);
        cmd.Delete(a);

        // By the time relation bindings are applied, `a` is dead.
        // The binding must be skipped, not throw.
        // Bug: World.GetEntityInfo throws at RelationBindingResolver.cs:108
        using var r1 = cmd.Playback();

        // Target entity was still created correctly
        var target = r1[0];
        Assert.IsTrue(target.IsAlive());

        // The buffer must be left clean: binders cleared, resolver swapped.
        // A subsequent playback must work normally.
        var eb = cmd.Create().Set(new Relational1(), target);
        using var r2 = cmd.Playback();
        var e = r2[0];
        Assert.AreEqual(target, e.GetComponentRef<Relational1>().Target);
    }

    [TestMethod]
    public void RelationBindingWithComponentRemovedBetweenEnqueueAndPlayback()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` and give it a Relational1 component
        var ab = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        var setup = new CommandBuffer(world);
        setup.Set(a, new Relational1());
        setup.Playback();

        // Enqueue a relation binding on `a` in `cmd`
        var tb = cmd.Create();
        cmd.Set(a, new Relational1(), tb);

        // Between enqueue and playback, another buffer removes the component
        // from `a`. All structural changes go through command buffers, so this
        // is the only way to mutate the world "outside" of `cmd`.
        var other = new CommandBuffer(world);
        other.Remove<Relational1>(a);
        other.Playback();

        // `a` no longer has Relational1, but `cmd`'s pending Set re-adds it
        // during structural changes, which run before relation bindings are
        // applied. Playback must not throw.
        using var r = cmd.Playback();
        var target = r[0];

        Assert.IsTrue(a.HasComponent<Relational1>());
        Assert.AreEqual(target, a.GetComponentRef<Relational1>().Target);
    }

    [TestMethod]
    public void SetWithComponentRemovedBetweenEnqueueAndPlayback()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` with a ComponentInt32
        var ab = cmd.Create().Set(new ComponentInt32(5));
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        // Enqueue a Set on `cmd`
        cmd.Set(a, new ComponentInt32(10));

        // Between enqueue and playback, another buffer removes the component
        var other = new CommandBuffer(world);
        other.Remove<ComponentInt32>(a);
        other.Playback();

        // Playback must not throw; the pending Set re-adds the component
        // with the buffered value.
        cmd.Playback();

        Assert.IsTrue(a.HasComponent<ComponentInt32>());
        Assert.AreEqual(10, a.GetComponentRef<ComponentInt32>().Value);
    }

    [TestMethod]
    public void DelayedResolveNullCollectionThrows()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);
        var eb = cmd.Create();

        Assert.Throws<ArgumentNullException>(() =>
        {
            eb.DelayedResolve((ICollection<Entity>)null!);
        });
    }

    [TestMethod]
    public void DelayedResolveNullTargetThrows()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);
        var eb = cmd.Create();

        Assert.Throws<ArgumentNullException>(() =>
        {
            eb.DelayedResolve((CommandBuffer.IDelayedResolveTarget)null!);
        });
    }

    [TestMethod]
    public void DelayedResolveBufferedEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var list0 = new List<Entity>();
        var list1 = new List<Entity>();
        var list2 = new List<Entity>();

        var ab = cmd.Create();
        ab.DelayedResolve(list0);
        ab.DelayedResolve(list1);

        var bb = cmd.Create();
        bb.DelayedResolve(list1);
        bb.DelayedResolve(list2);

        using var _ = cmd.Playback();

        Assert.HasCount(1, list0);
        Assert.HasCount(2, list1);
        Assert.HasCount(1, list2);

        Assert.Contains(ab.Resolve(), list0);
        Assert.Contains(ab.Resolve(), list1);
        Assert.Contains(bb.Resolve(), list1);
        Assert.Contains(bb.Resolve(), list2);
    }

    [TestMethod]
    public void DelayedResolveBufferedEntityTarget()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var list0 = new List<Entity>();
        var list1 = new List<Entity>();
        var list2 = new List<Entity>();

        var ab = cmd.Create();
        ab.DelayedResolve(new DelayedResolveListWrapper(list0));
        ab.DelayedResolve(new DelayedResolveListWrapper(list1));

        var bb = cmd.Create();
        bb.DelayedResolve(new DelayedResolveListWrapper(list1));
        bb.DelayedResolve(new DelayedResolveListWrapper(list2));

        using var _ = cmd.Playback();

        Assert.HasCount(1, list0);
        Assert.HasCount(2, list1);
        Assert.HasCount(1, list2);

        Assert.Contains(ab.Resolve(), list0);
        Assert.Contains(ab.Resolve(), list1);
        Assert.Contains(bb.Resolve(), list1);
        Assert.Contains(bb.Resolve(), list2);
    }

    private class DelayedResolveListWrapper(List<Entity> List)
        : CommandBuffer.IDelayedResolveTarget
    {
        public void Add(Entity entity)
        {
            List.Add(entity);
        }
    }

    [TestMethod]
    public void SingleDelayedResolveBufferedEntity()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var list0 = new List<Entity>();

        var ab = cmd.Create();
        ab.DelayedResolve(list0);
        ab.DelayedResolve(new DelayedResolveListWrapper(list0));

        using var _ = cmd.Playback();

        Assert.HasCount(2, list0);

        Assert.Contains(ab.Resolve(), list0);
        Assert.Contains(ab.Resolve(), list0);
    }

    [TestMethod]
    public void RelationalBindingIsSetOnce()
    {
        var world = new WorldBuilder().Build();

        // Create entities with random integers
        var rng = new Random(3724);
        var cmd = new CommandBuffer(world);
        for (var i = 0; i < 1000; i++)
        {
            var eb = cmd.Create();
            eb.Set(new ComponentInt32(rng.Next())).Set(new RelationalCountSet(), eb);
        }

        cmd.Playback().Dispose();
        
        // Check relation was only set once per entity
        foreach (var (e, c) in world.Query<RelationalCountSet>())
        {
            Assert.AreEqual(e, c.Ref.Target);
            Assert.AreEqual(1, c.Ref.TargetSetCount);
        }

        cmd.Playback().Dispose();

        // Check relation was only set once per entity
        foreach (var (e, c) in world.Query<RelationalCountSet>())
        {
            Assert.AreEqual(e, c.Ref.Target);
            Assert.AreEqual(1, c.Ref.TargetSetCount);
        }
    }

    [TestMethod]
    public void RelationalBindingIsSetOnce_WithOverwrite()
    {
        var world = new WorldBuilder().Build();

        // Create entities with random integers
        var rng = new Random(3724);
        var cmd = new CommandBuffer(world);
        for (var i = 0; i < 1000; i++)
        {
            var eb = cmd.Create();
            eb.Set(new ComponentInt32(rng.Next()));

            eb.Set(new RelationalCountSet(), eb);
            eb.Set(new RelationalCountSet(), eb, CommandBuffer.DuplicateSet.Overwrite);
        }

        cmd.Playback().Dispose();

        // Check relation was only set once per entity
        foreach (var (e, c) in world.Query<RelationalCountSet>())
        {
            Assert.AreEqual(e, c.Ref.Target);
            Assert.AreEqual(1, c.Ref.TargetSetCount);
        }

        cmd.Playback().Dispose();

        // Check relation was only set once per entity
        foreach (var (e, c) in world.Query<RelationalCountSet>())
        {
            Assert.AreEqual(e, c.Ref.Target);
            Assert.AreEqual(1, c.Ref.TargetSetCount);
        }
    }

    [TestMethod]
    public void RemoveAfterUnbufferedRelationSetCancelsBinding()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` in a previous playback
        var ab = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        // Relation target is a BufferedEntity created in the *current* buffer.
        // Using the BufferedEntity overload creates an UnbufferedRelationBinder
        // entry keyed on `a`.
        var targetBuffered = cmd.Create();

        // Set a relation on `a`, then cancel it with Remove<Relational1> in the same buffer.
        // Remove must cancel both the pending set and the pending relation binding.
        cmd.Set(a, new Relational1(), targetBuffered);
        cmd.Remove<Relational1>(a);

        // Playback must complete: `a` should not have Relational1 and the binding must
        // not fire.
        using var r = cmd.Playback();

        var target = r[0];
        Assert.IsTrue(target.IsAlive());
        Assert.IsTrue(a.IsAlive());
        Assert.IsFalse(a.HasComponent<Relational1>());
    }

    [TestMethod]
    public void RemoveAfterUnbufferedRelationSetThenPlainSetDoesNotFireStaleBinding()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` in a previous playback
        var ab = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        var targetBuffered = cmd.Create();

        // Set a relation, cancel it with Remove, then set the component again *without*
        // a relation. The cancelled binding must not fire during playback.
        cmd.Set(a, new Relational1(), targetBuffered);
        cmd.Remove<Relational1>(a);
        cmd.Set(a, new Relational1());

        using var r = cmd.Playback();
        var target = r[0];

        // The component is attached with a default (dead) target.
        Assert.IsTrue(target.IsAlive());
        Assert.IsTrue(a.HasComponent<Relational1>());
        Assert.IsFalse(a.GetComponentRef<Relational1>().Target.IsAlive());
    }

    [TestMethod]
    public void BufferedRelationSetDiscardKeepsFirstValueAndTarget()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var targetA = cmd.Create();
        var targetB = cmd.Create();
        var e = cmd.Create();

        // The second set is discarded, so the first value must survive entirely,
        // including its relation target.
        e.Set(new Relational2(default, 1), targetA);
        e.Set(new Relational2(default, 2), targetB, CommandBuffer.DuplicateSet.Discard);

        using var r = cmd.Playback();

        var entity = r[2];
        Assert.IsTrue(entity.IsAlive());
        Assert.IsTrue(entity.HasComponent<Relational2>());

        // The surviving value is the first one
        Assert.AreEqual(1, entity.GetComponentRef<Relational2>().x);

        // The relation target must be the one from the first (surviving) set, not the discarded one
        Assert.AreEqual(r[0], entity.GetComponentRef<Relational2>().Target);
    }

    [TestMethod]
    public void UnbufferedPlainSetAfterRelationSetDoesNotFireStaleBinding()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` in a previous playback
        var ab = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        resolver.Dispose();

        // Relation target is a BufferedEntity created in the *current* buffer, so the
        // first Set registers a deferred (late-bound) relation binding on `a`.
        var targetBuffered = cmd.Create();

        // Set a relation on `a` with a deferred target, then overwrite it with a plain
        // Set which supplies no relation. The second Set must behave as if the first
        // never happened - the stale binding must not fire.
        cmd.Set(a, new Relational1(), targetBuffered);
        cmd.Set(a, new Relational1());

        using var r = cmd.Playback();
        var target = r[0];

        Assert.IsTrue(target.IsAlive());
        Assert.IsTrue(a.HasComponent<Relational1>());
        // The component carries the default (dead) target from the second Set, not
        // the resolved target from the stale binding of the first Set.
        Assert.IsFalse(a.GetComponentRef<Relational1>().Target.IsAlive());
    }

    [TestMethod]
    public void BufferedPlainSetOverwriteAfterRelationSetDoesNotFireStaleBinding()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        var eb = cmd.Create();
        var targetBuffered = cmd.Create();

        // First set: relation with a deferred BufferedEntity target.
        eb.Set(new Relational1(), targetBuffered);

        // Second set: plain overwrite with no relation. `Overwrite` promises the later
        // value supersedes the earlier one - the stale binding must not fire.
        eb.Set(new Relational1(), CommandBuffer.DuplicateSet.Overwrite);

        using var r = cmd.Playback();

        var ebEntity = r[0];
        var target = r[1];

        Assert.IsTrue(target.IsAlive());
        Assert.IsTrue(ebEntity.HasComponent<Relational1>());
        // The component carries the default (dead) target from the second Set, not
        // the resolved target from the stale binding of the first Set.
        Assert.IsFalse(ebEntity.GetComponentRef<Relational1>().Target.IsAlive());
    }

    [TestMethod]
    public void UnbufferedExplicitTargetSetAfterRelationSetDoesNotFireStaleBinding()
    {
        var world = new WorldBuilder().Build();
        var cmd = new CommandBuffer(world);

        // Create entity `a` and an explicit relation target in a previous playback
        var ab = cmd.Create();
        var tb = cmd.Create();
        var resolver = cmd.Playback();
        var a = ab.Resolve();
        var explicitTarget = tb.Resolve();
        resolver.Dispose();

        // Relation target is a BufferedEntity created in the *current* buffer, so the
        // first Set registers a deferred (late-bound) relation binding on `a`.
        var targetBuffered = cmd.Create();

        // First set: relation with a deferred target.
        cmd.Set(a, new Relational1(), targetBuffered);

        // Second set: relation with an explicit, eagerly-resolved Entity target. The
        // stale binding must not fire and clobber the explicit target.
        cmd.Set(a, new Relational1(), explicitTarget);

        using var r = cmd.Playback();
        var target = r[0];

        Assert.IsTrue(target.IsAlive());
        Assert.IsTrue(a.HasComponent<Relational1>());
        // The component carries the explicit target from the second Set, not the
        // resolved target from the stale binding of the first Set.
        Assert.AreEqual(explicitTarget, a.GetComponentRef<Relational1>().Target);
    }

    [TestMethod]
    public void BufferRemainsUsableAfterFailedPlayback()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Create an entity carrying a disposable which throws when disposed
        var eb = buffer.Create().Set(new TestDisposableThrows());
        using var resolver = buffer.Playback();
        var entity = eb.Resolve();

        // Overwriting the component disposes the old value mid-playback, which throws.
        // The exception must propagate...
        buffer.Set(entity, new TestDisposableThrows());
        Assert.Throws<InvalidOperationException>(() =>
        {
            buffer.Playback();
        });

        // ...but the buffer must not be left in a corrupted state. The failed
        // playback's pending changes must not be re-applied, and subsequent work
        // must succeed normally.
        var ab = buffer.Create().Set(new ComponentInt32(1));
        var bb = buffer.Create().Set(new ComponentInt32(2));
        using var resolver2 = buffer.Playback();
        var a = ab.Resolve();
        var b = bb.Resolve();

        Assert.IsTrue(a.IsAlive());
        Assert.IsTrue(b.IsAlive());
        Assert.AreEqual(1, a.GetComponentRef<ComponentInt32>().Value);
        Assert.AreEqual(2, b.GetComponentRef<ComponentInt32>().Value);
    }

    [TestMethod]
    public void CannotModifyBufferDuringPlaybackViaBufferedEntity()
    {
        var world = new WorldBuilder().Build();
        var buffer = new CommandBuffer(world);

        // Bind a delayed resolve which attempts to modify the buffer *during* playback.
        // The version has not been bumped yet at this point (it happens after buffered
        // entities are created), so `CheckIsMutable` passes and the modification reaches
        // `SetBuffered` - which must reject it rather than mutating the buffer mid-playback.
        var eb = buffer.Create();
        eb.DelayedResolve(new ReentrantSetTarget(eb));

        Assert.Throws<InvalidOperationException>(() =>
        {
            buffer.Playback();
        });
    }

    private sealed class ReentrantSetTarget(CommandBuffer.BufferedEntity eb)
        : CommandBuffer.IDelayedResolveTarget
    {
        public void Add(Entity entity)
        {
            // This must throw - the buffer is being played back
            eb.Set(new Component0());
        }
    }
}