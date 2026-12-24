// Playwright against the server in fake-engine mode (no GPU, canned pages) on 127.0.0.1:5081.
// Run: npm run test:e2e   (set PLAYWRIGHT_BROWSERS_PATH=I:\.cache\ms-playwright; C: is nearly full)
import { defineConfig, devices } from "@playwright/test";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const port = Number(process.env.RPGGEN_E2E_PORT ?? 5081);

export default defineConfig({
  testDir: here,
  outputDir: path.join(here, "test-results"),
  fullyParallel: false,
  workers: 1, // the tests share one story folder and take turns in it
  retries: 0,
  // Limits for a machine with every core busy (#361): a wait ends as soon as what it waits for is there, so they cost a
  // passing test nothing. A test gives a limit of its own only when the time itself is what it checks.
  timeout: 180_000,
  expect: { timeout: 45_000 },
  // In CI (GitHub Actions sets CI) also an HTML report, uploaded when a test fails.
  reporter: process.env.CI
    ? [["list"], ["html", { open: "never", outputFolder: path.join(here, "playwright-report") }]]
    : [["list"]],
  use: {
    baseURL: `http://127.0.0.1:${port}`,
    trace: "retain-on-failure",
  },
  projects: [
    {
      name: "chromium",
      use: {
        ...devices["Desktop Chrome"],
        viewport: { width: 1440, height: 900 },
        deviceScaleFactor: 1,
        // The storyteller's voice (#14) plays as soon as a page is read, as it would after the reader's first click.
        // A fake microphone that beeps, allowed without asking, for push-to-talk (#45): the headless shell answers
        // getUserMedia "Not supported" without both.
        launchOptions: { args: ["--autoplay-policy=no-user-gesture-required", "--use-fake-device-for-media-stream", "--use-fake-ui-for-media-stream"] },
      },
    },
  ],
  webServer: {
    command: "node serve.mjs",
    cwd: here,
    url: `http://127.0.0.1:${port}/api/stories`,
    reuseExistingServer: false,
    timeout: 180_000,
    stdout: "pipe",
    stderr: "pipe",
  },
});
