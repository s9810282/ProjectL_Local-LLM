using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEditor;
#endif
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras
{
    /// <summary>Factory가 조립한 카메라 협력 객체의 표시 연결 수명입니다. 입력·효과 알고리즘과 객체 생성은 기존 담당자에게 맡깁니다.</summary>
    internal sealed class CombatCameraSession : ICombatCameraControl
    {
        private CombatCameraView _view;
        private CombatCameraSelection _selection;
        private bool _begun;
        private bool _released;

        internal CombatCameraSession(CombatCameraWindow window, CombatCameraView view, CombatCameraSelection selection)
        {
            Window = window ?? throw new ArgumentNullException(nameof(window));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        }

#if UNITY_EDITOR
        private CombatCameraSettingsSO _editorSettings;
        // 마지막으로 적용한 설정 SO의 바뀜 횟수(Unity 직렬화 속성 변경 수)입니다. 다른 View 입력만 바뀐 프레임에는 다시 적용하지 않게 봅니다.
        private int _editorDirtyCount;

        /// <summary>
        /// 실시간 반영할 카메라 조작 설정 SO를 기억합니다(에디터 전용). 다시 적용은 조정자가 View 입력이 바뀐 프레임에
        /// <see cref="ApplyEditedSettings"/>로 부릅니다(DB SO 실시간 반영 계획 Tc.2, 공통 판 번호 <c>ViewEditRevision</c>).
        /// </summary>
        internal void BindEditorSettings(CombatCameraSettingsSO settings)
        {
            _editorSettings = settings;
            _editorDirtyCount = settings != null ? EditorUtility.GetDirtyCount(settings) : 0;
        }

        /// <summary>
        /// 설정 SO가 지난 적용 뒤 바뀌었으면 새 값을 시점에 바로 적용합니다(지금 시점을 새 범위로 맞춤). 연결 전·해제 뒤·효과 서비스가 없으면 하지 않습니다.
        /// 값이 잘못되면 지금 값을 두고 경고합니다.
        /// </summary>
        internal void ApplyEditedSettings()
        {
            if (!_begun || _editorSettings == null || !Window.CanZoom)
                return;
            int dirtyCount = EditorUtility.GetDirtyCount(_editorSettings);
            if (dirtyCount == _editorDirtyCount)
                return;
            _editorDirtyCount = dirtyCount;
            try
            {
                _view.ApplyEditorSettings(_editorSettings.CreateData());
            }
            catch (Exception error)
            {
                Debug.LogWarning($"카메라 설정 갱신 실패: {error.Message}", _editorSettings);
            }
        }
#endif

        internal CombatCameraWindow Window { get; }
        internal ICombatCameraControl Control => this;

        public float EdgeThickness => _begun ? _view.EdgeThickness : 0f;
        public float ZoomSeconds => _begun ? _view.ZoomSeconds : 0f;

        /// <summary>
        /// 다시 세우기가 이어 받을 시점을 읽습니다(DB SO 실시간 반영 계획 TP-9). 연결 전·해제 뒤나 카메라가 없으면 거짓입니다.
        /// </summary>
        internal bool TryReadView(out CombatCameraViewState view)
        {
            view = default;
            return _begun && _view.TryReadState(out view);
        }

        /// <summary>
        /// 카탈로그 수집 뒤 선택·자세 연결을 시작하고, 실패하면 소유 자원을 끝까지 정리합니다.
        /// <paramref name="restore"/>가 있으면(같은 전투 위의 다시 세우기) 처음 시점 대신 그 시점으로 맞춥니다.
        /// </summary>
        internal void Begin(CombatCameraViewState? restore = null)
        {
            if (_released)
                throw new ObjectDisposedException(nameof(CombatCameraSession));
            if (_begun)
                throw new InvalidOperationException("[CombatCameraSession] 카메라가 이미 연결됐습니다.");
            try
            {
                _selection.Begin();
                _view.Begin();
                if (restore.HasValue)
                    _view.RestoreState(restore.Value);
                _begun = true;
            }
            catch (Exception error)
            {
                var errors = new List<Exception> { error };
                CleanupErrors.Try(Release, ref errors);
                CleanupErrors.ThrowIfAny(errors, "[CombatCameraSession] 카메라 연결과 복구에 실패했습니다.");
                throw;
            }
        }

        public bool Pan(Vector2 keyDirection, Vector2 edgeDirection, float deltaTime) =>
            _begun && _view.Pan(keyDirection, edgeDirection, deltaTime);

        public bool Zoom(int steps) => _begun && _view.Zoom(steps);

        public bool Rotate(int steps, float deltaTime) => _begun && _view.Rotate(steps, deltaTime);

        public bool RotateDrag(float screenWidths) => _begun && _view.RotateDrag(screenWidths);

        /// <summary>늦은 입력을 먼저 막고 자세·렌즈·대여·Priority를 복원합니다. 반복 호출은 아무 일도 하지 않습니다.</summary>
        internal void Release()
        {
            if (_released)
                return;
            _released = true;
            _begun = false;
            CombatCameraView view = _view;
            CombatCameraSelection selection = _selection;
            _view = null;
            _selection = null;

            List<Exception> errors = null;
            // 이미 씬과 함께 파괴됐다면 Transform·효과 카탈로그를 통해 복구하려 하지 않습니다.
            if (selection.HasCamera)
                CleanupErrors.Try(view.Restore, ref errors);
            CleanupErrors.Try(Window.DetachCameras, ref errors);
            CleanupErrors.Try(selection.Release, ref errors);
            CleanupErrors.ThrowIfAny(errors, "[CombatCameraSession] 카메라 해제에 실패했습니다.");
        }
    }
}
