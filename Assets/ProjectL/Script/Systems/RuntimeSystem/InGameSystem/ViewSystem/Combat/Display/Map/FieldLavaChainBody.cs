using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.RenderSystem.Core.ColorSystem;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LavaChain.Item;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 머리와 같은 메시 좌표에서 몸통 메시를 반복해 머리에서 꼬리까지의 사슬을 그립니다. 고리는 하나하나 따로 놓습니다.
    /// 고리는 꼬리에 붙어 있습니다. 뻗는 동안에는 꼬리가 출발점에 있어 고리가 머리 뒤로 늘어나고,
    /// 회수 중에는 꼬리가 당겨 오는 만큼 모든 고리가 머리 쪽으로 미끄러져 머리 이음점에서 사라집니다.
    /// 줄이 출렁일 때는 고리마다 줄 위의 제 자리로 옮기고 줄이 기운 만큼 돌립니다. 머리 이음점에서는 벗어남이 0이라 줄이 머리에서 떨어지지 않습니다.
    /// </summary>
    internal sealed class FieldLavaChainBody
    {
        private static readonly TypeSettingKey<float> Cutoff = new("_Cutoff");
        private static readonly TypeSettingKey<float> HeadLimit = new("_HeadLimit");
        private static readonly TypeSettingKey<float> MetalHeat = new("_Heat");
        private static readonly TypeSettingKey<Color> Emission = new("_EmissionColor");
        // 비행 거리의 80%에서 꼬리까지 달아오릅니다. 열 경계는 보이는 사슬 길이의 약 1/3에 걸쳐 번집니다.
        private const float FullyHotAt = .8f;
        private const float FrontWidth = .32f;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapTransform = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Metallic = Shader.PropertyToID("_Metallic");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int Glossiness = Shader.PropertyToID("_Glossiness");
        // 길이 마스크 값은 0(꼬리 쪽 끝)~1(머리 쪽 끝)입니다. 셰이더는 마스크 값이 _HeadLimit 이상인 곳을 지우므로 1보다 크면 머리 쪽을 지우지 않습니다.
        private const float NoHeadLimit = 2f;
        // 머리 쪽을 지울 때 셰이더 알파는 (마스크 − 1) ≤ 0이 됩니다. 컷오프가 0이면 경계값 0이 남을 수 있어 아주 작은 값 이상으로 둡니다.
        private const float HeadCutMinCutoff = .0001f;
        // 달그락거림에서 이웃 고리끼리 어긋나는 박자(라디안, 황금각)입니다. 어느 두 고리도 같은 박자로 돌지 않아 하나하나 따로 노는 것으로 보입니다.
        private const float RattlePhaseStep = 2.399963f;
        private const float FullTurn = 2f * Mathf.PI;

        private readonly Transform _meshSpace;
        private readonly IColorSystemService _colors;
        private readonly IColorHandle _headHandle;
        private readonly uint _renderingLayerMask;
        private readonly bool _headHasMetalHeat;
        private readonly bool _headHasEmission;
        private readonly Color _headBaseEmission;
        private float _headHeat = float.NaN;
        private readonly LavaChainVisualData _settings;
        private readonly FieldLavaChainLinkMeshes _parts;
        // 색인 = 몸통 반복 번호 × 반복 하나의 고리 수 + 그 안의 고리 번호(머리 쪽부터). 아직 보인 적 없는 자리는 null입니다.
        private readonly List<Link> _links = new();
        private readonly MaterialPropertyBlock _properties = new();
        private readonly float _meshLength;
        private readonly float _scale;
        // 고리 사이 평균 간격입니다(몸통 메시 단위). 물결 길이의 하한과 기울기를 재는 간격의 기준입니다.
        private readonly float _linkPitch;
        // 몸통 배율의 기준점입니다(몸통 메시 가운데의 X·Y, 머리 쪽 끝 Z). 머리 좌표 위의 점이라 머리 배율을 따라 움직이고, 몸통 배율을 바꿔도 이 자리·진행 축은 그대로입니다.
        private readonly Vector3 _joint;

        internal FieldLavaChainBody(Transform meshSpace, LavaChainVisualData settings, MeshRenderer headRenderer, IColorSystemService colors)
        {
            _meshSpace = meshSpace;
            _settings = settings;
            _colors = colors;
            _renderingLayerMask = headRenderer.renderingLayerMask;
            // 몸통 메시와 양의 길이, 읽기 가능 여부는 표가 DB를 만들 때 확인했습니다. 발동 중 바뀌지 않아 한 번만 읽고 고리별로 나눕니다.
            Bounds bounds = settings.BodyMesh.bounds;
            _meshLength = bounds.size.z;
            // 고리는 머리 좌표(머리 배율이 들어 있음) 아래라, 머리 배율을 걷어내고 몸통 배율을 곱합니다. 머리 배율을 바꿔도 몸통 크기는 그대로입니다.
            _scale = settings.BodyScale / settings.HeadScale;
            _joint = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            _parts = new FieldLavaChainLinkMeshes(settings.BodyMesh);
            _linkPitch = settings.BodyRepeatPitch / _parts.Count;
            // 머리와 같은 프리팹 재질에서 외형을 읽고, 고리마다 노출 길이만 바꿉니다.
            Material source = settings.SourceRenderer.sharedMaterial;
            if (source.mainTexture != null)
                _properties.SetTexture(BaseMap, source.mainTexture);
            Vector2 scale = source.mainTextureScale;
            Vector2 offset = source.mainTextureOffset;
            _properties.SetVector(BaseMapTransform, new Vector4(scale.x, scale.y, offset.x, offset.y));
            _properties.SetColor(BaseColor, source.color);
            if (source.HasProperty(Metallic))
                _properties.SetFloat(Metallic, source.GetFloat(Metallic));
            if (source.HasProperty(Smoothness))
                _properties.SetFloat(Smoothness, source.GetFloat(Smoothness));
            else if (source.HasProperty(Glossiness))
                _properties.SetFloat(Smoothness, source.GetFloat(Glossiness));
            _headHasMetalHeat = source.HasProperty(MetalHeat.Name);
            _headHasEmission = source.HasProperty(Emission.Name);
            _headBaseEmission = _headHasEmission ? source.GetColor(Emission.Name) : Color.black;
            try
            {
                _headHandle = CreateHandle(headRenderer);
                SetHeadHeat(0f);
            }
            catch
            {
                _headHandle?.Dispose();
                _parts.Release();
                throw;
            }
        }

        private IColorHandle CreateHandle(MeshRenderer renderer) => _colors.CreateColorHandle(renderer)
            ?? throw new InvalidOperationException($"용암 사슬의 ColorHandle을 만들 수 없습니다 ({renderer.name}).");

        internal static float HeatAt(float progress, float fromHead, float remaining)
        {
            float front = progress * ((1f + FrontWidth) / FullyHotAt);
            return remaining * Mathf.SmoothStep(0f, 1f, (front - fromHead) / FrontWidth);
        }

        // 온도가 낮을 때는 짙은 적색이고, 높은 온도에서만 주황·황색이 더해집니다.
        private static Color Glow(float heat)
        {
            float squared = heat * heat;
            return new Color(1.8f * squared, .48f * squared * squared, .055f * squared * squared * heat, 0f);
        }

        internal void SetHeadHeat(float heat)
        {
            if (heat == _headHeat) return;
            _headHeat = heat;
            if (_headHasMetalHeat) _headHandle.SetOverrideData(0, MetalHeat, heat);
            if (_headHasEmission) _headHandle.SetOverrideData(0, Emission, _headBaseEmission + Glow(heat));
        }

        /// <param name="tailWorld">지금 꼬리 끝입니다.</param>
        /// <param name="originWorld">사슬 출발점입니다. 뻗는 동안 꼬리는 여기에 있고, 회수 중에는 꼬리가 여기서 머리 쪽으로 당겨 온 만큼 고리가 미끄러집니다.</param>
        /// <param name="sway">곧은 줄에서 벗어나는 세기입니다. 기본값이면 곧은 줄입니다.</param>
        internal void ShowTo(Vector3 tailWorld, Vector3 originWorld, FieldLavaChainSway sway, float progress, float remainingHeat)
        {
            // 원본 ChainMesh는 로컬 +Z로 꼬리가 이어집니다. 머리 기준점 보정과 필드 배율도 이 변환에 들어갑니다.
            // 아래 길이는 모두 배율을 걷어낸 몸통 메시 단위입니다. 커진 고리는 같은 경로 길이를 더 적은 수로 채웁니다.
            float origin = _meshSpace.InverseTransformPoint(originWorld).z;
            float end = _meshSpace.InverseTransformPoint(tailWorld).z;
            // 고리를 늘어놓은 길이(머리 이음점 → 출발점)와 꼬리가 당겨 온 길이입니다. 보이는 길이는 둘의 차입니다.
            float laid = (origin - _joint.z) / _scale;
            float pulled = Mathf.Max(0f, (origin - end) / _scale);
            float visible = laid - pulled;
            float pitch = _settings.BodyRepeatPitch;
            int perRepeat = _parts.Count;
            int needed = Mathf.Max(0, Mathf.CeilToInt(laid / pitch)) * perRepeat;
            var shape = Shape.Of(this, visible * _scale, laid * _scale, sway);
            LavaChainRetractFeel feel = _settings.RetractFeel;
            float rattle = feel.LinkRattleDegrees * sway.Strength;
            float rattlePhase = FullTurn * feel.LinkRattleFrequency * sway.Time;
            // 휜 줄을 머리 쪽 고리부터 따라가며 넘겨받는 값입니다: 앞 고리의 줄 위 길이(메시 단위)·축 방향 자리(머리 좌표)·줄이 축과 이루는 각의 코사인.
            float lastAlong = 0f;
            float lastReach = 0f;
            float lastCosine = 1f;
            for (int index = 0; index < needed; index++)
            {
                FieldLavaChainLinkMeshes.Part part = _parts[index % perRepeat];
                int repeat = index / perRepeat;
                float start = repeat * pitch - pulled;
                // 이음점을 완전히 넘어가 머리에 삼켜졌거나, 아직 출발점에서 나오지 않은 고리는 그리지 않습니다.
                if (start + part.Far <= 0f || start + part.Near >= visible)
                {
                    if (index < _links.Count) _links[index]?.Show(false);
                    continue;
                }

                // 줄 끝에 걸친 고리만 잘라 그립니다. 온전히 보이는 고리는 자르지 않는 값이라, 회수 중에도 양 끝의 고리만 재질 값을 다시 올립니다.
                float cutoff = 0f;
                float headLimit = NoHeadLimit;
                // 꼬리 쪽 자르기: 2픽셀 길이 마스크의 양 끝 텍셀 중심에 UV를 맞췄습니다. 고리가 꼬리에 붙어 움직여 회수 중에는 값이 그대로입니다.
                if (start + part.Far > visible)
                    cutoff = 1f - Mathf.Clamp01((laid - repeat * pitch) / _meshLength);
                // 머리 쪽 자르기: 이음점을 넘어간 앞부분을 지웁니다.
                if (start + part.Near < 0f)
                {
                    headLimit = 1f + start / _meshLength;
                    cutoff = Mathf.Max(cutoff, HeadCutMinCutoff);
                }

                // 이음점에서 고리 가운데까지 줄을 따라 잰 길이입니다. 0 이하면 가운데가 이미 머리 안이라 곧은 자리 그대로입니다.
                float along = start + part.Along;
                var position = new Vector3(_joint.x + _scale * (part.Center.x - _joint.x), _joint.y + _scale * (part.Center.y - _joint.y), _joint.z);
                Quaternion rotation = Quaternion.identity;
                if (!shape.Bends || along <= 0f)
                {
                    position.z += along * _scale;
                }
                else
                {
                    // 고리 사이 줄 길이는 그대로 두고, 줄이 기운 만큼 축 방향으로는 덜 나아갑니다. 그래야 크게 출렁여도 고리 사이가 벌어지지 않습니다.
                    float reach = lastReach + (along - lastAlong) * _scale * lastCosine;
                    shape.At(reach, out Vector3 offset, out Vector3 slope);
                    position += Vector3.forward * reach + offset;
                    rotation = Quaternion.FromToRotation(Vector3.forward, (Vector3.forward + slope).normalized);
                    lastAlong = along;
                    lastReach = reach;
                    lastCosine = 1f / Mathf.Sqrt(1f + slope.sqrMagnitude);
                }
                // 고리마다 제 박자로 줄 축을 따라 조금씩 돌아 달그락거립니다.
                if (rattle > 0f)
                    rotation *= Quaternion.AngleAxis(rattle * Mathf.Sin(rattlePhase + index * RattlePhaseStep), Vector3.forward);

                Link link = LinkAt(index, part);
                link.Place(position, rotation);
                float fromHead = Mathf.Clamp01(along / Mathf.Max(visible, .0001f));
                link.SetSurface(cutoff, headLimit, HeatAt(progress, fromHead, remainingHeat));
                link.Show(true);
            }
            for (int index = needed; index < _links.Count; index++)
                _links[index]?.Show(false);
        }

        internal void Hide()
        {
            for (int i = 0; i < _links.Count; i++)
                _links[i]?.Show(false);
        }

        /// <summary>고리별로 나눠 만든 메시를 지웁니다. 고리 오브젝트는 머리 좌표의 자식이라 사슬 마커와 함께 없어집니다.</summary>
        internal void Release()
        {
            _headHandle.Dispose();
            foreach (Link link in _links) link?.Release();
            _parts.Release();
        }

        private Link LinkAt(int index, FieldLavaChainLinkMeshes.Part part)
        {
            while (_links.Count <= index)
                _links.Add(null);
            Link link = _links[index];
            if (link != null) return link;
            var created = new GameObject($"Body_{index}", typeof(MeshFilter), typeof(MeshRenderer));
            created.transform.SetParent(_meshSpace, false);
            created.transform.localScale = Vector3.one * _scale;
            created.GetComponent<MeshFilter>().sharedMesh = part.Mesh;
            var renderer = created.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _settings.BodyMaterial;
            renderer.renderingLayerMask = _renderingLayerMask;
            renderer.allowOcclusionWhenDynamic = false;
            renderer.enabled = false;
            // ColorHandle은 재질 슬롯별 블록을 읽으므로 원본 외형도 같은 슬롯에 먼저 넣습니다.
            renderer.SetPropertyBlock(_properties, 0);
            link = new Link(renderer, CreateHandle(renderer));
            _links[index] = link;
            return link;
        }

        /// <summary>
        /// 한 프레임의 줄 모양입니다. 머리 이음점에서 축을 따라 잰 자리마다 줄이 옆·위로 벗어난 양을 냅니다(머리 좌표 단위).
        /// 회수 중에는 채찍입니다: 머리 쪽 끝은 움직이지 않고 꼬리 쪽으로 갈수록 커지며, 물결이 꼬리에서 머리 쪽으로 흘러가고, 좌우 가운데를 지날 때 바닥에서 튀어 오릅니다.
        /// 뻗은 채 멈춘 동안에는 떨림입니다: 양 끝이 고정된 팽팽한 줄을 따라 잔물결이 머리에서 꼬리 쪽으로 퍼집니다.
        /// </summary>
        private readonly struct Shape
        {
            // 물결 하나를 그리는 고리 수의 하한입니다. 이보다 적은 고리로 물결을 그리면 이웃 고리가 번갈아 반대로 꺾여 출렁임이 아니라 떨림으로 보입니다.
            private const float MinLinksPerWave = 6f;
            // 줄이 축에서 기우는 정도(기울기)의 상한입니다(약 40도). 이보다 가파르면 이웃 고리가 서로 접혀 겹치고 줄이 끊겨 보입니다. 폭을 이 기울기에 맞춰 줄입니다.
            private const float MaxWaveSlope = .85f;
            // 기울기를 잴 때 앞뒤로 보는 간격입니다(고리 간격 대비). 고리 하나보다 충분히 짧아 고리 자리의 기울기와 같습니다.
            private const float ProbeRatio = .25f;

            private readonly Vector3 _side;
            private readonly Vector3 _up;
            private readonly float _visible;
            private readonly float _waveNumber;
            private readonly float _whip;
            private readonly float _lift;
            private readonly float _whipPhase;
            private readonly float _bias;
            private readonly float _twang;
            private readonly float _twangPhase;
            private readonly float _probe;

            private Shape(Vector3 side, Vector3 up, float visible, float waveNumber, float whip, float lift, float whipPhase,
                float bias, float twang, float twangPhase, float probe)
            {
                _side = side;
                _up = up;
                _visible = visible;
                _waveNumber = waveNumber;
                _whip = whip;
                _lift = lift;
                _whipPhase = whipPhase;
                _bias = bias;
                _twang = twang;
                _twangPhase = twangPhase;
                _probe = probe;
            }

            /// <summary>줄이 곧은 줄에서 벗어나는지입니다. 거짓이면 고리를 곧은 자리에 그대로 둡니다.</summary>
            internal bool Bends => _probe > 0f;

            /// <param name="visible">머리 이음점에서 지금 꼬리까지의 길이입니다(머리 좌표 단위).</param>
            /// <param name="laid">머리 이음점에서 출발점까지의 길이입니다(머리 좌표 단위). 회수 중에도 그대로입니다.</param>
            internal static Shape Of(FieldLavaChainBody body, float visible, float laid, FieldLavaChainSway sway)
            {
                if (sway.Strength <= 0f || visible <= 0f || laid <= 0f) return default;
                LavaChainRetractFeel feel = body._settings.RetractFeel;
                // 좌우·위는 사슬 마커 기준입니다. 머리 좌표의 회전만 거친 뒤 진행 축(Z) 성분을 걷어 축과 수직이 되게 맞춥니다.
                Transform space = body._meshSpace;
                if (!Across(space.InverseTransformDirection(space.parent.right), out Vector3 side) ||
                    !Across(space.InverseTransformDirection(space.parent.up), out Vector3 up))
                    return default;
                // 폭은 월드 단위라 머리 좌표의 배율로 나눕니다.
                float toLocal = 1f / Mathf.Max(0.0001f, space.lossyScale.x);
                // 물결 하나의 길이는 처음 늘어놓은 길이를 기준으로 정해 회수 중에도 그대로입니다(줄이 짧아진다고 물결이 잘게 쪼개지지 않음).
                float linkPitch = body._linkPitch * body._scale;
                float wavelength = Mathf.Max(MinLinksPerWave * linkPitch,
                    feel.WhipWaves > 0f ? laid / feel.WhipWaves : float.PositiveInfinity);
                float waveNumber = FullTurn / wavelength;
                float limit = waveNumber > 0f ? MaxWaveSlope / waveNumber : float.PositiveInfinity;
                // 채찍은 사슬이 짧아질수록(감겨 들어갈수록) 잦아듭니다.
                float fade = sway.Whip * Mathf.Sqrt(Mathf.Clamp01(visible / laid));
                float whip = Mathf.Min(limit, feel.WhipAmplitude * toLocal) * fade;
                float lift = Mathf.Min(limit, feel.WhipLift * toLocal) * fade;
                float twang = Mathf.Min(limit, feel.TwangAmplitude * toLocal) * sway.Twang;
                if (whip <= 0f && lift <= 0f && twang <= 0f) return default;
                return new Shape(side, up, visible, waveNumber, whip, lift, FullTurn * feel.WhipFrequency * sway.Time,
                    feel.WhipTailBias, twang, FullTurn * feel.TwangFrequency * sway.Time, ProbeRatio * linkPitch);
            }

            /// <param name="reach">머리 이음점에서 축을 따라 잰 자리입니다(머리 좌표 단위).</param>
            /// <param name="offset">그 자리에서 줄이 축에서 벗어난 양입니다.</param>
            /// <param name="slope">축을 따라 한 단위 나아갈 때 벗어남이 변하는 양입니다. 줄의 방향은 축 + 이 값입니다.</param>
            internal void At(float reach, out Vector3 offset, out Vector3 slope)
            {
                offset = Offset(reach);
                slope = (Offset(reach + _probe) - Offset(reach - _probe)) / (2f * _probe);
            }

            private Vector3 Offset(float reach)
            {
                // 머리 이음점과 그 안쪽은 벗어나지 않습니다. 줄이 머리에 붙어 있는 자리입니다.
                if (reach <= 0f) return Vector3.zero;
                float u = Mathf.Min(1f, reach / _visible);
                Vector3 offset = Vector3.zero;
                if (_whip > 0f || _lift > 0f)
                {
                    float grow = Mathf.Pow(u, _bias);
                    // 시간이 흐르면 같은 물결 자리가 머리 쪽(작은 reach)으로 옮겨 갑니다.
                    float wave = _waveNumber * reach + _whipPhase;
                    float sin = Mathf.Sin(wave);
                    float cos = Mathf.Cos(wave);
                    // 좌우 끝에서는 바닥에 닿고, 가운데를 가장 빠르게 지날 때 가장 높이 뜹니다. 아래로는 내려가지 않습니다.
                    offset = _side * (_whip * grow * sin) + _up * (_lift * grow * cos * cos);
                }
                if (_twang > 0f)
                {
                    // 양 끝(머리 이음점·출발점)에서 벗어남과 기울기가 모두 0이라 줄이 양 끝에 곧게 물립니다. 물결은 꼬리 쪽으로 퍼집니다.
                    float pin = Mathf.Sin(Mathf.PI * u);
                    offset += _side * (_twang * pin * pin * Mathf.Sin(_waveNumber * reach - _twangPhase));
                }
                return offset;
            }

            // 진행 축 성분을 걷어낸 단위 벡터입니다. 축과 나란해 남는 것이 없으면 거짓입니다.
            private static bool Across(Vector3 direction, out Vector3 across)
            {
                direction.z = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                {
                    across = Vector3.zero;
                    return false;
                }
                across = direction.normalized;
                return true;
            }
        }

        /// <summary>고리 하나의 렌더러와 마지막으로 쓴 값입니다. 값이 바뀐 때만 렌더러에 씁니다.</summary>
        private sealed class Link
        {
            private readonly MeshRenderer _renderer;
            private readonly Transform _transform;
            private readonly IColorHandle _handle;
            private float _heat = float.NaN;
            // NaN은 어떤 값과도 같지 않아 첫 표시에서 반드시 씁니다.
            private float _cutoff = float.NaN;
            private float _headLimit = float.NaN;
            private Vector3 _position = new(float.NaN, float.NaN, float.NaN);
            private Quaternion _rotation = new(float.NaN, float.NaN, float.NaN, float.NaN);
            private bool _shown;

            internal Link(MeshRenderer renderer, IColorHandle handle)
            {
                _renderer = renderer;
                _handle = handle;
                _transform = renderer.transform;
            }

            internal void Place(Vector3 localPosition, Quaternion localRotation)
            {
                // Quaternion ==는 근사 비교라 NaN 초깃값과 비교하면 거짓이 되어 첫 배치는 반드시 씁니다.
                if (localPosition == _position && localRotation == _rotation) return;
                _position = localPosition;
                _rotation = localRotation;
                _transform.SetLocalPositionAndRotation(localPosition, localRotation);
            }

            internal void SetSurface(float cutoff, float headLimit, float heat)
            {
                if (cutoff != _cutoff)
                {
                    _handle.SetOverrideData(0, Cutoff, cutoff);
                    _cutoff = cutoff;
                }
                if (headLimit != _headLimit)
                {
                    _handle.SetOverrideData(0, HeadLimit, headLimit);
                    _headLimit = headLimit;
                }
                if (heat != _heat)
                {
                    _handle.SetOverrideData(0, Emission, Glow(heat));
                    _heat = heat;
                }
            }

            internal void Release() => _handle.Dispose();

            internal void Show(bool shown)
            {
                if (shown == _shown) return;
                _shown = shown;
                _renderer.enabled = shown;
            }
        }
    }
}
