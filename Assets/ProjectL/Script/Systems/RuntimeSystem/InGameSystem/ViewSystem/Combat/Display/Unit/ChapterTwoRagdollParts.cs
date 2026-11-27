using System.Collections.Generic;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Unit
{
    /// <summary>챕터2 사족형·꼬리형 모델의 물리 구간입니다. 부모 구간을 먼저 정의합니다.</summary>
    internal static class ChapterTwoRagdollParts
    {
        internal static readonly (string Bone, string End, string Parent, float Radius, float Mass, float Swing)[] Quadruped =
        {
            ("Pelvis", "Spine", null, 0.8f, 12f, 0f),
            ("Spine", "Head", "Pelvis", 0.8f, 10f, 20f),
            ("Head", "Belly_Head_end", "Spine", 0.4f, 4f, 25f),
            ("Front.Upper.L", "Front.Lower.L", "Spine", 0.3f, 3f, 40f),
            ("Front.Lower.L", "Front.Foot.L", "Front.Upper.L", 0.3f, 2f, 55f),
            ("Front.Foot.L", "Front.Foot.L_end", "Front.Lower.L", 0.4f, 1f, 20f),
            ("Front.Upper.R", "Front.Lower.R", "Spine", 0.3f, 3f, 40f),
            ("Front.Lower.R", "Front.Foot.R", "Front.Upper.R", 0.3f, 2f, 55f),
            ("Front.Foot.R", "Front.Foot.R_end", "Front.Lower.R", 0.4f, 1f, 20f),
            ("Hind.Upper.L", "Hind.Lower.L", "Pelvis", 0.3f, 3f, 40f),
            ("Hind.Lower.L", "Hind.Foot.L", "Hind.Upper.L", 0.3f, 2f, 55f),
            ("Hind.Foot.L", "Hind.Foot.L_end", "Hind.Lower.L", 0.4f, 1f, 20f),
            ("Hind.Upper.R", "Hind.Lower.R", "Pelvis", 0.3f, 3f, 40f),
            ("Hind.Lower.R", "Hind.Foot.R", "Hind.Upper.R", 0.3f, 2f, 55f),
            ("Hind.Foot.R", "Hind.Foot.R_end", "Hind.Lower.R", 0.4f, 1f, 20f),
        };

        internal static readonly (string Bone, string End, string Parent, float Radius, float Mass, float Swing)[] TailBoss = CreateTailBoss();

        private static (string Bone, string End, string Parent, float Radius, float Mass, float Swing)[] CreateTailBoss()
        {
            var parts = new List<(string Bone, string End, string Parent, float Radius, float Mass, float Swing)>
            {
                ("Pelvis", "Spine", null, 0.6f, 12f, 0f),
                ("Spine", "Chest", "Pelvis", 0.55f, 8f, 20f),
                ("Chest", "Head", "Spine", 0.5f, 8f, 20f),
                ("Head", "Head_end", "Chest", 0.45f, 4f, 25f),
                ("UpperArm.L", "Forearm.L", "Chest", 0.35f, 2f, 55f),
                ("Forearm.L", "Hand.L", "UpperArm.L", 0.35f, 1.5f, 65f),
                ("Hand.L", "Hand.L_end", "Forearm.L", 0.35f, 1f, 25f),
                ("UpperArm.R", "Forearm.R", "Chest", 0.35f, 2f, 55f),
                ("Forearm.R", "Hand.R", "UpperArm.R", 0.35f, 1.5f, 65f),
                ("Hand.R", "Hand.R_end", "Forearm.R", 0.35f, 1f, 25f),
            };
            // 원본의 모든 꼬리 마디를 연결하여 중간 본도 각 물리 구간을 따라가게 합니다.
            for (int i = 1; i <= 18; i++)
            {
                string bone = $"Tail_{i:00}";
                string end = i == 18 ? "Tail_Blade" : $"Tail_{i + 1:00}";
                string parent = i == 1 ? "Pelvis" : $"Tail_{i - 1:00}";
                parts.Add((bone, end, parent, 0.5f, 2f, 20f));
            }
            parts.Add(("Tail_Blade", "Tail_Blade_end", "Tail_18", 0.4f, 2f, 20f));
            return parts.ToArray();
        }
    }
}
