// What a reader gets from a server whose services are missing, by name: node cold.mjs <what,...>. APP and the stub as in ../breakdowns-594/drive.mjs.
import { app, mode, begin, story, turn, shown } from "../breakdowns-594/drive.mjs";
const timed = async (name, work) => { const at = Date.now(); let told; try { told = await work(); } catch (error) { told = "THREW " + error; } console.log(`  ${name}: ${((Date.now() - at) / 1000).toFixed(1)} s: ${typeof told === "string" ? told : JSON.stringify(told)}`.slice(0, 900)); return told; };
const ask = (path, body, type = "application/json") => fetch(app + path, { method: "POST", headers: { "content-type": type }, body: type === "application/json" ? JSON.stringify(body) : body, signal: AbortSignal.timeout(130000) }).then(async (r) => `${r.status} ${(await r.text()).slice(0, 220)}`);
const wav = () => { const n = 16000, b = Buffer.alloc(44 + n * 2); b.write("RIFF", 0); b.writeUInt32LE(36 + n * 2, 4); b.write("WAVEfmt ", 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22); b.writeUInt32LE(16000, 24); b.writeUInt32LE(32000, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write("data", 36); b.writeUInt32LE(n * 2, 40); for (let i = 0; i < n; i++) b.writeInt16LE(Math.sin(i / 8) * 9000, 44 + i * 2); return b; };
const [what = "off", id = ""] = process.argv.slice(2);
await timed("page", () => fetch(app).then((r) => r.status));
await timed("library", () => fetch(app + "/api/stories").then(async (r) => `${r.status}, ${(await r.json()).length} stories`));
if (what.includes("open")) await timed("opening", async () => { const { got } = await begin(); return "\n    " + shown(got); });
if (what.includes("ask")) await timed("ask the DM", () => ask(`/api/stories/${id}/ask`, { Question: "What is the weather like?" }));
if (what.includes("moves")) await timed("moves", () => ask(`/api/stories/${id}/moves`, {}));
if (what.includes("roll")) await timed("roll a world", () => ask("/api/creation/roll", { Line: "a heist" }));
if (what.includes("talk")) await timed("the talk", () => ask("/api/creation/brief/answer", { Topic: "World", Words: "a cold coast" }));
if (what.includes("speak")) await timed("speaking", () => ask("/api/dictation", wav(), "audio/wav"));
if (what.includes("turn")) await timed("a turn", async () => "\n    " + shown(await turn(id, "We look round.", {}, undefined, 400)));
if (what.includes("again")) await timed("the next turn", async () => "\n    " + shown(await turn(id, "We wait.", {}, undefined, 400)));
