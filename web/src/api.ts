// The server's JSON, as typed by the F# records (Engine Json.options: None fields are left out, unions are
// { "Case": { ...fields } }, fieldless cases are strings). StoryView comes from src/RPGGen.Server/StoryView.fs.

/** A story's header as players see it (StoryView.HeaderView: no dice seed). */
export interface StoryHeader {
  Id: string;
  Title: string;
  Created: string;
  /** Set on a fork: the story it was taken from, and the page. */
  Parent?: { Story: string; Page: number };
  /** The cover drawn for the library (#38), relative to the story folder; missing until drawn. */
  Cover?: string;
  Style?: string; // the art style preset its pictures are drawn in (#10); none: the world's own
  Difficulty?: Difficulty; // chosen in the wizard (#154); none: played as Hard
  /** Set on a sequel (#223): the book it goes on from, and which book this is. */
  Follows?: { Story: string; Book: number };
  /** The book has closed and someone in the party is alive: the next book may begin (#223). */
  MayFollow: boolean;
}

export interface Shot {
  Shot: string;
  Mood: string;
}

export interface D20 {
  Faces: number[];
  Kept: number;
  Modifier: number;
  Total: number;
  Advantage: string;
}

/** A RollResult union value: { "Checked": {...} } and so on. Only the text page reads these raw. */
export type RollResult = Record<string, Record<string, unknown>>;

export interface Page {
  Number: number;
  Input: string;
  Rolls: RollResult[];
  Summary: string;
  Narration: string;
  Shot?: Shot;
  Image?: string; // relative to the story folder (Phase 3)
  ImagePrompt?: string; // what the picture was drawn from (its version in the URL)
  Audio?: string; // Phase 4
}

export interface AbilityView {
  Key: string;
  Name: string;
  Score: number;
  Modifier: number;
  Save: boolean;
}

export interface SkillView {
  Name: string;
  Bonus: number;
  Expertise: boolean;
}

export type ItemCategory = "weapon" | "armor" | "shield" | "gear" | "treasure";

export interface ItemView {
  Id: string;
  Name: string;
  Category: ItemCategory;
  Quantity: number;
  Equipped: boolean;
  Description: string;
  /** What its card tells (#648). */
  About: string;
  Facts: string[];
  Holds: string[];
  /** Its picture under /items (#649). */
  Picture?: string;
  Worth?: number; // all of it, in gold
  Inside?: string;
}

export interface PowerView {
  Name: string;
  Told: string;
  Uses?: { Left: number; Of: number };
  Back?: string; // when its uses come back
}

export interface SpellLevelView {
  Title: string;
  Slots?: PowerView;
  Spells: PowerView[];
}

export interface MemberView {
  Id: string;
  Name: string;
  Concept: string;
  Description: string;
  Visual: string;
  Pronouns?: string; // "they/them" (#311); absent in an older story
  ClassName?: string;
  Animal?: { Kind: string; Attack: string }; // an animal companion (#319)
  Level: number;
  Xp: number;
  Hp: number;
  HpMax: number;
  HpTemp: number;
  ArmorClass: number;
  Proficiency: number;
  Abilities: AbilityView[];
  Skills: SkillView[];
  /** Spells, slots, features and uses left, in plain words (#595). */
  Powers: { Spells: SpellLevelView[]; Features: PowerView[] };
  Conditions: string[];
  Spells: string[];
  Exhaustion: number;
  Life: "alive" | "down" | "dead";
  Joined?: string; // when a companion joined the party (#224); absent for the story's own characters
  Purse: number; // in gold
  Items: ItemView[];
  Portrait?: string; // relative to the story folder, once drawn (Phase 3): the newest drawn look's (#44)
  EarlierPortraits?: string[]; // their earlier looks' portraits, oldest first (#44)
}

export interface QuestView {
  Id: string;
  Title: string;
  Goal: string;
  Status: "active" | "completed" | "failed";
  Outcome?: string;
  Notes: string[];
}

export interface ExitView {
  Label: string;
  To: string;
  ToName: string;
  /** What is seen there while nobody gets through (#567). */
  Shut?: string;
}

export interface MapSpot {
  Sheet: number;
  X: number;
  Y: number;
}

/** What a place is (#349); "other" is drawn as an unknown one. */
export type PlaceKind = "building" | "town" | "wood" | "under" | "ruin" | "water" | "road" | "camp" | "height" | "open" | "other";

/** A place on the book's map (#340). The server sends only what the party knows of it. */
export interface MapPlace {
  Id: string;
  Name: string;
  State: "visited" | "sight" | "heard";
  /** Left out while the party does not know it. */
  Kind?: PlaceKind;
  Here: boolean;
  /** Its spot, on one of the map's sheets (numbered from 1). */
  At?: MapSpot;
  Description: string; // "" until visited
  Ways: ExitView[]; // none until visited
  Pages: number[]; // the pages the party was there on
  /** Whether the party may set out for it now. */
  SetOut: boolean;
  /** They may, and it is so near that the reader may say that they are there already (#589). */
  Near: boolean;
  /** How far it is from the party, as people say it: only of a journey, to a place that a page has named (#469) or that they may set out for. */
  FarOff?: string;
  /** Something may stop them on the way: the same whether anything will or not (#365). */
  MayBeStopped: boolean;
}

export interface MapView {
  Places: MapPlace[];
  Roads: { From: string; To: string; Bend: number; /** Nobody gets through it now (#567). */ Shut: boolean }[];
  /** Where the party's figures stand. */
  Party?: MapSpot;
  /** The region each sheet belongs to (#365); none in a book with one map. */
  Regions: { Sheet: number; Name: string }[];
  /** The places a road leaves from for another region. */
  Leaving: { From: string; Region: string }[];
}

/** A chapter (#39): code decides where it begins (Server/Chapters.fs). First and Last are page numbers. */
export interface ChapterView {
  Number: number;
  Title: string;
  First: number;
  Last: number;
}

/** One page's line of the "Previously..." recap (#49). */
export interface RecapPage {
  Number: number;
  Summary: string;
}

/** The recap for a reopened story: the chapter it is in and the last few pages before the latest (#49). */
export interface Recap {
  Chapter: ChapterView;
  Pages: RecapPage[];
}

/** A question asked at the table and the DM's answer (#120). */
export interface AsideView {
  Question: string;
  Answer: string;
}

/** A deal made at a trader's counter (#328). */
export interface DealView {
  Trader: string;
  Line: string;
}

/** A chronicle entry (#29): what happened on pages From to Through, in short. */
export interface ChronicleView {
  From: number;
  Through: number;
  Text: string;
}

export interface JournalEntry {
  Number: number;
  /** What the player wrote for the page, a command in words. */
  Input: string;
  Summary: string;
  /** Questions asked at the table while this was the latest page (#120), oldest first. */
  Asides?: AsideView[];
  /** The deals made at traders' counters on it, oldest first. */
  Deals: DealView[];
  /** A line for each hero who gained a level on it (#595). */
  Gained: string[];
  /** A line for each spell cast on it that lasts only a minute. */
  Lasts: string[];
  /** The chronicle entry written after this page (#29), if one was. */
  Chronicle?: ChronicleView;
}

export type RollOutcome =
  | "success"
  | "failure"
  | "hit"
  | "critical"
  | "miss"
  | "win"
  | "loss"
  | "refused"
  | "healed"
  | "harm"
  // Round pages (#102)
  | "initiative"
  | "skipped"
  | "closed";

export type SideWord = "party" | "foe";

/** Damage dice of one size as rolled, and what is added to their sum. */
export interface RolledDice {
  Sides: number;
  Faces: number[];
  Modifier: number;
  /** What adds them to a blow (Sneak Attack, Hex, poison); none for the blow's own. */
  From?: string;
}

/** One line of how a roll was worked out (#666): a number with its name, and for dice their sides and faces. */
export interface WorkingPart {
  Name: string;
  Value: number;
  Sides?: number;
  Faces?: number[];
}

export interface Working {
  /** What is added to the d20; empty where only the whole bonus is known. */
  Bonus: WorkingPart[];
  /** The damage or healing, adding up to what was rolled. */
  Amount: WorkingPart[];
  Notes: string[];
}

export interface RollView {
  Who: string;
  What: string;
  Faces: number[]; // empty when no die was rolled (a refused, skipped or closed turn)
  /** The healing dice's sides, when known; without it, the dice are d20s. */
  Sides?: number;
  Kept: number;
  Modifier: number;
  Total: number;
  Against: string; // "" for initiative and turns with no die
  Outcome: RollOutcome;
  Damage?: number;
  /** The damage dice, when the log has them; their sum may differ from Damage. */
  DamageDice?: RolledDice[];
  /** Hit points that came back; only with "healed". */
  Regained?: number;
  Reason?: string;
  Working?: Working;
  /** Round pages only: the roller's side, whose turn (a character id; none for initiative) and the round. */
  Side?: SideWord;
  Turn?: string;
  Round?: number;
}

/** One combatant in a round page's order of battle: a word for their health, never numbers. */
export interface CombatantView {
  Id: string;
  Name: string;
  Side: SideWord;
  Health: "unhurt" | "hurt" | "bloodied" | "down" | "dead";
  /** A foe's distance from the party as the page ends (#198); absent for party members, the dead and older fights. */
  Zone?: "close" | "a move away" | "far off";
  Defaulted?: string; // given no order this round: what code had them do
}

export interface PageDice {
  Number: number;
  Rolls: RollView[];
  Round?: number; // the fight's round; absent outside a fight
  Order?: CombatantView[]; // initiative order, highest first; absent outside a fight
}

export interface StoryView {
  Header: StoryHeader;
  Pages: Page[];
  Party: MemberView[];
  Quests: QuestView[];
  Map: MapView;
  /** Where a journey that was stopped on the road was going (#348). */
  Going?: { Id: string; Name: string };
  /** The gold that a robber asks the party for (#531), while they wait for it. */
  Demand?: { By: string; Sum: string };
  Journal: JournalEntry[];
  Chapters: ChapterView[];
  Recap?: Recap;
  /** Every player character is dead (#126), or the book has closed (#211): the server refuses new turns. */
  Ended: boolean;
  /** A fight goes on. */
  Fighting: boolean;
  /** The last page's picture has still to be drawn (#363); any other plate without one stays without, unless it is asked for. */
  PlateToCome: boolean;
  /** The last page's own steps still go on (its picture, its reading, its notes): what they find is not all told here yet. */
  Unfinished: boolean;
  /** What is missing because a file of the story was damaged (#599), in words for the reader. */
  Missing: string[];
  /** Pictures are on: a page that missed its picture can still have it drawn (#594). */
  Draws: boolean;
  Dice: PageDice[];
  /** Each page's music mood, in page order (#47). */
  Moods: string[];
  Names: Record<string, string>;
  Clock: string;
  Weather: string;
  People: PersonView[];
}

/** Something the party saw happen to someone they met, on a page. */
export interface PersonNote {
  Page: number;
  Text: string;
}

/** A non-player character the party has met, as last seen (StoryView's Bestiary.PersonView). */
export interface PersonView {
  Id: string;
  Name: string;
  Visual: string;
  Pronouns?: string; // "they/them" (#311); absent for someone made before that
  Description: string;
  Attitude: "hostile" | "indifferent" | "friendly";
  Befriended: boolean;
  Life: "alive" | "down" | "dead";
  Fate: "slain" | "dead" | "fallen" | "fled" | "went" | "here" | "bound" | "waiting" | "parted";
  FatePage?: number;
  Met: number;
  MetAt: string;
  LastSeen: number;
  LastSeenAt: string;
  Notes: PersonNote[];
  Portrait?: string;
  /** Someone here the party can talk to: they may be asked to join it (#224); Barred: why not now; Animal: won over, not asked (#319). */
  Ask?: { Barred?: string; Animal: boolean };
  /** The party can trade with them now (#328). */
  Trades: boolean;
}

/** A stored page's picture, drawn after the page was shown (a pictures.jsonl line). */
export interface Picture {
  Number: number;
  Image: string;
  ImagePrompt: string;
  Timings?: Record<string, number>;
}

/** What a line puts to the DM beside an act of the heroes, if any (Core SheetTalk.PutToDm). `ActFirst`: the question is about
 *  how things stand after the act. */
export interface PutToDm {
  Question: string;
  Act?: string;
  ActFirst: boolean;
}

/** Server-sent events from a turn or an opening (Pipeline.TurnEvent). */
export type TurnEvent =
  | { kind: "Stage"; name: string }
  | { kind: "Interpreted" }
  | { kind: "Rolled"; text: string }
  | { kind: "Resolved"; shot?: Shot }
  | { kind: "NarrationDelta"; text: string }
  | { kind: "PageReady"; page: Page }
  | { kind: "PictureReady"; picture: Picture }
  | { kind: "ChronicleReady" }
  /** The DM asks about the words, and no page was written: do they ask `invites` to join the party (#224), or, with
   *  nobody named, what do the heroes do (#297)? */
  | { kind: "Questioned"; question: string; invites?: string }
  /** The words are put to the DM, and no page was written: ask `Question`, and send `Act`, if there is one, for a page. */
  | ({ kind: "PutToDm" } & PutToDm)
  | { kind: "Failed"; error: string }
  /** The DM screen's events (#212), only on a stream that asked for them. */
  | { kind: "Screen"; screen: ScreenEvent };

// ---------- The DM screen (#212, docs/design/dm-screen.md; Server DmScreen.fs). Read-only. ----------

/** A span of a page's run: a stage or a model call. */
export interface ScreenCall {
  Stage: string;
  Started: string;
  Seconds: number;
  Question?: string;
  Odds?: string;
  Failed?: string;
  /** The span on the Aspire Dashboard. */
  Trace: string;
}

export interface ScreenRejected {
  Op: string;
  Reasons: string[];
}

export interface ScreenAside {
  Question: string;
  Answer: string;
  Events: string[];
  Rejected: ScreenRejected[];
}

/** One page on the DM screen. */
export interface PageScreen {
  Number: number;
  Input: string;
  Round?: number;
  Actions: string[];
  Dice: string[];
  Refused: string[];
  Ops: string[];
  Rejected: ScreenRejected[];
  Repaired: boolean;
  FirstOps: string[];
  FirstRejected: ScreenRejected[];
  Events: string[];
  Asides: ScreenAside[];
  /** What happened at a trader's counter on the page, the events of each entry (#328). */
  Counter: string[][];
  Beat: string;
  Summary: string;
  Timings: Record<string, number>;
  Calls: ScreenCall[];
}

/** A run after the last page that left none: a failed turn, or a page torn out since. */
export interface UnwrittenScreen {
  Number: number;
  Calls: ScreenCall[];
}

/** The DM screen of a story: every page, oldest first, and the run after them that wrote nothing, if any. */
export interface StoryScreen {
  Pages: PageScreen[];
  Unwritten?: UnwrittenScreen;
}

export type ScreenEvent = { Called: ScreenCall } | { PageShown: PageScreen };

/** The DM's notebook after a page (#30): a spoiler, fetched only when the reader asks. */
export interface NotebookLine {
  Number: number;
  Notebook: unknown;
}

/** Every page on the DM screen; the plot step's questions only with `spoilers`. */
export const getScreen = (id: string, spoilers: boolean) =>
  getJson<StoryScreen>(`${storyAddress(id)}/screen${spoilers ? "?notebook=1" : ""}`);

export const getNotebooks = (id: string) =>
  getJson<NotebookLine[]>(`${storyAddress(id)}/screen/notebook`);

/** The story arc as it stands (#225, DmScreen.ArcScreen): a spoiler like the notebook. */
export interface ArcBeat {
  What: string;
  Lead: string;
  Turn: boolean;
  State: "reached" | "lost" | "open" | "not reached";
  Page?: number;
  Pushed: boolean;
  Aim: boolean;
}

export interface ArcAct {
  Number: number;
  Question: string;
  State: "done" | "in play" | "to come";
  Sketch: boolean;
  Front: { Name: string; Wants: string; Owner?: string; Steps: string[]; Filled?: number };
  Beats: ArcBeat[];
}

export interface ArcCast {
  Name: string;
  Kind: "person" | "creature" | "place" | "thing";
  Role: string;
  Wants?: string;
  Bound?: number;
  Gone: boolean;
}

export interface StoryArc {
  Throughline: string;
  Ending: string;
  Act?: number;
  Safe: boolean;
  Closing: boolean;
  Closed?: number;
  Acts: ArcAct[];
  Cast: ArcCast[];
}

/** No `Arc` for a story that has none. */
export const getArc = (id: string) => getJson<{ Arc?: StoryArc }>(`${storyAddress(id)}/screen/arc`);

/** Where the server keeps a story: every request about it begins with this. */
export const storyAddress = (id: string) => `/api/stories/${encodeURIComponent(id)}`;

/** The server's refusal, with its `status`. */
async function failure(response: Response): Promise<Error & { status: number }> {
  const body = (await response.json().catch(() => ({}))) as { error?: string };
  return Object.assign(new Error(body.error ?? response.statusText), { status: response.status });
}

const unanswered = "The storybook's server is not answering. To start it, run pwsh -File scripts/dev.ps1 up, then reload this page.";

/** What a lost connection says to the reader; the browser's own words are not for them. */
const inWords = (error: unknown) => (error instanceof TypeError ? new Error(unanswered) : error);

const request = (path: string, init?: RequestInit): Promise<Response> =>
  fetch(path, init).catch((error: unknown) => {
    throw inWords(error);
  });

async function getJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await request(path, init);
  if (!response.ok) throw await failure(response);
  return (await response.json()) as T;
}

/** What a POST of `body` sends. `signal` aborts it (and the model call it waits for). */
const posted = (body: unknown, signal?: AbortSignal): RequestInit => ({
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify(body),
  signal,
});

/** Why the rules refuse what was sent: no reasons when they do not. */
async function refusals(path: string, body: unknown): Promise<string[]> {
  const response = await request(path, posted(body));
  if (response.ok) return [];
  const said = (await response.json().catch(() => ({}))) as { reasons?: string[]; error?: string };
  return said.reasons ?? [said.error ?? response.statusText];
}

/** `Waiting`: why no page can be written yet, and what to do. None when the storyteller's model is there. */
export const getReady = () => getJson<{ Waiting?: string }>("/api/ready");

export const listStories = () => getJson<StoryHeader[]>("/api/stories");

/** A story whose files are there but do not read (#594): its folder, and why. */
export interface UnlistedStory {
  Folder: string;
  Reason: string;
}

export const listUnlisted = () => getJson<UnlistedStory[]>("/api/unlisted-stories");

/** A tale a new story can begin from. */
export interface Tale {
  Key: string;
  Title: string;
  Genre: string;
  Party: string[];
  /** The known world that it is a land of, from the player's own files (#516). None: a tale of ours. */
  World?: string;
}

export const listTales = () => getJson<Tale[]>("/api/tales");

export const getStory = (id: string) => getJson<StoryView>(storyAddress(id));

/** The last page this tab shows, as the requests that change the story send it: the server refuses them (409) when
 *  another tab has moved the story on (#324). */
export type ShownPage = Pick<Page, "Number" | "Narration">;
const shownPage = ({ Number, Narration }: ShownPage): ShownPage => ({ Number, Narration });

export const tearOut = (id: string, last: ShownPage) =>
  getJson<StoryView>(`${storyAddress(id)}/undo`, posted({ LastPage: shownPage(last) }));

/** Fork a story at a page: a new story holding pages 0..page, 201 with its header. */
export const forkStory = (id: string, page: number) =>
  getJson<StoryHeader>(`${storyAddress(id)}/fork`, posted({ Page: page }));

/** Delete a story with its pages, pictures and voices. */
export const deleteStory = (id: string) => getJson<{ Deleted: string }>(`${storyAddress(id)}/delete`, { method: "POST" });

/** Turn one SSE block ("event: X\ndata: {...}") into a typed event. Several data lines are one payload. */
function parseEvent(block: string): TurnEvent | undefined {
  const lines = block.split(/\r?\n/);
  const field = (line: string, key: string) => line.slice(key.length + 1).replace(/^ /, "");
  const name = lines.find((line) => line.startsWith("event:"))?.slice("event:".length).trim();
  const data = lines.filter((line) => line.startsWith("data:")).map((line) => field(line, "data")).join("\n");
  if (!name || !data) return undefined;
  if (name === "Screen") return { kind: "Screen", screen: JSON.parse(data) as ScreenEvent };
  const payload = (JSON.parse(data) as Record<string, object>)[name];
  switch (name) {
    case "PageReady":
      return { kind: name, page: payload as Page };
    case "PictureReady":
      return { kind: name, picture: payload as Picture };
    default:
      return { kind: name, ...payload } as TurnEvent;
  }
}

/** A POST answered with text/event-stream; calls onEvent for each event, until the stream ends. `onOpen` gets the response
 *  (for headers) as soon as it arrives, before the first event. */
async function streamPost(
  path: string,
  body: unknown,
  onEvent: (event: TurnEvent) => void,
  onOpen?: (response: Response) => void,
): Promise<void> {
  const response = await request(path, posted(body));
  if (!response.ok || !response.body) throw await failure(response);
  onOpen?.(response);
  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
  let buffer = "";
  for (;;) {
    const { value, done } = await reader.read().catch((error: unknown) => {
      throw inWords(error);
    });
    if (done) break;
    buffer += value;
    const blocks = buffer.split(/\r?\n\r?\n/);
    buffer = blocks.pop() ?? ""; // the part after the last blank line: not yet a whole event
    for (const block of blocks) {
      const event = parseEvent(block);
      if (event) onEvent(event);
    }
  }
  // The last event, if the stream closed without the blank line after it (a cut-off one is dropped).
  if (buffer.trim()) {
    const last = (() => {
      try {
        return parseEvent(buffer);
      } catch {
        return undefined;
      }
    })();
    if (last) onEvent(last);
  }
}

/** The player's answer to the DM's question about their words (#224): whom to ask to join, or nobody. */
export type Answer = { Invites?: string };

/** Take a turn after the page `last`; `answer`: the DM has asked about these words already, so their page is written; with `screen`, the
 *  stream carries the DM screen's events too; `toward`: the place that the map's button sets out for (#348). */
export const takeTurn = (
  id: string,
  last: ShownPage,
  input: string,
  answer: Answer | undefined,
  onEvent: (event: TurnEvent) => void,
  screen = false,
  toward?: string,
) =>
  streamPost(
    `${storyAddress(id)}/turns${screen ? "?screen=1" : ""}`,
    { Input: input, Answering: answer !== undefined, ...answer, Toward: toward, LastPage: shownPage(last) },
    onEvent,
  );

/** Make what a page missed because the program for it was down (#594). The reading is heard over the voice's socket. */
export const makeMissed = (id: string, page: number, what: "Picture" | "Reading", onEvent: (event: TurnEvent) => void) =>
  streamPost(`${storyAddress(id)}/missed`, { Page: page, What: what }, onEvent);

// ---------- The new-story wizard (GET /api/creation; Core.Creation holds the rules) ----------

export interface SkillChoice {
  Key: string; // the Skill case, e.g. "SleightOfHand"
  Name: string;
}

export interface ClassView {
  Key: string;
  Name: string;
  Plays: string; // what it is like to play
  HitDie: number;
  Saves: string[];
  SkillCount: number;
  Skills: SkillChoice[];
  Expertise: number;
  Suggested: Record<string, number>; // Str, Dex, Con, Int, Wis, Cha
  Kit: string[];
  GoldGp: number;
}

export interface AbilityChoice {
  Key: string; // the Ability case, e.g. "Dexterity"
  Name: string;
  Field: string; // its field in Suggested and PcChoice.Array
}

/** An art style preset (#10): every picture of a story is drawn in the one chosen in the wizard. */
export interface StyleView {
  Key: string;
  Name: string;
}

/** A story's difficulty (#154): it picks the SRD encounter budget (Gentle Low, Normal Moderate, Hard High). */
export type Difficulty = "Gentle" | "Normal" | "Hard";

export interface DifficultyView {
  Key: Difficulty;
  Name: string;
  About: string;
}

/** How long a tale the quest builder asks for (#222). */
export type StoryScale = "Short" | "Full" | "Campaign";

export interface ScaleView {
  Key: StoryScale;
  Name: string;
  About: string;
}

/** What came of one answer; no offer, and the talk goes on. */
export interface TopicReply {
  Offer?: string; // the nearest fantasy form of an answer that does not fit
}

export interface TalkAnswer {
  Topic: string;
  Words: string;
}

export interface BriefTalk {
  Answers: TalkAnswer[];
  Scale?: StoryScale;
}

/** What the players asked the tale to be; the story's arc is written from it. */
export interface QuestBrief {
  Premise: string;
  MainQuest: string;
  People: { Name: string; Nature: string; Pronouns?: Pronouns }[];
  Places: { Name: string; About: string; Safe: boolean }[];
  Scale: StoryScale;
}

export interface CreationView {
  Questions: { Topic: string; Question: string }[]; // the quest builder's, in the order they are asked
  Scales: ScaleView[];
  MaxAnswer: number;
  Classes: ClassView[];
  Pronouns: { Key: Pronouns; Name: string }[]; // no default: the player chooses (#311)
  Abilities: AbilityChoice[];
  StandardArray: number[];
  Styles: StyleView[]; // the default first
  Difficulties: DifficultyView[]; // gentlest first
  Difficulty: Difficulty; // the one the wizard starts on
  MaxParty: number;
  MaxTitle: number;
  MaxName: number;
  MaxLine: number;
}

export type Pronouns = "She" | "He" | "They" | "It";

export interface PcChoice {
  Name: string;
  Pronouns?: Pronouns; // absent until chosen, which Core refuses
  Concept: string;
  Looks: string;
  Class: string;
  Array: Record<string, number>;
  Plus2: string;
  Plus1: string;
  Skills: string[];
  Expertise: string[];
}

export interface WorldChoice {
  Title: string;
  Genre: string;
  Tone: string;
  Magic: string;
  Limits: string;
  ArtStyle: string;
  Place: string;
  PlaceDescription: string;
  PlaceLooks: string;
  Weather: string;
  StartHour: number;
  Party: PcChoice[];
}

/**
 * A world written in the wizard, with its art style preset (#10; a `StyleView` key, whose prompt replaces ArtStyle) and
 * the quest builder's brief, if there was a talk (#222), with what the reader typed in it (Said, #582). People: the library ids of those who may turn up (#331).
 */
export type Written = { World: WorldChoice; Style: string; Difficulty: Difficulty; Brief?: QuestBrief; Said?: string[]; People?: string[] };

/** What a new story begins from: one of the tales or a land that the server draws, with the player's own `Party` or the heroes
 *  who come with it (#577); or a world written in the wizard. */
export type Beginning = (({ Tale: string } | { Surprise: true }) & { Party?: PcChoice[]; Difficulty: Difficulty }) | Written;

export const getCreation = () => getJson<CreationView>("/api/creation");

/** Check a beginning without starting it: no reasons when it would begin, else every reason it is refused. */
export const checkBeginning = (beginning: Beginning) => refusals("/api/stories/check", beginning);

// ---------- The character library (#330) ----------

/** A character kept outside the stories. */
export interface LibraryCharacter {
  Id: string;
  Hero: PcChoice;
  /** How they talk, for when they are somebody the party meets. */
  Talk?: string;
  /** How they sound (#654): with it they speak for themselves in a story, as a hero too. */
  Voice?: string;
  /** Somebody to meet, never offered as a hero (#635). */
  Meet: boolean;
  /** The clip of their own voice, under /character-files (#654). */
  VoiceFile?: string;
  VoiceRecorded: boolean;
  /** "" for somebody to meet without a class of their own. */
  ClassName: string;
  /** Under /character-files, while they still look as it shows them. */
  Portrait?: string;
  /** What the rules for a new character refuse. */
  Problems: string[];
}

export interface CharacterLibrary {
  Characters: LibraryCharacter[];
  /** Files that are no character. */
  Unread: { File: string; Reason: string }[];
  /** What to read aloud to record a voice (#655). */
  VoiceScript: string;
}

export const getCharacters = () => getJson<CharacterLibrary>("/api/characters");

/** The portraits there are of these, by id, and whether another is on its way (#634). `wanted`: people to meet who are to have one. */
export const askFaces = (ids: string[], wanted: string[]) =>
  getJson<{ IsPainting: boolean; Portraits: Record<string, string> }>("/api/characters/faces", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Ids: ids, Wanted: wanted }),
  });

/** Keep a new character, or change the one with this id: no reasons when it is done, else every reason it is refused. */
export const saveCharacter = (character: { Hero: PcChoice; Talk: string; Voice?: string; Meet?: boolean; Take?: string; DropVoice?: boolean }, id?: string) =>
  refusals(id === undefined ? "/api/characters" : `/api/characters/${encodeURIComponent(id)}`, character);

/** Have the looks in the form painted, for somebody who need not be saved or whole yet: the address of the picture. `signal` calls it off. */
export const sketchCharacter = (character: { Hero: PcChoice }, signal: AbortSignal) =>
  getJson<{ File: string }>("/api/characters/sketch", posted(character, signal));

/** A take of a voice made from the words for it: `File` is where its clip is heard. */
export const makeVoice = (character: { Hero: PcChoice; Voice: string }, signal: AbortSignal) =>
  getJson<{ Id: string; File: string }>("/api/characters/voices", posted(character, signal));

/** The same from the reader's own recording, a WAV. */
export const sendVoice = (wav: ArrayBuffer, signal: AbortSignal) =>
  getJson<{ Id: string; File: string }>("/api/characters/voices/recorded", { method: "POST", headers: { "Content-Type": "audio/wav" }, body: wav, signal });

export const changeLibrary = (id: string, what: "copy" | "delete") =>
  getJson<{ Id: string }>(`/api/characters/${encodeURIComponent(id)}/${what}`, { method: "POST" });

/** Keep a hero of a story in the library, as they stand there. */
export const keepCharacter = (story: string, who: string) =>
  getJson<{ Id: string }>(`${storyAddress(story)}/characters/${encodeURIComponent(who)}/keep`, { method: "POST" });

/** A thing that has a picture of its own (#649): where, when painted, and whether one is to come. */
export interface OwnPicture {
  Id: string;
  File?: string;
  ToCome: boolean;
}

export const ownThings = (story: string) => getJson<OwnPicture[]>(`${storyAddress(story)}/things`);

/** What can be done at once with a thing in a pack (#652). */
export type ThingAct = "equip" | "putaway" | "give" | "drop";

export const handleThing = (story: string, thing: string, act: ThingAct, to?: string, count?: number) =>
  getJson<{ Done: boolean }>(`${storyAddress(story)}/things/${encodeURIComponent(thing)}/handle`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ Act: act, To: to, Count: count }),
  });

export const paintThingAgain = (story: string, thing: string) =>
  getJson<OwnPicture[]>(`${storyAddress(story)}/things/${encodeURIComponent(thing)}/paint`, { method: "POST" });

export const characterFile = (file: string, drawnFrom: string) => `/character-files/${encodeURIComponent(file)}?v=${versionOf(drawnFrom)}`;

/** A rolled world (#42): the world to fill the wizard with, and every reason Core refuses it (none when it would begin). */
export interface RolledWorld {
  World: WorldChoice;
  Reasons: string[];
}

/** Ask the world roller for a whole world and party from one line ("Surprise me"). `signal` aborts it. */
export const rollWorld = (line: string, taken: string[], signal?: AbortSignal) =>
  getJson<RolledWorld>("/api/creation/roll", posted({ Line: line, Taken: taken.length ? taken : undefined }, signal));

/** One answer of the quest builder's talk, read by the storyteller. `signal` aborts the request (and the model call). */
export const answerTopic = (topic: string, words: string, signal: AbortSignal) =>
  getJson<TopicReply>("/api/creation/brief/answer", posted({ Topic: topic, Words: words }, signal));

/** The whole talk's brief. `signal` aborts it. */
export const writeBrief = (talk: BriefTalk, signal: AbortSignal) => getJson<QuestBrief>("/api/creation/brief", posted(talk, signal));

// ---------- The quill's slash commands (#89; Core.Commands) ----------

/** One choice for an argument: the words to insert (an id where names repeat), and a note such as "proficient". */
export interface CommandChoice {
  Value: string;
  Id?: string;
  Note?: string;
}

export interface CommandArgument {
  Name: string;
  Keyword?: string; // with, on, to, for: the word before it
  Optional: boolean;
  Choices: CommandChoice[];
}

export interface CommandVerb {
  Verb: string;
  Usage: string;
  Help: string;
  /** A class power: offered for every hero who has it, by name. */
  Power?: boolean;
  Arguments: CommandArgument[];
}

export interface ActorCommands {
  Actor: string;
  Name: string;
  Verbs: CommandVerb[];
}

export interface Completions {
  Default?: string;
  Actors: ActorCommands[];
}

export const getCommands = (id: string) => getJson<Completions>(`${storyAddress(id)}/commands`);

/** Three moves for a hesitating reader (#43), made for page `Page` (the latest when asked). Never written into the story. */
export interface Suggestions {
  Page: number;
  Bold: string;
  Careful: string;
  Strange: string;
}

/** Ask for suggested moves; 409 while a turn is being written. `signal` aborts the request (and the model call). */
export const getSuggestions = (id: string, signal: AbortSignal) =>
  getJson<Suggestions>(`${storyAddress(id)}/suggestions`, { signal });

/** The DM's answer to a question between pages (#120). Never a page; no time passes; not stored. */
export interface TableAnswer {
  Page: number;
  Question: string;
  Answer: string;
  /** rules: code read the party's sheets; dm: the asker (the model, on the players' view). */
  Source: "rules" | "dm";
  /** The `/check` command a roll would need, offered as a button that fills the quill. */
  Check?: string;
  /** The check's skill, as the page names it. */
  Skill?: string;
}

/** Ask the DM; 409 while a turn is being written (for a question the model answers). `at`: the place where the reader says that
 *  the party is already (#589): code answers, and sets it. */
export const ask = (id: string, question: string, at?: string) =>
  getJson<TableAnswer>(`${storyAddress(id)}/ask`, posted({ Question: question, At: at }));

// ---------- The trade screen (#328): src/RPGGen.Server/Counter.fs. Everything is in whole gold. ----------

export interface CounterGood {
  Key: string;
  Name: string;
  Category: ItemCategory;
  Description: string;
  Picture?: string; // under /items (#649)
  Does?: string; // "1d6 slashing"
  Worn?: string; // "worn" | "in hand"
  /** How many pieces go together, how many lots of them there are, and what a lot costs or brings. */
  Lot: number;
  Lots: number;
  Quantity: number;
  Price: number;
  Barred?: string; // why it cannot be laid on the counter
}

export interface Counter {
  Page: number;
  Seen: number;
  Trader: string;
  Name: string;
  Mood: "warm" | "plain" | "cool";
  Till: number;
  Stock: CounterGood[];
  Goods: CounterGood[];
  Packs: { Id: string; Name: string; Purse: number; MayCarry: boolean; Goods: CounterGood[] }[];
  MayUndo: boolean;
}

/** Goods by their key, each with a count of lots; the gold is the party's, or below 0 the till's. */
export interface Deal {
  Receiver: string;
  Stock: Record<string, number>;
  Goods: Record<string, number>;
  Sold: Record<string, number>;
  Coin: number;
}

/** What the trader makes of the goods: `Offers` from the least gold up, each as far as the next begins. Below them all
 *  is an insult, or no offer when the trader is `Firm`. */
export interface Terms {
  Gets: number;
  Gives: number;
  Kindness: number;
  Price: number;
  Fair: number;
  Till: number;
  Purse: number;
  Firm?: string;
  Offers: { From: number; Offer: string; Roll?: number; Dice?: string }[]; // Dice: how it is rolled, when not one plain die
}

export interface CounterReply {
  Answer?: string; // none for a deal taken back
  Dice?: RollView;
  Counter: Counter;
}

const counterPost = <T>(id: string, path: string, body: object, signal?: AbortSignal) =>
  getJson<T>(`${storyAddress(id)}/counter${path}`, posted(body, signal));

const seen = ({ Trader, Page, Seen }: Counter) => ({ Trader, Page, Seen });

/** Both sides of a trader's counter; refused (409) when the party cannot trade with them now. */
export const counterLook = (id: string, trader: string) => counterPost<Counter>(id, "", { Trader: trader });
export const counterTerms = (id: string, counter: Counter, deal: Deal) =>
  counterPost<Terms>(id, "/terms", { ...seen(counter), Deal: deal });
/** Have the trader painted, who has no portrait. Answered once that is over, with whether one is there now; `signal` calls it off
 *  if it has not begun. */
export const counterPortrait = (id: string, trader: string, signal: AbortSignal) =>
  counterPost<{ Drawn: boolean }>(id, "/portrait", { Trader: trader }, signal);
/** Refused (409) when the counter is not as `counter` shows it. Answered once the page's last steps are done, which can
 *  take a while: `signal` takes the offer back until then. */
export const counterOffer = (id: string, counter: Counter, deal: Deal, signal: AbortSignal) =>
  counterPost<CounterReply>(id, "/offer", { ...seen(counter), Deal: deal }, signal);
export const counterUndo = (id: string, counter: Counter, signal: AbortSignal) =>
  counterPost<CounterReply>(id, "/undo", seen(counter), signal);

/** Would this command be refused now? Its reason, or undefined when it fits (free text always fits). */
export const checkCommand = async (id: string, input: string): Promise<string | undefined> =>
  (await refusals(`${storyAddress(id)}/commands/check`, { Input: input }))[0];

/** Start a new story; the new id is in the X-Story-Id header (given to `onOpen` before the opening's events). */
export const newStory = (beginning: Beginning, onEvent: (event: TurnEvent) => void, onOpen?: (response: Response) => void) =>
  streamPost("/api/stories", beginning, onEvent, onOpen);

/** What the player changes of a hero for the next book: their own line, and the pronouns a hero from an older story lacks (#311). */
export interface HeroLine {
  Id: string;
  Concept?: string;
  Pronouns?: Pronouns;
}

/** Begin the book after a closed one (#223): its world and party, in a new story streamed as newStory's is. */
export const beginSequel = (
  id: string,
  lines: HeroLine[],
  onEvent: (event: TurnEvent) => void,
  onOpen?: (response: Response) => void,
) => streamPost(`${storyAddress(id)}/sequel`, { Lines: lines }, onEvent, onOpen);

/** A short, stable hash of a text (FNV-1a, 32 bits, base 36). */
export function versionOf(text: string): string {
  let hash = 0x811c9dc5;
  for (let index = 0; index < text.length; index++) {
    hash ^= text.charCodeAt(index);
    hash = Math.imul(hash, 0x01000193) >>> 0;
  }
  return hash.toString(36);
}

/** A file in the story folder. `drawnFrom` (the prompt or description it was drawn from) versions the URL, so a
 *  page or portrait drawn again under the same path is never shown from the browser's cache. */
export const storyFile = (storyId: string, path: string, drawnFrom?: string) =>
  `/story-files/${encodeURIComponent(storyId)}/${path.split("/").map(encodeURIComponent).join("/")}` +
  (drawnFrom ? `?v=${versionOf(drawnFrom)}` : "");
