namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 배치에 성공한 아티팩트의 드롭 연출을 시작하는 좁은 계약입니다(아티팩트 Drop·Idle 설계 §5, 계획 c.3). 결과 소비(<see cref="ArtifactDragController"/>)가 부릅니다.
    /// 부르는 쪽은 Buffer·Core를 알고, 받는 쪽은 대상과 연출 설정만 압니다. 진행은 뷰의 <see cref="IArtifactPopupPresenter.Tick"/>이 맡습니다.
    /// </summary>
    /// <remarks>구현: <see cref="ArtifactPopupView"/>(씬), 현재 호스트만 감싸는 <see cref="OwnedArtifactPresenter"/>(ArtifactPopupHostGuards.cs).</remarks>
    internal interface IArtifactDropPresentation
    {
        /// <summary>
        /// 결과가 가리킨 인스턴스의 Drop 애니메이션 1회와 드롭 이펙트를 시작합니다. 연출이 없으면 아무것도 하지 않습니다(정상 무연출).
        /// 같은 인스턴스가 진행 중이면 처음부터 다시 시작합니다.
        /// </summary>
        /// <exception cref="System.InvalidOperationException">그 인스턴스가 지금 보드 표시에 없을 때입니다(Core 결과와 보드가 어긋난 계약 오류).</exception>
        void PlayDrop(int instanceId);
    }
}
