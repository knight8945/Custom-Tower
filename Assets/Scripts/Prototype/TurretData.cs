using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 포대 프리팹의 루트에 붙는 데이터: 공격 방식, 공격 범위, 발당 필요 에너지.
    /// 자식 오브젝트가 모델이고, ElementSocket 위치에 속성석이 붙는다. 프리팹의 +Z가 발사 방향.
    /// </summary>
    [DisallowMultipleComponent]
    public class TurretData : MonoBehaviour
    {
        public string displayName = "포대";
        public AttackKind attack = AttackKind.Single;
        public float damage = 4f;
        [Tooltip("최소 사거리 (투석기처럼 너무 가까운 적은 못 쏘는 포대)")]
        public float minRange = 0f;
        [Tooltip("사거리. 99 이상이면 맵 전체")]
        public float range = 3f;
        public float energyPerShot = 5f;
        [Tooltip("초당 최대 발사 횟수")]
        public float maxFireRate = 20f;
        public bool canHitAir = true;
        [Tooltip("공중 적만 공격 (창공 노포)")]
        public bool airOnly;
        public int price = 30;

        /// <summary>사거리 밖으로 이만큼 더 떨어진 적까지 미리 바라본다 (발사는 사거리 안에서만). 모든 포대 공통.</summary>
        public const float AimMargin = 1.5f;

        [Header("조준")]
        [Tooltip("포대가 목표 쪽으로 도는 빠르기. 클수록 빨리 따라간다")]
        [Min(0.1f)] public float turnSpeed = 8f;

        [Header("공격 방식별 값")]
        public float splashRadius = 1f;
        public float coneAngle = 60f;
        public float lineWidth = 0.7f;
        public float projectileSpeed = 14f;
        [Tooltip("범위 공격 탄이 포물선 대신 목표 바로 위에서 수직으로 떨어진다 (유성 제단)")]
        public bool fallsFromSky;

        [Header("이펙트")]
        [Tooltip("탄환 프리팹과 궤적 파티클의 크기 배율 (같은 탄을 크게 써서 다른 포대에 재사용할 때)")]
        [Min(0.05f)] public float projectileScale = 1f;
        [Tooltip("탄환 프리팹 (단일·범위 공격). 비워 두면 기본 구체")]
        public EffectData projectile;

        [Header("소켓")]
        [Tooltip("속성석이 붙는 위치. 비워 두면 이름이 ElementSocket인 자식을 찾는다")]
        public Transform elementSocket;
        [Tooltip("투사체가 나가는 위치. 비워 두면 이름이 Muzzle인 자식을 찾는다")]
        public Transform muzzle;

        public bool IsGlobalRange => range >= 99f;
        public string RangeText => IsGlobalRange ? "맵 전체" : minRange > 0f ? $"{minRange}–{range}" : $"{range}";

        public Transform ElementSocket => Socket(elementSocket, "ElementSocket");
        public Transform Muzzle => Socket(muzzle, "Muzzle");

        Transform Socket(Transform assigned, string childName)
        {
            if (assigned != null) return assigned;
            var found = transform.Find(childName);
            return found != null ? found : transform;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(ElementSocket.position, 0.06f);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(Muzzle.position, Muzzle.position + transform.forward * 0.5f);
            if (!IsGlobalRange)
            {
                Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
                DrawCircle(transform.position, range);
                if (minRange > 0f) DrawCircle(transform.position, minRange);
            }
        }

        static void DrawCircle(Vector3 center, float r)
        {
            Vector3 prev = center + new Vector3(r, 0, 0);
            for (int i = 1; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48;
                Vector3 next = center + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
