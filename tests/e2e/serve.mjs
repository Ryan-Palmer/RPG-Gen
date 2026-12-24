// Playwright's web server: a fresh copy of the canned story, then the app in fake-engine mode on port 5081
// (5080 is the live app). Runs the built server DLL rather than `dotnet run`, so stopping this process tree
// stops only what the tests started.
import { execFileSync, spawn } from "node:child_process";
import { cpSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "..");
const port = process.env.RPGGEN_E2E_PORT ?? "5081";
// One folder per port: scripts/test.ps1 runs the tests in groups at the same time, each with its own server.
const stories = path.join(root, ".run", `e2e-stories-${port}`);

rmSync(stories, { recursive: true, force: true });
mkdirSync(stories, { recursive: true });
// Every canned story in tests/fixtures (silver-compass: the fake engine's log; cliff-climb: a hurt, prone, frightened rogue).
cpSync(path.join(root, "tests", "fixtures"), stories, { recursive: true });

// Each of their pages is finished, as in play: an empty plot step (#324, Pictures.finishLastPage). Without its line the
// next turn would draw the last page's plate and write its chronicle first.
for (const story of readdirSync(stories)) {
  const pages = readFileSync(path.join(stories, story, "pages.jsonl"), "utf8").split("\n").filter((line) => line.trim());
  const Notebook = { Secrets: [], Agendas: {}, Clocks: [], Pending: [] };
  const lines = pages.map((page) => JSON.stringify({ Number: JSON.parse(page).Number, Notebook }) + "\n");
  writeFileSync(path.join(stories, story, "notebook.jsonl"), lines.join(""));
}

// The character library (#330) starts empty; the tests write its files.
const characters = path.join(root, ".run", `e2e-characters-${port}`);
rmSync(characters, { recursive: true, force: true });

// scripts/test.ps1 has just built it, and two groups must not build at once.
if (!process.env.RPGGEN_E2E_BUILT)
  execFileSync("dotnet", ["build", path.join(root, "src", "RPGGen.Server"), "--nologo", "-v", "q"], { stdio: "inherit" });

const server = spawn(
  "dotnet",
  [
    path.join(root, "src", "RPGGen.Server", "bin", "Debug", "net11.0", "RPGGen.Server.dll"),
    "--urls",
    `http://127.0.0.1:${port}`,
    "--fake",
    "--stories",
    stories,
    "--characters",
    characters,
  ],
  {
    stdio: "inherit",
    env: {
      ...process.env,
      RPGGEN_FAKE_PACE: process.env.RPGGEN_FAKE_PACE ?? "0.3",
      Logging__LogLevel__Default: "Warning",
      // OpenTelemetry's own switch: a test run sends nothing to the dashboard that Ryan reads (#463).
      OTEL_SDK_DISABLED: process.env.OTEL_EXPORTER_OTLP_ENDPOINT ? "false" : "true",
    },
  },
);

const stop = () => {
  if (server.exitCode === null) server.kill();
};
process.on("SIGTERM", stop);
process.on("SIGINT", stop);
process.on("exit", stop);
server.on("exit", (code) => process.exit(code ?? 0));
