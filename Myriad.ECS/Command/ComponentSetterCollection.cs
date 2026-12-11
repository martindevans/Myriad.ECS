using System.Diagnostics;
using Myriad.ECS.Allocations;
using Myriad.ECS.Components;
using Myriad.ECS.IDs;
using Myriad.ECS.Worlds;

namespace Myriad.ECS.Command;

/// <summary>
/// Collection of components of all different types, keyed by ComponentID, involves no boxing
/// </summary>
internal class ComponentSetterCollection
{
    private readonly Dictionary<ComponentID, IComponentList> _components = [ ];

    public void Clear(bool recycle = true)
    {
        if (recycle)
            foreach (var (_, value) in _components)
                value.Recycle();
        _components.Clear();
    }

    public void ClearAndDispose(ref LazyCommandBuffer buffer, bool recycle)
    {
        // Dispose components
        foreach (var (cid, components) in _components)
        {
            if (!cid.IsDisposableComponent)
                continue;
            components.DisposeAll(ref buffer);
        }

        // Clear this collection
        Clear(recycle);
    }

    public SetterId Add<T>(T value)
        where T : IComponent
    {
        var id = ComponentID<T>.ID;

        if (!_components.TryGetValue(id, out var list))
        {
            list = Pool<GenericComponentList<T>>.Get();
            list.Clear();
            _components.Add(id, list);
        }

        var idx = ((GenericComponentList<T>)list).Add(value);
        return new SetterId(id, idx);
    }

    /// <summary>
    /// Overwrite a setter with a new value
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="index"></param>
    /// <param name="value"></param>
    public void Overwrite<T>(SetterId index, T value) where T : IComponent
    {
        var id = ComponentID<T>.ID;
        ((GenericComponentList<T>)_components[id]).Overwrite(index, value);
    }

    /// <summary>
    /// Store a specific value in the setters list, this value has been discarded and will be disposed of
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="value"></param>
    public void Discard<T>(T value) where T : IComponent
    {
        var id = ComponentID<T>.ID;
        ((GenericComponentList<T>)_components[id]).Discard(value);
    }

    /// <summary>
    /// Abandon a setter index, indicating that it will never be used
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="index"></param>
    public void Abandon<T>(SetterId index) where T : IComponent
    {
        var id = ComponentID<T>.ID;
        ((GenericComponentList<T>)_components[id]).Abandon(index);
    }

    public void Write(SetterId id, ref readonly EntityInfo entity)
    {
        var list = _components[id.ID];
        list.Write(id.Index, in entity);
    }

    /// <summary>
    /// Dispose all disposable components specified by the given sorted list
    /// </summary>
    /// <param name="sets"></param>
    /// <param name="buffer"></param>
    /// <param name="clear">Should the dictionary be cleared</param>
    public void Dispose(Dictionary<ComponentID, SetterId>? sets, ref LazyCommandBuffer buffer, bool clear)
    {
        if (sets != null)
        {
            foreach (var (cid, sid) in sets)
            {
                if (!cid.IsDisposableComponent)
                    continue;

                var list = _components[sid.ID];
                list.Dispose(sid.Index, ref buffer);
            }

            if (clear)
                sets.Clear();
        }
    }

    /// <summary>
    /// Dispose all disposable components that were not written to an entity
    /// </summary>
    /// <param name="lazy"></param>
    public void DisposeAllOverwritten(ref LazyCommandBuffer lazy)
    {
        foreach (var componentList in _components)
            componentList.Value.DisposeAllOverwritten(ref lazy);
    }

    public readonly struct SetterId
    {
        /// <summary>
        /// Component ID of the component being overwritten
        /// </summary>
        internal readonly ComponentID ID;

        /// <summary>
        /// Index of the setter in the setters list
        /// </summary>
        internal readonly int Index;

        internal SetterId(ComponentID id, int idx)
        {
            ID = id;
            Index = idx;
        }
    }

    #region component list
    private interface IComponentList
    {
        public void Clear();

        void Recycle();

        void Write(int index, ref readonly EntityInfo dest);

        void Dispose(int index, ref LazyCommandBuffer buffer);

        void DisposeAllOverwritten(ref LazyCommandBuffer lazy);

        void DisposeAll(ref LazyCommandBuffer lazy);
    }

    [DebuggerDisplay("Count = {_values.Count}")]
    private class GenericComponentList<T>
        : IComponentList
        where T : IComponent
    {
        private static readonly IDisposer _disposer = Disposer<T>.Instance;

        private readonly List<T> _values = [ ];
        private readonly List<T> _overwrittenDisposableValues = [ ];
        private readonly List<SetterId> _abandonedValues = [ ];

        public void Clear()
        {
            _values.Clear();
            _overwrittenDisposableValues.Clear();
            _abandonedValues.Clear();
        }

        public int Add(T value)
        {
            _values.Add(value);
            return _values.Count - 1;
        }

        public void Overwrite(SetterId index, T value)
        {
            if (index.ID.IsDisposableComponent)
                _overwrittenDisposableValues.Add(_values[index.Index]);

            _values[index.Index] = value;
        }

        public void Discard(T value)
        {
            if (_disposer.Component.IsDisposableComponent)
                _overwrittenDisposableValues.Add(value);
        }

        public void Abandon(SetterId index)
        {
            if (_disposer.Component.IsDisposableComponent)
                _abandonedValues.Add(index);
        }

        public void Recycle()
        {
            Clear();
            Pool.Return(this);
        }

        public void Write(int index, ref readonly EntityInfo dest)
        {
            dest.GetMutable<T>() = _values[index];
        }

        public void Dispose(int index, ref LazyCommandBuffer buffer)
        {
            _disposer.Dispose(_values, index, ref buffer);
        }

        public void DisposeAllOverwritten(ref LazyCommandBuffer lazy)
        {
            _disposer.DisposeAll(_overwrittenDisposableValues, ref lazy);
            _overwrittenDisposableValues.Clear();

            foreach (var abandonedValue in _abandonedValues)
                _disposer.Dispose(_values, abandonedValue.Index, ref lazy);
            _abandonedValues.Clear();
        }

        public void DisposeAll(ref LazyCommandBuffer lazy)
        {
            _disposer.DisposeAll(_values, ref lazy);

            _disposer.DisposeAll(_overwrittenDisposableValues, ref lazy);
            _overwrittenDisposableValues.Clear();

            // No need to dispose abandoned values. We already disposed *all* values.
            _abandonedValues.Clear();
        }
    }
    #endregion
}