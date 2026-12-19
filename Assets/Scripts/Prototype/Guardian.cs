using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 소환고리가 인접한 길 칸에 세우는 가디언. 적이 오는 쪽을 바라보고, 지상 적을 최대 N마리까지 가로막아
    /// 가로막은 적 모두를 동시에 공격한다. 공격에는 소환고리 타워의 속성석 효과가 그대로 붙는다.
    /// </summary>
    public class Guardian : MonoBehaviour
    {
        public float maxHp;
        public float hp;
        public float PathProgress { get; private set; }
        public bool IsDead { get; private set; }

        GameManager gm;
        Blueprint bp;
        float attack;
        int capacity;
        float attackTimer;
        readonly List<Enemy> blocked = new List<Enemy>();

        public void Init(GameManager manager, Blueprint blueprint, float hpValue, float attackValue, int blockCapacity,
            float pathProgress)
        {
            gm = manager;
            bp = blueprint;
            maxHp = hp = hpValue;
            attack = attackValue;
            capacity = blockCapacity;
            PathProgress = pathProgress;

            Visuals.Prim(PrimitiveType.Capsule, transform, new Vector3(0, 0.45f, 0), new Vector3(0.4f, 0.45f, 0.4f),
                new Color(0.95f, 0.85f, 0.45f), "Body");
            // 방패(+z)가 앞쪽. 소환할 때 적이 오는 방향을 보도록 돌려 둔다 (GameManager.SummonGuardian)
            shield = Visuals.Prim(PrimitiveType.Cube, transform, new Vector3(0, 0.5f, 0.25f), new Vector3(0.5f, 0.5f, 0.08f),
                new Color(0.8f, 0.7f, 0.3f), "Shield").transform;
            shieldRest = shield.localPosition;
            // 속성석 색 띠 (어떤 속성 효과가 붙는지 한눈에)
            if (bp.element != null && bp.element.kind != ElementKind.None)
                Visuals.Prim(PrimitiveType.Cube, shield, new Vector3(0, 0, 0.6f), new Vector3(0.7f, 0.25f, 0.5f), bp.element.color, "ElementBand");
        }

        /// <summary>적이 가디언 앞에 도착하면 자리가 남아 있을 때 가로막는다.</summary>
        public bool TryBlock(Enemy e)
        {
            if (IsDead) return false;
            blocked.RemoveAll(x => x == null || x.IsDead);
            if (blocked.Contains(e)) return true;
            float gap = PathProgress - e.Progress;
            if (gap < -0.3f || gap > 0.45f) return false;
            if (blocked.Count >= capacity) return false;
            blocked.Add(e);
            return true;
        }

        void Update()
        {
            if (IsDead) return;
            blocked.RemoveAll(x => x == null || x.IsDead);
            attackTimer -= Time.deltaTime;
            if (attackTimer > 0f || blocked.Count == 0) return;
            attackTimer = 1f;

            // 가로막은 적 모두를 한 번에 친다 (ApplyHit가 속성석 효과·번개 연쇄까지 처리)
            hitList.Clear();
            hitList.AddRange(blocked);
            foreach (var e in hitList)
                if (e != null && !e.IsDead) gm.ApplyHit(e, bp, attack);
            Swing();
        }

        readonly List<Enemy> hitList = new List<Enemy>();

        /// <summary>공격할 때 방패를 잠깐 앞으로 내밀고, 속성석 색으로 번쩍인다.</summary>
        void Swing()
        {
            if (shield == null) return;
            shield.localPosition = shieldRest + Vector3.forward * 0.15f;
            swingTime = 0.12f;
            if (bp.element != null && bp.element.kind != ElementKind.None)
            {
                var fx = Visuals.Prim(PrimitiveType.Sphere, null, transform.position + transform.forward * 0.45f + Vector3.up * 0.45f,
                    new Vector3(0.7f, 0.5f, 0.35f), bp.element.color, "GuardianHit");
                fx.transform.rotation = transform.rotation;
                Destroy(fx, 0.1f);
            }
        }

        Transform shield;
        Vector3 shieldRest;
        float swingTime;

        void LateUpdate()
        {
            if (swingTime <= 0f || shield == null) return;
            swingTime -= Time.deltaTime;
            if (swingTime <= 0f) shield.localPosition = shieldRest;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead) return;
            hp -= amount;
            if (hp <= 0f)
            {
                IsDead = true;
                blocked.Clear();
                gm.OnGuardianDied(this);
                Destroy(gameObject);
            }
        }
    }
}
