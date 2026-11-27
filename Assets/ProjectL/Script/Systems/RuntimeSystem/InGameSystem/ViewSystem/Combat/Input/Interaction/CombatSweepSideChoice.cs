using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Interaction
{
    /// <summary>
    /// 죽음의 손 휩쓸기 쪽(공격 방향 기준 좌·우)을 마우스 위치로 고릅니다(2026-11-18 사용자 "공격 모드에서 마우스가 우측인지 좌측인지 기준에 따라 밀리는 방향").
    /// 규칙의 원본은 여기 한 곳입니다: 공격자 앵커 칸 가운데에서 마우스 격자 점까지의 변위를 공격 방향의 오른쪽 축에 투영해
    /// 양수면 <see cref="AttackSweepSide.Right"/>, 음수면 <see cref="AttackSweepSide.Left"/>입니다(마우스가 있는 쪽으로 밉니다).
    /// </summary>
    /// <remarks>
    /// 공격 방향은 Core 미리보기 답의 <see cref="AttackSweepSnapshot.Facing"/>에서만 배웁니다. 조준 → 방향 규칙(Core 공격 방향 규약)을 View가 베끼지 않습니다.
    /// 아직 배우지 않은 조준이거나 마우스가 축 바로 위면 마지막으로 고른 쪽을 줍니다(없으면 null = Core 기본 Right).
    /// 휩쓸기 답이 한 번도 오지 않는 공격(죽음의 손이 없는 유닛)은 늘 null이라 요청이 이 기능 전과 같습니다.
    /// 공격 조준 입력 한 모드 동안 쓰고, 범위 응답을 버릴 때 <see cref="Reset"/>합니다(행위자 자리가 바뀌면 칸 조준의 방향이 달라질 수 있어서). 순수 C#입니다.
    /// </remarks>
    internal sealed class CombatSweepSideChoice
    {
        // 이 모드에서 배운 (조준, 공격 방향)입니다. 방향 조준이면 많아야 여덟 줄이라 선형으로 찾습니다.
        private readonly List<LearnedFacing> _facings = new();
        private bool _hasPointer;
        private float _pointerX;
        private float _pointerY;
        private AttackSweepSide? _last;

        /// <summary>마지막 포인터 격자 점입니다(칸 (x, y)는 [x, x+1) × [y, y+1)).</summary>
        internal void SetPointer(float gridX, float gridY)
        {
            _hasPointer = true;
            _pointerX = gridX;
            _pointerY = gridY;
        }

        /// <summary>포인터가 필드 밖으로 나갔습니다. 다음 고르기는 마지막으로 고른 쪽을 줍니다.</summary>
        internal void ClearPointer() => _hasPointer = false;

        /// <summary>배운 공격 방향과 마지막으로 고른 쪽을 잊습니다. 포인터 점은 다음 이동이 덮어쓰므로 남깁니다.</summary>
        internal void Reset()
        {
            _facings.Clear();
            _last = null;
        }

        /// <summary>그 조준의 미리보기 답에 실린 휩쓸기에서 공격 방향을 배웁니다.</summary>
        internal void Learn(AttackAim aim, AttackSweepSnapshot sweep)
        {
            if (sweep == null) throw new ArgumentNullException(nameof(sweep));
            for (int i = 0; i < _facings.Count; i++)
            {
                if (SameAim(_facings[i].Aim, aim))
                {
                    _facings[i] = new LearnedFacing(aim, sweep.Facing);
                    return;
                }
            }

            _facings.Add(new LearnedFacing(aim, sweep.Facing));
        }

        /// <summary>
        /// 그 조준에서 지금 마우스가 있는 쪽입니다. 고른 쪽을 기억해, 방향을 모르거나 축 위일 때 다시 줍니다.
        /// <paramref name="origin"/>은 공격자 앵커입니다(Core가 공격 방향을 구하는 기준 칸과 같음).
        /// </summary>
        internal AttackSweepSide? Choose(AttackAim aim, CellCoord origin)
        {
            if (_hasPointer && TryGetFacing(aim, out Rotation4 facing))
            {
                RightAxis(facing, out int rightX, out int rightY);
                double lateral = ((_pointerX - (origin.X + 0.5)) * rightX) + ((_pointerY - (origin.Y + 0.5)) * rightY);
                if (lateral > 0d)
                    _last = AttackSweepSide.Right;
                else if (lateral < 0d)
                    _last = AttackSweepSide.Left;
            }

            return _last;
        }

        private bool TryGetFacing(AttackAim aim, out Rotation4 facing)
        {
            for (int i = 0; i < _facings.Count; i++)
            {
                if (SameAim(_facings[i].Aim, aim))
                {
                    facing = _facings[i].Facing;
                    return true;
                }
            }

            facing = default;
            return false;
        }

        /// <summary>
        /// 공격 방향의 오른쪽 축(칸 변화)입니다. Core 휩쓸기 결과의 규약 그대로입니다(<see cref="AttackSweepSnapshot"/>: 앞 = R0 +Y, 오른쪽 = (앞.Y, −앞.X)).
        /// R0 → +X, R90 → −Y, R180 → −X, R270 → +Y입니다(Core → View 인계 표).
        /// </summary>
        private static void RightAxis(Rotation4 facing, out int x, out int y)
        {
            switch (facing)
            {
                case Rotation4.R0: x = 1; y = 0; return;
                case Rotation4.R90: x = 0; y = -1; return;
                case Rotation4.R180: x = -1; y = 0; return;
                case Rotation4.R270: x = 0; y = 1; return;
                default: throw new ArgumentOutOfRangeException(nameof(facing));
            }
        }

        // AttackAim은 같음 비교를 정의하지 않아 값 셋을 직접 봅니다(기본 ValueType.Equals의 리플렉션·박싱을 피함).
        private static bool SameAim(AttackAim a, AttackAim b) =>
            a.Kind == b.Kind && a.Direction == b.Direction && a.Cell == b.Cell;

        private readonly struct LearnedFacing
        {
            internal LearnedFacing(AttackAim aim, Rotation4 facing)
            {
                Aim = aim;
                Facing = facing;
            }

            internal AttackAim Aim { get; }
            internal Rotation4 Facing { get; }
        }
    }
}
