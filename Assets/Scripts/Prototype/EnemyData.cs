using UnityEngine;

namespace CustomTower
{
    /// <summary>적 프리팹의 루트에 붙는 데이터. 자식 오브젝트가 모델이고, 프리팹의 +Z가 진행 방향.</summary>
    [DisallowMultipleComponent]
    public class EnemyData : MonoBehaviour
    {
        public string displayName = "고블린";
        public float hp = 30f;
        [Tooltip("타일/초")]
        public float speed = 1f;
        public int reward = 5;
        [Tooltip("타워나 가디언을 공격할 때의 피해")]
        public float attack = 1f;
        [Tooltip("목표에 닿았을 때 깎는 생명력")]
        public int lifeDamage = 1;
        public bool isBoss;
        [Tooltip("이 웨이브부터 등장 (보스는 무시)")]
        public int introWave = 1;

        [Header("특수 능력")]
        public bool rangedAttack;
        public bool areaAttack;
        public bool flying;
        public ShieldKind shield;
        [Tooltip("고대의 축복: 모든 피해를 1로 받음")]
        public bool ancientBlessing;
        [Tooltip("저지 돌파: 감속 저항 (수치는 난이도별)")]
        public bool slowResistant;
        [Tooltip("죽으면 나뉘는 적 (다른 적 프리팹)")]
        public EnemyData splitInto;
        public int splitCount = 2;

        [Header("표시")]
        [Tooltip("조준점과 체력 막대 높이 기준 (모델 크기에 맞춤)")]
        public float scale = 0.35f;
        [Tooltip("비행 적이 떠 있는 높이")]
        public float flyHeight = 0.9f;

        public float HeightOffset => flying ? flyHeight : 0f;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Vector3 aim = transform.position + Vector3.up * (scale + HeightOffset);
            Gizmos.DrawWireSphere(aim, 0.05f);
            Gizmos.color = Color.green;
            Vector3 bar = transform.position + Vector3.up * (scale * 2.4f + HeightOffset);
            Gizmos.DrawLine(bar - Vector3.right * 0.2f, bar + Vector3.right * 0.2f);
        }
    }
}
