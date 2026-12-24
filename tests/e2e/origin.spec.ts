// Requests from another site are refused (#305, #460), as a real browser sends them: a page on localhost is another origin
// to the server on 127.0.0.1.
import { expect, test } from "@playwright/test";

test("another origin's page can neither change a story nor listen to the WebSocket", async ({ page, request, baseURL }) => {
  const count = async () => ((await (await request.get("/api/stories")).json()) as unknown[]).length;
  const before = await count();
  await page.goto(baseURL!.replace("127.0.0.1", "localhost"));
  const got = await page.evaluate(async (server) => {
    // A "simple" request: the browser sends it without asking first, and only hides the answer. A fork of the canned
    // story is on disk before the answer comes.
    await fetch(`${server}/api/stories/silver-compass/fork`, { method: "POST", mode: "no-cors", body: '{"Page":0}' });
    return await new Promise<string>((done) => {
      const socket = new WebSocket(`${server.replace("http", "ws")}/api/voice`);
      socket.onopen = () => done("opened");
      socket.onerror = () => done("refused");
    });
  }, baseURL!);
  expect(got).toBe("refused");
  expect(await count()).toBe(before);
});

test("another origin's page can start no read, nor frame the book, but a link to the book opens", async ({ page, baseURL }) => {
  await page.goto(baseURL!.replace("127.0.0.1", "localhost"));
  const statusOf = async (path: string, act: () => Promise<unknown>) => {
    const answer = page.waitForResponse((response) => response.url() === `${baseURL}${path}`);
    await act();
    return (await answer).status();
  };
  const suggestions = "/api/stories/silver-compass/suggestions";
  expect(await statusOf(suggestions, () => page.evaluate((url) => void fetch(url, { mode: "no-cors" }), baseURL + suggestions))).toBe(403);
  const frame = (url: string) => void document.body.append(Object.assign(document.createElement("iframe"), { src: url }));
  expect(await statusOf("/", () => page.evaluate(frame, `${baseURL}/`))).toBe(403);
  const follow = (url: string) => void Object.assign(document.createElement("a"), { href: url }).click();
  expect(await statusOf("/", () => page.evaluate(follow, `${baseURL}/`))).toBe(200);
});

test("a name pointed at this computer reads nothing", async ({ request, baseURL }) => {
  const port = new URL(baseURL!).port;
  expect((await request.get("/api/stories", { headers: { Host: `example.com:${port}` } })).status()).toBe(403);
});

test("the book's own page still changes and listens, and so does a script with no Origin", async ({ page, request }) => {
  await page.goto("/");
  const got = await page.evaluate(async () => {
    const check = await fetch("/api/stories/check", { method: "POST", headers: { "Content-Type": "application/json" }, body: "{}" });
    const socket = await new Promise<string>((done) => {
      const voice = new WebSocket(`ws://${location.host}/api/voice`);
      voice.onopen = () => done("opened");
      voice.onerror = () => done("refused");
    });
    return { status: check.status, socket };
  });
  expect(got.socket).toBe("opened");
  expect(got.status).not.toBe(403);
  expect((await request.post("/api/stories/check", { data: {} })).status()).not.toBe(403);
});
