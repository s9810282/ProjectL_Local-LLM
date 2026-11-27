using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common.ScrollPanel
{
    /// <summary>
    /// 두루마리 팝업의 접기·펴기 버튼입니다. 등록된 팝업 화면 안의 세부 위젯이라 UIBase가 아닙니다.
    /// 버튼 누름을 수명 소유자(<see cref="IScrollPopupMinimizeReceiver"/>)에 전달하고, 소유자가 정한 접힘 상태를 표시만 합니다
    /// (펴기 버튼 보이기, 화면을 덮는 투명 그래픽의 Raycast 끄기). 접을 수 있는지·입력 Layer·두루마리 연출은 소유자가 정합니다.
    /// 상태가 바뀔 때만 쓰고 매 프레임 일하지 않습니다(비전투 팝업 접기 설계 MN4).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScrollPopupMinimizeControl : MonoBehaviour, IUIInputReceiver
    {
        private const int MinimizeSlot = 0;
        private const int RestoreSlot = 1;

        [Tooltip("종이 오른쪽 위의 접기 버튼입니다. 두루마리 ContentRoot 아래에 두어 종이와 함께 말리고, 다 펴졌을 때만 눌립니다.")]
        [SerializeField] private Button minimizeButton;
        [Tooltip("화면 아래 가운데의 펴기 버튼입니다. 화면 아래, 두루마리 밖에 두고 꺼 둔 채 저장합니다. 접힌 뒤 두루마리가 다 숨었을 때만 보입니다.")]
        [SerializeField] private Button restoreButton;
        [Tooltip("두루마리 밖에서 화면 전체를 덮는 투명 Raycast 그래픽입니다. 접힌 동안 맵 입력을 가리지 않게 Raycast만 끕니다. 없는 화면은 비웁니다.")]
        [SerializeField] private Graphic[] screenBlockers = Array.Empty<Graphic>();

        private IScrollPopupMinimizeReceiver _receiver;
        private bool[] _blockerRaycasts;
        private bool _prepared;
        private bool _minimized;

        /// <summary>접힘 표시 중입니다(펴기 버튼은 두루마리가 다 숨은 뒤 따로 켭니다).</summary>
        internal bool IsMinimized => _minimized;

        /// <summary>필수 참조와 배치를 검사합니다. 상태를 바꾸기 전에 소유 화면의 구성 검사가 부릅니다.</summary>
        internal void Validate(ScrollPanelPresentation scroll, Transform screenRoot)
        {
            if (scroll == null) throw new ArgumentNullException(nameof(scroll));
            if (screenRoot == null) throw new ArgumentNullException(nameof(screenRoot));
            if (minimizeButton == null) throw Error($"Inspector의 Minimize Button ({nameof(minimizeButton)})에 종이 오른쪽 위 접기 버튼을 연결하세요.");
            if (restoreButton == null) throw Error($"Inspector의 Restore Button ({nameof(restoreButton)})에 화면 아래 가운데 펴기 버튼을 연결하세요.");
            if (!transform.IsChildOf(screenRoot))
                throw Error($"위젯은 소유 화면 '{screenRoot.name}' 아래에 두어야 합니다.");
            RectTransform content = scroll.ContentRoot;
            if (content == null || !minimizeButton.transform.IsChildOf(content))
                throw Error($"{nameof(minimizeButton)}은 두루마리 '{scroll.name}'의 ContentRoot 아래에 두어야 합니다(종이와 함께 말리고 다 펴졌을 때만 눌림).");
            if (!restoreButton.transform.IsChildOf(screenRoot) || restoreButton.transform.IsChildOf(scroll.transform))
                throw Error($"{nameof(restoreButton)}은 화면 '{screenRoot.name}' 아래, 두루마리 '{scroll.name}' 밖에 두어야 합니다(두루마리가 숨으면 그 안의 입력이 꺼짐).");
            if (screenBlockers == null)
                throw Error($"{nameof(screenBlockers)} 목록이 없습니다. 화면을 덮는 그래픽이 없으면 빈 목록으로 두세요.");
            for (int i = 0; i < screenBlockers.Length; i++)
            {
                Graphic blocker = screenBlockers[i];
                if (blocker == null)
                    throw Error($"{nameof(screenBlockers)}[{i}]가 비었습니다. 빈 칸을 지우거나 화면을 덮는 그래픽을 연결하세요.");
                if (!blocker.transform.IsChildOf(screenRoot) || blocker.transform.IsChildOf(scroll.transform) ||
                    blocker.transform.IsChildOf(restoreButton.transform))
                    throw Error($"{nameof(screenBlockers)}[{i}] '{blocker.name}'은 화면 아래, 두루마리·펴기 버튼 밖의 그래픽이어야 합니다.");
            }
        }

        /// <summary>
        /// 구성을 검사한 뒤 버튼 입력을 한 번 연결하고 가림 그래픽의 원래 Raycast를 기억합니다. 소유 화면을 열 때 부르며 두 번째부터는 아무것도 하지 않습니다.
        /// </summary>
        internal void Prepare(ScrollPanelPresentation scroll, Transform screenRoot)
        {
            if (_prepared) return;
            Validate(scroll, screenRoot);
            _blockerRaycasts = new bool[screenBlockers.Length];
            for (int i = 0; i < screenBlockers.Length; i++) _blockerRaycasts[i] = screenBlockers[i].raycastTarget;
            UIInputBinding.Attach(minimizeButton, this, MinimizeSlot);
            UIInputBinding.Attach(restoreButton, this, RestoreSlot);
            _prepared = true;
            _minimized = false;
            Apply(false);
        }

        /// <summary>누름을 받을 수명 소유자를 연결합니다. 공유 화면이라 연결마다 다시 겁니다.</summary>
        internal void Bind(IScrollPopupMinimizeReceiver receiver)
        {
            _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        }

        /// <summary>자기 연결일 때만 끊습니다. 다음 연결이 이미 건 수신자는 남깁니다.</summary>
        internal void Unbind(IScrollPopupMinimizeReceiver receiver)
        {
            if (ReferenceEquals(_receiver, receiver)) _receiver = null;
        }

        /// <summary>접힘 표시를 켜고 끕니다. 펴기 버튼은 늘 숨기고, 접힌 동안 가림 그래픽의 Raycast를 끕니다.</summary>
        internal void SetMinimized(bool minimized)
        {
            if (!_prepared)
                throw new InvalidOperationException($"[ScrollPopupMinimizeControl] '{name}': 소유 화면을 연 뒤 접기 상태를 바꿔야 합니다.");
            _minimized = minimized;
            Apply(false);
        }

        /// <summary>두루마리가 다 숨은 뒤 펴기 버튼을 보입니다. 접힘 상태가 아니면 아무것도 하지 않습니다.</summary>
        internal void ShowRestore()
        {
            if (_prepared && _minimized) Apply(true);
        }

        /// <summary>화면이 숨거나 수명이 끝날 때 처음 상태(접힘 없음, 펴기 버튼 숨김, 가림 그래픽 원래대로)로 되돌립니다.</summary>
        internal void ResetState()
        {
            _minimized = false;
            // 준비 전에는 바꾼 상태가 없습니다(펴기 버튼은 꺼 둔 채 저장됨).
            if (_prepared) Apply(false);
        }

        private void Apply(bool showRestore)
        {
            for (int i = 0; i < screenBlockers.Length; i++)
            {
                // 씬 정리 중 화면이 숨으며 불리면 자식이 먼저 파괴됐을 수 있습니다.
                Graphic blocker = screenBlockers[i];
                if (blocker != null) blocker.raycastTarget = !_minimized && _blockerRaycasts[i];
            }
            if (restoreButton == null) return;
            GameObject restore = restoreButton.gameObject;
            if (restore.activeSelf != showRestore) restore.SetActive(showRestore);
        }

        void IUIInputReceiver.Click(int slot)
        {
            IScrollPopupMinimizeReceiver receiver = _receiver;
            if (receiver == null || !isActiveAndEnabled) return;
            if (slot == MinimizeSlot)
            {
                if (!_minimized) receiver.MinimizeRequested();
            }
            else if (slot == RestoreSlot)
            {
                if (_minimized) receiver.RestoreRequested();
            }
        }

        void IUIInputReceiver.HoverEnter(int slot) { }
        void IUIInputReceiver.HoverExit(int slot) { }

        private InvalidOperationException Error(string message) =>
            new InvalidOperationException($"[ScrollPopupMinimizeControl] '{name}': {message}");
    }
}
