// The character library (#330, docs/design/character-library.md): characters kept outside the stories, to find, see, make,
// change, copy and delete. Its form is the new-story wizard's own character card; the rules are the server's.
import { changeLibrary, characterFile, askFaces, getCharacters, saveCharacter, sketchCharacter } from "./api.js";
import type { CharacterLibrary, CreationView, LibraryCharacter, PcChoice } from "./api.js";
import { button as made, el, focusUnlessMoved, svg } from "./dom.js";
import { icons } from "./icons.js";
import { found, partedList, searchField } from "./longlist.js";
import { cameo } from "./panels.js";
import { voiceMaker } from "./voice-maker.js";
import type { VoiceChoice } from "./voice-maker.js";
import { CharacterCard, enterMovesOn, field, lines, reasonsBox } from "./wizard.js";

export interface CharactersPage {
  root: HTMLElement;
  /** Read the library again, unless someone is being written. */
  load: () => void;
  /** Whoever is being written, to keep over a reload; none while no form is open, or it is as it was opened. */
  written: () => WrittenCharacter | undefined;
  /** One step back, from the form to the list as it was left; none while the list is shown. */
  back: () => (() => void) | undefined;
}

/** Someone in the form: `Id` and `Name` are of the one being changed, none for somebody new. */
export interface WrittenCharacter extends VoiceChoice {
  Id?: string;
  Name?: string;
  Hero: PcChoice;
  Talk?: string;
  Voice?: string;
  Meet?: boolean;
  /** Their portrait in the library as the form was opened, and what it was painted from. */
  Face?: Painted;
  /** The clip of their voice as the form was opened. */
  VoiceFile?: string;
}

interface Painted {
  File: string;
  Looks: string;
  Pronouns?: string;
}

/** What makes one picture differ from another: the looks, whatever their white space, and the pronouns. */
const sitting = (looks: string, pronouns?: string) => JSON.stringify([looks.trim().split(/\s+/).join(" "), pronouns ?? ""]);

/** `moved`: the form was opened or left. `kept`: someone written before a reload, put back in the form. */
export function createCharacters(offer: CreationView, moved: () => void, kept?: WrittenCharacter): CharactersPage {
  const root = el("div", { class: "wizard characters" });
  const status = el("p", { class: "wizard-hint characters-status", role: "status" });
  let writing = false;
  let written: () => WrittenCharacter | undefined = () => undefined;
  let back: (() => void) | undefined;

  const heading = (text: string) => el("h2", { class: "panel-title", tabindex: "-1" }, svg(icons.people, "panel-icon"), el("span", { text }));
  /** `whom`: said after the button's words to a screen reader, where many buttons have the same ones. */
  const button = (text: string, act: () => void, name = "plain-button", whom?: string) =>
    made({ class: name, text, "aria-label": whom && `${text} ${whom}` }, act);

  /** `said`: what was just done, told once the page is drawn again; the keyboard then starts from the heading. */
  const load = (said?: string) => {
    if (writing) return;
    void getCharacters().then(
      (library) => {
        if (writing) return;
        showLibrary(library);
        if (said === undefined) return;
        root.querySelector<HTMLElement>(".panel-title")?.focus();
        // A moment after its line is on the page: a screen reader tells what changes in it, not what it came with.
        window.setTimeout(() => (writing ? undefined : (status.textContent = said)), 150); // a form opened since has the line
      },
      (error: Error) => (writing ? undefined : root.replaceChildren(heading("The Characters"), el("p", { class: "panel-empty", text: error.message }))),
    );
  };

  root.append(heading("The Characters")); // the panel is named by it as it opens, before the library is read

  const change = (one: LibraryCharacter, what: "copy" | "delete") => {
    if (what === "delete" && !confirm(`Delete ${one.Hero.Name || one.Id} from the character library? They cannot be brought back. Stories they are in keep them.`)) return;
    // One change at a time: the library is drawn again after it, with new buttons (#361).
    const buttons = [...root.querySelectorAll("button")];
    buttons.forEach((button) => (button.disabled = true));
    void changeLibrary(one.Id, what).then(
      () => load(`${one.Hero.Name} is ${what === "copy" ? "copied" : "gone"}.`),
      (error: Error) => {
        buttons.forEach((button) => (button.disabled = false));
        status.textContent = error.message;
      },
    );
  };

  const pronounsOf = (one: LibraryCharacter) => offer.Pronouns.find((choice) => choice.Key === one.Hero.Pronouns)?.Name ?? "pronouns not chosen yet";
  const face = (one: LibraryCharacter) =>
    cameo({ Name: one.Hero.Name, Visual: one.Hero.Looks }, one.Portrait && characterFile(one.Portrait, one.Hero.Looks));
  const writingOf = (one: LibraryCharacter): WrittenCharacter => ({
    Id: one.Id,
    Name: one.Hero.Name,
    Hero: one.Hero,
    Talk: one.Talk,
    Voice: one.Voice,
    Meet: one.Meet,
    VoiceFile: one.VoiceFile,
    Face: one.Portrait ? { File: one.Portrait, Looks: one.Hero.Looks, Pronouns: one.Hero.Pronouns } : undefined,
  });
  const card = (one: LibraryCharacter) =>
    el(
      "li",
      { class: "library-character", "data-character": one.Id },
      face(one),
      el(
        "div",
        { class: "library-character-about" },
        el("h3", { class: "member-name", text: one.Hero.Name }),
        el("p", { class: "member-class", text: [one.ClassName, pronounsOf(one)].filter(Boolean).join(", ") }),
        el("p", { class: "member-concept", text: one.Hero.Concept }),
        el("p", { class: "member-description", text: one.Hero.Looks }),
        one.Talk ? el("p", { class: "member-description", text: `Talks: ${one.Talk}` }) : null,
        one.Voice ? el("p", { class: "member-description", text: `Sounds: ${one.Voice}` }) : null,
        one.Problems.length
          ? el("p", { class: "library-mend", text: `To mend before a new tale: ${one.Problems.join("; ")}.` })
          : null,
        el(
          "div",
          { class: "library-character-actions" },
          button("Edit", () => showForm(writingOf(one)), undefined, one.Hero.Name),
          button("Copy", () => change(one, "copy"), undefined, one.Hero.Name),
          button("Delete", () => change(one, "delete"), undefined, one.Hero.Name),
        ),
      ),
    );

  /** Those drawn without a portrait, and the people to meet among them who came on the screen since the painter was last asked (#635). */
  const faceless = new Map<string, LibraryCharacter>();
  let seen: string[] = [];
  let looking = 0;
  /** Each face that is painted while the page is open takes its place (#634), until none is on its way. */
  const look = (after: number) => {
    window.clearTimeout(looking);
    looking = window.setTimeout(async () => {
      if (writing || !root.isConnected || !faceless.size) return;
      const wanted = seen;
      seen = [];
      const answer = await askFaces([...faceless.keys()], wanted).catch(() => undefined);
      if (writing || !answer) return;
      for (const [id, file] of Object.entries(answer.Portraits)) {
        const one = faceless.get(id);
        if (one) root.querySelector(`[data-character="${CSS.escape(id)}"] .portrait`)?.replaceWith(face({ ...one, Portrait: file }));
        faceless.delete(id);
      }
      if (answer.IsPainting || seen.length) look(3000);
    }, after);
  };
  const onScreen = new IntersectionObserver((entries) => {
    const come = entries.filter((entry) => entry.isIntersecting).map((entry) => entry.target as HTMLElement);
    if (!come.length) return;
    come.forEach((shown) => onScreen.unobserve(shown));
    seen.push(...come.map((shown) => shown.dataset.character ?? ""));
    look(300);
  });
  const drawn = (one: LibraryCharacter) => {
    const shown = card(one);
    if (!one.Portrait) {
      faceless.set(one.Id, one);
      if (one.Meet) onScreen.observe(shown);
      else look(3000);
    }
    return shown;
  };

  /** A list under a heading that folds it away. A search opens it while it lasts. */
  const section = () => {
    const { list, more, show } = partedList({ class: "library-characters-list" }, drawn);
    const heading = el("h3", { class: "library-group" });
    const summary = el("summary", {}, heading);
    const fold = el("details", { class: "library-fold", open: true }, summary, list, more);
    let folded = false;
    summary.addEventListener("click", () => (folded = fold.open)); // as it was before the click
    const unfold = (searching: boolean) => (fold.open = searching || !folded);
    return { fold, heading, show, unfold };
  };
  const groups = [
    { title: "Heroes to play", meet: false, ...section() },
    { title: "People to meet", meet: true, ...section() },
  ];
  let all: LibraryCharacter[] = [];
  const nobody = el("p", { class: "panel-empty", text: "Nobody has those words in their name or concept." });
  const draw = () => {
    faceless.clear();
    seen = [];
    onScreen.disconnect();
    const some = found(all, search.value, (one) => [one.Hero.Name, one.Hero.Concept]);
    for (const group of groups) {
      const people = some.filter((one) => one.Meet === group.meet);
      group.heading.textContent = `${group.title} (${people.length})`;
      group.fold.hidden = people.length === 0;
      group.unfold(search.value.trim() !== "");
      group.show(people);
    }
    nobody.hidden = some.length > 0;
  };
  const search = searchField("Search by name or concept", draw);
  /** Everybody, heroes to play apart from people to meet. */
  const everybody = (characters: LibraryCharacter[]) => {
    all = characters;
    search.hidden = all.length < 2;
    if (search.hidden) search.value = "";
    draw();
    return el("div", {}, search, nobody, ...groups.map((group) => group.fold));
  };

  const showLibrary = (library: CharacterLibrary) =>
    root.replaceChildren(
      heading("The Characters"),
      el("p", {
        class: "wizard-intro",
        text: "Characters for any tale. Whoever they were before, each begins a new tale at level 1, with their class's kit and coin.",
      }),
      el("div", { class: "wizard-actions" }, button("Make a character", () => showForm(), "begin")),
      status,
      library.Characters.length
        ? everybody(library.Characters)
        : el("p", { class: "panel-empty", text: "Nobody yet. Make someone, or keep a hero from a story's Party page." }),
      library.Unread.length
        ? el(
            "div",
            { class: "library-unread" },
            el("p", { class: "wizard-errors-title", text: "Files that could not be read" }),
            el("ul", {}, ...library.Unread.map((file) => el("li", {}, el("strong", { text: file.File }), `: ${file.Reason}`))),
          )
        : "",
    );

  const showForm = (one?: WrittenCharacter, again = false) => {
    const list = again ? undefined : [...root.childNodes];
    const from = document.activeElement;
    const scrolled = root.parentElement?.scrollTop ?? 0;
    writing = true;
    status.textContent = "";
    const sheet = new CharacterCard(offer, () => undefined);
    const meet = el("input", { type: "checkbox", name: "meet" });
    meet.checked = one?.Meet === true;
    sheet.offerNoClass(meet.checked);
    if (one) sheet.fill(one.Hero);
    meet.addEventListener("change", () => sheet.offerNoClass(meet.checked));
    const talk = lines("talk", offer.MaxLine, "short sentences; calls everyone 'passenger'", one?.Talk);
    const voice = lines("voice", offer.MaxLine, "droll and camp, a silky drawl", one?.Voice);
    const refused = reasonsBox("Not yet. First:");
    const title = heading(one?.Id ? `Changing ${one.Name}` : "A New Character");
    let id = one?.Id;
    // A take does not outlast a reload; a voice to be removed does.
    const maker = voiceMaker({ words: () => voice.value, hero: () => sheet.choice(), file: one?.VoiceFile, dropped: one?.DropVoice });
    voice.addEventListener("input", maker.refresh);
    const now = (): WrittenCharacter => ({ Id: id, Name: one?.Name, Hero: sheet.choice(), Talk: talk.value, Voice: voice.value, Meet: meet.checked, ...maker.choice() });
    const opened = again ? "" : JSON.stringify(now());
    written = () => (JSON.stringify(now()) === opened ? undefined : { ...now(), Face: one?.Face, VoiceFile: one?.VoiceFile, DropVoice: maker.removing() });

    // The picture at the head of the form: the portrait as it was opened, or a sketch of the looks as they are now.
    const own = one?.Face;
    const ownKey = own && sitting(own.Looks, own.Pronouns);
    const ownPicture = own && characterFile(own.File, own.Looks);
    const picture = el("div", { class: "library-sitting-picture" });
    let shown: string | undefined;
    const show = (url: string | undefined, key: string | undefined) => {
      const { Name, Looks } = sheet.choice();
      shown = key;
      picture.replaceChildren(cameo({ Name, Visual: Looks }, url));
    };
    let painting: { key: string; stop: AbortController } | undefined;
    const callOff = () => {
      painting?.stop.abort();
      painting = undefined;
      picture.classList.remove("painting");
      status.textContent = "";
    };
    /** Paint the looks, if the picture shown is of others. Never in the way of the form: a failure is a line, and no more. */
    const paint = () => {
      const { Looks, Pronouns } = sheet.choice();
      const key = sitting(Looks, Pronouns);
      if (painting?.key === key) return;
      callOff();
      if (key === ownKey) return show(ownPicture, ownKey);
      if (key === shown || !Looks.trim() || Looks.length > offer.MaxLine) return;
      const stop = new AbortController();
      painting = { key, stop };
      picture.classList.add("painting");
      status.textContent = "Painting...";
      void sketchCharacter({ Hero: sheet.choice() }, stop.signal).then(
        (sketch) => {
          if (stop.signal.aborted) return;
          callOff();
          show(sketch.File, key);
        },
        () => {
          if (stop.signal.aborted) return;
          callOff();
          status.textContent = "No picture just now.";
        },
      );
    };
    show(ownPicture, ownKey);
    sheet.root.addEventListener("change", (event) => {
      const changed = (event.target as HTMLInputElement).name;
      if (changed === "looks" || changed === "pronouns") paint();
    });
    /** Whoever is being changed was deleted meanwhile, in another tab: they can still be kept, as somebody new. */
    const gone = async (): Promise<boolean> => {
      if (id === undefined) return false;
      const library = await getCharacters().catch(() => undefined);
      if (!library || [...library.Characters.map((other) => other.Id), ...library.Unread.map((file) => file.File.replace(/\.json$/, ""))].includes(id)) return false;
      id = undefined;
      title.querySelector("span")!.textContent = "A New Character";
      return true;
    };
    const close = () => {
      callOff();
      maker.leave();
      writing = false;
      written = () => undefined;
      back = undefined;
      moved();
    };
    /** Nothing is saved: the list is as it was, at the same place. */
    const giveUp = () => {
      close();
      if (!list) return load("");
      root.replaceChildren(...list);
      if (root.parentElement) root.parentElement.scrollTop = scrolled;
      if (from instanceof HTMLElement) from.focus({ preventScroll: true });
      look(300);
    };
    back = () => {
      if (written() && !confirm("Go back without saving? What you changed here is lost.")) return;
      giveUp();
    };
    const leaveIt = button("Leave it", giveUp, "wizard-back");
    const save = el("button", { type: "submit", class: "begin", text: "Save" });
    const form = el(
      "form",
      { novalidate: true },
      el("div", { class: "library-sitting" }, picture, el("div", { class: "library-sitting-name" }, title, status)),
      again && el("p", { class: "wizard-hint characters-again", text: "This is as you left it." }),
      el(
        "div",
        { class: "library-meet" },
        el("label", { class: "choice" }, meet, "Somebody to meet, not a hero to play"),
        el("span", { class: "wizard-hint", text: "They turn up in tales set where they live, or picked under \"Who may turn up\" in a new tale, and need no class. A hero to play may be picked too." }),
      ),
      el("ol", { class: "party-cards alone" }, sheet.root),
      field("How they talk", talk, "For when they turn up in a tale as somebody the party meets."),
      field("How they sound", voice, "With this they speak their own lines aloud, in a voice made from it. Without it the storyteller reads a hero's lines."),
      maker.root,
      refused.root,
      el("div", { class: "wizard-actions" }, leaveIt, save),
    );
    enterMovesOn(form);
    form.addEventListener("submit", (event) => {
      event.preventDefault();
      save.disabled = leaveIt.disabled = true;
      const character = { Hero: sheet.choice(), Talk: talk.value, Voice: voice.value, Meet: meet.checked, ...maker.choice() };
      void saveCharacter(character, id)
        .catch((error: Error) => [error.message])
        .then(async (reasons) => {
          const lost = reasons.length > 0 && (await gone());
          save.disabled = leaveIt.disabled = false;
          if (reasons.length) {
            focusUnlessMoved(save); // which lost the focus as it was greyed out
            return refused.show(lost ? [`saving once more, as somebody new: ${one?.Name || "the old one"} was deleted in another tab`] : reasons);
          }
          close();
          load(`${character.Hero.Name.trim()} is in the library.`);
        });
    });
    root.replaceChildren(form);
    // Looks that were changed before a reload: their sketch again.
    if (again && one && sitting(one.Hero.Looks, one.Hero.Pronouns) !== ownKey) paint();
    if (root.parentElement) root.parentElement.scrollTop = 0;
    form.querySelector<HTMLInputElement>("[name=name]")?.focus();
    moved();
  };

  if (kept) showForm(kept, true);
  /** Opened anew: a form that nobody wrote in does not stand in the way. */
  const open = () => {
    if (writing && !written()) back?.();
    load();
  };
  return { root, load: open, written: () => written(), back: () => back };
}
