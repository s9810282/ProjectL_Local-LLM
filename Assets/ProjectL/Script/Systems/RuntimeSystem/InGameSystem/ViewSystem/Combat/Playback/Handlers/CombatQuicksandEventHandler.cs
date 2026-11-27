using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 모래지옥 발동(사건 89)의 처리기입니다(모래지옥 View 설계 QS5, 계획 Tc.9). 행동 실행 하나에 참가자마다 자세를 빌려 이동 조각을 함께 시작합니다 —
    /// 순간 이동이면 발동자 하나, 교환이면 둘이 함께 가라앉고 함께 올라옵니다(결정 Q-QS2 A). 큐(가라앉기 시작·올라오기 끝)와 소리(가라앉기 시작·올라오기 시작)는
    /// 참가자마다 붙고, 그 쪽 모래지옥이 플레이어에게 숨어 있으면 내지 않습니다(계획 TP-6). 끝나면 두 도착 사실을 반영해 그리고 사건을 끝냅니다.
    /// 뒤따르는 두 Moved는 해석(<see cref="CombatQuicksandActivations"/>)이 공용 표지에 넣어 사실만 맞추고, 착지 효과는 지금 처리기가 Core 순서대로 재생합니다(QS6).
    /// </summary>
    /// <remarks>
    /// 연출할 수 없는 참가자(표시 없음·필드 밖·죽음)는 사실만 반영합니다. 연출 설정이 없거나 아무도 연출할 수 없으면 사실 전 시작을 하지 않아
    /// 틀이 사실 반영(<see cref="ApplyFacts"/>)으로 이어 갑니다(계획 TP-2·TP-13). 실행이 대여를 한 번에 빌리므로, 연출할 수 있다고 본 참가자의
    /// 자세를 그 순간 빌리지 못하면 실행 전체가 시작하지 못해 두 참가자 모두 사실만 반영합니다(묶음 끝 검토 L3, 받아들임). 90(착지 표지)은 사실 처리기가 맡습니다(TP-14).
    /// </remarks>
    internal sealed class CombatQuicksandEventHandler : CombatEventHandler
    {
        private readonly QuicksandPresentationSettingsData _settings;
        private readonly CombatEventCues _startCues;
        private readonly CombatEventCues _endCues;
        private readonly CombatShownFacts _facts;
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;

        /// <param name="settings">모래지옥 연출 설정입니다(사건 연출 값 묶음, 계획 TP-1). null이면 연출 없이 사실만 반영합니다.</param>
        internal CombatQuicksandEventHandler(QuicksandPresentationSettingsData settings, CombatShownFacts facts, CombatUnitPresentationWindow presentation,
            CombatPieceRunPlayer pieces, Func<FieldGridMapper> mapper, CombatEventAudio sound, CombatEffectWindow effects, CombatCameraWindow camera)
        {
            _settings = settings;
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            if (settings != null)
            {
                _startCues = CombatQuicksandActivations.CuesAt(settings.Cues, CombatCueAnchor.Start);
                _endCues = CombatQuicksandActivations.CuesAt(settings.Cues, CombatCueAnchor.End);
            }
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatQuicksandEvent pit || _settings == null)
                return false;
            CombatQuicksandActivations.Participant[] participants = CombatQuicksandActivations.ParticipantsOf(pit);
            var shown = new bool[participants.Length];
            bool any = false;
            for (int i = 0; i < participants.Length; i++)
            {
                shown[i] = CanShow(participants[i].Move.Final.EntityId);
                any |= shown[i];
            }
            if (!any)
                return false;

            FieldGridMapper mapper = _mapper();
            // 모든 항목이 끝나 자세 대여를 돌려준 뒤에 완료를 알립니다(묶음 끝 검토 M1). 일반 완료면 기다리지 않는 항목(올라오기 소리)이 남은 채
            // 완료 콜백이 도착 칸을 그리고, 뒤늦은 대여 반환이 유닛을 입구 자리로 되돌립니다(올라오기 0초·긴 프레임 끊김). 곁들임 조각은 모두 시작 즉시 끝나
            // 완료가 늦어지지 않습니다(큐 지연은 0만, RelocationNoDelayRule).
            var composition = CombatComposition.ForAction(CombatPieceCompletion.AllItems);
            for (int i = 0; i < participants.Length; i++)
            {
                if (shown[i]) composition.Lease(participants[i].Move.Final.EntityId, CombatPieceChannel.Pose);
            }
            for (int i = 0; i < participants.Length; i++)
            {
                if (shown[i]) AddParticipant(composition, participants[i], mapper);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = e;
#endif
            // 연출 끝에 도착 사실을 모두(연출하지 못한 참가자 포함) 반영하고 그립니다. 실행이 자세 대여를 돌려준 같은 호출 안이라
            // 대여가 되돌린 입구 자리가 화면에 나오기 전에 착지 칸(이동 조각의 끝 자세와 같은 자리)을 그립니다(계획 TP-15, 묶음 끝 검토 L1).
            Action moved = () =>
            {
                ApplyMoves(pit);
                _facts.Render();
                completed?.Invoke();
            };
            return _pieces.TryBegin(composition, moved, version);
        }

        // 연출하지 않은 길입니다(설정 없음·아무도 연출할 수 없음·실행을 시작하지 못함). 두 도착 사실만 반영하고 다시 그리기는 틀이 합니다.
        internal override void ApplyFacts(CombatEvent e)
        {
            if (e is CombatQuicksandEvent pit)
                ApplyMoves(pit);
        }

        private void ApplyMoves(CombatQuicksandEvent pit)
        {
            foreach (CombatQuicksandActivations.Participant participant in CombatQuicksandActivations.ParticipantsOf(pit))
                _facts.ApplyCharacter(participant.Move.Final);
        }

        // 참가자 하나의 이동 조각·큐·소리입니다. 시작 쪽(떠나는 모래지옥)·끝 쪽(닿는 모래지옥)은 각각 보일 때만 큐·소리를 냅니다.
        private void AddParticipant(CombatComposition composition, CombatQuicksandActivations.Participant participant, FieldGridMapper mapper)
        {
            EntityId id = participant.Move.Final.EntityId;
            int transport = composition.Add(new CombatQuicksandTransportPiece(id, _facts.StandingPoseOf(participant.Move.Final), _settings, mapper.WorldUp),
                CombatPieceStart.AtStart(), waits: true);
            bool leavingShown = CombatEnvironmentFacts.IsShown(participant.Leaving);
            bool arrivingShown = CombatEnvironmentFacts.IsShown(participant.Arriving);
            var anchors = new CombatCueAnchors().Set(CombatCueAnchor.End, transport, CombatPieceSignal.End);
            var points = CombatCuePoints.ForSubject(id, _facts.StandingBodyOf(id), _facts.StandingBodyOf(participant.Move.Final));
            var sinks = new CombatCueSinks(_effects, _camera, null, null);
            if (leavingShown)
            {
                CombatCueComposer.Add(composition, anchors, _startCues, points, sinks);
                composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.QuicksandSink), CombatPieceStart.AtStart());
            }
            if (arrivingShown)
                CombatCueComposer.Add(composition, anchors, _endCues, points, sinks);
        }

        // 연출할 수 있는 참가자입니다(보인 사실이 필드에 살아 있고 표시가 있음). 사건 Presenter의 유닛 행동 판정과 같은 조건입니다.
        private bool CanShow(EntityId id)
        {
            CharacterCombatFacts character = _facts.FindCharacter(id);
            return character != null && !character.Health.IsDead && character.Area == CharacterRuntimeArea.Field && _presentation.HasTarget(id);
        }
    }
}
