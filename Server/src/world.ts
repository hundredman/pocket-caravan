/**
 * 세계 방 하나. 요청을 한 번에 하나씩 처리한다(run).
 * 2026-11-28 AWS 이전: Cloudflare Durable Object → EC2의 Node.js 서버 안의 클래스 하나.
 *   플레이어 정보는 서버 메모리의 Map(접속 → 플레이어)에 둔다. 저장소는 store.ts(DynamoDB), 자동 백업은 backups.ts(S3).
 *   알람(10초마다 유령 접속 정리 · 경매 끝)은 setTimeout으로, ping은 아래 case "ping"이 직접 답한다.
 *   게임과 주고받는 메시지 모양은 그대로다.
 *
 * 메시지는 JSON 한 줄, "t"가 종류다.
 *  2단계 (2026-10-30)
 *   게임 → 서버  {"t":"hello","v":1,"name":"윤채"}
 *   서버 → 게임  {"t":"welcome","v":1,"id":"p3","online":2}
 *   서버 → 모두  {"t":"online","online":3}                       누가 들어오거나 나갈 때
 *   서버 → 게임  {"t":"error","why":"..."}
 *  4단계 (2026-10-30) 같은 맵 사람끼리만 위치를 주고받는다
 *   게임 → 서버  {"t":"enter","map":"venice_rialto"}             접속 직후·맵을 옮길 때
 *   서버 → 게임  {"t":"room","map":"venice_rialto","players":[{id,name,x,y,fx,fy,m}…]}   그 맵에 이미 있는 사람
 *   서버 → 그 맵  {"t":"join","id":"p3","name":"윤채","x":..,"y":..,"fx":0,"fy":-1,"m":false}
 *   서버 → 그 맵  {"t":"leave","id":"p3"}                         맵을 떠나거나 접속을 끊을 때
 *   게임 → 서버  {"t":"pos","x":12.5,"y":-3.25,"fx":1,"fy":0,"m":true}   움직이는 동안 1초에 10번, 가만히 있으면 1초에 1번
 *   서버 → 그 맵  {"t":"pos","id":"p3","x":..,"y":..,"fx":..,"fy":..,"m":..}
 *   게임 → 서버  {"t":"who"}  →  서버 → 게임 {"t":"who","players":[{id,name,map}…]}   접속자 목록(시험용)
 *  5단계 (2026-10-30) 생김새: hello에 "look"(출신 아이디: venice · goryeo · viking · arabia)을 실어 보내면
 *   room · join의 플레이어 정보에 "look"이 함께 간다. 게임이 그 출신의 캐릭터 그림으로 그린다.
 *   (2026-11-08) enter에도 "look"을 실을 수 있다. 시작 화면에서 로그인하면 hello의 look은 아직 고르기 전 기본 출신이라
 *   맵에 들어갈 때(출신이 바뀌면 같은 맵에 다시 enter) 고친다. 같은 맵 사람들에게는 join으로 새 생김새가 간다
 *   (2026-11-08) enter에 "veh"(운반 수단 아이디: handcart · north_sled · arabia_camel, 걷기면 "")도 실을 수 있다.
 *   room · join의 플레이어 정보에 "veh"가 함께 가고, 게임이 그 사람 옆에 손수레·썰매·낙타를 그린다. 바꾸면 같은 맵에 다시 enter.
 *   (2026-11-08) pos에 손수레 짐 상자 수 "ld"(0~3)도 싣는다. pos · room · join으로 간다.
 *   (2026-11-08) pos에 앉기 "s"(true/false)와 앉은 모습 "sy"(그림 높이 -1~1)·"sq"(세로 눌림 0.3~1.5)를 실을 수 있다. pos · room · join으로 간다.
 *   (2026-11-09) enter에 "tag"(이름표 표시 아이디: 만국 상인회에 가입하면 "guild", 없으면 "")를 실을 수 있다.
 *   room · join의 플레이어 정보에 "tag"가 함께 가고, 게임이 이름표 위에 표시를 그린다. 바뀌면 같은 맵에 다시 enter. 안 실으면(예전 게임) 그대로
 *  6단계 (2026-10-30) 끊겨도 다시 붙기 · 서버 보호
 *   hello에 "key"(게임을 켤 때마다 새로 만드는 비밀 글자)를 실어 보낸다. 같은 key로 다시 들어오면
 *   예전 접속을 닫고 예전 번호(id)를 그대로 준다. welcome의 "name"이 실제로 쓰인 이름이다(겹치면 "윤채(2)").
 *   게임 → 서버  {"t":"ping"}  →  서버 → 게임 {"t":"pong"}      5초마다. (Cloudflare 때는 자동 응답, 지금은 case "ping"이 답한다)
 *   30초 넘게 아무 소식이 없는 접속은 닫는다(와이파이가 끊긴 채 남은 유령 접속 정리).
 *   한 사람이 1초에 30개 넘게 보내면 넘친 것은 버리고, 90개를 넘으면 접속을 닫는다.
 *   서버가 닫을 때 이유(닫는 번호): 4001 너무 많이 보냄 · 4002 버전이 다름 · 4003 응답 없음 · 4004 같은 게임이 다시 접속함
 *  7단계 (2026-10-30) 채팅
 *   게임 → 서버  {"t":"say","text":"안녕"}                         80자까지, 1초에 1번
 *   서버 → 모두  {"t":"say","id":"p3","name":"윤채","map":"venice_rialto","text":"안녕"}   보낸 사람에게도 간다
 *  8단계 (2026-10-30) 접속키 로그인 · 돈·짐 저장 · 장터 공유 · 리액션
 *   hello에 "pass"(접속키 4~32자)를 넣으면 계정으로 들어온다. 처음 보는 이름이면 계정을 만들고, 있는 이름이면 접속키가 맞아야 한다.
 *   계정은 번호(id)가 늘 같고, 같은 계정이 다른 곳에서 들어오면 예전 접속을 4004로 닫는다. 접속키가 틀리면 4005로 닫는다.
 *   접속키가 없으면 손님(저장 없음). 계정이 있는 이름은 손님이 쓸 수 없다.
 *   welcome에 "account"(계정인지) · "hasSave" · "save"({money,items,counts,costs,at}) · "seq"(마지막 거래 번호)가 붙는다.
 *   게임 → 서버  {"t":"save","money":1200,"items":["silk"],"counts":[3],"costs":[90]}     계정만. 바뀌었을 때 몇 초에 한 번
 *   게임 → 서버  {"t":"trade","town":"venice_rialto","item":"silk","n":3,"d":2.5,"sell":true}   공유 장터에서 사고판 것 (d: 재고 변화)
 *   서버 → 다른 사람 모두  {"t":"trade","seq":12,"at":…,"id":"p3","name":"윤채","town":…,"item":…,"n":3,"d":2.5,"sell":true}
 *   hello의 "since"(이 게임이 마지막으로 받은 거래 번호, 처음이면 -1)보다 뒤의, 30분 안 남의 거래를 welcome 다음에 {"t":"trades","list":[…]}로 보낸다.
 *   게임 → 서버  {"t":"emote","e":"dance","name":"춤"}  →  서버 → 같은 맵  {"t":"emote","id":"p3","e":"dance","name":"춤"}
 *  9단계 (2026-11-05) 관리 도구. 입구(index.ts)가 관리 키를 확인한 HTTP 요청만 여기 admin()으로 온다
 *   GET  /admin/status    접속자(이름·맵·계정인지·조용한 시간) · 계정 수 · 거래 기록
 *   GET  /admin/accounts  계정 목록 (접속키·소금은 빼고)
 *   POST /admin/reset     {"name":"윤채"}  접속키를 지운다. 다음에 들어올 때 넣는 접속키가 새 접속키가 된다(돈·짐·번호는 그대로)
 *   POST /admin/delete    {"names":[…]} 또는 {"prefix":"계정시험"}  "confirm":true가 없으면 지울 목록만 알려 준다
 *   POST /admin/kick      {"name":"윤채"}  접속을 4006으로 닫는다
 *   POST /admin/notice    {"text":"5분 뒤 서버 점검"}  →  서버 → 모두  {"t":"notice","text":…}
 *   welcome의 "newPass": 접속키를 지운 계정에 새 접속키를 정하고 들어왔다
 *   (11단계) welcome의 "extras":true = 이 서버가 순위표·선물을 안다. 게임은 이게 있을 때만 score·getBoards·gift를 보낸다
 *  10단계 (2026-11-07) 게임 저장 통째로 (수레·창고·평판·퀘스트까지). 돈·짐 저장(8단계)도 예전 게임을 위해 그대로 둔다
 *   welcome에 "fullOk":true(이 서버가 통째 저장을 받는다)와, 있으면 "full":{at,h,day,money,map,origin,size}(요약만)가 붙는다
 *   게임 → 서버  {"t":"full","at":…,"h":"sha256","zip":"gzip+base64","day":12,"money":1200,"map":"venice_rialto","origin":"venice"}
 *                계정만. 5초에 한 번까지. at은 그 컴퓨터에서 저장 파일을 쓴 시각, h는 저장 글(JSON)의 SHA-256
 *   서버 → 게임  {"t":"fullSaved","at":…,"h":…}
 *   게임 → 서버  {"t":"getFull"}  →  서버 → 게임  {"t":"fullData","at":…,"h":…,"zip":…}  (없으면 zip이 "")
 *   서버는 압축을 풀지 않는다. 모양(base64·길이)만 본다
 *  11단계 (2026-11-07) 무료 플랜 안에서 더한 것
 *   저장 기록: 게임 저장을 덮을 때 10분에 한 번(또는 날짜가 줄면 = 새로 시작) 예전 것을 "fullv:이름:칸"에 남긴다 (최근 5개)
 *     POST /admin/saves {"name"} 기록 보기 · POST /admin/restore {"name","slot"} 되돌리기 (지금 것도 기록에 남긴다.
 *     되돌린 저장은 at이 지금이 되어, 다음 로그인 때 게임이 "서버 것 / 이 컴퓨터 것" 고르는 창을 띄운다)
 *   순위표: 게임 → 서버 {"t":"score","board":"gondola","value":123}  계정만, 판마다 사람별 최고점 (위 20명)
 *           서버 → 게임 {"t":"scored","board","value","best","rank"}  (rank 0 = 20위 밖)
 *           게임 → 서버 {"t":"getBoards"}  →  {"t":"boards","boards":[{id,rows:[{name,value}]}]}  "money" 판은 계정 저장의 돈으로 만든다
 *   선물: 게임 → 서버 {"t":"gift","gid":"a1","to":"은샘","money":100} 또는 {…,"item":"silk","n":3,"cost":270}
 *         서버 → 받는 사람 {"t":"gift","gid":"p3:a1","from":"윤채",…}  →  받는 사람 → 서버 {"t":"giftAck","gid":"p3:a1","ok":true}
 *         서버 → 보낸 사람 {"t":"giftResult","gid":"a1","ok":…,"why":…,"to":…}  (받는 사람이 없거나 10초 안에 답이 없으면 ok:false)
 *         보낸 게임은 보낼 때 돈·짐을 빼 두고, ok:false면 돌려받는다
 *   사용량: 접속·메시지·관리 요청 수를 날마다(UTC) 세어 GET /admin/status의 "usage"로 보여 준다 (Cloudflare 무료 한도 어림이던 것을 이제 접속 통계로 쓴다. ping도 센다)
 *  12단계 (2026-11-08) 백업 · 되살리기 · 자동 백업
 *   GET /admin/backup?after=<키>&limit=<수>  저장소를 키 순서대로 조금씩 통째로 준다 (계정의 접속키 해시·소금 포함)
 *     → {"at":…,"entries":[[키,값]…],"next":"마지막 키" 또는 null}   next가 null이 될 때까지 after=next로 이어 받는다
 *   POST /admin/load {"confirm":true,"put":[[키,값]…],"del":[키…],"done":true,"names":[이름…]}  백업을 되살린다
 *     put·del은 나눠 여러 번 보낼 수 있다. "nextId"는 줄이지 않는다(예전 번호를 새 손님에게 주면 계정 번호와 겹친다)
 *     done이면 접속한 사람(names가 있으면 그 계정만)에게 알리고 1012로 닫는다. 게임은 저절로 다시 접속해서 되살린 저장을 받는다
 *   자동 백업: 매일 한국 새벽 3시(index.ts 예약 작업)에 저장소 통째로를 gzip해서 S3 "auto/날짜.json.gz"에 둔다 (최근 7일치, 2026-11-28 KV → S3)
 *     GET /admin/autobackups 목록 · POST /admin/autobackup 지금 하기 · GET /admin/autobackup?day=2026-11-08 받기(gzip, 백업 파일과 같은 JSON)
 *  13단계 (2026-11-18) 만국 경매 · 보물 상자. welcome에 "games":true (이 서버가 안다). 상태는 방 메모리에만 둔다(방이 잠들면 = 아무도 없으면 지워진다)
 *   경매: 게임 → 서버 {"t":"auc"}  (경매대를 열 때. 물건이 없고 쉬는 시간이 지났으면 새 물건을 올린다)
 *         서버 → 게임/모두 {"t":"auc","lot":"sultan_carpet","price":160,"top":"윤채","left":83000,"next":0}  (lot이 ""면 쉬는 중, next = 다음 물건까지 ms)
 *         게임 → 서버 {"t":"bid","price":170}  최고가 + 10냥부터 (처음엔 시작가부터). 부르면 남은 시간이 15초 아래면 15초로 늘린다
 *         서버 → 모두 {"t":"aucEnd","lot":…,"price":…,"top":"윤채","topId":"p3"}  끝나면 (top이 ""면 유찰). 돈을 내고 물건을 받는 것은 낙찰자 게임이 한다
 *   보물: 게임 → 서버 {"t":"trs"}  →  서버 → 게임 {"t":"trs","tid":<숨긴 시각>,"idx":…,"seed":…,"age":ms,"found":"","next":ms}  (tid 0 = 지금 없음)
 *         idx·seed로 게임이 맵(세계 맵 목록에서 idx번째)과 칸을 똑같이 고른다. 새 상자가 숨겨지면 모두에게 "trs"가 간다
 *         게임 → 서버 {"t":"trsFind","tid":…}  먼저 연 사람: {"t":"trsWon","tid"} + 모두에게 "trs"(found = 이름). 늦으면 {"t":"trsLate","tid","found"}
 */
import { promisify } from "node:util";
import { gzip } from "node:zlib";
import type { WebSocket } from "ws";
import type { Store } from "./store.js";
import { AUTO_KEEP, type BackupBox } from "./backups.js";

const gzipAsync = promisify(gzip);

export const PROTOCOL = 1;

/** 소식이 끊긴 지 이만큼 지나면 닫는다 */
const STALE_MS = 30_000;
/** 유령 접속을 살피는 간격 */
const SWEEP_MS = 10_000;
/** 1초에 받는 메시지 수: 넘치면 버리고, 크게 넘치면 닫는다 */
const RATE_SOFT = 30, RATE_HARD = 90;
/** 채팅: 글자 수 · 최소 간격 */
const SAY_MAX = 80, SAY_GAP_MS = 1000;
/** 메시지 한 개의 최대 글자 수 (짐 저장이 가장 길다). 통째 저장(full)만 FULL_CHARS까지 */
const MAX_CHARS = 16000;
/** 통째 저장: 압축 글(base64) 최대 길이 (≈ 압축 90KB, 저장 JSON 몇백 KB) · 최소 간격 */
const FULL_ZIP_MAX = 120_000, FULL_CHARS = FULL_ZIP_MAX + 2000, FULL_GAP_MS = 5000;
/** 게임 저장 기록: 남겨 두는 수 · 새 기록을 남기는 최소 간격 */
const HISTORY_KEEP = 5, HISTORY_GAP_MS = 10 * 60_000;
/** 순위표: 판 종류 수 · 판마다 남기는 사람 수 · 보내 주는 사람 수 · 점수 최소 간격 */
const BOARD_MAX = 30, BOARD_KEEP = 20, BOARD_SHOW = 10, SCORE_GAP_MS = 1000;
/** 선물: 최소 간격 · 받는 쪽 답을 기다리는 시간 · 한 번에 보내는 최대 돈·개수 */
const GIFT_GAP_MS = 2000, GIFT_WAIT_MS = 10_000, GIFT_MONEY_MAX = 1_000_000, GIFT_COUNT_MAX = 1000;
/** 사용량을 저장소에 적는 간격 */
const USAGE_SAVE_MS = 60_000;
/** 백업: 한 번에 읽는 키 수 · 한 번에 보내는 글자 수 (게임 저장 하나가 12만 자까지라 나눠 보낸다) */
const BACKUP_PAGE = 100, BACKUP_CHARS = 4_000_000;
/** 짐 저장: 물건 종류 수 */
const SAVE_ITEMS = 200;
/** 거래 기록: 남겨 두는 수 · 새로 들어온 사람에게 다시 보내 주는 기간 */
const TRADE_KEEP = 300, TRADE_REPLAY_MS = 24 * 60 * 60_000;   // 2026-11-08: 접속하지 않은 동안의 시세도 움직이게 하루치(최대 300건)
/**
 * 공용 세상 시계 (2026-11-08 팀 승인 규칙): 모두 같은 게임 시간. 서버는 기준 시각만 알려 주고, 시계는 각 게임이 계산한다.
 * 게임 시간 = 아침 8시 1일째 + (지금 − WORLD_EPOCH_MS) × 하루/현실 WORLD_SECONDS_PER_DAY초. 값을 바꾸면 모두의 날짜가 바뀐다.
 */
const WORLD_EPOCH_MS = Date.UTC(2026, 10, 1), WORLD_SECONDS_PER_DAY = 360;
/**
 * 공유 장터 재고 (2026-11-08): 물건마다 "적정 재고와의 차이(dev)"를 서버가 들고 있다.
 * 게임은 매 시간 재고를 적정치 쪽으로 MARKET_RECOVERY_PER_HOUR만큼 되돌린다(GameDatabase.stockRecoveryPerHour와 같은 값).
 * 그래서 차이는 세상 시간 1시간마다 (1 − 비율)배로 줄어든다. 오래 접속하지 않아도 모두가 같은 재고를 받는다.
 */
const MARKET_RECOVERY_PER_HOUR = 0.04, MARKET_KEEP_MIN = 0.01, MARKET_ITEMS_MAX = 2000;
interface MarketDev { dev: number; at: number; }
/**
 * 공유 장터 크기 (2026-11-08): 사람이 많아도 한 사람이 값에 주는 영향이 비슷하게, 최근 1시간 동안 접속한 사람 수만큼 장터를 키운다.
 * 배율 = 1 + (사람 − 1) / MARKET_SCALE_PER, 최대 MARKET_SCALE_MAX. 1시간 동안의 수라 잠깐 들어왔다 나가도 출렁이지 않는다.
 * 게임은 공유 장터의 적정 재고에 이 배율을 곱한다(재고와의 차이는 그대로라 값이 튀지 않는다).
 */
const ACTIVE_WINDOW_MS = 60 * 60_000, MARKET_SCALE_PER = 3, MARKET_SCALE_MAX = 3;
/** 세상 시간으로 now까지 줄어든 차이 */
function decayedDev(m: MarketDev, now: number): number {
  const hours = Math.max(0, now - m.at) / 1000 / WORLD_SECONDS_PER_DAY * 24;
  return m.dev * Math.pow(1 - MARKET_RECOVERY_PER_HOUR, hours);
}
/** 리액션 최소 간격 */
const EMOTE_GAP_MS = 400;
/** 13단계 만국 경매: 물건(희귀품 아이디) → 시작가 · 한 판 길이 · 부를 때 늘리는 시간 · 판 사이 쉬는 시간 · 최소 올림 · 최대 값 · 부르기 간격 */
const AUCTION_LOTS: Record<string, number> = {
  gold_ginseng: 120, royal_najeon: 140, murano_master: 150, queen_lace: 130,
  sultan_carpet: 160, moon_pearl: 150, sun_amber: 140, silver_fur: 130,
};
const AUCTION_MS = 60_000, AUCTION_BUMP_MS = 15_000, AUCTION_GAP_MS = 45_000, BID_STEP = 10, BID_MAX = 1_000_000, BID_GAP_MS = 400;
/** 13단계 보물 상자: 못 찾으면 사라지는 시간 · 찾은 뒤 다음 상자까지 */
const TREASURE_LIFE_MS = 40 * 60_000, TREASURE_GAP_MS = 15 * 60_000;
interface Auction { lot: string; price: number; top: string; topId: string; ends: number; }
interface Treasure { id: number; idx: number; seed: number; at: number; found: string; }
/** 관리자 알림 글자 수 */
const NOTICE_MAX = 120;

export const Close = { TooMany: 4001, Version: 4002, Timeout: 4003, Replaced: 4004, Login: 4005, Admin: 4006, Full: 4007, DailyLimit: 4008 } as const;

/**
 * 무료 이용 제한 (2026-12-02 발표).
 * - 동시 접속 100명: 서버 성능 때문이라 늘 건다. 꽉 찼을 때 새 사람이 오면, 오늘 1시간 넘게 한 사람이 있으면
 *   가장 오래 한 사람이 자리를 양보하고(4007), 없으면 새 사람을 돌려보낸다(4007).
 * - 1인 하루 1시간: 전송비(월 무료 100GB) 때문이라 이번 달 전송량이 예산 속도를 넘을 때만 건다("아끼기").
 *   그때는 5분 예고 뒤 4008로 닫고, 오늘 1시간을 다 쓴 사람은 들어오지 못한다.
 * 닫힌 게임은 다시 접속하지 않고 혼자 하기로 이어 간다. 하루·한 달은 한국 시간으로 센다.
 * exempt에 넣은 이름(소문자)은 제한을 받지 않는다(시연·점검용).
 */
export interface Limits { maxOnline: number; dailyMs: number; warnMs: number; exempt: Set<string>; egressBudget: number; }
export const DEFAULT_LIMITS: Limits = { maxOnline: 100, dailyMs: 60 * 60_000, warnMs: 5 * 60_000, exempt: new Set(), egressBudget: 100e9 };
/** 아끼기를 켜는 기준: 이번 달 전송량이 (예산 × 지난 날짜 비율 + 예산의 10%)를 넘으면. 월초에 잠깐 몰린 것으로 켜지지 않게 여유를 둔다 */
const EGRESS_SLACK = 0.1;
/** 메시지 하나에 붙는 WebSocket · TLS · TCP 머리 어림 (발표 계산 24~76바이트의 위쪽) */
const MSG_OVERHEAD = 60;
/** 서버가 내보낸 바이트 (알람마다 이번 달 합계로 옮긴다) */
let egressPending = 0;
/** 이용 시간을 저장소에 맞춰 적는 간격 (서버가 갑자기 꺼져도 이만큼만 잃는다) */
const PLAY_SAVE_MS = 60_000;
/** 환경 변수(MAX_ONLINE · DAILY_MINUTES · DAILY_SECONDS(시험용) · LIMIT_EXEMPT)로 제한을 정한다. 이상한 값은 기본값 */
export function limitsFromEnv(env: Record<string, string | undefined>): Limits {
  const num = (v: string | undefined, def: number) => { const n = Number(v); return v !== undefined && v.trim() !== "" && Number.isFinite(n) && n > 0 ? n : def; };
  const dailyMs = env.DAILY_SECONDS ? num(env.DAILY_SECONDS, 3600) * 1000 : num(env.DAILY_MINUTES, 60) * 60_000;
  return {
    egressBudget: num(env.EGRESS_GB_MONTH, DEFAULT_LIMITS.egressBudget / 1e9) * 1e9,
    maxOnline: Math.floor(num(env.MAX_ONLINE, DEFAULT_LIMITS.maxOnline)),
    dailyMs,
    warnMs: Math.min(DEFAULT_LIMITS.warnMs, dailyMs / 2),
    exempt: new Set((env.LIMIT_EXEMPT ?? "").split(",").map((x) => x.trim().toLowerCase()).filter(Boolean)),
  };
}
const KST_MS = 9 * 3600_000;
/** 한국 시간 날짜 (YYYY-MM-DD) */
function kstDay(now: number): string { return new Date(now + KST_MS).toISOString().slice(0, 10); }
/** 한국 시간 이번 달이 얼마나 지났는지 (0~1) */
function kstMonthFraction(now: number): number {
  const d = new Date(now + KST_MS);
  const start = Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), 1), end = Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + 1, 1);
  return (now + KST_MS - start) / (end - start);
}

/** 서버에 저장하는 돈·짐 (계정마다) */
interface SaveData { money: number; items: string[]; counts: number[]; costs: number[]; at: number; }

/** 통째 저장 요약 (계정에 같이 둔다). 압축 글은 "full:" + 소문자 이름에 따로 둔다 */
interface FullInfo { at: number; h: string; day: number; money: number; map: string; origin: string; size: number; saved: number; }

/** 남겨 둔 예전 게임 저장 (압축 글은 "fullv:" + 소문자 이름 + ":" + slot) */
interface FullHist extends FullInfo { slot: number; }

/** 계정 (저장소 키 "acct:" + 소문자 이름). hash가 ""이면 관리자가 접속키를 지운 것: 다음 접속키로 새로 정한다 */
interface Account {
  name: string; salt: string; hash: string; id: string; created: number; save?: SaveData; full?: FullInfo;
  /** 예전 게임 저장 요약 (최근 것이 앞) · 다음에 쓸 칸 */
  hist?: FullHist[]; histNext?: number;
}

/** 순위표 한 줄 (저장소 키 "board:" + 판 아이디, 판 목록은 "boards") */
interface BoardRow { name: string; value: number; at: number; }

/** 받는 사람의 답을 기다리는 선물 */
interface PendingGift { from: WebSocket; clientGid: string; to: WebSocket; toName: string; at: number; }

/** 날마다(UTC) 센 사용량 (저장소 키 "usage:" + 날짜) */
interface Usage { day: string; opens: number; msgs: number; admin: number; }

/** 공유 장터 거래 한 건 */
interface Trade { seq: number; at: number; id: string; name: string; town: string; item: string; n: number; d: number; sell: boolean; }

interface Player {
  id: string;
  key: string;
  /** 계정 저장소 키 ("" 이면 손님) */
  acct?: string;
  name: string;
  look: string;
  /** 운반 수단 아이디 (handcart · north_sled · arabia_camel, 걷기면 "") — 11/08 */
  veh: string;
  map: string;
  x: number;
  y: number;
  fx: number;
  fy: number;
  m: boolean;
  /** 앉아 있음 · 앉은 모습(그림 높이 sy, 세로 눌림 sq) — 11/08 */
  s?: boolean;
  sy?: number;
  sq?: number;
  /** 손수레 짐 상자 수 0~3 — 11/08 */
  ld?: number;
  /** 이름표 표시 ("guild" = 만국 상인회, 없으면 "") — 11/09 */
  tag?: string;
  /** 마지막으로 메시지를 받은 시각 (ms) */
  heard: number;
  /** 서버가 닫기로 한 접속 (닫히는 중) */
  gone?: boolean;
  /** 하루 이용 시간: 누구로 세는지(저장소 키) · 무슨 날 · 이번 접속 전까지 쓴 ms · 이번 접속(또는 마지막 적기) 시작 · 예고했는지 */
  play?: { who: string; day: string; before: number; since: number; warned: boolean; deadline?: number };
}

export class WorldRoom {
  private store: Store;
  private backups: BackupBox;
  /** 접속 → 플레이어 (Cloudflare 때 소켓에 붙여 두던 것) */
  private players = new Map<WebSocket, Player>();
  /** 처리 줄 (run) */
  private chain: Promise<unknown> = Promise.resolve();
  /** 알람: 걸린 시각 (없으면 null) */
  private alarmAt: number | null = null;
  private alarmTimer: ReturnType<typeof setTimeout> | undefined;
  /** 아이디 → 1초 칸의 시작 시각·받은 수. 방이 잠들면 지워져도 괜찮다 */
  private rate = new Map<string, { start: number; n: number; warned: boolean }>();
  private lastSay = new Map<string, number>();
  private lastEmote = new Map<string, number>();
  private lastSave = new Map<string, number>();
  private lastFull = new Map<string, number>();
  private lastScore = new Map<string, number>();
  private lastGift = new Map<string, number>();
  /** "보낸 사람 번호:보낸 게임의 gid" → 받는 사람 답을 기다리는 선물. 방이 잠들면 지워진다(보낸 게임이 시간이 지나 돌려받는다) */
  private gifts = new Map<string, PendingGift>();
  /** 공유 장터 크기용: 사람(계정·게임 키) → 마지막으로 접속해 있던 시각. 방이 잠들면 지워져도 된다(그때는 지금 접속자만 센다) */
  private recent = new Map<string, number>();
  private lastScale = 1;
  /** 13단계 만국 경매 · 보물 상자 (방이 잠들면 지워진다 — 그때는 아무도 없다) */
  private auction: Auction | null = null;
  private nextAuction = 0;
  private lastBid = new Map<string, number>();
  private treasure: Treasure | null = null;
  private nextTreasure = 0;
  /** 오늘 사용량 (저장소와 USAGE_SAVE_MS마다 맞춘다) */
  private usage: Usage = { day: "", opens: 0, msgs: 0, admin: 0 };
  private usageSaved = 0;

  private limits: Limits;
  /** 이번 달 전송량 (저장소 키 "egress:YYYY-MM") · 아끼기(하루 1시간 제한)가 켜졌는지 */
  private egress = { month: "", bytes: 0, savedAt: 0 };
  private tight = false;
  /**
   * 오늘(한국 시간) 사람마다 쓴 온라인 시간 ms. 저장소에는 하루 한 항목("play:YYYY-MM-DD")으로,
   * 바뀐 것이 있을 때 1분에 한 번만 쓴다 (사람마다 매분 쓰면 100명에 하루 14만 번이 된다).
   */
  private playDay = { day: "", map: {} as Record<string, number>, dirty: false, savedAt: 0 };

  constructor(store: Store, backups: BackupBox, limits: Partial<Limits> = {}) {
    this.store = store;
    this.backups = backups;
    this.limits = { ...DEFAULT_LIMITS, ...limits };
  }

  /**
   * 처리 줄: 접속·메시지·닫힘·알람·관리 요청을 온 순서대로 하나씩 처리한다.
   * Durable Object는 이것을 Cloudflare가 지켜 줬다. Node.js에서는 저장소(DynamoDB)를 기다리는 동안
   * 다음 메시지가 끼어들 수 있어서(장터 재고·경매 입찰이 꼬인다) 입구(server.ts)가 모든 일을 이 줄에 세운다.
   */
  run<T>(job: () => Promise<T> | T): Promise<T> {
    const next = this.chain.then(job);
    this.chain = next.catch(() => undefined);
    return next;
  }

  /** 새 접속 (Cloudflare의 fetch: 번호를 주고 플레이어 정보를 만든다) */
  async open(ws: WebSocket): Promise<void> {
    await this.tally("opens");
    const n = ((await this.store.get<number>("nextId")) ?? 0) + 1;
    await this.store.put("nextId", n);
    const me: Player = { id: `p${n}`, key: "", name: "", look: "", veh: "", map: "", x: 0, y: 0, fx: 0, fy: -1, m: false, heard: Date.now() };
    this.players.set(ws, me);
    if (this.getAlarm() === null) this.setAlarm(Date.now() + SWEEP_MS);
  }

  /** 관리 요청 (관리 키는 입구가 이미 확인했다) */
  async adminRequest(request: Request, what: string): Promise<Response> {
    await this.tally("admin");
    return this.admin(request, what);
  }

  /** 매일 자동 백업 (입구의 예약 작업이 부른다) */
  async cronBackup(): Promise<Response> {
    await this.tally("admin");
    return this.autoBackup();
  }

  /** 서버를 끄기 전: 오늘 사용량을 적고, 접속한 사람을 1012로 닫는다(게임은 저절로 다시 접속한다) */
  async shutdown(): Promise<void> {
    clearTimeout(this.alarmTimer);
    await this.saveUsage(true);
    for (const [s, p] of this.live()) this.shut(s, p, 1012, "restart");
    await this.flushPlay(true);   // 끄기 전에 오늘 몫 표를 남긴다
    if (this.egress.month) await this.store.put(`egress:${this.egress.month}`, this.egress.bytes + egressPending);   // 한 번도 안 읽었으면 쓰지 않는다(덮어쓰기 방지)
  }

  /** 알람 (Durable Object의 getAlarm·setAlarm과 같다: 하나만 걸리고, 새로 걸면 바뀐다). 울리면 줄에 서서 alarm()을 부른다 */
  private getAlarm(): number | null {
    return this.alarmAt;
  }

  private setAlarm(at: number): void {
    clearTimeout(this.alarmTimer);
    this.alarmAt = at;
    this.alarmTimer = setTimeout(() => {
      this.alarmAt = null;
      this.run(() => this.alarm())
        .catch((e) => console.error("알람 처리 실패", e))
        .finally(() => { if (this.alarmAt === null && this.live().length > 0) this.setAlarm(Date.now() + SWEEP_MS); });
    }, Math.max(0, at - Date.now()));
  }

  async webSocketMessage(ws: WebSocket, data: string | ArrayBuffer): Promise<void> {
    const me = this.players.get(ws);
    if (!me || me.gone) return;
    const now = Date.now();
    await this.tally("msgs");
    if (!this.allow(ws, me, now)) return;
    me.heard = now;

    const size = typeof data === "string" ? data.length : data.byteLength;
    if (size > FULL_CHARS) return send(ws, { t: "error", why: "메시지가 너무 깁니다" });
    let msg: any;
    try {
      msg = JSON.parse(typeof data === "string" ? data : new TextDecoder().decode(data));
    } catch {
      return send(ws, { t: "error", why: "JSON이 아닙니다" });
    }
    if (size > MAX_CHARS && msg?.t !== "full") return send(ws, { t: "error", why: "메시지가 너무 깁니다" });
    switch (msg?.t) {
      case "hello": {
        if (msg.v !== PROTOCOL) {
          send(ws, { t: "error", why: `프로토콜 버전이 다릅니다 (서버 ${PROTOCOL}). 게임을 새로 받아 주세요` });
          return this.shut(ws, me, Close.Version, "version");
        }
        me.key = cleanKey(msg.key);
        const name = cleanName(msg.name);
        const pass = typeof msg.pass === "string" ? msg.pass : "";
        let acct: Account | undefined;
        let newPass = false;
        if (name) {
          const ak = "acct:" + name.toLowerCase();
          acct = await this.store.get<Account>(ak);
          if (pass) {
            if (pass.length < 4 || pass.length > 32) return this.refuse(ws, me, "접속키는 4~32자로 정해 주세요");
            if (acct && !acct.hash) {
              // 관리자가 접속키를 지웠다: 이번에 넣은 접속키를 새 접속키로 정한다
              acct.salt = randomHex(16);
              acct.hash = await hashKey(acct.salt, pass);
              await this.store.put(ak, acct);
              newPass = true;
            } else if (acct) {
              if ((await hashKey(acct.salt, pass)) !== acct.hash) return this.refuse(ws, me, `'${acct.name}'은(는) 다른 접속키로 쓰고 있는 이름이에요`);
            } else {
              const salt = randomHex(16);
              acct = { name, salt, hash: await hashKey(salt, pass), id: me.id, created: now };
              await this.store.put(ak, acct);
            }
            me.acct = ak;
            me.id = acct.id;
            me.name = acct.name;
          } else if (acct) {
            return this.refuse(ws, me, acct.hash
              ? `'${acct.name}'은(는) 접속키가 있는 이름이에요. 접속키를 넣어 주세요`
              : `'${acct.name}'의 접속키를 새로 정해야 해요. 쓰고 싶은 접속키를 넣어 주세요`);
          }
        }
        if (me.key || me.acct) this.replaceOld(ws, me);
        if (!me.acct) me.name = this.uniqueName(name || me.id, ws);
        me.look = cleanMap(msg.look);
        if (!(await this.admitLimits(ws, me, now))) return;
        const seq = (await this.store.get<number>("tradeSeq")) ?? 0;
        send(ws, {
          t: "welcome", v: PROTOCOL, id: me.id, name: me.name, online: this.count(), seq,
          account: !!me.acct, hasSave: !!acct?.save && !!me.acct, save: me.acct ? acct?.save ?? null : null,
          fullOk: true, extras: true, games: true, ...(me.acct && acct?.full ? { full: acct.full } : {}),
          clock: { now, epoch: WORLD_EPOCH_MS, secondsPerDay: WORLD_SECONDS_PER_DAY },
          ...(msg.snap === true ? { marketOk: true, market: await this.marketNow(now), marketScale: this.seen(me, now) } : {}),
          ...(newPass ? { newPass: true } : {}),
        });
        this.broadcast({ t: "online", online: this.count(), marketScale: this.marketScale(now) }, (o) => o !== ws);
        // 공유 장터 재고를 통째로 받은 게임은 지난 거래를 다시 받으면 두 번 더해진다
        if (msg.snap !== true) await this.replayTrades(ws, me, msg.since, seq, now);
        return;
      }
      case "save": {
        if (!me.acct) return send(ws, { t: "error", why: "접속키로 들어와야 저장돼요" });
        if (now - (this.lastSave.get(me.id) ?? 0) < 1000) return;
        const save = cleanSave(msg, now);
        if (!save) return send(ws, { t: "error", why: "저장할 돈·짐 모양이 이상합니다" });
        this.lastSave.set(me.id, now);
        const acct = await this.store.get<Account>(me.acct);
        if (!acct) return;
        acct.save = save;
        await this.store.put(me.acct, acct);
        return send(ws, { t: "saved", at: save.at });
      }
      case "full": {
        if (!me.acct) return send(ws, { t: "error", why: "접속키로 들어와야 저장돼요" });
        if (now - (this.lastFull.get(me.id) ?? 0) < FULL_GAP_MS) return send(ws, { t: "error", why: "게임 저장을 너무 자주 올립니다" });
        const zip = typeof msg.zip === "string" && msg.zip.length > 0 && msg.zip.length <= FULL_ZIP_MAX && /^[A-Za-z0-9+/]+={0,2}$/.test(msg.zip) ? msg.zip as string : "";
        const h = typeof msg.h === "string" && /^[0-9a-f]{64}$/.test(msg.h) ? msg.h as string : "";
        const at = Number.isInteger(msg.at) && msg.at > 0 && msg.at < 1e14 ? msg.at as number : 0;
        if (!zip || !h || !at) return send(ws, { t: "error", why: "게임 저장 모양이 이상합니다" });
        this.lastFull.set(me.id, now);
        const acct = await this.store.get<Account>(me.acct);
        if (!acct) return;
        const int = (v: unknown) => Number.isInteger(v) && Math.abs(v as number) <= 2147483647 ? v as number : 0;
        const name = me.acct.slice("acct:".length);
        const puts: Record<string, unknown> = {};
        // 11단계 저장 기록: 덮기 전에 예전 것을 남긴다 (10분에 한 번, 또는 날짜가 줄었으면 = 새로 시작했으면 바로)
        const prev = acct.full, last = acct.hist?.[0];
        if (prev && prev.h !== h && (!last || last.h !== prev.h) && (int(msg.day) < prev.day || !last || prev.saved - last.saved >= HISTORY_GAP_MS)) {
          const prevZip = await this.store.get<string>("full:" + name);
          if (prevZip) this.keepHistory(acct, name, prev, prevZip, puts);
        }
        acct.full = { at, h, day: int(msg.day), money: int(msg.money), map: cleanMap(msg.map), origin: cleanMap(msg.origin), size: zip.length, saved: now };
        await this.store.put({ ...puts, [me.acct]: acct, ["full:" + name]: zip });
        return send(ws, { t: "fullSaved", at, h });
      }
      case "getFull": {
        if (!me.acct) return send(ws, { t: "error", why: "접속키로 들어와야 불러올 수 있어요" });
        const acct = await this.store.get<Account>(me.acct);
        const zip = (await this.store.get<string>("full:" + me.acct.slice("acct:".length))) ?? "";
        return send(ws, { t: "fullData", at: acct?.full?.at ?? 0, h: acct?.full?.h ?? "", zip: acct?.full ? zip : "" });
      }
      case "score": {
        if (!me.acct) return send(ws, { t: "error", why: "접속키로 들어와야 순위에 올라요" });
        const board = cleanBoard(msg.board);
        const value = Number.isInteger(msg.value) && msg.value >= 0 && msg.value <= 1e9 ? msg.value as number : -1;
        if (!board || board === "money" || value < 0) return send(ws, { t: "error", why: "점수 모양이 이상합니다" });
        if (now - (this.lastScore.get(me.id) ?? 0) < SCORE_GAP_MS) return;
        this.lastScore.set(me.id, now);
        const ids = (await this.store.get<string[]>("boards")) ?? [];
        if (!ids.includes(board) && ids.length >= BOARD_MAX) return send(ws, { t: "error", why: "순위표 종류가 너무 많아요" });
        const rows = (await this.store.get<BoardRow[]>("board:" + board)) ?? [];
        const mine = rows.find((r) => r.name.toLowerCase() === me.name.toLowerCase());
        if (!mine || value > mine.value) {
          const next = rows.filter((r) => r !== mine).concat({ name: me.name, value, at: now })
            .sort((a, b) => b.value - a.value || a.at - b.at).slice(0, BOARD_KEEP);
          await this.store.put({ ["board:" + board]: next, ...(ids.includes(board) ? {} : { boards: ids.concat(board) }) });
          rows.splice(0, rows.length, ...next);
        }
        const rank = rows.findIndex((r) => r.name.toLowerCase() === me.name.toLowerCase()) + 1;
        return send(ws, { t: "scored", board, value, best: Math.max(value, mine?.value ?? 0), rank });
      }
      case "getBoards": {
        const boards: { id: string; rows: { name: string; value: number }[] }[] = [];
        const money = [...(await this.accounts()).values()]
          .map((a) => ({ name: a.name, value: a.full?.money ?? a.save?.money ?? -1 }))
          .filter((r) => r.value >= 0).sort((a, b) => b.value - a.value).slice(0, BOARD_SHOW);
        boards.push({ id: "money", rows: money });
        for (const id of (await this.store.get<string[]>("boards")) ?? []) {
          const rows = (await this.store.get<BoardRow[]>("board:" + id)) ?? [];
          boards.push({ id, rows: rows.slice(0, BOARD_SHOW).map((r) => ({ name: r.name, value: r.value })) });
        }
        return send(ws, { t: "boards", boards });
      }
      case "gift": {
        const clientGid = typeof msg.gid === "string" && /^[A-Za-z0-9]{1,32}$/.test(msg.gid) ? msg.gid as string : "";
        const to = cleanName(msg.to);
        const money = Number.isInteger(msg.money) && msg.money > 0 && msg.money <= GIFT_MONEY_MAX ? msg.money as number : 0;
        const item = money ? "" : cleanMap(msg.item);
        const n = Number.isInteger(msg.n) && msg.n >= 1 && msg.n <= GIFT_COUNT_MAX ? msg.n as number : 0;
        const cost = typeof msg.cost === "number" && Number.isFinite(msg.cost) && msg.cost >= 0 && msg.cost <= 1e9 ? Math.round(msg.cost * 100) / 100 : 0;
        if (!clientGid || !to || (!money && !(item && n))) return send(ws, { t: "error", why: "선물 모양이 이상합니다" });
        const fail = (why: string) => send(ws, { t: "giftResult", gid: clientGid, ok: false, why, to });
        if (now - (this.lastGift.get(me.id) ?? 0) < GIFT_GAP_MS) return fail("선물은 2초에 한 번만 보낼 수 있어요");
        this.lastGift.set(me.id, now);
        const target = this.live().find(([s, p]) => s !== ws && p.name.toLowerCase() === to.toLowerCase());
        if (!target) return fail(`'${to}' 님이 지금 접속해 있지 않아요`);
        const gid = `${me.id}:${clientGid}`;
        this.gifts.set(gid, { from: ws, clientGid, to: target[0], toName: target[1].name, at: now });
        send(target[0], { t: "gift", gid, from: me.name, item, n: money ? 0 : n, cost: money ? 0 : cost, money });
        return send(ws, { t: "giftSent", gid: clientGid, to: target[1].name });
      }
      case "giftAck": {
        const g = typeof msg.gid === "string" ? this.gifts.get(msg.gid) : undefined;
        if (!g || g.to !== ws) return;
        this.gifts.delete(msg.gid);
        return send(g.from, { t: "giftResult", gid: g.clientGid, ok: msg.ok === true, why: cleanText(msg.why), to: me.name });
      }
      case "trade": {
        const town = cleanMap(msg.town), item = cleanMap(msg.item);
        const n = Number.isInteger(msg.n) && msg.n >= 1 && msg.n <= 1000 ? msg.n as number : 0;
        const d = typeof msg.d === "number" && Number.isFinite(msg.d) && Math.abs(msg.d) <= 10000 ? Math.round(msg.d * 1000) / 1000 : null;
        if (!town || !item || !n || d === null) return send(ws, { t: "error", why: "거래 모양이 이상합니다" });
        const seq = ((await this.store.get<number>("tradeSeq")) ?? 0) + 1;
        const trade: Trade = { seq, at: now, id: me.id, name: me.name, town, item, n, d, sell: msg.sell === true };
        const log = ((await this.store.get<Trade[]>("trades")) ?? []).concat(trade).slice(-TRADE_KEEP);
        const market = (await this.store.get<Record<string, MarketDev>>("market")) ?? {};
        const key = town + "|" + item;
        const prev = market[key];
        if (prev || Object.keys(market).length < MARKET_ITEMS_MAX) market[key] = { dev: (prev ? decayedDev(prev, now) : 0) + d, at: now };
        await this.store.put({ tradeSeq: seq, trades: log, market });
        return this.broadcast({ t: "trade", ...trade }, (o) => o !== ws);
      }
      case "emote": {
        const e = cleanMap(msg.e);
        if (!e || !me.map || now - (this.lastEmote.get(me.id) ?? 0) < EMOTE_GAP_MS) return;
        this.lastEmote.set(me.id, now);
        return this.toMap(me.map, { t: "emote", id: me.id, e, name: cleanName(msg.name) }, ws);
      }
      case "enter": {
        const map = cleanMap(msg.map);
        if (!map) return send(ws, { t: "error", why: "맵 이름이 이상합니다" });
        if (me.map && me.map !== map) this.toMap(me.map, { t: "leave", id: me.id }, ws);
        const look = cleanMap(msg.look);
        if (look) me.look = look;
        if (typeof msg.veh === "string") me.veh = cleanMap(msg.veh);   // 11/08 운반 수단 ("" = 걷기). 안 실으면(예전 게임) 그대로
        if (typeof msg.tag === "string") me.tag = cleanMap(msg.tag);   // 11/09 이름표 표시 ("" = 없음). 안 실으면 그대로
        me.map = map;
        me.m = false;
        const others = this.peers(map, ws).map(publicInfo);
        send(ws, { t: "room", map, players: others });
        this.toMap(map, { t: "join", ...publicInfo(me) }, ws);
        return;
      }
      case "pos": {
        const x = num(msg.x), y = num(msg.y);
        if (!me.map || x === null || y === null) return;
        me.x = x;
        me.y = y;
        me.fx = dir(msg.fx);
        me.fy = dir(msg.fy);
        me.m = msg.m === true;
        me.s = msg.s === true;   // 11/08 앉기
        me.sy = me.s ? clampNum(msg.sy, -1, 1, 0) : 0;
        me.sq = me.s ? clampNum(msg.sq, 0.3, 1.5, 1) : 1;
        me.ld = Number.isInteger(msg.ld) ? Math.min(3, Math.max(0, msg.ld as number)) : 0;   // 11/08 짐 상자 수
        this.toMap(me.map, { t: "pos", id: me.id, x: me.x, y: me.y, fx: me.fx, fy: me.fy, m: me.m, s: me.s, sy: me.sy, sq: me.sq, ld: me.ld }, ws);
        return;
      }
      case "say": {
        const text = cleanText(msg.text);
        if (!text) return;
        if (now - (this.lastSay.get(me.id) ?? 0) < SAY_GAP_MS) return send(ws, { t: "error", why: "조금 천천히 말해 주세요" });
        this.lastSay.set(me.id, now);
        return this.broadcast({ t: "say", id: me.id, name: me.name, map: me.map, text }, () => true);
      }
      case "auc": {   // 13단계 경매대를 열었다
        this.settleAuction(now);
        if (!this.auction && now >= this.nextAuction) {
          const lots = Object.keys(AUCTION_LOTS);
          const lot = lots[Math.floor(Math.random() * lots.length)];
          this.auction = { lot, price: AUCTION_LOTS[lot], top: "", topId: "", ends: now + AUCTION_MS };
          this.broadcast(this.aucInfo(now), (o) => o !== ws);
          this.setAlarm(Math.min(now + SWEEP_MS, this.auction.ends + 100));
        }
        return send(ws, this.aucInfo(now));
      }
      case "bid": {
        this.settleAuction(now);
        const a = this.auction;
        const price = Number.isInteger(msg.price) ? msg.price as number : -1;
        if (!a) return send(ws, { ...this.aucInfo(now), why: "지금은 경매 중인 물건이 없어요" });
        if (now - (this.lastBid.get(me.id) ?? 0) < BID_GAP_MS) return;
        if (a.topId === me.id) return send(ws, { ...this.aucInfo(now), why: "이미 가장 높이 불렀어요" });
        const min = a.top ? a.price + BID_STEP : a.price;
        if (price < min || price > BID_MAX) return send(ws, { ...this.aucInfo(now), why: `${min}냥부터 부를 수 있어요` });
        this.lastBid.set(me.id, now);
        a.price = price; a.top = me.name; a.topId = me.id;
        a.ends = Math.max(a.ends, now + AUCTION_BUMP_MS);
        this.broadcast(this.aucInfo(now), () => true);
        this.setAlarm(Math.min(now + SWEEP_MS, a.ends + 100));
        return;
      }
      case "trs": {   // 13단계 보물 상자 소문
        this.tickTreasure(now);
        return send(ws, this.trsInfo(now));
      }
      case "trsFind": {
        const t = this.treasure;
        const id = Number.isInteger(msg.tid) ? msg.tid as number : 0;
        if (!t || t.id !== id) return send(ws, { t: "trsLate", tid: id, found: "" });
        if (t.found) return send(ws, { t: "trsLate", tid: id, found: t.found });
        t.found = me.name;
        this.nextTreasure = now + TREASURE_GAP_MS;
        send(ws, { t: "trsWon", tid: id });
        return this.broadcast(this.trsInfo(now), () => true);
      }
      case "ping":   // 5초마다 오는 살아 있음 확인 (Cloudflare 때는 자동 응답이 대신 답했다)
        return send(ws, { t: "pong" });
      case "who": {
        const players = this.live().map(([, p]) => ({ id: p.id, name: p.name, map: p.map }));
        return send(ws, { t: "who", players });
      }
      default:
        return send(ws, { t: "error", why: `모르는 메시지: ${String(msg?.t)}` });
    }
  }

  // ---------------- 무료 이용 제한 (2026-12-02) ----------------

  /** 제한을 받지 않는 사람인가 (시연·점검 계정) */
  private exempt(me: Player): boolean {
    return this.limits.exempt.has(me.name.toLowerCase());
  }

  /** 오늘 몫 표를 준비한다. 날이 바뀌었으면 어제 표를 적고 오늘 표를 읽는다 */
  private async playMap(day: string): Promise<Record<string, number>> {
    if (this.playDay.day !== day) {
      await this.flushPlay(true);
      this.playDay = { day, map: (await this.store.get<Record<string, number>>(`play:${day}`)) ?? {}, dirty: false, savedAt: Date.now() };
    }
    return this.playDay.map;
  }

  /** 바뀐 오늘 몫 표를 저장소에 쓴다 (force가 아니면 1분에 한 번만) */
  private async flushPlay(force: boolean): Promise<void> {
    const pd = this.playDay, now = Date.now();
    if (!pd.day || !pd.dirty || (!force && now - pd.savedAt < PLAY_SAVE_MS)) return;
    pd.dirty = false;
    pd.savedAt = now;
    await this.store.put(`play:${pd.day}`, pd.map);
  }

  /** 이 사람의 지금까지 쓴 시간을 오늘 몫 표(메모리)에 옮긴다. 저장소에는 flushPlay가 쓴다 */
  private notePlay(p: Player, now: number): void {
    const pl = p.play;
    if (!pl || pl.day !== this.playDay.day) return;
    const total = this.played(p, now);
    pl.before = total;
    pl.since = now;
    this.playDay.map[pl.who] = total;
    this.playDay.dirty = true;
  }

  /** hello 마지막: 자리와 오늘 시간을 보고 들인다. 들이면 이용 시간을 세기 시작한다. 아니면 이유를 알리고 닫는다 */
  private async admitLimits(ws: WebSocket, me: Player, now: number): Promise<boolean> {
    if (this.exempt(me)) return true;
    const day = kstDay(now);
    const who = me.acct || (me.key ? "guest:" + me.key : "id:" + me.id);
    const before = (await this.playMap(day))[who] ?? 0;
    const usedUp = before >= this.limits.dailyMs;
    if (this.tight && usedUp) {
      this.refuseDaily(ws, me);
      return false;
    }
    // 같은 계정·게임(key)으로 다시 붙은 예전 접속은 replaceOld가 이미 닫아서 세지 않는다
    if (this.count(ws) >= this.limits.maxOnline) {
      // 꽉 찼다: 오늘 1시간 넘게 한 사람 중 가장 오래 한 사람이 자리를 내준다 (새 사람도 1시간을 넘겼으면 양보받지 않는다)
      let longest: [WebSocket, Player] | null = null;
      for (const [s, p] of this.live()) {
        if (s === ws || !p.play || this.exempt(p)) continue;
        const used = this.played(p, now);
        if (used >= this.limits.dailyMs && (!longest || used > this.played(longest[1], now))) longest = [s, p];
      }
      if (usedUp || !longest) {
        send(ws, { t: "error", why: `지금 접속한 사람이 꽉 찼어요 (최대 ${this.limits.maxOnline}명). 혼자 하기로 계속하고, 잠시 뒤 다시 접속해 주세요` });
        this.shut(ws, me, Close.Full, "full");
        return false;
      }
      const [ls, lp] = longest;
      send(ls, { t: "error", why: `접속한 사람이 꽉 차서, 오늘 ${this.minutes(this.limits.dailyMs)}분 넘게 한 분부터 새로 온 사람에게 자리를 양보해요. 혼자 하기로 계속하고, 자리가 나면 다시 접속해 주세요` });
      this.shut(ls, lp, Close.Full, "yield");
    }
    me.play = { who, day, before, since: now, warned: false };
    return true;
  }

  private minutes(ms: number): number { return Math.max(1, Math.round(ms / 60_000)); }

  private refuseDaily(ws: WebSocket, me: Player): void {
    send(ws, { t: "error", why: `이번 달 서버 데이터를 아끼는 중이라 하루 온라인 시간(${this.minutes(this.limits.dailyMs)}분)을 다 쓰면 쉬어요. 혼자 하기로 계속하고, 내일 다시 접속해 주세요` });
    this.shut(ws, me, Close.DailyLimit, "daily");
  }

  /** 이 사람이 오늘 쓴 시간 (ms) */
  private played(p: Player, now: number): number {
    return p.play ? p.play.before + (now - p.play.since) : 0;
  }

  /** 알람마다: 이번 달 전송량을 더하고, 예산 속도를 넘었는지(아끼기)를 정한다. 바뀌면 모두에게 알린다 */
  private async tickEgress(now: number): Promise<void> {
    const month = kstDay(now).slice(0, 7);
    if (this.egress.month !== month) {   // 켠 뒤 처음이거나 달이 바뀌었다: 저장소에서 이번 달 값을 읽는다
      this.egress = { month, bytes: (await this.store.get<number>(`egress:${month}`)) ?? 0, savedAt: now };
    }
    this.egress.bytes += egressPending;
    egressPending = 0;
    if (now - this.egress.savedAt >= PLAY_SAVE_MS) {
      this.egress.savedAt = now;
      await this.store.put(`egress:${month}`, this.egress.bytes);
    }
    const budget = this.limits.egressBudget;
    const tight = this.egress.bytes > budget * (kstMonthFraction(now) + EGRESS_SLACK) || this.egress.bytes >= budget;
    if (tight === this.tight) return;
    this.tight = tight;
    console.log(`아끼기 ${tight ? "켬" : "끔"}: 이번 달 전송 ${(this.egress.bytes / 1e9).toFixed(2)}GB / 예산 ${(budget / 1e9).toFixed(0)}GB`);
    this.broadcast({ t: "notice", text: tight
      ? `이번 달 서버 데이터를 아끼는 중이에요. 지금부터 한 사람당 하루 ${this.minutes(this.limits.dailyMs)}분까지 온라인으로 놀 수 있어요`
      : "서버 데이터 아끼기가 끝났어요. 온라인 시간 제한이 풀렸어요" }, () => true);
  }

  /** 알람마다: 날이 바뀌었으면 새로 센다. 아끼는 중이면 하루 시간을 다 쓴 사람에게 5분 예고 뒤 닫는다. 오늘 몫 표는 1분에 한 번 쓴다 */
  private async tickLimits(now: number): Promise<void> {
    await this.tickEgress(now);
    const day = kstDay(now);
    for (const [, p] of this.live()) {   // 한국 시간 0시를 넘겼다: 어제 몫을 어제 표에 넣고 오늘 0분부터
      if (p.play && p.play.day !== day) { this.notePlay(p, now); p.play = { ...p.play, day, before: 0, since: now, warned: false, deadline: undefined }; }
    }
    await this.playMap(day);
    for (const [s, p] of this.live()) {
      const pl = p.play;
      if (!pl) continue;
      this.notePlay(p, now);
      if (!this.tight) { pl.warned = false; pl.deadline = undefined; }
      else if (pl.deadline !== undefined && now >= pl.deadline) {
        this.refuseDaily(s, p);
      } else if (!pl.warned) {
        const left = this.limits.dailyMs - this.played(p, now);
        if (left - SWEEP_MS <= this.limits.warnMs) {   // 다음 알람 전에 예고 구간에 들어가도 지금 알린다
          pl.warned = true;
          pl.deadline = now + Math.max(left, this.limits.warnMs);   // 아끼기가 켜질 때 이미 넘긴 사람도 예고 시간은 받는다
          send(s, { t: "notice", text: `오늘 온라인 시간이 ${Math.ceil((pl.deadline - now) / 60_000)}분 남았어요. 다 쓰면 혼자 하기로 이어져요` });
        }
      }
    }
    await this.flushPlay(false);
  }

  /** 접속이 닫혔다 (게임이 닫았거나, 서버가 shut으로 닫은 뒤의 마무리). 오류로 끊겨도 ws 라이브러리가 close를 부른다 */
  async webSocketClose(ws: WebSocket): Promise<void> {
    this.left(ws);
    this.players.delete(ws);
  }

  /** 10초마다: 30초 넘게 소식 없는 접속(ping 포함: 모든 메시지가 heard를 갱신한다)을 닫는다. 아무도 없으면 쉰다 */
  async alarm(): Promise<void> {
    const now = Date.now();
    for (const [s, p] of this.live()) {
      if (now - p.heard > STALE_MS) this.shut(s, p, Close.Timeout, "timeout");
    }
    for (const [gid, g] of this.gifts)   // 받는 사람이 답이 없는 선물: 보낸 사람이 돌려받게 한다
      if (now - g.at > GIFT_WAIT_MS) { this.gifts.delete(gid); send(g.from, { t: "giftResult", gid: g.clientGid, ok: false, why: "받는 쪽이 답이 없어요", to: g.toName }); }
    // 1시간이 지나 사람 수가 줄면 공유 장터 크기도 바꿔 알린다
    const before = this.lastScale, scale = this.marketScale(now);
    if (scale !== before) this.broadcast({ t: "online", online: this.count(), marketScale: scale }, () => true);
    await this.tickLimits(now);   // 하루 이용 시간: 예고 · 다 쓰면 닫기
    this.settleAuction(now);   // 13단계 경매가 끝났으면 알린다
    this.tickTreasure(now);    // 13단계 보물 상자를 숨기거나(때가 됐으면) 치운다(너무 오래 못 찾았으면)
    await this.saveUsage(false);
    if (this.live().length > 0) this.setAlarm(Math.min(Date.now() + SWEEP_MS, this.auction ? this.auction.ends + 100 : Infinity));
    else await this.saveUsage(true);
  }

  // ---------------- 관리 도구 (2026-11-05) ----------------

  /** 관리 요청 하나. 관리 키는 입구(index.ts)가 이미 확인했다 */
  private async admin(request: Request, what: string): Promise<Response> {
    let body: any = {};
    if (request.method === "POST") {
      const text = await request.text();   // 비어 있으면 {} (자동백업 지금처럼 넣을 것이 없는 요청)
      try { body = text ? JSON.parse(text) : {}; } catch { return reply({ error: "JSON이 아닙니다" }, 400); }
      if (!body || typeof body !== "object") body = {};
    }
    const now = Date.now();
    switch (`${request.method} ${what}`) {
      case "GET status": {
        const players = this.live().map(([, p]) => (
          { id: p.id, name: p.name, map: p.map, look: p.look, account: !!p.acct, quietSec: Math.round((now - p.heard) / 1000) }
        ));
        const trades = (await this.store.get<Trade[]>("trades")) ?? [];
        return reply({
          online: players.length, players,
          accounts: (await this.accounts()).size,
          tradeSeq: (await this.store.get<number>("tradeSeq")) ?? 0,
          tradesKept: trades.length, lastTradeAt: trades.at(-1)?.at ?? 0,
          // 예전 Cloudflare 무료 한도 어림 (estimate · limit). 관리 도구·시험이 이 모양을 읽어서 그대로 둔다
          limits: {
            maxOnline: this.limits.maxOnline, dailyMinutes: this.limits.dailyMs / 60_000, tight: this.tight,
            egressMonth: this.egress.month, egressGB: +((this.egress.bytes + egressPending) / 1e9).toFixed(3), egressBudgetGB: this.limits.egressBudget / 1e9,
          },
          usage: { ...this.usage, estimate: this.usage.opens + this.usage.admin + Math.ceil(this.usage.msgs / 20), limit: 100_000 },
        });
      }
      case "POST saves": {
        const k = acctKey(body.name);
        const acct = k ? await this.store.get<Account>(k) : undefined;
        if (!acct) return reply({ error: `'${cleanName(body.name)}' 계정이 없어요` }, 404);
        const info = (f?: FullInfo) => f && { at: f.at, saved: f.saved, day: f.day, money: f.money, map: f.map, origin: f.origin, size: f.size };
        return reply({ name: acct.name, current: info(acct.full) ?? null, history: (acct.hist ?? []).map((x) => ({ slot: x.slot, ...info(x) })) });
      }
      case "POST restore": {
        const k = acctKey(body.name);
        const acct = k ? await this.store.get<Account>(k) : undefined;
        if (!acct) return reply({ error: `'${cleanName(body.name)}' 계정이 없어요` }, 404);
        const pick = (acct.hist ?? []).find((x) => x.slot === body.slot);
        const name = k.slice("acct:".length);
        const zip = pick ? await this.store.get<string>("fullv:" + name + ":" + pick.slot) : undefined;
        if (!pick || !zip) return reply({ error: "그 번호의 저장 기록이 없어요" }, 404);
        const puts: Record<string, unknown> = {};
        const curZip = await this.store.get<string>("full:" + name);
        if (acct.full && curZip && acct.full.h !== pick.h) this.keepHistory(acct, name, acct.full, curZip, puts);   // 되돌리기도 되돌릴 수 있게
        const { slot: _slot, ...picked } = pick;
        acct.full = { ...picked, at: now, saved: now };   // 지금 시각으로: 다음 로그인 때 게임이 고르는 창을 띄운다
        await this.store.put({ ...puts, [k]: acct, ["full:" + name]: zip });
        return reply({ ok: true, name: acct.name, day: picked.day, money: picked.money, map: picked.map });
      }
      case "GET accounts": {
        const online = new Set(this.live().map(([, p]) => p.acct ?? ""));
        const list = [...(await this.accounts())].map(([k, a]) => ({
          name: a.name, id: a.id, created: a.created, online: online.has(k), needsPass: !a.hash,
          savedAt: a.save?.at ?? 0, money: a.save?.money ?? null, kinds: a.save?.items.length ?? 0,
          fullAt: a.full?.saved ?? 0, fullDay: a.full?.day ?? null, fullMap: a.full?.map ?? "", fullSize: a.full?.size ?? 0,
        }));
        list.sort((a, b) => a.created - b.created);
        return reply({ count: list.length, accounts: list });
      }
      case "POST reset": {
        const k = acctKey(body.name);
        const acct = k ? await this.store.get<Account>(k) : undefined;
        if (!acct) return reply({ error: `'${cleanName(body.name)}' 계정이 없어요` }, 404);
        acct.salt = "";
        acct.hash = "";
        await this.store.put(k, acct);
        return reply({ ok: true, name: acct.name });
      }
      case "POST delete": {
        const all = await this.accounts();
        let keys: string[];
        if (Array.isArray(body.names)) {
          keys = body.names.map(acctKey).filter((k: string) => k && all.has(k));
        } else if (typeof body.prefix === "string") {
          const pre = cleanName(body.prefix).toLowerCase();
          if ([...pre].length < 2) return reply({ error: "prefix는 2자 이상으로 넣어 주세요" }, 400);
          keys = [...all.keys()].filter((k) => k.startsWith("acct:" + pre));
        } else {
          return reply({ error: "names(이름 목록)나 prefix(이름 앞부분)를 넣어 주세요" }, 400);
        }
        const names = keys.map((k) => all.get(k)!.name);
        if (body.confirm !== true) return reply({ dry: true, match: names });
        const gone = new Set(keys);
        for (const [s, p] of this.live()) if (p.acct && gone.has(p.acct)) this.kick(s, p, "계정이 지워져서 접속을 끊었어요");
        const withFull = keys.flatMap((k) => {
          const n = k.slice("acct:".length);
          return [k, "full:" + n, ...Array.from({ length: HISTORY_KEEP }, (_, i) => `fullv:${n}:${i}`)];
        });
        for (let i = 0; i < withFull.length; i += 128) await this.store.delete(withFull.slice(i, i + 128));
        // 순위표에서도 뺀다
        const lower = new Set(names.map((n) => n.toLowerCase()));
        for (const id of (await this.store.get<string[]>("boards")) ?? []) {
          const rows = (await this.store.get<BoardRow[]>("board:" + id)) ?? [];
          const kept = rows.filter((r) => !lower.has(r.name.toLowerCase()));
          if (kept.length !== rows.length) await this.store.put("board:" + id, kept);
        }
        return reply({ deleted: names });
      }
      case "POST kick": {
        const name = cleanName(body.name).toLowerCase();
        if (!name) return reply({ error: "name(이름)을 넣어 주세요" }, 400);
        let kicked = 0;
        for (const [s, p] of this.live()) if (p.name.toLowerCase() === name) { this.kick(s, p, "관리자가 접속을 끊었어요"); kicked++; }
        return reply({ kicked });
      }
      case "POST notice": {
        const text = typeof body.text === "string" ? [...plain(body.text)].slice(0, NOTICE_MAX).join("").trim() : "";
        if (!text) return reply({ error: "text(알림 글)가 비어 있어요" }, 400);
        this.broadcast({ t: "notice", text }, () => true);
        return reply({ sent: this.count(), text });
      }
      case "GET backup": {
        const q = new URL(request.url).searchParams;
        const after = q.get("after") ?? "";
        const limit = Math.min(BACKUP_PAGE, Math.max(1, Number.parseInt(q.get("limit") ?? "", 10) || BACKUP_PAGE));
        const page = await this.store.list({ ...(after ? { startAfter: after } : {}), limit });
        const entries: [string, unknown][] = [];
        let chars = 0, cut = false;
        for (const [k, v] of page) {
          const len = k.length + (JSON.stringify(v)?.length ?? 0);
          if (entries.length > 0 && chars + len > BACKUP_CHARS) { cut = true; break; }
          entries.push([k, v]);
          chars += len;
        }
        const more = cut || page.size === limit;
        return reply({ at: now, entries, next: more && entries.length > 0 ? entries[entries.length - 1][0] : null });
      }
      case "POST load": {
        if (body.confirm !== true) return reply({ error: "되살리려면 confirm:true를 넣어 주세요" }, 400);
        const put: unknown[] = Array.isArray(body.put) ? body.put : [];
        const del: unknown[] = Array.isArray(body.del) ? body.del : [];
        const okKey = (k: unknown): k is string => typeof k === "string" && k.length > 0 && k.length <= 2048;
        if (!put.every((e) => Array.isArray(e) && e.length === 2 && okKey(e[0]))) return reply({ error: "put은 [[키,값]…] 모양이어야 해요" }, 400);
        if (!del.every(okKey)) return reply({ error: "del은 [키…] 모양이어야 해요" }, 400);
        const nextId = (await this.store.get<number>("nextId")) ?? 0;
        const puts = (put as [string, unknown][]).map(([k, v]): [string, unknown] => [k, k === "nextId" ? Math.max(nextId, Number(v) || 0) : v]);
        for (let i = 0; i < puts.length; i += 128) await this.store.put(Object.fromEntries(puts.slice(i, i + 128)));
        for (let i = 0; i < del.length; i += 128) await this.store.delete((del as string[]).slice(i, i + 128));
        let closed = 0;
        if (body.done === true) {
          const only = Array.isArray(body.names) ? new Set(body.names.map(acctKey).filter(Boolean)) : null;
          for (const [s, p] of this.live()) {
            if (only && !(p.acct && only.has(p.acct))) continue;
            send(s, { t: "notice", text: "관리자가 서버 저장을 되살렸어요. 잠깐 끊겼다가 다시 접속해요" });
            this.shut(s, p, 1012, "restored");
            closed++;
          }
        }
        return reply({ ok: true, put: puts.length, del: del.length, closed });
      }
      case "GET autobackups": {
        const days = (await this.backups.days()).map((d) => ({ day: d.day, ...d.meta }));
        return reply({ keep: AUTO_KEEP, days });
      }
      case "POST autobackup":
        return this.autoBackup();
      case "GET autobackup": {
        const day = new URL(request.url).searchParams.get("day") ?? "";
        if (!/^\d{4}-\d{2}-\d{2}$/.test(day)) return reply({ error: "day=2026-11-08 모양으로 날짜를 넣어 주세요" }, 400);
        const gz = await this.backups.get(day);
        if (!gz) return reply({ error: `${day} 자동 백업이 없어요` }, 404);
        return new Response(gz, { headers: { "content-type": "application/gzip" } });
      }
      default:
        return reply({ error: `모르는 관리 요청: ${request.method} /admin/${what}` }, 404);
    }
  }

  /** 모든 계정 (저장소 키 → 계정) */
  private async accounts(): Promise<Map<string, Account>> {
    return this.store.list<Account>({ prefix: "acct:" });
  }

  /**
   * 자동 백업 하나: 저장소 통째로(백업 파일과 같은 JSON)를 gzip해서 S3에 파일 하나로 둔다. 같은 날 다시 하면 덮는다.
   * 7일 지난 파일은 S3 수명 주기 규칙이 지운다 (Cloudflare KV 때의 조각 나누기·지우기 코드는 뺐다)
   */
  private async autoBackup(): Promise<Response> {
    const now = Date.now();
    const entries = Object.fromEntries(await this.store.list());
    const keys = Object.keys(entries).length;
    const json = JSON.stringify({ kind: "pocket-caravan-backup", v: 1, server: "auto", at: now, count: keys, entries });
    const zip = new Uint8Array(await gzipAsync(json));
    const day = new Date(now).toISOString().slice(0, 10);
    await this.backups.put(day, zip, { at: now, keys, bytes: zip.length, parts: 1 });
    return reply({ ok: true, day, keys, bytes: zip.length, parts: 1, removed: 0 });
  }

  /** 예전 게임 저장 하나를 기록 칸에 남긴다 (칸은 돌아가며 쓴다). 저장소에 쓸 것은 puts에 더하고 acct를 고친다 */
  private keepHistory(acct: Account, name: string, info: FullInfo, zip: string, puts: Record<string, unknown>): void {
    const slot = (acct.histNext ?? 0) % HISTORY_KEEP;
    acct.histNext = slot + 1;
    acct.hist = [{ ...info, slot }, ...(acct.hist ?? []).filter((x) => x.slot !== slot)].slice(0, HISTORY_KEEP);
    puts[`fullv:${name}:${slot}`] = zip;
  }

  /** 사용량 하나 세기. 날이 바뀌었거나 방이 새로 켜졌으면 저장소에 적어 둔 오늘 값부터 이어 센다 */
  private async tally(kind: "opens" | "msgs" | "admin"): Promise<void> {
    const day = new Date().toISOString().slice(0, 10);
    if (this.usage.day !== day) {
      if (this.usage.day) await this.saveUsage(true);
      this.usage = (await this.store.get<Usage>("usage:" + day)) ?? { day, opens: 0, msgs: 0, admin: 0 };
      this.usageSaved = Date.now();
    }
    this.usage[kind]++;
  }

  /** 사용량을 저장소에 적는다 (now가 아니면 USAGE_SAVE_MS가 지났을 때만: 무료 한도의 '쓰기 수'를 아끼려고) */
  private async saveUsage(now: boolean): Promise<void> {
    if (!this.usage.day || (!now && Date.now() - this.usageSaved < USAGE_SAVE_MS)) return;
    this.usageSaved = Date.now();
    await this.store.put("usage:" + this.usage.day, this.usage);
  }

  /** 관리자가 접속을 닫는다: 이유를 알리고 4006으로 닫는다 (게임은 다시 접속하지 않는다) */
  private kick(ws: WebSocket, me: Player, why: string): void {
    send(ws, { t: "error", why });
    this.shut(ws, me, Close.Admin, "admin");
  }

  /** 로그인 실패: 이유를 알리고 4005로 닫는다 (게임은 다시 접속하지 않는다) */
  private refuse(ws: WebSocket, me: Player, why: string): void {
    send(ws, { t: "error", why });
    this.shut(ws, me, Close.Login, "login");
  }

  /** 들어온 사람이 아직 못 받은 남의 거래(30분 안)를 한 번에 보낸다 */
  /** 이 사람이 지금 접속해 있음을 남기고 공유 장터 배율을 돌려준다 */
  private seen(me: Player, now: number): number {
    this.recent.set(me.acct || me.key || me.id, now);
    return this.marketScale(now);
  }

  /** 지금 접속자 + 최근 1시간 안에 접속해 있던 사람 수로 정한 공유 장터 배율 */
  private marketScale(now: number): number {
    const people = new Set<string>();
    for (const [key, at] of this.recent) {
      if (now - at <= ACTIVE_WINDOW_MS) people.add(key);
      else this.recent.delete(key);
    }
    for (const [, p] of this.live()) people.add(p.acct || p.key || p.id);
    const scale = Math.min(MARKET_SCALE_MAX, 1 + (Math.max(1, people.size) - 1) / MARKET_SCALE_PER);
    this.lastScale = Math.round(scale * 1000) / 1000;
    return this.lastScale;
  }

  /** 공유 장터 재고 차이를 지금 시각으로 줄여서 보낸다. 거의 0이 된 것은 지운다 */
  private async marketNow(now: number): Promise<{ town: string; item: string; dev: number }[]> {
    const market = (await this.store.get<Record<string, MarketDev>>("market")) ?? {};
    const list: { town: string; item: string; dev: number }[] = [];
    let pruned = false;
    for (const [key, m] of Object.entries(market)) {
      const dev = decayedDev(m, now);
      if (Math.abs(dev) < MARKET_KEEP_MIN) { delete market[key]; pruned = true; continue; }
      const [town, item] = key.split("|");
      list.push({ town, item, dev: Math.round(dev * 1000) / 1000 });
    }
    if (pruned) await this.store.put("market", market);
    return list;
  }

  private async replayTrades(ws: WebSocket, me: Player, since: unknown, seq: number, now: number): Promise<void> {
    let from = typeof since === "number" && Number.isInteger(since) ? since : -1;
    if (from > seq) from = -1;   // 서버 기록이 지워졌다
    const log = (await this.store.get<Trade[]>("trades")) ?? [];
    const list = log.filter((t) => t.seq > from && now - t.at < TRADE_REPLAY_MS && t.id !== me.id);
    if (list.length > 0) send(ws, { t: "trades", list });
  }

  /** 1초 칸마다 받은 수를 센다. 넘치면 false(버림), 크게 넘치면 닫는다 */
  private allow(ws: WebSocket, me: Player, now: number): boolean {
    let r = this.rate.get(me.id);
    if (!r || now - r.start >= 1000) this.rate.set(me.id, r = { start: now, n: 0, warned: false });
    r.n++;
    if (r.n > RATE_HARD) { this.shut(ws, me, Close.TooMany, "too_many"); return false; }
    if (r.n > RATE_SOFT) {
      if (!r.warned) { r.warned = true; send(ws, { t: "error", why: "메시지를 너무 많이 보냅니다" }); }
      return false;
    }
    return true;
  }

  /**
   * 같은 게임(key)이나 같은 계정으로 남아 있던 예전 접속을 닫는다.
   * 손님은 예전 번호를 이어받고, 계정은 원래 계정 번호를 쓴다.
   */
  private replaceOld(ws: WebSocket, me: Player): void {
    for (const [s, p] of this.live()) {
      if (s === ws) continue;
      const sameGame = !!me.key && p.key === me.key;
      const sameAcct = !!me.acct && p.acct === me.acct;
      if (!sameGame && !sameAcct) continue;
      if (!me.acct) { this.rate.delete(me.id); me.id = p.id; }
      this.shut(s, p, Close.Replaced, "replaced");
    }
  }

  /** 다른 사람이 이미 쓰는 이름이면 뒤에 (2), (3)… 을 붙인다 (16자 안에서) */
  private uniqueName(name: string, ws: WebSocket): string {
    const taken = new Set(this.live().filter(([s]) => s !== ws).map(([, p]) => p.name.toLowerCase()));
    if (!taken.has(name.toLowerCase())) return name;
    for (let i = 2; ; i++) {
      const tail = `(${i})`;
      const candidate = [...name].slice(0, 16 - tail.length).join("") + tail;
      if (!taken.has(candidate.toLowerCase())) return candidate;
    }
  }

  /** 서버 쪽에서 접속을 닫는다. 맵 사람들과 접속자 수를 바로 맞춘다 */
  private shut(ws: WebSocket, me: Player, code: number, reason: string): void {
    this.left(ws);
    me.gone = true;
    try { ws.close(code, reason); } catch { /* 이미 닫힘 */ }
  }

  /** 접속이 끊긴 사람을 그 맵 사람들에게 알리고 접속자 수를 갱신한다 (한 번만) */
  private left(ws: WebSocket): void {
    const me = this.players.get(ws);
    if (!me || me.gone) return;
    this.rate.delete(me.id);
    this.lastSay.delete(me.id);
    this.lastEmote.delete(me.id);
    this.lastSave.delete(me.id);
    this.lastFull.delete(me.id);
    this.lastScore.delete(me.id);
    this.lastGift.delete(me.id);
    for (const [gid, g] of this.gifts) {
      if (g.to === ws) { this.gifts.delete(gid); send(g.from, { t: "giftResult", gid: g.clientGid, ok: false, why: "받는 사람이 접속을 끊었어요", to: g.toName }); }
      else if (g.from === ws) this.gifts.delete(gid);
    }
    if (me.map) this.toMap(me.map, { t: "leave", id: me.id }, ws);
    if (me.play) {   // 나간 사람의 이용 시간을 오늘 몫 표(메모리)에 남긴다. 저장소에는 다음 알람이 쓴다
      this.notePlay(me, Date.now());
      me.play = undefined;
    }
    this.seen(me, Date.now());
    this.broadcast({ t: "online", online: this.count(ws), marketScale: this.marketScale(Date.now()) }, (o) => o !== ws);
  }

  /** 살아 있는 접속 (서버가 닫는 중인 것은 뺀다) */
  // ---------------- 13단계 만국 경매 · 보물 상자 (2026-11-18) ----------------

  private aucInfo(now: number) {
    const a = this.auction;
    return a
      ? { t: "auc", lot: a.lot, price: a.price, top: a.top, left: Math.max(0, a.ends - now), next: 0 }
      : { t: "auc", lot: "", price: 0, top: "", left: 0, next: Math.max(0, this.nextAuction - now) };
  }

  /** 시간이 다 된 경매를 끝내고 모두에게 알린다 (낙찰자 게임이 돈을 내고 물건을 받는다) */
  private settleAuction(now: number): void {
    const a = this.auction;
    if (!a || now < a.ends) return;
    this.auction = null;
    this.nextAuction = now + AUCTION_GAP_MS;
    this.broadcast({ t: "aucEnd", lot: a.lot, price: a.price, top: a.top, topId: a.topId }, () => true);
  }

  private trsInfo(now: number) {
    const t = this.treasure;
    return t
      ? { t: "trs", tid: t.id, idx: t.idx, seed: t.seed, age: Math.max(0, now - t.at), found: t.found, next: Math.max(0, this.nextTreasure - now) }
      : { t: "trs", tid: 0, idx: 0, seed: 0, age: 0, found: "", next: Math.max(0, this.nextTreasure - now) };
  }

  /** 보물 상자: 찾은 뒤 쉬는 시간이 지났으면 새로 숨기고, 너무 오래 못 찾았으면 치운다. 바뀌면 모두에게 알린다 */
  private tickTreasure(now: number): void {
    const t = this.treasure;
    if (t && !t.found && now - t.at > TREASURE_LIFE_MS) {
      this.treasure = null;
      this.nextTreasure = now + TREASURE_GAP_MS / 3;
      this.broadcast(this.trsInfo(now), () => true);
      return;
    }
    if ((t && !t.found) || now < this.nextTreasure || this.live().length === 0) return;
    this.treasure = { id: now, idx: Math.floor(Math.random() * 100000), seed: Math.floor(Math.random() * 1_000_000_000), at: now, found: "" };
    this.nextTreasure = now + TREASURE_GAP_MS;
    this.broadcast(this.trsInfo(now), () => true);
  }

  private live(): [WebSocket, Player][] {
    const out: [WebSocket, Player][] = [];
    for (const [s, p] of this.players) if (!p.gone) out.push([s, p]);
    return out;
  }

  private count(except?: WebSocket): number {
    return this.live().filter(([s]) => s !== except).length;
  }

  /** 같은 맵에 있는 다른 사람들 (except 소켓은 뺀다) */
  private peers(map: string, except: WebSocket): Player[] {
    return this.live().filter(([s, p]) => s !== except && p.map === map).map(([, p]) => p);
  }

  private toMap(map: string, msg: unknown, except: WebSocket): void {
    const json = JSON.stringify(msg);
    for (const [s, p] of this.live()) if (s !== except && p.map === map) sendRaw(s, json);
  }

  private broadcast(msg: unknown, filter: (s: WebSocket) => boolean): void {
    const json = JSON.stringify(msg);
    for (const [s] of this.live()) if (filter(s)) sendRaw(s, json);
  }
}

function publicInfo(p: Player) {
  return { id: p.id, name: p.name, look: p.look, veh: p.veh ?? "", tag: p.tag ?? "", x: p.x, y: p.y, fx: p.fx, fy: p.fy, m: p.m, s: p.s ?? false, sy: p.sy ?? 0, sq: p.sq ?? 1, ld: p.ld ?? 0 };
}

function send(ws: WebSocket, msg: unknown): void {
  sendRaw(ws, JSON.stringify(msg));
}

function sendRaw(ws: WebSocket, json: string): void {
  try { ws.send(json); egressPending += Buffer.byteLength(json) + MSG_OVERHEAD; } catch { /* 끊긴 소켓 */ }
}

/** 관리 요청의 답 (JSON) */
function reply(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json; charset=utf-8" } });
}

/** 순위표 판 아이디: 영문 소문자·숫자·밑줄 32자까지 */
function cleanBoard(id: unknown): string {
  return typeof id === "string" && /^[a-z0-9_]{1,32}$/.test(id) ? id : "";
}

/** 이름 → 계정 저장소 키 ("" 이면 이름이 이상하다) */
function acctKey(name: unknown): string {
  const n = cleanName(name);
  return n ? "acct:" + n.toLowerCase() : "";
}

/** 화면에 그대로 찍히는 글: 제어 문자는 빈칸으로, 꺾쇠(<>)는 글자 꾸미기 태그가 되지 않게 바꾼다 */
function plain(s: string): string {
  return s.replace(/[\p{Cc}\p{Cf}]/gu, " ").replace(/</g, "‹").replace(/>/g, "›").replace(/\s+/g, " ").trim();
}

/** 이름: 16자까지 */
function cleanName(name: unknown): string {
  return typeof name === "string" ? [...plain(name)].slice(0, 16).join("").trim() : "";
}

/** 채팅: 80자까지 */
function cleanText(text: unknown): string {
  return typeof text === "string" ? [...plain(text)].slice(0, SAY_MAX).join("").trim() : "";
}

/** 저장할 돈·짐: 모양이 맞을 때만 */
function cleanSave(m: any, now: number): SaveData | null {
  const money = m?.money;
  if (!Number.isInteger(money) || money < 0 || money > 2147483647) return null;
  const items = m.items, counts = m.counts, costs = m.costs;
  if (!Array.isArray(items) || !Array.isArray(counts) || !Array.isArray(costs)) return null;
  if (items.length > SAVE_ITEMS || items.length !== counts.length || items.length !== costs.length) return null;
  for (let i = 0; i < items.length; i++) {
    if (!cleanMap(items[i])) return null;
    if (!Number.isInteger(counts[i]) || counts[i] < 1 || counts[i] > 1_000_000) return null;
    if (typeof costs[i] !== "number" || !Number.isFinite(costs[i]) || costs[i] < 0 || costs[i] > 1e9) return null;
  }
  return { money, items, counts, costs: costs.map((c: number) => Math.round(c * 100) / 100), at: now };
}

/** 접속키 확인용: 소금 + 접속키의 SHA-256 (접속키 자체는 저장하지 않는다) */
async function hashKey(salt: string, pass: string): Promise<string> {
  const buf = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(`${salt}:${pass}`));
  return [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

function randomHex(bytes: number): string {
  const a = new Uint8Array(bytes);
  crypto.getRandomValues(a);
  return [...a].map((b) => b.toString(16).padStart(2, "0")).join("");
}

/** 다시 접속 확인용 비밀 글자: 영문·숫자 16~64자 */
function cleanKey(key: unknown): string {
  return typeof key === "string" && /^[A-Za-z0-9]{16,64}$/.test(key) ? key : "";
}

/** 맵·출신 아이디: 영문·숫자·밑줄만, 64자까지 (고려 일부 맵은 Gaegyeong처럼 대문자로 시작) */
function cleanMap(map: unknown): string {
  return typeof map === "string" && /^[A-Za-z0-9_]{1,64}$/.test(map) ? map : "";
}

/** 11/08 앉은 모습 숫자: 범위 밖·숫자 아님이면 기본값, 소수 둘째 자리까지 */
function clampNum(v: unknown, lo: number, hi: number, def: number): number {
  return typeof v === "number" && Number.isFinite(v) ? Math.round(Math.min(hi, Math.max(lo, v)) * 100) / 100 : def;
}

/** 좌표: 유한한 숫자만, 소수 둘째 자리까지 */
function num(v: unknown): number | null {
  return typeof v === "number" && Number.isFinite(v) && Math.abs(v) < 100000 ? Math.round(v * 100) / 100 : null;
}

/** 바라보는 방향 한 축: -1 · 0 · 1 */
function dir(v: unknown): number {
  return v === 1 || v === -1 ? v : 0;
}
