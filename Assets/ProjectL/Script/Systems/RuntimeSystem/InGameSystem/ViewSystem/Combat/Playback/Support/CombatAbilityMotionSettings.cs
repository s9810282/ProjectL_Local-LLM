using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.CombatPresentationSettings.Item;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Playback.Support
{
    /// <summary>
    /// 소환 등장 동작의 시간·깊이·회전 값입니다(보스 활성화 설계 D6b). 원본은 View DB 설정 표(<see cref="CombatPresentationSettingsData"/>)이며,
    /// 값 조건은 그 설정의 조건 함수 한 곳을 씁니다(연출 조립 설계 §9 I-5). 소환·증원·진입 상승이 씁니다.
    /// 옛 포효 커짐·작아짐 값은 걷었습니다(포효 설계 RA5 — 포효는 보스 공격 클립으로 칩니다). 이름은 고칠 곳을 늘리지 않으려고 그대로 둡니다(설계 P2).
    /// </summary>
    internal sealed class CombatAbilityMotionSettings
    {
        /// <summary>모든 동작이 바로 끝나는 값입니다. 지금 쓰는 곳은 없습니다(운영은 <see cref="From"/>).</summary>
        internal static CombatAbilityMotionSettings Instant { get; } = new(0f, 0f, 0f, 0f);

        internal CombatAbilityMotionSettings(float summonRiseDelaySeconds, float summonRiseSeconds, float summonRiseDepth, float summonRiseTurns,
            IReadOnlyList<CombatChapterSpawnEffect> chapterSpawnEffects = null)
        {
            CombatPresentationSettingsData.ValidateSeconds(summonRiseDelaySeconds, nameof(summonRiseDelaySeconds));
            CombatPresentationSettingsData.ValidateSeconds(summonRiseSeconds, nameof(summonRiseSeconds));
            CombatPresentationSettingsData.ValidateRiseDepth(summonRiseDepth, nameof(summonRiseDepth));
            CombatPresentationSettingsData.ValidateRiseTurns(summonRiseTurns, nameof(summonRiseTurns));

            SummonRiseDelaySeconds = summonRiseDelaySeconds;
            SummonRiseSeconds = summonRiseSeconds;
            SummonRiseDepth = summonRiseDepth;
            SummonRiseTurns = summonRiseTurns;
            ChapterSpawnEffects = chapterSpawnEffects ?? Array.Empty<CombatChapterSpawnEffect>();
        }

        /// <summary>View DB 설정 표의 값으로 만듭니다(연출 조립 설계 §9 I-5).</summary>
        internal static CombatAbilityMotionSettings From(CombatPresentationSettingsData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            return new CombatAbilityMotionSettings(settings.SummonRiseDelaySeconds, settings.SummonRiseSeconds,
                settings.SummonRiseDepth, settings.SummonRiseTurns, settings.ChapterSpawnEffects);
        }

        /// <summary>소환 칸을 강조한 뒤 올라오기 시작할 때까지 바닥 아래에서 기다리는 시간입니다.</summary>
        internal float SummonRiseDelaySeconds { get; }

        /// <summary>바닥 아래에서 제자리까지 올라오는 시간입니다.</summary>
        internal float SummonRiseSeconds { get; }

        /// <summary>올라오기 시작하는 깊이입니다(월드 단위, 필드 위쪽 방향의 반대).</summary>
        internal float SummonRiseDepth { get; }

        /// <summary>올라오는 동안 위쪽 축(Y)으로 도는 바퀴 수입니다.</summary>
        internal float SummonRiseTurns { get; }

        /// <summary>챕터(맵 키)별 소환 이펙트 줄입니다(설정 표 원본). 이번 전투 줄 고르기는 <see cref="CombatChapterSpawnEffects"/>가 합니다.</summary>
        internal IReadOnlyList<CombatChapterSpawnEffect> ChapterSpawnEffects { get; }
    }
}
