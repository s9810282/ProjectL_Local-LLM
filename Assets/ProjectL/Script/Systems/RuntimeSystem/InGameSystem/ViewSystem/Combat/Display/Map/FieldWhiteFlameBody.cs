using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.WhiteFlame.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Effects;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 백염 불꽃 하나의 몸입니다(백염 View 설계 WF10, 계획 TP-4). 모습 값이 프리팹이면 전용 루트 아래 인스턴스를, 이펙트 종류면 이펙트 창구의 유지 손잡이를 씁니다.
    /// 어느 길인지는 이 부품만 알고, 표시·처리기는 칸 표면 자리만 넘깁니다. 자리 = 칸 표면 + 모습 보정(하붑 구름·유지 이펙트와 같은 식, <see cref="CombatCuePoints.Apply(Pose, Vector3, Quaternion, Vector3)"/>).
    /// </summary>
    /// <remarks>
    /// 이펙트 길은 받침이 보정 자리 아래 표면에 서고 이펙트가 보정만큼 받침 위에 있습니다(이펙트 창구 EF1). 그래서 옮길 때도 보정 자리 아래 표면을 받침에 넘깁니다.
    /// 프리팹 길은 프리팹 크기·루트 회전을 그대로 쓰고 칸 크기 배율을 곱하지 않습니다(이펙트 길과 같은 크기 규칙).
    /// 재생 취소로 창구가 이펙트를 멈추면 이펙트 몸은 <see cref="IsLive"/>가 거짓이 되고, 표시가 다음 그리기에서 새로 만듭니다.
    /// </remarks>
    internal sealed class FieldWhiteFlameBody
    {
        private readonly WhiteFlameLook _look;
        private readonly CombatEffectWindow _effects;
        private readonly Quaternion _fieldRotation;
        private GameObject _instance;
        private CombatEffectHandle _effect;
        private bool _recalled;

        private FieldWhiteFlameBody(WhiteFlameLook look, CombatEffectWindow effects, Quaternion fieldRotation)
        {
            _look = look;
            _effects = effects;
            _fieldRotation = fieldRotation;
        }

        /// <summary>이 몸의 모습 값입니다. 흰·검 모습이 바뀌면 표시가 몸을 새로 만듭니다.</summary>
        internal WhiteFlameLook Look => _look;

        /// <summary>몸이 아직 보이는지입니다. 거둔 몸·창구가 멈춘 이펙트 몸은 거짓입니다.</summary>
        internal bool IsLive => !_recalled && (_look.IsEffect ? _effect.IsLive : _instance != null);

        /// <summary>
        /// 칸 표면 자리 <paramref name="surface"/>(월드)에 몸을 만듭니다. <paramref name="fieldRotation"/>은 필드 방향(R0)이고 보정 회전이 그 뒤에 붙습니다.
        /// </summary>
        /// <param name="root">프리팹 길의 부모입니다(표시의 전용 루트). 이펙트 길은 창구가 받침을 둡니다.</param>
        internal static FieldWhiteFlameBody Create(WhiteFlameLook look, Vector3 surface, Quaternion fieldRotation, Transform root,
            CombatEffectWindow effects, string name)
        {
            if (look == null) throw new ArgumentNullException(nameof(look));
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (effects == null) throw new ArgumentNullException(nameof(effects));

            var body = new FieldWhiteFlameBody(look, effects, fieldRotation);
            Pose pose = body.PoseAt(surface);
            if (look.IsEffect)
            {
                body._effect = effects.Play(look.Effect, pose, CombatEffectPlacement.Stay.AsHeld());
                return body;
            }

            GameObject instance = Object.Instantiate(look.Prefab, root, false);
            instance.name = name;
            instance.transform.SetPositionAndRotation(pose.position, pose.rotation * look.Prefab.transform.localRotation);
            body._instance = instance;
            return body;
        }

        /// <summary>몸을 칸 표면 자리 <paramref name="surface"/>(월드, 두 칸 사이의 보간 자리여도 됨)로 옮깁니다. 거둔 몸이면 아무것도 하지 않습니다.</summary>
        internal void MoveTo(Vector3 surface)
        {
            if (!IsLive)
                return;
            Pose pose = PoseAt(surface);
            if (_look.IsEffect)
                _effect.MoveTo(_effects.SurfaceOf(pose.position));
            else
                _instance.transform.position = pose.position;
        }

        /// <summary>몸을 거둡니다(이펙트는 손잡이로 거둠, 프리팹은 없앰). 여러 번 불러도 안전합니다.</summary>
        internal void Recall()
        {
            if (_recalled)
                return;
            _recalled = true;
            if (_look.IsEffect)
            {
                _effect.Recall();
                return;
            }

            GameObject instance = _instance;
            _instance = null;
            if (instance == null)
                return;
            instance.SetActive(false);
            if (Application.isPlaying) Object.Destroy(instance);
            else Object.DestroyImmediate(instance);
        }

        private Pose PoseAt(Vector3 surface) =>
            CombatCuePoints.Apply(new Pose(surface, _fieldRotation), _look.PositionOffset, _look.RotationOffset);
    }
}
