using System;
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
    /// 분기공 발동(사건 88)의 처리기입니다(분기공 View 설계 FM3, 계획 Tc.4). 대상 하나의 유닛 실행에 분출 큐·분출 소리를 시작 순간에 붙이고,
    /// 피격까지 시간만큼 기다린 뒤 사건을 끝냅니다. 사건 형식 표가 88의 주체를 대상으로 두어, 그 대상의 뒤따르는 체력 사건이 이 완료를 기다립니다(계획 TP-2) —
    /// 그래서 수증기가 솟는 순간에 맞습니다. 체력·재구성·보호막·물 양동이는 지금 처리기가 Core 순서대로 재생하고(설계 FM4·FM5), 같은 턴 끝의 여러 분기공은
    /// 동시 묶음 규칙(<c>CombatConcurrentGroups.AttachFumaroleRecipients</c>)이 함께 가게 합니다(설계 FM6).
    /// </summary>
    /// <remarks>
    /// 88은 사실을 바꾸지 않습니다(체력·보호막은 뒤따르는 사건이 바꿈). 그래서 연출하지 않는 길(설정 없음·분기공이 플레이어에게 숨음·대상을 연출할 수 없음·대상 유닛 실행이 진행 중)은
    /// 시작하지 않고 틀이 바로 넘어갑니다(계획 TP-4). 분출 이펙트는 기다리지 않고 스스로 끝납니다(계획 TP-5).
    /// </remarks>
    internal sealed class CombatFumaroleEventHandler : CombatEventHandler
    {
        private readonly FumarolePresentationSettingsData _settings;
        private readonly CombatShownFacts _facts;
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;

        /// <param name="settings">분기공 연출 설정입니다(사건 연출 값 묶음, 계획 TP-3). null이면 연출 없이 지나갑니다.</param>
        internal CombatFumaroleEventHandler(FumarolePresentationSettingsData settings, CombatShownFacts facts, CombatUnitPresentationWindow presentation,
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
        }

        internal override bool TryBeginBeforeFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatFumaroleEvent vent || _settings == null)
                return false;
            // 숨은 분기공의 분출은 보이지 않습니다. 맞는 것·보호막은 늘 보입니다(설계 P1).
            if (!CombatEnvironmentFacts.IsShown(vent.Terrain) || !CanShow(vent.RecipientId))
                return false;

            EntityId recipient = vent.RecipientId;
            // 대상에게 아직 끝나지 않은 유닛 실행이 있으면(밀림과 함께 가는 피격처럼 88을 통과시키는 실행) 분출 연출 없이 지나갑니다.
            // 같은 유닛의 실행은 하나라 열면 예외입니다(CombatPieceRunPlayer). 체력 사건은 지금처럼 그 실행 끝을 기다립니다(계획 §4.3 M2, 특성 처리기의 "바쁘면 건너뜀"과 같음).
            if (_pieces.HasUnitRun(recipient))
                return false;
            var composition = CombatComposition.ForUnit(recipient, false, CombatPieceCompletion.General);
            composition.Add(new CombatWaitPiece(_settings.HitDelaySeconds), CombatPieceStart.AtStart(), waits: true);
            if (!_settings.Cues.IsEmpty)
            {
                // 자리는 Core가 고른 분기공 칸 하나(몸이 여러 칸이어도, 계획 TP-16)와 대상의 지금 서 있는 몸입니다(계획 TP-6).
                var points = CombatCuePoints.ForSubjectOnCell(recipient, _facts.StandingBodyOf(recipient),
                    CombatCuePoints.CellPose(_mapper(), vent.Terrain.Cell));
                CombatCueComposer.Add(composition, new CombatCueAnchors(), _settings.Cues, points, new CombatCueSinks(_effects, _camera, null, null));
            }
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.FumaroleEruption), CombatPieceStart.AtStart());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = e;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        // 연출할 수 있는 대상입니다(보인 사실이 필드에 살아 있고 표시가 있음). 모래지옥 처리기와 같은 조건입니다.
        private bool CanShow(EntityId id)
        {
            CharacterCombatFacts character = _facts.FindCharacter(id);
            return character != null && !character.Health.IsDead && character.Area == CharacterRuntimeArea.Field && _presentation.HasTarget(id);
        }
    }
}
