using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.LobbyView;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby.Deck;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// 로비 씬 연결이 쓰는 쓰는 쪽별 묶음(씬 표시·입력·덱 팝업·아티팩트 팝업)과 공용 값을 모읍니다(로비 리팩토링 2차 설계 N-01).
    /// 하위 묶음은 System이 받은 서비스로 직접 만들어 넘기고, 이 묶음은 모으기만 합니다(로비 리팩토링 3차 설계 LR3-1).
    /// System이 초기화 때 한 번 만들고, 연결마다 그대로 넘깁니다. 부품은 자기 묶음만 받습니다.
    /// 모든 칸이 운영에 필요하므로 만들 때 null만 한 번 검사하고, 쓰는 곳은 다시 검사하지 않습니다(검사 후속 정리 설계 §12.2 B1·B2).
    /// 배경음 서비스(<see cref="Audio"/>)도 이 묶음이 원본이며, 배경음을 트는 시점은 System이 정합니다. 씬 노드 등록은 넣지 않습니다.
    /// 다음 Run 메인 후보 조회(<see cref="ReadMainOptions"/>)와 덱 팝업 묶음(<see cref="Deck"/>)도 여기서 넘깁니다(로비 메인 선택 설계 LM2).
    /// </summary>
    internal sealed class LobbyViewServices
    {
        internal LobbyViewServices(
            LobbySceneServices scene, LobbyInputServices input, LobbyDeckServices deck, ArtifactPopupServices artifact,
            ILobbyViewBufferWriteSink departure, IUITextPresentation text, IInputLayerService layers, IAudioSystemService audio,
            Func<RunStartMainOptions> readMainOptions, Func<Func<EntityKey>, IDisposable> bindMainPortrait)
        {
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            Input = input ?? throw new ArgumentNullException(nameof(input));
            Deck = deck ?? throw new ArgumentNullException(nameof(deck));
            Artifact = artifact ?? throw new ArgumentNullException(nameof(artifact));
            ReadMainOptions = readMainOptions ?? throw new ArgumentNullException(nameof(readMainOptions));
            BindMainPortrait = bindMainPortrait ?? throw new ArgumentNullException(nameof(bindMainPortrait));
            Layers = layers ?? throw new ArgumentNullException(nameof(layers));
            Audio = audio ?? throw new ArgumentNullException(nameof(audio));
            Departure = departure ?? throw new ArgumentNullException(nameof(departure));
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <summary>씬 표시(방·판·캐릭터)의 묶음입니다.</summary>
        internal LobbySceneServices Scene { get; }
        /// <summary>로비 입력의 묶음입니다.</summary>
        internal LobbyInputServices Input { get; }
        /// <summary>아티팩트 팝업의 묶음입니다. 아티팩트 팝업 Factory가 직접 받습니다.</summary>
        internal ArtifactPopupServices Artifact { get; }
        /// <summary>덱 팝업의 묶음입니다. 덱 팝업 Factory가 직접 받습니다.</summary>
        internal LobbyDeckServices Deck { get; }
        /// <summary>
        /// 출발 로드아웃의 메인 후보·기본 메인을 Core에 묻습니다. 시작 명령은 넘기지 않습니다.
        /// System이 씬 연결마다(이전 연결을 떼기 전에) 한 번 부릅니다.
        /// </summary>
        internal Func<RunStartMainOptions> ReadMainOptions { get; }
        /// <summary>로비 선택의 초상화 읽기 연결입니다. Scope가 반환값의 수명을 소유합니다.</summary>
        internal Func<Func<EntityKey>, IDisposable> BindMainPortrait { get; }
        /// <summary>출발 창구입니다. 읽기 계약만 주고받습니다(로비 리팩토링 2차 설계 N-75).</summary>
        internal ILobbyViewBufferWriteSink Departure { get; }
        internal IUITextPresentation Text { get; }
        internal IInputLayerService Layers { get; }
        internal IAudioSystemService Audio { get; }
    }
}
