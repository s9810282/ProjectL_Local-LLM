using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Environment
{
    /// <summary>
    /// 따로 세운 기둥 모델 사본 하나에 붕괴 클립을 재생하고, 잔해로 바꾸는 시각에 그 모델을 지우는 부품입니다(기둥 붕괴 연출, 2026-11-21 사용자).
    /// 기둥 전용입니다: 길이 보정·조각 착지 맞춤이 기둥 FBX(밑동·몸통·머리 조각 + 부스러기) 꼴을 전제로 합니다(2026-11-22 검토 M5 — 옛 이름 CombatModelClipPlayer).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 사건 재생(조각 실행)과 따로 돕니다. 기둥 붕괴는 사건 53이 "땅에 닿는 순간"에 끝나 깔림 사망·잔해가 그때 시작하고, 클립의 남은 부분(굴러가는 조각 등)은
    /// 이 부품이 잔해로 바꾸는 시각까지 이어서 재생합니다. 조각 실행으로 끝까지 붙잡으면 그동안 주체 없는 사건(잔해 지형 사건 54)과 동시 사망이 막혀 타이밍이 어긋나기 때문입니다.
    /// </para>
    /// <para>
    /// 클립은 <see cref="CombatClipSampling"/>으로 직접 시각을 넣습니다(컨트롤러 없음). 클립 경로 기준은 모델 안 첫 Animator 객체(없으면 모델 루트)입니다.
    /// 클립 경로가 FBX 루트 기준이라서입니다(2026-11-22: 새 FBX는 메시와 뼈대가 형제라 메시 객체 기준이면 경로가 하나도 맞지 않았음).
    /// 빌드에서 샘플하려면 그 객체에 Animator가 있어야 해서, 공용 부품이 준비합니다(없으면 붙이고, 켜고, 컨트롤러를 비움 — View 전용 클립 모델 재생 설계 CM2).
    /// 지금 기둥 프리팹(<c>StonePillar_Collapse</c>)은 FBX 루트에 Animator를 갖고 있습니다. 방향은 모델 루트를 돌립니다.
    /// </para>
    /// <para>
    /// 끝 알림은 재생이 끝까지 가서 모델을 지울 때만 부릅니다(모델을 먼저 지운 뒤 부름). 연출 취소·씬 내리기 등으로 모델이 바깥에서 지워지면 부르지 않습니다 —
    /// 그때의 마무리(숨긴 잔해 드러내기)는 소유자(<c>CombatPillarCollapseModels</c>)가 합니다(2026-11-22 검토 M1: 씬 내리는 중 잔해를 새로 만들지 않게).
    /// </para>
    /// <para>
    /// 길이 보정(2026-11-22 사용자 "기둥 길이를 조절했는데 클립에서 다시 길어짐" → C안): 프리팹 클립 루트의 세로(Y) 크기가 앞뒤(Z) 크기와 다르면 그 비율(절댓값)을 길이 배율로 봅니다.
    /// 루트 세로 크기를 앞뒤 크기로 바꿔(부호는 그대로) 쓰러지는 평면(루트 Y·Z) 안을 고르게 하고, 클립을 넣을 때마다 ① 기둥 조각 뼈는 위치 중 지금 길이 축 방향 성분만, 부스러기는 클립 루트 기준 Y·Z를
    /// 길이 배율만큼 줄이고(누운 조각이 땅에 묻히지 않게) ② 기둥 조각 뼈(시작 자세에서 루트 세로축 위에 선 뼈)의 길이 축(시작 자세에서 루트 위쪽과 가장 나란한 자기 축) 크기를 길이 배율만큼 줄입니다.
    /// 서 있을 때는 프리팹 모습과 같고, 쓰러져 누워도 길이가 짧은 채로 남습니다. 크기 곡선은 그대로 씁니다(부스러기 조각은 크기 0 → 1로 나타남).
    /// 유닛 표시 크기 대여는 세 축을 고르게 곱해 비율에 영향이 없습니다. 쓰러짐은 클립 루트 Y·Z 평면(앞 +Z 쪽)이라는 전제입니다. 길이 배율이 1이면 아무것도 바꾸지 않습니다.
    /// </para>
    /// <para>
    /// 착지 자리 맞춤(2026-11-22 사용자 "기둥이 쓰러진 자리랑 잔해 위치랑 다름, 칸 기준 유지"): 착지 자리 목록(낙하 칸 순서 = 하단 → 상단)을 받으면 기둥 조각 뼈를 시작 높이 순(아래 → 위)으로
    /// 짝짓고(<see cref="SlotOf"/>: 맨 아래 조각 = 하단 칸, 맨 위 조각 = 상단 칸, 가운데 조각 = 가운데 칸 차례 — 잔해 자리 규칙 <c>FieldPillarDebris.PartOf</c>와 같음),
    /// 끊는 시각의 위치를 미리 재서 그때 그 자리(가로 위치만, 높이는 클립 그대로)에 눕도록 차이를 더합니다. 차이는 그 조각이 앞(루트 +Z)으로 간 비율만큼 더해
    /// 쓰러지는 동안 자연스럽게 당겨집니다. 자리가 null이거나 짝이 없는 조각, 부스러기 조각은 클립 그대로입니다. 회전은 맞추지 않습니다.
    /// </para>
    /// </remarks>
    internal sealed class CombatPillarCollapsePlayer : MonoBehaviour
    {
        // 앞으로 간 거리가 기둥 높이의 이 비율보다 작으면 "앞으로 안 감"으로 보고 착지 차이를 시간 비율로 더합니다(2026-11-22 검토 L6 — 절대 문턱 대신).
        private const float MinTravelRatio = 1e-3f;

        private AnimationClip _clip;
        // 샘플 대상 Animator입니다. 그 객체가 클립 경로 기준(클립 루트)입니다.
        private Animator _animator;
        private float _time;
        // 재생을 끊는 클립 시각입니다(클립 길이 이하). 이 시각에 모델을 지웁니다.
        private float _stop;
        // 재생이 끝까지 가서 모델을 지울 때 한 번 부르는 알림입니다(기둥 잔해 바꿔치기).
        private Action _finished;
        // 길이 배율입니다(프리팹 클립 루트 세로 ÷ 앞뒤, 절댓값). 1이면 길이 보정 없음입니다.
        private float _length = 1f;
        // 착지 차이를 앞으로 간 비율로 더하는 최소 이동 거리입니다(클립 루트 기준, 기둥 높이 비례).
        private float _minTravel;
        // 움직이는 뼈, 그 프리팹 자세(넣기 전에 되돌려 곡선 없는 값이 거듭 바뀌지 않게), 길이 축(−1 = 길이 축 없음)입니다.
        private Transform[] _parts = Array.Empty<Transform>();
        private Vector3[] _restPositions = Array.Empty<Vector3>();
        private Vector3[] _restScales = Array.Empty<Vector3>();
        private int[] _lengthAxes = Array.Empty<int>();
        // 착지 자리 맞춤: 조각 순번(_parts 안), 시작·끝 위치(클립 루트 기준, 길이 보정 뒤), 끝에 더할 가로 차이(클립 루트 기준)입니다.
        private readonly List<Landing> _landings = new();

        private readonly struct Landing
        {
            internal Landing(int part, float startZ, float endZ, Vector3 shift)
            {
                Part = part;
                StartZ = startZ;
                EndZ = endZ;
                Shift = shift;
            }

            internal int Part { get; }
            internal float StartZ { get; }
            internal float EndZ { get; }
            internal Vector3 Shift { get; }
        }

        /// <summary>모델을 <paramref name="facing"/>으로 돌리고 클립 0초를 넣은 뒤 재생을 시작합니다. 끊는 시각에 모델을 지웁니다.</summary>
        /// <param name="landings">낙하 칸 순서(하단 → 상단, 길이 = 낙하 길이)의 월드 착지 자리입니다(가로 위치만 씀). null 항목은 맞추지 않습니다. 목록이 null이면 클립 그대로입니다.</param>
        /// <param name="finished">재생이 끝까지 가서 모델을 지울 때 한 번 부릅니다(모델을 지운 뒤). 모델이 바깥에서 먼저 지워지면 부르지 않습니다.</param>
        /// <param name="stopSeconds">이 클립 시각에 재생을 끊고 모델을 지웁니다(잔해로 바꿈, 2026-11-22 사용자 "바닥에 닿을 때 연기로 가리고 바꿈"). null이거나 클립보다 길면 클립 끝입니다.
        /// 착지 자리 맞춤도 이 시각의 자세를 기준으로 합니다.</param>
        internal static CombatPillarCollapsePlayer Play(GameObject model, AnimationClip clip, Quaternion facing, IReadOnlyList<Vector3?> landings = null,
            Action finished = null, float? stopSeconds = null)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            var player = model.AddComponent<CombatPillarCollapsePlayer>();
            player._animator = ClipRootOf(model);
            player._clip = clip;
            player._time = 0f;
            player._stop = stopSeconds is float stop ? Mathf.Clamp(stop, 0f, clip.length) : clip.length;
            player._finished = finished;
            // 재생 직전에 쓰러질 방향으로 돌립니다(2026-11-21 사용자).
            model.transform.rotation = facing;
            player.Prepare(landings);
            player.Sample(0f);
            return player;
        }

        // 클립 경로 기준(모델 안 첫 Animator 객체, 없으면 모델 루트)을 고르고, 그 객체의 샘플 대상 Animator를 공용 부품으로 준비합니다(빌드에서 필요).
        private static Animator ClipRootOf(GameObject model)
        {
            Animator found = model.GetComponentInChildren<Animator>(true);
            return CombatClipSampling.PrepareModel(found != null ? found.gameObject : model);
        }

        // 움직이는 뼈와 프리팹 자세를 기억하고, 길이 배율·길이 축·착지 자리 짝을 정합니다.
        private void Prepare(IReadOnlyList<Vector3?> landings)
        {
            Transform root = _animator.transform;
            _parts = MovingBonesOf(root);
            if (_parts.Length == 0) return;
            _restPositions = new Vector3[_parts.Length];
            _restScales = new Vector3[_parts.Length];
            for (int i = 0; i < _parts.Length; i++)
            {
                _restPositions[i] = _parts[i].localPosition;
                _restScales[i] = _parts[i].localScale;
            }
            Vector3 scale = root.localScale;
            if (Mathf.Abs(scale.z) > 1e-6f)
            {
                // 비율은 절댓값입니다(뒤집힌 축이 있어도 길이는 양수, 2026-11-22 검토 L7). 세로 부호는 그대로 둡니다.
                float length = Mathf.Abs(scale.y / scale.z);
                if (Mathf.Abs(length - 1f) >= 1e-4f)
                {
                    _length = length;
                    root.localScale = new Vector3(scale.x, Mathf.Sign(scale.y) * Mathf.Abs(scale.z), scale.z);
                }
            }
            // 기둥 조각과 길이 축은 클립 0초 자세에서 고릅니다. 기둥 조각 = 시작 자세에서 클립 루트 세로축 위에 선 뼈입니다
            // (가로 거리가 가장 높은 뼈 높이의 5% 이하). 크기로 고르지 않는 것은 Unity가 0초 부스러기 크기를 0으로 넣지 않아서입니다(2026-11-22 진단 로그).
            // 부스러기는 길이 축을 줄이지 않고 짝도 짓지 않으며, 위치만 길이 배율로 따라갑니다.
            ResetParts();
            CombatClipSampling.Sample(_animator, _clip, 0f);
            var start = new Vector3[_parts.Length];
            float top = 0f;
            for (int i = 0; i < _parts.Length; i++)
            {
                start[i] = root.InverseTransformPoint(_parts[i].position);
                top = Mathf.Max(top, start[i].y);
            }
            float onAxis = Mathf.Max(top * 0.05f, 1e-4f);
            _minTravel = Mathf.Max(top * _length * MinTravelRatio, 1e-6f);
            _lengthAxes = new int[_parts.Length];
            var pieces = new List<int>();
            for (int i = 0; i < _parts.Length; i++)
            {
                bool piece = new Vector2(start[i].x, start[i].z).magnitude <= onAxis;
                _lengthAxes[i] = piece && _length != 1f ? LengthAxisOf(root, _parts[i]) : -1;
                if (piece) pieces.Add(i);
            }
            if (landings == null || landings.Count == 0 || pieces.Count == 0) return;
            // 시작 높이 순(아래 → 위)이 하단 → 상단입니다. 짝 계산의 시작·끝 자리는 길이 보정 뒤 값입니다.
            Sample(0f);
            for (int i = 0; i < _parts.Length; i++) start[i] = root.InverseTransformPoint(_parts[i].position);
            pieces.Sort((a, b) => start[a].y.CompareTo(start[b].y));
            Sample(_stop);
            for (int k = 0; k < pieces.Count; k++)
            {
                int slot = SlotOf(k, pieces.Count, landings.Count);
                if (slot < 0 || landings[slot] is not Vector3 landing) continue;
                int part = pieces[k];
                Vector3 end = root.InverseTransformPoint(_parts[part].position);
                Vector3 target = root.InverseTransformPoint(landing);
                _landings.Add(new Landing(part, start[part].z, end.z, new Vector3(target.x - end.x, 0f, target.z - end.z)));
            }
        }

        /// <summary>
        /// 조각 <paramref name="piece"/>(아래 → 위, 모두 <paramref name="pieces"/>개)가 맞출 낙하 칸 순번입니다(<paramref name="slots"/>칸 = 낙하 길이, 0 = 하단·끝 = 상단). 짝이 없으면 −1입니다.
        /// 잔해 자리 규칙(<c>FieldPillarDebris.PartOf</c>: 기둥 옆 칸 = 하단, 낙하 길이 칸 = 상단, 사이 = 중단)과 같게 맨 아래 조각은 하단 칸, 맨 위 조각은 상단 칸(2칸 이상일 때),
        /// 가운데 조각은 가운데 칸에 차례로 짝짓습니다(2026-11-22 검토 M2).
        /// </summary>
        private static int SlotOf(int piece, int pieces, int slots)
        {
            if (piece == 0) return 0;
            if (piece == pieces - 1) return slots >= 2 ? slots - 1 : -1;
            return piece <= slots - 2 ? piece : -1;
        }

        // SkinnedMeshRenderer 뼈 중 부모가 같은 목록에 없는 뼈입니다(자식 뼈는 부모를 따라가므로 다시 바꾸지 않음).
        private static Transform[] MovingBonesOf(Transform root)
        {
            var bones = new HashSet<Transform>();
            SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Transform[] list = renderers[r].bones;
                for (int b = 0; b < list.Length; b++)
                    if (list[b] != null && list[b] != root && list[b].IsChildOf(root)) bones.Add(list[b]);
            }
            var top = new List<Transform>();
            foreach (Transform bone in bones)
            {
                Transform parent = bone.parent;
                bool nested = false;
                while (parent != null && parent != root)
                {
                    if (bones.Contains(parent)) { nested = true; break; }
                    parent = parent.parent;
                }
                if (!nested) top.Add(bone);
            }
            return top.ToArray();
        }

        // 지금 자세에서 클립 루트 위쪽과 가장 나란한 자기 축(0 = X, 1 = Y, 2 = Z)입니다.
        private static int LengthAxisOf(Transform root, Transform bone)
        {
            int best = -1;
            float bestDot = 0f;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 local = AxisOf(axis);
                float dot = Mathf.Abs(root.InverseTransformDirection(bone.TransformDirection(local)).normalized.y);
                if (dot <= bestDot) continue;
                bestDot = dot;
                best = axis;
            }
            return best;
        }

        private static Vector3 AxisOf(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;

        private void ResetParts()
        {
            for (int i = 0; i < _parts.Length; i++)
            {
                if (_parts[i] == null) continue;
                _parts[i].localPosition = _restPositions[i];
                _parts[i].localScale = _restScales[i];
            }
        }

        // 클립 시각을 넣고, 길이 보정(뼈 위치 루트 Y·Z·조각 길이 축 크기) → 착지 자리 맞춤 순으로 고칩니다.
        private void Sample(float time)
        {
            ResetParts();
            CombatClipSampling.Sample(_animator, _clip, time);
            Transform root = _animator.transform;
            if (_length != 1f)
            {
                for (int i = 0; i < _parts.Length; i++)
                {
                    Transform part = _parts[i];
                    if (part == null) continue;
                    Vector3 point = root.InverseTransformPoint(part.position);
                    int axis = _lengthAxes[i];
                    if (axis < 0)
                    {
                        // 부스러기는 쓰러지는 평면(루트 Y·Z) 안 위치만 줄입니다.
                        point.y *= _length;
                        point.z *= _length;
                        part.position = root.TransformPoint(point);
                        continue;
                    }
                    // 기둥 조각은 위치 중 지금 길이 축 방향 성분만 줄입니다. 서 있을 때는 높이가, 누우면 앞뒤 거리만 줄고
                    // 누운 높이(굵기)는 그대로라 땅에 파묻히지 않습니다(2026-11-22: Y·Z를 함께 줄이면 누운 조각이 굵기만큼 묻혔음).
                    Vector3 along = root.InverseTransformDirection(part.TransformDirection(AxisOf(axis))).normalized;
                    point -= (1f - _length) * Vector3.Dot(point, along) * along;
                    part.position = root.TransformPoint(point);
                    Vector3 scale = part.localScale;
                    scale[axis] *= _length;
                    part.localScale = scale;
                }
            }
            for (int i = 0; i < _landings.Count; i++)
            {
                Landing landing = _landings[i];
                Transform part = _parts[landing.Part];
                if (part == null) continue;
                Vector3 point = root.InverseTransformPoint(part.position);
                float travel = landing.EndZ - landing.StartZ;
                float weight = Mathf.Abs(travel) > _minTravel
                    ? Mathf.Clamp01((point.z - landing.StartZ) / travel)
                    : (_stop > 0f ? Mathf.Clamp01(time / _stop) : 1f);
                part.position = root.TransformPoint(point + landing.Shift * weight);
            }
        }

        private void Update()
        {
            if (_clip == null) return;
            _time += Time.deltaTime;
            Sample(Mathf.Min(_time, _stop));
            if (_time < _stop) return;
            _clip = null;
            // 모델을 먼저 지웁니다. 알림이 실패해도 모델이 남지 않습니다(2026-11-22 검토 L1).
            Action finished = _finished;
            _finished = null;
            Destroy(gameObject);
            finished?.Invoke();
        }
    }
}
