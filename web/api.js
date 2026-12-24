// The server's JSON, as typed by the F# records (Engine Json.options: None fields are left out, unions are
// { "Case": { ...fields } }, fieldless cases are strings). StoryView comes from src/RPGGen.Server/StoryView.fs.
/** Every page on the DM screen; the plot step's questions only with `spoilers`. */
export const getScreen = (id, spoilers) => getJson(`/api/stories/${encodeURIComponent(id)}/screen${spoilers ? "?notebook=1" : ""}`);
export const getNotebooks = (id) => getJson(`/api/stories/${encodeURIComponent(id)}/screen/notebook`);
/** No `Arc` for a story that has none. */
export const getArc = (id) => getJson(`/api/stories/${encodeURIComponent(id)}/screen/arc`);
async function failure(response) {
    const body = (await response.json().catch(() => ({})));
    return new Error(body.error ?? response.statusText);
}
const unanswered = "The storybook's server is not answering. Is it running?";
/** What a lost connection says to the reader; the browser's own words are not for them. */
const inWords = (error) => (error instanceof TypeError ? new Error(unanswered) : error);
const request = (path, init) => fetch(path, init).catch((error) => {
    throw inWords(error);
});
async function getJson(path, init) {
    const response = await request(path, init);
    if (!response.ok)
        throw await failure(response);
    return (await response.json());
}
export const listStories = () => getJson("/api/stories");
export const listTales = () => getJson("/api/tales");
export const getStory = (id) => getJson(`/api/stories/${encodeURIComponent(id)}`);
const shownPage = ({ Number, Narration }) => ({ Number, Narration });
export const tearOut = (id, last) => getJson(`/api/stories/${encodeURIComponent(id)}/undo`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ LastPage: shownPage(last) }),
});
/** Fork a story at a page: a new story holding pages 0..page, 201 with its header. */
export const forkStory = (id, page) => getJson(`/api/stories/${encodeURIComponent(id)}/fork`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Page: page }),
});
/** Turn one SSE block ("event: X\ndata: {...}") into a typed event. Several data lines are one payload. */
function parseEvent(block) {
    const lines = block.split(/\r?\n/);
    const field = (line, key) => line.slice(key.length + 1).replace(/^ /, "");
    const name = lines.find((line) => line.startsWith("event:"))?.slice("event:".length).trim();
    const data = lines.filter((line) => line.startsWith("data:")).map((line) => field(line, "data")).join("\n");
    if (!name || !data)
        return undefined;
    if (name === "Screen")
        return { kind: "Screen", screen: JSON.parse(data) };
    const payload = JSON.parse(data)[name];
    switch (name) {
        case "Stage":
            return { kind: "Stage", name: String(payload["name"]) };
        case "Interpreted":
            return { kind: "Interpreted", actions: payload["actions"] ?? [] };
        case "Rolled":
            return { kind: "Rolled", text: String(payload["text"]) };
        case "Resolved":
            return {
                kind: "Resolved",
                beat: String(payload["beat"]),
                summary: String(payload["summary"]),
                rejected: Number(payload["rejected"]),
                shot: payload["shot"],
            };
        case "NarrationDelta":
            return { kind: "NarrationDelta", text: String(payload["text"]) };
        case "PageReady":
            return { kind: "PageReady", page: payload };
        case "PictureReady":
            return { kind: "PictureReady", picture: payload };
        case "ChronicleReady":
            return { kind: "ChronicleReady", number: Number(payload["Number"]) };
        case "Questioned":
            return { kind: "Questioned", question: String(payload["question"]), invites: String(payload["invites"]) };
        case "Failed":
            return { kind: "Failed", error: String(payload["error"]) };
        default:
            return undefined;
    }
}
/** A POST answered with text/event-stream; calls onEvent for each event. Returns the response (for headers) once the
 *  stream ends; `onOpen` gets it as soon as it arrives, before the first event. */
async function streamPost(path, body, onEvent, onOpen) {
    const response = await request(path, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(body ?? {}),
    });
    if (!response.ok || !response.body)
        throw await failure(response);
    onOpen?.(response);
    const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
    let buffer = "";
    for (;;) {
        const { value, done } = await reader.read().catch((error) => {
            throw inWords(error);
        });
        if (done)
            break;
        buffer += value;
        const blocks = buffer.split(/\r?\n\r?\n/);
        buffer = blocks.pop() ?? ""; // the part after the last blank line: not yet a whole event
        for (const block of blocks) {
            const event = parseEvent(block);
            if (event)
                onEvent(event);
        }
    }
    // The last event, if the stream closed without the blank line after it (a cut-off one is dropped).
    if (buffer.trim()) {
        const last = (() => {
            try {
                return parseEvent(buffer);
            }
            catch {
                return undefined;
            }
        })();
        if (last)
            onEvent(last);
    }
    return response;
}
/** Take a turn after the page `last`; `answer`: the DM has asked about these words already, so their page is written; with `screen`, the
 *  stream carries the DM screen's events too; `toward`: the place that the map's button sets out for (#348). */
export const takeTurn = (id, last, input, answer, onEvent, screen = false, toward) => streamPost(`/api/stories/${encodeURIComponent(id)}/turns${screen ? "?screen=1" : ""}`, { Input: input, Answering: answer !== undefined, ...answer, Toward: toward, LastPage: shownPage(last) }, onEvent);
export const getCreation = () => getJson("/api/creation");
/** Check a beginning without starting it: no reasons when it would begin, else every reason it is refused. */
export async function checkBeginning(beginning) {
    const response = await request("/api/stories/check", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(beginning),
    });
    if (response.ok)
        return [];
    const body = (await response.json().catch(() => ({})));
    return body.reasons ?? [body.error ?? response.statusText];
}
export const getCharacters = () => getJson("/api/characters");
/** Keep a new character, or change the one with this id: no reasons when it is done, else every reason it is refused. */
export async function saveCharacter(character, id) {
    const response = await request(id === undefined ? "/api/characters" : `/api/characters/${encodeURIComponent(id)}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(character),
    });
    if (response.ok)
        return [];
    const body = (await response.json().catch(() => ({})));
    return body.reasons ?? [body.error ?? response.statusText];
}
export const changeLibrary = (id, what) => getJson(`/api/characters/${encodeURIComponent(id)}/${what}`, { method: "POST" });
/** Keep a hero of a story in the library, as they stand there. */
export const keepCharacter = (story, who) => getJson(`/api/stories/${encodeURIComponent(story)}/characters/${encodeURIComponent(who)}/keep`, { method: "POST" });
export const characterFile = (file, drawnFrom) => `/character-files/${encodeURIComponent(file)}?v=${versionOf(drawnFrom)}`;
/** Ask the world roller for a whole world and party from one line ("Surprise me"). `signal` aborts it. */
export async function rollWorld(line, signal) {
    const response = await request("/api/creation/roll", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ Line: line }),
        signal,
    });
    if (!response.ok)
        throw await failure(response);
    return (await response.json());
}
async function postTalk(path, body, signal) {
    const response = await request(path, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(body),
        signal,
    });
    if (!response.ok)
        throw await failure(response);
    return (await response.json());
}
/** One answer of the quest builder's talk, read by the storyteller. `signal` aborts the request (and the model call). */
export const answerTopic = (topic, words, signal) => postTalk("/api/creation/brief/answer", { Topic: topic, Words: words }, signal);
/** The whole talk's brief. `signal` aborts it. */
export const writeBrief = (talk, signal) => postTalk("/api/creation/brief", talk, signal);
export const getCommands = (id) => getJson(`/api/stories/${encodeURIComponent(id)}/commands`);
/** Ask for suggested moves; 409 while a turn is being written. `signal` aborts the request (and the model call). */
export const getSuggestions = (id, signal) => getJson(`/api/stories/${encodeURIComponent(id)}/suggestions`, { signal });
/** Ask the DM; 409 while a turn is being written (for a question the model answers). */
export const ask = (id, question) => getJson(`/api/stories/${encodeURIComponent(id)}/ask`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Question: question }),
});
const counterPost = (id, path, body, signal) => getJson(`/api/stories/${encodeURIComponent(id)}/counter${path}`, {
    signal,
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
});
const seen = ({ Trader, Page, Seen }) => ({ Trader, Page, Seen });
/** Both sides of a trader's counter; refused (409) when the party cannot trade with them now. */
export const counterLook = (id, trader) => counterPost(id, "", { Trader: trader });
export const counterTerms = (id, counter, deal) => counterPost(id, "/terms", { ...seen(counter), Deal: deal });
/** Refused (409) when the counter is not as `counter` shows it. Answered once the page's last steps are done, which can
 *  take a while: `signal` takes the offer back until then. */
export const counterOffer = (id, counter, deal, signal) => counterPost(id, "/offer", { ...seen(counter), Deal: deal }, signal);
export const counterUndo = (id, counter, signal) => counterPost(id, "/undo", seen(counter), signal);
/** Would this command be refused now? Its reason, or undefined when it fits (free text always fits). */
export async function checkCommand(id, input) {
    const response = await request(`/api/stories/${encodeURIComponent(id)}/commands/check`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ Input: input }),
    });
    if (response.ok)
        return undefined;
    return (await failure(response)).message;
}
/** Start a new story; the new id is in the X-Story-Id header (given to `onOpen` before the opening's events). */
export const newStory = (beginning, onEvent, onOpen) => streamPost("/api/stories", beginning, onEvent, onOpen);
/** Begin the book after a closed one (#223): its world and party, in a new story streamed as newStory's is. */
export const beginSequel = (id, lines, onEvent, onOpen) => streamPost(`/api/stories/${encodeURIComponent(id)}/sequel`, { Lines: lines }, onEvent, onOpen);
/** A short, stable hash of a text (FNV-1a, 32 bits, base 36). */
export function versionOf(text) {
    let hash = 0x811c9dc5;
    for (let index = 0; index < text.length; index++) {
        hash ^= text.charCodeAt(index);
        hash = Math.imul(hash, 0x01000193) >>> 0;
    }
    return hash.toString(36);
}
/** A file in the story folder. `drawnFrom` (the prompt or description it was drawn from) versions the URL, so a
 *  page or portrait drawn again under the same path is never shown from the browser's cache. */
export const storyFile = (storyId, path, drawnFrom) => `/story-files/${encodeURIComponent(storyId)}/${path.split("/").map(encodeURIComponent).join("/")}` +
    (drawnFrom ? `?v=${versionOf(drawnFrom)}` : "");
