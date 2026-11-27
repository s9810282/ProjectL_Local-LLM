using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.MeshSystem;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Field
{
    /// <summary>
    /// 바닥에 눕힌 굵은 블록 화살표 하나(몸통 + 넓은 촉, 속은 채우고 둘레에 어두운 겉선)를 그립니다(보스 패턴 큰 화살표 설계 BA1).
    /// 받은 시작·끝·크기만 그리며, 어느 칸을 덮을지·얼마나 클지는 <see cref="FieldPatternArrows"/>가 정합니다.
    /// </summary>
    /// <remarks>
    /// 몸통은 길이 1·폭 1인 사각형 메시(<see cref="SingleLineCreateData"/>), 촉은 공용 삼각형(<see cref="FieldArrowhead"/>)이고,
    /// 둘 다 메시를 만들 때 한 번 넣은 뒤 자세·배율만 바꿉니다(매 프레임 하는 일 없음, 다시 그려도 메시를 새로 만들지 않음).
    /// 겉선은 같은 모양을 조금 크게 한 어두운 화살표를 채움 아래에 둔 것입니다. 재질이 불투명이라 깊이로 채움이 겉선 위에 보입니다.
    /// 그림자는 드리우지도 받지도 않습니다. 좌표는 부모(필드 셀 루트) 로컬입니다.
    /// </remarks>
    internal sealed class FieldBlockArrow : IDisposable
    {
        // 겉선(아래)과 채움(위) 사이 높이 차입니다. 같은 불투명 재질이라 높이가 같으면 두 색이 깜빡이며 섞입니다.
        private const float FillAboveOutline = 0.004f;
        // 몸통 끝을 촉 안으로 들이는 길이(촉 길이 대비)입니다. 몸통과 촉 사이에 틈이 보이지 않게 겹칩니다.
        // 그 자리의 촉 너비는 밑변의 (1 - 이 값)이라, 몸통 폭이 그보다 좁아야 몸통 모서리가 촉 밖으로 나오지 않습니다(필드 설정 검사가 몸통 비율을 막음).
        internal const float ShaftIntoHead = 0.25f;
        // 겉선 색 = 채움 색을 검정 쪽으로 이만큼 섞은 색입니다(값을 따로 두지 않음, 큰 화살표 설계 §4).
        private const float OutlineDarken = 0.55f;

        private Shaft _outlineShaft;
        private Shaft _fillShaft;
        private FieldArrowhead _outlineHead;
        private FieldArrowhead _fillHead;

        internal FieldBlockArrow(Transform parent, string name, Material material, IMeshSystemService meshes, IColorSystemService colors)
        {
            if (parent == null)
                throw new ArgumentNullException(nameof(parent));
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("[FieldBlockArrow] 오브젝트 이름이 필요합니다.", nameof(name));
            if (material == null)
                throw new ArgumentNullException(nameof(material));
            if (meshes == null)
                throw new ArgumentNullException(nameof(meshes));
            if (colors == null)
                throw new ArgumentNullException(nameof(colors));

            try
            {
                // 만드는 차례 = 그리는 높이 차례(겉선 → 채움)와 같게 둡니다. 촉의 길이·너비는 ShowSized가 매번 정하므로 만들 때 값은 자리값입니다.
                _outlineShaft = new Shaft(parent, name + "_OutlineShaft", material, meshes, colors);
                _outlineHead = new FieldArrowhead(parent, name + "_OutlineHead", material, 1f, 1f, meshes, colors);
                _fillShaft = new Shaft(parent, name + "_FillShaft", material, meshes, colors);
                _fillHead = new FieldArrowhead(parent, name + "_FillHead", material, 1f, 1f, meshes, colors);
            }
            catch (Exception error)
            {
                try
                {
                    Dispose();
                }
                catch (Exception releaseError)
                {
                    throw new AggregateException("[FieldBlockArrow] 구성과 정리에 실패했습니다.", error, releaseError);
                }
                throw;
            }
        }

        /// <summary>
        /// 꼬리 끝 <paramref name="start"/>에서 꼭지 <paramref name="end"/>까지 화살표를 그립니다(높이 포함, 필드 로컬). 촉 밑변 너비는 <paramref name="headWidth"/>,
        /// 몸통 폭은 <paramref name="shaftWidth"/>, 촉 길이는 <paramref name="headLength"/>이고, 겉선은 둘레로 <paramref name="outline"/>만큼 나옵니다(0이면 겉선 없음).
        /// 길이가 촉보다 짧으면 숨깁니다. 색은 값이 바뀔 때만 ColorSystem에 넣습니다.
        /// </summary>
        internal void Show(Vector3 start, Vector3 end, float headWidth, float shaftWidth, float headLength, float outline, Color color)
        {
            if (_fillHead == null)
                throw new InvalidOperationException("[FieldBlockArrow] 해제한 화살표는 표시할 수 없습니다.");
            if (!float.IsFinite(headWidth) || headWidth <= 0f)
                throw new ArgumentOutOfRangeException(nameof(headWidth));
            if (!float.IsFinite(shaftWidth) || shaftWidth <= 0f)
                throw new ArgumentOutOfRangeException(nameof(shaftWidth));
            if (!float.IsFinite(headLength) || headLength <= 0f)
                throw new ArgumentOutOfRangeException(nameof(headLength));
            if (!float.IsFinite(outline) || outline < 0f)
                throw new ArgumentOutOfRangeException(nameof(outline));

            Vector3 along = new Vector3(end.x - start.x, 0f, end.z - start.z);
            float length = along.magnitude;
            if (length <= headLength)
            {
                Clear();
                return;
            }

            Vector3 forward = along / length;
            Vector3 up = Vector3.up * FillAboveOutline;
            // 촉 밑변 자리입니다. 몸통은 밑변을 지나 촉 안으로 조금 더 들어갑니다.
            Vector3 headBase = start + (forward * (length - headLength));
            Vector3 shaftEnd = headBase + (forward * (headLength * ShaftIntoHead));

            _fillShaft.Show(start + up, shaftEnd + up, shaftWidth, color);
            _fillHead.ShowSized(end + up, forward, headLength, headWidth, color);

            if (outline <= 0f)
            {
                _outlineShaft.Clear();
                _outlineHead.Clear();
                return;
            }

            // 겉선 촉은 채움 촉과 닮은 삼각형을 내심 기준으로 키운 것입니다. 그러면 세 변 모두 겉선 두께가 같습니다.
            float side = Mathf.Sqrt((headWidth * 0.5f * headWidth * 0.5f) + (headLength * headLength));
            float inradius = headWidth * headLength / (headWidth + (2f * side));
            float grow = (inradius + outline) / inradius;
            float outerLength = headLength * grow;
            Vector3 outerBase = headBase - (forward * outline);
            Color dark = Color.Lerp(color, Color.black, OutlineDarken);
            dark.a = 1f;
            _outlineShaft.Show(start - (forward * outline), shaftEnd, shaftWidth + (2f * outline), dark);
            _outlineHead.ShowSized(outerBase + (forward * outerLength), forward, outerLength, headWidth * grow, dark);
        }

        /// <summary>화살표를 숨깁니다. 반복 호출·해제 후에도 안전합니다.</summary>
        internal void Clear()
        {
            _outlineShaft?.Clear();
            _fillShaft?.Clear();
            _outlineHead?.Clear();
            _fillHead?.Clear();
        }

        /// <summary>네 부분의 핸들·오브젝트를 모두 거둡니다. 일부 해제가 실패해도 나머지를 계속하고 실패를 모아 한 번 던집니다. 반복 호출에도 안전합니다.</summary>
        public void Dispose()
        {
            List<Exception> errors = null;
            Shaft outlineShaft = _outlineShaft;
            Shaft fillShaft = _fillShaft;
            FieldArrowhead outlineHead = _outlineHead;
            FieldArrowhead fillHead = _fillHead;
            _outlineShaft = null;
            _fillShaft = null;
            _outlineHead = null;
            _fillHead = null;
            outlineShaft?.Dispose(ref errors);
            fillShaft?.Dispose(ref errors);
            DisposeHead(outlineHead, ref errors);
            DisposeHead(fillHead, ref errors);
            if (errors != null)
                throw new AggregateException("[FieldBlockArrow] 해제 중 실패했습니다.", errors);
        }

        private static void DisposeHead(FieldArrowhead head, ref List<Exception> errors)
        {
            try
            {
                head?.Dispose();
            }
            catch (Exception error)
            {
                (errors ??= new List<Exception>()).Add(error);
            }
        }

        /// <summary>몸통 사각형 하나입니다. 길이·폭 1인 메시를 한 번 넣고 자세·배율로 늘립니다.</summary>
        private sealed class Shaft
        {
            private GameObject _gameObject;
            private MeshRenderer _renderer;
            private IMeshRenderHandle _mesh;
            private IColorHandle _color;
            private Color? _shownColor;

            internal Shaft(Transform parent, string name, Material material, IMeshSystemService meshes, IColorSystemService colors)
            {
                if (!material.HasProperty(MaterialBaseTypeKey.MainColor.Name))
                    throw new InvalidOperationException($"[FieldBlockArrow] 화살표 재질에 _BaseColor가 없습니다: {material.name}");
                _gameObject = new GameObject(name);
                _gameObject.transform.SetParent(parent, false);
                MeshFilter filter = _gameObject.AddComponent<MeshFilter>();
                _renderer = _gameObject.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
                _renderer.enabled = false;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                try
                {
                    _mesh = meshes.Register(filter)
                        ?? throw new InvalidOperationException("[FieldBlockArrow] 몸통 메시를 등록하지 못했습니다.");
                    _color = colors.CreateColorHandle(_renderer)
                        ?? throw new InvalidOperationException("[FieldBlockArrow] 몸통 렌더러 색을 등록하지 못했습니다.");
                    // 로컬 +Z로 길이 1, 좌우 폭 1(x -0.5 ~ 0.5)인 사각형입니다. 윗면 법선이 +Y입니다.
                    _mesh.Update(new SingleLineCreateData(name, Vector3.zero, Vector3.forward, 1f, Color.white));
                }
                catch (Exception error)
                {
                    List<Exception> errors = null;
                    Dispose(ref errors);
                    if (errors == null)
                        throw;
                    errors.Insert(0, error);
                    throw new AggregateException("[FieldBlockArrow] 몸통을 만들다 실패했고 정리도 실패했습니다.", errors);
                }
            }

            internal void Show(Vector3 from, Vector3 to, float width, Color color)
            {
                Vector3 along = new Vector3(to.x - from.x, 0f, to.z - from.z);
                float length = along.magnitude;
                if (length <= 0f)
                {
                    Clear();
                    return;
                }

                _gameObject.transform.SetLocalPositionAndRotation(from, Quaternion.LookRotation(along / length, Vector3.up));
                _gameObject.transform.localScale = new Vector3(width, 1f, length);
                if (_shownColor != color)
                {
                    _color.SetOverrideData(0, MaterialBaseTypeKey.MainColor, color);
                    _shownColor = color;
                }
                _renderer.enabled = true;
            }

            internal void Clear()
            {
                if (_renderer != null)
                    _renderer.enabled = false;
            }

            // 색 핸들 → 메시 핸들 → 오브젝트 순서로 각각 거둡니다. 참조를 먼저 비워 두 번 거두지 않습니다.
            internal void Dispose(ref List<Exception> errors)
            {
                IColorHandle color = _color;
                IMeshRenderHandle mesh = _mesh;
                GameObject gameObject = _gameObject;
                _color = null;
                _mesh = null;
                _gameObject = null;
                _renderer = null;
                _shownColor = null;
                try
                {
                    color?.Dispose();
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
                try
                {
                    mesh?.Dispose();
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
                if (gameObject != null)
                {
                    gameObject.SetActive(false);
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(gameObject);
                    else
                        UnityEngine.Object.DestroyImmediate(gameObject);
                }
            }
        }
    }
}
