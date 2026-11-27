using System;
using ProjectL.Framework.DataBase;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item
{
    /// <summary>
    /// 이동 플랫폼의 표현 값입니다(기둥·플랫폼 View 설계 PP4, 결정 Q-PP4 A). 길이·경로·순서·방향은 Core 값이라 포함하지 않습니다.
    /// 플랫폼 한 칸마다 칸 프리팹 하나를 모양 축으로 늘어놓고, 진행 방향 앞에 화살표를 하나 둡니다.
    /// </summary>
    internal sealed class PlatformVisualData : IData
    {
        /// <summary>플랫폼 한 칸의 외형입니다. 칸 가운데 바닥면에 놓이고 지형 칸 배율(한 칸 = 2 기준)을 따릅니다.</summary>
        public GameObject CellPrefab { get; }

        /// <summary>칸 자리 기준 위치 보정입니다(월드 단위, x = 필드 오른쪽, y = 위, z = 필드 앞).</summary>
        public Vector3 CellLocalOffset { get; }

        /// <summary>진행 방향 화살표입니다. 프리팹의 +Z가 화살표 끝 방향입니다.</summary>
        public GameObject ArrowPrefab { get; }

        /// <summary>화살표를 플랫폼 앞 가장자리에서 진행 방향으로 더 내보낼 거리(칸 단위)입니다.</summary>
        public float ArrowDistance { get; }

        /// <summary>화살표를 바닥면에서 올리는 높이(월드 단위)입니다.</summary>
        public float ArrowLift { get; }

        /// <summary>한 칸 이동(사건 57 Translation)의 연출 시간(초)입니다. 탑승자도 같은 시간으로 함께 미끄러집니다.</summary>
        public float StepSeconds { get; }

        /// <summary>끝점 반전(사건 57 Turnaround)에서 화살표를 뒤집은 뒤 멈추는 시간(초)입니다. 0이면 멈추지 않습니다.</summary>
        public float TurnaroundSeconds { get; }

        /// <summary>플랫폼 칸 호버 설명의 이름입니다.</summary>
        public string DisplayName { get; }

        /// <summary>플랫폼 칸 호버 설명입니다.</summary>
        public string Description { get; }

        /// <exception cref="InvalidOperationException">프리팹이 없거나 시간·거리 값이 범위를 벗어날 때입니다.</exception>
        internal PlatformVisualData(GameObject cellPrefab, Vector3 cellLocalOffset, GameObject arrowPrefab, float arrowDistance,
            float arrowLift, float stepSeconds, float turnaroundSeconds, string displayName, string description)
        {
            if (cellPrefab == null)
                throw new InvalidOperationException("[PlatformVisualData] 칸 프리팹(cellPrefab)이 필요합니다.");
            if (arrowPrefab == null)
                throw new InvalidOperationException("[PlatformVisualData] 화살표 프리팹(arrowPrefab)이 필요합니다.");
            if (!float.IsFinite(arrowDistance) || arrowDistance < 0f)
                throw new InvalidOperationException($"[PlatformVisualData] 화살표 거리(arrowDistance)는 0 이상이어야 합니다. 값: {arrowDistance}");
            if (!float.IsFinite(arrowLift))
                throw new InvalidOperationException($"[PlatformVisualData] 화살표 높이(arrowLift)가 올바르지 않습니다. 값: {arrowLift}");
            if (!(stepSeconds > 0f) || !float.IsFinite(stepSeconds))
                throw new InvalidOperationException($"[PlatformVisualData] 한 칸 시간(stepSeconds)은 0보다 커야 합니다. 값: {stepSeconds}");
            if (!float.IsFinite(turnaroundSeconds) || turnaroundSeconds < 0f)
                throw new InvalidOperationException($"[PlatformVisualData] 반전 멈춤(turnaroundSeconds)은 0 이상이어야 합니다. 값: {turnaroundSeconds}");
            if (!float.IsFinite(cellLocalOffset.sqrMagnitude))
                throw new InvalidOperationException("[PlatformVisualData] 칸 위치 보정(cellLocalOffset)이 올바르지 않습니다.");

            CellPrefab = cellPrefab;
            CellLocalOffset = cellLocalOffset;
            ArrowPrefab = arrowPrefab;
            ArrowDistance = arrowDistance;
            ArrowLift = arrowLift;
            StepSeconds = stepSeconds;
            TurnaroundSeconds = turnaroundSeconds;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
        }
    }

    [CreateAssetMenu(fileName = "NewPlatformVisualData", menuName = "ProjectL/Database/View/PlatformVisualData")]
    internal sealed class PlatformVisualDataSO : DatabaseItem
    {
        [Header("외형")]
        [Tooltip("플랫폼 한 칸의 외형입니다. 플랫폼 길이만큼 모양 축으로 늘어놓습니다. 피벗은 칸 가운데 바닥면이 맞습니다(밑의 낭떠러지·바닥이 보이도록 얇게). 필수입니다.")]
        [SerializeField] private GameObject cellPrefab;
        [Tooltip("칸 자리 기준 위치 보정입니다. x = 필드 오른쪽, y = 위, z = 필드 앞이고 월드 단위입니다.")]
        [SerializeField] private Vector3 cellLocalOffset;
        [Tooltip("진행 방향 화살표입니다. 프리팹의 +Z가 화살표 끝입니다. 평소에는 지금 진행 방향을, 끝점에서 반전하면 뒤집힌 방향을 가리킵니다. 필수입니다.")]
        [SerializeField] private GameObject arrowPrefab;
        [Tooltip("화살표를 플랫폼 앞 가장자리에서 진행 방향으로 더 내보낼 거리(칸 단위)입니다. 0이면 앞 가장자리에 붙습니다.")]
        [SerializeField, Min(0f)] private float arrowDistance = 0.35f;
        [Tooltip("화살표를 바닥면에서 올리는 높이(월드 단위)입니다.")]
        [SerializeField] private float arrowLift = 0.05f;

        [Header("재생")]
        [Tooltip("한 칸 이동의 연출 시간(초)입니다. 탑승자도 같은 시간·같은 곡선으로 함께 미끄러집니다. 0보다 커야 합니다.")]
        [SerializeField, Min(0.01f)] private float stepSeconds = 0.35f;
        [Tooltip("끝점 반전에서 화살표를 뒤집은 뒤 멈추는 시간(초)입니다. 0이면 바로 다음 칸으로 갑니다.")]
        [SerializeField, Min(0f)] private float turnaroundSeconds = 0.15f;

        [Header("호버 설명")]
        [SerializeField] private string displayName = "이동 플랫폼";
        [TextArea]
        [SerializeField] private string description = "매 턴 경계마다 길이만큼 움직입니다. 위에 선 유닛도 함께 옮겨집니다.";

        public override IData GetData() => new PlatformVisualData(cellPrefab, cellLocalOffset, arrowPrefab, arrowDistance,
            arrowLift, stepSeconds, turnaroundSeconds, displayName, description);
    }
}
