/// Turns on a real server, for docs/design/deed-turns.md section 8 (no pictures, no voice; LM Studio). Pages go outside the repo.
/// dotnet fsi spikes/deed-turns/lead.fsx <server folder> <stories folder> <lines file> <out file> <lead | forks | whole | next>
/// Lines file: story | mark | typed words. lead: each story's lines in turn until something stands before the heroes. forks: each line
/// alone, in a fork from the story's last page. whole: all of a story's lines in one fork, until the book closes. next: the first
/// field is a closed story; the book after it is begun, and its plan is set beside the old one's.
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
/// Shared, so that the counts can be read while it runs.
let say (line: string) =
    use file = new StreamWriter(new FileStream(args[3], FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
    file.WriteLine line

let server =
    let start = ProcessStartInfo(Path.Combine(DirectoryInfo(args[0]).FullName, "RPGGen.Server.exe"))

    for argument in [ "--urls"; address; "--stories"; root; "--comfy"; "off"; "--voice"; "off" ] do
        start.ArgumentList.Add argument

    start.RedirectStandardOutput <- true
    start.RedirectStandardError <- true
    let started = Process.Start start
    let note (line: DataReceivedEventArgs) = if not (isNull line.Data) then lock args (fun () -> File.AppendAllText(args[3] + ".server.txt", line.Data + "\n"))
    started.OutputDataReceived.Add note
    started.ErrorDataReceived.Add note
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

let worldOf id = Evolve.ofPages (pagesOf id)

let told (page: Page) =
    let plan =
        Evolve.pageEvents page
        |> List.filter (fun event ->
            event.IsMomentFaced || event.IsActEnded || event.IsBeatReached || event.IsBookClosed || event.IsMomentWeighed || event.IsFightBegan || event.IsFightEnded)
        |> List.map (fun event -> (sprintf "%A" event).Replace("\n", " "))
        |> String.concat "\n   "

    let acts = page.Actions |> List.map (fun action -> $"{action.Actor}: {action.Intent} [%A{action.Kind}]".Replace("\n", " ")) |> String.concat "\n   "
    $"-- page {page.Number}\nTYPED: {page.Input}\nACTS: {acts}\nPLAN: {plan}\n{page.Narration}\n"

/// One turn; asked something first, the words go in as they are. The pages it made.
let turn id (words: string) =
    let before = pagesOf id
    let status, body = post $"/api/stories/{id}/turns" (Json.serialize {| Input = words |})

    if (pagesOf id).Length = before.Length then
        say $"asked ({status}): {body.Substring(0, min 300 body.Length)}"
        post $"/api/stories/{id}/turns" (Json.serialize {| Input = words; Answering = true |}) |> ignore

    let made = pagesOf id |> List.skip before.Length
    made |> List.iter (told >> say)
    made

/// "id@page": from that page and not from the last.
let fork (story: string) =
    let id, last =
        match story.Split '@' with
        | [| id; page |] -> id, int page
        | _ -> story, (pagesOf story |> List.last).Number

    let _, body = post $"/api/stories/{id}/fork" (sprintf "{\"Page\": %d}" last)
    use json = Json.JsonDocument.Parse body
    json.RootElement.EnumerateObject() |> Seq.find (fun field -> field.Name.ToLowerInvariant() = "id") |> _.Value.GetString()

let lines =
    [ for line in File.ReadAllLines args[2] do
          match line.Split([| '|' |], 3) |> Array.map _.Trim() with
          | [| story; mark; words |] -> story, mark, words
          | _ -> () ]

try
    ready 60

    for story, own in lines |> List.groupBy (fun (story, _, _) -> story) do
        say $"\n######## {story}"

        match args[4] with
        | "lead" ->
            for _, _, words in own do
                if (Deeds.facing (worldOf story)).IsNone && (worldOf story).Combat.IsNone then
                    turn story words |> ignore

            // The last page's plot step runs after it.
            Threading.Thread.Sleep 15000
            let world = worldOf story
            say (sprintf "STANDS: %A" (Deeds.facing world |> Option.map (fun facing -> facing.Told |> Option.map _.What, facing.Owners |> List.map _.Name)))
            say (sprintf "HERE: %s" (world.Characters.Values |> Seq.filter (fun who -> who.Location = world.PartyLocation) |> Seq.map (fun who -> $"{who.Name} {who.Hp.Current}/{who.Hp.Max} {who.Attitude}") |> String.concat "; "))
        | "forks" ->
            for _, mark, words in own do
                let id = fork story
                say $"== {mark} ({id})"

                try
                    turn id words |> ignore
                with error -> say $"failed: {error.Message}"
        | "next" ->
            let status, _ = post $"/api/stories/{story}/sequel" "{}"

            let made =
                Directory.GetDirectories root
                |> Array.map Path.GetFileName
                |> Array.filter (fun id ->
                    let header = Path.Combine(root, id, "story.json")
                    File.Exists header && (File.ReadAllText header).Contains "\"Follows\"" && (File.ReadAllText header).Contains story)
                |> Array.tryLast

            say $"next book ({status}): {made}"

            match made with
            | None -> ()
            | Some id ->
                let rec planned tries =
                    if tries > 0 && (worldOf id).Arc.IsNone then
                        Threading.Thread.Sleep 3000
                        planned (tries - 1)

                planned 60

                let plan (world: World) =
                    match world.Arc with
                    | None -> "no plan"
                    | Some arc ->
                        let dangers =
                            arc.Acts
                            |> List.map (fun act ->
                                let owner = act.Front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.map _.Name
                                sprintf "%s, owner %A, wants: %s" act.Front.Name owner act.Front.Wants)

                        $"QUESTION: {arc.Ending}\n  " + String.concat "\n  " dangers

                say $"OLD {plan (worldOf story)}"
                say $"NEW {plan (worldOf id)}"
                pagesOf id |> List.iter (told >> say)
        | _ ->
            let id = fork story
            say $"== whole ({id})"

            for _, mark, words in own do
                if not (StoryArc.closed (worldOf id)) then
                    say $"== {mark}"
                    turn id words |> ignore

            Threading.Thread.Sleep 15000
            say $"CLOSED: {StoryArc.closed (worldOf id)}"
finally
    server.Kill true
