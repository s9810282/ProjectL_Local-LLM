namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common
{
    /// <summary>부모 연결의 현재 여부와 모달 입력 차단을 제공합니다.</summary>
    /// <remarks>
    /// 정책: 교체된 연결(<see cref="IsCurrent"/>가 거짓)의 공유 장면(입력 Buffer·3D 보드·UI) 쓰기는 버립니다.
    /// 아티팩트 팝업은 감싸개(<c>ArtifactPopupHostGuards.cs</c>)로, 로비 덱 팝업은 코드 안 확인으로,
    /// 스테이지 맵 팝업은 수명 부품(<c>StagePopupViewLifetime</c>)의 연결 확인으로 이 정책을 지킵니다
    /// (로비 리팩토링 3차 설계 LR3-2).
    /// </remarks>
    internal interface IPopupViewHost
    {
        bool IsCurrent { get; }

        /// <summary>복귀 Layer를 확인한 뒤 호스트 입력 차단을 해제합니다.</summary>
        void SetPopupBlocked(bool blocked);
    }
}
