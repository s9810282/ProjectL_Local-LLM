namespace ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum
{
    public enum EffectType
    {
        Empty,
        TestFire,
        Boom = 2,
        GunFire = 3,
        Hit = 4,
        Cure = 5,

        Stage1Boss1,

        Execution,
        DefensiceShield,
        ForcedMovement,
        Knock,
        Sacrifice,
        Targeting,

        Buff,
        DeBuff,

        FallingRocks,
        Smoke,
        ArrowBoom,

        // 작은 크기 복사본입니다(작렬 View 계획 §4.5, 프리팹 루트 0.5배·파티클 크기 방식 Hierarchy). 에셋이 정수로 저장하므로 끝에만 더합니다.
        BoomSmall = 18,
        FallingRocksSmall = 19,

        // 자폭 이펙트입니다(자폭 깜빡임 설계 SD8). 에셋은 번호로 저장되므로 새 값은 맨 끝에 번호를 적어 붙입니다(중간에 끼우면 뒤 값을 쓰는 모든 큐·표 항목이 바뀜).
        SelfDestruction = 20,

        // 스테이지 노드 파괴 효과. 기존 직렬화 키는 변경하지 않는다.
        StageNodeBreakCombat = 21,
        StageNodeBreakBoss = 22,
        StageNodeBreakMainCharacter = 23,
        StageNodeBreakMainSkill = 24,
        StageNodeBreakRecruitment = 25,
        StageNodeBreakRandomEvent = 26,
        StageNodeBreakRecovery = 27,
        StageNodeBreakSupportingCharacter = 28,

        MagmaCannon = 29,
        Bleeding = 30,
        Burn = 31,
        WhiteFlame = 32,
        DefaultBlue = 33,
        DefaultRed = 34,
        Fumarole = 35,
        LavaEruption = 36,
        Lightning = 37,
        Meteorite = 38,
        SandHell = 39,
        Tornado = 40,
        SmallSmoke = 41,
        Train = 42,
        Chain = 43,
        Stage1Spawn = 44,
        Stage2Spawn = 45,
        SkullEyeFire = 46,

        // 하얀 불꽃(WhiteFlame)을 그대로 복사해 머티리얼 색만 바꾼 불꽃입니다(2026-11-20 전투 View). 에셋이 번호로 저장하므로 끝에만 더합니다.
        BlackFlame = 47,
        RedFlame = 48,

        // 1장 보스 확성기 음파(민형님 SoundWindEffect.prefab, 2026-11-22 전투 View 등록). 에셋이 번호로 저장하므로 끝에만 더합니다.
        SoundWind = 49,

        // 타워 연기(민형님 TowerSmokeEffect.prefab, 2026-11-22 등록). 에셋이 번호로 저장하므로 끝에만 더합니다.
        TowerSmoke = 50,

        // 칸 선택 화살표(민형님 SelectTileArrow.prefab, 2026-11-23 전투 View 등록 — 이동 드래그 SelectArrow 모드). 에셋이 번호로 저장하므로 끝에만 더합니다.
        SelectTileArrow = 51,

        // 근접 공격 베기(민형님 MeleeAttack.prefab, 2026-11-23 전투 View 등록 — 근접 공격 표시 큐에서 무기 끝 지점에 붙여 냄, 끝 = Seconds). 에셋이 번호로 저장하므로 끝에만 더합니다.
        MeleeAttack = 52,

        // 2장 꼬리 보스 지형 분쇄의 중앙 칸 분출(Stage2BossTailEruption.prefab, 2026-11-23 전투 View 등록 — TailBossVisual shatterCues, 꼬리 보스 View 설계 TB16). 에셋이 번호로 저장하므로 끝에만 더합니다.
        Stage2BossTailEruption = 53,

        // 적 본진(Structure_Headquarters) 파괴(민형님 EnemyNexusBurst.prefab, 2026-11-24 전투 View 등록 — 본진 외형의 structureDestroyedCues에서 파괴 순간에 냄). 에셋이 번호로 저장하므로 끝에만 더합니다.
        EnemyNexusBurst = 54,
        WhiteFlameStatus = 55

    }

}
