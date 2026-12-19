using System.Collections.Generic;
using UnityEngine;

namespace CustomTower
{
    /// <summary>
    /// 탄환 프리팹의 루트에 붙는 설정. 자식 오브젝트가 모델.
    /// +Z가 날아가는 방향. 폭발 이펙트는 속성석(ElementData)에서 정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public class EffectData : MonoBehaviour
    {
        [Tooltip("속성석 색으로 물들인다 (무속성이면 원래 색 그대로)")]
        public bool tintWithElement = true;
        [Range(0f, 1f), Tooltip("원래 색과 속성석 색을 섞는 비율 (1이면 속성석 색으로 완전히 바뀜)")]
        public float tintStrength = 1f;
        [Tooltip("모델 파티클(이 프리팹 안의 ParticleSystem·TrailRenderer)의 색을 바꾸는 방식.\n" +
                 "교체: 속성석 색으로 바꾸고 투명도만 유지 (가산 블렌딩 파티클은 이것을 권장)\n" +
                 "밝기 유지: 색조·채도만 속성석 색으로, 밝기와 투명도는 원래 값. 원래 색이 어두우면 가산 파티클은 거의 투명해진다\n" +
                 "곱하기: 원래 색 × 속성석 색 (더 어두워짐)")]
        public ParticleTintMode particleTint = ParticleTintMode.Replace;

        [Header("탄환")]  // 모든 탄환은 +Z가 날아가는 방향을 향한다
        [Tooltip("궤적 파티클이 붙는 위치. 비워 두면 이름이 ParticleSocket인 자식, 없으면 루트")]
        public Transform particleSocket;
        [Tooltip("속성석 궤적(ElementData.trail)의 크기 배율. 탄환 크기(포대의 Projectile Scale)와 곱해진다")]
        [Min(0.01f)] public float trailSize = 1f;

        public Transform ParticleSocket
        {
            get
            {
                if (particleSocket != null) return particleSocket;
                var t = transform.Find("ParticleSocket");
                return t != null ? t : transform;
            }
        }

        /// <summary>이펙트를 만든다. tint가 있으면 렌더러 색을 섞는다 (재질은 공유한 채 MaterialPropertyBlock으로).</summary>
        public static GameObject Spawn(EffectData prefab, Vector3 position, Quaternion rotation, Color? tint)
        {
            var go = Instantiate(prefab.gameObject, position, rotation);
            go.SetActive(true);
            if (tint.HasValue && prefab.tintWithElement && prefab.tintStrength > 0f)
                ApplyTint(go, tint.Value, prefab.tintStrength, prefab.particleTint);
            return go;
        }

        /// <summary>
        /// 모델을 속성석 색으로 물들인다.
        /// 메시 모델은 MaterialPropertyBlock으로, 파티클은 각 ParticleSystem의 시작 색을, 트레일은 색 그라디언트를 바꾼다.
        /// 복제된 인스턴스의 값만 바뀌므로 프리팹과 다른 탄에는 영향이 없다.
        /// </summary>
        public static void ApplyTint(GameObject go, Color tint, float strength, ParticleTintMode mode)
        {
            System.Func<Color, Color> f = c => TintColor(c, tint, strength, mode);

            MaterialPropertyBlock block = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                // 파티클·선 렌더러는 재질이 아니라 아래에서 색 값으로 처리
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (block == null) block = new MaterialPropertyBlock();
                Color c = Color.Lerp(Visuals.BaseColor(r), tint, strength);
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }

            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startColor = TintMinMax(main.startColor, f);
                // Play On Awake로 이미 뿜어진 입자가 있으면 새 색으로 다시 시작
                if (ps.particleCount > 0)
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Play(false);
                }
            }

            foreach (var tr in go.GetComponentsInChildren<TrailRenderer>(true))
                tr.colorGradient = TintGradient(tr.colorGradient, f);
            foreach (var lr in go.GetComponentsInChildren<LineRenderer>(true))
                lr.colorGradient = TintGradient(lr.colorGradient, f);
        }

        /// <summary>한 색을 속성석 색으로. 투명도는 항상 원래 값.</summary>
        public static Color TintColor(Color original, Color tint, float strength, ParticleTintMode mode)
        {
            Color result;
            switch (mode)
            {
                case ParticleTintMode.Replace:
                    result = tint;
                    break;
                case ParticleTintMode.Multiply:
                    result = original * tint;
                    break;
                default: // KeepBrightness
                    Color.RGBToHSV(tint, out float h, out float s, out _);
                    Color.RGBToHSV(original, out _, out _, out float v);
                    result = Color.HSVToRGB(h, s, v, true); // HDR 색(밝기 > 1)도 유지
                    break;
            }
            result = Color.Lerp(original, result, strength);
            result.a = original.a;
            return result;
        }

        static ParticleSystem.MinMaxGradient TintMinMax(ParticleSystem.MinMaxGradient g, System.Func<Color, Color> f)
        {
            switch (g.mode)
            {
                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(f(g.colorMin), f(g.colorMax));
                case ParticleSystemGradientMode.Gradient:
                    return new ParticleSystem.MinMaxGradient(TintGradient(g.gradient, f));
                case ParticleSystemGradientMode.TwoGradients:
                    return new ParticleSystem.MinMaxGradient(TintGradient(g.gradientMin, f), TintGradient(g.gradientMax, f));
                case ParticleSystemGradientMode.RandomColor:
                    var random = new ParticleSystem.MinMaxGradient(TintGradient(g.gradient, f));
                    random.mode = ParticleSystemGradientMode.RandomColor;
                    return random;
                default:
                    return new ParticleSystem.MinMaxGradient(f(g.color));
            }
        }

        static Gradient TintGradient(Gradient g, System.Func<Color, Color> f)
        {
            if (g == null) return null;
            var keys = g.colorKeys;
            for (int i = 0; i < keys.Length; i++) keys[i].color = f(keys[i].color);
            var result = new Gradient { mode = g.mode };
            result.SetKeys(keys, g.alphaKeys);
            return result;
        }
    }

    public enum ParticleTintMode
    {
        [InspectorName("밝기 유지")] KeepBrightness,
        [InspectorName("교체")] Replace,
        [InspectorName("곱하기")] Multiply
    }
}
