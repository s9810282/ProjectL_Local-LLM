#if UNITY_EDITOR
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 순차 재생기의 에디터 전용 추적 기록 부분입니다(행동 단위 연출 순서 설계 AO8, 계획 TP-12·Ta.6). 본 파일의 부분 메서드를 구현합니다.
    /// 빌드에는 이 파일이 없어 본 파일의 부르는 줄도 컴파일러가 지웁니다.
    /// </summary>
    internal sealed partial class OrderedCombatPresentation
    {
        private const string OrderWait = "순서";
        // 지금 결과의 기록과 재생 시계(초)입니다. 시계는 재생기 Tick의 시간만 더해 배속을 그대로 따릅니다.
        private CombatPresentationTrace.ResultRecord _trace;
        private float _traceClock;

        partial void TraceResultBegin(CombatResult result)
        {
            _traceClock = 0f;
            _trace = CombatPresentationTrace.Begin($"결과 {result.Sequence}");
            for (int i = 0; i < result.Events.Count; i++)
            {
                CombatEvent e = result.Events[i];
                string subject = CombatEventTypeTable.TryGetSubject(e, out EntityId id) ? id.ToString() : null;
                _trace.Events.Add(new CombatPresentationTrace.EventRecord(i, $"{e.GetType().Name}({e.Kind})", subject,
                    _order.SegmentOf(i), _order.PlanNameAt(i), _order.RoleNameAt(i), _order.BeatLabelAt(i)));
            }
        }

        partial void TraceTick(float deltaTime) => _traceClock += deltaTime;

        partial void TraceOrderWait(int index) => SetWait(index, OrderWait);

        partial void TraceDisplayWait(int index, CombatEvent e) =>
            SetWait(index, _eventPlayback.DescribeStartBlock(e, ScheduledSubjectOf(index)) ?? "표시");

        partial void TraceStarted(int index)
        {
            CombatPresentationTrace.EventRecord record = RecordAt(index);
            if (record == null || record.StartedAt >= 0f) return;
            record.StartedAt = _traceClock;
            CombatPresentationTrace.Touch();
        }

        partial void TraceCompleted(int index)
        {
            CombatPresentationTrace.EventRecord record = RecordAt(index);
            if (record == null || record.CompletedAt >= 0f) return;
            record.CompletedAt = _traceClock;
            CombatPresentationTrace.Touch();
        }

        partial void TraceEarlyPart(int index)
        {
            CombatPresentationTrace.EventRecord record = RecordAt(index);
            if (record == null || record.EarlyPartAt >= 0f) return;
            record.EarlyPartAt = _traceClock;
            CombatPresentationTrace.Touch();
        }

        partial void TraceResultEnd(bool cancelled)
        {
            CombatPresentationTrace.End(_trace, cancelled, _traceClock);
            _trace = null;
        }

        private void SetWait(int index, string reason)
        {
            CombatPresentationTrace.EventRecord record = RecordAt(index);
            if (record == null || record.LastWait == reason) return;
            record.LastWait = reason;
            CombatPresentationTrace.Touch();
        }

        // 기록은 결과 사건 색인과 같은 순서로 만들었습니다. 기록이 없거나(재생 전) 범위 밖이면 null입니다.
        private CombatPresentationTrace.EventRecord RecordAt(int index) =>
            _trace != null && index >= 0 && index < _trace.Events.Count ? _trace.Events[index] : null;
    }
}
#endif
