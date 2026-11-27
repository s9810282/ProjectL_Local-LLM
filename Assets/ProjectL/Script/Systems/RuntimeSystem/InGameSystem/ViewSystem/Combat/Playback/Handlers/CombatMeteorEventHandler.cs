using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Meteor.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Players;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Cameras;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Handlers
{
    /// <summary>
    /// 메테오 사건의 표시입니다(메테오 View 설계 MT3, 계획 Tc.2). 상태 사건은 사실 시점에 경고·불길을 맞추고 다음 사건을 막지 않습니다.
    /// 충돌 사건은 운석 자리에 낙하 이펙트를 내고, 땅에 닿는 순간(고정 지연) 충돌 큐·소리·경고 끄기·불길 켜기가 함께 나며 그 순간이 사건 완료입니다.
    /// 그래서 그 운석의 피해 묶음이 착지와 같은 순간에 시작합니다(낙석 RP-6과 같은 생각). 운석이 여럿이면 Core 사건 순서대로 하나씩입니다(설계 Q-MT1 A).
    /// </summary>
    internal sealed class CombatMeteorEventHandler : CombatEventHandler
    {
        private readonly ICombatMeteorField _meteor;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;

        internal CombatMeteorEventHandler(ICombatMeteorField meteor, CombatMomentCuePlayback cues, CombatPieceRunPlayer pieces,
            CombatEffectWindow effects, CombatCameraWindow camera, Func<FieldGridMapper> mapper, CombatEventAudio sound)
        {
            _meteor = meteor ?? throw new ArgumentNullException(nameof(meteor));
            _cues = cues ?? throw new ArgumentNullException(nameof(cues));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _sound = sound ?? throw new ArgumentNullException(nameof(sound));
        }

        internal override void ApplyFacts(CombatEvent e)
        {
            if (e is CombatMeteorImpactEvent { Cancelled: true } cancelled)
            {
                // 취소된 운석은 그 경고만 끕니다(설계 Q-MT5 A). 떨어지지 않으므로 연출이 없습니다.
                _meteor.ClearWarning(cancelled.Footprint, _mapper());
                return;
            }
            if (e is not CombatMeteorEvent meteor)
                return;

            FieldGridMapper mapper = _mapper();
            switch (meteor.Step)
            {
                case MeteorGimmickStep.Warning:
                    _sound.Play(CombatEventSounds.MeteorWarning());
                    _meteor.ShowWarnings(meteor.Final.Warnings, mapper);
                    PlayWarningCues(meteor.Final.Warnings, mapper);
                    break;
                case MeteorGimmickStep.Resolved:
                    // 정산은 모든 충돌 뒤에 한 번 옵니다. 착지 때 앞당겨 켠 불길은 그대로 두고 Core 값으로 맞춥니다(계획 TP-9).
                    _meteor.ShowWarnings(meteor.Final.Warnings, mapper);
                    _meteor.ShowFlames(meteor.Final.Flames, mapper);
                    break;
                case MeteorGimmickStep.Expired:
                    _meteor.ShowFlames(meteor.Final.Flames, mapper);
                    break;
                case MeteorGimmickStep.CycleSkipped:
                    // 놓을 자리가 모자라 이번 주기를 건너뜀입니다. 경고가 없어 보일 것도 없습니다.
                    break;
                default:
                    throw new InvalidOperationException($"[CombatMeteorEventHandler] 정의되지 않은 운석 단계입니다: {meteor.Step}");
            }
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            if (e is not CombatMeteorImpactEvent { Cancelled: false } impact)
                return false;

            MeteorVisualData settings = _meteor.Settings;
            FieldGridMapper mapper = _mapper();
            Pose landing = _meteor.LandingPose(impact.Footprint, mapper);
            Pose fallAt = CombatCuePoints.Apply(landing, settings.FallPositionOffset, Quaternion.Euler(settings.FallRotationOffset));

            var composition = CombatComposition.ForAction(CombatPieceCompletion.General);
            // 떨어짐은 낙하 이펙트(Meteo.prefab)가 모두 그리고, 이 조각의 끝 = 착지 순간입니다(설계 MT3 2판).
            int dropIndex = composition.Add(new CombatMeteorFallPiece(_effects, settings.FallEffect, fallAt, settings.ImpactDelaySeconds),
                CombatPieceStart.AtStart(settings.DropDelaySeconds), waits: true);
            CombatCueComposer.Add(composition, new CombatCueAnchors().Set(CombatCueAnchor.End, dropIndex, CombatPieceSignal.End),
                settings.ImpactCues, CombatCuePoints.ForCell(landing), new CombatCueSinks(_effects, _camera, null, null));
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.MeteorImpact),
                CombatPieceStart.After(dropIndex, CombatPieceSignal.End));
            composition.Add(new CombatMeteorLandPiece(_meteor, impact.Footprint, mapper),
                CombatPieceStart.After(dropIndex, CombatPieceSignal.End), waits: true);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = e;
#endif
            return _pieces.TryBegin(composition, completed, version);
        }

        private void PlayWarningCues(IReadOnlyList<MeteorFootprint> warnings, FieldGridMapper mapper)
        {
            CombatEventCues cues = _meteor.Settings.WarningCues;
            if (cues.IsEmpty)
                return;
            for (int i = 0; i < warnings.Count; i++)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_meteor.LandingPose(warnings[i], mapper)));
        }
    }
}
