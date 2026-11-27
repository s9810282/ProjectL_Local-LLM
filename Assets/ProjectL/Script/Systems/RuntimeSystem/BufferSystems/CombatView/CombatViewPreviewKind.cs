namespace ProjectL.Systems.RuntimeSystem.BufferSystems.CombatView
{
    /// <summary>View가 CombatViewBuffer에 기록하는 미리보기 요청의 종류입니다.</summary>
    public enum CombatViewPreviewKind
    {
        /// <summary>기본값입니다. 보관되는 요청에는 쓰이지 않습니다.</summary>
        None = 0,
        /// <summary>메인 캐릭터를 그 칸·방향에 배치할 수 있는지.</summary>
        MainCharacterPlacement = 1,
        /// <summary>유닛을 그 칸·방향에 배치할 수 있는지.</summary>
        UnitPlacement = 2,
        /// <summary>유닛의 이동 가능 범위.</summary>
        MoveRange = 3,
        /// <summary>유닛을 그 칸으로 옮겼을 때의 예상 결과.</summary>
        Move = 4,
        /// <summary>유닛의 공격 가능 범위.</summary>
        AttackRange = 5,
        /// <summary>그 조준으로 공격했을 때의 예상 결과.</summary>
        Attack = 6,
        /// <summary>필드 유닛 하나의 공격 범위 칸 조회. 차례·국면과 무관하고 지형은 플레이어 시점입니다(호버 공격 범위 설계 UR2).</summary>
        UnitAttackRange = 8,
        /// <summary>현재 진영·예산·행동 사용 상태에 따른 일반 행동 가능 여부.</summary>
        ActionAvailability = 9,
        /// <summary>보스가 지금 포효하면 어떻게 되는지의 예고(범위 칸·넉백). 지형은 플레이어 시점입니다(포효 예고 설계 RF2).</summary>
        RoarForecast = 10,
        SkillAvailability = 11,
        SkillSelection = 12,
        SkillForecast = 13,
        /// <summary>자격 아군 모두의 일반 행동 가능 여부를 한 번에 묻습니다(행위자 없음, 새 SSOT 설계 SN2).</summary>
        ActionAvailabilities = 14,
        PlatformForecast = 15,
        /// <summary>그 경로로 이동했다고 보고(공개 시점) 그 자리에서의 공격 가능 범위. 응답에 이동 견적·승인 문맥도 함께 옵니다(고스트 공격 설계 GA1).</summary>
        MoveAttackRange = 16,
        /// <summary>그 경로로 이동했다고 보고(공개 시점) 그 조준으로 공격했을 때의 예상 결과. 응답에 이동 견적·승인 문맥도 함께 옵니다(고스트 공격 설계 GA1).</summary>
        MoveAttack = 17,
        /// <summary>지금 예약된 1장 보스 패턴(음파·포효)이 지금 상태에서 어디까지 닿는지(보스 아래 줄부터, 벽·잔해에서 멈춤) 예보합니다. 행위자 없음(음파 예고 끊기 설계 WB2·WR3).</summary>
        Stage1BossForecast = 18
    }
}
