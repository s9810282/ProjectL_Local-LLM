using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 포효 사건의 표시입니다(Presenter 분리 설계 S3, 포효 설계 RA1). 포효는 보스의 공격입니다: 보스 외형의 공격 표시와 클립 묶음 공격 칸으로,
    /// 스킬 범위 폭발과 같은 범위 공격 조립(<see cref="CombatAttackStart.TryComposeArea"/>)을 씁니다. 이 처리기는 그 조립에 포효만의 항목 —
    /// 카메라 줌·흔들림과 재생 강조 끄기 — 를 덧붙입니다(<see cref="AddRoarPieces"/>). 몸 동작·이펙트·소리는 보스 공격 표시와 소리 줄이 정합니다.
    /// 맞는 순간(범위 조립의 해제)이 히트이고, 그때 포효 사건 완료를 알려 피해 반응·넉백이 이어집니다.
    /// 보스 표시·클립이 없거나 조립을 시작하지 못하면 false라 틀이 강조를 보인 채 행동 간격만큼 머문 뒤 완료합니다(설계 P6, 계획 TP-7).
    /// </summary>
    internal sealed class CombatRoarEventHandler : CombatEventHandler
    {
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatAttackStart _attacks;
        private readonly CombatShownFacts _facts;
        private readonly CombatPlaybackHighlight _highlight;
        private readonly CombatCameraWindow _camera;
        private readonly CombatCameraMotionSettings _cameraMotion;
        // 포효 결과의 가로채기를 경고했는지입니다. 연결 동안 한 번만 남깁니다.
        private bool _interceptionWarned;

        /// <param name="attacks">공격 시작입니다. 범위 공격 조립을 만듭니다.</param>
        /// <param name="camera">맵 카메라 창구입니다(필수). 줌·흔들림을 낼 수 없으면(맵 카메라·수신기 없음) 포효에 넣지 않습니다.</param>
        /// <param name="cameraMotion">카메라 연출 값입니다(필수). "연출 없음"은 <see cref="CombatCameraMotionSettings.None"/>입니다.</param>
        internal CombatRoarEventHandler(CombatPieceRunPlayer pieces, CombatAttackStart attacks, CombatShownFacts facts,
            CombatPlaybackHighlight highlight, CombatCameraWindow camera, CombatCameraMotionSettings cameraMotion)
        {
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _attacks = attacks ?? throw new ArgumentNullException(nameof(attacks));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _highlight = highlight ?? throw new ArgumentNullException(nameof(highlight));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _cameraMotion = cameraMotion ?? throw new ArgumentNullException(nameof(cameraMotion));
        }

        /// <summary>
        /// 포효 모양의 영향 칸(<see cref="CombatAttackShape.RoarCellsOf"/>, 규칙 원본 한 곳 — 검토 L1), 그것도 없으면 보스 칸입니다.
        /// 재생 강조는 포효 시작부터 공격 클립 끝까지 보입니다(설계 RA3, 결정 Q-C A).
        /// </summary>
        internal override void CollectHighlight(CombatEvent e, List<CellCoord> cells)
        {
            var roar = (CombatRoarEvent)e;
            foreach (CellCoord cell in CombatAttackShape.RoarCellsOf(roar).Span)
                cells.Add(cell);
            if (cells.Count == 0)
                CombatPlaybackHighlight.AddOccupiedCells(cells, _facts.FindCharacter(roar.BossId));
        }

        /// <summary>
        /// 포효를 보스 공격으로 시작합니다. 공격 모양은 보스가 지금 보는 방향이고 그 방향을 그대로 봅니다(전체 지정은 결과 방향이 없음, <see cref="CombatAttackShape.ForRoar"/>).
        /// 대상 없는 포효도 공격 클립을 재생합니다(설계 RA1). 시작하지 못하면 false입니다. 시작 실패 정리(출처 비우기·대여 되돌림)는 실행이 맡습니다.
        /// 포효 결과에 가로채기(대신 맞기)가 있으면 경고를 한 번 남기고 수호자 행동은 넣지 않습니다(유닛 행동 설계 P9 — 지금 Core는 포효에서 희생을 부르지 않음).
        /// </summary>
        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            var roar = (CombatRoarEvent)e;
            if (!_interceptionWarned && roar.Attack.HasValue && CombatAttackShape.HasInterception(roar.Attack.Value.TraitActivations.Span))
            {
                _interceptionWarned = true;
                UnityEngine.Debug.LogWarning($"[CombatRoarEventHandler] 포효 결과에 대신 맞기(가로채기)가 있습니다. 포효에는 수호자 행동을 넣지 않고 제자리에서 맞습니다: {roar.BossId}");
            }
            CombatAttackShape shape = CombatAttackShape.ForRoar(roar, _facts.FindCharacter(roar.BossId)?.Rotation ?? default);
            // 공격 표시는 보스 자신의 것입니다(덮어쓰기 없음, 설계 RA1).
            if (!_attacks.TryComposeArea(shape, null, version, out CombatComposition composition, out CombatClipPoints points))
                return false;
            AddRoarPieces(composition, points);
            return _pieces.TryBegin(composition, completed, version);
        }

        /// <summary>
        /// 범위 공격 조립에 포효만의 항목을 덧붙입니다(포효 설계 RA2·RA3, 계획 TP-5, 카메라 연출 조각 설계 K6).
        /// 카메라를 쓸 수 있으면 실행 시작에 줌인, 맞는 순간(<see cref="CombatPieceSignal.Hit"/>) 흔들림, 공격 클립 끝에 줌 복귀를 넣습니다.
        /// 줌인·복귀는 각각 <see cref="CombatCameraMotionSettings.RoarZoomSeconds"/>이고, 카메라 항목은 기다리지 않습니다(완료는 Gate가 정함).
        /// 재생 강조는 공격 클립 끝에 끕니다. 줌·흔들림을 낼 수 없으면(빌린 줌이 있음·수신기 없음) 그 항목을 넣지 않습니다(결정 Q-K6 A·Q-K3 B).
        /// </summary>
        private void AddRoarPieces(CombatComposition composition, CombatClipPoints points)
        {
            // 카메라 항목 규칙은 1장 보스 패턴과 같이 쓰는 도우미 한 곳입니다(1장 보스 패턴 View 계획 TP-8, 동작 같음).
            CombatBossCameraPieces.Add(composition, points, _camera, _cameraMotion, zoom: true);
            composition.Add(new CombatHighlightClearPiece(_highlight), CombatPieceStart.After(points.Played));
        }
    }
}
