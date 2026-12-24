using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>IMGUI로 만든 프로토타입 화면. 정식 UI가 나오면 교체한다.</summary>
    public partial class GameManager
    {
        int menuLayout;
        GameMode menuMode = GameMode.Infinite;
        Difficulty menuDifficulty = Difficulty.Normal;
        Blueprint swapDraft;

        Font uiFont;
        GUIStyle richLabel, wrapLabel, headerLabel, titleLabel, toastStyle, cardStyle;
        Vector2 assemblyScroll;
        Rect topBar, bottomBar, leftPanel, slotRect, infoRect, actionRect, previewRect;

        void ComputeLayout()
        {
            float w = Screen.width, h = Screen.height;
            topBar = new Rect(0, 0, w, 40);
            bottomBar = new Rect(0, h - 96, w, 96);
            leftPanel = new Rect(10, 50, 450, h - 50 - 106);
            slotRect = new Rect(10, 50, 300, 310);
            assemblyPanel = new Rect(10, 10, Mathf.Min(400f, w * 0.34f), h - 96 - 20);
            assemblyInfo = new Rect(w - 340, 10, 330, h - 96 - 20);
            infoRect = new Rect(w - 300, 50, 290, 230);
            previewRect = new Rect(w - 300, 290, 290, 200);
            actionRect = new Rect(w - 300, h - 96 - 70, 290, 60);
        }

        bool IsOverUI(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            if (topBar.Contains(p) || bottomBar.Contains(p)) return true;
            // 왼쪽: 타워를 골랐으면 부품 교체 패널, 아니면 슬롯 패널
            bool overLeft = (selectedTower != null ? leftPanel : slotRect).Contains(p);
            if (Phase == Phase.Prep && (overLeft || previewRect.Contains(p))) return true;
            if (IsTest && (overLeft || testRect.Contains(p))) return true;
            if (selectedTower != null && infoRect.Contains(p)) return true;
            if ((Phase == Phase.Prep || Phase == Phase.Rest) && actionRect.Contains(p)) return true;
            return false;
        }

        void EnsureStyles()
        {
            if (uiFont == null)
                uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Arial" }, 14);
            GUI.skin.font = uiFont;
            if (richLabel != null) return;
            richLabel = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 14 };
            wrapLabel = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 13 };
            headerLabel = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 16, fontStyle = FontStyle.Bold };
            titleLabel = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            toastStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            cardStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true, richText = true, alignment = TextAnchor.MiddleCenter };
            ringNameStyle = new GUIStyle(richLabel) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            partButton = new GUIStyle(GUI.skin.button) { fontSize = 13, clipping = TextClipping.Clip };
            tipTitle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, richText = true, wordWrap = true };
            tipTitle.normal.textColor = new Color(1f, 0.88f, 0.55f);
            tipBody = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, wordWrap = true };
            tipBody.normal.textColor = new Color(0.92f, 0.92f, 0.92f);

            // 선택된 슬롯용: 배경은 직접 그리므로 투명, 진한 굵은 글씨
            selectedSlotStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            Color dark = new Color(0.12f, 0.08f, 0.02f);
            foreach (var s in new[] { selectedSlotStyle.normal, selectedSlotStyle.hover, selectedSlotStyle.active, selectedSlotStyle.focused })
            {
                s.background = null;
                s.textColor = dark;
            }
        }

        GUIStyle selectedSlotStyle, ringNameStyle;

        void OnGUI()
        {
            // 초기화 전이거나, 플레이 중 스크립트가 다시 컴파일돼 상태가 사라진 경우
            if (slots == null || map == null) return;
            EnsureStyles();
            ComputeLayout();
            if (Event.current.type == EventType.Repaint) hoverTitle = hoverBody = null;

            if (Phase == Phase.Menu)
            {
                DrawMenu();
                return;
            }

            if (AssemblyOpen)
            {
                DrawAssemblyScreen(); // 설계 화면에서는 알림·툴팁 팝업을 띄우지 않는다
                return;
            }

            DrawBars();
            DrawTopBar();
            DrawBottomBar();
            if (IsTest)
            {
                if (selectedTower != null) DrawSwapPanel();
                else DrawSlotPanel();
                DrawTestPanel();
            }
            else if (Phase == Phase.Prep)
            {
                if (selectedTower != null) DrawSwapPanel();
                else DrawSlotPanel();
                DrawWavePreview();
            }
            DrawAction();
            if (selectedTower != null) DrawTowerInfo();

            DrawToast();

            if (Phase == Phase.Upgrade) DrawUpgrade();
            if (Phase == Phase.GameOver) DrawEnd("게임 오버", Mode == GameMode.Infinite
                ? $"라운드 {Round} · 웨이브 {GlobalWave}에서 패배"
                : $"{Round}/{roguelikeRounds} 라운드에서 패배");
            if (Phase == Phase.Victory) DrawEnd("승리!", $"{roguelikeRounds}라운드를 모두 버텼습니다 · 남은 생명력 {Life}");

            DrawPartTooltip(); // 항상 맨 위에
        }

        void DrawToast()
        {
            if (messageTime > 0f && !string.IsNullOrEmpty(message))
                GUI.Box(new Rect(Screen.width * 0.5f - 230, 52, 460, 36), message, toastStyle);
        }

        // ───── 시작 메뉴 ─────

        void DrawMenu()
        {
            var r = new Rect(Screen.width * 0.5f - 260, Screen.height * 0.5f - 230, 520, 460);
            GUILayout.BeginArea(r, GUI.skin.box);
            GUILayout.Space(10);
            GUILayout.Label("Custom Tower", titleLabel);
            GUILayout.Label("프로토타입", new GUIStyle(richLabel) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(14);

            GUILayout.Label("<b>게임 모드</b>", richLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(menuMode == GameMode.Infinite, "무한 모드", GUI.skin.button, GUILayout.Height(30))) menuMode = GameMode.Infinite;
            if (GUILayout.Toggle(menuMode == GameMode.Roguelike, "로그라이크", GUI.skin.button, GUILayout.Height(30))) menuMode = GameMode.Roguelike;
            if (GUILayout.Toggle(menuMode == GameMode.Test, "테스트 (개발자)", GUI.skin.button, GUILayout.Height(30))) menuMode = GameMode.Test;
            GUILayout.EndHorizontal();
            GUILayout.Label(menuMode == GameMode.Infinite
                ? "모든 부품 해금 · 웨이브 5개가 1라운드 · 고른 맵에서 생명력이 다할 때까지"
                : menuMode == GameMode.Test
                ? "골드·생명력 무한 · 언제든 건설·교체·철거 · 적 종류와 수를 골라 소환 · 피해 측정기"
                : $"기본 부품만 해금 · 라운드 = 웨이브 1개 · {roguelikeRounds}라운드 · 라운드마다 새 맵, 타워 초기화, 고정 골드 · 통과할 때마다 강화 선택",
                wrapLabel);

            GUILayout.Space(8);
            GUILayout.Label("<b>난이도</b>", richLabel);
            GUILayout.BeginHorizontal();
            foreach (Difficulty d in System.Enum.GetValues(typeof(Difficulty)))
                if (GUILayout.Toggle(menuDifficulty == d, DifficultySettings.For(d).label, GUI.skin.button, GUILayout.Height(28)))
                    menuDifficulty = d;
            GUILayout.EndHorizontal();
            var ds = DifficultySettings.For(menuDifficulty);
            GUILayout.Label($"적 체력 ×{ds.hpMultiplier} · 원거리 공격 {ds.rangedInterval}초마다 · 방어막 {ds.lightShield * 100:0}%/{ds.heavyShield * 100:0}%", wrapLabel);

            GUILayout.Space(8);
            if (menuMode != GameMode.Roguelike)
            {
                GUILayout.Label("<b>맵</b>", richLabel);
                GUILayout.BeginHorizontal();
                for (int i = 0; i < maps.Count; i++)
                    if (GUILayout.Toggle(menuLayout == i, maps[i].displayName, GUI.skin.button, GUILayout.Height(28)) && menuLayout != i)
                    {
                        menuLayout = i;
                        map.Build(maps[i]);
                    }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("<b>맵</b>  라운드마다 무작위", richLabel);
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("시작", GUILayout.Height(44))) StartGame(menuMode, menuDifficulty, menuLayout);
            GUILayout.Space(6);
            GUILayout.EndArea();
        }

        // ───── 체력·내구도 막대 ─────

        void DrawBars()
        {
            if (Event.current.type != EventType.Repaint || cam == null) return;
            foreach (var e in Enemies)
            {
                if (e == null) continue;
                DrawBar(e.transform.position + Vector3.up * e.BarHeight, e.data.isBoss ? 70f : 32f, e.hp / e.maxHp,
                    new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.9f, 0.3f));
            }
            foreach (var t in towers)
            {
                if (t == null || !t.IsDamaged) continue;
                DrawBar(t.transform.position + Vector3.up * 1.6f, 36f, t.durability / t.MaxDurability,
                    new Color(0.9f, 0.4f, 0.1f), new Color(0.3f, 0.6f, 1f));
            }
            foreach (var g in guardians)
            {
                if (g == null) continue;
                DrawBar(g.transform.position + Vector3.up * 1.2f, 30f, g.hp / g.maxHp,
                    new Color(0.9f, 0.4f, 0.1f), new Color(1f, 0.85f, 0.3f));
            }
            GUI.color = Color.white;
        }

        void DrawBar(Vector3 world, float width, float frac, Color low, Color high)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return;
            var r = new Rect(sp.x - width * 0.5f, Screen.height - sp.y - 3f, width, 5f);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            frac = Mathf.Clamp01(frac);
            r.width *= frac;
            GUI.color = Color.Lerp(low, high, frac);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }

        // ───── 상단·하단 ─────

        string PhaseLabel()
        {
            switch (Phase)
            {
                case Phase.Prep: return "정비 페이즈";
                case Phase.Combat: return "웨이브 전투";
                case Phase.Rest: return $"휴식 {Mathf.CeilToInt(restTimer)}초";
                case Phase.Upgrade: return "강화 선택";
                case Phase.Victory: return "승리";
                default: return "게임 오버";
            }
        }

        void DrawTopBar()
        {
            GUI.Box(topBar, GUIContent.none);
            if (IsTest)
            {
                GUI.Label(new Rect(12, 10, 900, 24),
                    $"<b>골드</b> ∞     <b>생명력</b> ∞     <color=#ffcc66>[테스트 모드]</color>     <color=#aaaaaa>{Diff.label} · {map.Layout.displayName}</color>",
                    richLabel);
            }
            else
            {
                string progress = Mode == GameMode.Infinite
                    ? $"<b>라운드</b> {Round}     <b>웨이브</b> {WaveInRound}/{wavesPerRound}"
                    : $"<b>라운드</b> {Round}/{roguelikeRounds}";
                string mode = Mode == GameMode.Infinite ? "무한" : "로그라이크";
                GUI.Label(new Rect(12, 10, 900, 24),
                    $"<b>골드</b> {Gold}G     <b>생명력</b> {Life}     {progress}     [{PhaseLabel()}]     <color=#aaaaaa>{mode} · {Diff.label}</color>",
                    richLabel);
            }

            if (Phase == Phase.GameOver || Phase == Phase.Victory) return;
            float x = topBar.width - 275;
            if (GUI.Toggle(new Rect(x, 6, 60, 28), speed == 1f && !paused, "1×", GUI.skin.button) && (speed != 1f || paused)) { paused = false; SetSpeed(1f); }
            if (GUI.Toggle(new Rect(x + 64, 6, 60, 28), speed == 2f && !paused, "2×", GUI.skin.button) && (speed != 2f || paused)) { paused = false; SetSpeed(2f); }
            if (GUI.Button(new Rect(x + 128, 6, 138, 28), paused ? "재개 (Space)" : "일시정지 (Space)")) SetPaused(!paused);
        }

        void DrawBottomBar()
        {
            GUI.Box(bottomBar, GUIContent.none);
            float slotW = Mathf.Min(180f, (bottomBar.width - 20f) / maxSlots - 6f);
            for (int i = 0; i < maxSlots; i++)
            {
                var r = new Rect(10 + i * (slotW + 6f), bottomBar.y + 8, slotW, bottomBar.height - 16);
                if (i >= ActiveSlots)
                {
                    GUI.enabled = false;
                    GUI.Button(r, $"[{i + 1}] 잠김");
                    GUI.enabled = true;
                    continue;
                }

                Blueprint bp = slots[i];
                if (bp != null && !bp.IsComplete) bp = slots[i] = null; // 부품 참조가 끊긴 슬롯은 비운다
                string text = bp == null
                    ? $"[{i + 1}] 빈 슬롯"
                    : $"[{i + 1}] {bp.body.displayName}\n{bp.turret.displayName} · {bp.element.displayName}\n{Price(bp)}G";

                Color old = GUI.backgroundColor;
                bool highlighted = AssemblyOpen ? i == prepSlot
                    : IsTest
                    ? (selectedSlot >= 0 ? i == selectedSlot : i == prepSlot && selectedTower == null)
                    : Phase == Phase.Combat ? i == selectedSlot : Phase == Phase.Prep && i == prepSlot && selectedTower == null;
                bool clicked;
                if (highlighted)
                {
                    // 선택된 슬롯: 밝은 금색 바탕 + 은은하게 깜빡이는 흰 테두리 + 진한 글씨
                    float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
                    Color oldColor = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, pulse);
                    GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 0.82f, 0.2f);
                    GUI.DrawTexture(r, Texture2D.whiteTexture);
                    GUI.color = oldColor;
                    clicked = GUI.Button(r, text, selectedSlotStyle);
                }
                else
                {
                    if (bp != null && Phase == Phase.Combat && Gold < Price(bp)) GUI.backgroundColor = new Color(0.5f, 0.5f, 0.5f);
                    clicked = GUI.Button(r, text);
                }

                if (clicked)
                {
                    if (AssemblyOpen)
                    {
                        // 조립 화면: 편집할 슬롯을 바꾸고, 조합이 있으면 불러온다
                        prepSlot = i;
                        if (bp != null) draft = bp.Clone();
                    }
                    else if (IsTest)
                    {
                        // 테스트: 클릭한 슬롯을 편집 대상으로 열고, 조합이 있으면 바로 건설 선택
                        prepSlot = i;
                        selectedTower = null;
                        if (bp != null)
                        {
                            draft = bp.Clone();
                            SelectSlot(i);
                        }
                        else selectedSlot = -1;
                    }
                    else if (Phase == Phase.Combat) SelectSlot(i);
                    else if (Phase == Phase.Prep)
                    {
                        prepSlot = i;
                        selectedTower = null;
                        if (bp != null) draft = bp.Clone();
                    }
                    else Toast("건설 목록은 정비 페이즈에만 수정할 수 있습니다");
                }
                GUI.backgroundColor = old;
            }

            if (Phase == Phase.Combat && !AssemblyOpen)
            {
                var b = BuildingBlueprint;
                string hint;
                if (b == null)
                    hint = IsTest
                        ? "왼쪽 '타워 설계'로 슬롯에 등록 → 슬롯 선택 → 빈 타일 클릭으로 건설 · 타워를 클릭하면 부품 교체·철거"
                        : "숫자키 또는 슬롯 클릭으로 조합 선택 → 빈 타일 클릭으로 건설";
                else if (buildStage == BuildStage.Body)
                {
                    // ① 몸체 회전 → ② 몸체 설치
                    hint = "<b>① 몸체</b>  " + (Tower.CanRotate(b.body) ? "R 키로 몸체 회전 · " : "") + "빈 타일 클릭으로 몸체 설치 · 우클릭 취소";
                    if (NeedsTurretStage(b)) hint += "  <color=#aaaaaa>(다음: 포탑 설정)</color>";
                }
                else
                {
                    // ③ 포탑 위치·방향 → 클릭으로 확정
                    hint = "<b>② 포탑</b>  ";
                    if (BuildingMultiCell(out _)) hint += "마우스로 포대 위치 지정 · ";
                    if (b.turret.attack == AttackKind.Line) hint += "R 키로 공격 방향 회전 · ";
                    if (b.turret.attack == AttackKind.Summon) hint += "R 키로 가디언 소환 칸 회전 (길 위여야 함) · ";
                    hint += "클릭으로 건설 확정 · 우클릭으로 몸체 다시 놓기";
                }
                GUI.Label(new Rect(10, bottomBar.y - 24, 1100, 22), hint, richLabel);
            }
        }

        // ───── 조립 패널 ─────

        // 마우스를 올린 부품의 세부 스펙 (OnGUI 마지막에 팝업으로 그린다)
        string hoverTitle, hoverBody;
        GUIStyle partButton, tipTitle, tipBody;
        const int PartColumns = 3;
        const string LockedNote = "\n<color=#ff9966>잠긴 부품 — 로그라이크 강화로 해금</color>";

        /// <summary>부품 이름만 격자로 보여 주고, 세부 스펙은 마우스를 올리면 팝업으로 보여 준다.</summary>
        /// <param name="swapTarget">부품 교체 중이면 그 타워 (팝업에 교체 비용을 덧붙인다)</param>
        void DrawPartLists(Blueprint target, Tower swapTarget = null)
        {
            DrawBodyGrid(target, swapTarget);
            GUILayout.Space(6);
            DrawTurretGrid(target, swapTarget);
            GUILayout.Space(6);
            DrawElementGrid(target, swapTarget);
        }

        void DrawBodyGrid(Blueprint target, Tower swapTarget) =>
            DrawPartGrid("몸체", bodies, p => target.body == p, p => target.body = p, p => p.displayName,
                p => BodyDetail(p, target),
                p => swapTarget != null ? SwapLine(swapTarget, new Blueprint(p, swapTarget.bp.turret, swapTarget.bp.element)) : null);

        void DrawTurretGrid(Blueprint target, Tower swapTarget) =>
            DrawPartGrid("포대", turrets, p => target.turret == p, p => target.turret = p, p => p.displayName,
                p => TurretDetail(p, target),
                p => swapTarget != null ? SwapLine(swapTarget, new Blueprint(swapTarget.bp.body, p, swapTarget.bp.element)) : null);

        void DrawElementGrid(Blueprint target, Tower swapTarget) =>
            DrawPartGrid("속성석", elements, p => target.element == p, p => target.element = p, p => p.displayName,
                p => ElementDetail(p),
                p => swapTarget != null ? SwapLine(swapTarget, new Blueprint(swapTarget.bp.body, swapTarget.bp.turret, p)) : null);

        void DrawPartGrid<T>(string header, IList<T> parts, System.Func<T, bool> isSelected, System.Action<T> pick,
            System.Func<T, string> name, System.Func<T, string> detail, System.Func<T, string> extra) where T : Component
        {
            GUILayout.Label($"<b>{header}</b>", richLabel);
            float width = ((AssemblyOpen ? assemblyPanel.width : leftPanel.width) - 52f) / PartColumns;
            for (int i = 0; i < parts.Count; i += PartColumns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + PartColumns, parts.Count); j++)
                {
                    T p = parts[j];
                    bool unlocked = Run.IsUnlocked(p);
                    bool selected = isSelected(p);
                    GUI.enabled = unlocked;
                    bool on = GUILayout.Toggle(selected, unlocked ? name(p) : "[잠김] " + name(p), partButton,
                        GUILayout.Width(width), GUILayout.Height(32));
                    GUI.enabled = true;
                    if (on && !selected && unlocked) pick(p);

                    if (Event.current.type == EventType.Repaint &&
                        GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                    {
                        hoverTitle = name(p);
                        string body = detail(p);
                        string more = extra(p);
                        if (!string.IsNullOrEmpty(more)) body += "\n" + more;
                        if (!unlocked) body += LockedNote;
                        hoverBody = body;
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        /// <param name="hint">다른 부품과 맞췄을 때의 실제 연사를 덧붙일지 (설계 화면은 조합 스펙에 따로 보여 준다)</param>
        string BodyDetail(BodyData b, Blueprint target, bool hint = true)
        {
            string rate = $"{Mathf.Min(target.turret.maxFireRate, b.energyPerSecond * Run.energyMul / Mathf.Max(0.01f, target.turret.energyPerShot)):0.##}";
            return $"차지 공간  {b.size.x}×{b.size.y}{(Tower.CanRotate(b) ? " (건설할 때 R로 회전)" : "")}\n" +
                   $"내구도  {b.durability * Run.durabilityMul:0}\n" +
                   $"에너지 공급  {b.energyPerSecond * Run.energyMul:0.#}/초\n" +
                   $"가격  {PartPrice(b)}G" + (!hint ? "" : "\n" +
                   $"<color=#aaaaaa>지금 포대({target.turret.displayName})를 올리면 실제 연사 {rate}/초</color>");
        }

        string TurretDetail(TurretData t, Blueprint target, bool hint = true)
        {
            string kind = t.attack == AttackKind.Splash ? $"착탄 폭발 (반경 {t.splashRadius})"
                : t.attack == AttackKind.Cone ? $"전방 부채꼴 지속 방사 ({t.coneAngle}°)"
                : t.attack == AttackKind.Line ? "고정 방향 일직선 관통 (건설할 때 R로 방향)"
                : t.attack == AttackKind.Summon ? $"인접한 길 칸에 가디언 소환 (건설할 때 R로 방향) · 체력 {guardianHp} · 저지한 적 최대 {guardianBlock}마리를 동시에 공격 {guardianAttack}/초 · 속성석 효과 적용"
                : "단일 대상";
            string air = t.airOnly ? "공중 적만" : t.canHitAir ? "지상·공중" : "지상만";
            float rate = Mathf.Min(t.maxFireRate, target.body.energyPerSecond * Run.energyMul / Mathf.Max(0.01f, t.energyPerShot));
            return $"공격 방식  {kind}\n" +
                   $"피해  {t.damage * Run.damageMul:0.#}\n" +
                   $"사거리  {t.RangeText}\n" +
                   $"공격 대상  {air}\n" +
                   $"발당 에너지  {t.energyPerShot}\n" +
                   $"최대 연사  {t.maxFireRate}/초\n" +
                   $"가격  {PartPrice(t)}G" + (!hint ? "" : "\n" +
                   $"<color=#aaaaaa>지금 몸체({target.body.displayName})에 올리면 실제 연사 {rate:0.##}/초</color>");
        }

        string ElementDetail(ElementData e) =>
            $"효과  {e.Describe()}\n" +
            $"가격  {PartPrice(e)}G";

        string SwapLine(Tower tower, Blueprint next)
        {
            if (next.body == tower.bp.body && next.turret == tower.bp.turret && next.element == tower.bp.element)
                return "<color=#aaaaaa>현재 장착 중</color>";
            int cost = SwapCost(tower, next);
            return cost >= 0 ? $"<color=#ffdd88>교체 비용  {cost}G</color>" : $"<color=#88ff99>교체 시 환급  {-cost}G</color>";
        }

        /// <summary>마우스 옆에 세부 스펙 팝업을 그린다. 화면 밖으로 나가지 않게 위치를 조정한다.</summary>
        void DrawPartTooltip()
        {
            if (string.IsNullOrEmpty(hoverTitle) || Event.current.type != EventType.Repaint) return;
            const float width = 300f, pad = 10f;
            var titleContent = new GUIContent(hoverTitle);
            var bodyContent = new GUIContent(hoverBody);
            float titleH = tipTitle.CalcHeight(titleContent, width - pad * 2);
            float bodyH = tipBody.CalcHeight(bodyContent, width - pad * 2);
            float height = titleH + bodyH + pad * 2 + 4f;

            Vector2 m = Event.current.mousePosition;
            float x = m.x + 18f, y = m.y + 14f;
            if (x + width > Screen.width - 4f) x = m.x - width - 12f;
            if (y + height > Screen.height - 4f) y = Screen.height - height - 4f;
            var rect = new Rect(x, y, width, height);

            GUI.color = new Color(0.07f, 0.08f, 0.11f, 0.96f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.4f, 0.9f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + pad, y + pad, width - pad * 2, titleH), titleContent, tipTitle);
            GUI.Label(new Rect(x + pad, y + pad + titleH + 4f, width - pad * 2, bodyH), bodyContent, tipBody);
        }

        /// <summary>편집 중인 슬롯의 조합과, 조립 화면(GameManager.Assembly.cs)을 여는 버튼.</summary>
        void DrawSlotPanel()
        {
            Blueprint bp = slots[prepSlot];
            GUILayout.BeginArea(slotRect, GUI.skin.box);
            GUILayout.Label($"{prepSlot + 1}번 슬롯", headerLabel);
            if (bp != null)
            {
                GUILayout.Label(bp.Label, wrapLabel);
                DrawBlueprintStats(bp);
            }
            else GUILayout.Label("비어 있습니다. 부품을 골라 타워를 조립하세요.", wrapLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("<b>타워 설계</b>", cardStyle, GUILayout.Height(46))) OpenAssembly();
            GUI.enabled = bp != null;
            if (GUILayout.Button("슬롯 비우기", GUILayout.Height(26))) SetSlot(prepSlot, null);
            GUI.enabled = true;
            GUILayout.EndArea();
        }

        void DrawBlueprintStats(Blueprint bp)
        {
            float rate = FireRate(bp);
            GUILayout.Label($"<b>가격</b> {Price(bp)}G     <b>사거리</b> {bp.turret.RangeText}", richLabel);
            GUILayout.Label($"<b>실제 연사</b> {rate:0.##}/초", richLabel);
            if (bp.turret.attack != AttackKind.Summon)
                GUILayout.Label($"<b>예상 초당 피해</b> {bp.turret.damage * Run.damageMul * rate:0.#} (속성 효과 제외)", richLabel);
            if (rate < bp.turret.maxFireRate - 0.001f)
                GUILayout.Label("<color=#ffcc66>몸체 에너지가 부족해 최대 연사보다 느리게 쏩니다</color>", wrapLabel);
        }

        void DrawSwapPanel()
        {
            Tower t = selectedTower;
            if (swapDraft == null) swapDraft = t.bp.Clone();

            GUILayout.BeginArea(leftPanel, GUI.skin.box);
            assemblyScroll = GUILayout.BeginScrollView(assemblyScroll);
            GUILayout.Label("부품 교체", headerLabel);
            GUILayout.Label(IsTest
                ? "테스트 모드: 여러 부품을 한꺼번에, 무료로 바꿀 수 있습니다."
                : "한 번에 부품 하나만 바꿀 수 있습니다. 비용 = 새 부품 가격 − 기존 부품 가격의 70%.", wrapLabel);
            GUILayout.Space(6);
            DrawPartLists(swapDraft, t);

            GUILayout.Space(8);
            string problem = SwapProblem(t, swapDraft);
            int cost = SwapCost(t, swapDraft);
            GUILayout.Label($"교체 후: {swapDraft.Label}", wrapLabel);
            if (!IsTest) GUILayout.Label(cost >= 0 ? $"<b>비용</b> {cost}G" : $"<b>환급</b> {-cost}G", richLabel);
            if (problem != null) GUILayout.Label($"<color=#ffcc66>{problem}</color>", wrapLabel);
            GUI.enabled = problem == null;
            if (GUILayout.Button("교체", GUILayout.Height(30)) && SwapPart(t, swapDraft)) swapDraft = t.bp.Clone();
            GUI.enabled = true;
            if (GUILayout.Button("되돌리기", GUILayout.Height(26))) swapDraft = t.bp.Clone();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // ───── 오른쪽 패널 ─────

        void DrawWavePreview()
        {
            GUILayout.BeginArea(previewRect, GUI.skin.box);
            GUILayout.Label(Mode == GameMode.Infinite ? "다음 라운드 적 정보" : $"라운드 {Round} 적 정보", headerLabel);
            GUILayout.Label($"맵: {map.Layout.displayName}", richLabel);
            // 무한 모드는 다음 라운드의 첫 웨이브부터, 로그라이크는 라운드 번호가 곧 웨이브 번호
            int first = Mode == GameMode.Infinite ? GlobalWave + 1 : Round;
            for (int w = first; w < first + WavesThisRound; w++)
                GUILayout.Label($"<b>웨이브 {w}</b>  {WaveGenerator.Summarize(ComposeWave(w))}", wrapLabel);
            GUILayout.EndArea();
        }

        void DrawAction()
        {
            if (Phase == Phase.Prep)
            {
                GUI.Box(actionRect, GUIContent.none);
                string label = Mode == GameMode.Infinite
                    ? $"라운드 {Round} 시작 (웨이브 {GlobalWave + 1}~{GlobalWave + wavesPerRound})"
                    : $"라운드 {Round} 시작";
                if (GUI.Button(new Rect(actionRect.x + 8, actionRect.y + 8, actionRect.width - 16, actionRect.height - 16), label))
                    TryStartRound();
            }
            else if (Phase == Phase.Rest)
            {
                GUI.Box(actionRect, GUIContent.none);
                int bonus = Mathf.FloorToInt(restTimer) * 2;
                if (GUI.Button(new Rect(actionRect.x + 8, actionRect.y + 8, actionRect.width - 16, actionRect.height - 16),
                        $"다음 웨이브 바로 호출 (+{bonus}G)"))
                    CallNextWaveEarly();
            }
        }

        void DrawTowerInfo()
        {
            Tower t = selectedTower;
            Blueprint bp = t.bp;
            GUILayout.BeginArea(infoRect, GUI.skin.box);
            GUILayout.Label("선택한 타워", headerLabel);
            GUILayout.Label(bp.Label, wrapLabel);
            GUILayout.Label($"내구도 {t.durability:0}/{t.MaxDurability:0}", richLabel);
            GUILayout.Label($"실제 연사 {t.FireRate:0.##}/초 · 사거리 {bp.turret.RangeText}", richLabel);
            GUILayout.Label($"에너지 {t.energy:0.#} / 발당 {bp.turret.energyPerShot}", richLabel);

            int repair = RepairCost(t);
            bool canRepair = (Phase == Phase.Prep || Phase == Phase.Rest || IsTest) && repair > 0;
            GUI.enabled = canRepair && Gold >= repair;
            if (GUILayout.Button(repair > 0 ? (IsTest ? "수리" : $"수리 (−{repair}G)") : "수리 (손상 없음)")) Repair(t);
            GUI.enabled = true;

            GUILayout.BeginHorizontal();
            if (IsTest)
            {
                if (GUILayout.Button("철거")) Sell(t);
            }
            else if (Phase == Phase.Prep)
            {
                if (GUILayout.Button($"판매 (+{Mathf.FloorToInt(t.paidPrice * sellRefund)}G)")) Sell(t);
            }
            else
            {
                GUILayout.Label(Phase == Phase.Rest ? "판매·교체는 정비 페이즈에만" : "수리는 휴식·정비 때만", wrapLabel);
            }
            if (GUILayout.Button("닫기", GUILayout.Width(60))) selectedTower = null;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ───── 강화 선택 · 결과 ─────

        void DrawUpgrade()
        {
            if (upgradeOptions == null) return;
            float cardW = 280f, cardH = 170f, gap = 20f;
            float total = upgradeOptions.Count * cardW + (upgradeOptions.Count - 1) * gap;
            float x0 = Screen.width * 0.5f - total * 0.5f;
            float y0 = Screen.height * 0.5f - cardH * 0.5f;

            GUI.Box(new Rect(x0 - 20, y0 - 70, total + 40, cardH + 100), GUIContent.none);
            GUI.Label(new Rect(x0, y0 - 60, total, 40), $"라운드 {Round} 통과! 강화를 하나 고르세요", titleLabel);
            for (int i = 0; i < upgradeOptions.Count; i++)
            {
                var o = upgradeOptions[i];
                var r = new Rect(x0 + i * (cardW + gap), y0, cardW, cardH);
                if (GUI.Button(r, $"<size=12><color=#aaaaaa>{o.group}</color></size>\n<b>{o.title}</b>\n\n<size=13>{o.description}</size>", cardStyle))
                {
                    ChooseUpgrade(i);
                    return;
                }
            }
        }

        void DrawEnd(string title, string detail)
        {
            var r = new Rect(Screen.width * 0.5f - 200, Screen.height * 0.5f - 90, 400, 180);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(r.x + 20, r.y + 16, r.width - 40, 40), title, titleLabel);
            GUI.Label(new Rect(r.x + 20, r.y + 64, r.width - 40, 30), detail, new GUIStyle(richLabel) { alignment = TextAnchor.MiddleCenter });
            if (GUI.Button(new Rect(r.x + 20, r.y + 116, r.width - 40, 44), "메뉴로")) RestartToMenu();
        }
    }
}
