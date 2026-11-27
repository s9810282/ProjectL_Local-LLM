using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ProjectL.Systems.RuntimeSystem.Common.Descriptions;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Descriptions.BossPatterns
{
    /// <summary>
    /// 특성이 아닌 보스 패턴마다 설명 틀에 쓸 수 있는 토큰과 Core 패턴 사실 읽기의 원본입니다(보스 패턴 정보창 설계 BI3).
    /// View가 아는 패턴 키는 이 표에 줄이 있는 키이고(계획 TP-13), 그 키마다 외형 표 줄이 있어야 합니다. 정보창에서 숨길지는 데이터(외형 줄의 숨김 칸)가 정합니다(설계 Q-BI11).
    /// 특성 토큰 표(<c>TraitDescriptionBindings</c>)와 같은 꼴입니다.
    /// </summary>
    /// <remarks>
    /// 토큰은 공통 계약 <see cref="IBossPatternFacts"/>로 받고, 실제 형식이 다르면 예외를 냅니다. 2장 꼬리 보스(10·20)와 1장 음파 보스(30·40·50)가
    /// 같은 표를 씁니다. Core가 새 키를 더하면 여기 줄과 외형 표 줄을 함께 더합니다.
    /// </remarks>
    internal static class BossPatternDescriptionBindings
    {
        private static readonly IReadOnlyDictionary<BossPatternKey, Row> Entries =
            new ReadOnlyDictionary<BossPatternKey, Row>(new Dictionary<BossPatternKey, Row>
            {
                [BossPatternKey.TerrainShatter] = new(
                    FriendlyFire<TerrainShatterPatternFacts>(value => value.FriendlyFire),
                    TraitKey.None,
                    DescriptionToken<IBossPatternFacts>.From<TerrainShatterPatternFacts>("중심피해", value => value.CenterDamage),
                    DescriptionToken<IBossPatternFacts>.From<TerrainShatterPatternFacts>("불길피해", value => value.SurroundingFireDamage)),
                [BossPatternKey.TailSweep] = new(
                    FriendlyFire<TailSweepPatternFacts>(value => value.FriendlyFire),
                    TraitKey.None,
                    DescriptionToken<IBossPatternFacts>.From<TailSweepPatternFacts>("피해", value => value.Damage),
                    DescriptionToken<IBossPatternFacts>.From<TailSweepPatternFacts>("반경", value => value.Radius),
                    DescriptionToken<IBossPatternFacts>.From<TailSweepPatternFacts>("밀림거리", value => value.PushDistance)),
                // 음파 패턴 줄을 보이면 같은 내용의 음파 특성 줄은 숨깁니다(Core → View 인계 "Rendering the Stage 1 pattern entries", 설계 P3).
                [BossPatternKey.SoundWave] = new(
                    null,
                    TraitKey.SoundWave,
                    DescriptionToken<IBossPatternFacts>.From<SoundWavePatternFacts>("피해", value => value.Damage),
                    DescriptionToken<IBossPatternFacts>.From<SoundWavePatternFacts>("밀림거리", value => value.PushDistance),
                    DescriptionToken<IBossPatternFacts>.From<SoundWavePatternFacts>("열수", value => value.NormalColumnLimit),
                    DescriptionToken<IBossPatternFacts>.From<SoundWavePatternFacts>("저체력열수", value => value.LowHealthColumnLimit),
                    DescriptionToken<IBossPatternFacts>.From<SoundWavePatternFacts>("저체력비율", value => value.LowHealthPercent)),
                [BossPatternKey.Stage1Stomp] = new(
                    null,
                    TraitKey.None,
                    DescriptionToken<IBossPatternFacts>.From<Stage1StompPatternFacts>("잔해수", value => value.MaxDebrisCount),
                    DescriptionToken<IBossPatternFacts>.From<Stage1StompPatternFacts>("잔해내구", value => value.DebrisHitPoints)),
                // 피해·사거리는 지금 규칙의 값입니다(방어·보드 자르기 전). 아래쪽 밀림입니다.
                [BossPatternKey.Stage1Roar] = new(
                    null,
                    TraitKey.None,
                    DescriptionToken<IBossPatternFacts>.From<Stage1RoarPatternFacts>("피해", value => value.CurrentBaseDamage),
                    DescriptionToken<IBossPatternFacts>.From<Stage1RoarPatternFacts>("사거리", value => value.CurrentRange),
                    DescriptionToken<IBossPatternFacts>.From<Stage1RoarPatternFacts>("밀림거리", value => value.PushDistance)),
            });

        /// <summary>
        /// View가 아는 패턴 키입니다. 이 키마다 외형 표 줄이 있어야 합니다(설계 BI6). 정보창에 보일지는 그 외형 줄의 숨김 칸이 정합니다(설계 Q-BI11).
        /// </summary>
        internal static IEnumerable<BossPatternKey> Keys => Entries.Keys;

        internal static bool TryGet(BossPatternKey key, out Row row) => Entries.TryGetValue(key, out row);

        // 아군 피해 여부도 실제 형식이 다르면 토큰처럼 예외로 알립니다.
        private static Func<IBossPatternFacts, bool> FriendlyFire<TFacts>(Func<TFacts, bool> read) where TFacts : IBossPatternFacts =>
            facts => facts is TFacts typed
                ? read(typed)
                : throw new InvalidOperationException(
                    $"[BossPatternDescriptionBindings] 필요한 패턴 사실은 {typeof(TFacts).Name}이고 실제 사실은 {facts?.GetType().Name ?? "null"}입니다.");

        /// <summary>패턴 키 하나의 토큰·아군 피해 읽기·대신하는 특성입니다. 개체 값과 화면 수명은 보관하지 않습니다.</summary>
        internal sealed class Row
        {
            private readonly Func<IBossPatternFacts, bool> _friendlyFire;
            private readonly DescriptionToken<IBossPatternFacts>[] _tokens;

            internal Row(Func<IBossPatternFacts, bool> friendlyFire, TraitKey replacedTrait, params DescriptionToken<IBossPatternFacts>[] tokens)
            {
                _friendlyFire = friendlyFire;
                ReplacedTrait = replacedTrait;
                _tokens = (DescriptionToken<IBossPatternFacts>[])(tokens ?? throw new ArgumentNullException(nameof(tokens))).Clone();
            }

            /// <summary>이 패턴 줄을 보일 때 숨길 특성 키입니다. 없으면 <see cref="TraitKey.None"/>입니다.</summary>
            internal TraitKey ReplacedTrait { get; }

            /// <summary>이 패턴이 보스의 아군도 다치게 하는지입니다. 그런 값이 없는 패턴(1장)은 늘 거짓입니다.</summary>
            internal bool IsFriendlyFire(IBossPatternFacts facts) => _friendlyFire != null && _friendlyFire(facts);

            internal DescriptionTemplate<IBossPatternFacts> Prepare(string context, string text) => new(context, text, _tokens);
        }
    }
}
