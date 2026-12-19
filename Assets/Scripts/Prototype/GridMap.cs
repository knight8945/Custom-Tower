using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    public enum TileType { Buildable, Path, Blocked }

    /// <summary>격자 맵. 경로는 꺾이는 지점(corners)을 이어 만들고, 적은 그 경로만 따라간다.</summary>
    public class GridMap : MonoBehaviour
    {
        public int width = 18;
        public int height = 11;

        TileType[,] tiles;
        Tower[,] occupant;
        Vector2Int[] corners;

        public MapData Layout { get; private set; }
        public List<Vector3> Waypoints { get; } = new List<Vector3>();
        public Vector2 HalfExtents => new Vector2(width * 0.5f, height * 0.5f);

        /// <summary>맵 프리팹의 데이터로 타일을 만들고, 프리팹의 자식(장식)을 그대로 배치한다.</summary>
        public void Build(MapData layout)
        {
            Clear();
            Layout = layout;
            width = layout.width;
            height = layout.height;
            corners = layout.corners;
            tiles = new TileType[width, height];
            occupant = new Tower[width, height];

            var problems = layout.Validate();
            foreach (var p in problems) Debug.LogWarning($"맵 '{layout.displayName}': {p}", layout);

            foreach (var c in layout.PathCells())
                if (InBounds(c)) tiles[c.x, c.y] = TileType.Path;

            foreach (var c in layout.blocked)
                if (InBounds(c) && tiles[c.x, c.y] == TileType.Buildable)
                    tiles[c.x, c.y] = TileType.Blocked;

            BuildVisuals();

            // 프리팹에 놓인 장식 오브젝트
            var deco = Instantiate(layout.gameObject, transform);
            deco.name = "Decorations";
            deco.transform.localPosition = Vector3.zero;
            deco.transform.localRotation = Quaternion.identity;
            Destroy(deco.GetComponent<MapData>());

            Waypoints.Clear();
            Waypoints.Add(CellToWorld(new Vector2Int(-1, corners[0].y)));
            foreach (var c in corners) Waypoints.Add(CellToWorld(c));
            Waypoints.Add(CellToWorld(new Vector2Int(width, corners[corners.Length - 1].y)));
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
        }

        /// <summary>모든 맵이 기본으로 쓰는 칸 프리팹 (ContentCatalog.tiles). GameManager가 넣어 준다.</summary>
        public TileSet defaultTiles;

        void BuildVisuals()
        {
            var own = Layout.tiles ?? new TileSet();
            var def = defaultTiles ?? new TileSet();
            int salt = StableHash(Layout.displayName);

            var grass = Layout.grass;
            var grassAlt = Layout.grassAlt;
            var sand = Layout.path;
            var rock = Layout.rock;

            Visuals.Prim(PrimitiveType.Cube, transform, new Vector3(0, -0.35f, 0),
                new Vector3(width + 3f, 0.4f, height + 1f), Layout.ground, "Ground");

            var buildable = TileSet.Pick(own.buildable, def.buildable);
            var buildableAlt = TileSet.Pick(own.buildableAlt, def.buildableAlt);
            if (buildableAlt == null || !buildableAlt.Exists(t => t != null)) buildableAlt = buildable;
            var pathTiles = TileSet.Pick(own.path, def.path);
            var blockedTiles = TileSet.Pick(own.blocked, def.blocked);

            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                var cell = new Vector2Int(x, y);
                var t = tiles[x, y];
                bool alt = (x + y) % 2 != 0;
                var options = t == TileType.Path ? pathTiles : t == TileType.Blocked ? blockedTiles : alt ? buildableAlt : buildable;
                if (PlaceTile(options, cell, salt, $"Tile {x},{y}")) continue;

                // 칸 프리팹이 없으면 예전 도형
                Color col = t == TileType.Path ? sand : t == TileType.Blocked ? rock : (alt ? grassAlt : grass);
                Visuals.Prim(PrimitiveType.Cube, transform, CellToWorld(cell) + Vector3.down * 0.1f,
                    new Vector3(0.98f, 0.2f, 0.98f), col, $"Tile {x},{y}");
                if (t == TileType.Blocked)
                    Visuals.Prim(PrimitiveType.Sphere, transform, CellToWorld(cell) + Vector3.up * 0.2f,
                        new Vector3(0.8f, 0.5f, 0.7f), rock * 0.8f, "Rock");
            }

            var spawnCell = new Vector2Int(-1, corners[0].y);
            if (!PlaceTile(TileSet.Pick(own.spawn, def.spawn), spawnCell, salt, "Spawn"))
            {
                Visuals.Prim(PrimitiveType.Cube, transform, CellToWorld(spawnCell) + Vector3.down * 0.1f,
                    new Vector3(0.98f, 0.2f, 0.98f), sand, "SpawnTile");
                Visuals.Prim(PrimitiveType.Cylinder, transform, CellToWorld(spawnCell) + Vector3.up * 0.05f,
                    new Vector3(0.9f, 0.05f, 0.9f), new Color(0.5f, 0.1f, 0.15f), "Spawn");
            }

            var goalCell = new Vector2Int(width, corners[corners.Length - 1].y);
            if (!PlaceTile(TileSet.Pick(own.goal, def.goal), goalCell, salt, "Goal"))
            {
                var goal = CellToWorld(goalCell);
                Visuals.Prim(PrimitiveType.Cube, transform, goal + Vector3.down * 0.1f, new Vector3(0.98f, 0.2f, 0.98f), sand, "GoalTile");
                Visuals.Prim(PrimitiveType.Cube, transform, goal + Vector3.up * 0.5f, new Vector3(0.9f, 1f, 0.9f),
                    new Color(0.25f, 0.4f, 0.75f), "Goal");
                Visuals.Prim(PrimitiveType.Cylinder, transform, goal + Vector3.up * 1.25f, new Vector3(0.4f, 0.25f, 0.4f),
                    new Color(0.9f, 0.8f, 0.3f), "GoalTop");
            }
        }

        /// <summary>칸 프리팹 하나를 칸 중앙에 놓는다. 후보가 없으면 false.</summary>
        bool PlaceTile(List<TileData> options, Vector2Int cell, int salt, string name)
        {
            var tile = TileSet.Choose(options, cell, salt);
            if (tile == null) return false;

            var go = Instantiate(tile.gameObject, transform);
            go.name = $"{name} ({tile.name})";
            go.transform.localPosition = CellToWorld(cell);
            Quaternion rot = tile.transform.localRotation;
            if (tile.randomRotation)
                rot = Quaternion.Euler(0f, 90f * Mathf.FloorToInt(TileSet.Hash01(cell, salt + 7) * 4f), 0f) * rot;
            go.transform.localRotation = rot;
            Destroy(go.GetComponent<TileData>());
            return true;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                if (s != null) foreach (char c in s) h = h * 31 + c;
                return h;
            }
        }

        public Vector3 CellToWorld(Vector2Int c) =>
            new Vector3(c.x - (width - 1) * 0.5f, 0f, c.y - (height - 1) * 0.5f);

        public Vector2Int WorldToCell(Vector3 p) =>
            new Vector2Int(Mathf.RoundToInt(p.x + (width - 1) * 0.5f), Mathf.RoundToInt(p.z + (height - 1) * 0.5f));

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;

        public bool CanPlace(Vector2Int origin, Vector2Int size, Tower ignore = null)
        {
            for (int dx = 0; dx < size.x; dx++)
            for (int dy = 0; dy < size.y; dy++)
            {
                var c = new Vector2Int(origin.x + dx, origin.y + dy);
                if (!InBounds(c) || tiles[c.x, c.y] != TileType.Buildable) return false;
                var occ = occupant[c.x, c.y];
                if (occ != null && occ != ignore) return false;
            }
            return true;
        }

        public void SetOccupant(Vector2Int origin, Vector2Int size, Tower tower)
        {
            for (int dx = 0; dx < size.x; dx++)
            for (int dy = 0; dy < size.y; dy++)
            {
                var c = new Vector2Int(origin.x + dx, origin.y + dy);
                if (InBounds(c)) occupant[c.x, c.y] = tower;
            }
        }

        public Tower GetOccupant(Vector2Int c) => InBounds(c) ? occupant[c.x, c.y] : null;

        public bool IsPath(Vector2Int c) => InBounds(c) && tiles[c.x, c.y] == TileType.Path;

        /// <summary>p에서 가장 가까운 경로 구간의 진행 방향 (적이 움직이는 방향, 수평).</summary>
        public Vector3 PathDirectionAt(Vector3 p)
        {
            Vector3 bestDir = Vector3.right;
            float best = float.MaxValue;
            for (int i = 0; i < Waypoints.Count - 1; i++)
            {
                Vector3 a = Waypoints[i], ab = Waypoints[i + 1] - a;
                ab.y = 0f;
                float len2 = ab.sqrMagnitude;
                if (len2 < 0.0001f) continue;
                Vector3 ap = p - a;
                ap.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
                float d = (ap - ab * t).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestDir = ab.normalized;
                }
            }
            return bestDir;
        }

        public Vector3 FootprintCenter(Vector2Int origin, Vector2Int size) =>
            (CellToWorld(origin) + CellToWorld(origin + size - Vector2Int.one)) * 0.5f;

        /// <summary>경로 위에서 p와 가장 가까운 점과, 그 점까지의 경로 진행 거리.</summary>
        public Vector3 ClosestPathPoint(Vector3 p, out float progress, out float distance)
        {
            Vector3 best = Waypoints[0];
            progress = 0f;
            distance = float.MaxValue;
            float travelled = 0f;
            for (int i = 0; i < Waypoints.Count - 1; i++)
            {
                Vector3 a = Waypoints[i], b = Waypoints[i + 1];
                Vector3 ab = b - a;
                float len = ab.magnitude;
                float t = len > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len)) : 0f;
                Vector3 q = a + ab * t;
                float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(q.x, 0, q.z));
                if (d < distance)
                {
                    distance = d;
                    best = q;
                    progress = travelled + len * t;
                }
                travelled += len;
            }
            return best;
        }
    }
}
