// Music behind the page (#47, docs/design/music.md): the shared library's clips for the mood of the page on view, looped
// and crossfaded with Web Audio, and turned down while the storyteller speaks. Off unless the reader turns it on in the
// settings; nothing is fetched until then.
//
// A clip has no clean loop point, so each one fades in over the end of the one before. The next clip of a mood is drawn by
// how well it is liked, and less often the more lately it played. A button beside the setting asks for another tune at
// once (#320): that is a vote against the clip playing, and a clip that plays to its end gets a small vote for it. Only the
// clip playing and the next one are decoded, and the library is asked again before each draw, so a clip made meanwhile joins.
// In a hidden tab it pauses, unless the storyteller is still reading there. The player's state is on #music for tests:
// data-state (off, silent: nothing to play, or playing), data-mood (the mood playing), data-clips (clips set up so far),
// data-ducked and data-paused.
import { followSpeakers } from "./devices.js";
import { recordingEvent } from "./voice.js";
import { button, el } from "./dom.js";
import { changedEvent } from "./settings.js";

interface Clip {
  Mood: string;
  Url: string;
  /** How well it is liked, from the votes: above 0, a half with none. */
  Liking: number;
}

/** A clip read and ready to play. */
interface Take {
  clip: Clip;
  buffer: AudioBuffer;
  /** Clips its mood had to choose from. */
  choice: number;
}

/** The loudest the music plays: the slider at 100. */
const loudest = 0.5;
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
function evened(buffer: AudioBuffer): number {
  const samples = buffer.getChannelData(0);
  const mean = Math.sqrt(samples.reduce((sum, sample) => sum + sample * sample, 0) / samples.length);
  return mean > 0.001 ? Math.min(4, loudness / mean) : 1;
}

/** One mood playing: a clip at a time, each begun before the last one ends, until it is told to leave. */
class Track {
  private readonly out: GainNode;
  /** The clips set up, in order, and when each is heard over the one before. */
  private playing: { source: AudioBufferSourceNode; take: Take; heardFrom: number }[] = [];
  private nextAt: number;
  private left = false;
  /** Done when a clip is set up to follow (or none could be read). */
  ready: Promise<void>;

  constructor(
    private readonly context: AudioContext,
    to: AudioNode,
    /** The next clip to play, read and decoded. */
    private readonly next: () => Promise<Take | undefined>,
    /** A clip has played to its end, and `following` plays on. */
    private readonly ended: (take: Take, following: Take | undefined) => void,
    first: Take,
    /** Seconds the first clip takes to fade in, if not as long as the others. */
    firstFade?: number,
  ) {
    this.out = context.createGain();
    this.out.connect(to);
    this.nextAt = context.currentTime + 0.05;
    this.queue(first, firstFade);
    this.ready = this.follow();
  }

  /** Set up the clip after the last one, well ahead: the audio clock starts it, not a timer a hidden tab would slow down.
   * When none can be read, the last one plays again. */
  private async follow(): Promise<void> {
    const last = this.playing.at(-1)!.take;
    const take = (await this.next()) ?? last;
    if (!this.left) this.queue(take);
  }

  private queue(take: Take, fadeIn?: number): void {
    const { buffer } = take;
    const fade = Math.min(longestFade, buffer.duration / 4);
    // A clip that was slow to read starts late.
    const from = Math.max(this.nextAt, this.context.currentTime + 0.05);
    const end = from + buffer.duration;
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
    source.onended = () => void this.over(source, take);
    source.start(from);
    this.playing.push({ source, take, heardFrom: from + (fadeIn ?? fade) / 2 });
    this.nextAt = end - fade;
  }

  private async over(source: AudioBufferSourceNode, take: Take): Promise<void> {
    await this.ready;
    if (this.left) return;
    this.playing = this.playing.filter((other) => other.source !== source);
    this.ended(take, this.playing[0]?.take);
    this.ready = this.follow();
  }

  /** The clip heard now, if the first has faded in far enough, and the one set up to follow it. */
  heard(): [Take | undefined, Take | undefined] {
    const now = this.context.currentTime;
    const at = this.playing.findLastIndex((clip) => clip.heardFrom <= now);
    return [this.playing[at]?.take, this.playing[Math.max(0, at) + 1]?.take];
  }

  leave(fade = moodFade): void {
    this.left = true;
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
  private readonly root = el("div", { id: "music" });
  private context?: AudioContext;
  private volume?: GainNode;
  private duck?: GainNode;
  private track?: Track;
  /** The mood of the page on view. */
  private mood?: string;
  /** Clips the playing mood has to choose from. */
  private choice = 0;
  /** The last vote sent: the next draw counts it. */
  private voted: Promise<unknown> = Promise.resolve();
  private clips = 0;
  /** A voice is being recorded (#655). */
  private recording = false;
  /** When each clip last began, by address, counted in clips. */
  private readonly turns = new Map<string, number>();
  private readonly refresh = button({ class: "another-tune" }, () => void this.another());

  /** `voice`: #voice, whose data-state and data-muted say whether the storyteller is heard. */
  constructor(private readonly voice: HTMLElement) {
    this.root.hidden = true;
    document.body.append(this.root);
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
    document.addEventListener(recordingEvent, (event) => {
      this.recording = (event as CustomEvent<boolean>).detail;
      this.run();
    });
    new MutationObserver(() => this.listen()).observe(voice, { attributeFilter: ["data-state", "data-muted"] });
    this.listen();
  }

  /** The reader has a page of this mood on view. Unset (a page being written, no story): the music plays on. */
  show(mood: string | undefined): void {
    if (!mood || mood === this.mood) return;
    this.mood = mood;
    this.follow();
  }

  private get level(): number | undefined {
    const share = Number(document.documentElement.dataset.music ?? 0) / 100;
    // Squared, as an ear hears it: the lower half of the slider is all quiet music.
    return share > 0 ? loudest * share * share : undefined;
  }

  private setState(state: "off" | "silent" | "playing"): void {
    this.root.dataset.state = state;
    if (state !== "playing") delete this.root.dataset.mood;
    const only = this.choice < 2;
    this.refresh.hidden = state !== "playing";
    this.refresh.disabled = only;
    this.refresh.textContent = only ? "Only one tune for this mood" : "Play another tune";
  }

  private get speaking(): boolean {
    const { state, muted } = this.voice.dataset;
    return (state === "live" || state === "saved") && muted !== "true";
  }

  /** Let the audio clock run, or stop it in a hidden tab where the storyteller is silent too. */
  private run(): void {
    const paused = this.recording || (document.hidden && !this.speaking);
    this.root.dataset.paused = String(paused);
    void (paused ? this.context?.suspend() : this.context?.resume());
  }

  private listen(): void {
    const { speaking } = this;
    this.root.dataset.ducked = String(speaking);
    if (this.context) this.duck?.gain.setTargetAtTime(speaking ? duckedTo : 1, this.context.currentTime, 0.4);
    this.run();
  }

  private stop(state: "off" | "silent"): void {
    this.track?.leave();
    this.track = undefined;
    this.setState(state);
  }

  private open(): { context: AudioContext; duck: GainNode; volume: GainNode } {
    if (!this.context || !this.duck || !this.volume) {
      this.context = new AudioContext();
      followSpeakers(this.context);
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

  /** The mood's next clip, drawn by liking (squared, so that a few votes are felt), read and decoded. The one that began
   * last cannot follow itself, and the others count for less, down to half, until as many clips have begun since. A clip
   * that cannot be read is left out; undefined when none can. */
  private async draw(context: AudioContext, mood: string): Promise<Take | undefined> {
    await this.voted;
    let clips = await fetch("/api/music")
      .then((response) => (response.ok ? (response.json() as Promise<Clip[]>) : []))
      .then((library) => library.filter((clip) => clip.Mood === mood))
      .catch((): Clip[] => []);
    while (clips.length) {
      const shares = clips.map((clip) => {
        const last = this.turns.get(clip.Url);
        const liking = clip.Liking ** 2;
        if (last === undefined) return liking;
        const since = clips.filter((other) => (this.turns.get(other.Url) ?? 0) > last).length;
        return since && (liking * (1 + since / (clips.length - 1))) / 2;
      });
      let left = Math.random() * shares.reduce((sum, share) => sum + share, 0);
      const clip = clips.find((_, index) => (left -= shares[index]!) < 0) ?? clips[0]!;
      try {
        const sound = await fetch(clip.Url);
        if (!sound.ok) throw new Error(`${clip.Url}: ${sound.status}`);
        const buffer = await context.decodeAudioData(await sound.arrayBuffer());
        return { clip, buffer, choice: clips.length };
      } catch {
        clips = clips.filter((other) => other !== clip);
      }
    }
    return undefined;
  }

  /** Play the mood from `first`. */
  private begin(context: AudioContext, duck: GainNode, mood: string, first: Take, firstFade?: number): void {
    const next = async () => {
      const take = await this.draw(context, mood);
      if (take && this.root.dataset.mood === mood) this.playingFrom(take.choice);
      return take;
    };
    const ended = (take: Take, following: Take | undefined) => {
      if (following) this.began(following);
      this.vote(take, "ended");
    };
    this.began(first);
    this.root.dataset.mood = mood;
    this.playingFrom(first.choice);
    this.track = new Track(context, duck, next, ended, first, firstFade);
  }

  private began({ clip }: Take): void {
    this.turns.set(clip.Url, ++this.clips);
    this.root.dataset.clips = String(this.clips);
  }

  private playingFrom(choice: number): void {
    this.choice = choice;
    this.setState("playing");
  }

  /** Another tune of the same mood, at once: the one set up to follow, which was drawn already. A clip that nobody has
   * heard yet (a second quick press) gets no vote. */
  private async another(): Promise<void> {
    const { track } = this;
    const { mood } = this.root.dataset;
    if (!track || !mood || this.choice < 2) return;
    const { context, duck } = this.open();
    const [heard] = track.heard();
    await track.ready;
    let following = track.heard()[1];
    if (heard && (!following || following.clip.Url === heard.clip.Url)) {
      // While one clip fades into the next no other is set up yet; and a clip follows itself when the library was away.
      this.began(heard);
      following = await this.draw(context, mood);
    }
    // Another press was first, the music changed, or there is no other clip.
    if (track !== this.track || !following || following.clip.Url === heard?.clip.Url) return;
    track.leave(refreshFade);
    if (heard) this.vote(heard, "refreshed");
    this.begin(context, duck, mood, following, refreshFade);
  }

  /** Tell the library how a clip was received. A vote that is lost costs nothing. */
  private vote({ clip }: Take, vote: "ended" | "refreshed"): void {
    this.voted = fetch(`${clip.Url}/${vote}`, { method: "POST" }).catch(() => undefined);
  }

  /** Follow the setting and the page's mood. */
  private follow(): void {
    const { level, mood } = this;
    if (level === undefined) {
      if (this.root.dataset.state !== "off") this.stop("off");
      return;
    }
    const { context, volume } = this.open();
    volume.gain.setTargetAtTime(level, context.currentTime, 0.2);
    if (mood && this.root.dataset.mood !== mood) void this.change(mood);
  }

  private async change(mood: string): Promise<void> {
    const { context, duck } = this.open();
    const first = await this.draw(context, mood);
    // Turned off, or another mood on view, while the clip was read.
    if (this.level === undefined || this.mood !== mood || this.root.dataset.mood === mood) return;
    // Music never costs the page: when no clip can be read, it is asked for again at the next change.
    this.stop("silent");
    if (first) this.begin(context, duck, mood, first);
  }
}
