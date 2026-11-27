using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 기둥 파괴(사건 53)와 기둥 지형 바뀜(사건 54)의 표시입니다(기둥·플랫폼 View 설계 PP3, 2026-11-21 사용자 "StonePillar_Collapse 모델을 프리팹으로 쓰고
    /// 파괴 시 애니메이션 실행, 애니메이션이 forward로 진행되니 실행 직전 방향 회전").
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기둥 표시는 타수 0이 되는 사건(52)의 사실 반영 때 사라지고, 그 직전에 같은 모습의 사본이 세워집니다(<see cref="CombatPillarCollapseModels"/>).
    /// 이 처리기는 사건 53에서 그 사본을 Core 낙하 방향(<see cref="CombatPillarFallEvent.Direction"/>)으로 쓰러지게 돌린 뒤 붕괴 클립을 재생하고,
    /// 기둥이 땅에 닿는 클립 시각(<c>pillarCollapseImpactSeconds</c>)에 사건을 끝냅니다. 클립은 사건과 따로 잔해로 바꾸는 시각(<c>pillarDebrisSwapSeconds</c>)까지 돌고,
    /// 그 순간 사본이 사라지며 이 낙하의 잔해 외형이 나타납니다(붕괴 시작 때 맡긴 끝 알림 하나 — 잔해 지형 사건이 먼저 와 숨겨 둔 잔해도 그때 드러남).
    /// 사건 53은 묶음 밖 장벽이라 뒤따르는 깔림 사망·자식 장애물 파괴·잔해 벽·메운 바닥(사건 54)이 그 뒤에 Core 순서대로 이어집니다.
    /// </para>
    /// <para>
    /// 붕괴 클립·닿는 시각·잔해로 바꾸는 시각·최대 기다림·함께 낼 이펙트·닿는 순간 큐는 전투 연출 설정 표
    /// (<c>pillarCollapseClip</c>·<c>pillarCollapseImpactSeconds</c>·<c>pillarDebrisSwapSeconds</c>·<c>pillarBreakMaxSeconds</c>·<c>pillarBreakEffect</c>·<c>pillarImpactCues</c>)입니다.
    /// 클립이 없거나 사본이 없으면(표시가 없던 기둥) 옛 방식대로 이펙트를 내고 끝날 때까지 기다립니다. 이펙트도 Empty면 기다리지 않습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatPillarEventHandler : CombatEventHandler
    {
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatEffectWindow _effects;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly EffectType _effect;
        private readonly float _maxSeconds;
        private readonly Action<CombatPillarTerrainEvent, FieldGridMapper, bool> _showTerrain;
        private readonly CombatPillarCollapseModels _models;
        private readonly AnimationClip _collapseClip;
        private readonly float _impactSeconds;
        private readonly float _swapSeconds;
        private readonly Action<CombatPillarTerrainEvent, FieldGridMapper> _showDebris;
        private readonly Action<long> _revealDebris;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatEventAudio _sound;
        // 영향 칸마다 내는 큐입니다. 첫 칸은 흔들림까지, 나머지 칸은 이펙트만 냅니다(흔들림이 칸 수만큼 겹치지 않게).
        private readonly CombatEventCues _impactCues;
        private readonly CombatEventCues _impactEffectsOnly;

        /// <param name="showTerrain">기둥 지형 바뀜(사건 54)을 사건 시점에 보입니다. 셋째 인자가 참이면 잔해 외형을 숨겨 둡니다(붕괴 클립이 아직 도는 중).</param>
        /// <param name="models">사건 52에서 세워 둔 기둥 모델 사본입니다.</param>
        /// <param name="collapseClip">사본에 재생할 붕괴 클립입니다. null이면 이펙트만 내고 기다립니다.</param>
        /// <param name="impactSeconds">붕괴 클립에서 기둥이 땅에 닿는 시각입니다(초, 값 묶음이 검사함). 사건이 이때 끝납니다.</param>
        /// <param name="cues">곁들임 큐를 내는 곳입니다(다음 사건을 막지 않음).</param>
        /// <param name="impactCues">땅에 닿는 순간 낙하 영향 칸마다 내는 큐입니다(설정 표 pillarImpactCues).</param>
        /// <param name="swapSeconds">붕괴 클립을 끊고 모델을 잔해로 바꾸는 시각입니다(초, 값 묶음이 검사함). 닿는 시각보다 이르면 닿는 시각에 바꿉니다.</param>
        /// <param name="showDebris">바꾸는 순간 잔해 외형을 지형 사건보다 먼저 보입니다(이미 놓았으면 드러냄).</param>
        /// <param name="revealDebris">숨겨 둔 잔해만 드러냅니다(붕괴가 취소로 끝날 때 — 새로 만들지 않음).</param>
        internal CombatPillarEventHandler(CombatPieceRunPlayer pieces, CombatEffectWindow effects, Func<FieldGridMapper> mapper,
            EffectType effect, float maxSeconds, Action<CombatPillarTerrainEvent, FieldGridMapper, bool> showTerrain,
            CombatPillarCollapseModels models, AnimationClip collapseClip, float impactSeconds,
            CombatMomentCuePlayback cues, CombatEventCues impactCues, float swapSeconds,
            Action<CombatPillarTerrainEvent, FieldGridMapper> showDebris, Action<long> revealDebris, CombatEventAudio sound)
        {
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            if (!(maxSeconds > 0f)) throw new ArgumentOutOfRangeException(nameof(maxSeconds));
            _effect = effect;
            _maxSeconds = maxSeconds;
            _showTerrain = showTerrain ?? throw new ArgumentNullException(nameof(showTerrain));
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _collapseClip = collapseClip;
            // 닿는 시각·바꾸는 시각은 값 묶음(CombatEventPresentationValues)이 검사한 값을 그대로 씁니다(2026-11-22 검토 L5).
            _impactSeconds = impactSeconds;
            _swapSeconds = swapSeconds;
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
            _impactCues = impactCues ?? throw new ArgumentNullException(nameof(impactCues));
            _impactEffectsOnly = new CombatEventCues(impactCues.Effects, Array.Empty<CombatShakeCue>(), null);
            _showDebris = showDebris ?? throw new ArgumentNullException(nameof(showDebris));
            _revealDebris = revealDebris ?? throw new ArgumentNullException(nameof(revealDebris));
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatPillarFallEvent fall) return false;
            _sound.Play(CombatEventSounds.PillarBroken());
            EntityId pillar = fall.PillarId;
            FieldGridMapper mapper = _mapper();
            CellCoord cell = fall.PillarCell;
            if (mapper == null || !mapper.IsInside(cell))
            {
                _models.Discard(pillar);
                return false;
            }
            var at = new Pose(mapper.CellSurfaceToWorld(cell), mapper.RotationToWorld(Rotation4.R0));
            bool collapses = _collapseClip != null && _models.IsHeld(pillar);
            // 영향 칸 큐는 기둥이 닿는 순간(붕괴면 닿는 시각, 아니면 사건 순간)에 칸마다 냅니다. 붕괴면 사건 끝(깔림 사망·잔해 시작)과 같은 시각입니다.
            PlayImpactCues(fall, mapper, collapses ? ImpactWaitSeconds : 0f);
            if (!collapses)
            {
                _models.Discard(pillar);
                if (_effect == EffectType.Empty) return false;
            }
            else
            {
                // 붕괴 클립은 조각 실행 밖에서 잔해로 바꾸는 시각까지 돕니다(CombatPillarCollapsePlayer). 사건은 아래에서 땅에 닿는 순간까지만 기다립니다.
                // 바꾸는 순간 이 낙하의 잔해를 놓습니다. 잔해 지형 사건(54)은 깔림 사망 연출 등이 끝난 뒤에 와서, 그때 놓으면 연기가 걷힌 뒤 잔해가 나타났습니다.
                IReadOnlyList<CombatPillarTerrainEvent> terrains = _models.TerrainOf(fall);
                Action<bool> finished = null;
                if (terrains.Count > 0) finished = cancelled => ShowDebris(terrains, cancelled);
                _models.StartCollapse(pillar, _collapseClip, FacingOf(mapper, fall.Direction), LandingsOf(fall, terrains, mapper), SwapSeconds, finished);
                if (_effect != EffectType.Empty) _effects.Play(_effect, at, CombatEffectPlacement.Stay);
            }
            // 공격이 맞은 뒤 남은 구간(행동 실행 중)에도 시작해야 해서 행동 범위가 아니라 그 기둥의 유닛 범위로 조립합니다(검토 높음 1).
            // 같은 기둥의 실행이 남아 있으면 기다리지 않습니다(붕괴·이펙트는 위에서 이미 냄).
            if (_pieces.HasUnitRun(pillar))
            {
                if (!collapses) _effects.Play(_effect, at, CombatEffectPlacement.Stay);
                return false;
            }
            var composition = CombatComposition.ForUnit(pillar, isDeath: false, CombatPieceCompletion.General);
            // 붕괴면 기둥이 땅에 닿는 클립 시각에 사건을 끝내 깔림 사망·잔해 벽·메운 바닥(사건 54)이 그 순간 시작합니다(2026-11-21 사용자 "애니메이션과 유닛 사망·잔해 타이밍").
            ICombatPresentationPiece wait = collapses
                ? new CombatWaitPiece(ImpactWaitSeconds)
                : new CombatEffectWaitPiece(_effects, _effect, at, _maxSeconds);
            composition.Add(wait, CombatPieceStart.AtStart(), waits: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = fall;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 붕괴가 끝날 때(잔해로 바꾸는 순간) 이 낙하의 잔해 외형을 보입니다. 취소(연출 취소·해제·모델이 바깥에서 지워짐)면 새로 만들지 않고 숨겨 둔 잔해만 드러냅니다
        // (2026-11-22 검토 M3·L3 — 잔해를 드러내는 길은 이 하나).
        private void ShowDebris(IReadOnlyList<CombatPillarTerrainEvent> terrains, bool cancelled)
        {
            FieldGridMapper mapper = cancelled ? null : _mapper();
            for (int i = 0; i < terrains.Count; i++)
            {
                if (mapper == null) _revealDebris(terrains[i].Final.Id);
                else _showDebris(terrains[i], mapper);
            }
        }

        // 붕괴 클립 조각이 끝에 누울 자리입니다(2026-11-22 사용자 "쓰러진 자리와 잔해 위치를 칸 기준으로 맞춤"). 낙하 칸 순서(기둥 옆 = 하단 → 낙하 길이 칸 = 상단)이고,
        // 잔해가 실제로 생기는 칸(잔해 지형 사건 54)만 채웁니다 — 잔해 칸 자격은 Core가 정한 그 사건 하나가 원본입니다(2026-11-22 검토 M2).
        // 자리 = 잔해가 놓이는 칸 바닥(FieldPillarDebris.GroundOf)입니다. 잔해가 없거나 판 밖 칸은 null(그 조각은 클립 그대로)입니다.
        private static Vector3?[] LandingsOf(CombatPillarFallEvent fall, IReadOnlyList<CombatPillarTerrainEvent> terrains, FieldGridMapper mapper)
        {
            if (terrains.Count == 0) return null;
            var landings = new Vector3?[fall.FallLength];
            for (int i = 0; i < terrains.Count; i++)
            {
                CellCoord cell = terrains[i].Final.Cell;
                int distance = FieldPillarDebris.DistanceOf(fall, cell);
                if (distance < 1 || distance > landings.Length || !mapper.IsInside(cell)) continue;
                landings[distance - 1] = FieldPillarDebris.GroundOf(mapper, cell);
            }
            return landings;
        }

        // 사건이 기다리는 닿는 시각입니다. 최대 기다림보다 길 수 없습니다.
        private float ImpactWaitSeconds => Mathf.Min(_impactSeconds, _maxSeconds);

        // 잔해로 바꾸는 시각입니다. 닿는 시각보다 이를 수 없습니다(땅에 닿기 전에 모델이 사라지지 않게, 2026-11-22 검토 L4).
        private float SwapSeconds => Mathf.Max(_swapSeconds, _impactSeconds);

        private void PlayImpactCues(CombatPillarFallEvent fall, FieldGridMapper mapper, float delay)
        {
            if (_impactCues.IsEmpty) return;
            bool first = true;
            for (int i = 0; i < fall.ImpactCells.Count; i++)
            {
                CellCoord cell = fall.ImpactCells[i];
                if (!mapper.IsInside(cell)) continue;
                _cues.PlayAccentAfter(delay, first ? _impactCues : _impactEffectsOnly, CombatCuePoints.ForCell(CombatCuePoints.CellPose(mapper, cell)));
                first = false;
            }
        }

        // 붕괴 클립(새 FBX, 민형님 2026210a4)은 모델 앞(+Z) 쪽으로 쓰러지게 만들어져 있어 모델 +Z를 낙하 방향으로 둡니다
        // (2026-11-22 사용자 "방향 반대로 넘어짐" — 옛 FBX는 −Z 쪽이라 반대로 두었음). 규칙은 잔해 방향과 같은 FieldPillarDebris.FallFacing 하나입니다.
        private static Quaternion FacingOf(FieldGridMapper mapper, CellCoord direction) => FieldPillarDebris.FallFacing(mapper, direction);

        internal override void ApplyFacts(CombatEvent e)
        {
            if (e is not CombatPillarTerrainEvent terrain) return;
            FieldGridMapper mapper = _mapper();
            if (mapper == null) return;
            // 붕괴 클립이 아직 도는 중이면 잔해 외형(새 벽·메운 낭떠러지)을 숨겨 두고, 클립이 잔해로 바뀌는 순간 붕괴 끝 알림(ShowDebris)이 드러냅니다.
            // 같은 칸에 클립 조각과 잔해가 다른 각도로 겹쳐 꼬여 보이던 것(2026-11-22 사용자). 칸 사실·깔림 사망은 지금처럼 사건 시점입니다.
            _showTerrain(terrain, mapper, _models.IsCollapsing(terrain.Fall.PillarId));
        }
    }
}
