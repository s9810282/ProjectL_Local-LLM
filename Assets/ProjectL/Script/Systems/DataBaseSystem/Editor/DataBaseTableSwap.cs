#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ProjectL.Systems.DataBaseSystem.Editor
{
    /// <summary>
    /// 산 그룹 객체(<c>InGameDataBase</c>·<c>ViewDataBase</c>)의 표 안을 후보 그룹 객체의 표 것으로 바꿔 끼웁니다(DB SO 실시간 반영 설계 LR3, 계획 TP-6).
    /// 표 객체 자체는 그대로 두므로, 표를 들고 쓰는 쪽은 다음 조회부터 새 값을 봅니다. 에디터 전용이고 빌드에는 없습니다.
    /// </summary>
    /// <remarks>
    /// 짝은 그룹 형식이 직접 선언한 공개 인스턴스 속성 중 형식이 인터페이스인 것(표 조회 계약)을 이름으로 정합니다.
    /// 짝지은 두 표의 구체 형식이 같으면, 형식 계층의 인스턴스 필드를 모두 후보 것으로 복사합니다.
    /// 표는 생성자에서 채운 사전·목록·설정 값과 다른 표 참조만 가지므로(계획 §1), 필드 복사가 곧 "같은 표를 새로 만든 것"과 같습니다.
    /// 한쪽만 있는 선택 표나 구체 형식이 다른 표는 건너뛰고 이름을 돌려줍니다(다음 재생부터 반영).
    /// </remarks>
    internal static class DataBaseTableSwap
    {
        private const BindingFlags TableProperties = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
        private const BindingFlags TableFields =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>
        /// 바꿔 끼우기 전 값의 기록입니다(묶음 끝 검토 M1). <see cref="Restore"/>가 기록한 표를 바꾸기 전 값으로 되돌립니다. 한 번만 씁니다.
        /// </summary>
        internal sealed class Undo
        {
            private readonly List<(object Table, FieldInfo Field, object Value)> _fields = new();

            internal void Record(object table, FieldInfo field) => _fields.Add((table, field, field.GetValue(table)));

            internal void Restore()
            {
                foreach ((object table, FieldInfo field, object value) in _fields)
                    field.SetValue(table, value);
                _fields.Clear();
            }
        }

        /// <summary>
        /// 바꿔 끼운 표 수를 돌려줍니다. 바꾸지 못한 표는 "그룹.속성" 이름을 <paramref name="skipped"/>에 더합니다.
        /// <paramref name="undo"/>가 있으면 바꾸기 전 값을 거기에 적습니다.
        /// </summary>
        internal static int Swap(object live, object candidate, ICollection<string> skipped, Undo undo = null)
        {
            if (live == null)
                throw new ArgumentNullException(nameof(live));
            if (candidate == null)
                throw new ArgumentNullException(nameof(candidate));
            if (skipped == null)
                throw new ArgumentNullException(nameof(skipped));

            Type groupType = live.GetType();
            if (candidate.GetType() != groupType)
                throw new InvalidOperationException(
                    $"[DataBaseTableSwap] 산 그룹과 후보 그룹의 형식이 다릅니다: {groupType.Name} / {candidate.GetType().Name}.");

            int swapped = 0;
            foreach (PropertyInfo property in groupType.GetProperties(TableProperties))
            {
                if (!IsTableProperty(property))
                    continue;

                object liveTable = property.GetValue(live);
                object candidateTable = property.GetValue(candidate);
                if (liveTable == null && candidateTable == null)
                    continue;
                if (liveTable == null || candidateTable == null || liveTable.GetType() != candidateTable.GetType())
                {
                    skipped.Add($"{groupType.Name}.{property.Name}");
                    continue;
                }

                CopyFields(candidateTable, liveTable, undo);
                swapped++;
            }

            return swapped;
        }

        private static bool IsTableProperty(PropertyInfo property) =>
            property.CanRead && property.GetIndexParameters().Length == 0 && property.PropertyType.IsInterface;

        private static void CopyFields(object source, object target, Undo undo)
        {
            for (Type type = target.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(TableFields))
                {
                    undo?.Record(target, field);
                    field.SetValue(target, field.GetValue(source));
                }
            }
        }
    }
}
#endif
