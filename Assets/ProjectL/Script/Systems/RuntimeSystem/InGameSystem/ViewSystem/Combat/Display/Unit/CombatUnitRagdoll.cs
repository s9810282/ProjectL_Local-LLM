using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>전투 캐릭터의 본과 사망 물리 바디를 연결하고, 해제할 때 빌린 표시 상태를 복원합니다.</summary>
    /// <remarks>프리팹에서 꺼 둡니다. Begin으로 시작한 동안에만 LateUpdate가 본을 따라가게 합니다.</remarks>
    [DisallowMultipleComponent]
    public sealed class CombatUnitRagdoll : MonoBehaviour
    {
        private enum BoneLayout
        {
            Rigify = 0,
            Legacy = 1,
            Quadruped = 2,
            TailBoss = 3,
        }

        [SerializeField] private BoneLayout boneLayout;

        private bool UsesChapterTwoRig => boneLayout == BoneLayout.Quadruped || boneLayout == BoneLayout.TailBoss;

        private (string Bone, string End, string Parent, float Radius, float Mass, float Swing)[] ActiveParts =>
            boneLayout == BoneLayout.Quadruped ? ChapterTwoRagdollParts.Quadruped :
            boneLayout == BoneLayout.TailBoss ? ChapterTwoRagdollParts.TailBoss : Parts;

        private static readonly (string Bone, string End, string Parent, float Radius, float Mass, float Swing)[] Parts =
        {
            ("spine", "spine.003", null, 0.42f, 10f, 0f),
            ("spine.003", "spine.006", "spine", 0.52f, 8f, 20f),
            ("spine.006", "spine.006_end", "spine.003", 0.54f, 3f, 25f),
            ("upper_arm.L", "forearm.L", "spine.003", 0.35f, 2f, 55f),
            ("forearm.L", "hand.L", "upper_arm.L", 0.38f, 1.5f, 65f),
            ("upper_arm.R", "forearm.R", "spine.003", 0.35f, 2f, 55f),
            ("forearm.R", "hand.R", "upper_arm.R", 0.38f, 1.5f, 65f),
            ("thigh.L", "shin.L", "spine", 0.39f, 4f, 45f),
            ("shin.L", "foot.L", "thigh.L", 0.55f, 3f, 60f),
            ("foot.L", "toe.L", "shin.L", 0.34f, 1f, 25f),
            ("thigh.R", "shin.R", "spine", 0.39f, 4f, 45f),
            ("shin.R", "foot.R", "thigh.R", 0.55f, 3f, 60f),
            ("foot.R", "toe.R", "shin.R", 0.34f, 1f, 25f),
        };

        private static readonly string[] ArmoredParts =
        {
            "upper_arm.L", "forearm.L", "upper_arm.R", "forearm.R",
            "thigh.L", "shin.L", "thigh.R", "shin.R",
        };

        // 스나이퍼와 헤비가 공유하는 기존 본 이름입니다.
        private static readonly Dictionary<string, string> LegacyBoneNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "spine", "뼈대" },
            { "spine.003", "뼈대.001" },
            { "spine.006", "뼈대.002" },
            { "spine.006_end", "뼈대.009" },
            { "upper_arm.L", "뼈대.011.L" },
            { "forearm.L", "뼈대.012.L" },
            { "hand.L", "뼈대.013.L" },
            { "thigh.L", "뼈대.004.L" },
            { "shin.L", "뼈대.005.L" },
            { "foot.L", "뼈대.006.L" },
            { "toe.L", "뼈대.007.L" },
            { "upper_arm.R", "뼈대.011.R" },
            { "forearm.R", "뼈대.012.R" },
            { "hand.R", "뼈대.013.R" },
            { "thigh.R", "뼈대.004.R" },
            { "shin.R", "뼈대.005.R" },
            { "foot.R", "뼈대.006.R" },
            { "toe.R", "뼈대.007.R" },
        };

        private readonly List<BoneFollower> _followers = new List<BoneFollower>();
        private readonly List<Animator> _pausedAnimators = new List<Animator>();
        private readonly List<Collider> _pausedColliders = new List<Collider>();
        private readonly List<SkinnedMeshRenderer> _updatedRenderers = new List<SkinnedMeshRenderer>();
        private GameObject _physicsRoot;

        internal void Begin(Vector3 push, Vector3 groundUp, float groundWidth)
        {
            if (!gameObject.activeInHierarchy || _physicsRoot != null)
                throw new InvalidOperationException($"[{name} 랙돌] 활성 표시에서 랙돌을 한 번만 시작할 수 있습니다.");
            var namedBones = FindNamedBones();
            var bones = ResolveParts(namedBones);
            _physicsRoot = new GameObject("Ragdoll Physics");
            try
            {
                _physicsRoot.transform.SetParent(transform, true);
                BuildPhysics(bones, namedBones, push, groundUp, groundWidth);
                enabled = true;
            }
            catch
            {
                End();
                throw;
            }
        }

        // 이름이 같은 본이 여럿일 수 있어 이름마다 목록으로 모읍니다. 묘지기(Gravedigger)는 몸 손목과 손 무기 리그(Hand_IK_Rig)에 DEF-hand.L이 둘입니다
        // (2026-11-22, 옛 Add는 같은 키 예외로 사망 때 F1). 고르는 규칙은 GetBone·FindAttachment이고, 이름이 하나뿐인 모델은 옛 동작과 같습니다.
        private Dictionary<string, List<Transform>> FindNamedBones()
        {
            var namedBones = new Dictionary<string, List<Transform>>(StringComparer.Ordinal);
            string prefix = UsesChapterTwoRig ? string.Empty : boneLayout == BoneLayout.Legacy ? "뼈대" : "DEF-";
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            {
                if (bone.name.StartsWith(prefix, StringComparison.Ordinal) ||
                    boneLayout == BoneLayout.Rigify && (bone.name == "shoulder.L" || bone.name == "shoulder.R"))
                {
                    if (!namedBones.TryGetValue(bone.name, out var list))
                        namedBones.Add(bone.name, list = new List<Transform>(1));
                    list.Add(bone);
                }
            }
            return namedBones;
        }

        private Dictionary<string, Transform> ResolveParts(Dictionary<string, List<Transform>> namedBones)
        {
            var bones = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var part in ActiveParts)
            {
                Transform bone = GetBone(namedBones, part.Bone);
                // 끝 본은 그 부위 본 아래의 것입니다. 같은 이름이 다른 계층(무기 리그 등)에도 있으면 몸 사슬의 것을 고릅니다.
                Transform end = GetBone(namedBones, part.End, bone);
                bones[part.Bone] = bone;
                bones[part.End] = end;
                if ((end.position - bone.position).sqrMagnitude < 0.000001f)
                    throw new InvalidOperationException($"[{name} 랙돌] 본 길이가 너무 짧습니다. {bone.name}");
            }
            return bones;
        }

        private void BuildPhysics(Dictionary<string, Transform> bones, Dictionary<string, List<Transform>> namedBones,
            Vector3 push, Vector3 groundUp, float groundWidth)
        {
            // 격자의 물리 표면이 없는 경우에도 사망한 칸 높이에서 멈춥니다. 미리보기는 씬 바닥을 사용합니다.
            bool usesFieldGround = groundWidth > 0f;
            int physicsLayer = usesFieldGround ? LayerMask.NameToLayer("Ignore Raycast") : 0;
            var existingColliders = GetComponentsInChildren<Collider>();
            var bodies = new Dictionary<string, Rigidbody>(StringComparer.Ordinal);
            var parts = ActiveParts;
            var colliders = new List<CapsuleCollider>(parts.Length);
            foreach (var part in parts)
            {
                Transform bone = bones[part.Bone];
                Vector3 span = bones[part.End].position - bone.position;
                var segment = new GameObject($"Ragdoll {part.Bone}") { layer = physicsLayer };
                segment.transform.SetPositionAndRotation(bone.position, Quaternion.FromToRotation(Vector3.up, span));
                segment.transform.SetParent(_physicsRoot.transform, true);

                var body = segment.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.mass = part.Mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                if (UsesChapterTwoRig)
                {
                    body.solverIterations = 12;
                    body.solverVelocityIterations = 4;
                }
                bodies.Add(part.Bone, body);

                float length = span.magnitude;
                var collider = segment.AddComponent<CapsuleCollider>();
                collider.radius = length * part.Radius;
                collider.height = Mathf.Max(length + collider.radius, 2f * collider.radius);
                collider.center = Vector3.up * (length * 0.5f);
                if (usesFieldGround) collider.excludeLayers = Physics.DefaultRaycastLayers;
                colliders.Add(collider);

                if (part.Parent != null)
                    Connect(body, bodies[part.Parent], part.Swing);
                _followers.Add(new BoneFollower(segment.transform, bone));
            }

            if (boneLayout == BoneLayout.Rigify)
                BindRigifyAttachments(namedBones, bodies);
            else if (boneLayout == BoneLayout.TailBoss)
                BindTailBossSkin(namedBones, bodies);

            if (usesFieldGround)
            {
                // 여러 칸에 걸친 몸과 긴 꼬리도 시작 위치부터 임시 지면 안에 들어오게 합니다.
                float floorWidth = groundWidth;
                if (UsesChapterTwoRig)
                {
                    foreach (var part in parts)
                    {
                        Vector3 start = bones[part.Bone].position;
                        Vector3 end = bones[part.End].position;
                        float radius = Vector3.Distance(start, end) * part.Radius;
                        float reach = Mathf.Max(Vector3.ProjectOnPlane(start - transform.position, groundUp).magnitude,
                            Vector3.ProjectOnPlane(end - transform.position, groundUp).magnitude);
                        floorWidth = Mathf.Max(floorWidth, 2f * (reach + radius) + groundWidth);
                    }
                }
                CreateFieldGround(push, groundUp, floorWidth, physicsLayer);
            }
            SuspendModel(existingColliders);

            // 초기 형태에서 겹치는 캡슐이 서로 밀어내지 않게 지면 충돌만 먼저 확인합니다.
            for (int i = 0; i < colliders.Count; i++)
                for (int j = 0; j < i; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);

            foreach (Rigidbody body in bodies.Values)
                body.isKinematic = false;

            if (push != Vector3.zero)
                Launch(bodies, push, groundUp, usesFieldGround ? groundWidth : 1f);
        }

        private void Launch(Dictionary<string, Rigidbody> bodies, Vector3 push, Vector3 groundUp, float scale)
        {
            Vector3 launchVelocity = push * (2f * scale) + groundUp * 2.4f;
            Vector3 tumble = Vector3.Cross(groundUp, push) * 3.5f + push * 1.1f;
            Vector3 pivot = bodies[ActiveParts[0].Bone].worldCenterOfMass;
            foreach (Rigidbody body in bodies.Values)
            {
                // 골반에서 떨어진 부위에는 회전에 따른 선속도도 줍니다.
                Vector3 spinVelocity = Vector3.Cross(tumble, body.worldCenterOfMass - pivot);
                body.AddForce(launchVelocity + spinVelocity, ForceMode.VelocityChange);
                body.AddTorque(tumble, ForceMode.VelocityChange);
            }

            // 사족형과 꼬리형은 공통 충격·회전만 쓰며 인간형 관절 이름을 조회하지 않습니다.
            if (UsesChapterTwoRig) return;

            // 팔꿈치와 무릎은 몸의 회전과 별도로 접히고, 좌우의 세기를 달리합니다.
            Vector3 facing = transform.forward;
            Bend(bodies["forearm.L"], facing, 5.5f);
            Bend(bodies["forearm.R"], facing, 3f);
            Bend(bodies["shin.L"], -facing, 3.5f);
            Bend(bodies["shin.R"], -facing, 5.5f);
        }

        private static void Bend(Rigidbody limb, Vector3 direction, float speed)
        {
            Vector3 axis = limb.transform.right; // CharacterJoint의 swingAxis
            Vector3 turn = Vector3.Cross(limb.transform.up, direction);
            float sign = Vector3.Dot(turn, axis) < 0f ? -1f : 1f;
            limb.AddTorque(axis * (speed * sign), ForceMode.VelocityChange);
        }

        private void CreateFieldGround(Vector3 push, Vector3 up, float width, int layer)
        {
            var floor = new GameObject("Ragdoll Ground") { layer = layer };
            float depth = width * 0.1f;
            bool isLaunched = push != Vector3.zero;
            // 날아가는 쪽에 한 칸을 더 받쳐 착지 직전에 임시 바닥 밖으로 빠지지 않게 합니다.
            Vector3 center = transform.position + push * (width * 0.5f) - up * (depth * 0.5f);
            floor.transform.SetPositionAndRotation(center,
                isLaunched ? Quaternion.LookRotation(push, up) : Quaternion.FromToRotation(Vector3.up, up));
            floor.transform.SetParent(_physicsRoot.transform, true);
            var collider = floor.AddComponent<BoxCollider>();
            collider.size = new Vector3(width, depth, isLaunched ? width * 2f : width);
            collider.excludeLayers = Physics.DefaultRaycastLayers;
        }

        private void SuspendModel(Collider[] existingColliders)
        {
            foreach (var animator in GetComponentsInChildren<Animator>())
            {
                if (!animator.enabled) continue;
                _pausedAnimators.Add(animator);
                animator.enabled = false;
            }
            foreach (var collider in existingColliders)
            {
                if (!collider.enabled) continue;
                _pausedColliders.Add(collider);
                collider.enabled = false;
            }
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (renderer.updateWhenOffscreen) continue;
                _updatedRenderers.Add(renderer);
                renderer.updateWhenOffscreen = true;
            }
        }

        internal void End()
        {
            var physicsRoot = _physicsRoot;
            if (physicsRoot == null) return;
            _physicsRoot = null;
            enabled = false;
            // Destroy는 프레임 끝이므로, 같은 프레임에 풀로 돌아가도 이전 바디를 즉시 멈춥니다.
            physicsRoot.SetActive(false);
            Destroy(physicsRoot);
            foreach (BoneFollower follower in _followers)
                follower.Restore();
            _followers.Clear();
            foreach (var renderer in _updatedRenderers)
                if (renderer != null) renderer.updateWhenOffscreen = false;
            _updatedRenderers.Clear();
            foreach (var collider in _pausedColliders)
                if (collider != null) collider.enabled = true;
            _pausedColliders.Clear();
            foreach (var animator in _pausedAnimators)
                if (animator != null) animator.enabled = true;
            _pausedAnimators.Clear();
        }

        private void OnDisable() => End();

        private void LateUpdate()
        {
            foreach (BoneFollower follower in _followers)
                follower.Apply();
        }

        /// <summary>
        /// 부위 이름의 본을 찾습니다. 그 이름이 하나면 그 본입니다(이름이 겹치지 않는 모델은 옛 동작 그대로).
        /// 같은 이름이 여럿이면 <paramref name="under"/> 아래(자신 포함)의 후보만 보고, 정확히 하나여야 합니다.
        /// 그래도 하나로 좁혀지지 않으면 어느 것이 몸인지 정할 수 없어 예외입니다(조용히 아무 본이나 고르지 않음).
        /// </summary>
        private Transform GetBone(Dictionary<string, List<Transform>> bones, string role, Transform under = null)
        {
            string boneName = UsesChapterTwoRig ? role : boneLayout == BoneLayout.Legacy ? LegacyBoneNames[role] : "DEF-" + role;
            if (!bones.TryGetValue(boneName, out var candidates))
                throw new InvalidOperationException($"[{name} 랙돌] {boneName} 본을 찾을 수 없습니다.");
            if (candidates.Count == 1)
                return candidates[0];
            if (under == null)
                throw new InvalidOperationException($"[{name} 랙돌] {boneName} 본이 {candidates.Count}개라 몸의 본을 정할 수 없습니다.");
            Transform found = null;
            int count = 0;
            foreach (Transform candidate in candidates)
            {
                if (!candidate.IsChildOf(under)) continue;
                found = candidate;
                count++;
            }
            if (count == 1)
                return found;
            if (count == 0)
                throw new InvalidOperationException($"[{name} 랙돌] {boneName} 본이 {under.name} 아래에 없습니다.");
            throw new InvalidOperationException($"[{name} 랙돌] {boneName} 본이 {count}개라 몸의 본을 정할 수 없습니다.");
        }

        // 붙임 본은 하나일 때만 따라가게 합니다. 같은 이름이 여럿이면 예외입니다(GetBone과 같은 규칙).
        private Transform FindAttachment(Dictionary<string, List<Transform>> bones, string boneName)
        {
            if (!bones.TryGetValue(boneName, out var candidates))
                return null;
            if (candidates.Count != 1)
                throw new InvalidOperationException($"[{name} 랙돌] 붙임 본 {boneName}이 {candidates.Count}개라 몸의 본을 정할 수 없습니다.");
            return candidates[0];
        }

        private void BindRigifyAttachments(Dictionary<string, List<Transform>> bones, Dictionary<string, Rigidbody> bodies)
        {
            // 별도 계층에 있는 골반·어깨 스킨과 적의 팔다리 장갑은 시작 오프셋을 유지합니다.
            foreach (string side in new[] { ".L", ".R" })
            {
                Bind("DEF-pelvis" + side, "spine");
                Bind("DEF-shoulder" + side, "spine.003");
                Bind("shoulder" + side, "spine.003");
            }
            foreach (string part in ArmoredParts)
                Bind("DEF-rigid_" + part, part);

            void Bind(string boneName, string bodyName)
            {
                Transform bone = FindAttachment(bones, boneName);
                if (bone != null)
                    _followers.Add(new BoneFollower(bodies[bodyName].transform, bone));
            }
        }

        private void BindTailBossSkin(Dictionary<string, List<Transform>> bones, Dictionary<string, Rigidbody> bodies)
        {
            // 보스의 Skin_* 본은 몸 본의 자식이 아니라 Root 직속입니다. 원본 자세의 오프셋으로 직접 연결합니다.
            foreach (var entry in bones)
            {
                string boneName = entry.Key;
                if (!boneName.StartsWith("Skin_", StringComparison.Ordinal) ||
                    boneName.EndsWith("_end", StringComparison.Ordinal)) continue;

                string bodyName = boneName.Substring(5);
                if (bodyName.StartsWith("Cloak_", StringComparison.Ordinal))
                {
                    bodyName = "Chest";
                }
                else
                {
                    // Skin_Tail_01_0 -> Tail_01, Skin_Spine_0 -> Spine. 팔·머리에는 번호가 없습니다.
                    int separator = bodyName.LastIndexOf('_');
                    if (separator >= 0 && int.TryParse(bodyName.Substring(separator + 1), out _))
                        bodyName = bodyName.Substring(0, separator);
                }

                if (!bodies.TryGetValue(bodyName, out Rigidbody body))
                    throw new InvalidOperationException($"[{name} 랙돌] 스킨 본 {boneName}에 대응하는 물리 구간 {bodyName}이 없습니다.");
                Transform bone = FindAttachment(bones, boneName);
                _followers.Add(new BoneFollower(body.transform, bone));
            }
        }

        private static void Connect(Rigidbody body, Rigidbody parent, float swing)
        {
            var joint = body.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            joint.axis = Vector3.up;
            joint.swingAxis = Vector3.right;
            joint.lowTwistLimit = new SoftJointLimit { limit = -20f };
            joint.highTwistLimit = new SoftJointLimit { limit = 20f };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = Mathf.Min(swing, 30f) };
            joint.enableProjection = true;
        }

        private readonly struct BoneFollower
        {
            private readonly Transform _body;
            private readonly Transform _bone;
            private readonly Vector3 _offset;
            private readonly Quaternion _rotationOffset;
            private readonly Vector3 _localPosition;
            private readonly Quaternion _localRotation;

            internal BoneFollower(Transform body, Transform bone)
            {
                _body = body;
                _bone = bone;
                _offset = body.InverseTransformPoint(bone.position);
                _rotationOffset = Quaternion.Inverse(body.rotation) * bone.rotation;
                _localPosition = bone.localPosition;
                _localRotation = bone.localRotation;
            }

            internal void Apply()
            {
                _bone.SetPositionAndRotation(_body.TransformPoint(_offset), _body.rotation * _rotationOffset);
            }

            internal void Restore()
            {
                if (_bone == null) return;
                _bone.SetLocalPositionAndRotation(_localPosition, _localRotation);
            }
        }
    }
}
