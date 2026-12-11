using Myriad.ECS.Components;

namespace Myriad.ECS.Command;

public sealed partial class CommandBuffer
{
    /// <summary>
    /// An entity that has been created in a command buffer, but not yet created. Can be used to add components.
    /// </summary>
    public readonly record struct BufferedEntity
    {
        private readonly uint _id;
        private readonly uint _version;

        internal readonly CommandBuffer _buffer;
        private readonly Resolver _resolver;

        /// <summary>
        /// Get the <see cref="CommandBuffer"/> which this <see cref="BufferedEntity"/> is from.
        /// </summary>
        public CommandBuffer CommandBuffer
        {
            get
            {
                CheckIsMutable();
                return _buffer;
            }
        }

        internal BufferedEntity(uint id, CommandBuffer buffer, Resolver resolver)
        {
            _id = id;
            _buffer = buffer;
            _resolver = resolver;

            _version = buffer._version;
        }

        internal void CheckIsMutable()
        {
            if (_version != _buffer._version)
                throw new InvalidOperationException("Cannot use `BufferedEntity` after `CommandBuffer` has been played");
        }

        /// <summary>
        /// Add a component to this entity
        /// </summary>
        /// <typeparam name="T">The type of component to add</typeparam>
        /// <param name="value">The value of the component to add</param>
        /// <param name="duplicateMode">Indicates how duplicates sets of this component for this entity in this buffer should be handled</param>
        /// <returns>this buffered entity</returns>
        public BufferedEntity Set<T>(T value, DuplicateSet duplicateMode = DuplicateSet.Throw)
            where T : IComponent
        {
            CheckIsMutable();

            // Redirect to bind to self
            if (typeof(T) == typeof(SelfReference))
                return Set(new SelfReference(), this, duplicateMode);

            _buffer.SetBuffered(_id, value, duplicateMode);
            return this;
        }

        /// <summary>
        /// Add a relational component to this entity
        /// </summary>
        /// <typeparam name="T">The type of component to add</typeparam>
        /// <param name="value">The value of the component to add</param>
        /// <param name="relation">When the command buffer is played back the target entity will automatically be resolved and set into the relational component</param>
        /// <param name="duplicateMode">Indicates how duplicates sets of this component for this entity in this buffer should be handled</param>
        /// <returns>this buffered entity</returns>
        public BufferedEntity Set<T>(T value, BufferedEntity relation, DuplicateSet duplicateMode = DuplicateSet.Throw)
            where T : IEntityRelationSetter
        {
            CheckIsMutable();

            if (typeof(T) == typeof(SelfReference))
                if (relation != this)
                    throw new InvalidOperationException("Cannot bind `SelfReference` to another Entity");

            _buffer.SetBuffered(_id, value, relation, duplicateMode);
            return this;
        }

        /// <summary>
        /// Add a relational component to this entity
        /// </summary>
        /// <typeparam name="T">The type of component to add</typeparam>
        /// <param name="value">The value of the component to add</param>
        /// <param name="relation"></param>
        /// <param name="duplicateMode">Indicates how duplicates sets of this component for this entity in this buffer should be handled</param>
        /// <returns>this buffered entity</returns>
        public BufferedEntity Set<T>(T value, Entity relation, DuplicateSet duplicateMode = DuplicateSet.Throw)
            where T : IEntityRelationSetter
        {
            CheckIsMutable();

            if (typeof(T) == typeof(SelfReference))
                throw new InvalidOperationException("Cannot bind `SelfReference` to another Entity");
            if (relation.World != _buffer.World)
                throw new ArgumentException("Cannot Set<T> a relation targeting an Entity from another World", nameof(relation));

            value.Target = relation;
            _buffer.SetBuffered(_id, value, duplicateMode);
            return this;
        }

        /// <summary>
        /// Resolve this buffered Entity into the real Entity that was constructed
        /// </summary>
        /// <returns></returns>
        public Entity Resolve()
        {
            if (_resolver.Parent == null)
                throw new ObjectDisposedException("Resolver has already been disposed");
            if (_resolver.Parent != _buffer)
                throw new InvalidOperationException("Cannot use a resolver from one CommandBuffer with BufferedEntity from another");
            if (_resolver.Version != _version)
                throw new ObjectDisposedException("Resolver has already been disposed");

            return _resolver.Lookup[_id].ToEntity(_resolver.World);
        }

        /// <summary>
        /// When the <see cref="BufferedEntity"/> is converted into a real <see cref="Entity"/> by playing back the <see cref="CommandBuffer"/> the
        /// <see cref="Entity"/> will be added to the "output" collection.
        /// </summary>
        /// <param name="output"></param>
        /// <returns>this buffered entity</returns>
        public BufferedEntity DelayedResolve(ICollection<Entity> output)
        {
            if (output == null)
                throw new ArgumentNullException(nameof(output));

            CheckIsMutable();

            _buffer.BindDelayedResolve(_id, output);

            return this;
        }

        /// <summary>
        /// When the <see cref="BufferedEntity"/> is converted into a real <see cref="Entity"/> by playing back the <see cref="CommandBuffer"/> the
        /// <see cref="Entity"/> will be added to the "output" collection.
        /// </summary>
        /// <param name="output"></param>
        /// <returns>this buffered entity</returns>
        public BufferedEntity DelayedResolve(IDelayedResolveTarget output)
        {
            if (output == null)
                throw new ArgumentNullException(nameof(output));

            CheckIsMutable();

            _buffer.BindDelayedResolve(_id, output);

            return this;
        }
    }

    /// <summary>
    /// Target collection to add delayed-resolve entities to
    /// </summary>
    public interface IDelayedResolveTarget
    {
        /// <summary>
        /// Add an entity to this collection
        /// </summary>
        /// <param name="entity"></param>
        void Add(Entity entity);
    }
}