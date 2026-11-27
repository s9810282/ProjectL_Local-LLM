using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Pieces;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Presentation.Movement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 용암 사슬 외형의 수명을 소유하고, 스냅샷의 정지 모습과 사건의 이동을 같은 머리에 표시합니다.
    /// 경고 동안에는 Core가 게시한 예고 경로(<see cref="LavaChainGimmickState.WarningPath"/>) 전체를 강조하고 가운데 칸에 느낌표 하나를 놓습니다.
    /// </summary>
    internal sealed class FieldLavaChainPresenter : ICombatLavaChainField
    {
        private static readonly uint OutlineRenderingLayer = RenderingLayerMask.GetMask("LavaChainOutline");

        private readonly FieldView _field;
        private readonly Transform _fieldRoot;
        private readonly LavaChainVisualData _settings;
        private readonly IColorSystemService _colors;
        private readonly FieldCellMarkers _warningMarks;
        private readonly CellCoord[] _warningMarkCell = new CellCoord[1];
        private GameObject _marker;
        private FieldLavaChainBody _body;
        private FieldLavaChainHeadAnimator _animator;
        private FieldLavaChainMotion _motion;
        // 이번 발동에서 아직 첫 뻗기 조각을 만들지 않았는지입니다. 새 움직임을 만들 때 켜고 첫 뻗기 조각이 가져갑니다.
        private bool _launchPending;
        private int _gimmickId;
        private float _tipOffset;

        internal FieldLavaChainPresenter(FieldView field, LavaChainVisualData settings, IColorSystemService colors)
        {
            _field = field != null ? field : throw new ArgumentNullException(nameof(field));
            _colors = colors ?? throw new ArgumentNullException(nameof(colors));
            _fieldRoot = field.CellsRoot;
            // 값 검사는 표가 DB를 만들 때 끝냈습니다(LavaChainVisualData 생성자). 표지 프리팹은 비울 수 없습니다.
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _warningMarks = new FieldCellMarkers(_fieldRoot, settings.WarningMarkPrefab, settings.WarningMarkSize,
                settings.WarningMarkLift, FieldSortingOrders.LavaChainWarningMark);
        }

        internal void Render(StageGimmickStateSet gimmicks, FieldGridMapper mapper)
        {
            // 상태 집합은 기믹 종류별로 하나만 허용합니다. 같은 ID의 새 스냅샷에서는 외형을 재사용합니다.
            for (int i = 0; i < gimmicks.Entries.Count; i++)
            {
                if (gimmicks.Entries[i] is not LavaChainGimmickState chain) continue;
                ShowState(chain, mapper);
                return;
            }
            Clear();
        }

        public void ShowState(LavaChainGimmickState state, FieldGridMapper mapper)
        {
            EndMotion();
            if (_marker == null || _gimmickId != state.Id.Value)
            {
                Clear();
                Create(state.Id.Value);
            }
            _body.Hide();
            _marker.transform.localPosition = mapper.CellSurfaceToLocal(state.HeadCell) + Vector3.up * _settings.SurfaceLift;
            // 경고 중에는 머리가 정해진 방향을 바라봅니다.
            if (state.IsWarning && state.Heading is CellCoord heading)
                _marker.transform.localRotation = Quaternion.LookRotation(mapper.StepToLocal(heading), Vector3.up);
            if (state.WarningPath.Count == 0)
            {
                ClearWarning();
                return;
            }
            // 짝수 길이와 대각선에서도 표지 전체가 실제 경고 칸 위에 놓이도록 가운데 칸을 고릅니다.
            _warningMarkCell[0] = state.WarningPath[state.WarningPath.Count / 2];
            _warningMarks.Show(_warningMarkCell, mapper);
            _field.SetLayerCells(FieldHighlightLayer.LavaChainWarning, state.WarningPath);
        }

        // 사슬이 뻗기 시작하거나 외형을 정리할 때 예고 표지·강조를 함께 끕니다.
        private void ClearWarning()
        {
            _warningMarks.Clear();
            _field.ClearLayer(FieldHighlightLayer.LavaChainWarning);
        }

        public ICombatPresentationPiece CreateMove(CombatLavaChainEvent chain, FieldGridMapper mapper,
            CombatLavaChainContactEvent contact, CombatBody? recipient)
        {
            if (_motion == null || !ReferenceEquals(_motion.Chain, chain))
            {
                if (contact == null && chain.HeadPath.Count == 1)
                {
                    ShowState(chain.Final, mapper);
                    return null;
                }
                ShowState(chain.Expected, mapper);
                // 사슬이 뻗기 시작하면 예고는 끝납니다.
                ClearWarning();
                _motion = new FieldLavaChainMotion(chain, mapper, mapper.SurfaceOffset(_settings.SurfaceLift),
                    _marker.transform, _body, KickHead);
                _animator.Motion = _motion;
                _launchPending = true;
            }
            float target = contact == null ? _motion.FinalDistance : _motion.ContactDistance(contact, mapper, recipient, _tipOffset);
            // 같은 칸의 두 번째 대상은 이미 머리에 닿아 있습니다.
            if (contact != null && target == _motion.HeadDistance)
                return null;
            // 발동에서 처음 앞으로 뻗는 조각만 제자리 회전으로 기다립니다. 접촉 사이에 다시 뻗을 때는 바로 뻗습니다.
            float windup = 0f;
            if (_launchPending && target > _motion.HeadDistance)
            {
                windup = _settings.LaunchWindupSeconds;
                _launchPending = false;
            }
            return new CombatLavaChainMovePiece(_motion, target, contact == null,
                windup, _settings.ExtendSpeed, _settings.RetractSpeed, _settings.RetractHoldSeconds, _settings.RetractFeel);
        }

        // 회수가 끝나 마지막 고리가 들어간 순간 머리를 튕깁니다. 외형을 정리한 뒤 늦게 불려도 안전합니다.
        private void KickHead()
        {
            if (_animator != null) _animator.Kick();
        }

        public void EndMotion()
        {
            _motion?.Close();
            _motion = null;
            _launchPending = false;
            if (_animator != null) _animator.Motion = null;
        }

        private void Create(int id)
        {
            _marker = new GameObject($"FieldLavaChain_{id}");
            try
            {
                _marker.transform.SetParent(_fieldRoot, false);
                // Head는 몸통과 공유하는 머리 좌표이고, 외형은 자식 HeadMesh가 그립니다. 오르내림·드릴 회전은 외형만 움직여 몸통은 따라 돌지 않습니다.
                var head = new GameObject("Head");
                head.transform.SetParent(_marker.transform, false);
                Transform source = _settings.SourceRenderer.transform;
                // 마커의 원점이 HeadAnchor입니다. 마커를 회전해도 기준점은 칸 중심에 남습니다.
                head.transform.SetLocalPositionAndRotation(
                    (source.localPosition - _settings.HeadAnchor.localPosition) * _settings.HeadScale, source.localRotation);
                head.transform.localScale = source.localScale * _settings.HeadScale;
                // 원본 머리 메시의 뾰족한 끝은 로컬 -Z 쪽입니다. 앵커에서 끝까지의 길이도 외형에서 얻습니다.
                Bounds bounds = _settings.HeadMesh.bounds;
                var tip = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
                _tipOffset = _marker.transform.InverseTransformPoint(head.transform.TransformPoint(tip)).z;
                var visual = new GameObject("HeadMesh", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(head.transform, false);
                visual.GetComponent<MeshFilter>().sharedMesh = _settings.HeadMesh;
                var headRenderer = visual.GetComponent<MeshRenderer>();
                headRenderer.sharedMaterial = _settings.SourceRenderer.sharedMaterial;
                headRenderer.renderingLayerMask |= OutlineRenderingLayer;
                headRenderer.allowOcclusionWhenDynamic = false;
                _body = new FieldLavaChainBody(head.transform, _settings, headRenderer, _colors);
                _animator = _marker.AddComponent<FieldLavaChainHeadAnimator>();
                // 드릴 축은 머리 메시 가운데를 지나는 진행 축(머리 좌표 Z)입니다. 메시가 원점에서 비켜 있어도 제자리에서 돕니다.
                _animator.Configure(_fieldRoot, head.transform, visual.transform, bounds.center, _settings);
                _gimmickId = id;
            }
            catch
            {
                Clear();
                throw;
            }
        }

        internal void Clear()
        {
            try
            {
                EndMotion();
                _warningMarks.Release();
                _field.ClearLayer(FieldHighlightLayer.LavaChainWarning);
            }
            finally
            {
                // 몸통이 고리별로 나눠 만든 메시는 마커를 지워도 남으므로 따로 지웁니다.
                _body?.Release();
                _body = null;
                // 머리 연출 컴포넌트는 마커와 함께 없어집니다.
                _animator = null;
                if (_marker != null)
                {
                    _marker.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(_marker);
                    else Object.DestroyImmediate(_marker);
                    _marker = null;
                }
            }
        }
    }
}
