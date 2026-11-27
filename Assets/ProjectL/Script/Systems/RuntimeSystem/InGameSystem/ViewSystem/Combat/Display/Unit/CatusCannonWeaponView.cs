using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 쓰지 않습니다. 옛 곡사 코드 모션 길(Bucket 기울이기·무기 총구 발사)을 걷은 뒤(포효 설계 RA8·Q-F A, 계획 TP-17) 프리팹 컴포넌트라 남깁니다.
    /// <c>StageUnit_CatusCannon</c>·<c>StageUnit_CactusCannon_Colored</c> 프리팹(과 그것을 쓰는 씬)이 이 컴포넌트를 가져, 지우면 Missing Script가 생깁니다.
    /// 직렬화 칸은 지웠습니다. 프리팹 YAML에 남은 값(bucket·muzzle)은 Unity가 무시하고, 다음 저장 때 사라집니다.
    /// </summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display")]
    [DisallowMultipleComponent]
    public sealed class CatusCannonWeaponView : MonoBehaviour
    {
    }
}
