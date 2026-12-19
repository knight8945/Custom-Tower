using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CustomTower
{
    public enum UpgradeKind
    {
        UnlockPart, Slot, Damage, Energy, Durability, KillReward, WaveBonus, StartGold,
        DiscountAll, DiscountCategory, RepairDiscount
    }

    public class UpgradeOption
    {
        public UpgradeKind kind;
        public Component part;
        public PartCategory category;
        public string group;
        public string title;
        public string description;
    }

    /// <summary>
    /// 한 판 동안 누적되는 강화 상태. 무한 모드는 기본값(모두 해금, 배율 1)으로 쓴다.
    /// </summary>
    public class RunState
    {
        public readonly HashSet<Component> unlocked = new HashSet<Component>();
        public bool allUnlocked;
        public int slots = 7;
        public float damageMul = 1f;
        public float energyMul = 1f;
        public float durabilityMul = 1f;
        public float killRewardMul = 1f;
        public int waveBonusAdd;
        public int startGoldAdd;
        public float discountAll;
        public readonly Dictionary<PartCategory, float> discountCategory = new Dictionary<PartCategory, float>
        {
            { PartCategory.Body, 0f }, { PartCategory.Turret, 0f }, { PartCategory.Element, 0f }
        };
        public float repairDiscount;

        public bool IsUnlocked(Component part) => allUnlocked || unlocked.Contains(part);

        public int Price(int basePrice, PartCategory category)
        {
            float mul = (1f - discountAll) * (1f - discountCategory[category]);
            return Mathf.Max(0, Mathf.RoundToInt(basePrice * mul));
        }

        public static string CategoryName(PartCategory c) =>
            c == PartCategory.Body ? "몸체" : c == PartCategory.Turret ? "포대" : "속성석";

        public void Apply(UpgradeOption o)
        {
            switch (o.kind)
            {
                case UpgradeKind.UnlockPart: unlocked.Add(o.part); break;
                case UpgradeKind.Slot: slots++; break;
                case UpgradeKind.Damage: damageMul += 0.1f; break;
                case UpgradeKind.Energy: energyMul += 0.15f; break;
                case UpgradeKind.Durability: durabilityMul += 0.2f; break;
                case UpgradeKind.KillReward: killRewardMul += 0.15f; break;
                case UpgradeKind.WaveBonus: waveBonusAdd += 20; break;
                case UpgradeKind.StartGold: startGoldAdd += 50; break;
                case UpgradeKind.DiscountAll: discountAll = Mathf.Min(0.5f, discountAll + 0.1f); break;
                case UpgradeKind.DiscountCategory:
                    discountCategory[o.category] = Mathf.Min(0.6f, discountCategory[o.category] + 0.2f);
                    break;
                case UpgradeKind.RepairDiscount: repairDiscount = Mathf.Min(0.9f, repairDiscount + 0.3f); break;
            }
        }

        /// <summary>
        /// 강화 선택지 3개. 같은 종류는 2개까지, 다음 라운드에 꼭 필요한 부품의 해금은 최소 1개 넣는다.
        /// </summary>
        public List<UpgradeOption> RollOptions(IEnumerable<Component> allParts, List<Component> neededParts,
            int maxSlots, System.Random rng)
        {
            var pool = new List<UpgradeOption>();
            foreach (var p in allParts)
                if (!IsUnlocked(p)) pool.Add(Unlock(p));
            if (slots < maxSlots)
                pool.Add(Make(UpgradeKind.Slot, "건설 슬롯", "건설 슬롯 +1", "건설 목록이 한 칸 늘어납니다"));
            pool.Add(Make(UpgradeKind.Damage, "스펙 강화", "날카로운 화살촉", "모든 타워 피해 +10%"));
            pool.Add(Make(UpgradeKind.Energy, "스펙 강화", "마력 공명", "모든 몸체의 에너지 공급 +15%"));
            pool.Add(Make(UpgradeKind.Durability, "스펙 강화", "보강 공사", "모든 타워 내구도 +20%"));
            pool.Add(Make(UpgradeKind.KillReward, "자원 입수량", "전리품 수집", "처치 보상 +15%"));
            pool.Add(Make(UpgradeKind.WaveBonus, "자원 입수량", "전쟁 수당", "웨이브 클리어 보너스 +20G"));
            pool.Add(Make(UpgradeKind.StartGold, "초기 자원", "비상금", "라운드 시작 골드 +50G"));
            pool.Add(Make(UpgradeKind.DiscountAll, "가격 할인", "대량 구매", "모든 부품 가격 −10%"));
            foreach (PartCategory c in System.Enum.GetValues(typeof(PartCategory)))
            {
                var o = Make(UpgradeKind.DiscountCategory, "가격 할인", $"{CategoryName(c)} 할인", $"{CategoryName(c)} 가격 −20%");
                o.category = c;
                pool.Add(o);
            }
            pool.Add(Make(UpgradeKind.RepairDiscount, "가격 할인", "숙련 수리공", "수리비 −30%"));

            var result = new List<UpgradeOption>();
            foreach (var need in neededParts)
            {
                var opt = pool.FirstOrDefault(o => o.kind == UpgradeKind.UnlockPart && o.part == need);
                if (opt != null && result.Count < 3)
                {
                    opt.description += " (다음 라운드에 필요)";
                    result.Add(opt);
                    pool.Remove(opt);
                }
            }

            pool = pool.OrderBy(_ => rng.Next()).ToList();
            foreach (var o in pool)
            {
                if (result.Count >= 3) break;
                if (result.Count(r => r.group == o.group) >= 2) continue;
                result.Add(o);
            }
            return result;
        }

        static UpgradeOption Make(UpgradeKind kind, string group, string title, string desc) =>
            new UpgradeOption { kind = kind, group = group, title = title, description = desc };

        static UpgradeOption Unlock(Component part)
        {
            string name = part is BodyData b ? b.displayName : part is TurretData t ? t.displayName : ((ElementData)part).displayName;
            string cat = part is BodyData ? "몸체" : part is TurretData ? "포대" : "속성석";
            return new UpgradeOption
            {
                kind = UpgradeKind.UnlockPart, part = part, group = "부품 해금",
                title = $"{name} 해금", description = $"{cat} '{name}'을(를) 쓸 수 있게 됩니다"
            };
        }
    }
}
