// A stand-in for a program that is starting or stuck: node half.mjs <port> [hang|500|ok] [seconds until it is well]
// hang: it listens and never answers. 500: it answers with an error. After the seconds it answers 200.
import http from "node:http";
const [port, how = "hang", well = "Infinity"] = process.argv.slice(2);
const started = Date.now(), seen = [];
http.createServer((request, response) => {
  if (request.url === "/seen") return response.end(JSON.stringify(seen));
  seen.push(request.method + " " + request.url);
  if (how === "ok" || Date.now() - started > Number(well) * 1000) return response.end("{}");
  if (how === "500") return (response.writeHead(500), response.end("still starting"));
}).listen(Number(port), "127.0.0.1");
