// The narration read aloud (#14). The server reads each new page aloud and sends its sound over one WebSocket
// (/api/voice) to every open page: a JSON line as each sentence begins, then the sentence's 16-bit mono PCM as binary
// frames, then a line once the page's audio is saved (voice/<n>.wav in the story folder). This plays the sound of the
// page on view with Web Audio: live while it is spoken, the saved file when the reader turns back to a page, or when
// they ask for it again. Mute keeps playing silently, and is remembered.
//
// The player's state is on #voice for tests and styles: data-state (idle, live or saved), data-page (the page
// playing), data-heard (sound chunks played since it began) and data-on (the server has a voice).
import { storyFile } from "./api.js";
const storageKey = "rpggen.voice";
/** Sent on the document while the reader speaks (dictate.ts), with whether they are. */
export const listeningEvent = "rpggen:listening";
export class Voice {
    root;
    muteButton;
    replayButton;
    context;
    gain;
    sources = [];
    /** When the next live chunk starts, on the context's clock. */
    nextAt = 0;
    view;
    /** The rate of the live sentence for the page on view; unset when what arrives is for another page. */
    liveRate;
    /** The live page is over (saved or silent): the player goes idle once its sound has played. */
    liveOver = false;
    /** What plays live is the DM's question (#224), which is the story's and no page's: the book goes back a page under
     *  it, and it plays on. */
    question = false;
    /** Bumped by every stop: a saved file that arrives after a stop is not played. */
    generation = 0;
    muted = localStorage.getItem(storageKey) === "muted";
    heard = 0;
    /** The connection to the server was lost, and is not back yet. */
    lost = false;
    /** A page that was never read is being read now, because the reader asked. */
    wanted = false;
    /** The reader is speaking (#45): the storyteller is quiet meanwhile, so the microphone does not hear it. */
    listening = false;
    /** The server saved a page's audio: the page can now be read again. */
    onSaved;
    /** The reader asks for the page on view to be read, which has no saved audio (#594). Done when it was read, or was not. */
    onWanted;
    /** Whether a page can be asked for now: not while one is written, drawn or read. */
    mayAsk = () => true;
    /** The connection is back: what was told meanwhile was missed, such as that the page on view was read and saved. */
    onBack;
    /** The page on view could not be read aloud, and the reader wanted to hear it. */
    onSilent;
    constructor(root, muteButton, replayButton) {
        this.root = root;
        this.muteButton = muteButton;
        this.replayButton = replayButton;
        muteButton.addEventListener("click", () => this.setMuted(!this.muted));
        replayButton.addEventListener("click", () => this.replay());
        // Browsers start sound only after a gesture: every click or key lets the context run.
        const unlock = () => void this.context?.resume();
        document.addEventListener("pointerdown", unlock, true);
        document.addEventListener("keydown", unlock, true);
        this.setMuted(this.muted);
        document.addEventListener(listeningEvent, (event) => {
            this.listening = event.detail;
            this.setVolume();
        });
        muteButton.disabled = false; // it needs only the script (#268)
        this.setState("idle");
        this.connect();
    }
    /** The reader has page `number` of `storyId` on view (unset: no story). A different page stops what plays, and with
     *  `play` its saved audio is read (a page turned to). The same page again only learns its audio. */
    show(storyId, number, audio, play = false) {
        const view = this.view;
        if (storyId === undefined) {
            this.view = undefined;
            this.stop();
        }
        else if (view && view.storyId === storyId && view.number === number) {
            if (audio)
                view.audio = audio;
        }
        else {
            if (play || !this.question || view?.storyId !== storyId)
                this.stop();
            this.view = { storyId, number, audio };
            if (play && audio && !this.muted)
                void this.playSaved();
        }
        this.offerReading();
    }
    /** The button reads the page on view again; or, when it was never read (the voice was down), for the first time. */
    offerReading() {
        const first = this.view !== undefined && !this.view.audio && this.root.dataset.on === "true";
        this.replayButton.disabled = first ? this.wanted || !this.mayAsk() || this.root.dataset.state === "live" : !this.view?.audio;
        this.replayButton.title = first ? "Read this page aloud" : "Read this page aloud again";
        this.replayButton.querySelector("span").textContent = first ? "Read aloud" : "Read again";
    }
    /** Read the page on view from its saved audio, or ask for it to be read. */
    replay() {
        const view = this.view;
        if (!view)
            return;
        if (!view.audio) {
            const focused = document.activeElement === this.replayButton; // disabled meanwhile
            this.wanted = true;
            this.offerReading();
            void this.onWanted?.(view.storyId, view.number).finally(() => {
                this.wanted = false;
                this.offerReading();
                if (focused && document.activeElement === document.body)
                    this.replayButton.focus();
            });
            return;
        }
        this.stop();
        void this.playSaved();
    }
    setMuted(muted) {
        this.muted = muted;
        if (muted)
            localStorage.setItem(storageKey, "muted");
        else
            localStorage.removeItem(storageKey);
        this.setVolume();
        this.root.dataset.muted = String(muted);
        this.muteButton.setAttribute("aria-pressed", String(muted));
        this.muteButton.title = muted ? "The storyteller is muted" : "Mute the storyteller";
    }
    setVolume() {
        if (this.gain)
            this.gain.gain.value = this.muted || this.listening ? 0 : 1;
        this.root.dataset.hushed = String(this.listening);
    }
    setState(state, page) {
        this.root.dataset.state = state;
        if (page === undefined)
            delete this.root.dataset.page;
        else
            this.root.dataset.page = String(page);
        this.root.dataset.heard = String(this.heard);
        this.offerReading();
    }
    audio() {
        if (!this.context || !this.gain) {
            this.context = new AudioContext();
            this.gain = this.context.createGain();
            this.setVolume();
            this.gain.connect(this.context.destination);
        }
        void this.context.resume();
        return { context: this.context, gain: this.gain };
    }
    /** Stop whatever plays. */
    stop() {
        this.generation++;
        for (const source of this.sources) {
            source.onended = null;
            try {
                source.stop();
            }
            catch {
                // never started
            }
        }
        this.sources = [];
        this.nextAt = 0;
        this.liveRate = undefined;
        this.liveOver = false;
        this.question = false;
        this.heard = 0;
        this.setState("idle");
    }
    play(buffer, at, state) {
        const { context, gain } = this.audio();
        const source = context.createBufferSource();
        source.buffer = buffer;
        source.connect(gain);
        source.onended = () => {
            this.sources = this.sources.filter((playing) => playing !== source);
            if (!this.sources.length && (state === "saved" || this.liveOver))
                this.setState("idle");
        };
        this.sources.push(source);
        source.start(at);
        this.heard++;
        this.setState(state, this.view?.number);
    }
    async playSaved() {
        const view = this.view;
        if (!view?.audio)
            return;
        const generation = this.generation;
        try {
            const response = await fetch(storyFile(view.storyId, view.audio));
            if (!response.ok)
                return;
            const bytes = await response.arrayBuffer();
            const { context } = this.audio();
            const buffer = await context.decodeAudioData(bytes);
            if (generation !== this.generation)
                return;
            this.play(buffer, context.currentTime, "saved");
        }
        catch {
            // A file that cannot be read leaves the page silent.
        }
    }
    /** A chunk of the live sentence, played straight after the one before. */
    playLive(bytes, rate) {
        const samples = new Int16Array(bytes, 0, Math.floor(bytes.byteLength / 2));
        if (!samples.length)
            return;
        const { context } = this.audio();
        const buffer = context.createBuffer(1, samples.length, rate);
        const channel = buffer.getChannelData(0);
        samples.forEach((sample, index) => (channel[index] = sample / 32768));
        const at = Math.max(this.nextAt, context.currentTime + 0.05);
        this.nextAt = at + buffer.duration;
        this.play(buffer, at, "live");
    }
    /** No page: a line of the story's, heard on any of its pages. */
    onView(story, page) {
        return this.view?.storyId === story && (page === undefined || this.view.number === page);
    }
    hear(said) {
        switch (said.kind) {
            case "hello":
                this.root.dataset.on = String(said.on);
                this.offerReading();
                if (this.lost && this.view)
                    this.onBack?.(this.view.storyId, this.view.number);
                this.lost = false;
                break;
            case "sentence":
                // Live only for the page on view, and not over its saved audio being read.
                if (this.onView(said.story, said.page) && this.root.dataset.state !== "saved") {
                    this.liveRate = said.rate;
                    this.question = said.page === undefined;
                    this.liveOver = false;
                }
                else
                    this.liveRate = undefined;
                break;
            case "saved":
                this.onSaved?.(said.story, said.page, said.audio);
                if (this.onView(said.story, said.page)) {
                    this.show(said.story, said.page, said.audio);
                    this.finishLive();
                }
                break;
            default:
                if (!this.onView(said.story, said.page))
                    break;
                this.finishLive();
                if (said.page !== undefined && (this.wanted || !this.muted))
                    this.onSilent?.(said.page);
                break;
        }
    }
    finishLive() {
        if (this.root.dataset.state !== "live")
            return;
        this.liveOver = true;
        this.liveRate = undefined;
        if (!this.sources.length)
            this.setState("idle");
    }
    connect() {
        const socket = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/api/voice`);
        socket.binaryType = "arraybuffer";
        socket.addEventListener("message", (event) => {
            if (typeof event.data === "string") {
                try {
                    this.hear(JSON.parse(event.data));
                }
                catch {
                    // not ours
                }
            }
            else if (this.liveRate)
                this.playLive(event.data, this.liveRate);
        });
        // The server went away (or let a slow page go): try again a little later.
        socket.addEventListener("close", () => {
            this.lost = true;
            this.finishLive(); // the rest of the page will not come
            window.setTimeout(() => this.connect(), 3000);
        });
    }
}
