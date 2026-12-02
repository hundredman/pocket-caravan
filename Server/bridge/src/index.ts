/**
 * 옛 주소 다리 (2026-11-28 AWS 이전). wrangler.jsonc 설명 참고.
 * - GET /ws : 옛 빌드의 접속을 새 서버(MOVED_TO)로 넘긴다. 같은 요청을 새 주소로 보내면 Cloudflare가 WebSocket을 그대로 이어 준다.
 *             메시지는 다리를 거치기만 하고 여기서 세지 않는다 (접속 한 번이 요청 한 번)
 * - GET /   : 살아 있는지 확인용 글자
 * 관리 도구(/admin/)는 새 서버 주소로 쓴다 (tools/admin.mjs --server).
 */
import { DurableObject } from "cloudflare:workers";

export interface Env {
  /** 새 서버의 게임 접속 주소 (wss://도메인/ws) */
  MOVED_TO?: string;
}

/** 옛 세계 방: 데이터를 남겨 두려고 이름만 둔다. 다리 상태에서는 쓰지 않는다 */
export class WorldRoom extends DurableObject<Env> {
  async fetch(): Promise<Response> {
    return new Response("이 세계 방은 쉬고 있어요 (서버를 옮겼어요)", { status: 410 });
  }
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    if (url.pathname === "/ws") {
      if (request.headers.get("Upgrade") !== "websocket") return new Response("WebSocket으로만 접속할 수 있습니다", { status: 426 });
      const to = env.MOVED_TO ?? "";
      if (!/^wss?:\/\//.test(to) || to.includes("example.com")) return new Response("새 서버 주소(MOVED_TO)가 아직 없어요", { status: 503 });
      // fetch는 http(s) 주소를 받는다: wss → https, ws → http (Upgrade 머리말이 그대로 가서 WebSocket으로 이어진다)
      return fetch(new Request(to.replace(/^ws/, "http"), request));
    }
    if (url.pathname === "/") return new Response("Pocket Caravan server OK (moved)");
    return new Response("Not found", { status: 404 });
  },
} satisfies ExportedHandler<Env>;
