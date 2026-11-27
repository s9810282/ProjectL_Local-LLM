using System;
using System.Collections.Generic;
using ProjectL.Framework.DataBase;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Terrain.Enum;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Data.View.Table.Terrain.Item
{
    /// <summary>
    /// 이웃 모양별 프리팹 묶음입니다(지형 이웃 모양 설계 TC1·TC5). Center는 외형의 기본 프리팹이라 여기에 없습니다.
    /// 칸은 비어 있어도 됩니다. 빈 칸을 무엇으로 그릴지는 표시 쪽 외형 선택이 정합니다.
    /// </summary>
    internal sealed class TerrainEdgeShapePrefabs
    {
        /// <summary>모양을 쓰지 않는 종류의 값입니다.</summary>
        internal static readonly TerrainEdgeShapePrefabs None = new(null, null, null, null, null);

        private readonly GameObject _oneSide;
        private readonly GameObject _twoSide;
        private readonly GameObject _twoSideOpposite;
        private readonly GameObject _threeSide;
        private readonly GameObject _fourSide;

        internal TerrainEdgeShapePrefabs(GameObject oneSide, GameObject twoSide, GameObject twoSideOpposite, GameObject threeSide,
            GameObject fourSide)
        {
            _oneSide = oneSide;
            _twoSide = twoSide;
            _twoSideOpposite = twoSideOpposite;
            _threeSide = threeSide;
            _fourSide = fourSide;
            HasAny = oneSide != null || twoSide != null || twoSideOpposite != null || threeSide != null || fourSide != null;
        }

        /// <summary>모양 칸이 하나라도 있는지입니다.</summary>
        public bool HasAny { get; }

        /// <summary>모양 칸의 프리팹입니다. 비어 있으면 null입니다. Center는 이 묶음에 없어 예외입니다.</summary>
        public GameObject Of(TerrainEdgeShape shape) => shape switch
        {
            TerrainEdgeShape.OneSide => _oneSide,
            TerrainEdgeShape.TwoSide => _twoSide,
            TerrainEdgeShape.TwoSideOpposite => _twoSideOpposite,
            TerrainEdgeShape.ThreeSide => _threeSide,
            TerrainEdgeShape.FourSide => _fourSide,
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "Center와 정의되지 않은 모양은 모양 묶음에 없습니다.")
        };
    }

    /// <summary>지형 종류의 표현 데이터입니다. 규칙 설정과 배치 좌표는 포함하지 않습니다.</summary>
    internal sealed class TerrainVisualData : IData
    {
        internal const float DefaultWeakGroundDropPerEntry = 0.1f;
        public TerrainContentKind Kind { get; }
        public TerrainVisualMode VisualMode { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public Sprite Icon { get; }
        public GameObject Prefab { get; }
        public Vector3 LocalOffset { get; }
        public Vector3 LocalScale { get; }
        public TornadoPresentationSettingsData TornadoPresentation { get; }

        /// <summary>
        /// 모래지옥이 유닛을 옮기는 연출 설정입니다(모래지옥 View 설계 QS2). 모래지옥 외형의 기본 모습에만 있고, 다른 종류·챕터 모습은 null입니다.
        /// 읽는 곳은 사건 연출 값 묶음 한 곳입니다(<c>CombatEventPresentationValues.From</c>).
        /// </summary>
        public QuicksandPresentationSettingsData QuicksandPresentation { get; }

        /// <summary>
        /// 분기공이 턴 끝에 분출하는 연출 설정입니다(분기공 View 설계 FM2). 분기공 외형의 기본 모습에만 있고, 다른 종류·챕터 모습은 null입니다.
        /// 읽는 곳은 사건 연출 값 묶음 한 곳입니다(<c>CombatEventPresentationValues.From</c>).
        /// </summary>
        public FumarolePresentationSettingsData FumarolePresentation { get; }

        /// <summary>
        /// 표시 방식에 따른 칸 표면 높이입니다.
        /// <list type="bullet">
        /// <item><see cref="TerrainVisualMode.OnTile"/>: 제작 칸 기준으로 바탕 위에 올리는 높이(0 이상)입니다. 높이 표에 기록할 때 칸 배율을 곱합니다.</item>
        /// <item><see cref="TerrainVisualMode.ReplaceTile"/>: 그 칸의 새 바탕 높이(바뀐 타일의 윗면, 필드 바닥면 기준), 음수 가능.</item>
        /// </list>
        /// </summary>
        public float SurfaceHeight { get; }
        public float WeakGroundDropPerEntry { get; }

        // 이웃 모양별 프리팹입니다. 모양을 쓰지 않는 종류는 None입니다. 바깥은 UsesEdgeShapes·ShapePrefab으로만 읽습니다.
        private TerrainEdgeShapePrefabs EdgeShapes { get; }

        // 챕터(맵 키)별 모습입니다(타일 맞춤 설계 TA7). 기본 모습에만 있고, 없으면 null입니다. 바깥은 ForChapter로만 읽습니다.
        private readonly Dictionary<int, TerrainVisualData> _chapterLooks;

        /// <summary>붙은 모양에 따라 프리팹을 바꾸는 종류인지입니다(모양 칸이 하나라도 있음, 지형 이웃 모양 설계 TC1).</summary>
        public bool UsesEdgeShapes => EdgeShapes.HasAny;

        /// <summary>
        /// 이 모습이 속한 챕터(맵 키)입니다. 0이면 기본 모습(챕터 모습 줄이 없는 챕터가 씀)이고, 1 이상이면 그 챕터의 모습입니다(타일 맞춤 설계 TA7).
        /// 지형 표시의 풀 열쇠(<c>TerrainLookKey</c>)가 이 값을 함께 써서 챕터마다 다른 프리팹을 섞지 않습니다.
        /// </summary>
        public int ChapterKey { get; }

        /// <param name="chapterKey">이 모습의 챕터입니다. 기본 모습은 0, 챕터 모습은 1 이상입니다.</param>
        /// <param name="chapterLooks">기본 모습에 딸린 챕터 모습들입니다. 종류·방식이 같고 이웃 모양 사용 여부가 기본 모습과 같아야 합니다.</param>
        /// <param name="quicksandPresentation">모래지옥 연출 설정입니다. 모래지옥 외형만 넘기고, 넘길지는 SO 검사가 정합니다.</param>
        /// <param name="fumarolePresentation">분기공 연출 설정입니다. 분기공 외형만 넘기고, 넘길지는 SO 검사가 정합니다.</param>
        internal TerrainVisualData(TerrainContentKind kind, TerrainVisualMode visualMode, string displayName, string description, Sprite icon,
            GameObject prefab, Vector3 localOffset, Vector3 localScale, float surfaceHeight = 0f, TerrainEdgeShapePrefabs edgeShapes = null,
            TornadoPresentationSettingsData tornadoPresentation = null, float weakGroundDropPerEntry = DefaultWeakGroundDropPerEntry,
            int chapterKey = 0, IReadOnlyList<TerrainVisualData> chapterLooks = null,
            QuicksandPresentationSettingsData quicksandPresentation = null, FumarolePresentationSettingsData fumarolePresentation = null)
        {
            if (kind == TerrainContentKind.None || !System.Enum.IsDefined(typeof(TerrainContentKind), kind))
            {
                throw new InvalidOperationException("지형 표현에는 지원되는 종류 키가 필요합니다.");
            }

            if (!System.Enum.IsDefined(typeof(TerrainVisualMode), visualMode))
            {
                throw new InvalidOperationException("지형 표현에는 지원되는 표시 방식이 필요합니다.");
            }

            if (!float.IsFinite(localOffset.x) || !float.IsFinite(localOffset.y) || !float.IsFinite(localOffset.z)
                || !float.IsFinite(localScale.x) || !float.IsFinite(localScale.y) || !float.IsFinite(localScale.z)
                || localScale.x <= 0f || localScale.y <= 0f || localScale.z <= 0f)
            {
                throw new InvalidOperationException("지형 표현 보정은 유한한 값이고 크기는 양수여야 합니다.");
            }

            if (!float.IsFinite(surfaceHeight))
            {
                throw new InvalidOperationException($"{kind}: 지형 표면 높이는 유한해야 합니다.");
            }

            // 방식별 규칙은 이 생성자 한 곳입니다(묶음 끝 검토 L2). 타일 위는 그릴 프리팹이 있어야 하고, 높이는 바탕 위로 올리는 값입니다.
            // 바닥 교체는 프리팹이 없으면 타일만 비웁니다(타일 교체 설계 TR1).
            if (visualMode == TerrainVisualMode.OnTile && prefab == null)
            {
                throw new InvalidOperationException($"{kind}: 타일 위(OnTile) 지형은 프리팹이 필요합니다.");
            }

            if (visualMode == TerrainVisualMode.OnTile && surfaceHeight < 0f)
            {
                throw new InvalidOperationException($"{kind}: 타일 위(OnTile) 지형의 표면 높이는 0 이상이어야 합니다. 바닥보다 낮은 칸은 바닥 교체(ReplaceTile)로 둡니다.");
            }

            // 토네이도 외형은 덮는 칸들의 바탕 위에 놓이는 연출이라 타일을 바꾸지 않습니다(타일 교체 설계 P5).
            if (kind == TerrainContentKind.Tornado && visualMode != TerrainVisualMode.OnTile)
            {
                throw new InvalidOperationException("토네이도 외형은 타일 위(OnTile) 방식이어야 합니다.");
            }

            edgeShapes ??= TerrainEdgeShapePrefabs.None;
            // 빈 모양 칸은 Center(기본 프리팹)로 그리므로 모양을 쓰면 기본 프리팹이 있어야 합니다.
            if (edgeShapes.HasAny && prefab == null)
            {
                throw new InvalidOperationException($"{kind}: 이웃 모양을 쓰면 Center 프리팹(Prefab)이 필요합니다.");
            }

            Kind = kind;
            VisualMode = visualMode;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? kind.ToString() : displayName;
            Description = description ?? string.Empty;
            Icon = icon;
            Prefab = prefab;
            LocalOffset = localOffset;
            LocalScale = localScale;
            SurfaceHeight = surfaceHeight;
            if (!float.IsFinite(weakGroundDropPerEntry) || weakGroundDropPerEntry < 0f)
                throw new InvalidOperationException("약한 지반의 1회 하강량은 유한한 0 이상이어야 합니다.");
            WeakGroundDropPerEntry = weakGroundDropPerEntry;
            EdgeShapes = edgeShapes;
            TornadoPresentation = tornadoPresentation;
            QuicksandPresentation = quicksandPresentation;
            FumarolePresentation = fumarolePresentation;
            if (chapterKey < 0)
                throw new InvalidOperationException($"{kind}: 지형 모습의 챕터 키는 0(기본 모습) 이상이어야 합니다: {chapterKey}.");
            ChapterKey = chapterKey;
            _chapterLooks = CreateChapterLooks(chapterLooks);
        }

        /// <summary>
        /// 모양의 프리팹입니다. Center는 <see cref="Prefab"/>이고, 비어 있는 모양 칸은 null입니다.
        /// 빈 칸을 무엇으로 그릴지는 표시 쪽 외형 선택 한 곳이 정합니다.
        /// </summary>
        public GameObject ShapePrefab(TerrainEdgeShape shape) =>
            shape == TerrainEdgeShape.Center ? Prefab : EdgeShapes.Of(shape);

        /// <summary>
        /// 그 챕터(맵 키)에서 그릴 모습입니다(타일 맞춤 설계 TA7). 챕터 모습 줄이 있으면 그 모습이고, 없거나 챕터가 0 이하면 이 기본 모습입니다.
        /// 이름·설명·아이콘·표시 방식은 모든 모습이 같으므로, 그리는 곳(프리팹·보정·표면 높이를 읽는 곳)만 이것을 부릅니다.
        /// </summary>
        public TerrainVisualData ForChapter(int chapterKey) =>
            chapterKey > 0 && _chapterLooks != null && _chapterLooks.TryGetValue(chapterKey, out TerrainVisualData look) ? look : this;

        // 챕터 모습 규칙의 원본입니다(TA7). 표시 방식·이웃 모양 사용 여부가 챕터마다 다르면 높이 뜻·스테이지 외형 회전 검사(SO 모드 도구 포함)가
        // 챕터마다 달라지므로 기본 모습과 같아야 합니다. 토네이도는 전용 연출 설정이 프리팹 크기에 묶여 있어 모든 챕터가 같은 모습을 씁니다.
        private Dictionary<int, TerrainVisualData> CreateChapterLooks(IReadOnlyList<TerrainVisualData> chapterLooks)
        {
            if (chapterLooks == null || chapterLooks.Count == 0) return null;
            if (ChapterKey != 0)
                throw new InvalidOperationException($"{Kind}: 챕터 모습 안에 다시 챕터 모습을 둘 수 없습니다.");
            if (Kind == TerrainContentKind.Tornado)
                throw new InvalidOperationException("토네이도 외형은 챕터 모습을 쓸 수 없습니다. 모든 챕터가 같은 모습을 씁니다.");
            var looks = new Dictionary<int, TerrainVisualData>(chapterLooks.Count);
            foreach (TerrainVisualData look in chapterLooks)
            {
                if (look == null)
                    throw new InvalidOperationException($"{Kind}: 빈 챕터 모습이 있습니다.");
                if (look.ChapterKey < 1)
                    throw new InvalidOperationException($"{Kind}: 챕터 모습의 챕터 키는 1 이상이어야 합니다: {look.ChapterKey}.");
                if (look.Kind != Kind || look.VisualMode != VisualMode)
                    throw new InvalidOperationException($"{Kind}: 챕터 {look.ChapterKey} 모습의 종류·표시 방식이 기본 모습과 다릅니다.");
                if (look.UsesEdgeShapes != UsesEdgeShapes)
                    throw new InvalidOperationException(
                        $"{Kind}: 챕터 {look.ChapterKey} 모습의 이웃 모양 사용 여부(모양 칸이 하나라도 있는지)가 기본 모습과 같아야 합니다.");
                if (!looks.TryAdd(look.ChapterKey, look))
                    throw new InvalidOperationException($"{Kind}: 챕터 {look.ChapterKey} 모습이 두 줄입니다.");
            }
            return looks;
        }
    }

    /// <summary>
    /// 지형 외형 하나의 챕터(맵 키) 모습 입력입니다(타일 맞춤 설계 TA7). 줄 하나가 그 챕터의 모습 전체(프리팹·이웃 모양·보정·표면 높이)이고,
    /// 이름·설명·아이콘·표시 방식·약한 지반 하강량은 기본 외형 값을 함께 씁니다.
    /// </summary>
    [Serializable]
    internal sealed class TerrainChapterLookInput
    {
        [Tooltip("이 모습을 쓰는 챕터(맵 키)입니다. 1 이상이고, 한 외형 안에서 두 줄이 같으면 안 됩니다.")]
        [Min(1), SerializeField] private int chapterKey = 2;
        [Tooltip("이 챕터의 프리팹입니다. 규칙은 기본 Prefab과 같습니다(타일 위는 필수, 바닥 교체는 비우면 타일만 비움).")]
        [SerializeField] private GameObject prefab;
        [Tooltip("기본 Local Offset과 같은 뜻의 위치 보정입니다.")]
        [SerializeField] private Vector3 localOffset;
        [Tooltip("기본 Local Scale과 같은 뜻의 XYZ 배율입니다. 0이면 안 됩니다.")]
        [SerializeField] private Vector3 localScale = Vector3.one;
        [Tooltip("기본 Surface Height와 같은 뜻의 칸 표면 높이입니다. 이 챕터 프리팹의 높이에 맞춥니다.")]
        [SerializeField] private float surfaceHeight;
        [Tooltip("이웃 모양 칸입니다. 기본 모습이 이웃 모양을 쓰면 이 줄도 하나 이상 채우고, 안 쓰면 모두 비웁니다.")]
        [SerializeField] private GameObject oneSidePrefab;
        [SerializeField] private GameObject twoSidePrefab;
        [SerializeField] private GameObject twoSideOppositePrefab;
        [SerializeField] private GameObject threeSidePrefab;
        [SerializeField] private GameObject fourSidePrefab;

        internal TerrainVisualData CreateData(TerrainContentKind kind, TerrainVisualMode visualMode, string displayName, string description,
            Sprite icon, float weakGroundDropPerEntry)
        {
            try
            {
                return new TerrainVisualData(kind, visualMode, displayName, description, icon, prefab, localOffset, localScale, surfaceHeight,
                    new TerrainEdgeShapePrefabs(oneSidePrefab, twoSidePrefab, twoSideOppositePrefab, threeSidePrefab, fourSidePrefab),
                    null, weakGroundDropPerEntry, chapterKey);
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException($"챕터 {chapterKey} 모습: {error.Message}", error);
            }
        }
    }

    /// <summary>ViewGroup에서 설정할 지형 외형 SO입니다. 비어 있는 리소스는 후속 표시 연결 전에 지정합니다.</summary>
    [CreateAssetMenu(fileName = "NewTerrainVisual", menuName = "ProjectL/Database/View/TerrainVisual")]
    internal sealed class TerrainVisualDataSO : DatabaseItem
    {
        [SerializeField] private TerrainContentKind kind = TerrainContentKind.HighGround;
        [Tooltip("OnTile: 바닥 타일 위에 프리팹을 놓습니다(효과·벽·고지대, 프리팹 필수). ReplaceTile: 그 칸의 바닥 타일을 이 외형으로 바꿉니다(약한 지반·낭떠러지, 프리팹이 없으면 타일만 비움).")]
        [SerializeField] private TerrainVisualMode visualMode = TerrainVisualMode.OnTile;
        [SerializeField] private string displayName;
        [TextArea(2, 6)]
        [SerializeField] private string description;
        [SerializeField] private Sprite icon;
        [Tooltip("이 종류의 프리팹입니다. 이웃 모양을 쓰면 Center(드러난 변 없음)이자 빈 모양 칸의 대체입니다.")]
        [SerializeField] private GameObject prefab;
        [Tooltip("OnTile은 한 칸 = 2 기준의 필드 축 위치 보정입니다. ReplaceTile은 타일이 있으면 타일 루트 축, 없으면 필드 축의 로컬 보정입니다.")]
        [SerializeField] private Vector3 localOffset;
        [Tooltip("프리팹 루트에 곱하는 XYZ 배율입니다. OnTile은 한 칸 = 2 기준이며 칸 간격을 따릅니다. ReplaceTile은 배치 부모의 배율을 따릅니다.")]
        [SerializeField] private Vector3 localScale = Vector3.one;
        [Tooltip("OnTile은 한 칸 = 2 기준으로 바탕 위에 올리는 블록 높이(0 이상)입니다. ReplaceTile은 필드 바닥면 기준의 새 윗면 높이로, 필드 로컬 단위이며 음수도 허용합니다.")]
        [SerializeField] private float surfaceHeight;
        [Tooltip("약한 지반 교체 타일을 한 번 밟을 때 내려가는 필드 로컬 높이입니다. 0이면 내려가지 않습니다.")]
        [Min(0f), SerializeField] private float weakGroundDropPerEntry = TerrainVisualData.DefaultWeakGroundDropPerEntry;
        [Tooltip("토네이도에만 연결하는 전용 연출 설정입니다.")]
        [SerializeField] private TornadoPresentationSettingsSO tornadoPresentation;
        [Tooltip("모래지옥에만 연결하는 전용 연출 설정입니다(가라앉기·올라오기 시간·깊이, 큐, 소리). 모래지옥이면 필수입니다.")]
        [SerializeField] private QuicksandPresentationSettingsSO quicksandPresentation;
        [Tooltip("분기공에만 연결하는 전용 연출 설정입니다(분출 큐·피격까지 시간·소리). 분기공이면 필수입니다.")]
        [SerializeField] private FumarolePresentationSettingsSO fumarolePresentation;

        [Header("이웃 모양 (비우면 Center = Prefab, R0)")]
        [Tooltip("드러난 변 하나입니다. R0 기준 드러난 쪽은 동(+X)입니다.")]
        [SerializeField] private GameObject oneSidePrefab;
        [Tooltip("이웃한 드러난 변 둘(바깥 모서리)입니다. R0 기준 드러난 쪽은 북(+Z)·동입니다.")]
        [SerializeField] private GameObject twoSidePrefab;
        [Tooltip("마주 보는 드러난 변 둘(폭 1 줄)입니다. R0 기준 드러난 쪽은 동·서입니다.")]
        [SerializeField] private GameObject twoSideOppositePrefab;
        [Tooltip("드러난 변 셋(끝)입니다. R0 기준 드러난 쪽은 북·동·서이고 남에 이웃이 있습니다.")]
        [SerializeField] private GameObject threeSidePrefab;
        [Tooltip("드러난 변 넷(외딴 칸)입니다.")]
        [SerializeField] private GameObject fourSidePrefab;

        [Header("챕터별 모습 (줄이 없는 챕터는 위 기본 모습)")]
        [Tooltip("챕터(맵 키)마다 프리팹·이웃 모양·보정·표면 높이를 바꿉니다(타일 맞춤 설계 TA7). 이름·설명·아이콘·표시 방식·약한 지반 하강량은 위 값을 함께 씁니다. " +
                 "이웃 모양을 쓰는지(모양 칸이 하나라도 있음)는 기본 모습과 같아야 하고, 토네이도는 쓸 수 없습니다.")]
        [SerializeField] private List<TerrainChapterLookInput> chapterLooks = new();

        public override IData GetData()
        {
            if (kind == TerrainContentKind.Tornado && tornadoPresentation == null)
                throw new InvalidOperationException("토네이도 외형에는 전용 연출 설정이 필요합니다.");
            if (kind != TerrainContentKind.Tornado && tornadoPresentation != null)
                throw new InvalidOperationException("토네이도 연출 설정은 다른 지형에 연결할 수 없습니다.");
            // 모래지옥 연출 설정도 토네이도와 같은 규칙입니다(모래지옥 View 계획 Tb.3). 그 종류면 필수, 아니면 비워야 합니다.
            if (kind == TerrainContentKind.Quicksand && quicksandPresentation == null)
                throw new InvalidOperationException("모래지옥 외형에는 전용 연출 설정이 필요합니다.");
            if (kind != TerrainContentKind.Quicksand && quicksandPresentation != null)
                throw new InvalidOperationException("모래지옥 연출 설정은 다른 지형에 연결할 수 없습니다.");
            // 분기공 연출 설정도 같은 규칙입니다(분기공 View 계획 Tb.3).
            if (kind == TerrainContentKind.Fumarole && fumarolePresentation == null)
                throw new InvalidOperationException("분기공 외형에는 전용 연출 설정이 필요합니다.");
            if (kind != TerrainContentKind.Fumarole && fumarolePresentation != null)
                throw new InvalidOperationException("분기공 연출 설정은 다른 지형에 연결할 수 없습니다.");
            return new TerrainVisualData(kind, visualMode, displayName, description, icon, prefab, localOffset, localScale, surfaceHeight,
                new TerrainEdgeShapePrefabs(oneSidePrefab, twoSidePrefab, twoSideOppositePrefab, threeSidePrefab, fourSidePrefab),
                tornadoPresentation != null ? tornadoPresentation.GetData() : null, weakGroundDropPerEntry, 0, CreateChapterLooks(),
                quicksandPresentation != null ? quicksandPresentation.GetData() : null,
                fumarolePresentation != null ? fumarolePresentation.GetData() : null);
        }

        // 줄마다 새 순수 값을 만듭니다(P2). 규칙 검사는 순수 값 생성자 한 곳입니다.
        private List<TerrainVisualData> CreateChapterLooks()
        {
            if (chapterLooks == null || chapterLooks.Count == 0) return null;
            var looks = new List<TerrainVisualData>(chapterLooks.Count);
            foreach (TerrainChapterLookInput look in chapterLooks)
            {
                if (look == null) throw new InvalidOperationException($"{name}: 빈 챕터 모습 줄이 있습니다.");
                looks.Add(look.CreateData(kind, visualMode, displayName, description, icon, weakGroundDropPerEntry));
            }
            return looks;
        }
    }
}
