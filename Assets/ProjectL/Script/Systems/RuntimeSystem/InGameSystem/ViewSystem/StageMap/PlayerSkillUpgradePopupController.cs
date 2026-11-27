using System;
using System.Collections.Generic;
using ProjectL.Systems.DataBaseSystem.Queries.ViewDataBase.ViewTable;
using ProjectL.Systems.RuntimeSystem.ErrorHandling;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.AudioSystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.UISystem.Screens.Stage;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Common;
using UnityEngine;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageMap
{
    /// <summary>보스 보상으로 현재 메인의 액티브 스킬 갈래 하나를 선택합니다.</summary>
    internal sealed class PlayerSkillUpgradePopupController : IPopupViewController, IStageOfferInput, IStageMapViewPopup
    {
        private static readonly PlayerSkillUpgradeKey[] UpgradeKeys =
            (PlayerSkillUpgradeKey[])Enum.GetValues(typeof(PlayerSkillUpgradeKey));
        // 한가한 맵에서 매 프레임 Core 결과 객체를 만들지 않습니다. 첫 표시·입력은 즉시 확인합니다.
        private const float CheckIntervalSeconds = 0.2f;

        private readonly ICharacterRosterService _characters;
        private readonly IPlayerSkillVisualTableQuery _visuals;
        private readonly IUISystemService _ui;
        private readonly IStageOfferDisplay _screen;
        private readonly IAudioSystemService _audio;
        private readonly StageMapViewNotice _notice;
        private readonly StagePopupViewLifetime _lifetime;
        private readonly PlayerSkillUpgradePopupModel _model = new();
        private readonly List<PlayerSkillUpgradeKey> _branches = new(2);
        private readonly Action _tryOpen;
        private readonly Action _tick;
        private PlayerSkillUpgradeAvailability _drawn;
        private float _nextCheckTime;
        private bool _shown;

        internal PlayerSkillUpgradePopupController(ICharacterRosterService characters, IPlayerSkillVisualTableQuery visuals,
            IUISystemService ui, IStageOfferDisplay screen, PopupInputSession input, IPopupViewHost host,
            RuntimeFaultBoundary faults, IAudioSystemService audio, StageMapViewNotice notice)
        {
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _notice = notice ?? throw new ArgumentNullException(nameof(notice));
            _lifetime = new StagePopupViewLifetime("PlayerSkillUpgradePopup", _ui, new StageOfferPopupViewScreen(screen),
                input, this, host, faults);
            _tryOpen = TryOpenCore;
            _tick = TickCore;
        }

        // 노드를 실제로 누를 때는 표시 갱신 주기를 기다리지 않고 현재 Core 판정을 읽습니다.
        internal bool IsPending => ReadAvailability().CanApply;
        public bool IsOpen => _lifetime.IsOpen;
        public bool IsWaiting => false;
        public bool IsMinimized => _lifetime.IsMinimized;

        public void Start() => _lifetime.Start(() =>
        {
            // 이전 연결의 열린 화면은 먼저 닫습니다. 새 연결의 인트로와 증강이 끝나야 다시 열 수 있습니다.
            if (_screen.IsOpen)
            {
                _ui.CloseUI(_screen.ID);
                if (!_lifetime.CanWork) return;
                if (_screen.IsOpen)
                    throw new InvalidOperationException($"[PlayerSkillUpgradePopup] 이전 강화 화면을 닫지 못했습니다. UIId: {_screen.ID}.");
            }
            _screen.SetCanSubmit(false);
            if (_lifetime.CanWork) _screen.BindInput(this);
        }, Dispose);

        internal void TryOpen() => Guard(_tryOpen);
        public void Tick() => Guard(_tick);

        private void TryOpenCore()
        {
            if (_lifetime.CanOpen && IsCheckDue() && IsPending)
                _lifetime.Open();
        }

        private void TickCore()
        {
            _lifetime.Tick();
            if (_shown && IsOpen && _lifetime.CanWork && IsCheckDue())
                Refresh(ReadAvailability());
        }

        private bool IsCheckDue()
        {
            if (Time.unscaledTime < _nextCheckTime) return false;
            _nextCheckTime = Time.unscaledTime + CheckIntervalSeconds;
            return true;
        }

        private PlayerSkillUpgradeAvailability ReadAvailability()
        {
            var current = _characters.ReadPlayerSkillUpgradeAvailability();
            if (current.FailureReason == PlayerSkillUpgradeFailureReason.SourceChanged)
                current = _characters.ReadPlayerSkillUpgradeAvailability();
            return current;
        }

        void IPopupViewController.Show()
        {
            if (!_lifetime.CanWork) return;
            _shown = true;
            Guard(() => Refresh(ReadAvailability()));
        }

        void IPopupViewController.Hide(bool explicitClose)
        {
            _shown = false;
            _nextCheckTime = 0f;
            ClearSelection();
        }

        private void Refresh(PlayerSkillUpgradeAvailability current)
        {
            if (!current.CanApply)
            {
                ClearSelection();
                if (current.FailureReason == PlayerSkillUpgradeFailureReason.SourceChanged)
                {
                    _model.ResetContent("강화 대상을 다시 확인하고 있습니다.");
                    _screen.Render(_model);
                }
                else
                {
                    _lifetime.Close(false);
                }
                return;
            }
            if (MatchesSelection(current)) return;

            var skill = current.Definition;
            var basic = _visuals.Get(skill.Key, PlayerSkillUpgradeKey.None);
            string basicSummary = basic.Summary.Replace("{damagePercent}",
                skill.GetDamagePercent(PlayerSkillUpgradeKey.None).ToString());
            _model.ResetContent($"{current.Chance.SourceChapterKey}장 보스 격파 보상 · 강화 하나를 선택하세요.",
                basic.DisplayName, basicSummary, basic.UpgradeScreenIcon, basic.EffectNote);
            _branches.Clear();
            foreach (var branch in UpgradeKeys)
            {
                if (!skill.SupportsUpgrade(branch)) continue;
                var look = _visuals.Get(skill.Key, branch);
                _branches.Add(branch);
                _model.Add(new StageOfferCardContent(look.UpgradeScreenIcon, look.UpgradeTitle, look.EffectNote,
                    look.Summary, string.Empty, true, false, kindText: look.Category));
            }
            if (_branches.Count == 0)
                throw new InvalidOperationException($"[PlayerSkillUpgradePopup] 선택할 수 있는 강화가 없습니다. 스킬: {skill.Key}.");
            _drawn = current;
            _screen.Render(_model);
            if (_shown && _lifetime.CanWork) _screen.SetCanSubmit(true);
        }

        private bool MatchesSelection(PlayerSkillUpgradeAvailability current) =>
            _drawn != null && current.CanApply && _drawn.RunId == current.RunId &&
            _drawn.RosterRevision == current.RosterRevision && _drawn.MainId == current.MainId &&
            _drawn.Definition.Key == current.Definition.Key && _drawn.Chance == current.Chance;

        // 카드 미리 선택은 화면이 맡고, 강화 확정 버튼만 이 입력을 보냅니다.
        void IStageOfferInput.SelectCard(int index)
        {
            if (!_shown || !IsOpen || !_lifetime.CanWork || _drawn == null || index < 0 || index >= _branches.Count)
                return;
            try
            {
                var current = ReadAvailability();
                if (!MatchesSelection(current))
                {
                    Refresh(current);
                    _notice.Show("강화 대상이 변경되었습니다.");
                    return;
                }
                var offer = _drawn;
                var branch = _branches[index];
                ClearSelection();
                var result = _characters.TryApplyPlayerSkillUpgrade(offer.RunId, offer.RosterRevision, offer.MainId, branch);
                if (result.Succeeded)
                {
                    _audio.Play(UiEvent.Upgrade);
                    _lifetime.Close(false);
                    return;
                }
                Refresh(ReadAvailability());
                _notice.Show("강화를 적용할 수 없어 현재 선택지를 다시 확인했습니다.");
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        // 강화 선택은 필수입니다. 화면에서 나가기 버튼을 숨깁니다.
        void IStageOfferInput.Exit()
        {
        }

        private void ClearSelection()
        {
            _drawn = null;
            _branches.Clear();
            if (_lifetime.IsCurrent) _screen.SetCanSubmit(false);
        }

        private void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                _lifetime.Report(error);
            }
        }

        public void Dispose()
        {
            _shown = false;
            _lifetime.Dispose(ClearSelection, () => _screen.BindInput(null));
        }
    }
}
