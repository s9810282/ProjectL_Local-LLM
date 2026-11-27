using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Input.Contracts
{
    /// <summary>
    /// 이동 플랫폼 예보의 표시입니다(기둥·플랫폼 View 설계 PP6). 플랫폼 예보 조회(<c>CombatPlatformForecastTracker</c>)만 부릅니다.
    /// 플랫폼 표시(<c>FieldPlatformPresenter</c>)가 도착 예정 칸을 강조하고 첫 이동 방향을 화살표 하나로 표시합니다.
    /// </summary>
    /// <remarks>Core 경로(<see cref="PlatformForecastPath"/>)만 그리고 View가 경로를 다시 계산하지 않습니다. 해제 뒤 호출은 무시합니다.</remarks>
    internal interface ICombatPlatformForecastFeedback
    {
        /// <summary>
        /// 예보를 교체합니다. <paramref name="conditional"/>이면 공개 정보 기준 예보(<see cref="PlatformForecastCoverage.KnownInformationConditional"/>)입니다.
        /// 호출자가 넘긴 목록은 Core 답(불변)입니다.
        /// </summary>
        void ShowPlatformForecast(IReadOnlyList<PlatformForecastPath> paths, bool conditional);

        /// <summary>예보를 지웁니다. 반복 호출에 안전합니다.</summary>
        void ClearPlatformForecast();
    }
}
