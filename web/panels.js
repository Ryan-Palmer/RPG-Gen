import { storyFile } from "./api.js";
import { button, coin, el, roman, signed, svg } from "./dom.js";
import { bust, icons } from "./icons.js";
import { hideItemCard, itemButton, itemPicture } from "./item-card.js";
import { bindLink } from "./bind.js";
import { mapPanel } from "./map.js";
/** What each page of the library is called, on the page and on the button that goes back to it. */
export const libraryTitles = {
    library: "The Library",
    tales: "A New Tale",
    "ready-made": "Adventures",
    lands: "Famous Places",
    shelves: "Saved Stories",
};
export const isLibraryPage = (name) => name !== undefined && name in libraryTitles;
const title = (text, icon) => el("h2", { class: "panel-title" }, svg(icon, "panel-icon"), el("span", { text }));
const empty = (text) => el("p", { class: "panel-empty", text });
/** A list or grid of cards, or the words that say there are none. */
const cards = (tag, name, all, none) => (all.length ? el(tag, { class: name }, ...all) : empty(none));
// ---------- Party ----------
function hpBar(character) {
    const share = character.HpMax > 0 ? Math.max(0, Math.min(1, character.Hp / character.HpMax)) : 0;
    const level = share > 0.6 ? "hale" : share > 0.25 ? "hurt" : "grave";
    return el("div", {
        class: `hp ${level}`,
        role: "meter",
        "aria-label": "Hit points",
        "aria-valuemin": 0,
        "aria-valuemax": character.HpMax,
        "aria-valuenow": character.Hp,
    }, svg(icons.heart, "hp-icon"), el("div", { class: "hp-track" }, el("div", { class: "hp-fill", style: `width:${(share * 100).toFixed(1)}%` })), el("span", { class: "hp-text" }, `${character.Hp} / ${character.HpMax}`, character.HpTemp > 0 ? el("span", { class: "hp-temp", text: ` +${character.HpTemp}` }) : null));
}
function tags(character) {
    const items = [
        ...(character.Life !== "alive" ? [el("li", { class: `tag life-${character.Life}`, text: character.Life === "down" ? "Down" : "Dead" })] : []),
        ...character.Conditions.map((condition) => el("li", { class: "tag condition", text: condition })),
        ...(character.Exhaustion > 0 ? [el("li", { class: "tag exhaustion", text: `Exhaustion ${character.Exhaustion}` })] : []),
    ];
    return items.length ? el("ul", { class: "tags", "aria-label": "Conditions" }, ...items) : null;
}
function abilities(character) {
    return el("ul", { class: "abilities" }, ...character.Abilities.map((ability) => el("li", { class: ability.Save ? "ability save" : "ability", title: `${ability.Name}${ability.Save ? " (saving throws proficient)" : ""}` }, el("span", { class: "ability-key", text: ability.Key }), el("span", { class: "ability-modifier", text: signed(ability.Modifier) }), el("span", { class: "ability-score", text: String(ability.Score) }), ability.Save ? el("span", { class: "visually-hidden", text: ", saving throws proficient" }) : null)));
}
/** The thing that is being dragged to somebody else, and who has it. */
let dragged;
const canTake = (member) => member.Life === "alive" && !member.Animal;
/** What the reader can do with a thing of this member's (#652). */
function actsOn(item, holder, view, actions) {
    if (view.Ended || holder.Life !== "alive" || holder.Animal)
        return [];
    if (view.Fighting)
        return "In a fight, say in the quill what to do with it.";
    const wearable = item.Category === "weapon" || item.Category === "armor" || item.Category === "shield";
    const act = (text, name, to) => ({ text, run: () => actions.handle(item.Id, name, to) });
    // Given or dropped: as many as the card says.
    const some = (text, name, to) => ({ text, counted: true, run: (count) => actions.handle(item.Id, name, to, count) });
    return [
        ...(item.Equipped ? [act("Put away", "putaway")] : wearable ? [act("Equip", "equip")] : []),
        ...(item.Equipped ? [] : view.Party.filter((other) => other.Id !== holder.Id && canTake(other)).map((other) => some(`Give to ${other.Name}`, "give", other.Id))),
        { text: "Use\u2026", run: () => actions.begin(`${holder.Name} uses the ${item.Name} `) },
        { ...some("Drop", "drop"), sure: "Leave it here?" },
    ];
}
function itemCard(item, holder, view, actions) {
    const label = item.Category === "weapon" ? "In hand" : item.Category === "shield" ? "Borne" : "Worn";
    const acts = actsOn(item, holder, view, actions);
    const made = itemButton(item, `item category-${item.Category}${item.Equipped ? " equipped" : ""}`, item.Worth === undefined ? undefined : coin(item.Worth), acts, el("span", { class: "item-icon" }, itemPicture(item, item.Id)), el("span", { class: "item-name", text: item.Name }), item.Quantity > 1 ? el("span", { class: "item-quantity", text: `×${item.Quantity}` }) : null, item.Equipped ? el("span", { class: "item-equipped", text: label }) : null, item.Worth !== undefined ? el("span", { class: "item-value", text: coin(item.Worth) }) : null, item.Inside ? el("span", { class: "item-inside", text: `in ${item.Inside}` }) : null);
    if (typeof acts !== "string" && acts.length > 0 && !item.Equipped) {
        made.draggable = true;
        made.addEventListener("dragstart", (event) => {
            hideItemCard();
            dragged = { thing: item.Id, from: holder.Id };
            event.dataTransfer?.setData("text/plain", item.Name);
        });
        made.addEventListener("dragend", () => (dragged = undefined));
    }
    return el("li", {}, made);
}
function inventory(character, view, actions) {
    const items = (equipped, none) => cards("ul", "items", character.Items.filter((item) => item.Equipped === equipped).map((item) => itemCard(item, character, view, actions)), none);
    if (character.Animal)
        return el("section", { class: "inventory", "aria-label": `What ${character.Name} carries` }, el("h4", { text: "Carries" }), items(false, "It carries nothing."));
    return el("section", { class: "inventory", "aria-label": `${character.Name}'s pack` }, el("div", { class: "inventory-head" }, el("h4", { text: "Worn and wielded" }), el("span", { class: "purse", title: "Coin" }, svg(icons.coin, "purse-icon"), coin(character.Purse))), items(true, "Nothing in hand."), el("h4", { text: "In the pack" }), items(false, "The pack is empty."));
}
/** What is left of a power's uses: a mark for each, and the number; a long row of marks is the number alone. */
const usesLeft = ({ Left, Of }) => el("span", { class: Left ? "uses" : "uses spent" }, Of <= 6 ? el("span", { class: "uses-marks", "aria-hidden": "true", text: "\u25cf".repeat(Left) + "\u25cb".repeat(Of - Left) }) : null, `${Left} of ${Of} left`);
const powerRow = (power) => el("li", { class: "power" }, el("b", { class: "power-name", text: power.Name }), power.Uses ? usesLeft(power.Uses) : null, el("span", { class: "power-told", text: [power.Told, power.Back].filter(Boolean).join(" ") }));
/** What the hero can do (#595): features with the uses left, then spells by level with the slots left. */
function powers({ Name, Powers: { Spells, Features } }) {
    const back = Spells.find((level) => level.Slots)?.Slots?.Back;
    return [
        ...(Features.length
            ? [el("section", { class: "powers", "aria-label": `${Name}'s features` }, el("h4", { text: "Features" }), el("ul", {}, ...Features.map(powerRow)))]
            : []),
        ...(Spells.length
            ? [
                el("section", { class: "powers", "aria-label": `${Name}'s spells` }, el("h4", { text: "Spells" }), el("p", { class: "powers-note", text: `The story tells the effect of most spells that name no dice, number or saving throw.${back ? ` A spell above a cantrip spends a slot, unless its line says otherwise. ${back}` : ""} Most lasting spells need their caster's mind: a second one ends the first.` }), ...Spells.flatMap(({ Title, Slots, Spells }) => [
                    el("h5", {}, el("span", { text: Title }), Slots?.Uses ? el("span", { class: "slots" }, `${Slots.Name} `, usesLeft(Slots.Uses)) : null),
                    el("ul", {}, ...Spells.map(powerRow)),
                ])),
            ]
            : []),
    ];
}
/** The drawn portrait in an oval cameo (head and shoulders), or the engraved bust and initial until it is drawn. */
const portrait = (character, storyId) => cameo(character, character.Portrait && storyFile(storyId, character.Portrait, `${character.Name}: ${character.Visual}`));
export function cameo(character, url) {
    if (!url)
        return el("div", { class: "portrait", title: character.Visual }, svg(bust), el("span", { class: "portrait-initial", text: bare(character.Name).slice(0, 1).toUpperCase() }));
    return el("a", { class: "portrait drawn", href: url, target: "_blank", rel: "noopener", title: `${character.Name}: ${character.Visual}` }, el("img", { class: "portrait-image", src: url, alt: `Portrait of ${character.Name}` }));
}
/** How the character looked before (#44): their earlier portraits, oldest first, as small cameos. */
function likenesses(character, storyId) {
    const earlier = character.EarlierPortraits ?? [];
    if (!earlier.length)
        return null;
    return el("div", { class: "likenesses" }, el("span", { class: "likenesses-label", text: earlier.length === 1 ? "Earlier likeness" : "Earlier likenesses" }), el("ul", { class: "likenesses-list" }, ...earlier.map((path) => el("li", { class: "likeness" }, portrait({ Name: character.Name, Visual: character.Visual, Portrait: path }, storyId)))));
}
/** The heroes kept from this page, as they were: the card is drawn anew when a picture or a note comes, and says so still. */
const keptHeroes = new Set();
/** Keep this hero for other stories (#330). */
function keepButton(character, storyId, actions) {
    if (!character.ClassName)
        return null;
    const hero = JSON.stringify([storyId, { ...character, Portrait: undefined, EarlierPortraits: undefined }]); // a new portrait does not undo it
    const words = "Keep in the character library";
    if (!keptHeroes.has(hero) && actions.isKept(character.Name))
        return null;
    // Not `disabled`, which would drop the keyboard's place (#480).
    const rest = (resting) => keep.setAttribute("aria-disabled", String(resting));
    const keep = button({ class: "plain-button quiet member-keep", text: words, "aria-label": `${words}: ${character.Name}` }, () => {
        if (keep.getAttribute("aria-disabled") === "true")
            return;
        rest(true);
        void actions.keep(character.Id).then(() => {
            keptHeroes.add(hero);
            isKept();
        }, () => rest(false));
    });
    const isKept = () => {
        keep.textContent = "Kept in the character library";
        keep.removeAttribute("aria-label");
    };
    if (keptHeroes.has(hero)) {
        rest(true);
        isKept();
    }
    return keep;
}
/** A name or a look without its article: "the gaunt man", "a gaunt man". */
const bare = (words) => words.replace(/^(an?|the) /i, "");
/** A member takes what is dragged onto their card from somebody else's (#652). */
function takesDragged(card, member, actions) {
    const wanted = () => dragged !== undefined && dragged.from !== member.Id && canTake(member);
    card.addEventListener("dragover", (event) => {
        if (!wanted())
            return;
        event.preventDefault();
        card.classList.add("receiving");
    });
    card.addEventListener("dragleave", (event) => {
        if (!(event.relatedTarget instanceof Node && card.contains(event.relatedTarget)))
            card.classList.remove("receiving");
    });
    card.addEventListener("drop", (event) => {
        card.classList.remove("receiving");
        if (!wanted() || !dragged)
            return;
        event.preventDefault();
        actions.handle(dragged.thing, "give", member.Id);
        dragged = undefined;
    });
    return card;
}
function memberCard(character, view, actions) {
    const storyId = view.Header.Id;
    const animal = character.Animal;
    const classLine = animal
        ? `Animal companion (${animal.Kind})`
        : [character.ClassName, character.ClassName ? `level ${character.Level}` : "", character.Pronouns].filter(Boolean).join(", ");
    const card = el("article", { class: `member life-${character.Life}`, "data-id": character.Id }, el("div", { class: "member-head" }, portrait(character, storyId), el("div", { class: "member-names" }, el("h3", { class: "member-name", text: character.Name }), classLine ? el("p", { class: "member-class", text: classLine }) : null, character.Joined ? el("p", { class: "member-joined", text: `${animal ? "Joined" : "Companion, joined"} ${character.Joined}` }) : null, animal || character.Concept ? el("p", { class: "member-concept", text: animal ? animal.Attack : character.Concept }) : null, el("p", { class: "member-description", text: character.Description })), el("div", { class: "armor-class", title: "Armour Class" }, svg(icons.armorClass), el("span", { class: "armor-class-number", text: String(character.ArmorClass) }), el("span", { class: "armor-class-label", text: "AC" }))), likenesses(character, storyId), hpBar(character), tags(character), character.Spells.length ? el("ul", { class: "spells-on", "aria-label": "Spells at work" }, ...character.Spells.map((line) => el("li", { text: line }))) : null, abilities(character), character.Skills.length
        ? el("p", { class: "skills" }, el("span", { class: "skills-label", text: "Skilled in " }), ...character.Skills.flatMap((skill, index) => [
            index > 0 ? ", " : "",
            el("span", { class: skill.Expertise ? "skill expertise" : "skill", text: `${skill.Name} ${signed(skill.Bonus)}` }),
        ]))
        : null, ...powers(character), inventory(character, view, actions), keepButton(character, storyId, actions));
    return takesDragged(card, character, actions);
}
function party(view, actions) {
    return [
        title("The Party", icons.people),
        el("p", { class: "panel-sub", text: ["As the tale stands now", view.Clock, view.Weather].filter(Boolean).join(" · ") }),
        cards("div", "members", view.Party.map((character) => memberCard(character, view, actions)), "No one has joined the tale yet."),
    ];
}
// ---------- Quests, journal ----------
function questCard(quest) {
    const [mark, word] = quest.Status === "completed" ? [icons.check, "Fulfilled"] : quest.Status === "failed" ? [icons.cross, "Failed"] : [icons.quill, "Under way"];
    return el("li", { class: `quest status-${quest.Status}` }, el("span", { class: "quest-seal", title: word }, svg(mark)), el("div", { class: "quest-body" }, el("h3", { class: "quest-title" }, quest.Title, el("span", { class: "quest-status", text: word })), el("p", { class: "quest-goal", text: quest.Goal }), quest.Outcome ? el("p", { class: "quest-outcome", text: quest.Outcome }) : null, quest.Notes.length ? el("ul", { class: "quest-notes" }, ...quest.Notes.map((note) => el("li", { text: note }))) : null));
}
/** "the opening", "page 7", "the opening to page 6", "pages 7 to 12" (as the bound book's contents). */
function pagesNamed(first, last) {
    if (first === last)
        return first === 0 ? "the opening" : `page ${first}`;
    return first === 0 ? `the opening to page ${last}` : `pages ${first} to ${last}`;
}
/** The Journal's contents page (#39): each chapter, its title and pages; a click opens its first page. */
function contents(chapters, current, actions) {
    if (!chapters.length)
        return null;
    return el("nav", { class: "contents", "aria-label": "Contents" }, el("h3", { class: "contents-title", text: "Contents" }), el("ol", { class: "contents-list" }, ...chapters.map((chapter) => el("li", { class: current >= chapter.First && current <= chapter.Last ? "contents-chapter current" : "contents-chapter" }, button({ class: "contents-button", "data-page": chapter.First, "data-chapter": chapter.Number }, () => actions.goToPage(chapter.First), el("span", { class: "contents-number", text: `Chapter ${roman(chapter.Number)}` }), el("span", { class: "contents-name", text: chapter.Title }), el("span", { class: "contents-pages", text: pagesNamed(chapter.First, chapter.Last) }))))));
}
function journal(view, actions, current) {
    const chapters = view.Chapters ?? [];
    return [
        title("The Journal", icons.book),
        bindLink(view.Header.Id),
        contents(chapters, current, actions),
        el("ol", { class: "journal" }, ...view.Journal.flatMap((entry) => {
            const chapter = chapters.find((chapter) => chapter.First === entry.Number);
            const head = chapter
                ? el("li", { class: "journal-chapter", "data-chapter": chapter.Number }, el("span", { class: "journal-chapter-number", text: `Chapter ${roman(chapter.Number)}` }), el("span", { class: "journal-chapter-name", text: chapter.Title }))
                : null;
            const line = el("li", { class: entry.Number === current ? "entry current" : "entry" }, button({ class: "entry-button", "data-page": entry.Number }, () => actions.goToPage(entry.Number), el("span", { class: "entry-number", text: entry.Number === 0 ? "Opening" : `Page ${entry.Number}` }), entry.Input ? el("span", { class: "entry-input", text: entry.Input }) : null, el("span", { class: "entry-summary", text: entry.Summary || (entry.Number === 0 ? "The tale begins." : "") })), button({ class: "entry-fork", "data-fork": entry.Number, text: "Tell it another way from here", "aria-label": `Tell it another way from here: ${pagesNamed(entry.Number, entry.Number)}` }, () => actions.fork(entry.Number)), 
            // Asked at the table on this page (#120): kept with it, torn out with it.
            entry.Asides?.length
                ? el("ul", { class: "entry-asides", "aria-label": "Asked at the table" }, ...entry.Asides.map((aside) => el("li", { class: "entry-aside" }, el("span", { class: "entry-aside-question", text: aside.Question }), el("span", { class: "entry-aside-answer", text: aside.Answer }))))
                : null, entry.Deals.length ? el("ul", { class: "entry-asides", "aria-label": "Bought and sold" }, ...entry.Deals.map((deal) => el("li", { text: deal.Line }))) : null);
            // The chronicle entry written after this page (#29): what happened on its pages, in short.
            const brief = entry.Chronicle
                ? el("li", { class: "journal-chronicle", "data-through": entry.Chronicle.Through }, el("span", { class: "journal-chronicle-heading", text: `In brief: ${pagesNamed(entry.Chronicle.From, entry.Chronicle.Through)}` }), el("p", { class: "journal-chronicle-text", text: entry.Chronicle.Text }))
                : null;
            return [head, line, brief].filter((node) => node !== null);
        })),
    ].filter((node) => node !== null);
}
// ---------- Gallery ----------
const openPage = (number) => (number === 0 ? "Open the opening page" : `Open page ${number}`);
/** One plate in the gallery: the picture, or the shot it will show on an empty plate; a click opens its page. */
function galleryPlate(page, view, actions) {
    const opening = page.Number === 0;
    const picture = page.Image
        ? el("img", {
            class: "gallery-image",
            src: storyFile(view.Header.Id, page.Image, page.ImagePrompt),
            alt: page.Shot?.Shot ?? (opening ? `Frontispiece: ${view.Header.Title}` : `Plate ${roman(page.Number)}`),
            loading: "lazy",
        })
        : el("span", { class: "gallery-empty" }, el("span", { class: "gallery-shot", text: page.Shot?.Shot ?? (opening ? view.Header.Title : "No shot was set down for this plate.") }), view.PlateToCome && page === view.Pages.at(-1) ? el("span", { class: "gallery-note", text: "Plate to be drawn" }) : null);
    const open = button({ class: "gallery-button", "data-page": page.Number, title: openPage(page.Number) }, () => actions.goToPage(page.Number), el("span", { class: "gallery-frame" }, picture), el("span", { class: "gallery-caption" }, el("span", { class: "gallery-number", text: opening ? "Frontispiece" : `Plate ${roman(page.Number)} · page ${page.Number}` }), el("span", { class: "gallery-action", text: opening ? view.Header.Title : (view.Journal.find((entry) => entry.Number === page.Number)?.Input ?? page.Input) })));
    return el("li", { class: page.Image ? "gallery-plate drawn" : "gallery-plate", "data-number": page.Number }, open);
}
/** Every plate of the story in one view, then the party's portraits. */
function gallery(view, actions) {
    const drawn = view.Pages.filter((page) => page.Image).length;
    const count = view.Pages.length;
    return [
        title("The Gallery", icons.frame),
        el("p", { class: "panel-sub", text: `${drawn} of ${count} ${count === 1 ? "plate" : "plates"} engraved` }),
        el("ol", { class: "gallery" }, ...view.Pages.map((page) => galleryPlate(page, view, actions))),
        el("h3", { class: "gallery-heading", text: "The party" }),
        cards("ul", "gallery-party", view.Party.map((character) => el("li", { class: "gallery-sitter", "data-id": character.Id }, portrait(character, view.Header.Id), el("span", { class: "gallery-sitter-name", text: character.Name }))), "No one has joined the tale yet."),
    ];
}
// ---------- Bestiary ----------
const fates = {
    slain: "Slain",
    dead: "Dead",
    fallen: "Fallen",
    fled: "Fled",
    went: "Went away",
    here: "Here",
    bound: "Bound",
    waiting: "Waiting for the party",
    parted: "Elsewhere",
};
/** A page reference that opens the page. */
const pageLink = (number, actions, text = number === 0 ? "opening" : `p. ${number}`) => button({ class: "page-link", "data-page": number, title: openPage(number), text }, () => actions.goToPage(number));
/** Ask someone here to join the party (#224): how, and by whom. Greyed with the reason while they cannot be asked. */
function askToJoin(person, view, actions) {
    if (!person.Ask)
        return null;
    const barred = person.Ask.Barred;
    // A stray may not be known for an animal yet: food is offered for anyone, and only an animal minds it.
    const [verb, asks, ways] = person.Ask.Animal
        ? ["Win over", "tries with", ["Animal Handling", "Food"]]
        : ["Ask to join", "asks with", ["Persuasion", "Deception", "Intimidation", "Food"]];
    const choice = (label, options) => el("select", { "aria-label": label, disabled: barred !== undefined }, ...options.map((option) => el("option", { value: option, text: option === "Food" && !person.Ask?.Animal ? "Food (for an animal)" : option })));
    const how = choice("How to ask", ways);
    const by = choice("Who asks", view.Party.filter((member) => member.Life === "alive" && !member.Animal).map((member) => member.Name));
    const ask = el("button", { type: "submit", disabled: barred !== undefined, "aria-label": `${verb}: ${person.Name}` }, verb);
    // Two people of one name are told apart by id (#341).
    const who = view.People.some((other) => other.Id !== person.Id && other.Name === person.Name) ? person.Id : person.Name;
    const form = el("form", { class: "person-ask" }, by, el("span", { text: asks }), how, ask, barred ? el("p", { class: "person-barred", text: barred }) : null);
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        actions.command(`/recruit ${who} with ${how.value.toLowerCase()} by ${by.value}`);
    });
    return form;
}
function personCard(person, view, actions) {
    const storyId = view.Header.Id;
    const mood = person.Befriended ? "Befriended" : person.Attitude.charAt(0).toUpperCase() + person.Attitude.slice(1);
    const fate = fates[person.Fate] ?? person.Fate;
    const fatePage = person.FatePage;
    return el("article", { class: `person fate-${person.Fate} attitude-${person.Attitude}${person.Befriended ? " befriended" : ""}`, "data-id": person.Id }, el("div", { class: "person-head" }, portrait(person, storyId), el("div", { class: "person-names" }, el("h3", { class: "person-name", text: person.Name }), person.Pronouns ? el("p", { class: "member-class", text: person.Pronouns }) : null, el("ul", { class: "tags", "aria-label": "Attitude and fate" }, el("li", { class: "tag attitude", text: mood }), el("li", { class: "tag fate", title: fatePage !== undefined ? `On page ${fatePage}` : "" }, fate, fatePage !== undefined ? ` · p. ${fatePage}` : "")), 
    // Somebody without a name is called by their look: said once.
    bare(person.Name) === bare(person.Description) ? null : el("p", { class: "person-description", text: person.Description }))), el("p", { class: "person-met" }, "Met ", pageLink(person.Met, actions, person.Met === 0 ? "at the opening" : `on page ${person.Met}`), person.MetAt ? ` at ${person.MetAt}` : "", person.LastSeen !== person.Met
        ? el("span", {}, "; last seen ", pageLink(person.LastSeen, actions, `on page ${person.LastSeen}`), person.LastSeenAt && person.LastSeenAt !== person.MetAt ? ` at ${person.LastSeenAt}` : "")
        : null, "."), person.Notes.length > 1
        ? el("ol", { class: "person-notes", "aria-label": "What the party saw" }, ...person.Notes.slice(1).map((note) => el("li", {}, pageLink(note.Page, actions), el("span", { class: "person-note", text: note.Text }))))
        : null, view.Ended ? null : askToJoin(person, view, actions));
}
function bestiary(view, actions) {
    return [
        title("The Bestiary", icons.eye),
        el("p", { class: "panel-sub", text: "Every soul and creature the party has met, as last seen" }),
        cards("div", "people", view.People.map((person) => personCard(person, view, actions)), "The party has met no one yet."),
    ];
}
// ---------- Library ----------
/** "And" between the last two names: "Mira and Bram", "Ysolde, Fenn and Tam". */
const names = (list) => (list.length < 2 ? list.join("") : `${list.slice(0, -1).join(", ")} and ${list[list.length - 1]}`);
/** A card among the tales: what it is, and the button that begins it. Its heroes are asked about after it (#577). */
const taleCard = (own, name, genre, begin) => el("li", { class: own ? "tale own-tale" : "tale" }, el("h4", { class: "tale-title", text: name }), el("p", { class: "tale-genre", text: genre }), begin);
/** The land that the server draws: nobody of it is named before the book opens. */
const aSurprise = { Title: "A tale you do not know yet", Party: "The two who come with the land" };
/** The story a volume stands beside: the one it was forked from, or the book it goes on from (#223). */
const besideOf = (story) => story.Parent?.Story ?? story.Follows?.Story;
/** The shelf's order: each fork and next book right after its parent (and that one's own), the rest as given. One whose
 *  parent is not on the shelf stands where it is. */
export function underParents(stories) {
    const ids = new Set(stories.map((story) => story.Id));
    const forksOf = (id) => stories.filter((story) => besideOf(story) === id);
    const withForks = (story, seen) => seen.has(story.Id) ? [] : [story, ...forksOf(story.Id).flatMap((fork) => withForks(fork, new Set([...seen, story.Id])))];
    return stories.filter((story) => !ids.has(besideOf(story) ?? "")).flatMap((story) => withForks(story, new Set()));
}
/** A volume's book (#38): its spine, and its cover, drawn by FLUX when it has one, over a tooled-leather design that
 *  shows when it has none (no ComfyUI, not drawn yet, or the picture fails to load). */
function tome(story) {
    const cover = el("span", { class: "cover" }, el("span", { class: "cover-label" }, el("span", { class: "volume-title", text: story.Title })));
    if (story.Cover) {
        const image = el("img", { class: "cover-image", src: storyFile(story.Id, story.Cover), alt: "", loading: "lazy" });
        image.addEventListener("error", () => {
            image.remove();
            cover.closest(".volume")?.classList.remove("has-cover");
        });
        cover.prepend(image);
    }
    return el("span", { class: "tome" }, el("span", { class: "spine", "aria-hidden": "true" }, el("span", { class: "spine-title", text: story.Title })), cover);
}
/** The saved stories, and those that cannot be opened. */
function shelves({ stories, unlisted }, currentId, actions) {
    const shelf = cards("ul", "shelf", underParents(stories).map((story) => {
        const beside = stories.find((other) => other.Id === besideOf(story));
        const volume = button({
            class: `volume${story.Id === currentId ? " current" : ""}${beside && story.Parent ? " fork" : ""}${story.Cover ? " has-cover" : ""}`,
            "data-story": story.Id,
        }, () => actions.openStory(story.Id), tome(story), beside
            ? el("span", {
                class: "volume-parent",
                text: story.Parent ? `Another telling of ${beside.Title}, from ${story.Parent.Page ? `page ${story.Parent.Page}` : "the opening"}` : `Goes on from ${beside.Title}`,
            })
            : null, el("span", { class: "volume-date", text: new Date(story.Created).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" }) }));
        return el("li", {}, volume, story.MayFollow ? button({ class: "plain-button volume-next", "data-next": story.Id, text: "Begin the next book" }, () => actions.sequel(story.Id)) : null, button({ class: "plain-button quiet volume-delete", "data-delete": story.Id, text: "Delete", "aria-label": `Delete ${story.Title}` }, () => actions.deleteStory(story.Id, story.Title)));
    }), "The shelves are bare.");
    return [
        title(libraryTitles.shelves, icons.book),
        shelf,
        ...(unlisted.length
            ? [
                el("div", { class: "library-unread", "data-unlisted": "" }, el("p", { class: "wizard-errors-title", text: "Stories that cannot be opened" }), el("ul", {}, ...unlisted.map((story) => el("li", {}, el("strong", { text: story.Folder }), `: ${story.Reason}.`)))),
            ]
            : []),
    ];
}
const count = (number, one, many) => `${number} ${number === 1 ? one : many}`;
/** A page of the library: its front leads to the others, so that none is a long scroll. */
function library(page, saved, tales, currentId, actions) {
    const quill = () => svg(icons.quill, "begin-icon");
    /** A card that leads to another page. */
    const door = (to, name, about, words) => taleCard(false, name, about, button({ class: "begin", "data-to": to }, () => actions.turnTo(to), words));
    const readyMade = (tale) => taleCard(false, tale.Title, tale.Genre, button({ class: "begin", "data-tale": tale.Key, "aria-label": `Begin this tale: ${tale.Title}` }, () => actions.newStory({ Tale: tale.Key, Title: tale.Title, Party: names(tale.Party) }), quill(), "Begin this tale"));
    // The lands of the player's own files (#516), picked by name; without files there is no such page.
    const [famous, others] = [tales.filter((tale) => tale.World), tales.filter((tale) => !tale.World)];
    switch (page) {
        case "shelves":
            return shelves(saved, currentId, actions);
        case "ready-made":
            return [title(libraryTitles[page], icons.book), el("ul", { class: "tales" }, ...others.map(readyMade))];
        case "lands":
            return [title(libraryTitles[page], icons.book), el("ul", { class: "tales famous-lands" }, ...famous.map(readyMade))];
        case "tales":
            return [
                title(libraryTitles[page], icons.quill),
                // First and alone: a world and party of the reader's own (the wizard).
                el("ul", { class: "tales" }, taleCard(true, "A tale of your own", "Your world, your place, your party of one to four.", button({ class: "begin", "data-own": "" }, () => actions.writeOwn(), quill(), "Write your own"))),
                el("h3", { class: "library-heading", text: "Or one that is ready" }),
                el("ul", { class: "tales" }, others.length ? door("ready-made", "By adventure", `${count(others.length, "story", "stories")} with a beginning of ${others.length === 1 ? "its" : "their"} own.`, "See the adventures") : null, famous.length ? door("lands", "By place", `${count(famous.length, "famous land", "famous lands")} to set out in.`, "See the places") : null, 
                // A land of ours that code draws: the card names neither it nor its heroes.
                taleCard(false, aSurprise.Title, "The book picks the land.", button({ class: "begin", "data-surprise": "" }, () => actions.newStory(aSurprise), quill(), "Surprise me"))),
            ];
        case "library":
            return [
                title(libraryTitles[page], icons.book),
                el("ul", { class: "tales" }, door("tales", "Begin a new tale", "A world of your own, an adventure, or a famous place.", "Begin"), door("shelves", "Saved stories", saved.stories.length ? `${count(saved.stories.length, "story", "stories")} on the shelves.` : "The shelves are bare.", "To the shelves"), taleCard(false, "Your characters", "Heroes to take into any tale.", button({ class: "begin", "data-characters": "" }, () => actions.characters(), "See them"))),
            ];
    }
}
/** The contents of a panel (not the wizard's: main keeps its one form). */
export function panelContent(name, view, saved, tales, current, actions) {
    if (isLibraryPage(name))
        return library(name, saved, tales, view?.Header.Id, actions);
    if (!view)
        return [empty("Open a story from the library first.")];
    switch (name) {
        case "party":
            return party(view, actions);
        case "quests":
            return [title("Quests", icons.quill), cards("ul", "quests", view.Quests.map(questCard), "No quest has been taken up yet.")];
        case "places":
            return mapPanel(view, actions);
        case "journal":
            return journal(view, actions, current);
        case "gallery":
            return gallery(view, actions);
        case "bestiary":
            return bestiary(view, actions);
    }
}
