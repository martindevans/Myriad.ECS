using Myriad.ECS.Queries;
using Myriad.ECS.IDs;
using Myriad.ECS.xxHash;
using Myriad.ECS.Collections;
using Myriad.ECS.Components;
using System.Runtime.InteropServices;
using System.Diagnostics.CodeAnalysis;

#if NETSTANDARD2_1
using Myriad.ECS.Extensions;
#endif

// ReSharper disable UnusedType.Global
// ReSharper disable UnusedParameter.Global
// ReSharper disable LoopCanBeConvertedToQuery
// ReSharper disable CheckNamespace
// ReSharper disable ArrangeAccessorOwnerBody

namespace Myriad.ECS.Worlds;

public partial class World
{
    internal QueryDescription? TryGetCachedQuery(OrderedListSet<ComponentID> components)
    {
        return components.Count switch
        {
            1 => GetCachedQuery(
                components[0]
            ),
            2 => GetCachedQuery(
                components[0],
                components[1]
            ),
            3 => GetCachedQuery(
                components[0],
                components[1],
                components[2]
            ),
            4 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3]
            ),
            5 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4]
            ),
            6 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5]
            ),
            7 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6]
            ),
            8 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7]
            ),
            9 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8]
            ),
            10 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9]
            ),
            11 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10]
            ),
            12 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10],
                components[11]
            ),
            13 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10],
                components[11],
                components[12]
            ),
            14 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10],
                components[11],
                components[12],
                components[13]
            ),
            15 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10],
                components[11],
                components[12],
                components[13],
                components[14]
            ),
            16 => GetCachedQuery(
                components[0],
                components[1],
                components[2],
                components[3],
                components[4],
                components[5],
                components[6],
                components[7],
                components[8],
                components[9],
                components[10],
                components[11],
                components[12],
                components[13],
                components[14],
                components[15]
            ),
            _ => null,
        };
    }

    // Cache of all queries with 1 included components.
    private readonly Dictionary<int, QueryDescription> _queryCache1 = [ ];

    private QueryDescription GetCachedQuery(ComponentID id0)
    {
        // Find query that matches this types
        if (_queryCache1.TryGetValue(id0.Value, out var q))
            return q;

        // Didn't find one, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] { id0 });
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        _queryCache1[id0.Value] = query;

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    public QueryDescription GetCachedQuery<T0>()
        where T0 : IComponent
    {
        return GetCachedQuery(ComponentID<T0>.ID);
    }

    // Cache of all queries with 2 included components. Key is the 2 component IDs combined together
    private readonly Dictionary<long, QueryDescription> _queryCache2 = [ ];

    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1)
    {
        var u = new Union64
        {
            I0 = Math.Min(id0.Value, id1.Value),
            I1 = Math.Max(id0.Value, id1.Value),
        };
        var key = u.Long;

        // Find query that matches these types
        if (_queryCache2.TryGetValue(key, out var q))
            return q;

        // Didn't find one, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] { id0, id1 });
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        _queryCache2[key] = query;

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    public QueryDescription GetCachedQuery<T0, T1>()
        where T0 : IComponent
        where T1 : IComponent
    {
        return GetCachedQuery(ComponentID<T0>.ID, ComponentID<T1>.ID);
    }


    // Cache of all queries with 3 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache3 = [ ];

    
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+3);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache3.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache3.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    
    public QueryDescription GetCachedQuery<T0, T1, T2>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID
        );
    }


    // Cache of all queries with 4 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache4 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+4);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache4.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache4.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID
        );
    }


    // Cache of all queries with 5 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache5 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+5);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache5.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache5.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID
        );
    }


    // Cache of all queries with 6 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache6 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+6);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache6.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache6.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID
        );
    }


    // Cache of all queries with 7 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache7 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+7);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache7.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache7.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID
        );
    }


    // Cache of all queries with 8 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache8 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+8);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache8.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache8.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID
        );
    }


    // Cache of all queries with 9 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache9 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+9);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache9.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache9.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID
        );
    }


    // Cache of all queries with 10 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache10 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+10);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache10.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache10.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID
        );
    }


    // Cache of all queries with 11 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache11 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+11);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache11.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache11.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID
        );
    }


    // Cache of all queries with 12 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache12 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10, ComponentID id11)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
            id11.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+12);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache12.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache12.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
            id11,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
        where T11 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID,
            ComponentID<T11>.ID
        );
    }


    // Cache of all queries with 13 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache13 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10, ComponentID id11, ComponentID id12)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
            id11.Value,
            id12.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+13);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache13.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache13.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
            id11,
            id12,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
        where T11 : IComponent
        where T12 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID,
            ComponentID<T11>.ID,
            ComponentID<T12>.ID
        );
    }


    // Cache of all queries with 14 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache14 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10, ComponentID id11, ComponentID id12, ComponentID id13)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
            id11.Value,
            id12.Value,
            id13.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+14);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache14.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache14.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
            id11,
            id12,
            id13,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
        where T11 : IComponent
        where T12 : IComponent
        where T13 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID,
            ComponentID<T11>.ID,
            ComponentID<T12>.ID,
            ComponentID<T13>.ID
        );
    }


    // Cache of all queries with 15 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache15 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10, ComponentID id11, ComponentID id12, ComponentID id13, ComponentID id14)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
            id11.Value,
            id12.Value,
            id13.Value,
            id14.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+15);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache15.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache15.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
            id11,
            id12,
            id13,
            id14,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
        where T11 : IComponent
        where T12 : IComponent
        where T13 : IComponent
        where T14 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID,
            ComponentID<T11>.ID,
            ComponentID<T12>.ID,
            ComponentID<T13>.ID,
            ComponentID<T14>.ID
        );
    }


    // Cache of all queries with 16 included components. 
    // Key is the hash of the sorted component IDs.
    // The value has a list of tuples, containing:
    // - The actual components for this item (sorted)
    // - The query itself
    private readonly Dictionary<ulong, List<(int[], QueryDescription)>> _queryCache16 = [ ];

    [ExcludeFromCodeCoverage]
    private QueryDescription GetCachedQuery(ComponentID id0, ComponentID id1, ComponentID id2, ComponentID id3, ComponentID id4, ComponentID id5, ComponentID id6, ComponentID id7, ComponentID id8, ComponentID id9, ComponentID id10, ComponentID id11, ComponentID id12, ComponentID id13, ComponentID id14, ComponentID id15)
    {
        // Accumulate all components in ascending order
        Span<int> orderedComponents = stackalloc int[] {
            id0.Value,
            id1.Value,
            id2.Value,
            id3.Value,
            id4.Value,
            id5.Value,
            id6.Value,
            id7.Value,
            id8.Value,
            id9.Value,
            id10.Value,
            id11.Value,
            id12.Value,
            id13.Value,
            id14.Value,
            id15.Value,
        };
        orderedComponents.Sort();

        // Calculate hash of components, for fast rejection
        var byteSpan = MemoryMarshal.Cast<int, byte>(orderedComponents);
        var hash = xxHash64.ComputeHash(byteSpan, seed: 42+16);

        // Hash collisions are possible but very unlikely. Use the hash to get a list of all queries with this hash
        // and then perform a linear search over the list to find a query with exactly the same set of components.
        // The list of components has been sorted into order (and is stored in order) so we can just do a direct span
        // equality check, which should be very fast (SIMD accelerated).
        if (!_queryCache16.TryGetValue(hash, out var list))
        {
            list = [ ];
            _queryCache16.Add(hash, list);
        }
        else
        {
            foreach (var (c, q) in list)
                if (orderedComponents.SequenceEqual(c))
                    return q;
        }

        // Didn't find query, create it now
        var include = FrozenOrderedListSet<ComponentID>.Create(stackalloc ComponentID[] {
            id0,
            id1,
            id2,
            id3,
            id4,
            id5,
            id6,
            id7,
            id8,
            id9,
            id10,
            id11,
            id12,
            id13,
            id14,
            id15,
        });

        // Auto exclude phantoms, unless specifically included
        var exclude = include.Contains(ComponentID<Phantom>.ID)
            ? FrozenOrderedListSet<ComponentID>.Empty
            : QueryBuilder.SetWithJustPhantom;

        var query = new QueryDescription(
            this,
            include,
            exclude,
            FrozenOrderedListSet<ComponentID>.Empty,
            FrozenOrderedListSet<ComponentID>.Empty
        );

        // Add query to the cache
        list.Add(([ ..orderedComponents ], query));

        return query;
    }

    /// <summary>
    /// Get a query that finds entities which include all of the given types. This query
    /// will be shared with other requests for the same set of types.
    /// </summary>
    /// <returns>A query that finds entities which include all of the given types</returns>
    [ExcludeFromCodeCoverage]
    public QueryDescription GetCachedQuery<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>()
        where T0 : IComponent
        where T1 : IComponent
        where T2 : IComponent
        where T3 : IComponent
        where T4 : IComponent
        where T5 : IComponent
        where T6 : IComponent
        where T7 : IComponent
        where T8 : IComponent
        where T9 : IComponent
        where T10 : IComponent
        where T11 : IComponent
        where T12 : IComponent
        where T13 : IComponent
        where T14 : IComponent
        where T15 : IComponent
    {
        return GetCachedQuery(
            ComponentID<T0>.ID,
            ComponentID<T1>.ID,
            ComponentID<T2>.ID,
            ComponentID<T3>.ID,
            ComponentID<T4>.ID,
            ComponentID<T5>.ID,
            ComponentID<T6>.ID,
            ComponentID<T7>.ID,
            ComponentID<T8>.ID,
            ComponentID<T9>.ID,
            ComponentID<T10>.ID,
            ComponentID<T11>.ID,
            ComponentID<T12>.ID,
            ComponentID<T13>.ID,
            ComponentID<T14>.ID,
            ComponentID<T15>.ID
        );
    }


}


