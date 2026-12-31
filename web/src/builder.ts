// The quest builder (#222, docs/design/quest-builder.md): a short talk before a new story. The questions, their order
// and the scales come from Core (GET /api/creation); the page keeps the answers and sends each one to be read. The
// talk ends in a brief, which the wizard sends with the new story.
import type { BriefTalk, CreationView, QuestBrief, StoryScale, TalkAnswer, TopicReply } from "./api.js";
import { button as made, el, focusUnlessMoved, svg } from "./dom.js";
import { icons } from "./icons.js";

export interface TalkActions {
  /** Read one answer. Throws with the reason, or when `signal` stops it. */
  answer: (topic: string, words: string, signal: AbortSignal) => Promise<TopicReply>;
  /** The whole talk's brief. Throws as `answer` does. */
  write: (talk: BriefTalk, signal: AbortSignal) => Promise<QuestBrief>;
  /** Roll a world from the brief: it fills the wizard's form. */
  rollFrom: (brief: QuestBrief) => void;
}

export interface Talk {
  root: HTMLElement;
  /** The brief to begin with, if the talk left one. */
  brief: () => QuestBrief | undefined;
  /** What the reader typed in the talk that left it: a name there is theirs, any other in the brief is the storyteller's (#582). */
  said: () => string[] | undefined;
  /** Why the tale cannot begin yet: a talk with words in it that no brief holds. */
  unfinished: () => string | undefined;
}

export function createTalk(offer: CreationView, actions: TalkActions): Talk {
  let answers: TalkAnswer[] = [];
  let typed: string[] = [];
  let scale: StoryScale | undefined;
  let brief: QuestBrief | undefined;
  /** The call being waited for; leaving the talk stops it. */
  let call: AbortController | undefined;

  const said = el("ol", { class: "talk-said" });
  const now = el("div", { class: "talk-now" });
  const status = el("p", { class: "wizard-hint talk-status", role: "status" });

  const button = (text: string, act: () => void, main = false) => made({ class: main ? "surprise talk-main" : "talk-choice", text }, act);
  /** The talk's next view; what was said of the last one (a failure, perhaps) goes with it. */
  const show = (...parts: HTMLElement[]) => {
    status.textContent = "";
    now.replaceChildren(...parts);
  };
  const speech = (text: string) => el("p", { class: "talk-question", text });
  const remember = (question: string, words: string) =>
    said.append(el("li", {}, el("span", { class: "talk-asked", text: question }), " ", el("span", { class: "talk-words", text: words })));

  /** Wait for a call with every button off but the one that leaves, then take the step it gives; a failure is told, and the
   *  reader may try again or go on. A talk left meanwhile hears nothing of it. */
  const waiting = async (what: string, work: (signal: AbortSignal) => Promise<() => void>) => {
    const { signal } = (call = new AbortController());
    const controls = Array.from(now.querySelectorAll<HTMLButtonElement | HTMLTextAreaElement>("button:not(.talk-leave), textarea"));
    const held = controls.find((control) => control === document.activeElement);
    controls.forEach((control) => (control.disabled = true));
    status.textContent = what;
    try {
      const next = await work(signal);
      if (!signal.aborted) next();
    } catch (error) {
      if (signal.aborted) return;
      const why = (error as Error).message.replace(/[.\s]+$/, "");
      status.textContent = `${why.charAt(0).toUpperCase()}${why.slice(1)}. Try again, or go on without it.`;
      controls.forEach((control) => (control.disabled = false));
      if (held) focusUnlessMoved(held); // it lost the focus as it was greyed out
    }
  };

  const start = () => {
    call?.abort();
    answers = [];
    typed = [];
    scale = undefined;
    brief = undefined;
    said.replaceChildren();
    show(
      el("p", {
        class: "wizard-hint talk-intro",
        text: "The storyteller asks about the world, the quest, the people and the places. Answer what you like and leave the rest. At the end you may roll a world from it, or write your own below.",
      }),
      button("Talk it over with the storyteller", () => ask(0), true),
    );
  };

  /** Go back to before the talk, forgetting it. */
  const never = () => {
    const leave = button("Never mind the talk", start);
    leave.classList.add("talk-leave");
    return leave;
  };

  /** Ask topic `index`; after the last topic, the scale. */
  const ask = (index: number, draft = "") => {
    if (index >= offer.Questions.length) return askScale();
    const { Topic: topic, Question: question } = offer.Questions[index];
    const words = el("textarea", { class: "talk-answer", rows: 2, maxlength: offer.MaxAnswer, "aria-label": question });
    words.value = draft;

    const keep = (text: string) => {
      remember(question, text);
      answers = [...answers, { Topic: topic, Words: text }];
    };
    const leave = (next: () => void) => {
      remember(question, "(left to the storyteller)");
      next();
    };
    const onward = () => ask(index + 1);
    /** Send the words; `enough`: they are the talk's last, so the brief follows. */
    const send = (enough = false) => {
      const text = words.value.trim();
      if (!text) return enough ? finish() : words.focus();
      typed.push(text);
      const next = enough ? finish : onward;
      void waiting("The storyteller is thinking…", async (signal) => {
        const { Offer: nearest } = await actions.answer(topic, text, signal);
        return nearest ? () => offerInstead(text, nearest, next) : () => (keep(text), next());
      });
    };
    const offerInstead = (text: string, nearest: string, next: () => void) => {
      show(
        speech("My tales are of swords and spells, and that would not fit one. The nearest I can tell is this:"),
        el("p", { class: "talk-offer", text: nearest }),
        el(
          "div",
          { class: "talk-actions" },
          button("Use it", () => (keep(nearest), next()), true),
          button("Keep my words", () => (keep(text), next())),
          button("Say it another way", () => ask(index, text)),
          button("You decide", () => leave(next)),
          never(),
        ),
      );
      now.querySelector("button")?.focus();
    };

    words.addEventListener("keydown", (event) => {
      if (event.key !== "Enter" || event.shiftKey || event.isComposing) return;
      event.preventDefault();
      send();
    });
    show(
      speech(question),
      words,
      el("div", { class: "talk-actions" }, button("Answer", () => send(), true), button("You decide", () => leave(onward)), button("That is enough", () => send(true)), never()),
    );
    words.focus();
  };

  const askScale = () => {
    const choose = (key: StoryScale, name: string) => () => {
      scale = key;
      remember("How long a tale?", name);
      finish();
    };
    show(
      speech("How long a tale?"),
      ...offer.Scales.map((choice) =>
        el("div", { class: "talk-scale" }, button(choice.Name, choose(choice.Key, choice.Name)), el("span", { class: "wizard-hint", text: choice.About })),
      ),
      el("div", { class: "talk-actions" }, button("You decide", finish), never()),
    );
    now.querySelector("button")?.focus();
  };

  const finish = () => {
    if (!answers.length && !scale) {
      start();
      status.textContent = "Nothing asked for: the tale is the storyteller's own.";
      return;
    }
    show(el("div", { class: "talk-actions" }, button("Write it down", write, true), never()));
    const again = now.querySelector("button");
    if (again) focusUnlessMoved(again);
    write();
  };

  const write = () =>
    void waiting("The storyteller is writing it down…", async (signal) => {
      const made = await actions.write({ Answers: answers, Scale: scale }, signal);
      return () => {
        brief = made;
        showBrief(made);
        const [first] = now.querySelectorAll<HTMLElement>(".talk-actions button");
        if (first) focusUnlessMoved(first);
      };
    });

  const showBrief = (made: QuestBrief) => {
    const entry = (name: string, about: string) => el("li", {}, el("strong", { text: name }), ` ${about}`);
    show(
      el(
        "div",
        { class: "talk-brief" },
        el("p", { class: "talk-premise", text: made.Premise }),
        el("p", {}, el("span", { class: "wizard-label", text: "The quest " }), made.MainQuest),
        el("p", { class: "wizard-label", text: "People" }),
        el("ul", {}, ...made.People.map((person) => entry(person.Name, `${person.Nature}${person.Pronouns ? ` (${offer.Pronouns.find((choice) => choice.Key === person.Pronouns)?.Name})` : ""}`))),
        el("p", { class: "wizard-label", text: "Places" }),
        el("ul", {}, ...made.Places.map((place) => entry(place.Name, `${place.About}${place.Safe ? "" : " (dangerous)"}`))),
        el("p", { class: "wizard-hint", text: offer.Scales.find((choice) => choice.Key === made.Scale)?.Name }),
      ),
      el("div", { class: "talk-actions" }, button("Roll a world from this", () => actions.rollFrom(made), true), button("Leave it out", start), button("Talk again", () => (start(), ask(0)))),
    );
  };

  start();
  const root = el(
    "fieldset",
    { class: "wizard-section talk" },
    el("legend", {}, svg(icons.quill, "begin-icon"), "The tale you want"),
    said,
    now,
    status,
  );
  const unfinished = () => {
    const typed = now.querySelector("textarea")?.value.trim();
    const talking = answers.length > 0 || scale !== undefined || Boolean(typed) || now.querySelector(".talk-offer") !== null;
    return talking && !brief
      ? "the end of your talk with the storyteller, so that nothing you said is lost: wait for it to be written down, choose “That is enough”, or choose “Never mind the talk”"
      : undefined;
  };
  return { root, brief: () => brief, said: () => (brief ? [...typed] : undefined), unfinished };
}
