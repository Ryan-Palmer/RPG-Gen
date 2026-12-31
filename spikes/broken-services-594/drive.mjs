// What a reader gets: turns against a server on stand-ins (stack.sh). import { ... } from "./drive.mjs"; BASE=<base port>
const base = Number(process.env.BASE ?? 5600);
process.env.APP = `http://127.0.0.1:${base}`; process.env.STUB = `http://127.0.0.1:${base + 1}`;
export const { app, mode, calls, begin, story, turn, shown, events } = await import("../breakdowns-594/drive.mjs");
export const set = (what) => fetch(`http://127.0.0.1:${base + 12}/set?${new URLSearchParams(what)}`).then((r) => r.json());
export const seen = () => fetch(`http://127.0.0.1:${base + 12}/seen`).then((r) => r.json());
export const wait = (ms) => new Promise((done) => setTimeout(done, ms));
/** What may not be lost or doubled: pages with their words, the coin and the things of each hero. */
export const held = async (id) => { const view = await story(id); return view.error ? view : { pages: view.Pages.map((page) => page.Input ?? ""), purse: view.Party.map((one) => one.Purse).join("/"), things: view.Party.map((one) => one.Items.length).join("/"), last: view.Pages.at(-1), unfinished: view.Unfinished }; };
/** Until the server has no more to do on the story: the seconds it took. */
export const settled = async (id, limit = 700) => { const from = Date.now(); while ((await story(id)).Unfinished && Date.now() - from < limit * 1000) await wait(200); return (Date.now() - from) / 1000; };
/** One turn, told short: when the page came, when its stream ended, what failed. */
export const told = async (id, words, limit = 700) => { const from = Date.now(), got = await turn(id, words, {}, undefined, limit); const late = ((got.from ?? from) - from) / 1000, at = (name) => { const one = got.find((one) => one[0] === name); return one && +(late + one[1]).toFixed(1); }; const failed = got.find((one) => /Failed|HTTP|BROKE|GIVEN/.test(one[0])); return { answered: +late.toFixed(1), page: at("PageReady"), picture: at("PictureReady"), end: (Date.now() - from) / 1000, failed: failed && `${failed[0]} ${failed[2]} ${(late + failed[1]).toFixed(1)}s`, stages: got.filter((one) => one[0] === "Stage").map((one) => `${one[2].match(/name":"(\w+)/)?.[1] ?? one[2]} ${one[1].toFixed(1)}`).join(", ") }; };
