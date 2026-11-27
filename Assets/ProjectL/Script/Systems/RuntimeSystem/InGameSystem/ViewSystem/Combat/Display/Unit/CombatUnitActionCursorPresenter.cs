using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>선택한 아군의 남은 일반 행동을 유닛 위 프리팹으로 표시합니다.</summary>
    internal sealed class CombatUnitActionCursorPresenter
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int EdgeId = Shader.PropertyToID("_Edge");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private readonly Func<EntityId, Transform> _anchorOf;
        private readonly GameObject _prefab;
        private readonly Vector3 _offset;
        private readonly Material _movedMaterial;
        private readonly Dictionary<Transform, CursorEntry> _cursors = new();
        private readonly HashSet<Transform> _shown = new();

        internal CombatUnitActionCursorPresenter(Func<EntityId, Transform> anchorOf, GameObject prefab, Vector3 offset,
            Material movedMaterial)
        {
            _anchorOf = anchorOf ?? throw new ArgumentNullException(nameof(anchorOf));
            _prefab = prefab != null ? prefab : throw new ArgumentNullException(nameof(prefab));
            ValidateMovedMaterial(movedMaterial);
            _movedMaterial = movedMaterial;
            _offset = offset;
        }

        internal static void ValidateMovedMaterial(Material movedMaterial)
        {
            if (movedMaterial == null) throw new ArgumentNullException(nameof(movedMaterial));
            if (!movedMaterial.HasColor(TintId) || !movedMaterial.HasColor(EdgeId))
                throw new InvalidOperationException($"[CombatUnitActionCursorPresenter] 이동 후 머티리얼 '{movedMaterial.name}'에 _Tint와 _Edge 색 속성이 필요합니다.");
        }

        internal void Refresh(IReadOnlyList<CharacterData> characters, CombatTurnFacts turn, CombatFlowPhase phase,
            EntityId selectedActorId)
        {
            if (characters == null) throw new ArgumentNullException(nameof(characters));
            if (turn == null) throw new ArgumentNullException(nameof(turn));
            _shown.Clear();
            if (phase == CombatFlowPhase.PlayerInput && turn.StagePhase == StagePhase.Combat &&
                turn.ControllerPhase == CombatControllerPhase.Player)
            {
                for (int i = 0; i < characters.Count; i++)
                {
                    CharacterData character = characters[i];
                    if (character.Owner != Owner.Player || character.Area != CharacterRuntimeArea.Field ||
                        character.Health.IsDead ||
                        !(UnitActionUseRules.CanStartMove(character.ActionUse) || UnitActionUseRules.CanStartAttack(character.ActionUse)))
                        continue;

                    Transform anchor = _anchorOf(character.EntityId);
                    if (anchor == null) continue;

                    if (!_cursors.TryGetValue(anchor, out CursorEntry cursor))
                    {
                        cursor = Create(anchor);
                        _cursors.Add(anchor, cursor);
                    }
                    cursor.SetMoved(character.ActionUse == UnitActionUse.Moved);
                    bool selected = character.EntityId == selectedActorId;
                    if (selected)
                    {
                        cursor.SetArrowHeight(character.Stats.Category.Key == CategoryKey.Rider);
                        _shown.Add(anchor);
                    }
                    cursor.SetVisible(selected);
                }
            }

            foreach (KeyValuePair<Transform, CursorEntry> pair in _cursors)
                if (!_shown.Contains(pair.Key)) pair.Value.SetVisible(false);
        }

        internal void Clear()
        {
            _shown.Clear();
            foreach (CursorEntry cursor in _cursors.Values) cursor.SetVisible(false);
        }

        internal void Hide(Transform anchor)
        {
            if (anchor != null && _cursors.TryGetValue(anchor, out CursorEntry cursor))
                cursor.SetVisible(false);
        }

        internal void Forget(Transform anchor)
        {
            if (anchor == null || !_cursors.TryGetValue(anchor, out CursorEntry cursor)) return;
            _cursors.Remove(anchor);
            _shown.Remove(anchor);
            DestroyCursor(cursor.Instance);
        }

        internal void Release()
        {
            Clear();
            foreach (CursorEntry cursor in _cursors.Values)
                DestroyCursor(cursor.Instance);
            _cursors.Clear();
        }

        private static void DestroyCursor(GameObject cursor)
        {
            if (cursor == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(cursor);
            else UnityEngine.Object.DestroyImmediate(cursor);
        }

        private CursorEntry Create(Transform anchor)
        {
            GameObject cursor = UnityEngine.Object.Instantiate(_prefab);
            try
            {
                // 머리 위 커서는 유닛 몸체가 아니므로 튜토리얼 모델 경계에서 제외합니다.
                if (cursor.GetComponent<UnitModelBoundsExclusion>() == null)
                    cursor.AddComponent<UnitModelBoundsExclusion>();
                // 유닛별 모델 배율은 상속하지 않고, 프리팹 월드 크기를 보존한 채 이동·회전만 따라갑니다.
                cursor.transform.rotation = anchor.rotation * _prefab.transform.localRotation;
                cursor.transform.SetParent(anchor, true);
                // 프리팹 루트의 원점이 임의 위치여도 보이는 형상의 중심을 머리 위에 맞춥니다.
                Renderer[] renderers = cursor.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                    throw new InvalidOperationException($"[CombatUnitActionCursorPresenter] 커서 프리팹 '{_prefab.name}'에 Renderer가 필요합니다.");
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                cursor.transform.position += anchor.position + _offset - bounds.center;
                // 월드 커서는 포인터 대상이 아닙니다. 프리팹의 Collider가 유닛 클릭을 가리지 않게 합니다.
                Collider[] colliders = cursor.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
                var entry = new CursorEntry(cursor, renderers, _movedMaterial);
                entry.SetVisible(false);
                return entry;
            }
            catch
            {
                DestroyCursor(cursor);
                throw;
            }
        }

        private sealed class CursorEntry
        {
            private const float RiderArrowLocalY = 3.3f;
            private readonly List<(Renderer Renderer, int Index, MaterialPropertyBlock Original, MaterialPropertyBlock Moved)> _slots = new();
            private readonly ParticleSystem[] _particles;
            private readonly Transform _arrow;
            private readonly float _defaultArrowLocalY;
            private bool _isMoved;

            internal GameObject Instance { get; }

            internal CursorEntry(GameObject instance, Renderer[] renderers, Material movedMaterial)
            {
                Instance = instance;
                // SelectTileArrow의 자식에만 높이 보정을 적용합니다. 기존 Unit Cursor에는 이 자식이 없습니다.
                _arrow = instance.transform.Find("Arrow");
                if (_arrow != null) _defaultArrowLocalY = _arrow.localPosition.y;
                Color tint = movedMaterial.GetColor(TintId);
                Color edge = movedMaterial.GetColor(EdgeId);
                foreach (Renderer renderer in renderers)
                {
                    Material[] materials = renderer.sharedMaterials;
                    if (materials.Length == 0)
                        throw new InvalidOperationException($"[CombatUnitActionCursorPresenter] 커서 Renderer '{renderer.name}'에 머티리얼이 필요합니다.");
                    for (int index = 0; index < materials.Length; index++)
                    {
                        Material material = materials[index];
                        if (material == null)
                            throw new InvalidOperationException($"[CombatUnitActionCursorPresenter] 커서 Renderer '{renderer.name}'의 머티리얼 슬롯 {index}이 비어 있습니다.");

                        int property = material.HasColor(TintId) ? TintId
                            : material.HasColor(BaseColorId) ? BaseColorId
                            : material.HasColor(ColorId) ? ColorId : 0;
                        if (property == 0)
                            throw new InvalidOperationException($"[CombatUnitActionCursorPresenter] 커서 Renderer '{renderer.name}'의 머티리얼 '{material.name}'에 _Tint, _BaseColor 또는 _Color가 필요합니다.");

                        var original = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(original, index);
                        var moved = new MaterialPropertyBlock();
                        // 슬롯별 블록이 비어 있으면 Renderer 전체에 적용되던 값을 보존합니다.
                        if (original.isEmpty) renderer.GetPropertyBlock(moved);
                        else renderer.GetPropertyBlock(moved, index);
                        moved.SetColor(property, tint);
                        if (property == TintId && material.HasColor(EdgeId))
                            moved.SetColor(EdgeId, edge);
                        _slots.Add((renderer, index, original, moved));
                    }
                }
                _particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                // 유닛에 부착한 커서는 이미 방출된 입자도 유닛과 함께 이동해야 합니다.
                foreach (ParticleSystem particle in _particles)
                {
                    ParticleSystem.MainModule main = particle.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                }
            }

            internal void SetArrowHeight(bool isRider)
            {
                if (_arrow == null) return;
                Vector3 position = _arrow.localPosition;
                float height = isRider ? RiderArrowLocalY : _defaultArrowLocalY;
                if (position.y == height) return;
                position.y = height;
                _arrow.localPosition = position;
            }

            internal void SetMoved(bool moved)
            {
                if (_isMoved == moved) return;
                foreach (var slot in _slots)
                {
                    MaterialPropertyBlock block = moved ? slot.Moved : slot.Original;
                    slot.Renderer.SetPropertyBlock(block.isEmpty ? null : block, slot.Index);
                }
                _isMoved = moved;
            }

            internal void SetVisible(bool visible)
            {
                if (Instance == null || Instance.activeSelf == visible) return;

                // SelectTileArrow는 자동 재생이 꺼져 있으므로 커서가 보이는 동안만 파티클을 재생합니다.
                if (!visible)
                {
                    foreach (ParticleSystem particle in _particles)
                        particle.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    SetArrowHeight(isRider: false);
                }
                Instance.SetActive(visible);
                if (visible)
                {
                    foreach (ParticleSystem particle in _particles)
                        if (particle.gameObject.activeInHierarchy) particle.Play(withChildren: false);
                }
            }
        }
    }
}
