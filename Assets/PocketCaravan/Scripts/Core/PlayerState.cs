using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    public class PlayerState
    {
        public int money;
        /// <summary>신용 점수 (11/19부터 점수, 단계는 Credit.Level)</summary>
        public int credit;
        /// <summary>11/19 한 번 오른 신용 단계 (점수가 깎여도 이 밑으로 안 내려감)</summary>
        public int creditFloor;
        /// <summary>11/19 외상 (신용 4단계, Economy/Loan.cs): 갚을 돈과 기한(내 의뢰 시간 PlayHours)</summary>
        public int debt; public float debtDue; public bool debtLate;   // debtLate: 기한을 넘겨 연체 중 (Loan)
        /// <summary>11/19 내 좌판 (신용 5단계, Economy/PlayerStall.cs): 연 장터(없으면 null) · 진열한 물건 · 모인 판 돈 · 판 개수 · stallRushDay(11/19부터 안 씀, 옛 저장 호환으로만 남김)</summary>
        public string stallTown;
        public readonly Inventory stallStock = new Inventory();
        public int stallEarned, stallSold, stallRushDay = -1;

        /// <summary>새 게임·시험 판: 외상과 좌판을 비운다</summary>
        public void ResetLoanAndStall()
        {
            debt = 0; debtDue = 0f; debtLate = false;
            stallTown = null; stallStock.Clear(); stallEarned = 0; stallSold = 0; stallRushDay = -1;
        }
        public VehicleData vehicle;
        /// <summary>11/17 V로 넣어 둔 운반 수단 (넣어 두면 vehicle은 등짐). 12/06부터는 "마지막으로 내린 수단" (옛 빌드가 읽는 저장 칸 호환)</summary>
        public VehicleData stowedVehicle;
        /// <summary>12/06 Sam "산 탈것을 원하는 대로 골라 쓰게": 산 운반 수단 전부 (등짐 빼고). 새로 사도 예전 것은 남는다. 소지품(I) 창에서 고른다 (VehicleStow)</summary>
        public readonly List<VehicleData> ownedVehicles = new List<VehicleData>();

        static bool IsWalk(VehicleData v) => v == null || v.id == "walk";
        /// <summary>12/06 가진 수단인가 (등짐은 늘 가진 것)</summary>
        public bool Owns(VehicleData v) => IsWalk(v) || vehicle == v || stowedVehicle == v || ownedVehicles.Contains(v);
        /// <summary>12/06 산 수단을 차고 목록에 넣는다</summary>
        public void Own(VehicleData v) { if (!IsWalk(v) && !ownedVehicles.Contains(v)) ownedVehicles.Add(v); }
        /// <summary>12/06 가진 수단 중 가장 큰 짐 한도 (다음 목표·수첩 단계 표시용)</summary>
        public float BestOwnedCapacity()
        {
            float best = vehicle != null ? vehicle.capacity : 0f;
            if (stowedVehicle != null) best = Mathf.Max(best, stowedVehicle.capacity);
            foreach (var v in ownedVehicles) if (v != null) best = Mathf.Max(best, v.capacity);
            return best;
        }
        public OriginData origin;
        public readonly Inventory cargo = new Inventory();
        public readonly TradeLedger ledger = new TradeLedger();
        public readonly ReputationState reputation = new ReputationState();
        public readonly TradeActivity tradeActivity = new TradeActivity();
        public readonly WarehouseStore warehouse = new WarehouseStore();
        /// <summary>맡은 배달 의뢰 (짐 무게에 들어간다)</summary>
        public readonly List<Contract> contracts = new List<Contract>();

        [Tooltip("달리기 체력 0~1")] public float stamina = 1f;
        [Tooltip("짐 흔들림 0~1. 노면·적재 감속의 시각 표현이며 주행 중 낙하는 없다")] public float shake;

        public float Capacity => CapacityOf(vehicle);
        /// <summary>이 운반 수단으로 실을 수 있는 무게. 11/15 고려 강점(짐 +10%, 지게)을 더해 반올림한다 (등짐 10 → 11, 손수레 30 → 33)</summary>
        public float CapacityOf(VehicleData v)
        {
            float c = v != null ? v.capacity : 10f;
            return origin != null && origin.capacityBonus > 0f ? Mathf.Round(c * (1f + origin.capacityBonus)) : c;
        }

        public float ContractWeight
        {
            get
            {
                float w = 0;
                foreach (var c in contracts) if (!c.dropped) w += c.weight;
                return w;
            }
        }

        /// <summary>물건 + 의뢰 짐</summary>
        public float TotalWeight => cargo.Weight + ContractWeight;
        public bool HasAnyCargo => cargo.Weight > 0.01f || ContractWeight > 0.01f;
        public float LoadRatio => Mathf.Clamp01(TotalWeight / Mathf.Max(0.01f, Capacity));
        public bool CanCarry(ItemData item, int count = 1) => TotalWeight + item.weight * count <= Capacity + 0.001f;
        public bool CanCarryWeight(float w) => TotalWeight + w <= Capacity + 0.001f;
    }

    /// <summary>짐. 적재는 무게 하나로만 잰다 (4주 범위).</summary>
    public class Inventory
    {
        readonly Dictionary<ItemData, int> items = new Dictionary<ItemData, int>();
        readonly Dictionary<ItemData, float> totalCost = new Dictionary<ItemData, float>(); // 이익 계산용 (산 값의 합)

        public IEnumerable<KeyValuePair<ItemData, int>> Items => items;
        public float TotalCost(ItemData item) => totalCost.TryGetValue(item, out var t) ? t : 0f;
        public void Clear() { items.Clear(); totalCost.Clear(); }

        public int Count(ItemData item) => item != null && items.TryGetValue(item, out var n) ? n : 0;

        public float Weight
        {
            get
            {
                float w = 0;
                foreach (var kv in items) w += kv.Key.weight * kv.Value;
                return w;
            }
        }

        /// <summary>한 개 평균 원가. 퀘스트로 받은 물건이나 공짜로 얻은 것은 0.</summary>
        public float AverageCost(ItemData item)
        {
            int c = Count(item);
            return c > 0 && totalCost.TryGetValue(item, out var t) ? t / c : 0f;
        }

        public void Add(ItemData item, int count = 1, float unitCost = 0f)
        {
            items[item] = Count(item) + count;
            totalCost.TryGetValue(item, out var t);
            totalCost[item] = t + unitCost * count;
        }

        public bool Remove(ItemData item, int count = 1)
        {
            int c = Count(item);
            if (c < count) return false;
            float avg = AverageCost(item);
            if (c == count) { items.Remove(item); totalCost.Remove(item); }
            else { items[item] = c - count; totalCost[item] = avg * (c - count); }
            return true;
        }
    }
}
