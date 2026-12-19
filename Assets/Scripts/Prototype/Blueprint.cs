using UnityEngine;

namespace CustomTower
{
    /// <summary>몸체 + 포대 + 속성석 조합. 건설 목록 슬롯과 지어진 타워가 이것을 가진다.</summary>
    [System.Serializable]
    public class Blueprint
    {
        public BodyData body;
        public TurretData turret;
        public ElementData element;

        public Blueprint(BodyData body, TurretData turret, ElementData element)
        {
            this.body = body;
            this.turret = turret;
            this.element = element;
        }

        public Blueprint Clone() => new Blueprint(body, turret, element);

        /// <summary>세 부품이 모두 있는지 (프리팹이 지워졌거나 플레이 중 재컴파일로 참조가 끊기면 false).</summary>
        public bool IsComplete => body != null && turret != null && element != null;

        /// <summary>타워 가격 = 세 부품 가격의 합.</summary>
        public int Price => body.price + turret.price + element.price;

        /// <summary>실제 연사 = min(포대 최대 연사, 몸체 에너지 공급 ÷ 발당 에너지).</summary>
        public float FireRate => Mathf.Min(turret.maxFireRate, body.energyPerSecond / Mathf.Max(0.01f, turret.energyPerShot));

        public string Label => $"{body.displayName} + {turret.displayName} + {element.displayName}";
    }
}
