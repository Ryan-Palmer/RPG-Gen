// Hand-drawn inline SVG: item icons, dice, ornaments. Line work in currentColor, like an engraver's burin.
import type { ItemView } from "./api.js";

const icon = (body: string) =>
  `<svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">${body}</svg>`;

export const icons = {
  weapon: icon(
    `<path d="M24.5 4.5 27.5 4.5 27.5 7.5 13 22 10 19Z"/><path d="M8 17l7 7"/><path d="M9.5 20.5 5 25"/><circle cx="4.3" cy="25.7" r="1.4"/><path d="M22 8l2 2" stroke-width="1"/>`,
  ),
  armor: icon(
    `<path d="M10 5c2 2 4 3 6 3s4-1 6-3l5 3-2 7-3-1v13H10V14l-3 1-2-7Z"/><path d="M16 8v20" stroke-width="1"/><path d="M11 18c3 1.5 7 1.5 10 0M11 22.5c3 1.5 7 1.5 10 0" stroke-width="1"/>`,
  ),
  shield: icon(
    `<path d="M16 3.5c3.5 2 7 2.5 10.5 2.5 0 11-4 18-10.5 22.5C9.5 24 5.5 17 5.5 6c3.5 0 7-.5 10.5-2.5Z"/><path d="M16 4v24M6 13h20" stroke-width="1"/><circle cx="16" cy="13" r="2.4"/>`,
  ),
  gear: icon(
    `<path d="M7 12h18l-1.5 15h-15Z"/><path d="M11 12c0-4.5 2-7 5-7s5 2.5 5 7"/><path d="M7 12l-1 4h20l-1-4" stroke-width="1"/><path d="M14 19h4v3h-4z" stroke-width="1.2"/>`,
  ),
  treasure: icon(
    `<path d="M9 5h14l5 7-12 15L4 12Z"/><path d="M4 12h24M12 5l-3 7 7 15 7-15-3-7" stroke-width="1"/>`,
  ),
  rope: icon(
    `<ellipse cx="16" cy="16" rx="11" ry="9"/><ellipse cx="16" cy="16" rx="7.5" ry="5.8" stroke-width="1.2"/><ellipse cx="16" cy="16" rx="4" ry="2.8" stroke-width="1"/><path d="M27 16c1.5 3 1 7-2 10"/>`,
  ),
  lantern: icon(
    `<path d="M12 6h8M16 3v3M11 9h10l-1 16h-8Z"/><path d="M10 25h12v3H10z"/><path d="M16 14c-1.8 2-1.8 4.5 0 6 1.8-1.5 1.8-4 0-6Z" stroke-width="1.2"/><path d="M11 9l1-3h8l1 3" stroke-width="1"/>`,
  ),
  tools: icon(
    `<circle cx="9" cy="9" r="4"/><path d="M12 12l14 14M20 20l3-3M23 23l2-2"/><path d="M6 26 20 6" stroke-width="1.2"/><path d="M20 6l2 1-1 2" stroke-width="1.2"/>`,
  ),
  potion: icon(
    `<path d="M13 4h6M14 4v7l-6 9a6 6 0 0 0 5 8h6a6 6 0 0 0 5-8l-6-9V4"/><path d="M9.5 19h13" stroke-width="1"/><circle cx="14" cy="23" r="1"/><circle cx="18.5" cy="21.5" r=".8"/>`,
  ),
  scroll: icon(
    `<path d="M8 6h15a3 3 0 0 1 3 3v15"/><path d="M8 6a3 3 0 0 0-3 3v1h6V9a3 3 0 0 0-3-3Z"/><path d="M11 9v17a3 3 0 0 0 3 3h12a3 3 0 0 0 3-3v-2H17v2a3 3 0 0 1-3 3"/><path d="M14 13h8M14 17h8M14 21h5" stroke-width="1"/>`,
  ),
  torch: icon(
    `<path d="M14 14h4l-1 15h-2Z"/><path d="M16 3c-3 3-4 5-4 7.5a4 4 0 0 0 8 0C20 8 19 6 16 3Z"/><path d="M16 7.5c-1 1.2-1.5 2-1.5 3a1.5 1.5 0 0 0 3 0c0-1-.5-1.8-1.5-3Z" stroke-width="1"/>`,
  ),
  food: icon(
    `<path d="M5 19c0-6 5-10 11-10s11 4 11 10c0 2-1 3-3 3H8c-2 0-3-1-3-3Z"/><path d="M11 13l2 4M16 12l1 4.5M21 13l-1.5 4" stroke-width="1"/>`,
  ),
  key: icon(`<circle cx="9" cy="16" r="5"/><circle cx="9" cy="16" r="1.8" stroke-width="1"/><path d="M14 16h14M23 16v4M27 16v3"/>`),
  coin: icon(
    `<ellipse cx="16" cy="17" rx="10" ry="10"/><ellipse cx="16" cy="17" rx="7" ry="7" stroke-width="1"/><path d="M16 12v10M13.5 14.5c0-1.5 5-1.5 5 0s-5 1.5-5 3 5 1.5 5 0" stroke-width="1.1"/>`,
  ),
  heart: icon(`<path d="M16 27S4 19.5 4 11.5A6 6 0 0 1 16 9a6 6 0 0 1 12 2.5C28 19.5 16 27 16 27Z"/>`),
  armorClass: icon(
    `<path d="M16 3.5c3.5 2 7 2.5 10.5 2.5 0 11-4 18-10.5 22.5C9.5 24 5.5 17 5.5 6c3.5 0 7-.5 10.5-2.5Z"/>`,
  ),
  quill: icon(
    `<path d="M27 4C17 6 10 13 7 24l-2 4"/><path d="M27 4c-1 7-6 13-14 15l-4 1"/><path d="M12 15l5 1M15 11l5 1M18 8l4 .5" stroke-width="1"/>`,
  ),
  compass: icon(
    `<circle cx="16" cy="16" r="12"/><circle cx="16" cy="16" r="9" stroke-width=".8"/><path d="M16 4l2.5 12L16 28l-2.5-12Z"/><path d="M4 16l12-2.5L28 16l-12 2.5Z" stroke-width="1"/><path d="M16 4l2.5 12h-5Z" fill="currentColor" stroke="none"/>`,
  ),
  check: icon(`<path d="M7 17l6 6 12-14"/>`),
  cross: icon(`<path d="M8 8l16 16M24 8 8 24"/>`),
  book: icon(
    `<path d="M4 7c4-1.5 8-1.5 12 1v18c-4-2.5-8-2.5-12-1Z"/><path d="M28 7c-4-1.5-8-1.5-12 1v18c4-2.5 8-2.5 12-1Z"/><path d="M7 11c2-.5 4-.5 6 .5M7 15c2-.5 4-.5 6 .5M19 11.5c2-1 4-1 6-.5M19 15.5c2-1 4-1 6-.5" stroke-width=".9"/>`,
  ),
  people: icon(
    `<circle cx="11" cy="10" r="4"/><path d="M3.5 27c0-5 3.5-8.5 7.5-8.5s7.5 3.5 7.5 8.5"/><circle cx="22" cy="11" r="3.3"/><path d="M19 19c1-.7 2-1 3-1 3.5 0 6.5 3 6.5 7.5"/>`,
  ),
  map: icon(
    `<path d="M4 7l7-3 10 3 7-3v21l-7 3-10-3-7 3Z"/><path d="M11 4v21M21 7v21" stroke-width="1"/><path d="M14 14l2 2 3-4" stroke-width="1.2"/>`,
  ),
  frame: icon(
    `<rect x="4" y="5" width="24" height="22" rx="1"/><rect x="8" y="9" width="16" height="14" stroke-width="1"/><path d="M8 20l5-5 4 4 3-3 4 4" stroke-width="1.1"/><circle cx="20" cy="13" r="1.4" stroke-width="1"/>`,
  ),
  eye: icon(
    `<path d="M3 16c3.5-5.5 8-8 13-8s9.5 2.5 13 8c-3.5 5.5-8 8-13 8S6.5 21.5 3 16Z"/><circle cx="16" cy="16" r="4.2"/><circle cx="16" cy="16" r="1.3" stroke-width="1"/>`,
  ),
  tear: icon(`<path d="M6 5h20v22H6z"/><path d="M6 17l4-2 3 3 4-3 3 2 3-2 3 2" stroke-width="1.2"/>`),
};

/** The icon for an item: its name first (rope, lantern, potion...), then its category. */
export function itemIcon(item: Pick<ItemView, "Name" | "Category">): string {
  const name = item.Name.toLowerCase();
  const byName: [RegExp, string][] = [
    [/rope|cord|twine/, icons.rope],
    [/lantern|lamp/, icons.lantern],
    [/torch|candle/, icons.torch],
    [/tool|pick|crowbar|hammer|kit/, icons.tools],
    [/potion|vial|flask|bottle|elixir|draught/, icons.potion],
    [/scroll|map|letter|book|note|journal|page/, icons.scroll],
    [/key/, icons.key],
    [/bread|ration|food|fish|meat|apple|cheese/, icons.food],
    [/coin|purse|gold|silver/, icons.coin],
  ];
  const named = byName.find(([pattern]) => pattern.test(name));
  if (named && item.Category !== "weapon" && item.Category !== "armor" && item.Category !== "shield") return named[1];
  return icons[item.Category] ?? icons.gear;
}

/** A twenty-sided die, drawn face-on: a hexagon of triangles with the number in the middle. */
export const d20 = `<svg viewBox="0 0 64 64" class="d20-shape">
  <path d="M32 3 57 17.5v29L32 61 7 46.5v-29Z" class="die-body"/>
  <path d="M32 3 19 25h26ZM19 25 7 17.5M45 25l12-7.5M19 25 32 48 45 25M19 25 7 46.5M45 25l12 21.5M32 48v13M32 48 7 46.5M32 48l25-1.5" class="die-edges"/>
</svg>`;

/** A fleuron rule: a line with a small engraved flower in the middle. */
export const fleuron = `<svg viewBox="0 0 240 20" preserveAspectRatio="xMidYMid meet" class="fleuron">
  <path d="M4 10h92M144 10h92" stroke="currentColor" stroke-width=".8"/>
  <path d="M30 10h66M144 10h66" stroke="currentColor" stroke-width="2.2" stroke-dasharray="0 6" stroke-linecap="round"/>
  <path d="M120 3c4 4 4 10 0 14-4-4-4-10 0-14Z" fill="currentColor"/>
  <path d="M100 10c6-6 12-6 16 0-4 6-10 6-16 0ZM140 10c-6-6-12-6-16 0 4 6 10 6 16 0Z" fill="none" stroke="currentColor" stroke-width="1"/>
  <circle cx="98" cy="10" r="1.6" fill="currentColor"/><circle cx="142" cy="10" r="1.6" fill="currentColor"/>
</svg>`;

/** A corner flourish for the plate frame (top-left; the others are mirrored in CSS). */
/** The vine down the margin beside a chapter's illuminated initial (#39); Bound.fs draws the same one. */
export const vine = `<svg viewBox="0 0 24 160" class="vine"><path d="M12 2C3 20 21 38 12 58S3 96 12 116s8 30 0 42" fill="none" stroke="currentColor" stroke-width="1.6"/><g fill="currentColor"><path d="M13 22c6-7 10-5 10-1-4 3-7 3-10 1Z"/><path d="M11 46c-6-7-10-5-10-1 4 3 7 3 10 1Z"/><path d="M13 76c6-7 10-5 10-1-4 3-7 3-10 1Z"/><path d="M11 104c-6-7-10-5-10-1 4 3 7 3 10 1Z"/><path d="M13 132c6-7 10-5 10-1-4 3-7 3-10 1Z"/></g><g fill="#9c2c1c"><circle cx="12" cy="3" r="2.4"/><circle cx="5" cy="62" r="1.8"/><circle cx="19" cy="90" r="1.8"/><circle cx="6" cy="120" r="1.8"/><circle cx="12" cy="157" r="2"/></g></svg>`;

export const corner = `<svg viewBox="0 0 48 48" class="corner-ornament">
  <path d="M4 44V12a8 8 0 0 1 8-8h32" fill="none" stroke="currentColor" stroke-width="1.4"/>
  <path d="M10 44V18a8 8 0 0 1 8-8h26" fill="none" stroke="currentColor" stroke-width=".8"/>
  <path d="M4 4c8 0 14 6 14 14-8 0-14-6-14-14Z" fill="currentColor"/>
  <circle cx="22" cy="22" r="2" fill="currentColor"/>
</svg>`;

/** An engraved bust for portrait placeholders (Phase 3 brings real portraits). */
export const bust = `<svg viewBox="0 0 80 100" class="bust">
  <defs>
    <pattern id="bust-hatch" width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
      <path d="M0 0v4" stroke="currentColor" stroke-width="1"/>
    </pattern>
  </defs>
  <path d="M40 18c-10 0-16 8-16 18 0 8 4 15 9 18v6c-12 3-21 10-24 26h62c-3-16-12-23-24-26v-6c5-3 9-10 9-18 0-10-6-18-16-18Z" fill="url(#bust-hatch)" stroke="currentColor" stroke-width="1.5"/>
</svg>`;
