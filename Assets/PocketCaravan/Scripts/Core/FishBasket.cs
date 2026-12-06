using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 생선 통 (11/25, 전 지역 낚시 공용). 낚은 물고기를 짐으로 가져가는 것은 하루에 Max마리까지.
    /// 그 뒤로 낚은 것은 놓아 주고 크기 기록·도감만 남는다 (낚시가 공짜 교역품을 끝없이 주던 것. 팀 규칙: 미니게임은 교역 수입을 크게 바꾸지 않는다).
    /// 날짜와 마릿수는 GameManager 메모에 있어 저장된다.
    /// 12/06 Sam "보상이 너무 좋은 놀이": 큰 물고기(기준가 BigPrice 이상, 70냥짜리)는 하루 한 마리만 통에 들어간다.
    /// 전에는 큰 물고기 셋을 골라 낚아 하루 210냥(교역 분당 20~40냥의 몇 배)이 됐다. 크기 기록·도감은 그대로 남는다.
    /// </summary>
    public static class FishBasket
    {
        public const int Max = 3;
        public const float BigPrice = 50f;
        const string DayKey = "fishbasket:day", CountKey = "fishbasket:n", BigKey = "fishbasket:bigday";

        public static bool IsBig(ItemData item) => item != null && item.basePrice >= BigPrice;

        /// <summary>오늘 큰 물고기를 이미 담았는지</summary>
        public static bool BigTakenToday
        {
            get { var gm = GameManager.I; return gm != null && Mathf.RoundToInt(gm.GetMemo(BigKey, -1f)) == gm.Clock.day; }
        }

        public static int Left
        {
            get
            {
                var gm = GameManager.I;
                if (gm == null) return 0;
                int n = Mathf.RoundToInt(gm.GetMemo(DayKey, -1f)) == gm.Clock.day ? Mathf.RoundToInt(gm.GetMemo(CountKey)) : 0;
                return Mathf.Max(0, Max - n);
            }
        }

        /// <summary>한 마리 담는다. 통이 찼으면 false</summary>
        public static bool Take()
        {
            var gm = GameManager.I;
            if (gm == null || Left <= 0) return false;
            int n = Max - Left;
            gm.SetMemo(DayKey, gm.Clock.day);
            gm.SetMemo(CountKey, n + 1);
            return true;
        }

        /// <summary>이 물고기를 담는다. 큰 물고기는 하루 한 마리까지. 못 담으면 false (까닭은 RefuseLine)</summary>
        public static bool Take(ItemData item)
        {
            bool big = IsBig(item);
            if (big && BigTakenToday) return false;
            if (!Take()) return false;
            if (big) GameManager.I.SetMemo(BigKey, GameManager.I.Clock.day);
            return true;
        }

        /// <summary>Take(item)이 false였을 때 보여 줄 말</summary>
        public static string RefuseLine(ItemData item) => Left > 0 && IsBig(item) && BigTakenToday ? BigLine : FullLine;

        public const string FullLine = "오늘은 생선 통이 가득 찼다. 이번 것은 놓아 줬다.";
        public const string BigLine = "큰 물고기는 통에 하루 한 마리만 들어간다. 이번 것은 놓아 줬다.";
    }
}
