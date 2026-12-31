// #594: the server's answers as a page gets them. import { ... } from "./drive.mjs"
export const app = process.env.APP ?? "http://127.0.0.1:5594", stub = process.env.STUB ?? "http://127.0.0.1:5595";
export const mode = (set) => fetch(stub + "/mode", { method: "POST", body: JSON.stringify(set) }).then((r) => r.json());
export const calls = () => fetch(stub + "/calls").then((r) => r.json());
const post = (path, body) => fetch(app + path, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(body) });
/** Every event of a stream, with the seconds it came at. */
export async function events(response, until = () => false, limit = 700) {
  const started = Date.now(), got = Object.assign([], { from: started });
  if (!response.ok) return [["HTTP " + response.status, 0, (await response.text()).slice(0, 200)]];
  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
  let text = "";
  const timer = setTimeout(() => (got.push(["GIVEN UP", limit]), reader.cancel().catch(() => {})), limit * 1000);
  try {
    for (;;) {
      const { value, done } = await reader.read();
      if (done) break;
      text += value;
      const blocks = text.split("\n\n");
      text = blocks.pop();
      for (const block of blocks) {
        const name = block.match(/^event: (.*)/)?.[1];
        const at = (Date.now() - started) / 1000;
        if (name === "NarrationDelta") { got.told = (got.told ?? 0) + 1; continue; }
        got.push([name, at, name === "Stage" || name === "Failed" ? block.split("data: ")[1].slice(0, 220) : ""]);
      }
      if (until(got)) { await reader.cancel(); break; }
    }
  } catch (error) { got.push(["BROKE", (Date.now() - started) / 1000, String(error)]); }
  clearTimeout(timer);
  return got;
}
export const shown = (got) => got.map(([name, at, what]) => `${name}${what ? ` ${what}` : ""} ${at.toFixed?.(1) ?? at}s`).join("\n    ") + (got.told ? `\n    (${got.told} words streamed)` : "");
export const begin = async (body = { Tale: "compass" }) => { const r = await post("/api/stories", body); return { id: r.headers.get("x-story-id"), got: await events(r) }; };
export const story = async (id) => { const r = await fetch(`${app}/api/stories/${id}`); return r.ok ? r.json() : { error: r.status + " " + (await r.text()) }; };
export const turn = async (id, words, more = {}, until, limit) => { const view = await story(id); const last = view.Pages?.at(-1); return events(await post(`/api/stories/${id}/turns`, { Input: words, LastPage: last && { Number: last.Number, Narration: last.Narration }, ...more }), until, limit); };
