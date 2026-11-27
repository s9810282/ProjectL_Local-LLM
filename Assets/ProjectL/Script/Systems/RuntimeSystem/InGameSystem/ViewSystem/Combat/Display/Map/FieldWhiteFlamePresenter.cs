using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.MeshSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 백염 표시입니다(백염 View 설계 WF3, 계획 Tb.3). 불꽃마다 몸 하나(흰·검 모습, <see cref="FieldWhiteFlameBody"/>)와 방향 화살촉 하나(토네이도와 같은 메시 화살촉,
    /// 꼭지 = 도착 칸 가운데)를 두고, 방향 있는 불꽃이 지나갈 두 칸(가운데·도착)을 강조 층 <see cref="FieldHighlightLayer.WhiteFlamePath"/>에 칠합니다.
    /// 어느 칸·색·방향인지는 Core 상태가 원본이고, 사건 재생이 사건 시점에 맞춘 표시를 결과 끝 <see cref="Render"/>가 Buffer 값으로 다시 맞춥니다(다른 기믹과 같은 규칙).
    /// </summary>
    /// <remarks>
    /// 불꽃은 전투 하나에 1~3개이고 전투 동안 사라지지 않아 풀을 쓰지 않습니다. 몸은 모습이 바뀔 때·살아 있지 않을 때만 새로 만듭니다.
    /// 화살촉 색은 그 불꽃의 지금 색(흰·검)으로 고릅니다(계획 TP-7). 결과 끝 그리기·취소는 진행 중 이동을 버립니다(계획 TP-9).
    /// </remarks>
    internal sealed class FieldWhiteFlamePresenter : ICombatWhiteFlameField
    {
        private sealed class Flame
        {
            internal Flame(int id, FieldArrowhead arrow)
            {
                Id = id;
                Arrow = arrow;
            }

            internal int Id { get; }
            internal FieldArrowhead Arrow { get; }
            internal FieldWhiteFlameBody Body { get; set; }
            // 지금 보이는 칸·색입니다(사건 재생이 사건 순간에 바꾸고, 결과 끝 그리기가 Core 값으로 다시 맞춤).
            internal CellCoord Cell { get; set; }
            internal bool IsBlack { get; set; }
        }

        // 옮기는 불꽃 하나입니다. 자리는 시작할 때 한 번 구합니다.
        private readonly struct FlameMove
        {
            internal FlameMove(Flame flame, Vector3 from, Vector3 to)
            {
                Flame = flame;
                From = from;
                To = to;
            }

            internal Flame Flame { get; }
            internal Vector3 From { get; }
            internal Vector3 To { get; }
        }

        private readonly FieldView _field;
        private readonly CombatEffectWindow _effects;
        private readonly IMeshSystemService _meshes;
        private readonly IColorSystemService _colors;
        private readonly Dictionary<int, Flame> _flames = new();
        private readonly HashSet<int> _wanted = new();
        private readonly List<int> _removal = new();
        private readonly List<CellCoord> _pathCells = new();
        private readonly List<FlameMove> _moves = new();
        private Transform _root;
        // 이동 중이면 끝에 맞출 Core 상태입니다(끝 모습·위치). 이동이 없으면 null입니다.
        private WhiteFlameGimmickState _moveFinal;
        // 지금 이동의 번호입니다. 새 이동마다 오르고, 지난 이동의 조각이 부르는 진행·끝은 무시합니다(묶음 끝 검토 L4).
        private int _move;
        private FieldGridMapper _moveMapper;
        // 이동 중에 온 예고입니다. 이동이 끝나면 켭니다.
        private WhiteFlameGimmickState _pendingHeadings;
        private FieldGridMapper _pendingMapper;
        private bool _isReleased;

        /// <summary>백염 표현 설정입니다.</summary>
        public WhiteFlameVisualData Settings { get; }

        internal FieldWhiteFlamePresenter(FieldView field, WhiteFlameVisualData settings, CombatEffectWindow effects, IMeshSystemService meshes,
            IColorSystemService colors)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _meshes = meshes ?? throw new ArgumentNullException(nameof(meshes));
            _colors = colors ?? throw new ArgumentNullException(nameof(colors));
        }

        /// <summary>진입·결과 끝에 Core 상태로 표시를 다시 맞춥니다. 진행 중 이동·미뤄 둔 예고는 버립니다. 백염 상태가 없으면 모두 끕니다.</summary>
        internal void Render(StageGimmickStateSet gimmicks, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (gimmicks == null) throw new ArgumentNullException(nameof(gimmicks));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            WhiteFlameGimmickState state = Find(gimmicks);
            if (state == null)
            {
                Clear();
                return;
            }

            ForgetMove();
            _wanted.Clear();
            IReadOnlyList<WhiteFlameMember> members = state.Flames;
            for (int i = 0; i < members.Count; i++)
            {
                WhiteFlameMember member = members[i];
                Flame flame = Ensure(member.FlameId);
                _wanted.Add(member.FlameId);
                flame.Cell = member.Cell;
                flame.IsBlack = member.IsBlack;
                PlaceBody(flame, mapper);
            }
            _removal.Clear();
            foreach (int id in _flames.Keys)
                if (!_wanted.Contains(id)) _removal.Add(id);
            for (int i = 0; i < _removal.Count; i++)
                Remove(_removal[i]);
            _removal.Clear();
            _wanted.Clear();
            ApplyHeadings(state, mapper);
        }

        public void HideHeadings()
        {
            ThrowIfReleased();
            _pendingHeadings = null;
            _pendingMapper = null;
            foreach (Flame flame in _flames.Values)
                flame.Arrow.Clear();
            _pathCells.Clear();
            _field.ClearLayer(FieldHighlightLayer.WhiteFlamePath);
        }

        public void ShowHeadings(WhiteFlameGimmickState state, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (_moveFinal != null)
            {
                _pendingHeadings = state;
                _pendingMapper = mapper;
                return;
            }
            ApplyHeadings(state, mapper);
        }

        public void SetLook(int flameId, bool black, FieldGridMapper mapper)
        {
            ThrowIfReleased();
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (!_flames.TryGetValue(flameId, out Flame flame))
                return;
            flame.IsBlack = black;
            PlaceBody(flame, mapper);
        }

        public bool BeginMove(WhiteFlameGimmickState expected, WhiteFlameGimmickState final, FieldGridMapper mapper, out int move)
        {
            ThrowIfReleased();
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            if (final == null) throw new ArgumentNullException(nameof(final));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));

            // 앞 이동이 아직 미끄러지는 중이면(한 결과에 진영 끝이 둘 이어짐) 그 끝 자리·모습으로 먼저 맞춥니다. 그 조각의 진행·끝은 번호가 달라 무시됩니다.
            FinishMove();
            move = ++_move;
            _moveFinal = final;
            _moveMapper = mapper;
            // Core 사건이 같은 수·같은 번호 순서를 보장합니다(사건 생성자 검사). 표시에 없는 불꽃은 결과 끝 그리기가 만듭니다.
            for (int i = 0; i < final.Flames.Count; i++)
            {
                WhiteFlameMember before = expected.Flames[i];
                WhiteFlameMember after = final.Flames[i];
                if (!_flames.TryGetValue(after.FlameId, out Flame flame))
                    continue;
                flame.Cell = after.Cell;
                if (before.Cell == after.Cell || flame.Body == null || !flame.Body.IsLive)
                    continue;
                _moves.Add(new FlameMove(flame, mapper.CellSurfaceToWorld(before.Cell), mapper.CellSurfaceToWorld(after.Cell)));
            }
            return _moves.Count != 0;
        }

        public void TickMove(int move, float progress)
        {
            if (move != _move)
                return;
            for (int i = 0; i < _moves.Count; i++)
                _moves[i].Flame.Body.MoveTo(Vector3.Lerp(_moves[i].From, _moves[i].To, progress));
        }

        public void EndMove(int move)
        {
            if (move == _move)
                FinishMove();
        }

        // 진행 중 이동을 끝 자리·끝 모습으로 맞추고, 미뤄 둔 예고를 켭니다. 이동이 없거나 해제 뒤면 아무것도 하지 않습니다.
        private void FinishMove()
        {
            if (_isReleased || _moveFinal == null)
                return;
            WhiteFlameGimmickState final = _moveFinal;
            FieldGridMapper mapper = _moveMapper;
            WhiteFlameGimmickState headings = _pendingHeadings;
            FieldGridMapper headingMapper = _pendingMapper;
            ForgetMove();

            for (int i = 0; i < final.Flames.Count; i++)
            {
                WhiteFlameMember member = final.Flames[i];
                if (!_flames.TryGetValue(member.FlameId, out Flame flame))
                    continue;
                flame.Cell = member.Cell;
                flame.IsBlack = member.IsBlack;
                PlaceBody(flame, mapper);
            }
            if (headings != null)
                ApplyHeadings(headings, headingMapper);
        }

        public Pose CellPose(CellCoord cell, FieldGridMapper mapper)
        {
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            return CombatCuePoints.CellPose(mapper, cell);
        }

        /// <summary>몸·화살표·경로를 모두 없앱니다. 전투가 바뀌면 이 경로로 지난 전투의 불꽃이 남지 않습니다.</summary>
        internal void Clear()
        {
            ForgetMove();
            _pathCells.Clear();
            _field.ClearLayer(FieldHighlightLayer.WhiteFlamePath);
            _removal.Clear();
            _removal.AddRange(_flames.Keys);
            List<Exception> errors = null;
            for (int i = 0; i < _removal.Count; i++)
            {
                try
                {
                    Remove(_removal[i]);
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
            }
            _removal.Clear();
            if (errors != null)
                throw new AggregateException("[FieldWhiteFlamePresenter] 표시 해제 중 실패했습니다.", errors);
        }

        internal void Release()
        {
            if (_isReleased) return;
            _isReleased = true;
            try
            {
                Clear();
            }
            finally
            {
                Transform root = _root;
                _root = null;
                if (root != null)
                {
                    root.gameObject.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(root.gameObject);
                    else Object.DestroyImmediate(root.gameObject);
                }
            }
        }

        private static WhiteFlameGimmickState Find(StageGimmickStateSet gimmicks)
        {
            IReadOnlyList<StageGimmickState> entries = gimmicks.Entries;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] is WhiteFlameGimmickState flames)
                    return flames;
            return null;
        }

        private Flame Ensure(int id)
        {
            if (_flames.TryGetValue(id, out Flame flame))
                return flame;
            if (_root == null)
            {
                _root = new GameObject("FieldWhiteFlames").transform;
                _root.SetParent(_field.CellsRoot, false);
            }
            flame = new Flame(id, new FieldArrowhead(_root, $"FieldWhiteFlameArrow_{id}", Settings.ArrowMaterial,
                Settings.ArrowLength, Settings.ArrowWidth, _meshes, _colors));
            _flames.Add(id, flame);
            return flame;
        }

        // 그 불꽃의 몸을 지금 칸·색에 맞춥니다. 모습이 같고 살아 있으면 옮기기만, 아니면 새로 만듭니다.
        private void PlaceBody(Flame flame, FieldGridMapper mapper)
        {
            WhiteFlameLook look = flame.IsBlack ? Settings.BlackLook : Settings.WhiteLook;
            Vector3 surface = mapper.CellSurfaceToWorld(flame.Cell);
            if (flame.Body != null && flame.Body.IsLive && ReferenceEquals(flame.Body.Look, look))
            {
                flame.Body.MoveTo(surface);
                return;
            }
            flame.Body?.Recall();
            // 새 몸 만들기가 실패해도(프리팹·이펙트 오류) 거둔 몸을 들고 있지 않게 먼저 비웁니다.
            flame.Body = null;
            flame.Body = FieldWhiteFlameBody.Create(look, surface, mapper.RotationToWorld(Rotation4.R0), _root, _effects,
                $"FieldWhiteFlame_{flame.Id}");
        }

        // 방향 있는 불꽃마다 화살촉(꼭지 = 도착 칸 가운데)과 경로 두 칸을 둡니다. 방향이 없는 불꽃(막혔거나 진영 끝 직후)은 화살촉을 끕니다.
        private void ApplyHeadings(WhiteFlameGimmickState state, FieldGridMapper mapper)
        {
            _pathCells.Clear();
            IReadOnlyList<WhiteFlameMember> members = state.Flames;
            for (int i = 0; i < members.Count; i++)
            {
                WhiteFlameMember member = members[i];
                if (!_flames.TryGetValue(member.FlameId, out Flame flame))
                    continue;
                if (member.Heading is not CellCoord heading)
                {
                    flame.Arrow.Clear();
                    continue;
                }
                CellCoord middle = CombatWhiteFlamePath.Middle(member.Cell, heading);
                CellCoord destination = CombatWhiteFlamePath.Destination(member.Cell, heading);
                _pathCells.Add(middle);
                _pathCells.Add(destination);
                // 띄움은 월드 단위이고, 화살촉에는 부모(필드) 로컬 자리·방향을 넘깁니다(토네이도와 같은 식).
                Vector3 anchor = mapper.WorldToLocal(mapper.CellSurfaceToWorld(destination) + (mapper.WorldUp * Settings.ArrowLift));
                flame.Arrow.Show(anchor, mapper.StepToLocal(heading), member.IsBlack ? Settings.BlackArrowColor : Settings.WhiteArrowColor);
            }
            if (_pathCells.Count == 0)
                _field.ClearLayer(FieldHighlightLayer.WhiteFlamePath);
            else
                _field.SetLayerCells(FieldHighlightLayer.WhiteFlamePath, _pathCells);
        }

        private void ForgetMove()
        {
            _moves.Clear();
            _moveFinal = null;
            _moveMapper = null;
            _pendingHeadings = null;
            _pendingMapper = null;
        }

        private void Remove(int id)
        {
            if (!_flames.TryGetValue(id, out Flame flame))
                return;
            _flames.Remove(id);
            try
            {
                flame.Body?.Recall();
            }
            finally
            {
                flame.Arrow.Dispose();
            }
        }

        private void ThrowIfReleased()
        {
            if (_isReleased) throw new InvalidOperationException("[FieldWhiteFlamePresenter] 해제된 표시입니다.");
        }
    }
}
