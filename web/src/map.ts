// The book's map (#340, docs/design/map.md): an open spread of ink under drawn clouds. The server sends only what is
// uncovered (Chart.ofPages) and where each place stands; everything here is drawn by code from that, so neither the hills
// nor the clouds can tell what is still hidden. Names are model output: they are set as text, never as markup.
import type { MapPlace, MapSpot, StoryView } from "./api.js";
import { far, groundOf, line, lot, mark, path, seeded, seedOf, short, travellers } from "./engrave.js";
import type { Point, Random } from "./engrave.js";
import { button, el, svg, type Child } from "./dom.js";

export interface MapActions {
  goToPage: (page: number) => void;
  /** Set out for a place (#348). */
  travel: (to: string, name: string, back: boolean) => void;
  /** The page has the party at a place near by, and the map does not: set it there (#589). */
  already: (at: string, name: string) => void;
}

// The sheet of Core/Layout.fs.
const WIDTH = 1500;
const HEIGHT = 940;
const EDGE = 46;

// ---------- The land, the roads and the clouds ----------

type Placed = MapPlace & { At: MapSpot };
interface Road { points: Point[]; walked: boolean; passage: boolean; /** Drawn to both its ends. */ whole?: boolean; /** Nobody gets through (#567). */ shut?: boolean }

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
    return [{ points, walked: from.State === "visited" && to.State === "visited", passage: from.Kind === "under" && to.Kind === "under", shut: road.Shut }];
  });
}

/** A name inside a sentence: "the High Moors". */
const within = (name: string) => name.replace(/^The /, "the ");

/** A road to another region, with its words and the room they take together. */
interface Away extends Road { label: string; at: Point; anchor: string; box: number[] }

/** A road to another region: straight to the nearest edge that no place or ornament is in the way of. None: the slips tell it. */
function roadOut(from: Placed, region: string, places: Placed[], party: MapSpot | undefined, others: Away[]): Away | undefined {
  const { X: x, Y: y } = from.At;
  const label = `to ${within(region)}`;
  const wide = label.length * 9.5;
  const under = y + 26 + 20 * broken(from.Name).length;
  const [left, right, top, bottom] = [EDGE + 6, WIDTH - EDGE - 6, EDGE + 6, HEIGHT - EDGE - 6];
  const ways: { start: Point; end: Point; at: Point; anchor: string }[] = [
    // Beside the place the words stand over the road, or under the place's name.
    ...[y - 16, under + 22].flatMap((row): { start: Point; end: Point; at: Point; anchor: string }[] => [
      { start: [x - 54, y], end: [left, y], at: [left + 8, row], anchor: "start" },
      { start: [x + 54, y], end: [right, y], at: [right - 8, row], anchor: "end" },
    ]),
    { start: [x, y - 60], end: [x, top], at: [x + 14, top + 26], anchor: "start" },
    { start: [x, under + 8], end: [x, bottom], at: [x + 14, bottom - 14], anchor: "start" },
  ];
  const taken = [
    ...places.filter((place) => place !== from).map((place) => [place.At.X - 96, place.At.Y - 70, place.At.X + 96, place.At.Y + 34 + 20 * broken(place.Name).length]),
    ...(party ? [[party.X - 30, party.Y - 50, party.X + 30, party.Y + 20]] : []),
    ...others.map((other) => other.box),
    [0, 0, 480, 290],
    [1270, 680, WIDTH, HEIGHT],
  ];
  const start = (way: (typeof ways)[number]) => (way.anchor === "end" ? way.at[0] - wide : way.at[0]);
  const free = (way: (typeof ways)[number]) => {
    const boxes = [
      [Math.min(way.start[0], way.end[0]) - 8, Math.min(way.start[1], way.end[1]) - 8, Math.max(way.start[0], way.end[0]) + 8, Math.max(way.start[1], way.end[1]) + 8],
      [start(way), way.at[1] - 20, start(way) + wide, way.at[1] + 6],
    ];
    const apart = (box: number[], one: number[]) => box[2] < one[0] || box[0] > one[2] || box[3] < one[1] || box[1] > one[3];
    const long = Math.abs(way.end[0] - way.start[0]) + Math.abs(way.end[1] - way.start[1]);
    const outward = (way.end[0] - way.start[0]) * (way.start[0] - x) + (way.end[1] - way.start[1]) * (way.start[1] - y) > 0;
    return outward && long > 36 && start(way) > left && start(way) + wide < right && apart(boxes[1], [x - 70, y - 62, x + 70, under]) && boxes.every((box) => taken.every((one) => apart(box, one)));
  };
  const [best] = ways.filter(free).sort((one, other) => far(one.start, one.end) - far(other.start, other.end));
  if (!best) return undefined;
  const lean = Math.min(26, far(best.start, best.end) * 0.12);
  const flat = best.start[1] === best.end[1];
  const points = Array.from({ length: 41 }, (_, index): Point => {
    const [part, bow] = [index / 40, lean * Math.sin((Math.PI * index) / 40)];
    return [best.start[0] + (best.end[0] - best.start[0]) * part + (flat ? 0 : bow), best.start[1] + (best.end[1] - best.start[1]) * part + (flat ? bow : 0)];
  });
  return { points, walked: true, passage: false, whole: true, label, at: best.at, anchor: best.anchor, box: [
    Math.min(best.start[0], best.end[0], start(best)) - 8, Math.min(best.start[1], best.end[1], best.at[1] - 20) - 8,
    Math.max(best.start[0], best.end[0], start(best) + wide) + 8, Math.max(best.start[1], best.end[1], best.at[1] + 6) + 8,
  ] };
}

/** Most of the places whose kind is known lie under the ground. */
const below = (places: Placed[]) => {
  const told = places.filter((place) => place.Kind && place.Kind !== "other");
  return told.length > 0 && told.filter((place) => place.Kind === "under").length * 2 > told.length;
};

/** The ground round a place, from its own name and its kind. */
function land(place: Placed, places: Placed[], roads: Road[], rock: boolean): { y: number; drawing: string }[] {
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
  return put.map(([x, y]) => ({
    y,
    drawing: `<g class="map-lot${thin}">${groundOf(place.Kind, rock, x, y, random)}</g>`,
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
  `<g transform="translate(112 121) scale(.7)">${mark}</g><g transform="translate(254 121) scale(.7)" class="map-lot thin">${mark}</g>` +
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

/** The bar over the middle of a shut road. */
function bar(road: Road): string {
  const [from, at, to] = [road.points[19]!, road.points[20]!, road.points[21]!];
  const long = 13 / Math.max(1, far(from, to));
  const [across, down] = [(to[0] - from[0]) * long, (to[1] - from[1]) * long];
  return line([[at[0] - down, at[1] + across], [at[0] + down, at[1] - across]]);
}

/** A road, or a passage between two places under the ground: its walls, then its floor. */
function way(road: Road): string {
  const between = line(road.points.slice(1, -1).filter((at) => road.whole || (far(at, road.points[0]) > 40 && far(at, road.points[40]) > 40)));
  const walls = road.passage ? path("map-passage", between) + path("map-passage floor", between) : "";
  return walls + path(`map-road${road.walked ? " walked" : ""}`, between) + (road.shut ? path("map-bar", bar(road)) : "");
}

function sheet(view: StoryView["Map"], places: Placed[], party: MapSpot | undefined, title: string): SVGSVGElement {
  const out = view.Leaving.reduce<Away[]>((all, way) => {
    const from = places.find((place) => place.Id === way.From);
    const road = from && roadOut(from, way.Region, places, party, all);
    return road ? [...all, road] : all;
  }, []);
  const roads = [...roadsOf(view, new Map(places.map((place) => [place.Id, place]))), ...out];
  const rock = below(places);
  const uncovered = places.filter((place) => place.State !== "heard");
  const drawings = uncovered
    .flatMap((place) => [
      ...land(place, places, roads, rock),
      { y: place.At.Y + 12, drawing: `<g class="map-lot${place.State === "visited" ? "" : " thin"}" transform="translate(${place.At.X} ${place.At.Y})">${lot(place.Kind)}</g>` },
    ])
    .sort((one, other) => one.y - other.y);
  const map = svg(`<svg viewBox="0 0 ${WIDTH} ${HEIGHT}" class="map-sheet" role="group" aria-label="The map, as far as the party knows it">
    <defs>
      <linearGradient id="map-puff" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#faf3df"/><stop offset=".6" stop-color="#f1e5c8"/><stop offset="1" stop-color="#dccaa0"/></linearGradient>
      <filter id="map-hand" x="-2%" y="-2%" width="104%" height="104%"><feTurbulence type="fractalNoise" baseFrequency=".045" numOctaves="2" seed="4" result="noise"/><feDisplacementMap in="SourceGraphic" in2="noise" scale="2.6" xChannelSelector="R" yChannelSelector="G"/></filter>
      <clipPath id="map-inside"><rect x="${EDGE}" y="${EDGE}" width="${WIDTH - EDGE * 2}" height="${HEIGHT - EDGE * 2}"/></clipPath>
    </defs>
    <g clip-path="url(#map-inside)">
      <g filter="url(#map-hand)">${roads.map(way).join("")}${drawings.map((one) => one.drawing).join("")}</g>
      ${shroud(places, roads)}
    </g>
    ${frame()}<g transform="translate(66 64)">${scroll}</g><g transform="translate(1352 786)">${compass()}</g>
    ${party ? `<g class="map-party" transform="translate(${party.X} ${party.Y})">${travellers}</g>` : ""}
  </svg>`);
  map.removeAttribute("aria-hidden"); // `svg` makes ornaments; the places on this one are buttons
  const heading = map.querySelector<SVGTextElement>(".map-title")!;
  heading.textContent = title;
  heading.setAttribute("font-size", String(short(Math.min(35, 640 / Math.max(1, title.length)))));
  map.append(
    ...out.map((road) => {
      const [x, y] = road.at;
      return written("text", { class: "map-label map-away", x, y, style: `text-anchor:${road.anchor}` }, road.label);
    }),
    ...places.map(spot),
  );
  return map;
}

/** Words on the sheet, set as text. */
function written(tag: "text" | "tspan", attributes: Record<string, string | number>, words: string): SVGElement {
  const element = document.createElementNS("http://www.w3.org/2000/svg", tag);
  for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, String(value));
  element.textContent = words;
  return element;
}

/** A long name on two lines or more, as Layout.lines counts them. */
function broken(name: string): string[] {
  const size = name.length / Math.max(1, Math.ceil(name.length / 18));
  return name.split(" ").reduce<string[]>((rows, word) => {
    const longer = `${rows.at(-1)} ${word}`;
    return rows.length && longer.length <= size + 5 ? [...rows.slice(0, -1), longer] : [...rows, word];
  }, []);
}

const known = { visited: "we have been here", sight: "we have not been there", heard: "we have heard of it" };

/** How far to slide the sheet sideways, a third of the pane at most, so that its edges cut the fewest names. */
function aside(pane: HTMLElement): number {
  const { left, right, top, bottom } = pane.getBoundingClientRect();
  const names = [...pane.querySelectorAll(".map-label")].map((label) => label.getBoundingClientRect()).filter((name) => name.width && name.bottom > top && name.top < bottom);
  const cut = (by: number) => names.filter((name) => [left, right].some((edge) => name.left - by < edge && name.right - by > edge)).length;
  const slides = Array.from({ length: Math.floor((right - left) / 24) }, (_, step) => [step * 8, step * -8]).flat();
  return slides.reduce((best, by) => (cut(by) < cut(best) ? by : best), 0);
}

/** A place's name and the ground a click may fall on. */
function spot(place: Placed): SVGElement {
  const group = svg(
    `<svg><g class="map-spot" role="button" tabindex="0" transform="translate(${place.At.X} ${place.At.Y})"><rect x="-76" y="-66" width="152" height="118"/><ellipse class="map-ring" cx="0" cy="-8" rx="84" ry="58"/><text class="map-label" y="42"></text></g></svg>`,
  ).firstElementChild as SVGElement;
  group.dataset.place = place.Id;
  group.classList.add(place.State, ...(place.Here ? ["here"] : []));
  group.setAttribute("aria-label", `${place.Name}, ${place.Here ? "we are here" : known[place.State]}`);
  group.querySelector("text")!.append(
    ...broken(place.Name).map((row, index) => written("tspan", { x: 0, dy: index ? 20 : 0 }, row)),
  );
  return group;
}

// ---------- The slip: what the party knows of one place ----------

/** "on page 4", "on pages 1 to 3 and 8", "from the opening to page 1 and on page 8": each run of pages is a link to its
 *  first. `here`: without the first "on", "at" or "from". */
function pageLinks(pages: number[], here: boolean, actions: MapActions): Child[] {
  const runs = pages.reduce<[number, number][]>((all, page) => {
    const last = all.at(-1);
    return last && last[1] === page - 1 ? [...all.slice(0, -1), [last[0], page]] : [...all, [page, page]];
  }, []);
  const link = (page: number, text: string) => button({ class: "map-page", "data-page": page, text }, () => actions.goToPage(page));
  // The opening is page 0, which no reader calls it.
  const opening = runs[0]?.[0] === 0 ? runs[0][1] : undefined;
  const rest = opening === undefined ? runs : runs.slice(1);
  const links = rest.flatMap(([first, last], index): Child[] => [
    index === 0 ? null : index === rest.length - 1 ? " and " : ", ",
    link(first, first === last ? `${first}` : `${first} to ${last}`),
  ]);
  const numbered = links.length ? [rest.length === 1 && rest[0]![0] === rest[0]![1] ? "page " : "pages ", ...links] : [];
  if (opening === undefined) return [here ? null : "on ", ...numbered];
  return [
    here ? null : opening ? "from " : "at ",
    link(0, opening ? `the opening to page ${opening}` : "the opening"),
    ...(numbered.length ? [here ? " and " : " and on ", ...numbered] : []),
  ];
}

const listed = (names: string[]) => (names.length < 2 ? names.join("") : `${names.slice(0, -1).join(", ")} or ${names.at(-1)}`);

/** The map leads from here to the place, but only through a way that is shut. */
function cutOff(place: MapPlace, view: StoryView): boolean {
  const reaches = (mayPass: (way: MapPlace["Ways"][number]) => boolean) => {
    const seen = new Set(view.Map.Places.filter((other) => other.Here).map((other) => other.Id));
    // A set grows while it is walked, so this goes on to every place that it reaches.
    for (const id of seen) for (const way of view.Map.Places.find((other) => other.Id === id)?.Ways ?? []) if (mayPass(way)) seen.add(way.To);
    return seen.has(place.Id);
  };
  return reaches(() => true) && !reaches((way) => !way.Shut);
}

/** What the slip of a place tells. `look` turns to another place: the end of a way is a link, on whichever sheet it is. */
function about(place: MapPlace, view: StoryView, actions: MapActions, look: (id: string) => void): Child[] {
  const drawn = (id: string) => view.Map.Places.some((other) => other.Id === id && other.At);
  const from = view.Map.Places.filter((other) => other.Ways.some((way) => way.To === place.Id));
  // Why there is no button: the way is not known, or it leaves from somewhere else.
  const ways = from.flatMap((other) => other.Ways.filter((way) => way.To === place.Id).map((way) => ({ ...way, From: other })));
  const open = ways.filter((way) => !way.Shut).map((way) => way.From);
  const shut = ways.find((way) => way.Shut);
  // Only a shut way that the party has seen is on the map, so nothing new is told here.
  const barred = shut && !open.length
    ? `The way there from ${shut.From.Name} is shut. ${shut.Shut}`
    : cutOff(place, view)
      ? "The way there is shut."
    : place.State === "heard"
      ? "The way there is not known yet."
      : place.State === "sight" && open.length && !open.some((other) => other.Here)
        ? `The way there leaves from ${listed(open.map((other) => other.Name))}.`
        : "We cannot set out for it now.";
  const go = button({ class: "map-go", "data-go": place.Id, text: place.State === "visited" ? "Go back there" : "Go there" }, () =>
    actions.travel(place.Id, place.Name, place.State === "visited"),
  );
  const already = button({ class: "map-page map-already", text: "We are already there" }, () => actions.already(place.Id, place.Name));
  return [
    el("h3", { class: "map-slip-name", text: place.Name }),
    el(
      "p",
      { class: "map-when" },
      ...(place.State === "visited"
        ? [place.Here ? "We are here \u00b7 " : "We were here ", ...pageLinks(place.Pages, place.Here, actions)]
        : [place.State === "sight" ? "We have not been there" : "We have only heard of it"]),
    ),
    place.FarOff ? el("p", { class: "map-far", text: `${place.FarOff[0]!.toUpperCase()}${place.FarOff.slice(1)}${place.MayBeStopped ? ". Anything may happen." : " from here"}` }) : null,
    place.Description ? el("p", { class: "map-what", text: place.Description }) : null,
    place.Ways.length
      ? el("ul", { class: "map-ways", "aria-label": "Ways out" }, ...place.Ways.map((way) => el("li", {}, el("i", { text: way.Label }), " \u2192 ", drawn(way.To) ? button({ class: "map-page", text: way.ToName }, () => look(way.To)) : way.ToName, way.Shut ? " (shut)" : null)))
      : null,
    place.Here || view.Ended ? null : place.SetOut ? go : el("p", { class: "map-barred", text: barred }),
    place.Near && !view.Ended ? already : null,
  ];
}

// ---------- The panel ----------

/** The map as the Places ribbon opens it: a sheet, a slip for the place that is clicked, and the way to the other sheets. */
export function mapPanel(view: StoryView, actions: MapActions): HTMLElement[] {
  const places = view.Map.Places;
  const placed = places.filter((place): place is Placed => place.At !== undefined);
  const last = Math.max(1, ...placed.map((place) => place.At.Sheet));
  const slip = el("section", { class: "map-slip", hidden: true });
  const pane = el("div", { class: "map-pane" });
  const small = matchMedia("(max-width: 800px), (max-aspect-ratio: 1/1), (max-height: 500px)");
  // Drawn again while it is open (a page or a picture came): the sheet, the slip, the scroll and the focus are kept.
  const before = document.querySelector<HTMLElement>(".map");

  let number = 0;
  let map: SVGSVGElement;
  const spotAt = (id: string | undefined) => (id ? map.querySelector<SVGElement>(`[data-place="${CSS.escape(id)}"]`) : null);

  const turner = (by: number, label: string, arrow: string) => {
    const made = button({ class: `map-turn ${by < 0 ? "back" : "on"}`, "aria-label": label, text: arrow }, () => {
      turnTo(number + by);
      if (made.hidden) root.querySelector<HTMLElement>(".map-turn:not([hidden])")?.focus();
    });
    return made;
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

  const region = () => view.Map.Regions.find((one) => one.Sheet === number)?.Name;

  const turnTo = (to: number) => {
    if (to === number) return;
    if (number) shut();
    number = to;
    root.dataset.sheet = String(number);
    map = sheet(view.Map, placed.filter((place) => place.At.Sheet === number), view.Map.Party?.Sheet === number ? view.Map.Party : undefined, region() ?? view.Header.Title);
    pane.replaceChildren(map);
    [back.hidden, on.hidden] = [number === 1, number === last];
    which.textContent = `${region() ? `${region()}, sheet` : "Sheet"} ${number} of ${last}`;
  };

  const show = (id: string) => {
    const place = placed.find((other) => other.Id === id);
    if (!place) return;
    turnTo(place.At.Sheet);
    spotAt(root.dataset.open)?.classList.remove("open");
    const close = button({ class: "map-shut", "aria-label": "Put the slip away", text: "\u00d7" }, shut);
    slip.replaceChildren(close, ...about(place, view, actions, (toward) => { show(toward); spotAt(toward)?.focus(); }).filter((part): part is HTMLElement => part instanceof HTMLElement));
    slip.setAttribute("aria-label", place.Name);
    slip.hidden = false;
    root.dataset.open = id;
    slip.scrollTop = 0;
    spotAt(id)?.classList.add("open");
    stand(place);
  };

  /** Put the slip where it belongs. */
  const stand = (place: Placed) => {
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
    // The button is told with what the slip says of the place, once.
    const first = slip.querySelector<HTMLElement>(".map-go") ?? slip.querySelector<HTMLElement>(".map-shut");
    const words = slip.querySelectorAll<HTMLElement>(".map-when, .map-far, .map-what, .map-barred");
    words.forEach((part, index) => (part.id = `map-slip-${index}`));
    first?.setAttribute("aria-describedby", Array.from(words, (part) => part.id).join(" "));
    first?.focus();
  });

  // The window's size changed: the sheet did too.
  new ResizeObserver(() => {
    const place = placed.find((other) => other.Id === root.dataset.open);
    if (place && root.isConnected) stand(place);
  }).observe(pane);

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
    pane.scrollLeft += aside(pane);
  });
  return [root];
}
