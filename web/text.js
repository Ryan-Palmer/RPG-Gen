// Phase 1 text play page. Talks to the Giraffe API; turns stream back as server-sent events over a POST.
const $ = (id) => document.getElementById(id);
const pagesEl = $("pages"), storiesEl = $("stories"), statusEl = $("status");
let storyId = null;

const stageWords = {
  interpreting: "Reading your words…", rolling: "Rolling the dice…", resolving: "Deciding what happens…",
  repairing: "Checking the rules…", narrating: "Writing the page…",
};

function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

function diceLines(page) {
  return page.Rolls.map((r) => {
    const [kind, v] = Object.entries(r)[0];
    const roll = (d) => `${d.Faces.join("/")}${d.Modifier >= 0 ? "+" : ""}${d.Modifier} = ${d.Total}`;
    switch (kind) {
      case "Checked": return `${v.actor}: ${Object.values(v.check)[0][Object.keys(Object.values(v.check)[0])[0]]} DC ${v.dc}: ${roll(v.roll)} ${v.success ? "success" : "failure"}`;
      case "Contested": return `${v.actor} ${roll(v.roll)} vs ${v.opponent} ${roll(v.opposing)}: ${v.actorWins ? v.actor : v.opponent} wins`;
      case "Attacked": return `${v.attacker} → ${v.target} (${v.weapon}): ${roll(v.roll)} vs AC ${v.targetAc}: ${v.hit ? (v.critical ? "critical, " : "hit, ") + v.damage + " damage" : "miss"}`;
      case "Refused": return `${v.actor}: cannot (${v.reason})`;
      default: return null;
    }
  }).filter(Boolean).join("\n");
}

function renderPage(page) {
  const a = el("article", "page");
  a.dataset.number = page.Number;
  a.append(el("h2", null, page.Number === 0 ? "The opening" : `Page ${page.Number}`));
  if (page.Input) a.append(el("h3", null, page.Input));
  const dice = diceLines(page);
  if (dice) a.append(el("p", "dice", dice));
  a.append(el("div", "narration", page.Narration));
  if (page.Summary) a.append(el("p", "summary", page.Summary));
  if (page.Rejected?.length) a.append(el("p", "rejected", `${page.Rejected.length} change(s) refused by the rules`));
  return a;
}

async function api(path, opts) {
  const r = await fetch(path, opts);
  if (!r.ok) throw new Error((await r.json().catch(() => ({}))).error ?? r.statusText);
  return r.json();
}

async function loadStories(select) {
  const list = await api("/api/stories");
  storiesEl.replaceChildren(...list.map((h) => {
    const o = el("option", null, `${h.Title} — ${new Date(h.Created).toLocaleString()}`);
    o.value = h.Id;
    return o;
  }));
  if (select) storiesEl.value = select;
  if (storiesEl.value) await openStory(storiesEl.value);
}

/// The DM asked about the words (#224, #297) and wrote no page: what is sent next is the answer.
let asked = false;

async function openStory(id) {
  storyId = id;
  asked = false;
  const v = await api(`/api/stories/${encodeURIComponent(id)}`);
  pagesEl.replaceChildren(...v.Pages.map(renderPage));
  $("sheet-text").textContent = v.Sheet;
  pagesEl.scrollTop = pagesEl.scrollHeight;
}

/// POST that answers with text/event-stream; calls onEvent(name, data) for each event.
async function streamPost(path, body, onEvent) {
  const r = await fetch(path, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body ?? {}) });
  if (!r.ok || !r.body) throw new Error((await r.json().catch(() => ({}))).error ?? r.statusText);
  const reader = r.body.pipeThrough(new TextDecoderStream()).getReader();
  let buf = "";
  for (;;) {
    const { value, done } = await reader.read();
    if (done) break;
    buf += value;
    let i;
    while ((i = buf.indexOf("\n\n")) >= 0) {
      const chunk = buf.slice(0, i); buf = buf.slice(i + 2);
      const name = chunk.match(/^event: (.*)$/m)?.[1];
      const data = chunk.match(/^data: (.*)$/m)?.[1];
      if (name && data) onEvent(name, JSON.parse(data)[name]);
    }
  }
  return r;
}

function busy(on, text) {
  for (const b of ["go", "undo", "new"]) $(b).disabled = on;
  statusEl.textContent = text ?? "";
}

async function play(path, body) {
  const live = el("article", "page");
  live.append(el("h2", null, "Writing…"));
  if (body?.Input) live.append(el("h3", null, body.Input));
  const dice = el("p", "dice"), text = el("div", "narration");
  live.append(dice, text);
  pagesEl.append(live);
  let finished = null, question = null;
  const r = await streamPost(path, body, (name, v) => {
    if (name === "Stage") statusEl.textContent = stageWords[v.name] ?? v.name;
    if (name === "Rolled") dice.textContent = v.text;
    if (name === "NarrationDelta") { text.textContent += v.text; pagesEl.scrollTop = pagesEl.scrollHeight; }
    if (name === "PageReady") finished = v;
    if (name === "Questioned") question = v.question;
    if (name === "Failed") statusEl.textContent = `Something went wrong: ${v.error}`;
  });
  if (finished) live.replaceWith(renderPage(finished));
  if (question) live.remove();
  return { r, question };
}

$("turn").addEventListener("submit", async (e) => {
  e.preventDefault();
  const input = $("input").value.trim();
  if (!input || !storyId) return;
  busy(true, "Reading your words…");
  try {
    const { question } = await play(`/api/stories/${encodeURIComponent(storyId)}/turns`, { Input: input, Answering: asked });
    if (question) {
      asked = true;
      return busy(false, `The DM asks: ${question} Add to your words, or send them again as they are.`);
    }
    $("input").value = "";
    await openStory(storyId);
    busy(false);
  } catch (err) { busy(false, err.message); }
});

$("input").addEventListener("keydown", (e) => {
  if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); $("turn").requestSubmit(); }
});

$("new").addEventListener("click", async () => {
  busy(true, "Opening a new story…");
  pagesEl.replaceChildren();
  try {
    const { r } = await play("/api/stories");
    await loadStories(r.headers.get("X-Story-Id"));
    busy(false);
  } catch (err) { busy(false, err.message); }
});

$("undo").addEventListener("click", async () => {
  if (!storyId || !confirm("Tear out the last page?")) return;
  try {
    await api(`/api/stories/${encodeURIComponent(storyId)}/undo`, { method: "POST" });
    await openStory(storyId);
  } catch (err) { statusEl.textContent = err.message; }
});

$("sheet-toggle").addEventListener("click", (e) => {
  const open = $("sheet").hidden;
  $("sheet").hidden = !open;
  e.currentTarget.setAttribute("aria-pressed", String(open));
});

storiesEl.addEventListener("change", () => openStory(storiesEl.value));
loadStories().catch((err) => (statusEl.textContent = err.message));
