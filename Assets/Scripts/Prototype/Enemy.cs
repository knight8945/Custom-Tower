using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    public class Enemy : MonoBehaviour
    {
        public EnemyData data;
        public float maxHp;
        public float hp;
        /// <summary>다음 피격 이펙트를 낼 수 있는 시각 (GameManager.SpawnHitEffect)</summary>
        [System.NonSerialized] public float nextHitEffectTime;

        /// <summary>경로를 따라 이동한 거리. 타워는 이 값이 가장 큰(목표에 가장 가까운) 적을 노린다.</summary>
        public float Progress { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsFlying => data.flying;
        public float HeightOffset => data.HeightOffset;
        public Vector3 AimPoint => transform.position + Vector3.up * (data.scale + HeightOffset);
        public float BarHeight => data.scale * 2.4f + HeightOffset;

        GameManager gm;
        List<Vector3> path;
        int segment;
        float hpMultiplier;

        float slowPct, slowTime;
        float burnDps, burnTime;
        float poisonDps, poisonTime;
        int poisonStacks;
        float dotTimer;
        float abilityTimer;
        float pauseTime;
        float meleeTimer;
        Guardian blocker;

        public void Init(GameManager manager, EnemyData enemyData, float hpMul, List<Vector3> waypoints,
            int startSegment = 0, float startProgress = 0f, Vector3? startPos = null)
        {
            gm = manager;
            data = enemyData;
            path = waypoints;
            hpMultiplier = hpMul;
            maxHp = hp = data.hp * hpMul;
            segment = startSegment;
            Progress = startProgress;
            transform.position = startPos ?? path[0];
            abilityTimer = 1f;

            var model = Visuals.SpawnModel(data, transform);
            renderers = model.GetComponentsInChildren<Renderer>();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) baseColors[i] = Visuals.BaseColor(renderers[i]);
        }

        Renderer[] renderers;
        Color[] baseColors;
        MaterialPropertyBlock block;
        int tintState = -1;

        void Update()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            TickStatus(dt);
            if (IsDead) return;

            TickAbilities(dt);
            if (pauseTime > 0f) { pauseTime -= dt; return; }

            // 가디언에게 가로막힘
            if (!data.flying)
            {
                if (blocker == null || blocker.IsDead) blocker = gm.FindBlocker(this);
                if (blocker != null)
                {
                    meleeTimer -= dt;
                    if (meleeTimer <= 0f)
                    {
                        meleeTimer = 1f;
                        if (data.attack > 0f) blocker.TakeDamage(data.attack);
                    }
                    return;
                }
            }

            float slow = 0f;
            if (slowTime > 0f)
            {
                slow = slowPct;
                if (data.slowResistant) slow *= 1f - gm.Diff.slowResist;
            }

            float move = data.speed * (1f - slow) * dt;
            while (move > 0f && segment < path.Count - 1)
            {
                Vector3 target = path[segment + 1];
                Vector3 pos = transform.position;
                float dist = Vector3.Distance(pos, target);
                Vector3 dir = target - pos;
                if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
                if (dist <= move)
                {
                    transform.position = target;
                    move -= dist;
                    Progress += dist;
                    segment++;
                }
                else
                {
                    transform.position = Vector3.MoveTowards(pos, target, move);
                    Progress += move;
                    move = 0f;
                }
            }

            if (segment >= path.Count - 1)
            {
                IsDead = true;
                gm.OnEnemyReachedGoal(this);
                Destroy(gameObject);
                return;
            }

            UpdateTint();
        }

        void TickStatus(float dt)
        {
            if (slowTime > 0f) slowTime -= dt;
            if (burnTime > 0f || poisonTime > 0f)
            {
                dotTimer += dt;
                while (dotTimer >= 1f && !IsDead)
                {
                    dotTimer -= 1f;
                    // 지속 피해는 1초마다 한 번씩. 화염의 추가 피해와 독의 고정 피해는 방어막 감쇠를 받지 않는다.
                    if (burnTime > 0f) Damage(burnDps, true);
                    if (poisonTime > 0f && !IsDead) Damage(poisonDps, true);
                }
                burnTime -= dt;
                poisonTime -= dt;
                if (poisonTime <= 0f) poisonStacks = 0;
            }
            else dotTimer = 0f;
        }

        void TickAbilities(float dt)
        {
            if (!data.rangedAttack && !data.areaAttack) return;
            abilityTimer -= dt;
            if (abilityTimer > 0f) return;

            var diff = gm.Diff;
            if (data.areaAttack)
            {
                abilityTimer = diff.areaInterval;
                gm.EnemyAreaAttack(this, diff.areaRadius, data.attack);
            }
            else
            {
                Tower t = gm.FindNearestTower(transform.position, diff.rangedRange);
                if (t == null)
                {
                    abilityTimer = 0.25f;
                    return;
                }
                abilityTimer = diff.rangedInterval;
                pauseTime = 0.5f; // 공격 중 이동 중지
                Visuals.Flash(AimPoint, t.transform.position + Vector3.up * 0.6f, new Color(1f, 0.3f, 0.2f), 0.12f);
                t.TakeDamage(data.attack);
            }
        }

        /// <summary>상태 이상에 따라 모델 색을 섞는다 (재질은 공유한 채 MaterialPropertyBlock으로).</summary>
        void UpdateTint()
        {
            int state = burnTime > 0f ? 1 : poisonTime > 0f ? 2 : slowTime > 0f ? 3 : 0;
            if (state == tintState || renderers == null) return;
            tintState = state;
            if (block == null) block = new MaterialPropertyBlock();

            Color tint = state == 1 ? new Color(1f, 0.4f, 0.1f) : state == 2 ? new Color(0.6f, 0.2f, 0.7f) : Color.white;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (state == 0)
                {
                    renderers[i].SetPropertyBlock(null);
                    continue;
                }
                Color c = Color.Lerp(baseColors[i], tint, 0.5f);
                renderers[i].GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                renderers[i].SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// 피해 계산 순서: 방어막 감쇠(철갑·화염 추가 피해·독은 무시) → 고대의 축복이면 1로 고정 → 최소 피해 1 보장.
        /// </summary>
        public void Damage(float amount, bool ignoreShield = false)
        {
            if (IsDead || amount <= 0f) return;
            if (!ignoreShield) amount *= 1f - gm.Diff.ShieldFor(data.shield);
            if (data.ancientBlessing) amount = 1f;
            amount = Mathf.Max(1f, amount);

            gm.RecordDamage(Mathf.Min(amount, Mathf.Max(0f, hp))); // 테스트 모드 피해 측정
            hp -= amount;
            if (hp <= 0f)
            {
                IsDead = true;
                if (data.splitInto != null)
                    for (int i = 0; i < data.splitCount; i++)
                    {
                        Vector3 offset = new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f));
                        gm.SpawnEnemyAt(data.splitInto, hpMultiplier, segment, Mathf.Max(0f, Progress - i * 0.2f),
                            transform.position + offset);
                    }
                gm.OnEnemyKilled(this);
                Destroy(gameObject);
            }
        }

        /// <summary>속성 효과를 건다. 같은 효과는 쌓이지 않고 갱신된다.</summary>
        public void ApplyElement(ElementData element, float hitDamage)
        {
            switch (element.kind)
            {
                case ElementKind.Web:
                    slowPct = element.value;
                    slowTime = element.duration;
                    break;
                case ElementKind.Fire:
                {
                    // 중첩 불가. 같은 화상 피해 → 지속 시간만 다시 처음부터, 더 큰 피해 → 큰 쪽으로 갱신, 더 작은 피해 → 무시.
                    float dps = hitDamage * element.value;
                    if (burnTime <= 0f || dps >= burnDps - 0.001f)
                    {
                        burnDps = Mathf.Max(dps, burnTime > 0f ? burnDps : 0f);
                        burnTime = element.duration;
                    }
                    break;
                }
                case ElementKind.Poison:
                    // 맞을 때마다 1중첩(최대 maxStacks), 지속 시간은 갱신. 중첩당 초당 고정 피해.
                    if (poisonTime <= 0f) poisonStacks = 0;
                    poisonStacks = Mathf.Min(Mathf.Max(1, element.maxStacks), poisonStacks + 1);
                    poisonDps = element.value * poisonStacks;
                    poisonTime = element.duration;
                    break;
            }
        }
    }
}
