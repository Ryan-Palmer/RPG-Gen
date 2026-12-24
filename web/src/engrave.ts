/** What an engraver draws on the book's map (#340, #349): places by their kind, the ground about them, the party. */

import type { PlaceKind } from "./api.js";

export type Point = [number, number];
export type Random = () => number;

// ---------- Small tools ----------

export function seeded(seed: number): Random {
  let state = seed;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}
export const seedOf = (text: string) => [...text].reduce((sum, letter) => (Math.imul(sum, 31) + letter.charCodeAt(0)) | 0, 7);
export const short = (value: number) => Math.round(value * 10) / 10;
export const line = (points: Point[], close = false) => `M${points.map(([x, y]) => `${short(x)} ${short(y)}`).join("L")}${close ? "Z" : ""}`;
export const far = (one: Point, other: Point) => Math.hypot(one[0] - other[0], one[1] - other[1]);
export const path = (name: string, d: string, more = "") => `<path class="${name}" d="${d}"${more}/>`;
/** Ink on paper, then its colour a little off the line, as a hand-coloured print has it. */
export const inked = (d: string, colour: string, strength: number) =>
  path("map-shape", d) + path("map-wash", d, ` fill="${colour}" fill-opacity="${strength}" transform="translate(1 .8)"`);

const RED = "#b4482c";
const STRAW = "#d3a545";
const LEAF = "#6f8a4e";
const MOSS = "#8d9a55";
const STONE = "#b9a988";
const SEA = "#6f93a0";

function tree(x: number, y: number, size: number, random: Random): string {
  const lobe = short(size * 0.33);
  const rim = Array.from({ length: 8 }, (_, index) => {
    const angle = Math.PI * (1.08 + (index % 7) / 3.5);
    return `${short(x + Math.cos(angle) * size * 0.62)} ${short(y - size * 1.05 + Math.sin(angle) * size * 0.58)}`;
  });
  const hatch = [0, 1, 2, 3]
    .map((row) => `M${short(x + size * (0.12 + row * 0.13))} ${short(y - size * (0.62 + row * 0.06))}q${short(size * 0.16)} ${short(-size * 0.22)} ${short(size * 0.1)} ${short(-size * (0.5 - row * 0.07))}`)
    .join("");
  return (
    path("map-ink fine", `M${short(x - size * 0.1)} ${short(y)}h${short(size * 1.1)}M${short(x + size * 0.2)} ${short(y + 2)}h${short(size * 0.6)}`) +
    path("map-solid", `M${short(x - size * 0.09)} ${short(y - size * 0.5)}h${short(size * 0.17)}l${short(size * 0.04)} ${short(size * 0.52)}h${short(-size * 0.26)}Z`) +
    inked(`M${rim.join(`A${lobe} ${lobe} 0 0 1 `)}Z`, random() < 0.8 ? LEAF : MOSS, 0.55) +
    path("map-ink fine", hatch)
  );
}

function hill(x: number, y: number, width: number, height: number, random: Random): string {
  const up = (across: number) => height * Math.max(0, Math.cos((across * Math.PI) / 2)) ** 1.25 * (1 + 0.05 * Math.sin(across * 9 + x));
  const ridge = Array.from({ length: 17 }, (_, index): Point => [x + width * (index / 8 - 1), y - up(index / 8 - 1)]);
  const strokes = Math.round(width / 5);
  const hatch = Array.from({ length: strokes }, (_, index) => {
    const across = 0.02 + (index / strokes) * 0.9;
    const long = up(across) * (0.34 + random() * 0.3);
    return `M${short(x + width * across)} ${short(y - up(across) + 1.5)}q${short(width * 0.03)} ${short(long * 0.4)} ${short(width * 0.1)} ${short(long)}`;
  }).join("");
  return (
    path("map-ground", line(ridge, true)) +
    path("map-wash", line(ridge, true), ` fill="${MOSS}" fill-opacity=".34"`) +
    path("map-ink", line(ridge)) +
    path("map-ink fine", hatch)
  );
}

const tuft = (x: number, y: number) =>
  path("map-ink fine", `M${short(x)} ${short(y)}l-4-6M${short(x + 1)} ${short(y)}l-1-9M${short(x + 2)} ${short(y)}l2.500-8M${short(x + 3)} ${short(y)}l5-5`);

/** A house seen from its gable end; `long` is how far it runs to the right. */
function house(x: number, y: number, width: number, height: number, long: number, roof: string): string {
  const top = height + width * 0.62;
  const slant = long * 0.16;
  const at = (across: number, up: number): Point => [x + across, y - up];
  const gable = [at(0, 0), at(width, 0), at(width, height), at(width / 2, top), at(0, height)];
  const side = [at(width, 0), at(width + long, slant), at(width + long, slant + height), at(width, height)];
  const tiles = [at(width / 2, top), at(width / 2 + long, top + slant), at(width + long + 1.5, slant + height - 1.5), at(width + 1.5, height - 1.5)];
  const count = Math.max(2, Math.round(long / 4));
  const rows = Array.from({ length: count }, (_, index) => {
    const part = (index + 0.5) / count;
    return line([at(width / 2 + long * part, top + slant * part), at(width + long * part, height + slant * part)]);
  }).join("");
  const shade = Array.from({ length: Math.round(long / 3) }, (_, index) => `M${short(x + width + index * 3 + 2)} ${short(y - (index * 3 + 2) * 0.16)}v${short(-height * 0.85)}`).join("");
  return (
    inked(line(gable, true), "#e9d3a0", 0.4) +
    inked(line(side, true), "#8a6c4a", 0.3) +
    path("map-ink fine", shade, ' opacity=".55"') +
    inked(line(tiles, true), roof, 0.72) +
    path("map-ink fine", rows) +
    path("map-solid", `M${short(x + width * 0.36)} ${short(y)}v${short(-height * 0.55)}h${short(width * 0.28)}v${short(height * 0.55)}Z`)
  );
}

/** Stones and pen strokes: ground of any kind, above or below it. */
function ground(x: number, y: number, random: Random): string {
  if (random() < 0.55)
    return path("map-ink fine soft", [0, 1, 2].map((row) => `M${short(x - 9 + row * 3 + random() * 4)} ${short(y - 6 + row * 4)}h${short(9 + random() * 9)}`).join(""));
  return [0, 1, 2]
    .slice(random() < 0.4 ? 1 : 0)
    .map((index) => {
      const [wide, high] = [4 + random() * 4, 3 + random() * 2.5];
      const left = x - 12 + index * 9;
      return path("map-shape map-stone", `M${short(left)} ${short(y)}q${short(wide * 0.1)} ${short(-high * 1.5)} ${short(wide)} ${short(-high * 1.4)}t${short(wide)} ${short(high * 1.4)}Z`);
    })
    .join("");
}

const waves = (x: number, y: number, wide: number) =>
  path("map-ink fine", `M${short(x - wide / 2)} ${short(y)}${"q3-4 6 0t6 0".repeat(Math.round(wide / 12))}`);

// ---------- Places ----------

/** The mark of a place whose kind the log does not tell (map.md, section 9): old maps use it for any place. */
export const mark = '<circle class="map-shape map-mark" cy="4" r="15"/><circle class="map-mark-heart" cy="4" r="7.500"/>';

/** One drawing for each kind, about (0, 0), in the room Layout keeps for a place. */
const kinds: Record<Exclude<PlaceKind, "other">, string> = (() => {
  const random = seeded(349);
  const trees = (at: [number, number, number][]) => at.map(([x, y, size]) => tree(x, y, size, random)).join("");
  return {
    building: `${house(-34, 14, 24, 20, 38, RED)}${path("map-shape", "M8-10v-16h7v14Z")}`,
    town: `<g transform="translate(-6 0) scale(1.05)">${house(-8, -8, 15, 14, 16, STRAW)}${house(-34, 8, 17, 15, 18, RED)}${house(12, 13, 17, 13, 18, STRAW)}</g>`,
    wood: trees([[-20, -4, 24], [12, -6, 26], [-34, 10, 24], [-4, 14, 28], [28, 10, 24]]),
    // A chamber seen from above: a rough wall, the rock hatched outside it, and the dark way in.
    under:
      path("map-ink fine", "M-46-4l-9-3M-44-16l-8-7M-34-26l-5-9M-20-31l-3-9M-4-33v-9M12-31l3-9M28-27l6-8M40-17l8-6M46-4l9-2M44 8l8 5M-44 8l-8 5M-32 17l-6 7M32 17l6 7M-51-11l-7-5M50-11l7-5M-28-29l-4-7M20-29l4-8") +
      inked("M-9 19q-14 2-23-3-14-5-13-18 0-13 11-22 9-8 26-8 15-2 27 4 14 5 24 17 6 15-4 23-9 8-28 6Z", STONE, 0.45) +
      path("map-ink fine", "M-30-3h16M-26 2h9M12-14h17M17-9h8M4 5h12") +
      path("map-solid", "M-9 20v-9q1-9 10-9t10 9v9Z"),
    ruin:
      inked("M-38 14v-34l5 3 4-8 5 4v35Z", STONE, 0.5) + inked("M30 14v-22l-5-4-4 5-4-3v24Z", STONE, 0.5) +
      inked("M-14 14v-14q1-13 12-15l2 6q-7 2-7 10v13Z", STONE, 0.5) +
      path("map-ink fine", "M-37-6h12M-37 4h12M-31-6v10M-34 4v10M18 0h11M18 7h11M23 0v7") +
      path("map-shape map-stone", "M2 14q1-6 6-6t6 6ZM38 14q1-5 5-5t5 5ZM-50 14q1-5 5-5t5 5Z"),
    water:
      path("map-wash", "M-46 2q20-14 46-12t46 12q-10 16-46 17t-46-17Z", ` fill="${SEA}" fill-opacity=".38"`) +
      waves(-22, 0, 36) + waves(20, 10, 48) + waves(-18, 14, 36) +
      inked("M-6-4h34l-6 10h-21Z", "#8a6c4a", 0.6) + path("map-ink", "M10-4v-30") + path("map-shape", "M12-32q16 10 13 24h-13Z"),
    road:
      path("map-ink", "M0 16v-46", ' style="stroke-width:3"') + inked("M-3-28h26l7 6-7 6h-26Z", STRAW, 0.45) + inked("M3-13h-24l-7 5 7 6h24Z", STRAW, 0.45) +
      path("map-shape map-stone", "M-9 16q1-6 6-7 8-2 12 7Z"),
    camp:
      inked("M-38 13l22-38 22 38Z", STRAW, 0.45) + path("map-solid", "M-22 13l6-24 7 24Z") + path("map-ink", "M-16-25l-4-6M-16-25l4-6") +
      path("map-ink", "M18 14l16-5M18 9l16 5") + inked("M26 9q-9-7 0-18-1 6 5 9 4 5-5 9Z", RED, 0.8),
    height:
      inked("M-46 14l17-37 7 7 9-22 13 21 6-6 14 21 5-3 17 19Z", STONE, 0.4) +
      path("map-ink fine", "M-29-23l3 15-6 12M-13-38l5 20-7 15 4 14M0-17l3 13-3 12M20-2l3 12M-22-16l3 11M-9-30l8 16M6-23l7 16M-35-8l-3 14"),
    open: hill(-12, 10, 40, 15, random) + hill(20, 14, 36, 12, random) + tuft(-30, 16) + tuft(2, 18) + tuft(32, 18),
  };
})();

export const lot = (kind: PlaceKind | undefined) => (kind && kind !== "other" ? kinds[kind] : mark);

/** The ground about a place, as its kind has it. Bare for an unknown kind; rock on a sheet that lies under the ground. */
export function groundOf(kind: PlaceKind | undefined, rock: boolean, x: number, y: number, random: Random): string {
  const pick = random();
  if (rock || !kind || kind === "other" || kind === "under") return ground(x, y, random);
  if (kind === "wood") return pick < 0.8 ? tree(x, y, 16 + random() * 6, random) : tuft(x, y);
  if (kind === "height") return pick < 0.45 ? hill(x, y, 32, 18, random) : ground(x, y, random);
  if (kind === "water") return pick < 0.35 ? waves(x, y, 36) : tuft(x, y);
  return pick < 0.18 ? hill(x, y, 32, 17, random) : pick < 0.6 ? tree(x, y, 16 + random() * 5, random) : tuft(x, y);
}

/** The party: two travellers, one with a staff. They stand in the room of Layout.figures. */
export const travellers =
  path("map-ink fine", "M-20 15h42M-10 18h26") +
  inked("M4 14q-2-26 7-30q10 4 9 30Z", "#3f6076", 0.95) +
  '<circle class="map-shape" cx="11" cy="-20" r="5.600"/>' +
  path("map-solid", "M5-22q1-7 7-7t6 8q-5-4-13-1Z") +
  inked("M-20 15q-1-28 9-33q11 5 10 33Z", "#b8402a", 0.95) +
  '<circle class="map-shape" cx="-11" cy="-23" r="6"/>' +
  path("map-solid", "M-21-24h20l-4-3q-1-8-6-8t-6 8Z") +
  path("map-ink", "M-24 16v-44", ' style="stroke-width:2"') +
  path("map-ink fine", "M-11-14q4 14 3 27M-7-12q5 12 4 25M13-12q3 12 3 25");
