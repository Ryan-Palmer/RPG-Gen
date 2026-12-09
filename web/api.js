// The server's JSON, as typed by the F# records (Engine Json.options: None fields are left out, unions are
// { "Case": { ...fields } }, fieldless cases are strings). StoryView comes from src/RPGGen.Server/StoryView.fs.
async function failure(response) {
    const body = (await response.json().catch(() => ({})));
    return new Error(body.error ?? response.statusText);
}
async function getJson(path, init) {
    const response = await fetch(path, init);
    if (!response.ok)
        throw await failure(response);
    return (await response.json());
}
export const listStories = () => getJson("/api/stories");
export const listTales = () => getJson("/api/tales");
export const getStory = (id) => getJson(`/api/stories/${encodeURIComponent(id)}`);
export const tearOut = (id) => getJson(`/api/stories/${encodeURIComponent(id)}/undo`, { method: "POST" });
/** Turn one SSE block ("event: X\ndata: {...}") into a typed event. */
function parseEvent(block) {
    const name = /^event: (.*)$/m.exec(block)?.[1];
    const data = /^data: (.*)$/m.exec(block)?.[1];
    if (!name || !data)
        return undefined;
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
        case "Failed":
            return { kind: "Failed", error: String(payload["error"]) };
        default:
            return undefined;
    }
}
/** A POST answered with text/event-stream; calls onEvent for each event. Returns the response (for headers) once the
 *  stream ends; `onOpen` gets it as soon as it arrives, before the first event. */
async function streamPost(path, body, onEvent, onOpen) {
    const response = await fetch(path, {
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
        const { value, done } = await reader.read();
        if (done)
            break;
        buffer += value;
        let end;
        while ((end = buffer.indexOf("\n\n")) >= 0) {
            const event = parseEvent(buffer.slice(0, end));
            buffer = buffer.slice(end + 2);
            if (event)
                onEvent(event);
        }
    }
    return response;
}
export const takeTurn = (id, input, onEvent) => streamPost(`/api/stories/${encodeURIComponent(id)}/turns`, { Input: input }, onEvent);
export const getCreation = () => getJson("/api/creation");
/** Check a beginning without starting it: no reasons when it would begin, else every reason it is refused. */
export async function checkBeginning(beginning) {
    const response = await fetch("/api/stories/check", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(beginning),
    });
    if (response.ok)
        return [];
    const body = (await response.json().catch(() => ({})));
    return body.reasons ?? [body.error ?? response.statusText];
}
export const getCommands = (id) => getJson(`/api/stories/${encodeURIComponent(id)}/commands`);
/** Would this command be refused now? Its reason, or undefined when it fits (free text always fits). */
export async function checkCommand(id, input) {
    const response = await fetch(`/api/stories/${encodeURIComponent(id)}/commands/check`, {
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
