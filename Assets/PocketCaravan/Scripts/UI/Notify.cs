using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PocketCaravan
{
    /// <summary>
    /// 화면 아래쪽 가운데에 잠깐 뜨는 알림 (퀘스트 수락·완료, 마을 발전 등). 11/05 전엔 위쪽 가운데.
    /// 11/11 윤채: 글만 길게 이어져 한눈에 안 들어오고, 여러 장이 쌓여 조잡해서 다시 짰다 (부르는 쪽은 그대로).
    /// - 모든 알림이 같은 카드 모양: 왼쪽 동그란 그림 + (머리글) + 글. 종류는 그림·색으로 바로 보인다
    ///   퀘스트 수락 · 완료(보상은 돈·신용 칩, 바로 뒤 다음 이야기는 아랫줄로 합침) · 다음 이야기 · 이벤트 · 오늘의 큰 장 · 떠돌이 상인 · 그 밖(전구·동전·자루)
    /// - 한 번에 한 장. 기다리는 알림이 있으면 지금 장은 조금 일찍 넘기고 귀퉁이에 "+N"
    /// - 늘 화면 가운데 (목표 줄 바로 위). 옆에 채팅 등이 있으면 옆으로 밀지 않고 좁히거나 그 위로 올린다
    /// - 맵에 들어설 때 맵 이름은 아래 알림 줄에 끼지 않고, 화면 위쪽 가운데 리본으로 잠깐 띄운다 (Arrive)
    /// 아래에서 살짝 올라오며 나타나고, 끝날 때 옅어진다.
    /// </summary>
    public static class Notify
    {
        enum Kind { Plain, Event, QuestNew, QuestDone, Story, News, Gift }
        struct Entry
        {
            public string text, key, title, note, head, chip; public float until, seconds, added, shownAt; public Kind kind; public int money, credit;
            public CuteUI.Pic pic; public Color32 accent; public bool celebrate;
        }
        static readonly List<Entry> entries = new List<Entry>();
        /// <summary>11/11 은샘: 한 번에 보이는 알림 수 (윤채: 둘도 조잡해서 한 장). 나머지는 앞 알림이 사라지면 이어서 뜬다</summary>
        const int MaxVisible = 1, MaxQueued = 6;
        /// <summary>뒤에 기다리는 알림이 있을 때 한 장이 적어도 떠 있는 시간</summary>
        const float MinShown = 1.2f, StaleSeconds = 5f;   // 11/12 1.8 → 1.2초: 알림이 실제 진행을 못 따라왔다. 일반 알림은 줄에서 5초 넘게 기다리면 버린다
        const float MaxW = 440f, Medal = 22f, TextX = 34f, PadR = 10f, ChipGap = 4f, NoteX = 30f, ArriveSeconds = 2.6f;

        static readonly Regex DoneRx = new Regex(@"^퀘스트 완료: (.+?)(?: 돈 \+(\d+))?(?: 신용 \+(\d+))?$");
        static readonly Regex NewRx = new Regex(@"^퀘스트 수락: (.+)$");
        static readonly Regex PercentRx = new Regex(@"(\d+)%");
        static readonly Regex TownRx = new Regex(@"^(.+?)(?:이|가) (.+?)(?:으로|로) 커졌다!");
        static readonly Color32 CreditSoft = new Color32(0xDD, 0xF1, 0xEF, 0xFF);

        // 맵 이름 리본 (도착)
        static string arriveText; static float arriveAt = -99f;

        // 11/11 윤채: 퀘스트 완료 · 이벤트 카드가 뜰 때 동그라미에서 꽃가루가 톡 터진다 (0.9초)
        struct Bit { public Vector2 p, v; public float born, size; public Color32 col; }
        static readonly List<Bit> bits = new List<Bit>();
        static float burstFor = -1f;   // 이미 터뜨린 카드 (Entry.added)
        static readonly Color32[] BitColors = { CuteUI.Deco, CuteUI.Frame, CuteUI.Up, CuteUI.Interact, CuteUI.Alert, CuteUI.White };

        static void Burst(Vector2 at, float now)
        {
            for (int i = 0; i < 16; i++)
            {
                float ang = Random.Range(200f, 340f) * Mathf.Deg2Rad, sp = Random.Range(50f, 110f);
                bits.Add(new Bit { p = at, v = new Vector2(Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp), born = now, size = Random.Range(2, 4), col = BitColors[Random.Range(0, BitColors.Length)] });
            }
        }

        static void DrawBits(float now)
        {
            bits.RemoveAll(b => now - b.born > .9f);
            var old = GUI.color;
            foreach (var b in bits)
            {
                float t = now - b.born;
                var p = b.p + b.v * t + new Vector2(0f, 160f * t * t);   // 위로 튀었다가 떨어진다 (GUI는 y가 아래로)
                GUI.color = new Color(old.r, old.g, old.b, old.a * Mathf.Clamp01((.9f - t) / .3f));
                CuteUI.Fill(new Rect(Mathf.Round(p.x), Mathf.Round(p.y), b.size, b.size), b.col);
            }
            GUI.color = old;
        }

        /// <summary>
        /// 11/11 은샘: 알림에서 띄어 쓴 괄호 안 덧붙임은 뺀다 ("(★ 표시를 찾아가 보자)", "(팔면 20% 더)" 등). 짧게 한 줄로.
        /// 낱말에 붙은 괄호("을(를)")는 그대로 둔다. 빈 줄이 되면 줄째 뺀다
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string t = Regex.Replace(text, @"(?m)(^|[ \t])\([^()\n]*\)", "$1");
            var lines = new List<string>();
            foreach (var line in t.Split('\n'))
            {
                string l = Regex.Replace(line, @"[ \t]{2,}", " ").Trim();
                if (l.Length > 0) lines.Add(l);
            }
            return lines.Count > 0 ? string.Join("\n", lines) : text;
        }

        static void Add(Entry e)
        {
            e.text = Clean(e.text);
            if (string.IsNullOrEmpty(e.text)) return;
            // 11/19 윤채 ("튜토리얼 중에는 이벤트 알림 같은 것도 안 떴으면"): 시작 튜토리얼 동안 이벤트 카드(상인회 · 보물 소문 · 칭호 · 경매 등)는
            //   따로 모아 두었다가 튜토리얼이 끝나면 띄운다 (튜토리얼 안내는 이벤트 카드를 쓰지 않는다)
            if (e.kind == Kind.Event && StoryGuide.IntroActive) { if (!tutorialHeld.Exists(x => x.text == e.text)) tutorialHeld.Add(e); return; }
            // 맵 이름 = 도착 리본 (아래 알림 줄에 끼지 않는다)
            if (e.key == "location" || IsMapName(e.text)) { arriveText = CuteUI.Plain(e.text); arriveAt = Time.unscaledTime; return; }
            foreach (var x in entries) if (x.text == e.text) return;   // 같은 알림이 떠 있거나 기다리면 또 넣지 않는다
            if (e.kind == Kind.Plain) Classify(ref e);
            Style(ref e);
            // 퀘스트 완료 바로 뒤에 오는 다음 이야기는 완료 카드 아랫줄로 (두 장이 따로 뜨면 조잡하다)
            if (e.kind == Kind.Story && entries.Count > 0)
            {
                int last = entries.Count - 1; var prev = entries[last];
                if (prev.kind == Kind.QuestDone && string.IsNullOrEmpty(prev.note) && Time.unscaledTime - prev.added < 1f)
                {
                    prev.note = CuteUI.Plain(e.text);
                    prev.seconds = Mathf.Max(prev.seconds, e.seconds);
                    if (prev.until > 0f) prev.until = Mathf.Max(prev.until, Time.unscaledTime + e.seconds);
                    entries[last] = prev;
                    return;
                }
            }
            e.added = Time.unscaledTime;
            e.until = -1f;   // 자리가 나면 그때부터 시간이 간다
            // 11/12 윤채: 튜토리얼을 빨리 깨면 "잘했어요! 다음: …"이 단계마다 줄을 서서, 이미 지난 단계의 "다음"이 뒤늦게 떴다 →
            //   진행 알림(같은 key)은 새것이 오면 떠 있던 것·기다리던 것을 버리고 그 자리에서 바로 새것으로 바꾼다
            string plain = CuteUI.Plain(e.text);
            if (string.IsNullOrEmpty(e.key) && (plain.StartsWith("잘했어요! 다음") || plain.StartsWith("다 했어요!"))) e.key = "lesson";
            if (!string.IsNullOrEmpty(e.key))
            {
                int at = entries.FindIndex(x => x.key == e.key);
                if (at >= 0) { entries.RemoveAll(x => x.key == e.key); entries.Insert(Mathf.Min(at, entries.Count), e); return; }
                if (e.key == "lesson" && entries.Count > MaxVisible) { entries.Insert(MaxVisible, e); return; }   // 진행 알림은 기다리는 줄 맨 앞으로
            }
            entries.Add(e);
            while (entries.Count > MaxQueued) entries.RemoveAt(0);
        }

        static bool IsMapName(string t)
        {
            var map = MapRoot.Current; var index = WorldIndex.Get();
            return map != null && index != null && !t.Contains("\n") && t == index.MapName(map.mapId);
        }

        /// <summary>글로 알림 종류를 알아본다: "퀘스트 완료: 제목 돈 +20 신용 +1" · "퀘스트 수락: 제목" · "큰 장이 섰다! …" · "오늘 떠돌이 상인 …"</summary>
        static void Classify(ref Entry e)
        {
            string t = CuteUI.Plain(e.text ?? "");
            var m = DoneRx.Match(t);
            if (m.Success)
            {
                e.kind = Kind.QuestDone; e.title = m.Groups[1].Value;
                if (m.Groups[2].Success) int.TryParse(m.Groups[2].Value, out e.money);
                if (m.Groups[3].Success) int.TryParse(m.Groups[3].Value, out e.credit);
                return;
            }
            m = NewRx.Match(t);
            if (m.Success) { e.kind = Kind.QuestNew; e.title = m.Groups[1].Value; return; }
            if (t.StartsWith("큰 장이 섰다"))
            {
                e.kind = Kind.News; e.head = "오늘의 큰 장"; e.pic = CuteUI.Pic.Chart; e.accent = CuteUI.Sell;   // 동전은 흰색 한 가지로 칠하면 원판만 남아서 시세 막대
                e.title = t.Substring("큰 장이 섰다".Length).TrimStart('!', ' ', '.');
                var p = PercentRx.Match(t); if (p.Success) e.chip = "+" + p.Groups[1].Value + "%";
                return;
            }
            var tm = TownRx.Match(t);
            if (tm.Success)
            {   // 11/11 "○○ 마을이 장터 마을로 커졌다! 거래가 늘어 값이 덜 흔들린다." → 마을 발전 카드 한 줄 + 칩
                e.kind = Kind.News; e.head = "마을 발전"; e.pic = CuteUI.Pic.Chart; e.accent = CuteUI.Up;
                e.title = $"{tm.Groups[1].Value} → {tm.Groups[2].Value}"; e.chip = "값 안정";
                return;
            }
            if (t.StartsWith("오늘 ") && t.Contains("떠돌이"))
            {
                e.kind = Kind.News; e.head = "떠돌이 상인"; e.pic = CuteUI.Pic.Sack; e.accent = CuteUI.Buy;
                e.title = t.Substring(3);
            }
        }

        /// <summary>종류마다 머리글 · 그림 · 색. 그 밖의 알림(Plain)은 글로 그림만 고른다</summary>
        static void Style(ref Entry e)
        {
            switch (e.kind)
            {
                case Kind.QuestNew: e.head = "새 퀘스트"; e.pic = CuteUI.Pic.Scroll; e.accent = CuteUI.Interact; break;
                case Kind.QuestDone: e.head = "퀘스트 완료"; e.pic = CuteUI.Pic.Check; e.accent = CuteUI.Up; break;
                case Kind.Story: e.head = "다음 이야기"; e.pic = CuteUI.Pic.OpenBook; e.accent = CuteUI.FrameLo; break;
                case Kind.Event: e.head = "이벤트"; e.pic = CuteUI.Pic.Star5; e.accent = CuteUI.EventLine; break;
                case Kind.News: case Kind.Gift: break;   // Classify · Gift에서 정했다
                default:
                    string t = e.text;
                    if (t.Contains("냥")) { e.pic = CuteUI.Pic.Coin7; e.accent = CuteUI.Sell; }
                    else if (t.Contains("배웠다")) { e.pic = CuteUI.Pic.Star5; e.accent = CuteUI.Frame; }
                    else if (t.Contains("짐")) { e.pic = CuteUI.Pic.Sack; e.accent = CuteUI.FrameLo; }
                    else { e.pic = CuteUI.Pic.Bulb; e.accent = CuteUI.Frame; }
                    break;
            }
        }

        public static void Show(string text, float seconds = 3f) => Add(new Entry { text = text, seconds = seconds });

        /// <summary>11/11 은샘: 이벤트 퀘스트 알림 (만국 상인회 등). 금빛 종이·주황 테로 다른 알림과 구분한다</summary>
        public static void Event(string text, float seconds = 4f) => Add(new Entry { text = text, seconds = seconds, kind = Kind.Event });

        /// <summary>11/11 윤채: 퀘스트를 끝낸 뒤 "다음 이야기" 한 줄 (누가 무엇을 부탁하려 한다 등). 책 그림 + 머리글</summary>
        public static void Story(string text, float seconds = 6f) => Add(new Entry { text = text, seconds = seconds, kind = Kind.Story });

        public static void Clear() { entries.Clear(); arriveAt = -99f; }

        public enum GiftStep { Sending, Done, Failed, Received }

        /// <summary>
        /// 11/15 윤채(UT "선물이 보내진 건지 아닌지 헷갈린다"): 선물 카드. 전에는 보내는 중·못 보냄이 채팅 한 줄뿐이라 놓쳤다.
        /// 보내는 중 → 전달 완료 / 못 보냄이 같은 카드 자리에서 바로 바뀐다 (받는 사람마다 하나). 전달·받음은 도장 + 꽃가루
        /// </summary>
        public static void Gift(GiftStep step, string who, string what, string why = null)
        {
            var e = new Entry { kind = Kind.Gift };
            switch (step)
            {
                case GiftStep.Sending:
                    e.head = "선물 보내는 중…"; e.title = $"{who} 님에게 {what}"; e.pic = CuteUI.Pic.Sack; e.accent = CuteUI.Interact;
                    e.seconds = 8f; e.key = "gift:" + who; break;
                case GiftStep.Done:
                    e.head = "선물 전달 완료!"; e.title = $"{who} 님이 {Josa.Eul(what)} 받았어요"; e.pic = CuteUI.Pic.Check; e.accent = CuteUI.Up;
                    e.seconds = 3.5f; e.key = "gift:" + who; e.celebrate = true; break;
                case GiftStep.Failed:
                    e.head = "선물을 못 보냈어요 · 돌려받았어요"; e.title = string.IsNullOrEmpty(why) ? $"{who} 님에게 닿지 않았어요" : why;
                    e.pic = CuteUI.Pic.XMark; e.accent = CuteUI.Alert; e.seconds = 4.5f; e.key = "gift:" + who; break;
                default:
                    e.head = "선물 받음!"; e.title = $"{who} 님이 {Josa.Eul(what)} 보냈어요"; e.pic = CuteUI.Pic.Sack; e.accent = CuteUI.Frame;
                    e.seconds = 4.5f; e.celebrate = true; break;
            }
            e.text = e.head + " " + e.title;
            Add(e);
        }

        /// <summary>맵 이름 (고려 맵이 부른다). 11/11 화면 위쪽 가운데 리본으로</summary>
        public static void Location(string text,float seconds) => Add(new Entry{text=text,key="location",seconds=seconds});

        // ---------------- 크기 · 그리기 ----------------

        /// <summary>제목을 굵게 쓰는 종류 (퀘스트 이름)</summary>
        static bool BoldBody(Entry e) => e.kind == Kind.QuestNew || e.kind == Kind.QuestDone;
        static string Body(Entry e) => CuteUI.Plain(e.title ?? e.text);

        static string MoneyText(Entry e) => $"+{e.money}";
        static string CreditText(Entry e) => $"신용 +{e.credit}";
        static float ChipW(string s, bool icon) => Mathf.Round((icon ? 13f : 6f) + CuteUI.Width(s, true, true) + 6f);
        static float ChipsWidth(Entry e)
        {
            float w = 0f;
            if (e.money > 0) w += ChipW(MoneyText(e), true);
            if (e.credit > 0) w += (w > 0 ? ChipGap : 0f) + ChipW(CreditText(e), false);
            if (!string.IsNullOrEmpty(e.chip)) w += (w > 0 ? ChipGap : 0f) + ChipW(e.chip, false);
            return w;
        }

        /// <summary>
        /// 11/11 윤채: 글이 두 줄로 꺾이면(그것도 낱말 가운데서) 보기 싫다 → 줄 정하기 순서:
        /// ① 보통 글씨 한 줄 ② 작은 글씨 한 줄 ③ 문장에서 나눠 굵은 첫 문장 + 작은 둘째 문장 (각각 한 줄) ④ 그래도 안 되면 감싸기
        /// </summary>
        struct Lines { public string a, b; public bool smallA, wrap; }
        static Lines Lay(Entry e, float avail)
        {
            string body = Body(e); bool bold = BoldBody(e);
            if (body.Contains("\n")) return new Lines { a = body, wrap = true };
            if (CuteUI.Width(body, false, bold) <= avail) return new Lines { a = body };
            if (CuteUI.Width(body, true, bold) <= avail) return new Lines { a = body, smallA = true };
            var (s1, s2) = SplitSentence(body);
            if (s1 != null && CuteUI.Width(s2, true) <= avail)
            {
                if (CuteUI.Width(s1, false, true) <= avail) return new Lines { a = s1, b = s2 };
                if (CuteUI.Width(s1, true, true) <= avail) return new Lines { a = s1, b = s2, smallA = true };
            }
            return new Lines { a = body, wrap = true };
        }

        /// <summary>첫 문장과 나머지 ("…커졌다! 거래가…" → "…커졌다!" · "거래가…"). 나눌 데가 없으면 (null, null)</summary>
        static (string, string) SplitSentence(string t)
        {
            foreach (var sep in new[] { "! ", ". ", "? ", " · ", ", " })
            {
                int i = t.IndexOf(sep, System.StringComparison.Ordinal);
                if (i <= 0 || i >= t.Length - sep.Length) continue;
                int cut = sep[0] == ' ' ? i : i + 1;   // " · "는 빼고, "!"·"."는 앞 문장에 둔다
                return (t.Substring(0, cut).Trim(), t.Substring(i + sep.Length).Trim());
            }
            return (null, null);
        }

        static float LinesHeight(Lines l, Entry e, float tw) =>
            l.wrap ? CuteUI.WrapHeight(l.a, tw) : (l.smallA ? 11f : 13f) + (l.b != null ? 11f : 0f);

        static float LinesWidth(Lines l, Entry e) =>
            l.wrap ? 0f : Mathf.Max(CuteUI.Width(l.a, l.smallA, BoldBody(e) || l.b != null), l.b != null ? CuteUI.Width(l.b, true) : 0f);

        /// <summary>그릴 크기. maxW 안에서 글에 맞춘다</summary>
        static Vector2 Measure(Entry e, float maxW)
        {
            bool head = !string.IsNullOrEmpty(e.head);
            float chips = ChipsWidth(e), chipsRoom = chips > 0f ? chips + 8f : 0f;
            var lines = Lay(e, maxW - TextX - PadR - chipsRoom);
            float textW = lines.wrap ? maxW : LinesWidth(lines, e) + 2f;
            float natural = TextX + Mathf.Max(head ? CuteUI.Width(e.head, true, true) : 0f, textW) + chipsRoom + PadR;
            if (!string.IsNullOrEmpty(e.note)) natural = Mathf.Max(natural, TextX + NoteX + CuteUI.Width(e.note, true) + PadR);
            float w = Mathf.Max(120f, Mathf.Min(maxW, natural));
            float tw = w - TextX - PadR - chipsRoom;
            float bh = LinesHeight(lines, e, tw);
            float nh = string.IsNullOrEmpty(e.note) ? 0f : 5f + CuteUI.WrapHeight(e.note, w - TextX - PadR - NoteX, true);
            float h = head ? 5f + 11f + bh + nh + 5f : 6f + bh + nh + 6f;
            return new Vector2(Mathf.Round(w), Mathf.Round(Mathf.Max(30f, h)));
        }

        /// <summary>정한 줄대로 쓴다 (y = 위 끝). 쓴 높이를 돌려준다</summary>
        static float WriteLines(Lines l, Entry e, float x, float y, float tw)
        {
            if (l.wrap) return CuteUI.Wrap(x, y, tw, l.a, CuteUI.Text, false, BoldBody(e));
            float ha = l.smallA ? 11f : 13f;
            CuteUI.Label(x, y + ha / 2f, l.a, CuteUI.Text, l.smallA, BoldBody(e) || l.b != null);
            if (l.b == null) return ha;
            CuteUI.Label(x, y + ha + 5.5f, l.b, CuteUI.Sub, true);
            return ha + 11f;
        }

        static void Paint(Rect r, Entry e, float since = 9f)
        {
            bool rich = e.kind != Kind.Plain, hasNote = !string.IsNullOrEmpty(e.note), head = !string.IsNullOrEmpty(e.head);
            if (e.kind == Kind.Event) CuteUI.Box(r, 8, CuteUI.EventPaper, CuteUI.EventLine, 2, 2);
            else CuteUI.Box(r, 8, CuteUI.Paper, CuteUI.Ink, 1, 2);
            // 왼쪽 동그란 그림: 종류가 있는 알림은 색 원판 + 흰 그림, 그 밖은 옅은 원판 + 색 그림 (덜 튀게)
            float topH = hasNote ? 32f : r.height;
            float my = Mathf.Round(r.y + topH / 2f - Medal / 2f);
            // 11/11 동그라미는 도장처럼 크게 내려앉는다 (1.5 → 1, 0.22초. 퀘스트 완료 · 이벤트만)
            var gm = GUI.matrix;
            float stamp = e.kind == Kind.QuestDone || e.kind == Kind.Event || e.celebrate ? Mathf.Clamp01(since / .22f) : 1f;
            if (stamp < 1f) { float s = Mathf.Lerp(1.5f, 1f, stamp * stamp); CuteUI.ScaleAround(s, new Vector2(r.x + 7f + Medal / 2f, my + Medal / 2f)); }
            if (rich) CuteUI.Circle(r.x + 7f, my, (int)Medal, e.accent, CuteUI.Ink, 1);
            else CuteUI.Circle(r.x + 7f, my, (int)Medal, CuteUI.Paper2, CuteUI.Line, 1);
            // 작은 그림(★ 7칸 · 동전 9칸 등)은 두 배로 (한 배면 22칸 동그라미 안에서 "+"처럼 작게 보였다)
            var ps = CuteUI.PicSize(e.pic);
            int sc = Mathf.Max(ps.x, ps.y) <= 10 ? 2 : 1;
            CuteUI.Icon(e.pic, Mathf.Round(r.x + 7f + (Medal - ps.x * sc) / 2f), Mathf.Round(my + (Medal - ps.y * sc) / 2f), sc, rich ? CuteUI.White : (Color32?)null);   // 그 밖의 알림은 그림 제 색 (한 가지 색이면 전구가 버섯처럼 보였다)
            GUI.matrix = gm;
            // 칩 (오른쪽): 돈 · 신용 · 덤
            float chips = ChipsWidth(e), right = r.xMax - PadR;
            if (chips > 0f)
            {
                float cx = right - chips, cy = Mathf.Round(r.y + topH / 2f - 8f);
                if (e.money > 0)
                {
                    string s = MoneyText(e); float cw = ChipW(s, true);
                    CuteUI.Box(new Rect(cx, cy, cw, 16f), 6, CuteUI.SellSoft, CuteUI.Sell, 1);
                    CuteUI.Icon(CuteUI.Pic.Coin7, cx + 4f, cy + 4.5f);
                    CuteUI.Label(cx + 13f, cy + 8f, s, CuteUI.Sell, true, true);
                    cx += cw + ChipGap;
                }
                if (e.credit > 0)
                {
                    string s = CreditText(e); float cw = ChipW(s, false);
                    CuteUI.Box(new Rect(cx, cy, cw, 16f), 6, CreditSoft, CuteUI.Interact, 1);
                    CuteUI.Label(cx + 6f, cy + 8f, s, CuteUI.InteractLo, true, true);
                    cx += cw + ChipGap;
                }
                if (!string.IsNullOrEmpty(e.chip))
                {
                    float cw = ChipW(e.chip, false);
                    CuteUI.Box(new Rect(cx, cy, cw, 16f), 6, CuteUI.SellSoft, CuteUI.Sell, 1);
                    CuteUI.Label(cx + 6f, cy + 8f, e.chip, CuteUI.Sell, true, true);
                }
                right -= chips + 8f;
            }
            // 머리글 + 글
            float tx = r.x + TextX, tw = right - tx, by;
            var lines = Lay(e, tw + 2f);
            if (head)
            {
                CuteUI.Label(tx, r.y + 10f, e.head, e.accent, true, true);
                by = r.y + 16f + WriteLines(lines, e, tx, r.y + 16f, tw);
            }
            else
            {
                float bh = LinesHeight(lines, e, tw);
                float y0 = hasNote ? r.y + 6f : Mathf.Round(r.y + (r.height - bh) / 2f);
                by = y0 + WriteLines(lines, e, tx, y0, tw);
            }
            if (hasNote)
            {
                // 아랫줄: 옅은 구분선 + "다음 ›" + 다음 이야기
                CuteUI.Fill(new Rect(tx, by + 2f, r.xMax - PadR - tx, 1f), CuteUI.Line);
                CuteUI.Label(tx, by + 11f, "다음 ›", CuteUI.FrameLo, true, true);
                CuteUI.Wrap(tx + NoteX, by + 5f, r.xMax - PadR - tx - NoteX, e.note, CuteUI.Sub, true);
            }
        }

        /// <summary>기다리는 알림 수 (오른쪽 위 귀퉁이 "+N")</summary>
        static void Waiting(Rect r, int n)
        {
            if (n <= 0) return;
            string s = "+" + n;
            float w = Mathf.Max(16f, Mathf.Round(CuteUI.Width(s, true, true) + 8f));
            var b = new Rect(Mathf.Round(r.xMax - w + 4f), Mathf.Round(r.y - 6f), w, 13f);
            CuteUI.Box(b, 6, CuteUI.Ink, CuteUI.Ink, 1);
            CuteUI.LabelCenter(b.center.x, b.center.y, s, CuteUI.White, true, true);
        }

        /// <summary>맵 이름 리본: 화면 위쪽 가운데에 내려왔다가 옅어진다</summary>
        static void DrawArrive(float now)
        {
            float t = now - arriveAt;
            if (string.IsNullOrEmpty(arriveText) || t < 0f || t > ArriveSeconds) return;
            if (UIState.Blocking) return;
            float k = Mathf.Clamp01(t / .25f), fade = Mathf.Clamp01((ArriveSeconds - t) / .5f);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * k * fade);
            float y = Mathf.Round(UIStyle.VirtualHeight * .2f - (1f - k) * 8f);
            CuteUI.TitlePlate(UIStyle.VirtualWidth / 2f, y, arriveText);
            GUI.color = old;
        }

        /// <summary>
        /// OnGUI 안에서 부른다 (UIStyle.Begin 이후).
        /// 11/05 B안: 종이 상자로, 화면 아래 가운데에서 위로 쌓는다 (위쪽 카드·할 일 줄을 덮지 않게).
        /// 어두운 바탕용 색 태그는 종이 위에서 안 읽혀서 뺀다.
        /// </summary>
        public static readonly List<Rect> DrawnRects=new List<Rect>();
        static float lastDrawAt = -1f;
        static readonly List<Entry> tutorialHeld = new List<Entry>();   // 11/19 튜토리얼 동안 미룬 이벤트 카드   // 11/19 대화창이 떠 있는 동안 알림 시간을 멈추려고 (지난 그리기 시각)
        public static void Draw(Rect reserved=default)
        {
            bool record=!Application.isEditor||Camera.main==null||(Camera.main.pixelWidth==Screen.width&&Camera.main.pixelHeight==Screen.height);
            if(record)DrawnRects.Clear();
            float now = Time.unscaledTime;
            if (tutorialHeld.Count > 0 && !StoryGuide.IntroActive)   // 튜토리얼이 끝났다: 미뤄 둔 이벤트 카드를 이제 줄에 세운다
            {
                var held = new List<Entry>(tutorialHeld);
                tutorialHeld.Clear();
                foreach (var h in held) { var e = h; e.added = now; e.until = -1f; Add(e); }
            }
            // 11/19 윤채 ("이야기가 나오는데 위에 알림도 뜨니까 둘 다 보기 어렵다"): 대화·이야기 창이 떠 있는 동안 알림은 그리지 않고
            //   보이던 알림의 남은 시간도 멈춰 둔다 → 창을 닫으면 그때 이어서 보인다 (줄에서 기다린 시간도 세지 않는다)
            // 12/06 Sam 점검: 가운데 창이 떠 있으면 알림이 창 아래 테두리 뒤에 반쯤 걸쳐 보였다 → 대화창과 같이 멈췄다가 창을 닫으면 이어서 보인다
            if (DialogueUI.ShownRect.HasValue || CuteUI.DimActive)
            {
                entries.RemoveAll(e => e.key == "location");   // 도착한 곳 이름은 이야기가 끝난 뒤엔 늦은 소식이라 버린다
                float dt = lastDrawAt > 0f ? now - lastDrawAt : 0f;
                for (int i = 0; i < entries.Count; i++)
                {
                    var h = entries[i];
                    if (h.until > 0f) { h.until += dt; h.shownAt += dt; } else h.added += dt;
                    entries[i] = h;
                }
                lastDrawAt = now;
                return;
            }
            lastDrawAt = now;
            DrawArrive(now);
            entries.RemoveAll(e => e.until > 0f && now > e.until);
            // 11/19 윤채 ("알림이 두 개씩 뜨는 게 별로"): 튜토리얼 스포트라이트(TutorialSpot)가 "○○에게 Space로 말 걸기" 말풍선을 띄우고 있으면
            //   같은 일을 말하는 일반 알림("…다가가 Space로 말을 걸어 보세요")은 버린다 (네 지역 시작 이야기가 따로 띄우던 것)
            if (TutorialSpot.CurrentId != null) entries.RemoveAll(e => e.kind == Kind.Plain && !string.IsNullOrEmpty(e.text) && e.text.Contains("Space로"));
            // 11/12 줄에서 오래 기다린 일반 알림은 이미 지난 이야기라 버린다 (퀘스트·이벤트·다음 이야기·소식은 남긴다)
            for (int i = entries.Count - 1; i >= MaxVisible; i--)
                if (entries[i].until < 0f && entries[i].kind == Kind.Plain && now - entries[i].added > StaleSeconds) entries.RemoveAt(i);
            // 11/11 앞에서부터 MaxVisible개만 보인다. 기다리던 알림은 보이기 시작할 때부터 시간을 잰다
            int shown = 0;
            for (int i = 0; i < entries.Count && shown < MaxVisible; i++)
            {
                var e = entries[i];
                if (e.until < 0f) { e.until = now + e.seconds; e.shownAt = now; entries[i] = e; }
                // 뒤에 기다리는 알림이 있으면 적어도 MinShown초는 보이고 넘긴다 (하나씩 띄우니 줄이 길어지지 않게)
                if (entries.Count > MaxVisible)
                {
                    // 11/18 은샘 "처음 팝업이 튜토리얼 7단계까지 남아 있다": 앞 알림이 2.25초 넘게 떠 있을 때 뒤 알림이 오면
                    //   끝 시각을 매 프레임 "지금 + 0.35초"로 다시 미뤄 영영 안 사라졌다 → 앞당길 때만 바꾼다
                    float start = e.shownAt, early = start + Mathf.Max(MinShown, Mathf.Min(e.seconds, 2.6f));
                    float target = Mathf.Max(early, now + .35f);
                    if (target < e.until) { e.until = target; entries[i] = e; }
                }
                shown++;
            }
            float vw = UIStyle.VirtualWidth, cx = vw / 2f;
            float bottom = UIStyle.VirtualHeight - 8 - HUD.BottomReserved;
            var talk = DialogueUI.ShownRect;   // 11/08 대화창이 떠 있으면 그 위로 (대화창이 알림을 덮었다)
            if (talk.HasValue) bottom = Mathf.Min(bottom, talk.Value.y - 14f);   // 왼쪽 위에 걸친 이름표까지 비킨다
            var old = GUI.color;
            for (int i = Mathf.Min(entries.Count, MaxVisible) - 1; i >= 0; i--)   // 새 알림이 맨 아래 (보이는 것만)
            {
                var e = entries[i];
                var size = Measure(e, Mathf.Min(MaxW, vw - 60f));
                // 11/11 늘 화면 가운데 (목표 줄과 한 줄로). 양옆 카드(왼쪽 채팅 · 오른쪽 고려 배우기 카드) 사이가 좁으면
                //   옆으로 밀지 않고 좁히고, 그래도 안 되면 그 카드들 위로 올린다
                for (int pass = 0; pass < 4; pass++)
                {
                    var (left, right) = ScreenZones.FreeRow(bottom - size.y, bottom);
                    float room = 2f * Mathf.Min(cx - left, right - cx);
                    if (room >= size.x) break;
                    if (room >= 200f) { size = Measure(e, room); break; }
                    bottom = ScreenZones.TopOf(bottom - size.y, bottom) - 5f;
                }
                var r = new Rect(Mathf.Round(cx - size.x / 2f), Mathf.Round(bottom - size.y), size.x, size.y);
                if(reserved.width>0&&r.Overlaps(reserved))   // 고려 배우기 카드 (ScreenZones로도 비키지만 처음 한 프레임을 위해 그대로 둔다)
                    r.y=Mathf.Min(r.y,reserved.yMin-r.height-6);
                if(record)DrawnRects.Add(r);
                // 11/11 나타날 때 아래에서 살짝 올라오고, 끝날 때 옅어진다
                float since = now - e.shownAt, k = Mathf.Clamp01(since / .18f), fade = Mathf.Clamp01((e.until - now) / .35f);
                GUI.color = new Color(old.r, old.g, old.b, old.a * k * fade);
                var drawn = r; drawn.y = Mathf.Round(r.y + (1f - k) * 6f);
                Paint(drawn, e, since);
                if ((e.kind == Kind.QuestDone || e.kind == Kind.Event || e.celebrate) && e.added != burstFor && since > .2f && since < .5f)
                {   // 도장이 내려앉은 뒤 그 자리에서 꽃가루
                    burstFor = e.added;
                    float topH = string.IsNullOrEmpty(e.note) ? drawn.height : 32f;
                    Burst(new Vector2(drawn.x + 7f + Medal / 2f, drawn.y + topH / 2f), now);
                }
                if (i == 0) Waiting(drawn, entries.Count - MaxVisible);
                GUI.color = old;
                bottom = r.y - 5f;
            }
            DrawBits(now);   // 꽃가루는 카드 위에
        }
    }
}
