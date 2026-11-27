using System;
using UnityEngine;

namespace ProjectL.Tool.Editor
{
    /// <summary>원고 목록에서 SO가 이동하거나 사라진 뒤에도 원문 기준과 입력한 글을 보관합니다.</summary>
    [Serializable]
    internal sealed class GameTextDraft
    {
        [SerializeField] private GameTextEdit edit;
        [SerializeField] private ScriptableObject asset;
        [SerializeField] private string assetName;
        [SerializeField] private string label;
        [SerializeField] private string text;
        [SerializeField] private string error;

        internal GameTextDraft(GameTextRow row)
        {
            edit = GameTextEdit.Open(row);
            asset = row.Asset;
            assetName = row.AssetName;
            label = $"{row.Category} › {row.DisplayName} › {row.Label}";
            text = edit.Original;
        }

        internal GameTextEdit Edit => edit;
        internal ScriptableObject Asset => asset;
        internal string AssetName => asset != null ? asset.name : assetName;
        internal string Label => label;
        internal string Text { get => text; set => text = value; }
        internal string Error { get => error; set => error = value; }
        internal bool Modified => edit.PendingSave || text != edit.Original;
    }
}
