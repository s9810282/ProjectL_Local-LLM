using System;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Artifact.Item
{
    /// <summary>
    /// 아티팩트 프리팹에서 연출 재생이 맡을 Animator의 자리 표시이자, Drop 클립에 찍는 이벤트의 이름표입니다(아티팩트 Drop·Idle 설계 §3.3).
    /// Animator와 같은 GameObject에 하나 둡니다. 프리팹 루트가 아닌 자식을 권장하지만 검사하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <para>이벤트 시각은 DB가 클립에서 읽고(<see cref="ArtifactPresentationData"/>) 재생이 그 시각에 이펙트를 냅니다. 실행 중에는 Animator 이벤트를 꺼서 함수가 불리지 않습니다.</para>
    /// <para>DB 생성 때 프리팹을 검사하므로 입력 계층에 둡니다(계획 TP-1). 런타임 상태·Update·서비스 참조는 두지 않습니다(잘못 불렸을 때 한 번만 알리는 표시는 예외).</para>
    /// </remarks>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    internal sealed class ArtifactModelView : MonoBehaviour
    {
        private bool _reportedCall;

        /// <summary>Drop 클립의 이펙트 기준 순간(Event 시점) 이름표입니다. 애니메이션 창에서 고르는 이름이며 실행 중에는 불리지 않습니다.</summary>
        public void ClipEvent() => ReportCall();

        /// <summary>같은 GameObject의 Animator입니다. 연출 재생은 이 Animator만 맡습니다.</summary>
        internal Animator Animator => GetComponent<Animator>();

        /// <summary>
        /// <paramref name="root"/> 아래(비활성 포함)에서 이 컴포넌트를 찾습니다. 없으면 null입니다.
        /// "하나만, Animator와 같은 GameObject에" 규칙을 실패시키는 검사는 이 함수에만 있고, DB 검사와 재생 준비가 함께 부릅니다.
        /// </summary>
        /// <exception cref="InvalidOperationException">둘 이상이거나 같은 GameObject에 Animator가 없을 때입니다.</exception>
        internal static ArtifactModelView FindIn(GameObject root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            ArtifactModelView[] found = root.GetComponentsInChildren<ArtifactModelView>(true);
            if (found.Length == 0)
                return null;
            if (found.Length > 1)
                throw new InvalidOperationException(
                    $"[ArtifactModelView] 아티팩트 모델 표시는 프리팹에 하나만 둡니다({found.Length}개): {root.name}");
            if (found[0].GetComponent<Animator>() == null)
                throw new InvalidOperationException(
                    $"[ArtifactModelView] 아티팩트 모델 표시와 같은 GameObject에 Animator가 없습니다: {root.name}");
            return found[0];
        }

        private void ReportCall()
        {
            if (_reportedCall)
                return;
            _reportedCall = true;
            Debug.LogError($"[ArtifactModelView] Drop 클립 이벤트는 아티팩트 연출 재생이 처리합니다. Animator 이벤트가 켜져 있습니다: {gameObject.name}");
        }
    }
}
