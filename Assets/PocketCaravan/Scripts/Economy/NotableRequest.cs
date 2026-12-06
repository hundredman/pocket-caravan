using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 유력자 부탁 (2026-12-06 Sam "도시에 기부해서 평판작… 돈으로 하는 게 아니라 유력자가 구하는 희귀한 물건 같은 것으로, 쉽게 올리지는 못하게").
    /// - 장터마다 그 마을 유력자(고려 향리 어른 · 베네치아 원로 귀족 · 아라비아 셰이크 · 북유럽 족장 · 중앙 대륙 마을 유지)가
    ///   PeriodDays(게임 5일)마다 하나씩, 다른 문명에서 나는 귀한 물건(기준가 MinPrice 이상)을 기준가 합 AskValue만큼(2~4개) 구한다.
    /// - 그 물건을 짐에 넣어 와 장터 시설 창 "유력자 부탁" 카드에서 바치면 물건은 없어지고 평판이 크게 오른다 (큰 기여 × Rewards).
    ///   돈으로는 못 올린다: 먼 문명까지 가서 사 와야 하고, 한 마을에 5일에 한 번뿐이다.
    /// - 고르는 물건: 의뢰 물건이 아니고, 산지 문명이 이 마을과 다른 것 중 기준가 MinPrice 이상. 마을·기간으로 정해져 다시 열어도 같다.
    /// 저장: 공용 메모 notable:{마을 번호}:{기간} = 1 (들어줌). 서버는 쓰지 않는다.
    /// </summary>
    public static class NotableRequest
    {
        public const int PeriodDays = 5, Rewards = 2;   // 큰 기여(250) × 2 = 평판 +500
        public const float MinPrice = 30f, AskValue = 150f;   // 기준가 30냥 이상인 귀한 물건만, 기준가 합이 150냥쯤 되게 (2~4개)

        public struct Ask { public ItemData item; public int count, period; public float hoursLeft; public bool done; public string who; }

        static GameManager GM => GameManager.I;

        public static string Title(TownData town)
        {
            switch (OriginPerks.Civ(town != null ? town.region : null))
            {
                case "goryeo": return "향리 어른";
                case "venice": return "원로 귀족";
                case "arabia": return "셰이크";
                case "north": return "족장";
                default: return "마을 유지";
            }
        }

        public static int Points => ReputationAwards.PointsFor(ReputationSize.Large) * Rewards;

        static int Period(GameManager gm) => Mathf.FloorToInt(gm.Clock.PlayHours / (24f * PeriodDays));
        static string Key(GameManager gm, TownData town, int period) => $"notable:{gm.Db.towns.IndexOf(town)}:{period}";

        /// <summary>이 마을 지금 부탁 (없으면 item null)</summary>
        public static Ask For(TownData town)
        {
            var ask = new Ask { who = Title(town) };
            var gm = GM; if (gm == null || gm.Db == null || town == null || town.region == null) return ask;
            int period = Period(gm);
            var far = new List<ItemData>();
            foreach (var it in gm.Db.items)
                if (it != null && !it.questItem && it.originTown != null && it.originTown.region != null
                    && OriginPerks.Civ(it.originTown.region) != OriginPerks.Civ(town.region)) far.Add(it);
            if (far.Count == 0) return ask;
            far.Sort((a, b) => b.basePrice.CompareTo(a.basePrice));
            int top = 0; while (top < far.Count && far[top].basePrice >= MinPrice) top++;
            if (top == 0) top = Mathf.Max(1, Mathf.CeilToInt(far.Count / 3f));
            uint h = 2166136261;
            foreach (char c in town.id + "|" + period) h = (h ^ c) * 16777619;
            ask.item = far[(int)(h % (uint)top)];
            ask.count = Mathf.Clamp(Mathf.CeilToInt(AskValue / Mathf.Max(1f, ask.item.basePrice)), 2, 4);
            ask.period = period;
            ask.hoursLeft = (period + 1) * 24f * PeriodDays - gm.Clock.PlayHours;
            ask.done = gm.GetMemo(Key(gm, town, period), 0f) > 0f;
            return ask;
        }

        /// <summary>바친다. 성공하면 null, 아니면 까닭</summary>
        public static string Give(TownData town)
        {
            var gm = GM; var ask = For(town);
            if (gm == null || ask.item == null) return "지금은 부탁이 없어요";
            if (ask.done) return "이번 부탁은 이미 들어 드렸어요";
            if (gm.Player.cargo.Count(ask.item) < ask.count) return $"{ask.item.displayName} {ask.count}개가 짐에 있어야 해요";
            // 평판은 저장 실패 때 되돌려지는 묶음 안에서 올리고, 짐·메모는 성공한 뒤에 바꾼다 (짐은 그 묶음이 되돌리지 않는다)
            if (!SavedEconomyChange.Try(gm, () =>
            {
                for (int i = 0; i < Rewards; i++) ReputationAwards.ForTown(town, ReputationSize.Large, 1, "notable:" + town.id);
            })) return SavedEconomyChange.Failure;
            gm.Player.cargo.Remove(ask.item, ask.count);
            gm.SetMemo(Key(gm, town, ask.period), 1f);
            gm.SaveNow();
            Sfx.Play("levelup", .7f);
            return null;
        }
    }
}
