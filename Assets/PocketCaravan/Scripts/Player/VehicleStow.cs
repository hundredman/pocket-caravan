using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 운반 수단 고르기 (V).
    /// - 11/17 팀 피드백 "운반 수단(낙타·수레·썰매)을 넣었다가 다시 꺼낼 수 있게": V로 넣기 · 꺼내기.
    /// - 12/06 Sam "산 탈것을 원하는 대로 골라 쓰게, 짐이 없으면 자유롭게": 산 수단은 모두 남는다 (PlayerState.ownedVehicles, 저장에도 들어간다).
    ///   V를 누르면 등짐(걷기)과 가진 수단 목록이 뜨고, 고른 것으로 바꿔 탄다. 장터 운반 수단 칸의 "가짐 · 타기"도 같은 길(Ride)을 쓴다.
    ///   쓰는 수단(vehicle)만 바꾸므로 짐 한도·속도·그림(손수레·짐말·낙타·썰매)·온라인 모습은 그대로 따라 바뀐다.
    /// - 지금 짐이 고른 수단의 한도보다 많으면 바꿀 수 없다 (짐이 없으면 언제나 자유롭게 바꾼다). 짐을 내던지게 하지 않는다.
    /// - stowedVehicle은 "마지막으로 내린 수단"으로 남겨 옛 빌드가 읽는 저장 칸과 맞춘다.
    /// </summary>
    public sealed class VehicleStow : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<VehicleStow>() != null) return;
            var go = new GameObject("VehicleStow"); DontDestroyOnLoad(go); go.AddComponent<VehicleStow>();
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || MapRoot.Current == null || gm.IsTravelling || UIState.Blocking) return;
            if (InputReader.VehicleTogglePressed()) Open(gm);
        }

        static VehicleData Walk(GameManager gm) => gm.Db.vehicles.Find(v => v != null && v.id == "walk") ?? gm.Db.startVehicle;
        public static bool IsWalk(VehicleData v) => v == null || v.id == "walk";

        /// <summary>등짐 + 가진 수단 (짐 한도 순)</summary>
        public static List<VehicleData> Garage(GameManager gm)
        {
            var p = gm.Player;
            var list = new List<VehicleData>();
            void Add(VehicleData v) { if (v != null && !IsWalk(v) && !list.Contains(v)) list.Add(v); }
            Add(p.vehicle); Add(p.stowedVehicle);
            foreach (var v in p.ownedVehicles) Add(v);
            list.Sort((a, b) => p.CapacityOf(a).CompareTo(p.CapacityOf(b)));
            var walk = Walk(gm);
            if (walk != null) list.Insert(0, walk);
            return list;
        }

        /// <summary>예전 V 동작 (넣기·꺼내기 한 번에). 점검 도구가 부를 수 있게 남긴다</summary>
        public static void Toggle(GameManager gm)
        {
            var p = gm.Player;
            var target = !IsWalk(p.vehicle) ? Walk(gm) : p.stowedVehicle;
            if (target == null) { Notify.Show("가진 운반 수단이 없어요 · 장터에서 살 수 있어요"); Sfx.Play("deny", .55f); return; }
            Notify.Show(Ride(gm, target));
        }

        /// <summary>V: 고르는 창을 연다. 가진 수단이 없으면 알림만</summary>
        public static void Open(GameManager gm)
        {
            var p = gm.Player;
            var garage = Garage(gm);
            if (garage.Count <= 1)
            {
                Notify.Show("가진 운반 수단이 없어요 · 장터에서 살 수 있어요");
                Sfx.Play("deny", .55f);   // 11/19 낮은 나무 "톡톡"
                return;
            }
            var opts = new List<ChoiceMenu.Option>();
            foreach (var v in garage)
            {
                var pick = v;
                float cap = p.CapacityOf(v);
                string name = IsWalk(v) ? "등짐 (걸어가기)" : v.displayName;
                string tail = p.vehicle == v || (IsWalk(v) && IsWalk(p.vehicle)) ? " · <color=#8fe08f>타는 중</color>"
                    : p.TotalWeight > cap + 0.001f ? " · <color=#ff9a8a>짐이 많아 못 바꿔요</color>" : "";
                opts.Add(new ChoiceMenu.Option($"{name} · 짐 {cap:0}{tail}", () => Notify.Show(Ride(gm, pick))));
            }
            ChoiceMenu.Show("운반 수단", $"지금 짐 {p.TotalWeight:0.#} · 짐이 한도 안이면 언제든 바꿔 탈 수 있어요.", opts.ToArray());
            int now = IsWalk(p.vehicle) ? 0 : garage.IndexOf(p.vehicle);
            ChoiceMenu.Select(Mathf.Max(0, now));   // 지금 타는 줄에서 시작
        }

        /// <summary>가진 수단 v로 바꿔 탄다. 결과 문장을 돌려준다 (장터는 자기 칸에, 밖에서는 알림으로)</summary>
        public static string Ride(GameManager gm, VehicleData v)
        {
            var p = gm.Player;
            if (v == null) return "";
            bool walkNow = IsWalk(p.vehicle), walkNext = IsWalk(v);
            if (p.vehicle == v || (walkNow && walkNext)) return walkNext ? "이미 걸어가는 중이에요" : $"이미 {Josa.Eul(v.displayName)} 쓰는 중이에요";
            if (!p.Owns(v)) { Sfx.Play("deny", .55f); return $"{Josa.Eul(v.displayName)} 가지고 있지 않아요"; }
            float cap = p.CapacityOf(v);
            if (p.TotalWeight > cap + 0.001f)
            {
                Sfx.Play("deny", .55f);
                return $"짐이 {p.TotalWeight:0.#}이라 {Josa.Ro(walkNext ? "등짐" : v.displayName)} 바꿀 수 없어요 ({cap:0}까지)";
            }
            var old = p.vehicle;
            p.Own(old);
            if (!walkNow) p.stowedVehicle = old;   // 마지막으로 내린 수단 (옛 저장 칸)
            p.vehicle = v;
            if (p.stowedVehicle == v) p.stowedVehicle = null;
            if (walkNext) { Sfx.Play("move", .6f); return $"{Josa.Eul(old.displayName)} 넣어 두고 걸어가요 · V로 다시 골라요"; }
            Sfx.Play("open", .6f);
            return walkNow ? $"{Josa.Eul(v.displayName)} 꺼냈어요" : $"{Josa.Eul(old.displayName)} 넣어 두고 {Josa.Eul(v.displayName)} 꺼냈어요";
        }
    }
}
