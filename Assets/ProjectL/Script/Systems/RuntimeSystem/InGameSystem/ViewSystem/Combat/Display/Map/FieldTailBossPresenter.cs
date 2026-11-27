using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.TailBoss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using CombatUnitStanceKey = ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation.CombatUnitStanceKey;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 챕터 2 꼬리 보스 표시입니다(꼬리 보스 View 설계 TB2, 계획 Tb.4). 경고는 중심 층 <see cref="FieldHighlightLayer.TailShatterCenter"/>과
    /// 불길 층 <see cref="FieldHighlightLayer.TailShatterFire"/>를 따로 칠하고(계약 "중심과 둘레를 따로") 중심에 표지 하나를 둡니다.
    /// 꼬리는 노출된 칸에 인스턴스 하나, 휩쓸기 범위는 층 <see cref="FieldHighlightLayer.TailSweepArea"/>와 밀림 방향 묶음마다 큰 화살표 하나입니다(보스 패턴 큰 화살표 설계 BA4).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 어느 칸인지는 늘 Core 표시 사실(<see cref="TailBossPresentation"/>)과 사건 값이 원본입니다. 사건 재생이 사건 순간에 맞춘 표시를 결과 끝 <see cref="Render"/>가
    /// 표시 사실로 다시 맞춥니다(메테오·1장 보스와 같은 규칙). 유닛이 움직이거나 조준해도 바꾸지 않습니다.
    /// </para>
    /// <para>
    /// 휩쓸기 범위는 반경이 커서(기본 6) 늘 보이면 화면 대부분을 덮습니다. 예약이 있을 때·보스를 호버할 때·휩쓸기 사건 동안만 보입니다(설계 Q-TB4 A).
    /// 범위 칸은 기하라 예약 여부와 상관없이 표시 사실에 늘 있으므로, 마지막으로 받은 범위를 기억해 두고 조건이 맞을 때 그립니다.
    /// </para>
    /// <para>표지 프리팹은 비워도 됩니다. 큰 화살표는 필드가 그리고(<see cref="FieldView.ShowPatternArrows"/>), 색만 이 표시의 설정 값입니다. 꼬리 프리팹은 필수입니다(<see cref="TailBossVisualData"/> 검사).</para>
    /// </remarks>
    internal sealed class FieldTailBossPresenter : ICombatTailBossField, ICombatTailBossInspection
    {
        private readonly FieldView _field;
        private readonly List<CellCoord> _centerCells = new(1);
        private readonly List<CellCoord> _fireCells = new();
        private readonly List<TailSweepCell> _knownArea = new();
        private readonly List<TailSweepCell> _sweepArea = new();
        private readonly List<CellCoord> _sweepCells = new();
        private readonly List<FieldPushCell> _sweepPushes = new();
        private GameObject _warningMark;
        private GameObject _tail;
        // 꼬리 인스턴스 루트에 붙인 클립 재생 부품입니다(설계 TB18, 계획 TP-36). 인스턴스와 함께 만들고 지웁니다.
        private FieldTailBossTail _tailModel;
        private CellCoord _tailCell;
        private bool _hasTail;
        private float _tailRaise;
        // 칸 바탕에서 아래로 내린 거리입니다(회수 때만 0이 아님, 설계 TB20·계획 TP-56).
        private float _tailLower;
        private FieldGridMapper _tailMapper;
        private bool _pendingSweep;
        private bool _inspected;
        private bool _sweeping;
        private FieldGridMapper _areaMapper;
        private bool _isReleased;
        // 마지막으로 그린 표시 사실입니다(결과 끝·진입). 꼬리 칸 → 보스 찾기와 보스 호버 판정이 읽습니다(계획 Td.4). 패턴 끝·정리 때 비웁니다.
        private TailBossPresentation _presentation;
        // 보스의 "꼬리 넣은 채" 상태 동작을 바꾸는 입구입니다(유닛 표시 창구, 꼬리 보스 View 설계 TB21·묶음 끝 검토 M1). 결과 끝 그리기가 꼬리 보임과 같은 판정으로 맞춥니다.
        private readonly Action<EntityId, CombatUnitStanceKey> _setStance;

        /// <summary>꼬리 보스 표현 설정입니다.</summary>
        public TailBossVisualData Settings { get; }

        /// <param name="setStance">보스 유닛의 상태 동작을 바꾸는 입구입니다(<c>CombatUnitPresentationWindow.SetStance</c>).</param>
        internal FieldTailBossPresenter(FieldView field, TailBossVisualData settings, Action<EntityId, CombatUnitStanceKey> setStance)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _setStance = setStance ?? throw new ArgumentNullException(nameof(setStance));
        }

        /// <summary>
        /// 진입·결과 끝에 표시 사실로 경고·꼬리·휩쓸기 범위를 다시 맞춥니다. 표시 사실이 없으면(일반 전투·패턴 끝) 모두 끕니다.
        /// 꼬리는 다 솟은 Idle로 바로 둡니다(솟아 뚫기·회수는 사건 재생만). 꼬리 보스 패턴이 있는 전투면 꼬리 인스턴스를 미리 만들어 숨겨 둡니다(설계 TB18, 계획 TP-37).
        /// </summary>
        internal void Render(TailBossPresentation presentation, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (presentation == null || presentation.Phase == TailBossPatternPhase.Finished)
            {
                // 패턴이 끝났으면 보스의 상태 동작도 거둡니다(사건 재생이 놓친 경우까지 — 결과 끝이 원본).
                EntityId boss = presentation?.BossId ?? _presentation?.BossId ?? EntityId.Empty;
                ClearAll();
                if (!boss.IsEmpty) _setStance(boss, CombatUnitStanceKey.None);
                return;
            }
            _presentation = presentation;
            EnsureTail();

            ShowWarning(presentation.WarningCenter, presentation.WarningFireCells, mapper);
            // 꼬리 보임과 "꼬리 넣은 채" 상태는 같은 판정 하나입니다(CombatTailBossCells.IsTailShown). 사건 재생은 분쇄 시작·회수 뒤에 앞당겨 맞춥니다.
            bool shown = CombatTailBossCells.IsTailShown(presentation);
            if (shown)
                ShowTail(presentation.TailCell.Value, 1f, mapper);
            else
                HideTail();
            _setStance(presentation.BossId, shown ? CombatUnitStanceKey.TailExposed : CombatUnitStanceKey.None);
            _knownArea.Clear();
            _knownArea.AddRange(presentation.SweepArea);
            _areaMapper = mapper;
            _pendingSweep = presentation.PendingSweep;
            _sweeping = false;
            ApplySweep();
        }

        /// <summary>
        /// 보스를 호버하는 동안 휩쓸기 범위를 보일지입니다(설계 Q-TB4 A). 호버 소유자가 보스를 고르거나 놓을 때 부릅니다.
        /// </summary>
        internal void SetInspected(bool inspected)
        {
            ThrowIfReleased();
            if (_inspected == inspected) return;
            _inspected = inspected;
            ApplySweep();
        }

        public void ShowWarning(CellCoord? center, IReadOnlyList<CellCoord> fireCells, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (fireCells == null) throw new ArgumentNullException(nameof(fireCells));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (center is not CellCoord cell)
            {
                // 후보가 없는 경고는 칸이 없습니다(계약 "A warning with a null center has an empty area").
                ClearWarning();
                return;
            }
            _centerCells.Clear();
            _centerCells.Add(cell);
            _field.SetLayerCells(FieldHighlightLayer.TailShatterCenter, _centerCells);
            _fireCells.Clear();
            _fireCells.AddRange(fireCells);
            if (_fireCells.Count == 0)
                _field.ClearLayer(FieldHighlightLayer.TailShatterFire);
            else
                _field.SetLayerCells(FieldHighlightLayer.TailShatterFire, _fireCells);
            ShowWarningMark(cell, mapper);
        }

        public void ClearWarning()
        {
            ThrowIfReleased();
            _centerCells.Clear();
            _fireCells.Clear();
            _field.ClearLayer(FieldHighlightLayer.TailShatterCenter);
            _field.ClearLayer(FieldHighlightLayer.TailShatterFire);
            if (_warningMark != null)
                _warningMark.SetActive(false);
        }

        public void ShowTail(CellCoord cell, float raise, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            GameObject tail = EnsureTail();
            float clamped = Mathf.Clamp01(raise);
            // 같은 칸에 다 솟은 꼬리가 이미 보이면 클립은 그대로 두고(결과 끝 그리기에서 Idle이 처음으로 튀지 않게, 계획 TP-43) 자리만 다시 맞춥니다 —
            // 낭떠러지가 결과 끝에 칸 바탕 높이를 바꿨을 수 있어서입니다(묶음 끝 검토 L4).
            if (_hasTail && _tailCell == cell && _tailRaise >= 1f && clamped >= 1f && tail.activeSelf)
            {
                _tailMapper = mapper;
                _tailLower = 0f;
                PlaceTail(tail);
                return;
            }
            _tailCell = cell;
            _tailMapper = mapper;
            _hasTail = true;
            _tailRaise = clamped;
            _tailLower = 0f;
            PlaceTail(tail);
            tail.SetActive(true);
            _tailModel.SetRaise(_tailRaise);
        }

        public void SetTailRaise(float raise)
        {
            ThrowIfReleased();
            if (!_hasTail || _tail == null) return;
            _tailRaise = Mathf.Clamp01(raise);
            _tailModel.SetRaise(_tailRaise);
        }

        public void SetTailLower(float distance)
        {
            ThrowIfReleased();
            if (!_hasTail || _tail == null || _tailMapper == null) return;
            float lower = float.IsFinite(distance) ? Mathf.Max(0f, distance) : 0f;
            if (lower == _tailLower) return;
            _tailLower = lower;
            PlaceTail(_tail);
        }

        public void PlayTailHit()
        {
            ThrowIfReleased();
            if (!_hasTail || _tailModel == null) return;
            _tailModel.PlayHit();
        }

        public void HideTail()
        {
            ThrowIfReleased();
            _hasTail = false;
            _tailMapper = null;
            _tailLower = 0f;
            if (_tail != null)
                _tail.SetActive(false);
        }

        public bool TryGetTailCell(out CellCoord cell)
        {
            cell = _tailCell;
            return _hasTail;
        }

        public bool TryGetTailBody(out CombatBody body)
        {
            if (!_hasTail || _tailMapper == null)
            {
                body = default;
                return false;
            }
            body = _tailMapper.CellBody(_tailCell);
            return true;
        }

        public void SetPendingSweep(bool pending)
        {
            ThrowIfReleased();
            if (_pendingSweep == pending) return;
            _pendingSweep = pending;
            ApplySweep();
        }

        public void BeginSweep(IReadOnlyList<TailSweepCell> area, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (area == null) throw new ArgumentNullException(nameof(area));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            // 휩쓸기 사건의 범위는 사건 값이 원본입니다(계약 "immutable area and direction data on the sweep event").
            _knownArea.Clear();
            _knownArea.AddRange(area);
            _areaMapper = mapper;
            _sweeping = true;
            ApplySweep();
        }

        public void EndSweep()
        {
            ThrowIfReleased();
            if (!_sweeping) return;
            _sweeping = false;
            ApplySweep();
        }

        public void ClearAll()
        {
            ThrowIfReleased();
            _presentation = null;
            ClearWarning();
            HideTail();
            _knownArea.Clear();
            _areaMapper = null;
            _pendingSweep = false;
            _sweeping = false;
            ApplySweep();
        }

        public bool TryGetTailOwnerAt(CellCoord cell, out EntityId boss) =>
            CombatTailBossCells.TryGetOwnerAt(_isReleased ? null : _presentation, cell, out boss);

        public TailBossPresentation Shown => _isReleased ? null : _presentation;

        public void SetInspectedUnit(EntityId unit)
        {
            if (_isReleased) return;
            SetInspected(!unit.IsEmpty && _presentation != null && unit == _presentation.BossId);
        }

        public Pose CellPose(CellCoord cell, FieldGridMapper mapper)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            return CombatCuePoints.CellPose(mapper, cell);
        }

        /// <summary>표시를 모두 끕니다. 호버 상태도 버립니다. 전투가 바뀌면 이 경로로 지난 전투의 표시가 남지 않습니다.</summary>
        internal void Clear()
        {
            if (_isReleased) return;
            _inspected = false;
            ClearAll();
        }

        internal void Release()
        {
            if (_isReleased) return;
            Clear();
            _isReleased = true;
            Destroy(_warningMark);
            _warningMark = null;
            Destroy(_tail);
            _tail = null;
            _tailModel = null;
        }

        // 예약·호버·휩쓸기 사건 중 하나라도 있으면 마지막으로 받은 범위를 그리고, 아니면 끕니다.
        private void ApplySweep()
        {
            _sweepArea.Clear();
            if ((_pendingSweep || _inspected || _sweeping) && _areaMapper != null)
                _sweepArea.AddRange(_knownArea);

            _sweepCells.Clear();
            for (int i = 0; i < _sweepArea.Count; i++)
                _sweepCells.Add(_sweepArea[i].Cell);
            if (_sweepCells.Count == 0)
                _field.ClearLayer(FieldHighlightLayer.TailSweepArea);
            else
                _field.SetLayerCells(FieldHighlightLayer.TailSweepArea, _sweepCells);
            ShowArrows();
        }

        // 같은 밀림 방향 묶음마다 큰 화살표 하나입니다(보스 패턴 큰 화살표 설계 BA2). 방향은 칸마다 Core 칸 차이(TailSweepCell.Step)입니다.
        private void ShowArrows()
        {
            if (_sweepArea.Count == 0)
            {
                _field.ClearPatternArrows(FieldPatternArrowChannel.TailSweep);
                return;
            }

            _sweepPushes.Clear();
            for (int i = 0; i < _sweepArea.Count; i++)
                _sweepPushes.Add(new FieldPushCell(_sweepArea[i].Cell, _sweepArea[i].Step));
            _field.ShowPatternArrows(FieldPatternArrowChannel.TailSweep, _sweepPushes, FieldPushArrowSplit.Connected,
                FieldPatternArrowSize.Lane, Settings.SweepArrowColor);
        }

        private void ShowWarningMark(CellCoord center, FieldGridMapper mapper)
        {
            if (Settings.WarningMarkPrefab == null)
                return;
            if (_warningMark == null)
            {
                _warningMark = Object.Instantiate(Settings.WarningMarkPrefab, _field.CellsRoot, false);
                _warningMark.name = "TailShatterWarningMark";
                _warningMark.transform.localScale *= Settings.WarningMarkScale;
                TurnOffShadows(_warningMark);
            }
            Vector3 up = mapper.WorldUp;
            _warningMark.transform.SetPositionAndRotation(mapper.CellWarningToWorld(center) + (up * Settings.WarningMarkLift),
                mapper.RotationToWorld(Rotation4.R0));
            _warningMark.SetActive(true);
        }

        private GameObject EnsureTail()
        {
            if (_tail != null)
                return _tail;
            _tail = Object.Instantiate(Settings.TailPrefab, _field.CellsRoot, false);
            _tail.name = "TailBossTail";
            _tail.SetActive(false);
            // 꼬리 모델 부품은 프리팹이 아니라 여기서 붙입니다(계획 TP-36). 숨긴 채 솟아 뚫기 첫 자세로 둡니다.
            _tailModel = _tail.AddComponent<FieldTailBossTail>();
            _tailModel.Bind(Settings.TailEmergeClip, Settings.TailIdleClip, Settings.TailHitClip);
            return _tail;
        }

        // 칸 바탕(낭떠러지면 그 바닥, 메운 칸이면 메운 바닥) 위에 세웁니다. 솟고 들어가는 모습은 솟아 뚫기 클립이 냅니다(설계 TB17 — 칸 아래 깊이로 내리던 것을 걷음).
        // 회수 때만 그 위에서 필드 아래쪽으로 내린 거리를 뺍니다(설계 TB20).
        // 방향은 필드 방향(R0) × 회전 보정 × 프리팹 루트 회전, 크기는 프리팹 × 배율 × 칸 배율입니다(타일 위 지형 외형과 같은 꼴).
        private void PlaceTail(GameObject tail)
        {
            FieldGridMapper mapper = _tailMapper;
            tail.transform.localScale = Vector3.Scale(Settings.TailPrefab.transform.localScale, Settings.TailScale) * mapper.TerrainCellScale;
            Quaternion field = mapper.RotationToWorld(Rotation4.R0);
            Vector3 basePoint = mapper.LocalToWorld(mapper.CellBaseToLocal(_tailCell))
                + (field * (Settings.TailPositionOffset + (Vector3.down * _tailLower)));
            tail.transform.SetPositionAndRotation(basePoint,
                field * Quaternion.Euler(Settings.TailRotationOffset) * Settings.TailPrefab.transform.localRotation);
        }

        private static void TurnOffShadows(GameObject target)
        {
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static void Destroy(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        private void ThrowIfReleased()
        {
            if (_isReleased) throw new InvalidOperationException("[FieldTailBossPresenter] 해제된 표시입니다.");
        }
    }
}
