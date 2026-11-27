using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 이동 플랫폼 사건 55~58의 표시입니다(기둥·플랫폼 View 설계 PP5). 경계(55)·결과 요약(56)·난수 증거(58)는 할 일이 없습니다.
    /// 한 칸 이동(57 Translation)은 플랫폼 몸과 프레임 탑승자(<see cref="CombatPlatformFrames"/>)를 함께 미끄러뜨리고, 끝나면 탑승자 사실·플랫폼 자리를 그립니다.
    /// 끝점 반전(57 Turnaround)은 화살표를 뒤집고 설정 시간만큼 멈춥니다.
    /// </summary>
    /// <remarks>
    /// 뒤따르는 원본 바뀜·탑승자 강제 이동은 같은 실행의 다른 표현이라 다시 움직이지 않습니다(강제 이동은 걸음 길에서 사실만, 사건 Presenter).
    /// 정지 결과(막힘·장애물 탑승)는 프레임 사건이 없어 화면 변화가 없고, 받음 응답은 지금 재생 끝 길로 나갑니다(인계 문서 그대로, 새 Gate 없음).
    /// </remarks>
    internal sealed class CombatPlatformEventHandler : CombatEventHandler
    {
        private readonly ICombatPlatformField _platforms;
        private readonly CombatPlatformFrames _frames;
        private readonly CombatShownFacts _facts;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly Func<int> _generation;

        internal CombatPlatformEventHandler(ICombatPlatformField platforms, CombatPlatformFrames frames, CombatShownFacts facts,
            CombatPieceRunPlayer pieces, Func<FieldGridMapper> mapper, Func<int> generation)
        {
            _platforms = platforms ?? throw new ArgumentNullException(nameof(platforms));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _generation = generation ?? throw new ArgumentNullException(nameof(generation));
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatPlatformStepEvent step) return false;
            return step.StepKind == PlatformStepKind.Translation
                ? TryBeginTranslation(step, completed, version)
                : TryBeginTurnaround(step, completed, version);
        }

        // 연출을 시작하지 못한 프레임은 여기서 사실 자리로 맞춥니다(탑승자는 뒤따르는 강제 이동 사건이 사실로 옮김).
        internal override void ApplyFacts(CombatEvent e)
        {
            if (e is CombatPlatformStepEvent step)
                _platforms.Show(step.Final, _mapper());
        }

        private bool TryBeginTranslation(CombatPlatformStepEvent step, Action completed, int version)
        {
            IReadOnlyList<CombatCharacterEvent> moves = _frames.MovesOf(step);
            var composition = CombatComposition.ForFieldAction();
            var riders = new List<CombatPlatformFramePiece.Rider>(moves.Count);
            for (int i = 0; i < moves.Count; i++)
            {
                CombatCharacterEvent move = moves[i];
                CharacterCombatFacts shown = _facts.FindCharacter(move.Final.EntityId) ?? move.Expected;
                composition.Lease(move.Final.EntityId, CombatPieceChannel.Pose);
                riders.Add(new CombatPlatformFramePiece.Rider(move.Final.EntityId,
                    _facts.StandingPoseOf(shown), _facts.StandingPoseOf(move.Final)));
            }
            composition.Add(new CombatPlatformFramePiece(_platforms, step.Expected, step.Final, _mapper, riders,
                _platforms.Settings.StepSeconds), CombatPieceStart.AtStart(), waits: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = step;
#endif
            // 실행기가 자세를 반환한 같은 호출 안에서 탑승자 도착 사실과 플랫폼 자리를 그립니다. 끝 자세가 도착 사실의 서 있는 자세라 튀지 않습니다.
            return _pieces.TryBegin(composition, () =>
            {
                if (version != _generation()) return;
                for (int i = 0; i < moves.Count; i++) _facts.ApplyCharacter(moves[i].Final);
                _platforms.Show(step.Final, _mapper());
                _facts.Render();
                completed?.Invoke();
            }, version);
        }

        private bool TryBeginTurnaround(CombatPlatformStepEvent step, Action completed, int version)
        {
            _platforms.Show(step.Final, _mapper());
            float seconds = _platforms.Settings.TurnaroundSeconds;
            if (!(seconds > 0f)) return false;
            var composition = CombatComposition.ForFieldAction();
            composition.Add(new CombatWaitPiece(seconds), CombatPieceStart.AtStart(), waits: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = step;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }
    }
}
