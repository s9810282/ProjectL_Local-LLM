using System;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.LobbyVisual.Item;
using ProjectL.Systems.DataBaseSystem.Data.View.Table.Unit.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Ids;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Lobby
{
    /// <summary>로비 씬 표시(방·판·캐릭터)가 쓰는 값의 묶음입니다(로비 리팩토링 2차 설계 N-01).</summary>
    internal sealed class LobbySceneServices
    {
        internal LobbySceneServices(LobbyBoardData board,
            LobbyCharacterPresentationData characterPresentation, Func<EntityKey, UnitVisualData> unitVisuals)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            CharacterPresentation = characterPresentation ?? throw new ArgumentNullException(nameof(characterPresentation));
            UnitVisuals = unitVisuals ?? throw new ArgumentNullException(nameof(unitVisuals));
        }

        internal LobbyBoardData Board { get; }
        internal LobbyCharacterPresentationData CharacterPresentation { get; }
        internal Func<EntityKey, UnitVisualData> UnitVisuals { get; }
    }
}
