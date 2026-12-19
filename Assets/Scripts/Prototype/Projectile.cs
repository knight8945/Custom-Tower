using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 투사체 종류:
    /// 유도탄(단일 대상) · 포물선탄(투석기) · 낙하탄(유성 제단, 목표 바로 위에서 수직 낙하) · 전격탄(번개 연쇄)
    /// · 우뢰탄(우뢰포, 일직선 관통 후 사거리 끝에서 소멸).
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        enum Mode { Homing, Lob, Drop, Chain, Line }

        const float DropHeight = 12f;
        const float DropSpeed = 22f;
        const float ChainSpeed = 12f;

        GameManager gm;
        Blueprint bp;
        float damage;
        Enemy target;
        Vector3 start, dest;
        float speed, flightTime, elapsed;
        Mode mode;

        public static void Launch(GameManager gm, Tower owner, Vector3 from, Enemy target, bool splash, Color color)
        {
            TurretData t = owner.bp.turret;
            Mode mode = !splash ? Mode.Homing : t.fallsFromSky ? Mode.Drop : Mode.Lob;
            Vector3 dest = target.transform.position;
            if (mode == Mode.Drop) from = dest + Vector3.up * DropHeight;

            // 처음부터 진행 방향을 향하게: 낙하는 아래, 포물선은 발사 순간의 접선(위로 솟는 방향), 유도탄은 목표 쪽
            Vector3 facing = mode == Mode.Drop ? Vector3.down
                : mode == Mode.Lob ? (dest - from) + Vector3.up * 8f
                : dest - from;
            var p = Create(t.projectile, owner.bp.element, from, splash ? 0.28f : 0.14f, color, ElementTint(owner.bp.element),
                facing, t.projectileScale);
            p.gm = gm;
            p.bp = owner.bp;
            p.damage = owner.Damage;
            p.target = target;
            p.start = from;
            p.dest = dest;
            p.mode = mode;
            p.speed = mode == Mode.Drop ? DropSpeed : t.projectileSpeed;
            p.flightTime = mode == Mode.Lob ? Mathf.Clamp(Vector3.Distance(from, dest) / 6f, 0.4f, 1.2f) : 0f;
        }

        /// <summary>
        /// 번개 속성석: 맞은 적(from)에게서 근처 적(target)으로 날아가는 전격탄. 맞힌 적에게서 다시 다음 적으로 튄다
        /// (GameManager.ChainFrom). 맞은 적에게는 번개 속성석의 피격 이펙트가 터진다.
        /// </summary>
        public static void LaunchChain(GameManager gm, ElementData element, Vector3 from, Enemy target, float damage,
            HashSet<Enemy> chainHit)
        {
            var p = Create(element.chainBolt, element, from, 0.1f, element.color, element.color, target.AimPoint - from);
            p.gm = gm;
            p.chainElement = element;
            p.damage = damage;
            p.target = target;
            p.start = from;
            p.dest = target.AimPoint;
            p.mode = Mode.Chain;
            p.speed = ChainSpeed;
            p.chainHit = chainHit;
        }

        ElementData chainElement;
        HashSet<Enemy> chainHit;

        /// <summary>우뢰포: 정해진 방향으로 일직선으로 날아가며 지나는 적을 모두 꿰뚫고, 사거리 끝에서 사라지는 우뢰탄.</summary>
        public static void LaunchLine(GameManager gm, Tower owner, Vector3 from, Vector3 direction, Color color)
        {
            TurretData t = owner.bp.turret;
            direction.y = 0f;
            direction.Normalize();
            var p = Create(t.projectile, owner.bp.element, from, 0.2f, color, ElementTint(owner.bp.element), direction, t.projectileScale);
            p.gm = gm;
            p.bp = owner.bp;
            p.damage = owner.Damage;
            p.mode = Mode.Line;
            p.speed = t.projectileSpeed;
            p.start = owner.FirePoint; // 사거리·관통 판정의 기준은 포탑 중심
            p.start.y = 0f;
            p.lineDir = direction;
            p.travelled = Vector3.Dot(Flat(from) - p.start, direction);
            p.hitSet = new HashSet<Enemy>();
        }

        Vector3 lineDir;
        float travelled;
        HashSet<Enemy> hitSet;
        static readonly List<Enemy> lineHits = new List<Enemy>();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void StepLine(float dt)
        {
            TurretData t = bp.turret;
            float before = travelled;
            float step = Mathf.Min(speed * dt, t.range - travelled);
            transform.position += lineDir * Mathf.Max(0f, step);
            travelled += Mathf.Max(0f, step);

            // 이번 프레임에 지나간 구간에 있는 적 (조금 여유를 두어 빠른 적도 놓치지 않게)
            lineHits.Clear();
            foreach (var e in gm.Enemies)
            {
                if (hitSet.Contains(e) || !gm.CanTarget(e, t)) continue;
                Vector3 to = Flat(e.transform.position) - start;
                float along = Vector3.Dot(to, lineDir);
                if (along < before - 0.3f || along > travelled + 0.3f || along < 0f) continue;
                if ((to - lineDir * along).magnitude > t.lineWidth) continue;
                lineHits.Add(e);
            }
            foreach (var e in lineHits)
            {
                hitSet.Add(e);
                gm.ApplyHit(e, bp, damage);
            }

            if (travelled >= t.range - 0.0001f) Finish();
        }


        /// <summary>무속성이면 null (탄환 원래 색 그대로).</summary>
        public static Color? ElementTint(ElementData element) =>
            element == null || element.kind == ElementKind.None ? (Color?)null : element.color;

        /// <summary>탄환 프리팹이 있으면 그것을, 없으면 기본 구체를 만든다.</summary>
        static Projectile Create(EffectData prefab, ElementData element, Vector3 from, float fallbackSize, Color fallbackColor,
            Color? tint, Vector3 facing, float scale = 1f)
        {
            Quaternion rot = facing.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
            GameObject go = prefab != null
                ? EffectData.Spawn(prefab, from, rot, tint)
                : Visuals.Prim(PrimitiveType.Sphere, null, from, Vector3.one * fallbackSize, fallbackColor, "Projectile");
            go.transform.rotation = rot; // 모든 탄환은 +Z가 진행 방향
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
            var p = go.AddComponent<Projectile>();

            // 속성석 궤적: 모든 탄환에 같은 파티클이 붙고, 크기는 탄환 프리팹의 trailSize로 조절
            var data = go.GetComponent<EffectData>();
            if (element != null && element.trail != null)
            {
                p.trailLinger = element.trailLinger;
                p.trail = Instantiate(element.trail, data != null ? data.ParticleSocket : go.transform, false);
                float size = data != null ? data.trailSize : 1f;
                if (!Mathf.Approximately(size, 1f))
                {
                    p.trail.transform.localScale *= size;
                    foreach (var ps in p.trail.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var main = ps.main;
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    }
                    foreach (var tr in p.trail.GetComponentsInChildren<TrailRenderer>(true))
                    {
                        tr.widthMultiplier *= size;
                        tr.time *= size;
                    }
                }
            }

            // 탄을 키우면 파티클·트레일도 같은 배율로 (파티클은 기본이 부모 크기를 무시하므로 계층 배율을 쓰게 한다)
            if (!Mathf.Approximately(scale, 1f))
            {
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                foreach (var tr in go.GetComponentsInChildren<TrailRenderer>(true))
                {
                    tr.widthMultiplier *= scale;
                    tr.time *= scale;
                }
                foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true))
                    lr.widthMultiplier *= scale;
            }
            return p;
        }

        GameObject trail;
        float trailLinger;

        /// <summary>탄이 사라진다. 궤적 파티클은 떼어 내 방출만 멈춘 뒤 자연스럽게 사라지게 한다. 피격 이펙트·소리는 GameManager.ApplyHit가 낸다.</summary>
        void Finish()
        {
            if (trail != null)
            {
                trail.transform.SetParent(null, true);
                foreach (var ps in trail.GetComponentsInChildren<ParticleSystem>())
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                foreach (var tr in trail.GetComponentsInChildren<TrailRenderer>())
                    tr.emitting = false;
                Destroy(trail, Mathf.Max(0.05f, trailLinger));
                trail = null;
            }
            Destroy(gameObject);
        }

        void Face(Vector3 previous)
        {
            Vector3 d = transform.position - previous;
            if (d.sqrMagnitude > 0.000001f) transform.rotation = Quaternion.LookRotation(d);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 previous = transform.position;
            Step(dt);
            if (this != null && gameObject != null) Face(previous);
        }

        void Step(float dt)
        {
            switch (mode)
            {
                case Mode.Line:
                    StepLine(dt);
                    return;
                case Mode.Lob:
                {
                    elapsed += dt;
                    float k = Mathf.Clamp01(elapsed / flightTime);
                    transform.position = Vector3.Lerp(start, dest, k) + Vector3.up * (8f * k * (1f - k));
                    if (k >= 1f) Land();
                    return;
                }
                case Mode.Drop:
                    // 목표 지점 바로 위에서 수직으로 떨어진다 (발사 시점의 위치에 고정)
                    transform.position = Vector3.MoveTowards(transform.position, dest, speed * dt);
                    if ((transform.position - dest).sqrMagnitude < 0.0001f) Land();
                    return;
            }

            // 유도탄 · 전격탄
            if (target != null && !target.IsDead) dest = target.AimPoint;
            transform.position = Vector3.MoveTowards(transform.position, dest, speed * dt);
            if ((transform.position - dest).sqrMagnitude < 0.01f)
            {
                if (target != null && !target.IsDead)
                {
                    if (mode == Mode.Chain)
                    {
                        // 전격탄: 피해를 주고, 맞힌 적에게서 다음 적으로 다시 튄다
                        Enemy hit = target;
                        Vector3 hitAt = hit.AimPoint;
                        hit.Damage(damage);
                        gm.SpawnHitEffect(hit, chainElement);
                        gm.ChainFrom(hit, hitAt, chainElement, damage, chainHit);
                    }
                    else gm.ApplyHit(target, bp, damage);
                }
                Finish();
            }
        }

        void Land()
        {
            gm.Explode(dest, bp, damage);
            Finish();
        }
    }
}
