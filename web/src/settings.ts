// Reader settings (#50): text size, high-contrast paper, a reduced-motion switch. Saved in localStorage and applied
// as data attributes on <html>, which book.css reads. Loaded by its own script tag so main.ts stays untouched.

export type TextSize = "small" | "normal" | "large" | "larger";
export type Contrast = "normal" | "high";
export type Motion = "system" | "reduce";

export interface Settings {
  size: TextSize;
  contrast: Contrast;
  motion: Motion;
}

const storageKey = "rpggen.settings";
const defaults: Settings = { size: "normal", contrast: "normal", motion: "system" };

const sizes: [TextSize, string][] = [["small", "Small"], ["normal", "Normal"], ["large", "Large"], ["larger", "Larger"]];

function load(): Settings {
  try {
    const stored = JSON.parse(localStorage.getItem(storageKey) ?? "{}") as Partial<Settings>;
    return {
      size: sizes.some(([size]) => size === stored.size) ? (stored.size as TextSize) : defaults.size,
      contrast: stored.contrast === "high" ? "high" : "normal",
      motion: stored.motion === "reduce" ? "reduce" : "system",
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
}

function save(settings: Settings): void {
  apply(settings);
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

const button = document.getElementById("settings-button");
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
  );
  panel.addEventListener("change", (event) => {
    const input = event.target as HTMLInputElement;
    if (input.name === "text-size") settings = { ...settings, size: input.value as TextSize };
    else if (input.name === "contrast") settings = { ...settings, contrast: input.value as Contrast };
    else if (input.name === "motion") settings = { ...settings, motion: input.value as Motion };
    save(settings);
  });
  button.after(panel);

  const toggle = (open: boolean) => {
    panel.hidden = !open;
    button.setAttribute("aria-expanded", String(open));
  };
  button.addEventListener("click", () => toggle(panel.hidden !== false));
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !panel.hidden) toggle(false);
  });
  document.addEventListener("click", (event) => {
    const target = event.target as Node;
    if (!panel.hidden && !panel.contains(target) && !button.contains(target)) toggle(false);
  });
}
