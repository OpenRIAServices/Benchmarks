using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Linq.Expressions;
using BenchmarkDotNet.Attributes;
using Cities;
using System.ComponentModel;
using System.Reflection;

namespace ClientBenchmarks
{
    // LegacyJitX86Job removed: legacy x86 JIT is only available on .NET Framework/Windows
    [RyuJitX64Job]
    [MemoryDiagnoser]
    public class InvokeBenchmarks
    {
        City _city = new City() { CountyName = "Dummy" };

        private PropertyInfo _propertyInfo;
        private PropertyDescriptor _propertyDescriptor;
        private MetaMember _metaMember;
        private MetaMember _virtualMetaMember;
        private PolyTypeMetaMember _polyTypeMetaMember;
        private PolyTypeMetaMember<City, string> _typedPolyTypeMetaMember;

        [Params(10, 50, 100, 500)]
        public int NumInvocations { get; set; } = 1;

        [GlobalSetup]
        public void GlobalSetup()
        {
            _propertyInfo = typeof(City).GetProperty(nameof(City.CountyName));
            _propertyDescriptor = TypeDescriptor.GetProperties(typeof(City))[nameof(City.CountyName)];

            _metaMember = new MetaMember(null, _propertyInfo);
            _virtualMetaMember = MetaMember.CreateMember(null, _propertyInfo);
            _polyTypeMetaMember = PolyTypeMetaMember.Create(BenchmarkShapes.GetProvider(), _propertyInfo);
            _typedPolyTypeMetaMember = (PolyTypeMetaMember<City, string>)_polyTypeMetaMember;
            Console.WriteLine($"// PolyType provider: {_polyTypeMetaMember.ShapeProvider.GetType().FullName}");

            // Warm up lazily created delegates so they are not part of the measurements
            _propertyInfo.GetValue(_city, null);
            _propertyDescriptor.GetValue(_city);
            _metaMember.GetValue(_city);
            _metaMember.GetValue<string>(_city);
            _virtualMetaMember.GetValueVirtual(_city);
            _polyTypeMetaMember.GetValue(_city);
            _typedPolyTypeMetaMember.GetTypedValue(_city);
        }

        [Benchmark()]
        public object Reflection()
        {
            var propertyInfo = _propertyInfo;

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = propertyInfo.GetValue(_city, null);
            }
            return result;
        }

        [Benchmark(Baseline = true)]
        public object Reflection_PropertyDescriptor()
        {
            var propertyDescriptor = _propertyDescriptor;

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = propertyDescriptor.GetValue(_city);
            }
            return result;
        }

        //[Benchmark] This is so slow so no reason to continue testing
        public object ExpressionCompile()
        {
            var propertyInfo = typeof(City).GetProperty(nameof(City.CountyName));
            Func<object, object> func = CreatePropertyGetter(propertyInfo);

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = func(_city);
            }
            return result;
        }

        //[Benchmark]
        public object DelegateInvoke()
        {
            var propertyInfo = TypeDescriptor.GetProperties(typeof(City))[nameof(City.CountyName)];
            Func<object, object> func = CreateDelegate(propertyInfo);

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = func(_city);
            }
            return result;
        }

        [Benchmark]
        public object MetaMember_Method()
        {
            var member = _metaMember;

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = member.GetValue(_city);
            }
            return result;
        }

        [Benchmark]
        public object MetaMember_VirtualMethod()
        {
            var member = _virtualMetaMember;

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = member.GetValueVirtual(_city);
            }
            return result;
        }

        /// <summary>
        /// Calls the virtual (boxing) GetValue through the non generic base class
        /// </summary>
        [Benchmark]
        public object PolyType_VirtualMethod()
        {
            var member = _polyTypeMetaMember;

            object result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = member.GetValue(_city);
            }
            return result;
        }

        [Benchmark]
        public string MetaMember_Typed()
        {
            var member = _metaMember;

            string result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = member.GetValue<string>(_city);
            }
            return result;
        }

        [Benchmark]
        public string PolyType_Typed()
        {
            var member = _typedPolyTypeMetaMember;

            string result = null;
            for (int i = 0; i < NumInvocations; ++i)
            {
                result = member.GetTypedValue(_city);
            }
            return result;
        }

        public static Func<object, object> CreatePropertyGetter(System.Reflection.PropertyInfo propertyInfo)
        {
            var getMethod = propertyInfo.GetGetMethod();
            if (getMethod == null)
            {
                return x => propertyInfo.GetValue(x, null);
            }

            var type = propertyInfo.DeclaringType;

            var instance = Expression.Parameter(typeof(object));
            var typedInstance = Expression.Convert(instance, type);
            var res = Expression.Call(typedInstance, getMethod);
            var result = Expression.Convert(res, typeof(object));

            var lambda = Expression.Lambda<Func<object, object>>(result, instance);
            return lambda.Compile();
        }

        /// <summary>
        /// Helper method which creates a delegate which can be used to invoke a specific getter
        /// </summary>
        /// <param name="property"></param>
        /// <returns></returns>
        public static Func<object, object> CreateDelegate(PropertyDescriptor property)
        {
            PropertyInfo propertyInfo = property.ComponentType.GetProperty(property.Name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);

            if (propertyInfo == null)
                return (object x) => property.GetValue(x);

            return CreateDelegate(propertyInfo);
        }

        public static Func<object, object> CreateDelegate(PropertyInfo propertyInfo)
        {
            var helperMethod = typeof(InvokeBenchmarks).GetMethod(nameof(InvokeBenchmarks.CreateDelegateHelper), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            var helper = helperMethod.MakeGenericMethod(propertyInfo.DeclaringType, propertyInfo.PropertyType);
            return (Func<object, object>)helper.Invoke(null, new[] { propertyInfo });
        }

        private static Func<object, object> CreateDelegateHelper<T, Tres>(PropertyInfo propertyInfo)
        {
            var getMethod = propertyInfo.GetGetMethod();
            if (getMethod == null)
            {
                return CreateFallbackGetter(propertyInfo);
            }

            var func = (Func<T, Tres>)Delegate.CreateDelegate(typeof(Func<T, Tres>), getMethod);
            // Add a wrapper which performs boxing of the function
            Func<object, object> res = (object x) => (object)func((T)x);
            return res;
        }

        private static Func<object, object> CreateFallbackGetter(PropertyInfo propertyInfo)
        {
            return x => propertyInfo.GetValue(x, null);
        }
    }
}
