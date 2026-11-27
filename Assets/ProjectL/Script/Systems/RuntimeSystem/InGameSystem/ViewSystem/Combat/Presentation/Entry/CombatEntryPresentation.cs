using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Entry
{
    /// <summary>맵 진입 뒤 배치 안내·카드를 잇습니다. 전체 입력 대기는 두 표시의 실제 진행 상태에서 나옵니다.</summary>
    internal sealed class CombatEntryPresentation : ICombatEntryPresentation
    {
        private readonly CombatBoardEntryPresentation _board;
        private readonly CombatDeploymentPresentation _deployment;
        private readonly CombatEntryDeferredDisplay _deferredDisplay;
        private readonly CombatBossIntroPresentation _intro;
        private readonly Action _showHud;
        // 같은 씬에서 전투 표시를 다시 세울 때 참입니다. 보드 상승·배치 안내·카드 등장 없이 끝난 상태로 시작합니다.
        // 보드 진입은 준비하지 않으면 처음부터 끝난 단계이고 미룬 표시도 바로 보이므로, 보드 쪽은 부르지 않기만 합니다(계획 §7.1 T0.3).
        private bool _settled;

        internal CombatEntryPresentation(CombatBoardEntryPresentation board, CombatDeploymentPresentation deployment,
            CombatEntryDeferredDisplay deferredDisplay, CombatBossIntroPresentation intro, Action showHud)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _deployment = deployment ?? throw new ArgumentNullException(nameof(deployment));
            _deferredDisplay = deferredDisplay ?? throw new ArgumentNullException(nameof(deferredDisplay));
            _intro = intro ?? throw new ArgumentNullException(nameof(intro));
            _showHud = showHud ?? throw new ArgumentNullException(nameof(showHud));
        }

        public bool IsPending => _board.IsPending || _intro.IsPending || _deployment.IsPending;

        internal void PrepareHud(int stageKey, int chapterKey)
        {
            if (!_settled)
                _intro.Prepare(stageKey, chapterKey);
            if (!_intro.IsPending)
                _showHud();
        }

        internal void HideGameplayUI() => _intro.HideGameplayUI();

        /// <summary>
        /// 같은 씬에서 전투를 다시 연결할 때 첫 그리기(<see cref="PrepareDisplay"/>) 전 진입 연출을 끝난 상태로 둡니다.
        /// 표시 조립이 진입 연출을 만든 바로 뒤에 부릅니다(만드는 줄을 바꾸지 않으려고 생성 인자 대신 둠, 계획 §7.3).
        /// </summary>
        internal void StartSettled() => _settled = true;

        internal void PrepareDisplay()
        {
            if (_settled)
            {
                _deployment.PrepareSettled();
                return;
            }
            _deployment.Prepare();
            _board.PrepareDisplay();
            // 보스 등장 시네마틱이 있으면 1장 확성기는 보스가 시네마틱에서 나타난 뒤에 나옵니다(보스 예외 설계 BE3).
            // 시네마틱 키는 PrepareHud가 먼저 정합니다(표시 설치 순서).
            if (_intro.IsPending)
                _deferredDisplay.HoldSpeakersUntilIntro();
        }

        internal void Prepare(IReadOnlyList<CharacterData> characters, IReadOnlyList<StructureCombatFacts> structures)
        {
            if (_settled) return;
            _intro.HideUnitHealthLabels();
            // 시네마틱이 등장시킬 보스는 숨긴 채 맵 생성의 적 상승에서 뺍니다(보스 예외 설계 BE1). 시네마틱이 없으면 null입니다.
            _board.Prepare(characters, structures, _intro.PrepareBossEntrance());
        }

        internal void RenderDeployment(StagePhase stage, CombatFlowPhase flow) => _deployment.Render(stage, flow);

        public void Tick(float deltaTime, bool isLoading)
        {
            if (!IsPending || isLoading) return;
            if (_board.IsPending)
            {
                _board.Tick(deltaTime, false);
                // 맵이 끝난 프레임의 시간을 안내·카드에 다시 적용하지 않습니다.
                return;
            }
            if (_intro.IsPending)
            {
                if (_intro.Tick())
                {
                    _showHud();
                    _deferredDisplay.RevealSpeakersAfterIntro();
                }
                return;
            }
            _deferredDisplay.TickRevealed(deltaTime);
            _deployment.Tick(deltaTime);
        }

        public void Cancel()
        {
            List<Exception> errors = null;
            CleanupErrors.Try(_intro.Cancel, ref errors);
            CleanupErrors.Try(_deferredDisplay.DropSpeakersAfterIntro, ref errors);
            CleanupErrors.Try(_deployment.Cancel, ref errors);
            CleanupErrors.Try(_board.Cancel, ref errors);
            CleanupErrors.ThrowIfAny(errors, "[CombatEntryPresentation] 진입 연출 정리에 실패했습니다.");
        }
    }
}
