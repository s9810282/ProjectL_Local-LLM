using System;
using ProjectL.Framework.DataBase;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.SoulField.Item
{
    /// <summary>전장 영혼의 모습과 수집·소멸 연출 설정, 칸 호버 설명이다. 높이는 칸 폭 기준, 시간은 초 단위다.</summary>
    internal sealed class SoulFieldVisualData : IData
    {
        internal GameObject Prefab { get; }
        internal float FieldHeight { get; }
        internal float CollectorHeight { get; }
        internal float CollectSeconds { get; }
        internal float RemoveSeconds { get; }
        /// <summary>영혼 칸 호버 설명 창의 제목이다.</summary>
        internal string DisplayName { get; }
        /// <summary>영혼 칸 호버 설명 틀이다. 토큰 {회복량}·{남은턴}을 쓸 수 있고(CombatEnvironmentTokenBindings.Soul), 빈 문구면 설명 창을 열지 않는다.</summary>
        internal string Description { get; }

        internal SoulFieldVisualData(GameObject prefab, float fieldHeight, float collectorHeight, float collectSeconds, float removeSeconds,
            string displayName, string description)
        {
            if (prefab == null) throw new InvalidOperationException("전장 영혼 표시 프리팹이 필요합니다.");
            Prefab = prefab;
            FieldHeight = RequireRange(fieldHeight, float.MaxValue, nameof(fieldHeight));
            CollectorHeight = RequireRange(collectorHeight, float.MaxValue, nameof(collectorHeight));
            CollectSeconds = RequireRange(collectSeconds, 1f, nameof(collectSeconds));
            RemoveSeconds = RequireRange(removeSeconds, 1f, nameof(removeSeconds));
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
        }

        private static float RequireRange(float value, float max, string name)
        {
            if (!(value >= 0f && value <= max))
                throw new InvalidOperationException($"전장 영혼 표시 설정 {name} 값이 범위를 벗어났습니다.");
            return value;
        }
    }

    [CreateAssetMenu(fileName = "SoulFieldVisual_Default", menuName = "ProjectL/Database/View/SoulFieldVisual")]
    internal sealed class SoulFieldVisualDataSO : DatabaseItem
    {
        [SerializeField] private GameObject prefab;
        [SerializeField, Min(0f)] private float fieldHeight;
        [SerializeField, Min(0f)] private float collectorHeight = 0.5f;
        [SerializeField, Range(0f, 1f)] private float collectSeconds;
        [SerializeField, Range(0f, 1f)] private float removeSeconds;

        [Header("칸 호버 설명")]
        [Tooltip("영혼 칸에 마우스를 올렸을 때 설명 창의 제목입니다.")]
        [SerializeField] private string displayName = "영혼";
        [Tooltip("영혼 칸 설명입니다. {회복량} = 흡수할 때 회복하는 체력, {남은턴} = 사라질 때까지 남은 진영 턴 종료 수입니다. 비우면 설명 창을 열지 않습니다.")]
        [TextArea(2, 6)]
        [SerializeField] private string description =
            "적이 쓰러진 자리에 남은 영혼입니다.\n아군 유닛이 이 칸에 들어오거나 지나가면 영혼을 흡수해 이번 회차 동안 공격력과 최대 체력이 늘어납니다.\n진영 턴이 {남은턴}번 끝나면 사라집니다.";

        public override IData GetData() => new SoulFieldVisualData(prefab, fieldHeight, collectorHeight, collectSeconds, removeSeconds,
            displayName, description);
    }
}
