// Reader settings (#50): text size, high-contrast paper, a reduced-motion switch, suggested moves under the quill
// (#43, off by default) and music (#47, off by default). Saved in localStorage and applied as data attributes on <html>, which book.css reads.
// Loaded by its own script tag so main.ts stays untouched.

import { el } from "./dom.js";

type Setting = "size" | "contrast" | "motion" | "suggest" | "music";
type Settings = Record<Setting, string>;

/** Each setting: its `data-` attribute on <html> (and its choices' name), its title, and its choices. */
const offered: { setting: Setting; name: string; title: string; choices: [string, string][]; first: string }[] = [
  { setting: "size", name: "text-size", title: "Text size", choices: [["small", "Small"], ["normal", "Normal"], ["large", "Large"], ["larger", "Larger"]], first: "normal" },
  { setting: "contrast", name: "contrast", title: "Paper", choices: [["normal", "Aged paper"], ["high", "High contrast"]], first: "normal" },
  { setting: "motion", name: "motion", title: "Motion", choices: [["system", "Follow my device"], ["reduce", "Reduce motion"]], first: "system" },
  { setting: "suggest", name: "suggest", title: "Suggestions", choices: [["off", "Off"], ["on", "Offer three moves when I pause"]], first: "off" },
  { setting: "music", name: "music", title: "Music", choices: [["off", "No music"], ["soft", "Soft"], ["medium", "Medium"], ["full", "Full"]], first: "off" },
];

const storageKey = "rpggen.settings";

/** Sent on the document when a setting changes, so other parts of the page (the quill's suggestions) can follow it. */
export const changedEvent = "rpggen:settings";

/** The saved settings; one that is missing or no longer offered is as it was at first. */
function load(): Settings {
  let stored: Partial<Settings> = {};
  try {
    stored = (JSON.parse(localStorage.getItem(storageKey) ?? "{}") as Partial<Settings> | null) ?? {};
  } catch {
    /* storage blocked or spoilt */
  }
  return Object.fromEntries(
    offered.map(({ setting, choices, first }) => [setting, choices.find(([value]) => value === stored[setting])?.[0] ?? first]),
  ) as Settings;
}

const apply = (settings: Settings) =>
  offered.forEach(({ setting, name }) => document.documentElement.setAttribute(`data-${name}`, settings[setting]));

function save(settings: Settings): void {
  apply(settings);
  document.dispatchEvent(new CustomEvent(changedEvent));
  try {
    localStorage.setItem(storageKey, JSON.stringify(settings));
  } catch {
    /* storage blocked: the settings last for this visit */
  }
}

let settings = load();
apply(settings);

const button = document.getElementById("settings-button") as HTMLButtonElement | null;
if (button) {
  const panel = el(
    "div",
    { id: "settings", class: "settings-panel", hidden: true, role: "group", "aria-label": "Reader settings" },
    ...offered.map(({ setting, name, title, choices }) =>
      el(
        "fieldset",
        { class: "setting-group" },
        el("legend", { text: title }),
        ...choices.map(([value, label]) =>
          el("label", { class: "choice" }, el("input", { type: "radio", name, value, checked: value === settings[setting] }), el("span", { text: label })),
        ),
      ),
    ),
  );
  panel.addEventListener("change", (event) => {
    const input = event.target as HTMLInputElement;
    const changed = offered.find(({ name }) => name === input.name);
    if (changed) settings = { ...settings, [changed.setting]: input.value };
    save(settings);
  });
  button.after(panel);
  button.disabled = false; // it needs only the script (#268)

  const toggle = (open: boolean) => {
    panel.hidden = !open;
    button.setAttribute("aria-expanded", String(open));
  };
  button.addEventListener("click", () => toggle(panel.hidden !== false));
  // First of the page's Escapes: it puts away the settings alone, not a panel under them too.
  document.addEventListener(
    "keydown",
    (event) => {
      if (event.key !== "Escape" || panel.hidden) return;
      event.stopImmediatePropagation();
      if (panel.contains(document.activeElement)) button.focus(); // not left on a hidden choice
      toggle(false);
    },
    true,
  );
  // Tab past the last choice (or back past the button): they would lie over what has the focus now.
  document.addEventListener("focusin", (event) => {
    const target = event.target as Node;
    if (!panel.hidden && !panel.contains(target) && target !== button) toggle(false);
  });
  document.addEventListener("click", (event) => {
    const target = event.target as Node;
    if (!panel.hidden && !panel.contains(target) && !button.contains(target)) toggle(false);
  });
}
