using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 조립된 타워. 몸체가 초당 에너지를 채우고, 발당 에너지가 모이고 최대 연사 쿨다운이 끝나면 발사한다.
    /// </summary>
    public class Tower : MonoBehaviour
    {
        public Blueprint bp;
        public Vector2Int origin;
        public float energy;
        public float durability;
        public int paidPrice;
        /// <summary>우뢰포의 고정 공격 방향, 소환고리의 소환 방향 (0: +x, 1: +z, 2: −x, 3: −z).</summary>
        public int lineDirection;

        /// <summary>건설할 때 방향(R 키)을 정하는 포대인지: 우뢰포(공격 방향), 소환고리(소환 칸).</summary>
        public static bool UsesDirection(TurretData t) => t.attack == AttackKind.Line || t.attack == AttackKind.Summon;

        /// <summary>
        /// 소환고리가 가디언을 세우는 칸: 포대 칸에서 dir 방향으로 몸체 밖으로 나간 바로 첫 칸.
        /// </summary>
        public static Vector2Int SummonCellFor(Vector2Int origin, Vector2Int size, Vector2Int turretAt, int dir)
        {
            Vector3 v = DirectionVector(dir);
            var step = new Vector2Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));
            Vector2Int c = origin + ClampCell(turretAt, size);
            while (c.x >= origin.x && c.y >= origin.y && c.x < origin.x + size.x && c.y < origin.y + size.y) c += step;
            return c;
        }

        public Vector2Int SummonCell => SummonCellFor(origin, Footprint, turretCell, lineDirection);
        /// <summary>여러 칸짜리 몸체에서 포대가 올라간 칸 (차지 공간 안의 좌표, (0,0)이 −x·−z 모서리).</summary>
        public Vector2Int turretCell;
        /// <summary>몸체 회전 (90° 단위, 0~3). 홀수면 가로·세로가 바뀐다 (철갑 토치카 1×2 → 2×1).</summary>
        public int bodyRotation;

        /// <summary>회전을 적용한 실제 차지 공간.</summary>
        public Vector2Int Footprint => RotatedSize(bp.body.size, bodyRotation);

        public static Vector2Int RotatedSize(Vector2Int size, int rotation) =>
            (rotation & 1) == 1 ? new Vector2Int(size.y, size.x) : size;

        /// <summary>회전해도 모양이 바뀌지 않는 몸체 (1×1, 2×2, 3×3 …)는 회전할 필요가 없다.</summary>
        public static bool CanRotate(BodyData body) => body.size.x != body.size.y;

        GameManager gm;

        /// <summary>포대가 있는 지점 (지면 높이). 사거리·조준의 기준.</summary>
        public Vector3 FirePoint
        {
            get
            {
                if (head == null) return transform.position;
                Vector3 p = head.position;
                p.y = transform.position.y;
                return p;
            }
        }

        /// <summary>몸체 크기 안으로 포대 칸을 맞춘다.</summary>
        public static Vector2Int ClampCell(Vector2Int cell, Vector2Int size) =>
            new Vector2Int(Mathf.Clamp(cell.x, 0, size.x - 1), Mathf.Clamp(cell.y, 0, size.y - 1));

        /// <summary>몸체 중심에서 본 포대 칸의 위치 (xz).</summary>
        public static Vector3 CellOffset(Vector2Int cell, Vector2Int size) =>
            new Vector3(cell.x - (size.x - 1) * 0.5f, 0f, cell.y - (size.y - 1) * 0.5f);

        /// <summary>기본 포대 칸: 가운데 (짝수 크기면 가운데에서 −쪽).</summary>
        public static Vector2Int DefaultCell(Vector2Int size) => new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
        Transform visualRoot;
        Transform head;
        float cooldown;
        Guardian guardian;

        public float MaxDurability => bp.body.durability * gm.Run.durabilityMul;
        public float EnergyPerSecond => bp.body.energyPerSecond * gm.Run.energyMul;
        public float Damage => bp.turret.damage * gm.Run.damageMul;
        public float FireRate => Mathf.Min(bp.turret.maxFireRate, EnergyPerSecond / Mathf.Max(0.01f, bp.turret.energyPerShot));
        public bool IsDamaged => durability < MaxDurability - 0.01f;
        public Vector3 LineVector => DirectionVector(lineDirection);

        public static Vector3 DirectionVector(int dir)
        {
            switch (dir & 3)
            {
                case 1: return Vector3.forward;
                case 2: return Vector3.left;
                case 3: return Vector3.back;
                default: return Vector3.right;
            }
        }

        public void Init(GameManager manager, Blueprint blueprint, Vector2Int cell, int price, int direction, Vector2Int turretAt,
            int rotation = 0)
        {
            gm = manager;
            origin = cell;
            paidPrice = price;
            lineDirection = direction;
            turretCell = turretAt;
            bodyRotation = rotation & 3;
            SetBlueprint(blueprint, 1f);
        }

        /// <summary>부품 교체 시에도 쓴다. 내구도 비율은 유지한다.</summary>
        public void SetBlueprint(Blueprint blueprint, float durabilityRatio)
        {
            bp = blueprint;
            durability = MaxDurability * Mathf.Clamp01(durabilityRatio);
            energy = 0f;
            if (guardian != null) Destroy(guardian.gameObject);
            guardian = null;

            if (visualRoot != null) Destroy(visualRoot.gameObject);
            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);

            Model model = BuildModel(bp, visualRoot, bodyRotation, ref turretCell);
            head = model.head;
            muzzle = model.muzzle;

            if (UsesDirection(bp.turret)) head.rotation = Quaternion.LookRotation(LineVector);
        }

        /// <summary>부품 모델들의 위치. head는 포대와 속성석을 함께 돌리는 축.</summary>
        public struct Model
        {
            public Transform body, head, turret, element, muzzle;
        }

        /// <summary>세 부품의 모델을 root 아래에 쌓는다. 지어진 타워와 조립 화면이 함께 쓴다.</summary>
        public static Model BuildModel(Blueprint bp, Transform root, int bodyRotation, ref Vector2Int turretCell)
        {
            // 몸체 프리팹 → TurretSocket에 포대 프리팹 → ElementSocket에 속성석 프리팹
            // 몸체 모델은 회전해서 놓고, 포대 소켓 위치는 회전한 뒤에 읽는다
            var m = new Model();
            Transform socket = null;
            m.body = Visuals.SpawnModel(bp.body, root, d => socket = d.TurretSocket).transform;
            m.body.localRotation = Quaternion.Euler(0f, 90f * bodyRotation, 0f);
            Vector3 turretSocketLocal = socket != null ? root.InverseTransformPoint(socket.position) : Vector3.zero;

            m.head = new GameObject("Head").transform;
            m.head.SetParent(root, false);
            // 여러 칸짜리 몸체는 고른 칸 위에 포대를 올린다 (높이는 몸체의 TurretSocket 높이)
            Vector2Int size = RotatedSize(bp.body.size, bodyRotation);
            if (size.x * size.y > 1)
            {
                turretCell = ClampCell(turretCell, size);
                Vector3 off = CellOffset(turretCell, size);
                m.head.localPosition = new Vector3(off.x, turretSocketLocal.y, off.z);
            }
            else m.head.localPosition = turretSocketLocal;

            Transform elementSocket = null, muzzleSocket = null;
            m.turret = Visuals.SpawnModel(bp.turret, m.head, d =>
            {
                elementSocket = d.ElementSocket;
                muzzleSocket = d.Muzzle;
            }).transform;
            m.muzzle = muzzleSocket;
            m.element = Visuals.SpawnModel(bp.element, elementSocket != null ? elementSocket : m.head).transform;
            return m;
        }

        Transform muzzle;

        void Update()
        {
            if (gm.Phase == Phase.GameOver || gm.Phase == Phase.Victory) return;
            float dt = Time.deltaTime;
            TurretData t = bp.turret;

            // 포대는 에너지를 저장하지 않는다: 한 발 분량까지만 차고, 남는 공급량은 버려진다.
            // 오래 쉬어도 연사가 몰아서 나가지 않으며, 발사 간격은 항상 max(발당 에너지 ÷ 공급량, 1 ÷ 최대 연사).
            energy = Mathf.Min(t.energyPerShot, energy + EnergyPerSecond * dt);
            cooldown -= dt;
            if (gm.Phase != Phase.Combat) return;
            bool ready = cooldown <= 0f && energy >= t.energyPerShot;

            switch (t.attack)
            {
                case AttackKind.Summon: if (ready) TrySummon(); return;
                case AttackKind.Line: if (ready) TryFireLine(); return;
            }

            // 사거리 안의 적이 있으면 그 적을, 없으면 사거리보다 조금 먼 적을 미리 바라본다
            Enemy target = gm.FindTarget(FirePoint, t);
            Enemy aimTarget = target != null ? target : gm.FindTarget(FirePoint, t, TurretData.AimMargin);
            if (aimTarget != null) AimAt(aimTarget.transform.position, dt);

            if (!ready || target == null) return;

            Vector3 dir = target.transform.position - FirePoint;
            dir.y = 0f;
            Spend();

            Vector3 from = muzzle != null && muzzle != head ? muzzle.position : head.position + head.forward * 0.4f + Vector3.up * 0.18f;
            if (t.IsGlobalRange) from = FirePoint + Vector3.up * 6f;
            switch (t.attack)
            {
                case AttackKind.Single:
                    Projectile.Launch(gm, this, from, target, false, ShotColor);
                    break;
                case AttackKind.Splash:
                    Projectile.Launch(gm, this, from, target, true, ShotColor);
                    break;
                case AttackKind.Cone:
                    FireCone(dir.normalized, from);
                    break;
            }
        }

        /// <summary>포대를 목표 쪽으로 부드럽게 돌린다. 프레임 속도와 상관없이 같은 빠르기가 되도록 지수 감쇠로 보간한다.</summary>
        void AimAt(Vector3 point, float dt)
        {
            Vector3 dir = point - FirePoint;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion want = Quaternion.LookRotation(dir);
            float k = 1f - Mathf.Exp(-bp.turret.turnSpeed * dt);
            head.rotation = Quaternion.Slerp(head.rotation, want, k);
        }

        Color ShotColor => bp.element.kind == ElementKind.None ? new Color(0.95f, 0.9f, 0.75f) : bp.element.color;

        void Spend()
        {
            energy = 0f; // 쏘는 순간 충전분을 모두 쓴다 (초과분 이월 없음)
            cooldown = 1f / Mathf.Max(0.01f, bp.turret.maxFireRate);
        }

        void FireCone(Vector3 dir, Vector3 muzzle)
        {
            TurretData t = bp.turret;
            float half = t.coneAngle * 0.5f;
            foreach (var e in gm.EnemiesSnapshot())
            {
                if (!gm.CanTarget(e, t)) continue;
                Vector3 to = e.transform.position - FirePoint;
                to.y = 0f;
                if (to.magnitude > t.range || Vector3.Angle(dir, to) > half) continue;
                gm.ApplyHit(e, this, Damage);
            }

            var fx = Visuals.Prim(PrimitiveType.Cube, null, muzzle + dir * t.range * 0.5f,
                new Vector3(t.range * 0.6f, 0.08f, t.range), ShotColor, "Spray");
            fx.transform.rotation = Quaternion.LookRotation(dir);
            Destroy(fx, 0.06f);
        }

        void TryFireLine()
        {
            TurretData t = bp.turret;
            Vector3 dir = LineVector;
            Vector3 start = FirePoint;
            bool any = false;
            var snapshot = gm.EnemiesSnapshot();
            foreach (var e in snapshot)
                if (InLine(e, start, dir, t)) { any = true; break; }
            if (!any) return;

            // 우뢰탄: 일직선으로 날아가며 지나는 적을 모두 꿰뚫고, 사거리 끝에서 사라진다
            Spend();
            Vector3 from = muzzle != null && muzzle != head ? muzzle.position : head.position + dir * 0.4f + Vector3.up * 0.18f;
            Projectile.LaunchLine(gm, this, from, dir,
                ShotColor == new Color(0.95f, 0.9f, 0.75f) ? new Color(0.6f, 0.75f, 1f) : ShotColor);
        }

        bool InLine(Enemy e, Vector3 start, Vector3 dir, TurretData t)
        {
            if (!gm.CanTarget(e, t)) return false;
            Vector3 to = e.transform.position - start;
            to.y = 0f;
            float along = Vector3.Dot(to, dir);
            if (along < 0f || along > t.range) return false;
            float side = (to - dir * along).magnitude;
            return side <= t.lineWidth;
        }

        void TrySummon()
        {
            if (guardian != null && !guardian.IsDead) return;
            // 정해 둔 인접 칸에 소환한다. 그 칸이 길이 아니면 가디언이 적을 막을 수 없으므로 소환하지 않는다
            Vector2Int cell = SummonCell;
            if (!gm.Map.IsPath(cell)) return;
            Vector3 point = gm.Map.ClosestPathPoint(gm.Map.CellToWorld(cell), out float progress, out _);
            Spend();
            guardian = gm.SummonGuardian(this, point, progress);
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || gm.TowersInvulnerable) return;
            durability -= amount;
            if (durability <= 0f) gm.OnTowerDestroyed(this);
        }

        public void Repair() => durability = MaxDurability;

        void OnDestroy()
        {
            if (guardian != null) Destroy(guardian.gameObject);
        }
    }
}
