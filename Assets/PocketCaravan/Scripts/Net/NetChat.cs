using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PocketCaravan
{
    /// <summary>
    /// 온라인 채팅 (2026-10-30, feature/online 7단계).
    /// - 접속 중 Enter: 입력 칸이 열린다 → Enter 보내기 · Esc 닫기. 쓰는 동안은 다른 창처럼 이동이 멈춘다.
    /// - 말은 접속한 모두에게 간다. 같은 맵 사람(나 포함)이 한 말은 머리 위 말풍선으로도 뜬다. 다른 맵 사람 말도 목록에 똑같이 보이고, 이름 옆에 그 맵 이름이 붙는다.
    /// - 8단계: 공유 장터 거래·저장 같은 알림 줄(System)도 같은 목록에 회색으로 남긴다.
    /// - 리액션 명령 (2026-10-31): "/춤"처럼 /로 시작하면 말 대신 리액션을 한다. 모든 지역에서 된다(고려·아라비아는 R 리액션이 없어서).
    ///   내 캐릭터도 같이 움직이고(RemotePlayers.PlaySelf), 같은 맵 사람에게 보인다(NetEmote). "/리액션"이면 목록을 보여 준다.
    /// - 왼쪽 아래(접속 표시 위)에 최근 8줄. 12초 지나면 사라지고, 입력 칸을 열면 다시 보인다.
    /// - 서버가 꺾쇠(&lt;&gt;)를 바꿔 보내므로 남의 말에 글자 꾸미기 태그가 끼어들지 않는다.
    /// 한글 입력: 입력 칸은 NetTextBox(게임이 직접 두벌식으로 조합). Enter를 누르면 두 프레임 뒤에 조합 중인 글자까지 함께 보낸다.
    /// 공용 코드는 읽기만 한다(UIState · UIStyle · PlayerController · GameManager).
    /// </summary>
    public class NetChat : MonoBehaviour
    {
        const int MaxLines = 8, MaxChars = 80;
        const float LineSeconds = 6f, FadeSeconds = 1.5f, LogWidth = 230f;   // 11/13 8 → 6초 (화면 글 줄이기)
        /// <summary>11/11 윤채: 입력하지 않을 때는 최근 몇 줄만 작게 (큰 반투명 상자가 이름표·알림을 가렸다). Enter로 열면 다 보인다</summary>
        const int IdleLines = 3;
        float logW = LogWidth;
        // 11/05 UI B안: 종이 바탕 위 글씨라 진한 색 (전엔 어두운 바탕용 밝은 색)
        const string MeColor = "#1f625e", OtherColor = "#a8541c", DimColor = "#6a5464", ErrorColor = "#d6334f", SystemColor = "#3f7a3a", NoticeColor = "#c0611a";

        class Line { public string text; public float at, seconds; public bool transient; }

        /// <summary>채팅 리액션 명령: 아이디 · 보여 줄 이름 · 받아 주는 말(한글·영어)</summary>
        static readonly (string id, string name, string[] words)[] Commands =
        {
            ("bow", "인사", new[] { "인사", "안녕", "bow", "wave", "hi" }),
            ("hop", "깡총", new[] { "깡총", "점프", "hop", "jump" }),
            ("clap", "박수", new[] { "박수", "짝짝", "clap" }),
            ("spin", "빙글", new[] { "빙글", "회전", "spin" }),
            ("dance", "춤", new[] { "춤", "댄스", "dance" }),
            ("love", "하트", new[] { "하트", "사랑", "love", "heart" }),
            ("nap", "낮잠", new[] { "낮잠", "잠", "nap", "sleep" }),
            ("surprise", "놀람", new[] { "놀람", "깜짝", "wow" }),
            ("joy", "기쁨", new[] { "기쁨", "야호", "joy" }),
            ("think", "생각", new[] { "생각", "음", "think" }),
        };
        class Bubble { public string text; public float until, at = -9f; }   // at: 뜬 시각 (11/11 톡 튀어나오게)

        static NetChat inst;
        readonly List<Line> lines = new List<Line>();
        readonly Dictionary<string, Bubble> bubbles = new Dictionary<string, Bubble>();
        readonly List<string> expired = new List<string>();
        bool typing, toldHowTo;
        /// <summary>12/05 채팅 칸에 글을 쓰는 중 (개발용 단축키가 글자 입력과 겹치지 않게)</summary>
        public static bool IsTyping => inst != null && inst.typing;
        readonly NetTextBox box = new NetTextBox(MaxChars);
        int sendFrame = -1;
        float openedAt;
        GUIStyle field, lineStyle, bubbleStyle;
        static readonly Color32 LogFill = new Color32(0xFF, 0xFA, 0xF2, 170);   // 11/13 반투명 (뒤 화면이 비치게)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<NetChat>() != null) return;
            var go = new GameObject("NetChat");
            DontDestroyOnLoad(go);
            go.AddComponent<NetChat>();
        }

        void Awake() => inst = this;

        /// <summary>알림 한 줄 (공유 장터 거래, 저장 등). 채팅 목록에 연두색으로 남는다</summary>
        public static void System(string text)
        {
            if (inst != null && !string.IsNullOrEmpty(text)) inst.Add($"<color={SystemColor}>· {text}</color>", 5f);   // 11/11 안내 줄은 더 빨리 사라진다
        }

        void OnEnable() => NetClient.Received += OnReceived;
        void OnDisable()
        {
            NetClient.Received -= OnReceived;
            if (typing) Close();
        }

        void OnReceived(NetClient.Msg m)
        {
            var net = NetClient.I;
            if (net == null) return;
            switch (m.t)
            {
                case "welcome":
                    if (!toldHowTo) { toldHowTo = true; Add($"<color={DimColor}>Enter 채팅 · /리액션 도움말</color>", 6f, true); }
                    break;
                case "join":
                    if (!string.IsNullOrEmpty(m.name)) Add($"<color={DimColor}>{m.name} 님이 이 맵에 왔어요</color>");
                    break;
                case "say":
                    if (string.IsNullOrEmpty(m.text)) break;
                    bool mine = m.id == net.MyId;
                    bool here = mine || (m.map == net.CurrentMap && !string.IsNullOrEmpty(m.map));
                    string who = string.IsNullOrEmpty(m.name) ? m.id : m.name;
                    string where = here || string.IsNullOrEmpty(m.map) ? "" : $" <color={DimColor}>({MapName(m.map)})</color>";
                    Add($"<color={(mine ? MeColor : OtherColor)}>{who}</color>{where}: {m.text}");
                    if (here) bubbles[m.id ?? ""] = new Bubble { text = m.text, until = Time.unscaledTime + Mathf.Clamp(3f + m.text.Length * 0.08f, 3f, 8f), at = Time.unscaledTime };
                    if (!mine) Sfx.Play("open", here ? .25f : .12f);
                    break;
                case "error":
                    Add($"<color={ErrorColor}>서버: {m.why}</color>");
                    break;
                case "notice":   // 11/05 관리자 알림 (npm run admin -- 알림 "…"): 채팅 목록과 가운데 아래 알림에 같이
                    if (string.IsNullOrEmpty(m.text)) break;
                    Add($"<color={NoticeColor}><b>[알림]</b> {m.text}</color>");
                    Notify.Show("알림: " + m.text, 6f);
                    Sfx.Play("open", .4f);
                    break;
            }
        }

        static string MapName(string mapId)
        {
            var index = WorldIndex.Get();
            return index != null ? index.MapName(mapId) : mapId;
        }

        void Add(string text, float seconds = LineSeconds, bool transient = false)
        {
            lines.Add(new Line { text = text, at = Time.unscaledTime, seconds = seconds, transient = transient });
            if (lines.Count > MaxLines) lines.RemoveAt(0);
        }

        float LineAlpha(Line line, float now)
        {
            if (typing && !line.transient) return 1f;
            return Mathf.Clamp01((line.seconds - (now - line.at)) / FadeSeconds);
        }

        static bool EnterPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        void Update()
        {
            var net = NetClient.I;
            bool online = net != null && net.Status == NetClient.State.Online;
            if (!online)
            {
                if (typing) Close();
                if (net == null || net.Status == NetClient.State.Offline) { bubbles.Clear(); }
                return;
            }

            if (typing)
            {
                if (sendFrame >= 0 && Time.frameCount >= sendFrame)
                {
                    string text = box.Full.Trim();
                    if (text.StartsWith("/")) Command(text.Substring(1).Trim());
                    else net.Say(text);
                    Close();
                }
                else if (InputReader.CancelPressed()) Close();
                else if (sendFrame < 0 && EnterPressed() && Time.unscaledTime - openedAt > 0.15f)
                    sendFrame = Time.frameCount + 2;   // 입력기가 마지막 글자를 확정할 시간을 준다
            }
            else if ((EnterPressed() || (openRequested && Time.unscaledTime - openRequestedAt < 0.5f)) && !UIState.Blocking && !UIState.JustClosed && !(GameManager.I != null && GameManager.I.IsTravelling))
            {
                openRequested = false;
                typing = true;
                box.Text = "";
                box.Begin();
                sendFrame = -1;
                openedAt = Time.unscaledTime;
                UIState.Blocking = true;
            }

            expired.Clear();
            foreach (var kv in bubbles)
                if (Time.unscaledTime > kv.Value.until || (kv.Key != net.MyId && !net.Peers.ContainsKey(kv.Key))) expired.Add(kv.Key);
            foreach (var id in expired) bubbles.Remove(id);
        }

        /// <summary>/로 시작하는 말: 리액션을 하거나 목록을 보여 준다</summary>
        void Command(string word)
        {
            string w = word.ToLowerInvariant();
            if (w == "" || w == "리액션" || w == "도움" || w == "help" || w == "?")
            {
                var names = new List<string>();
                foreach (var c in Commands) names.Add("/" + c.name);
                Add($"<color={DimColor}>리액션: {string.Join(" ", names)}</color>");
                Add($"<color={DimColor}>/선물 이름 물건 개수 · /선물 이름 100냥 · /순위 · /도감 · /보물</color>");
                return;
            }
            if (NetGift.TryCommand(word) || NetScores.TryCommand(word) || NetGuild.TryCommand(word)) return;   // 11/07 선물 · 순위표, 11/09 상인회(시험용)
            if (NetCollection.TryCommand(word) || NetTreasure.TryCommand(word)) return;   // 11/18 수집함 /도감 · 보물 소문 /보물
            foreach (var c in Commands)
                if (global::System.Array.IndexOf(c.words, w) >= 0)
                {
                    NetEmote.Send(c.id, c.name);
                    RemotePlayers.PlaySelf(c.id, c.name);
                    return;
                }
            Add($"<color={ErrorColor}>모르는 명령이에요: /{word} · 목록은 /리액션</color>");
        }

        void Close()
        {
            typing = false;
            sendFrame = -1;
            box.End();
            box.Text = "";
            UIState.Release();
        }

        void OnGUI()
        {
            var net = NetClient.I;
            if (net == null || net.Status != NetClient.State.Online) return;
            bool anyLine = typing || lines.Exists(line => LineAlpha(line, Time.unscaledTime) > 0f);
            if (!anyLine && bubbles.Count == 0) return;
            UIStyle.Begin();
            Styles();
            GUI.depth = -6;

            DrawBubbles(net);
            if (UIState.PhotoMode && !typing) return;   // 11/11 은샘: 기념 사진 찍는 동안 채팅 목록은 감춘다 (11/13 머리 위 말풍선도 감춘다: DrawBubbles)
            if (UIState.Blocking && !typing) return;   // 다른 창이 열려 있으면 목록은 숨긴다

            float bottom = UIStyle.VirtualHeight - 10f - HUD.BottomReserved;   // 11/05 접속 표시는 오른쪽 위로 옮김: 아래 조작 안내·저장 문제 줄 바로 위
            float floor = bottom;
            if (typing) bottom = DrawInput(bottom);
            float top = DrawLines(bottom);
            // 11/08 알림이 채팅을 덮지 않게 차지한 자리를 알린다 (알림은 그 오른쪽 · 너무 좁으면 위로)
            if (top < floor) ScreenZones.Mark("chat", Rect.MinMaxRect(6f, top, 6f + (typing ? LogWidth + 40f + 88f : logW + 12f), floor));
            // 11/08 채팅 목록을 누르면 입력 칸이 열린다 (Enter와 같다)
            if (!typing && top < floor && CuteUI.Hit(Rect.MinMaxRect(6f, top, 6f + logW + 12f, floor), GUIContent.none, GUIStyle.none)) OpenInput();
        }

        void Styles()
        {
            if (lineStyle != null && lineStyle.font == UIStyle.SmallFont) return;
            lineStyle = new GUIStyle(GUI.skin.label) { font = UIStyle.SmallFont, fontSize = UIStyle.SmallSize, richText = true, wordWrap = true, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 1, 1) };
            lineStyle.normal.textColor = CuteUI.Text;
            bubbleStyle = new GUIStyle(lineStyle) { alignment = TextAnchor.MiddleCenter, richText = false };
            bubbleStyle.normal.textColor = CuteUI.Text;
            field = new GUIStyle(GUI.skin.label) { font = UIStyle.RegularFont, fontSize = UIStyle.BodySize, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(0, 0, 0, 0) };
            foreach (var st in new[] { field.normal, field.hover, field.focused, field.active }) st.background = null;
        }

        /// <summary>
        /// 입력 칸 (11/05 B안: 종이 카드 + 흰 칸 + 청록 테두리). 위쪽 끝 y를 돌려준다 (목록을 그 위에 쌓는다)
        /// 11/17 한 줄로 정리: 아래 도움말 줄(Enter·Esc·가/A 안내)은 뺐다. 빈 칸에 흐린 안내만, 글자 수는 끝 10자 남았을 때만.
        /// 보내기·닫기는 칸 오른쪽에 나란히 (Enter·Esc도 그대로 된다).
        /// </summary>
        float DrawInput(float bottom)
        {
            var panel = new Rect(6f, bottom - 26f, LogWidth + 40f, 24f);
            CuteUI.Box(panel, 8, CuteUI.Paper, CuteUI.Ink, 1, 2, CuteUI.SoftShadow);
            CuteUI.Label(panel.x + 8f, panel.y + 12f, "말", CuteUI.Text, false, true);
            var fieldRect = new Rect(panel.x + 26f, panel.y + 4f, panel.width - 32f, 16f);
            CuteUI.Box(fieldRect, 4, CuteUI.White, CuteUI.Interact, 2);
            box.TextColor = (Color)CuteUI.Text;
            box.Placeholder = "할 말을 쓰세요 · /로 리액션";
            int left = MaxChars - box.Full.Length;
            float countW = left <= 10 ? 22f : 0f;
            box.Draw(new Rect(fieldRect.x + 4f, fieldRect.y, fieldRect.width - 6f - countW, fieldRect.height), field);
            if (countW > 0f) CuteUI.LabelRight(fieldRect.xMax - 5f, fieldRect.center.y, left.ToString(), left <= 0 ? CuteUI.Alert : CuteUI.Sub, true);
            // 11/08 마우스로도 보내고 닫기 (입력 칸 오른쪽)
            if (CuteUI.Button(new Rect(panel.xMax + 4f, panel.y + 2f, 44f, 20f), "보내기") && sendFrame < 0) sendFrame = Time.frameCount + 2;
            if (CuteUI.SoftButton(new Rect(panel.xMax + 50f, panel.y + 2f, 34f, 20f), "닫기")) Close();
            return panel.y - 4f;
        }

        static bool openRequested;
        static float openRequestedAt;
        /// <summary>11/08 채팅 입력 열기 (Enter와 같다): 온라인 창 "채팅하기"·채팅 목록을 누르면 부른다</summary>
        public static void OpenInput() { openRequested = true; openRequestedAt = Time.unscaledTime; }

        /// <summary>채팅 목록 (11/05 B안: 반투명 종이 카드 위 진한 글씨, 오래되면 카드째 흐려진다). 그린 카드의 위쪽 y (없으면 bottom)</summary>
        float DrawLines(float bottom)
        {
            var old = GUI.color;
            var picked = new List<(string text, float alpha)>();
            float top = 0f, natural = 0f;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                float alpha = LineAlpha(lines[i], Time.unscaledTime);
                if (alpha <= 0f) continue;
                if (!typing && picked.Count >= IdleLines) break;   // 11/11 입력하지 않을 때는 최근 몇 줄만
                picked.Add((lines[i].text, alpha));
                natural = Mathf.Max(natural, lineStyle.CalcSize(new GUIContent(lines[i].text)).x + 2f);
                top = Mathf.Max(top, alpha);
            }
            if (picked.Count == 0) return bottom;
            // 11/11 상자 너비는 글에 맞춘다 (짧은 말 한 줄에도 넓은 상자가 떴다). 입력 중에는 입력 칸과 같은 너비
            logW = typing ? LogWidth : Mathf.Clamp(natural, 60f, LogWidth);
            var shown = new List<(string text, float h, float alpha)>();
            float total = 0f;
            foreach (var (text, alpha) in picked)
            {
                float h = lineStyle.CalcHeight(new GUIContent(text), logW);
                shown.Add((text, h, alpha));
                total += h;
            }
            GUI.color = new Color(1f, 1f, 1f, top);
            CuteUI.Box(new Rect(6f, bottom - total - 8f, logW + 12f, total + 8f), 8, LogFill, LogFill, 0, 2, CuteUI.SoftShadow);
            float y = bottom - 4f;
            foreach (var (text, h, alpha) in shown)
            {
                y -= h;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(12f, y, logW, h), text, lineStyle);
            }
            GUI.color = old;
            return bottom - total - 8f;
        }

        void DrawBubbles(NetClient net)
        {
            if (UIState.PhotoMode) return;   // 11/13 기우: 기념 사진에는 말풍선 없이 닉네임만 ("사진 자리로 모여요~" 말풍선이 찍혔다)
            var cam = Camera.main;
            var pc = PlayerController.Instance;
            if (cam == null) return;
            float scale = UIStyle.Scale;
            foreach (var kv in bubbles)
            {
                Vector3 feet;
                float lift;
                if (kv.Key == net.MyId) { if (pc == null) continue; feet = pc.transform.position; lift = 1.2f; }
                else if (RemotePlayers.TryGetPosition(kv.Key, out feet)) lift = 1.45f;   // 이름표 위로
                else continue;
                var sp = cam.WorldToScreenPoint(feet + new Vector3(0f, lift, 0f));
                if (sp.z < 0f) continue;
                var content = new GUIContent(kv.Value.text);
                float w = Mathf.Min(140f, bubbleStyle.CalcSize(content).x + 4f);
                float h = bubbleStyle.CalcHeight(content, w);
                float cx = Mathf.Round(sp.x / scale), by = Mathf.Round((Screen.height - sp.y) / scale);
                // 11/05 B안 말풍선: 종이 + 테두리(내 말은 청록) + 아래 꼬리
                var r = new Rect(Mathf.Round(cx - w / 2f - 6f), by - h - 10f, Mathf.Round(w + 12f), Mathf.Round(h + 7f));
                // 11/11 윤채: 말풍선은 꼬리 끝을 기준으로 톡 튀어나온다 (0.6 → 1.06 → 1, 0.16초)
                var m = GUI.matrix;
                float k = Mathf.Clamp01((Time.unscaledTime - kv.Value.at) / .16f);
                if (k < 1f) { float s = k < .6f ? Mathf.Lerp(.6f, 1.06f, k / .6f) : Mathf.Lerp(1.06f, 1f, (k - .6f) / .4f); CuteUI.ScaleAround(s, new Vector2(cx, by - 3f)); }
                CuteUI.Bubble(r, cx, kv.Key == net.MyId ? CuteUI.Interact : CuteUI.Ink);
                GUI.Label(new Rect(r.x + 6f, r.y + 3f, w, h), content, bubbleStyle);
                GUI.matrix = m;
            }
        }
    }
}
