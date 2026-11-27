namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 한 프레임에 사슬 몸통이 곧은 줄에서 얼마나 벗어나는지입니다. 기본값은 벗어나지 않음(곧은 줄)입니다.
    /// 뻗은 채 멈춘 동안에는 떨림, 회수 중에는 채찍 하나만 0보다 큽니다. 폭·물결 모양은 사슬 표 값이고, 여기에는 세기와 시간만 담습니다.
    /// </summary>
    internal readonly struct FieldLavaChainSway
    {
        private FieldLavaChainSway(float whip, float twang, float time)
        {
            Whip = whip;
            Twang = twang;
            Time = time;
        }

        /// <summary>회수 중 채찍(좌우 출렁임·튀어 오름)의 세기입니다(0~1).</summary>
        internal float Whip { get; }

        /// <summary>뻗은 채 멈춘 동안 팽팽한 사슬이 떠는 세기입니다(0~1).</summary>
        internal float Twang { get; }

        /// <summary>이 단계(멈춤 또는 회수)가 시작된 뒤 지난 시간(초)입니다. 물결이 이 시간에 따라 흘러갑니다.</summary>
        internal float Time { get; }

        /// <summary>둘 중 지금 쓰는 세기입니다. 고리 하나하나의 달그락거림이 이 세기를 따릅니다.</summary>
        internal float Strength => Whip > Twang ? Whip : Twang;

        internal static FieldLavaChainSway Whipping(float strength, float time) => new(strength, 0f, time);

        internal static FieldLavaChainSway Twanging(float strength, float time) => new(0f, strength, time);
    }
}
