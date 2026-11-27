using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Lobby;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>
    /// BindScene에서 찾은 아티팩트 루트로 로비 팝업 항목을 만듭니다.
    /// </summary>
    internal sealed class LobbyArtifactPopupFactory : ILobbyPopupFactory
    {
        private readonly ArtifactPopupViewFactory _factory;
        private readonly IAudioSystemService _audio;
        private readonly ArtifactSceneRoot _root;
        private readonly LobbyCanvasView _canvas;

        internal LobbyArtifactPopupFactory(ArtifactSceneRoot root, ArtifactPopupViewFactory factory, IAudioSystemService audio,
            LobbyCanvasView canvas)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
            _canvas = canvas != null ? canvas : throw new ArgumentNullException(nameof(canvas));
        }

        public ILobbyPopup Create(IPopupViewHost host, PopupInputSession input, Camera output, Transform lobbyRoot)
        {
            if (lobbyRoot == null) throw new ArgumentNullException(nameof(lobbyRoot));
            var transition = new ArtifactPopupTransition(_canvas.transform);
            return new Popup(_factory.Create(_root, input, host, output, lobbyRoot.gameObject, transition), _audio);
        }

        private sealed class Popup : ILobbyPopup
        {
            private readonly ArtifactPopupController _controller;
            private readonly IAudioSystemService _audio;

            internal Popup(ArtifactPopupController controller, IAudioSystemService audio)
            {
                _controller = controller ?? throw new ArgumentNullException(nameof(controller));
                _audio = audio;
            }

            public LobbyFacilityKind Facility => LobbyFacilityKind.Artifact;
            public bool CanOpen => _controller.CanOpen;
            public void Open()
            {
                _controller.Open(() => _audio.Play(UiEvent.Enter));
            }
            public void Start() => _controller.Start();
            public void Tick() => _controller.Tick();
            public void RestoreOutput() => _controller.RestoreOutput();
            public void Dispose() => _controller.Dispose();
        }
    }
}
