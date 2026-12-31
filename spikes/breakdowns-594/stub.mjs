// #594: a stand-in for LM Studio that answers every call with the smallest answer its schema allows, and breaks on demand.
// node stub.mjs <port>. POST /mode {"mode": ..., "after": n, "count": m}: m calls from the n-th on (default: at once, all).
// modes: ok | drop (the socket is closed) | hang (never answers) | slow (3 s a call) | garbage (not JSON) | empty | 500 |
//        400 (as while unloading; the model list says not-loaded) | cut (a stream stops half way, its socket closed) | stall (a stream stops half way, open)
import http from "node:http";
const port = Number(process.argv[2]);
let mode = "ok", after = 0, until = Infinity, calls = 0, state = "loaded", choose = {};
const log = [];
const least = (schema, root, name = "") => {
  if (schema.$ref) return least(schema.$ref.split("/").slice(1).reduce((at, key) => at[decodeURIComponent(key)], root), root, name);
  if (name in choose) return choose[name];
  if (schema.const !== undefined) return schema.const;
  if (schema.enum) return schema.enum[0];
  const any = schema.anyOf ?? schema.oneOf;
  if (any) return least(any.find((one) => one.type === "null") ?? any[0], root, name);
  const type = Array.isArray(schema.type) ? (schema.type.includes("null") ? "null" : schema.type[0]) : schema.type;
  if (type === "object") return Object.fromEntries((schema.required ?? Object.keys(schema.properties ?? {})).map((key) => [key, least(schema.properties[key], root, key)]));
  if (type === "array") return Array.from({ length: schema.minItems ?? 0 }, () => least(schema.items, root, name));
  if (type === "integer" || type === "number") return schema.minimum ?? 0;
  if (type === "boolean") return false;
  if (type === "null") return null;
  return name === "beat" ? "They look round, and the tide goes on rising." : "a grey stone";
};
const words = "The tide climbs the shingle while the rain eases. Mira lifts her lantern and Bram listens to the pines. Nothing moves but the water, and the two of them stand a moment longer before the dark mouth of the path.".split(/(?<= )/);
http.createServer((request, response) => {
  let body = "";
  request.on("data", (part) => (body += part)).on("end", async () => {
    const reply = (status, value) => (response.writeHead(status, { "content-type": "application/json" }), response.end(typeof value === "string" ? value : JSON.stringify(value)));
    if (request.url === "/mode") { const set = JSON.parse(body); mode = set.mode ?? "ok"; after = calls + (set.after ?? 0); until = after + (set.count ?? Infinity); state = mode === "400" ? "not-loaded" : "loaded"; choose = set.choose ?? {}; return reply(200, { mode, calls }); }
    if (request.url === "/calls") return reply(200, log.splice(0));
    if (request.url.startsWith("/api/v0/models")) return mode === "drop" && calls >= after ? request.socket.destroy() : reply(200, { data: [{ id: "google/gemma-4-26b-a4b-qat", state }] });
    const asked = JSON.parse(body);
    const kind = asked.stream ? "stream" : asked.response_format?.json_schema ? asked.response_format.json_schema.name : "odds";
    const bad = calls >= after && calls < until ? mode : "ok"; calls++;
    log.push({ at: Date.now(), kind, bad, asked: String(asked.messages.at(-1).content).slice(-300), system: String(asked.messages[0].content).slice(0, 60) });
    if (bad === "drop") return request.socket.destroy();
    if (bad === "hang") return;
    if (bad === "slow") await new Promise((done) => setTimeout(done, 3000));
    if (bad === "500") return reply(500, { error: "the engine fell over" });
    if (bad === "400") return reply(400, { error: "Model unloaded." });
    const done = (content, more = {}) => ({ id: "x", object: "chat.completion", created: 1, model: asked.model, choices: [{ index: 0, message: { role: "assistant", content }, finish_reason: "stop", ...more }], usage: { prompt_tokens: 1, completion_tokens: 1, total_tokens: 2 } });
    if (kind === "stream") {
      response.writeHead(200, { "content-type": "text/event-stream" });
      const told = bad === "garbage" ? ["\u0000\u0000"] : bad === "empty" ? [] : words;
      for (const [index, word] of told.entries()) {
        if (index === 12 && bad === "cut") return request.socket.destroy();
        if (index === 12 && bad === "stall") return;
        response.write(`data: ${JSON.stringify({ id: "x", object: "chat.completion.chunk", created: 1, model: asked.model, choices: [{ index: 0, delta: { role: "assistant", content: word }, finish_reason: null }] })}\n\n`);
        await new Promise((next) => setTimeout(next, 5));
      }
      response.write(`data: ${JSON.stringify({ id: "x", object: "chat.completion.chunk", created: 1, model: asked.model, choices: [{ index: 0, delta: {}, finish_reason: "stop" }] })}\n\n`);
      return response.end("data: [DONE]\n\n");
    }
    const said = Object.entries(choose.odds ?? {}).find(([part]) => body.includes(part))?.[1] ?? "NO"; // a question that holds these words
    if (kind === "odds") return reply(200, bad === "garbage" ? "<html>busy" : done(said, { logprobs: { content: [{ token: said, logprob: 0, top_logprobs: [{ token: said, logprob: -0.001 }] }] } }));
    if (bad === "garbage" || bad === "empty") return reply(200, done(bad === "empty" ? "" : "{ \"beat\": \"They look ro"));
    const schema = asked.response_format.json_schema.schema;
    return reply(200, done(JSON.stringify(least(schema, schema))));
  });
}).listen(port, "127.0.0.1", () => console.log(`stub on ${port}`));
