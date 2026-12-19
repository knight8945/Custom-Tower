using UnityEngine;

namespace CustomTower
{
    /// <summary>속성석 프리팹의 루트에 붙는 데이터: 공격에 실리는 속성 효과. 자식 오브젝트가 모델.</summary>
    [DisallowMultipleComponent]
    public class ElementData : MonoBehaviour
    {
        public string displayName = "무속성";
        public ElementKind kind = ElementKind.None;
        [Tooltip("거미줄: 감속 비율(0~1) / 화염: 맞힌 피해 대비 초당 추가 피해 비율 / 독: 초당 고정 피해 / 번개: 연쇄 피해 비율")]
        public float value;
        public float duration;
        [Tooltip("번개: 맞은 적에게서 이 거리 안의 가장 가까운 적에게 전격탄이 튄다")]
        public float chainRadius = 1.5f;
        [Tooltip("번개: 전격탄이 이어지는 최대 횟수. 적1→적2→적3이면 2")]
        public int chainTargets = 2;
        [Tooltip("번개: 맞은 적에게서 튀어나가는 전격탄 프리팹. 비워 두면 기본 구체. 전격탄에 맞은 적에게도 아래 피격 효과가 터진다")]
        public EffectData chainBolt;
        [Tooltip("독: 최대 중첩 수. 맞을 때마다 1중첩씩 쌓이고 지속 시간이 갱신된다")]
        public int maxStacks = 1;
        public int price;
        [Tooltip("투사체·연쇄 효과 색")]
        public Color color = Color.white;

        [Header("피격 효과")]
        [Tooltip("이 속성으로 공격받은 적에게 터지는 이펙트. 공격 형태(탄·폭발·방사·관통·가디언·전격탄)와 상관없이 같다")]
        public GameObject hitEffect;
        [Tooltip("피격 이펙트를 지우기까지의 시간(초)")]
        [Min(0.05f)] public float hitEffectLifetime = 2f;
        [Tooltip("이 속성으로 공격받은 적에게서 나는 소리. 공격 형태와 상관없이 같다")]
        public AudioClip hitSound;
        [Range(0f, 1f)] public float hitSoundVolume = 0.6f;

        [Header("폭발 효과")]
        [Tooltip("범위 공격(투석기)이 터질 때의 이펙트. 비워 두면 속성석 색의 납작한 구체")]
        public GameObject explosionEffect;
        [Tooltip("폭발 이펙트 크기. 포대의 폭발 반경(Splash Radius) 1당 배율")]
        [Min(0.01f)] public float explosionScale = 0.5f;
        [Tooltip("하늘에서 떨어지는 범위 공격(유성 제단)이 터질 때의 이펙트. 비워 두면 Explosion Effect를 쓴다")]
        public GameObject meteorEffect;
        [Tooltip("유성 이펙트 크기. 포대의 폭발 반경(Splash Radius) 1당 배율")]
        [Min(0.01f)] public float meteorScale = 0.5f;
        [Tooltip("폭발·유성 이펙트를 지우기까지의 시간(초)")]
        [Min(0.05f)] public float explosionLifetime = 5f;

        [Header("궤적")]
        [Tooltip("이 속성의 탄환을 따라다니는 파티클 (연기 꼬리, 불씨 등). 모든 탄환에 같은 궤적이 붙고, 크기는 탄환 프리팹의 Trail Size로 조절")]
        public GameObject trail;
        [Tooltip("맞힌 뒤 궤적 파티클이 방출을 멈추고 사라질 때까지 남는 시간(초)")]
        public float trailLinger = 1.5f;

        public string Describe()
        {
            switch (kind)
            {
                case ElementKind.Web: return $"이동 속도 {value * 100f:0}% 감소, {duration}초";
                case ElementKind.Fire: return $"맞힌 피해의 {value * 100f:0}%를 초당 추가 피해(방어막 무시), {duration}초. 중첩 불가: 같은 피해면 지속 시간 초기화, 더 큰 피해면 큰 쪽으로 갱신";
                case ElementKind.Poison: return maxStacks > 1
                    ? $"초당 {value} 고정 피해, 최대 {maxStacks}중첩, {duration}초"
                    : $"초당 {value} 고정 피해, {duration}초";
                case ElementKind.ArmorPierce: return "방어막 무시";
                case ElementKind.Lightning: return $"맞은 적에게서 거리 {chainRadius} 안의 가장 가까운 적에게 전격탄이 튀고, 맞은 적에게서 다시 다음 적으로 이어짐 (최대 {chainTargets}번, 피해 {value * 100f:0}%)";
                default: return "효과 없음";
            }
        }
    }
}
