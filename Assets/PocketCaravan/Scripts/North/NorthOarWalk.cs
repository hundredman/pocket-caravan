using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = PocketCaravan.GoryeoPastimes;

namespace PocketCaravan
{
    /// <summary>
    /// 노 위 걷기 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 올라프 트뤼그바손 왕이 저어 가는 배의 노를 밟고 건넜다는 이야기.
    /// 비르카 부두의 긴 배 옆에서, 노가 물 위로 올라온 때 Space로 다음 노에 건너뛴다. 디딘 노가 물에 잠기면 풍덩.
    /// 이물까지 가면 돌아서 고물로. 30초 동안 건넌 노 수가 점수다. 맞는 때는 표시하지 않는다(노가 오르내리는 모습을 보고 맞춘다).
    /// 무대는 고려 놀이 무대(GoryeoPastimes.Stage), 그림 Resources/North/Pastimes (Tools/ArtGen/north_pastimes_art.py).
    /// 저장: 공용 메모 "north:pastime:oars:day" · ":best". 보상은 하루 한 번 소액.
    /// </summary>
    public class NorthOarWalk : G.Stage
    {
        static readonly RegionMemo Memo = new RegionMemo("north:pastime:");
        public static bool DoneToday() => Memo.DoneToday("oars:day");
        static int BestOf() => Mathf.RoundToInt(Memo.Get("oars:best", 0f));

        public override string Id => "oars";
        public override string DisplayName => "긴 배 키잡이";
        public override Kind Category => Kind.Person;
        public override string MapSprite => "";
        public override string Title => "노 위 걷기";
        public override string Where => "비르카 부두 · 긴 배";
        public override string Hint => "노가 물 위로 올라왔을 때 Space로 다음 노에 건너뛰어요. 밟은 노가 물에 잠기면 빠져요. 30초.";
        protected override string Greeter => "긴 배 키잡이";
        protected override string Greeting => "올라프 왕은 저어 가는 배의 노를 밟고 건넜대요.\n한번 해 볼래요? 노가 올라올 때 뛰어요.";
        protected override Sprite BgSprite(string bg) => Resources.Load<Sprite>("North/Pastimes/" + bg);

        const int Oars = 8;
        const float Length = 30f;
        int at, dir = 1, crossed, falls; float hop, fallT; bool falling;
#pragma warning disable 0649
        bool autoForTest;
#pragma warning restore 0649
        protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 건넌 노 {crossed} · 최고 {BestOf()}";
        protected override void Begin() { Fresh(); at = 0; dir = 1; crossed = falls = 0; hop = fallT = 0f; falling = false; }

        float Speed => 3.2f + crossed * .05f;                              // 젓는 빠르기 (건널수록 빨라진다)
        float Up(int i) => Mathf.Sin((t - Ready) * Speed - i * .9f);     // 1이면 물 위로 들림, -1이면 물속
        float PortX(int i) => 72f + i * 32f;
        const float PortY = 81f, WaterY = 92f;
        // 12/06 녹화 점검: 노가 짧아 배 안에 선 것처럼 보여서, 노를 길게 빼고 뱃전 밖 노 자루 중간에 선다
        Vector2 Stand(int i) { float u = Up(i); return new Vector2(PortX(i) + 14f, PortY + 14f - 9f * u); }
        Vector2 Tip(int i) { float u = Up(i); return new Vector2(PortX(i) + 26f, PortY + 26f - 16f * u); }

        protected override void Tick(float dt)
        {
            hop = Mathf.Max(0f, hop - dt * 5f);
            if (!Playing) return;
            if (t - Ready >= Length) { End(); return; }
            if (falling)
            {
                fallT += dt;
                // 배에 다시 올라 같은 노에서 잇는다. 그 노가 물 위로 올라온 뒤에 올라서야 곧바로 또 빠지지 않는다
                if (fallT >= 1.1f && Up(at) > .2f) { falling = false; hop = 1f; }
                return;
            }
            int next = at + dir;
            bool press = autoForTest ? Up(next) > .45f && hop <= 0f : InputReader.InteractPressed();
            if (press)
            {
                hop = 1f;
                if (Up(next) > .2f)
                {
                    at = next; crossed++; Sfx.Play("step", .4f);
                    if (at == Oars - 1 || at == 0) { dir = -dir; Pop("돌아서!", new Vector2(Stand(at).x, 30), CuteUI.Up); Cheer(); }
                }
                else Fall(next);
                return;
            }
            if (Up(at) < -.55f) Fall(at);
        }
        void Fall(int i)
        {
            falling = true; fallT = 0f; falls++; Shake(.6f); Sfx.Play("drop", .55f);
            var s = Stand(i);
            Burst(s.x, WaterY, 10, new Color32(236, 246, 250, 255), 70f, 90f);
            Pop("풍덩!", new Vector2(s.x, WaterY - 60), CuteUI.Down);
        }
        void End()
        {
            int best = BestOf(); bool rec = crossed > best; if (rec) Memo.Set("oars:best", crossed);
            grade = crossed >= 20 ? 3 : crossed >= 12 ? 2 : crossed >= 6 ? 1 : 0;
            Finale(W / 2f, 40f);
            int coins = crossed >= 6 ? Mathf.Min(25, crossed) : 0;
            if (coins > 0 && !DoneToday()) { GameManager.I.Player.money += coins; Memo.MarkToday("oars:day"); result = $"노 {crossed}개를 건넜다! 노잡이들이 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
            else if (coins > 0) result = $"노 {crossed}개를 건넜다! (오늘 몫은 이미 받았다)";
            else result = $"노 {crossed}개… 노가 올라올 때 뛰어야 한다.";
            if (rec) result += " 최고 기록!";
        }

        static readonly Color32 Oar = new Color32(164, 118, 78, 255), OarDark = new Color32(88, 56, 36, 255);
        static Sprite keeperSp;
        protected override void Draw(Rect r)
        {
            Backdrop(r, "bg_longship");
            // 고물의 키잡이
            if (keeperSp == null) keeperSp = NorthUtil.Load("gunnar_r0", new Vector2(.5f, 0f));   // 북유럽 사람 그림은 Texture라 Sprite로 만든다 (한 번만)
            G.Put(keeperSp, 48f, PortY - 4f, 2f, false);
            // 노 (뒤쪽 노부터)
            for (int i = 0; i < Oars; i++)
            {
                var a = new Vector2(PortX(i), PortY); var b = Tip(i);
                int n = 12;
                for (int k = 0; k <= n; k++) { var p = Vector2.Lerp(a, b, k / (float)n); G.F(p.x - 2, p.y - 1, 4, 3, k == n ? OarDark : Oar); }
                G.F(b.x - 3, b.y - 1, 6, 4, OarDark);                         // 노 날
                if (b.y > WaterY && G.Blink(i)) G.F(b.x - 6, WaterY, 12, 1, new Color32(236, 246, 250, 255));
            }
            // 나: 노 위에 서 있거나, 빠져서 물에서 허우적
            if (falling)
            {
                var s = Stand(at);
                float k = Mathf.Clamp01(fallT / .3f);
                if (fallT < .3f) Me(s.x, s.y + k * 20f, true, dir < 0);
                else { G.F(s.x - 9, WaterY - 3, 18, 3, new Color32(236, 246, 250, 255)); }   // 물에서 노가 올라오길 기다린다
            }
            else
            {
                var s = Stand(at) + new Vector2(0f, -Mathf.Sin(hop * Mathf.PI) * 8f);   // 막 건너뛴 참이면 살짝 떠 있다
                Me(s.x, s.y, hop > .3f, dir < 0);
            }
            // 물결 (배 아래)
            G.F(0, WaterY, W, 1, new Color32(140, 176, 196, 255));
            Overlay();
        }

        // ---------------- 자리 ----------------
        // 비르카 동쪽 물가 (밧줄 더미와 말뚝 사이, 화면 보고 고름). 막혀 있으면 근처 빈 칸.
        static readonly (string map, Vector2Int at)[] Places = { ("north_birka", new Vector2Int(44, 24)) };

        class Runner : MonoBehaviour
        {
            void OnEnable() { SceneManager.sceneLoaded += OnLoaded; }
            void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }
            void OnLoaded(Scene s, LoadSceneMode m) => StartCoroutine(PlaceLater());
            System.Collections.IEnumerator PlaceLater()
            {
                yield return null;
                var mr = MapRoot.Current;
                if (mr == null || GameManager.I == null) yield break;
                foreach (var p in Places)
                {
                    if (p.map != mr.mapId) continue;
                    Vector3? pos = null;
                    for (int rad = 0; rad <= 6 && pos == null; rad++)
                        for (int dx = -rad; dx <= rad && pos == null; dx++)
                            for (int dy = -rad; dy <= rad && pos == null; dy++)
                            {
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rad) continue;
                                var c = new Vector3Int(p.at.x + dx, p.at.y + dy, 0);
                                if (mr.IsWalkable(c) && Interactable.At(c) == null) pos = mr.CellCenter(c);
                            }
                    if (pos == null) { Debug.LogWarning($"[북유럽 놀이] {p.map}: 자리가 없다"); continue; }
                    var go = new GameObject("노 위 걷기");
                    go.transform.SetParent(mr.transform, true);
                    go.transform.position = pos.Value;
                    var game = go.AddComponent<NorthOarWalk>();
                    game.blocksMovement = true;
                    var sp = NorthUtil.Load("gunnar_d0", new Vector2(.5f, .5f));
                    if (sp == null) continue;
                    var pic = new GameObject("그림"); pic.transform.SetParent(go.transform, false);
                    pic.transform.localPosition = new Vector2(0f, sp.bounds.extents.y - .4f);
                    var sr = pic.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = 10;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ActivityHints.Rules[typeof(NorthOarWalk)] = _ => ("노 위 걷기", DoneToday());
            if (FindFirstObjectByType<Runner>() != null) return;
            var go = new GameObject("NorthOarWalk");
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }
    }
}
