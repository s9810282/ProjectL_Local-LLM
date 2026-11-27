using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Global
{
    /// <summary>미리 계산한 유닛 정보와 상세창의 범위·경험치 표시 원본입니다.</summary>
    internal readonly struct UnitInfoPreview
    {
        internal UnitInfoPreview(UnitInfoContent content, OwnedCharacterStatsSnapshot stats)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
        }

        internal UnitInfoContent Content { get; }
        internal OwnedCharacterStatsSnapshot Stats { get; }
    }

    /// <summary>조회한 사실을 상세 위젯에 전달하는 표시값입니다. 규칙 계산이나 선택 상태는 갖지 않습니다.</summary>
    internal sealed class UnitInfoContent
    {
        internal static UnitInfoContent FromStats(OwnedCharacterStatsSnapshot unit, UnitVisualData visual,
            UnitCardTraitContent[] abilities)
        {
            var stats = unit.Stats;
            return new UnitInfoContent(stats.CategoryKey, visual.DisplayName, visual.InfoIcon,
                unit.Level, stats.MaxHealth, stats.AttackPower, stats.PhysicalDefense, stats.MoveRange,
                stats.AttackRange, abilities, stats.MoveMethod);
        }

        internal UnitInfoContent(CategoryKey? category, string name, Sprite portrait, int? level, int? health,
            int? attack, int? defense, int? moveDistance, int? attackDistance, UnitCardTraitContent[] abilities,
            MoveMethod? moveMethod)
        {
            Category = category;
            Name = name;
            Portrait = portrait;
            Level = level;
            Health = health;
            Attack = attack;
            Defense = defense;
            MoveDistance = moveDistance;
            AttackDistance = attackDistance;
            Abilities = abilities ?? throw new ArgumentNullException(nameof(abilities));
            MoveMethod = moveMethod;
        }

        internal CategoryKey? Category { get; }
        internal string Name { get; }
        internal Sprite Portrait { get; }
        internal int? Level { get; }
        internal int? Health { get; }
        internal int? Attack { get; }
        internal int? Defense { get; }
        internal int? MoveDistance { get; }
        internal int? AttackDistance { get; }
        internal UnitCardTraitContent[] Abilities { get; }
        internal MoveMethod? MoveMethod { get; }
    }
}
