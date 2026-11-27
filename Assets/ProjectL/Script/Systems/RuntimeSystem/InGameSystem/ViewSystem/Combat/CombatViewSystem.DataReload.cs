#if UNITY_EDITOR
using System;
using ProjectL.Systems.DataBaseSystem;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Editor;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat
{
    /// <summary>
    /// 전투 View 조정자의 에디터 전용 부분입니다. 재생 중 DB SO 수정을 같은 전투 화면에 반영합니다(DB SO 실시간 반영 설계 §10.3, 계획 LR-b). 빌드에는 없습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 반응은 둘입니다(계획 TP-1 B). ① 가벼운 다시 적용: View 입력 SO가 바뀐 프레임(<see cref="DataBaseLiveReload.ViewEditRevision"/>)마다 필드 색과
    /// 카메라 조작 설정만 바로 다시 넣습니다(끄는 동안·적 턴에도). 옛 SO 쪽 신호(필드 색 <c>EditorChanged</c>·카메라 <c>EditorRevision</c>)를 대신합니다(Q-LR7 B, 계획 Tc.1·Tc.2).
    /// 이 길은 이 두 자리로만 제한하고, 다른 값은 아래 다시 세우기에 맡깁니다.
    /// </para>
    /// <para>
    /// ② 다시 세우기: View 표를 바꿔 끼우면(<see cref="DataBaseLiveReload.ViewRevision"/>이 오름) 표 묶음을 새로 만들고, 입력이 쉬는 동안 같은 전투 위에서 표시를 내려놓고
    /// 새 표로 다시 세웁니다(<see cref="Detach"/> → <see cref="AttachCore"/>, 같은 Tick 안). 진입 연출·로딩 준비·배경(씬 수명)은 다시 하지 않고,
    /// 카메라 시점과 고른 유닛은 이어 받습니다(계획 TP-8·TP-9). 공격 모드·호버·HUD 애니메이션은 쉴 때만 세우므로 남아 있지 않거나 버려집니다.
    /// </para>
    /// <para>
    /// 불변식: 연결이 있는 동안 표 묶음(<c>_displayTables</c>)은 그 연결이 쓴 묶음입니다. 묶음은 연결을 만들기 직전(씬 로드·연결·다시 세우기)에만 바꿉니다.
    /// 그래서 "묶음이 지금 판보다 낡았음"이 곧 "연결이 낡은 표로 세워졌음"이고, 연결이 따로 묶음을 기억하지 않습니다(계획 TP-11과 다른 점, §7.3).
    /// </para>
    /// </remarks>
    internal sealed partial class CombatViewSystem
    {
        private const string DataReloadLog = "[CombatViewSystem] DB 실시간 반영:";

        private IViewQuery _viewQuery;
        // 새 묶음을 쓰지 않기로 한 View 판 번호입니다(묶음 만들기 실패, 또는 새 묶음으로 다시 세우기 실패). 같은 판에서는 다시 시도하지 않습니다.
        private int _skippedTablesRevision = -1;
        // 카메라 설정 미리 검사 실패를 알린 View 판 번호입니다. 같은 판에서는 경고를 다시 내지 않습니다.
        private int _cameraWarnedRevision = -1;
        // 미리 검사에 실패한 카메라 설정 SO와 그때의 Unity 바뀜 횟수입니다. 그 SO가 다시 바뀔 때까지 검사를 되풀이하지 않습니다(묶음 끝 검토 L10).
        private CombatCameraSettingsSO _cameraFailedSettings;
        private int _cameraFailedDirtyCount;
        // 가벼운 다시 적용을 마지막으로 한 View 입력 판 번호입니다.
        private int _appliedEditRevision;

        partial void KeepViewQueryForDataReload(IHasViewQuery data)
        {
            _viewQuery = data.ViewQuery;
            _skippedTablesRevision = -1;
            _cameraWarnedRevision = -1;
            _cameraFailedSettings = null;
            _appliedEditRevision = DataBaseLiveReload.ViewEditRevision;
        }

        partial void TickDataReload()
        {
            ApplyEditedSettingsForDataReload();
            RebuildForDataReload();
        }

        /// <summary>
        /// ① 가벼운 다시 적용입니다(계획 TP-1 B). View 입력 SO가 바뀐 프레임에 필드 색(지금 필드 설정 표가 든 설정)과 카메라 조작 설정만 바로 맞춥니다.
        /// 연결이 없거나 첫 그리기 전이면 판 번호만 받아 둡니다. 다음 연결이 지금 값으로 세우기 때문입니다.
        /// </summary>
        private void ApplyEditedSettingsForDataReload()
        {
            int revision = DataBaseLiveReload.ViewEditRevision;
            if (revision == _appliedEditRevision)
                return;
            _appliedEditRevision = revision;
            if (_viewQuery == null || _faults.IsFaulted || _connection == null || !_connection.Shown)
                return;
            _connection.Display.ApplyEditedSettings(_viewQuery.StageFieldViewTableQuery.Config);
        }

        partial void SyncDisplayTablesWithDataReload()
        {
            if (_viewQuery == null || _displayTables == null || !IsDisplayTablesStale())
                return;

            try
            {
                _displayTables = CombatDisplayTables.From(_viewQuery);
                // 입력 생성 재료가 옛 묶음을 들고 있으므로 다음 입력 생성 때 다시 묶는다(InitData와 같은 규칙).
                _inputSources = null;
            }
            catch (Exception error)
            {
                _skippedTablesRevision = DataBaseLiveReload.ViewRevision;
                Debug.LogWarning($"{DataReloadLog} 새 View 표로 전투 표 묶음을 만들지 못해 옛 값을 씁니다. 값을 고치면 다시 시도합니다.\n원인: {error.Message}");
            }
        }

        /// <summary>② 다시 세우기입니다(계획 TP-8). View 표가 바뀌었고 입력이 쉴 때만 합니다.</summary>
        private void RebuildForDataReload()
        {
            // 판 번호 비교가 먼저라 표가 바뀌지 않은 프레임에는 사실을 읽지 않는다.
            if (_displayTables == null || !IsDisplayTablesStale() || !IsIdleForDataReload())
                return;

            CombatSceneRoot root = _scene.Root;
            int revision = DataBaseLiveReload.ViewRevision;
            // 데이터 미리 검사(계획 TP-7): 카메라 설정 값 → 새 표 묶음. 둘 다 연결을 놓기 전에 본다. 실패하면 지금 화면을 그대로 둔다.
            if (!CanUseCameraSettings(root, revision))
                return;
            CombatDisplayTables previous = _displayTables;
            SyncDisplayTablesWithDataReload();
            if (ReferenceEquals(_displayTables, previous))
                return;

            // 해제가 시점을 처음으로 되돌리고 선택을 비우므로 그 전에 읽는다(계획 TP-9).
            CombatViewConnection connection = _connection;
            var rebuild = new CombatDisplayRebuildSeed(
                connection.Display.TryReadCameraView(out CombatCameraViewState view) ? view : (CombatCameraViewState?)null);
            EntityId selected = connection.Selection?.SelectedEntityId ?? EntityId.Empty;

            // 내려놓기 실패는 씬 이탈의 해제 실패와 같이 Tick 밖으로 던져 오류 정지가 된다(계획 TP-16).
            Detach();
            Exception failure = TryAttachForRebuild(root, rebuild);
            if (failure == null)
            {
                ReselectAfterRebuild(selected);
                Debug.Log($"{DataReloadLog} 전투 표시를 새 값으로 다시 세웠습니다.");
                return;
            }
            if (_faults.IsFaulted)
                return;

            // 조립·첫 그리기 때만 걸리는 값(프리팹 부품·셰이더 속성 등)이면 새 표로는 세우지 못한다(계획 TP-16).
            // 표 묶음은 외형 표를 산 표 참조로 들므로, 옛 묶음만으로는 그 값이 돌아오지 않는다. 먼저 View 표를 바꾸기 전 값으로 되돌리고
            // 옛 묶음으로 한 번 더 세운다(묶음 끝 검토 M1). 꼴 B 표(SO가 든 객체를 그대로 내는 표)는 되돌려도 같은 객체라 옛 값이 아니다(계획 TP-19).
            bool reverted = DataBaseLiveReload.TryRevertLastViewSwap();
            Debug.LogWarning($"{DataReloadLog} 새 값으로 전투 표시를 다시 세우지 못해 " +
                             (reverted ? "View 표를 고치기 전 값으로 되돌리고 " : "") +
                             $"옛 값으로 다시 세웁니다. 값을 고치면 다시 시도합니다.\n원인: {failure.Message}");
            _skippedTablesRevision = revision;
            _displayTables = previous;
            _inputSources = null;
            Exception again = TryAttachForRebuild(root, rebuild);
            if (again == null)
            {
                ReselectAfterRebuild(selected);
                return;
            }
            if (!_faults.IsFaulted)
                _faults.Report(new InvalidOperationException($"{DataReloadLog} 옛 값으로도 전투 표시를 다시 세우지 못했습니다.", again));
        }

        private bool IsDisplayTablesStale()
        {
            int revision = DataBaseLiveReload.ViewRevision;
            return _displayTables.BuiltViewRevision != revision && _skippedTablesRevision != revision;
        }

        /// <summary>
        /// 쉴 때 = 안정된 입력 구간 ∧ 전경 입력(입력 소유자·경로 클릭 후보) 없음입니다(계획 TP-10).
        /// 안정 구간 식의 원본은 <see cref="CombatInputPolicy.CanShowGuidance"/>입니다(조작 안내용 이름이지만 그대로 부름, 결정 Q-L0-1 A).
        /// 입력 가능·막힘 없음·재생 없음·처리 안 된 명령 없음·플레이어 입력 국면·배치/전투·지금 Layer·미표시 결과 없음을 보므로,
        /// 첫 그리기 전·진입 연출 중·확인창·적 턴·결과 후처리 중에는 거짓입니다.
        /// </summary>
        private bool IsIdleForDataReload()
        {
            if (!CanContinue() || !_connection.Shown || _connection.Input == null || _scene.Root == null)
                return false;
            return CombatInputPolicy.CanShowGuidance(ReadFacts(includeUnhandledCommand: true)) && !_connection.Input.HasForegroundPreview;
        }

        /// <summary>
        /// 다시 세우기 전 카메라 설정 값 검사입니다(계획 TP-7). 참조 검사(<c>ReadSettings</c>)는 자세 연결이 묶여 있는 동안 늘 실패하므로 값 만들기만 봅니다.
        /// 실패하면 이 판에서는 세우지 않고 경고는 한 번만 냅니다. 실패한 뒤에는 그 SO의 Unity 바뀜 횟수가 바뀔 때만 다시 검사합니다(묶음 끝 검토 L10).
        /// </summary>
        private bool CanUseCameraSettings(CombatSceneRoot root, int revision)
        {
            CombatCameraSettingsSO settings = root.SceneCamera != null ? root.SceneCamera.EditorSettings : null;
            // 참조가 비면 연결 안의 지금 검사 자리(ReadSettings)가 원인 문구로 멈춘다. 첫 연결이 통과했으므로 재생 중 참조를 비운 경우뿐이다.
            if (settings == null)
                return true;
            int dirtyCount = EditorUtility.GetDirtyCount(settings);
            if (ReferenceEquals(settings, _cameraFailedSettings) && dirtyCount == _cameraFailedDirtyCount)
                return false;
            try
            {
                settings.CreateData();
                _cameraFailedSettings = null;
                return true;
            }
            catch (Exception error)
            {
                _cameraFailedSettings = settings;
                _cameraFailedDirtyCount = dirtyCount;
                if (_cameraWarnedRevision != revision)
                {
                    _cameraWarnedRevision = revision;
                    Debug.LogWarning($"{DataReloadLog} 카메라 조작 설정 값이 잘못돼 전투 표시를 다시 세우지 않습니다. 고치면 다시 세웁니다.\n원인: {error.Message}", settings);
                }
                return false;
            }
        }

        /// <summary>
        /// 다시 세우기 연결 한 번입니다. 성공(첫 그리기까지)이면 null, 실패면 반쯤 세운 연결을 내려놓고 원인을 돌려줍니다.
        /// 조립 안에서 오류 정지가 났으면 연결을 그대로 둡니다(오류 정지 규칙).
        /// </summary>
        private Exception TryAttachForRebuild(CombatSceneRoot root, CombatDisplayRebuildSeed rebuild)
        {
            try
            {
                AttachCore(root, rebuild);
            }
            catch (Exception error)
            {
                // 인수 전 실패는 연결이 없어 아무것도 하지 않는다. 인수 뒤 실패(첫 그리기 등)는 여기서 표시를 반환한다.
                try
                {
                    Detach();
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException(error, cleanup);
                }
                return error;
            }

            if (_connection != null && _connection.Shown)
                return null;
            if (!_faults.IsFaulted)
                Detach();
            return new InvalidOperationException("다시 세운 표시가 첫 그리기를 마치지 못했습니다.");
        }

        // 고른 유닛을 다시 고릅니다. 그 유닛이 표시 사실에 없으면 선택이 스스로 비워집니다(선택 검사).
        private void ReselectAfterRebuild(EntityId selected)
        {
            if (!selected.IsEmpty && _connection?.Inspection != null)
                _connection.Inspection.InspectUnit(selected, fromInput: false);
        }
    }
}
#endif
