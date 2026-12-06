using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 12/06 Sam "평판 확인 창도 보여 줘": 평판은 Tab 상태 창에 지금 있는 곳 한 줄뿐이라 다른 지역·혜택을 볼 곳이 없었다.
    /// 여정 수첩(Q)의 "평판" 칸: 지역마다 단계 · 다음 단계까지 막대 · 지금 받는 혜택, 아래에 단계별 혜택 표와 올리는 법.
    /// 문명별 평판 지역은 한 줄씩, 마을별 평판 지역(중간 교역권)은 장부에 적힌(가 본) 마을만.
    /// </summary>
    public static class ReputationBook
    {
        static readonly int[] Minima = { -6000, -3000, 0, 3000, 9000, 21000 };

        struct Row { public string name, sub; public ReputationState.Entry e; public bool here; }

        static List<Row> Rows(GameManager gm)
        {
            var rows = new List<Row>();
            var seenRegion = new HashSet<RegionData>();
            var visited = new HashSet<string>();
            foreach (var q in gm.Player.ledger.Export()) visited.Add(q.town);
            var map = MapRoot.Current;
            string hereTown = map != null ? WorldIndex.Get()?.Map(map.mapId)?.town : null;
            string home = gm.Player.reputation.HomeCivilizationId;
            foreach (var t in gm.Db.towns)
            {
                if (t == null || t.region == null) continue;
                if (t.region.townReputation)
                {
                    if (!visited.Contains(t.id) && t.id != hereTown) continue;
                    rows.Add(new Row { name = t.displayName, sub = t.region.displayName, e = gm.Player.reputation.Get(ReputationScope.Town, t.id), here = t.id == hereTown });
                }
                else if (seenRegion.Add(t.region))
                    rows.Add(new Row { name = t.region.displayName, sub = t.region.id == home ? "고향" : OriginPerks.CivName(OriginPerks.Civ(t.region)),
                        e = gm.Player.reputation.Get(ReputationScope.Civilization, t.region.id), here = map != null && map.region == t.region });
            }
            rows.Sort((a, b) => a.here != b.here ? (a.here ? -1 : 1) : ReputationState.Score(b.e).CompareTo(ReputationState.Score(a.e)));
            return rows;
        }

        static Color32 StageColor(ReputationStanding s) => s <= ReputationStanding.Wary ? CuteUI.Down : s == ReputationStanding.Neutral ? CuteUI.Sub : CuteUI.Up;

        public static float Draw(GameManager gm, float y, float w)
        {
            CuteUI.Label(4, y + 8, "지역별 평판", CuteUI.Sub, true, true);
            y += 18;
            foreach (var r in Rows(gm))
            {
                int stage = (int)r.e.standing;
                float frac = stage >= 5 ? 1f : Mathf.Clamp01((ReputationState.Score(r.e) - Minima[stage]) / (float)(Minima[stage + 1] - Minima[stage]));
                CuteUI.Box(new Rect(0, y, w, 34), 7, r.here ? CuteUI.Paper : CuteUI.Paper2, r.here ? CuteUI.Interact : CuteUI.Line, r.here ? 2 : 1);
                float nx = CuteUI.Label(10, y + 10, r.name, CuteUI.Text, true, true);
                string sub = r.sub == r.name ? "" : r.sub;
                if (r.here) sub = sub.Length > 0 ? sub + " · 지금 여기" : "지금 여기";
                if (sub.Length > 0) CuteUI.Label(nx + 5, y + 10, sub, CuteUI.Sub, true);
                var s = r.e.standing;
                ContractBoard.Pill(w - 10, y + 10, ReputationPerks.Names[stage],
                    s >= ReputationStanding.Friendly ? CuteUI.Interact : s <= ReputationStanding.Wary ? CuteUI.AlertSoft : CuteUI.Paper,
                    s >= ReputationStanding.Friendly ? CuteUI.InteractLo : s <= ReputationStanding.Wary ? CuteUI.Alert : CuteUI.Line,
                    s >= ReputationStanding.Friendly ? CuteUI.White : StageColor(s), true);
                float bx = 10, bw = w * 0.42f;
                CuteUI.Bar(new Rect(bx, y + 22, bw, 6), frac, CuteUI.Load, CuteUI.LoadHi);
                string next = stage >= 5 ? "최고 단계" : $"{ReputationPerks.Names[stage + 1]}까지 {Minima[stage + 1] - ReputationState.Score(r.e):N0}";
                float tx = CuteUI.Label(bx + bw + 6, y + 25, next, CuteUI.Sub, true);
                CuteUI.Label(tx + 8, y + 25, TradeLedgerUI.Fit(ShortPerk(s), w - tx - 18, true, false), StageColor(s), true);
                y += 38;
            }

            y += 4;
            float lx = CuteUI.Label(4, y + 8, "단계별 좋은 점", CuteUI.Sub, true, true);
            CuteUI.Label(lx + 6, y + 8, "위 단계는 아래 단계 것도 모두 받아요", CuteUI.Sub, true);
            y += 18;
            float th = 6 * 16 + 8;
            CuteUI.Box(new Rect(0, y, w, th), 7, CuteUI.Paper2, CuteUI.Line);
            float ry = y + 4;
            for (int i = 5; i >= 0; i--)
            {
                var s = (ReputationStanding)i;
                CuteUI.Label(10, ry + 8, ReputationPerks.Names[i], StageColor(s), true, true);
                CuteUI.Label(44, ry + 8, TradeLedgerUI.Fit(ReputationPerks.Line(s), w - 54, true, false), CuteUI.Text, true);
                ry += 16;
            }
            y += th + 8;

            CuteUI.Label(4, y + 8, "평판 올리는 법", CuteUI.Sub, true, true);
            y += 18;
            string how = "그 지역 장터에서 다른 문명 물건 팔기 · 그 지역 의뢰 끝내기 · 장터 시설 창의 유력자 부탁 (먼 문명 귀한 물건을 바치면 크게 오름)";
            float hh = CuteUI.WrapHeight(how, w - 20, true);
            CuteUI.Box(new Rect(0, y, w, hh + 12), 7, CuteUI.Paper2, CuteUI.Line);
            CuteUI.Wrap(10, y + 6, w - 20, how, CuteUI.Text, true);
            return y + hh + 16;
        }

        /// <summary>줄 오른쪽에 붙는 지금 받는 혜택 (짧게)</summary>
        static string ShortPerk(ReputationStanding s)
        {
            int buy = Mathf.RoundToInt(ReputationPricing.BuyDelta(s) * 100f);
            string price = buy > 0 ? $"사는 값 +{buy}%" : buy < 0 ? $"사는 값 {buy}%" : "";
            if (s >= ReputationStanding.Respected) return price + " · 도적이 비켜 줌";
            if (s >= ReputationStanding.Trusted) return price + " · 나전 · 통행료 절반";
            if (s >= ReputationStanding.Friendly) return price + " · 좌판";
            return price;
        }
    }
}
