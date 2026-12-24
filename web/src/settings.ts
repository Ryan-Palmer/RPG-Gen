// Reader settings (#50): text size, high-contrast paper, a reduced-motion switch, suggested moves under the quill
// (#43, off by default) and music (#47, off by default). Saved in localStorage and applied as data attributes on <html>, which book.css reads.
// Loaded by its own script tag so main.ts stays untouched.

export type TextSize = "small" | "normal" | "large" | "larger";
export type Contrast = "normal" | "high";
export type Motion = "system" | "reduce";
export type Suggest = "off" | "on";
export type Music = "off" | "soft" | "medium" | "full";

export interface Settings {
  size: TextSize;
  contrast: Contrast;
  motion: Motion;
  /** Offer three moves under the quill when the reader pauses (#43). Off unless the reader turns it on. */
  suggest: Suggest;
  /** Music behind the page, and how loud (#47). */
  music: Music;
}

const storageKey = "rpggen.settings";
const defaults: Settings = { size: "normal", contrast: "normal", motion: "system", suggest: "off", music: "off" };

/** Sent on the document when a setting changes, so other parts of the page (the quill's suggestions) can follow it. */
export const changedEvent = "rpggen:settings";

const sizes: [TextSize, string][] = [["small", "Small"], ["normal", "Normal"], ["large", "Large"], ["larger", "Larger"]];
const musics: [Music, string][] = [["off", "No music"], ["soft", "Soft"], ["medium", "Medium"], ["full", "Full"]];

function load(): Settings {
  try {
    const stored = JSON.parse(localStorage.getItem(storageKey) ?? "{}") as Partial<Settings>;
    return {
      size: sizes.some(([size]) => size === stored.size) ? (stored.size as TextSize) : defaults.size,
      contrast: stored.contrast === "high" ? "high" : "normal",
      motion: stored.motion === "reduce" ? "reduce" : "system",
      suggest: stored.suggest === "on" ? "on" : "off",
      music: musics.find(([music]) => music === stored.music)?.[0] ?? defaults.music,
    };
  } catch {
    return defaults;
  }
}

function apply(settings: Settings): void {
  const root = document.documentElement;
  root.dataset.textSize = settings.size;
  root.dataset.contrast = settings.contrast;
  root.dataset.motion = settings.motion;
  root.dataset.suggest = settings.suggest;
  root.dataset.music = settings.music;
}

function save(settings: Settings): void {
  apply(settings);
  document.dispatchEvent(new CustomEvent(changedEvent));
  try {
    localStorage.setItem(storageKey, JSON.stringify(settings));
  } catch {
    /* storage blocked: the settings last for this visit */
  }
}

function choice(name: string, label: string, value: string, checked: boolean): HTMLLabelElement {
  const input = document.createElement("input");
  input.type = "radio";
  input.name = name;
  input.value = value;
  input.checked = checked;
  const text = document.createElement("span");
  text.textContent = label;
  const wrapper = document.createElement("label");
  wrapper.className = "choice";
  wrapper.append(input, text);
  return wrapper;
}

function group(title: string, name: string, options: [string, string][], current: string): HTMLFieldSetElement {
  const set = document.createElement("fieldset");
  set.className = "setting-group";
  const legend = document.createElement("legend");
  legend.textContent = title;
  set.append(legend, ...options.map(([value, label]) => choice(name, label, value, value === current)));
  return set;
}

let settings = load();
apply(settings);

const button = document.getElementById("settings-button") as HTMLButtonElement | null;
if (button) {
  const panel = document.createElement("div");
  panel.id = "settings";
  panel.className = "settings-panel";
  panel.hidden = true;
  panel.setAttribute("role", "group");
  panel.setAttribute("aria-label", "Reader settings");
  panel.append(
    group("Text size", "text-size", sizes, settings.size),
    group("Paper", "contrast", [["normal", "Aged paper"], ["high", "High contrast"]], settings.contrast),
    group("Motion", "motion", [["system", "Follow my device"], ["reduce", "Reduce motion"]], settings.motion),
    group("Suggestions", "suggest", [["off", "Off"], ["on", "Offer three moves when I pause"]], settings.suggest),
    group("Music", "music", musics, settings.music),
  );
  panel.addEventListener("change", (event) => {
    const input = event.target as HTMLInputElement;
    if (input.name === "text-size") settings = { ...settings, size: input.value as TextSize };
    else if (input.name === "contrast") settings = { ...settings, contrast: input.value as Contrast };
    else if (input.name === "motion") settings = { ...settings, motion: input.value as Motion };
    else if (input.name === "suggest") settings = { ...settings, suggest: input.value as Suggest };
    else if (input.name === "music") settings = { ...settings, music: input.value as Music };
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
