using System;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Commands.Traits;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots.Traits;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Assist
{
    /// <summary>
    /// 1장 보스 음파·포효 경고 칸 호버 설명에 넣을 값입니다(1장 보스 패턴 View 설계 SW7, 계획 Td.1). 수치는 그 보스의 Core 전투 특성 설정
    /// (<c>CombatStateData.TraitSettings.For(보스)</c>)에서 그대로 읽고, View가 규칙을 베끼지 않습니다.
    /// </summary>
    internal sealed class CombatStage1BossHoverFact
    {
        private readonly TraitSettingsSet _settings;

        internal CombatStage1BossHoverFact(TraitSettingsSet settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>음파 피해입니다(<see cref="SoundWaveTraitSpec.Damage"/>).</summary>
        internal int WaveDamage => Wave.Damage;

        /// <summary>음파가 미는 칸 수입니다(<see cref="SoundWaveTraitSpec.DistanceCells"/>).</summary>
        internal int WaveDistanceCells => Wave.DistanceCells;

        /// <summary>포효가 미는 칸 수입니다. Core 포효(<c>Stage1Roar</c>)와 같이 보스의 넉백 특성 거리이고, 넉백 특성이 없으면 0입니다.</summary>
        internal int RoarDistanceCells => _settings.TryGet(out KnockbackTraitSpec push) ? push.DistanceCells : 0;

        // Core는 음파 특성을 가진 보스만 음파를 예약합니다. 예약이 있는데 특성이 없으면 계약 오류입니다.
        private SoundWaveTraitSpec Wave => _settings.TryGet(out SoundWaveTraitSpec wave)
            ? wave
            : throw new InvalidOperationException("[CombatStage1BossHoverFact] 음파 예약의 보스에 음파 특성 설정이 없습니다(Core 계약).");
    }
}
