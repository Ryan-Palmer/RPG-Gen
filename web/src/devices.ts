// Which microphone listens and which speakers are heard (#660), chosen in the reader settings and kept in this browser.
// A chosen device that is not there counts as the computer's own, and the choice is kept for when it is back.
import { el } from "./dom.js";

export type Device = "microphone" | "speakers";

const storageKey = "rpggen.devices";
const own = "The computer's own";
const kinds: Record<Device, MediaDeviceKind> = { microphone: "audioinput", speakers: "audiooutput" };

/** What can be sent to chosen speakers: an AudioContext, or an audio element. */
interface Sink {
  setSinkId?: (id: string) => Promise<void>;
}

function stored(): Partial<Record<Device, string>> {
  try {
    return (JSON.parse(localStorage.getItem(storageKey) ?? "{}") as Partial<Record<Device, string>> | null) ?? {};
  } catch {
    return {}; // storage blocked or spoilt
  }
}

const kept = stored();

/** The id of the chosen device; "" for the computer's own. */
export const chosenDevice = (device: Device): string => kept[device] ?? "";

function choose(device: Device, id: string): void {
  kept[device] = id;
  try {
    localStorage.setItem(storageKey, JSON.stringify(kept));
  } catch {
    /* storage blocked: the choice lasts for this visit */
  }
}

const listed = async (): Promise<MediaDeviceInfo[]> => (await navigator.mediaDevices?.enumerateDevices?.().catch(() => [])) ?? [];

/** What plays, and where each was last sent. */
const sinks = new Map<Sink, string>();

async function send(sink: Sink): Promise<void> {
  if (!sink.setSinkId) return;
  const wanted = chosenDevice("speakers");
  const outputs = (await listed()).filter((device) => device.kind === kinds.speakers && device.deviceId);
  // Where the browser hides the ids, the choice is tried as it is.
  const id = !outputs.length || outputs.some((device) => device.deviceId === wanted) ? wanted : "";
  if (id === sinks.get(sink)) return;
  sinks.set(sink, id);
  await sink.setSinkId(id).catch(() => {
    sinks.set(sink, "");
    return sink.setSinkId?.("").catch(() => undefined);
  });
}

const sendAll = () => sinks.forEach((_, sink) => void send(sink));

/** Send what `sink` plays to the chosen speakers, now and whenever the choice or the devices change. */
export function followSpeakers(sink: object): void {
  sinks.set(sink as Sink, ""); // it begins on the computer's own
  void send(sink as Sink);
}

/** The two choices, for the settings. `opened`: fill them again, for the settings are opened. */
export function deviceGroups(): { groups: HTMLElement[]; opened: () => void } {
  if (!navigator.mediaDevices?.enumerateDevices) return { groups: [], opened: () => undefined };
  const speakers = "AudioContext" in window && "setSinkId" in AudioContext.prototype;
  const offered: [Device, string][] = [["microphone", "Microphone"], ...(speakers ? [["speakers", "Speakers"] as [Device, string]] : [])];
  const names = el("button", { type: "button", class: "plain-button device-names", text: "Show the names", hidden: true });
  const choices = offered.map(([device, title]) => {
    const select = el("select", { name: device, "aria-label": title });
    select.addEventListener("change", () => {
      choose(device, select.value);
      if (device === "speakers") sendAll();
    });
    return { device, select, group: el("fieldset", { class: "setting-group" }, el("legend", { text: title }), select) };
  });
  const fill = async () => {
    const all = await listed();
    const hidden = all.some((found) => found.kind === "audioinput") && all.every((found) => !found.label);
    names.hidden = !hidden;
    for (const { device, select } of choices) {
      // Chrome lists its own default twice more: "The computer's own" says it.
      const found = all.filter((one) => one.kind === kinds[device] && one.deviceId && one.label && !["default", "communications"].includes(one.deviceId));
      const wanted = chosenDevice(device);
      select.replaceChildren(
        el("option", { value: "", text: own }),
        ...found.map((one) => el("option", { value: one.deviceId, text: one.label })),
        ...(hidden && wanted ? [el("option", { value: wanted, text: "The one you chose" })] : []),
      );
      select.value = [...select.options].some((option) => option.value === wanted) ? wanted : "";
    }
  };
  names.addEventListener("click", async () => {
    // The browser tells the names once the microphone was allowed: asked for, and let go at once.
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true }).catch(() => undefined);
    stream?.getTracks().forEach((track) => track.stop());
    await fill();
    if (names.hidden) choices[0]?.select.focus();
  });
  navigator.mediaDevices.addEventListener?.("devicechange", () => {
    void fill();
    sendAll();
  });
  void fill();
  return { groups: [...choices.map((choice) => choice.group), names], opened: () => void fill() };
}
