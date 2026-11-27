using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>
    /// 악마 도끼병·건틀릿병·낫 기병(민형님 <c>ad9037e8c</c> FBX)의 전투 외형 준비 도구입니다(2026-11-20).
    /// 테이크 → <c>.anim</c> 복사(이벤트 셋), Idle Animator Controller, 프리팹(처음 한 번), 클립 묶음 SO를 만듭니다.
    /// 유닛 외형 표·InGame 유닛 정의에는 연결하지 않습니다(유닛 정의가 아직 없음).
    /// </summary>
    /// <remarks>
    /// <para>테이크 이름이 동작 이름 규칙(<c>_Idle</c>·<c>_Attack</c>·<c>_Hit</c>)과 달라 <see cref="CharacterAnimationSetup"/> 대신 이 표로 고릅니다.
    /// 도끼병은 일반 공격 테이크가 없어 SkillAttack 테이크를 공격 칸에 씁니다(사용자 결정). 낫 기병은 카우보이처럼 몸 = 기수, 탑승물 = 말입니다.</para>
    /// <para>다시 돌리면 같은 <c>.anim</c>·Controller·묶음 SO를 덮어써 GUID와 조정한 이벤트 시각이 유지됩니다. 프리팹은 이미 있으면 Controller 연결만 다시 합니다(손으로 고친 값 보존).</para>
    /// <para>머티리얼(BaseShader)은 이 도구가 바꾸지 않습니다. 메뉴 "New 캐릭터 접지·BaseShader 머티리얼 적용"을 이어서 돌립니다.</para>
    /// </remarks>
    internal static class DemonEnemyAnimationSetup
    {
        private const string SourceRoot = "Assets/ProjectL/Resources/Characters/New/Enemy";
        private const string PrefabRoot = "Assets/ProjectL/Prefabs/Characters/New/Enemy";
        private const string BundleRoot = "Assets/ProjectL/DataBaseSO/ViewGroup/CombatPresentation/AnimationClip/Stage2/Enemy";
        private const string IdleLayerPrefix = "ClipIdle_";
        private const string EntityLayer = "Entity";
        private const string RiderRootName = "BaseHumanBone.001";

        // 원본은 Systems의 형식입니다. 이 어셈블리는 Systems를 참조하지 않아 이름으로 찾습니다.
        private const string AnimationSoType = "ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation.CombatUnitAnimationSO, ProjectL.Systems";
        private const string AnimationEventsType = "ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation.CombatAnimationEvents, ProjectL.Systems";

        private sealed class Part
        {
            public readonly string Prefix;
            public readonly string Idle;
            public readonly string Attack;
            public readonly string Hit;

            public Part(string prefix, string idle, string attack, string hit)
            {
                Prefix = prefix;
                Idle = idle;
                Attack = attack;
                Hit = hit;
            }
        }

        private sealed class Unit
        {
            public readonly string Name;
            public readonly Part Body;
            public readonly Part Mount;

            public Unit(string name, Part body, Part mount = null)
            {
                Name = name;
                Body = body;
                Mount = mount;
            }
        }

        private static readonly Unit[] Units =
        {
            new Unit("DemonAxe", new Part("DemonAxe",
                "DemonAxe_Idle_Cartoon_Extreme", "DemonAxe_SkillAttack_Cartoon_Extreme_Charge040", "DemonAxe_Hit_Cartoon")),
            new Unit("DemonGauntlet", new Part("DemonGauntlet",
                "DemonGauntlet_BoxingGuard_Idle", "DemonGauntlet_DoublePunch_Attack", "DemonGauntlet_Hit")),
            new Unit("DemonScythe",
                new Part("DemonScythe",
                    "DemonScythe_Rider_CombatIdle_Shoulder", "DemonScythe_Mounted_CartoonSlash_MovingCharge", "DemonScythe_Mounted_HeavyHit"),
                new Part("DemonHorse",
                    "DemonHorse_CombatIdle", "DemonHorse_MovingCharge_Brace", "DemonHorse_Mounted_HeavyHit")),
        };

        [MenuItem("ProjectL/Animation/악마 도끼·건틀릿·낫 기병 준비 (클립·프리팹·묶음 SO)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("[DemonEnemyAnimationSetup] 에셋 작업은 편집 모드에서 실행합니다.");
            Type soType = RequireType(AnimationSoType);
            Type eventsType = RequireType(AnimationEventsType);
            int layer = LayerMask.NameToLayer(EntityLayer);
            if (layer < 0)
                throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 레이어가 없습니다: {EntityLayer}");

            foreach (Unit unit in Units)
                Setup(unit, soType, eventsType, layer);
            AssetDatabase.SaveAssets();
            Debug.Log("[DemonEnemyAnimationSetup] 완료. 이어서 \"New 캐릭터 접지·BaseShader 머티리얼 적용\"을 돌리고, 몸 상자·이벤트 시각을 확인하세요.");
        }

        private static void Setup(Unit unit, Type soType, Type eventsType, int layer)
        {
            string source = $"{SourceRoot}/{unit.Name}/{unit.Name}.fbx";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            if (model == null)
                throw new InvalidOperationException($"[DemonEnemyAnimationSetup] FBX가 없습니다: {source}");
            string folder = EnsureFolder($"{PrefabRoot}/{unit.Name}");
            string output = EnsureFolder($"{folder}/Animation");
            string prefabPath = $"{folder}/{unit.Name}.prefab";

            var takes = new List<AnimationClip>();
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(source))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    takes.Add(clip);

            string riderPath = unit.Mount == null ? null : FindPath(model.transform, RiderRootName, source);
            Clips body = CopyPart(unit.Body, takes, output, source, events: true);
            Clips mount = unit.Mount == null ? null : CopyPart(unit.Mount, takes, output, source, events: false);
            foreach (AnimationClip clip in body.All) StripCurves(clip, riderPath, keepRider: true);
            if (mount != null)
                foreach (AnimationClip clip in mount.All) StripCurves(clip, riderPath, keepRider: false);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) prefab = CreatePrefab(model, prefabPath, eventsType, layer);
            AnimatorController controller = BuildController($"{output}/{unit.Name}.controller", body.Idle, mount?.Idle);
            BindController(prefabPath, controller);
            WriteBundle(soType, $"{BundleRoot}/CombatUnitAnimation_{unit.Name}.asset", body, mount);
            Debug.Log($"[DemonEnemyAnimationSetup] {unit.Name}: 프리팹 {AssetDatabase.GetAssetPath(prefab)}, Controller {AssetDatabase.GetAssetPath(controller)}");
        }

        private sealed class Clips
        {
            public AnimationClip Idle;
            public AnimationClip Attack;
            public AnimationClip Hit;
            public IEnumerable<AnimationClip> All => new[] { Idle, Attack, Hit };
        }

        private static Clips CopyPart(Part part, List<AnimationClip> takes, string output, string source, bool events)
        {
            var clips = new Clips
            {
                Idle = CharacterClipCopier.Copy(FindTake(takes, part.Idle, source), output, out _, false, part.Prefix + "_Idle"),
                Attack = CharacterClipCopier.Copy(FindTake(takes, part.Attack, source), output, out _, events, part.Prefix + "_Attack"),
                Hit = CharacterClipCopier.Copy(FindTake(takes, part.Hit, source), output, out _, events, part.Prefix + "_Hit"),
            };
            SetLoop(clips.Idle, true);
            SetLoop(clips.Attack, false);
            SetLoop(clips.Hit, false);
            if (!events)
            {
                // 탑승물(부속) 클립에는 이벤트를 찍지 않습니다(CombatUnitAnimationRules.RequireCompanionClips).
                AnimationUtility.SetAnimationEvents(clips.Attack, Array.Empty<AnimationEvent>());
                AnimationUtility.SetAnimationEvents(clips.Hit, Array.Empty<AnimationEvent>());
            }
            return clips;
        }

        private static AnimationClip FindTake(List<AnimationClip> takes, string take, string source)
        {
            AnimationClip found = takes.Find(clip => clip.name == take || clip.name.EndsWith("|" + take, StringComparison.Ordinal));
            if (found == null)
                throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 테이크가 없습니다: {source}, {take}. 있는 것: "
                    + string.Join(", ", takes.ConvertAll(clip => clip.name)));
            return found;
        }

        private static void SetLoop(AnimationClip clip, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        /// <summary>
        /// 루트 곡선(경로 빈 Transform)을 지우고, 기수·말이 한 FBX에 든 경우 서로의 곡선을 지웁니다.
        /// 몸·탑승물은 같은 곡선을 움직이면 안 되기 때문입니다(CombatUnitAnimationRules.RequireNoSharedCurves). 움직이던 곡선을 지우면 경고합니다.
        /// </summary>
        private static void StripCurves(AnimationClip clip, string riderPath, bool keepRider)
        {
            var removed = new List<EditorCurveBinding>();
            var moving = new List<string>();
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                bool root = binding.path.Length == 0 && binding.type == typeof(Transform);
                bool other = riderPath != null && IsUnder(binding.path, riderPath) != keepRider;
                if (!root && !other) continue;
                removed.Add(binding);
                if (Moves(AnimationUtility.GetEditorCurve(clip, binding)))
                    moving.Add($"{binding.path}.{binding.propertyName}");
            }
            foreach (EditorCurveBinding binding in removed)
                AnimationUtility.SetEditorCurve(clip, binding, null);
            if (removed.Count > 0) EditorUtility.SetDirty(clip);
            if (moving.Count > 0)
                Debug.LogWarning($"[DemonEnemyAnimationSetup] {clip.name}: 움직이던 곡선 {moving.Count}개를 지웠습니다(루트이거나 다른 부분 뼈). "
                    + string.Join(", ", moving.GetRange(0, Math.Min(moving.Count, 12))));
        }

        private static bool IsUnder(string path, string rootPath) =>
            path == rootPath || path.StartsWith(rootPath + "/", StringComparison.Ordinal);

        private static bool Moves(AnimationCurve curve)
        {
            if (curve == null || curve.length < 2) return false;
            float first = curve.keys[0].value;
            foreach (Keyframe key in curve.keys)
                if (Mathf.Abs(key.value - first) > 0.0001f) return true;
            return false;
        }

        private static string FindPath(Transform root, string name, string source)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    return AnimationUtility.CalculateTransformPath(child, root);
            throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 기수 뼈대 루트가 없습니다: {source}, {name}");
        }

        private static GameObject CreatePrefab(GameObject model, string path, Type eventsType, int layer)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                root.name = Path.GetFileNameWithoutExtension(path);
                root.transform.localPosition = Vector3.zero;
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = layer;

                // 몸 상자: 가로·세로는 한 칸(1), 높이는 렌더러 경계입니다. 값은 프리팹에서 조정합니다.
                Bounds bounds = MeasureBounds(root);
                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box == null) box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(1f, Mathf.Max(0.1f, bounds.size.y), 1f);
                box.center = new Vector3(0f, bounds.center.y, 0f);

                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.applyRootMotion = false;
                if (root.GetComponent(eventsType) == null) root.AddComponent(eventsType);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success)
                    throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 프리팹 저장 실패: {path}");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Bounds MeasureBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 렌더러가 없습니다: {root.name}");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static AnimatorController BuildController(string path, AnimationClip idle, AnimationClip mountIdle)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            SetIdle(controller.layers[0].stateMachine, idle);
            if (mountIdle != null)
            {
                string layerName = IdleLayerPrefix + mountIdle.name;
                int index = Array.FindIndex(controller.layers, layer => layer.name == layerName);
                if (index < 0)
                {
                    controller.AddLayer(layerName);
                    index = controller.layers.Length - 1;
                }
                AnimatorControllerLayer[] layers = controller.layers;
                layers[index].defaultWeight = 1f;
                SetIdle(layers[index].stateMachine, mountIdle);
                controller.layers = layers;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void SetIdle(AnimatorStateMachine machine, AnimationClip clip)
        {
            AnimatorState state = machine.defaultState;
            if (state == null) state = machine.AddState(clip.name);
            state.motion = clip;
            state.name = clip.name;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
        }

        private static void BindController(string prefabPath, AnimatorController controller)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Animator[] animators = root.GetComponentsInChildren<Animator>(true);
                if (animators.Length != 1)
                    throw new InvalidOperationException($"[DemonEnemyAnimationSetup] Animator가 하나가 아닙니다: {prefabPath}, {animators.Length}개");
                animators[0].runtimeAnimatorController = controller;
                animators[0].applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                if (!success)
                    throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 프리팹 저장 실패: {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WriteBundle(Type soType, string path, Clips body, Clips mount)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            ScriptableObject asset = AssetDatabase.LoadAssetAtPath(path, soType) as ScriptableObject;
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance(soType);
                AssetDatabase.CreateAsset(asset, path);
            }
            var serialized = new SerializedObject(asset);
            SetMain(serialized, "attack", body.Attack, mount?.Attack);
            SetMain(serialized, "hit", body.Hit, mount?.Hit);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void SetMain(SerializedObject serialized, string slot, AnimationClip body, AnimationClip mount)
        {
            Require(serialized, $"{slot}.main.body").objectReferenceValue = body;
            Require(serialized, $"{slot}.main.mount").objectReferenceValue = mount;
            Require(serialized, $"{slot}.main.companions").arraySize = 0;
        }

        private static SerializedProperty Require(SerializedObject serialized, string path) =>
            serialized.FindProperty(path)
            ?? throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 묶음 SO 칸이 없습니다: {path}");

        private static Type RequireType(string name) =>
            Type.GetType(name) ?? throw new InvalidOperationException($"[DemonEnemyAnimationSetup] 형식을 찾지 못했습니다: {name}");

        private static string EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return path;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            return path;
        }
    }
}
