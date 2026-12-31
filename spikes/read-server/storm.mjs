// Many readers' requests at once on the fake engine, some of them leaving midway, then: is the pen free, is each page there
// once, does each deal stand once?  node spikes/read-server/storm.mjs [port] [seed] [requests] [at once]
// Start first (no GPU): dotnet run --project src/RPGGen.Server -- --urls http://127.0.0.1:5099 --fake --fake-pace 0.02 --stories .run/storm --characters .run/storm-characters
const [port = "5099", seed = "1", many = "400", atOnce = "3"] = process.argv.slice(2);
const root = `http://127.0.0.1:${port}/api`;
let state = Number(seed);
const random = () => ((state = (state * 1103515245 + 12345) % 2147483648) / 2147483648);
const pick = (all) => all[Math.floor(random() * all.length)];
const tally = {};
const count = (what) => (tally[what] = (tally[what] ?? 0) + 1);

async function send(what, method, path, body, leaveAfter, type = "application/json") {
  const leave = new AbortController();
  const timer = leaveAfter === undefined ? undefined : setTimeout(() => leave.abort(), leaveAfter);
  try {
    const reply = await fetch(root + path, { method, body, headers: body === undefined ? {} : { "Content-Type": type }, signal: leave.signal });
    const text = await reply.text();
    const failed = text.includes("event: Failed");
    const why = reply.status === 409 ? `: ${JSON.parse(text).error.slice(0, 60)}` : "";
    count(`${what} ${reply.status}${failed ? " Failed" : ""}${why}`);
    if (reply.status >= 500 || failed) console.log("  !", what, reply.status, text.slice(-300));
    return { status: reply.status, text, id: reply.headers.get("x-story-id") };
  } catch (error) {
    count(`${what} ${error.name === "AbortError" ? "left" : error.message}`);
    return { status: 0, text: "" };
  } finally {
    clearTimeout(timer);
  }
}
const post = (what, path, value, leaveAfter) => send(what, "POST", path, JSON.stringify(value), leaveAfter);
const view = async (id) => JSON.parse((await send("view", "GET", `/stories/${id}`)).text);

const id = (await post("new story", "/stories", {})).id;
await post("turn", `/stories/${id}/turns`, { Input: "We go to Hesper Pell's shop" });
const trader = (await view(id)).People.find((person) => person.Trades)?.Id;
console.log("story", id, "trader", trader);
const hero = (await view(id)).Party[0].Id;
let written = 0;

const acts = {
  async turn(leave) {
    const sent = await post("turn", `/stories/${id}/turns`, { Input: `We look about, ${Math.floor(random() * 1e9)}` }, leave);
    if (sent.text.includes("event: PageReady")) written++;
  },
  ask: (leave) => post("ask", `/stories/${id}/ask`, { Question: "how far is the tower?" }, leave),
  async offer(leave) {
    const look = await post("look", `/stories/${id}/counter`, { Trader: trader });
    if (look.status !== 200) return;
    const { Page, Seen, Stock } = JSON.parse(look.text);
    if (!Stock.length) return;
    const offer = { Trader: trader, Page, Seen, Deal: { Receiver: hero, Stock: { [Stock[0].Key]: 1 }, Goods: {}, Sold: {}, Coin: Stock[0].Price } };
    // The same press twice.
    const both = await Promise.all([post("offer", `/stories/${id}/counter/offer`, offer, leave), post("offer", `/stories/${id}/counter/offer`, offer)]);
    if (both.filter((one) => one.status === 200).length > 1) console.log("  ! one press, two deals");
  },
  async takeBack(leave) {
    const look = await post("look", `/stories/${id}/counter`, { Trader: trader });
    if (look.status !== 200) return;
    const { Page, Seen } = JSON.parse(look.text);
    await post("take back", `/stories/${id}/counter/undo`, { Trader: trader, Page, Seen }, leave);
  },
  async tear(leave) {
    const { Pages } = await view(id);
    if (Pages.length > 3) await post("tear out", `/stories/${id}/undo`, { LastPage: { Number: Pages.at(-1).Number, Narration: Pages.at(-1).Narration } }, leave);
  },
  fork: (leave) => post("fork", `/stories/${id}/fork`, { Page: 1 }, leave),
  suggest: (leave) => send("suggest", "GET", `/stories/${id}/suggestions`, undefined, leave),
  book: (leave) => send("book", "GET", `/stories/${id}/book.zip`, undefined, leave),
  dictate: (leave) => {
    const wav = Buffer.alloc(44 + 3200, 40);
    wav.write("RIFF", 0); wav.writeUInt32LE(36 + 3200, 4); wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16); wav.writeUInt16LE(1, 20);
    wav.writeUInt16LE(1, 22); wav.writeUInt32LE(16000, 24); wav.writeUInt32LE(32000, 28); wav.writeUInt16LE(2, 32); wav.writeUInt16LE(16, 34);
    wav.write("data", 36); wav.writeUInt32LE(3200, 40);
    return send("dictate", "POST", "/dictation", wav, leave, "audio/wav");
  },
};
const names = ["turn", "turn", "ask", "offer", "offer", "takeBack", "tear", "fork", "suggest", "book", "dictate"];
const running = new Set();
for (let sent = 0; sent < Number(many); sent++) {
  const act = acts[pick(names)](random() < 0.35 ? Math.floor(random() * 250) : undefined).finally(() => running.delete(act));
  running.add(act);
  if (running.size >= Number(atOnce)) await Promise.race(running);
}
await Promise.all(running);
const last = await post("last turn", `/stories/${id}/turns`, { Input: "We go on" });
console.log("the pen is", last.text.includes("event: PageReady") ? "free" : `STUCK: ${last.status} ${last.text.slice(0, 200)}`);
const { Pages } = await view(id);
console.log(`${Pages.length} pages, in order: ${Pages.every((page, index) => page.Number === index)}; ${written} turns seen to end`);
const inputs = Pages.slice(1).map((page) => page.Input);
console.log("a turn written twice:", inputs.length !== new Set(inputs).size);
console.log(tally);
