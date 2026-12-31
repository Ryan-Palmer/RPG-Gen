// Stands between the server and LM Studio and writes a line for each request (Endurance.Request), never its words.
// node recorder.mjs <port> <LM Studio's address> <requests.jsonl>     GET /page/<n>: the page that the next requests are for
import { createServer } from "node:http";
import { appendFileSync } from "node:fs";
const [port, model, file] = process.argv.slice(2);
let page = 0;
createServer(async (request, response) => {
  const mark = request.url.match(/^\/page\/(\d+)$/);
  if (mark) { page = Number(mark[1]); return response.end("ok"); }
  const body = Buffer.concat(await request.toArray()).toString();
  const asked = (() => { try { return JSON.parse(body); } catch { return {}; } })();
  const line = { Page: page, Name: asked.response_format?.json_schema?.name ?? (asked.logprobs ? "question" : asked.stream ? "prose" : request.url), Status: 0, Seconds: 0, Most: asked.max_completion_tokens ?? asked.max_tokens };
  const began = Date.now(), gone = new AbortController();
  response.on("close", () => gone.abort());
  try {
    const answer = await fetch(new URL(request.url, model), { method: request.method, headers: { "content-type": "application/json" }, body: body || undefined, signal: gone.signal });
    line.Status = answer.status;
    response.writeHead(answer.status, { "content-type": answer.headers.get("content-type") ?? "application/json" });
    let text = "";
    for await (const piece of answer.body) { text += Buffer.from(piece).toString("latin1"); response.write(piece); }
    response.end();
    const last = (pattern) => [...text.matchAll(pattern)].at(-1)?.[1];
    const count = (name) => { const found = last(new RegExp(`"${name}":\\s*(\\d+)`, "g")); return found && Number(found); };
    line.Prompt = count("prompt_tokens"); line.Reply = count("completion_tokens"); line.Finish = last(/"finish_reason":\s*"(\w+)"/g);
    if (answer.status !== 200 || /"error":\s*[{"]/.test(text)) line.Problem = text.slice(0, 300);
  } catch (error) { line.Problem = gone.signal.aborted ? "the server hung up" : String(error.cause ?? error); response.destroy(); }
  line.Seconds = (Date.now() - began) / 1000;
  if (request.method === "POST") appendFileSync(file, JSON.stringify(line) + "\n");
}).listen(Number(port), "127.0.0.1", () => console.log(`recording ${model} on ${port}`));
