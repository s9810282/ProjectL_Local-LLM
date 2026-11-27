using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>범위 부채꼴 탄 하나의 목표를 보인 사실에서 찾습니다. 위치가 없으면(필드 밖·사라짐) false이고 그 대상은 탄 없이 접촉합니다.</summary>
    /// <param name="floor">목표점(월드, 필드 바닥 높이)입니다. 그 대상의 기준 칸 중심입니다.</param>
    /// <param name="cell">그 대상의 기준 칸입니다. 직선 탄의 몸 미교차 대체 시각에 씁니다.</param>
    internal delegate bool CombatAreaTargetLocator(EntityId target, out Vector3 floor, out CellCoord cell);

    /// <summary>
    /// 범위 공격 이벤트 줄 하나의 부채꼴 발사입니다(특수 공격 동작 설계 SA4, 계획 TP-13·TP-14). 맞은 대상마다 한 발씩 쏘고,
    /// 접촉 집계(<c>CombatVolleyReleasePiece</c>)에는 탄 하나처럼 보입니다: 대상마다 도착 순간 그 대상 접촉, 남은 비행이 0이 되는 접촉이 이 줄의 마지막 접촉입니다.
    /// </summary>
    /// <remarks>
    /// <para>대상마다 닿는 시각이 달라 탄별 표시(숫자·앞 탄 피격)는 그 대상의 탄이 닿을 때 그 대상 것만 냅니다 — 표시는 접촉 집계가 대상 접촉마다 냅니다(<c>CombatVolleyReleasePiece</c>의 대상 접촉 표시, 계획 TP-12·검토 L1).
    /// 위치를 못 찾은 대상은 탄 없이 그 줄의 마지막 접촉 순간에 접촉으로 넣어 해제가 빠지지 않게 합니다. 맞은 대상이 없으면 비행 없이 바로 빈 대상 마지막 접촉과 도착을 알립니다
    /// (Q-SA3 A — 남은 대상 없음 해제 + 맞는 순간 신호, 근접 줄 조각과 같은 규칙).</para>
    /// <para>도착은 모든 비행이 끝났을 때 한 번입니다. 회수(<see cref="Recall"/>)는 남은 비행을 모두 회수하고 그 뒤 콜백을 부르지 않습니다.
    /// 접촉 콜백이 실행을 취소하면(회수가 다시 들어옴) 남은 처리를 멈춥니다.</para>
    /// </remarks>
    internal sealed class CombatAreaVolleyShot : ICombatShot
    {
        private readonly Action<EntityId, bool> _hit;
        private readonly Action _arrived;
        private readonly List<EntityId> _late = new();
        private readonly List<ICombatShot> _shots = new();
        private int _flying;
        private int _landing;
        private bool _closed;

        private CombatAreaVolleyShot(Action<EntityId, bool> hit, Action arrived)
        {
            _hit = hit ?? throw new ArgumentNullException(nameof(hit));
            _arrived = arrived ?? throw new ArgumentNullException(nameof(arrived));
        }

        /// <summary>이 줄의 부채꼴을 쏩니다.</summary>
        /// <param name="targets">맞은 대상입니다(공격 모양의 <c>AreaTargets</c>).</param>
        /// <param name="locate">대상의 목표점을 찾는 입구입니다.</param>
        /// <param name="fireOne">대상 하나에 한 발 쏘는 입구입니다. 인자는 (대상, 목표점, 기준 칸, 맞음 콜백, 도착 콜백)입니다(<see cref="CombatAttackStyle.FireAt"/>).</param>
        /// <param name="hit">접촉 집계의 이 줄 접촉 입구입니다(대상, 이 줄의 마지막 접촉인지).</param>
        /// <param name="arrived">모든 비행이 끝났을 때의 입구입니다.</param>
        internal static ICombatShot Fire(IReadOnlyList<EntityId> targets, CombatAreaTargetLocator locate,
            Func<EntityId, Vector3, CellCoord, Action, Action, ICombatShot> fireOne, Action<EntityId, bool> hit,
            Action arrived)
        {
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (locate == null) throw new ArgumentNullException(nameof(locate));
            if (fireOne == null) throw new ArgumentNullException(nameof(fireOne));
            var volley = new CombatAreaVolleyShot(hit, arrived);
            var flights = new List<(EntityId Target, Vector3 Floor, CellCoord Cell)>(targets.Count);
            for (int i = 0; i < targets.Count; i++)
            {
                if (locate(targets[i], out Vector3 floor, out CellCoord cell))
                    flights.Add((targets[i], floor, cell));
                else
                    volley._late.Add(targets[i]);
            }
            if (flights.Count == 0)
            {
                volley.FinishWithoutFlights();
                return volley;
            }
            volley._flying = flights.Count;
            volley._landing = flights.Count;
            for (int i = 0; i < flights.Count && !volley._closed; i++)
            {
                EntityId target = flights[i].Target;
                ICombatShot shot = fireOne(target, flights[i].Floor, flights[i].Cell, () => volley.Hit(target), volley.Arrived)
                    ?? throw new InvalidOperationException($"[CombatAreaVolleyShot] 발사 손잡이가 없습니다: 대상 {target}");
                if (volley._closed) shot.Recall();
                else volley._shots.Add(shot);
            }
            return volley;
        }

        public void Recall()
        {
            if (_closed) return;
            _closed = true;
            for (int i = 0; i < _shots.Count; i++)
                _shots[i].Recall();
            _shots.Clear();
        }

        // 비행이 없는 줄입니다. 위치를 못 찾은 대상을 차례로 접촉하고(마지막이 이 줄의 마지막 접촉), 대상도 없으면 빈 대상 마지막 접촉 하나입니다.
        private void FinishWithoutFlights()
        {
            if (_late.Count == 0)
            {
                _hit(EntityId.Empty, true);
            }
            else
            {
                for (int i = 0; i < _late.Count && !_closed; i++)
                    Contact(_late[i], i == _late.Count - 1);
            }
            if (_closed) return;
            _closed = true;
            _arrived();
        }

        private void Hit(EntityId target)
        {
            if (_closed) return;
            _flying--;
            if (_flying > 0)
            {
                Contact(target, false);
                return;
            }
            // 이 줄의 마지막 비행입니다. 위치를 못 찾은 대상을 먼저 넣고 이 대상이 마지막 접촉입니다.
            for (int i = 0; i < _late.Count && !_closed; i++)
                Contact(_late[i], false);
            if (!_closed)
                Contact(target, true);
        }

        private void Contact(EntityId target, bool final)
        {
            if (_closed) return;
            _hit(target, final);
        }

        private void Arrived()
        {
            if (_closed) return;
            _landing--;
            if (_landing > 0) return;
            _closed = true;
            _shots.Clear();
            _arrived();
        }
    }
}
