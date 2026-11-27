using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Data.View.CombatPresentation;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>
    /// 유닛 모델의 외형 층(이동 숨김·피격 플래시·디졸브·아웃라인)을 합쳐 쓰는 소유자입니다. 모델 슬롯의 색 손잡이를 소유하고,
    /// 층마다 현재 값을 기억해 한 번에 씁니다. 어느 층을 끝내도 남은 층을 다시 쓰고, 마지막 층이 끝날 때만 원래 PropertyBlock·그리기 상태를 명시적으로 복원합니다.
    /// </summary>
    /// <remarks>
    /// 색은 ColorSystem의 공개 손잡이(<see cref="IColorSystemService.CreateColorHandle"/>)로만 바꿉니다(FW-203). 손잡이 반환은 Renderer의 PropertyBlock 복원을
    /// 보장하지 않으므로, 원래 슬롯과 블록은 이 객체가 직접 되돌립니다(DR-004).
    /// 이동 숨김 층은 모델 Renderer를 그리지 않게만 합니다(<c>forceRenderingOff</c>, 그림자 포함). GameObject·HUD·커서는 그대로입니다(이동 원본 숨김, 2026-11-23).
    /// 다른 숨김(진입·준비 숨김, 상태 모습)이 쓰는 <c>Renderer.enabled</c>는 건드리지 않아 서로 되돌리기가 엉키지 않습니다.
    /// 합친 색 = 원래 색을 플래시 색 쪽으로 세기만큼 섞은 값이고, 알파 = 원래 알파입니다.
    /// 외곽선 = 바탕(강조 층이 있으면 그 외곽선, 없으면 재질 외곽선)을 플래시 외곽선 쪽으로 세기만큼 섞은 값입니다. 플래시 외곽선 폭이 0이면 바탕 그대로입니다.
    /// </remarks>
    internal sealed class UnitModelAppearance : IDisposable
    {
        // Outline 패스가 이 HDR 색을 조명 계산 없이 출력합니다.
        private static readonly Color AttackPreviewOutline = new(1.5f, 0.021f, 0.013f, 1f);
        private const float AttackPreviewOutlineWidth = 0.035f;
        private readonly List<RendererState> _states = new List<RendererState>();
        // 이동 숨김 층입니다(경로를 고르는 동안 원본 모델을 숨김).
        private bool _hidden;
        // 피격 플래시 층입니다(몸 색·외곽선). 세기 0이면 층이 없습니다.
        private CombatFlashLook _flash;
        private float _flashStrength;
        // 적 사망 디졸브 층입니다. 0이면 층이 없습니다.
        private float _dissolveAmount;
        private bool _hasOutline;
        private bool _attackPreviewOutlined;
        private Color _outlineColor;
        private float _outlineWidth;
        private bool _applied;
        private bool _disposed;

        internal UnitModelAppearance(Renderer[] renderers, IColorSystemService colors)
        {
            if (renderers == null) throw new ArgumentNullException(nameof(renderers));
            if (colors == null) throw new ArgumentNullException(nameof(colors));
            foreach (Renderer renderer in renderers)
                if (renderer != null)
                    _states.Add(new RendererState(renderer, colors));
        }

        /// <summary>이동 숨김 층이 켜져 있는지입니다(몸 위치 조회가 "숨었을 뿐"으로 답하는 근거).</summary>
        internal bool IsHidden => !_disposed && _hidden;

        internal void SetPillarOutline(bool enabled)
        {
            if (_disposed) return;
            foreach (RendererState state in _states)
                state.SetPillarOutline(enabled);
        }

        /// <summary>이동 숨김 층을 씁니다. 모델 Renderer를 그리지 않습니다.</summary>
        internal void SetHidden()
        {
            if (_disposed) return;
            _hidden = true;
            Apply();
        }

        /// <summary>이동 숨김 층을 끝냅니다. 다른 층이 남으면 그 층을 다시 씁니다.</summary>
        internal void ClearHidden()
        {
            if (_disposed) return;
            _hidden = false;
            Apply();
        }

        /// <summary>피격 플래시 층(몸 색·외곽선)을 씁니다. 세기는 0~1이고, 0이면 그 층을 끝냅니다.</summary>
        internal void SetFlash(CombatFlashLook look, float strength)
        {
            if (_disposed) return;
            if (float.IsNaN(strength) || strength < 0f || strength > 1f)
                throw new ArgumentOutOfRangeException(nameof(strength));
            _flash = look;
            _flashStrength = strength;
            Apply();
        }

        /// <summary>피격 플래시 층을 끝냅니다. 다른 층이 남으면 그 층을 다시 씁니다.</summary>
        internal void ClearFlash()
        {
            if (_disposed) return;
            _flashStrength = 0f;
            Apply();
        }

        /// <summary>디졸브를 지원하는 모델의 사망 디졸브 진행값을 씁니다.</summary>
        internal void SetDissolve(float amount)
        {
            if (_disposed) return;
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f || amount > 1f)
                throw new ArgumentOutOfRangeException(nameof(amount));
            _dissolveAmount = amount;
            Apply();
        }

        /// <summary>사망 디졸브 층을 끝내고 원래 재질 값으로 되돌립니다.</summary>
        internal void ClearDissolve()
        {
            if (_disposed) return;
            _dissolveAmount = 0f;
            Apply();
        }

        /// <summary>기존 색 손잡이에 강조 층을 합칩니다. 미지원 재질은 적용 전에 구성 오류로 보고합니다.</summary>
        internal void SetOutline(Color color, float width)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(UnitModelAppearance));
            if (float.IsNaN(width) || float.IsInfinity(width) || width <= 0f)
                throw new ArgumentOutOfRangeException(nameof(width));
            bool found = false;
            foreach (RendererState state in _states)
                found |= state.RequireOutlineSupport();
            if (!found)
                throw new InvalidOperationException("[UnitModelAppearance] 아웃라인을 적용할 실제 모델 렌더러가 없습니다.");
            _outlineColor = color;
            _outlineWidth = width;
            _hasOutline = true;
            Apply();
        }

        /// <summary>강조 층만 끝내고 현재 숨김·플래시·디졸브 층을 유지합니다.</summary>
        internal void ClearOutline()
        {
            if (_disposed || !_hasOutline) return;
            _hasOutline = false;
            Apply();
        }

        internal void SetAttackPreviewOutline(bool visible)
        {
            if (_disposed || _attackPreviewOutlined == visible) return;
            _attackPreviewOutlined = visible;
            Apply();
        }

        /// <summary>모든 층을 끝내고 원래 외형으로 되돌립니다.</summary>
        internal void Restore()
        {
            if (_disposed) return;
            _hidden = false;
            _flashStrength = 0f;
            _dissolveAmount = 0f;
            _hasOutline = false;
            _attackPreviewOutlined = false;
            Apply();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _applied = false;
            RunAll(state => state.Dispose());
        }

        private void Apply()
        {
            if (!_hidden && _flashStrength <= 0f && _dissolveAmount <= 0f && !_hasOutline && !_attackPreviewOutlined)
            {
                if (!_applied) return;
                _applied = false;
                RunAll(state => state.Restore());
                return;
            }
            _applied = true;
            try
            {
                foreach (RendererState state in _states)
                    state.Apply(_hidden, _flash, _flashStrength, _dissolveAmount, _hasOutline || _attackPreviewOutlined,
                        _attackPreviewOutlined ? AttackPreviewOutline : _outlineColor,
                        _attackPreviewOutlined ? AttackPreviewOutlineWidth : _outlineWidth);
            }
            catch (Exception error)
            {
                // 한 층의 적용이 실패하면 모든 층을 함께 지우고 원래대로 돌린다.
                // 플래시 중 다른 층 적용이 실패하면 플래시도 지워지지만, 플래시 조각이 다음 Tick에 다시 쓴다.
                try
                {
                    _hidden = false;
                    _flashStrength = 0f;
                    _dissolveAmount = 0f;
                    _hasOutline = false;
                    _attackPreviewOutlined = false;
                    _applied = false;
                    RunAll(state => state.Restore());
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException(error, cleanup);
                }
                throw;
            }
        }

        private void RunAll(Action<RendererState> action)
        {
            List<Exception> errors = null;
            foreach (RendererState state in _states)
            {
                try
                {
                    action(state);
                }
                catch (Exception error)
                {
                    (errors ??= new List<Exception>()).Add(error);
                }
            }
            if (errors != null) throw new AggregateException("[UnitModelAppearance] 모델 표시 정리에 실패했습니다.", errors);
        }

        private sealed class RendererState : IDisposable
        {
            private static readonly uint PillarOutlineLayer = RenderingLayerMask.GetMask("EnemyPillarOutline");
            private static readonly int DissolveAmountId = Shader.PropertyToID(ColorShaderPropertyKey.DissolveAmount.Name);
            private static readonly int DissolveTextureId = Shader.PropertyToID(ColorShaderPropertyKey.DissolveTexture.Name);
            private static readonly int OutlineColorId = Shader.PropertyToID(ColorShaderPropertyKey.OutlineColor.Name);
            private static readonly int OutlineWidthId = Shader.PropertyToID(ColorShaderPropertyKey.OutlineWidth.Name);
            private readonly Renderer _renderer;
            private readonly IColorSystemService _colors;
            private readonly Material[] _originals;
            private readonly MaterialPropertyBlock[] _blocks;
            private readonly MaterialPropertyBlock _globalBlock;
            private readonly TypeSettingKey<Color>[] _keys;
            private readonly Color[] _baseColors;
            private readonly float?[] _baseDissolveAmounts;
            private readonly bool[] _needsDissolveTexture;
            private readonly bool _isModel;
            private readonly bool[] _supportsOutline;
            private readonly Color[] _baseOutlineColors;
            private readonly float[] _baseOutlineWidths;
            // 준비 때의 그리기 끔 값입니다. 숨김 층을 끝내면 이 값으로 되돌립니다.
            private readonly bool _forceOffAtStart;
            private bool _pillarOutline;
            private bool _hadPillarOutlineLayer;
            private bool _previousDynamicOcclusion;
            private IColorHandle _scope;

            internal RendererState(Renderer renderer, IColorSystemService colors)
            {
                _renderer = renderer;
                _colors = colors;
                _forceOffAtStart = renderer.forceRenderingOff;
                _originals = renderer.sharedMaterials;
                _globalBlock = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(_globalBlock);
                _blocks = new MaterialPropertyBlock[_originals.Length];
                _keys = new TypeSettingKey<Color>[_originals.Length];
                _baseColors = new Color[_originals.Length];
                _baseDissolveAmounts = new float?[_originals.Length];
                _needsDissolveTexture = new bool[_originals.Length];
                _isModel = renderer is MeshRenderer || renderer is SkinnedMeshRenderer;
                _supportsOutline = new bool[_originals.Length];
                _baseOutlineColors = new Color[_originals.Length];
                _baseOutlineWidths = new float[_originals.Length];
                for (int i = 0; i < _originals.Length; i++)
                {
                    Material material = _originals[i];
                    string property = material != null && material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                    _keys[i] = new TypeSettingKey<Color>(property);
                    _blocks[i] = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(_blocks[i], i);
                    int id = Shader.PropertyToID(property);
                    _baseColors[i] = _blocks[i].HasColor(id) ? _blocks[i].GetColor(id)
                        : _blocks[i].isEmpty && _globalBlock.HasColor(id) ? _globalBlock.GetColor(id)
                        : material != null && material.HasProperty(id) ? material.GetColor(id) : Color.white;
                    // 디졸브와 아웃라인은 지원 여부가 다릅니다. 한쪽 미지원이 다른 층의 준비를 건너뛰지 않습니다.
                    if (_isModel && material != null && material.HasProperty(DissolveAmountId))
                    {
                        MaterialPropertyBlock originalBlock = _blocks[i].isEmpty ? _globalBlock : _blocks[i];
                        _baseDissolveAmounts[i] = originalBlock.HasFloat(DissolveAmountId)
                            ? originalBlock.GetFloat(DissolveAmountId)
                            : material.GetFloat(DissolveAmountId);
                        _needsDissolveTexture[i] = material.HasProperty(DissolveTextureId) &&
                            material.GetTexture(DissolveTextureId) == null && !originalBlock.HasTexture(DissolveTextureId);
                    }
                    _supportsOutline[i] = _isModel && material != null
                        && material.HasProperty(OutlineColorId) && material.HasProperty(OutlineWidthId);
                    if (_supportsOutline[i])
                    {
                        _baseOutlineColors[i] = _blocks[i].HasColor(OutlineColorId) ? _blocks[i].GetColor(OutlineColorId)
                            : _blocks[i].isEmpty && _globalBlock.HasColor(OutlineColorId) ? _globalBlock.GetColor(OutlineColorId)
                            : material.GetColor(OutlineColorId);
                        _baseOutlineWidths[i] = _blocks[i].HasFloat(OutlineWidthId) ? _blocks[i].GetFloat(OutlineWidthId)
                            : _blocks[i].isEmpty && _globalBlock.HasFloat(OutlineWidthId) ? _globalBlock.GetFloat(OutlineWidthId)
                            : material.GetFloat(OutlineWidthId);
                    }
                }
            }

            internal void SetPillarOutline(bool enabled)
            {
                if (!_isModel || _renderer == null || PillarOutlineLayer == 0 || _pillarOutline == enabled) return;
                _pillarOutline = enabled;
                if (enabled)
                {
                    _hadPillarOutlineLayer = (_renderer.renderingLayerMask & PillarOutlineLayer) != 0;
                    _previousDynamicOcclusion = _renderer.allowOcclusionWhenDynamic;
                    _renderer.renderingLayerMask |= PillarOutlineLayer;
                    _renderer.allowOcclusionWhenDynamic = false;
                }
                else
                {
                    if (!_hadPillarOutlineLayer)
                        _renderer.renderingLayerMask &= ~PillarOutlineLayer;
                    _renderer.allowOcclusionWhenDynamic = _previousDynamicOcclusion;
                }
            }

            internal bool RequireOutlineSupport()
            {
                if (!_isModel || _renderer == null) return false;
                if (_originals.Length == 0)
                    throw new InvalidOperationException($"[UnitModelAppearance] 모델 '{_renderer.name}'에 아웃라인 재질 슬롯이 없습니다.");
                for (int i = 0; i < _originals.Length; i++)
                {
                    Material material = _originals[i];
                    if (!_supportsOutline[i] || material == null || material.FindPass("Outline") < 0
                        || !material.GetShaderPassEnabled("Outline"))
                        throw new InvalidOperationException($"[UnitModelAppearance] 모델 '{_renderer.name}'의 재질 슬롯 {i} ({material?.name})에 {ColorShaderPropertyKey.OutlineColor.Name}, {ColorShaderPropertyKey.OutlineWidth.Name} 및 활성 Outline Pass가 필요합니다.");
                }
                return true;
            }

            /// <summary>합친 층 값을 씁니다. 숨김은 그리기 끔만 바꾸고, 색 층(플래시·디졸브·외곽선)이 있을 때만 색 손잡이를 씁니다.</summary>
            internal void Apply(bool hidden, CombatFlashLook flash, float flashStrength, float dissolveAmount,
                bool hasOutline, Color outlineColor, float outlineWidth)
            {
                if (_renderer == null) return;
                // 숨김만 남았거나 파티클 등에 강조만 남았으면 새 색 손잡이를 만들지 않고 원래 블록으로 둡니다.
                bool colorLayer = flashStrength > 0f || dissolveAmount > 0f || (_isModel && hasOutline);
                if (!colorLayer)
                {
                    RestoreBlocks();
                    _renderer.forceRenderingOff = hidden || _forceOffAtStart;
                    return;
                }
                if (_scope == null)
                {
                    // 슬롯 블록이 없으면 전체 Renderer 블록이 적용된다. 색 이외의 값도 손잡이에 보존한다.
                    for (int i = 0; i < _blocks.Length; i++)
                        if (_blocks[i].isEmpty && !_globalBlock.isEmpty) _renderer.SetPropertyBlock(_globalBlock, i);
                    _scope = _colors.CreateColorHandle(_renderer)
                        ?? throw new InvalidOperationException("[UnitModelAppearance] 모델 색 손잡이를 만들지 못했습니다.");
                }
                _renderer.forceRenderingOff = hidden || _forceOffAtStart;
                for (int i = 0; i < _baseColors.Length; i++)
                {
                    Color baseColor = _baseColors[i];
                    Color color = flashStrength > 0f ? Color.Lerp(baseColor, flash.Body, flashStrength) : baseColor;
                    color.a = baseColor.a;
                    _scope.SetOverrideData(i, _keys[i], color);
                    if (_baseDissolveAmounts[i] is float baseDissolveAmount)
                    {
                        if (dissolveAmount > 0f && _needsDissolveTexture[i])
                        {
                            Texture texture = CartoonModelMaterialFallback.GetDefaults().GetTexture(DissolveTextureId);
                            if (texture == null)
                                throw new InvalidOperationException("[UnitModelAppearance] Cartoon 기본 디졸브 텍스처가 없습니다.");
                            _scope.SetOverrideData(i, ColorShaderPropertyKey.DissolveTexture, texture);
                            _needsDissolveTexture[i] = false;
                        }
                        _scope.SetOverrideData(i, ColorShaderPropertyKey.DissolveAmount,
                            dissolveAmount > 0f ? dissolveAmount : baseDissolveAmount);
                    }
                    if (_supportsOutline[i])
                    {
                        // 바탕은 강조 층이 있으면 그 외곽선, 없으면 재질 외곽선입니다. 피격 외곽선은 그 위에 세기만큼 섞어, 플래시가 끝나면 바탕으로 돌아옵니다.
                        Color lineColor = hasOutline ? outlineColor : _baseOutlineColors[i];
                        float lineWidth = hasOutline ? outlineWidth : _baseOutlineWidths[i];
                        if (flashStrength > 0f && flash.HasOutline)
                        {
                            lineColor = Color.Lerp(lineColor, flash.Outline, flashStrength);
                            lineWidth = Mathf.Lerp(lineWidth, flash.OutlineWidth, flashStrength);
                        }
                        _scope.SetOverrideData(i, ColorShaderPropertyKey.OutlineColor, lineColor);
                        _scope.SetOverrideData(i, ColorShaderPropertyKey.OutlineWidth, lineWidth);
                    }
                }
            }

            internal void Restore()
            {
                if (_renderer == null) return;
                RestoreBlocks();
                _renderer.forceRenderingOff = _forceOffAtStart;
            }

            // Dispose는 Renderer PropertyBlock 복원을 보장하지 않는다. 원래 슬롯 블록을 직접 되돌린다.
            private void RestoreBlocks()
            {
                for (int i = 0; i < _blocks.Length; i++)
                    _renderer.SetPropertyBlock(_blocks[i].isEmpty ? null : _blocks[i], i);
            }

            public void Dispose()
            {
                try
                {
                    SetPillarOutline(false);
                    Restore();
                }
                finally
                {
                    IColorHandle scope = _scope;
                    _scope = null;
                    scope?.Dispose();
                }
            }
        }

        internal static void DestroyOwned(UnityEngine.Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
