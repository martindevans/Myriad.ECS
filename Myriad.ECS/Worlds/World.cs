using System.Collections.Concurrent;
using Myriad.ECS.Collections;
using Myriad.ECS.Command;
using Myriad.ECS.IDs;
using Myriad.ECS.Locks;
using Myriad.ECS.Queries;
using Myriad.ECS.Worlds.Archetypes;

namespace Myriad.ECS.Worlds;

/// <summary>
/// A world contains all entities.
/// </summary>
public sealed partial class World
    : IDisposable
{
    /// <summary>
    /// Get the <see cref="IWorldArchetypeSafetyManager"/> which is attached to this world
    /// </summary>
    public IWorldArchetypeSafetyManager LockManager { get; }

    private readonly List<Archetype> _archetypes = [ ];
    private readonly Dictionary<ArchetypeHash, List<Archetype>> _archetypesByHash = [ ];

    // Keep track of dead entities so their ID can be re-used
    private readonly List<EntityId> _deadEntities = [ ];
    private int _nextEntityId = 1;

    private readonly SegmentedList<EntityInfo> _entities = new(1024);

    /// <summary>
    /// Get a list of all archetypes in this <see cref="World"/>
    /// </summary>
    public IReadOnlyList<Archetype> Archetypes => _archetypes;
    internal int ArchetypesCount => _archetypes.Count;

    private readonly ConcurrentBag<CommandBuffer> _commandBufferPool = [ ];

    internal World(IWorldArchetypeSafetyManager locks)
    {
        LockManager = locks;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        var lazy = new LazyCommandBuffer(this);

        foreach (var archetype in _archetypes)
            archetype.Dispose(ref lazy);

        if (lazy.TryGetBuffer(out var buffer))
            buffer.Clear();
    }

    /// <summary>
    /// Call <see cref="Archetype.Block()"/> on all archetypes in this world
    /// </summary>
    public void Block()
    {
        foreach (var archetype in _archetypes)
            archetype.Block();
    }

    #region command buffer pool
    /// <summary>
    /// Get a <see cref="CommandBuffer"/> from the pool or create a new one
    /// </summary>
    /// <returns></returns>
    public CommandBuffer GetCommandBuffer()
    {
        if (!_commandBufferPool.TryTake(out var buffer))
            buffer = new CommandBuffer(this);

        return buffer;
    }

    /// <summary>
    /// Return a <see cref="CommandBuffer"/> to the internal pool
    /// </summary>
    /// <param name="buffer"></param>
    public void ReturnCommandBuffer(CommandBuffer buffer)
    {
        if (_commandBufferPool.Count < 32)
        {
            buffer.Clear();
            _commandBufferPool.Add(buffer);
        }
    }
    #endregion

    #region bulk write
    /// <summary>
    /// Overwrite the value of a specific component on every entity which matches the given query
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="item"></param>
    /// <param name="query"></param>
    /// <returns></returns>
    public int Overwrite<T>(T item, QueryDescription? query = null)
        where T : IComponent
    {
        return Overwrite(item, ref query);
    }

    /// <summary>
    /// Overwrite the value of a specific component on every entity which matches the given query
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="item"></param>
    /// <param name="query"></param>
    /// <returns></returns>
    public int Overwrite<T>(T item, ref QueryDescription? query)
        where T : IComponent
    {
        query ??= GetCachedQuery<T>();
        return query.Overwrite(item);
    }
    #endregion

    internal void DeleteImmediate(EntityId delete, ref LazyCommandBuffer lazy, bool block)
    {
        // Get the entityinfo for this entity
        ref var entityInfo = ref _entities[delete.ID];

        // Check this is still a valid entity reference. Early exit if the entity
        // is already dead.
        if (entityInfo.Version != delete.Version)
            return;

        // Notify archetype this entity is dead
        entityInfo.Chunk.Archetype.RemoveEntity(entityInfo, ref lazy, block);

        // Increment version, this will invalidate the handle
        entityInfo.Version++;

        // Store this ID for re-use later
        _deadEntities.Add(delete);
    }

    /// <summary>
    /// Delete all entities in an archetype
    /// </summary>
    /// <param name="archetype"></param>
    /// <param name="lazy"></param>
    /// <param name="blockSrc">Whether to block on the given archetype</param>
    /// <param name="blockDst">If the entity migrates (because it's becoming a phantom) whether to block on the destination</param>
    /// <param name="blocker"></param>
    internal void DeleteImmediate(Archetype archetype, ref LazyCommandBuffer lazy, bool blockSrc, bool blockDst, ref Blocker blocker)
    {
        // Wait for multithreaded access to this archetype
        if (blockSrc)
            blocker.Block(archetype);

        var isBecomingPhantom = archetype is { HasPhantomComponents: true, IsPhantom: false };

        // Mark all of the IDs as dead (as long as they aren't becoming phantoms)
        if (!isBecomingPhantom)
        {
            _deadEntities.EnsureCapacity(_deadEntities.Count + archetype.EntityCount);
            foreach (var entity in archetype.Entities)
            {
                // Get the entityinfo for this entity
                ref var entityInfo = ref _entities[entity.ID.ID];

                // Increment version, this will invalidate the handle
                entityInfo.Version++;

                // Store this ID for re-use later
                _deadEntities.Add(entity.ID);
            }
        }

        // Clear the archetype
        archetype.Clear(ref lazy, blockSrc:false, blockDst:blockDst, ref blocker);
    }

    #region Get/Create Archetype
    /// <summary>
    /// Find an archetype with the given set of components, using a precomputed archetype hash.
    /// </summary>
    /// <param name="components"></param>
    /// <param name="hash"></param>
    /// <returns></returns>
    internal Archetype GetOrCreateArchetype(OrderedListSet<ComponentID> components, ArchetypeHash hash)
    {
        // Get list of all archetypes with this hash
        if (!_archetypesByHash.TryGetValue(hash, out var candidates))
        {
            candidates = [ ];
            _archetypesByHash.Add(hash, candidates);
        }

        // Check if any of the candidates are the one we need
        foreach (var archetype in candidates)
            if (archetype.SetEquals(components))
                return archetype;

        // Didn't find one, create the new archetype
        var a = new Archetype(this, FrozenOrderedListSet<ComponentID>.Create(components));

        // Add it to the relevant lists
        _archetypes.Add(a);
        candidates.Add(a);

        return a;
    }

    internal Archetype GetOrCreateArchetype<TV>(Dictionary<ComponentID, TV> components, ArchetypeHash hash)
    {
        // Get list of all archetypes with this hash
        if (!_archetypesByHash.TryGetValue(hash, out var candidates))
        {
            candidates = [];
            _archetypesByHash.Add(hash, candidates);
        }

        // Check if any of the candidates are the one we need
        foreach (var archetype in candidates)
            if (archetype.SetEquals(components))
                return archetype;

        // Didn't find one, create the new archetype
        var set = FrozenOrderedListSet<ComponentID>.Create(components);
        var a = new Archetype(this, set);

        // Add it to the relevant lists
        _archetypes.Add(a);
        candidates.Add(a);

        return a;
    }

    internal Archetype GetOrCreateArchetype(OrderedListSet<ComponentID> components)
    {
        return GetOrCreateArchetype(components, ArchetypeHash.Create(components));
    }

    internal Archetype GetOrCreateArchetype<TV>(Dictionary<ComponentID, TV> components)
    {
        return GetOrCreateArchetype(components, ArchetypeHash.Create(components));
    }
    #endregion

    internal ref EntityInfo MigrateEntity(EntityId entity, Archetype to, ref LazyCommandBuffer lazy, bool blockSrc, bool blockDst)
    {
        ref var info = ref GetEntityInfo(entity);
        info.Chunk.Archetype.MigrateTo(entity, ref info, to, ref lazy, blockSrc, blockDst);
        return ref info;
    }

    internal ref EntityInfo AllocateEntity(out EntityId entity)
    {
        if (_deadEntities.Count > 0)
        {
            var prev = _deadEntities[^1];
            _deadEntities.RemoveAt(_deadEntities.Count - 1);

            var v = unchecked(prev.Version + 1);

            // Ensure ID 0 is not assigned even after wrapping around 2^32 entities
            if (v == 0)
                v += 1;

            entity = new EntityId(prev.ID, v);
        }
        else
        {
            // Allocate a new ID. This **must not** overflow!
            entity = new EntityId(checked(_nextEntityId++), 1);

            // Check if the collection of all entities needs to grow
            if (entity.ID >= _entities.TotalCapacity)
                _entities.Grow();
        }

        // Update the version
        ref var slot = ref _entities[entity.ID];
        slot.Version = entity.Version;

        return ref slot;
    }

    internal ref EntityInfo GetEntityInfo(EntityId entity)
    {
        ref var info = ref _entities[entity.ID];

        if (info.Version != entity.Version)
            throw new ArgumentException("entity is not alive", nameof(entity));

        return ref info;
    }

    /// <summary>
    /// Get the info for the given entity, if the entity is dead returns a reference to dummy
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="dummy"></param>
    /// <param name="isDummy"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    internal ref EntityInfo GetEntityInfo(EntityId entity, ref EntityInfo dummy, out bool isDummy)
    {
        if (entity.ID <= 0 || entity.ID >= _entities.TotalCapacity)
        {
            isDummy = true;
            return ref dummy;
        }

        ref var info = ref _entities[entity.ID];
        if (info.Version != entity.Version)
        {
            isDummy = true;
            return ref dummy;
        }

        isDummy = false;
        return ref info;
    }
}

