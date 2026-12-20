using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CustomTower
{
    /// <summary>
    /// 프로토타입 전체 흐름.
    /// 무한 모드: 정비 → 웨이브 전투 ×5 (사이에 휴식) → 다음 라운드, 같은 맵에서 끝없이.
    /// 로그라이크: 라운드 = 웨이브 1개, 25라운드. 라운드마다 새 맵·타워 초기화·고정 골드, 통과하면 강화 선택.
    /// 이 컴포넌트 하나만 씬에 두면 맵, 카메라 조작, UI를 런타임에 만든다. UI는 GameManager.UI.cs.
    /// </summary>
    public partial class GameManager : MonoBehaviour
    {
        [Header("콘텐츠")]
        [Tooltip("부품·적·맵 프리팹 목록. 메뉴 Custom Tower > 기본 프리팹 생성으로 만든다")]
        public ContentCatalog catalog;

        public List<BodyData> bodies => catalog.bodies;
        public List<TurretData> turrets => catalog.turrets;
        public List<ElementData> elements => catalog.elements;
        public List<EnemyData> enemyRoster => catalog.enemies;
        public EnemyData boss => catalog.boss;
        public List<MapData> maps => catalog.maps;

        [Header("공통 규칙")]
        public int startGold = 200;
        public int startLife = 20;
        public int maxSlots = 7;
        public float restDuration = 10f;
        [Range(0f, 1f)] public float sellRefund = 0.7f;
        [Range(0f, 1f)] public float swapRefund = 0.7f;
        public float repairFactor = 0.5f;
        public float hpGrowthPerWave = 0.08f;

        [Header("무한 모드")]
        public int wavesPerRound = 5;

        [Header("로그라이크")]
        public int roguelikeRounds = 25;
        public int[] roguelikeBossRounds = { 15, 25 };
        public int roguelikeStartSlots = 2;

        [Header("가디언 (소환고리)")]
        public float guardianHp = 100f;
        public float guardianAttack = 5f;
        public int guardianBlock = 5;

        // ───── 상태 ─────
        public GameMode Mode { get; private set; }
        public Difficulty DifficultyLevel { get; private set; } = Difficulty.Normal;
        public DifficultySettings Diff { get; private set; } = DifficultySettings.For(Difficulty.Normal);
        public RunState Run { get; private set; } = new RunState { allUnlocked = true };
        public GridMap Map => map;
        public int Gold { get; private set; }
        public int Life { get; private set; }
        public int Round { get; private set; } = 1;
        public int WaveInRound { get; private set; }
        public Phase Phase { get; private set; } = Phase.Menu;
        public readonly List<Enemy> Enemies = new List<Enemy>();

        public int WavesThisRound => Mode == GameMode.Infinite ? wavesPerRound : 1;
        public int GlobalWave => Mode == GameMode.Infinite ? (Round - 1) * wavesPerRound + WaveInRound : Round;
        public int ActiveSlots => Mode == GameMode.Roguelike ? Mathf.Min(maxSlots, Run.slots) : maxSlots;
        /// <summary>개발자용 테스트 모드 (GameManager.Test.cs)</summary>
        public bool IsTest => Mode == GameMode.Test;

        readonly List<Tower> towers = new List<Tower>();
        readonly List<Guardian> guardians = new List<Guardian>();
        readonly List<Enemy> scratch = new List<Enemy>();

        Blueprint[] slots;
        Blueprint draft;
        int prepSlot;
        int selectedSlot = -1;
        Tower selectedTower;
        // ───── 건설 단계: ① 몸체 회전(R) → ② 클릭으로 몸체 설치 → ③ 포탑 위치(T)·방향(R) 정하고 클릭으로 확정 ─────
        enum BuildStage { Body, Turret }
        BuildStage buildStage = BuildStage.Body;
        Vector2Int pendingOrigin;      // ②에서 정한 몸체 자리
        int buildBodyRotation;         // 몸체 회전 (90° 단위)
        int buildDirection;            // 포탑 방향 (우뢰포·소환고리)
        Vector2Int buildTurretCell;    // 여러 칸짜리 몸체에서 포대를 올릴 칸
        Vector2Int buildCellSize;
        Transform ghostTurret;

        Blueprint BuildingBlueprint =>
            Phase == Phase.Combat && selectedSlot >= 0 && selectedSlot < slots.Length ? slots[selectedSlot] : null;

        /// <summary>회전을 적용한, 지금 지으려는 몸체의 차지 공간.</summary>
        Vector2Int BuildFootprint(Blueprint bp) => Tower.RotatedSize(bp.body.size, Tower.CanRotate(bp.body) ? buildBodyRotation : 0);

        /// <summary>③ 포탑 단계에서 정할 것이 있는지 (포대 칸 고르기 또는 방향 정하기). 없으면 몸체를 놓자마자 완성.</summary>
        bool NeedsTurretStage(Blueprint bp)
        {
            Vector2Int s = BuildFootprint(bp);
            return s.x * s.y > 1 || Tower.UsesDirection(bp.turret);
        }

        /// <summary>건설 단계를 처음(몸체 회전)으로 되돌린다. 슬롯을 바꾸거나 취소할 때.</summary>
        void ResetBuildStage() => buildStage = BuildStage.Body;

        /// <summary>
        /// 지금 ③ 포탑 단계에서 여러 칸짜리 몸체의 포대 칸을 고르는 중인지. 차지 공간이 바뀌면 포대 칸을 기본값(가운데)으로 되돌린다.
        /// </summary>
        bool BuildingMultiCell(out Vector2Int size)
        {
            size = Vector2Int.one;
            var bp = BuildingBlueprint;
            if (bp == null) return false;
            size = BuildFootprint(bp);
            if (size != buildCellSize)
            {
                buildCellSize = size;
                buildTurretCell = Tower.DefaultCell(size);
            }
            return buildStage == BuildStage.Turret && size.x * size.y > 1;
        }
        float restTimer;
        bool spawning;
        float speed = 1f;
        bool paused;
        List<UpgradeOption> upgradeOptions;
        System.Random rng = new System.Random();

        GridMap map;
        Camera cam;
        CameraController cameraController;
        GameObject ghost;
        Renderer ghostFootprint;
        RangeRing ghostRing;
        Transform ghostArrow;
        RangeRing selectRing;

        string message;
        float messageTime;

        static readonly Color OkColor = new Color(0.3f, 0.85f, 0.4f);
        static readonly Color BadColor = new Color(0.9f, 0.25f, 0.2f);

        // ───────────────────────── 초기화 ─────────────────────────

        void Awake()
        {
            Time.timeScale = 1f;
            string problem = "GameManager에 ContentCatalog가 없습니다. 메뉴 Custom Tower > 기본 프리팹 생성을 실행하세요.";
            if (catalog == null || !catalog.IsValid(out problem))
            {
                Debug.LogError(catalog == null ? problem : $"ContentCatalog 문제: {problem}", this);
                enabled = false;
                return;
            }

            slots = new Blueprint[maxSlots];
            draft = new Blueprint(bodies[0], turrets[0], elements[0]);

            map = new GameObject("Map").AddComponent<GridMap>();
            map.defaultTiles = catalog.tiles;
            map.Build(maps[menuLayout]);

            cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
            }
            cameraController = cam.GetComponent<CameraController>();
            if (cameraController == null) cameraController = cam.gameObject.AddComponent<CameraController>();
            cameraController.SetBounds(map.HalfExtents);

            ghost = new GameObject("BuildGhost");
            ghostFootprint = Visuals.Prim(PrimitiveType.Cube, ghost.transform, Vector3.up * 0.05f,
                new Vector3(1f, 0.1f, 1f), OkColor, "Footprint").GetComponent<Renderer>();
            ghostRing = RangeRing.Create(ghost.transform, Color.white);
            ghostMinRing = RangeRing.Create(ghost.transform, MinRangeColor); // 최소 사거리 (투석기처럼 가까운 적을 못 치는 포대)
            ghostArrow = Visuals.Prim(PrimitiveType.Cube, ghost.transform, Vector3.zero, Vector3.one,
                new Color(0.6f, 0.75f, 1f), "LineArrow").transform;
            ghostTurret = Visuals.Prim(PrimitiveType.Cylinder, ghost.transform, Vector3.zero, new Vector3(0.5f, 0.3f, 0.5f),
                new Color(1f, 0.85f, 0.3f), "TurretMarker").transform;
            // 소환고리: 가디언이 설 칸 (칸 표시 + 적이 오는 쪽을 가리키는 방패 막대)
            ghostSummon = new GameObject("SummonMarker").transform;
            ghostSummon.SetParent(ghost.transform, false);
            ghostSummonTile = Visuals.Prim(PrimitiveType.Cube, ghostSummon, Vector3.up * 0.06f, new Vector3(0.9f, 0.04f, 0.9f),
                OkColor, "Tile").GetComponent<Renderer>();
            Visuals.Prim(PrimitiveType.Capsule, ghostSummon, new Vector3(0, 0.45f, 0), new Vector3(0.35f, 0.4f, 0.35f),
                new Color(0.95f, 0.85f, 0.45f), "Guardian");
            Visuals.Prim(PrimitiveType.Cube, ghostSummon, Vector3.zero, new Vector3(0.5f, 0.45f, 0.06f),
                new Color(0.8f, 0.7f, 0.3f), "Shield");
            ghost.SetActive(false);

            selectSummon = Instantiate(ghostSummon.gameObject).transform;
            selectSummon.name = "SelectedSummonMarker";
            selectSummon.gameObject.SetActive(false);

            selectRing = RangeRing.Create(null, new Color(1f, 0.9f, 0.3f));
            selectRing.gameObject.SetActive(false);
            selectMinRing = RangeRing.Create(null, MinRangeColor);
            selectMinRing.gameObject.SetActive(false);
        }

        /// <summary>메뉴에서 고른 설정으로 새 판을 시작한다.</summary>
        public void StartGame(GameMode mode, Difficulty difficulty, int layoutIndex)
        {
            StopAllCoroutines();
            ClearBoard();
            Mode = mode;
            DifficultyLevel = difficulty;
            Diff = DifficultySettings.For(difficulty);
            Run = new RunState();
            if (mode != GameMode.Roguelike)
            {
                Run.allUnlocked = true;
                Run.slots = maxSlots;
            }
            else
            {
                Run.slots = roguelikeStartSlots;
                // 기획서: 시작할 때 해금된 부품은 목재·석조 기단, 석궁, 무속성
                foreach (var p in catalog.startBodies) if (p != null) Run.unlocked.Add(p);
                foreach (var p in catalog.startTurrets) if (p != null) Run.unlocked.Add(p);
                foreach (var p in catalog.startElements) if (p != null) Run.unlocked.Add(p);
                // 시작 해금이 비어 있으면 목록 첫 부품을 연다
                if (!bodies.Any(Run.IsUnlocked)) Run.unlocked.Add(bodies[0]);
                if (!turrets.Any(Run.IsUnlocked)) Run.unlocked.Add(turrets[0]);
                if (!elements.Any(Run.IsUnlocked)) Run.unlocked.Add(elements[0]);
            }

            Round = 1;
            WaveInRound = 0;
            Life = startLife;
            Gold = startGold + Run.startGoldAdd;
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
            draft = new Blueprint(bodies.First(Run.IsUnlocked), turrets.First(Run.IsUnlocked), elements.First(Run.IsUnlocked));
            slots[0] = draft.Clone();
            prepSlot = 0;
            selectedSlot = -1;
            selectedTower = null;
            paused = false;
            speed = 1f;

            int layout = mode == GameMode.Roguelike ? rng.Next(maps.Count) : Mathf.Clamp(layoutIndex, 0, maps.Count - 1);
            map.Build(maps[layout]);
            UpdateCameraBounds();
            Phase = Phase.Prep;
            if (mode == GameMode.Test)
            {
                BeginTest();
                ApplyTimeScale();
                return;
            }
            ApplyTimeScale();
            Toast(mode == GameMode.Infinite
                ? "조합을 만들어 건설 목록에 등록한 뒤 라운드를 시작하세요"
                : $"로그라이크 시작 — {roguelikeRounds}라운드를 버티세요");
        }

        void UpdateCameraBounds()
        {
            if (cam == null) return;
            var cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.SetBounds(map.HalfExtents);
        }

        void ClearBoard()
        {
            CloseAssembly();
            foreach (var t in towers) if (t != null) Destroy(t.gameObject);
            towers.Clear();
            foreach (var g in guardians) if (g != null) Destroy(g.gameObject);
            guardians.Clear();
            foreach (var e in Enemies) if (e != null) Destroy(e.gameObject);
            Enemies.Clear();
            spawning = false;
            selectedTower = null;
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        void Update()
        {
            if (messageTime > 0f) messageTime -= Time.unscaledDeltaTime;
            ComputeLayout();
            if (AssemblyOpen)
            {
                // 조립 화면: 게임은 멈추고 조립 무대만 움직인다
                HandleAssemblyKeys();
                if (AssemblyOpen) UpdateAssembly(Time.unscaledDeltaTime);
                return;
            }
            HandleKeys();
            HandleMouse();

            switch (Phase)
            {
                case Phase.Combat:
                    if (IsTest) UpdateTest();
                    else if (!spawning && Enemies.Count == 0) OnWaveCleared();
                    break;
                case Phase.Rest:
                    restTimer -= Time.deltaTime;
                    if (restTimer <= 0f) StartNextWave();
                    break;
            }
        }

        bool InGame => Phase == Phase.Prep || Phase == Phase.Combat || Phase == Phase.Rest;

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || !InGame) return;

            if (Phase == Phase.Combat)
                for (int i = 0; i < ActiveSlots && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) SelectSlot(i);

            // R: ① 몸체 단계에서는 몸체 회전, ③ 포탑 단계에서는 포탑 방향 회전
            var building = BuildingBlueprint;
            if (kb.rKey.wasPressedThisFrame && building != null)
            {
                if (buildStage == BuildStage.Body)
                {
                    if (Tower.CanRotate(building.body)) buildBodyRotation = (buildBodyRotation + 1) & 3;
                }
                else if (Tower.UsesDirection(building.turret)) buildDirection = (buildDirection + 1) & 3;
            }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (building != null && buildStage == BuildStage.Turret) ResetBuildStage();
                else
                {
                    selectedSlot = -1;
                    selectedTower = null;
                }
            }
            if (kb.spaceKey.wasPressedThisFrame) SetPaused(!paused);
        }

        void HandleMouse()
        {
            ghost.SetActive(false);
            UpdateSelectRing();

            var mouse = Mouse.current;
            if (mouse == null || !InGame || cam == null) return;

            Vector2 mp = mouse.position.ReadValue();
            bool overUI = IsOverUI(mp);
            Ray ray = cam.ScreenPointToRay(mp);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter)) return;
            Vector3 hit = ray.GetPoint(enter);

            if (Phase == Phase.Combat && selectedSlot >= 0)
            {
                Blueprint bp = slots[selectedSlot];
                if (bp == null)
                {
                    selectedSlot = -1;
                    ResetBuildStage();
                    return;
                }
                if (cameraController != null ? cameraController.RightClicked : mouse.rightButton.wasReleasedThisFrame)
                {
                    // ③ 포탑 단계에서 우클릭: 몸체 단계로 되돌아감. ① 몸체 단계에서 우클릭: 건설 취소
                    if (buildStage == BuildStage.Turret) ResetBuildStage();
                    else selectedSlot = -1;
                    return;
                }

                Vector2Int size = BuildFootprint(bp);
                bool turretStage = buildStage == BuildStage.Turret;
                if (overUI && !turretStage) return;
                // ① 몸체 단계에서는 마우스를 따라다니고, ③ 포탑 단계에서는 정해 둔 자리에 고정
                Vector2Int origin = turretStage
                    ? pendingOrigin
                    : map.WorldToCell(hit - new Vector3((size.x - 1) * 0.5f, 0f, (size.y - 1) * 0.5f));
                bool fits = map.CanPlace(origin, size);
                int price = Price(bp);
                bool afford = Gold >= price;

                // ③ 포탑 단계: 마우스 아래 칸에 포대를 올린다. 몸체 밖이면 몸체 안에서 가장 가까운 칸으로
                if (BuildingMultiCell(out _) && !overUI)
                    buildTurretCell = Tower.ClampCell(map.WorldToCell(hit) - origin, size);
                bool multi = size.x * size.y > 1;
                Vector3 turretOffset = multi ? Tower.CellOffset(buildTurretCell, size) : Vector3.zero;

                ghost.SetActive(true);
                ghost.transform.position = map.FootprintCenter(origin, size);
                ghostFootprint.transform.localScale = new Vector3(size.x * 0.95f, 0.1f, size.y * 0.95f);
                ghostFootprint.sharedMaterial = Visuals.Mat(fits && afford ? OkColor : BadColor);
                ghostTurret.gameObject.SetActive(multi && turretStage);
                ghostTurret.localPosition = turretOffset + Vector3.up * 0.3f;
                bool line = bp.turret.attack == AttackKind.Line;
                bool summon = bp.turret.attack == AttackKind.Summon;
                bool summonOk = true;
                ghostSummon.gameObject.SetActive(summon && turretStage);
                if (summon)
                {
                    Vector2Int cell = Tower.SummonCellFor(origin, size, buildTurretCell, buildDirection);
                    summonOk = map.IsPath(cell);
                    if (turretStage) PlaceSummonMarker(ghostSummon, ghostSummonTile, cell, summonOk);
                }
                bool ring = !line && !summon && !bp.turret.IsGlobalRange;
                ghostRing.gameObject.SetActive(ring);
                ghostRing.transform.localPosition = turretOffset;
                ghostRing.Set(bp.turret.range);
                ghostMinRing.gameObject.SetActive(ring && bp.turret.minRange > 0f);
                ghostMinRing.transform.localPosition = turretOffset;
                ghostMinRing.Set(bp.turret.minRange);
                ghostArrow.gameObject.SetActive(line && turretStage);
                if (line)
                {
                    Vector3 dir = Tower.DirectionVector(buildDirection);
                    ghostArrow.localPosition = turretOffset + dir * bp.turret.range * 0.5f + Vector3.up * 0.1f;
                    ghostArrow.localRotation = Quaternion.LookRotation(dir);
                    ghostArrow.localScale = new Vector3(bp.turret.lineWidth * 2f, 0.04f, bp.turret.range);
                }

                if (mouse.leftButton.wasPressedThisFrame && !overUI)
                {
                    if (!fits) Toast("여기에는 지을 수 없습니다");
                    else if (!afford) Toast("골드가 부족합니다");
                    else if (!turretStage && NeedsTurretStage(bp))
                    {
                        // ② 몸체 자리 확정 → ③ 포탑 단계로
                        pendingOrigin = origin;
                        buildStage = BuildStage.Turret;
                    }
                    else if (!summonOk) Toast("가디언 소환 칸이 길 위에 있어야 합니다 (R 키로 방향 회전)");
                    else
                    {
                        Build(bp, origin);
                        ResetBuildStage();
                    }
                }
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && !overUI)
            {
                selectedTower = map.GetOccupant(map.WorldToCell(hit));
                if (selectedTower != null) swapDraft = selectedTower.bp.Clone();
            }
        }

        Transform ghostSummon, selectSummon;
        Renderer ghostSummonTile;

        /// <summary>
        /// 가디언 소환 칸 표시를 cell에 놓는다 (월드 좌표). 길이면 초록, 아니면 빨강.
        /// 길 위라면 실제 소환처럼 적이 오는 쪽을 바라보게 돌린다.
        /// </summary>
        void PlaceSummonMarker(Transform marker, Renderer tile, Vector2Int cell, bool ok)
        {
            Vector3 pos = map.CellToWorld(cell);
            marker.position = pos;
            marker.rotation = ok ? Quaternion.LookRotation(-map.PathDirectionAt(pos)) : Quaternion.identity;
            if (tile != null) tile.sharedMaterial = Visuals.Mat(ok ? OkColor : BadColor);
            var shield = marker.Find("Shield");
            if (shield != null) shield.localPosition = new Vector3(0f, 0.5f, 0.25f);
        }

        void UpdateSelectRing()
        {
            bool summonSel = selectedTower != null && selectedTower.bp.turret.attack == AttackKind.Summon;
            selectSummon.gameObject.SetActive(summonSel);
            if (summonSel)
            {
                Vector2Int cell = selectedTower.SummonCell;
                PlaceSummonMarker(selectSummon, selectSummon.Find("Tile")?.GetComponent<Renderer>(), cell, map.IsPath(cell));
            }

            bool show = selectedTower != null && !selectedTower.bp.turret.IsGlobalRange &&
                        selectedTower.bp.turret.attack != AttackKind.Line && !summonSel;
            selectRing.gameObject.SetActive(show);
            selectMinRing.gameObject.SetActive(show && selectedTower.bp.turret.minRange > 0f);
            if (!show) return;
            selectRing.transform.position = selectedTower.FirePoint;
            selectRing.Set(selectedTower.bp.turret.range);
            selectMinRing.transform.position = selectedTower.FirePoint;
            selectMinRing.Set(selectedTower.bp.turret.minRange);
        }

        /// <summary>최소 사거리 원 색: 이 안쪽의 적은 공격할 수 없다.</summary>
        static readonly Color MinRangeColor = new Color(1f, 0.35f, 0.3f);
        RangeRing ghostMinRing, selectMinRing;

        // ───────────────────────── 가격 ─────────────────────────

        public int PartPrice(BodyData b) => Run.Price(b.price, PartCategory.Body);
        public int PartPrice(TurretData t) => Run.Price(t.price, PartCategory.Turret);
        public int PartPrice(ElementData e) => Run.Price(e.price, PartCategory.Element);
        public int Price(Blueprint bp) => PartPrice(bp.body) + PartPrice(bp.turret) + PartPrice(bp.element);
        public float FireRate(Blueprint bp) =>
            Mathf.Min(bp.turret.maxFireRate, bp.body.energyPerSecond * Run.energyMul / Mathf.Max(0.01f, bp.turret.energyPerShot));

        public int RepairCost(Tower t)
        {
            float lost = 1f - t.durability / t.MaxDurability;
            return Mathf.CeilToInt(t.paidPrice * lost * repairFactor * (1f - Run.repairDiscount));
        }

        // ───────────────────────── 외부 호출용 (테스트·자동화) ─────────────────────────

        public IReadOnlyList<Blueprint> Slots => slots;
        public IReadOnlyList<Tower> Towers => towers;
        public IReadOnlyList<UpgradeOption> UpgradeOptions => upgradeOptions;

        public bool SetSlot(int index, Blueprint bp)
        {
            if ((Phase != Phase.Prep && !IsTest) || index < 0 || index >= ActiveSlots) return false;
            if (bp != null && !IsUnlocked(bp)) return false;
            slots[index] = bp?.Clone();
            return true;
        }

        public bool TryStartRound()
        {
            if (Phase != Phase.Prep) return false;
            for (int i = 0; i < ActiveSlots; i++)
                if (slots[i] != null)
                {
                    StartNextWave();
                    return true;
                }
            Toast("건설 목록에 조합을 하나 이상 등록하세요");
            return false;
        }

        public bool TryBuild(int slot, Vector2Int origin, int direction = 0, Vector2Int? turretCell = null, int bodyRotation = 0)
        {
            if (Phase != Phase.Combat || slot < 0 || slot >= ActiveSlots || slots[slot] == null) return false;
            Blueprint bp = slots[slot];
            buildBodyRotation = bodyRotation & 3;
            Vector2Int size = BuildFootprint(bp);
            if (Gold < Price(bp) || !map.CanPlace(origin, size)) return false;
            buildDirection = direction & 3;
            buildCellSize = size;
            buildTurretCell = Tower.ClampCell(turretCell ?? Tower.DefaultCell(size), size);
            if (bp.turret.attack == AttackKind.Summon &&
                !map.IsPath(Tower.SummonCellFor(origin, size, buildTurretCell, buildDirection))) return false;
            Build(bp, origin);
            return true;
        }

        public void DebugAddGold(int amount) => Gold += amount;

        /// <summary>골드를 쓴다. 테스트 모드에서는 줄지 않는다. 음수면 환급.</summary>
        void Pay(int amount)
        {
            if (!IsTest) Gold -= amount;
        }

        /// <summary>테스트용: 정비 페이즈에서 원하는 라운드로 건너뛴다.</summary>
        public void DebugJumpToRound(int round)
        {
            if (Phase != Phase.Prep || round < 1) return;
            Round = round;
            WaveInRound = 0;
        }

        bool IsUnlocked(Blueprint bp) =>
            Run.IsUnlocked(bp.body) && Run.IsUnlocked(bp.turret) && Run.IsUnlocked(bp.element);

        // ───────────────────────── 건설 / 판매 / 수리 / 교체 ─────────────────────────

        void SelectSlot(int i)
        {
            if (Phase != Phase.Combat || i >= ActiveSlots) return;
            if (slots[i] == null)
            {
                Toast("빈 슬롯입니다");
                return;
            }
            selectedSlot = selectedSlot == i ? -1 : i;
            selectedTower = null;
            ResetBuildStage();
        }

        void Build(Blueprint bp, Vector2Int origin)
        {
            int price = Price(bp);
            Pay(price);
            Vector2Int size = BuildFootprint(bp);
            int rotation = Tower.CanRotate(bp.body) ? buildBodyRotation : 0;
            var go = new GameObject($"Tower ({bp.Label})");
            go.transform.position = map.FootprintCenter(origin, size);
            var tower = go.AddComponent<Tower>();
            tower.Init(this, bp.Clone(), origin, price, buildDirection, Tower.ClampCell(buildTurretCell, size), rotation);
            map.SetOccupant(origin, size, tower);
            towers.Add(tower);
        }

        public void Sell(Tower tower)
        {
            if (Phase != Phase.Prep && !IsTest) return;
            if (IsTest)
            {
                RemoveTower(tower);
                Toast("철거");
                return;
            }
            int refund = Mathf.FloorToInt(tower.paidPrice * sellRefund);
            Gold += refund;
            RemoveTower(tower);
            Toast($"판매 +{refund}G");
        }

        public bool Repair(Tower tower)
        {
            if (Phase != Phase.Prep && Phase != Phase.Rest && !IsTest) return false;
            int cost = RepairCost(tower);
            if (cost <= 0 || Gold < cost) return false;
            Pay(cost);
            tower.Repair();
            Toast($"수리 −{cost}G");
            return true;
        }

        /// <summary>부품 하나를 바꿀 때의 비용: 새 부품 가격 − 기존 부품 가격의 70%.</summary>
        public int SwapCost(Tower tower, Blueprint next)
        {
            int cost = 0;
            if (next.body != tower.bp.body) cost += PartPrice(next.body) - Mathf.FloorToInt(PartPrice(tower.bp.body) * swapRefund);
            if (next.turret != tower.bp.turret) cost += PartPrice(next.turret) - Mathf.FloorToInt(PartPrice(tower.bp.turret) * swapRefund);
            if (next.element != tower.bp.element) cost += PartPrice(next.element) - Mathf.FloorToInt(PartPrice(tower.bp.element) * swapRefund);
            return cost;
        }

        public string SwapProblem(Tower tower, Blueprint next)
        {
            if (Phase != Phase.Prep && !IsTest) return "부품 교체는 정비 페이즈에만 가능합니다";
            int changed = (next.body != tower.bp.body ? 1 : 0) + (next.turret != tower.bp.turret ? 1 : 0) +
                          (next.element != tower.bp.element ? 1 : 0);
            if (changed == 0) return "바꿀 부품을 고르세요";
            if (changed > 1 && !IsTest) return "한 번에 부품 하나만 바꿀 수 있습니다";
            if (!IsUnlocked(next)) return "잠긴 부품입니다";
            Vector2Int nextSize = Tower.RotatedSize(next.body.size, tower.bodyRotation);
            if (nextSize != tower.Footprint && !map.CanPlace(tower.origin, nextSize, tower))
                return "새 몸체가 들어갈 자리가 없습니다";
            if (Gold < SwapCost(tower, next)) return "골드가 부족합니다";
            return null;
        }

        public bool SwapPart(Tower tower, Blueprint next)
        {
            if (SwapProblem(tower, next) != null) return false;
            int cost = SwapCost(tower, next);
            Pay(cost);
            float ratio = tower.durability / tower.MaxDurability;
            map.SetOccupant(tower.origin, tower.Footprint, null);
            Vector2Int nextSize = Tower.RotatedSize(next.body.size, tower.bodyRotation); // 몸체 회전은 유지
            tower.transform.position = map.FootprintCenter(tower.origin, nextSize);
            tower.SetBlueprint(next.Clone(), ratio);
            map.SetOccupant(tower.origin, tower.Footprint, tower);
            tower.paidPrice = Price(next);
            if (IsTest) Toast($"교체: {next.Label}");
            else Toast(cost >= 0 ? $"부품 교체 −{cost}G" : $"부품 교체 +{-cost}G");
            return true;
        }

        void RemoveTower(Tower tower)
        {
            map.SetOccupant(tower.origin, tower.Footprint, null);
            towers.Remove(tower);
            if (selectedTower == tower) selectedTower = null;
            Destroy(tower.gameObject);
        }

        public void OnTowerDestroyed(Tower tower)
        {
            if (!towers.Contains(tower)) return;
            Toast($"{tower.bp.turret.displayName} 타워가 파괴되었습니다");
            RemoveTower(tower);
        }

        // ───────────────────────── 웨이브 ─────────────────────────

        bool IsBossWave(int globalWave) =>
            Mode == GameMode.Infinite ? globalWave % wavesPerRound == 0 : roguelikeBossRounds.Contains(globalWave);

        public List<SpawnEntry> ComposeWave(int globalWave) =>
            WaveGenerator.Compose(globalWave, IsBossWave(globalWave), enemyRoster, boss);

        void StartNextWave()
        {
            WaveInRound++;
            Phase = Phase.Combat;
            selectedTower = null;
            StartCoroutine(SpawnWave(ComposeWave(GlobalWave)));
        }

        IEnumerator SpawnWave(List<SpawnEntry> entries)
        {
            spawning = true;
            float hpMul = Diff.hpMultiplier * Mathf.Pow(1f + hpGrowthPerWave, GlobalWave - 1);
            foreach (var entry in entries)
            {
                SpawnEnemy(entry.data, hpMul);
                if (entry.data.isBoss) Toast($"보스 {entry.data.displayName} 등장!");
                yield return new WaitForSeconds(entry.delayAfter);
            }
            spawning = false;
        }

        void SpawnEnemy(EnemyData data, float hpMul)
        {
            var go = new GameObject(data.displayName);
            var e = go.AddComponent<Enemy>();
            e.Init(this, data, hpMul, map.Waypoints);
            Enemies.Add(e);
        }

        public void SpawnEnemyAt(EnemyData data, float hpMul, int segment, float progress, Vector3 position)
        {
            var go = new GameObject(data.displayName);
            var e = go.AddComponent<Enemy>();
            e.Init(this, data, hpMul, map.Waypoints, segment, progress, position);
            Enemies.Add(e);
        }

        void OnWaveCleared()
        {
            int bonus = 20 + 5 * GlobalWave + Run.waveBonusAdd;
            Gold += bonus;
            selectedSlot = -1;

            if (Mode == GameMode.Infinite)
            {
                if (WaveInRound >= wavesPerRound)
                {
                    Toast($"라운드 {Round} 클리어! +{bonus}G");
                    Round++;
                    WaveInRound = 0;
                    Phase = Phase.Prep;
                }
                else
                {
                    Toast($"웨이브 {GlobalWave} 클리어! +{bonus}G");
                    Phase = Phase.Rest;
                    restTimer = restDuration;
                }
                return;
            }

            if (Round >= roguelikeRounds)
            {
                Phase = Phase.Victory;
                ApplyTimeScale();
                return;
            }
            upgradeOptions = Run.RollOptions(AllParts(), NeededParts(Round + 1), maxSlots, rng);
            Phase = Phase.Upgrade;
        }

        IEnumerable<Component> AllParts() =>
            bodies.Cast<Component>().Concat(turrets).Concat(elements);

        /// <summary>다음 라운드 적을 막는 데 꼭 필요한데 아직 잠긴 부품.</summary>
        List<Component> NeededParts(int nextWave)
        {
            var needed = new List<Component>();
            var entries = ComposeWave(nextWave);
            if (entries.Any(e => e.data.shield != ShieldKind.None))
            {
                var pierce = elements.FirstOrDefault(e => e.kind == ElementKind.ArmorPierce);
                if (pierce != null && !Run.IsUnlocked(pierce)) needed.Add(pierce);
            }
            if (entries.Any(e => e.data.flying) && !turrets.Any(t => t.canHitAir && Run.IsUnlocked(t)))
            {
                var air = turrets.FirstOrDefault(t => t.airOnly) ?? turrets.FirstOrDefault(t => t.canHitAir);
                if (air != null) needed.Add(air);
            }
            return needed;
        }

        public void ChooseUpgrade(int index)
        {
            if (Phase != Phase.Upgrade || upgradeOptions == null || index < 0 || index >= upgradeOptions.Count) return;
            var option = upgradeOptions[index];
            Run.Apply(option);
            Toast($"강화: {option.title}");
            upgradeOptions = null;

            // 다음 라운드: 새 맵, 타워 초기화, 고정 골드
            ClearBoard();
            Round++;
            WaveInRound = 0;
            Gold = startGold + Run.startGoldAdd;
            int layout = rng.Next(maps.Count);
            if (maps.Count > 1 && maps[layout] == map.Layout)
                layout = (layout + 1) % maps.Count;
            map.Build(maps[layout]);
            UpdateCameraBounds();
            Phase = Phase.Prep;
        }

        void CallNextWaveEarly()
        {
            int bonus = Mathf.FloorToInt(restTimer) * 2;
            Gold += bonus;
            if (bonus > 0) Toast($"조기 호출 +{bonus}G");
            StartNextWave();
        }

        public void OnEnemyKilled(Enemy e)
        {
            if (IsTest) testKills++;
            else Gold += Mathf.RoundToInt(e.data.reward * Run.killRewardMul);
            Enemies.Remove(e);
        }

        public void OnEnemyReachedGoal(Enemy e)
        {
            if (IsTest)
            {
                testLeaks++;
                Enemies.Remove(e);
                return;
            }
            Life = Mathf.Max(0, Life - e.data.lifeDamage);
            Enemies.Remove(e);
            if (Life <= 0) GameOver();
        }

        void GameOver()
        {
            Phase = Phase.GameOver;
            StopAllCoroutines();
            spawning = false;
            selectedSlot = -1;
            ApplyTimeScale();
        }

        // ───────────────────────── 전투 판정 ─────────────────────────

        public bool CanTarget(Enemy e, TurretData t)
        {
            if (e == null || e.IsDead) return false;
            if (e.IsFlying) return t.canHitAir;
            return !t.airOnly;
        }

        /// <summary>사거리 안에서 가장 앞선 적. extraRange만큼 사거리를 넓혀 찾을 수 있다 (조준용).</summary>
        public Enemy FindTarget(Vector3 from, TurretData t, float extraRange = 0f)
        {
            Enemy best = null;
            float bestProgress = -1f;
            foreach (var e in Enemies)
            {
                if (!CanTarget(e, t)) continue;
                if (!t.IsGlobalRange)
                {
                    float d = FlatDistance(from, e.transform.position);
                    if (d < t.minRange || d > t.range + extraRange) continue;
                }
                if (e.Progress > bestProgress)
                {
                    best = e;
                    bestProgress = e.Progress;
                }
            }
            return best;
        }

        public Tower FindNearestTower(Vector3 from, float range)
        {
            Tower best = null;
            float bestD = range;
            foreach (var t in towers)
            {
                if (t == null) continue;
                float d = FlatDistance(from, t.transform.position);
                if (d <= bestD)
                {
                    best = t;
                    bestD = d;
                }
            }
            return best;
        }

        public void EnemyAreaAttack(Enemy source, float radius, float damage)
        {
            Vector3 center = source.transform.position;
            foreach (var t in towers.ToList())
                if (t != null && FlatDistance(center, t.transform.position) <= radius)
                    t.TakeDamage(damage);
            var fx = Visuals.Prim(PrimitiveType.Cylinder, null, center + Vector3.up * 0.05f,
                new Vector3(radius * 2f, 0.02f, radius * 2f), new Color(0.9f, 0.3f, 0.2f), "Quake");
            Destroy(fx, 0.25f);
        }

        public Guardian FindBlocker(Enemy e)
        {
            if (guardians.Count == 0) return null;
            guardians.RemoveAll(g => g == null);
            foreach (var g in guardians)
                if (g != null && g.TryBlock(e)) return g;
            return null;
        }

        public Guardian SummonGuardian(Tower owner, Vector3 point, float progress)
        {
            var go = new GameObject("Guardian");
            go.transform.position = point;
            // 적이 오는 쪽(경로 진행 방향의 반대)을 바라본다
            go.transform.rotation = Quaternion.LookRotation(-map.PathDirectionAt(point));
            var g = go.AddComponent<Guardian>();
            g.Init(this, owner.bp, guardianHp * Run.durabilityMul, guardianAttack * Run.damageMul, guardianBlock, progress);
            guardians.Add(g);
            Visuals.Flash(owner.FirePoint + Vector3.up * 0.8f, point + Vector3.up * 0.5f, new Color(1f, 0.9f, 0.4f), 0.2f);
            return g;
        }

        public void OnGuardianDied(Guardian g) => guardians.Remove(g);

        public List<Enemy> EnemiesSnapshot()
        {
            scratch.Clear();
            scratch.AddRange(Enemies);
            return scratch;
        }

        public void ApplyHit(Enemy e, Tower source, float damage) => ApplyHit(e, source.bp, damage);

        /// <summary>
        /// 모든 공격(탄·폭발·방사·관통·가디언)이 적을 맞힐 때 거치는 곳: 피해, 속성 효과, 속성 피격 이펙트, 번개 연쇄.
        /// </summary>
        public void ApplyHit(Enemy e, Blueprint bp, float damage)
        {
            if (e == null || e.IsDead) return;
            ElementData element = bp.element;
            bool pierce = element.kind == ElementKind.ArmorPierce;
            Vector3 hitAt = e.AimPoint;
            e.Damage(damage, pierce);
            if (!e.IsDead) e.ApplyElement(element, damage);
            SpawnHitEffect(e, element, hitAt);

            // 번개: 맞은 적에게서 가장 가까운 적 하나에게 전격탄이 튀고, 그 적에게서 또 다음 적으로 이어진다
            if (element.kind == ElementKind.Lightning)
                ChainFrom(e, hitAt, element, damage * element.value, new HashSet<Enemy> { e });
        }

        /// <summary>같은 적에게 피격 이펙트가 너무 자주 겹치지 않게 하는 최소 간격 (용두 분사구처럼 빠른 공격용).</summary>
        const float HitEffectInterval = 0.12f;

        /// <summary>같은 속성 피격음을 다시 낼 수 있는 최소 간격(초). 여러 적이 한꺼번에 맞아도 소리가 겹겹이 쌓이지 않게.</summary>
        const float HitSoundInterval = 0.05f;
        readonly Dictionary<ElementData, float> nextHitSoundTime = new Dictionary<ElementData, float>();
        AudioSource sfx;

        /// <summary>속성석의 피격 이펙트와 피격음을 낸다. 속성마다 하나이며 공격 형태와 상관없다.</summary>
        public void SpawnHitEffect(Enemy e, ElementData element, Vector3? at = null)
        {
            if (e == null || element == null) return;
            if (element.hitEffect == null && element.hitSound == null) return;
            if (Time.time < e.nextHitEffectTime) return;
            e.nextHitEffectTime = Time.time + HitEffectInterval;

            if (element.hitEffect != null)
            {
                Vector3 pos = at ?? e.AimPoint;
                var fx = Instantiate(element.hitEffect, pos, element.hitEffect.transform.rotation);
                Destroy(fx, element.hitEffectLifetime);
            }
            PlayHitSound(element);
        }

        void PlayHitSound(ElementData element)
        {
            if (element.hitSound == null) return;
            if (nextHitSoundTime.TryGetValue(element, out float next) && Time.time < next) return;
            nextHitSoundTime[element] = Time.time + HitSoundInterval;
            if (sfx == null)
            {
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0f; // 탑다운 시점이라 거리 감쇠 없이 2D로
            }
            sfx.PlayOneShot(element.hitSound, element.hitSoundVolume);
        }

        /// <summary>
        /// 전격 연쇄 한 단계: from에서 chainRadius 안에 있는, 아직 이 연쇄에 맞지 않은 가장 가까운 적에게 전격탄을 쏜다.
        /// 전격탄이 맞으면 그 적에게서 다시 이 함수가 불린다. 전격탄 수는 chainTargets까지.
        /// </summary>
        public void ChainFrom(Enemy from, Vector3 fromPoint, ElementData element, float damage, HashSet<Enemy> chainHit)
        {
            if (element == null || chainHit == null) return;
            if (chainHit.Count - 1 >= element.chainTargets) return; // 첫 적을 뺀 수 = 이미 쏜 전격탄 수

            Vector3 center = from != null ? from.transform.position : fromPoint;
            Enemy next = null;
            float best = element.chainRadius;
            foreach (var o in Enemies)
            {
                if (o == null || o.IsDead || chainHit.Contains(o)) continue;
                float d = FlatDistance(center, o.transform.position);
                if (d <= best)
                {
                    best = d;
                    next = o;
                }
            }
            if (next == null) return;
            chainHit.Add(next); // 날아가는 동안 다른 전격탄이 같은 적을 노리지 않게 미리 표시
            Projectile.LaunchChain(this, element, fromPoint, next, damage, chainHit);
        }

        public void Explode(Vector3 point, Blueprint bp, float damage)
        {
            float r = bp.turret.splashRadius;
            foreach (var e in EnemiesSnapshot().ToList())
            {
                if (!CanTarget(e, bp.turret)) continue;
                if (FlatDistance(point, e.transform.position) <= r) ApplyHit(e, bp, damage);
            }
            SpawnExplosion(point, bp.element, r, bp.turret.fallsFromSky);
        }

        /// <summary>속성석의 폭발(유성 제단이면 유성) 이펙트를 폭발 반경에 맞춘 크기로 낸다.</summary>
        void SpawnExplosion(Vector3 point, ElementData element, float radius, bool meteor)
        {
            bool useMeteor = meteor && element.meteorEffect != null;
            GameObject prefab = useMeteor ? element.meteorEffect : element.explosionEffect;
            if (prefab == null)
            {
                Color c = element.kind == ElementKind.None ? new Color(1f, 0.8f, 0.4f) : element.color;
                var ball = Visuals.Prim(PrimitiveType.Sphere, null, point, new Vector3(radius * 2f, 0.3f, radius * 2f), c, "Explosion");
                Destroy(ball, 0.15f);
                return;
            }
            // 바닥에 파묻혀 빛이 잘리지 않게 살짝 띄운다
            var fx = Instantiate(prefab, point + Vector3.up * (radius * 0.35f), prefab.transform.rotation);
            fx.transform.localScale *= radius * (useMeteor ? element.meteorScale : element.explosionScale);
            // 파티클은 기본이 부모 크기를 무시하므로 계층 배율을 쓰게 한다
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            Destroy(fx, element.explosionLifetime);
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ───────────────────────── 기타 ─────────────────────────

        void SetPaused(bool value)
        {
            paused = value;
            ApplyTimeScale();
        }

        void SetSpeed(float value)
        {
            speed = value;
            ApplyTimeScale();
        }

        void ApplyTimeScale()
        {
            bool frozen = Phase == Phase.GameOver || Phase == Phase.Victory || paused || AssemblyOpen;
            Time.timeScale = frozen ? 0f : speed;
        }

        void Toast(string text)
        {
            message = text;
            messageTime = 2.5f;
        }

        void RestartToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
