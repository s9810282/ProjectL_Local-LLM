using System;
using System.Collections.Generic;
using ProjectL.Framework.SystemBase;
using ProjectL.Render.Shader.View.CustomShader.UI.Runtime;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Current;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.LoadingSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Base;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Deck;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.ServiceKeys.Runtime;
using UnityEngine;

namespace ProjectL.Render.Shader.View.CustomShader.UI.Integration
{
    /// <summary>유지 여정 UI를 로딩 서비스의 덮기/걷어내기 수명에 연결한다.
    /// 화면이 열릴 때의 챕터(Buffer CurrentMapKey)로 위젯과 로딩음을, 지금 Run의 메인으로 마차 그림을 고르고,
    /// 닫힐 때까지 그대로 쓴다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public sealed class SandstormLoadingUI : GlobalUIBase, ILodingPresentation
    {
        // Boot 씬의 UI 플레이어 Loading 슬롯에서 쓰는 프리셋 순서입니다.
        private const int Chapter1LoadingPreset = 0;
        private const int Chapter2LoadingPreset = 1;

        /// <summary>맵 키 하나에 쓸 위젯 하나. 목록에 없는 챕터는 기본 위젯(visual)을 쓴다.</summary>
        [Serializable]
        private struct ChapterVisual
        {
            [SerializeField, Min(1)] private int mapKey;
            [SerializeField] private SandstormTransitionVisual visual;

            public int MapKey => mapKey;
            public SandstormTransitionVisual Visual => visual;
        }

        /// <summary>메인 캐릭터 하나에 쓸 마차 아틀라스 하나. 목록에 없는 메인·메인을 모를 때는 위젯의 기본 아틀라스(아킴보)를 쓴다.</summary>
        [Serializable]
        private struct MainWagonAtlas
        {
            [SerializeField] private EntityKey mainKey;
            [SerializeField] private Texture2D atlas;

            public EntityKey MainKey => mainKey;
            public Texture2D Atlas => atlas;
        }

        [Tooltip("기본 모습. 1장, 맵이 없을 때, 목록에 없는 챕터에서 쓴다. 화면의 첫 자식이어야 한다.")]
        [SerializeField] private SandstormTransitionVisual visual;
        [Tooltip("챕터(맵 키)별 모습. 위젯은 이 화면의 자식이고 평소에는 꺼 둔다.")]
        [SerializeField] private List<ChapterVisual> chapterVisuals = new List<ChapterVisual>();
        [Tooltip("메인 캐릭터별 마차(운전자) 아틀라스. 챕터 모습과 상관없이 마차 그림만 바꾼다. " +
            "목록에 없는 메인이나 메인이 정해지지 않았을 때(개발 진입 등)는 위젯의 기본 아틀라스를 쓴다.")]
        [SerializeField] private List<MainWagonAtlas> mainWagonAtlases = new List<MainWagonAtlas>();
        private ILodingSystemService _loading;
        private IAudioSystemService _audio;
        private ICurrentProgressBufferReadSink _progress;
        private IRunDeckReadSink _deck;
        private ICharacterBufferReadSink _characters;
        private SandstormTransitionVisual _current;

        public override UIId ID => UIId.Loading;
        public override bool OpenWithGlobalUI => false;
        public bool IsCovered => Current.IsReadyForSceneChange;
        public bool IsHidden => Current.IsHidden;

        /// <summary>지금 쓰는 위젯. 한 번도 열리지 않았으면 기본 위젯.</summary>
        private SandstormTransitionVisual Current => _current != null ? _current : visual;

        public SandstormLoadingUI()
        {
            Policy = UIOpenPolicy.Parallel;
        }

        public void ValidateConfiguration()
        {
            ValidateVisual(visual, "visual");
            for (int i = 0; i < chapterVisuals.Count; i++)
            {
                ChapterVisual entry = chapterVisuals[i];
                string label = $"chapterVisuals[{i}]";
                if (entry.MapKey <= 0)
                {
                    throw new InvalidOperationException($"{name} (UIId.Loading): {label}의 맵 키는 1 이상이어야 한다. 지금 {entry.MapKey}.");
                }
                if (entry.Visual == visual)
                {
                    throw new InvalidOperationException($"{name} (UIId.Loading): {label}의 위젯이 기본 visual과 같다.");
                }
                for (int j = 0; j < i; j++)
                {
                    if (chapterVisuals[j].MapKey == entry.MapKey)
                    {
                        throw new InvalidOperationException($"{name} (UIId.Loading): 맵 키 {entry.MapKey}가 chapterVisuals에 두 번 있다.");
                    }
                    if (entry.Visual != null && chapterVisuals[j].Visual == entry.Visual)
                    {
                        throw new InvalidOperationException($"{name} (UIId.Loading): {label}의 위젯이 chapterVisuals[{j}]와 같다.");
                    }
                }
                ValidateVisual(entry.Visual, label);
            }
            for (int i = 0; i < mainWagonAtlases.Count; i++)
            {
                MainWagonAtlas entry = mainWagonAtlases[i];
                string label = $"mainWagonAtlases[{i}]";
                if (entry.MainKey == EntityKey.None || !Enum.IsDefined(typeof(EntityKey), entry.MainKey))
                {
                    throw new InvalidOperationException($"{name} (UIId.Loading): {label}의 메인 키가 올바르지 않다. 지금 {entry.MainKey}.");
                }
                if (entry.Atlas == null || entry.Atlas.width != JourneySpriteLayout.AtlasSize || entry.Atlas.height != JourneySpriteLayout.AtlasSize)
                {
                    throw new InvalidOperationException(
                        $"{name} (UIId.Loading): {label}에 {JourneySpriteLayout.AtlasSize}×{JourneySpriteLayout.AtlasSize} 여정 아틀라스가 필요하다.");
                }
                for (int j = 0; j < i; j++)
                {
                    if (mainWagonAtlases[j].MainKey == entry.MainKey)
                    {
                        throw new InvalidOperationException($"{name} (UIId.Loading): 메인 {entry.MainKey}가 mainWagonAtlases에 두 번 있다.");
                    }
                }
            }
        }

        public override void Open()
        {
            ValidateConfiguration();
            IAudioSystemService audio = _audio
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): AudioSystem 바인딩이 필요합니다.");
            ICurrentProgressBufferReadSink progress = _progress
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): Buffer 바인딩이 필요합니다.");
            if (_deck == null || _characters == null)
            {
                throw new InvalidOperationException($"{name} (UIId.Loading): 메인을 읽을 Buffer(RunDeck·Character) 바인딩이 필요합니다.");
            }
            // 그림과 소리는 한 로딩 구간을 시작할 때 같은 챕터에서 고른다.
            bool opening = !gameObject.activeSelf || _current == null;
            bool hasMap = progress.HasMap;
            int mapKey = hasMap ? progress.CurrentMapKey : 0;
            if (opening)
            {
                _current = VisualFor(hasMap, mapKey);
                _current.SetWagonAtlas(WagonAtlasFor(TryReadMain(out EntityKey main), main));
                ShowOnly(_current);
            }
            base.Open();
            // 비활성 상태에서 만든 중첩 Canvas도 활성화된 뒤 정렬 오버라이드를 확정한다.
            GetComponent<Canvas>().overrideSorting = true;
            // Open이 돌아온 뒤에는 하위 OnEnable의 초기화도 끝나 있다.
            _current.Cover();
            // 이름 있는 인자로 FMODPlus의 AudioPlayerId를 받는 오버로드를 제외합니다.
            if (opening)
                audio.Play(UiEvent.Loading, presetIndex: mapKey == 2 ? Chapter2LoadingPreset : Chapter1LoadingPreset);
        }

        private void Awake() => ValidateConfiguration();

        public override void BindUIService(ISystemServiceStoreReader resolver)
        {
            base.BindUIService(resolver);
            ValidateConfiguration();
            var global = resolver.GetService(SystemGroupsService.Global);
            ILodingSystemService loading = global.LodingServiceCommand.LodingService;
            IAudioSystemService audio = global.AudioServiceCommand
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): AudioSystem 서비스가 필요합니다.");
            var buffers = resolver.GetService(BufferSystemKey.Buffer)
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): 챕터·메인을 읽을 Buffer가 필요합니다.");
            ICurrentProgressBufferReadSink progress = buffers.CurrentProgressReadSink
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): 챕터를 읽을 Buffer(CurrentProgress)가 필요합니다.");
            IRunDeckReadSink deck = buffers.RunDeckReadSink
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): 메인을 읽을 Buffer(RunDeck)가 필요합니다.");
            ICharacterBufferReadSink characters = buffers.CharacterReadSink
                ?? throw new InvalidOperationException($"{name} (UIId.Loading): 메인을 읽을 Buffer(Character)가 필요합니다.");
            if (_loading != null && !ReferenceEquals(_loading, loading))
                throw new InvalidOperationException(name + ": 로딩 서비스가 이미 연결되어 있습니다.");
            loading.BindPresentation(this);
            _loading = loading;
            _audio = audio;
            _progress = progress;
            _deck = deck;
            _characters = characters;
        }

        public void BeginCover()
        {
            if (UISystemService == null)
                throw new InvalidOperationException(name + " (UIId.Loading): UISystem 바인딩이 필요합니다.");
            UISystemService.OpenUI(ID, true);
        }

        public void BeginReveal() => Current.Reveal();

        public void End() => UISystemService.CloseUI(ID);

        protected override void OnUIHidden()
        {
            _audio?.Stop(UiEvent.Loading);
            SandstormTransitionVisual current = Current;
            if (current != null)
            {
                current.ResetVisual();
            }
        }

        private void OnDestroy()
        {
            _loading?.UnbindPresentation(this);
            _loading = null;
        }

        /// <summary>챕터 → 위젯 대응의 유일한 규칙. 맵이 없거나 목록에 없으면 기본 위젯.</summary>
        private SandstormTransitionVisual VisualFor(bool hasMap, int mapKey)
        {
            if (hasMap)
            {
                for (int i = 0; i < chapterVisuals.Count; i++)
                {
                    if (chapterVisuals[i].MapKey == mapKey)
                    {
                        return chapterVisuals[i].Visual;
                    }
                }
            }
            return visual;
        }

        /// <summary>지금 Run 확정 덱의 메인 키. 덱이 없거나(Run 전·개발 진입 등) 보유 기록이 맞지 않으면 false.
        /// 로딩 화면은 메인을 몰라도 기본 그림으로 열려야 하므로 예외 대신 false를 돌려준다.</summary>
        private bool TryReadMain(out EntityKey key)
        {
            key = EntityKey.None;
            if (!_deck.TryGetCurrent(out RunDeckSnapshot deck) || deck == null)
            {
                return false;
            }
            if (!_characters.TryGetOwned(deck.MainId, out OwnedCharacterRecord main) || main == null ||
                main.Role != CharacterOwnershipRole.Main)
            {
                return false;
            }
            key = main.CharacterKey;
            return true;
        }

        /// <summary>메인 → 마차 아틀라스 대응의 유일한 규칙. 메인을 모르거나 목록에 없으면 null(위젯 기본 = 아킴보).</summary>
        private Texture2D WagonAtlasFor(bool hasMain, EntityKey mainKey)
        {
            if (hasMain)
            {
                for (int i = 0; i < mainWagonAtlases.Count; i++)
                {
                    if (mainWagonAtlases[i].MainKey == mainKey)
                    {
                        return mainWagonAtlases[i].Atlas;
                    }
                }
            }
            return null;
        }

        /// <summary>고른 위젯만 켜 둔다. 화면이 켜지기 전에 부르므로 고른 위젯만 OnEnable이 돈다.</summary>
        private void ShowOnly(SandstormTransitionVisual selected)
        {
            visual.gameObject.SetActive(visual == selected);
            for (int i = 0; i < chapterVisuals.Count; i++)
            {
                SandstormTransitionVisual candidate = chapterVisuals[i].Visual;
                candidate.gameObject.SetActive(candidate == selected);
            }
        }

        private void ValidateVisual(SandstormTransitionVisual target, string label)
        {
            if (target == null || !target.transform.IsChildOf(transform))
            {
                throw new InvalidOperationException($"{name} (UIId.Loading): {label}에 이 화면 하위의 SandstormTransitionVisual 참조가 필요하다.");
            }
            if (target.UseExternalClock)
            {
                throw new InvalidOperationException($"{name} (UIId.Loading): {label}은 자동 시간원을 사용해야 한다.");
            }
            target.ValidateConfiguration();
        }
    }
}
