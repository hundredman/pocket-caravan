// 무료 이용 제한 시험 (2026-12-02). 제한을 작게 걸고 켠 서버에서만 돌린다 (운영 서버에서 돌리지 않는다). npm run build 뒤에:
//  평소(전송 예산 넉넉): 동시 상한 · 자리 양보 · 제외 계정 · 시간이 지나도 안 끊김
//   MAX_ONLINE=3 DAILY_SECONDS=20 LIMIT_EXEMPT=시연계정 node test/serve_fake_aws.mjs 8790
//   npm run test:limits ws://127.0.0.1:8790/ws normal
//  아끼기(전송 예산이 거의 0): 예고 → 4008 · 다시 들어와도 4008 · 시간 이어 세기
//   MAX_ONLINE=3 DAILY_SECONDS=20 EGRESS_GB_MONTH=0.000001 node test/serve_fake_aws.mjs 8791
//   npm run test:limits ws://127.0.0.1:8791/ws tight
// 서버 알람(10초 간격)을 기다리므로 각각 1분쯤 걸린다
const URL = process.argv[2] ?? "ws://127.0.0.1:8790/ws";
const MODE = process.argv[3] ?? "normal";
const RUN = Math.random().toString(36).slice(2, 7);
let failed = 0;
const check = (ok, what) => { console.log(`${ok ? "통과" : "실패"}: ${what}`); if (!ok) failed++; };
const key = () => "k" + Math.random().toString(36).slice(2) + "0123456789abcdef";
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

function open() {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(URL);
    const got = [];
    const waiters = [];
    const c = {
      ws, got, closed: null,
      send: (m) => ws.send(JSON.stringify(m)),
      wait: (test, ms = 3000) => new Promise((res) => {
        const hit = got.find(test);
        if (hit) return res(hit);
        const w = { test, resolve: res };
        waiters.push(w);
        setTimeout(() => { const i = waiters.indexOf(w); if (i >= 0) { waiters.splice(i, 1); res(null); } }, ms);
      }),
      waitClose: (ms = 3000) => new Promise((res) => {
        if (c.closed) return res(c.closed);
        const t = setTimeout(() => res(null), ms);
        c.onClosed = (code) => { clearTimeout(t); res(code); };
      }),
    };
    ws.onopen = () => resolve(c);
    ws.onerror = () => reject(new Error(`접속 실패 (${URL})`));
    ws.onclose = (e) => { c.closed = e.code; c.onClosed?.(e.code); };
    ws.onmessage = (e) => {
      const msg = JSON.parse(e.data);
      got.push(msg);
      for (const w of [...waiters]) if (w.test(msg)) { waiters.splice(waiters.indexOf(w), 1); w.resolve(msg); }
    };
  });
}

async function hello(fields, k = key()) {
  const c = await open();
  c.key = k;
  c.send({ t: "hello", v: 1, key: k, ...fields });
  c.welcome = await c.wait((m) => m.t === "welcome", 5000);
  return c;
}
const keepAlive = (cs) => setInterval(() => { for (const c of cs) if (c.closed === null) c.send({ t: "ping" }); }, 5000);

const pw = "abcd1234";
if (MODE === "normal") {
  // 1. 동시 접속 상한 (MAX_ONLINE=3): 세 명은 들어오고, 1시간(20초) 넘긴 사람이 없으면 네 번째는 4007
  const a = await hello({ name: `제한A${RUN}`, pass: pw });
  let b = await hello({ name: `제한B${RUN}`, pass: pw });
  const g = await hello({ name: "" });   // 손님도 한 자리를 차지한다
  check(!!a.welcome && !!b.welcome && !!g.welcome, "상한(3명)까지는 계정·손님 모두 들어온다");
  const d = await hello({ name: `제한D${RUN}`, pass: pw });
  const why = await d.wait((m) => m.t === "error", 2000);
  check(!d.welcome && (await d.waitClose()) === 4007, "꽉 찼고 오래 한 사람이 없으면 새 사람은 4007");
  check(!!why?.why?.includes("꽉 찼어요"), `이유를 보낸다 (${why?.why})`);

  // 2. 제외 계정은 상한이 차 있어도 들어온다
  const vip = await hello({ name: "시연계정", pass: pw });
  check(!!vip.welcome, "LIMIT_EXEMPT 계정은 상한이 차 있어도 들어온다");
  vip.ws.close();
  await vip.waitClose();

  // 2-1. 꽉 찬 상태에서 잠깐 끊겼다 다시 붙는 사람(같은 계정·key, 예전 접속이 아직 살아 있음)은 막지 않는다
  const b2 = await hello({ name: `제한B${RUN}`, pass: pw }, b.key);
  check(!!b2.welcome && (await b.waitClose()) === 4004, "꽉 차 있어도 같은 계정이 다시 붙으면 들어오고, 예전 접속만 닫힌다");
  b = b2;
  const g2 = await hello({ name: "" }, g.key);
  check(!!g2.welcome, "손님도 같은 key로 다시 붙으면 들어온다");
  await g.waitClose();
  g.ws = g2.ws; g.got = g2.got; g.closed = null; g2.ws.onclose = (e) => { g.closed = e.code; };

  // 3. 아끼는 중이 아니면 하루 시간(20초)을 넘겨도 끊지 않는다
  const t = keepAlive([a, b, g]);
  await sleep(26_000);
  check(a.closed === null && b.closed === null, "평소에는 하루 시간을 넘겨도 끊지 않는다");
  check(!a.got.some((m) => m.t === "notice" && m.text.includes("남았어요")), "평소에는 남은 시간 예고도 없다");

  // 4. 꽉 찬 상태에서 새 사람이 오면 오늘 가장 오래 한 사람(a)이 자리를 양보한다
  const e = await hello({ name: `제한E${RUN}`, pass: pw });
  const ac = await a.waitClose(3000);
  const ay = a.got.find((m) => m.t === "error");
  check(!!e.welcome && ac === 4007, `가장 오래 한 사람이 4007로 자리를 내주고 새 사람이 들어온다 (${ac})`);
  check(!!ay?.why?.includes("양보"), `양보 이유를 보낸다 (${ay?.why})`);
  check(b.closed === null && g.closed === null, "나머지 사람은 그대로");
  clearInterval(t);
  for (const c of [b, g, e]) c.ws.close();
} else {
  // 5. 아끼기: 켜지면 모두에게 알리고, 하루 시간(20초) 가까이 되면 예고 → 4008
  const f1 = await hello({ name: `제한F${RUN}`, pass: pw });
  const t1 = keepAlive([f1]);
  const on = await f1.wait((m) => m.t === "notice" && m.text.includes("아끼는"), 15_000);
  check(!!on, `전송 예산 속도를 넘으면 아끼기를 알린다 (${on?.text})`);
  await sleep(8_000);
  clearInterval(t1);
  f1.ws.close();   // 8초쯤 쓰고 나간다
  await f1.waitClose();
  await sleep(300);
  // 6. 다시 들어오면 시간을 이어 센다: 예고 → 4008
  const f2 = await hello({ name: `제한F${RUN}`, pass: pw });
  const t2 = keepAlive([f2]);
  const warn = await f2.wait((m) => m.t === "notice" && m.text.includes("남았어요"), 25_000);
  check(!!f2.welcome && !!warn, `아끼는 중에는 남은 시간을 예고한다 (${warn?.text})`);
  const code = await f2.waitClose(30_000);
  const why2 = f2.got.find((m) => m.t === "error");
  clearInterval(t2);
  check(code === 4008, `시간을 다 쓰면 4008로 닫힌다 (${code})`);
  check(!!why2?.why?.includes("내일"), `이유를 보낸다 (${why2?.why})`);
  const again = await hello({ name: `제한F${RUN}`, pass: pw });
  check(!again.welcome && (await again.waitClose()) === 4008, "같은 계정은 오늘 다시 들어와도 바로 4008");
  const other = await hello({ name: `제한G${RUN}`, pass: pw });
  check(!!other.welcome, "다른 계정은 그대로 들어온다");
  other.ws.close();
}

console.log(failed ? `\n${failed}개 실패` : "\n모두 통과");
process.exit(failed ? 1 : 0);
