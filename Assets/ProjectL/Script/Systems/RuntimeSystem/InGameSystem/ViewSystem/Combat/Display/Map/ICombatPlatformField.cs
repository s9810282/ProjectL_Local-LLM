using ProjectL.Systems.DataBaseSystem.Data.View.Table.Platform.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 사건 재생이 이동 플랫폼 표시에 닿는 창구입니다(기둥·플랫폼 View 설계 PP5). 플랫폼 처리기만 부릅니다. 구현: <see cref="FieldPlatformPresenter"/>.
    /// </summary>
    /// <remarks>
    /// 프레임은 한 번에 하나입니다(플랫폼 사건은 묶음 밖 장벽이라 Core 순서대로 하나씩 옴). 표시가 없는 원본(숨김·외형 없음)은 아무 일도 하지 않습니다.
    /// 해제 뒤 호출은 무시합니다.
    /// </remarks>
    internal interface ICombatPlatformField
    {
        /// <summary>플랫폼 표현 값입니다(한 칸 시간·반전 멈춤 등).</summary>
        PlatformVisualData Settings { get; }

        /// <summary>
        /// 한 칸 이동 프레임을 시작합니다. 몸을 <paramref name="from"/> 자리에서 <paramref name="to"/> 자리로 옮길 준비를 하고, 화살표는 이동 중 방향을 가리킵니다.
        /// 그 원본의 표시가 없으면 false입니다(그래도 호출자는 탑승자를 옮기고 끝에 <see cref="Show"/>를 부릅니다).
        /// </summary>
        bool BeginFrame(MovingPlatformFact from, MovingPlatformFact to, FieldGridMapper mapper);

        /// <summary>진행 중 프레임을 진행률(0~1)로 옮깁니다. 프레임이 없으면 아무 일도 하지 않습니다.</summary>
        void TickFrame(float progress);

        /// <summary>그 원본을 사실 자리·방향으로 맞춥니다(프레임이 있으면 끝냄). 반전 사건의 화살표 뒤집기도 이것입니다.</summary>
        void Show(MovingPlatformFact fact, FieldGridMapper mapper);
    }
}
