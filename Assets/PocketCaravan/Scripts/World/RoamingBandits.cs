using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PocketCaravan
{
    /// <summary>
    /// 12/06 Sam "도적 출몰을 랜덤화할지": 정해 둔 도적 길목(BanditSpot·BanditPlacement·ArabiaBandits)은 그대로 두고,
    /// 그 밖의 길에서도 가끔 떠돌이 도적이 나온다. "외운 길만 피하면 끝"이 되지 않게.
    /// - 장터·사람이 사는 맵(마을)과 만국 장터는 빼고, 두 곳 이상 이어진 길 맵에서만. 본토 서부(center_venice)는 지역 담당이 정한
    ///   "직행로는 밤 도적, 우회로는 안전" 길 고르기 설계라 뺀다.
    /// - 튜토리얼 중이거나, 뺏길 물건(의뢰 물건 빼고)이 기준가 합 MinValue냥 미만이면 안 나온다 (첫 배달 길의 새 상인 보호).
    /// - 확률: 낮 Day · 밤 Night에 짐 값(기준가 합 / 600, 0.5~1.5배)을 곱한다. 한 번 나오면 RoamQuietHours 동안 어디서도 안 나온다.
    /// - 자리: 플레이어에게서 10~22칸 떨어진 길(오솔길 이상) 칸, 출구 칸은 피한다. 쫓기·잡히기·호위·평판 혜택은 Bandit 그대로.
    /// </summary>
    public sealed class RoamingBandits : MonoBehaviour
    {
        public const float Day = 0.12f, Night = 0.3f, MinValue = 150f, RoamQuietHours = 8f;
        const string QuietKey = "bandit:roam";
        static readonly HashSet<string> SkipRegions = new HashSet<string> { "center_venice" };
        static readonly HashSet<string> SkipMaps = new HashSet<string> { "arabia_central_bazaar" };   // 만국 장터: 실행 중에 상인회 노점이 서는 큰 장터 (NetGuild)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<RoamingBandits>() != null) return;
            var go = new GameObject("RoamingBandits");
            DontDestroyOnLoad(go);
            go.AddComponent<RoamingBandits>();
        }

        void OnEnable() => SceneManager.sceneLoaded += OnLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnLoaded;

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            MapRoot root = null;
            foreach (var go in scene.GetRootGameObjects()) { root = go.GetComponentInChildren<MapRoot>(true); if (root != null) break; }
            if (root != null) StartCoroutine(Try(root));
        }

        /// <summary>뺏길 만한 짐 값 (의뢰 물건 빼고 기준가 합)</summary>
        public static float CargoValue(PlayerState p)
        {
            float v = 0;
            foreach (var kv in p.cargo.Items) if (kv.Key != null && !kv.Key.questItem) v += kv.Key.basePrice * kv.Value;
            return v;
        }

        /// <summary>이 맵이 떠돌이 도적이 나올 수 있는 길인지</summary>
        public static bool RoadMap(MapRoot root)
        {
            if (root == null || string.IsNullOrEmpty(root.mapId)) return false;
            if (root.region != null && SkipRegions.Contains(root.region.id)) return false;
            if (SkipMaps.Contains(root.mapId)) return false;
            var world = WorldIndex.Get();
            var info = world != null ? world.Map(root.mapId) : null;
            if (info == null || !string.IsNullOrEmpty(info.town) || info.neighbors.Count < 2) return false;
            foreach (var place in world.places) if (place.mapId == info.mapId) return false;   // 사람(의뢰인·게시판)이 있는 마을
            return true;
        }

        IEnumerator Try(MapRoot root)
        {
            yield return new WaitForSeconds(0.6f);   // 플레이어가 자리 잡고 지역 도적(ArabiaBandits 등)이 먼저 놓인 다음
            var gm = GameManager.I; var player = PlayerController.Instance;
            if (root == null || gm == null || player == null || MapRoot.Current != root) yield break;
            if (StoryGuide.IntroActive || gm.IsTravelling || !RoadMap(root)) yield break;
            if (root.GetComponentsInChildren<Bandit>(true).Length > 0) yield break;   // 정해 둔 길목은 그대로
            if (!gm.BanditReady(root.mapId) || gm.Clock.PlayHours < gm.GetMemo(QuietKey, 0f)) yield break;
            float value = CargoValue(gm.Player);
            if (value < MinValue) yield break;
            float chance = (gm.Clock.Daylight < 0.5f ? Night : Day) * Mathf.Clamp(value / 600f, 0.5f, 1.5f);
            if (Random.value > chance) yield break;

            var cell = PickCell(root, root.WorldToCell(player.transform.position));
            if (cell == null) yield break;
            var prefab = Resources.Load<GameObject>("Bandit/Bandit_north");
            if (prefab == null) yield break;
            var pos = root.CellCenter(cell.Value); pos.z = 0.5f;
            var bandit = Instantiate(prefab, pos, Quaternion.identity, root.transform);
            bandit.name = "떠돌이 도적";
            var b = bandit.GetComponent<Bandit>();
            if (b != null) { b.home = pos; b.sightRange = 6f; }
            bandit.SetActive(true);   // 프리팹은 꺼진 채로 저장돼 있다 (BanditSpot이 켜던 것)
            gm.SetMemo(QuietKey, gm.Clock.PlayHours + RoamQuietHours);
        }

        static Vector3Int? PickCell(MapRoot root, Vector3Int from)
        {
            var roads = RoadGrid.Current;
            var b = root.WorldBounds;
            var min = root.WorldToCell(b.min); var max = root.WorldToCell(b.max);
            var picks = new List<Vector3Int>();
            for (int x = min.x; x <= max.x; x++)
                for (int y = min.y; y <= max.y; y++)
                {
                    var c = new Vector3Int(x, y, 0);
                    int d = Mathf.Abs(c.x - from.x) + Mathf.Abs(c.y - from.y);
                    if (d < 10 || d > 22) continue;
                    if (roads != null && roads.GradeAt(c) < 1) continue;
                    if (!root.IsWalkable(c) || MapExit.At(c) != null) continue;
                    picks.Add(c);
                }
            return picks.Count == 0 ? (Vector3Int?)null : picks[Random.Range(0, picks.Count)];
        }
    }
}
