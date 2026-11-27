using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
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
    /// 백염 사건 78의 표시입니다(백염 View 설계 WF4, 계획 TP-8·TP-13). 사건은 늘 바로 끝나고 다음 사건을 막지 않습니다.
    /// 진영 끝(<see cref="StageGimmickBoundaryPhase.EndOccupancy"/>): 화살표·경로를 끄고, 흰 불꽃 칸 유닛에게 획득 큐를 내고 그 불꽃을 검게 바꾼 뒤,
    /// 곁들임 실행 하나로 불꽃들을 2칸 미끄러뜨리며 불꽃이 칸에 닿는 시각에 쓸기 큐를 냅니다. 이동이 끝나면 쿨다운이 끝난 불꽃이 흰색이 됩니다.
    /// 쓸린 대상마다 첫 접촉 시각만큼 기다리는 유닛 실행을 열어, 그 대상의 뒤 화상 상태 사건(HUD 아이콘)이 그 순간에 나오게 합니다(계획 TP-11).
    /// 예고(<see cref="StageGimmickBoundaryPhase.Warning"/>): 화살표·경로를 새 방향으로 맞춥니다(불꽃이 아직 미끄러지는 중이면 도착 뒤, 표시가 미룸).
    /// </summary>
    /// <remarks>
    /// 획득·화상 상태 사건이 서로 기다리지 않게 함께 가는 것은 동시 묶음 규칙(<c>CombatConcurrentGroups.AttachWhiteFlameRecipients</c>, 계획 TP-12)이 정합니다.
    /// 가운데 칸과 도착 칸은 그 불꽃의 Core 도착 칸(<see cref="WhiteFlameMember.Cell"/>)으로만 가릅니다(계획 TP-10 — Core 경로 식은 공개되지 않음).
    /// </remarks>
    internal sealed class CombatWhiteFlameEventHandler : CombatEventHandler
    {
        private readonly ICombatWhiteFlameField _flames;
        private readonly CombatMomentCuePlayback _cues;
        private readonly CombatPieceRunPlayer _pieces;
        private readonly CombatEffectWindow _effects;
        private readonly CombatCameraWindow _camera;
        private readonly CombatShownFacts _facts;
        private readonly Func<FieldGridMapper> _mapper;
        private readonly CombatEventAudio _sound;
        private readonly Dictionary<EntityId, float> _firstBurns = new();
        private readonly List<(CellCoord Cell, float Time)> _burnCells = new();
        private readonly HashSet<int> _pickedFlames = new();

        internal CombatWhiteFlameEventHandler(ICombatWhiteFlameField flames, CombatMomentCuePlayback cues, CombatPieceRunPlayer pieces,
            CombatEffectWindow effects, CombatCameraWindow camera, CombatShownFacts facts, Func<FieldGridMapper> mapper, CombatEventAudio sound)
        {
            _flames = flames ?? throw new ArgumentNullException(nameof(flames));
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
            if (e is not CombatWhiteFlameEvent flame)
                return;
            FieldGridMapper mapper = _mapper();
            switch (flame.Boundary.Phase)
            {
                case StageGimmickBoundaryPhase.EndOccupancy:
                    _flames.HideHeadings();
                    Pickup(flame, mapper);
                    break;
                case StageGimmickBoundaryPhase.Warning:
                    _flames.ShowHeadings(flame.Final, mapper);
                    break;
                default:
                    throw new InvalidOperationException($"[CombatWhiteFlameEventHandler] 백염이 쓰지 않는 경계 단계입니다: {flame.Boundary.Phase}");
            }
        }

        internal override bool TryBeginAfterFacts(CombatEvent e, Action completed, int version)
        {
            if (e is CombatWhiteFlameEvent { Boundary: { Phase: StageGimmickBoundaryPhase.EndOccupancy } } flame)
                Move(flame, version);
            // 사건 자체는 늘 바로 끝납니다. 이동·쓸기는 곁들임 실행, 대상 기다림은 대상의 유닛 실행이라 다음 사건을 막지 않습니다(계획 TP-8).
            return false;
        }

        // 진영 끝의 획득 순간입니다. Core는 이동 전 칸에서 모든 획득을 먼저 처리합니다(흰 불꽃 → 검게).
        // 어느 불꽃이 획득됐는지는 Core 획득 접촉(불꽃 번호·칸)이 원본입니다(묶음 끝 검토 L2). 한 불꽃에 대상이 여럿이어도 색 바뀜은 한 번입니다.
        private void Pickup(CombatWhiteFlameEvent flame, FieldGridMapper mapper)
        {
            _pickedFlames.Clear();
            IReadOnlyList<WhiteFlameContact> contacts = flame.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                WhiteFlameContact contact = contacts[i];
                if (!contact.IsPickup)
                    continue;
                CombatEventCues cues = _flames.Settings.PickupCues;
                if (!cues.IsEmpty)
                    _cues.PlayAccent(cues, CombatCuePoints.ForSubject(contact.RecipientId, _facts.StandingBodyOf(contact.RecipientId)));
                if (!_pickedFlames.Add(contact.FlameId))
                    continue;
                _flames.SetLook(contact.FlameId, true, mapper);
                PlayAtCell(_flames.Settings.TurnCues, contact.Cell, mapper);
            }
            if (_pickedFlames.Count > 0)
                _sound.Play(CombatEventSounds.WhiteFlame());
            _pickedFlames.Clear();
        }

        private void Move(CombatWhiteFlameEvent flame, int version)
        {
            FieldGridMapper mapper = _mapper();
            WhiteFlameVisualData settings = _flames.Settings;
            if (!_flames.BeginMove(flame.Expected, flame.Final, mapper, out int move))
            {
                // 옮길 불꽃이 없어도(모두 막힘) 쿨다운이 끝난 불꽃은 지금 흰색이 됩니다.
                _flames.EndMove(move);
                PlayTurnsToWhite(flame, mapper);
                return;
            }

            float seconds = settings.MoveSeconds;
            CombatComposition composition = CombatComposition.ForAccent();
            int moveItem = composition.Add(new CombatWhiteFlameMovePiece(_flames, move, seconds), CombatPieceStart.AtStart(), waits: true);
            var sinks = new CombatCueSinks(_effects, _camera, null, null);
            CollectBurns(flame, seconds);
            float firstBurn = float.PositiveInfinity;
            for (int i = 0; i < _burnCells.Count; i++)
            {
                (CellCoord cell, float time) = _burnCells[i];
                firstBurn = Math.Min(firstBurn, time);
                CombatEventCues burn = settings.BurnCues;
                if (!burn.IsEmpty)
                    CombatCueComposer.Add(composition, new CombatCueAnchors().StartAt(CombatPieceStart.AtStart(time)), burn,
                        CombatCuePoints.ForCell(_flames.CellPose(cell, mapper)), sinks);
            }
            composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.WhiteFlame), CombatPieceStart.AtStart());
            if (_burnCells.Count > 0 && firstBurn > 0f)
                composition.Add(new CombatEventSoundPiece(_sound, CombatEventSounds.WhiteFlame), CombatPieceStart.AtStart(firstBurn));
            // 쿨다운이 끝나 흰색이 되는 불꽃은 도착한 뒤 색 바뀜 큐를 냅니다(표시도 이동 끝에 흰 모습으로 바꿈).
            CombatEventCues turn = settings.TurnCues;
            if (!turn.IsEmpty)
            {
                for (int i = 0; i < flame.Final.Flames.Count; i++)
                {
                    if (!TurnsWhite(flame, i))
                        continue;
                    CombatCueComposer.Add(composition, new CombatCueAnchors().StartAt(CombatPieceStart.After(moveItem, CombatPieceSignal.End)), turn,
                        CombatCuePoints.ForCell(_flames.CellPose(flame.Final.Flames[i].Cell, mapper)), sinks);
                }
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            composition.ProfilingEvent = flame;
#endif
            if (!_pieces.TryBegin(composition, null, version))
                throw new InvalidOperationException("[CombatWhiteFlameEventHandler] 빌릴 채널이 없는 곁들임 실행은 늘 시작해야 합니다.");
            BeginRecipientWaits(version);
        }

        // 불꽃마다 쓸기 접촉을 모아 칸·시각을 정하고, 대상마다 첫 접촉 시각을 기억합니다. 획득 대상은 Core가 쓸기에서 뺍니다.
        private void CollectBurns(CombatWhiteFlameEvent flame, float seconds)
        {
            _burnCells.Clear();
            _firstBurns.Clear();
            IReadOnlyList<WhiteFlameContact> contacts = flame.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                WhiteFlameContact contact = contacts[i];
                if (contact.IsPickup)
                    continue;
                float time = CombatWhiteFlameMovePiece.ContactSeconds(seconds, IsDestination(flame.Final, contact));
                if (!_burnCells.Contains((contact.Cell, time)))
                    _burnCells.Add((contact.Cell, time));
                if (!_firstBurns.TryGetValue(contact.RecipientId, out float first) || time < first)
                    _firstBurns[contact.RecipientId] = time;
            }
            // 다른 불꽃을 얻은 대상(그 불꽃 칸을 이 불꽃의 가운데 칸이 지나감)은 기다리지 않습니다. 그 대상의 획득 상태 사건이 먼저 오므로,
            // 기다리면 획득 아이콘까지 늦어집니다(획득은 진영 끝 순간). 그 대상의 화상 아이콘은 획득과 함께 바로 나옵니다.
            for (int i = 0; i < contacts.Count; i++)
            {
                if (contacts[i].IsPickup)
                    _firstBurns.Remove(contacts[i].RecipientId);
            }
        }

        // 쓸린 대상마다 첫 접촉까지 기다리는 유닛 실행입니다. 그 대상의 뒤 화상 상태 사건이 이 실행 끝까지 기다립니다(주체 막기).
        // 접촉 시각은 늘 0보다 큽니다(이동 시간 > 0). 다른 실행이 이미 그 대상을 쓰고 있으면 기다림을 두지 않습니다(그 실행이 끝나면 아이콘이 나옴).
        // Core가 화상을 새로 걸지 않은 대상(같은 출처·같은 수명이 이미 있음)도 기다림을 엽니다. 그 대상의 뒤 사건이 그만큼 늦을 뿐입니다(묶음 끝 검토 L3, 받아들임).
        private void BeginRecipientWaits(int version)
        {
            foreach (KeyValuePair<EntityId, float> burn in _firstBurns)
            {
                if (_pieces.HasUnitRun(burn.Key))
                    continue;
                CombatComposition composition = CombatComposition.ForUnit(burn.Key, false, CombatPieceCompletion.General);
                composition.Add(new CombatWaitPiece(burn.Value), CombatPieceStart.AtStart(), waits: true);
                _pieces.TryBegin(composition, null, version);
            }
            _firstBurns.Clear();
            _burnCells.Clear();
        }

        private void PlayTurnsToWhite(CombatWhiteFlameEvent flame, FieldGridMapper mapper)
        {
            for (int i = 0; i < flame.Final.Flames.Count; i++)
            {
                if (TurnsWhite(flame, i))
                    PlayAtCell(_flames.Settings.TurnCues, flame.Final.Flames[i].Cell, mapper);
            }
        }

        private void PlayAtCell(CombatEventCues cues, CellCoord cell, FieldGridMapper mapper)
        {
            if (!cues.IsEmpty)
                _cues.PlayAccent(cues, CombatCuePoints.ForCell(_flames.CellPose(cell, mapper)));
        }

        // 쿨다운이 끝나 흰색이 되는 불꽃인지입니다(검은 불꽃의 세 번째 진영 끝).
        private static bool TurnsWhite(CombatWhiteFlameEvent flame, int index) =>
            flame.Expected.Flames[index].IsBlack && !flame.Final.Flames[index].IsBlack;

        // 그 접촉이 그 불꽃의 도착 칸인지입니다. 아니면 가운데 칸입니다(Core는 이동한 불꽃에만 쓸기 접촉을 냄).
        private static bool IsDestination(WhiteFlameGimmickState final, WhiteFlameContact contact)
        {
            IReadOnlyList<WhiteFlameMember> flames = final.Flames;
            for (int i = 0; i < flames.Count; i++)
            {
                if (flames[i].FlameId == contact.FlameId)
                    return flames[i].Cell == contact.Cell;
            }
            throw new InvalidOperationException($"[CombatWhiteFlameEventHandler] 접촉의 불꽃 {contact.FlameId}이 사건의 끝 상태에 없습니다.");
        }
    }
}
