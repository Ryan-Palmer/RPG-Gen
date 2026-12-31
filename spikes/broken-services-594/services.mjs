// #594: stand-ins for ComfyUI and the voice sidecar that break on demand. node services.mjs <comfy port> <voice port>
// Told on the comfy port + 10: GET /set?comfy=...&voice=...  GET /seen (what was asked since)
// both:  ok | silent (takes the call, never answers) | drop (the socket is closed) | off (nothing listens) | 500
// comfy: pending (a picture never ends) | dies, dies2, dies3 (stops listening once so many prompts are queued) | error | garbage (no picture)
// voice: stuck (/health answers, all else never) | half (a sentence stops in the middle, open) | cut (in the middle, closed)
import http from "node:http";
const [comfyPort, voicePort] = process.argv.slice(2).map(Number);
const mode = { comfy: "ok", voice: "ok" }, seen = [];
const png = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");
const prompts = new Set();
let queued = 0;
const json = (response, value, status = 200) => (response.writeHead(status, { "content-type": "application/json" }), response.end(JSON.stringify(value)));
const wait = (ms) => new Promise((done) => setTimeout(done, ms));
const read = (request) => new Promise((done) => { const parts = []; request.on("data", (part) => parts.push(part)).on("end", () => done(Buffer.concat(parts))); });
/** True when the call was broken here. */
const broken = (kind, request, response) => {
  if (mode[kind] === "drop") return request.socket.destroy(), true;
  if (mode[kind] === "500") return json(response, { error: "it fell over" }, 500), true;
  return mode[kind] === "silent";
};
const comfy = http.createServer(async (request, response) => {
  const body = await read(request), path = request.url.split("?")[0];
  seen.push([Date.now(), "comfy", path]);
  if (broken("comfy", request, response)) return;
  if (path === "/system_stats") return json(response, {});
  if (path === "/prompt") {
    const id = JSON.parse(body).prompt_id;
    prompts.add(id);
    json(response, { prompt_id: id });
    if (mode.comfy.startsWith("dies") && ++queued >= Number(mode.comfy.slice(4) || 1)) { mode.comfy = "off"; listening(); }
    return;
  }
  if (path.startsWith("/history/")) {
    const id = path.split("/").pop();
    if (mode.comfy === "pending" || !prompts.has(id)) return json(response, {});
    if (mode.comfy === "error") return json(response, { [id]: { status: { status_str: "error", messages: [] } } });
    return json(response, { [id]: { status: { status_str: "success" }, outputs: { 9: { images: [{ filename: "a.png", subfolder: "", type: "output" }] } } } });
  }
  if (path === "/view") return response.writeHead(200, { "content-type": "image/png" }), response.end(mode.comfy === "garbage" ? "<html>" : png);
  if (path === "/upload/image") return json(response, { name: "a.png", subfolder: "" });
  if (path === "/queue") return json(response, { queue_running: [], queue_pending: [] });
  json(response, {});
});
const voice = http.createServer(async (request, response) => {
  await read(request);
  const path = request.url;
  seen.push([Date.now(), "voice", path]);
  if (broken("voice", request, response)) return;
  if (path === "/health") return json(response, { ok: true });
  if (mode.voice === "stuck") return;
  if (path === "/speak") {
    response.writeHead(200, { "content-type": "audio/L16", "X-Sample-Rate": "48000" });
    for (let chunk = 0; chunk < 4; chunk++) {
      if (chunk === 2 && mode.voice === "half") return;
      if (chunk === 2 && mode.voice === "cut") return request.socket.destroy();
      response.write(Buffer.alloc(9600));
      await wait(50);
    }
    return response.end();
  }
  if (path === "/design") { const wav = Buffer.alloc(44 + 9600); wav.write("RIFF"); wav.writeUInt32LE(36 + 9600, 4); wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16); wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(48000, 24); wav.writeUInt32LE(96000, 28); wav.writeUInt16LE(2, 32); wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(9600, 40); return response.end(wav); }
  json(response, { ok: true });
});
const listening = () => {
  for (const [kind, server, port] of [["comfy", comfy, comfyPort], ["voice", voice, voicePort]])
    if (mode[kind] === "off" && server.listening) { server.close(); server.closeAllConnections(); }
    else if (mode[kind] !== "off" && !server.listening) server.listen(port, "127.0.0.1");
};
listening();
http.createServer((request, response) => {
  const url = new URL(request.url, "http://x");
  if (url.pathname === "/seen") return json(response, seen.splice(0));
  for (const kind of ["comfy", "voice"]) mode[kind] = url.searchParams.get(kind) ?? mode[kind];
  queued = 0;
  listening();
  json(response, mode);
}).listen(comfyPort + 10, "127.0.0.1", () => console.log(`pictures ${comfyPort}, voice ${voicePort}, told on ${comfyPort + 10}`));
