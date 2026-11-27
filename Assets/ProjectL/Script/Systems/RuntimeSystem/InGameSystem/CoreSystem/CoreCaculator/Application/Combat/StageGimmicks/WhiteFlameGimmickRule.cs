using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.CombatEffects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.StageGimmicks;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.CombatEffects.Rules;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.StageGimmicks
{
    internal sealed class WhiteFlameGimmickRule : IStageGimmickRule, IStageGimmickEntryRule, IAssembledBoardGimmickRule,
        IStageGimmickPublicationRule
    {
        internal const int FireDuration = 3;
        public StageGimmickKey Key => StageGimmickKey.WhiteFlame;

        public void ValidatePublication(CombatCommandTransition transition, IReadOnlyList<CharacterCombatFacts> preparedCharacters) =>
            WhiteFlameGimmickEvidenceValidator.Validate(transition, preparedCharacters);

        public bool RunsAt(StageGimmickBoundaryPhase phase) =>
            phase is StageGimmickBoundaryPhase.EndOccupancy or StageGimmickBoundaryPhase.Warning;

        // 다른 기믹의 확정 점유까지 조립한 뒤 배치와 첫 예고를 함께 정한다.
        public StageGimmickState Initialize(CombatCommandState initialState, StageGimmickSpec definition,
            StageGimmickId id, ref uint randomState) => null;

        public StageGimmickState InitializeOnBoard(CombatCommandState state, EnvironmentSemanticBindings bindings,
            CellCoord? tailCell, StageGimmickSpec definition, StageGimmickId id, ref uint randomState) =>
            WhiteFlameMovement.Initialize(state, bindings, tailCell, (WhiteFlameGimmickSpec)definition, id, ref randomState);

        internal static EffectOriginKey Origin(StageGimmickId id, int flameId) =>
            new EffectOriginKey(EffectOwnerKind.StageGimmick, id.Value, (int)StageGimmickKey.WhiteFlame, $"white-flame-{flameId}");

        public CombatCommandTransition TryAdvance(CombatCommandInput input, StageGimmickSpec definition,
            StageGimmickId id, StageGimmickBoundary? boundary)
        {
            var end = boundary ?? throw new InvalidOperationException("백염에는 진영 종료 경계가 필요합니다.");
            var before = (WhiteFlameGimmickState)input.State.Gimmicks.Get(id);
            if (!RunsAt(end.Phase) || end.CompletedControllerTurnCount < before.NextBoundaryCount) return null;
            if (end.CompletedControllerTurnCount != before.NextBoundaryCount)
                throw new InvalidOperationException("백염의 예정 경계를 건너뛸 수 없습니다.");
            var progress = input.State.EnvironmentProgress;
            uint random = progress.RandomState;
            bool warning = end.Phase == StageGimmickBoundaryPhase.Warning;
            var characters = warning ? new Dictionary<EntityId, CharacterCombatFacts>() : input.Characters.ToDictionary(c => c.EntityId);
            var events = new List<CombatEvent>();
            var contacts = new List<WhiteFlameContact>();
            var final = warning
                ? WhiteFlameMovement.PrepareWarnings(input, before, ref random)
                : Resolve(input, before, characters, events, contacts);
            events.Insert(0, new CombatWhiteFlameEvent(end, before, final, contacts, progress.RandomState, random));
            var nextProgress = random == progress.RandomState ? progress
                : new EnvironmentProgressFacts(progress.NextObjectEntryOrdinal, progress.NextSourceId, random);
            return CombatTurnCalculator.Changed(input, characters,
                input.State.With(gimmicks: input.State.Gimmicks.Replace(final), environmentProgress: nextProgress), events);
        }

        internal static WhiteFlameGimmickState Resolve(CombatCommandInput input, WhiteFlameGimmickState before,
            Dictionary<EntityId, CharacterCombatFacts> characters, List<CombatEvent> events, List<WhiteFlameContact> contacts)
        {
            var occupants = input.Characters.Where(c => c.Area == CharacterRuntimeArea.Field && !c.Health.IsDead)
                .OrderBy(c => c.EntityId).SelectMany(c => c.OccupiedCells.Select(cell => (cell, c.EntityId)))
                .ToLookup(item => item.cell, item => item.EntityId);
            // 분출과 사슬이 끝난 위치에서 모든 획득을 먼저 처리한다. 이동 도착 칸은 다시 검사하지 않는다.
            foreach (var flame in before.Flames)
            {
                if (flame.IsBlack) continue;
                foreach (var recipient in occupants[flame.Cell])
                {
                    contacts.Add(new WhiteFlameContact(flame.FlameId, flame.Cell, recipient, true));
                    var character = characters[recipient];
                    var statuses = AppliedStatusRules.Apply(character.StatusEffects, new WhiteFlameStatus(Origin(before.Id, flame.FlameId)));
                    if (character.StatusEffects.SameValues(statuses)) continue;
                    var granted = character.WithStatusEffects(statuses);
                    characters[recipient] = granted;
                    CombatCommandEvents.TraitState(events, character, granted);
                }
            }

            var destinations = WhiteFlameMovement.ResolveDestinations(input, before);
            var final = new WhiteFlameMember[before.Flames.Count];
            for (int i = 0; i < final.Length; i++)
            {
                var flame = before.Flames[i];
                var destination = destinations[i];
                bool pickedUp = !flame.IsBlack && occupants.Contains(flame.Cell);
                if ((flame.IsBlack || pickedUp) && destination != flame.Cell)
                {
                    Burn(WhiteFlameMember.Path(flame.Cell, flame.Heading.Value).Middle);
                    Burn(destination);
                }
                int cooldown = pickedUp ? WhiteFlameMember.BlackDuration : Math.Max(0, flame.RemainingCooldown - 1);
                final[i] = new WhiteFlameMember(flame.FlameId, destination, cooldown);

                void Burn(CellCoord cell)
                {
                    foreach (var recipient in occupants[cell])
                    {
                        if (pickedUp && occupants[flame.Cell].Contains(recipient)) continue;
                        contacts.Add(new WhiteFlameContact(flame.FlameId, cell, recipient, false));
                        PeriodicStatusApplication.RefreshFire(input, characters, events, recipient, Origin(before.Id, flame.FlameId), FireDuration);
                    }
                }
            }
            return new WhiteFlameGimmickState(before.Id, before.NextBoundaryCount, final);
        }

        public void ApplyEntry(MovementProjection projection, StageGimmickSpec definition, StageGimmickId id, EntityId arriver)
        {
            if (projection.Terminal || projection.Gimmicks.Entries.FirstOrDefault(e => e.Id == id) is not WhiteFlameGimmickState state) return;
            var unit = projection.Character(arriver);
            foreach (var origin in EntryFireOrigins(state, unit.OccupiedCells))
                PeriodicStatusApplication.RefreshFire(projection.Input, projection.Damage.Characters, projection.Events,
                    arriver, origin, FireDuration, projection.ProfileReads);
        }

        internal static IEnumerable<EffectOriginKey> EntryFireOrigins(WhiteFlameGimmickState state, IReadOnlyList<CellCoord> cells)
        {
            foreach (var flame in state.Flames)
                if (flame.IsBlack && cells.Contains(flame.Cell))
                    yield return Origin(state.Id, flame.FlameId);
        }

        public object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id) => null;

        public IEnumerator<HazardCellFact?> EnumerateForecast(CombatCommandInput input, StageGimmickSpec definition,
            StageGimmickId id, long lastBoundaryCount)
        {
            var state = (WhiteFlameGimmickState)input.State.Gimmicks.Get(id);
            long current = input.State.Turn.CompletedControllerTurnCount;
            if (state.NextBoundaryCount <= current)
                throw new InvalidOperationException("백염의 예고는 현재 종료 누계보다 뒤여야 합니다.");
            foreach (var flame in state.Flames)
            {
                if (flame.IsBlack) yield return new HazardCellFact(id, Key, current, flame.Cell, site: flame.FlameId);
                if (state.NextBoundaryCount > lastBoundaryCount || flame.Heading is not CellCoord heading) continue;
                // 방향은 두 색 모두 확정이다. 흰 불꽃의 화상만 종료 시점의 획득 여부에 달려 있다.
                var gaps = CombatAssessmentGap.UnsupportedEffect;
                if (!flame.IsBlack) gaps |= CombatAssessmentGap.ActualOnlyReaction;
                var path = WhiteFlameMember.Path(flame.Cell, heading);
                yield return new HazardCellFact(id, Key, state.NextBoundaryCount, path.Middle, gaps, site: flame.FlameId);
                yield return new HazardCellFact(id, Key, state.NextBoundaryCount, path.Destination, gaps, site: flame.FlameId);
            }
            if (lastBoundaryCount > state.NextBoundaryCount)
                yield return new HazardCellFact(id, Key, checked(state.NextBoundaryCount + 1), null, CombatAssessmentGap.FutureWarning);
        }
    }
}
