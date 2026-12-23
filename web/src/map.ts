// The book's map (#340, docs/design/map.md): an open spread of ink under drawn clouds. The server sends only what is
// uncovered (Chart.ofPages) and where each place stands; everything here is drawn by code from that, so neither the hills
// nor the clouds can tell what is still hidden. Names are model output: they are set as text, never as markup.
import type { MapPlace, MapSpot, StoryView } from "./api.js";
import { el, svg, type Child } from "./dom.js";

export interface MapActions {
  goToPage: (page: number) => void;
  /** Take a turn with these words. */
  command: (typed: string) => void;
}

// The sheet of Core/Layout.fs.
const WIDTH = 1500;
const HEIGHT = 940;
const EDGE = 46;

type Point = [number, number];
type Random = () => number;

// ---------- Small tools ----------

function seeded(seed: number): Random {
  let state = seed;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let mixed = Math.imul(state ^ (state >>> 15), 1 | state);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}
const seedOf = (text: string) => [...text].reduce((sum, letter) => (Math.imul(sum, 31) + letter.charCodeAt(0)) | 0, 7);
const short = (value: number) => Math.round(value * 10) / 10;
const line = (points: Point[], close = false) => `M${points.map(([x, y]) => `${short(x)} ${short(y)}`).join("L")}${close ? "Z" : ""}`;
const far = (one: Point, other: Point) => Math.hypot(one[0] - other[0], one[1] - other[1]);
const path = (name: string, d: string, more = "") => `<path class="${name}" d="${d}"${more}/>`;
/** Ink on paper, then its colour a little off the line, as a hand-coloured print has it. */
const inked = (d: string, colour: string, strength: number) =>
  path("map-shape", d) + path("map-wash", d, ` fill="${colour}" fill-opacity="${strength}" transform="translate(1 .8)"`);

const RED = "#b4482c";
const STRAW = "#d3a545";
const LEAF = "#6f8a4e";
const MOSS = "#8d9a55";

// ---------- What an engraver draws ----------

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

/** Every place is a plain pair of roofs until the log says what kind of place it is (map.md, section 6). */
const roofs = `<g transform="translate(-10 0) scale(1.2)">${house(-26, 6, 18, 15, 20, RED)}${house(8, 10, 17, 14, 18, STRAW)}</g>`;

/** The party: two travellers, one with a staff. They stand in the room of Layout.figures. */
const travellers =
  path("map-ink fine", "M-20 15h42M-10 18h26") +
  inked("M4 14q-2-26 7-30q10 4 9 30Z", "#3f6076", 0.95) +
  '<circle class="map-shape" cx="11" cy="-20" r="5.600"/>' +
  path("map-solid", "M5-22q1-7 7-7t6 8q-5-4-13-1Z") +
  inked("M-20 15q-1-28 9-33q11 5 10 33Z", "#b8402a", 0.95) +
  '<circle class="map-shape" cx="-11" cy="-23" r="6"/>' +
  path("map-solid", "M-21-24h20l-4-3q-1-8-6-8t-6 8Z") +
  path("map-ink", "M-24 16v-44", ' style="stroke-width:2"') +
  path("map-ink fine", "M-11-14q4 14 3 27M-7-12q5 12 4 25M13-12q3 12 3 25");

// ---------- The land, the roads and the clouds ----------

type Placed = MapPlace & { At: MapSpot };
interface Road { points: Point[]; walked: boolean }

/** A road as Layout.road has it: it leans to one side, most in the middle. */
function roadsOf(view: StoryView["Map"], places: Map<string, Placed>): Road[] {
  return view.Roads.flatMap((road) => {
    const from = places.get(road.From);
    const to = places.get(road.To);
    if (!from || !to) return [];
    const [across, down] = [to.At.X - from.At.X, to.At.Y - from.At.Y];
    const points = Array.from({ length: 41 }, (_, index): Point => {
      const part = index / 40;
      const lean = road.Bend * 4 * part * (1 - part);
      return [from.At.X + across * part - down * lean, from.At.Y + 14 + down * part + across * lean];
    });
    return [{ points, walked: from.State === "visited" && to.State === "visited" }];
  });
}

/** Trees, grass and low hills round a place, from its own name: they say nothing about it. */
function land(place: Placed, places: Placed[], roads: Road[]): { y: number; drawing: string }[] {
  const random = seeded(seedOf(place.Id));
  const wanted = place.State === "visited" ? 20 : 9;
  const put: Point[] = [];
  for (let tries = 0; put.length < wanted && tries < 400; tries++) {
    const angle = random() * Math.PI * 2;
    const away = 66 + random() ** 0.8 * 105;
    const at: Point = [place.At.X + Math.cos(angle) * away * 1.15, place.At.Y + Math.sin(angle) * away * 0.92];
    const free =
      at[0] > EDGE + 44 && at[0] < WIDTH - EDGE - 44 && at[1] > EDGE + 40 && at[1] < HEIGHT - EDGE - 12 &&
      Math.abs(at[0] - WIDTH / 2) > 26 &&
      !(at[0] < 480 && at[1] < 290) && !(at[0] > 1270 && at[1] > 680) &&
      places.every((other) => Math.abs(at[0] - other.At.X) > 104 || at[1] < other.At.Y - 66 || at[1] - 38 > other.At.Y + 28 + 20 * broken(other.Name).length) &&
      roads.every((road) => road.points.every(([x, y]) => Math.abs(x - at[0]) > 18 || y > at[1] + 7 || y < at[1] - 26)) &&
      put.every((other) => far([other[0], other[1] * 1.35], [at[0], at[1] * 1.35]) > 30);
    if (free) put.push(at);
  }
  const thin = place.State === "visited" ? "" : " thin";
  return put.map(([x, y], index) => ({
    y,
    drawing: `<g class="map-lot${thin}">${index % 6 === 0 ? hill(x, y, 32, 17, random) : index % 6 < 4 ? tree(x, y, 16 + random() * 5, random) : tuft(x, y)}</g>`,
  }));
}

/** One bank of cloud: humps along the top, a few curls, and lines in its shadow. */
function cloud(x: number, y: number, width: number, random: Random): string {
  const humps = 4 + Math.floor(random() * 2);
  const tops = Array.from({ length: humps + 1 }, (_, index): Point => {
    const part = index / humps;
    return [x - width / 2 + width * part, y - Math.max(0, Math.sin(Math.PI * part)) ** 0.7 * width * (0.24 + random() * 0.08)];
  });
  const over = tops
    .slice(1)
    .map((top, index) => {
      const round = short(far(tops[index], top) * 0.56);
      return `A${round} ${round} 0 0 1 ${short(top[0])} ${short(top[1])}`;
    })
    .join("");
  const start = `${short(tops[0][0])} ${short(tops[0][1])}`;
  const bank = `M${start}${over}Q${short(x)} ${short(y + width * 0.1)} ${start}Z`;
  const curls = tops
    .slice(1, -1)
    .map((top) => {
      const size = width * (0.07 + random() * 0.04);
      return `M${short(top[0])} ${short(top[1])}q${short(size * 0.9)} ${short(size * 0.3)} ${short(size * 0.5)} ${short(size * 1.15)}`;
    })
    .join("");
  const under = [0, 1, 2, 3].map((row) => `M${short(x + width * (0.02 + row * 0.06))} ${short(y - 2 - row * 3.6)}h${short(width * (0.36 - row * 0.07))}`).join("");
  return `${path("map-cloud-shade", bank, ' transform="translate(5 9)"')}${path("map-cloud", bank)}${path("map-ink fine soft", curls + under)}`;
}

/** The clouds, the same in every book, but for where the party has seen the ground: round its places and along its roads. */
function shroud(places: Placed[], roads: Road[]): string {
  const random = seeded(29);
  const open: { at: Point; wide: number }[] = [
    ...places.filter((place) => place.State !== "heard").map((place) => ({ at: [place.At.X, place.At.Y - 12] as Point, wide: place.State === "visited" ? 150 : 92 })),
    ...roads.flatMap((road) => road.points.filter((_, index) => index % 4 === 0).map((at) => ({ at, wide: 22 }))),
  ];
  const banks: string[] = [];
  for (let row = 0; row < 23; row++) {
    for (let x = EDGE - 30 + random() * 60; x < WIDTH + 40; ) {
      const width = 96 + random() ** 1.7 * 132;
      const at: Point = [x + width * 0.3, EDGE + 8 + row * 40 + (random() - 0.5) * 20];
      const drawing = cloud(at[0], at[1], width, random);
      if (open.every((hole) => far([at[0], at[1] - width * 0.14], hole.at) > hole.wide + width * 0.3)) banks.push(drawing);
      x += width * 0.74;
    }
  }
  return banks.join("");
}

// ---------- The sheet ----------

function frame(): string {
  const [width, height] = [WIDTH - EDGE * 2, HEIGHT - EDGE * 2];
  const [across, down] = [(width + 18) / 32, (height + 18) / 20];
  const [left, top] = [EDGE - 9, EDGE - 9];
  const odd = (count: number) => Array.from({ length: count / 2 }, (_, index) => index * 2 + 1);
  const ticks =
    odd(32).map((index) => [top, EDGE + height + 3].map((y) => `M${short(left + across * index)} ${y}h${short(across)}v6h${short(-across)}Z`).join("")).join("") +
    odd(20).map((index) => [left, EDGE + width + 3].map((x) => `M${x} ${short(top + down * index)}v${short(down)}h6v${short(-down)}Z`).join("")).join("");
  const rules = [[0, 1.6], [3, 0.8], [9, 1.2], [14, 2.6]]
    .map(([out, thick]) => `<rect class="map-ink" x="${EDGE - out}" y="${EDGE - out}" width="${width + out * 2}" height="${height + out * 2}" style="stroke-width:${thick}"/>`)
    .join("");
  return path("map-solid", ticks) + rules;
}

const scroll =
  path("map-shape map-scroll", "M14 0H352q-9 10-9 24V152q0 14 9 24H14q9-10 9-24V24Q23 10 14 0Z") +
  path("map-shape map-scroll-end", "M14 0q-16 2-14 15 3 11 14 9h9Q23 10 14 0ZM14 176q-16-2-14-15 3-11 14-9h9q0 14-9 24ZM352 0q16 2 14 15-3 11-14 9h-9q0-14 9-24ZM352 176q16-2 14-15-3-11-14-9h-9q0 14 9 24Z") +
  path("map-ink fine", "M30 7H336M30 169H336M62 84h112M192 84h112") +
  path("map-solid", "M183 78l5 6-5 6-5-6Z") +
  `<g transform="translate(112 132) scale(.62)">${roofs}</g><g transform="translate(254 132) scale(.62)" class="map-lot thin">${roofs}</g>` +
  '<text class="map-title" x="183" y="46" text-anchor="middle"></text><text x="183" y="70" class="map-note">as far as we have come</text>' +
  '<text x="112" y="157" class="map-note small">we have been</text><text x="254" y="157" class="map-note small">in sight</text>';

function compass(): string {
  const at = (angle: number, away: number) => `${short(Math.sin(angle) * away)} ${short(-Math.cos(angle) * away)}`;
  const point = (degrees: number, long: number, wide: number) => {
    const angle = (degrees * Math.PI) / 180;
    return path("map-shape", `M0 0L${at(angle, long)}L${at(angle + 0.785, wide)}Z`) + path("map-solid", `M0 0L${at(angle, long)}L${at(angle - 0.785, wide)}Z`);
  };
  const rays = Array.from({ length: 32 }, (_, index) => `M${at((index * Math.PI) / 16, 44)}L${at((index * Math.PI) / 16, 50)}`).join("");
  return (
    `<circle class="map-shape" r="50"/><circle class="map-ink fine" r="44"/>${path("map-ink fine", rays)}` +
    [45, 135, 225, 315].map((degrees) => point(degrees, 43, 12)).join("") +
    [0, 90, 180, 270].map((degrees) => point(degrees, 63, 15)).join("") +
    '<circle class="map-shape" r="5"/><text class="map-label" y="-68" font-size="24">N</text>'
  );
}

function sheet(view: StoryView["Map"], places: Placed[], party: MapSpot | undefined, title: string): SVGSVGElement {
  const roads = roadsOf(view, new Map(places.map((place) => [place.Id, place])));
  const uncovered = places.filter((place) => place.State !== "heard");
  const drawings = uncovered
    .flatMap((place) => [
      ...land(place, places, roads),
      { y: place.At.Y + 12, drawing: `<g class="map-lot${place.State === "visited" ? "" : " thin"}" transform="translate(${place.At.X} ${place.At.Y})">${roofs}</g>` },
    ])
    .sort((one, other) => one.y - other.y);
  const map = svg(`<svg viewBox="0 0 ${WIDTH} ${HEIGHT}" class="map-sheet" role="group" aria-label="The map, as far as the party knows it">
    <defs>
      <linearGradient id="map-puff" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#faf3df"/><stop offset=".6" stop-color="#f1e5c8"/><stop offset="1" stop-color="#dccaa0"/></linearGradient>
      <filter id="map-hand" x="-2%" y="-2%" width="104%" height="104%"><feTurbulence type="fractalNoise" baseFrequency=".045" numOctaves="2" seed="4" result="noise"/><feDisplacementMap in="SourceGraphic" in2="noise" scale="2.6" xChannelSelector="R" yChannelSelector="G"/></filter>
      <clipPath id="map-inside"><rect x="${EDGE}" y="${EDGE}" width="${WIDTH - EDGE * 2}" height="${HEIGHT - EDGE * 2}"/></clipPath>
    </defs>
    <g clip-path="url(#map-inside)">
      <g filter="url(#map-hand)">${roads.map((road) => path(`map-road${road.walked ? " walked" : ""}`, line(road.points.slice(1, -1).filter((at) => far(at, road.points[0]) > 40 && far(at, road.points[40]) > 40)))).join("")}${drawings.map((one) => one.drawing).join("")}</g>
      ${shroud(places, roads)}
    </g>
    ${frame()}<g transform="translate(66 64)">${scroll}</g><g transform="translate(1352 786)">${compass()}</g>
    ${party ? `<g class="map-party" transform="translate(${party.X} ${party.Y})">${travellers}</g>` : ""}
  </svg>`);
  map.removeAttribute("aria-hidden"); // `svg` makes ornaments; the places on this one are buttons
  const heading = map.querySelector<SVGTextElement>(".map-title")!;
  heading.textContent = title;
  heading.setAttribute("font-size", String(short(Math.min(35, 640 / Math.max(1, title.length)))));
  map.append(...places.map(spot));
  return map;
}

/** A long name on two lines or more, as Layout.lines counts them. */
function broken(name: string): string[] {
  const size = name.length / Math.max(1, Math.ceil(name.length / 18));
  return name.split(" ").reduce<string[]>((rows, word) => {
    const longer = `${rows.at(-1)} ${word}`;
    return rows.length && longer.length <= size + 5 ? [...rows.slice(0, -1), longer] : [...rows, word];
  }, []);
}

const known = { visited: "we have been here", sight: "in sight", heard: "we have heard of it" };

/** A place's name and the ground a click may fall on. */
function spot(place: Placed): SVGElement {
  const group = svg(
    `<svg><g class="map-spot" role="button" tabindex="0" transform="translate(${place.At.X} ${place.At.Y})"><rect x="-76" y="-66" width="152" height="118"/><ellipse class="map-ring" cx="0" cy="-8" rx="84" ry="58"/><text class="map-label" y="42"></text></g></svg>`,
  ).firstElementChild as SVGElement;
  group.dataset.place = place.Id;
  group.classList.add(place.State, ...(place.Here ? ["here"] : []));
  group.setAttribute("aria-label", `${place.Name}, ${place.Here ? "we are here" : known[place.State]}`);
  group.querySelector("text")!.append(
    ...broken(place.Name).map((row, index) => {
      const text = document.createElementNS("http://www.w3.org/2000/svg", "tspan");
      text.setAttribute("x", "0");
      text.setAttribute("dy", index ? "20" : "0");
      text.textContent = row;
      return text;
    }),
  );
  return group;
}

// ---------- The slip: what the party knows of one place ----------

/** "page 4", "pages 1 to 3 and 8": each run of pages is a link to its first. */
function pageLinks(pages: number[], actions: MapActions): Child[] {
  const runs = pages.reduce<[number, number][]>((all, page) => {
    const last = all.at(-1);
    return last && last[1] === page - 1 ? [...all.slice(0, -1), [last[0], page]] : [...all, [page, page]];
  }, []);
  const links = runs.flatMap(([first, last], index): Child[] => {
    const link = el("button", { type: "button", class: "map-page", "data-page": first, text: first === last ? `${first}` : `${first} to ${last}` });
    link.addEventListener("click", () => actions.goToPage(first));
    return [index === 0 ? null : index === runs.length - 1 ? " and " : ", ", link];
  });
  return [pages.length === 1 ? "page " : "pages ", ...links];
}

const listed = (names: string[]) => (names.length < 2 ? names.join("") : `${names.slice(0, -1).join(", ")} or ${names.at(-1)}`);

/** What the slip of a place tells. `look` turns to another place: the end of a way is a link, on whichever sheet it is. */
function about(place: MapPlace, view: StoryView, actions: MapActions, look: (id: string) => void): Child[] {
  const from = view.Map.Places.filter((other) => other.Ways.some((way) => way.To === place.Id));
  // Why there is no button: the way is not known, or it leaves from somewhere else.
  const barred =
    place.State === "heard"
      ? "The way there is not known yet."
      : place.State === "sight" && !from.some((other) => other.Here)
        ? `The way there leaves from ${listed(from.map((other) => other.Name))}.`
        : "We cannot set out for it now.";
  const go = el("button", { type: "button", class: "map-go", "data-go": place.Id, text: place.State === "visited" ? "Go back there" : "Go there" });
  go.addEventListener("click", () => actions.command(`We go ${place.State === "visited" ? "back " : ""}to ${place.Name}.`));
  const end = (to: string, name: string) => {
    const link = el("button", { type: "button", class: "map-page", text: name });
    link.addEventListener("click", () => look(to));
    return link;
  };
  return [
    el("h3", { class: "map-slip-name", text: place.Name }),
    el(
      "p",
      { class: "map-when" },
      ...(place.State === "visited"
        ? [place.Here ? "We are here \u00b7 " : "We were here on ", ...pageLinks(place.Pages, actions)]
        : [place.State === "sight" ? "We have not been there" : "We have only heard of it"]),
    ),
    place.Description ? el("p", { class: "map-what", text: place.Description }) : null,
    place.Ways.length
      ? el("ul", { class: "map-ways", "aria-label": "Ways out" }, ...place.Ways.map((way) => el("li", {}, el("i", { text: way.Label }), " \u2192 ", end(way.To, way.ToName))))
      : null,
    place.Here || view.Ended ? null : place.SetOut ? go : el("p", { class: "map-barred", text: barred }),
  ];
}

// ---------- The panel ----------

/** The map as the Places ribbon opens it: a sheet, a slip for the place that is clicked, and the way to the other sheets. */
export function mapPanel(view: StoryView, actions: MapActions): HTMLElement[] {
  const places = view.Map.Places;
  const placed = places.filter((place): place is Placed => place.At !== undefined);
  const last = Math.max(1, ...placed.map((place) => place.At.Sheet));
  const slip = el("section", { class: "map-slip", hidden: true, "aria-live": "polite" });
  const pane = el("div", { class: "map-pane" });
  const small = matchMedia("(max-width: 800px), (max-aspect-ratio: 1/1)");
  // Drawn again while it is open (a page or a picture came): the sheet, the slip, the scroll and the focus are kept.
  const before = document.querySelector<HTMLElement>(".map");

  let number = 0;
  let map: SVGSVGElement;
  const spotAt = (id: string | undefined) => (id ? map.querySelector<SVGElement>(`[data-place="${CSS.escape(id)}"]`) : null);

  const turner = (by: number, label: string, arrow: string) => {
    const button = el("button", { type: "button", class: `map-turn ${by < 0 ? "back" : "on"}`, "aria-label": label, text: arrow });
    button.addEventListener("click", () => {
      turnTo(number + by);
      if (button.hidden) root.querySelector<HTMLElement>(".map-turn:not([hidden])")?.focus();
    });
    return button;
  };
  const back = turner(-1, "The sheet before", "\u2039");
  const on = turner(1, "The next sheet", "\u203a");
  const which = el("p", { class: "map-which", "aria-live": "polite", hidden: last === 1 });

  const shut = () => {
    if (slip.contains(document.activeElement)) spotAt(root.dataset.open)?.focus();
    spotAt(root.dataset.open)?.classList.remove("open");
    delete root.dataset.open;
    slip.hidden = true;
  };

  const turnTo = (to: number) => {
    if (to === number) return;
    if (number) shut();
    number = to;
    root.dataset.sheet = String(number);
    map = sheet(view.Map, placed.filter((place) => place.At.Sheet === number), view.Map.Party?.Sheet === number ? view.Map.Party : undefined, view.Header.Title);
    pane.replaceChildren(map);
    [back.hidden, on.hidden] = [number === 1, number === last];
    which.textContent = `Sheet ${number} of ${last}`;
  };

  const show = (id: string) => {
    const place = placed.find((other) => other.Id === id);
    if (!place) return;
    turnTo(place.At.Sheet);
    spotAt(root.dataset.open)?.classList.remove("open");
    const close = el("button", { type: "button", class: "map-shut", "aria-label": "Put the slip away", text: "\u00d7" });
    close.addEventListener("click", shut);
    slip.replaceChildren(close, ...about(place, view, actions, (toward) => { show(toward); spotAt(toward)?.focus(); }).filter((part): part is HTMLElement => part instanceof HTMLElement));
    slip.hidden = false;
    root.dataset.open = id;
    slip.scrollTop = 0;
    spotAt(id)?.classList.add("open");
    // Beside the place, where it covers least of the others (on a narrow screen the sheet slides above it instead).
    const unit = map.getBoundingClientRect().width / WIDTH;
    const [wide, high] = [slip.offsetWidth / unit, slip.offsetHeight / unit];
    const others = [...placed.map((other) => other.At), ...(view.Map.Party ? [view.Map.Party] : [])].filter((at) => at.Sheet === number);
    const covered = (left: number, top: number) =>
      others.reduce((sum, at) => {
        const across = Math.min(at.X + 80, left + wide) - Math.max(at.X - 80, left);
        const down = Math.min(at.Y + 50, top + high) - Math.max(at.Y - 50, top);
        return sum + Math.max(0, across) * Math.max(0, down);
      }, 0);
    const { X: x, Y: y } = place.At;
    const [best] = [
      ...[x + 126, x - 124 - wide].flatMap((left) =>
        [0.5, 0.2, 0.8, 0, 1].map((part) => ({ left, top: Math.max(EDGE + 8, Math.min(HEIGHT - EDGE - high - 8, y - high * part)) })),
      ),
      ...[x - wide / 2, x - 80, x + 80 - wide].flatMap((left) =>
        [y + 76, y - 72 - high].map((top) => ({ left: Math.max(EDGE + 8, Math.min(WIDTH - EDGE - 8 - wide, left)), top })),
      ),
    ]
      .filter((at) => at.left > 8 && at.left + wide < WIDTH - 8 && at.top > 8 && at.top + high < HEIGHT - 8)
      .map((at) => ({ ...at, cost: covered(at.left, at.top) }))
      .sort((one, other) => one.cost - other.cost);
    slip.style.left = `${(best?.left ?? 8) * unit}px`;
    slip.style.top = `${(best?.top ?? EDGE + 8) * unit}px`;
  };

  const spotOf = (event: Event) => (event.target as Element).closest<SVGElement>(".map-spot")?.dataset.place;
  pane.addEventListener("click", (event) => {
    const id = spotOf(event);
    if (id) show(id);
    else if (!small.matches) shut();
  });
  pane.addEventListener("keydown", (event) => {
    const id = spotOf(event);
    if (!id || (event.key !== "Enter" && event.key !== " ")) return;
    event.preventDefault();
    show(id);
    (slip.querySelector<HTMLElement>(".map-go") ?? slip.querySelector<HTMLElement>(".map-shut"))?.focus();
  });

  const elsewhere = places.filter((place) => !place.At); // a name too long for any sheet
  const root = el(
    "div",
    { class: "map" },
    el("h2", { class: "panel-title visually-hidden", text: "The map" }),
    pane,
    back,
    on,
    which,
    slip,
    elsewhere.length ? el("p", { class: "map-elsewhere", text: `Not on the map: ${elsewhere.map((place) => place.Name).join(", ")}` }) : null,
  );
  // Escape puts the slip away first, then the map.
  root.addEventListener("keydown", (event) => {
    if (event.key !== "Escape" || slip.hidden || small.matches) return;
    event.stopPropagation();
    shut();
  });

  turnTo(Math.min(last, Number(before?.dataset.sheet ?? view.Map.Party?.Sheet ?? last)));
  const seen = before?.querySelector(".map-pane");
  const [left, top, open] = [seen?.scrollLeft, seen?.scrollTop, before?.dataset.open];
  const focused = before?.contains(document.activeElement) ? open ?? (document.activeElement as HTMLElement | SVGElement).dataset.place : undefined;

  requestAnimationFrame(() => {
    if (!root.isConnected) return;
    if (before) {
      if (open) show(open);
      pane.scrollTo({ left, top });
      spotAt(focused)?.focus();
      return;
    }
    // On a narrow screen the sheet slides under the thumb: it opens where the party is, with their place's slip.
    const here = placed.find((place) => place.Here);
    if (!small.matches || !here) return;
    show(here.Id);
    const unit = map.getBoundingClientRect().width / WIDTH;
    pane.scrollTo({ left: here.At.X * unit - pane.clientWidth / 2, top: here.At.Y * unit - pane.clientHeight / 2 });
  });
  return [root];
}
