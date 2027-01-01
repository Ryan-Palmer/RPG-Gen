// The storyteller's loudness (#651): raised, and never clipped.
import { expect, test } from "@playwright/test";

test("the voice comes out about 12 dB louder, and a shout does not clip", async ({ page }) => {
  await page.goto("/");
  const peaks = await page.evaluate(async () => {
    const { louder } = await import("/loud.js" as string);
    const through = async (level: number) => {
      const context = new OfflineAudioContext(1, 48000, 48000);
      const tone = new OscillatorNode(context, { frequency: 180 });
      const gain = new GainNode(context, { gain: level });
      tone.connect(gain).connect(louder(context, context.destination));
      tone.start();
      const out = (await context.startRendering()).getChannelData(0).slice(24000);
      return out.reduce((most, sample) => Math.max(most, Math.abs(sample)), 0);
    };
    return { quiet: (await through(0.05)) / 0.05, shout: await through(0.9) };
  });
  expect(peaks.quiet).toBeGreaterThan(3.5);
  expect(peaks.quiet).toBeLessThan(5);
  expect(peaks.shout).toBeLessThan(1);
});
