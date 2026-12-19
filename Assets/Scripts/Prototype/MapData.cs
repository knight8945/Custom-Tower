using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 맵 프리팹의 루트에 붙는 데이터. 경로는 꺾이는 지점(corners)을 이어 만들고, blocked 칸에는 지을 수 없다.
    /// 프리팹을 열면 기즈모로 격자·경로·장애물이 보인다. 자식 오브젝트는 장식으로 그대로 맵에 배치된다.
    /// 좌표는 (0,0)이 왼쪽 아래 칸이고, 프리팹 원점이 맵 중앙이다.
    /// </summary>
    [DisallowMultipleComponent]
    public class MapData : MonoBehaviour
    {
        public string displayName = "새 맵";
        [Min(4)] public int width = 18;
        [Min(4)] public int height = 11;

        [Tooltip("경로가 꺾이는 칸. 첫 칸이 입구, 마지막 칸이 출구 쪽. 이웃한 두 점은 가로나 세로로 일직선이어야 한다")]
        public Vector2Int[] corners =
        {
            new Vector2Int(0, 5), new Vector2Int(17, 5)
        };

        [Tooltip("건설할 수 없는 장애물 칸")]
        public Vector2Int[] blocked = new Vector2Int[0];

        [Header("칸 프리팹")]
        [Tooltip("이 맵만 다른 칸 프리팹을 쓰고 싶을 때. 비워 둔 종류는 ContentCatalog의 기본 칸을 쓴다")]
        public TileSet tiles = new TileSet();

        [Header("색 (칸 프리팹이 없을 때의 대체 도형과 기즈모)")]
        public Color grass = new Color(0.36f, 0.58f, 0.3f);
        public Color grassAlt = new Color(0.33f, 0.54f, 0.28f);
        public Color path = new Color(0.8f, 0.7f, 0.48f);
        public Color rock = new Color(0.45f, 0.44f, 0.42f);
        public Color ground = new Color(0.25f, 0.2f, 0.15f);

        public Vector3 CellToLocal(Vector2Int c) =>
            new Vector3(c.x - (width - 1) * 0.5f, 0f, c.y - (height - 1) * 0.5f);

        /// <summary>corners를 이어 만든 경로 칸. 잘못된 구간(대각선)은 problems에 남긴다.</summary>
        public HashSet<Vector2Int> PathCells(List<string> problems = null)
        {
            var cells = new HashSet<Vector2Int>();
            if (corners == null) return cells;
            for (int i = 0; i < corners.Length - 1; i++)
            {
                Vector2Int a = corners[i], b = corners[i + 1];
                if (a.x != b.x && a.y != b.y)
                {
                    problems?.Add($"{i}번과 {i + 1}번 꺾이는 점이 일직선이 아닙니다");
                    continue;
                }
                var step = new Vector2Int(System.Math.Sign(b.x - a.x), System.Math.Sign(b.y - a.y));
                for (Vector2Int c = a; ; c += step)
                {
                    cells.Add(c);
                    if (c == b) break;
                }
            }
            return cells;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (corners == null || corners.Length < 2) problems.Add("꺾이는 점이 2개 이상 필요합니다");
            else
            {
                foreach (var c in corners)
                    if (c.x < 0 || c.y < 0 || c.x >= width || c.y >= height)
                        problems.Add($"맵 밖의 점이 있습니다: {c}");
                PathCells(problems);
            }
            return problems;
        }

        void OnDrawGizmos()
        {
            if (Application.isPlaying) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            var pathCells = PathCells();
            var blockedSet = new HashSet<Vector2Int>(blocked ?? new Vector2Int[0]);

            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                var c = new Vector2Int(x, y);
                Color col = pathCells.Contains(c) ? path : blockedSet.Contains(c) ? rock : ((x + y) % 2 == 0 ? grass : grassAlt);
                col.a = 0.85f;
                Gizmos.color = col;
                Gizmos.DrawCube(CellToLocal(c) + Vector3.down * 0.05f, new Vector3(0.96f, 0.1f, 0.96f));
            }

            if (corners != null && corners.Length >= 2)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.2f);
                for (int i = 0; i < corners.Length - 1; i++)
                    Gizmos.DrawLine(CellToLocal(corners[i]) + Vector3.up * 0.1f, CellToLocal(corners[i + 1]) + Vector3.up * 0.1f);
                Gizmos.color = new Color(0.6f, 0.1f, 0.15f);
                Gizmos.DrawSphere(CellToLocal(new Vector2Int(-1, corners[0].y)), 0.35f);
                Gizmos.color = new Color(0.25f, 0.4f, 0.75f);
                Gizmos.DrawCube(CellToLocal(new Vector2Int(width, corners[corners.Length - 1].y)) + Vector3.up * 0.5f, new Vector3(0.8f, 1f, 0.8f));
            }
        }
    }
}
