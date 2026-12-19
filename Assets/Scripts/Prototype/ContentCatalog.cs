using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 게임에 쓰이는 프리팹 목록. 새 부품·적·맵 프리팹을 만들면 여기에 끌어다 넣는다.
    /// 목록 순서가 조립 패널과 메뉴에 표시되는 순서다.
    /// </summary>
    [CreateAssetMenu(menuName = "Custom Tower/Content Catalog", fileName = "ContentCatalog")]
    public class ContentCatalog : ScriptableObject
    {
        [Header("부품")]
        public List<BodyData> bodies = new List<BodyData>();
        public List<TurretData> turrets = new List<TurretData>();
        public List<ElementData> elements = new List<ElementData>();

        [Header("적")]
        [Tooltip("보스를 뺀 적. 각 적의 introWave부터 웨이브에 섞여 나온다")]
        public List<EnemyData> enemies = new List<EnemyData>();
        public EnemyData boss;

        [Header("맵")]
        public List<MapData> maps = new List<MapData>();
        [Tooltip("모든 맵이 기본으로 쓰는 칸 프리팹. 맵 프리팹의 Tiles에서 종류별로 덮어쓸 수 있다")]
        public TileSet tiles = new TileSet();

        [Header("로그라이크 시작 해금 부품")]
        public List<BodyData> startBodies = new List<BodyData>();
        public List<TurretData> startTurrets = new List<TurretData>();
        public List<ElementData> startElements = new List<ElementData>();

        public bool IsValid(out string problem)
        {
            if (bodies.Count == 0 || turrets.Count == 0 || elements.Count == 0) { problem = "부품 목록이 비어 있습니다"; return false; }
            if (enemies.Count == 0) { problem = "적 목록이 비어 있습니다"; return false; }
            if (maps.Count == 0) { problem = "맵 목록이 비어 있습니다"; return false; }
            if (bodies.Contains(null) || turrets.Contains(null) || elements.Contains(null) || enemies.Contains(null) || maps.Contains(null))
            {
                problem = "목록에 빈 칸(None)이 있습니다";
                return false;
            }
            problem = null;
            return true;
        }
    }
}
