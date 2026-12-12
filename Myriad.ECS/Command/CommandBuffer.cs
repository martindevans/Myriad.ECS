using Myriad.ECS.Allocations;
using Myriad.ECS.Collections;
using Myriad.ECS.Components;
using Myriad.ECS.IDs;
using Myriad.ECS.Queries;
using Myriad.ECS.Worlds;
using Myriad.ECS.Worlds.Archetypes;
using System.Buffers;
using System.Diagnostics;

namespace Myriad.ECS.Command;

/// <summary>
/// Buffers up modifications to entities and replays them all at once.
/// </summary>
public sealed partial class CommandBuffer
{
    private uint _version;

    /// <summary>
    /// The <see cref="World"/> this <see cref="CommandBuffer"/> is modifying
    /// </summary>
    public World World { get; }

    /// <summary>
    /// Collection of all components to be set onto entities
    /// </summary>
    private readonly ComponentSetterCollection _setters = new();

    private readonly List<BufferedEntityData> _bufferedSets = [ ];

    private readonly Dictionary<EntityId, EntityModificationData> _entityModifications = [ ];
    private readonly List<EntityId> _deletes = [ ];
    private readonly List<QueryDescription> _archetypeDeletes = [ ];
    private readonly OrderedListSet<EntityId> _maybeAddingPhantomComponent = [ ];

    private readonly OrderedListSet<ComponentID> _tempComponentIdSet = [ ];

    private readonly BufferedRelationBinder _bufferedRelationBindings;
    private readonly UnbufferedRelationBinder _unbufferedRelationBindings;

    private readonly OrderedListSet<long> _tmpBlockSet = [ ];
    
    private Resolver _nextResolver;

    private bool _playing;

    /// <summary>
    /// Create a new <see cref="CommandBuffer"/> for the given <see cref="World"/>
    /// </summary>
    /// <param name="world"></param>
    public CommandBuffer(World world)
    {
        World = world;

        _nextResolver = Pool<Resolver>.Get();
        _nextResolver.Configure(this);

        _bufferedRelationBindings = new(world);
        _unbufferedRelationBindings = new(world);
    }

    #region playback
    private void CheckNotPlaying()
    {
        if (_playing)
            throw new InvalidOperationException("Cannot modify a CommandBuffer while it is being played back");
    }

    /// <summary>
    /// Apply all of the operations in this buffer to the <see cref="World"/>.
    /// </summary>
    /// <remarks>If an exception is thrown during playing the world is in an unknown state
    /// with some of the changes applied and some not. The CommandBuffer is cleared and is
    /// safe to re-use.</remarks>
    /// <returns></returns>
    public Resolver Playback()
    {
        CheckNotPlaying();

        _playing = true;
        try
        {
            // Create a new blocker which tracks what archetypes we've blocked on
            _tmpBlockSet.Clear();
            var blocker = new Blocker(_tmpBlockSet);

            // Use this resolver for this playback
            var resolver = _nextResolver;

            // Lazy command buffer accumulates any changes caused by applying this command buffer
            var lazy = new LazyCommandBuffer(World);

            // Delete entities, this must occur before structural changes because it may trigger new structural changes
            // by adding a new phantom component.
            DeleteEntities(ref lazy, ref blocker);

            // Create buffered entities.
            CreateBufferedEntities(resolver, ref blocker);

            // Structural changes (add/remove components)
            ApplyStructuralChanges(ref lazy, ref blocker);

            // Dispose all disposable components which were enqueued but were never attached to an Entity
            _setters.DisposeAllOverwritten(ref lazy);

            // Clear all temporary state
            _maybeAddingPhantomComponent.Clear();
            _setters.Clear();
            _entityModifications.Clear();
            _tempComponentIdSet.Clear();
            _archetypeEdges.Clear();

            // Update the version of this buffer, invalidating all buffered entities for further modification
            unchecked
            {
                _version++;
            }

            // Apply all late-bound relationships (this requires using the resolver, so must be done after the version bump)
            _bufferedRelationBindings.Apply(resolver, ref blocker);
            _bufferedRelationBindings.Clear();
            _unbufferedRelationBindings.Apply(resolver, ref blocker);
            _unbufferedRelationBindings.Clear();

            // Apply any changes caused by these changes
            if (lazy.TryGetBuffer(out var lazyBuffer))
            {
                lazyBuffer.Playback().Dispose();
                World.ReturnCommandBuffer(lazyBuffer);
            }

            // Create a resolver ready to use in the future
            _nextResolver = Pool<Resolver>.Get();
            _nextResolver.Configure(this);

            // Return the resolver
            return resolver;
        }
        catch
        {
            // Clear the buffer, not returning anything to pools. We don't know what state
            // things are in - some of them may have already been returned to the pool
            // and it's vital not to return them a second time!
            //
            // We also can't dispose anything here. Some values have been written to this ECS
            // already, so we no longer own them. Disposing here would cause double-dispose later.
            // Better to leak ownership than risk double disposal.
            Clear(recycle: false, dispose: false);

            throw;
        }
        finally
        {
            // Clean up
            _tmpBlockSet.Clear();

            // Finished playback
            _playing = false;
        }
    }

    private void DeleteEntities(ref LazyCommandBuffer lazy, ref Blocker blocker)
    {
        // Delete entities specified by query, dropping entire archetypes.
        if (_archetypeDeletes.Count > 0)
        {
            foreach (var query in _archetypeDeletes)
            {
                foreach (var match in query.GetArchetypes())
                {
                    if (match.Archetype.EntityCount == 0)
                        continue;

                    World.DeleteImmediate(match.Archetype, ref lazy, blockSrc:true, blockDst:true, ref blocker);
                }
            }

            _archetypeDeletes.Clear();
        }

        // Deleted specific entities
        if (_deletes.Count > 0)
        {
            foreach (var delete in _deletes)
            {
                // Get info for this entity, early exiting on dead entities
                var dummy = default(EntityInfo);
                var info = World.GetEntityInfo(delete, ref dummy, out var isAlreadyDead);
                if (isAlreadyDead)
                {
                    // If there are any modifications enqueued for this entity, delete them
                    if (_entityModifications.Remove(delete, out var mod))
                    {
                        if (mod.Sets != null)
                        {
                            _setters.Dispose(mod.Sets, ref lazy, clear: true);
                            Pool.Return(mod.Sets);
                        }

                        if (mod.Removes != null)
                        {
                            mod.Removes.Clear();
                            Pool.Return(mod.Removes);
                        }
                    }

                    continue;
                }

                // Either mark it as a phantom, or really delete it
                var archetype = info.Chunk.Archetype;
                if (archetype is { IsPhantom: false, HasPhantomComponents: true } || IsAddingPhantomComponent(delete, archetype))
                {
                    // It has phantom components and isn't yet a phantom. Add a Phantom component.
                    InternalSet(delete, new Phantom());
                }
                else
                {
                    // Block on the archetype before making changes
                    blocker.Block(archetype);

                    // Delete entity. Not blocking is safe because we blocked on this archetype just above.
                    World.DeleteImmediate(delete, ref lazy, block:false);

                    // Return objects to pools
                    if (_entityModifications.Remove(delete, out var mod))
                    {
                        if (mod.Sets != null)
                        {
                            _setters.Dispose(mod.Sets, ref lazy, clear: true);
                            Pool.Return(mod.Sets);
                        }

                        if (mod.Removes != null)
                        {
                            mod.Removes.Clear();
                            Pool.Return(mod.Removes);
                        }
                    }
                }
            }

            _deletes.Clear();
        }

        // Check if this entity should not be deleted, because a phantom component is being added
        bool IsAddingPhantomComponent(EntityId entity, Archetype archetype)
        {
            // Is it already a phantom?
            if (archetype.IsPhantom)
                return false;

            // Is it possible that we might be adding a phantom component?
            if (!_maybeAddingPhantomComponent.Contains(entity))
                return false;

            // Are there any pending entity modifications?
            if (!_entityModifications.TryGetValue(entity, out var mod) || mod.Sets == null)
                return false;

            // Do any of the mods add a phantom component
            foreach (var key in mod.Sets.Keys)
                if (key.IsPhantomComponent)
                    return true;

            return false;
        }
    }

    private void ApplyStructuralChanges(ref LazyCommandBuffer lazy, ref Blocker blocker)
    {
        if (_entityModifications.Count == 0)
            return;

        // Calculate the new archetype for the entity
        foreach (var (entity, mod) in _entityModifications)
        {
            // Try to get entity info for this entity
            var dummy = default(EntityInfo);
            ref var info = ref World.GetEntityInfo(entity, ref dummy, out var isDummy);

            // Skip entities that have been deleted since this was enqueued
            if (isDummy)
            {
                _setters.Dispose(mod.Sets, ref lazy, clear:true);

                if (mod.Sets != null)
                {
                    mod.Sets.Clear();
                    Pool.Return(mod.Sets);
                }

                if (mod.Removes != null)
                {
                    mod.Removes.Clear();
                    Pool.Return(mod.Removes);
                }

                continue;
            }

            // Get the archetype the entity is currently in
            var currentArchetype = info.Chunk.Archetype;

            // Block on parallel work touching this archetype
            blocker.Block(currentArchetype);

            // Set all of the current archetype components
            _tempComponentIdSet.Clear();
            _tempComponentIdSet.UnionWith(currentArchetype.Components);
            var moveRequired = false;

            // Calculate the hash and component set of the new archetype
            var hash = currentArchetype.Hash;
            if (mod.Sets != null)
            {
                foreach (var id in mod.Sets.Keys)
                {
                    if (_tempComponentIdSet.Add(id))
                    {
                        hash = hash.Toggle(id);
                        moveRequired = true;
                    }
                }
            }
            if (mod.Removes != null)
            {
                foreach (var id in mod.Removes)
                {
                    if (_tempComponentIdSet.Remove(id))
                    {
                        hash = hash.Toggle(id);
                        moveRequired = true;
                    }
                }

                // Recycle remove set
                mod.Removes.Clear();
                Pool.Return(mod.Removes);
            }

            // Check if the entity will have any phantom components after this change
            var destHasPhantomComponents = _tempComponentIdSet.Any(static a => a.IsPhantomComponent);

            // Entity must be auto deleted if, after the change, it will be a `Phantom` but not have any phantom components
            var autodelete = _tempComponentIdSet.Contains(ComponentID<Phantom>.ID) && !destHasPhantomComponents;
            if (autodelete)
            {
                // Delete entity, not blocking is safe because we blocked on the archetype
                World.DeleteImmediate(entity, ref lazy, block:false);

                // Clean up any pending sets
                if (mod.Sets != null)
                    _setters.Dispose(mod.Sets, ref lazy, clear:true);
            }
            else
            {
                // Get a row handle for the entity, moving it to a new archetype first if necessary
                ref var dest = ref info;
                if (moveRequired)
                {
                    // Get the new archetype we're moving to
                    var newArchetype = World.GetOrCreateArchetype(_tempComponentIdSet, hash);

                    // Block on the destination
                    blocker.Block(newArchetype);

                    // Migrate the entity across
                    // Safe to not block, we blocked on the source archetype (near the top) and the dst archetype (just now)
                    dest = ref World.MigrateEntity(entity, newArchetype, ref lazy, blockSrc:false, blockDst:false);
                }

                // Run all setters
                if (mod.Sets != null)
                {
                    foreach (var set in mod.Sets.Values)
                    {
                        // If we're setting (and overwriting) a disposable component then we need to dispose the old value
                        if (set.ID.IsDisposableComponent)
                        {
                            // Check if the source archetype had this component, which means we're overwriting it
                            if (currentArchetype.HasDisposableComponents && currentArchetype.HasComponent(set.ID))
                            {
                                // Dispose the old value
                                Disposer.Get(set.ID).Dispose(dest.Chunk, dest.RowIndex, ref lazy);
                            }
                        }

                        _setters.Write(set, in dest);
                    }
                }
            }

            // Recycle setters
            if (mod.Sets != null)
            {
                mod.Sets.Clear();
                Pool.Return(mod.Sets);
            }
        }
    }

    private void CreateBufferedEntities(Resolver resolver, ref Blocker blocker)
    {
        if (_bufferedSets.Count == 0)
            return;

        _tempComponentIdSet.Clear();

        // Keep a map from archetype key -> archetype. This means we only need to calculate it once
        // per archetype key.
        var archetypeLookup = ArrayPool<Archetype>.Shared.Rent(_archetypeEdges.Count + 1);
        Array.Clear(archetypeLookup, 0, archetypeLookup.Length);
        try
        {
            for (var i = 0; i < _bufferedSets.Count; i++)
            {
                var bufferedData = _bufferedSets[i];
                var components = bufferedData.Setters;

                var archetype = GetArchetype(bufferedData, archetypeLookup);

                // Ensure no parallel work is touching this archetype
                blocker.Block(archetype);

                // Allocate entity. Not blocking is safe because we blocked on the archetype above
                var slot = archetype.CreateEntity(out var entity, block:false);

                // Store the new ID in the resolver so it can be retrieved later
                resolver.Lookup.Add(bufferedData.Id, entity);

                // Write the components into the entity
                foreach (var setter in components.Values)
                    _setters.Write(setter, in slot);

                // Recycle
                components.Clear();
                Pool.Return(components);

                // Apply delayed resolves
                bufferedData.DoDelayedResolves(entity.ToEntity(World));
            }

            _bufferedSets.Clear();
            _tempComponentIdSet.Clear();
        }
        finally
        {
            ArrayPool<Archetype>.Shared.Return(archetypeLookup);
        }
    }

    private Archetype GetArchetype(BufferedEntityData entityData, Archetype?[] archetypeLookup)
    {
        // Check the cache
        if (entityData.ArchetypeKey >= 0)
        {
            var a = archetypeLookup[entityData.ArchetypeKey];
            if (a != null)
                return a;
        }

        // Get the archetype
        var archetype = World.GetOrCreateArchetype(entityData.Setters);

        // If the node ID is positive, cache it
        if (entityData.ArchetypeKey >= 0)
            archetypeLookup[entityData.ArchetypeKey] = archetype;

        return archetype;
    }
    #endregion

    #region clear
    /// <summary>
    /// Clear this <see cref="CommandBuffer"/>
    /// </summary>
    public void Clear()
    {
        CheckNotPlaying();

        Clear(recycle:true, dispose:true);
    }

    private void Clear(bool recycle, bool dispose)
    {
        if (recycle)
        {
            for (var i = 0; i < _bufferedSets.Count; i++)
            {
                var item = _bufferedSets[i];

                item.Setters.Clear();
                Pool.Return(item.Setters);

                if (item.DelayedResolves != null)
                {
                    item.DelayedResolves.Clear();
                    Pool.Return(item.DelayedResolves);
                }

                if (item.DelayedResolvesTgts != null)
                {
                    item.DelayedResolvesTgts.Clear();
                    Pool.Return(item.DelayedResolvesTgts);
                }
            }
        }
        _bufferedSets.Clear();

        if (recycle)
        {
            foreach (var (_, data) in _entityModifications)
            {
                if (data.Removes != null)
                {
                    data.Removes.Clear();
                    Pool.Return(data.Removes);
                }

                if (data.Sets != null)
                {
                    data.Sets.Clear();
                    Pool.Return(data.Sets);
                }
            }
        }
        _entityModifications.Clear();

        _archetypeEdges.Clear();

        _deletes.Clear();
        _archetypeDeletes.Clear();
        _maybeAddingPhantomComponent.Clear();
        _tempComponentIdSet.Clear();
        _bufferedRelationBindings.Clear(recycle);
        _unbufferedRelationBindings.Clear(recycle);

        unchecked { _version++; }
        _nextResolver.Dispose();
        _nextResolver = Pool<Resolver>.Get();
        _nextResolver.Configure(this);

        if (dispose)
        {
            try
            {
                // We can't actually make any changes, but we do still need the lazy buffer
                var lazy = new LazyCommandBuffer(World);

                // This can throw (if disposal throws)
                _setters.ClearAndDispose(ref lazy, recycle);

                // If a lazy buffer was created, clear it and return to the pool
                if (lazy.TryGetBuffer(out var cmd))
                {
                    cmd.Clear();
                    if (recycle)
                        World.ReturnCommandBuffer(cmd);
                }
            }
            catch
            {
                _setters.Clear(recycle: false);
                throw;
            }
        }
        else
        {
            // If not disposing just clear without running disposers. This might leak, but that's
            // what the caller opted into
            _setters.Clear(recycle);
        }
    }
    #endregion

    /// <summary>
    /// Create a new <see cref="Entity"/> in the world.
    /// </summary>
    /// <returns></returns>
    public BufferedEntity Create()
    {
        CheckNotPlaying();

        // Get a set to hold all of the component setters
        var set = Pool<Dictionary<ComponentID, ComponentSetterCollection.SetterId>>.Get();
        set.Clear();

        // Store this entity in the collection of entities
        // Put it in aggregate node 0 (i.e. no components)
        var id = (uint)_bufferedSets.Count;
        _bufferedSets.Add(new BufferedEntityData(id, set));
        
        return new BufferedEntity(id, this, _nextResolver);
    }

    private bool SetBuffered<T>(uint id, T value, DuplicateSet duplicateMode)
        where T : IComponent
    {
        CheckNotPlaying();

        Debug.Assert(id < _bufferedSets.Count, "Unknown entity ID in SetBuffered");

        if (typeof(T) == typeof(Phantom))
            throw new InvalidOperationException("Cannot manually attach `Phantom` component to an entity");

        var bufferedData = _bufferedSets[(int)id];
        var setters = bufferedData.Setters;

        var key = ComponentID<T>.ID;

        bool didSet;

        if (setters.TryGetValue(key, out var existing))
        {
            switch (duplicateMode)
            {
                case DuplicateSet.Overwrite:
                    didSet = true;
                    _setters.Overwrite(existing, value);
                    break;
                case DuplicateSet.Discard:
                    didSet = false;
                    if (key.IsDisposableComponent)
                        _setters.Discard(value);
                    break;
                case DuplicateSet.Throw:
                    throw new InvalidOperationException("Cannot set the same component twice onto a buffered entity");

                /* dotcover disable */
                default:
                    throw new ArgumentOutOfRangeException(nameof(duplicateMode), duplicateMode, null);
                /* dotcover enable */
            }
        }
        else
        {
            // Add to global collection of setters
            var setterIndex = _setters.Add(value);

            // Store the index in the per-entity collection
            setters.Add(key, setterIndex);

            // Update node id. Skip it if it's in node -1, once an entity is
            // marked as node -1 it's been opted out of aggregation.
            if (bufferedData.ArchetypeKey != -1)
            {
                bufferedData.ArchetypeKey = GetArchetypeKey(bufferedData.ArchetypeKey, key);
                _bufferedSets[(int)id] = bufferedData;
            }

            didSet = true;
        }

        // If there was already a relational binding, remove it now.
        if (didSet)
            _bufferedRelationBindings.Destroy<T>(new BufferedEntity(id, this, _nextResolver));

        return didSet;
    }

    private void SetBuffered<T>(uint id, T value, BufferedEntity relation, DuplicateSet duplicateMode)
        where T : IEntityRelationSetter
    {
        CheckNotPlaying();

        if (relation._buffer != this)
            throw new ArgumentException("Target of relation must be BufferedEntity from the same CommandBuffer", nameof(relation));
        relation.CheckIsMutable();

        if (SetBuffered(id, value, duplicateMode))
            _bufferedRelationBindings.Create<T>(new BufferedEntity(id, this, _nextResolver), relation);
    }

    private void BindDelayedResolve(uint id, ICollection<Entity> output)
    {
        CheckNotPlaying();

        Debug.Assert(id < _bufferedSets.Count, "Unknown entity ID in BindDelayedResolve");

        var bufferedData = _bufferedSets[(int)id];

        // If possible, store this delayed resolve in the field. If the field is already in use, fall back to the list.
        if (bufferedData.SingleDelayedResolve == null)
        {
            bufferedData.SingleDelayedResolve = output;

            // Struct was modified, we must put it back into the list
            _bufferedSets[(int)id] = bufferedData;
        }
        else
        {
            // Check if we need to allocate the list
            if (bufferedData.DelayedResolves == null)
            {
                bufferedData.DelayedResolves = Pool<List<ICollection<Entity>>>.Get();
                _bufferedSets[(int)id] = bufferedData;
            }

            // Add to the collection
            bufferedData.DelayedResolves.Add(output);
        }
    }

    private void BindDelayedResolve(uint id, IDelayedResolveTarget output)
    {
        CheckNotPlaying();

        Debug.Assert(id < _bufferedSets.Count, "Unknown entity ID in BindDelayedResolve");

        var bufferedData = _bufferedSets[(int)id];

        // If possible, store this delayed resolve in the field. If the field is already in use, fall back to the list.
        if (bufferedData.SingleDelayedResolveTgt == null)
        {
            bufferedData.SingleDelayedResolveTgt = output;

            // Struct was modified, we must put it back into the list
            _bufferedSets[(int)id] = bufferedData;
        }
        else
        {
            // Check if we need to allocate the list
            if (bufferedData.DelayedResolvesTgts == null)
            {
                bufferedData.DelayedResolvesTgts = Pool<List<IDelayedResolveTarget>>.Get();

                // Struct was modified, we must put it back into the list
                _bufferedSets[(int)id] = bufferedData;
            }

            // Add to the collection
            bufferedData.DelayedResolvesTgts.Add(output);
        }
    }

    /// <summary>
    /// Add or overwrite a component attached to an entity
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="entity"></param>
    /// <param name="value"></param>
    public void Set<T>(Entity entity, T value)
        where T : IComponent
    {
        CheckNotPlaying();

        if (entity.World != World)
            throw new ArgumentException("Cannot Set<T> an Entity from another World", nameof(entity));
        if (typeof(T) == typeof(Phantom))
            throw new InvalidOperationException("Cannot manually attach `Phantom` component to an entity");

        // Redirect to bind to self
        if (typeof(T) == typeof(SelfReference))
            Set(entity, new SelfReference(), entity);
        else
            InternalSet(entity, value);
    }

    /// <summary>
    /// Add or overwrite a component attached to an entity
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="entity"></param>
    /// <param name="value"></param>
    /// <param name="relation">When this buffer is played back the given buffered entity will be set into the component</param>
    public void Set<T>(Entity entity, T value, BufferedEntity relation)
        where T : IEntityRelationSetter
    {
        CheckNotPlaying();

        if (entity.World != World)
            throw new ArgumentException("Cannot Set<T> an Entity from another World", nameof(entity));
        if (typeof(T) == typeof(SelfReference))
            throw new InvalidOperationException("Cannot bind `SelfReference` to another Entity");

        InternalSet(entity, value, relation);
    }

    /// <summary>
    /// Add or overwrite a component attached to an entity
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="entity"></param>
    /// <param name="value"></param>
    /// <param name="relation"></param>
    public void Set<T>(Entity entity, T value, Entity relation)
        where T : IEntityRelationSetter
    {
        CheckNotPlaying();

        if (entity.World != World)
            throw new ArgumentException("Cannot Set<T> an Entity from another World", nameof(entity));
        if (relation.World != World)
            throw new ArgumentException("Cannot Set<T> a relation targeting an Entity from another World", nameof(relation));
        if (typeof(T) == typeof(SelfReference) && entity != relation)
            throw new InvalidOperationException("Cannot bind `SelfReference` to another Entity");

        value.Target = relation;
        InternalSet(entity, value);
    }

    private void InternalSet<T>(EntityId entity, T value)
        where T : IComponent
    {
        var mod = GetModificationData(entity, true, false);

        // Create a setter and store it in the list (recycling the old one, if it's there)
        var id = ComponentID<T>.ID;
        if (mod.Sets!.TryGetValue(id, out var existing))
        {
            _setters.Overwrite(existing, value);
        }
        else
        {
            var index = _setters.Add(value);
            mod.Sets!.Add(id, index);
        }

        // Check if this is a phantom component being added
        if (id.IsPhantomComponent)
            _maybeAddingPhantomComponent.Add(entity);

        // Remove it from the "remove" set. In case it was previously removed
        mod.Removes?.Remove(id);
        
        // If there is a pending relational binding for this type, remove it.
        _unbufferedRelationBindings.Destroy<T>(entity);
    }

    private void InternalSet<T>(Entity entity, T value, BufferedEntity relation)
        where T : IEntityRelationSetter
    {
        if (relation._buffer != this)
            throw new ArgumentException("Target of relation must be BufferedEntity from the same CommandBuffer", nameof(relation));
        relation.CheckIsMutable();

        InternalSet(entity, value);
        _unbufferedRelationBindings.Create<T>(entity, relation);
    }

    /// <summary>
    /// Remove a component attached to an entity.
    /// Removing a component that the entity does not have, or from a dead entity, is <b>valid</b>, it's just a no-op.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="entity"></param>
    public void Remove<T>(Entity entity)
        where T : IComponent
    {
        CheckNotPlaying();

        if (entity.World != World)
            throw new ArgumentException("Cannot Remove<T> an Entity from another World", nameof(entity));
        if (typeof(T) == typeof(Phantom))
            throw new InvalidOperationException("Cannot remove `Phantom` component from an entity");

        var mod = GetModificationData(entity, ensureSet:false, ensureRemove:true);

        // Add a remover to the list
        var id = ComponentID<T>.ID;
        mod.Removes!.Add(id);

        // Remove it from setters. Call to Abandon is required for disposable values to ensure they are disposed.
        if (mod.Sets != null)
            if (mod.Sets.Remove(id, out var removed))
                _setters.Abandon<T>(removed);

        // Remove from relational bindings
        _unbufferedRelationBindings.Destroy<T>(entity);
    }

    /// <summary>
    /// Delete an entity.
    /// </summary>
    /// <remarks>These entity IDs <b>must</b> be from this world, this is not checked.</remarks>
    /// <param name="entity"></param>
    public void Delete(EntityId entity)
    {
        CheckNotPlaying();

        _deletes.Add(entity);
    }

    /// <summary>
    /// Delete an entity
    /// </summary>
    /// <param name="entity"></param>
    public void Delete(Entity entity)
    {
        CheckNotPlaying();

        if (entity.World != World)
            throw new ArgumentException("Cannot delete an Entity from another World", nameof(entity));
        _deletes.Add(entity);
    }

    /// <summary>
    /// Bulk delete entities
    /// </summary>
    /// <param name="entities"></param>
    public void Delete(List<Entity> entities)
    {
        CheckNotPlaying();

        foreach (var entity in entities)
            if (entity.World != World)
                throw new ArgumentException("Cannot delete an Entity from another World", nameof(entity));

        _deletes.EnsureCapacity(_deletes.Count + entities.Count);
        foreach (var entity in entities)
            _deletes.Add(entity);
    }

    /// <summary>
    /// Bulk delete entities
    /// </summary>
    /// <remarks>These entity IDs <b>must</b> be from this world, this is not checked.</remarks>
    /// <param name="entities"></param>
    public void Delete(List<EntityId> entities)
    {
        CheckNotPlaying();

        _deletes.EnsureCapacity(_deletes.Count + entities.Count);
        foreach (var entity in entities)
            Delete(entity);
    }

    /// <summary>
    /// Bulk delete all entities which match the given query
    /// </summary>
    /// <param name="entities"></param>
    public void Delete(QueryDescription entities)
    {
        CheckNotPlaying();

        if (entities.World != World)
            throw new ArgumentException("Cannot use QueryDescription from one World with CommandBuffer for another World");

        _archetypeDeletes.Add(entities);
    }

    private EntityModificationData GetModificationData(EntityId entity, bool ensureSet, bool ensureRemove)
    {
        // Add it if it's missing
        if (!_entityModifications.TryGetValue(entity, out var existing))
        {
            var mod = new EntityModificationData(
                ensureSet ? Pool<Dictionary<ComponentID, ComponentSetterCollection.SetterId>>.Get() : null,
                ensureRemove ? Pool<OrderedListSet<ComponentID>>.Get() : null
            );
            mod.Sets?.Clear();
            mod.Removes?.Clear();

            _entityModifications.Add(entity, mod);

            return mod;
        }
        else
        {
            // Found it, now modify it (if necessary)
            var mod = existing;

            var overwrite = false;
            if (mod.Sets == null && ensureSet)
            {
                mod.Sets = Pool<Dictionary<ComponentID, ComponentSetterCollection.SetterId>>.Get();
                overwrite = true;
            }

            if (mod.Removes == null && ensureRemove)
            {
                mod.Removes = Pool<OrderedListSet<ComponentID>>.Get();
                overwrite = true;
            }

            if (overwrite)
                _entityModifications[entity] = mod;

            return mod;
        }
    }

    /// <summary>
    /// Data about a new entity being created
    /// </summary>
    private record struct BufferedEntityData
    {
        /// <summary>ID of this buffered entity, used in resolver to get actual entity</summary>
        public uint Id { get; }

        /// <summary>All setters to be run on this entity</summary>
        public Dictionary<ComponentID, ComponentSetterCollection.SetterId> Setters { get; }

        /// <summary>The "Node ID" of this entity, all buffered entities with the same node ID are in the same archetype (except -1)</summary>
        public int ArchetypeKey { get; set; }

        /// <summary>
        /// A collection to add this entity to when it's created. If this is non-null then the <see cref="DelayedResolves"/> list must be allocated and used instead.
        /// </summary>
        public ICollection<Entity>? SingleDelayedResolve;

        /// <summary>
        /// Collections to add this entity to when it's created
        /// </summary>
        public List<ICollection<Entity>>? DelayedResolves;

        /// <summary>
        /// A collection to add this entity to when it's created. If this is non-null then the <see cref="DelayedResolvesTgts"/> list must be allocated and used instead.
        /// </summary>
        public IDelayedResolveTarget? SingleDelayedResolveTgt;

        /// <summary>
        /// Collections to add this entity to when it's created
        /// </summary>
        public List<IDelayedResolveTarget>? DelayedResolvesTgts;

        /// <summary>
        /// Data about a new entity being created
        /// </summary>
        /// <param name="id">ID of this buffered entity, used in resolver to get actual entity</param>
        /// <param name="setters">All setters to be run on this entity</param>
        public BufferedEntityData(uint id, Dictionary<ComponentID, ComponentSetterCollection.SetterId> setters)
        {
            Id = id;
            Setters = setters;
            DelayedResolves = null;
        }

        internal void DoDelayedResolves(Entity entity)
        {
            // Do the fields
            SingleDelayedResolve?.Add(entity);
            SingleDelayedResolve = null;
            SingleDelayedResolveTgt?.Add(entity);
            SingleDelayedResolveTgt = null;

            // ICollection bindings
            if (DelayedResolves is List<ICollection<Entity>> delayed)
            {
                foreach (var item in delayed)
                    item.Add(entity);

                delayed.Clear();
                Pool.Return(delayed);
            }

            // IDelayedResolveTarget bindings
            if (DelayedResolvesTgts is List<IDelayedResolveTarget> delayedTgts)
            {
                foreach (var item in delayedTgts)
                    item.Add(entity);

                delayedTgts.Clear();
                Pool.Return(delayedTgts);
            }
        }
    }

    private record struct EntityModificationData(Dictionary<ComponentID, ComponentSetterCollection.SetterId>? Sets, OrderedListSet<ComponentID>? Removes);

    /// <summary>
    /// Indicates how multiple Set operations enqueued for the same entity in this buffer should that be handled
    /// </summary>
    public enum DuplicateSet
    {
        /// <summary>
        /// The later set value should overwrite the earlier one.<br />
        /// <code>Set(A); Set(B);</code>
        /// Would result in `B`
        /// </summary>
        Overwrite,

        /// <summary>
        /// The later set value should be discarded.<br />
        /// <code>Set(A); Set(B);</code>
        /// Would result in `A`
        /// </summary>
        Discard,

        /// <summary>
        /// The later set value should throw an exception.
        /// </summary>
        Throw,
    }
}