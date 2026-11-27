using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item
{
    /// <summary>기둥 잔해 한 칸의 자리입니다. 기둥에서 가까운 칸부터 하단·중단·상단입니다(2026-11-22 사용자 "하단 중단 상단").</summary>
    internal enum CombatPillarDebrisPart
    {
        /// <summary>기둥 바로 옆(낙하 첫 칸)입니다.</summary>
        Bottom = 0,

        /// <summary>하단과 상단 사이 칸입니다.</summary>
        Middle = 1,

        /// <summary>낙하 길이 끝 칸(기둥 머리)입니다. 판 끝에서 잘리면 없습니다.</summary>
        Top = 2,
    }

    /// <summary>잔해 한 자리의 프리팹과 위치 보정입니다(새 벽 칸은 보통 보정, 메운 낭떠러지 칸은 낭떠러지용 보정).</summary>
    [Serializable]
    internal sealed class CombatPillarDebrisPiece
    {
        [Tooltip("이 자리의 잔해 프리팹입니다. 칸 바탕(바닥 타일 윗면)에 프리팹 크기 그대로 놓입니다(지형 칸 배율 없음 — 기둥 프리팹과 같은 단위). 비우면 이 자리 잔해는 일반 외형(새 벽 = TerrainVisual 벽, 메운 낭떠러지 = 바닥 타일)입니다.")]
        [SerializeField] private GameObject prefab;
        [Tooltip("칸 바탕에서 옮기는 위치 보정입니다(월드 단위, 칸 배율 없음). 잔해의 돌린 방향(낙하 방향 × 아래 Y 각도) 기준이라 잔해와 함께 돕니다.")]
        [SerializeField] private Vector3 offset;
        [Tooltip("이 잔해가 낭떠러지를 메운 칸(바닥 타일 대신 잔해가 구멍을 덮음)에 놓일 때 쓰는 위치 보정입니다(월드 단위, 기준은 그 칸 바닥 타일 윗면). " +
            "위 보정 대신 쓰이고, 잔해와 함께 돕니다(2026-11-22 사용자 \"타일이 될 때 offset, pivot이 중앙\"). 0이면 잔해 가운데가 바닥 높이입니다.")]
        [SerializeField] private Vector3 filledCliffOffset;

        internal GameObject Prefab => prefab;
        internal Vector3 Offset => offset;
        internal Vector3 FilledCliffOffset => filledCliffOffset;

        internal void Validate(string label)
        {
            if (!IsFinite(offset) || !IsFinite(filledCliffOffset))
                throw new InvalidOperationException($"[CombatPresentationSettingsData] {label} 위치 보정은 유한한 수여야 합니다.");
        }

        private static bool IsFinite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }

    /// <summary>
    /// 기둥이 무너진 뒤 생기는 잔해(새 벽·메운 낭떠러지)의 외형입니다(2026-11-22 사용자 "Debris 3종류 하단·중단·상단, Offset, 각도 y 60~120 랜덤").
    /// 잔해 칸은 기둥에서 가까운 순서로 하단 → 중단 → 상단이고(낙하 길이가 3보다 길면 사이 칸은 모두 중단), 방향은 낙하 방향 기준 Y 각도입니다(범위면 놓을 때 한 번 무작위).
    /// </summary>
    [Serializable]
    internal sealed class CombatPillarDebrisSettings
    {
        [SerializeField] private CombatPillarDebrisPiece bottom = new();
        [SerializeField] private CombatPillarDebrisPiece middle = new();
        [SerializeField] private CombatPillarDebrisPiece top = new();
        [Tooltip("잔해 Y 각도의 최솟값입니다(도). 낙하 방향 기준(0 = 잔해 앞 +Z가 낙하 방향)이고, 프리팹 자체 회전 앞에 더해집니다. 최댓값과 다르면 그 사이에서 무작위로 한 번 고르고, " +
            "같은 잔해는 이 전투 동안 그 각도를 그대로 씁니다. 붕괴 클립 조각과 같은 방향으로 눕히려면 최솟값·최댓값을 같게 두세요(2026-11-22 사용자).")]
        [SerializeField] private float yawMin = 90f;
        [Tooltip("잔해 Y 각도의 최댓값입니다(도, 낙하 방향 기준). 최솟값 이상이어야 합니다. 최솟값과 같으면 늘 그 각도입니다.")]
        [SerializeField] private float yawMax = 90f;

        internal float YawMin => yawMin;
        internal float YawMax => yawMax;

        /// <summary>그 자리의 프리팹·보정입니다.</summary>
        internal CombatPillarDebrisPiece PieceOf(CombatPillarDebrisPart part) => part switch
        {
            CombatPillarDebrisPart.Bottom => bottom,
            CombatPillarDebrisPart.Middle => middle,
            CombatPillarDebrisPart.Top => top,
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, "알 수 없는 잔해 자리입니다."),
        };

        internal void Validate()
        {
            if (bottom == null || middle == null || top == null)
                throw new InvalidOperationException("[CombatPresentationSettingsData] 기둥 잔해 하단·중단·상단 칸이 필요합니다.");
            bottom.Validate("기둥 잔해 하단");
            middle.Validate("기둥 잔해 중단");
            top.Validate("기둥 잔해 상단");
            if (!float.IsFinite(yawMin) || !float.IsFinite(yawMax))
                throw new InvalidOperationException("[CombatPresentationSettingsData] 기둥 잔해 Y 각도는 유한한 수여야 합니다.");
            if (yawMax < yawMin)
                throw new InvalidOperationException($"[CombatPresentationSettingsData] 기둥 잔해 Y 각도 최댓값({yawMax})이 최솟값({yawMin})보다 작습니다.");
        }
    }
}
