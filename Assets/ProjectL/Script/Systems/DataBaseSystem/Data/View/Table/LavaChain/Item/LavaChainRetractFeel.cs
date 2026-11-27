using System;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item
{
    /// <summary>
    /// 용암 사슬 회수의 손맛입니다. 머리가 박히면 뻗은 채 멈춘 동안 팽팽한 사슬이 떨고(떨림),
    /// 청소기 선이 감기듯 점점 빨라지며 빨려 들어가고(진행 곡선), 그동안 사슬이 고리 하나하나 좌우로 출렁이고 튀어 오르며 꼬리 쪽이 크게 휘둘리고(채찍·달그락거림),
    /// 마지막 고리가 들어가는 순간 머리가 툭 튕깁니다(스냅). 회수 시간 자체는 <see cref="LavaChainVisualData.RetractSpeed"/>가 정합니다.
    /// </summary>
    internal sealed class LavaChainRetractFeel
    {
        // AnimationCurve는 바뀔 수 있는 참조 형식이라 만들 때 키를 복사해 감추고 Progress만 내줍니다.
        private readonly AnimationCurve _curve;

        /// <summary>좌우 출렁임의 최대 폭입니다(월드 단위, 꼬리 끝 기준). 0이면 좌우로 출렁이지 않습니다.</summary>
        public float WhipAmplitude { get; }

        /// <summary>출렁이는 사슬이 좌우 가운데를 지날 때 바닥에서 튀어 오르는 최대 높이입니다(월드 단위, 꼬리 끝 기준). 0이면 뜨지 않습니다.</summary>
        public float WhipLift { get; }

        /// <summary>처음 늘어놓은 사슬 길이 하나에 들어가는 물결 수입니다. 물결 하나가 고리 몇 개보다 짧아지지는 않습니다.</summary>
        public float WhipWaves { get; }

        /// <summary>물결이 꼬리에서 머리 쪽으로 흘러가는 빠르기입니다(초당 물결 수).</summary>
        public float WhipFrequency { get; }

        /// <summary>출렁임이 꼬리 쪽으로 갈수록 커지는 정도입니다(1 = 고르게 커짐, 클수록 끝만 크게 휘둘림).</summary>
        public float WhipTailBias { get; }

        /// <summary>출렁이는 동안 고리 하나하나가 줄 축을 따라 달그락거리며 도는 최대 각도입니다(도). 0이면 돌지 않습니다.</summary>
        public float LinkRattleDegrees { get; }

        /// <summary>고리가 달그락거리는 빠르기입니다(초당 횟수).</summary>
        public float LinkRattleFrequency { get; }

        /// <summary>머리가 박힌 뒤 뻗은 채 멈춘 동안 팽팽한 사슬이 좌우로 떠는 최대 폭입니다(월드 단위, 사슬 가운데 기준). 0이면 떨지 않습니다.</summary>
        public float TwangAmplitude { get; }

        /// <summary>떨림의 빠르기입니다(초당 횟수). 잔물결이 머리에서 꼬리 쪽으로 퍼집니다.</summary>
        public float TwangFrequency { get; }

        /// <summary>머리가 마지막 칸에 닿은 순간 진행 방향으로 더 파고드는 거리입니다(월드 단위, 보이는 자리만). 0이면 박히지 않습니다.</summary>
        public float ImpaleDepth { get; }

        /// <summary>닿은 뒤 <see cref="ImpaleDepth"/>까지 파고드는 시간입니다(초). 0이면 바로 박힙니다.</summary>
        public float ImpaleSeconds { get; }

        /// <summary>회수를 시작하며 박힌 머리가 빠져나오는 시간입니다(초). 0이면 바로 빠집니다.</summary>
        public float ImpaleReleaseSeconds { get; }

        /// <summary>마지막 고리가 들어갈 때 머리가 앞으로 튕기는 거리입니다(월드 단위). 0이면 튕기지 않습니다.</summary>
        public float SnapKickDistance { get; }

        /// <summary>튕겼다 제자리로 돌아오는 시간입니다(초).</summary>
        public float SnapKickSeconds { get; }

        /// <exception cref="InvalidOperationException">곡선이 비었거나 값이 범위를 벗어날 때입니다.</exception>
        internal LavaChainRetractFeel(AnimationCurve curve, float whipAmplitude, float whipLift, float whipWaves, float whipFrequency,
            float whipTailBias, float linkRattleDegrees, float linkRattleFrequency, float twangAmplitude, float twangFrequency,
            float impaleDepth, float impaleSeconds, float impaleReleaseSeconds, float snapKickDistance, float snapKickSeconds)
        {
            if (curve == null || curve.length < 2)
                throw new InvalidOperationException("[LavaChainRetractFeel] 회수 진행 곡선(retractCurve)에는 키가 둘 이상 있어야 합니다.");
            CombatPresentationValueRules.RequireNonNegative(whipAmplitude, nameof(whipAmplitude));
            CombatPresentationValueRules.RequireNonNegative(whipLift, nameof(whipLift));
            CombatPresentationValueRules.RequireNonNegative(whipWaves, nameof(whipWaves));
            CombatPresentationValueRules.RequireNonNegative(whipFrequency, nameof(whipFrequency));
            CombatPresentationValueRules.RequirePositive(whipTailBias, nameof(whipTailBias));
            CombatPresentationValueRules.RequireNonNegative(linkRattleDegrees, nameof(linkRattleDegrees));
            CombatPresentationValueRules.RequireNonNegative(linkRattleFrequency, nameof(linkRattleFrequency));
            CombatPresentationValueRules.RequireNonNegative(twangAmplitude, nameof(twangAmplitude));
            CombatPresentationValueRules.RequireNonNegative(twangFrequency, nameof(twangFrequency));
            CombatPresentationValueRules.RequireNonNegative(impaleDepth, nameof(impaleDepth));
            CombatPresentationValueRules.RequireNonNegative(impaleSeconds, nameof(impaleSeconds));
            CombatPresentationValueRules.RequireNonNegative(impaleReleaseSeconds, nameof(impaleReleaseSeconds));
            CombatPresentationValueRules.RequireNonNegative(snapKickDistance, nameof(snapKickDistance));
            CombatPresentationValueRules.RequirePositive(snapKickSeconds, nameof(snapKickSeconds));
            _curve = new AnimationCurve(curve.keys) { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };
            WhipAmplitude = whipAmplitude;
            WhipLift = whipLift;
            WhipWaves = whipWaves;
            WhipFrequency = whipFrequency;
            WhipTailBias = whipTailBias;
            LinkRattleDegrees = linkRattleDegrees;
            LinkRattleFrequency = linkRattleFrequency;
            TwangAmplitude = twangAmplitude;
            TwangFrequency = twangFrequency;
            ImpaleDepth = impaleDepth;
            ImpaleSeconds = impaleSeconds;
            ImpaleReleaseSeconds = impaleReleaseSeconds;
            SnapKickDistance = snapKickDistance;
            SnapKickSeconds = snapKickSeconds;
        }

        /// <summary>회수 시간 비율(0~1)에서 꼬리가 당겨 온 비율(0~1)입니다. 곡선이 범위를 넘어도 0~1로 자릅니다.</summary>
        internal float Progress(float timeRatio) => Mathf.Clamp01(_curve.Evaluate(Mathf.Clamp01(timeRatio)));
    }
}
