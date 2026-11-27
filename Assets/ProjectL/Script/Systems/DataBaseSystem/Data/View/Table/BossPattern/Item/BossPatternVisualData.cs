using System;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.BossPattern.Item
{
    /// <summary>
    /// 특성이 아닌 보스 패턴 하나(지형 분쇄·꼬리 휩쓸기·음파·발구르기·포효)의 정보창 외형입니다(보스 패턴 정보창 설계 BI2).
    /// 열쇠는 Core 표시 식별자 <see cref="BossPatternKey"/>이고, 수치는 Core 패턴 사실에서 설명 틀 토큰으로 채웁니다.
    /// DB를 만들 때 SO가 한 번 만들고 표가 들고 있는 읽기 전용 값입니다.
    /// </summary>
    /// <remarks>
    /// 어느 토큰을 쓸 수 있는지와 아군 피해 여부를 읽는 법은 전투 View의 토큰 표(<c>BossPatternDescriptionBindings</c>)가 키마다 정합니다.
    /// 이 값은 틀 모양만 가집니다. 틀 검사는 전투 표시 표 묶음을 만들 때 합니다(부트의 View 초기화).
    /// </remarks>
    internal sealed class BossPatternVisualData : IData
    {
        internal BossPatternVisualData(BossPatternKey key, string displayName, Sprite icon, string description,
            string friendlyFireDescription, bool hideInUnitInfo)
        {
            Key = key;
            DisplayName = displayName ?? string.Empty;
            Icon = icon;
            Description = description ?? string.Empty;
            FriendlyFireDescription = friendlyFireDescription ?? string.Empty;
            HideInUnitInfo = hideInUnitInfo;
        }

        public BossPatternKey Key { get; }

        /// <summary>정보창 호버 제목입니다. 비면 표를 만들 때 거절합니다.</summary>
        public string DisplayName { get; }

        /// <summary>정보창 칸 아이콘입니다. 비어 있으면 null이고, 칸 버튼은 남지만 그림은 꺼집니다.</summary>
        public Sprite Icon { get; }

        /// <summary>설명 틀입니다. 토큰은 그 키의 토큰 표에 있는 이름만 씁니다. 비어 있어도 됩니다.</summary>
        public string Description { get; }

        /// <summary>그 패턴이 보스의 아군도 다치게 할 때만 덧붙이는 줄입니다. 비어 있으면 붙이지 않습니다.</summary>
        public string FriendlyFireDescription { get; }

        /// <summary>
        /// 참이면 정보창에 이 패턴 칸을 붙이지 않습니다(설계 Q-BI11 — 2026-11-24 사용자 "Hidden을 SO로"). 줄과 틀은 그대로 검사하므로 끄면 바로 다시 보입니다.
        /// 숨긴 패턴은 특성 줄을 대신하지도 않고, 그 패턴에 붙는 상태 줄(체력 경계·단계)도 보이지 않습니다.
        /// </summary>
        public bool HideInUnitInfo { get; }

        internal void Validate()
        {
            if (Key == BossPatternKey.None || !System.Enum.IsDefined(typeof(BossPatternKey), Key))
                throw new InvalidOperationException($"[BossPatternVisualData] 패턴 키가 비었거나 정의되지 않았습니다: {Key}");
            if (string.IsNullOrWhiteSpace(DisplayName))
                throw new InvalidOperationException($"[BossPatternVisualData] 표시 이름이 비었습니다(정보창 호버 제목): {Key}");
        }
    }
}
