using UnityEngine;
using UnityEngine.InputSystem;

namespace CustomTower
{
    /// <summary>
    /// 타워 조립 화면. 3D 무대는 AssemblyStage가 맡고, 여기서는 여닫기와 입력, 패널을 다룬다.
    /// 열려 있는 동안 게임은 멈추고 맵 카메라는 꺼진다.
    /// </summary>
    public partial class GameManager
    {
        AssemblyStage assembly;
        Rect assemblyPanel, assemblyInfo;

        public bool AssemblyOpen => assembly != null;

        /// <summary>편집 중인 슬롯의 조립 화면을 연다. 정비 페이즈와 테스트 모드에서만.</summary>
        public void OpenAssembly()
        {
            if (AssemblyOpen || !(Phase == Phase.Prep || IsTest && Phase == Phase.Combat)) return;
            if (slots[prepSlot] != null) draft = slots[prepSlot].Clone();
            selectedTower = null;
            selectedSlot = -1;
            ResetBuildStage();
            messageTime = 0f; // 맵에서 뜬 알림이 설계 화면을 닫은 뒤 다시 나타나지 않게
            assembly = AssemblyStage.Create(bodies, turrets, elements, Run.IsUnlocked);
            cam.enabled = false;
            cameraController.enabled = false;
            ApplyTimeScale();
            UpdateAssembly(0f);
        }

        public void CloseAssembly()
        {
            if (!AssemblyOpen) return;
            assembly.gameObject.SetActive(false); // Destroy는 프레임 끝에 일어나므로 무대 카메라부터 끈다
            Destroy(assembly.gameObject);
            assembly = null;
            cam.enabled = true;
            cameraController.enabled = true;
            ApplyTimeScale();
        }

        /// <summary>고른 조합에 맞춰 고리를 돌리고 무대를 진행한다.</summary>
        void UpdateAssembly(float dt)
        {
            // 조립한 뒤 다른 부품이나 슬롯을 고르면 다시 고리로
            Blueprint done = assembly.Assembled;
            if (done != null && (done.body != draft.body || done.turret != draft.turret || done.element != draft.element))
                assembly.BackToRings();

            foreach (AssemblyStage.Row row in System.Enum.GetValues(typeof(AssemblyStage.Row)))
                assembly.Select(row, RowSelected(row));

            float left = assemblyPanel.xMax;
            assembly.Tick(dt, Rect.MinMaxRect(left, 10f, Mathf.Max(left + 50f, assemblyInfo.x), bottomBar.y - 10f));
        }

        void HandleAssemblyKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (assembly.State == AssemblyStage.StageState.Rings) CloseAssembly();
                else assembly.BackToRings();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (assembly.State == AssemblyStage.StageState.Rings) assembly.Assemble(draft);
                else if (assembly.State == AssemblyStage.StageState.Done) RegisterDraft();
            }
        }

        /// <summary>조립한 타워를 편집 중인 슬롯에 넣고 화면을 닫는다. 빈 슬롯이 있으면 다음 편집 대상으로 넘어간다.</summary>
        void RegisterDraft()
        {
            if (!SetSlot(prepSlot, draft)) return;
            Toast($"{prepSlot + 1}번 슬롯에 등록했습니다");
            for (int i = 1; i <= ActiveSlots; i++)
            {
                int next = (prepSlot + i) % ActiveSlots;
                if (slots[next] == null)
                {
                    prepSlot = next;
                    break;
                }
            }
            CloseAssembly();
        }

        // ───── 고리 한 줄을 부품 목록에 잇는다 ─────

        Component RowPart(AssemblyStage.Row row, int index)
        {
            switch (row)
            {
                case AssemblyStage.Row.Element: return elements[index];
                case AssemblyStage.Row.Turret: return turrets[index];
                default: return bodies[index];
            }
        }

        int RowLength(AssemblyStage.Row row)
        {
            switch (row)
            {
                case AssemblyStage.Row.Element: return elements.Count;
                case AssemblyStage.Row.Turret: return turrets.Count;
                default: return bodies.Count;
            }
        }

        int RowSelected(AssemblyStage.Row row)
        {
            switch (row)
            {
                case AssemblyStage.Row.Element: return elements.IndexOf(draft.element);
                case AssemblyStage.Row.Turret: return turrets.IndexOf(draft.turret);
                default: return bodies.IndexOf(draft.body);
            }
        }

        void PickPart(AssemblyStage.Row row, int index)
        {
            switch (row)
            {
                case AssemblyStage.Row.Element: draft.element = elements[index]; break;
                case AssemblyStage.Row.Turret: draft.turret = turrets[index]; break;
                default: draft.body = bodies[index]; break;
            }
        }

        /// <summary>옆 부품으로 넘긴다. 잠긴 부품은 건너뛴다.</summary>
        void StepPart(AssemblyStage.Row row, int dir)
        {
            int n = RowLength(row), at = RowSelected(row);
            for (int i = 1; i < n; i++)
            {
                int next = ((at + dir * i) % n + n) % n;
                if (!Run.IsUnlocked(RowPart(row, next))) continue;
                PickPart(row, next);
                return;
            }
        }

        static string PartName(Component part) =>
            part is ElementData e ? e.displayName : part is TurretData t ? t.displayName : ((BodyData)part).displayName;

        // ───── 화면 ─────

        void DrawAssemblyScreen()
        {
            DrawBottomBar();
            DrawAssemblyParts();
            DrawAssemblyInfo();
            if (!AssemblyOpen || assembly.State != AssemblyStage.StageState.Rings) return; // 버튼으로 방금 닫혔을 수 있다
            DrawRingControls();
            HandleRingMouse();
        }

        void DrawAssemblyParts()
        {
            GUILayout.BeginArea(assemblyPanel, GUI.skin.box);
            assemblyScroll = GUILayout.BeginScrollView(assemblyScroll);
            GUILayout.Label($"타워 설계 — {prepSlot + 1}번 슬롯", headerLabel);
            GUILayout.Label("목록이나 고리에서 부품을 고르세요.", wrapLabel);
            // 고리와 같은 순서: 속성석 → 포대 → 몸체
            GUILayout.Space(6);
            DrawElementGrid(draft, null);
            GUILayout.Space(6);
            DrawTurretGrid(draft, null);
            GUILayout.Space(6);
            DrawBodyGrid(draft, null);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawAssemblyInfo()
        {
            AssemblyStage.StageState state = assembly.State;
            GUILayout.BeginArea(assemblyInfo, GUI.skin.box);
            GUILayout.Label(state == AssemblyStage.StageState.Done ? "조립 완료!" : "부품 정보", headerLabel);
            infoScroll = GUILayout.BeginScrollView(infoScroll);
            // 고리와 같은 순서: 속성석 → 포대 → 몸체 → 완성된 타워
            InfoSection("속성석", draft.element.displayName, ElementDetail(draft.element));
            InfoSection("포대", draft.turret.displayName, TurretDetail(draft.turret, draft, false));
            InfoSection("몸체", draft.body.displayName, BodyDetail(draft.body, draft, false));
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("<color=#ffd166>조합된 타워</color>", richLabel);
            DrawBlueprintStats(draft);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.Space(6);

            if (state == AssemblyStage.StageState.Done)
            {
                if (GUILayout.Button($"<b>{prepSlot + 1}번 슬롯에 등록</b>", cardStyle, GUILayout.Height(52))) RegisterDraft();
                if (GUILayout.Button("부품 다시 고르기", GUILayout.Height(28))) assembly.BackToRings();
            }
            else
            {
                bool ready = state == AssemblyStage.StageState.Rings;
                GUI.enabled = ready;
                if (GUILayout.Button(ready ? "<b>조립</b>" : "조립 중…", cardStyle, GUILayout.Height(52))) assembly.Assemble(draft);
                GUI.enabled = true;
            }
            if (GUILayout.Button("닫기", GUILayout.Height(28))) CloseAssembly();
            GUILayout.EndArea();
        }

        Vector2 infoScroll;

        void InfoSection(string kind, string name, string detail)
        {
            // 부품마다 칸을 나눠 구분한다
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"<color=#ffd166>{kind}</color>  <b>{name}</b>", richLabel);
            GUILayout.Label(detail, wrapLabel);
            GUILayout.EndVertical();
            GUILayout.Space(6);
        }

        /// <summary>고리마다 앞면에 부품 이름과 좌우 화살표.</summary>
        void DrawRingControls()
        {
            foreach (AssemblyStage.Row row in System.Enum.GetValues(typeof(AssemblyStage.Row)))
            {
                Vector2 at = assembly.FrontScreenPoint(row, -0.22f);
                float y = Screen.height - at.y;
                var r = new Rect(at.x - 80f, y - 13f, 160f, 26f);
                GUI.color = new Color(0.07f, 0.08f, 0.11f, 0.9f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.82f, 0.3f);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(r, PartName(RowPart(row, RowSelected(row))), ringNameStyle);
                if (GUI.Button(new Rect(r.x - 36f, r.y, 32f, r.height), "◀")) StepPart(row, -1);
                if (GUI.Button(new Rect(r.xMax + 4f, r.y, 32f, r.height), "▶")) StepPart(row, 1);
            }
        }

        /// <summary>고리 위 부품을 직접 클릭하거나 마우스를 올렸을 때. 버튼이 먼저 처리한 클릭은 여기까지 오지 않는다.</summary>
        void HandleRingMouse()
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0) return;
            Vector2 m = e.mousePosition;
            if (assemblyPanel.Contains(m) || assemblyInfo.Contains(m) || bottomBar.Contains(m)) return;
            if (!assembly.Pick(new Vector2(m.x, Screen.height - m.y), out var row, out int index, out bool unlocked)) return;

            if (unlocked) PickPart(row, index); // 잠긴 부품은 어둡게 보이므로 따로 알리지 않는다
            e.Use();
        }
    }
}
