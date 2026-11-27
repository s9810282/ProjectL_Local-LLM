using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Stage1Boss.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>음파 열 하나를 맡은 확성기입니다(<see cref="FieldStage1BossSpeakers.Pair"/>).</summary>
    internal readonly struct Stage1BossSpeakerAssignment
    {
        internal Stage1BossSpeakerAssignment(FieldStage1BossSpeaker speaker, int column)
        {
            Speaker = speaker;
            Column = column;
        }

        internal FieldStage1BossSpeaker Speaker { get; }
        internal int Column { get; }
    }

    /// <summary>
    /// 1장 보스 확성기 묶음입니다(1장 보스 설계 §7 SW10~SW12, 계획 §4.1 Tb.3). 확성기는 Core에 없는 View 전용 물체이고,
    /// 자리 규칙(<see cref="PoseAt"/>)·수 맞추기·무작위 열이 여기 한 곳입니다. <see cref="FieldStage1BossPresenter"/>가 갖습니다.
    /// </summary>
    /// <remarks>
    /// <para>수: 처음 수(값 표)와 음파 예약 열 수 중 큰 것입니다(최대 <see cref="Stage1BossVisualData.MaxSpeakers"/>·보드 열 수). 예약 열 수가 늘면(보스 체력 절반 → 3열)
    /// 그 순간 모자란 만큼 새로 나옵니다(설계 Q-SP1 A — 열 수는 Core 예약이 정하고 여기서는 베끼지 않음). 줄지는 않습니다.</para>
    /// <para>열(설계 §7.8 SW17): 음파 예고가 있으면 확성기는 예고 열에 섭니다 — 처음 나올 때는 예고 열에 나오고, 다음 예고 때는 맡은 열로 걸어갑니다.
    /// 예고가 없으면 값 표의 처음 열(보스 가운데 열 기준 칸 차이, SW18 — 보스 등장 컷씬 구도를 지키려고 고정)에 나옵니다.
    /// 그 열이 보드 밖이거나 이미 쓰였을 때만 빈 열에 무작위로 나옵니다(View 난수).</para>
    /// <para>보스가 필드에 없으면(죽음) 모두 숨깁니다(설계 Q-SP3 A). 전투가 바뀌면(<see cref="Clear"/>) 모두 지워 다음 전투에 다시 나옵니다.</para>
    /// <para>확성기에는 충돌체가 없어 포인터에 잡히지 않습니다(설계 P5).</para>
    /// <para>진입 연출 동안은 붙잡습니다(<see cref="Hold"/>). 경고 기믹은 보드가 완성될 때 보이지만 확성기는 보스가 올라온 뒤(유닛 등장 끝, <see cref="Reveal"/>)에 나옵니다(설계 SW11).</para>
    /// </remarks>
    internal sealed class FieldStage1BossSpeakers
    {
        private readonly FieldView _field;
        private readonly Stage1BossVisualData _settings;
        private readonly IAudioSystemService _audio;
        private readonly List<FieldStage1BossSpeaker> _speakers = new();
        private readonly List<int> _free = new();
        private readonly List<CellCoord> _heldBossCells = new();
        private readonly List<int> _heldColumns = new();
        // 맞추기 작업 목록입니다(호출 안에서만 씀): 지금 확성기의 짝, 짝이 정해진 열, 맡을 확성기가 없는 예고 열.
        private readonly List<Stage1BossSpeakerAssignment> _assignments = new();
        private readonly List<int> _claimed = new();
        private readonly List<int> _unclaimed = new();
        private FieldGridMapper _heldMapper;
        private bool _held;
        private bool _hasHeld;
        private bool _warnedInitialColumn;

        internal FieldStage1BossSpeakers(FieldView field, Stage1BossVisualData settings, IAudioSystemService audio)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        }

        /// <summary>
        /// 보스가 있으면 수를 맞추고, 음파 예고 열마다 맡을 확성기를 정해(<see cref="Pair"/>) 모두 보스 바로 앞 줄 맡은 열에 세웁니다(설계 §7.8 SW17).
        /// 보스가 없으면 모두 숨깁니다.
        /// </summary>
        /// <remarks>
        /// <para>지금 확성기를 먼저 예고 열과 짝짓고, 맡을 확성기가 없는 예고 열에 새 확성기가 나옵니다(x 순). 처음 수(값 표 처음 열 개수)를 채우고도 남는 확성기는
        /// 값 표의 처음 열에, 그 열을 못 쓰면 빈 열에 무작위로 나옵니다.
        /// 짝이 없는 확성기(예고 열보다 많음)는 제자리입니다.</para>
        /// <para><paramref name="move"/>면 열이 바뀐 확성기는 <see cref="Stage1BossVisualData.SpeakerMoveSeconds"/> 동안 걸어갑니다(음파 예고 사건). 아니면 바로 세웁니다(진입·결과 끝).
        /// 이미 가는 중인 확성기는 바로 세우지 않고 도착 자리만 맞춥니다.</para>
        /// </remarks>
        /// <param name="bossCells">음파 보스가 차지한 칸입니다. 비면 보스가 필드에 없는 것입니다.</param>
        /// <param name="waveColumns">음파 예약의 열입니다(예약이 없으면 비어 있음).</param>
        /// <param name="move">열이 바뀐 확성기를 걸어가게 할지입니다(음파 예고 순간).</param>
        internal void Sync(IReadOnlyList<CellCoord> bossCells, IReadOnlyList<int> waveColumns, FieldGridMapper mapper, bool move)
        {
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            if (waveColumns == null) throw new ArgumentNullException(nameof(waveColumns));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (_held)
            {
                // 진입 연출 동안은 마지막 값만 기억했다가 유닛 등장이 끝나면 맞춥니다(그때는 처음 나옴이라 걷지 않음).
                _heldBossCells.Clear();
                _heldBossCells.AddRange(bossCells);
                _heldColumns.Clear();
                _heldColumns.AddRange(waveColumns);
                _heldMapper = mapper;
                _hasHeld = true;
                return;
            }
            // 필드가 다시 만들어져 모델이 지워졌으면 목록에서 뺍니다(아래에서 모자란 만큼 다시 나옴).
            _speakers.RemoveAll(speaker => speaker == null);
            if (bossCells.Count == 0)
            {
                SetVisible(false);
                return;
            }

            // 1. 지금 확성기와 예고 열의 짝입니다(엇갈리지 않는 최소 이동, 충격 때와 같은 규칙).
            _assignments.Clear();
            Pair(waveColumns, _assignments);
            _claimed.Clear();
            for (int i = 0; i < _assignments.Count; i++)
                _claimed.Add(_assignments[i].Column);
            for (int i = 0; i < _assignments.Count; i++)
            {
                Stage1BossSpeakerAssignment assignment = _assignments[i];
                FieldStage1BossSpeaker speaker = assignment.Speaker;
                bool changed = speaker.Column != assignment.Column;
                speaker.Column = assignment.Column;
                speaker.gameObject.SetActive(true);
                Pose pose = PoseAt(assignment.Column, bossCells, mapper);
                if (move && changed)
                    speaker.MoveTo(pose, _settings.SpeakerMoveSeconds, _settings.SpeakerMoveSmooth);
                else
                    speaker.Place(pose);
            }

            // 2. 모자란 만큼 나옵니다. 맡을 확성기가 없는 예고 열이 먼저(x 순), 그다음 값 표의 처음 열(보스 가운데 열 기준, SW18), 그다음 빈 열 무작위입니다.
            IReadOnlyList<int> initialColumns = _settings.SpeakerInitialColumns;
            int limit = Math.Min(Stage1BossVisualData.MaxSpeakers, mapper.ColumnCount);
            int target = Math.Min(Math.Max(initialColumns.Count, waveColumns.Count), limit);
            _unclaimed.Clear();
            for (int i = 0; i < waveColumns.Count; i++)
            {
                int column = waveColumns[i];
                if (column >= 0 && column < mapper.ColumnCount && !_claimed.Contains(column) && !_unclaimed.Contains(column))
                    _unclaimed.Add(column);
            }
            _unclaimed.Sort();
            int next = 0;
            int nextInitial = 0;
            int bossCenter = CenterColumnOf(bossCells);
            int previousCount = _speakers.Count;
            while (_speakers.Count < target)
            {
                int column = next < _unclaimed.Count
                    ? _unclaimed[next++]
                    : NextInitialColumn(initialColumns, bossCenter, mapper.ColumnCount, ref nextInitial);
                if (column < 0)
                    column = PickFreeColumn(mapper.ColumnCount, _unclaimed);
                Spawn(column, PoseAt(column, bossCells, mapper));
            }
            if (_speakers.Count > previousCount)
                _audio.Play(SfxEvent.MegaPhone);

            // 3. 짝이 없는 확성기(방금 나온 것 포함)는 자기 열 자리입니다(숨어 있었으면 다시 보입니다).
            for (int i = 0; i < _speakers.Count; i++)
            {
                FieldStage1BossSpeaker speaker = _speakers[i];
                if (IsAssigned(speaker))
                    continue;
                speaker.gameObject.SetActive(true);
                speaker.Place(PoseAt(speaker.Column, bossCells, mapper));
            }
        }

        // 값 표의 처음 열 중 아직 쓰지 않은 다음 열입니다(보스 가운데 열 + 칸 차이). 이미 확성기가 있거나 예고 열이 기다리는 열은 건너뜁니다.
        // 보드 밖이면 경고를 한 번 남기고 건너뜁니다. 남은 것이 없으면 -1(부르는 쪽이 빈 열 무작위)입니다.
        private int NextInitialColumn(IReadOnlyList<int> offsets, int bossCenter, int columnCount, ref int index)
        {
            while (index < offsets.Count)
            {
                int offset = offsets[index++];
                int column = bossCenter + offset;
                if (column < 0 || column >= columnCount)
                {
                    if (!_warnedInitialColumn)
                    {
                        _warnedInitialColumn = true;
                        Debug.LogWarning($"[FieldStage1BossSpeakers] 확성기 처음 열(보스 가운데 열 {bossCenter} {offset:+0;-0;0})이 보드 밖이라 빈 열 무작위로 대신합니다. "
                            + "값 표 Stage1BossVisual의 speakerInitialColumns를 확인하세요.");
                    }
                    continue;
                }
                if (_unclaimed.Contains(column) || HasSpeakerAt(column))
                    continue;
                return column;
            }
            return -1;
        }

        // 보스 가운데 열입니다(차지한 칸의 가장 왼쪽·오른쪽 열의 가운데, 짝수 폭이면 왼쪽 쪽).
        private static int CenterColumnOf(IReadOnlyList<CellCoord> bossCells)
        {
            int left = int.MaxValue;
            int right = int.MinValue;
            for (int i = 0; i < bossCells.Count; i++)
            {
                left = Math.Min(left, bossCells[i].X);
                right = Math.Max(right, bossCells[i].X);
            }
            return left + (right - left) / 2;
        }

        private bool HasSpeakerAt(int column)
        {
            for (int i = 0; i < _speakers.Count; i++)
                if (_speakers[i].Column == column)
                    return true;
            return false;
        }

        private bool IsAssigned(FieldStage1BossSpeaker speaker)
        {
            for (int i = 0; i < _assignments.Count; i++)
                if (_assignments[i].Speaker == speaker)
                    return true;
            return false;
        }

        /// <summary>
        /// 확성기 자리 규칙 한 곳입니다(설계 SW10): 보스 칸의 가장 아래 줄 − 1(음파가 내려가는 쪽 첫 줄)의 그 열 칸 표면에서
        /// 보스 쪽으로 <see cref="Stage1BossVisualData.SpeakerRowOffset"/>칸 옮긴 자리이고, 음파가 내려가는 쪽(보드 아래쪽)을 봅니다.
        /// 보스가 맨 아랫줄에 있으면 앞 줄이 없어 맨 아랫줄 칸 가운데입니다.
        /// </summary>
        internal Pose PoseAt(int column, IReadOnlyList<CellCoord> bossCells, FieldGridMapper mapper)
        {
            if (bossCells == null) throw new ArgumentNullException(nameof(bossCells));
            if (mapper == null) throw new ArgumentNullException(nameof(mapper));
            if (bossCells.Count == 0) throw new ArgumentException("보스 칸이 비어 있습니다.", nameof(bossCells));
            int bottom = int.MaxValue;
            for (int i = 0; i < bossCells.Count; i++)
                bottom = Math.Min(bottom, bossCells[i].Y);
            int row = Math.Max(0, bottom - 1);
            var cell = new CellCoord(Mathf.Clamp(column, 0, mapper.ColumnCount - 1), row);
            Pose surface = CombatCuePoints.CellPose(mapper, cell);
            Vector3 up = surface.rotation * Vector3.up;
            Vector3 towardBoss = Vector3.ProjectOnPlane(mapper.CellOffsetToWorld(new CellCoord(0, 1)), up);
            Vector3 position = row < bottom ? surface.position + towardBoss * _settings.SpeakerRowOffset : surface.position;
            Quaternion facing = towardBoss.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(-towardBoss.normalized, up) : surface.rotation;
            return new Pose(position, facing);
        }

        /// <summary>
        /// 음파 열마다 맡을 확성기를 고릅니다(설계 SW13·P3): 확성기(지금 열)와 음파 열을 각각 x 순으로 늘어놓고, 순서를 지키는 짝 중
        /// 가로로 가는 칸 합이 가장 작은 것입니다(서로 엇갈려 지나가지 않음). 짝이 된 확성기와 열을 <paramref name="into"/>에 더합니다(x 순).
        /// 열이 확성기보다 적으면 남는 확성기는 짝이 없고(제자리 Idle), 많으면 남는 열은 맡을 확성기가 없습니다.
        /// </summary>
        internal void Pair(IReadOnlyList<int> columns, List<Stage1BossSpeakerAssignment> into)
        {
            if (columns == null) throw new ArgumentNullException(nameof(columns));
            if (into == null) throw new ArgumentNullException(nameof(into));
            _speakers.RemoveAll(speaker => speaker == null);
            int n = _speakers.Count;
            int m = columns.Count;
            if (n == 0 || m == 0)
                return;
            var speakers = new FieldStage1BossSpeaker[n];
            for (int i = 0; i < n; i++)
                speakers[i] = _speakers[i];
            Array.Sort(speakers, (a, b) => a.Column.CompareTo(b.Column));
            var targets = new int[m];
            for (int j = 0; j < m; j++)
                targets[j] = columns[j];
            Array.Sort(targets);

            // 짧은 쪽은 모두 짝짓고 긴 쪽은 건너뛸 수 있는 순서 짝입니다. cost[i, j] = 앞 i개·앞 j개로 짧은 쪽 짝을 모두 채운 최소 합입니다.
            bool speakersLonger = n >= m;
            int longer = speakersLonger ? n : m;
            int shorter = speakersLonger ? m : n;
            const int Unreachable = int.MaxValue / 2;
            var cost = new int[longer + 1, shorter + 1];
            for (int i = 0; i <= longer; i++)
                for (int j = 1; j <= shorter; j++)
                    cost[i, j] = Unreachable;
            for (int i = 1; i <= longer; i++)
            {
                for (int j = 1; j <= Math.Min(i, shorter); j++)
                {
                    int skip = cost[i - 1, j];
                    int take = cost[i - 1, j - 1] + Math.Abs(ColumnOf(i - 1, j - 1));
                    cost[i, j] = Math.Min(skip, take);
                }
            }
            var matches = new List<Stage1BossSpeakerAssignment>(shorter);
            for (int i = longer, j = shorter; j > 0; i--)
            {
                if (i > j && cost[i, j] == cost[i - 1, j])
                    continue;
                (int speaker, int target) = speakersLonger ? (i - 1, j - 1) : (j - 1, i - 1);
                matches.Add(new Stage1BossSpeakerAssignment(speakers[speaker], targets[target]));
                j--;
            }
            for (int k = matches.Count - 1; k >= 0; k--)
                into.Add(matches[k]);

            // 긴 쪽 i번째와 짧은 쪽 j번째를 짝지을 때 가로로 가는 칸 수입니다(부호 있음, 부르는 쪽이 절댓값).
            int ColumnOf(int longIndex, int shortIndex) => speakersLonger
                ? speakers[longIndex].Column - targets[shortIndex]
                : speakers[shortIndex].Column - targets[longIndex];
        }

        /// <summary>진입 연출 동안 확성기를 붙잡습니다. 그동안의 <see cref="Sync"/>는 값만 기억합니다.</summary>
        internal void Hold()
        {
            _held = true;
            _hasHeld = false;
            _heldBossCells.Clear();
            _heldMapper = null;
        }

        /// <summary>붙잡은 것을 놓고, 그동안 기억한 마지막 값으로 맞춥니다(유닛 등장 끝).</summary>
        internal void Reveal()
        {
            if (!_held)
                return;
            _held = false;
            if (!_hasHeld)
                return;
            _hasHeld = false;
            FieldGridMapper mapper = _heldMapper;
            _heldMapper = null;
            Sync(_heldBossCells, _heldColumns, mapper, move: false);
        }

        /// <summary>
        /// 붙잡음만 풀고 기억한 값을 버립니다(진입 취소, 묶음 끝 검토 L4). 확성기를 새로 세우거나 나옴 클립을 재생하지 않고, 다음 그리기(<see cref="Sync"/>)가 맞춥니다.
        /// </summary>
        internal void Unhold()
        {
            _held = false;
            _hasHeld = false;
            _heldBossCells.Clear();
            _heldMapper = null;
        }

        /// <summary>모두 지웁니다(전투가 바뀜). 다음 <see cref="Sync"/>에서 다시 무작위 열에 나옵니다. 붙잡음도 풉니다.</summary>
        internal void Clear()
        {
            _held = false;
            _hasHeld = false;
            _heldBossCells.Clear();
            _heldMapper = null;
            for (int i = 0; i < _speakers.Count; i++)
            {
                if (_speakers[i] == null)
                    continue;
                GameObject model = _speakers[i].gameObject;
                if (Application.isPlaying) Object.Destroy(model);
                else Object.DestroyImmediate(model);
            }
            _speakers.Clear();
        }

        // 그 열 자리에 세우고 나옴 클립을 재생합니다. 크기는 프리팹 월드 크기 그대로입니다(필드 루트 크기를 받지 않음, 설계 P4).
        private void Spawn(int column, Pose pose)
        {
            GameObject model = Object.Instantiate(_settings.SpeakerPrefab, _field.CellsRoot, true);
            model.name = $"Stage1BossSpeaker_{_speakers.Count}";
            var speaker = model.AddComponent<FieldStage1BossSpeaker>();
            speaker.Column = column;
            speaker.Place(pose);
            speaker.Bind(_settings.SpeakerIdleClip);
            speaker.PlayOnce(_settings.SpeakerSpawnClip);
            _speakers.Add(speaker);
        }

        // 확성기도 없고 맡을 확성기를 기다리는 예고 열도 아닌 열 중 무작위 하나입니다(View 난수).
        private int PickFreeColumn(int columnCount, IReadOnlyList<int> reserved)
        {
            _free.Clear();
            for (int x = 0; x < columnCount; x++)
            {
                bool used = HasSpeakerAt(x);
                for (int i = 0; i < reserved.Count && !used; i++)
                    used = reserved[i] == x;
                if (!used)
                    _free.Add(x);
            }
            if (_free.Count == 0)
                throw new InvalidOperationException("[FieldStage1BossSpeakers] 확성기를 세울 빈 열이 없습니다.");
            return _free[UnityEngine.Random.Range(0, _free.Count)];
        }

        private void SetVisible(bool visible)
        {
            for (int i = 0; i < _speakers.Count; i++)
                if (_speakers[i] != null)
                    _speakers[i].gameObject.SetActive(visible);
        }
    }
}
