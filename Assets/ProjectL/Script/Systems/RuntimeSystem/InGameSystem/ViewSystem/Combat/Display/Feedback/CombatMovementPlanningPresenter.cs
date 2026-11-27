using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.StageField.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Feedback
{
    /// <summary>이동 초안·끝점과 범위 층, 원본 숨김·출발지/커서 고스트 표시를 조정합니다. 경로 입력·범위 추적이 쓰는 이동 계약의 주인입니다(씬 표시 나누기 설계 DS2).</summary>
    /// <remarks>
    /// 해제 뒤 규칙(D9)은 자기 해제 상태(<c>_released</c>)로 지킵니다(설계 P4, 계획 TP-5). 정리·해제는 표시의 목록이 <see cref="Clear"/>·<see cref="Release"/>로 부릅니다.
    /// 커서 고스트가 설 자리는 포인터 매퍼가 화면 좌표에서 구합니다(설계 P9).
    /// 경로를 고르는 동안의 표시는 필드 설정의 이동 드래그 표시(<see cref="MovementDragMode"/>)가 정합니다(이동 고스트 설계 D7):
    /// Default는 원본 모델만 숨기고 HUD·커서는 그 자리에 둔 채 커서 자리에 고스트를 띄웁니다(2026-11-23, 설계 D6을 대신함 — 옛 0.65 흐림은 Rider의 말만 남은 것처럼 보였음).
    /// 숨긴 원본 자리(출발지)에는 출발지 고스트를 띄웁니다(2026-11-27, 이동 고스트 설계 D9 — 원본 숨김은 그대로).
    /// SelectArrow는 원본을 그대로 두고 커서가 가리키는 칸에 선택 화살표 이펙트를 띄우며, 칸이 바뀔 때마다 이전 것을 바로 지우고 새 칸에서 다시 냅니다
    /// (이펙트가 월드 공간 링 버퍼 파티클이라 옮기면 이전 입자가 남음). 이동 불가 칸이면 화살표에 덧칠 색을 겁니다.
    /// </remarks>
    internal sealed class CombatMovementPlanningPresenter : ICombatMovementFeedback
    {
        private readonly FieldView _field;
        private readonly List<CellCoord> _destinations = new List<CellCoord>();
        private bool _hasRange;
        private bool _released;
        private readonly CombatUnitPresentationWindow _presentation;
        private readonly PlacementGhost _ghost;
        private bool _editing;
        // 이동 원본 숨김 대여입니다(외형 층, 연출 조립 설계 B13). Default 모드의 편집 시작 ~ 끝까지입니다.
        private ICombatUnitAppearance _originHidden;
        private readonly CombatPointerMapper _pointer;
        private readonly CombatEffectWindow _effects;
        private readonly MovementDragMode _mode;
        private readonly EffectType _selectEffect;
        private readonly Vector3 _selectOffset;
        private readonly CombatEffectColorOverlay _invalidOverlay;
        // SelectArrow 모드의 지금 화살표입니다. 칸·덧칠 여부를 기억해 같은 칸·같은 상태면 다시 하지 않습니다(매 프레임 포인터 갱신).
        private CombatEffectHandle _arrow;
        private CellCoord? _arrowCell;
        private bool _arrowInvalid;
        private bool _warnedNoTint;

        /// <param name="presentation">이동 원본 숨김(외형 층)을 빌릴 유닛 표시 창구입니다(설계 B13).</param>
        /// <param name="pointer">커서 고스트·화살표가 설 자리를 화면 좌표에서 구하는 포인터 매퍼입니다(씬 표시 나누기 설계 P9).</param>
        /// <param name="effects">SelectArrow 모드의 칸 선택 화살표를 내는 이펙트 창구입니다(이동 고스트 설계 D7).</param>
        /// <param name="config">이동 드래그 표시 값(모드·이펙트·자리 보정·덧칠 색)을 읽을 필드 설정입니다. 값 조건은 그 설정의 검사가 원본입니다.</param>
        /// <remarks>협력자는 모두 필수입니다. 옛 인자 하나 생성자(협력자 넷을 비워 두던 것)는 부르는 곳이 없어 지웠습니다(씬 표시 나누기 검토 L2).</remarks>
        internal CombatMovementPlanningPresenter(FieldView field,
            CombatUnitPresentationWindow presentation, PlacementGhost ghost, CombatPointerMapper pointer,
            CombatEffectWindow effects, StageFieldViewData config)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            _ghost = ghost != null ? ghost : throw new ArgumentNullException(nameof(ghost));
            _pointer = pointer ?? throw new ArgumentNullException(nameof(pointer));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            if (config == null) throw new ArgumentNullException(nameof(config));
            _mode = config.MovementDragMode;
            _selectEffect = config.MovementSelectEffect;
            _selectOffset = config.MovementSelectOffset;
            _invalidOverlay = new CombatEffectColorOverlay(config.MovementSelectInvalidOverlay);
        }

        private bool UsesSelectArrow => _mode == MovementDragMode.SelectArrow;

        #region 이동 계약 (ICombatMovementFeedback)

        void ICombatMovementFeedback.ShowDraft(MovementPath path, MovePreview? preview, bool pointerValid, CellCoord? candidate) =>
            ShowDraft(path, preview, pointerValid, candidate);

        void ICombatMovementFeedback.ClearDraft() => ClearDraft();

        void ICombatMovementFeedback.SetPathPlanning(bool planning) => SetPathPlanning(planning);

        void ICombatMovementRangeFeedback.ShowMovementRange(MovementRangeResult range) => ShowRange(range);

        void ICombatMovementRangeFeedback.ClearMovementRange()
        {
            if (!_released)
                ClearRange();
        }

        void ICombatMovementFeedback.BeginMovementPlanning(EntityId actor, EntityKey key, Rotation4 rotation, CellCoord origin) =>
            BeginEditing(actor, key, rotation, origin);

        void ICombatMovementFeedback.UpdateMovementPointer(Vector2? screenPosition, bool? valid, bool frozen)
        {
            if (_released) return;
            CombatHoverState state = !valid.HasValue ? CombatHoverState.Neutral
                : valid.Value ? CombatHoverState.Valid : CombatHoverState.Invalid;
            if (UsesSelectArrow)
            {
                UpdateArrow(screenPosition, state, frozen);
                return;
            }
            // 이동 고스트는 포인터가 가리키는 칸에 설 자리를 따라갑니다(솟은 칸은 윗면, 들어간 칸은 타일 윗면, 고지대 View 계획 P14·타일 높이 계획 §8.7 L6).
            Vector3? point = !frozen && screenPosition.HasValue && _pointer.TryRayToStandingPoint(screenPosition.Value.x,
                screenPosition.Value.y, out Vector3 world) ? world : (Vector3?)null;
            // 커서가 필드 평면을 벗어나 투영할 수 없으면 마지막 자세를 유지한다.
            bool keepPose = frozen || (screenPosition.HasValue && !point.HasValue);
            UpdatePointer(point, state, keepPose);
        }

        bool ICombatMovementFeedback.TryShowMovementStop(CellCoord cell)
        {
            if (_released || !_editing || _field.Mapper == null)
                return false;
            if (UsesSelectArrow)
                ShowArrowAt(cell, CombatHoverState.Valid);
            else
                UpdatePointer(_field.Mapper.CellSurfaceToWorld(cell), CombatHoverState.Valid, false);
            return true;
        }

        void ICombatMovementFeedback.EndMovementPlanning()
        {
            if (!_released)
                EndEditing();
        }

        #endregion

        /// <summary>편집 시작 여부와 관계없이 받은 초안과 끝점의 유효 상태를 표시합니다.</summary>
        private void ShowDraft(MovementPath path, MovePreview? preview, bool pointerValid, CellCoord? candidate)
        {
            if (_released)
                return;

            _field.SetLayerCells(FieldHighlightLayer.MovementDraft, path.Cells);
            CombatHoverState endpoint = !pointerValid ? CombatHoverState.Invalid
                : !preview.HasValue ? CombatHoverState.Neutral
                : preview.Value.CanMove ? CombatHoverState.Valid : CombatHoverState.Invalid;
            _field.SetHoverCell(candidate ?? path.Endpoint, endpoint);
        }

        /// <summary>초안·끝점만 지웁니다. 범위·체력 예상 표시와 편집 종료는 별도 단계입니다.</summary>
        private void ClearDraft()
        {
            if (_released)
                return;

            _field.ClearLayer(FieldHighlightLayer.MovementDraft);
            _field.ClearHoverCell();
        }

        private void SetPathPlanning(bool planning)
        {
            // 격자 아웃라인 모드는 경로 지정 중을 행동 중으로 보고 호버·층 테두리를 그린다(시작 칸을 고르기 전부터).
            if (!_released)
                _field.SetPathPlanning(planning);
        }

        private void BeginEditing(EntityId actor, EntityKey key, Rotation4 rotation, CellCoord origin)
        {
            if (_released || _field.Mapper == null) return;
            EndEditing();
            _editing = true;
            // SelectArrow 모드는 원본을 그대로 두고(출발지 고스트도 없음), 화살표는 첫 포인터 갱신 때 그 칸에 냅니다.
            if (UsesSelectArrow)
                return;
            try
            {
                _originHidden = _presentation.BeginMovementHidden(actor);
                // 출발지 고스트는 목적지 고스트가 멈출 때와 같은 자리 규칙(칸 가운데 표면)으로 원래 칸에 세웁니다(이동 고스트 설계 D9).
                _ghost.ShowMovement(key, FieldUnitPresenter.ModelRotation(Owner.Player, rotation, _field.Mapper),
                    _field.Mapper.CellSurfaceToWorld(origin));
            }
            catch (Exception error)
            {
                try
                {
                    EndEditing();
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException(error, cleanup);
                }
                throw;
            }
        }

        private void UpdatePointer(Vector3? point, CombatHoverState state, bool keepPose)
        {
            if (_released || !_editing) return;
            _ghost.SetMovementTint(state);
            if (keepPose) return;
            if (point.HasValue) _ghost.MoveTo(point.Value);
            _ghost.SetMovementVisible(point.HasValue);
        }

        // SelectArrow 모드입니다. 커서가 가리키는 칸에 화살표를 둡니다.
        // 멈춤(frozen)이거나 커서가 필드 평면 밖이라 투영할 수 없으면 마지막 자리를 유지하고(고스트와 같은 규칙), 커서가 없거나 격자 밖 칸이면 거둡니다.
        private void UpdateArrow(Vector2? screenPosition, CombatHoverState state, bool frozen)
        {
            if (!_editing) return;
            if (frozen)
            {
                ApplyArrowState(state);
                return;
            }
            if (!screenPosition.HasValue)
            {
                HideArrow();
                return;
            }
            if (!_pointer.TryRayToSurface(screenPosition.Value.x, screenPosition.Value.y, out Vector3 surface))
            {
                ApplyArrowState(state);
                return;
            }
            if (_field.Mapper == null || !_field.Mapper.TryWorldToCell(surface, out CellCoord cell))
            {
                HideArrow();
                return;
            }
            ShowArrowAt(cell, state);
        }

        // 칸이 바뀌었거나 화살표가 없으면(다른 곳에서 모두 거둠 포함) 이전 것을 바로 지우고 새 칸 가운데 표면에 다시 냅니다. 같은 칸이면 상태만 맞춥니다.
        private void ShowArrowAt(CellCoord cell, CombatHoverState state)
        {
            if (!_editing || _field.Mapper == null) return;
            if (!_arrowCell.HasValue || !_arrowCell.Value.Equals(cell) || !_arrow.IsLive)
            {
                HideArrow();
                var at = new Pose(_field.Mapper.CellSurfaceToWorld(cell) + _selectOffset, _field.CellsRoot.rotation);
                _arrow = _effects.Play(_selectEffect, at, CombatEffectPlacement.Stay.AsHeld());
                _arrowCell = cell;
                _arrowInvalid = false;
            }
            ApplyArrowState(state);
        }

        // 이동 불가 칸이면 덧칠 색을 걸고, 아니면(가능·응답 전) 지웁니다. 상태가 바뀔 때만 합니다.
        private void ApplyArrowState(CombatHoverState state)
        {
            if (!_arrow.IsLive) return;
            bool invalid = state == CombatHoverState.Invalid;
            if (invalid == _arrowInvalid) return;
            _arrowInvalid = invalid;
            if (!invalid)
            {
                _arrow.ClearOverride();
                return;
            }
            if (!_arrow.SetOverride(_invalidOverlay.Fill) && !_warnedNoTint)
            {
                _warnedNoTint = true;
                Debug.LogWarning($"[CombatMovementPlanningPresenter] 칸 선택 이펙트({_selectEffect})의 재질에 덧칠할 색 값(_Tint)이 없어 이동 불가 칸에서도 색이 바뀌지 않습니다(이동 고스트 설계 D7).");
            }
        }

        // 화살표를 바로 지웁니다(링 버퍼 입자까지, 덧칠은 받침이 지움). 없으면 아무것도 하지 않습니다.
        private void HideArrow()
        {
            _arrow.RecallImmediately();
            _arrow = default;
            _arrowCell = null;
            _arrowInvalid = false;
        }

        private void EndEditing()
        {
            if (!_editing) return;
            _editing = false;
            RunAll(ShowOrigin, _ghost.Hide, HideArrow);
        }

        private void ShowOrigin()
        {
            ICombatUnitAppearance hidden = _originHidden;
            _originHidden = null;
            hidden?.Restore();
        }

        internal void Clear() => RunAll(EndEditing, ClearRange);

        private void ShowRange(MovementRangeResult range)
        {
            if (_released)
                return;

            _destinations.Clear();
            if (range.Succeeded)
            {
                foreach (MovementDestination destination in range.Destinations.Span)
                    _destinations.Add(destination.TargetAnchor);
            }
            // 실패 응답도 빈 범위로 적용하며 실제 이동 승인은 계산하지 않는다.
            _hasRange = true;
            _field.SetLayerCells(FieldHighlightLayer.MoveRange, _destinations);
        }

        private void ClearRange()
        {
            if (!_hasRange)
                return;

            _hasRange = false;
            _destinations.Clear();
            _field.ClearLayer(FieldHighlightLayer.MoveRange);
        }

        internal void Release()
        {
            if (_released)
                return;

            _released = true;
            Clear();
        }

        private static void RunAll(params Action[] actions) =>
            CleanupErrors.RunAll("[CombatMovementPlanningPresenter] 이동 표시 정리에 실패했습니다.", actions);
    }
}
