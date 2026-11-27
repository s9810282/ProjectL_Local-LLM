using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Attack
{
    /// <summary>
    /// 공격 재생(<see cref="CombatAttackPlayback"/>)이 공격 종류 전략(<see cref="CombatAttackStyle"/>)에 내주는 맥락입니다(View 3라운드 W8).
    /// 전략은 이것으로만 출처 발사(투사체 진행)와 접촉 계산을 씁니다. 공격 재생이 명시적으로 구현합니다.
    /// 코드 모션 멤버(공격 자세·곡사 무기·모션 수명·쓸 수 없음)는 코드 모션과 함께 걷었습니다(포효 설계 RA8).
    /// </summary>
    /// <remarks>Gate·투사체·Tick·취소의 수명과 접촉 진행률 계산은 공격 재생에 남습니다. 전략은 "그 종류가 무엇을 어디로 쏘고 언제 맞나"만 정합니다.</remarks>
    internal interface ICombatAttackStyleContext
    {
        /// <summary>출처 발사 곡사 한 발입니다(<see cref="CombatProjectileFlights.FireArc"/>). 완급 곡선은 공격 표시 값이 줍니다.</summary>
        ICombatShot FireArc(GameObject prefab, Vector3 from, Vector3 to, float duration, float height, Vector3 up, Vector3 spin,
            CombatProjectileEasing easing, Action hit, Action arrived, int version, CombatArcRotationMode rotationMode);

        /// <summary>
        /// 출처 발사 직선 한 발입니다(<see cref="CombatProjectileFlights.FireLinear"/>). 경로 위 접촉 순간(진행률 오름차순)마다 그 콜백을 부릅니다.
        /// 완급 곡선은 공격 표시 값이 줍니다.
        /// </summary>
        ICombatShot FireLinear(GameObject prefab, Vector3 from, Vector3 to, float speed, Vector3 up,
            CombatProjectileEasing easing, IReadOnlyList<(float Time, Action Reached)> contacts, Action arrived, int version);

        /// <summary>출처 발사 꺾인 직선 한 발입니다(<see cref="CombatProjectileFlights.FirePath"/>, 전투 스킬 View 설계 SK3).</summary>
        ICombatShot FirePath(CombatSpecialAttackKey? special, CombatShotRoute route, GameObject prefab, float speed, Vector3 up,
            CombatProjectileEasing easing, IReadOnlyList<(float Time, Action Reached)> contacts, Action arrived, int version);

        /// <summary>출처 발사의 맞음입니다: 발사 때 정해진 접촉 자리에 접촉 이펙트를 낸 뒤 <paramref name="hit"/>을 부릅니다.</summary>
        Action ImpactThen(CombatAttackPresentationData settings, Action hit, CombatProjectileContact contact);

        /// <summary>
        /// 직선 탄 하나의 접촉 목록입니다(설계 H6, 관통·죽음의 손 View 설계 §3.1). 진행률 오름차순이고 늘 하나 이상입니다(규칙 원본 <see cref="CombatProjectileContacts.Collect"/>).
        /// </summary>
        IReadOnlyList<CombatShotContact> CollectContacts(CombatAttackShape shape, Vector3 from, Vector3 to, FieldGridMapper mapper);

        /// <summary>
        /// 직선 탄 하나가 대상 하나의 몸에 처음 닿는 진행률입니다(범위 부채꼴, 특수 공격 동작 계획 TP-13). 규칙은 <see cref="CollectContacts"/>의 대상 하나와 같습니다
        /// (몸 조회 실패 = 종점 도착, 몸·궤적 미교차 = 그 칸 투영).
        /// </summary>
        float ContactProgress(CombatAttackShape shape, EntityId target, CellCoord cell, Vector3 from, Vector3 to, FieldGridMapper mapper);
    }
}
