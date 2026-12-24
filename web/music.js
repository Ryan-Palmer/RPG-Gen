// Music behind the page (#47, docs/design/music.md): the shared library's clips for the mood of the page on view, looped
// and crossfaded with Web Audio, and turned down while the storyteller speaks. Off unless the reader turns it on in the
// settings; nothing is fetched until then.
//
// A clip has no clean loop point, so each one fades in over the end of the one before. The next clip of a mood is drawn by
// how well it is liked, and less often the more lately it played. A button beside the setting asks for another tune at
// once (#320): that is a vote against the clip playing, and a clip that plays to its end gets a small vote for it.
// In a hidden tab it pauses, unless the storyteller is still reading there. The player's state is on #music for tests:
// data-state (off, silent: nothing to play, or playing), data-mood (the mood playing), data-clips (clips set up so far),
// data-ducked and data-paused.
import { el } from "./dom.js";
import { changedEvent } from "./settings.js";
const volumes = { soft: 0.12, medium: 0.25, full: 0.5 };
/** The share of its volume the music keeps while the storyteller speaks. */
const duckedTo = 0.3;
/** Seconds one clip fades into the next, at most; a short clip gives a quarter of itself. */
const longestFade = 6;
/** Seconds the old mood takes to leave when the mood changes. */
const moodFade = 3;
/** Seconds one clip gives way to another when the reader asks for a new tune. */
const refreshFade = 0.4;
/** Every clip is brought to this loudness (root mean square), so no mood is louder than another. */
const loudness = 0.12;
/** Fade curves of equal power: two crossing sounds keep their loudness. */
const steps = 32;
const rise = Float32Array.from({ length: steps }, (_, step) => Math.sin((step / (steps - 1)) * (Math.PI / 2)));
const fall = Float32Array.from(rise).reverse();
/** The gain that brings a clip to `loudness`, from its first channel; a silent clip stays as it is. */
function evened(buffer) {
    const samples = buffer.getChannelData(0);
    const mean = Math.sqrt(samples.reduce((sum, sample) => sum + sample * sample, 0) / samples.length);
    return mean > 0.001 ? Math.min(4, loudness / mean) : 1;
}
/** One mood playing: a clip at a time, each begun before the last one ends, until it is told to leave. */
class Track {
    context;
    next;
    ended;
    out;
    /** The clips set up, in order, and when each is heard over the one before. */
    playing = [];
    nextAt;
    constructor(context, to, 
    /** The next clip to play. */
    next, 
    /** A clip has played to its end. */
    ended, 
    /** Seconds the first clip takes to fade in, if not as long as the others. */
    firstFade) {
        this.context = context;
        this.next = next;
        this.ended = ended;
        this.out = context.createGain();
        this.out.connect(to);
        this.nextAt = context.currentTime + 0.05;
        // Two are always set up ahead, so the audio clock starts the next one, not a timer a hidden tab would slow down.
        this.queue(firstFade);
        this.queue();
    }
    queue(fadeIn) {
        const take = this.next();
        const { buffer } = take;
        const fade = Math.min(longestFade, buffer.duration / 4);
        const [from, end] = [this.nextAt, this.nextAt + buffer.duration];
        const level = this.context.createGain();
        level.gain.setValueCurveAtTime(rise, from, fadeIn ?? fade);
        level.gain.setValueCurveAtTime(fall, end - fade, fade);
        level.connect(this.out);
        const even = this.context.createGain();
        even.gain.value = evened(buffer);
        even.connect(level);
        const source = this.context.createBufferSource();
        source.buffer = buffer;
        source.connect(even);
        source.onended = () => {
            this.playing = this.playing.filter((other) => other.source !== source);
            this.queue();
            this.ended(take);
        };
        source.start(from);
        this.playing.push({ source, take, heardFrom: from + (fadeIn ?? fade) / 2 });
        this.nextAt = end - fade;
    }
    /** The clip heard now, if the first has faded in far enough, and the one set up to follow it. */
    heard() {
        const now = this.context.currentTime;
        const at = this.playing.findLastIndex((clip) => clip.heardFrom <= now);
        return [this.playing[at]?.take, this.playing[Math.max(0, at) + 1]?.take];
    }
    leave(fade = moodFade) {
        const now = this.context.currentTime;
        this.out.gain.setValueCurveAtTime(fall, now, fade);
        for (const { source } of this.playing) {
            source.onended = null;
            source.stop(now + fade);
        }
        this.playing = [];
    }
}
export class Music {
    voice;
    root = el("div", { id: "music" });
    context;
    volume;
    duck;
    track;
    /** The mood of the page on view. */
    mood;
    /** The library's list, asked for once music is first turned on. */
    library;
    /** Clips decoded so far, by address; only the playing mood's are kept (a minute of sound is some 20 MB). */
    decoded = new Map();
    /** The playing mood's clips. */
    takes = [];
    clips = 0;
    /** When each clip was last set up, by address, counted in clips. */
    turns = new Map();
    refresh = el("button", { type: "button", class: "another-tune" });
    /** `voice`: #voice, whose data-state and data-muted say whether the storyteller is heard. */
    constructor(voice) {
        this.voice = voice;
        this.root.hidden = true;
        document.body.append(this.root);
        this.refresh.addEventListener("click", () => this.another());
        // Enter held down is one press.
        this.refresh.addEventListener("keydown", (event) => event.repeat && event.preventDefault());
        document.querySelector("#settings input[name=music]")?.closest("fieldset")?.append(this.refresh);
        this.setState("off");
        document.addEventListener(changedEvent, () => this.follow());
        // Browsers start sound only after a gesture: every click or key lets the context run.
        const unlock = () => this.run();
        document.addEventListener("pointerdown", unlock, true);
        document.addEventListener("keydown", unlock, true);
        document.addEventListener("visibilitychange", () => this.run());
        new MutationObserver(() => this.listen()).observe(voice, { attributeFilter: ["data-state", "data-muted"] });
        this.listen();
    }
    /** The reader has a page of this mood on view. Unset (a page being written, no story): the music plays on. */
    show(mood) {
        if (!mood || mood === this.mood)
            return;
        this.mood = mood;
        this.follow();
    }
    get level() {
        return volumes[document.documentElement.dataset.music ?? "off"];
    }
    setState(state) {
        this.root.dataset.state = state;
        if (state !== "playing")
            delete this.root.dataset.mood;
        const only = this.takes.length < 2;
        this.refresh.hidden = state !== "playing";
        this.refresh.disabled = only;
        this.refresh.textContent = only ? "Only one tune for this mood" : "Play another tune";
    }
    get speaking() {
        const { state, muted } = this.voice.dataset;
        return (state === "live" || state === "saved") && muted !== "true";
    }
    /** Let the audio clock run, or stop it in a hidden tab where the storyteller is silent too. */
    run() {
        const paused = document.hidden && !this.speaking;
        this.root.dataset.paused = String(paused);
        void (paused ? this.context?.suspend() : this.context?.resume());
    }
    listen() {
        const { speaking } = this;
        this.root.dataset.ducked = String(speaking);
        if (this.context)
            this.duck?.gain.setTargetAtTime(speaking ? duckedTo : 1, this.context.currentTime, 0.4);
        this.run();
    }
    stop(state) {
        // The clip set up to follow was not heard, so it has not played.
        const following = this.track?.heard()[1];
        if (following)
            this.turns.delete(following.clip.Url);
        this.track?.leave();
        this.track = undefined;
        this.setState(state);
    }
    open() {
        if (!this.context || !this.duck || !this.volume) {
            this.context = new AudioContext();
            this.volume = this.context.createGain();
            this.volume.gain.value = 0;
            this.volume.connect(this.context.destination);
            this.duck = this.context.createGain();
            this.duck.connect(this.volume);
            this.listen();
        }
        this.run();
        return { context: this.context, duck: this.duck, volume: this.volume };
    }
    decode(context, url) {
        const known = this.decoded.get(url);
        if (known)
            return known;
        const buffer = fetch(url)
            .then((response) => (response.ok ? response.arrayBuffer() : Promise.reject(new Error(`${url}: ${response.status}`))))
            .then((bytes) => context.decodeAudioData(bytes));
        this.decoded.set(url, buffer);
        buffer.catch(() => this.decoded.delete(url)); // asked for again the next time the mood plays
        return buffer;
    }
    /** The playing mood's next clip, drawn by liking (squared, so that a few votes are felt). The one set up last cannot
     * follow itself, and the others count for less, down to half, until as many clips have played since. */
    draw() {
        const shares = this.takes.map(({ clip }) => {
            const last = this.turns.get(clip.Url);
            const liking = clip.Liking ** 2;
            if (last === undefined)
                return liking;
            const since = this.takes.filter((other) => (this.turns.get(other.clip.Url) ?? 0) > last).length;
            return since && (liking * (1 + since / (this.takes.length - 1))) / 2;
        });
        let left = Math.random() * shares.reduce((sum, share) => sum + share, 0);
        return this.takes.find((_, index) => (left -= shares[index]) < 0) ?? this.takes[0];
    }
    /** Play the current mood, from `first` if it is given. */
    begin(context, duck, first, firstFade) {
        const next = () => {
            const take = first ?? this.draw();
            first = undefined;
            this.turns.set(take.clip.Url, ++this.clips);
            this.root.dataset.clips = String(this.clips);
            return take;
        };
        this.track = new Track(context, duck, next, (take) => this.vote(take, "ended"), firstFade);
    }
    /** Another tune of the same mood, at once: the one set up to follow, which was drawn already. A clip that nobody has
     * heard yet (a second quick press) gets no vote. */
    another() {
        if (!this.track || this.takes.length < 2)
            return;
        const { context, duck } = this.open();
        const [heard, following] = this.track.heard();
        this.track.leave(refreshFade);
        this.begin(context, duck, following, refreshFade);
        if (heard)
            this.vote(heard, "refreshed");
    }
    /** Tell the library how a clip was received. A vote that is lost costs nothing. */
    vote({ clip }, vote) {
        fetch(`${clip.Url}/${vote}`, { method: "POST" })
            .then((response) => (response.ok ? response.json() : clip))
            .then((now) => (clip.Liking = now.Liking))
            .catch(() => undefined);
    }
    /** Follow the setting and the page's mood. */
    follow() {
        const { level, mood } = this;
        if (level === undefined) {
            if (this.root.dataset.state !== "off")
                this.stop("off");
            return;
        }
        const { context, volume } = this.open();
        volume.gain.setTargetAtTime(level, context.currentTime, 0.2);
        if (mood && this.root.dataset.mood !== mood)
            void this.change(mood);
    }
    async change(mood) {
        const { context, duck } = this.open();
        try {
            this.library ??= fetch("/api/music").then((response) => response.ok ? response.json() : Promise.reject(new Error(`music: ${response.status}`)));
            const clips = (await this.library).filter((clip) => clip.Mood === mood);
            // A take that cannot be read is left out; the mood plays the others.
            const read = await Promise.allSettled(clips.map(async (clip) => ({ clip, buffer: await this.decode(context, clip.Url) })));
            const takes = read.flatMap((take) => (take.status === "fulfilled" ? [take.value] : []));
            // Turned off, or another mood on view, while the clips were read.
            if (this.level === undefined || this.mood !== mood || this.root.dataset.mood === mood)
                return;
            this.stop("silent");
            if (!takes.length)
                return;
            this.decoded = new Map([...this.decoded].filter(([url]) => clips.some((clip) => clip.Url === url)));
            this.takes = takes;
            this.begin(context, duck);
            this.root.dataset.mood = mood;
            this.setState("playing");
        }
        catch {
            // Music never costs the page: what cannot be read is asked for again at the next change.
            this.library = undefined;
            this.decoded.clear();
            if (this.level !== undefined && this.mood === mood)
                this.stop("silent");
        }
    }
}
