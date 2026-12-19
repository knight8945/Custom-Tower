using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CustomTower
{
    /// <summary>프로토타입용 기본 도형과 색 재질을 만든다. 정식 아트가 들어오면 교체한다.</summary>
    public static class Visuals
    {
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
        static Shader litShader;
        static Material lineMat;

        public static Material Mat(Color c)
        {
            if (cache.TryGetValue(c, out var m) && m != null) return m;
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Lit");
                if (litShader == null) litShader = Shader.Find("Standard");
            }
            m = new Material(litShader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            cache[c] = m;
            return m;
        }

        public static Material LineMat()
        {
            if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
            return lineMat;
        }

        /// <summary>
        /// 프리팹을 모델로 복제한다. 루트의 데이터 컴포넌트(T)는 떼어 내고 모델만 남긴다.
        /// 떼어 내기 전에 원하는 소켓을 찾을 수 있도록 복제된 데이터 컴포넌트를 콜백으로 넘긴다.
        /// </summary>
        public static GameObject SpawnModel<T>(T prefabData, Transform parent, System.Action<T> beforeStrip = null)
            where T : Component
        {
            var go = Object.Instantiate(prefabData.gameObject, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.SetActive(true);
            var data = go.GetComponent<T>();
            beforeStrip?.Invoke(data);
            if (data != null) Object.Destroy(data);
            return go;
        }

        /// <summary>렌더러의 원래 색 (_BaseColor 또는 _Color).</summary>
        public static Color BaseColor(Renderer r)
        {
            var m = r.sharedMaterial;
            if (m == null) return Color.white;
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        /// <summary>잠깐 보였다 사라지는 선 (원거리 공격, 번개 연쇄).</summary>
        public static void Flash(Vector3 from, Vector3 to, Color color, float duration)
        {
            var go = new GameObject("Flash");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.widthMultiplier = 0.06f;
            lr.material = LineMat();
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            Object.Destroy(go, duration);
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color,
            string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            if (Application.isPlaying) Object.Destroy(go.GetComponent<Collider>());
            else Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            return go;
        }
    }

    /// <summary>사거리 표시용 원.</summary>
    public class RangeRing : MonoBehaviour
    {
        const int Segments = 64;
        LineRenderer line;
        float radius = -1f;

        public static RangeRing Create(Transform parent, Color color)
        {
            var go = new GameObject("RangeRing");
            go.transform.SetParent(parent, false);
            var ring = go.AddComponent<RangeRing>();
            ring.line = go.AddComponent<LineRenderer>();
            ring.line.useWorldSpace = false;
            ring.line.loop = true;
            ring.line.positionCount = Segments;
            ring.line.widthMultiplier = 0.05f;
            ring.line.material = Visuals.LineMat();
            ring.line.startColor = ring.line.endColor = color;
            ring.line.shadowCastingMode = ShadowCastingMode.Off;
            return ring;
        }

        public void Set(float r)
        {
            if (Mathf.Approximately(r, radius)) return;
            radius = r;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.06f, Mathf.Sin(a) * r));
            }
        }
    }
}
