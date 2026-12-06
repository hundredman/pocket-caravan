using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 만국 상인회 초대장 [꾸러미 들고 바로 이동!] → 만국 장터 분수 앞으로 "휘리릭" 순간 이동 (2026-12-05 은인: 플레이어들이 자연스럽게 만국 장터에 모이게).
    /// 떠날 때: 움찔 웅크렸다가 → 깡총 두 번 → 별가루를 두르고 빙글빙글 돌며 떠오르다 → "뿅" 별이 터지며 작아져 사라진다.
    /// 옮길 때: 동그라미가 주인공을 향해 닫히고, 주인공이 꾸러미를 들고 자기 지역 탈것을 타고 날아간다 (12/05 은인: 캐릭터 스타일 살려서).
    ///   아라비아 = 노을 하늘 · 초승달 · 모래 언덕 위 양탄자 / 베네치아 = 밤 석호 · 불 켜진 건물 · 곤돌라 /
    ///   북유럽 = 오로라 · 눈송이 · 눈 언덕 위 썰매 / 고려 = 달밤 · 청사초롱 · 꽃잎 · 몽실 구름.
    /// 미리보기 (개발용): F10 또는 채팅 "/상인회 순간이동" 또는 메뉴 Pocket Caravan/상인회/순간 이동 화면 미리보기 (Play 중). ←→로 네 캐릭터를 바꿔 본다.
    /// 도착: 분수 바로 아래(맵 JSON 칸 45~50, 28~29 중 한 곳, 여럿이 와도 조금씩 흩어진다)에 하늘에서 톡 떨어져 콩 찌그러졌다 펴지고 별 고리가 퍼진다.
    /// 이미 만국 장터에 있으면 씬 이동 없이 같은 연출로 분수 앞에 나타난다. 이동·저장은 GameManager.TravelTo 그대로 (도착 자리만 분수 앞으로 옮긴다).
    /// </summary>
    public class NetGuildWarp : MonoBehaviour
    {
        const string Bazaar = NetGuild.Bazaar;
        const string Spawn = "arabia_central_bazaar_spawn_seam_east_3";
        const int BazaarHeight = 56;
        /// <summary>분수(칸 44~51, 21~26) 바로 아래 광장 칸들 (맵 JSON 칸, 위가 0)</summary>
        static readonly Vector2Int[] Spots =
        {
            new Vector2Int(47, 28), new Vector2Int(48, 28), new Vector2Int(46, 28), new Vector2Int(49, 28),
            new Vector2Int(47, 29), new Vector2Int(48, 29), new Vector2Int(45, 28), new Vector2Int(50, 28),
        };

        static NetGuildWarp inst;
        static bool travelling;   // 우리 연출로 만국 장터에 가는 중 (이동 효과·도착 자리를 이걸로 고른다)
        bool busy;
        System.Action arrived;
        Vector3 arriveScale = Vector3.one;
        Sprite star;
        static Sprite starStatic;

        struct Spark { public Transform t; public SpriteRenderer r; public Vector3 v; public float born, life, spin; }
        readonly List<Spark> sparks = new List<Spark>();
        static readonly Color32[] SparkColors =
        {
            new Color32(255, 222, 120, 255), new Color32(255, 170, 190, 255), new Color32(150, 226, 218, 255), new Color32(255, 255, 255, 255),
        };

        /// <summary>떠나는·도착하는 연출 중 (다른 창이 끼어들지 않게)</summary>
        public static bool Busy => (inst != null && inst.busy) || travelling;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<NetGuildWarp>() != null) return;
            var go = new GameObject("NetGuildWarp");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<NetGuildWarp>();
            TravelTransition.RegisterRoute((from, to) => travelling && to == Bazaar, new WarpTransition());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { travelling = false; }

        void Awake() => inst = this;
        void OnEnable() => GameEvents.MapEntered += OnMap;
        void OnDisable() => GameEvents.MapEntered -= OnMap;

        /// <summary>순간 이동을 시작한다. 못 하면 false (이동 중 등) → 부르는 쪽이 예전처럼 걸어가게 둔다. onArrive = 분수 앞에 내려선 뒤</summary>
        public static bool Go(System.Action onArrive)
        {
            var gm = GameManager.I; var pc = PlayerController.Instance;
            if (inst == null || inst.busy || travelling || gm == null || gm.IsTravelling || pc == null || pc.anim == null) return false;
            inst.arrived = onArrive;
            inst.StartCoroutine(inst.Leave(pc));
            return true;
        }

        // ---------------- 떠나기 ----------------

        IEnumerator Leave(PlayerController pc)
        {
            busy = true;
            bool locked = UIState.TryOpen(this, () => { });
            var body = pc.anim.transform; var motor = pc.GetComponent<PlayerMotor>();
            Vector3 basePos = body.localPosition, baseScale = body.localScale;
            yield return LeaveAnim(pc, body, motor, basePos, baseScale);

            if (locked) UIState.Release(this);
            if (MapRoot.Current != null && MapRoot.Current.mapId == Bazaar)
            {
                // 이미 만국 장터: 씬 이동 없이 분수 앞으로
                body.localPosition = basePos; body.localScale = baseScale;
                PlaceAtFountain(pc);
                yield return Arrive(pc);
                yield break;
            }
            body.localPosition = basePos; body.localScale = baseScale;   // 새 씬의 주인공은 새로 만들어지지만, 혹시 같은 몸을 쓰는 경우를 위해
            travelling = true;
            GameManager.I.TravelTo(Bazaar, Spawn, 0f, Vector2Int.down);
            busy = false;
        }

        /// <summary>떠나는 연출만 (움찔 → 깡총 두 번 → 빙글빙글 떠오르기 → 뿅). 끝나면 몸이 작아져 안 보인다. 실제 이동과 미리보기가 같이 쓴다</summary>
        IEnumerator LeaveAnim(PlayerController pc, Transform body, PlayerMotor motor, Vector3 basePos, Vector3 baseScale)
        {
            Face(pc, motor, Vector2Int.down);
            Sfx.Play("open", .5f);

            // 1) 움찔 웅크리기
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .22f)
            {
                float k = Mathf.Sin(t * Mathf.PI * .5f);
                body.localScale = Vector3.Scale(baseScale, new Vector3(1f + .14f * k, 1f - .2f * k, 1f));
                yield return null;
            }
            // 2) 깡총 두 번 (땅에 닿을 때마다 별가루 톡)
            for (int hop = 0; hop < 2; hop++)
            {
                Sfx.Play("hover", .45f);
                for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .24f)
                {
                    float lift = Mathf.Sin(t * Mathf.PI) * .42f;
                    float stretch = 1f + .12f * Mathf.Sin(t * Mathf.PI);
                    body.localPosition = basePos + new Vector3(0f, Snap(lift), 0f);
                    body.localScale = Vector3.Scale(baseScale, new Vector3(2f - stretch, stretch, 1f));
                    yield return null;
                }
                body.localPosition = basePos; body.localScale = baseScale;
                Burst(pc.transform.position + new Vector3(0f, -.3f, 0f), 4, .9f, body);
            }
            // 3) 별가루를 두르고 빙글빙글 떠오르기 (앞·왼·뒤·오른, 점점 빨리)
            var dirs = new[] { Vector2Int.down, Vector2Int.left, Vector2Int.up, Vector2Int.right };
            float spinT = 0f, step = .11f, nextTurn = 0f; int d = 0;
            Sfx.Play("levelup", .32f);
            while (spinT < .85f)
            {
                spinT += Time.unscaledDeltaTime;
                if (spinT >= nextTurn) { Face(pc, motor, dirs[d++ % 4]); nextTurn += step; step = Mathf.Max(.045f, step * .84f); }
                body.localPosition = basePos + new Vector3(0f, Snap(Mathf.SmoothStep(0f, .55f, spinT / .85f)), 0f);
                if (Random.value < .45f) Orbit(pc.transform.position + new Vector3(0f, .35f + spinT * .5f, 0f), body);
                yield return null;
            }
            // 4) "뿅!" 별이 터지며 작아져 사라진다
            Sfx.Play("coin", .55f);
            Burst(pc.transform.position + new Vector3(0f, .85f, 0f), 14, 2.4f, body);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .16f)
            {
                body.localScale = baseScale * (1f - t);
                body.localPosition = basePos + new Vector3(0f, Snap(.55f + .35f * t), 0f);
                yield return null;
            }
            body.localScale = Vector3.zero;
            yield return Wait(.28f);
        }

        // ---------------- 도착 ----------------

        void OnMap(string map)
        {
            if (!travelling) return;
            travelling = false;
            if (map != Bazaar) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.anim == null) return;
            PlaceAtFountain(pc);
            arriveScale = pc.anim.transform.localScale;
            pc.anim.transform.localScale = Vector3.zero;   // 덮개가 걷히는 동안은 아직 하늘 위
            StartCoroutine(ArriveAfterReveal(pc));
        }

        IEnumerator ArriveAfterReveal(PlayerController pc)
        {
            busy = true;
            while (GameManager.I != null && GameManager.I.IsTravelling) yield return null;
            yield return Arrive(pc);
        }

        static void PlaceAtFountain(PlayerController pc)
        {
            var map = MapRoot.Current; var motor = pc.GetComponent<PlayerMotor>();
            if (map == null || motor == null) return;
            // 여럿이 동시에 와도 겹치지 않게 칸을 하나 고른다 (같은 사람은 늘 같은 칸에서 시작해 조금 흩어진다)
            var net = NetClient.I;
            int seed = net != null && !string.IsNullOrEmpty(net.MyId) ? Mathf.Abs(net.MyId.GetHashCode()) : Random.Range(0, 999);
            var c = Spots[seed % Spots.Length];
            motor.Teleport(map.CellCenter(new Vector3Int(c.x, BazaarHeight - 1 - c.y, 0)), Vector2Int.down);
            var cam = FindAnyObjectByType<CameraFollow>();
            if (cam != null) cam.SnapNow();
        }

        IEnumerator Arrive(PlayerController pc) => ArriveCore(pc, true);

        /// <summary>도착 연출: 하늘에서 톡 → 콩 찌그러졌다 펴짐 + 별 고리 → 반가운 깡총. lockUI = 그동안 다른 창·움직임을 막는다 (미리보기는 이미 막고 있다)</summary>
        IEnumerator ArriveCore(PlayerController pc, bool lockUI)
        {
            busy = true;
            bool locked = lockUI && UIState.TryOpen(this, () => { });
            var body = pc.anim.transform; var motor = pc.GetComponent<PlayerMotor>();
            Vector3 basePos = body.localPosition, baseScale = body.localScale == Vector3.zero ? arriveScale : body.localScale;
            if (basePos.y > 2f) basePos.y = 0f;
            Face(pc, motor, Vector2Int.down);

            // 하늘에서 톡: 위에서 떨어지며 별 꼬리를 남긴다
            body.localScale = baseScale;
            Sfx.Play("hover", .5f);
            const float From = 3.2f, Fall = .42f;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Fall)
            {
                float y = From * (1f - t * t);
                body.localPosition = basePos + new Vector3(0f, Snap(y), 0f);
                body.localScale = Vector3.Scale(baseScale, new Vector3(.9f, 1.12f, 1f));
                if (Random.value < .6f) Trail(pc.transform.position + new Vector3(Random.Range(-.25f, .25f), y + .4f, 0f), body);
                yield return null;
            }
            body.localPosition = basePos;
            // 콩! 찌그러졌다가 통 튀어 펴진다 + 별 고리
            Sfx.Play("drop", .55f);
            Ring(pc.transform.position + new Vector3(0f, -.2f, 0f), body);
            float[] squash = { .62f, 1.16f, .94f, 1.03f, 1f };
            for (int i = 0; i < squash.Length; i++)
            {
                var goal = Vector3.Scale(baseScale, new Vector3(2f - squash[i], squash[i], 1f));
                var from = body.localScale;
                for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .07f) { body.localScale = Vector3.Lerp(from, goal, t); yield return null; }
            }
            body.localScale = baseScale;
            // 반가운 깡총 한 번
            yield return Wait(.12f);
            Sfx.Play("success", .45f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / .26f)
            {
                body.localPosition = basePos + new Vector3(0f, Snap(Mathf.Sin(t * Mathf.PI) * .38f), 0f);
                yield return null;
            }
            body.localPosition = basePos;
            Burst(pc.transform.position + new Vector3(0f, .9f, 0f), 6, 1.2f, body);
            if (locked) UIState.Release(this);
            busy = false;
            var done = arrived; arrived = null;
            done?.Invoke();
        }

        // ---------------- 도움 ----------------

        static float Snap(float v) => Mathf.Round(v * 16f) / 16f;   // 도트 한 칸(1/16) 단위로
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        static void Face(PlayerController pc, PlayerMotor motor, Vector2Int dir)
        {
            if (motor != null) motor.Teleport(pc.transform.position, dir);
            if (pc.anim != null) pc.anim.facing = dir;
        }

        Sprite Star()
        {
            if (star != null) return star;
            if (starStatic != null) return star = starStatic;
            // 5x5 도트 별 (+ 모양, 가운데 밝게)
            var tex = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++) tex.SetPixel(x, y, clear);
            for (int i = 0; i < 5; i++) { tex.SetPixel(2, i, Color.white); tex.SetPixel(i, 2, Color.white); }
            tex.SetPixel(1, 1, new Color(1, 1, 1, .45f)); tex.SetPixel(3, 3, new Color(1, 1, 1, .45f));
            tex.SetPixel(1, 3, new Color(1, 1, 1, .45f)); tex.SetPixel(3, 1, new Color(1, 1, 1, .45f));
            tex.Apply();
            return star = starStatic = Sprite.Create(tex, new Rect(0, 0, 5, 5), new Vector2(.5f, .5f), 16f);
        }

        void Add(Vector3 at, Vector3 v, float life, Transform near)
        {
            var go = new GameObject("별가루");
            go.transform.position = at;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = Star();
            r.color = SparkColors[Random.Range(0, SparkColors.Length)];
            var mine = near != null ? near.GetComponent<SpriteRenderer>() : null;
            if (mine != null) { r.sortingLayerID = mine.sortingLayerID; r.sortingOrder = mine.sortingOrder + 5; }
            else r.sortingOrder = 60;
            sparks.Add(new Spark { t = go.transform, r = r, v = v, born = Time.unscaledTime, life = life, spin = Random.Range(0f, 6.28f) });
        }

        void Burst(Vector3 at, int n, float speed, Transform near)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * .6f) / n * Mathf.PI * 2f;
                Add(at, new Vector3(Mathf.Cos(a), Mathf.Sin(a) * .8f + .4f, 0f) * speed * Random.Range(.6f, 1f), Random.Range(.45f, .75f), near);
            }
        }

        void Orbit(Vector3 at, Transform near)
        {
            float a = Random.value * Mathf.PI * 2f;
            Add(at + new Vector3(Mathf.Cos(a) * .55f, Mathf.Sin(a) * .25f, 0f), new Vector3(-Mathf.Sin(a), .6f, 0f) * .8f, .5f, near);
        }

        void Trail(Vector3 at, Transform near) => Add(at, new Vector3(Random.Range(-.3f, .3f), .5f, 0f), .35f, near);

        void Ring(Vector3 at, Transform near)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Add(at, new Vector3(Mathf.Cos(a) * 1.9f, Mathf.Sin(a) * .7f, 0f), .55f, near);
            }
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                float k = (now - s.born) / s.life;
                if (s.t == null || k >= 1f) { if (s.t != null) Destroy(s.t.gameObject); sparks.RemoveAt(i); continue; }
                s.v *= 1f - 2.2f * dt;
                s.v.y -= .6f * dt;
                s.t.position += s.v * dt;
                float tw = .75f + .25f * Mathf.Sin(now * 22f + s.spin);
                s.t.localScale = Vector3.one * (1f - k * .6f) * tw;
                var c = s.r.color; c.a = 1f - k * k; s.r.color = c;
                sparks[i] = s;
            }
        }

        // ---------------- 이동 화면 (캐릭터·지역마다 다른 그림) ----------------

        public enum Theme { Arabia, Venice, North, Goryeo }
        static readonly string[] ThemeRegion = { "아라비아", "베네치아", "북유럽", "고려" };

        static Theme ThemeOf(string region)
        {
            int i = System.Array.IndexOf(ThemeRegion, region);
            return i >= 0 ? (Theme)i : Theme.Arabia;
        }

        /// <summary>지금 주인공의 지역 (출신으로 고른 StartChoices의 region)</summary>
        static Theme CurrentTheme()
        {
            var gm = GameManager.I; var all = StartChoices.Get();
            var origin = gm != null && gm.Player != null ? gm.Player.origin : null;
            var c = all != null && origin != null ? all.choices.Find(x => x.origin == origin) : null;
            return ThemeOf(c != null ? c.region : null);
        }

        static Sprite[] CurrentFrames()
        {
            var gm = GameManager.I;
            var origin = gm != null && gm.Player != null ? gm.Player.origin : null;
            if (PlayerAppearance.HasFrames(origin)) return origin.playerFrames;
            var pc = PlayerController.Instance;
            return pc != null && pc.anim != null ? pc.anim.frames : null;
        }

        /// <summary>지역 고르기 화면의 네 주인공 (미리보기용)</summary>
        static Sprite[] FramesFor(Theme t)
        {
            var all = StartChoices.Get();
            var c = all != null ? all.choices.Find(x => x.region == ThemeRegion[(int)t] && PlayerAppearance.HasFrames(x.origin)) : null;
            return c != null ? c.origin.playerFrames : CurrentFrames();
        }

        static string NameFor(Theme t)
        {
            var all = StartChoices.Get();
            var c = all != null ? all.choices.Find(x => x.region == ThemeRegion[(int)t]) : null;
            return c != null && !string.IsNullOrEmpty(c.animal) ? $"{ThemeRegion[(int)t]} · {c.animal}" : ThemeRegion[(int)t];
        }

        /// <summary>밤하늘 동그라미가 닫히고 → 주인공이 자기 지역 탈것을 타고 날아간다 → 분수 앞에서 동그라미가 열린다</summary>
        class WarpTransition : TravelTransition
        {
            public override float CoverSeconds => Painter.Cover;
            public override float RevealSeconds => Painter.Reveal;
            public override float MinHoldSeconds => 1.6f;
            public override bool ShowArrivalNotice => true;
            Theme theme; Sprite[] frames;
            public override void Begin(string fromMap, string toMap) { theme = CurrentTheme(); frames = CurrentFrames(); }
            public override void Draw(float cover, bool covering, string nextName, float heldFor)
            {
                if (Event.current.type != EventType.Repaint) return;
                Painter.Paint(cover, theme, frames);
            }
        }

        /// <summary>그림 그리기 (이동 화면과 미리보기가 같이 쓴다). 가상 화면(높이 360) 좌표</summary>
        static class Painter
        {
            public const float Cover = .42f, Reveal = .5f;
            struct Look { public Color32 top, bottom, iris, accent, text, sub; public string title; }
            static readonly Look[] Looks =
            {
                new Look { top = C(52, 36, 88), bottom = C(236, 138, 92), iris = C(52, 36, 88), accent = C(255, 214, 120), text = C(255, 246, 226), sub = C(255, 214, 120), title = "휘리릭~ 양탄자 타고 만국 장터로!" },
                new Look { top = C(22, 40, 84), bottom = C(54, 92, 150), iris = C(22, 40, 84), accent = C(255, 226, 150), text = C(240, 248, 255), sub = C(255, 226, 150), title = "둥실둥실~ 곤돌라 타고 만국 장터로!" },
                new Look { top = C(14, 30, 52), bottom = C(40, 70, 96), iris = C(14, 30, 52), accent = C(140, 240, 200), text = C(240, 252, 255), sub = C(140, 240, 200), title = "씽씽~ 썰매 타고 만국 장터로!" },
                new Look { top = C(40, 44, 92), bottom = C(232, 170, 186), iris = C(40, 44, 92), accent = C(255, 196, 208), text = C(255, 248, 240), sub = C(255, 196, 208), title = "두둥실~ 구름 타고 만국 장터로!" },
            };
            static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
            static Texture2D hole, disc;
            static readonly Vector3[] Rnd = new Vector3[40];

            static void Build()
            {
                var rng = new System.Random(1205);
                for (int i = 0; i < Rnd.Length; i++) Rnd[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                hole = Circle(true); disc = Circle(false);
            }

            static Texture2D Circle(bool holeInside)
            {
                const int N = 96;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                        bool inside = dx * dx + dy * dy <= 1f;
                        t.SetPixel(x, y, new Color(1, 1, 1, inside != holeInside ? 1f : 0f));
                    }
                t.Apply();
                return t;
            }

            public static void Paint(float cover, Theme theme, Sprite[] frames)
            {
                if (hole == null) Build();
                UIStyle.Begin();
                var L = Looks[(int)theme];
                float W = UIStyle.VirtualWidth, H = UIStyle.VirtualHeight;
                var center = new Vector2(W / 2f, H / 2f - 6f);   // 카메라가 주인공을 가운데에 둔다
                float k = Mathf.Clamp01(cover);
                k = k * k * (3f - 2f * k);
                float r = (1f - k) * Mathf.Sqrt(W * W + H * H) * .55f;
                if (r <= .5f) Fill(new Rect(0, 0, W, H), L.iris, 1f);
                else
                {
                    var hr = new Rect(Mathf.Round(center.x - r), Mathf.Round(center.y - r), Mathf.Round(r * 2f), Mathf.Round(r * 2f));
                    Fill(new Rect(0, 0, W, Mathf.Max(0, hr.yMin)), L.iris, 1f);
                    Fill(new Rect(0, hr.yMax, W, Mathf.Max(0, H - hr.yMax)), L.iris, 1f);
                    Fill(new Rect(0, hr.yMin, Mathf.Max(0, hr.xMin), hr.height), L.iris, 1f);
                    Fill(new Rect(hr.xMax, hr.yMin, Mathf.Max(0, W - hr.xMax), hr.height), L.iris, 1f);
                    Tex(hr, hole, L.iris, 1f);
                }
                if (k < .55f) return;
                float a = Mathf.InverseLerp(.55f, 1f, k);
                float now = Time.realtimeSinceStartup;
                // 하늘 (위 → 아래 색이 번진다)
                const int Bands = 18;
                for (int i = 0; i < Bands; i++)
                    Fill(new Rect(0, Mathf.Floor(i * H / Bands), W, Mathf.Ceil(H / Bands) + 1f), Color32.Lerp(L.top, L.bottom, i / (float)(Bands - 1)), a);
                switch (theme)
                {
                    case Theme.Arabia: Arabia(W, H, now, a, L); break;
                    case Theme.Venice: Venice(W, H, now, a, L); break;
                    case Theme.North: North(W, H, now, a, L); break;
                    default: Goryeo(W, H, now, a, L); break;
                }
                // 12/05 은인: 이동할 때는 내 캐릭터만 (다른 지역 캐릭터는 넣지 않는다)
                float bob = Mathf.Round(Mathf.Sin(now * 3.2f) * 4f);
                Rider(theme, frames, new Vector2(Mathf.Round(W / 2f), Mathf.Round(H / 2f + 8f + bob)), now, a, 1f, L.text);
                // 글씨
                float tb = Mathf.Round(Mathf.Sin(now * 3f) * 2f);
                CuteUI.LabelCenter(W / 2f, H / 2f + 64f + tb, L.title, Alpha(L.text, a), false, true);
                CuteUI.LabelCenter(W / 2f, H / 2f + 84f, "분수 앞에서 만나요", Alpha(L.sub, a), true, false);
            }

            // ---- 탈것을 탄 캐릭터 한 명 (scale: 1 = 내 캐릭터 크기) ----
            static void Rider(Theme t, Sprite[] frames, Vector2 feet, float now, float a, float scale, Color32 wind)
            {
                var keep = GUI.matrix;
                if (!Mathf.Approximately(scale, 1f)) GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), feet);
                for (int i = 0; i < 4; i++)   // 뒤로 흐르는 바람 줄
                {
                    float sx = Mathf.Repeat(now * 260f + i * 47f, 140f);
                    Fill(new Rect(feet.x - 70f - sx, feet.y - 34f + i * 9f, 18f + i * 4f, 1f), wind, a * .55f * (1f - sx / 140f));
                }
                if (t == Theme.Goryeo) Cloud(feet, now, a);
                Character(frames, feet, now, a, t);
                if (t == Theme.Arabia) Carpet(feet, now, a);
                else if (t == Theme.Venice) Gondola(feet, now, a);
                else if (t == Theme.North) Sled(feet, now, a);
                GUI.matrix = keep;
            }

            // ---- 주인공 ----
            static void Character(Sprite[] frames, Vector2 feet, float now, float a, Theme theme)
            {
                Sprite s = null;
                if (frames != null && frames.Length >= 16)
                {
                    // 12/05 은인: 모두 오른쪽(가는 쪽)을 본다. 오른쪽 걸음(12~15)
                    s = frames[12 + Mathf.FloorToInt(now * 6f) % 4];
                }
                const float Scale = 3f;
                float w = s != null ? s.rect.width * Scale : 48f, h = s != null ? s.rect.height * Scale : 60f;
                var rect = new Rect(Mathf.Round(feet.x - w / 2f), Mathf.Round(feet.y - h - 4f), w, h);
                if (s != null)
                {
                    var tex = s.texture; var tr = s.textureRect;
                    var old = GUI.color; GUI.color = new Color(1, 1, 1, a);
                    GUI.DrawTextureWithTexCoords(rect, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
                    GUI.color = old;
                }
                // 꾸러미 (리본 묶은 상자): 12/05 캐릭터를 가리지 않게 등 뒤(왼쪽) 탈것 위에 싣는다
                float px = rect.xMin - 16f, pyy = Mathf.Round(feet.y - 15f);
                Fill(new Rect(px, pyy, 14f, 11f), C(214, 160, 96), a);
                Fill(new Rect(px, pyy, 14f, 2f), C(236, 192, 128), a);
                Fill(new Rect(px + 6f, pyy, 2f, 11f), C(176, 72, 46), a);
                Fill(new Rect(px + 3f, pyy - 3f, 3f, 3f), C(176, 72, 46), a);
                Fill(new Rect(px + 8f, pyy - 3f, 3f, 3f), C(176, 72, 46), a);
            }

            // ---- 탈것 ----
            static void Carpet(Vector2 feet, float now, float a)
            {
                // 붉은 양탄자: 펄럭이는 물결, 금색 테두리, 양끝 술
                const float Wd = 84f; float x0 = feet.x - Wd / 2f;
                for (int i = 0; i < Wd; i += 4)
                {
                    float wave = Mathf.Round(Mathf.Sin(now * 9f - i * .12f) * 2f);
                    Fill(new Rect(x0 + i, feet.y - 3f + wave, 4f, 8f), C(176, 56, 52), a);
                    Fill(new Rect(x0 + i, feet.y - 3f + wave, 4f, 1f), C(255, 206, 110), a);
                    Fill(new Rect(x0 + i, feet.y + 4f + wave, 4f, 1f), C(255, 206, 110), a);
                    if ((i / 4) % 3 == 1) Fill(new Rect(x0 + i + 1f, feet.y + wave, 2f, 2f), C(255, 206, 110), a);
                }
                for (int j = 0; j < 4; j++)
                {
                    float wl = Mathf.Round(Mathf.Sin(now * 9f) * 2f), wr = Mathf.Round(Mathf.Sin(now * 9f - Wd * .12f) * 2f);
                    Fill(new Rect(x0 - 3f, feet.y - 2f + j * 2f + wl, 3f, 1f), C(255, 206, 110), a);
                    Fill(new Rect(x0 + Wd, feet.y - 2f + j * 2f + wr, 3f, 1f), C(255, 206, 110), a);
                }
            }

            static void Gondola(Vector2 feet, float now, float a)
            {
                // 검은 곤돌라: 길쭉한 배, 앞머리(페로) 위로, 금색 줄. 아래엔 물결
                var hull = C(30, 26, 36);
                Fill(new Rect(feet.x - 44f, feet.y - 2f, 88f, 7f), hull, a);
                Fill(new Rect(feet.x - 40f, feet.y + 5f, 80f, 3f), hull, a);
                Fill(new Rect(feet.x - 44f, feet.y - 1f, 88f, 1f), C(214, 176, 90), a);
                for (int i = 0; i < 4; i++) Fill(new Rect(feet.x + 44f + i * 2f, feet.y - 3f - i * 3f, 3f, 4f), hull, a);   // 앞머리
                Fill(new Rect(feet.x + 50f, feet.y - 16f, 5f, 2f), C(214, 176, 90), a);
                for (int i = 0; i < 3; i++) Fill(new Rect(feet.x - 48f - i * 2f, feet.y - 3f - i * 2f, 3f, 3f), hull, a);  // 뒷머리
                Fill(new Rect(feet.x - 30f, feet.y - 30f, 2f, 30f), C(120, 82, 52), a);   // 노
                for (int i = 0; i < 6; i++)
                {
                    float wx = Mathf.Repeat(now * 50f + i * 23f, 130f);
                    Fill(new Rect(feet.x - 65f + wx, feet.y + 12f + (i % 2) * 4f, 12f, 1f), C(180, 214, 240), a * (1f - wx / 130f));
                }
            }

            static void Sled(Vector2 feet, float now, float a)
            {
                // 나무 썰매: 판자 두 줄, 앞이 말려 올라간 날, 눈가루
                var wood = C(150, 98, 58); var runner = C(214, 226, 236);
                Fill(new Rect(feet.x - 36f, feet.y - 2f, 72f, 5f), wood, a);
                Fill(new Rect(feet.x - 36f, feet.y - 2f, 72f, 1f), C(186, 130, 82), a);
                Fill(new Rect(feet.x - 30f, feet.y + 3f, 3f, 5f), wood, a);
                Fill(new Rect(feet.x + 26f, feet.y + 3f, 3f, 5f), wood, a);
                Fill(new Rect(feet.x - 40f, feet.y + 8f, 82f, 2f), runner, a);
                for (int i = 0; i < 4; i++) Fill(new Rect(feet.x + 42f + i, feet.y + 7f - i * 3f, 2f, 3f), runner, a);
                for (int i = 0; i < 8; i++)
                {
                    float sx = Mathf.Repeat(now * 120f + i * 17f, 90f);
                    Fill(new Rect(feet.x - 44f - sx, feet.y + 6f - (i % 3) * 3f - sx * .08f, 2f, 2f), C(255, 255, 255), a * (1f - sx / 90f));
                }
            }

            static void Cloud(Vector2 feet, float now, float a)
            {
                // 몽실몽실 구름 (발밑), 살짝 숨 쉬듯 커졌다 작아진다
                float br = Mathf.Round(Mathf.Sin(now * 2.4f) * 2f);
                var c = C(255, 252, 248); var sh = C(236, 214, 226);
                Tex(new Rect(feet.x - 46f, feet.y - 10f - br, 34f + br, 26f), disc, sh, a);
                Tex(new Rect(feet.x - 26f, feet.y - 18f - br, 44f + br, 34f), disc, c, a);
                Tex(new Rect(feet.x + 8f, feet.y - 12f - br, 38f + br, 28f), disc, c, a);
                Tex(new Rect(feet.x - 40f, feet.y - 8f, 30f, 22f), disc, c, a);
                for (int i = 0; i < 3; i++)
                {
                    float sx = Mathf.Repeat(now * 40f + i * 30f, 90f);
                    Tex(new Rect(feet.x - 60f - sx, feet.y + 2f - i * 5f, 10f, 7f), disc, c, a * (1f - sx / 90f));
                }
            }

            // ---- 배경 ----
            static void Twinkle(float W, float H, float now, float a, Color32 c, int n, float maxY)
            {
                for (int i = 0; i < n; i++)
                {
                    var s = Rnd[i];
                    float tw = .5f + .5f * Mathf.Sin(now * (2f + s.z * 3f) + i);
                    Plus(new Vector2(s.x * W, s.y * H * maxY), s.z > .75f ? 2f : 1f, i % 3 == 0 ? c : C(255, 255, 255), a * (.3f + .7f * tw));
                }
            }

            static void Hills(float W, float H, float now, float a, Color32 c, float baseY, float amp, float freq, float speed, float phase)
            {
                for (float x = 0; x < W; x += 3f)
                {
                    float y = baseY + Mathf.Sin((x + now * speed) * freq + phase) * amp + Mathf.Sin((x + now * speed) * freq * 2.3f + phase) * amp * .35f;
                    y = Mathf.Round(y);
                    Fill(new Rect(x, y, 3f, H - y), c, a);
                }
            }

            static void Arabia(float W, float H, float now, float a, Look L)
            {
                Twinkle(W, H, now, a, L.accent, 26, .55f);
                // 초승달
                Tex(new Rect(W * .78f, H * .12f, 34f, 34f), disc, C(255, 226, 150), a);
                Tex(new Rect(W * .78f + 9f, H * .12f - 4f, 32f, 32f), disc, Color32.Lerp(L.top, L.bottom, .1f), a);
                // 모래 언덕 두 겹이 천천히 흘러간다
                Hills(W, H, now, a, C(196, 112, 84), H * .76f, 10f, .012f, 18f, 0f);
                Hills(W, H, now, a, C(160, 84, 70), H * .86f, 8f, .018f, 40f, 2f);
            }

            static void Venice(float W, float H, float now, float a, Look L)
            {
                Twinkle(W, H, now, a, L.accent, 22, .45f);
                Tex(new Rect(W * .16f, H * .1f, 30f, 30f), disc, C(250, 240, 210), a);
                // 먼 건물 그림자 + 창 불빛
                var b = C(30, 46, 86);
                for (int i = 0; i < 14; i++)
                {
                    var s = Rnd[i + 20];
                    float bw = 24f + s.x * 30f, bh = 30f + s.y * 46f, bx = Mathf.Repeat(i * 52f - now * 14f, W + 60f) - 60f;
                    Fill(new Rect(Mathf.Round(bx), Mathf.Round(H * .66f - bh), bw, bh + 4f), b, a);
                    if (s.z > .3f) Fill(new Rect(Mathf.Round(bx + 6f), Mathf.Round(H * .66f - bh + 10f), 3f, 4f), C(255, 214, 130), a * (.6f + .4f * Mathf.Sin(now * 2f + i)));
                }
                // 석호 물결
                Fill(new Rect(0, H * .66f, W, H * .34f), C(24, 54, 102), a);
                for (int i = 0; i < 18; i++)
                {
                    var s = Rnd[i];
                    float wx = Mathf.Repeat(s.x * W - now * 30f * (.5f + s.z), W + 30f) - 30f;
                    Fill(new Rect(Mathf.Round(wx), Mathf.Round(H * .7f + s.y * H * .28f), 10f + s.z * 14f, 1f), C(120, 170, 220), a * .7f);
                }
                Fill(new Rect(W * .16f + 8f, H * .7f, 14f, 1f), C(250, 240, 210), a * .6f);   // 달빛
                Fill(new Rect(W * .16f + 11f, H * .74f, 8f, 1f), C(250, 240, 210), a * .5f);
            }

            static void North(float W, float H, float now, float a, Look L)
            {
                Twinkle(W, H, now, a, C(200, 255, 230), 24, .5f);
                // 오로라: 물결치는 세 띠
                Color32[] ac = { C(110, 240, 180), C(90, 200, 220), C(200, 140, 230) };
                for (int band = 0; band < 3; band++)
                    for (float x = 0; x < W; x += 4f)
                    {
                        float y = H * (.16f + band * .07f) + Mathf.Sin(x * .015f + now * (.7f + band * .2f) + band) * 16f;
                        float hgt = 26f + Mathf.Sin(x * .03f + now * 1.3f + band * 2f) * 10f;
                        Fill(new Rect(x, Mathf.Round(y), 4f, Mathf.Round(hgt)), ac[band], a * (.18f + .1f * Mathf.Sin(x * .05f + now * 2f)));
                    }
                Hills(W, H, now, a, C(214, 230, 240), H * .78f, 9f, .01f, 30f, 1f);
                Hills(W, H, now, a, C(240, 248, 252), H * .88f, 6f, .02f, 70f, 3f);
                // 눈송이
                for (int i = 0; i < 30; i++)
                {
                    var s = Rnd[i];
                    float y = Mathf.Repeat(s.y * H + now * (20f + s.z * 26f), H);
                    float x = Mathf.Repeat(s.x * W - now * 40f + Mathf.Sin(now + i) * 6f, W);
                    Fill(new Rect(Mathf.Round(x), Mathf.Round(y), s.z > .6f ? 2f : 1f, s.z > .6f ? 2f : 1f), C(255, 255, 255), a * .85f);
                }
            }

            static void Goryeo(float W, float H, float now, float a, Look L)
            {
                Twinkle(W, H, now, a, L.accent, 18, .4f);
                Tex(new Rect(W * .74f, H * .1f, 40f, 40f), disc, C(255, 236, 214), a * .95f);
                Hills(W, H, now, a, C(96, 90, 150), H * .7f, 16f, .008f, 10f, 0f);
                Hills(W, H, now, a, C(132, 112, 168), H * .82f, 10f, .014f, 24f, 2f);
                // 청사초롱 (멀리서 흔들)
                for (int i = 0; i < 5; i++)
                {
                    float lx = Mathf.Repeat(i * 140f - now * 20f, W + 40f) - 20f, ly = H * .62f + Mathf.Sin(now * 2f + i) * 3f;
                    Fill(new Rect(Mathf.Round(lx), Mathf.Round(ly), 6f, 8f), i % 2 == 0 ? C(214, 70, 70) : C(70, 96, 190), a);
                    Fill(new Rect(Mathf.Round(lx + 1f), Mathf.Round(ly + 2f), 4f, 4f), C(255, 214, 150), a * .8f);
                }
                // 꽃잎
                for (int i = 0; i < 26; i++)
                {
                    var s = Rnd[i];
                    float y = Mathf.Repeat(s.y * H + now * (16f + s.z * 18f), H);
                    float x = Mathf.Repeat(s.x * W - now * 34f + Mathf.Sin(now * 1.5f + i) * 10f, W);
                    Fill(new Rect(Mathf.Round(x), Mathf.Round(y), 2f, 2f), C(255, 190, 206), a);
                    if (s.z > .5f) Fill(new Rect(Mathf.Round(x + 2f), Mathf.Round(y + 1f), 1f, 1f), C(255, 222, 230), a);
                }
            }

            // ---- 도구 ----
            static Color32 Alpha(Color32 c, float a) { c.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(a)); return c; }
            static void Fill(Rect r, Color32 c, float a)
            {
                if (a <= 0f || r.width <= 0f || r.height <= 0f) return;
                var old = GUI.color; GUI.color = new Color(c.r / 255f, c.g / 255f, c.b / 255f, a);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = old;
            }
            static void Tex(Rect r, Texture2D t, Color32 c, float a)
            {
                if (a <= 0f) return;
                var old = GUI.color; GUI.color = new Color(c.r / 255f, c.g / 255f, c.b / 255f, a);
                GUI.DrawTexture(r, t);
                GUI.color = old;
            }
            static void Plus(Vector2 at, float s, Color32 c, float a)
            {
                float x = Mathf.Round(at.x), y = Mathf.Round(at.y);
                Fill(new Rect(x - s, y, s * 2f + 1f, 1f), c, a);
                Fill(new Rect(x, y - s, 1f, s * 2f + 1f), c, a);
            }
        }

        // ---------------- 미리보기 (개발용: ` 또는 F10 · 채팅 /상인회 순간이동 · 메뉴 Pocket Caravan/상인회/순간 이동 미리보기) ----------------
        // 12/05 은인: 떠나는 동작 → 이동 화면 → 도착 장면까지 한 번에. 맵은 옮기지 않고 지금 자리에서 그대로 보여 준다.
        //   ←→ 이동 화면 캐릭터(지역) 바꾸기 (이동 화면이 떠 있는 동안) · F10/Space 다시 · Esc 닫기

        enum Phase { None, Leaving, Cover, Hold, Reveal, Arriving, Done }
        Phase phase; int previewTheme; float phaseAt;
        const float PreviewHold = 2.4f;

        public static void OpenPreview()
        {
            if (inst == null || inst.busy || travelling) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.anim == null || GameManager.I == null || GameManager.I.IsTravelling) return;
            if (inst.phase == Phase.None && UIState.Blocking) return;
            inst.StopAllCoroutines();
            inst.previewTheme = (int)CurrentTheme();
            inst.StartCoroutine(inst.PreviewRun(pc));
        }

        IEnumerator PreviewRun(PlayerController pc)
        {
            busy = true;
            if (phase == Phase.None && !UIState.TryOpen(this, ClosePreview)) { busy = false; yield break; }
            var body = pc.anim.transform; var motor = pc.GetComponent<PlayerMotor>();
            if (previewBase == null) previewBase = (body.localPosition, body.localScale == Vector3.zero ? Vector3.one : body.localScale);
            body.localPosition = previewBase.Value.pos; body.localScale = previewBase.Value.scale;
            SetPhase(Phase.Leaving);
            yield return LeaveAnim(pc, body, motor, previewBase.Value.pos, previewBase.Value.scale);
            SetPhase(Phase.Cover);
            while (phase != Phase.Arriving) yield return null;   // 덮기 → 날아가기 → 걷기는 OnGUI 시간으로
            body.localPosition = previewBase.Value.pos;
            arriveScale = previewBase.Value.scale;
            body.localScale = Vector3.zero;
            yield return ArriveCore(pc, false);
            SetPhase(Phase.Done);
            busy = false;
        }

        (Vector3 pos, Vector3 scale)? previewBase;

        void SetPhase(Phase p) { phase = p; phaseAt = Time.realtimeSinceStartup; }

        static void ClosePreview()
        {
            if (inst == null || inst.phase == Phase.None) return;
            inst.StopAllCoroutines();
            var pc = PlayerController.Instance;
            if (pc != null && pc.anim != null && inst.previewBase != null) { pc.anim.transform.localPosition = inst.previewBase.Value.pos; pc.anim.transform.localScale = inst.previewBase.Value.scale; }
            inst.previewBase = null;
            inst.phase = Phase.None; inst.busy = false;
            UIState.Release(inst);
        }

        /// <summary>F10 또는 ` (Mac: 1 왼쪽 키, 한글 입력이면 ₩). 12/05 은인: Mac에는 F10이 바로 안 눌린다</summary>
        static bool PreviewKey()
        {
            if (!InputReader.DevKeys || NetChat.IsTyping) return false;
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && (k.f10Key.wasPressedThisFrame || k.backquoteKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.F10) || Input.GetKeyDown(KeyCode.BackQuote);
#endif
        }

        void LateUpdate()
        {
            if (phase == Phase.None) { if (PreviewKey() && !UIState.Blocking && !busy) OpenPreview(); return; }
            if (InputReader.CancelPressed()) { ClosePreview(); return; }
            if (PreviewKey() || (phase == Phase.Done && (InputReader.ConfirmPressed() || InputReader.InteractPressed()))) { OpenPreview(); return; }
            var mv = InputReader.MovePressed();
            if (mv.x != 0 && (phase == Phase.Cover || phase == Phase.Hold)) { previewTheme = (previewTheme + mv.x + 4) % 4; phaseAt = Time.realtimeSinceStartup; phase = Phase.Hold; Sfx.Play("hover", .4f); }
            float t = Time.realtimeSinceStartup - phaseAt;
            if (phase == Phase.Cover && t >= Painter.Cover) SetPhase(Phase.Hold);
            else if (phase == Phase.Hold && t >= PreviewHold) SetPhase(Phase.Reveal);
            else if (phase == Phase.Reveal && t >= Painter.Reveal) SetPhase(Phase.Arriving);
        }

        void OnGUI()
        {
            if (phase == Phase.None) return;
            GUI.depth = -1100;
            float t = Time.realtimeSinceStartup - phaseAt;
            float cover = phase == Phase.Cover ? Mathf.Clamp01(t / Painter.Cover) : phase == Phase.Hold ? 1f
                : phase == Phase.Reveal ? 1f - Mathf.Clamp01(t / Painter.Reveal) : 0f;
            var theme = (Theme)previewTheme;
            if (cover > 0f && Event.current.type == EventType.Repaint) Painter.Paint(cover, theme, FramesFor(theme));
            UIStyle.Begin();
            float W = UIStyle.VirtualWidth;
            string step = phase == Phase.Leaving ? "1. 떠나기" : phase == Phase.Arriving ? "3. 분수 앞 도착" : phase == Phase.Done ? "끝 · Space 다시" : "2. 이동 화면 (←→ 캐릭터)";
            var bar = new Rect(W / 2f - 160f, 8f, 320f, 22f);
            CuteUI.Box(bar, 4, CuteUI.Paper, CuteUI.Ink, 1);
            CuteUI.LabelCenter(bar.center.x, bar.center.y, $"순간 이동 미리보기 · {step} · {NameFor(theme)} · Esc 닫기", CuteUI.Ink, true, false);
        }
    }
}
