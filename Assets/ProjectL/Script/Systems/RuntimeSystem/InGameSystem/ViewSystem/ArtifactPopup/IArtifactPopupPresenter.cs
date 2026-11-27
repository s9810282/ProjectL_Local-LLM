using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 아티팩트 팝업의 3D 보드를 그리는 쪽의 좁은 계약입니다. 받은 값으로 그리기만 하고 DB·Buffer·Core를 읽지 않습니다.
    /// </summary>
    /// <remarks>구현: <see cref="ArtifactPopupView"/>(씬), 현재 호스트만 감싸는 <see cref="OwnedArtifactPresenter"/>(ArtifactPopupHostGuards.cs). UI 목록·문구는 <see cref="IArtifactPopupDisplay"/>이 맡습니다.</remarks>
    internal interface IArtifactPopupPresenter
    {
        /// <summary>3D 보드와 배경을 켭니다. SceneRoot는 항상 켜져 있습니다(D13).</summary>
        void Show();

        /// <summary>그린 것을 모두 풀에 돌려주고 3D 보드와 배경을 끕니다. 여러 번 불러도 안전합니다.</summary>
        void Hide();

        /// <summary>
        /// 보드·배치 모델을 그립니다. 같은 InstanceId·같은 프리팹 모델은 다시 빌리지 않고 자세만 고치며, 새 것만 빌리고 사라진 것만 돌려줍니다(아티팩트 Drop·Idle 계획 b.4).
        /// 도중 실패하면 빌린 것을 모두 돌려주고 예외를 전파합니다.
        /// </summary>
        void Render(ArtifactPopupBoard board);

        /// <summary>그린 보드·모델을 모두 돌려줍니다(초기화 전 표시 등).</summary>
        void ClearBoard();

        /// <summary>
        /// 판·드래그 모델의 재생(Idle 반복·Drop 끝 섞기)을 진행합니다. 표시 중일 때 팝업 Tick이 매 프레임 부르며, 할당하지 않습니다(아티팩트 Drop·Idle 계획 b.4).
        /// 시간은 모델 그래프의 게임 시간을 읽으므로 deltaTime을 받지 않습니다(설계 §6).
        /// </summary>
        void Tick();
    }
}
