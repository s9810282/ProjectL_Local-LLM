using System;
using ProjectL.Systems.DataBaseSystem.Data.Render.Table.Effect.Enum;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.EffectSystem;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.ArtifactPopup
{
    /// <summary>
    /// 아티팩트 드롭 이펙트를 내는 창구입니다(아티팩트 Drop·Idle 설계 §7, 계획 c.1). 공용 Effect 서비스의 Scope 하나를 처음 낼 때 받아 계속 씁니다.
    /// 로비 시스템이 런타임 수명으로 한 번 만들고(계획 TP-9), 팝업 연결이 바뀌어도 같은 객체입니다.
    /// </summary>
    /// <remarks>
    /// <para>Scope를 낼 때마다 받으면 서비스가 Shutdown까지 쥐고 있어 쌓이므로 하나만 받습니다. 남은 이펙트는 서비스 종료 때 서비스가 정리합니다.</para>
    /// <para>
    /// 부모 없이 확정 월드 자세로 냅니다. 판·모델·씬이 꺼지거나 바뀌어도 이펙트 인스턴스가 함께 꺼지거나 파괴되지 않고, 스스로 끝나면 서비스가 풀로 돌려줍니다.
    /// 그래서 인스턴스를 들여다볼 수 없고 반복 파티클을 검사하지 않습니다(계획 TP-11). 팝업을 숨기면 <see cref="StopAll"/>로 모두 거둡니다.
    /// </para>
    /// </remarks>
    internal sealed class ArtifactDropEffects
    {
        private readonly IEffectSystemServices _effects;
        private EffectScope _scope;

        internal ArtifactDropEffects(IEffectSystemServices effects)
        {
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        }

        /// <summary>이펙트 하나를 월드 자세에 냅니다. 같은 종류도 부를 때마다 하나씩 나옵니다. Render DB에 없는 종류면 Effect 서비스가 예외를 냅니다.</summary>
        internal void Play(EffectType effect, Vector3 worldPosition, Quaternion worldRotation)
        {
            _scope ??= _effects.GetEffectHandle();
            _scope.Play(new EffectScopeRequest(effect, null, worldPosition, worldRotation));
        }

        /// <summary>낸 이펙트를 모두 거둡니다. 팝업을 숨길 때 부릅니다. 낸 적이 없으면 아무것도 하지 않습니다.</summary>
        internal void StopAll() => _scope?.StopAll();
    }
}
