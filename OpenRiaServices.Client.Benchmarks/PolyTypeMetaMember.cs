using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Cities;
using PolyType;
using PolyType.Abstractions;
using PolyType.ReflectionProvider;

namespace ClientBenchmarks
{
    /// <summary>
    /// Witness type used to source generate PolyType shapes for benchmark types.
    /// </summary>
    [GenerateShapeFor<City>]
    internal partial class BenchmarkShapes
    {
        /// <summary>
        /// Gets the shape provider, using the source generated provider
        /// and falling back to <see cref="ReflectionTypeShapeProvider"/> if it cannot be used.
        /// </summary>
        public static ITypeShapeProvider GetProvider()
        {
            try
            {
                if (GetShape<BenchmarkShapes, City>().Provider is { } provider
                    && provider.GetTypeShape(typeof(City)) is not null)
                {
                    return provider;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Source generated provider failed, falling back to reflection: {ex}");
            }
            return ReflectionTypeShapeProvider.Default;
        }

        private static ITypeShape GetShape<TWitness, T>() where TWitness : IShapeable<T>
            => TWitness.GetTypeShape();
    }

    /// <summary>
    /// Alternative to <see cref="MetaMember"/> which uses PolyType <see cref="Getter{TDeclaringType, TPropertyType}"/>
    /// and <see cref="Setter{TDeclaringType, TPropertyType}"/>.
    /// Create instances using <see cref="Create"/> which returns a <see cref="PolyTypeMetaMember{TEntity, TProp}"/>.
    /// </summary>
    [DebuggerDisplay("Name = {Member.Name}")]
    internal abstract class PolyTypeMetaMember
    {
        protected PolyTypeMetaMember(PropertyInfo propertyInfo, ITypeShapeProvider shapeProvider)
        {
            Member = propertyInfo;
            ShapeProvider = shapeProvider;
        }

        public PropertyInfo Member { get; }

        public ITypeShapeProvider ShapeProvider { get; }

        public string Name => Member.Name;

        public Type PropertyType => Member.PropertyType;

        public abstract object GetValue(object instance);

        public abstract void SetValue(object instance, object value);

        public static PolyTypeMetaMember Create(ITypeShapeProvider typeShapeProvider, PropertyInfo propertyInfo)
        {
            var typeShape = typeShapeProvider.GetTypeShape(propertyInfo.DeclaringType)
                ?? throw new InvalidOperationException($"No shape for {propertyInfo.DeclaringType}");
            if (typeShape is IUnionTypeShape union)
                typeShape = union.BaseType;

            if (typeShape is not IObjectTypeShape objectTypeShape)
                throw new InvalidOperationException($"{propertyInfo.DeclaringType} is not an object shape");

            var propertyShape = objectTypeShape.Properties.FirstOrDefault(p => p.MemberInfo?.Name == propertyInfo.Name)
                ?? throw new InvalidOperationException($"No property shape for {propertyInfo.Name}");
            if (!propertyShape.HasGetter)
                throw new InvalidOperationException($"Property {propertyInfo.Name} has no getter");

            return (PolyTypeMetaMember)propertyShape.Accept(PropertyVisitor.Instance, (propertyInfo, typeShapeProvider));
        }

        private sealed class PropertyVisitor : TypeShapeVisitor
        {
            public static PropertyVisitor Instance { get; } = new PropertyVisitor();

            public override object VisitProperty<TDeclaringType, TPropertyType>(IPropertyShape<TDeclaringType, TPropertyType> propertyShape, object state = null)
            {
                var (propertyInfo, provider) = ((PropertyInfo, ITypeShapeProvider))state;
                var setter = propertyShape.HasSetter ? propertyShape.GetSetter() : null;
                return new PolyTypeMetaMember<TDeclaringType, TPropertyType>(propertyInfo, provider, propertyShape.GetGetter(), setter);
            }
        }
    }

    /// <summary>
    /// <see cref="PolyTypeMetaMember"/> which caches the strongly typed PolyType getter and setter.
    /// </summary>
    internal sealed class PolyTypeMetaMember<TEntity, TProp> : PolyTypeMetaMember
    {
        private readonly Getter<TEntity, TProp> _getter;
        private readonly Setter<TEntity, TProp> _setter;

        public PolyTypeMetaMember(PropertyInfo propertyInfo, ITypeShapeProvider shapeProvider, Getter<TEntity, TProp> getter, Setter<TEntity, TProp> setter)
            : base(propertyInfo, shapeProvider)
        {
            _getter = getter;
            _setter = setter;
        }

        public override object GetValue(object instance) => GetTypedValue(instance);

        /// <summary>
        /// Get the value of the member without boxing (non virtual).
        /// Named GetTypedValue since C# does not allow overloading GetValue(object) on return type only.
        /// </summary>
        public TProp GetTypedValue(object instance)
        {
            TEntity entity = (TEntity)instance;
            return _getter(ref entity);
        }

        public override void SetValue(object instance, object value)
        {
            if (_setter is null)
                throw new ArgumentException("Internal error: No setter");

            TEntity entity = (TEntity)instance;
            _setter(ref entity, (TProp)value);
        }
    }
}
