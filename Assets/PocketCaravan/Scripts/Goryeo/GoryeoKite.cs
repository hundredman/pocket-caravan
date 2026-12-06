using UnityEngine;
using UnityEngine.SceneManagement;

namespace PocketCaravan
{
    public static partial class GoryeoPastimes
    {
        /// <summary>
        /// 연날리기 (2026-12-06, 은샘: 문명별 놀이를 같은 수로). 고려 말 최영이 탐라를 칠 때 연을 띄웠다는 이야기가 전하고,
        /// 정월 연날리기는 오래된 풍속이다. 언덕에서 방패연을 먼 산 능선 위로 띄워 오래 머물게 한다. 40초.
        /// Space를 누르고 있으면 얼레를 감아 연이 오르고, 떼면 줄을 풀어 바람에 맡긴다. 잔바람엔 감아야 오르고,
        /// 센 바람(돌풍)이 올 때 감고 있으면 줄이 팽팽해지다 연이 빙글 돈다. 돌풍은 왼쪽 풀밭부터 눕히며 건너오니 그걸 보고 읽는다.
        /// 언제 감을지는 화면에 표시하지 않는다. 능선 위에 떠 있던 시간이 점수.
        /// 그림: bg_kite·kite·reel (Tools/ArtGen/goryeo_kite_art.py). 아이에게 말을 걸어 시작한다.
        /// </summary>
        public class Kite : Stage
        {
            public override string Id => "kite";
            public override string DisplayName => "연 날리던 아이";
            public override Kind Category => Kind.Person;
            public override string MapSprite => "Pastimes/child";
            public override string Title => "연날리기";
            public override string Where => "언덕 풀밭 · 방패연";
            public override string Hint => "연이 먼 산 위에 떠 있는 동안 점수가 올라요. Space를 꾹 누르면 줄을 감아 오르고, 오래 감거나 센 바람(풀이 누움)에 감으면 빙글!";
            protected override string Greeter => "연 날리던 아이";
            protected override string KeyHint => "Space 꾹";
            protected override string Greeting => "제 방패연 띄워 볼래요? 저 산 너머까지 올리면 최고예요.\n바람이 셀 땐 줄을 풀어 줘야 해요. 안 그러면 빙글 돌아요!";

            const float Length = 40f, High = .6f, FrontSpeed = 240f;   // High: 먼 산 능선 (창 y 60) 위
            float h, tension, spin, down, highT, gustAt, gustLen, gustAmp, tau; int spins;
            bool pulling;
#pragma warning disable 0649
            bool autoForTest;
#pragma warning restore 0649
            protected override string Status => $"남은 {Mathf.Max(0f, Length - Mathf.Max(0f, t - Ready)):0}초 · 높이 뜬 시간 {highT:0}초 · 최고 {Best(Id)}초";
            protected override void Begin()
            {
                Fresh(); h = .22f; tension = spin = down = highT = 0f; spins = 0; tau = 0f; pulling = false;
                gustAt = 3f; gustLen = 1.4f; gustAmp = .55f;
            }

            float MeX => 46f;
            Vector2 Hand => new Vector2(MeX + 12f, Feet - 20f);
            /// <summary>잔바람 (늘 조금씩 오르내린다)</summary>
            float Base(float s) => .45f + .14f * Mathf.Sin(s * .8f) + .08f * Mathf.Sin(s * 2.1f + 1f);
            /// <summary>돌풍 세기 (x=0에서의 시각 s 기준). 오른쪽 자리는 FrontSpeed로 늦게 닿는다</summary>
            float Gust(float s)
            {
                float k = s - gustAt;
                if (k < 0f || k > gustLen + .7f) return 0f;
                float up = Mathf.Clamp01(k / .3f), off = Mathf.Clamp01((gustLen + .7f - k) / .4f);
                return gustAmp * Mathf.Min(up, off);
            }
            float WindAt(float x, float s) => Base(s) + Gust(s - x / FrontSpeed);
            Vector2 KitePos
            {
                get
                {
                    float sway = Mathf.Sin(tau * 1.3f) * 6f * (.5f + h);
                    float bob = Mathf.Sin(tau * 3.1f) * 2f + (tension > .5f ? Mathf.Sin(tau * 40f) * tension : 0f);
                    return new Vector2(150f + h * 150f + sway, 106f - h * 92f + bob);
                }
            }

            protected override void Tick(float dt)
            {
                tau += dt;
                if (!Playing) return;
                float s = t - Ready;
                if (s >= Length) { End(); return; }
                // 다음 돌풍 (지난 돌풍이 다 지나간 뒤 3.5~6초)
                if (s > gustAt + gustLen + 2.4f) { gustAt = s + Random.Range(2.2f, 4.5f); gustLen = Random.Range(1.0f, 1.9f); gustAmp = Random.Range(.45f, .65f); }
                float wk = WindAt(KitePos.x, s);
                if (down > 0f)
                {
                    // 떨어진 연을 다시 띄우는 중
                    down -= dt;
                    if (down <= 0f) { h = .14f; tension = 0f; Sfx.Play("step", .3f); }
                    return;
                }
                if (spin > 0f)
                {
                    spin -= dt; h = Mathf.Max(0f, h - .3f * dt); tension = Mathf.Max(0f, tension - dt);
                    if (h <= 0f) Fall();
                    return;
                }
                pulling = autoForTest ? WindAt(KitePos.x - 50f, s) < .72f && tension < .6f : InputReader.SpaceHeld();   // 돌풍은 왼쪽에서 온다
                if (pulling)
                {
                    // 12/06 모의 실험으로 맞춤: 계속 감기만 하면 빙글, 바람만 보면 절반, 줄과 바람을 같이 보면 거의 내내 뜬다
                    h += (wk - .2f - h * .35f) * .55f * dt;                       // 높을수록 감아도 덜 오른다
                    tension += (.35f + Mathf.Max(0f, wk - .7f) * 8f) * dt;       // 감는 동안 줄이 팽팽해진다. 돌풍엔 금세
                    if (Random.value < dt * 3f) Sfx.Play("step", .12f);
                }
                else
                {
                    h += (wk - .62f) * .5f * dt;
                    tension = Mathf.Max(0f, tension - 1.2f * dt);
                }
                if (tension >= 1f)
                {
                    spin = 1.2f; spins++; tension = .5f; Shake(.5f); Sfx.Play("bump", .45f);
                    Pop("연이 빙글!", KitePos + new Vector2(0f, -22f), CuteUI.Down);
                }
                h = Mathf.Min(1f, h);
                if (h <= 0f) { Fall(); return; }
                if (h >= High)
                {
                    float before = highT; highT += dt;
                    Cheer(.15f);   // 12/06 2차 점검: 점수가 오르는 동안 아이들이 계속 폴짝 (화면만 봐도 지금 오르는 줄 안다)
                    if (Mathf.FloorToInt(highT / 5f) > Mathf.FloorToInt(before / 5f)) { Cheer(); Pop(Shouts[Random.Range(0, Shouts.Length)], new Vector2(70f + Random.Range(0, 3) * 50f, Back - 56f), CuteUI.Text); Sfx.Play("coin", .35f); }
                }
            }
            void Fall()
            {
                h = 0f; down = 1.5f; spin = 0f; Sfx.Play("drop", .4f);
                Pop("연이 떨어졌다…", new Vector2(W / 2f + 60f, 70f), CuteUI.Down);
            }
            void End()
            {
                int secs = Mathf.FloorToInt(highT);
                bool rec = SetBest(Id, secs); grade = secs >= 25 ? 3 : secs >= 15 ? 2 : secs >= 6 ? 1 : 0;
                Finale(W / 2f, 40f);
                int coins = secs >= 8 ? Mathf.Min(25, 5 + Mathf.RoundToInt(secs * .6f)) : 0;
                if (coins > 0 && !DoneToday(Id)) { GameManager.I.Player.money += coins; MarkToday(Id); result = $"연이 {secs}초나 산 위에 떴다! 동네 아이들이 엽전 {coins}냥을 모아 줬다."; Sfx.Play("levelup", .6f); }
                else if (coins > 0) result = $"연이 {secs}초나 산 위에 떴다! (오늘 엽전은 이미 받았다)";
                else result = $"산 위에 {secs}초… 잔바람엔 감고, 센 바람엔 풀어 보자.";
                if (rec) result += " 최고 기록!";
            }

            protected override void Draw(Rect r)
            {
                Backdrop(r, "bg_kite");
                float s = Mathf.Max(0f, t - Ready);
                // 구경꾼: 언덕 아래 아이들과 장꾼
                Fan("Pastimes/child", 0, 104f, Back + 12f);
                Fan(Keeper + "npc_resident_silk", 1, 132f, Back + 6f, false);
                // 풀 (바람 따라 눕는다. 돌풍은 왼쪽부터 건너온다)
                for (int i = 0; i < 44; i++)
                {
                    float x = 4f + i * 8f + (i * 37 % 5), y = Feet + 4f + (i * 13 % 3) * 4f;
                    float w = WindAt(x, s), lean = Mathf.Clamp((w - .35f) * 10f, 0f, 8f);   // 12/06 점검: 잘 안 보여서 크게
                    var c = i % 3 == 0 ? new Color32(82, 124, 66, 255) : new Color32(100, 146, 78, 255);
                    F(x, y - 4f, 2f, 3f, c); F(x + Mathf.Round(lean * .4f), y - 7f, 2f, 3f, c); F(x + Mathf.Round(lean * .8f), y - 10f, 2f, 3f, c); F(x + Mathf.Round(lean), y - 12f, 2f, 2f, c);
                }
                // 돌풍이 지나는 자리에 날리는 풀잎
                float front = (s - gustAt) * FrontSpeed;
                for (int k = 0; k < 8; k++)
                {
                    float lx = front - 8f - k * 22f + Mathf.Sin(s * 9f + k) * 4f;
                    if (lx < 0f || lx > W || Gust(s - lx / FrontSpeed) < .15f) continue;
                    float ly = Feet - 12f - (k * 17 % 44) + Mathf.Sin(s * 7f + k * 2f) * 5f;
                    F(lx, ly, 3f, 2f, k % 2 == 0 ? new Color32(150, 190, 100, 255) : new Color32(210, 196, 120, 255));
                }
                // 나와 얼레
                Me(MeX, Feet, false, false);
                Put(Art("Pastimes/reel"), Hand.x + 2f, Hand.y + 8f, 1.4f, false);   // 12/06 점검: 2배는 몸에 비해 커서 줄였다
                // 연줄: 늘어진 곡선 (팽팽할수록 곧다)
                var kp = KitePos;
                var a = Hand + new Vector2(0f, -4f); var b = kp + new Vector2(0f, -20f);
                float sag = (1f - Mathf.Clamp01(tension)) * (14f + h * 16f);
                int n = 40;
                for (int i = 0; i <= n; i++)
                {
                    float k = i / (float)n; var p = Vector2.Lerp(a, b, k); p.y += Mathf.Sin(k * Mathf.PI) * sag;
                    F(p.x, p.y, 1f, 1f, new Color32(250, 248, 236, 255));
                }
                // 연 (빙글 돌 땐 좌우로 뒤집히듯)
                if (down <= 0f)
                {
                    float sx = spin > 0f ? Mathf.Cos(spin * 18f) : 1f;
                    var kite = Art("Pastimes/kite");
                    Put(kite, kp.x, kp.y, 2f, sx < 0f, Mathf.Max(.15f, Mathf.Abs(sx)), 1f);
                    if (h >= High && spin <= 0f && Blink(0)) { F(kp.x + 12f, kp.y - 24f, 2f, 2f, Gold); F(kp.x - 13f, kp.y - 10f, 2f, 2f, Gold); }   // 산 위에 떴을 때 반짝
                    // 꼬리 (바람에 날린다)
                    for (int i = 1; i <= 5; i++)
                        F(kp.x - i * 3f + Mathf.Sin(tau * 8f - i) * 1.5f, kp.y + i * 3f - 1f, 2f, 2f, i % 2 == 0 ? Red : new Color32(64, 104, 150, 255));
                }
                else Put(Art("Pastimes/kite"), W / 2f + 60f, Feet + 4f, 2f, false, 1f, .5f);   // 풀밭에 떨어진 연
                Overlay();
            }

            // ---------------- 자리 (12/06, 화면 보고 고른 칸) ----------------
            static readonly (string map, Vector2Int at)[] Places = { ("goryeo_jangdan", new Vector2Int(18, 57)) };   // 장단 바닷가 언덕 풀밭 (탁 트여 연 날리기 좋은 자리)

            class KiteRunner : MonoBehaviour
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
                                    if (Free(mr, c)) pos = mr.CellCenter(c);
                                }
                        if (pos == null) { Debug.LogWarning($"[고려 놀이] {p.map}: 연날리기 자리가 없다"); continue; }
                        var go = new GameObject("연날리기");
                        go.transform.SetParent(mr.transform, true);
                        go.transform.position = pos.Value;
                        var game = go.AddComponent<Kite>();
                        game.blocksMovement = true;
                        var sp = Art("Pastimes/child");
                        if (sp != null) Deco(go.transform, sp, new Vector2(0f, sp.bounds.extents.y - .4f), 10);
                        var k = Art("Pastimes/kite");
                        if (k != null) Deco(go.transform, k, new Vector2(.55f, .55f), 11);   // 손에 든 방패연
                    }
                }
            }

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
            static void BootKite()
            {
                ActivityHints.Rules[typeof(Kite)] = _ => ("연날리기", DoneToday("kite"));
                if (FindFirstObjectByType<KiteRunner>() != null) return;
                var go = new GameObject("GoryeoKite");
                DontDestroyOnLoad(go);
                go.AddComponent<KiteRunner>();
            }
        }
    }
}
