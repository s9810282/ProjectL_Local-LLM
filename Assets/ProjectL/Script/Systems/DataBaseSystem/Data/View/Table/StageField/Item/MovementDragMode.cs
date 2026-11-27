namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item
{
    /// <summary>전투 중 이동 드래그(경로 고르기) 동안 원본 유닛과 커서 자리를 어떻게 보이나입니다(이동 고스트 설계 D6·D7).</summary>
    /// <remarks>배치 드래그(손패 → 필드)는 이 값과 상관없이 늘 고스트입니다(2026-11-23 사용자 결정).</remarks>
    internal enum MovementDragMode
    {
        /// <summary>원본 모델을 숨기고 커서 자리에 고스트(고스트 재질의 유닛 모델)를 띄웁니다.</summary>
        Default = 0,

        /// <summary>원본은 그 자리에 그대로 두고, 커서가 가리키는 칸에 선택 화살표 이펙트를 띄웁니다. 칸이 바뀔 때마다 다시 냅니다.</summary>
        SelectArrow = 1
    }
}
