// The narration read aloud (#14). The server reads each new page aloud and sends its sound over one WebSocket
// (/api/voice) to every open page: a JSON line as each sentence begins, then the sentence's 16-bit mono PCM as binary
// frames, then a line once the page's audio is saved (voice/<n>.flac, or .wav, in the story folder). This plays the sound of the
// page on view with Web Audio: live while it is spoken, the saved file when the reader turns back to a page, or when
// they ask for it again. Mute is remembered, and the server is told of it: a page that comes while every reader has the
// storyteller muted is not read, and is read when the sound is turned on again on that page. A page muted while it is read
// plays on silently. When the reader writes on, the sentence they hear is played as far as its sound has come, and fades out there.
//
// The player's state is on #voice for tests and styles: data-state (idle, live or saved), data-page (the page
// playing), data-heard (sound chunks played since it began) and data-on (the server has a voice).
import { followSpeakers } from "./devices.js";
import { louder } from "./loud.js";
import { storyFile } from "./api.js";
const storageKey = "rpggen.voice";
/** How far a saved reading may go on to come to a pause, how long a pause is at least (seconds), and how quiet. */
const pauseWithin = 12;
const pauseLength = 0.2;
const quiet = 0.01;
/** Where the sound next pauses, in seconds from its start, looking from `from`. Undefined: not soon. */
export function nextPause(samples, rate, from) {
    const needed = Math.round(pauseLength * rate);
    let still = 0;
    for (let index = Math.floor(from * rate); index < Math.min(samples.length, (from + pauseWithin) * rate); index++) {
        still = Math.abs(samples[index]) < quiet ? still + 1 : 0;
        if (still >= needed)
            return index / rate;
    }
    return undefined;
}
/** Sent on the document while the reader speaks (dictate.ts), with whether they are. */
export const listeningEvent = "rpggen:listening";
/** Sent on the document while a voice is recorded (voice-maker.ts), with whether it is: the music stops too. */
export const recordingEvent = "rpggen:recording";
/** Sent on the document for the storyteller to stop: something else is to be heard. */
export const hushEvent = "rpggen:hush";
/** Sent on the document as the storyteller is heard. */
export const readingEvent = "rpggen:reading";
/** How long a sentence that is not said to its end takes to fade out. */
const fadeSeconds = 0.4;
/** The sound that a live reading has in hand before it plays, and again when it has run dry (#667): the voice is made only
 * a tenth faster than it plays, so with less each small delay is heard. */
const leadSeconds = 2.5;
export class Voice {
    root;
    muteButton;
    replayButton;
    context;
    gain;
    socket;
    sounds = [];
    /** When the next live chunk starts, on the context's clock. */
    nextAt = 0;
    view;
    /** The rate of the live sentence for the page on view; unset when what arrives is for another page. */
    liveRate;
    /** The live page is over (saved or silent): the player goes idle once its sound has played. */
    liveOver = false;
    /** What plays live: a page, which may be the one before the page on view, or (no page) the DM's question (#224), which is
     *  the story's: the book goes back a page under it, and it plays on. */
    live;
    /** The live sentences begun so far. */
    sentences = 0;
    /** The saved sound that plays ends at its next pause: what comes live is heard after it. */
    ending = false;
    /** The page that was not read because the storyteller was muted. */
    leftMuted;
    /** What the reader stopped while it was read live: the rest of it still comes, and is not heard. */
    stopped;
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
        replayButton.addEventListener("click", () => (this.reading ? this.stopReading() : this.replay()));
        // Browsers start sound only after a gesture: every click or key lets the context run.
        const unlock = () => void this.context?.resume();
        document.addEventListener("pointerdown", unlock, true);
        document.addEventListener("keydown", unlock, true);
        this.setMuted(this.muted);
        document.addEventListener(listeningEvent, (event) => {
            this.listening = event.detail;
            this.setVolume();
        });
        document.addEventListener(hushEvent, () => this.reading && this.stopReading());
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
            const playing = this.root.dataset.state;
            if (play || view?.storyId !== storyId)
                this.stop();
            else if (playing === "saved")
                this.stopAtPause();
            else if (playing === "live" && this.live?.page !== undefined)
                this.stopAfterSentence();
            else if (!this.live || this.live.page !== undefined)
                this.stop(); // the DM's question plays on
            this.view = { storyId, number, audio };
            if (play && audio && !this.muted)
                void this.playSaved();
        }
        this.offerReading();
    }
    /** The storyteller is heard, or would be but for the microphone. */
    get reading() {
        return this.root.dataset.state !== "idle" && !this.muted;
    }
    /** The button stops what is read. When nothing is, it reads the page on view again; or, when that was never read (the
     *  voice was down), for the first time. */
    offerReading() {
        const { reading, view, stopped } = this;
        const first = view !== undefined && !view.audio && this.root.dataset.on === "true";
        const coming = stopped !== undefined && stopped.storyId === view?.storyId && stopped.page === view.number;
        const notYet = first ? this.wanted || coming || !this.mayAsk() || this.root.dataset.state === "live" : !view?.audio;
        const [word, title] = reading
            ? ["Stop reading", "Stop reading aloud"]
            : first
                ? ["Read aloud", "Read this page aloud"]
                : ["Read again", "Read this page aloud again"];
        this.replayButton.disabled = !reading && notYet;
        this.replayButton.dataset.does = reading ? "stop" : "read";
        this.replayButton.title = title;
        this.replayButton.querySelector("span").textContent = word;
        this.readLeft();
    }
    /** The reader has heard enough: of this page, or of the DM's question. The next page is read as ever. */
    stopReading() {
        if (this.root.dataset.state === "live" && !this.liveOver)
            this.stopped = this.live;
        this.stop();
    }
    /** The sound is on again, on the page that was not read for want of it: it is read now, or once it may be asked for. */
    readLeft() {
        const { view, leftMuted } = this;
        if (this.muted || !leftMuted || this.wanted || !this.mayAsk())
            return;
        if (view && !view.audio && view.storyId === leftMuted.storyId && view.number === leftMuted.number)
            this.replay();
    }
    /** Read the page on view from its saved audio, or ask for it to be read. */
    replay() {
        const view = this.view;
        if (!view)
            return;
        this.leftMuted = undefined;
        if (this.muted)
            this.setMuted(false); // who asks for it wants to hear it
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
        this.muteButton.title = muted ? "The storyteller is muted: new pages are not read" : "Mute the storyteller";
        this.tellMuted();
        this.offerReading();
    }
    /** The server reads no new page that nobody hears. */
    tellMuted() {
        if (this.socket?.readyState === WebSocket.OPEN)
            this.socket.send(JSON.stringify({ Muted: this.muted }));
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
            this.gain.connect(louder(this.context, this.context.destination));
            followSpeakers(this.context);
        }
        void this.context.resume();
        return { context: this.context, gain: this.gain };
    }
    /** Stop whatever plays. */
    stop() {
        this.generation++;
        this.drop(this.sounds);
        this.liveRate = undefined;
        this.liveOver = false;
        this.live = undefined;
        this.ending = false;
        this.heard = 0;
        this.setState("idle");
    }
    drop(sounds) {
        for (const { source } of sounds) {
            source.onended = null;
            try {
                source.stop();
            }
            catch {
                // never started
            }
        }
        this.sounds = this.sounds.filter((sound) => !sounds.includes(sound));
        this.nextAt = Math.max(0, ...this.sounds.map((sound) => sound.until));
    }
    /** The reader has written on: the live sentence they hear is played as far as its sound has come, and nothing after it. */
    stopAfterSentence() {
        const [hears] = this.sounds;
        // Between two sentences, in a gap, or not begun.
        if (!hears || hears.from > this.audio().context.currentTime)
            return this.stop();
        this.drop(this.sounds.filter((sound) => sound.sentence > hears.sentence));
        // One that is not the last begun has come whole.
        if (hears.sentence === this.sentences)
            this.fadeOut();
        this.finishLive();
    }
    /** The live sound ends where what has come ends, which may be within a word: it fades out there. */
    fadeOut() {
        if (!this.sounds.length || this.liveOver)
            return;
        const { context, gain } = this.audio();
        const from = Math.max(context.currentTime, this.nextAt - fadeSeconds);
        const fading = context.createGain();
        fading.gain.setValueAtTime(1, from);
        fading.gain.linearRampToValueAtTime(0, this.nextAt);
        fading.connect(gain);
        for (const { source, until } of this.sounds) {
            if (until <= from)
                continue;
            source.disconnect();
            source.connect(fading);
        }
    }
    /** The reader has written on while a saved page is read, which is one piece of sound: it ends where the voice next pauses. */
    stopAtPause() {
        const [sound] = this.sounds;
        const { buffer } = sound?.source ?? {};
        const pause = sound && buffer ? nextPause(buffer.getChannelData(0), buffer.sampleRate, Math.max(0, this.audio().context.currentTime - sound.from)) : undefined;
        if (!sound || pause === undefined)
            return this.stop();
        sound.source.stop(sound.from + pause);
        sound.until = this.nextAt = sound.from + pause;
        this.ending = true;
    }
    play(buffer, at, state, page) {
        const { context, gain } = this.audio();
        const source = context.createBufferSource();
        source.buffer = buffer;
        source.connect(gain);
        source.onended = () => {
            this.sounds = this.sounds.filter((playing) => playing.source !== source);
            if (!this.sounds.length && (state === "saved" || this.liveOver))
                this.setState("idle");
        };
        this.sounds.push({ source, sentence: this.sentences, from: at, until: at + buffer.duration });
        source.start(at);
        if (!this.muted && !this.listening)
            document.dispatchEvent(new Event(readingEvent));
        this.heard++;
        this.setState(state, page);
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
            this.play(buffer, context.currentTime, "saved", view.number);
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
        const now = context.currentTime;
        const at = this.nextAt > now ? this.nextAt : now + leadSeconds;
        this.nextAt = at + buffer.duration;
        this.play(buffer, at, "live", this.live?.page ?? this.view?.number);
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
                if (this.stopped?.storyId === said.story && this.stopped.page === said.page)
                    break;
                // Live only for the page on view, and not over its saved audio being read.
                if (this.onView(said.story, said.page) && (this.root.dataset.state !== "saved" || this.ending)) {
                    this.liveRate = said.rate;
                    this.live = { storyId: said.story, page: said.page };
                    this.sentences++;
                    this.ending = false;
                    this.liveOver = false;
                }
                else {
                    this.finishLive(); // the page before was read on for a moment, before the server heard of the reader's words
                    this.liveRate = undefined;
                }
                break;
            case "saved":
                this.onSaved?.(said.story, said.page, said.audio);
                if (this.onView(said.story, said.page))
                    this.show(said.story, said.page, said.audio);
                this.finishPage(said.story, said.page);
                break;
            case "unread":
                if (this.live?.storyId === said.story && this.live.page === said.page)
                    this.fadeOut();
                this.finishPage(said.story, said.page);
                if (this.muted && this.onView(said.story, said.page))
                    this.leftMuted = { storyId: said.story, number: said.page };
                this.offerReading();
                break;
            default:
                this.finishPage(said.story, said.page);
                if (!this.onView(said.story, said.page))
                    break;
                if (said.page !== undefined && (this.wanted || !this.muted))
                    this.onSilent?.(said.page);
                break;
        }
    }
    /** Nothing more comes of this page, or of the DM's question. */
    finishPage(story, page) {
        if (this.stopped?.storyId === story && this.stopped.page === page) {
            this.stopped = undefined;
            this.offerReading();
        }
        if (this.live?.storyId === story && this.live.page === page)
            this.finishLive();
    }
    finishLive() {
        if (this.root.dataset.state !== "live")
            return;
        this.liveOver = true;
        this.liveRate = undefined;
        if (!this.sounds.length)
            this.setState("idle");
    }
    connect() {
        const socket = new WebSocket(`${location.protocol === "https:" ? "wss" : "ws"}://${location.host}/api/voice`);
        socket.binaryType = "arraybuffer";
        this.socket = socket;
        socket.addEventListener("open", () => this.tellMuted());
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
            this.stopped = undefined;
            this.finishLive(); // the rest of the page will not come
            window.setTimeout(() => this.connect(), 3000);
        });
    }
}
