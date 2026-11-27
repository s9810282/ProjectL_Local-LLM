using System;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Character;
using ProjectL.Systems.RuntimeSystem.BufferSystems.Run;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CharacterSystem;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.PlayerSkills;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Roster;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Common;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Core
{
    /// <summary>강화 설치와 강화 기회 소비를 한 거래로 한다. 규칙은 Core가 판단하고, 여기서는 판단에 쓴 원본이 그대로인지만 본다.</summary>
    internal sealed class PlayerSkillUpgradeTransactions
    {
        private readonly IBufferQuery _buffers;
        private readonly ICharacterBufferStore _characters;
        private readonly IRunProgressBufferStore _run;

        internal PlayerSkillUpgradeTransactions(IBufferQuery buffers, ICharacterBufferStore characters, IRunProgressBufferStore run)
        {
            _buffers = buffers ?? throw new ArgumentNullException(nameof(buffers));
            _characters = characters ?? throw new ArgumentNullException(nameof(characters));
            _run = run ?? throw new ArgumentNullException(nameof(run));
        }

        /// <param name="expectedChance">Core가 가용성을 판단할 때 읽은 기회다. 비어 있으면 쓸 기회가 없다는 뜻이라 호출 오류다.</param>
        internal PlayerSkillUpgradeFailureReason TryApply(RosterSourceVersion source, OwnedCharacterRecord expected,
            OwnedCharacterRecord final, PlayerSkillUpgradeChance expectedChance)
        {
            if (expectedChance.IsEmpty)
                throw new ArgumentException("강화 기회 없이 강화를 적용할 수 없습니다.", nameof(expectedChance));
            var failure = Validate(source, expected, expectedChance);
            if (failure != PlayerSkillUpgradeFailureReason.None) return failure;
            var prepared = _characters.PreparePlayerSkillUpgrade(expected, final);
            var consumed = _run.PreparePlayerSkillUpgradeChance(expectedChance, PlayerSkillUpgradeChance.None);
            failure = Validate(source, expected, expectedChance);
            if (failure != PlayerSkillUpgradeFailureReason.None) return failure;
            _characters.InstallPlayerSkillUpgrade(prepared);
            _run.InstallPlayerSkillUpgradeChance(consumed);
            return PlayerSkillUpgradeFailureReason.None;
        }

        private PlayerSkillUpgradeFailureReason Validate(RosterSourceVersion source, OwnedCharacterRecord expected,
            PlayerSkillUpgradeChance expectedChance)
        {
            if (!source.IsCurrent(_buffers) || _run.PlayerSkillUpgradeChance != expectedChance)
                return PlayerSkillUpgradeFailureReason.SourceChanged;
            if (_buffers.CombatStateReadSink.HasBattle || _buffers.CharacterReadSink.Characters.Count != 0)
                return PlayerSkillUpgradeFailureReason.InBattle;
            if (source.RunId.IsEmpty || _buffers.RunProgressReadSink.Outcome != RunOutcome.InProgress)
                return PlayerSkillUpgradeFailureReason.NoActiveRun;
            return source.Deck?.MainId == expected.Id && source.Deck.RunId == source.RunId
                ? PlayerSkillUpgradeFailureReason.None : PlayerSkillUpgradeFailureReason.InvalidMain;
        }
    }
}
