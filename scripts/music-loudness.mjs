// The loudness (LUFS, ITU-R BS.1770 with its gate) of each audio file named on the command line, one per line, for the
// music listening test (#47). Chromium decodes them, as the page that plays them does: Playwright's, no download.
import { readFile } from "node:fs/promises";
import { chromium } from "@playwright/test";

const browser = await chromium.launch();
const page = await browser.newPage();

for (const file of process.argv.slice(2)) {
  const sound = (await readFile(file)).toString("base64");
  const loudness = await page.evaluate(async (sound) => {
    const rate = 48000;
    const bytes = Uint8Array.from(atob(sound), (letter) => letter.charCodeAt(0));
    const clip = await new OfflineAudioContext(2, 1, rate).decodeAudioData(bytes.buffer);
    const context = new OfflineAudioContext(clip.numberOfChannels, clip.length, rate);
    const source = new AudioBufferSourceNode(context, { buffer: clip });
    // The standard's two filters: the head's lift of high notes, and less weight for the very low ones (Q in dB).
    const head = new BiquadFilterNode(context, { type: "highshelf", frequency: 1682, gain: 4 });
    const low = new BiquadFilterNode(context, { type: "highpass", frequency: 38.1, Q: -6 });
    source.connect(head).connect(low).connect(context.destination);
    source.start();
    const heard = await context.startRendering();
    const channels = Array.from({ length: heard.numberOfChannels }, (_, index) => heard.getChannelData(index));

    // Power of blocks of 400 ms, one every 100 ms.
    const powers = [];
    for (let start = 0; start + 0.4 * rate <= heard.length; start += 0.1 * rate) {
      let sum = 0;
      for (const channel of channels) for (let at = start; at < start + 0.4 * rate; at++) sum += channel[at] ** 2;
      powers.push(sum / (0.4 * rate));
    }
    const level = (powers) => -0.691 + 10 * Math.log10(powers.reduce((a, b) => a + b, 0) / powers.length);
    const above = (floor) => powers.filter((power) => level([power]) > floor);
    const loud = above(-70);
    return level(above(Math.max(-70, level(loud) - 10)));
  }, sound);
  console.log(loudness.toFixed(2));
}

await browser.close();
