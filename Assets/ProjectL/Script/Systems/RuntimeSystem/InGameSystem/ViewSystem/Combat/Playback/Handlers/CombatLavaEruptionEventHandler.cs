using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 용암 분출 사건의 표시입니다(용암 분출 View 설계 LE5). 경고(66 Warning)는 십자를 켜고 경고 큐·소리, 분출(68)은 그 순간 경고를 모두 끄고(설계 Q-LE4 A)
    /// 터지는 십자마다 가운데 칸 → 주변 4칸 순서로 칸마다 분출 큐를 내며(설계 LE10, 2026-11-19 사용자 "중앙칸 -> 주변 4칸 순차"), 취소된 십자는 가운데에 취소 큐,
    /// 정산(66 Resolved)은 Core 값으로 경고를 맞춥니다. 경고·분출·정산은 다음 사건을 막지 않습니다.
    /// 발사(67)는 그 대상이 서 있던 칸이 터지는 순간에 대상 몸에 발사 큐를 내고 완료합니다. 가운데 칸에 몸이 걸쳤으면 바로, 주변 칸에만 걸쳤으면
    /// 주변 칸 간격만큼 기다립니다(그 대상의 실행이라 같은 대상의 착지·피격이 그 뒤로 밀리고, 다른 대상은 기다리지 않음).
    /// 날아가는 움직임은 뒤따르는 착지 걸음이 걸음 레인의 이동 종류 <c>Launched</c>(높은 호)로 보입니다(설계 LE4). 착지 자리가 없는 대상(Core가 제자리로 정함)은 큐만입니다(설계 §3.1).
    /// </summary>
    /// <remarks>대상끼리 함께 가는 것은 동시 묶음 규칙(<c>CombatConcurrentGroups.AttachLavaEruptionTargets</c>, 설계 LE9)이 정하고, 이 처리기는 대상마다 출발 순간만 늦춥니다.</remarks>
    internal sealed class CombatLavaEruptionEventHandler : CombatEventHandler
    {
        private readonly ICombatLavaEruptionField _eruption;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;
        private readonly CombatShownFacts _facts;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly List<CellCoord> _live = new();

        internal CombatLavaEruptionEventHandler(ICombatLavaEruptionField eruption, CombatMomentCuePlayback cues, CombatPieceRunPlayer pieces,
            CombatEffectWindow effects, CombatCameraWindow camera, CombatShownFacts facts, Func<FieldGridMapper> mapper, CombatEventAudio sound)
        {
            _eruption = eruption ?? throw new ArgumentNullException(nameof(eruption));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            switch (e)
            {
                case CombatLavaEruptionEvent eruption:
                    ApplyStep(eruption);
                    break;
                case CombatLavaEruptionActivationEvent activation:
                    Burst(activation);
                    break;
            }
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatLavaEruptionLaunchEvent launch)
                return false;

            CombatEventCues cues = _eruption.Settings.LaunchCues;
            // 발사는 대상의 이동보다 앞이라, 지금 보인 사실이 출발 자리입니다.
            CharacterCombatFacts target = _facts.FindCharacter(launch.RecipientId);
            CombatCuePoints points = CombatCuePoints.ForSubject(launch.RecipientId, _facts.StandingBodyOf(target));
            float delay = LaunchDelayOf(launch, target);
            if (delay <= 0f)
            {
                if (!cues.IsEmpty)
                    _cues.PlayAccent(cues, points);
                return false;
            }

            // 주변 칸 차례의 대상은 그 칸이 터질 때까지 기다린 뒤 발사 큐와 함께 완료합니다. 그 대상의 실행이라 다른 대상은 기다리지 않습니다.
            CombatComposition composition = CombatComposition.ForUnit(launch.RecipientId, false, CombatPieceCompletion.General);
            int wait = composition.Add(new CombatWaitPiece(delay), CombatPieceStart.AtStart(), waits: true);
            CombatCueComposer.Add(composition, new CombatCueAnchors().StartAt(CombatPieceStart.After(wait, CombatPieceSignal.End)), cues, points,
                new CombatCueSinks(_effects, _camera, null, null));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = e;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        private void ApplyStep(CombatLavaEruptionEvent eruption)
        {
            FieldGridMapper mapper = _mapper();
            switch (eruption.Step)
            {
                case LavaEruptionGimmickStep.Warning:
                    _sound.Play(CombatEventSounds.LavaEruptionWarning());
                    _eruption.ShowWarnings(eruption.Final, mapper);
                    PlayAtCells(_eruption.Settings.WarningCues, eruption.Final.WarnedCenters, mapper);
                    break;
                case LavaEruptionGimmickStep.Resolved:
                    // 분출 순간 이미 껐습니다. 정산은 모든 발사 뒤에 한 번 오며 Core 값(빈 경고)으로 맞춥니다.
                    _eruption.ShowWarnings(eruption.Final, mapper);
                    break;
                case LavaEruptionGimmickStep.CycleSkipped:
                    // 십자를 놓을 자리가 모자라 이번 주기를 건너뜀입니다. 경고가 없어 보일 것도 없습니다.
                    break;
                default:
                    throw new InvalidOperationException($"[CombatLavaEruptionEventHandler] 정의되지 않은 분출 단계입니다: {eruption.Step}");
            }
        }

        // 분출 순간입니다. 보이던 경고 십자 가운데 취소되지 않은 것이 터집니다(Core는 분출 사건에 터지는 십자 목록을 따로 싣지 않음).
        // 십자마다 가운데 칸을 바로, 주변 4칸을 간격 뒤에 냅니다. 십자가 여럿이면 같은 차례의 칸끼리 함께 터집니다.
        private void Burst(CombatLavaEruptionActivationEvent activation)
        {
            FieldGridMapper mapper = _mapper();
            _live.Clear();
            IReadOnlyList<CellCoord> shown = _eruption.ShownCenters;
            for (int i = 0; i < shown.Count; i++)
            {
                if (!Contains(activation.CancelledCenters, shown[i]))
                    _live.Add(shown[i]);
            }
            _eruption.ClearWarnings();
            CombatEventCues burst = _eruption.Settings.BurstCues;
            float armDelay = _eruption.Settings.ArmDelaySeconds;
            if (!burst.IsEmpty)
            {
                for (int i = 0; i < _live.Count; i++)
                {
                    IReadOnlyList<CellCoord> cross = LavaEruptionGimmickState.Cross(_live[i]);
                    // 십자 칸 순서는 Core 원본 Cross 그대로입니다: 0 = 가운데, 1~4 = 주변.
                    _cues.PlayAccent(burst, CombatCuePoints.ForCell(_eruption.CellPose(cross[0], mapper)));
                    for (int c = 1; c < cross.Count; c++)
                        _cues.PlayAccentAfter(armDelay, burst, CombatCuePoints.ForCell(_eruption.CellPose(cross[c], mapper)));
                }
            }
            PlayAtCells(_eruption.Settings.CancelCues, activation.CancelledCenters, mapper);
            if (_live.Count > 0)
                _sound.Play(CombatEventSounds.LavaEruptionBurst());
        }

        // 그 대상이 서 있던 칸이 터지는 시각입니다. 몸이 출발 십자의 가운데 칸에 걸쳤으면 0, 주변 칸에만 걸쳤으면 주변 칸 간격입니다.
        // 몸 칸을 모르면(표시 사실 없음) 가운데 차례로 봅니다.
        private float LaunchDelayOf(CombatLavaEruptionLaunchEvent launch, CharacterCombatFacts target)
        {
            if (target?.OccupiedCells == null)
                return 0f;
            IReadOnlyList<CellCoord> body = target.OccupiedCells;
            for (int i = 0; i < body.Count; i++)
            {
                if (body[i] == launch.SourceCenter)
                    return 0f;
            }
            return _eruption.Settings.ArmDelaySeconds;
        }

        private void PlayAtCells(CombatEventCues cues, IReadOnlyList<CellCoord> cells, FieldGridMapper mapper)
        {
            if (cues.IsEmpty)
                return;
            for (int i = 0; i < cells.Count; i++)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_eruption.CellPose(cells[i], mapper)));
        }

        private static bool Contains(IReadOnlyList<CellCoord> cells, CellCoord cell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == cell)
                    return true;
            }
            return false;
        }
    }
}
