// A voice of their own, on the character form (#655, #656): takes made from the words of "How they sound" or from the
// reader's own recording, heard here, and one of them kept with the save. Whatever is being made or recorded is called
// off, and the microphone let go, as soon as the form is not on view.
import { characterFile, getCharacters, makeVoice, sendVoice } from "./api.js";
import { followSpeakers } from "./devices.js";
import { byId, el, focusUnlessMoved } from "./dom.js";
import { openMicrophone, refusal, release, toWav } from "./microphone.js";
import { hushEvent, listeningEvent, readingEvent, recordingEvent } from "./voice.js";
const longestSeconds = 44;
const rate = 48_000;
/** A voice that was cleaned up makes a poor copy. */
const asItIs = { echoCancellation: false, noiseSuppression: false, autoGainControl: false };
/** The radio's value for the voice they have. */
const now = "now";
// One player for every take: one sound at a time.
const player = new Audio();
let followed = false;
/** The take heard, and who draws its button. */
let playing;
function silence() {
    const was = playing;
    playing = undefined;
    player.pause();
    was?.draw();
}
player.addEventListener("ended", silence);
document.addEventListener(readingEvent, silence);
const tell = (name, detail) => document.dispatchEvent(new CustomEvent(name, { detail }));
export function voiceMaker(given) {
    const current = given.file ? characterFile(given.file, String(Date.now())) : undefined; // a new clip may keep the name
    let dropped = current !== undefined && given.dropped === true;
    let chosen = current && !dropped ? now : "";
    const takes = [];
    /** The reader chose a take: a newer one no longer takes its place. */
    let picked = false;
    let voices = 0;
    let recordings = 0;
    const button = (text, act, label) => {
        const made = el("button", { type: "button", class: "plain-button", text, "aria-label": label });
        made.addEventListener("click", act);
        return made;
    };
    const make = button("Hear it", () => void generate());
    const record = button("Record my own", () => openBox(box.hidden === true));
    record.setAttribute("aria-expanded", "false");
    const status = el("p", { class: "wizard-hint voice-status", role: "status" });
    const say = (text, error = false) => {
        status.textContent = text;
        status.classList.toggle("error", error);
    };
    const script = el("p", { class: "voice-script" });
    const start = button("Start", () => (recording || asking ? stopRecording() : void startRecording()));
    const box = el("div", { class: "voice-box", hidden: true }, script, el("p", { class: "wizard-hint", text: "Somewhere quiet, in the voice you want them to have. Read it just as it is written." }), start);
    const list = el("ul", { class: "voice-takes", "aria-label": "Voices to keep" });
    const root = el("div", { class: "voice-maker", role: "group", "aria-label": "Their voice" }, el("div", { class: "voice-actions" }, make, record), status, box, list);
    /** Bumped by every call-off: whatever was begun before it is dropped. */
    let ticket = 0;
    let sending;
    let asking = false;
    let recording;
    const busy = () => sending !== undefined || asking || recording !== undefined;
    function refresh() {
        make.textContent = voices ? "Try another" : "Hear it";
        make.disabled = busy() || !given.words().trim();
        record.disabled = sending !== undefined;
        start.disabled = sending !== undefined;
        start.textContent = recording || asking ? "Stop" : "Start";
        root.dataset.state = recording ? "recording" : asking ? "asking" : sending ? "making" : "idle";
    }
    function play(url, draw) {
        const was = playing?.url;
        silence();
        if (was === url)
            return;
        document.dispatchEvent(new Event(hushEvent));
        if (!followed)
            followSpeakers(player);
        followed = true;
        const mine = (playing = { url, draw });
        player.src = url;
        draw();
        player.play().catch(() => {
            if (playing !== mine)
                return;
            silence();
            say("That voice could not be played.", true);
        });
    }
    function row(value, name, url, ...more) {
        const radio = el("input", { type: "radio", name: "voice-take", value, checked: chosen === value });
        radio.addEventListener("change", () => {
            chosen = value;
            picked = true;
        });
        const hear = button("Play", () => play(url, draw), `Play ${name}`);
        const named = `voice-name-${value}`;
        radio.setAttribute("aria-describedby", named);
        const draw = () => {
            const on = playing?.url === url;
            hear.textContent = on ? "Stop" : "Play";
            hear.setAttribute("aria-label", `${on ? "Stop" : "Play"} ${name}`);
        };
        if (playing?.url === url)
            playing.draw = draw;
        draw();
        return el("li", {}, el("span", { class: "voice-name", id: named, text: name }), hear, el("label", { class: "choice" }, radio, el("span", { text: "Keep this one" })), ...more);
    }
    function draw() {
        const rows = [];
        if (current && !dropped) {
            // One made from the words by themselves comes back with them: there is nothing to remove.
            const remove = /\.voice-(kept|recorded)\.wav$/.test(given.file ?? "") && button("Remove", () => {
                dropped = true;
                picked = false;
                if (playing?.url === current)
                    silence();
                if (chosen === now)
                    chosen = takes.at(-1)?.id ?? "";
                draw();
                list.querySelector(".voice-undo")?.focus();
            }, "Remove their voice");
            rows.push(row(now, "Their voice now", current, ...(remove ? [remove] : [])));
        }
        else if (current) {
            const undo = button("Keep it after all", () => {
                dropped = false;
                chosen = now;
                draw();
                list.querySelector("input")?.focus();
            });
            undo.classList.add("voice-undo");
            rows.push(el("li", {}, el("span", { class: "voice-name", text: "Their voice now" }), el("span", { class: "wizard-hint", text: "Removed when you save" }), undo));
        }
        list.replaceChildren(...rows, ...takes.map((take) => row(take.id, take.name, take.url)));
    }
    function add(id, url, name, recorded) {
        takes.push({ id, name, url });
        // A save keeps the newest, until the reader chooses; but whoever only tries what words make keeps the voice they have.
        if (!picked && (recorded || chosen !== now))
            chosen = id;
        list.append(row(id, name, url)); // the rows there are stay, and the focus on one
        const last = list.lastElementChild?.querySelector("button");
        if (root.isConnected && !root.closest("[hidden]"))
            last?.click();
    }
    /** Send for a take, and add it under its name. */
    async function fetchTake(words, ask, name, recorded = false) {
        const mine = ticket;
        const controller = (sending = new AbortController());
        say(words);
        refresh();
        try {
            const take = await ask(controller.signal);
            if (mine !== ticket)
                return;
            sending = undefined;
            say("");
            refresh();
            add(take.Id, take.File, name(), recorded);
        }
        catch (error) {
            if (mine !== ticket)
                return;
            sending = undefined;
            say(error.message, true);
            refresh();
        }
    }
    async function generate() {
        if (busy() || !given.words().trim())
            return;
        const body = { Hero: given.hero(), Voice: given.words() };
        await fetchTake("Making a voice...", (signal) => makeVoice(body, signal), () => `Voice ${++voices}`);
        refresh(); // "Try another"
    }
    function openBox(open) {
        box.hidden = !open;
        record.setAttribute("aria-expanded", String(open));
        if (!open)
            return recording || asking ? callOff() : undefined;
        start.focus();
        void getCharacters().then((library) => (script.textContent = library.VoiceScript), (error) => say(error.message, true));
    }
    /** The book and the music are quiet while the microphone is open: it must not hear them. */
    function hush(on) {
        if (on) {
            silence();
            document.dispatchEvent(new Event(hushEvent));
        }
        tell(listeningEvent, on);
        tell(recordingEvent, on);
    }
    function closed() {
        asking = false;
        if (recording) {
            window.clearTimeout(recording.timer);
            release(recording.stream);
            recording = undefined;
        }
        hush(false);
    }
    async function startRecording() {
        if (busy())
            return;
        if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === "undefined")
            return say("This browser cannot record here.", true);
        const mine = ++ticket;
        asking = true;
        say("");
        hush(true);
        refresh();
        let stream;
        try {
            stream = await openMicrophone(asItIs);
            if (mine !== ticket)
                return release(stream);
            const chunks = [];
            const recorder = new MediaRecorder(stream);
            const opened = stream;
            const lost = () => {
                if (recording?.stream !== opened)
                    return;
                callOff();
                say("The microphone stopped; try again.", true);
            };
            recorder.addEventListener("dataavailable", (event) => chunks.push(event.data));
            recorder.addEventListener("error", lost);
            recorder.addEventListener("stop", () => {
                if (mine !== ticket)
                    return;
                if (recording?.recorder !== recorder)
                    return;
                closed();
                const blob = new Blob(chunks, { type: recorder.mimeType });
                void fetchTake("Listening to you...", async (signal) => {
                    const wav = await toWav(blob, rate, longestSeconds).catch(() => {
                        throw new Error("The recording could not be read. Try again.");
                    });
                    return sendVoice(wav, signal);
                }, () => `My recording ${++recordings}`, true);
            });
            recorder.start();
            stream.getTracks().forEach((track) => track.addEventListener("ended", lost));
            asking = false;
            recording = { stream, recorder, timer: window.setTimeout(stopRecording, longestSeconds * 1000) };
            say("Recording: read the words, then press Stop.");
            refresh();
        }
        catch (error) {
            if (stream)
                release(stream);
            if (mine !== ticket)
                return;
            closed();
            say(refusal(error), true);
            refresh();
        }
    }
    function stopRecording() {
        // Pressed again while the browser was still asking.
        if (!recording)
            return callOff();
        if (recording.recorder.state === "inactive") {
            callOff();
            return say("The microphone stopped; try again.", true);
        }
        window.clearTimeout(recording.timer);
        recording.recorder.stop();
        focusUnlessMoved(start);
    }
    /** Drop whatever is being made or recorded, and stop what plays. */
    function callOff() {
        ticket++;
        if (recording && recording.recorder.state !== "inactive")
            recording.recorder.stop();
        if (recording || asking)
            closed();
        sending?.abort();
        sending = undefined;
        silence();
        say("");
        refresh();
    }
    // The panel was closed, or shows something else: the form is left, though it is kept.
    const panel = byId("panel");
    const watch = new MutationObserver(() => {
        if (panel.hidden || panel.dataset.panel !== "characters")
            callOff();
    });
    watch.observe(panel, { attributes: true, attributeFilter: ["hidden", "data-panel"] });
    draw();
    refresh();
    return {
        root,
        /** The words were changed. */
        refresh,
        /** What the save is to do about their voice. */
        choice: () => (chosen && chosen !== now ? { Take: chosen } : dropped ? { DropVoice: true } : {}),
        /** Their voice is to be removed, whether or not a take takes its place: kept over a reload, which keeps no take. */
        removing: () => (dropped ? true : undefined),
        /** The form is left. */
        leave: () => {
            watch.disconnect();
            callOff();
        },
    };
}
