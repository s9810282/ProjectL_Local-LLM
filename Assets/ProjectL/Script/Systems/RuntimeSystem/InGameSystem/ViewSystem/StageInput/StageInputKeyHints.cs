using System;
using ProjectL.Systems.RuntimeSystem.GlobalSystem.InputSystem.View;
using TMPro;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.StageInput
{
    /// <summary>
    /// 스테이지 버튼에 붙는 단축키 안내 글자(예: "[Space]")를 씁니다.
    /// 키 이름은 키 설정 화면과 같은 원본(<see cref="IKeyBindingService.GetKeyText"/>)에서 읽어, 키를 바꾸면 버튼 글자도 따라갑니다.
    /// 괄호 꼴은 이 클래스 한 곳에서만 정합니다.
    /// </summary>
    /// <remarks>
    /// 키 이름을 읽을 때마다 문자열이 생기므로 매 프레임 부르지 않고 버튼이 다시 보일 때만 부릅니다.
    /// 글자가 같으면 TMP에 다시 쓰지 않습니다.
    /// </remarks>
    internal static class StageInputKeyHints
    {
        /// <summary>
        /// 안내 글자를 씁니다. 안내 글자는 버튼마다 선택 칸이라 <paramref name="label"/>이 비어 있으면 아무것도 하지 않습니다.
        /// </summary>
        internal static void Apply(TMP_Text label, IKeyBindingService keys, KeyBindingAction action)
        {
            if (label == null)
                return;
            if (keys == null)
                throw new ArgumentNullException(nameof(keys));
            string text = "[" + keys.GetKeyText(action) + "]";
            if (label.text != text)
                label.text = text;
        }
    }
}
