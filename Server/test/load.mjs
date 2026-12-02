// 부하 테스트 (2026-12-02 발표): 가짜 플레이어 N명을 붙여 서버 CPU·메모리·나가는 데이터·ping 응답 시간을 잰다.
// 서버 CPU를 /proc에서 읽으므로 서버와 같은 컴퓨터에서 돌린다. 실제 데이터를 넣기 전, 빈 서버에서만.
//   내 컴퓨터: npm run build → node test/serve_fake_aws.mjs 8789 → (Server 폴더에서)
//             node test/load.mjs ws://127.0.0.1:8789/ws <서버pid> 25,50,100,150,200,300 spread 20 out.json
//   EC2: /etc/baribari.env의 MAX_ONLINE을 잠깐 1000으로 → scp test/load.mjs ubuntu@IP:/opt/baribari/ → 거기서
//        node load.mjs ws://127.0.0.1:8787/ws $(systemctl show -p MainPID --value baribari) 25,50,100,150,200,300 spread 20 ec2_spread.json
//        (한 맵 몰림은 spread 대신 onemap, 단계는 25,50,75,100,150) → 끝나면 MAX_ONLINE을 100으로
// 인자: <ws주소> <서버pid> <단계들> <spread|onemap> <측정초> <출력.json>
import { createRequire } from "node:module";
import { readFileSync, writeFileSync } from "node:fs";
import { randomBytes } from "node:crypto";
// Server 폴더(또는 EC2의 /opt/baribari)에서 실행한다: ws 패키지를 그 폴더의 node_modules에서 읽는다
const require = createRequire(process.cwd() + "/package.json");
const WebSocket = require("ws");

const [URL, PID, STEPS, SCENARIO = "spread", MEASURE = "20", OUT = "result.json"] = process.argv.slice(2);
const steps = STEPS.split(",").map(Number);
const measureMs = Number(MEASURE) * 1000;

// 13개 맵. 시작 마을 쪽에 사람이 더 몰린다고 보고 가중치를 준다
const MAPS = ["venice_rialto", "venice_arsenal", "venice_lagoon", "north_village", "north_fjord", "north_forge",
  "goryeo_byeokrando", "goryeo_market", "goryeo_ferry", "arabia_souk", "arabia_oasis", "arabia_port", "sea_route"];
const W = [3, 1, 1, 3, 1, 1, 3, 1, 1, 3, 1, 1, 1];
const pickMap = () => {
  if (SCENARIO === "onemap") return MAPS[0];
  let r = Math.random() * W.reduce((a, b) => a + b, 0);
  for (let i = 0; i < MAPS.length; i++) { r -= W[i]; if (r < 0) return MAPS[i]; }
  return MAPS[0];
};

const stats = { rx: 0, tx: 0, rxMsgs: 0, txMsgs: 0, rtts: [], closed: 0, errors: 0 };
const bots = [];
const fullZip = randomBytes(15_000).toString("base64");   // 압축 게임 저장 ≈ 20KB(base64)

function cpuTicks(pid) {
  const f = readFileSync(`/proc/${pid}/stat`, "utf8").split(") ")[1].split(" ");
  return Number(f[11]) + Number(f[12]);   // utime + stime
}
function rssMB(pid) {
  return Number(readFileSync(`/proc/${pid}/status`, "utf8").match(/VmRSS:\s+(\d+)/)[1]) / 1024;
}

function makeBot(i) {
  return new Promise((resolve) => {
    const ws = new WebSocket(URL);
    const bot = { ws, timers: [], pingAt: 0, map: pickMap(), x: Math.random() * 30, y: Math.random() * 30, ang: Math.random() * 6 };
    const send = (m) => { if (ws.readyState !== 1) return; const s = JSON.stringify(m); stats.tx += s.length; stats.txMsgs++; ws.send(s); };
    ws.on("open", () => send({ t: "hello", v: 1, name: `부하${i}`, look: "viking", key: `k${i}-${Date.now()}`, pass: `pw${i}xx` }));
    ws.on("error", () => { stats.errors++; resolve(null); });
    ws.on("close", () => { stats.closed++; });
    ws.on("message", (d) => {
      stats.rx += d.length; stats.rxMsgs++;
      const s = d.toString();
      if (s.startsWith('{"t":"pong"')) { if (bot.pingAt) { stats.rtts.push(performance.now() - bot.pingAt); bot.pingAt = 0; } return; }
      if (s.startsWith('{"t":"welcome"')) {
        send({ t: "enter", map: bot.map, look: "viking", veh: "", tag: "" });
        // 실제 게임과 같은 보내기 패턴: 6초 걷기(1초에 10번 pos) / 4초 쉬기(1초에 1번)
        const phase = Math.random() * 10_000, start = Date.now();
        let last = 0;
        bot.timers.push(setInterval(() => {
          const t = (Date.now() - start + phase) % 10_000, moving = t < 6000, now = Date.now();
          if (!moving && now - last < 1000) return;
          last = now;
          if (moving) { bot.ang += 0.05; bot.x += Math.cos(bot.ang) * 0.2; bot.y += Math.sin(bot.ang) * 0.2; }
          send({ t: "pos", x: +bot.x.toFixed(2), y: +bot.y.toFixed(2), fx: 1, fy: 0, m: moving, ld: 1 });
        }, 100));
        bot.timers.push(setInterval(() => { bot.pingAt = performance.now(); send({ t: "ping" }); }, 5000 + Math.random() * 200));
        bot.timers.push(setInterval(() => send({ t: "trade", town: "venice_rialto", item: "venice_glass", n: 1, d: 1, sell: true }), 30_000 + Math.random() * 5000));
        bot.timers.push(setInterval(() => send({ t: "say", text: "안녕하세요 같이 장사해요" }), 60_000 + Math.random() * 10_000));
        bot.timers.push(setInterval(() => send({ t: "save", money: 1200, items: ["silk"], counts: [3], costs: [90] }), 15_000 + Math.random() * 3000));
        bot.timers.push(setInterval(() => send({ t: "full", at: Date.now(), h: "a".repeat(64), zip: fullZip, day: 3, money: 1200, map: bot.map, origin: "viking" }), 60_000 + Math.random() * 10_000));
        resolve(bot);
      }
    });
  });
}

const pct = (a, p) => { if (!a.length) return 0; const s = [...a].sort((x, y) => x - y); return s[Math.min(s.length - 1, Math.floor(p / 100 * s.length))]; };
const hz = 100;   // CLK_TCK
const results = [];

for (const n of steps) {
  while (bots.length < n) {
    const batch = [];
    for (let k = 0; k < 10 && bots.length + batch.length < n; k++) batch.push(makeBot(bots.length + batch.length));
    const got = await Promise.all(batch);
    for (const b of got) if (b) bots.push(b);
    await new Promise((r) => setTimeout(r, 150));
  }
  await new Promise((r) => setTimeout(r, 6000));   // 안정화
  Object.assign(stats, { rx: 0, tx: 0, rxMsgs: 0, txMsgs: 0, rtts: [] });
  const c0 = cpuTicks(PID), t0 = performance.now(), my0 = process.cpuUsage();
  await new Promise((r) => setTimeout(r, measureMs));
  const sec = (performance.now() - t0) / 1000;
  const cpu = (cpuTicks(PID) - c0) / hz / sec * 100;
  const myc = process.cpuUsage(my0); const myCpu = (myc.user + myc.system) / 1e6 / sec * 100;
  const r = {
    scenario: SCENARIO, players: bots.length, cpuPct: +cpu.toFixed(1), rssMB: +rssMB(PID).toFixed(1),
    outKBps: +(stats.rx / 1024 / sec).toFixed(1), inKBps: +(stats.tx / 1024 / sec).toFixed(1),
    outMsgsPerSec: Math.round(stats.rxMsgs / sec), inMsgsPerSec: Math.round(stats.txMsgs / sec),
    pingP50: +pct(stats.rtts, 50).toFixed(1), pingP95: +pct(stats.rtts, 95).toFixed(1), pingP99: +pct(stats.rtts, 99).toFixed(1),
    pingSamples: stats.rtts.length, closed: stats.closed, errors: stats.errors, loadGenCpuPct: +myCpu.toFixed(1),
  };
  results.push(r);
  console.log(JSON.stringify(r));
  writeFileSync(OUT, JSON.stringify(results, null, 1));
  if (r.pingP95 > 2000 || stats.closed > n * 0.2) { console.log("서버 한계 도달: 멈춤"); break; }
}
for (const b of bots) { b.timers.forEach(clearInterval); b.ws.close(); }
setTimeout(() => process.exit(0), 1500);
