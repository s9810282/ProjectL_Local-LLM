namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Ordering
{
    /// <summary>
    /// 행동 하나 안에서 사건의 역할입니다(행동 단위 연출 순서 설계 AO2, 계획 TP-7). 분류는 <see cref="CombatActionRoles"/> 하나가 합니다.
    /// 행동 계획의 순서 표가 역할마다 언제 시작할지를 정합니다(AO3·AO9).
    /// </summary>
    internal enum CombatEventRole : byte
    {
        /// <summary>역할을 나누지 않는 구간입니다(그 행동은 기본 계획만 씀).</summary>
        None = 0,

        /// <summary>동작: 행동 시작 사건(공격 등)입니다.</summary>
        Action,

        /// <summary>명중: 출처 후속 중 맞은 대상의 피해·사망·재구성입니다.</summary>
        Hit,

        /// <summary>명중 부속: 출처 후속 중 맞은 대상의 그 밖 사건(걸린 상태·특성 발동·보호막 등)입니다.</summary>
        HitSide,

        /// <summary>공격자 자신의 출처 후속(넉백 발동·자기 버프·자기 이동 등)입니다.</summary>
        AttackerSide,

        /// <summary>밀림: 출처 후속 중 맞은 대상의 이동입니다.</summary>
        Push,

        /// <summary>반사: 가시 심장 반사 연쇄(<see cref="CombatReflectionChains"/>)입니다.</summary>
        Reflection,

        /// <summary>연쇄: 원인을 Core 사실로 아는 그 밖의 일(지금은 추가 공격 시작)입니다. 1단계는 기본 계획 규칙을 따릅니다.</summary>
        Chain,

        /// <summary>정산: 행동 끝의 정리 사실(영혼·결과)입니다.</summary>
        Settle,

        /// <summary>모름: 위에 들지 않는 사건입니다. 지금 규칙(기본 계획)을 따릅니다.</summary>
        Unknown,
    }

    /// <summary>역할의 화면 이름입니다(추적 기록·인스펙터). 순서는 열거 순서와 같습니다.</summary>
    internal static class CombatEventRoleNames
    {
        internal static string Of(CombatEventRole role) => role switch
        {
            CombatEventRole.None => null,
            CombatEventRole.Action => "동작",
            CombatEventRole.Hit => "명중",
            CombatEventRole.HitSide => "명중 부속",
            CombatEventRole.AttackerSide => "공격자 부속",
            CombatEventRole.Push => "밀림",
            CombatEventRole.Reflection => "반사",
            CombatEventRole.Chain => "연쇄",
            CombatEventRole.Settle => "정산",
            CombatEventRole.Unknown => "모름",
            _ => role.ToString(),
        };
    }
}
