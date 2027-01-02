// The server's JSON, as typed by the F# records (Engine Json.options: None fields are left out, unions are
// { "Case": { ...fields } }, fieldless cases are strings). StoryView comes from src/RPGGen.Server/StoryView.fs.
/** Every page on the DM screen; the plot step's questions only with `spoilers`. */
export const getScreen = (id, spoilers) => getJson(`${storyAddress(id)}/screen${spoilers ? "?notebook=1" : ""}`);
export const getNotebooks = (id) => getJson(`${storyAddress(id)}/screen/notebook`);
/** No `Arc` for a story that has none. */
export const getArc = (id) => getJson(`${storyAddress(id)}/screen/arc`);
/** Where the server keeps a story: every request about it begins with this. */
export const storyAddress = (id) => `/api/stories/${encodeURIComponent(id)}`;
/** The server's refusal, with its `status`. */
async function failure(response) {
    const body = (await response.json().catch(() => ({})));
    return Object.assign(new Error(body.error ?? response.statusText), { status: response.status });
}
const unanswered = "The storybook's server is not answering. To start it, run pwsh -File scripts/dev.ps1 up, then reload this page.";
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
/** What a POST of `body` sends. `signal` aborts it (and the model call it waits for). */
const posted = (body, signal) => ({
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
    signal,
});
/** Why the rules refuse what was sent: no reasons when they do not. */
async function refusals(path, body) {
    const response = await request(path, posted(body));
    if (response.ok)
        return [];
    const said = (await response.json().catch(() => ({})));
    return said.reasons ?? [said.error ?? response.statusText];
}
/** `Waiting`: why no page can be written yet, and what to do. None when the storyteller's model is there. */
export const getReady = () => getJson("/api/ready");
export const listStories = () => getJson("/api/stories");
export const listUnlisted = () => getJson("/api/unlisted-stories");
export const listTales = () => getJson("/api/tales");
export const getStory = (id) => getJson(storyAddress(id));
const shownPage = ({ Number, Narration }) => ({ Number, Narration });
export const tearOut = (id, last) => getJson(`${storyAddress(id)}/undo`, posted({ LastPage: shownPage(last) }));
/** Fork a story at a page: a new story holding pages 0..page, 201 with its header. */
export const forkStory = (id, page) => getJson(`${storyAddress(id)}/fork`, posted({ Page: page }));
/** Delete a story with its pages, pictures and voices. */
export const deleteStory = (id) => getJson(`${storyAddress(id)}/delete`, { method: "POST" });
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
        case "PageReady":
            return { kind: name, page: payload };
        case "PictureReady":
            return { kind: name, picture: payload };
        default:
            return { kind: name, ...payload };
    }
}
/** A POST answered with text/event-stream; calls onEvent for each event, until the stream ends. `onOpen` gets the response
 *  (for headers) as soon as it arrives, before the first event. */
async function streamPost(path, body, onEvent, onOpen) {
    const response = await request(path, posted(body));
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
}
/** Take a turn after the page `last`; `answer`: the DM has asked about these words already, so their page is written; with `screen`, the
 *  stream carries the DM screen's events too; `toward`: the place that the map's button sets out for (#348). */
export const takeTurn = (id, last, input, answer, onEvent, screen = false, toward) => streamPost(`${storyAddress(id)}/turns${screen ? "?screen=1" : ""}`, { Input: input, Answering: answer !== undefined, ...answer, Toward: toward, LastPage: shownPage(last) }, onEvent);
/** Make what a page missed because the program for it was down (#594). The reading is heard over the voice's socket. */
export const makeMissed = (id, page, what, onEvent) => streamPost(`${storyAddress(id)}/missed`, { Page: page, What: what }, onEvent);
export const getCreation = () => getJson("/api/creation");
/** Check a beginning without starting it: no reasons when it would begin, else every reason it is refused. */
export const checkBeginning = (beginning) => refusals("/api/stories/check", beginning);
export const getCharacters = () => getJson("/api/characters");
/** The portraits there are of these, by id, and whether another is on its way (#634). `wanted`: people to meet who are to have one. */
export const askFaces = (ids, wanted) => getJson("/api/characters/faces", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Ids: ids, Wanted: wanted }),
});
/** Keep a new character, or change the one with this id: no reasons when it is done, else every reason it is refused. */
export const saveCharacter = (character, id) => refusals(id === undefined ? "/api/characters" : `/api/characters/${encodeURIComponent(id)}`, character);
/** Have the looks in the form painted, for somebody who need not be saved or whole yet: the address of the picture. `signal` calls it off. */
export const sketchCharacter = (character, signal) => getJson("/api/characters/sketch", posted(character, signal));
/** A take of a voice made from the words for it: `File` is where its clip is heard. */
export const makeVoice = (character, signal) => getJson("/api/characters/voices", posted(character, signal));
/** The same from the reader's own recording, a WAV. */
export const sendVoice = (wav, signal) => getJson("/api/characters/voices/recorded", { method: "POST", headers: { "Content-Type": "audio/wav" }, body: wav, signal });
export const changeLibrary = (id, what) => getJson(`/api/characters/${encodeURIComponent(id)}/${what}`, { method: "POST" });
/** Keep a hero of a story in the library, as they stand there. */
export const keepCharacter = (story, who) => getJson(`${storyAddress(story)}/characters/${encodeURIComponent(who)}/keep`, { method: "POST" });
export const ownThings = (story) => getJson(`${storyAddress(story)}/things`);
export const handleThing = (story, thing, act, to, count) => getJson(`${storyAddress(story)}/things/${encodeURIComponent(thing)}/handle`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Act: act, To: to, Count: count }),
});
export const paintThingAgain = (story, thing) => getJson(`${storyAddress(story)}/things/${encodeURIComponent(thing)}/paint`, { method: "POST" });
export const characterFile = (file, drawnFrom) => `/character-files/${encodeURIComponent(file)}?v=${versionOf(drawnFrom)}`;
/** Ask the world roller for a whole world and party from one line ("Surprise me"). `signal` aborts it. */
export const rollWorld = (line, taken, signal) => getJson("/api/creation/roll", posted({ Line: line, Taken: taken.length ? taken : undefined }, signal));
/** One answer of the quest builder's talk, read by the storyteller. `signal` aborts the request (and the model call). */
export const answerTopic = (topic, words, signal) => getJson("/api/creation/brief/answer", posted({ Topic: topic, Words: words }, signal));
/** The whole talk's brief. `signal` aborts it. */
export const writeBrief = (talk, signal) => getJson("/api/creation/brief", posted(talk, signal));
export const getCommands = (id) => getJson(`${storyAddress(id)}/commands`);
/** Ask for suggested moves; 409 while a turn is being written. `signal` aborts the request (and the model call). */
export const getSuggestions = (id, signal) => getJson(`${storyAddress(id)}/suggestions`, { signal });
/** Ask the DM; 409 while a turn is being written (for a question the model answers). `at`: the place where the reader says that
 *  the party is already (#589): code answers, and sets it. */
export const ask = (id, question, at) => getJson(`${storyAddress(id)}/ask`, posted({ Question: question, At: at }));
const counterPost = (id, path, body, signal) => getJson(`${storyAddress(id)}/counter${path}`, posted(body, signal));
const seen = ({ Trader, Page, Seen }) => ({ Trader, Page, Seen });
/** Both sides of a trader's counter; refused (409) when the party cannot trade with them now. */
export const counterLook = (id, trader) => counterPost(id, "", { Trader: trader });
export const counterTerms = (id, counter, deal) => counterPost(id, "/terms", { ...seen(counter), Deal: deal });
/** Have the trader painted, who has no portrait. Answered once that is over, with whether one is there now; `signal` calls it off
 *  if it has not begun. */
export const counterPortrait = (id, trader, signal) => counterPost(id, "/portrait", { Trader: trader }, signal);
/** Refused (409) when the counter is not as `counter` shows it. Answered once the page's last steps are done, which can
 *  take a while: `signal` takes the offer back until then. */
export const counterOffer = (id, counter, deal, signal) => counterPost(id, "/offer", { ...seen(counter), Deal: deal }, signal);
export const counterUndo = (id, counter, signal) => counterPost(id, "/undo", seen(counter), signal);
/** Would this command be refused now? Its reason, or undefined when it fits (free text always fits). */
export const checkCommand = async (id, input) => (await refusals(`${storyAddress(id)}/commands/check`, { Input: input }))[0];
/** Start a new story; the new id is in the X-Story-Id header (given to `onOpen` before the opening's events). */
export const newStory = (beginning, onEvent, onOpen) => streamPost("/api/stories", beginning, onEvent, onOpen);
/** Begin the book after a closed one (#223): its world and party, in a new story streamed as newStory's is. */
export const beginSequel = (id, lines, onEvent, onOpen) => streamPost(`${storyAddress(id)}/sequel`, { Lines: lines }, onEvent, onOpen);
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
