using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 맵 한 칸 프리팹의 루트에 붙는 설정. 자식 오브젝트가 모델.
    /// 프리팹 원점 = 칸의 중앙, y=0 = 칸 윗면(적이 걷고 타워가 서는 높이). 한 칸은 1×1.
    /// </summary>
    [DisallowMultipleComponent]
    public class TileData : MonoBehaviour
    {
        [Tooltip("배치할 때 90° 단위로 무작위 회전 (같은 모델이 반복돼 보이지 않게)")]
        public bool randomRotation;
        [Tooltip("같은 종류의 다른 변형들보다 얼마나 자주 나올지 (가중치)")]
        [Min(0f)] public float weight = 1f;

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 1f, 1f, 0.6f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(1f, 0.02f, 1f)); // 한 칸의 경계와 윗면 높이
        }
    }

    /// <summary>
    /// 칸 종류별 타일 프리팹. 종류마다 여러 변형을 넣으면 칸마다 가중치에 따라 골라 쓴다
    /// (칸 좌표로 정해지므로 같은 맵은 항상 같은 모습).
    /// </summary>
    [System.Serializable]
    public class TileSet
    {
        [Tooltip("건설 가능한 칸")]
        public List<TileData> buildable = new List<TileData>();
        [Tooltip("체커 무늬로 번갈아 놓이는 건설 가능 칸. 비워 두면 위 목록만 쓴다")]
        public List<TileData> buildableAlt = new List<TileData>();
        [Tooltip("적이 지나가는 길")]
        public List<TileData> path = new List<TileData>();
        [Tooltip("건설할 수 없는 장애물 칸")]
        public List<TileData> blocked = new List<TileData>();
        [Tooltip("맵 왼쪽 밖, 적이 나오는 칸")]
        public List<TileData> spawn = new List<TileData>();
        [Tooltip("맵 오른쪽 밖, 적이 도착하는 칸")]
        public List<TileData> goal = new List<TileData>();

        public bool IsEmpty =>
            Count(buildable) + Count(buildableAlt) + Count(path) + Count(blocked) + Count(spawn) + Count(goal) == 0;

        static int Count(List<TileData> list) => list == null ? 0 : list.Count;

        /// <summary>이 세트의 목록이 비어 있으면 fallback의 같은 목록을 쓴다.</summary>
        public static List<TileData> Pick(List<TileData> primary, List<TileData> fallback) =>
            primary != null && primary.Exists(t => t != null) ? primary : fallback;

        /// <summary>칸 좌표로 정해지는 가중치 무작위 선택. 후보가 없으면 null.</summary>
        public static TileData Choose(List<TileData> options, Vector2Int cell, int salt)
        {
            if (options == null) return null;
            float total = 0f;
            foreach (var t in options) if (t != null) total += Mathf.Max(0f, t.weight);
            if (total <= 0f) return options.Find(t => t != null);

            float r = Hash01(cell, salt) * total;
            foreach (var t in options)
            {
                if (t == null) continue;
                r -= Mathf.Max(0f, t.weight);
                if (r < 0f) return t;
            }
            return options.FindLast(t => t != null);
        }

        public static float Hash01(Vector2Int cell, int salt)
        {
            unchecked
            {
                uint h = (uint)(cell.x * 73856093) ^ (uint)(cell.y * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
