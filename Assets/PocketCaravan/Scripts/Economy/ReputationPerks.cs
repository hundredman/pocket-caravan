using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 12/06 Sam "평판/명성 같은 게 올라가면 좋은 점도 추가하고": 단계별로 받는 혜택을 한곳에 모은다.
    /// 있던 것: 사는 값(ReputationPricing.BuyDelta) · 흥정 한도(MaxHaggle) · 우호 좌판(StallSpot) · 신뢰 나전(BuyDenial).
    /// 새로 더한 것 (도적은 그 길이 속한 지역의 평판을 본다):
    /// - 신뢰: 그 지역 도적 통행료 절반 ("저 상단은 건드리면 뒤탈이 크다")
    /// - 존경: 그 지역 도적이 상단을 알아보고 길을 비켜 준다 (쫓아오지 않음)
    /// 수첩(Q) 평판 칸이 이 표를 그대로 보여 준다.
    /// </summary>
    public static class ReputationPerks
    {
        public const ReputationStanding HalfTollFrom = ReputationStanding.Trusted;
        public const ReputationStanding BanditsYieldFrom = ReputationStanding.Respected;

        /// <summary>단계 이름 (ReputationState와 같은 순서)</summary>
        public static readonly string[] Names = { "적대", "경계", "중립", "우호", "신뢰", "존경" };

        /// <summary>단계별 혜택 한 줄 (수첩 평판 칸)</summary>
        public static string Line(ReputationStanding s)
        {
            int buy = Mathf.RoundToInt(ReputationPricing.BuyDelta(s) * 100f);
            int haggle = Mathf.RoundToInt(ReputationPricing.MaxHaggle(s) * 100f);
            string price = buy > 0 ? $"사는 값 +{buy}%" : buy < 0 ? $"사는 값 {buy}%" : "사는 값 그대로";
            var parts = new List<string> { price, haggle > 0 ? $"흥정 최대 {haggle}%" : "흥정 안 받아 줌" };
            // 그 단계에서 새로 생기는 것만 (위 단계는 아래 단계 것을 모두 받는다)
            if (s == ReputationStanding.Friendly) parts.Add("좌판 펴기");
            if (s == ReputationStanding.Trusted) parts.Add("나전 사기 · 도적 통행료 절반");
            if (s == BanditsYieldFrom) parts.Add("도적이 길을 비켜 줌");
            return string.Join(" · ", parts);
        }

        /// <summary>지금 맵(길)이 속한 지역의 평판 단계. 마을별 평판 지역(중간 교역권)은 그 지역 마을 중 가장 높은 단계</summary>
        public static ReputationStanding MapStanding()
        {
            var gm = GameManager.I; var map = MapRoot.Current;
            if (gm == null || map == null || map.region == null) return ReputationStanding.Neutral;
            var region = map.region;
            if (!region.townReputation) return gm.Player.reputation.Get(ReputationScope.Civilization, region.id).standing;
            var best = ReputationStanding.Hostile; bool any = false;
            foreach (var t in gm.Db.towns)
                if (t != null && t.region == region)
                {
                    var s = gm.Player.reputation.Get(ReputationScope.Town, t.id).standing;
                    if (!any || s > best) best = s; any = true;
                }
            return any ? best : ReputationStanding.Neutral;
        }

        public static string MapRegionName()
        {
            var map = MapRoot.Current;
            return map != null && map.region != null ? map.region.displayName : "이 지역";
        }
    }
}
