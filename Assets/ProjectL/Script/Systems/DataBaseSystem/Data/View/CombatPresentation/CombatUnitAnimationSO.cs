using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation
{
    /// <summary>
    /// 유닛의 전투 사건 클립 묶음 입력입니다(클립 설계 AC1, 클립 칸 다시 짜기 설계 CS1). 외형 표(<c>UnitVisualData</c>)가 참조하고 여러 유닛이 공유할 수 있습니다.
    /// 칸(공격·피격)마다 동작 하나 = 앞 단계(공격만) + 본 단계(몸 + 탑승물 + 부속) + 뒤 단계 + 이벤트 줄 목록([Event1, 0, 0]은 적지 않아도 맨 앞) + 재생 배율 + 전환 블렌드입니다.
    /// 클립마다 시작·끝을 하나씩 찍고, 본 단계 몸 클립에만 첫 이벤트와 필요할 때 중간 시점 2~5를 더합니다. 클립은 모델 자식의 Transform만 움직입니다.
    /// 스킬·특성 전용 공격 동작과 죽음의 손 쓸기 방향별 공격 동작은 특수 공격 줄(<c>specialAttacks</c>)입니다(특수 공격 동작 설계 SA1, 쓸기 방향 공격 설계 SS1).
    /// </summary>
    [CreateAssetMenu(fileName = "CombatUnitAnimation", menuName = "ProjectL/Database/View/Combat Unit Animation")]
    internal sealed class CombatUnitAnimationSO : ScriptableObject
    {
        [Header("공격 — Events 기본 [Event1, 0, 0] = 공격 애니메이션 임팩트 타이밍")]
        [Tooltip("공격 동작입니다. 공격 표시가 있는 유닛은 본 단계 몸 클립이 필수입니다(코드 모션 공격은 없음). 넣을 수 있는 공격 표시 종류는 외형 표 검사(CombatUnitAnimationRules)가 정합니다. "
            + "이벤트 목록([Event1, 0, 0]은 적지 않아도 맨 앞에 있음): 원거리 = 줄마다 한 발(지점 = 발사 지점, 지연 0), 근접 = 줄마다 맞는 순간(지연 = 이벤트 뒤 맞기까지의 초, 지점은 쓰지 않음).")]
        [SerializeField] private CombatClipMotionInput attack = new();
        [Tooltip("공격 동작(앞 단계가 있으면 앞 단계부터)을 언제 시작하는지입니다. AfterLead = 선행 구간(이 공격 결과의 발동·휩쓸기처럼 공격 사건 앞에 오는 사건)이 끝나고 공격 사건이 시작할 때(기본), "
            + "WithLead = 선행 구간 사건 중 연출이 처음 시작되는 순간 + 지연. 선행 구간이 없는 공격은 둘 다 바로 시작합니다.")]
        [SerializeField] private CombatAttackMotionStart motionStart;
        [Tooltip("WithLead일 때 선행 연출 시작 기준의 공격 동작 시작 초입니다. 0 = 동시 시작, 양수 = 그만큼 늦게, "
            + "음수 = 그만큼 먼저 시작하고 선행 구간의 첫 사건 연출(발동 글자·끌려옴·휩쓸기 걸음 등)과 그 뒤 사건이 그 초만큼 기다립니다(재생 전체가 그만큼 길어짐).")]
        [SerializeField] private float motionStartDelay;

        [Header("피격 — Events 기본 [Event1, 0, 0] = 피격 타이밍")]
        [Tooltip("피격 동작입니다. 본 단계 몸 클립을 비우면 피격은 코드 반응만 씁니다. 앞 단계는 두지 않습니다. 이벤트 목록은 타이밍 표시 자리입니다([Event1, 0, 0]은 적지 않아도 맨 앞에 있음, 지연 0, 지점은 쓰지 않음 — 맞기 전 예열 동작 등을 위해 남김). 큐 시점은 클립 표식만 있으면 됩니다.")]
        [SerializeField] private CombatClipMotionInput hit = new();

        [Header("특수 공격 — 스킬·특성·죽음의 손 쓸기 방향 전용 동작(줄 없으면 일반 공격)")]
        [Tooltip("조건(스킬 키 / 특성 키 / 쓸기 방향)이 맞는 공격은 공격 칸 대신 이 줄의 동작을 씁니다(특수 공격 동작 설계 SA1, 쓸기 방향 공격 설계 SS1). 줄이 없는 조건은 공격 칸 그대로입니다. "
            + "공격 칸이 있어야 하고, 조건마다 한 줄입니다. 시작 기준(motionStart)은 공격 칸에만 있습니다 — 특수 줄 자신은 AfterLead이고, 쓸기 줄은 공격 사건이라 공격 칸의 시작 기준으로 시작합니다. "
            + "소리 칸은 없습니다(스킬 공격·쓸기 공격은 공격 소리 줄을 이 클립에 맞춰 냄, 특성 추가 공격은 지금처럼 소리 없음).")]
        [SerializeField] private CombatSpecialAttackMotionInput[] specialAttacks = Array.Empty<CombatSpecialAttackMotionInput>();

        [Header("패턴 동작 — 공격·피격이 아닌 동작(발구르기 등, 줄 없으면 동작 없이 진행)")]
        [Tooltip("맞는 대상이 없는 전투 동작입니다(2026-11-21). 동작 열쇠마다 한 줄이고, 동작은 공격 칸과 같은 모양입니다(부속 클립 = 무기 등). "
            + "그 동작을 쓰는 사건이 동작을 재생하고, 첫 이벤트(Event1 + 지연)를 그 동작의 순간으로 씁니다(Stage1Stomp = 발이 땅에 닿는 순간 → 발구르기 큐·소리·잔해 낙하, "
            + "TailSweep = 꼬리가 대상에 닿는 순간 → 대상들의 피격·밀림 시작·휩쓸기 큐·소리, "
            + "TailShatter = 꼬리가 땅에 박히는 순간 → 그 줄 지연 뒤 중앙 칸 이펙트·불길 칸 이펙트·소리, 이어서 꼬리 모델이 솟아 뚫음, "
            + "TailRetract = 꼬리 모델이 역재생하며 다 들어간 뒤 재생하는 보스 회수 동작 — 이벤트 줄은 순간으로 쓰지 않음). "
            + "줄이 없으면 그 사건은 동작 없이 바로 진행합니다. 공격·피격 칸과 상관없이 둘 수 있습니다.")]
        [SerializeField] private CombatUnitMotionInput[] motions = Array.Empty<CombatUnitMotionInput>();

        [Header("상태 동작 — 그 상태 동안의 Idle·피격(줄 없으면 보통 Idle·보통 피격)")]
        [Tooltip("상태가 켜진 동안 바닥 Idle을 그 줄의 반복 클립으로 바꾸고, 맞으면 그 줄의 피격 동작을 씁니다(꼬리 보스 View 설계 TB23). 상태마다 한 줄입니다. "
            + "TailExposed = 2장 꼬리 보스가 꼬리를 땅에 넣은 동안(분쇄 시작 ~ 회수 때 꼬리가 다 들어간 순간). 공격·피격·패턴 동작은 그대로 위에 얹히고 끝나면 이 Idle로 돌아갑니다.")]
        [SerializeField] private CombatUnitStanceInput[] stances = Array.Empty<CombatUnitStanceInput>();

        // 옛 시작 모드 칸입니다(0 기본 / 1 지정 Kind / 2 휩쓸기). 시작 기준으로 옮기는 도구(CombatClipSlotMigration 단계 3)만 읽고 DB는 읽지 않습니다(계획 TP-3).
        // 도구가 옮긴 뒤 0으로 비우고, 다음 Phase에 지웁니다.
        [SerializeField, HideInInspector] private int attackAnimationStartMode;
        [SerializeField, HideInInspector] private float attackAnimationStartDelaySeconds;

        /// <summary>
        /// 스킬 특수 줄이 하나라도 있는지입니다. 값을 만들지 않고 입력만 봅니다(클립 이벤트 읽기·곡선 검사 없음). 전투 조립 때 스킬 줄을 검사할 묶음만 고를 때 씁니다(검토 L4).
        /// </summary>
        internal bool HasSkillRows
        {
            get
            {
                for (int i = 0; specialAttacks != null && i < specialAttacks.Length; i++)
                    if (specialAttacks[i] != null && specialAttacks[i].IsSkill) return true;
                return false;
            }
        }

        /// <summary>입력을 검사하고 매번 새 불변 값을 만듭니다(DB 규칙 P2).</summary>
        internal CombatUnitAnimationData CreateData()
        {
            RequireMigrated();
            string startError = CombatClipAttackData.FindStartError(motionStart, motionStartDelay);
            if (startError != null)
                throw Invalid(startError);
            CombatClipMotion attackMotion;
            CombatClipMotion hitMotion;
            try
            {
                attackMotion = (attack ?? throw new InvalidOperationException("공격 칸이 없습니다")).ToData(nameof(attack), allowsPre: true);
                hitMotion = (hit ?? throw new InvalidOperationException("피격 칸이 없습니다")).ToData(nameof(hit), allowsPre: false);
            }
            catch (InvalidOperationException error)
            {
                throw Invalid(error.Message, error);
            }
            if (motionStart == CombatAttackMotionStart.WithLead && attackMotion == null)
                throw Invalid("motionStart — WithLead는 공격 본 단계 몸 클립이 있어야 합니다");
            CombatUnitMotionData[] patternMotions = ReadMotions();
            CombatUnitStanceData[] stanceRows = ReadStances();
            if (attackMotion == null && hitMotion == null && patternMotions.Length == 0 && stanceRows.Length == 0)
                throw Invalid("공격·피격 클립과 패턴·상태 동작이 모두 비어 있습니다(빈 묶음은 연결하지 않습니다)");
            CombatSpecialAttackData[] specials = ReadSpecialAttacks();
            if (specials.Length > 0 && attackMotion == null)
                throw Invalid("specialAttacks — 특수 공격 줄은 공격 칸(attack)의 본 단계 몸 클립이 있을 때만 둡니다(줄이 없는 공격이 돌아갈 일반 공격이 필요함)");
            try
            {
                return new CombatUnitAnimationData(
                    attackMotion != null ? new CombatClipAttackData(attackMotion, motionStart, motionStartDelay) : null, hitMotion, specials,
                    patternMotions, stanceRows);
            }
            catch (ArgumentException error)
            {
                throw Invalid(error.Message, error);
            }
        }

        // 특수 공격 줄을 읽습니다(계획 TP-2). 빈 칸·조건·키·동작 규칙은 줄 입력이, 같은 조건 두 줄은 값 생성자가 봅니다.
        private CombatSpecialAttackData[] ReadSpecialAttacks()
        {
            if (specialAttacks == null || specialAttacks.Length == 0)
                return Array.Empty<CombatSpecialAttackData>();
            var rows = new CombatSpecialAttackData[specialAttacks.Length];
            for (int i = 0; i < specialAttacks.Length; i++)
            {
                string field = $"{nameof(specialAttacks)}[{i}]";
                try
                {
                    rows[i] = (specialAttacks[i] ?? throw new InvalidOperationException($"{field} — 빈 줄입니다")).ToData(field);
                }
                catch (InvalidOperationException error)
                {
                    throw Invalid(error.Message, error);
                }
            }
            return rows;
        }

        // 패턴 동작 줄을 읽습니다. 빈 칸·열쇠·동작 규칙은 줄 입력이, 같은 열쇠 두 줄은 값 생성자가 봅니다.
        private CombatUnitMotionData[] ReadMotions()
        {
            if (motions == null || motions.Length == 0)
                return Array.Empty<CombatUnitMotionData>();
            var rows = new CombatUnitMotionData[motions.Length];
            for (int i = 0; i < motions.Length; i++)
            {
                string field = $"{nameof(motions)}[{i}]";
                try
                {
                    rows[i] = (motions[i] ?? throw new InvalidOperationException($"{field} — 빈 줄입니다")).ToData(field);
                }
                catch (InvalidOperationException error)
                {
                    throw Invalid(error.Message, error);
                }
            }
            return rows;
        }

        // 상태 동작 줄을 읽습니다(계획 TP-48). 빈 칸·열쇠·클립 규칙은 줄 입력이, 같은 열쇠 두 줄은 값 생성자가 봅니다.
        private CombatUnitStanceData[] ReadStances()
        {
            if (stances == null || stances.Length == 0)
                return Array.Empty<CombatUnitStanceData>();
            var rows = new CombatUnitStanceData[stances.Length];
            for (int i = 0; i < stances.Length; i++)
            {
                string field = $"{nameof(stances)}[{i}]";
                try
                {
                    rows[i] = (stances[i] ?? throw new InvalidOperationException($"{field} — 빈 줄입니다")).ToData(field);
                }
                catch (InvalidOperationException error)
                {
                    throw Invalid(error.Message, error);
                }
            }
            return rows;
        }

        // 옛 시작 모드 칸에만 값이 남아 있으면(옮기기 도구 단계 3을 아직 돌리지 않음) 조용히 기본 기준으로 두지 않고 멈춥니다(설계 CS9).
        private void RequireMigrated()
        {
            if (attackAnimationStartMode != 0)
                throw Invalid($"옛 시작 모드 칸(attackAnimationStartMode = {attackAnimationStartMode})에 값이 남아 있습니다. "
                    + "메뉴 ProjectL > Combat > 클립 칸 옮기기 (3) 시작 기준을 실행하세요");
        }

        private InvalidOperationException Invalid(string reason, Exception inner = null)
            => new($"[CombatUnitAnimationSO] 클립 묶음 값이 잘못되었습니다: {reason}, Asset: {name}", inner);
    }
}
