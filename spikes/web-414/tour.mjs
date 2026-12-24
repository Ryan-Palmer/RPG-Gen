// #414: is the page the same with another build of web/? No model, no GPU.
//   node spikes/web-414/tour.mjs <web folder> <out folder> [port] [reader]  plays the fake engine's page, or one reader's part
//   node spikes/web-414/tour.mjs --compare <out folder> <out folder>  says what differs
// One server is started with a fresh story folder; the browser is given the page's files from <web folder>. At each stop
// every element is written down: its words, attributes, place, size and whole computed style (::before and ::after too),
// and a picture is taken; what each reader's page posted is kept too (<reader>-posts.json). Compare one build with itself first: what differs then is the noise.
import { spawn } from "node:child_process";
import { cpSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "@playwright/test";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..");

if (process.argv[2] === "--compare") {
  const [left, right] = process.argv.slice(3);
  const stops = (folder) => readdirSync(folder).filter((file) => file.endsWith(".json"));
  const missing = stops(left).filter((file) => !stops(right).includes(file)).concat(stops(right).filter((file) => !stops(left).includes(file)));
  let [elements, changed, pictures] = [0, 0, 0];
  const causes = new Map();
  for (const file of stops(left).filter((file) => !missing.includes(file))) {
    const [before, after] = [left, right].map((folder) => JSON.parse(readFileSync(path.join(folder, file), "utf8")));
    const picture = file.replace(".json", ".png");
    if (existsSync(path.join(left, picture)) && !readFileSync(path.join(left, picture)).equals(readFileSync(path.join(right, picture)))) (pictures++, console.log(`picture ${picture}`));
    elements += before.length;
    if (before.length !== after.length) console.log(`${file}: ${before.length} elements, then ${after.length}`);
    before.forEach((one, index) => {
      const other = after[index] ?? {};
      const parts = [...new Set([...Object.keys(one), ...Object.keys(other)])].filter((key) => one[key] !== other[key]);
      if (!parts.length) return;
      changed++;
      const cause = `${file} ${parts.slice(0, 4).join(", ")}`;
      const example = `${one.at}: ${parts.slice(0, 2).map((key) => `${key}: ${one[key]} -> ${other[key]}`).join("; ")}`;
      causes.set(cause, [(causes.get(cause)?.[0] ?? 0) + 1, causes.get(cause)?.[1] ?? example]);
    });
  }
  for (const [cause, [times, example]] of causes) console.log(`${times} x ${cause}, as ${example.slice(0, 300)}`);
  console.log(`${stops(left).length} stops, ${elements} elements: ${changed} differ; ${pictures} pictures differ; ${missing.length} stops only in one`);
  process.exit(elements && !changed && !missing.length ? 0 : 1);
}

const [web, out] = process.argv.slice(2, 4).map((folder) => path.resolve(folder));
const port = process.argv[4] ?? "5195";
const run = path.join(root, ".run", `tour-${port}`);
rmSync(run, { recursive: true, force: true });
rmSync(out, { recursive: true, force: true });
mkdirSync(out, { recursive: true });
const stories = path.join(run, "stories");
cpSync(path.join(root, "tests", "fixtures"), stories, { recursive: true });
for (const story of readdirSync(stories)) {
  const pages = readFileSync(path.join(stories, story, "pages.jsonl"), "utf8").split("\n").filter((line) => line.trim());
  const Notebook = { Secrets: [], Agendas: {}, Clocks: [], Pending: [] };
  writeFileSync(path.join(stories, story, "notebook.jsonl"), pages.map((page) => JSON.stringify({ Number: JSON.parse(page).Number, Notebook }) + "\n").join(""));
}
const address = `http://127.0.0.1:${port}`;
const server = spawn(
  "dotnet",
  [path.join(root, "src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"), "--urls", address, "--fake", "--stories", stories, "--characters", path.join(run, "characters")],
  { stdio: "ignore", env: { ...process.env, RPGGEN_FAKE_PACE: "0.02" } },
);
process.on("exit", () => server.kill());
for (let tries = 0; ; tries++) {
  if (await fetch(`${address}/api/stories`).then((answer) => answer.ok, () => false)) break;
  if (tries > 120) throw new Error("the server did not start");
  await new Promise((resolve) => setTimeout(resolve, 500));
}

/** New stories' ids are named in the order they are met. */
const names = new Map();
const plain = (text) => [...names].reduce((words, [id, name]) => words.replaceAll(id, name), text);

const record = () => {
  const skipped = /^(perspective|transform|-webkit-perspective)-origin/; // follows the size, which is noted
  const styleOf = (element, part) => {
    const style = getComputedStyle(element, part);
    if (part && style.content === "none") return {};
    return Object.fromEntries(Array.from(style, (name) => [`${part ?? ""}${name}`, style.getPropertyValue(name)]).filter(([name]) => !skipped.test(name)));
  };
  return Array.from(document.querySelectorAll("body, body *"), (element) => {
    const { x, y, width, height } = element.getBoundingClientRect();
    // `checked` in the markup only says how a choice began; how it is now is noted below.
    const attributes = Array.from(element.attributes, ({ name, value }) => [`@${name}`, value]).filter(([name]) => name !== "@checked").sort();
    const words = Array.from(element.childNodes).filter((node) => node.nodeType === 3).map((node) => node.data).join("|");
    return {
      at: `${element.parentElement?.className ?? ""} > ${element.tagName}.${element.getAttribute("class") ?? ""}#${element.id}`,
      words,
      value: String(element.value ?? ""),
      checked: String(element.checked ?? ""),
      disabled: String(element.disabled ?? ""),
      box: [x, y, width, height].map((side) => side.toFixed(1)).join(" "),
      ...Object.fromEntries(attributes),
      ...styleOf(element),
      ...styleOf(element, "::before"),
      ...styleOf(element, "::after"),
    };
  });
};

const browser = await chromium.launch();
const types = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css" };
const errors = [];

/** One reader: a screen size and saved settings. */
async function reader(label, viewport, settings, tour) {
  if (process.argv[5] && process.argv[5] !== label) return;
  const context = await browser.newContext({ viewport, reducedMotion: "reduce", baseURL: address });
  context.setDefaultTimeout(30_000);
  if (settings) await context.addInitScript((saved) => localStorage.setItem("rpggen.settings", saved), JSON.stringify(settings));
  const page = await context.newPage();
  page.on("pageerror", (error) => errors.push(`${label}: ${error.message}`));
  const posts = [];
  page.on("request", (request) => {
    const at = new URL(request.url()).pathname;
    if (request.method() === "POST") posts.push({ at, body: request.postData() ?? "", type: request.headers()["content-type"] ?? "" });
  });
  page.on("dialog", (dialog) => void dialog.accept());
  await page.route(
    (url) => url.origin === address && (url.pathname === "/" || /^\/[\w-]+\.(js|css)$/.test(url.pathname)),
    (route) => {
      const file = path.join(web, new URL(route.request().url()).pathname.slice(1) || "index.html");
      return existsSync(file) ? route.fulfill({ contentType: types[path.extname(file)], body: readFileSync(file) }) : route.fulfill({ status: 404 });
    },
  );
  let count = 0;
  const stop = async (name) => {
    await page.evaluate(() => document.fonts.ready);
    await page.waitForLoadState("networkidle").catch(() => {});
    await page.waitForTimeout(250);
    await page.evaluate(() => window.scrollTo(0, 0)); // a reload may or may not keep the place
    const file = path.join(out, `${label}-${String(++count).padStart(2, "0")}-${name}`);
    const seen = await page.evaluate(record);
    writeFileSync(`${file}.json`, plain(JSON.stringify(seen)));
    await page.screenshot({ path: `${file}.png`, animations: "disabled", caret: "hide" });
  };
  const open = async (at) => {
    await page.goto("about:blank"); // a new address alone would leave the last book open, and still, for a moment
    await page.goto(`/#/${at}`);
    await page.locator("#book[data-state=still]").waitFor();
  };
  const newStory = async (data = { Tale: "canned" }) => {
    const answer = await page.request.post("/api/stories", { data });
    await answer.body();
    const id = answer.headers()["x-story-id"];
    names.set(id, `story-${names.size + 1}`);
    return id;
  };
  const turn = async (words) => {
    const number = Number(await page.locator("#book").getAttribute("data-page"));
    await page.locator("#input").fill(words);
    await page.locator("#input").press("Enter");
    await page.locator(`#book[data-page="${number + 1}"][data-state=still]`).waitFor();
    await page.locator("#right-page .live").waitFor({ state: "detached" });
    await page.locator("#input:enabled").or(page.locator("#tale-end:not([hidden])")).first().waitFor();
    await page.waitForTimeout(600); // its picture and its voice
  };
  await tour({ page, stop, open, newStory, turn, button: (name) => page.getByRole("button", { name, exact: true }) });
  writeFileSync(path.join(out, `${label}-posts.json`), plain(JSON.stringify(posts)));
  await context.close();
  console.log(`${label}: ${count} stops`);
}

const wide = { width: 1440, height: 900 };
const phone = { width: 390, height: 844 };
const ribbons = ["party", "quests", "places", "journal", "bestiary", "gallery", "screen"];

/** The canned story, its panels and the library: reads only. */
async function look({ page, stop, open }) {
  await open("silver-compass");
  await stop("latest");
  for (const number of [0, 3, 7]) (await open(`silver-compass/${number}`), await stop(`page-${number}`));
  await page.locator("#next").click();
  await stop("turned");
  for (const name of ribbons) {
    await page.locator(`[data-panel="${name}"].ribbon`).click();
    await page.locator("#panel").waitFor();
    await stop(name);
    if (name === "screen") (await page.locator(".screen-spoilers").click(), await stop("spoilers"));
    await page.locator("#panel-close").click();
  }
  await page.locator("#settings-button").click();
  await stop("settings");
  await page.keyboard.press("Escape");
  await open("cliff-climb");
  await stop("cliff");
  await page.locator('[data-panel="party"].ribbon').click();
  await stop("cliff-party");
  await page.locator("#panel-close").click();
  await page.locator("#library").click();
  await stop("library");
  await page.locator("#panel-close").click();
  await page.locator("#new-story").click();
  await page.locator("[data-own]").waitFor();
  await stop("new-story");
  await open("no-such-story");
  await stop("no-such-story");
}

/** What a reader does: settings, questions, turns, a fight, a shop, the end, the wizard, the characters. */
async function play({ page, stop, open, newStory, turn, button }) {
  await open(await newStory());
  await page.locator("#settings-button").click();
  for (const label of ["Small", "Larger", "High contrast", "Reduce motion", "Offer three moves when I pause", "Soft"]) await page.getByLabel(label, { exact: true }).check();
  await stop("settings-changed");
  await page.reload();
  await page.locator("#book[data-state=still]").waitFor();
  await page.locator(".suggestion-chip").first().waitFor();
  await stop("settings-kept");
  await page.locator("#settings-button").click();
  for (const label of ["Normal", "Aged paper", "Follow my device", "Off", "No music"]) await page.getByLabel(label, { exact: true }).check();
  await page.locator("#settings-button").click();
  await stop("settings-back");
  for (const question of ["Is Old Tam lying?", "What is my armour class?", "What do I see?", "Who made the compass?"]) {
    await page.locator("#input").fill(`/ask ${question}`);
    await page.locator("#input").press("Enter");
    await page.locator(".table-talk-question", { hasText: question }).waitFor();
    await page.locator(".table-talk-item.pending").waitFor({ state: "detached" });
  }
  await stop("asked");
  if (await page.locator("[data-check]").count()) (await page.locator("[data-check]").first().click(), await stop("check-written"));
  await button("Put the answers away").click();
  await stop("answers-away");
  await page.locator("#input").fill("/");
  await stop("commands");
  await page.locator("#input").fill("");
  await turn("We walk along the shore to the old ferry landing.");
  await stop("first-page");
  await page.reload();
  await page.locator("#previously:not([hidden])").waitFor();
  await stop("previously");
  await button("Put the recap away").click();
  await stop("recap-away");
  for (const round of ["The wolves!", "We strike the first wolf", "We strike again"]) (await turn(round), await stop("fight"));
  await open(await newStory());
  await turn("An avalanche thunders down the pass");
  await stop("the-end");

  await open(await newStory());
  await turn("We go into Hesper Pell's shop");
  await stop("shop-page");
  await button("Trade").click();
  await stop("trade");
  await page.reload(); // the counter covers the page
  await page.locator("#book[data-state=still]").waitFor();

  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await stop("characters-none");
  await button("Make a character").click();
  await stop("character-form");
  await button("Save").click();
  await page.locator(".wizard-errors:visible").waitFor();
  await stop("character-refused");
  await button("Leave it").click();
  await stop("characters-left");

  await open("silver-compass");
  await page.locator("#new-story").click();
  await page.locator("[data-own]").click();
  const talk = page.locator(".talk");
  const press = (name) => talk.getByRole("button", { name }).click();
  const say = async (words) => (await talk.locator("textarea").fill(words), await talk.locator("textarea").press("Enter"));
  const asks = (words) => talk.locator(".talk-question", { hasText: words }).waitFor();
  await stop("wizard");
  await press("Talk it over");
  await stop("talk");
  await say("We live on a spaceship");
  await talk.locator(".talk-offer").waitFor();
  await stop("talk-offer");
  await press("Use it");
  await asks("What is the tale about?");
  await say("Somebody steals the city's bells");
  await asks("Who will the party meet?");
  await press("You decide");
  await press("You decide");
  await asks("How long a tale?");
  await stop("talk-scale");
  await press("A short tale");
  await talk.locator(".talk-brief").waitFor();
  await stop("talk-brief");
  await press("Roll a world from this");
  await page.locator(".surprise-status", { hasText: "Change anything" }).waitFor();
  await stop("rolled");
  await press("Talk again");
  await stop("talk-again");
  await press("Never mind the talk");
  await stop("talk-left");
}

/** What a reader makes and buys: a form refused and filled, a character made, kept and brought in, a tale begun, a deal at
 *  the counter, and another telling from the Journal. */
async function make({ page, stop, open, newStory, turn, button }) {
  const form = page.locator("form.wizard");
  const card = (index) => page.locator(".character-card").nth(index);
  const skill = (index, choice) => card(index).locator(".skills-choice input").nth(choice);
  await open("silver-compass");
  await page.locator("#new-story").click();
  await page.locator("[data-own]").click();
  await card(0).locator("select[name=class]").selectOption("rogue");
  await stop("rogue");
  await card(0).locator("select[data-ability=Strength]").selectOption("15");
  await card(0).locator("input[type=radio]:not(:checked)").first().click(); // drawn again at once
  await skill(0, 0).check();
  await skill(0, 1).check();
  await card(0).locator(".expertise-choice input").first().check();
  await stop("rogue-chosen");
  await skill(0, 0).uncheck();
  await stop("skill-taken-back");
  for (const [name, words] of [["title", "The Lantern Road"], ["genre", "low fantasy"], ["place", "Mill Ford"], ["place-description", "A ford."], ["place-looks", "a river crossing"]]) await form.locator(`[name=${name}]`).fill(words);
  await button("Begin this tale").click();
  await page.locator(".wizard-errors li").first().waitFor();
  await stop("refused");
  await button("Add a character").click();
  await card(1).locator("[name=name]").fill("Odo");
  await stop("two-characters");
  await page.getByRole("button", { name: /^Remove/ }).last().click();
  await stop("one-character");

  await open("silver-compass");
  await page.locator('[data-panel="party"].ribbon').click();
  await page.locator('.member[data-id="mira"] .member-keep').click();
  await page.locator(".member-keep", { hasText: "Kept" }).waitFor();
  await stop("kept");
  await page.locator("#panel-close").click();
  await page.locator("#library").click();
  await page.locator("[data-characters]").click();
  await page.locator('[data-character="mira"]').waitFor();
  await stop("characters");
  await page.locator('[data-character="mira"]').getByRole("button", { name: "Copy" }).click();
  await page.locator('[data-character="mira-copy"]').waitFor();
  await stop("copied");
  await page.locator('[data-character="mira-copy"]').getByRole("button", { name: "Edit" }).click();
  await stop("edited");
  await button("Leave it").click();
  await page.locator('[data-character="mira-copy"]').getByRole("button", { name: "Delete" }).click();
  await page.locator('[data-character="mira-copy"]').waitFor({ state: "detached" });
  await stop("deleted");
  await page.locator("#panel-close").click();
  await page.locator("#new-story").click();
  await page.locator("[data-own]").click();
  await button("Bring one from the library").click();
  await page.locator(".library-picks button").first().waitFor();
  await stop("picks");
  await page.locator(".library-picks button", { hasText: "Mira" }).click();
  await stop("brought");
  await card(0).locator("[name=pronouns]").selectOption("They");
  for (const [name, words] of [["title", "The Lantern Road"], ["genre", "low fantasy"], ["place", "Mill Ford"], ["place-description", "A ford."], ["place-looks", "a river crossing"]]) await form.locator(`[name=${name}]`).fill(words);
  await button("Begin this tale").click();
  await page.locator("#story-title", { hasText: "The Lantern Road" }).waitFor();
  await page.locator("#input:enabled").waitFor();
  names.set(decodeURIComponent(new URL(page.url()).hash.split("/")[1]), `story-${names.size + 1}`);
  await page.waitForTimeout(600);
  await stop("begun");

  await open(await newStory());
  await turn("We go into Hesper Pell's shop");
  await button("Trade").click();
  const trade = page.locator("#trade");
  const good = (name) => trade.locator(".good", { hasText: name }).first();
  const deal = async () => {
    await trade.locator('[data-part="offer"]').click();
    await trade.locator('[data-part="verdict"]', { hasText: "Nothing on the scales yet" }).waitFor();
  };
  await good("Rope").click();
  await good("Tinderbox").click();
  await page.waitForTimeout(700); // the scales settle
  await stop("on-the-scales");
  await deal();
  await stop("dealt");
  await trade.getByRole("button", { name: "Undo the last deal" }).click();
  await trade.getByRole("button", { name: "Undo the last deal" }).waitFor({ state: "hidden" });
  await stop("undone");
  await good("Rope").click();
  await deal();
  await trade.getByRole("button", { name: "Leave" }).click();
  await page.locator(".ledger").waitFor();
  await stop("ledger");

  await page.locator('[data-panel="screen"].ribbon').click();
  await turn("We walk along the shore");
  await stop("screen-after-a-turn");
  await page.locator('[data-panel="journal"].ribbon').click();
  await stop("journal-of-three");
  await page.locator(".entry-button").first().click();
  await page.locator('#book[data-page="0"][data-state=still]').waitFor();
  await stop("page-from-the-journal");
  await page.locator('[data-panel="gallery"].ribbon').click();
  await page.locator('.gallery-button[data-page="1"]').click();
  await page.locator('#book[data-page="1"][data-state=still]').waitFor();
  await stop("page-from-the-gallery");
  const before = page.url();
  await page.locator('[data-panel="journal"].ribbon').click();
  await page.locator('.entry-fork[data-fork="1"]').click();
  await page.waitForFunction((old) => location.href.split("/")[4] !== old.split("/")[4], before);
  await page.locator("#input:enabled").waitFor();
  names.set(decodeURIComponent(new URL(page.url()).hash.split("/")[1]), `story-${names.size + 1}`);
  await stop("another-telling");
}

/** The map (#340): its slips, two sheets, and the leaf before the first way out of a region. The fake story has one sheet:
 *  the server's answer is changed. No turn is sent. */
async function map({ page, stop, open, button }) {
  let change = (view) => {
    const [here, there] = [true, false].map((at) => view.Map.Places.find((place) => place.Here === at));
    there.Ways = [{ To: here.Id, ToName: here.Name, Label: "the shore path" }];
  };
  await page.route("**/api/stories/silver-compass", async (route) => {
    const response = await route.fetch();
    const view = await response.json();
    change(view);
    await route.fulfill({ response, json: view });
  });
  await page.route("**/api/stories/silver-compass/turns", (route) => route.abort());
  const places = () => page.locator('[data-panel="places"].ribbon').click();
  const other = page.locator(".map-spot:not(.here)").first();
  const press = (at) => at.press("Enter"); // under a slip on a phone, a click may not reach it
  // A turn that fails shows why for a moment, then the book turns back to its last page.
  const refused = async () => {
    await page.locator("#status.error").waitFor();
    await page.locator("#input:enabled").waitFor();
    await page.waitForTimeout(1500);
  };
  await open("silver-compass");
  await places();
  await press(other);
  await stop("slip");
  await page.locator(".map-ways .map-page").first().click();
  await stop("slip-of-the-way");
  await button("Put the slip away").click();
  await stop("slip-away");
  await press(other);
  await page.locator(".map-go").click();
  await refused();
  await stop("gone-back");

  change = (view) => {
    const [here, there] = [true, false].map((at) => view.Map.Places.find((place) => place.Here === at));
    there.At = { Sheet: 2, X: 640, Y: 470 };
    there.SetOut = true;
    there.Kind = "ruin";
    there.Leaf = { Leaving: "The Low Country", Toward: "The High Moors", Days: 4, Open: ["The miller's son"], Unseen: ["Osier Fen"] };
    view.Map.Roads = [];
    view.Map.Regions = [{ Sheet: 1, Name: "The Low Country" }, { Sheet: 2, Name: "The High Moors" }];
    view.Map.Leaving = [{ From: here.Id, Region: "The High Moors" }];
    view.Going = { Id: "far-mill", Name: "Far Mill" };
  };
  await open("silver-compass");
  await stop("going-on");
  await places();
  await stop("sheet-one");
  await press(button("The next sheet"));
  await stop("sheet-two");
  await press(other);
  await page.locator(".map-go").click();
  await stop("leaf");
  await button("Not yet").click();
  await stop("leaf-away");
  await page.locator(".map-go").click();
  await button("Set out").click();
  await refused();
  await stop("set-out");

  change = (view) => view.Map.Places.forEach((place) => Object.assign(place, { Kind: "under", State: place.Here ? "visited" : "sight", SetOut: false, Ways: [], Pages: [1, 2, 4] }));
  await open("silver-compass");
  await places();
  await press(other);
  await stop("no-way-there");
  await press(page.locator(".map-spot.here"));
  await stop("runs-of-pages");
  await page.locator('.map-page[data-page="4"]').click();
  await stop("page-from-the-map");
}

try {
  await reader("map", wide, undefined, map);
  await reader("map-phone", phone, undefined, map);
  await reader("wide", wide, undefined, look);
  await reader("phone", phone, undefined, look);
  await reader("large-contrast", { width: 1100, height: 700 }, { size: "larger", contrast: "high", motion: "reduce", suggest: "off", music: "off" }, look);
  await reader("play", wide, undefined, play);
  await reader("play-phone", phone, undefined, play);
  await reader("make", wide, undefined, make);
} finally {
  await browser.close();
  server.kill();
}
if (errors.length) console.log(errors.join("\n"));
