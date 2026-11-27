using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// BindScene에서 확보한 씬 참조와 서비스로 로비 Scope와 팝업을 조립합니다.
    /// </summary>
    internal interface ILobbySceneFactory
    {
        /// <summary>
        /// 연결한 씬 팝업 참조를 사용해 팝업 부품을 만듭니다.
        /// </summary>
        /// <param name="selection">이 연결의 다음 Run 메인 선택입니다. System이 이전 연결을 떼기 전에 만들어 넘깁니다.</param>
        LobbyViewPopups CreatePopups(LobbySceneRoot root, ArtifactSceneRoot artifact, LobbyViewServices services,
            LobbyMainSelection selection, RuntimeFaultBoundary faults);

        /// <param name="output">화면을 그리는 출력 카메라입니다(Boot의 Main Camera).</param>
        /// <param name="selection"><see cref="CreatePopups"/>에 넘긴 것과 같은 선택입니다. Scope가 출발 흐름에 연결합니다.</param>
        LobbyViewScope Create(LobbySceneRoot root, Camera output, LobbyVisualSet visuals, LobbyViewServices services,
            LobbyViewPopups popups, LobbyMainSelection selection, RuntimeFaultBoundary faults);
    }
}
