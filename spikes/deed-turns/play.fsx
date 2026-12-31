/// One last act played on from a saved story, on the real server (docs/design/deed-turns.md): a copy of the story, told another way from
/// `page`, then one turn for each line of the words file. No pictures and no voice. The pages go to a file outside the repo.
/// dotnet fsi spikes/deed-turns/play.fsx <server folder> <stories folder> <story> <page, or -> <words file> <out file>      (LM Studio)
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
/// A free port, so that a server of somebody else is never taken for ours.
let port =
    use listener = new Net.Sockets.TcpListener(Net.IPAddress.Loopback, 0)
    listener.Start()
    (listener.LocalEndpoint :?> Net.IPEndPoint).Port

let address = $"http://127.0.0.1:{port}"
let root = DirectoryInfo(args[1]).FullName
let http = new HttpClient(BaseAddress = Uri address, Timeout = TimeSpan.FromMinutes 15.0)

let server =
    let start = ProcessStartInfo(Path.Combine(DirectoryInfo(args[0]).FullName, "RPGGen.Server.exe"))

    for argument in [ "--urls"; address; "--stories"; root; "--comfy"; "off"; "--voice"; "off" ] do
        start.ArgumentList.Add argument

    start.RedirectStandardOutput <- true
    start.RedirectStandardError <- true
    let started = Process.Start start
    started.OutputDataReceived.Add(fun line -> if not (isNull line.Data) then File.AppendAllText(args[5] + ".server.txt", line.Data + "\n"))
    started.ErrorDataReceived.Add(fun line -> if not (isNull line.Data) then File.AppendAllText(args[5] + ".server.txt", line.Data + "\n"))
    started.BeginOutputReadLine()
    started.BeginErrorReadLine()
    started

let rec ready tries =
    let isUp = try http.GetAsync("/api/stories").Result.IsSuccessStatusCode with _ -> false

    if server.HasExited then failwith "our server stopped"
    elif isUp then ()
    elif tries = 0 then failwith "the server did not answer"
    else
        Threading.Thread.Sleep 1000
        ready (tries - 1)

let post (path: string) (body: string) =
    use content = new StringContent(body, Encoding.UTF8, "application/json")
    let answer = http.PostAsync(path, content).Result
    int answer.StatusCode, answer.Content.ReadAsStringAsync().Result

let pagesOf id =
    match Store.load (Store.StoriesRoot root) id with
    | Ok story -> story.Pages
    | Error error -> failwithf "%A" error

let told (page: Page) =
    let rolls =
        page.Rolls
        |> List.choose (function
            | Checked(CharacterId who, _, dc, roll, won) -> Some $"{who} {roll.Total}/{dc} {won}"
            | Contested(CharacterId who, _, _, _, won) -> Some $"{who} contest {won}"
            | Attacked(CharacterId who, _, _, _, _, hit, _, _) -> Some $"{who} attack {hit}"
            | _ -> None)
        |> String.concat "; "

    let plan =
        Evolve.pageEvents page
        |> List.filter (fun event ->
            event.IsMomentFaced || event.IsActEnded || event.IsActBegan || event.IsBeatReached || event.IsBeatGiven || event.IsBookClosed || event.IsMomentWeighed || event.IsFightBegan || event.IsFightEnded)
        |> List.map (sprintf "%A")
        |> String.concat "\n   "

    let acts = page.Actions |> List.map (fun action -> action.Intent) |> String.concat " | "
    let deeds = page.Timings |> Map.toList |> List.filter (fst >> _.StartsWith("deed")) |> List.map (sprintf "%A") |> String.concat " "
    let seconds name = page.Timings |> Map.tryFind name |> Option.defaultValue nan
    let resolved, total = seconds "resolve", seconds "total"
    $"== {page.Number}\nTYPED: {page.Input}\nACTS: {acts}\nROLLS: {rolls}\nPLAN: {plan}\nDEEDS: {deeds} resolve {resolved} total {total}\nBEAT: {page.Beat}\n\n{page.Narration}\n"

try
    ready 60

    let id =
        if args[3] = "-" then
            args[2]
        else
            let status, body = post $"/api/stories/{args[2]}/fork" (sprintf "{\"Page\": %s}" args[3])
            printfn "fork %d" status
            use json = System.Text.Json.JsonDocument.Parse body
            json.RootElement.EnumerateObject() |> Seq.find (fun field -> field.Name.ToLowerInvariant() = "id") |> _.Value.GetString()

    printfn "story %s" id
    let from = (pagesOf id).Length

    for words in File.ReadAllLines args[4] |> Array.filter (String.IsNullOrWhiteSpace >> not) do
        if not (StoryArc.closed (Evolve.ofPages (pagesOf id))) then
            let count = (pagesOf id).Length
            let status, _ = post $"/api/stories/{id}/turns" (Json.serialize {| Input = words |})

            if (pagesOf id).Length = count then
                let again, body = post $"/api/stories/{id}/turns" (Json.serialize {| Input = words; Answering = true |})
                printfn "answered: %d %s" again (body.Substring(0, min 200 body.Length))

            printfn "turn %d: %d pages" status (pagesOf id).Length

    // The last page's plot step runs after the page: the next request would wait for it.
    Threading.Thread.Sleep 20000
    File.AppendAllLines(args[5], pagesOf id |> List.skip from |> List.map told)
finally
    server.Kill true
