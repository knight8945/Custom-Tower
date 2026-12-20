using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CustomTower
{
    /// <summary>
    /// 타워 조립 화면의 3D 무대. 가로로 눕힌 슬롯머신처럼 위에서부터 속성석 · 포대 · 몸체 고리가 있고,
    /// 고른 부품이 카메라 앞으로 오도록 고리가 돈다. 조립하면 세 부품이 가운데로 모여 완성된 타워가 된다.
    /// 맵과 떨어진 곳에 전용 카메라와 함께 만들며, 게임이 멈춰 있어도 움직이도록 시간은 밖에서 받는다 (Tick).
    /// </summary>
    public class AssemblyStage : MonoBehaviour
    {
        public enum Row { Element, Turret, Body }
        public enum StageState { Rings, Merging, Done }

        const int RowCount = 3;
        const float RowGap = 1.55f;      // 고리 사이 높이
        const float ItemSize = 1f;       // 고리 위 부품의 기준 크기
        const float BandHalf = 0.5f;     // 고리 띠 너비의 절반
        const float ViewYaw = -35f;      // 부품을 비스듬히 보여 주는 각도
        const float Stiffness = 70f, Damping = 12f; // 고리 스프링 (살짝 지나쳤다 돌아온다)
        const float ShrinkTime = 0.45f, GatherTime = 0.5f, LandTime = 0.25f, LandGap = 0.2f, MergeTime = 1.5f;
        const float SpinSpeed = 28f;     // 완성된 타워가 도는 속도 (도/초)
        static readonly Vector3 StagePosition = new Vector3(1000f, 0f, 0f);
        static readonly Color BackColor = new Color(0.055f, 0.06f, 0.09f);
        static readonly Color BandColor = new Color(0.2f, 0.21f, 0.27f);
        static readonly Color StudColor = new Color(0.85f, 0.65f, 0.25f);

        class Item
        {
            public Transform holder;   // 고리 위의 자리
            public Transform model;    // 부품 모델 (holder 안에서 크기를 맞춘다)
            public bool unlocked;
        }

        class Ring
        {
            public readonly List<Item> items = new List<Item>();
            public Transform root, band;
            public float angle, velocity, target;
            public int selected = -1;
            public float Step => 360f / Mathf.Max(1, items.Count);
        }

        class Piece
        {
            public Transform t;
            public Vector3 fromPos, gatheredPos, pos;   // 고리 앞 → 가운데 축에 떠 있는 자리 → 얹힌 자리
            public Quaternion fromRot, rot;
            public Vector3 fromScale, scale;
            public float landAt;
        }

        readonly Ring[] rings = new Ring[RowCount];
        readonly List<Piece> pieces = new List<Piece>();
        Camera cam;
        Light flashLight;
        Transform tower, pedestal, flash;
        Material flashMat;
        Mesh bandMesh;
        float radius, mergeClock, towerYaw, towerBaseY, towerScale;
        Color flashColor;

        public StageState State { get; private set; } = StageState.Rings;
        /// <summary>합쳐 놓은 조합 (고리 상태면 null).</summary>
        public Blueprint Assembled { get; private set; }

        // ───────────────────────── 만들기 ─────────────────────────

        public static AssemblyStage Create(IList<BodyData> bodies, IList<TurretData> turrets, IList<ElementData> elements,
            Func<Component, bool> isUnlocked)
        {
            var go = new GameObject("AssemblyStage");
            go.transform.position = StagePosition;
            var stage = go.AddComponent<AssemblyStage>();
            stage.Build(bodies, turrets, elements, isUnlocked);
            return stage;
        }

        void Build(IList<BodyData> bodies, IList<TurretData> turrets, IList<ElementData> elements, Func<Component, bool> isUnlocked)
        {
            // 부품이 가장 많은 고리에서도 옆 부품과 겹치지 않는 반지름을 모든 고리가 같이 쓴다
            int most = Mathf.Max(bodies.Count, turrets.Count, elements.Count);
            radius = most > 1 ? Mathf.Max(1.8f, ItemSize * 1.25f / (2f * Mathf.Sin(Mathf.PI / most))) : 1.8f;
            bandMesh = BuildBandMesh(radius - BandHalf, radius + BandHalf, 0.09f);

            AddRing(Row.Element, elements, isUnlocked);
            AddRing(Row.Turret, turrets, isUnlocked);
            AddRing(Row.Body, bodies, isUnlocked);

            cam = new GameObject("AssemblyCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackColor;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            cam.depth = 10f;

            flashLight = new GameObject("FlashLight").AddComponent<Light>();
            flashLight.transform.SetParent(transform, false);
            flashLight.transform.localPosition = new Vector3(0f, RowGap * 2f, -3.6f);
            flashLight.type = LightType.Point;
            flashLight.range = 12f;
            flashLight.intensity = 0f;
        }

        void AddRing<T>(Row row, IList<T> parts, Func<Component, bool> isUnlocked) where T : Component
        {
            var ring = rings[(int)row] = new Ring();
            ring.root = new GameObject(row + "Ring").transform;
            ring.root.SetParent(transform, false);
            ring.root.localPosition = Vector3.up * RowY(row);

            ring.band = new GameObject("Band").transform;
            ring.band.SetParent(ring.root, false);
            ring.band.gameObject.AddComponent<MeshFilter>().sharedMesh = bandMesh;
            var bandRenderer = ring.band.gameObject.AddComponent<MeshRenderer>();
            bandRenderer.sharedMaterial = Visuals.Mat(BandColor);
            bandRenderer.shadowCastingMode = ShadowCastingMode.Off; // 아래 고리의 부품에 그림자가 지지 않게

            float step = 360f / parts.Count;
            for (int i = 0; i < parts.Count; i++)
            {
                var item = new Item { unlocked = isUnlocked(parts[i]) };
                item.holder = new GameObject(parts[i].name).transform;
                item.holder.SetParent(ring.root, false);
                item.model = Visuals.SpawnModel(parts[i], item.holder).transform;
                PrepareForStage(item.model);
                FitToHolder(item);
                if (!item.unlocked) Darken(item.model);
                ring.items.Add(item);

                // 고리가 도는 것이 보이도록 부품 사이마다 금색 장식을 단다
                float a = (i + 0.5f) * step * Mathf.Deg2Rad;
                Visuals.Prim(PrimitiveType.Cube, ring.band,
                    new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * (radius + BandHalf) + Vector3.down * 0.045f,
                    new Vector3(0.14f, 0.12f, 0.14f), StudColor, "Stud");
            }
        }

        static float RowY(Row row) => (RowCount - 1 - (int)row) * RowGap;

        /// <summary>게임이 멈춰 있어도(timeScale 0) 파티클이 움직이고, 모델 크기를 따라가게 한다.</summary>
        static void PrepareForStage(Transform model)
        {
            foreach (var ps in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.useUnscaledTime = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local; // 고리가 돌아도 불꽃이 뒤처지지 않게
            }
        }

        /// <summary>크기가 제각각인 부품을 같은 크기로 맞추고, 바닥 한가운데가 holder 원점에 오게 한다.</summary>
        static void FitToHolder(Item item)
        {
            Bounds b = ModelBounds(item.model);
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
            Vector3 bottom = item.model.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            item.model.localScale *= ItemSize / size;
            item.model.localPosition = -(item.model.localRotation * Vector3.Scale(bottom, item.model.localScale));
        }

        static Bounds ModelBounds(Transform model)
        {
            bool any = false;
            var b = new Bounds(model.position, Vector3.one * 0.5f);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue; // 파티클은 크기가 들쭉날쭉해서 뺀다
                if (any) b.Encapsulate(r.bounds);
                else b = r.bounds;
                any = true;
            }
            return b;
        }

        /// <summary>잠긴 부품은 어두운 윤곽만 보인다. 파티클로만 된 속성석은 어두운 구슬로 자리를 표시한다.</summary>
        static void Darken(Transform model)
        {
            var block = new MaterialPropertyBlock();
            if (model.GetComponentInChildren<MeshRenderer>() == null && model.GetComponentInChildren<SkinnedMeshRenderer>() == null)
                Visuals.Prim(PrimitiveType.Sphere, model.parent, Vector3.up * ItemSize * 0.4f, Vector3.one * ItemSize * 0.6f,
                    new Color(0.1f, 0.1f, 0.12f), "Locked");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer)
                {
                    r.enabled = false;
                    continue;
                }
                Color c = Visuals.BaseColor(r) * 0.12f;
                c.a = 1f;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>네모난 단면의 납작한 고리. 윗면이 y = 0.</summary>
        static Mesh BuildBandMesh(float inner, float outer, float height)
        {
            const int segments = 72;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            Vector3 down = Vector3.down * height;
            for (int i = 0; i < segments; i++)
            {
                Vector3 p = Dir(i), q = Dir(i + 1);
                Quad(p * inner, p * outer, q * inner, q * outer, Vector3.up, Vector3.up);
                Quad(p * inner + down, p * outer + down, q * inner + down, q * outer + down, Vector3.down, Vector3.down);
                Quad(p * outer, p * outer + down, q * outer, q * outer + down, p, q);
                Quad(p * inner, p * inner + down, q * inner, q * inner + down, -p, -q);
            }
            var mesh = new Mesh { name = "AssemblyBand" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;

            Vector3 Dir(int i)
            {
                float a = i * Mathf.PI * 2f / segments;
                return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            }

            // p0·p1은 앞 각도, q0·q1은 다음 각도의 두 점. 법선 쪽에서 보이도록 감는 순서를 맞춘다
            void Quad(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, Vector3 np, Vector3 nq)
            {
                int s = verts.Count;
                verts.AddRange(new[] { p0, p1, q0, q1 });
                normals.AddRange(new[] { np, np, nq, nq });
                bool outward = Vector3.Dot(Vector3.Cross(p1 - p0, q0 - p0), np + nq) > 0f;
                tris.AddRange(outward
                    ? new[] { s, s + 1, s + 2, s + 2, s + 1, s + 3 }
                    : new[] { s, s + 2, s + 1, s + 2, s + 3, s + 1 });
            }
        }

        void OnDestroy()
        {
            if (bandMesh != null) Destroy(bandMesh);
            if (flashMat != null) Destroy(flashMat);
        }

        // ───────────────────────── 고르기 ─────────────────────────

        /// <summary>이 부품이 앞으로 오도록 고리를 돌린다. 가까운 쪽으로 돈다.</summary>
        public void Select(Row row, int index)
        {
            var ring = rings[(int)row];
            if (index < 0 || index >= ring.items.Count || index == ring.selected) return;
            float want = -index * ring.Step;
            if (ring.selected < 0)
            {
                // 화면을 처음 열 때는 슬롯머신처럼 돌다가 멈춘다 (고리마다 방향을 엇갈리게)
                ring.target = want;
                ring.angle = want + (row == Row.Turret ? -200f : 200f);
            }
            else ring.target = ring.angle + Mathf.DeltaAngle(ring.angle, want);
            ring.selected = index;
        }

        /// <summary>화면 좌표(왼쪽 아래 원점)에 있는 부품. 겹쳐 보이면 앞의 것. 잠긴 부품도 돌려준다.</summary>
        public bool Pick(Vector2 screenPos, out Row row, out int index, out bool unlocked)
        {
            row = Row.Element;
            index = -1;
            unlocked = false;
            if (State != StageState.Rings) return false;
            float nearest = float.MaxValue;
            for (int r = 0; r < RowCount; r++)
                for (int i = 0; i < rings[r].items.Count; i++)
                {
                    Transform h = rings[r].items[i].holder;
                    float half = h.localScale.x * ItemSize * 0.5f;
                    Vector3 center = h.position + Vector3.up * half;
                    Vector3 sp = cam.WorldToScreenPoint(center);
                    Vector3 edge = cam.WorldToScreenPoint(center + cam.transform.right * half);
                    if (Vector2.Distance(screenPos, sp) > Vector2.Distance(sp, edge) || sp.z >= nearest) continue;
                    nearest = sp.z;
                    row = (Row)r;
                    index = i;
                    unlocked = rings[r].items[i].unlocked;
                }
            return index >= 0;
        }

        /// <summary>고리 맨 앞의 화면 위치 (왼쪽 아래 원점). 이름표와 화살표를 여기에 맞춘다.</summary>
        public Vector2 FrontScreenPoint(Row row, float height) =>
            cam.WorldToScreenPoint(transform.TransformPoint(new Vector3(0f, RowY(row) + height, -radius - BandHalf)));

        // ───────────────────────── 조립 ─────────────────────────

        /// <summary>앞에 나온 세 부품을 합친다.</summary>
        public void Assemble(Blueprint bp)
        {
            if (State != StageState.Rings) return;
            Assembled = bp.Clone();
            State = StageState.Merging;
            mergeClock = 0f;
            flashColor = bp.element.kind == ElementKind.None ? new Color(1f, 0.85f, 0.5f) : bp.element.color;

            // 실제 타워와 같은 방법으로 완성 모습을 먼저 만들고, 그 자리를 도착점으로 삼는다
            tower = new GameObject("AssembledTower").transform;
            tower.SetParent(transform, false);
            Vector2Int cell = Tower.DefaultCell(bp.body.size);
            Tower.Model model = Tower.BuildModel(bp, tower, 0, ref cell);
            PrepareForStage(tower);

            Bounds b = ModelBounds(tower);
            float wide = new Vector2(b.size.x, b.size.z).magnitude; // 돌아도 넘치지 않게 대각선으로 잰다
            towerScale = Mathf.Min(3f / Mathf.Max(0.1f, b.size.y), 3.7f / Mathf.Max(0.1f, wide));
            towerBaseY = RowGap + 0.45f - b.size.y * towerScale * 0.5f;
            towerYaw = 180f + ViewYaw; // 고리 앞의 부품과 같은 각도
            tower.localScale = Vector3.one * towerScale;
            tower.localPosition = Vector3.up * towerBaseY;
            tower.localRotation = Quaternion.Euler(0f, towerYaw, 0f);

            pedestal = Visuals.Prim(PrimitiveType.Cylinder, transform, Vector3.up * (towerBaseY - 0.06f),
                Vector3.one * 0.01f, BandColor, "Pedestal").transform;

            // 부품이 따로 움직이도록 계층을 풀어 놓는다
            model.turret.SetParent(tower, true);
            model.element.SetParent(tower, true);
            pieces.Clear();
            AddPiece(model.body, Row.Body, 0);
            AddPiece(model.turret, Row.Turret, 1);
            AddPiece(model.element, Row.Element, 2);
            ApplyMerge();
        }

        void AddPiece(Transform t, Row row, int order)
        {
            var ring = rings[(int)row];
            Item item = ring.items[ring.selected];
            var p = new Piece
            {
                t = t,
                pos = t.localPosition,
                rot = t.localRotation,
                scale = t.localScale,
                gatheredPos = t.localPosition + Vector3.up * (0.15f + order * 0.4f) / towerScale,
                landAt = GatherTime + order * LandGap
            };
            // 출발점 = 고리 앞에 나와 있던 모습 그대로
            t.SetPositionAndRotation(item.model.position, item.model.rotation);
            p.fromPos = t.localPosition;
            p.fromRot = t.localRotation;
            p.fromScale = item.model.lossyScale / towerScale;
            pieces.Add(p);
            item.holder.gameObject.SetActive(false);
        }

        /// <summary>완성된 타워를 치우고 다시 고리로 돌아간다.</summary>
        public void BackToRings()
        {
            if (State == StageState.Rings) return;
            State = StageState.Rings;
            Assembled = null;
            pieces.Clear();
            Destroy(tower.gameObject);
            Destroy(pedestal.gameObject);
            if (flash != null) Destroy(flash.gameObject);
            tower = pedestal = flash = null;
            flashLight.intensity = 0f;
            foreach (var ring in rings)
            {
                ring.root.gameObject.SetActive(true);
                foreach (var item in ring.items) item.holder.gameObject.SetActive(true);
            }
            LayoutRings(1f);
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        /// <summary>무대를 한 프레임 진행한다. view는 패널에 가리지 않는 화면 영역 (왼쪽 위 원점).</summary>
        public void Tick(float dt, Rect view)
        {
            dt = Mathf.Min(dt, 0.1f);
            // 프레임이 길어도 스프링이 튀지 않게 잘게 나눠 계산한다
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.01f));
            float h = dt / steps;
            foreach (var ring in rings)
                for (int i = 0; i < steps; i++)
                {
                    ring.velocity += ((ring.target - ring.angle) * Stiffness - ring.velocity * Damping) * h;
                    ring.angle += ring.velocity * h;
                }

            if (State == StageState.Rings) LayoutRings(1f);
            else
            {
                mergeClock += dt;
                if (mergeClock >= MergeTime)
                {
                    State = StageState.Done;
                    towerYaw += SpinSpeed * dt;
                }
                ApplyMerge();
            }
            PlaceCamera(view);
        }

        void LayoutRings(float show)
        {
            foreach (var ring in rings)
            {
                ring.band.localRotation = Quaternion.Euler(0f, -ring.angle, 0f);
                ring.band.localScale = new Vector3(show, 1f, show);
                for (int i = 0; i < ring.items.Count; i++)
                {
                    float phi = i * ring.Step + ring.angle; // 0이면 카메라 바로 앞
                    float rad = phi * Mathf.Deg2Rad;
                    Vector3 outward = new Vector3(Mathf.Sin(rad), 0f, -Mathf.Cos(rad));
                    float front = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Mathf.DeltaAngle(0f, phi)) / ring.Step);
                    Transform t = ring.items[i].holder;
                    t.localPosition = outward * radius * show;
                    t.localRotation = Quaternion.LookRotation(outward) * Quaternion.Euler(0f, ViewYaw, 0f);
                    t.localScale = Vector3.one * (Mathf.Lerp(0.78f, 1.15f, front) * show);
                }
            }
        }

        void ApplyMerge()
        {
            // 고리는 가운데로 오므라들며 사라진다
            float show = 1f - Ease(mergeClock / ShrinkTime);
            bool visible = show > 0.001f;
            foreach (var ring in rings)
                if (ring.root.gameObject.activeSelf != visible) ring.root.gameObject.SetActive(visible);
            if (visible) LayoutRings(show);

            float gather = Ease(mergeClock / GatherTime);
            float punch = 0f;
            foreach (var p in pieces)
            {
                float land = Mathf.Clamp01((mergeClock - p.landAt) / LandTime);
                p.t.localPosition = Vector3.Lerp(Vector3.Lerp(p.fromPos, p.gatheredPos, gather), p.pos, land * land); // 점점 빨라지며 얹힌다
                p.t.localRotation = Quaternion.Slerp(p.fromRot, p.rot, gather);
                p.t.localScale = Vector3.Lerp(p.fromScale, p.scale, gather);
                // 하나씩 얹힐 때마다 타워가 살짝 눌렸다 돌아온다
                float since = mergeClock - p.landAt - LandTime;
                if (since > 0f) punch += Mathf.Sin(since * 28f) * Mathf.Exp(-since * 11f);
            }
            tower.localScale = new Vector3(1f + punch * 0.06f, 1f - punch * 0.1f, 1f + punch * 0.06f) * towerScale;
            tower.localRotation = Quaternion.Euler(0f, towerYaw, 0f);
            float w = 4.2f * Mathf.Max(0.002f, gather);
            pedestal.localScale = new Vector3(w, 0.05f, w);

            // 마지막 부품이 얹히는 순간 속성 색으로 번쩍이고 빛 고리가 퍼진다
            float k = (mergeClock - (GatherTime + 2 * LandGap + LandTime)) / 0.6f;
            if (k < 0f) return;
            if (k >= 1f)
            {
                flashLight.intensity = 0f;
                if (flash != null) Destroy(flash.gameObject);
                flash = null;
                return;
            }
            if (flash == null) flash = CreateFlash();
            float fade = (1f - k) * (1f - k);
            flashLight.color = flashColor;
            flashLight.intensity = 9f * fade;
            float f = Mathf.Lerp(2f, 0.75f, fade);
            flash.localScale = new Vector3(f, 0.4f, f);
            Color c = flashColor;
            c.a = (1f - k) * 0.85f;
            flashMat.color = c;
        }

        Transform CreateFlash()
        {
            if (flashMat == null) flashMat = new Material(Visuals.LineMat());
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * (towerBaseY + 0.05f);
            go.AddComponent<MeshFilter>().sharedMesh = bandMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = flashMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);

        /// <summary>무대가 view 영역 안에 들어오게 카메라 거리를 정하고, 화면 중심을 그 영역의 가운데로 옮긴다.</summary>
        void PlaceCamera(Rect view)
        {
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            float halfTan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float needH = RowGap * 1.5f + 0.45f;
            float needW = radius + BandHalf + 0.25f;
            // 높이는 카메라에 더 가까운 고리 앞면을 기준으로 잰다
            float byHeight = needH / (halfTan * Mathf.Max(0.1f, view.height / h)) + radius;
            float byWidth = needW / (halfTan * (w / h) * Mathf.Max(0.1f, view.width / w));
            float dist = Mathf.Max(byHeight, byWidth);

            Quaternion rot = Quaternion.Euler(9f, 0f, 0f);
            cam.transform.localRotation = rot;
            cam.transform.localPosition = new Vector3(0f, RowGap + 0.4f, 0f) - rot * Vector3.forward * dist;

            cam.ResetProjectionMatrix();
            Matrix4x4 m = cam.projectionMatrix;
            m.m02 = 1f - view.center.x / w * 2f;
            m.m12 = view.center.y / h * 2f - 1f; // view는 위가 0이라 부호가 반대
            cam.projectionMatrix = m;
        }
    }
}
