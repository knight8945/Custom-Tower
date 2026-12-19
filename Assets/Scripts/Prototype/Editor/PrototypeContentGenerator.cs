using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CustomTower.EditorTools
{
    /// <summary>
    /// 기획서 수치로 부품·적·맵 프리팹과 ContentCatalog를 만든다.
    /// 이미 있는 프리팹은 건드리지 않으므로, 에디터에서 고친 값은 다시 실행해도 유지된다.
    /// </summary>
    public static class PrototypeContentGenerator
    {
        const string Root = "Assets/Prototype";
        const string MaterialDir = Root + "/Materials";
        const string BodyDir = Root + "/Parts/Bodies";
        const string TurretDir = Root + "/Parts/Turrets";
        const string ElementDir = Root + "/Parts/Elements";
        const string EnemyDir = Root + "/Enemies";
        const string MapDir = Root + "/Maps";
        const string EffectDir = Root + "/Effects";
        const string TileDir = Root + "/Tiles";
        const string CatalogPath = Root + "/ContentCatalog.asset";
        const string ScenePath = "Assets/Scenes/Prototype.unity";

        static int created, skipped;
        static bool overwrite;

        [MenuItem("Custom Tower/기본 프리팹 생성", priority = 0)]
        public static void Generate() => Run(false);

        [MenuItem("Custom Tower/기본 프리팹 다시 생성 (덮어쓰기)", priority = 1)]
        public static void Regenerate()
        {
            if (EditorUtility.DisplayDialog("기본 프리팹 다시 생성",
                    "기본 프리팹을 기획서 수치로 덮어씁니다. 에디터에서 고친 값과 모델이 사라집니다. 계속할까요?",
                    "덮어쓰기", "취소"))
                Run(true);
        }

        public static void Run(bool force)
        {
            overwrite = force;
            created = skipped = 0;
            EnsureFolders();
            var catalog = LoadOrCreateCatalog();

            // ───── 몸체: 이름, 가로, 세로, 내구도, 에너지 공급/초, 가격, 색 ─────
            var wood = Body("목재 기단", 1, 1, 100, 10, 30, new Color(0.55f, 0.38f, 0.22f));
            var stone = Body("석조 기단", 1, 1, 200, 20, 60, new Color(0.62f, 0.62f, 0.6f));
            var steel = Body("강철 기단", 1, 1, 300, 30, 110, new Color(0.45f, 0.5f, 0.58f));
            var frame = Body("공급 뼈대", 1, 1, 50, 25, 40, new Color(0.85f, 0.82f, 0.7f));
            var bunker = Body("철갑 토치카", 1, 2, 250, 10, 30, new Color(0.3f, 0.33f, 0.36f));
            var megalith = Body("거석 기단", 2, 2, 600, 50, 160, new Color(0.38f, 0.36f, 0.34f));
            var monolith = Body("모노리스", 3, 3, 500, 100, 250, new Color(0.2f, 0.18f, 0.28f));
            AddAll(catalog.bodies, wood, stone, steel, frame, bunker, megalith, monolith);

            // ───── 포대 ─────
            var crossbow = Turret("석궁", AttackKind.Single, 4, 0, 3, 5, 20, true, 30, new Color(0.8f, 0.65f, 0.4f), t => t.projectileSpeed = 14f);
            var dragon = Turret("용두 분사구", AttackKind.Cone, 2, 0, 2, 2, 50, false, 70, new Color(0.3f, 0.55f, 0.35f));
            var catapult = Turret("투석기", AttackKind.Splash, 8, 1.5f, 4.5f, 25, 4, false, 90, new Color(0.5f, 0.4f, 0.3f));
            var ballista = Turret("발리스타", AttackKind.Single, 40, 0, 7, 30, 3, true, 120, new Color(0.35f, 0.25f, 0.18f), t =>
            {
                t.projectileSpeed = 22f;
                t.projectileScale = 2f;
            });
            var skyBow = Turret("창공 노포", AttackKind.Single, 10, 0, 4, 10, 10, true, 60, new Color(0.4f, 0.65f, 0.9f), t =>
            {
                t.airOnly = true;
                t.projectileSpeed = 20f;
            });
            var meteor = Turret("유성 제단", AttackKind.Splash, 30, 0, 99, 50, 2, true, 200, new Color(0.6f, 0.3f, 0.7f), t =>
            {
                t.splashRadius = 1.5f;
                t.fallsFromSky = true;
            });
            var summon = Turret("소환고리", AttackKind.Summon, 5, 0, 1, 1000, 1, false, 200, new Color(0.9f, 0.85f, 0.4f));
            var thunder = Turret("우뢰포", AttackKind.Line, 5, 0, 10, 50, 2, false, 200, new Color(0.3f, 0.4f, 0.75f), t => t.projectileSpeed = 18f);
            AddAll(catalog.turrets, crossbow, dragon, catapult, ballista, skyBow, meteor, summon, thunder);

            // ───── 속성석: 이름, 종류, 값, 지속, 가격, 색 ─────
            var none = Element("무속성", ElementKind.None, 0, 0, 20, new Color(0.85f, 0.85f, 0.85f));
            var web = Element("거미줄", ElementKind.Web, 0.4f, 2, 50, new Color(0.95f, 0.95f, 1f));
            var pierce = Element("철갑", ElementKind.ArmorPierce, 0, 0, 60, new Color(0.55f, 0.6f, 0.65f));
            var fire = Element("화염", ElementKind.Fire, 0.25f, 3, 60, new Color(1f, 0.45f, 0.1f));
            var poison = Element("독", ElementKind.Poison, 1, 10, 70, new Color(0.55f, 0.85f, 0.2f));
            var lightning = Element("번개", ElementKind.Lightning, 0.5f, 0, 80, new Color(0.45f, 0.82f, 1f));
            AddAll(catalog.elements, none, web, pierce, fire, poison, lightning);

            // ───── 탄환 (비어 있는 칸에만 연결하므로 에디터에서 바꾼 연결은 유지된다) ─────
            var bolt = Effect("화살", e => Visuals.Prim(PrimitiveType.Cube, e, Vector3.zero, new Vector3(0.05f, 0.05f, 0.32f), new Color(0.95f, 0.9f, 0.75f), "Shaft"),
                fx => PrepareParticleSocket(fx, new Vector3(0, 0, -0.16f)));
            var skyArrow = Effect("창공 화살", e => Visuals.Prim(PrimitiveType.Capsule, e, Vector3.zero, new Vector3(0.07f, 0.18f, 0.07f), new Color(0.7f, 0.9f, 1f), "Shaft").transform.localRotation = Quaternion.Euler(90, 0, 0));
            var rock = Effect("투석 바위", e => Visuals.Prim(PrimitiveType.Sphere, e, Vector3.zero, Vector3.one * 0.28f, new Color(0.55f, 0.5f, 0.45f), "Rock"),
                fx =>
                {
                    fx.tintStrength = 0.6f;
                    PrepareParticleSocket(fx, Vector3.zero);
                });
            var meteorShell = Effect("유성", e =>
            {
                Visuals.Prim(PrimitiveType.Sphere, e, Vector3.zero, Vector3.one * 0.42f, new Color(0.75f, 0.45f, 0.9f), "Core");
                Visuals.Prim(PrimitiveType.Sphere, e, new Vector3(0, 0, -0.3f), Vector3.one * 0.26f, new Color(1f, 0.7f, 0.4f), "Trail");
            }, fx => fx.tintStrength = 0.5f);
            var spark = Effect("전격탄", e => Visuals.Prim(PrimitiveType.Sphere, e, Vector3.zero, Vector3.one * 0.12f, new Color(0.45f, 0.82f, 1f), "Spark"),
                fx =>
                {
                    PrepareParticleSocket(fx, Vector3.zero); // 궤적·피격 이펙트는 속성석에서 정한다
                });
            var thunderShell = Effect("우뢰탄", e =>
            {
                Visuals.Prim(PrimitiveType.Capsule, e, Vector3.zero, new Vector3(0.22f, 0.3f, 0.22f), new Color(0.6f, 0.75f, 1f), "Core")
                    .transform.localRotation = Quaternion.Euler(90, 0, 0);
                Visuals.Prim(PrimitiveType.Sphere, e, new Vector3(0, 0, 0.12f), Vector3.one * 0.16f, new Color(0.9f, 0.95f, 1f), "Tip");
            }, fx =>
            {
                fx.tintStrength = 0.7f;
                PrepareParticleSocket(fx, new Vector3(0, 0, -0.2f));
            });

            LinkEffects(crossbow, bolt);
            LinkEffects(ballista, bolt); // 발리스타는 화살을 2배로 키워 쓴다 (projectileScale = 2)
            LinkEffects(skyBow, skyArrow);
            LinkEffects(catapult, rock);
            LinkEffects(meteor, meteorShell);
            LinkEffects(thunder, thunderShell);
            if (lightning != null && lightning.chainBolt == null)
            {
                lightning.chainBolt = spark;
                SavePrefab(lightning);
            }

            // ───── 적: 이름, 체력, 속도, 보상, 공격력, 등장 웨이브, 크기, 색 ─────
            var goblin = Enemy("고블린", 30, 1.0f, 5, 1, 1, 0.32f, new Color(0.35f, 0.6f, 0.25f));
            var wolf = Enemy("늑대 기수", 15, 2.0f, 4, 1, 1, 0.28f, new Color(0.55f, 0.55f, 0.6f));
            var archer = Enemy("오크 궁수", 40, 0.8f, 10, 2, 6, 0.34f, new Color(0.4f, 0.5f, 0.3f), e => e.rangedAttack = true);
            var rune = Enemy("룬 기사", 80, 0.8f, 12, 2, 6, 0.36f, new Color(0.4f, 0.45f, 0.75f), e => e.shield = ShieldKind.Light);
            var gargoyle = Enemy("가고일", 30, 1.4f, 8, 0, 11, 0.3f, new Color(0.5f, 0.48f, 0.45f), e => e.flying = true);
            var troll = Enemy("트롤", 150, 0.6f, 15, 3, 11, 0.45f, new Color(0.45f, 0.55f, 0.45f), e => e.shield = ShieldKind.Heavy);
            var wyvern = Enemy("와이번", 40, 1.4f, 18, 2, 16, 0.36f, new Color(0.6f, 0.3f, 0.3f), e =>
            {
                e.flying = true;
                e.rangedAttack = true;
            });
            var smallSlime = Enemy("작은 슬라임", 20, 1.1f, 2, 1, 999, 0.2f, new Color(0.4f, 0.8f, 0.6f));
            var slime = Enemy("슬라임", 60, 0.9f, 8, 2, 16, 0.32f, new Color(0.35f, 0.75f, 0.55f), e => e.splitInto = smallSlime);
            var golem = Enemy("고대 골렘", 200, 0.6f, 20, 5, 16, 0.5f, new Color(0.6f, 0.55f, 0.4f), e => e.ancientBlessing = true);
            var giant = Enemy("거인", 2000, 0.4f, 200, 10, 1, 0.75f, new Color(0.65f, 0.45f, 0.35f), e =>
            {
                e.isBoss = true;
                e.lifeDamage = 10;
                e.areaAttack = true;
                e.slowResistant = true;
            });
            AddAll(catalog.enemies, goblin, wolf, archer, rune, gargoyle, troll, wyvern, slime, golem);
            if (catalog.boss == null) catalog.boss = giant;

            // ───── 맵 (18×11) ─────
            AddAll(catalog.maps,
                Map("굽이 계곡",
                    new[] { V(0, 2), V(5, 2), V(5, 8), V(11, 8), V(11, 3), V(17, 3) },
                    new[] { V(2, 6), V(3, 6), V(8, 4), V(8, 5), V(14, 7), V(14, 8), V(15, 0) }),
                Map("쌍둥이 협곡",
                    new[] { V(0, 8), V(4, 8), V(4, 2), V(9, 2), V(9, 8), V(13, 8), V(13, 4), V(17, 4) },
                    new[] { V(1, 4), V(2, 4), V(6, 5), V(7, 5), V(11, 1), V(15, 8), V(16, 1) }),
                Map("고원 순환로",
                    new[] { V(0, 5), V(6, 5), V(6, 1), V(12, 1), V(12, 9), V(17, 9) },
                    new[] { V(2, 2), V(3, 8), V(9, 4), V(9, 6), V(15, 4), V(15, 5) }),
                Map("뱀의 길",
                    new[] { V(0, 1), V(3, 1), V(3, 9), V(8, 9), V(8, 4), V(14, 4), V(14, 7), V(17, 7) },
                    new[] { V(5, 2), V(6, 2), V(11, 7), V(11, 8), V(16, 2), V(1, 6) }));

            // ───── 맵 칸 (비어 있는 종류에만 연결하므로 에디터에서 바꾼 목록은 유지된다) ─────
            var sand = new Color(0.8f, 0.7f, 0.48f);
            var rockColor = new Color(0.45f, 0.44f, 0.42f);
            var grassTile = Tile("풀", m => Slab(m, new Color(0.36f, 0.58f, 0.3f)));
            var grassAltTile = Tile("풀 2", m => Slab(m, new Color(0.33f, 0.54f, 0.28f)));
            var pathTile = Tile("길", m => Slab(m, sand));
            var rockTile = Tile("바위", m =>
            {
                Slab(m, rockColor);
                Visuals.Prim(PrimitiveType.Sphere, m, new Vector3(0, 0.2f, 0), new Vector3(0.8f, 0.5f, 0.7f), rockColor * 0.8f, "Rock");
            }, t => t.randomRotation = true);
            var spawnTile = Tile("입구", m =>
            {
                Slab(m, sand);
                Visuals.Prim(PrimitiveType.Cylinder, m, new Vector3(0, 0.05f, 0), new Vector3(0.9f, 0.05f, 0.9f), new Color(0.5f, 0.1f, 0.15f), "Portal");
            });
            var goalTile = Tile("목표", m =>
            {
                Slab(m, sand);
                Visuals.Prim(PrimitiveType.Cube, m, new Vector3(0, 0.5f, 0), new Vector3(0.9f, 1f, 0.9f), new Color(0.25f, 0.4f, 0.75f), "Keep");
                Visuals.Prim(PrimitiveType.Cylinder, m, new Vector3(0, 1.25f, 0), new Vector3(0.4f, 0.25f, 0.4f), new Color(0.9f, 0.8f, 0.3f), "Top");
            });
            var ts = catalog.tiles ?? (catalog.tiles = new TileSet());
            if (ts.buildable.Count == 0) AddAll(ts.buildable, grassTile);
            if (ts.buildableAlt.Count == 0) AddAll(ts.buildableAlt, grassAltTile);
            if (ts.path.Count == 0) AddAll(ts.path, pathTile);
            if (ts.blocked.Count == 0) AddAll(ts.blocked, rockTile);
            if (ts.spawn.Count == 0) AddAll(ts.spawn, spawnTile);
            if (ts.goal.Count == 0) AddAll(ts.goal, goalTile);

            // ───── 로그라이크 시작 해금: 목재·석조 기단, 석궁, 무속성 ─────
            if (catalog.startBodies.Count == 0) AddAll(catalog.startBodies, wood, stone);
            if (catalog.startTurrets.Count == 0) AddAll(catalog.startTurrets, crossbow);
            if (catalog.startElements.Count == 0) AddAll(catalog.startElements, none);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssignCatalogToScene(catalog);

            Debug.Log($"[Custom Tower] 프리팹 {created}개 생성, {skipped}개는 이미 있어 그대로 둠. 카탈로그: {CatalogPath}", catalog);
            Selection.activeObject = catalog;
        }

        // ───────────────────────── 부품 ─────────────────────────

        static BodyData Body(string name, int w, int h, float durability, float energy, int price, Color color) =>
            MakePrefab<BodyData>(BodyDir, name, () =>
            {
                var root = new GameObject(name);
                var d = root.AddComponent<BodyData>();
                d.displayName = name;
                d.size = new Vector2Int(w, h);
                d.durability = durability;
                d.energyPerSecond = energy;
                d.price = price;

                const float bodyH = 0.6f; // 모든 몸체 높이 통일 (목재 기단 기준)
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, bodyH * 0.5f, 0), new Vector3(w * 0.8f, bodyH, h * 0.8f), color, "Block");
                Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, bodyH - 0.03f, 0), new Vector3(w * 0.85f, 0.06f, h * 0.85f), color * 0.85f, "Rim");

                var socket = new GameObject("TurretSocket").transform;
                socket.SetParent(root.transform, false);
                socket.localPosition = new Vector3(0, bodyH, 0);
                d.turretSocket = socket;
                return root;
            });

        static TurretData Turret(string name, AttackKind kind, float damage, float minRange, float range, float energy,
            float rate, bool air, int price, Color c, System.Action<TurretData> extra = null) =>
            MakePrefab<TurretData>(TurretDir, name, () =>
            {
                var root = new GameObject(name);
                var t = root.AddComponent<TurretData>();
                t.displayName = name;
                t.attack = kind;
                t.damage = damage;
                t.minRange = minRange;
                t.range = range;
                t.energyPerShot = energy;
                t.maxFireRate = rate;
                t.canHitAir = air;
                t.price = price;
                extra?.Invoke(t);

                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                float muzzleZ = 0.45f;
                switch (kind)
                {
                    case AttackKind.Single:
                        float len = damage >= 20f ? 0.9f : 0.55f;
                        muzzleZ = len;
                        Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, 0.1f, 0), new Vector3(0.45f, 0.2f, 0.45f), c, "Base");
                        Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, 0.18f, len * 0.5f), new Vector3(0.1f, 0.1f, len), c * 0.8f, "Barrel");
                        Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, 0.18f, 0.25f), new Vector3(0.6f, 0.06f, 0.08f), c * 0.7f, "Arms");
                        break;
                    case AttackKind.Splash:
                        Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.1f, 0), new Vector3(0.55f, 0.1f, 0.55f), c, "Base");
                        var arm = Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, 0.35f, 0.1f), new Vector3(0.1f, 0.1f, 0.7f), c * 0.8f, "Arm");
                        arm.transform.localRotation = Quaternion.Euler(-35f, 0, 0);
                        break;
                    case AttackKind.Cone:
                        Visuals.Prim(PrimitiveType.Sphere, model, new Vector3(0, 0.18f, 0), new Vector3(0.45f, 0.35f, 0.45f), c, "Head");
                        var nozzle = Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.18f, 0.3f), new Vector3(0.18f, 0.15f, 0.18f), c * 0.7f, "Nozzle");
                        nozzle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                        break;
                    case AttackKind.Line:
                        Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, 0.15f, 0), new Vector3(0.4f, 0.3f, 0.4f), c, "Base");
                        var barrel = Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.2f, 0.45f), new Vector3(0.22f, 0.4f, 0.22f), c * 0.75f, "Barrel");
                        barrel.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                        muzzleZ = 0.85f;
                        break;
                    case AttackKind.Summon:
                        Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.05f, 0), new Vector3(0.7f, 0.03f, 0.7f), c, "Ring");
                        Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.07f, 0), new Vector3(0.5f, 0.03f, 0.5f), c * 0.6f, "Inner");
                        muzzleZ = 0f;
                        break;
                }

                var elementSocket = new GameObject("ElementSocket").transform;
                elementSocket.SetParent(root.transform, false);
                elementSocket.localPosition = new Vector3(0, 0.32f, -0.1f);
                t.elementSocket = elementSocket;

                var muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(root.transform, false);
                muzzle.localPosition = new Vector3(0, 0.18f, muzzleZ);
                t.muzzle = muzzle;
                return root;
            });

        static ElementData Element(string name, ElementKind kind, float value, float duration, int price, Color color) =>
            MakePrefab<ElementData>(ElementDir, name, () =>
            {
                var root = new GameObject(name);
                var e = root.AddComponent<ElementData>();
                e.displayName = name;
                e.kind = kind;
                e.value = value;
                e.duration = duration;
                e.price = price;
                e.color = color;
                if (kind == ElementKind.Lightning)
                {
                    e.chainRadius = 1.5f;
                    e.chainTargets = 2;
                }
                if (kind == ElementKind.Poison) e.maxStacks = 5;
                Visuals.Prim(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.one * 0.2f, color, "Gem");
                return root;
            });

        // ───────────────────────── 이펙트 ─────────────────────────

        /// <summary>이펙트 프리팹: 루트에 EffectData, 자식 "Model" 아래에 모델. 탄환은 +Z가 진행 방향.</summary>
        static EffectData Effect(string name, System.Action<Transform> buildModel, System.Action<EffectData> extra = null) =>
            MakePrefab<EffectData>(EffectDir, name, () =>
            {
                var root = new GameObject(name);
                var fx = root.AddComponent<EffectData>();
                extra?.Invoke(fx);
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                buildModel(model);
                return root;
            });

        /// <summary>속성석 궤적 파티클이 붙는 소켓을 만든다 (궤적 파티클은 속성석 프리팹에서 지정).</summary>
        public static void PrepareParticleSocket(EffectData fx, Vector3 socketPos)
        {
            if (fx.particleSocket == null)
            {
                var socket = fx.transform.Find("ParticleSocket");
                if (socket == null)
                {
                    socket = new GameObject("ParticleSocket").transform;
                    socket.SetParent(fx.transform, false);
                    socket.localPosition = socketPos;
                }
                fx.particleSocket = socket;
            }
        }

        static void LinkEffects(TurretData turret, EffectData projectile)
        {
            if (turret == null) return;
            bool changed = false;
            if (turret.projectile == null && projectile != null) { turret.projectile = projectile; changed = true; }
            if (changed) SavePrefab(turret);
        }

        static void SavePrefab(Component prefabRootComponent)
        {
            EditorUtility.SetDirty(prefabRootComponent);
            PrefabUtility.SavePrefabAsset(prefabRootComponent.gameObject);
        }

        // ───────────────────────── 적 ─────────────────────────

        static EnemyData Enemy(string name, float hp, float speed, int reward, float attack, int intro, float scale,
            Color color, System.Action<EnemyData> extra = null) =>
            MakePrefab<EnemyData>(EnemyDir, name, () =>
            {
                var root = new GameObject(name);
                var e = root.AddComponent<EnemyData>();
                e.displayName = name;
                e.hp = hp;
                e.speed = speed;
                e.reward = reward;
                e.attack = attack;
                e.introWave = intro;
                e.scale = scale;
                extra?.Invoke(e);

                float s = scale;
                float y = e.HeightOffset;
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                Visuals.Prim(PrimitiveType.Capsule, model, new Vector3(0, s + y, 0), new Vector3(s, s, s), color, "Body");
                Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, s * 1.4f + y, s * 0.45f), Vector3.one * s * 0.3f, Color.black, "Face");
                if (e.flying)
                {
                    Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, s + y, 0), new Vector3(s * 3.2f, 0.05f, s * 0.8f), color * 0.8f, "Wings");
                    Visuals.Prim(PrimitiveType.Cylinder, model, new Vector3(0, 0.02f, 0), new Vector3(s * 1.2f, 0.01f, s * 1.2f), new Color(0.1f, 0.1f, 0.1f), "Shadow");
                }
                if (e.shield != ShieldKind.None)
                    Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, s, s * 0.6f), new Vector3(s * 1.4f, s * 1.4f, 0.06f),
                        e.shield == ShieldKind.Heavy ? new Color(0.35f, 0.45f, 0.9f) : new Color(0.55f, 0.7f, 1f), "Shield");
                if (e.ancientBlessing)
                    Visuals.Prim(PrimitiveType.Sphere, model, new Vector3(0, s * 2.3f, 0), Vector3.one * s * 0.4f, new Color(1f, 0.85f, 0.3f), "Rune");
                if (e.isBoss)
                    Visuals.Prim(PrimitiveType.Cube, model, new Vector3(0, s * 2.1f, 0), new Vector3(s * 0.9f, s * 0.15f, s * 0.9f), new Color(0.85f, 0.7f, 0.2f), "Crown");
                return root;
            });

        // ───────────────────────── 맵 ─────────────────────────

        static MapData Map(string name, Vector2Int[] corners, Vector2Int[] blocked) =>
            MakePrefab<MapData>(MapDir, name, () =>
            {
                var root = new GameObject(name);
                var m = root.AddComponent<MapData>();
                m.displayName = name;
                m.width = 18;
                m.height = 11;
                m.corners = corners;
                m.blocked = blocked;
                return root;
            });

        static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        /// <summary>칸 프리팹: 루트에 TileData, 자식 "Model" 아래에 모델. 원점 = 칸 중앙, y=0 = 칸 윗면.</summary>
        static TileData Tile(string name, System.Action<Transform> buildModel, System.Action<TileData> extra = null) =>
            MakePrefab<TileData>(TileDir, name, () =>
            {
                var root = new GameObject(name);
                var t = root.AddComponent<TileData>();
                extra?.Invoke(t);
                var model = new GameObject("Model").transform;
                model.SetParent(root.transform, false);
                buildModel(model);
                return root;
            });

        /// <summary>칸 바닥판: 윗면이 y=0에 오는 0.98×0.2×0.98 판.</summary>
        static void Slab(Transform parent, Color color) =>
            Visuals.Prim(PrimitiveType.Cube, parent, new Vector3(0, -0.1f, 0), new Vector3(0.98f, 0.2f, 0.98f), color, "Slab");

        // ───────────────────────── 공통 ─────────────────────────

        static T MakePrefab<T>(string dir, string name, System.Func<GameObject> build) where T : Component
        {
            string path = $"{dir}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite)
            {
                skipped++;
                return existing.GetComponent<T>();
            }

            var go = build();
            BakeMaterials(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            created++;
            return prefab.GetComponent<T>();
        }

        /// <summary>런타임용 임시 재질을 색별 재질 에셋으로 바꿔 프리팹에 저장되게 한다.</summary>
        static void BakeMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = MaterialAsset(Visuals.BaseColor(r));
        }

        public static Material MaterialAsset(Color color)
        {
            color.a = 1f;
            string path = $"{MaterialDir}/Color_{ColorUtility.ToHtmlStringRGB(color)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void AddAll<T>(List<T> list, params T[] items) where T : Object
        {
            foreach (var item in items)
                if (item != null && !list.Contains(item))
                    list.Add(item);
        }

        static ContentCatalog LoadOrCreateCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ContentCatalog>(CatalogPath);
            if (catalog != null) return catalog;
            catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            return catalog;
        }

        static void EnsureFolders()
        {
            foreach (var dir in new[] { Root, MaterialDir, Root + "/Parts", BodyDir, TurretDir, ElementDir, EnemyDir, MapDir, EffectDir, TileDir })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                int slash = dir.LastIndexOf('/');
                AssetDatabase.CreateFolder(dir.Substring(0, slash), dir.Substring(slash + 1));
            }
        }

        /// <summary>프로토타입 씬의 GameManager에 카탈로그를 연결한다.</summary>
        static void AssignCatalogToScene(ContentCatalog catalog)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (scene.isDirty)
                {
                    Debug.LogWarning($"[Custom Tower] 현재 씬에 저장하지 않은 변경이 있어 {ScenePath}를 열지 않았습니다. 그 씬의 GameManager에 카탈로그를 직접 넣어 주세요.");
                    return;
                }
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var gm = Object.FindFirstObjectByType<GameManager>();
            if (gm == null || gm.catalog == catalog) return; // 이미 연결돼 있으면 씬을 건드리지 않는다 (저장 안 한 작업을 대신 저장하지 않도록)
            var so = new SerializedObject(gm);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
