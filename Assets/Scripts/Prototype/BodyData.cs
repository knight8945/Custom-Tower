using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 몸체 프리팹의 루트에 붙는 데이터: 차지 공간, 내구도, 에너지 공급 속도.
    /// 자식 오브젝트가 모델이고, TurretSocket 위치에 포대가 붙는다.
    /// </summary>
    [DisallowMultipleComponent]
    public class BodyData : MonoBehaviour
    {
        public string displayName = "몸체";
        [Tooltip("차지하는 타일 수 (가로 × 세로)")]
        public Vector2Int size = Vector2Int.one;
        public float durability = 100f;
        public float energyPerSecond = 10f;
        public int price = 30;

        [Tooltip("포대가 붙는 위치. 비워 두면 이름이 TurretSocket인 자식을 찾는다")]
        public Transform turretSocket;

        public Transform TurretSocket
        {
            get
            {
                if (turretSocket != null) return turretSocket;
                var found = transform.Find("TurretSocket");
                return found != null ? found : transform;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, 0.02f, size.y));
            Gizmos.color = Color.yellow;
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawWireSphere(TurretSocket.position, 0.08f);
        }
    }
}
