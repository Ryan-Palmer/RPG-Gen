// The trade screen (#328, docs/design/trade-screen.md): a trader's shelves on the left page, the party's packs on the
// right, and the counter below with what each side gives. The server's Core decides every price, offer and deal; this
// page lays goods on the counter, asks what the trader makes of them, and shows the answer.
import * as api from "./api.js";
import type { Counter, CounterGood, Deal, PersonView, StoryView, Terms } from "./api.js";
import { button, byId, el, signed, svg } from "./dom.js";
import { d20 } from "./icons.js";
import { itemPicture } from "./item-card.js";

/** Whose face it is: a hero, or the trader. */
type Sitter = Pick<PersonView, "Name" | "Visual" | "Portrait">;

type Look = "plain" | "glad" | "cross" | "wry";

/** Which list a thing is on: the shop's plain goods, the trader's own things, or a pack. */
type List = "Stock" | "Goods" | "Sold";

/** Something on the counter, by the lot. */
interface Laid {
  list: List;
  good: CounterGood;
  lots: number;
}

const gold = (sum: number) => (sum ? `${Math.abs(sum)} gold` : "nothing");

/** Hand-written lines, fit for any trader: for the mood they are in, the offer on the counter, and their answer. */
const says: Record<string, string> = {
  warm: "Ah, good. I hoped you would come by.",
  plain: "Everything on the shelf is for sale. Everything on the counter is mine until you pay.",
  cool: "Prices are as marked today. All of them.",
  fair: "That is the price. Shake on it, or shift the coins and see.",
  firm: "That is the price. Shake on it, or leave it.",
  poor: "I have not that much gold in the house. Take the rest in goods?",
  hopeful: "Hm. You are not far off. Give me a reason.",
  cheeky: "You have a nerve. Go on, then. Make me laugh.",
  insult: "Say that number again. Slowly.",
  generous: "Kinder than I asked? I will not stop you.",
  agreed: "Done, and done fairly. Mind the step.",
  delighted: "That is kinder than I asked. You will not find me forgetting it.",
  gaveway: "Oh, very well. But you never had that price from me.",
  unmoved: "Prettily said. The price is the price.",
  soured: "Enough. Pay what it says, or leave it where it lies.",
  insulted: "Is that a joke? I have heard it before, and it was better told.",
  undone: "As you like. Hand it back, then.",
};

/** How the offer on the counter, and the answer to one, shows in the trader's face. */
const looks: Record<string, Look> = {
  warm: "glad",
  cool: "cross",
  hopeful: "wry",
  cheeky: "cross",
  insult: "cross",
  generous: "glad",
  delighted: "glad",
  soured: "cross",
  insulted: "cross",
};

// ---------- Drawings (hand-written markup; no text from a story goes in) ----------

const hatch = `<defs><pattern id="trade-hatch" width="3" height="3" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><path d="M0 0v3" stroke="#2b1d14" stroke-width=".7"/></pattern></defs>`;
const lines = `fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"`;

/** The trader's face as they weigh the offer. */
function face(look: Look): SVGSVGElement {
  const [left, right, mouth] = {
    plain: ["M33 41q6-3 11 0", "M56 41q6-3 11 0", "M42 66q8 3 16 0"],
    glad: ["M33 38q6-4 11-1", "M56 37q6-3 11 1", "M40 63q10 10 20 0"],
    cross: ["M33 39q6 0 11 4", "M56 43q6-4 11-4", "M42 68q8-5 16 0"],
    wry: ["M33 42q6-2 11 1", "M56 36q6-4 11 0", "M42 67q9 1 16-3"],
  }[look];
  return svg(`<svg viewBox="0 0 100 124" ${lines}>${hatch}
  <path d="M8 124c2-24 16-34 33-37h18c17 3 31 13 33 37" fill="url(#trade-hatch)"/><path d="M40 86l10 14 10-14M34 90l12 24M66 90 54 114" fill="#f3e6c5"/>
  <g class="head"><path d="M27 46c-3-26 12-36 23-36s26 10 23 36c0 0 4 14-3 22M30 68c-7-8-3-22-3-22" fill="#efe0ba"/>
  <path d="M30 44c0 26 8 40 20 40s20-14 20-40c0-14-9-22-20-22s-20 8-20 22Z" fill="#fbf1d8"/>
  <path d="M27 40c4-14 14-15 25-14 9 0 17 2 21 14 3-20-7-31-23-31S24 20 27 40Z" fill="url(#trade-hatch)"/><path d="M24 31c5-20 14-25 26-25s21 5 26 25c-15-8-37-8-52 0Z" fill="#f8efd6"/><path d="M31 23c12-5 26-5 38 0" stroke-width="1"/>
  <path d="${left}" stroke-width="2"/><path d="${right}" stroke-width="2"/>
  <path d="M34 47q5-4 9 0q-5 3-9 0M57 47q5-4 9 0q-5 3-9 0" stroke-width="1.1"/><circle cx="38.7" cy="46.9" r="1.7" fill="currentColor"/><circle cx="61.5" cy="46.9" r="1.7" fill="currentColor"/>
  <path d="M50 46c-1 5-4 9-3 11 1 1 4 1 6 0" stroke-width="1.2"/><path d="${mouth}" stroke-width="1.8"/><path d="M46 76q4 2 8 0" stroke-width=".7"/></g>
  <path d="M60 92l7 5M66 97a7 7 0 1 0 9 9 7 7 0 0 0-9-9Z" stroke-width="1.2" fill="#f3e6c5"/></svg>`);
}

const busts = [
  `<path d="M12 124c2-24 14-33 30-36h16c16 3 28 12 30 36" fill="url(#trade-hatch)"/><path d="M22 92C16 40 30 12 50 12s34 28 28 80c-8-6-13-8-20-8H42c-7 0-12 2-20 8Z" fill="url(#trade-hatch)"/><path d="M32 50c0 22 8 34 18 34s18-12 18-34c0-13-7-21-18-21s-18 8-18 21Z" fill="#fbf1d8"/><path d="M38 50h7M55 50h7M50 50c-2 6-3 9 0 9M44 70q6 3 12 0"/>`,
  `<path d="M5 124c2-28 17-38 35-41h20c18 3 33 13 35 41" fill="url(#trade-hatch)"/><path d="M29 48c0 24 8 37 21 37s21-13 21-37c0-14-8-24-21-24S29 34 29 48Z" fill="#fbf1d8"/><path d="M28 50c-3-22 6-32 22-32s25 10 22 32c-4-10-8-14-22-14s-18 4-22 14Z" fill="url(#trade-hatch)"/><path d="M33 64c3 20 9 25 17 25s14-5 17-25c-6 6-11 6-17 6s-11 0-17-6Z" fill="url(#trade-hatch)"/><path d="M36 50h8M56 50h8M50 50v9"/>`,
];
const bust = (index: number) => svg(`<svg viewBox="0 0 100 124" ${lines}>${hatch}${busts[index % busts.length]}</svg>`);

/** A pile of coins that grows with the sum. */
function heap(sum: number): SVGSVGElement {
  const coins = Math.min(12, Math.ceil(Math.sqrt(sum) * 1.3));
  const drawn = Array.from(
    { length: coins },
    (_, coin) => `<ellipse cx="${9 + Math.floor(coin / 4) * 15}" cy="${21 - (coin % 4) * 4.5}" rx="7.5" ry="3.5" fill="#f0c95c"/>`,
  );
  return svg(`<svg viewBox="0 0 ${Math.ceil(coins / 4) * 15 + 3} 26" stroke="#7c5716">${drawn.join("")}</svg>`);
}

const pan = (x: number) =>
  `<g class="pan"><path d="M${x} 24 ${x - 21} 62M${x} 24 ${x + 21} 62" stroke-width="1"/><path d="M${x - 25} 62h50c-3 11-13 14-25 14s-22-3-25-14Z" fill="url(#trade-brass)"/></g>`;
const scalesMarkup = `<svg class="scales" viewBox="0 0 220 104" fill="none" stroke="#f0cf80" stroke-width="2" stroke-linecap="round"><defs><linearGradient id="trade-brass" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#f3d58c"/><stop offset="1" stop-color="#8a621d"/></linearGradient></defs>
  <path d="M110 22v66M84 98c4-8 14-10 26-10s22 2 26 10Z" fill="url(#trade-brass)" stroke-width="3"/>${pan(36)}${pan(184)}<g class="beam"><path d="M36 24q37-9 74-2 37-7 74 2" stroke-width="3.5"/><circle cx="36" cy="24" r="2.5" fill="#f0cf80"/><circle cx="184" cy="24" r="2.5" fill="#f0cf80"/></g><circle cx="110" cy="20" r="6" fill="url(#trade-brass)"/></svg>`;

// ---------- The screen ----------

export class TradeScreen {
  private readonly root = byId("trade");
  private readonly scales = svg(scalesMarkup);
  private counter?: Counter;
  /** What the trader makes of the goods on the counter; none while that is asked. */
  private terms?: Terms;
  private laid: Laid[] = [];
  /** Whose pack is shown, and who carries what is bought. */
  private hero = "";
  private receiver = "";
  /** The sum was typed, not suggested: only then can it be an insult. */
  private typed = false;
  /** From the party, or below 0 from the till. */
  private coin = 0;
  private look: Look = "plain";
  private speech = "";
  /** Why the server refused: in the verdict's place until the next change. */
  private refusal = "";
  private dice?: api.RollView;
  /** On a phone one page shows at a time. */
  private side: "shop" | "packs" = "shop";
  private dealt = false;
  /** An offer or an undo is with the server: leaving takes it back. */
  private sent?: AbortController;
  /** The trader is being painted, or waits for it. */
  private sitting?: AbortController;
  /** What a screen reader is told of each change: it stays on the page while the rest is drawn anew. */
  private readonly teller = el("p", { class: "visually-hidden", role: "status" });
  /** The button that lost the focus when it was greyed out. */
  private held?: string;
  /** The story's portraits by their address: kept while the rest is drawn anew, so that no face flickers. */
  private readonly portraits = new Map<string, HTMLImageElement>();
  /** Counts the questions asked, so an answer to an older one is dropped. */
  private asked = 0;

  /** `story`: the one on show. `closed`: the screen went; `dealt` when an offer was made (the story on show is behind),
   *  `refusal` when the trader cannot be traded with any more. `painted`: this story has a new portrait. */
  constructor(
    private readonly story: () => StoryView | undefined,
    private readonly closed: (dealt: boolean, refusal?: string) => void,
    private readonly painted: (storyId: string) => void,
  ) {}

  get visible(): boolean {
    return !this.root.hidden;
  }

  /** `wanted`: the reader still waits for it, once the counter is here. */
  async open(trader: string, wanted: () => boolean): Promise<void> {
    const ask = ++this.asked;
    const counter = await api.counterLook(this.id, trader);
    if (ask !== this.asked || this.visible || !wanted()) return;
    this.dealt = false;
    this.refusal = "";
    this.dice = undefined;
    this.side = "shop";
    this.hero = counter.Packs[0].Id;
    this.receiver = "";
    this.settle(counter);
    this.speech = says[counter.Mood];
    this.root.hidden = false;
    this.draw();
    this.root.scrollTop = 0;
    this.root.focus();
    void this.paintKeeper();
  }

  /** A trader without a portrait is painted while the reader looks round, once nothing else is drawn or written. Their drawing
   *  stays when that cannot be. */
  private async paintKeeper(): Promise<void> {
    const story = this.story();
    const trader = this.counter?.Trader;
    if (!story?.Draws || !trader || story.People.find((person) => person.Id === trader)?.Portrait) return;
    const sitting = (this.sitting = new AbortController());
    const { Drawn } = await api.counterPortrait(story.Header.Id, trader, sitting.signal).catch(() => ({ Drawn: false }));
    if (Drawn) this.painted(story.Header.Id);
  }

  close(refusal?: string): void {
    if (this.sent) {
      this.sent.abort();
      this.sent = undefined;
      this.dealt = true; // it may have been struck as the reader left: look again
    }
    this.sitting?.abort();
    this.asked++;
    this.root.hidden = true;
    this.root.replaceChildren();
    this.closed(this.dealt, refusal);
  }

  private get id(): string {
    return this.story()?.Header.Id ?? "";
  }

  /** The counter as it is now, with nothing on it. */
  private settle(counter: Counter): void {
    this.counter = counter;
    this.laid = [];
    this.terms = undefined;
    this.coin = 0;
    this.look = looks[counter.Mood] ?? "plain";
    // Whoever carried last carries on, if they still can.
    const carriers = counter.Packs.filter((pack) => pack.MayCarry);
    if (!carriers.some((pack) => pack.Id === this.receiver)) this.receiver = carriers[0]?.Id ?? "";
  }

  // ---------- What is on the counter ----------

  private deal(): Deal {
    const of = (list: List) =>
      Object.fromEntries(this.laid.filter((laid) => laid.list === list).map((laid) => [laid.good.Key, laid.lots]));
    return { Receiver: this.receiver, Stock: of("Stock"), Goods: of("Goods"), Sold: of("Sold"), Coin: this.coin };
  }

  private lotsLaid(list: List, good: CounterGood): number {
    return this.laid.find((laid) => laid.list === list && laid.good.Key === good.Key)?.lots ?? 0;
  }

  /** Lay a lot on the counter, or take one back (`by` -1). */
  private move(list: List, good: CounterGood, by: number): void {
    if (this.sent) return;
    const lots = Math.max(0, Math.min(good.Lots, this.lotsLaid(list, good) + by));
    const same = (laid: Laid) => laid.list === list && laid.good.Key === good.Key;
    this.laid = this.laid.some(same)
      ? this.laid.map((laid) => (same(laid) ? { ...laid, lots } : laid)).filter((laid) => laid.lots > 0)
      : [...this.laid, { list, good, lots }];
    void this.weigh();
  }

  /** Ask what the trader makes of the goods. The gold goes to the fair sum, or to all the party has. */
  private async weigh(): Promise<void> {
    const ask = ++this.asked;
    this.terms = undefined;
    this.dice = undefined;
    this.refusal = "";
    this.coin = 0;
    this.draw();
    if (!this.laid.length || !this.counter) return;
    try {
      const terms = await api.counterTerms(this.id, this.counter, this.deal());
      if (ask !== this.asked) return;
      this.terms = terms;
      this.change(terms.Fair);
      if (terms.Fair !== terms.Price) this.speech = says.poor;
      this.draw();
    } catch (error) {
      if (ask === this.asked) await this.refused(error as Error);
    }
  }

  /** The server refused: say why, on the counter as it is now. What was laid stays unless something has changed. */
  private async refused(error: Error): Promise<void> {
    const ask = ++this.asked;
    try {
      const counter = await api.counterLook(this.id, this.counter?.Trader ?? "");
      if (ask !== this.asked) return;
      if (JSON.stringify(counter) !== JSON.stringify(this.counter)) {
        this.dealt = true;
        this.settle(counter);
      }
      this.refusal = error.message;
      if (this.counter) this.speech = says[this.counter.Mood]; // what was said last was of another offer
      this.draw();
    } catch (gone) {
      if (ask !== this.asked) return;
      this.dealt = true;
      this.close((gone as Error).message);
    }
  }

  /** What the offer is to the trader: the band the gold falls in, or below them all an insult, or no offer at all. */
  private band(terms: Terms): { Offer: string; Roll?: number; Dice?: string } {
    const insult = !terms.Firm && this.typed;
    return [...terms.Offers].reverse().find((offer) => this.coin >= offer.From) ?? { Offer: insult ? "insult" : "firm" };
  }

  /** Another sum of gold: the face and the words follow it. */
  private change(coin: number, typed = false): void {
    if (!this.terms || !this.counter || this.sent) return;
    this.coin = Math.max(-this.terms.Till, Math.min(this.terms.Purse, coin));
    this.refusal = "";
    this.dice = undefined;
    this.typed = typed;
    const { Offer } = this.band(this.terms);
    this.look = looks[Offer] ?? looks[this.counter.Mood] ?? "plain";
    this.speech = (this.terms.Firm && Offer === "fair" ? says.firm : says[Offer]) ?? says.fair;
    this.paint(typed);
  }

  /** How far the slider goes, in gold, to each side of the fair sum. */
  private reach(terms: Terms): { low: number; high: number } {
    const generous = terms.Offers.find((offer) => offer.Offer === "generous");
    return {
      low: Math.max(0, terms.Fair - terms.Offers[0].From),
      high: Math.max(0, Math.min(generous?.From ?? terms.Fair, terms.Purse) - terms.Fair),
    };
  }

  /** Send an offer or an undo, once, and show what came of it. */
  private async send(request: (counter: Counter, signal: AbortSignal) => Promise<api.CounterReply>): Promise<void> {
    if (this.sent || !this.counter) return;
    const sent = (this.sent = new AbortController());
    // The page may still be drying (its picture, its reading, the DM's notes), or the DM may be answering a question: the deal waits, and the trader says so.
    const slow = window.setTimeout(() => this.paint(), 400);
    try {
      const reply = await request(this.counter, sent.signal);
      if (sent.signal.aborted) return;
      window.clearTimeout(slow);
      const answer = reply.Answer ?? "undone";
      this.dealt = true;
      // After a no the goods stay, for the price asked.
      const kept = ["unmoved", "soured", "insulted"].includes(answer) ? this.laid : [];
      this.settle(reply.Counter);
      if (kept.length) {
        this.laid = kept;
        this.terms = await api.counterTerms(this.id, reply.Counter, this.deal());
        if (sent.signal.aborted) return;
        this.coin = Math.min(this.terms.Fair, this.terms.Purse);
        this.typed = false;
      }
      this.refusal = "";
      this.dice = reply.Dice;
      this.speech = says[answer];
      this.look = looks[answer] ?? this.look;
      this.sent = undefined;
      this.draw();
    } catch (error) {
      if (sent.signal.aborted) return;
      this.sent = undefined;
      await this.refused(error as Error);
    } finally {
      window.clearTimeout(slow);
    }
  }

  // ---------- Drawing ----------

  /** Put somebody's newest portrait in their frame, as the Party and People pages show it. Until it is here, or when they
   *  have none, their drawing. */
  private sit(frame: HTMLElement, sitter: Sitter | undefined, drawing: () => SVGSVGElement): void {
    const url = sitter?.Portrait && api.storyFile(this.id, sitter.Portrait, `${sitter.Name}: ${sitter.Visual}`);
    frame.dataset.portrait = url ?? "";
    if (!url) return void frame.replaceChildren(drawing());
    const image = this.portraits.get(url) ?? el("img", { class: "portrait-image", src: url, alt: "" });
    this.portraits.set(url, image);
    if (image.complete && image.naturalWidth) {
      if (frame.firstChild !== image) frame.replaceChildren(image);
      return;
    }
    if (!(frame.firstChild instanceof HTMLImageElement)) frame.replaceChildren(drawing());
    image.onload = () => frame.dataset.portrait === url && frame.replaceChildren(image); // not once a newer one is wanted
    image.onerror = () => this.portraits.delete(url); // the drawing stays, and it is asked for again
  }

  /** The faces at the counter; again when the story has new portraits (a picture was drawn while the screen was open). */
  faces(): void {
    const { counter } = this;
    const story = this.story();
    if (!this.visible || !counter || !story) return;
    const frames = this.root.querySelectorAll<HTMLElement>(".hero .cameo");
    counter.Packs.forEach((pack, index) => this.sit(frames[index], story.Party.find((member) => member.Id === pack.Id), () => bust(index)));
    this.keeper();
  }

  /** The trader's own face. A drawn one follows the offer. */
  private keeper(): void {
    const frame = this.root.querySelector<HTMLElement>('[data-part="cameo"]');
    if (frame) this.sit(frame, this.story()?.People.find((person) => person.Id === this.counter?.Trader), () => face(this.look));
  }

  private card(list: List, good: CounterGood): HTMLElement {
    const laid = this.lotsLaid(list, good);
    const left = good.Quantity - laid * good.Lot;
    const all = laid === good.Lots && !good.Barred;
    const price = `${good.Lot > 1 ? `${good.Lot} for ` : ""}${gold(good.Price)}`;
    const own = list === "Goods" && good.Description !== "";
    return el(
      "li",
      {},
      button(
        {
          class: `good ${good.Category}${own ? " fine" : ""}${all ? " gone" : ""}`,
          "data-focus": `${list}/${good.Key}`,
          disabled: !!good.Barred || all,
          title: good.Description,
          "aria-label": `${good.Name}, ${left} left, ${good.Barred ?? price}. Lay on the counter`,
        },
        () => this.move(list, good, 1),
        good.Quantity > 1 && el("span", { class: "many", text: `×${left}` }),
        good.Worn && el("span", { class: "worn", text: good.Worn }),
        itemPicture(good, good.Key),
        el("span", { text: good.Name }),
        good.Does && el("span", { class: "does", text: good.Does }),
        good.Barred ? el("span", { class: "why", text: good.Barred }) : el("span", { class: "price", text: price }),
      ),
    );
  }

  /** What one side has laid down, each thing with a click to take a lot of it back. */
  private chips(ours: boolean): HTMLElement[] {
    return this.laid
      .filter((laid) => (laid.list === "Sold") === ours)
      .map(({ list, good, lots }) =>
        button(
          { class: "chip", "data-focus": `back/${list}/${good.Key}`, "aria-label": `Take back ${good.Lot > 1 ? good.Lot : "one"} ${good.Name}` },
          () => this.move(list, good, -1),
          itemPicture(good, good.Key),
          `${lots * good.Lot > 1 ? `${lots * good.Lot} × ` : ""}${good.Name} `,
          el("i", { text: "×" }),
        ),
      );
  }

  /** The gold on one tray: a pile, and the sum, which can be typed over. */
  private pile(side: 1 | -1, label: string): HTMLElement[] {
    const sum = this.coin * side;
    if (sum <= 0) return [];
    const field = el("input", { type: "number", inputmode: "numeric", min: "0", step: "1", value: sum, "aria-label": label });
    const pile = el("label", { class: "pile" }, heap(sum), field, "gold");
    // The field stays while it is typed in, and the button says at once what a click on it would do.
    field.addEventListener("input", () => {
      this.change(side * Math.max(0, Math.round(Number(field.value) || 0)), true);
      pile.firstChild?.replaceWith(heap(Math.abs(this.coin)));
    });
    field.addEventListener("change", () => (field.value = String(Math.abs(this.coin))));
    return [pile];
  }

  private verdict(terms: Terms, offer: string): string {
    const short = terms.Fair - this.coin;
    // The gold comes to the party: over and under are the other way about.
    const [under, over, friend] = terms.Fair < 0 ? ["more than the trader offers", "less than the trader offers", "more"] : ["under the price", "over the price", "off"];
    if (short > 0 && this.coin === terms.Purse) return `You have only ${terms.Purse} gold, and the price is ${gold(terms.Fair)}`;
    if (short > 0) return `${gold(short)} ${under}: ${{ hopeful: "hopeful", cheeky: "cheeky", firm: terms.Firm }[offer] ?? "an insult"}`;
    if (short < 0) return `${gold(short)} ${over}${offer === "generous" ? ": generous" : ""}`;
    if (terms.Fair !== terms.Price) return `The till holds only ${terms.Till} gold. Fair is ${gold(terms.Price)}`;
    if (terms.Kindness) return `Fair, with ${gold(terms.Kindness)} ${friend} for a friend`;
    return this.coin ? "A fair price" : "Fair as it is: no gold needed";
  }

  private offerWords(terms: Terms, band: { Offer: string; Roll?: number; Dice?: string }): string {
    if (band.Roll !== undefined) return `Ask: roll ${band.Roll} or more${band.Dice ? ` ${band.Dice}` : ""}`;
    if (band.Offer === "insult") return "Say it anyway";
    if (band.Offer === "firm") return this.coin === terms.Purse ? "Not enough gold" : terms.Fair < 0 ? "Too much" : "Not enough";
    return this.coin === terms.Fair && terms.Fair !== terms.Price ? (terms.Fair ? `Take ${gold(terms.Fair)}` : "Take no gold") : "Shake on it";
  }

  /** What depends on the gold: the trays, the scales, the verdict, the face and the button. Drawn alone while the slider
   *  moves, so the finger keeps its hold. */
  private paint(keepTrays = false): void {
    const { counter, terms } = this;
    if (!counter) return;
    const held = document.activeElement?.getAttribute("data-focus");
    const part = (name: string) => this.root.querySelector(`[data-part="${name}"]`) as HTMLElement;
    const empty = !this.laid.length;
    const band = terms && this.band(terms);
    const short = terms ? terms.Fair - this.coin : 0;

    const verdict = part("verdict");
    verdict.textContent = this.sent ? "The ink is still wet: the deal waits for it to dry" : this.refusal || (terms && band ? this.verdict(terms, band.Offer) : empty ? "Nothing on the scales yet" : "…");
    verdict.className = `verdict ${this.refusal || short > 0 ? "short" : short < 0 ? "over" : ""}`;
    const offer = part("offer") as HTMLButtonElement;
    offer.textContent = this.sent ? "Waiting…" : terms && band ? this.offerWords(terms, band) : empty ? "Pick something" : this.refusal ? "No deal" : "…";
    offer.disabled = !!this.sent || !band || band.Offer === "firm";

    const fill = (name: string, things: HTMLElement[], hint: string) =>
      keepTrays || part(name).replaceChildren(...(things.length ? things : [el("span", { class: "hint", text: hint })]));
    fill("get", [...this.pile(-1, "Gold you get"), ...this.chips(false)], "Pick from the shelves");
    fill("give", [...this.pile(1, "Gold you give"), ...this.chips(true)], "Pick from your packs");
    const worth = (sum: number) => (sum > 0 ? `worth ${gold(sum)}` : "");
    part("gets").textContent = terms ? worth(terms.Gets + Math.max(0, -this.coin)) : "";
    part("gives").textContent = terms ? worth(terms.Gives + Math.max(0, this.coin)) : "";

    const heavier = terms ? ((this.coin - terms.Price) / Math.max(1, terms.Gets, terms.Gives)) * 55 : 0;
    const tilt = Math.max(-13, Math.min(13, heavier));
    const drop = Math.sin((tilt * Math.PI) / 180) * 74;
    this.scales.querySelectorAll<SVGGElement>(".pan").forEach((pan, index) => (pan.style.transform = `translateY(${index ? drop : -drop}px)`));
    this.scales.querySelectorAll<SVGGElement>(".beam").forEach((beam) => (beam.style.transform = `rotate(${tilt}deg)`));

    const reach = terms ? this.reach(terms) : { low: 0, high: 0 };
    const by = short > 0 ? reach.low : reach.high;
    const slider = part("slider") as HTMLInputElement;
    slider.value = String(short && by ? Math.max(-100, Math.min(100, Math.round((-short / by) * 100))) : 0);
    slider.disabled = !reach.low && !reach.high;
    slider.setAttribute("aria-valuetext", verdict.textContent);
    // The slider tells its own words as it moves; nothing is told while the trader thinks.
    const told = this.sent || this.refusal ? verdict.textContent : `${this.speech} ${verdict.textContent}`;
    if ((terms || empty || this.sent || this.refusal) && document.activeElement !== slider) this.teller.textContent = told;
    part("haggle").classList.toggle("fixed", !!terms && !reach.low);
    part("bar").textContent = terms?.Firm ?? "the till holds no more";

    this.root.dataset.look = this.look;
    this.keeper();
    part("mood").textContent =
      this.look === "wry"
        ? "listening"
        : this.look === "cross" && counter.Mood !== "cool"
          ? "not amused"
          : { warm: "thinks well of you", plain: "civil, and counting", cool: "cool: marked prices only" }[counter.Mood];
    this.root.querySelectorAll(".speech").forEach((speech) => (speech.textContent = `“${this.speech}”`));
    part("after").replaceChildren(...this.after(counter));
    // A button greyed out or drawn anew while the trader thinks: the screen has the focus until it can have it again (#480).
    const now = document.activeElement;
    if (held && (now === document.body || (now as HTMLButtonElement | null)?.disabled)) {
      this.held = held;
      this.root.focus({ preventScroll: true });
    }
  }

  /** Between the two buttons: the die that was cast, and the last deal's undo. */
  private after(counter: Counter): HTMLElement[] {
    const dice = this.dice;
    return [
      ...(dice
        ? [
            el("span", { class: `cast ${dice.Outcome}` }, svg(d20), el("span", { text: String(dice.Kept) })),
            el("span", { class: "sum" }, `${dice.Kept} ${signed(dice.Modifier).replace(/^(.)/, "$1 ")} = ${dice.Total}`, el("br"), `against ${dice.Against.replace("DC ", "")}`),
          ]
        : []),
      ...(counter.MayUndo && !this.laid.length
        ? [
            button(
              { class: "act undo", "data-focus": "undo", "aria-label": "Undo the last deal" },
              () => void this.send((counter, signal) => api.counterUndo(this.id, counter, signal)),
              dice ? "Undo" : "Undo the last deal",
            ),
          ]
        : []),
    ];
  }

  private slider(): HTMLElement {
    const slider = el("input", { type: "range", min: "-100", max: "100", step: "1", "data-part": "slider", "data-focus": "slider", "aria-label": "Your offer, from cheeky to generous" });
    slider.addEventListener("input", () => {
      if (!this.terms) return;
      const { low, high } = this.reach(this.terms);
      const at = Number(slider.value);
      this.change(this.terms.Fair + Math.round((at / 100) * (at < 0 ? low : high)));
    });
    // An arrow key moves the offer by one gold, however long the slider is.
    slider.addEventListener("keydown", (event) => {
      const by = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1 }[event.key];
      if (!by || !this.terms) return;
      event.preventDefault();
      const { low, high } = this.reach(this.terms);
      this.change(Math.max(this.terms.Fair - low, Math.min(this.terms.Fair + high, this.coin + by)));
    });
    return slider;
  }

  private shelves(counter: Counter, description: string | undefined): HTMLElement {
    return el(
      "section",
      { id: "trade-shop", class: "sheet left", "aria-label": `${counter.Name}'s shelves` },
      el(
        "div",
        { class: "keeper" },
        el("div", { class: "cameo", "data-part": "cameo" }),
        el(
          "div",
          {},
          el("h2", { class: "name", text: counter.Name }),
          el("p", { class: "calling", text: description }),
          el("span", { class: "mood", "data-part": "mood" }),
        ),
        el("p", { class: "holds" }, "in the till", el("b", { text: gold(counter.Till) })),
      ),
      el("p", { class: "speech" }),
      el("p", { class: "shelf-name", text: "On the shelves" }),
      el(
        "ul",
        { class: "goods" },
        ...counter.Goods.map((good) => this.card("Goods", good)),
        ...counter.Stock.map((good) => this.card("Stock", good)),
      ),
      el("p", { class: "about", text: this.laid.findLast((laid) => laid.good.Description)?.good.Description || "Lay a thing in a double frame on the counter to read about it." }),
    );
  }

  private packs(counter: Counter): HTMLElement {
    const shown = counter.Packs.find((pack) => pack.Id === this.hero) ?? counter.Packs[0];
    return el(
      "section",
      { id: "trade-packs", class: "sheet right", "aria-label": "Your packs" },
      el(
        "div",
        { class: "keeper" },
        el(
          "div",
          { class: counter.Packs.length > 3 ? "heroes many" : "heroes", role: "group", "aria-label": "Whose pack" },
          ...counter.Packs.map((pack) =>
            button(
              { class: "hero", title: pack.Name, "aria-pressed": String(pack === shown), "data-focus": `hero/${pack.Id}` },
              () => {
                this.hero = pack.Id;
                this.draw();
              },
              el("div", { class: "cameo" }),
              el("span", { text: pack.Name }),
            ),
          ),
        ),
        el("p", { class: "holds" }, "in your purses", el("b", { text: gold(counter.Packs.reduce((sum, pack) => sum + pack.Purse, 0)) })),
      ),
      el("p", { class: "shelf-name", text: `In ${shown.Name}'s pack` }),
      el("ul", { class: "goods" }, ...shown.Goods.map((good) => this.card("Sold", good))),
      el("p", { class: "about", text: "Gear sells for half its price, but never under 1 gold; treasure for all of its worth." }),
    );
  }

  /** Who carries what the party gets, whoever's pack is in view: nothing to choose for one hero, and a list for more
   *  than three, so that it stays on one line. */
  private carriers(counter: Counter): HTMLElement | null {
    const able = counter.Packs.filter((pack) => pack.MayCarry);
    const label = "Who carries what you get";
    if (able.length < 2) return null;
    if (able.length > 3) {
      const list = el("select", { "aria-label": label, "data-focus": "to" }, ...able.map((pack) => el("option", { value: pack.Id, text: pack.Name })));
      list.value = this.receiver;
      list.addEventListener("change", () => (this.receiver = list.value));
      return el("span", { class: "to" }, list);
    }
    const names = able.map((pack) =>
      button(
        { "aria-pressed": String(pack.Id === this.receiver), "data-focus": `to/${pack.Id}` },
        () => {
          this.receiver = pack.Id;
          this.draw();
        },
        pack.Name,
      ),
    );
    return el("span", { class: "to", role: "group", "aria-label": label }, ...names);
  }

  private bench(counter: Counter): HTMLElement {
    return el(
      "section",
      { class: "counter", "aria-label": "The counter" },
      el("p", { class: "speech" }),
      el(
        "div",
        { class: "half" },
        el("h3", {}, el("span", { class: "which", text: "You get" }), this.carriers(counter), el("b", { "data-part": "gets" })),
        el("div", { class: "tray", "data-part": "get" }),
      ),
      el("div", { class: "middle" }, this.scales, el("p", { class: "verdict", "data-part": "verdict" })),
      el("div", { class: "half" }, el("h3", {}, "You give", el("b", { "data-part": "gives" })), el("div", { class: "tray", "data-part": "give" })),
      el(
        "div",
        { class: "haggle", "data-part": "haggle" },
        this.slider(),
        el(
          "div",
          { class: "marks", "aria-hidden": "true" },
          el("span", { class: "bar", "data-part": "bar" }),
          ...["Cheeky", "Hopeful", "Fair", "", "Generous"].map((text) => el("span", { text })),
        ),
      ),
      button({ class: "act leave", "data-focus": "leave" }, () => this.close(), "Leave", el("span", { class: "long", text: " the counter" })),
      el("div", { class: "after", "data-part": "after" }),
      button({ class: "act offer", "data-part": "offer", "data-focus": "offer" }, () => void this.send((counter, signal) => api.counterOffer(this.id, counter, this.deal(), signal))),
    );
  }

  private draw(): void {
    const { counter } = this;
    const story = this.story();
    if (!counter || !story) return;
    const held = document.activeElement?.getAttribute("data-focus") ?? (document.activeElement === this.root ? this.held : undefined);
    this.held = undefined;
    const scrolled = Array.from(this.root.querySelectorAll(".goods"), (goods) => goods.scrollTop);
    const tab = (side: "shop" | "packs", text: string) =>
      button(
        { role: "tab", "aria-selected": String(this.side === side), "aria-controls": `trade-${side}`, "data-focus": `tab/${side}` },
        () => {
          this.side = side;
          this.draw();
        },
        text,
      );
    const place = story.Map.Places.find((place) => place.Here)?.Name;
    if (this.teller.parentElement !== this.root) this.root.replaceChildren(this.teller);
    Array.from(this.root.children).forEach((part) => part !== this.teller && part.remove());
    this.root.append(
      el("header", { class: "mast" }, el("p", { text: story.Header.Title }), el("p", { text: [story.Clock, place].filter(Boolean).join(" · ") })),
      el(
        "div",
        { class: "shop-book", "data-side": this.side },
        el("div", { class: "binding", "aria-hidden": "true" }),
        el("div", { class: "tabs", role: "tablist" }, tab("shop", "The shelves"), tab("packs", "Your packs")),
        el("div", { class: "sheets" }, this.shelves(counter, story.People.find((person) => person.Id === counter.Trader)?.Description), this.packs(counter)),
        this.bench(counter),
      ),
    );
    this.root.querySelectorAll(".goods").forEach((goods, index) => (goods.scrollTop = scrolled[index] ?? 0));
    // Laid out as they were, so that they swing from there.
    this.scales.getBoundingClientRect();
    this.paint();
    this.faces();
    if (!held) return;
    // The control that had the focus; one that is gone or greyed out hands it to the screen.
    const again = this.root.querySelector<HTMLButtonElement>(`[data-focus="${CSS.escape(held)}"]`);
    (again && !again.disabled ? again : this.root).focus({ preventScroll: true });
  }
}

/** A line that is a purchase or a sale and nothing else: "I buy a rope", "Mira and Bram want to trade with Hesper". */
const plainDeal =
  /^(?:[\p{L}'-]+(?:\s+and\s+[\p{L}'-]+)?\s+)?(?:(?:(?:want|wish|decide|offer|ask|try|go)(?:s|es)?|would like)\s+to\s+)?(?:buy|sell|purchase|trade|barter|haggle)s?\b[^,.;:?!"“”\n]*[.!]?$/iu;
/** What makes it more than a deal at the counter: a second act, or what no shelf holds ("buy time", "trade blows"). */
const moreThanDeal =
  /\b(?:and|then|but|while|before|after|so|if|not|nor|never|back|drinks?|round|ale|beer|cider|wine|meal|supper|time|out|story|stories|tales?|blows|places|words|looks?|glances|insults|jokes|secrets?|information|news|favou?rs?|souls?|lies?|passage|rooms?|beds?)\b/i;

/** The shopkeeper whose counter these words ask for, when that is sure: one alone is here, or the words name them, and nobody else. */
export function counterFor(words: string, shopkeepers: { id: string; name: string }[]): string | undefined {
  const deal = plainDeal.test(words) ? words.slice(words.search(/\b(?:buy|sell|purchase|trade|barter|haggle)/i)) : "";
  if (!deal || moreThanDeal.test(deal)) return undefined;
  const others = [...deal.matchAll(/\b(?:to|from|with|for)\s+(\p{Lu}[\p{L}'-]*)/gu)].map((found) => found[1]!);
  const meant = shopkeepers.filter(({ name }) => others.every((other) => name.split(/\s+/).includes(other)));
  return meant.length === 1 ? meant[0]!.id : undefined;
}

/** Under the latest page: who here trades, each with a button. */
export const traderHere = (person: PersonView, open: () => void): HTMLElement =>
  el(
    "div",
    { class: "trader-here", "data-trader": person.Id },
    el("p", {}, el("b", { text: person.Name }), " keeps a shop."),
    button({ class: "seal-button" }, open, "Trade"),
  );
