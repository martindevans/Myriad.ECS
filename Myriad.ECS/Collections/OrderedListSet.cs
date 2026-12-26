using Myriad.ECS.IDs;
using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Myriad.ECS.Collections;

/// <summary>
/// A set built out of an ordered list. This allows allocation free enumeration of the set.
/// </summary>
/// <typeparam name="TItem"></typeparam>
internal class OrderedListSet<TItem>
    : IReadOnlyList<TItem>
    where TItem : struct, IComparable<TItem>, IEquatable<TItem> 
{
    private readonly List<TItem> _items = [ ];
    public int Count => _items.Count;

    public TItem this[int i] => _items[i];

    #region constructors
    public OrderedListSet()
    {
    }

    // ReSharper disable once ParameterTypeCanBeEnumerable.Local
    public OrderedListSet(List<TItem> items)
    {
        _items.AddRange(items);

        _items.Sort();
        DeduplicateSortedList(_items);
    }

    public OrderedListSet(ReadOnlySpan<TItem> items)
    {
        _items.EnsureCapacity(items.Length);
        foreach (var item in items)
            _items.Add(item);

        _items.Sort();
        DeduplicateSortedList(_items);
    }

    internal OrderedListSet(HashSet<TItem> items)
    {
        _items.AddRange(items);
        _items.Sort();

        // No need to deduplicate since it's a set
    }

    public OrderedListSet(OrderedListSet<TItem> items)
    {
        _items.AddRange(items._items);

        // No need to sort since it's already an ordered set.
    }

    public OrderedListSet(FrozenOrderedListSet<TItem> items)
    {
        _items.EnsureCapacity(items.Count);
        foreach (var item in items)
            _items.Add(item);

        // No need to sort since it's already an ordered set.
    }

    /// <summary>
    /// Remove any duplicates from a sorted list, in place.
    /// </summary>
    /// <param name="sorted">A sorted list. Duplicates will be adjacent.</param>
    private static void DeduplicateSortedList(List<TItem> sorted)
    {
        if (sorted.Count < 2)
            return;

        // Compact the list by copying each unique item forward.
        // `write - 1` is always the last item we've kept.
        var write = 1;
        for (var read = 1; read < sorted.Count; read++)
        {
            if (!sorted[read].Equals(sorted[write - 1]))
                sorted[write++] = sorted[read];
        }

        // Remove the tail of leftovers we've overwritten.
        sorted.RemoveRange(write, sorted.Count - write);
    }
    #endregion

    internal void CopyTo(List<TItem> dest)
    {
        dest.AddRange(_items);
    }

    #region add
    internal void EnsureCapacity(int capacity)
    {
        _items.EnsureCapacity(capacity);
    }

    /// <summary>
    /// Returns true if the item was inserted
    /// </summary>
    /// <param name="item"></param>
    /// <returns></returns>
    public bool Add(TItem item)
    {
        var index = _items.BinarySearch(item);
        if (index >= 0)
            return false;

        _items.Insert(~index, item);
        return true;
    }

    public void AddRange<TValue>(Dictionary<TItem, TValue>.KeyCollection keys)
    {
        EnsureCapacity(Count + keys.Count);

        if (_items.Count == 0)
        {
            // Since this is a key collection we know all the items must be
            // unique, therefore we can just add and sort

            // Explicit loop instead of AddRange, to avoid IEnumerable box
            _items.EnsureCapacity(keys.Count);
            foreach (var key in keys)
                _items.Add(key);

            _items.Sort();
        }
        else
        {
            foreach (var key in keys)
                Add(key);
        }
    }

    public void AddRange(OrderedListSet<TItem> other)
    {
        UnionWith(other);
    }
    #endregion

    #region unionwith
    internal void UnionWith(FrozenOrderedListSet<TItem> set)
    {
        EnsureCapacity(Count + set.Count);

        if (_items.Count == 0)
        {
            set.CopyTo(_items);
        }
        else
        {
            foreach (var item in set)
                Add(item);
        }
    }

    internal void UnionWith(OrderedListSet<TItem> set)
    {
        EnsureCapacity(Count + set.Count);

        if (_items.Count == 0)
        {
            set.CopyTo(_items);
        }
        else
        {
            foreach (var item in set)
                Add(item);
        }
    }
    #endregion

    /// <summary>
    /// Remove all items in this set which are not in the other set
    /// </summary>
    /// <param name="other"></param>
    public void IntersectWith(FrozenOrderedListSet<TItem> other)
    {
        var write = 0;
        var read = 0;

        using var e = other.GetEnumerator();

        // If there are no items in the other set then there is no intersection at all!
        if (!e.MoveNext())
        {
            _items.Clear();
            return;
        }

        while (read < _items.Count)
        {
            var cmp = _items[read].CompareTo(e.Current);

            if (cmp < 0)
            {
                // This item isn't in other. Advance to the next item in this list
                read++;
            }
            else if (cmp > 0)
            {
                // Need to catch up in other
                if (!e.MoveNext())
                    break;
            }
            else
            {
                // Match! Copy item back towards start of this list
                _items[write++] = _items[read++];
                if (!e.MoveNext())
                    break;
            }
        }

        // Remove the items from the end of the list. We've copied all the ones
        // we want to keep back to before this range.
        _items.RemoveRange(write, _items.Count - write);
    }

    /// <summary>
    /// Remove all items in this set which are also in the other set
    /// </summary>
    /// <param name="other"></param>
    public void ExceptWith(FrozenOrderedListSet<TItem> other)
    {
        var write = 0;
        var read = 0;

        using var e = other.GetEnumerator();

        // If there are no items in the other set then there is nothing to remove!
        if (!e.MoveNext())
        {
            return;
        }

        while (read < _items.Count)
        {
            var cmp = _items[read].CompareTo(e.Current);

            if (cmp < 0)
            {
                // This item isn't in other. Keep it
                _items[write++] = _items[read++];
            }
            else if (cmp > 0)
            {
                // Need to catch up in other
                if (!e.MoveNext())
                    break;
            }
            else
            {
                // This item is in other. Remove it
                read++;
                if (!e.MoveNext())
                    break;
            }
        }

        // If other was exhausted before the end, everything remaining must be kept
        while (read < _items.Count)
            _items[write++] = _items[read++];

        // Remove the tail
        _items.RemoveRange(write, _items.Count - write);
    }

    public bool Remove(TItem item)
    {
        var index = _items.BinarySearch(item);
        if (index < 0)
            return false;

        _items.RemoveAt(index);
        return true;
    }

    public void Clear()
    {
        _items.Clear();
    }

    /// <summary>
    /// Copy this set to a new frozen set
    /// </summary>
    /// <returns></returns>
    public FrozenOrderedListSet<TItem> Freeze()
    {
        return FrozenOrderedListSet<TItem>.Create(this);
    }

    #region GetEnumerator
    public List<TItem>.Enumerator GetEnumerator()
    {
        return _items.GetEnumerator();
    }

    [ExcludeFromCodeCoverage]
    IEnumerator IEnumerable.GetEnumerator()
    {
        return _items.GetEnumerator();
    }

    IEnumerator<TItem> IEnumerable<TItem>.GetEnumerator()
    {
        return _items.GetEnumerator();
    }
    #endregion

    public bool Contains(TItem item)
    {
        return _items.BinarySearch(item) >= 0;
    }

    //todo: other set methods when needed

    //public bool IsProperSubsetOf(IEnumerable<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    //public bool IsProperSubsetOf(OrderedListSet<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    //public bool IsProperSupersetOf(IEnumerable<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    //public bool IsProperSupersetOf(OrderedListSet<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    //public bool IsSubsetOf(IEnumerable<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    //public bool IsSubsetOf(OrderedListSet<TItem> other)
    //{
    //    throw new NotImplementedException();
    //}

    #region IsSupersetOf
    public bool IsSupersetOf(OrderedListSet<TItem> other)
    {
        if (other.Count > Count)
            return false;

        // Move forward through both lists, checking that all items in `other` are in `this`
        var i = 0;
        var j = 0;
        while (i < _items.Count && j < other.Count)
        {
            var cmp = _items[i].CompareTo(other._items[j]);

            switch (cmp)
            {
                case < 0:
                    // Item in `this` < `other`. That's acceptable, it means the item is in the superset and not in the subset.
                    // Move to the next item in the superset.
                    i++;
                    break;

                case 0:
                    // Items are equal, move to the next item in both
                    i++;
                    j++;
                    break;

                default:
                    // Item in `other` < `this`. That means `other` is not a subset!
                    return false;
            }
        }

        return j == other.Count;
    }

    /// <summary>
    /// Check if this set is a superset of a sorted span. i.e. contains all the items in the span
    /// </summary>
    /// <param name="other"></param>
    /// <returns></returns>
    internal bool IsSupersetOfSortedSpan(ReadOnlySpan<TItem> other)
    {
        if (other.Length > _items.Count)
            return false;

        // Get a reference to the first items in the span. This helps us avoid indexing
        ref var itemJ = ref MemoryMarshal.GetReference(other);
        
        // Move forward through both lists, checking that all items in `other` are in `this`
        var i = 0;
        var j = 0;
        while (i < _items.Count && j < other.Length)
        {
            var cmp = _items[i].CompareTo(itemJ);

            switch (cmp)
            {
                case < 0:
                    // Item in `this` < `other`. That's acceptable, it means the item is in the superset and not in the subset.
                    // Move to the next item in the superset.
                    i++;
                    break;

                case 0:
                    // Items are equal, move to the next item in both
                    i++;
                    j++;
                    itemJ = ref Unsafe.Add(ref itemJ, 1);
                    break;

                default:
                    // Item in `other` < `this`. That means `other` is not a subset!
                    return false;
            }
        }

        return j == other.Length;
    }
    #endregion

    #region Overlaps
    public bool Overlaps(OrderedListSet<TItem> other)
    {
        if (Count == 0)
            return false;
        if (other.Count == 0)
            return false;

        // Move forward through both lists, checking if any item in `other` is in `this`
        var i = 0;
        var j = 0;
        while (i < _items.Count && j < other.Count)
        {
            var cmp = _items[i].CompareTo(other._items[j]);

            switch (cmp)
            {
                case < 0:
                    i++;
                    break;

                case > 0:
                    j++;
                    break;

                default:
                    return true;
            }
        }

        return false;
    }
    #endregion

    #region SetEquals
    public bool SetEquals(HashSet<TItem> other)
    {
        // Can't be equal if counts are different
        if (other.Count != Count)
            return false;

        // Ensure every item in this is in other
        foreach (var item in _items)
            if (!other.Contains(item))
                return false;

        return true;
    }

    public bool SetEquals(OrderedListSet<TItem> other)
    {
        if (Count != other.Count)
            return false;

#if NET6_0_OR_GREATER
        var a = CollectionsMarshal.AsSpan(_items);
        var b = CollectionsMarshal.AsSpan(other._items);

        // Add a specialization for ComponentID. This allows it to be compared with fast SIMD equality
        // instead of calling the equality implementation for every item individually.
        if (typeof(TItem) == typeof(ComponentID))
        {
            Debug.Assert(Unsafe.SizeOf<ComponentID>() == sizeof(int));

            var aa = MemoryMarshal.Cast<TItem, int>(a);
            var bb = MemoryMarshal.Cast<TItem, int>(b);
            return aa.SequenceEqual(bb);
        }

        return a.SequenceEqual(b);
#else

        // Both sets are in order, so lists should be identical
        for (var i = 0; i < _items.Count; i++)
            if (_items[i].CompareTo(other._items[i]) != 0)
                return false;

        return true;
#endif
    }

    public bool SetEquals<TV>(Dictionary<TItem, TV> other)
    {
        // Can't be equal if counts are different
        if (other.Count != Count)
            return false;

        // Ensure every item in this is in other
        foreach (var item in other.Keys)
            if (_items.BinarySearch(item) < 0)
                return false;

        return true;
    }
    #endregion

    #region LINQ
    internal IReadOnlyCollection<TItem> LINQ()
    {
        return _items;
    }

    internal TItem Single()
    {
        if (_items.Count != 1)
            throw new InvalidOperationException($"Cannot get single item, there are {_items.Count} items");

        return _items[0];
    }

    internal bool Any(Func<TItem, bool> predicate)
    {
        foreach (var item in _items)
            if (predicate(item))
                return true;

        return false;
    }
    #endregion
}