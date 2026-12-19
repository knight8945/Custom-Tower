using System.Collections.Generic;
using System.Linq;

namespace CustomTower
{
    public struct SpawnEntry
    {
        public EnemyData data;
        public float delayAfter;
    }

    /// <summary>
    /// 웨이브 번호로 적 구성을 정한다. 같은 번호는 항상 같은 구성이 나오므로 라운드 정보 미리보기와 실제가 일치한다.
    /// 기획서 구간: 1~5 고블린·늑대 기수, 6~10 오크 궁수·룬 기사, 11~15 가고일·트롤, 16~20 와이번·슬라임·고대 골렘.
    /// </summary>
    public static class WaveGenerator
    {
        public static List<SpawnEntry> Compose(int wave, bool bossWave, IList<EnemyData> roster, EnemyData boss)
        {
            var list = new List<SpawnEntry>();
            var rng = new System.Random(wave * 7919 + 17);
            int count = 10 + 2 * (wave - 1);

            if (bossWave && boss != null)
            {
                list.Add(new SpawnEntry { data = boss, delayAfter = 2f });
                count /= 2;
            }

            var available = roster.Where(e => e.introWave <= wave).ToList();
            if (available.Count == 0) return list;

            int spawned = 0;
            while (spawned < count)
            {
                EnemyData pick = Pick(available, wave, rng);
                bool pack = pick.speed >= 1.8f; // 빠른 적은 무리로 등장
                int n = pack ? System.Math.Min(3, count - spawned) : 1;
                for (int i = 0; i < n; i++)
                    list.Add(new SpawnEntry { data = pick, delayAfter = pack && i < n - 1 ? 0.3f : 0.8f });
                spawned += n;
            }
            return list;
        }

        static EnemyData Pick(List<EnemyData> available, int wave, System.Random rng)
        {
            // 최근에 등장한 적일수록 자주, 체력이 높은 적일수록 드물게
            float total = 0f;
            var weights = new float[available.Count];
            for (int i = 0; i < available.Count; i++)
            {
                var e = available[i];
                float recency = wave - e.introWave < 5 ? 2f : 1f;
                float rarity = e.hp >= 150f ? 0.35f : e.hp >= 60f ? 0.7f : 1f;
                weights[i] = recency * rarity;
                total += weights[i];
            }
            double r = rng.NextDouble() * total;
            for (int i = 0; i < available.Count; i++)
            {
                r -= weights[i];
                if (r <= 0) return available[i];
            }
            return available[available.Count - 1];
        }

        /// <summary>"고블린 ×6, 오크 궁수 ×3" 형태의 요약.</summary>
        public static string Summarize(IEnumerable<SpawnEntry> entries)
        {
            return string.Join(", ", entries
                .GroupBy(e => e.data)
                .Select(g => g.Key.isBoss ? $"<color=#ff8866>보스 {g.Key.displayName}</color>" : $"{g.Key.displayName} ×{g.Count()}"));
        }
    }
}
