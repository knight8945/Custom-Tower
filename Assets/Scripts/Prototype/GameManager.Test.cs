using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 개발자용 테스트 모드. 골드·생명력 무한, 늘 전투 상태라 언제든 건설·교체·철거할 수 있고,
    /// 오른쪽 패널에서 적 종류·수·체력 수준을 골라 소환한다. 피해 측정기로 포탑 성능을 비교한다.
    /// </summary>
    public partial class GameManager
    {
        const int TestGold = 999999;
        const float DpsWindow = 5f;

        EnemyData testEnemy;
        int testCount = 5;
        float testInterval = 0.6f;
        int testLevel = 1;
        bool testAuto;
        bool testInvulnerable = true;
        Coroutine testSpawn;

        int testKills, testLeaks;
        float testTotalDamage, testFirstHit = -1f, testLastHit;
        readonly Queue<(float time, float amount)> testRecent = new Queue<(float, float)>();
        Vector2 testScroll;
        Rect testRect;

        public bool TowersInvulnerable => IsTest && testInvulnerable;

        float TestHpMul => Diff.hpMultiplier * Mathf.Pow(1f + hpGrowthPerWave, testLevel - 1);

        void BeginTest()
        {
            Gold = TestGold;
            Life = startLife;
            Phase = Phase.Combat;
            if (testEnemy == null && enemyRoster.Count > 0) testEnemy = enemyRoster[0];
            ResetTestMeter();
            testKills = testLeaks = 0;
            Toast("테스트 모드: 왼쪽에서 조합을 등록하고, 오른쪽에서 적을 소환하세요");
        }

        void UpdateTest()
        {
            Gold = TestGold; // 처치 보상 등으로 바뀌어도 늘 같은 값
            if (testAuto && !spawning && Enemies.Count == 0) SpawnTestBatch();
            while (testRecent.Count > 0 && Time.time - testRecent.Peek().time > DpsWindow) testRecent.Dequeue();
        }

        /// <summary>적이 실제로 입은 피해 (체력을 넘는 초과분 제외). Enemy.Damage가 부른다.</summary>
        public void RecordDamage(float amount)
        {
            if (!IsTest || amount <= 0f) return;
            if (testFirstHit < 0f) testFirstHit = Time.time;
            testLastHit = Time.time;
            testTotalDamage += amount;
            testRecent.Enqueue((Time.time, amount));
        }

        void ResetTestMeter()
        {
            testTotalDamage = 0f;
            testFirstHit = -1f;
            testRecent.Clear();
        }

        float RecentDps()
        {
            float sum = 0f;
            foreach (var r in testRecent) sum += r.amount;
            return sum / DpsWindow;
        }

        void SpawnTestBatch()
        {
            if (testEnemy == null) return;
            if (testSpawn != null) StopCoroutine(testSpawn);
            testSpawn = StartCoroutine(TestSpawnRoutine(testEnemy, testCount, testInterval, TestHpMul));
        }

        IEnumerator TestSpawnRoutine(EnemyData data, int count, float interval, float hpMul)
        {
            spawning = true;
            for (int i = 0; i < count; i++)
            {
                SpawnEnemy(data, hpMul);
                if (i < count - 1) yield return new WaitForSeconds(interval);
            }
            spawning = false;
            testSpawn = null;
        }

        void ClearTestEnemies()
        {
            if (testSpawn != null) StopCoroutine(testSpawn);
            testSpawn = null;
            spawning = false;
            foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
            Enemies.Clear();
        }

        // ───── 화면 ─────

        void DrawTestPanel()
        {
            float top = selectedTower != null ? infoRect.yMax + 10f : infoRect.y;
            testRect = new Rect(Screen.width - 300, top, 290, bottomBar.y - 10f - top);
            GUILayout.BeginArea(testRect, GUI.skin.box);
            testScroll = GUILayout.BeginScrollView(testScroll);

            GUILayout.Label("테스트 — 적 소환", headerLabel);

            // 적 종류
            var list = new List<EnemyData>(enemyRoster);
            if (boss != null) list.Add(boss);
            for (int i = 0; i < list.Count; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + 2, list.Count); j++)
                {
                    var d = list[j];
                    if (d == null) continue;
                    string tag = d.isBoss ? " (보스)" : d.flying ? " (공중)" : "";
                    if (GUILayout.Toggle(testEnemy == d, d.displayName + tag, partButton, GUILayout.Height(26)) && testEnemy != d)
                        testEnemy = d;
                }
                GUILayout.EndHorizontal();
            }
            if (testEnemy != null)
                GUILayout.Label($"<color=#aaaaaa>체력 {testEnemy.hp * TestHpMul:0} · 속도 {testEnemy.speed} · 방어막 {testEnemy.shield}</color>", wrapLabel);

            GUILayout.Space(4);
            GUILayout.Label($"마릿수  {testCount}", richLabel);
            testCount = Mathf.RoundToInt(GUILayout.HorizontalSlider(testCount, 1, 40));
            GUILayout.Label($"소환 간격  {testInterval:0.0}초", richLabel);
            testInterval = Mathf.Round(GUILayout.HorizontalSlider(testInterval, 0.1f, 3f) * 10f) / 10f;
            GUILayout.Label($"체력 수준 (웨이브)  {testLevel}  →  체력 ×{TestHpMul:0.##}", richLabel);
            testLevel = Mathf.RoundToInt(GUILayout.HorizontalSlider(testLevel, 1, 100));

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("소환", GUILayout.Height(30))) SpawnTestBatch();
            if (GUILayout.Button("적 모두 제거", GUILayout.Height(30))) ClearTestEnemies();
            GUILayout.EndHorizontal();
            testAuto = GUILayout.Toggle(testAuto, " 연속 소환 (적이 모두 사라지면 다시)");
            testInvulnerable = GUILayout.Toggle(testInvulnerable, " 타워 무적");

            GUILayout.Space(8);
            GUILayout.Label("피해 측정", headerLabel);
            float span = testFirstHit < 0f ? 0f : Mathf.Max(0.01f, testLastHit - testFirstHit);
            GUILayout.Label($"<b>최근 {DpsWindow:0}초 DPS</b>  {RecentDps():0.#}", richLabel);
            GUILayout.Label($"<b>평균 DPS</b>  {(span > 0f ? testTotalDamage / span : 0f):0.#}  <color=#aaaaaa>(첫 타격~마지막 타격)</color>", richLabel);
            GUILayout.Label($"<b>총 피해</b>  {testTotalDamage:0}", richLabel);
            GUILayout.Label($"<b>처치</b> {testKills}   <b>통과</b> {testLeaks}   <b>남은 적</b> {Enemies.Count}", richLabel);
            if (GUILayout.Button("측정 초기화"))
            {
                ResetTestMeter();
                testKills = testLeaks = 0;
            }

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("타워 모두 철거"))
            {
                foreach (var t in new List<Tower>(towers)) RemoveTower(t);
            }
            if (GUILayout.Button("메뉴로")) RestartToMenu();
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
