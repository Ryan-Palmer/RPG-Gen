// The painted pictures of a story's own things (#649): "the stubborn compass" has one of its own, beside the shared ones in
// /items. The server paints them in the quiet between turns; they are fetched when the Party or the counter opens, and again
// while one is to come.
import { ownThings, paintThingAgain, storyFile, type OwnPicture } from "./api.js";

let story = "";
let things: OwnPicture[] = [];
let waiting: ReturnType<typeof setTimeout> | undefined;
/** By the picture's address: the picture with its paper cleared away. */
const cleared = new Map<string, Promise<string>>();
/** By the thing's id: what is ready to show. */
const ready = new Map<string, string>();

/** How often, and how many times, the server is asked for one that is to come. */
const [every, most] = [3000, 60];

/** The server's picture, with its white paper made clear and its empty edge cut off, as an address of this page's own. */
async function clear(address: string): Promise<string> {
  const image = new Image();
  image.src = address;
  await image.decode();
  const margin = Math.round(image.width * 0.028); // the painter may draw a line round the sheet
  const [width, height] = [image.width - 2 * margin, image.height - 2 * margin];
  const sheet = new OffscreenCanvas(width, height).getContext("2d", { willReadFrequently: true })!;
  sheet.drawImage(image, -margin, -margin);
  const picture = sheet.getImageData(0, 0, width, height);
  const { data } = picture;
  // The paper is not quite white: its colour is the middle one along the top and the bottom.
  const edge = [2, height - 3].flatMap((y) => Array.from({ length: Math.floor(width / 3) }, (_, x) => (y * width + x * 3) * 4));
  const paper = [0, 1, 2].map((channel) => edge.map((at) => data[at + channel]!).sort((a, b) => a - b)[edge.length >> 1]! - 7);
  let [left, right, top, bottom] = [width, 0, height, 0];
  for (let at = 0; at < data.length; at += 4) {
    const colour = [0, 1, 2].map((channel) => Math.min(255, (data[at + channel]! / Math.max(1, paper[channel]!)) * 255));
    const ink = 255 - Math.min(...colour);
    data[at + 3] = ink < 6 ? 0 : ink;
    if (ink >= 6) colour.forEach((value, channel) => (data[at + channel] = 255 - ((255 - value) * 255) / ink));
    if (ink <= 50) continue;
    const [x, y] = [(at / 4) % width, Math.floor(at / 4 / width)];
    [left, right, top, bottom] = [Math.min(left, x), Math.max(right, x), Math.min(top, y), Math.max(bottom, y)];
  }
  if (right <= left || bottom <= top) return address; // nothing on it that we can see
  sheet.putImageData(picture, 0, 0);
  const size = Math.max(right - left, bottom - top) * 1.08;
  const small = new OffscreenCanvas(288, 288);
  const drawing = small.getContext("2d")!;
  drawing.imageSmoothingQuality = "high";
  drawing.drawImage(sheet.canvas, (left + right - size) / 2, (top + bottom - size) / 2, size, size, 0, 0, 288, 288);
  return URL.createObjectURL(await small.convertToBlob());
}

/** Take the server's list. Is anything to be shown that was not? */
async function take(id: string, list: OwnPicture[]): Promise<boolean> {
  things = list;
  const found = await Promise.all(
    list.map(async ({ Id, File }) => {
      if (!File) return false;
      const address = storyFile(id, File);
      if (!cleared.has(address)) cleared.set(address, clear(address));
      const shown = await cleared.get(address)!.catch(() => undefined);
      if (!shown || id !== story || ready.get(Id) === shown) return false;
      ready.set(Id, shown);
      return true;
    }),
  );
  return found.includes(true);
}

/** Look for the pictures of this story's things, and go on while one is to come and `watches()`. `drawn`: show the new ones. */
export function seekPictures(id: string, watches: () => boolean, drawn: () => void, asked = 0): void {
  clearTimeout(waiting);
  if (id !== story) {
    [story, things] = [id, []];
    ready.clear();
  }
  void ownThings(id).then(
    async (list) => {
      if (id !== story) return;
      if (await take(id, list)) drawn();
      clearTimeout(waiting);
      if (asked < most && watches() && things.some((thing) => thing.ToCome)) waiting = setTimeout(() => watches() && seekPictures(id, watches, drawn, asked + 1), every);
    },
    () => undefined, // the shared pictures do
  );
}

/** This thing's own picture, when it has one that is painted. */
export const ownPicture = (id: string): string | undefined => ready.get(id);

/** Has this thing a picture of its own, painted or to come? */
export const hasOwn = (id: string): OwnPicture | undefined => things.find((thing) => thing.Id === id);

export async function paintAgain(id: string): Promise<void> {
  things = await paintThingAgain(story, id);
}
