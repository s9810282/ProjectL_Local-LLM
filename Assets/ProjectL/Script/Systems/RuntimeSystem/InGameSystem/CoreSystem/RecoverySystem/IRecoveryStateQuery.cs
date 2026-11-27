using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Snapshots;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.RecoverySystem
{
    /// <summary>
    /// 현재 회복 진입의 표시 상태를 계산해 돌려주는 Core 조회 계약입니다. Buffer 게시값이 아니라 읽을 때마다
    /// 권위 Buffer 사실로 투영합니다. 구현은 <see cref="RecoveryStateQueryService"/>이고 <c>InGameCoreSystemGroup.RecoveryState</c>로 읽습니다.
    /// </summary>
    /// <remarks>
    /// 2026-11-21 이름 바로잡음: 옛 이름 <c>BufferSystems.Recovery.IRecoveryStateReadSink</c>는 Buffer 읽기처럼 보여
    /// "View는 Buffer만 읽는다" 점검에서 빠졌습니다. 동작은 같습니다.
    /// </remarks>
    public interface IRecoveryStateQuery : IServiceModule
    {
        /// <summary>
        /// 권위 상태의 최신 값을 읽습니다. 활성 회복 진입이 없거나 교체·해제되었거나 Run이 끝났으면 false와 null을 반환합니다.
        /// 완료된 진입이 아직 선택되어 있으면 완료 상태를 반환할 수 있으며, 조회 오류를 false로 숨기지 않습니다.
        /// </summary>
        bool TryGetCurrent(out RecoveryStateSnapshot state);
    }
}
