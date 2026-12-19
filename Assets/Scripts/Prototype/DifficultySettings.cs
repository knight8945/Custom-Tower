namespace CustomTower
{
    /// <summary>기획서의 난이도별 특수 능력 수치 표.</summary>
    public class DifficultySettings
    {
        public string label;
        public float hpMultiplier;
        public float rangedInterval;
        public float rangedRange;
        public float areaInterval;
        public float areaRadius;
        public float lightShield;
        public float heavyShield;
        public float slowResist;

        public static DifficultySettings For(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy:
                    return new DifficultySettings
                    {
                        label = "쉬움", hpMultiplier = 0.8f, rangedInterval = 4f, rangedRange = 2.5f, areaInterval = 6f,
                        areaRadius = 1.5f, lightShield = 0.3f, heavyShield = 0.5f, slowResist = 0.4f
                    };
                case Difficulty.Hard:
                    return new DifficultySettings
                    {
                        label = "어려움", hpMultiplier = 1.3f, rangedInterval = 2f, rangedRange = 3.5f, areaInterval = 4f,
                        areaRadius = 2.5f, lightShield = 0.5f, heavyShield = 0.7f, slowResist = 0.6f
                    };
                default:
                    return new DifficultySettings
                    {
                        label = "보통", hpMultiplier = 1f, rangedInterval = 3f, rangedRange = 3f, areaInterval = 5f,
                        areaRadius = 2f, lightShield = 0.4f, heavyShield = 0.6f, slowResist = 0.5f
                    };
            }
        }

        public float ShieldFor(ShieldKind kind) =>
            kind == ShieldKind.Light ? lightShield : kind == ShieldKind.Heavy ? heavyShield : 0f;
    }
}
