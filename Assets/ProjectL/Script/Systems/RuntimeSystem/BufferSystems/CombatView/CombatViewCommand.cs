using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView
{
    /// <summary>
    /// 사용자가 고른 전투 명령 하나입니다. 개체 ID·논리 칸·방향·조준만 담고, 가능한지는 Core가 판단합니다.
    /// Kind에 쓰이지 않는 값은 기본값이며 의미가 없습니다.
    /// </summary>
    public readonly struct CombatViewCommandData
    {
        public int? ItemKey { get; }
        public CombatViewCommandKind Kind { get; }
        /// <summary>배치·회수·이동·공격의 주체입니다. 주체가 없는 명령은 Empty입니다.</summary>
        public EntityId EntityId { get; }
        /// <summary>메인 배치·유닛 배치의 목표 칸입니다. 이동은 칸 대신 경로(<see cref="Path"/>)를 씁니다.</summary>
        public CellCoord Cell { get; }
        /// <summary>메인 배치·유닛 배치의 방향입니다.</summary>
        public Rotation4 Rotation { get; }
        /// <summary>공격 조준입니다.</summary>
        public AttackAim Aim { get; }
        public AttackSweepSide? SweepSide { get; }
        public MovementPath Path { get; }
        public MovementPreviewContext MovementContext { get; }
        /// <summary>입력 당시의 전투와 진영 턴이다. 처리 시점의 최신 값으로 바꾸지 않는다.</summary>
        public long ExpectedBattleInstanceId { get; }
        public long ExpectedControllerTurnSequence { get; }
        public int ExpectedMoveCommandNumber { get; }
        public PlayerSkillRequest PlayerSkill { get; }

        private CombatViewCommandData(CombatViewCommandKind kind, EntityId entityId,
            CellCoord cell, Rotation4 rotation, AttackAim aim, MovementPath path = null, MovementPreviewContext movementContext = null, int? itemKey = null,
            long expectedBattleInstanceId = 0, long expectedControllerTurnSequence = 0, int expectedMoveCommandNumber = 0,
            AttackSweepSide? sweepSide = null, PlayerSkillRequest playerSkill = null)
        {
            ItemKey = itemKey;
            Kind = kind;
            EntityId = entityId;
            Cell = cell;
            Rotation = rotation;
            Aim = aim;
            AttackSweepSideValidation.Validate(sweepSide);
            SweepSide = sweepSide;
            Path = path; MovementContext = movementContext;
            ExpectedBattleInstanceId = expectedBattleInstanceId;
            ExpectedControllerTurnSequence = expectedControllerTurnSequence;
            ExpectedMoveCommandNumber = expectedMoveCommandNumber;
            PlayerSkill = playerSkill;
        }

        public static CombatViewCommandData ForPlayerSkill(EntityId actorId, IReadOnlyList<CellCoord> completePoints,
            PlayerSkillSourceStamp expectedSource)
        {
            CombatViewInputGuard.RequireEntity(actorId, nameof(actorId));
            if (expectedSource.ActorId != actorId) throw new ArgumentException("스킬 출처의 행위자가 요청과 다릅니다.", nameof(expectedSource));
            return new CombatViewCommandData(CombatViewCommandKind.UsePlayerSkill, actorId, default, default, default,
                expectedBattleInstanceId: expectedSource.BattleInstanceId, expectedControllerTurnSequence: expectedSource.ControllerTurnSequence,
                playerSkill: new PlayerSkillRequest(completePoints, expectedSource));
        }

        public static CombatViewCommandData PlaceMainCharacter(CellCoord cell, Rotation4 rotation)
        {
            CombatViewInputGuard.RequireRotation(rotation);
            return new CombatViewCommandData(CombatViewCommandKind.PlaceMainCharacter,
                EntityId.Empty, cell, rotation, default);
        }

        public static CombatViewCommandData PlaceUnit(EntityId unit, CellCoord cell, Rotation4 rotation)
        {
            CombatViewInputGuard.RequireEntity(unit, nameof(unit));
            CombatViewInputGuard.RequireRotation(rotation);
            return new CombatViewCommandData(CombatViewCommandKind.PlaceUnit,
                unit, cell, rotation, default);
        }

        public static CombatViewCommandData ReturnUnit(EntityId unit)
        {
            CombatViewInputGuard.RequireEntity(unit, nameof(unit));
            return new CombatViewCommandData(CombatViewCommandKind.ReturnUnit,
                unit, default, default, default);
        }

        public static CombatViewCommandData EquipItem(EntityId unit, int itemKey) => ItemRequest(CombatViewCommandKind.EquipItem, unit, itemKey);
        public static CombatViewCommandData ReplaceItem(EntityId unit, int itemKey) => ItemRequest(CombatViewCommandKind.ReplaceItem, unit, itemKey);
        public static CombatViewCommandData UnequipItem(EntityId unit) => ItemRequest(CombatViewCommandKind.UnequipItem, unit, null);

        private static CombatViewCommandData ItemRequest(CombatViewCommandKind kind, EntityId unit, int? key)
        {
            CombatViewInputGuard.RequireEntity(unit, nameof(unit));
            if (key <= 0) throw new ArgumentOutOfRangeException(nameof(key));
            return new CombatViewCommandData(kind, unit, default, default, default, itemKey: key);
        }

        public static CombatViewCommandData EnterCombat()
        {
            return new CombatViewCommandData(CombatViewCommandKind.EnterCombat,
                EntityId.Empty, default, default, default);
        }

        public static CombatViewCommandData Move(EntityId unit, MovementPath path, MovementPreviewContext context)
        {
            CombatViewInputGuard.RequireEntity(unit, nameof(unit));
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (context == null) throw new ArgumentNullException(nameof(context));
            CombatViewInputGuard.RequireTurnIdentity(context.BattleInstanceId, context.ControllerTurnSequence);
            return new CombatViewCommandData(CombatViewCommandKind.Move,
                unit, default, default, default, path, context,
                expectedBattleInstanceId: context.BattleInstanceId, expectedControllerTurnSequence: context.ControllerTurnSequence);
        }

        public static CombatViewCommandData Attack(EntityId attacker, AttackAim aim,
            long expectedBattleInstanceId, long expectedControllerTurnSequence, AttackSweepSide? sweepSide = null)
        {
            CombatViewInputGuard.RequireEntity(attacker, nameof(attacker));
            CombatViewInputGuard.RequireAim(aim);
            CombatViewInputGuard.RequireTurnIdentity(expectedBattleInstanceId, expectedControllerTurnSequence);
            return new CombatViewCommandData(CombatViewCommandKind.Attack,
                attacker, default, default, aim, expectedBattleInstanceId: expectedBattleInstanceId,
                expectedControllerTurnSequence: expectedControllerTurnSequence, sweepSide: sweepSide);
        }

        public static CombatViewCommandData EndPlayerTurn(long expectedBattleInstanceId, long expectedControllerTurnSequence)
        {
            CombatViewInputGuard.RequireTurnIdentity(expectedBattleInstanceId, expectedControllerTurnSequence);
            return new CombatViewCommandData(CombatViewCommandKind.EndPlayerTurn,
                EntityId.Empty, default, default, default, expectedBattleInstanceId: expectedBattleInstanceId,
                expectedControllerTurnSequence: expectedControllerTurnSequence);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static CombatViewCommandData DevelopmentVictory(long battleInstanceId, long controllerTurnSequence)
        {
            CombatViewInputGuard.RequireTurnIdentity(battleInstanceId, controllerTurnSequence);
            return new CombatViewCommandData(CombatViewCommandKind.DevelopmentVictory, EntityId.Empty,
                default, default, default, expectedBattleInstanceId: battleInstanceId,
                expectedControllerTurnSequence: controllerTurnSequence);
        }
#endif

        public static CombatViewCommandData UndoMove(EntityId unit, long expectedBattleInstanceId,
            long expectedControllerTurnSequence, int expectedMoveCommandNumber)
        {
            CombatViewInputGuard.RequireEntity(unit, nameof(unit));
            CombatViewInputGuard.RequireTurnIdentity(expectedBattleInstanceId, expectedControllerTurnSequence);
            if (expectedMoveCommandNumber < 1) throw new ArgumentOutOfRangeException(nameof(expectedMoveCommandNumber));
            return new CombatViewCommandData(CombatViewCommandKind.UndoMove, unit, default, default, default,
                expectedBattleInstanceId: expectedBattleInstanceId, expectedControllerTurnSequence: expectedControllerTurnSequence,
                expectedMoveCommandNumber: expectedMoveCommandNumber);
        }

    }

    /// <summary>CombatViewBuffer가 번호를 붙여 보관하는 실행 명령입니다.</summary>
    public readonly struct CombatViewCommand
    {
        /// <summary>Buffer가 발급한 번호입니다. 1부터 커지며 다시 쓰이지 않습니다.</summary>
        public int Number { get; }
        public CombatViewCommandData Data { get; }

        internal CombatViewCommand(int number, CombatViewCommandData data)
        {
            if (number < 1)
                throw new ArgumentOutOfRangeException(nameof(number));
            if (data.Kind == CombatViewCommandKind.None)
                throw new ArgumentException("명령 종류가 비어 있습니다. 정적 생성 메서드로 만든 값이 필요합니다.", nameof(data));

            Number = number;
            Data = data;
        }
    }

    /// <summary>명령과 미리보기 값의 형식을 검사합니다. 규칙상 가능한지는 검사하지 않습니다.</summary>
    internal static class CombatViewInputGuard
    {
        internal static void RequireTurnIdentity(long expectedBattleInstanceId, long expectedControllerTurnSequence)
        {
            if (expectedBattleInstanceId < 1) throw new ArgumentOutOfRangeException(nameof(expectedBattleInstanceId));
            if (expectedControllerTurnSequence < 1) throw new ArgumentOutOfRangeException(nameof(expectedControllerTurnSequence));
        }

        internal static void RequireEntity(EntityId entityId, string paramName)
        {
            if (entityId.IsEmpty)
                throw new ArgumentException("개체 ID가 필요합니다.", paramName);
        }

        internal static void RequireRotation(Rotation4 rotation)
        {
            if (!System.Enum.IsDefined(typeof(Rotation4), rotation))
                throw new ArgumentOutOfRangeException(nameof(rotation));
        }

        internal static void RequireAim(AttackAim aim)
        {
            if (aim.Kind != AttackAimKind.Cell && aim.Kind != AttackAimKind.Direction && aim.Kind != AttackAimKind.All)
                throw new ArgumentException("조준은 AttackAim.ForCell·ForDirection·ForAll로 만들어야 합니다.", nameof(aim));
        }
    }
}
