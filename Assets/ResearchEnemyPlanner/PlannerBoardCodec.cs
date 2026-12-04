using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner
{
    /// <summary>
    /// 연구용 시제품(LLMTest/docs/2026-12-03-planner-out-of-process-check-design.md §3): 계획 AI가 받는 것(판·타일 규칙·성향 값)을
    /// 바이트로 바꾸고 되살린다. 계획 계산을 다른 프로세스(.NET)에 맡길 수 있는지 알아보려는 것이다. 평소에는 아무도 부르지 않는다.
    /// 형식마다 손으로 쓰지 않고 객체들을 리플렉션으로 훑는다.
    /// - Core 형식(클래스·구조체): 생성자를 부르지 않고 빈 객체를 만든 뒤 필드를 이름순으로 채운다. 형식을 처음 만날 때 필드 이름
    ///   목록을 함께 적고, 읽는 쪽의 목록과 다르면 멈춘다(두 쪽의 소스가 어긋난 것을 잡는다).
    /// - 같은 객체를 가리키는 관계: 객체마다 번호를 매겨 두 번째부터는 번호만 적는다.
    /// - 목록·배열: 원소를 순서대로. 사전·집합: 속 구조는 실행기마다 달라 옮기지 않고, 원소를 열거 순서대로 옮겨 같은 순서로
    ///   다시 넣는다(비교기도 함께). 읽기 전용 포장은 속을 옮기고 다시 포장한다.
    /// - 형식의 정적 읽기 전용 필드가 들고 있는 객체(하나뿐인 값)는 옮기지 않고 "어느 형식의 어느 필드"만 적는다. 되살린 판이
    ///   읽는 쪽의 그 객체를 가리켜야 "같은 객체인가" 비교가 그대로 맞는다.
    /// - 옮길 수 없는 것(대리자, 컴파일러가 만든 형식, 모르는 시스템 형식)은 세기만 한다. 하나라도 있으면 실패다.
    /// 리플렉션이라 느리다. 여기서 잰 시간은 위쪽 한계로 읽는다.
    /// </summary>
    internal static class PlannerBoardCodec
    {
        private const int Magic = 0x31425050;

        private const string CorePrefix = "ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.";

        /// <summary>바꾸면서 센 것: 객체 수, 형식별 수, 옮길 수 없던 형식.</summary>
        internal sealed class Census
        {
            /// <summary>번호를 매긴 객체 수(글자열과 하나뿐인 값은 빼고).</summary>
            internal int Objects;
            /// <summary>서로 다른 글자열 수.</summary>
            internal int Strings;
            /// <summary>정적 필드의 하나뿐인 값을 가리킨 횟수.</summary>
            internal int Singletons;
            internal readonly SortedDictionary<string, int> ByType = new SortedDictionary<string, int>(StringComparer.Ordinal);
            /// <summary>옮길 수 없던 형식과 만난 횟수. 비어 있어야 한다.</summary>
            internal readonly SortedDictionary<string, int> Unsupported = new SortedDictionary<string, int>(StringComparer.Ordinal);
            /// <summary>필드째로 옮긴 시스템 구조체(실행기마다 필드 이름이 다를 수 있어 따로 적어 둔다).</summary>
            internal readonly SortedDictionary<string, int> SystemStructs = new SortedDictionary<string, int>(StringComparer.Ordinal);

            internal void Add(Census other)
            {
                Objects += other.Objects;
                Strings += other.Strings;
                Singletons += other.Singletons;
                Merge(ByType, other.ByType);
                Merge(Unsupported, other.Unsupported);
                Merge(SystemStructs, other.SystemStructs);
            }

            private static void Merge(SortedDictionary<string, int> into, SortedDictionary<string, int> from)
            {
                foreach (var pair in from) into[pair.Key] = (into.TryGetValue(pair.Key, out int count) ? count : 0) + pair.Value;
            }
        }

        /// <summary>
        /// 객체 하나(와 거기 매달린 모든 것)를 바이트로 바꾼다. census를 주면 옮길 수 없는 형식을 만나도 멈추지 않고 세기만 한다
        /// (그 자리는 null로 적히므로 그 바이트는 쓰면 안 된다). census가 없으면 예외를 던진다.
        /// </summary>
        internal static byte[] Write(object root, Census census = null)
        {
            using var stream = new MemoryStream(1 << 16);
            using (var output = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                output.Write(Magic);
                var writer = new Writer(output, census ?? new Census());
                writer.Reference(root);
                if (census == null && writer.Census.Unsupported.Count > 0)
                    throw new NotSupportedException("옮길 수 없는 형식: " + string.Join(", ", writer.Census.Unsupported.Keys));
            }
            return stream.ToArray();
        }

        /// <summary><see cref="Write"/>가 만든 바이트에서 객체를 되살린다.</summary>
        internal static object Read(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes, false);
            using var input = new BinaryReader(stream, Encoding.UTF8, true);
            if (input.ReadInt32() != Magic) throw new InvalidDataException("판 바이트가 아닙니다.");
            return new Reader(input).Reference();
        }

        /// <summary>형식 이름을 짧게(세는 표용).</summary>
        internal static string Display(Type type)
        {
            if (type.IsArray) return Display(type.GetElementType()) + "[]";
            string name = type.IsGenericType ? type.GetGenericTypeDefinition().FullName : type.FullName;
            name ??= type.Name;
            if (name.StartsWith(CorePrefix, StringComparison.Ordinal)) name = name.Substring(CorePrefix.Length);
            if (!type.IsGenericType) return name;
            int tick = name.IndexOf('`');
            if (tick >= 0) name = name.Substring(0, tick);
            return name + "<" + string.Join(",", type.GetGenericArguments().Select(Display)) + ">";
        }

        // ---------------------------------------------------------------- 형식 가르기(쓰는 쪽과 읽는 쪽이 같은 규칙을 써야 한다)

        private enum Shape : byte
        {
            Fields,
            Array,
            Boxed,
            List,
            Dictionary,
            HashSet,
            ReadOnlyCollection,
            ReadOnlyDictionary,
            Unsupported
        }

        private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly ConcurrentDictionary<Type, Shape> Shapes = new ConcurrentDictionary<Type, Shape>();
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> FieldCache = new ConcurrentDictionary<Type, FieldInfo[]>();
        private static readonly ConcurrentDictionary<Type, KeyValuePair<FieldInfo, object>[]> SingletonCache =
            new ConcurrentDictionary<Type, KeyValuePair<FieldInfo, object>[]>();
        private static readonly ConcurrentDictionary<Type, object> DefaultComparers = new ConcurrentDictionary<Type, object>();
        private static readonly ConcurrentDictionary<string, Type> Resolved = new ConcurrentDictionary<string, Type>(StringComparer.Ordinal);

        private static Shape ShapeOf(Type type) => Shapes.GetOrAdd(type, Classify);

        private static Shape Classify(Type type)
        {
            if (type.IsArray) return type.GetArrayRank() == 1 ? Shape.Array : Shape.Unsupported;
            if (type.IsPointer || type == typeof(IntPtr) || type == typeof(UIntPtr)) return Shape.Unsupported;
            if (type.IsValueType) return Shape.Boxed;
            if (typeof(Delegate).IsAssignableFrom(type) || typeof(Type).IsAssignableFrom(type)) return Shape.Unsupported;
            if (type.IsGenericType)
            {
                Type definition = type.GetGenericTypeDefinition();
                if (definition == typeof(List<>)) return Shape.List;
                if (definition == typeof(Dictionary<,>)) return Shape.Dictionary;
                if (definition == typeof(HashSet<>)) return Shape.HashSet;
                if (definition == typeof(ReadOnlyCollection<>)) return Shape.ReadOnlyCollection;
                if (definition == typeof(ReadOnlyDictionary<,>)) return Shape.ReadOnlyDictionary;
            }
            if (IsSystem(type)) return Shape.Unsupported;
            // 컴파일러가 만든 형식(람다를 담는 클래스, 반복기)은 이름이 컴파일러마다 달라 옮길 수 없다.
            if (type.Name.IndexOf('<') >= 0) return Shape.Unsupported;
            return Shape.Fields;
        }

        private static bool IsSystem(Type type)
        {
            string space = type.Namespace ?? "";
            return space == "System" || space.StartsWith("System.", StringComparison.Ordinal) ||
                   space.StartsWith("Microsoft.", StringComparison.Ordinal) || space.StartsWith("Mono.", StringComparison.Ordinal) ||
                   space.StartsWith("Unity", StringComparison.Ordinal);
        }

        private static bool IsLeaf(Type type) =>
            type.IsEnum || (type.IsPrimitive && type != typeof(IntPtr) && type != typeof(UIntPtr)) || type == typeof(decimal) ||
            type == typeof(Guid) || type == typeof(DateTime) || type == typeof(TimeSpan);

        /// <summary>형식의 인스턴스 필드 전부: 바탕 형식 것부터, 같은 형식 안에서는 이름순.</summary>
        private static FieldInfo[] Fields(Type type) => FieldCache.GetOrAdd(type, t =>
        {
            var chain = new List<Type>();
            for (Type current = t; current != null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
                chain.Add(current);
            chain.Reverse();
            return chain.SelectMany(c => c.GetFields(Declared).OrderBy(f => f.Name, StringComparer.Ordinal)).ToArray();
        });

        /// <summary>형식(과 바탕 형식)의 정적 읽기 전용 필드가 들고 있는 그 형식의 객체들.</summary>
        private static KeyValuePair<FieldInfo, object>[] Singletons(Type type) => SingletonCache.GetOrAdd(type, t =>
        {
            var found = new List<KeyValuePair<FieldInfo, object>>();
            for (Type current = t; current != null && current != typeof(object); current = current.BaseType)
            {
                if (current.ContainsGenericParameters) continue;
                foreach (var field in current.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                             .OrderBy(f => f.Name, StringComparer.Ordinal))
                {
                    if (!field.IsInitOnly || field.FieldType.IsValueType || !field.FieldType.IsAssignableFrom(t)) continue;
                    object value = field.GetValue(null);
                    if (value != null && value.GetType() == t) found.Add(new KeyValuePair<FieldInfo, object>(field, value));
                }
            }
            return found.ToArray();
        });

        private static object DefaultComparer(Type key) => DefaultComparers.GetOrAdd(key, k =>
            typeof(EqualityComparer<>).MakeGenericType(k).GetProperty("Default", BindingFlags.Static | BindingFlags.Public).GetValue(null));

        private static Type Resolve(string name) => Resolved.GetOrAdd(name, n =>
        {
            Type type = Type.GetType(n, false);
            if (type != null) return type;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(n, false);
                if (type != null) return type;
            }
            throw new InvalidDataException("읽는 쪽에 없는 형식: " + n);
        });

        private sealed class ByReference : IEqualityComparer<object>
        {
            internal static readonly ByReference Instance = new ByReference();
            bool IEqualityComparer<object>.Equals(object left, object right) => ReferenceEquals(left, right);
            int IEqualityComparer<object>.GetHashCode(object value) => RuntimeHelpers.GetHashCode(value);
        }

        // ---------------------------------------------------------------- 쓰기

        private sealed class Writer
        {
            private readonly BinaryWriter _output;
            private readonly Dictionary<object, int> _ids = new Dictionary<object, int>(ByReference.Instance);
            private readonly Dictionary<Type, int> _types = new Dictionary<Type, int>();
            private readonly Dictionary<string, int> _strings = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly HashSet<Type> _layouts = new HashSet<Type>();

            internal Census Census { get; }

            internal Writer(BinaryWriter output, Census census)
            {
                _output = output;
                Census = census;
            }

            private void Number(int value)
            {
                uint rest = (uint)value;
                while (rest >= 0x80)
                {
                    _output.Write((byte)(rest | 0x80));
                    rest >>= 7;
                }
                _output.Write((byte)rest);
            }

            private void Text(string value)
            {
                if (_strings.TryGetValue(value, out int known))
                {
                    Number(known + 1);
                    return;
                }
                Number(0);
                _output.Write(value);
                _strings.Add(value, _strings.Count);
                Census.Strings++;
            }

            private void TypeRef(Type type)
            {
                if (_types.TryGetValue(type, out int known))
                {
                    Number(known + 1);
                    return;
                }
                Number(0);
                if (type.IsArray)
                {
                    _output.Write((byte)1);
                    TypeRef(type.GetElementType());
                }
                else if (type.IsGenericType)
                {
                    _output.Write((byte)2);
                    _output.Write(type.GetGenericTypeDefinition().FullName);
                    Type[] arguments = type.GetGenericArguments();
                    _output.Write((byte)arguments.Length);
                    foreach (Type argument in arguments) TypeRef(argument);
                }
                else
                {
                    _output.Write((byte)0);
                    _output.Write(type.FullName);
                }
                _types.Add(type, _types.Count);
            }

            /// <summary>형식을 처음 만날 때 필드 이름 목록을 적는다(읽는 쪽이 자기 목록과 견준다).</summary>
            private void Layout(Type type, FieldInfo[] fields)
            {
                if (!_layouts.Add(type)) return;
                Number(fields.Length);
                foreach (FieldInfo field in fields) _output.Write(field.Name);
            }

            private void Unsupported(Type type)
            {
                string name = Display(type);
                Census.Unsupported[name] = (Census.Unsupported.TryGetValue(name, out int count) ? count : 0) + 1;
            }

            /// <summary>선언 형식이 알려진 자리 하나(필드·원소)를 적는다.</summary>
            private void Slot(Type declared, object value)
            {
                if (!declared.IsValueType)
                {
                    Reference(value);
                    return;
                }
                Type inner = Nullable.GetUnderlyingType(declared);
                if (inner == null)
                {
                    Struct(declared, value);
                    return;
                }
                _output.Write(value != null);
                if (value != null) Struct(inner, value);
            }

            private void Struct(Type type, object value)
            {
                if (IsLeaf(type))
                {
                    Leaf(type, value);
                    return;
                }
                if (type.IsPointer || type == typeof(IntPtr) || type == typeof(UIntPtr))
                {
                    Unsupported(type);
                    return;
                }
                FieldInfo[] fields = Fields(type);
                if (_layouts.Add(type))
                {
                    Number(fields.Length);
                    foreach (FieldInfo field in fields) _output.Write(field.Name);
                    if (IsSystem(type))
                    {
                        string name = Display(type);
                        Census.SystemStructs[name] = (Census.SystemStructs.TryGetValue(name, out int count) ? count : 0) + 1;
                    }
                }
                foreach (FieldInfo field in fields) Slot(field.FieldType, field.GetValue(value));
            }

            private void Leaf(Type type, object value)
            {
                switch (Type.GetTypeCode(type))
                {
                    case TypeCode.Boolean: _output.Write((bool)value); break;
                    case TypeCode.Char: _output.Write((ushort)(char)value); break;
                    case TypeCode.SByte: _output.Write(Convert.ToSByte(value)); break;
                    case TypeCode.Byte: _output.Write(Convert.ToByte(value)); break;
                    case TypeCode.Int16: _output.Write(Convert.ToInt16(value)); break;
                    case TypeCode.UInt16: _output.Write(Convert.ToUInt16(value)); break;
                    case TypeCode.Int32: _output.Write(Convert.ToInt32(value)); break;
                    case TypeCode.UInt32: _output.Write(Convert.ToUInt32(value)); break;
                    case TypeCode.Int64: _output.Write(Convert.ToInt64(value)); break;
                    case TypeCode.UInt64: _output.Write(Convert.ToUInt64(value)); break;
                    case TypeCode.Single: _output.Write((float)value); break;
                    case TypeCode.Double: _output.Write((double)value); break;
                    case TypeCode.Decimal: _output.Write((decimal)value); break;
                    case TypeCode.DateTime: _output.Write(((DateTime)value).ToBinary()); break;
                    default:
                        if (type == typeof(Guid)) _output.Write(((Guid)value).ToByteArray());
                        else if (type == typeof(TimeSpan)) _output.Write(((TimeSpan)value).Ticks);
                        else throw new NotSupportedException("잎 형식이 아닙니다: " + type);
                        break;
                }
            }

            private void Comparer(object comparer, Type key)
            {
                object standard = DefaultComparer(key);
                if (comparer == null || ReferenceEquals(comparer, standard) || comparer.GetType() == standard.GetType())
                    _output.Write((byte)0);
                else if (ReferenceEquals(comparer, StringComparer.Ordinal))
                    _output.Write((byte)1);
                else if (ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase))
                    _output.Write((byte)2);
                else
                {
                    _output.Write((byte)9);
                    Reference(comparer);
                }
            }

            /// <summary>참조 하나: 0 없음, 1 앞에 나온 객체의 번호, 2 새 객체, 3 글자열, 4 정적 필드의 하나뿐인 값.</summary>
            internal void Reference(object value)
            {
                if (value == null)
                {
                    _output.Write((byte)0);
                    return;
                }
                if (value is string text)
                {
                    _output.Write((byte)3);
                    Text(text);
                    return;
                }
                if (_ids.TryGetValue(value, out int id))
                {
                    _output.Write((byte)1);
                    Number(id);
                    return;
                }
                Type type = value.GetType();
                Shape shape = ShapeOf(type);
                if (shape == Shape.Unsupported)
                {
                    Unsupported(type);
                    _output.Write((byte)0);
                    return;
                }
                if (shape == Shape.Fields)
                {
                    foreach (var holder in Singletons(type))
                    {
                        if (!ReferenceEquals(holder.Value, value)) continue;
                        _output.Write((byte)4);
                        TypeRef(holder.Key.DeclaringType);
                        Text(holder.Key.Name);
                        Census.Singletons++;
                        return;
                    }
                }
                _output.Write((byte)2);
                TypeRef(type);
                _ids.Add(value, _ids.Count);
                Census.Objects++;
                string display = Display(type);
                Census.ByType[display] = (Census.ByType.TryGetValue(display, out int seen) ? seen : 0) + 1;
                switch (shape)
                {
                    case Shape.Array:
                    {
                        var array = (Array)value;
                        Type element = type.GetElementType();
                        Number(array.Length);
                        for (int index = 0; index < array.Length; index++) Slot(element, array.GetValue(index));
                        break;
                    }
                    case Shape.Boxed:
                        Struct(type, value);
                        break;
                    case Shape.List:
                    {
                        var list = (IList)value;
                        Type element = type.GetGenericArguments()[0];
                        Number(list.Count);
                        for (int index = 0; index < list.Count; index++) Slot(element, list[index]);
                        break;
                    }
                    case Shape.Dictionary:
                    {
                        Type[] arguments = type.GetGenericArguments();
                        Comparer(type.GetProperty("Comparer").GetValue(value), arguments[0]);
                        var dictionary = (IDictionary)value;
                        Number(dictionary.Count);
                        foreach (DictionaryEntry entry in dictionary)
                        {
                            Slot(arguments[0], entry.Key);
                            Slot(arguments[1], entry.Value);
                        }
                        break;
                    }
                    case Shape.HashSet:
                    {
                        Type element = type.GetGenericArguments()[0];
                        Comparer(type.GetProperty("Comparer").GetValue(value), element);
                        var items = new List<object>();
                        foreach (object item in (IEnumerable)value) items.Add(item);
                        Number(items.Count);
                        foreach (object item in items) Slot(element, item);
                        break;
                    }
                    case Shape.ReadOnlyCollection:
                        Reference(type.GetProperty("Items", Hidden).GetValue(value));
                        break;
                    case Shape.ReadOnlyDictionary:
                        Reference(type.GetProperty("Dictionary", Hidden).GetValue(value));
                        break;
                    default:
                    {
                        FieldInfo[] fields = Fields(type);
                        Layout(type, fields);
                        foreach (FieldInfo field in fields) Slot(field.FieldType, field.GetValue(value));
                        break;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- 읽기

        private sealed class Reader
        {
            private readonly BinaryReader _input;
            private readonly List<object> _objects = new List<object>();
            private readonly List<Type> _types = new List<Type>();
            private readonly List<string> _strings = new List<string>();
            private readonly HashSet<Type> _layouts = new HashSet<Type>();

            internal Reader(BinaryReader input)
            {
                _input = input;
            }

            private int Number()
            {
                uint value = 0;
                int shift = 0;
                while (true)
                {
                    byte part = _input.ReadByte();
                    value |= (uint)(part & 0x7F) << shift;
                    if ((part & 0x80) == 0) return (int)value;
                    shift += 7;
                }
            }

            private string Text()
            {
                int code = Number();
                if (code > 0) return _strings[code - 1];
                string value = _input.ReadString();
                _strings.Add(value);
                return value;
            }

            private Type TypeRef()
            {
                int code = Number();
                if (code > 0) return _types[code - 1];
                byte kind = _input.ReadByte();
                Type type;
                if (kind == 1)
                {
                    type = TypeRef().MakeArrayType();
                }
                else if (kind == 2)
                {
                    Type definition = Resolve(_input.ReadString());
                    var arguments = new Type[_input.ReadByte()];
                    for (int index = 0; index < arguments.Length; index++) arguments[index] = TypeRef();
                    type = definition.MakeGenericType(arguments);
                }
                else
                {
                    type = Resolve(_input.ReadString());
                }
                _types.Add(type);
                return type;
            }

            /// <summary>형식을 처음 만날 때 적힌 필드 이름 목록을 읽어 이쪽 목록과 견준다. 다르면 두 쪽의 소스가 어긋난 것이다.</summary>
            private void Layout(Type type, FieldInfo[] fields)
            {
                if (!_layouts.Add(type)) return;
                int count = Number();
                var names = new string[count];
                for (int index = 0; index < count; index++) names[index] = _input.ReadString();
                if (count == fields.Length && !fields.Where((field, index) => field.Name != names[index]).Any()) return;
                throw new InvalidDataException("필드 목록이 다릅니다: " + Display(type) + " 쓴 쪽 [" + string.Join(",", names) + "] 읽는 쪽 [" +
                                               string.Join(",", fields.Select(f => f.Name)) + "]");
            }

            private object Slot(Type declared)
            {
                if (!declared.IsValueType) return Reference();
                Type inner = Nullable.GetUnderlyingType(declared);
                if (inner == null) return Struct(declared);
                return _input.ReadBoolean() ? Struct(inner) : null;
            }

            private object Struct(Type type)
            {
                if (IsLeaf(type)) return Leaf(type);
                FieldInfo[] fields = Fields(type);
                Layout(type, fields);
                object box = RuntimeHelpers.GetUninitializedObject(type);
                foreach (FieldInfo field in fields) field.SetValue(box, Slot(field.FieldType));
                return box;
            }

            private object Leaf(Type type)
            {
                object value;
                switch (Type.GetTypeCode(type))
                {
                    case TypeCode.Boolean: value = _input.ReadBoolean(); break;
                    case TypeCode.Char: value = (char)_input.ReadUInt16(); break;
                    case TypeCode.SByte: value = _input.ReadSByte(); break;
                    case TypeCode.Byte: value = _input.ReadByte(); break;
                    case TypeCode.Int16: value = _input.ReadInt16(); break;
                    case TypeCode.UInt16: value = _input.ReadUInt16(); break;
                    case TypeCode.Int32: value = _input.ReadInt32(); break;
                    case TypeCode.UInt32: value = _input.ReadUInt32(); break;
                    case TypeCode.Int64: value = _input.ReadInt64(); break;
                    case TypeCode.UInt64: value = _input.ReadUInt64(); break;
                    case TypeCode.Single: return _input.ReadSingle();
                    case TypeCode.Double: return _input.ReadDouble();
                    case TypeCode.Decimal: return _input.ReadDecimal();
                    case TypeCode.DateTime: return DateTime.FromBinary(_input.ReadInt64());
                    default:
                        if (type == typeof(Guid)) return new Guid(_input.ReadBytes(16));
                        if (type == typeof(TimeSpan)) return new TimeSpan(_input.ReadInt64());
                        throw new NotSupportedException("잎 형식이 아닙니다: " + type);
                }
                return type.IsEnum ? Enum.ToObject(type, value) : value;
            }

            private object Comparer()
            {
                switch (_input.ReadByte())
                {
                    case 0: return null;
                    case 1: return StringComparer.Ordinal;
                    case 2: return StringComparer.OrdinalIgnoreCase;
                    default: return Reference();
                }
            }

            internal object Reference()
            {
                byte tag = _input.ReadByte();
                if (tag == 0) return null;
                if (tag == 3) return Text();
                if (tag == 1)
                {
                    int id = Number();
                    return _objects[id] ?? throw new InvalidDataException("아직 만들어지지 않은 객체를 가리킵니다(포장 형식을 거쳐 도는 고리): " + id);
                }
                if (tag == 4)
                {
                    Type holder = TypeRef();
                    string name = Text();
                    FieldInfo field = holder.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (field == null) throw new InvalidDataException("읽는 쪽에 없는 정적 필드: " + Display(holder) + "." + name);
                    return field.GetValue(null);
                }
                if (tag != 2) throw new InvalidDataException("모르는 표시: " + tag);

                Type type = TypeRef();
                int slot = _objects.Count;
                _objects.Add(null);
                switch (ShapeOf(type))
                {
                    case Shape.Array:
                    {
                        Type element = type.GetElementType();
                        var array = Array.CreateInstance(element, Number());
                        _objects[slot] = array;
                        for (int index = 0; index < array.Length; index++) array.SetValue(Slot(element), index);
                        return array;
                    }
                    case Shape.Boxed:
                    {
                        object box = Struct(type);
                        _objects[slot] = box;
                        return box;
                    }
                    case Shape.List:
                    {
                        Type element = type.GetGenericArguments()[0];
                        var list = (IList)Activator.CreateInstance(type);
                        _objects[slot] = list;
                        int count = Number();
                        for (int index = 0; index < count; index++) list.Add(Slot(element));
                        return list;
                    }
                    case Shape.Dictionary:
                    {
                        Type[] arguments = type.GetGenericArguments();
                        object comparer = Comparer();
                        var dictionary = (IDictionary)type.GetConstructor(new[] { typeof(IEqualityComparer<>).MakeGenericType(arguments[0]) })
                            .Invoke(new[] { comparer });
                        _objects[slot] = dictionary;
                        int count = Number();
                        for (int index = 0; index < count; index++)
                        {
                            object key = Slot(arguments[0]);
                            dictionary.Add(key, Slot(arguments[1]));
                        }
                        return dictionary;
                    }
                    case Shape.HashSet:
                    {
                        Type element = type.GetGenericArguments()[0];
                        object comparer = Comparer();
                        object set = type.GetConstructor(new[] { typeof(IEqualityComparer<>).MakeGenericType(element) }).Invoke(new[] { comparer });
                        _objects[slot] = set;
                        MethodInfo add = type.GetMethod("Add", new[] { element });
                        int count = Number();
                        var argument = new object[1];
                        for (int index = 0; index < count; index++)
                        {
                            argument[0] = Slot(element);
                            add.Invoke(set, argument);
                        }
                        return set;
                    }
                    case Shape.ReadOnlyCollection:
                    {
                        Type element = type.GetGenericArguments()[0];
                        object inner = Reference();
                        object wrapped = type.GetConstructor(new[] { typeof(IList<>).MakeGenericType(element) }).Invoke(new[] { inner });
                        _objects[slot] = wrapped;
                        return wrapped;
                    }
                    case Shape.ReadOnlyDictionary:
                    {
                        Type[] arguments = type.GetGenericArguments();
                        object inner = Reference();
                        object wrapped = type.GetConstructor(new[] { typeof(IDictionary<,>).MakeGenericType(arguments) }).Invoke(new[] { inner });
                        _objects[slot] = wrapped;
                        return wrapped;
                    }
                    case Shape.Fields:
                    {
                        FieldInfo[] fields = Fields(type);
                        Layout(type, fields);
                        object made = RuntimeHelpers.GetUninitializedObject(type);
                        _objects[slot] = made;
                        foreach (FieldInfo field in fields) field.SetValue(made, Slot(field.FieldType));
                        return made;
                    }
                    default:
                        throw new InvalidDataException("옮길 수 없는 형식이 적혀 있습니다: " + Display(type));
                }
            }
        }
    }
}
