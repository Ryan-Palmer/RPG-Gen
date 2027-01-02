// How a roll was worked out (#666): a small card beside its badge while the pointer is on it or it has the focus, and,
// after a press or a tap, until a second one or one elsewhere. The badge holds the same words for a screen reader.
import type { RollView, WorkingPart } from "./api.js";
import { el, signed } from "./dom.js";
import { hideItemCard } from "./item-card.js";

interface Row {
  label: string;
  value: string;
  total?: boolean;
}
interface Section {
  title: string;
  rows: Row[];
  notes: string[];
}

/** Why two dice were rolled: two alike do not say which it was. */
const twoDice = ({ Faces, Kept }: RollView) =>
  [
    Kept === Math.max(...Faces) ? "With Advantage, two dice are rolled and the higher counts." : "",
    Kept === Math.min(...Faces) ? "With Disadvantage, two dice are rolled and the lower counts." : "",
  ]
    .filter(Boolean)
    .join(" ");

function against(text: string): string {
  const [kind, number] = text.split(" ");
  if (!number) return "";
  if (kind === "AC") return ` against Armour Class ${number}`;
  if (kind === "DC") return ` against Difficulty Class ${number}`;
  return ` against their ${number}`;
}

const dieTitle = (roll: RollView) => {
  if (roll.Outcome === "initiative") return "Initiative";
  if (roll.Against.startsWith("AC")) return "To hit";
  if (roll.Against.startsWith("vs")) return "Contest";
  if (roll.What === "death saving throw") return "Death saving throw";
  return roll.What.endsWith("check") ? "Check" : "Saving throw";
};

const partRow = ({ Name, Value, Sides, Faces }: WorkingPart): Row =>
  Sides !== undefined && Faces
    ? { label: `${Name}  ${Faces.length}d${Sides} (${Faces.join(", ")})`, value: String(Value) }
    : { label: Name, value: signed(Value) };

/** The d20, what is added to it, and what it was weighed against. */
function toRoll(roll: RollView): Section {
  const parts = roll.Working?.Bonus ?? [];
  // Where the parts are not known, the whole bonus.
  const added = parts.length ? parts.map(partRow) : roll.Modifier ? [{ label: "Bonus", value: signed(roll.Modifier) }] : [];
  const two = roll.Faces.length > 1;
  return {
    title: dieTitle(roll),
    rows: [
      { label: two ? `d20 (${roll.Faces.join(", ")})` : "d20", value: String(roll.Kept) },
      ...added,
      { label: `Total${against(roll.Against)}`, value: String(roll.Total), total: true },
    ],
    // What the two dice are, and then why there are two: an attack's own reason says.
    notes: two ? [twoDice(roll), ...(roll.Reason ? [`${roll.Reason}.`] : [])] : [],
  };
}

/** The damage or healing of a roll, if it did any. */
function amount(roll: RollView): Section | undefined {
  const parts = roll.Working?.Amount ?? [];
  const rows = parts.map(partRow);
  const logged = roll.DamageDice?.reduce((sum, group) => group.Faces.reduce((all, face) => all + face, sum + group.Modifier), 0);
  const rolled = parts.length ? parts.reduce((sum, part) => sum + part.Value, 0) : logged;
  const total = (label: string, value: number) => ({ label, value: String(value), total: true });

  if (roll.Regained !== undefined) {
    const more = rolled !== undefined && rolled !== roll.Regained;
    return {
      title: "Healing",
      rows: [...rows, ...(more ? [total("Rolled", rolled)] : []), total("Hit points back", roll.Regained)],
      notes: [],
    };
  }

  const taken = roll.Damage;
  if (taken === undefined && rolled === undefined) return undefined;
  const totals =
    taken === undefined
      ? [total("Rolled", rolled as number)]
      : rolled !== undefined && rolled !== taken
        ? [total("Rolled", rolled), total("Taken", taken)]
        : [total("Total", taken)];
  return { title: "Damage", rows: [...rows, ...totals], notes: [] };
}

function sections(roll: RollView): Section[] {
  // Healing has its own dice, and no d20.
  const die = roll.Faces.length > 0 && roll.Sides === undefined ? toRoll(roll) : undefined;
  const found = [die, amount(roll)].filter((section): section is Section => section !== undefined);
  const last = found[found.length - 1];
  if (last) last.notes = [...last.notes, ...(roll.Working?.Notes ?? [])];
  return found;
}

const spoken = (found: Section[]) =>
  found
    .map(({ title, rows, notes }) => [`${title}.`, ...rows.map(({ label, value }) => `${label}: ${value}.`), ...notes].join(" "))
    .join(" ");

let shown: { card: HTMLElement; badge: HTMLElement } | undefined;
/** A press keeps the card until another, or one elsewhere. */
let pressedOpen = false;
let made = 0;

const isOpenOn = (badge: HTMLElement) => shown?.badge === badge && shown.card.isConnected;

export function hideRollCard(): void {
  shown?.card.remove();
  shown = undefined;
  pressedOpen = false;
}

/** Under the badge, or over it where there is more room; never on it, and never out of the window. */
function place(badge: HTMLElement, card: HTMLElement): void {
  card.style.maxHeight = "";
  const [at, size] = [badge.getBoundingClientRect(), card.getBoundingClientRect()];
  const [under, over] = [innerHeight - at.bottom - 16, at.top - 16];
  const below = size.height <= under || (size.height > over && under >= over);
  const height = Math.min(size.height, Math.max(below ? under : over, 48));
  card.style.maxHeight = `${height}px`;
  card.style.top = `${below ? at.bottom + 8 : at.top - 8 - height}px`;
  card.style.left = `${Math.max(8, Math.min(at.left + at.width / 2 - size.width / 2, innerWidth - size.width - 8))}px`;
}

function show(badge: HTMLElement, found: Section[], pressed: boolean): void {
  hideItemCard();
  hideRollCard();
  // The screen reader has the words from the badge.
  const card = el(
    "div",
    { class: pressed ? "roll-card kept" : "roll-card", popover: "manual", "aria-hidden": "true" },
    ...found.map(({ title, rows, notes }) =>
      el(
        "section",
        {},
        el("p", { class: "roll-card-title", text: title }),
        el(
          "dl",
          {},
          ...rows.flatMap(({ label, value, total }) => {
            const className = total ? "total" : "";
            return [el("dt", { class: className, text: label }), el("dd", { class: className, text: value })];
          }),
        ),
        ...notes.map((note) => el("p", { class: "roll-card-note", text: note })),
      ),
    ),
  );
  // Beside the page's rows, not in them; drawn away with the page.
  (badge.closest(".page-content") ?? document.body).append(card);
  card.showPopover();
  shown = { card, badge };
  pressedOpen = pressed;
  place(badge, card);
}

document.addEventListener("pointerdown", (event) => {
  const on = event.target;
  if (shown && on instanceof Node && !shown.badge.contains(on) && !shown.card.contains(on)) hideRollCard();
});
document.addEventListener(
  "scroll",
  (event) => {
    if (!shown || event.target === shown.card) return;
    const { top, bottom } = shown.badge.getBoundingClientRect();
    if (bottom < 0 || top > innerHeight) hideRollCard();
    else place(shown.badge, shown.card);
  },
  true,
);
addEventListener("resize", hideRollCard);
document.addEventListener("keydown", (event) => event.key === "Escape" && hideRollCard());

/** Give a badge its card. A badge whose roll has nothing to work out is left as it is. */
export function withRollCard(badge: HTMLElement, roll: RollView): HTMLElement {
  const found = sections(roll);
  if (!found.length) return badge;

  const id = `roll-told-${++made}`;
  badge.tabIndex = 0;
  badge.setAttribute("role", "group");
  badge.setAttribute("aria-describedby", id);
  badge.classList.add("told");
  badge.append(el("span", { class: "visually-hidden", id, text: spoken(found) }));

  const press = () => (isOpenOn(badge) && pressedOpen ? hideRollCard() : show(badge, found, true));
  badge.addEventListener("click", press);
  badge.addEventListener("keydown", (event) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    press();
  });
  badge.addEventListener("pointerenter", (event) => event.pointerType === "mouse" && !(pressedOpen && shown?.card.isConnected) && !isOpenOn(badge) && show(badge, found, false));
  badge.addEventListener("pointerleave", (event) => event.pointerType === "mouse" && !pressedOpen && isOpenOn(badge) && document.activeElement !== badge && hideRollCard());
  badge.addEventListener("focus", () => badge.matches(":focus-visible") && !isOpenOn(badge) && show(badge, found, false));
  badge.addEventListener("blur", () => isOpenOn(badge) && hideRollCard());
  return badge;
}
