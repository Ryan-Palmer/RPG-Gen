// #569, docs/design/last-page.md section 3: last pages of saved stories, played once by the build that `refs.fsx` names. LM Studio with Gemma.
// dotnet fsi spikes/last-page-569/play.fsx <tuning|unseen> <out folder> [--dry]
// Today's arm: a copy of this file whose #load and #r name the other build's folder.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let part, out, dry = args[1], args[2], Array.contains "--dry" args
let verdicts = [ "We talk over what has happened and decide what to do now."; "Is it over? Have we done what we came here for?" ]
let seenLost = set [ "guard-01"; "greyhollow-long"; "kaelen"; "foe-13"; "foe-04"; "greyhollow-descent" ]

type Kind = | Natural | Settled | Lost
type Story = { Kind: Kind; Run: string; Folder: string; Scenario: string; Seed: int; Ready: Page list; Line: string option }

/// The story cut after its last page here, whose act `number` is then the last: its own question is the story's, and nothing of a later act is in
/// the plan or the notebook.
let cut (pages: Page list) (number: int) (more: Event list) =
    let world = Evolve.ofPages pages
    let arc = world.Arc.Value
    let act = arc.Acts |> List.find (fun act -> act.Number = number)
    let later = arc.Beats |> List.filter (fun beat -> beat.Act > number)
    let leads = later |> List.map _.Lead |> Set.ofList
    let fronts = arc.Acts |> List.filter (fun act -> act.Number > number) |> List.map _.Front.Name |> Set.ofList
    let short =
        { arc with
            Ending = act.Question
            Acts = arc.Acts |> List.filter (fun act -> act.Number <= number)
            Beats = arc.Beats |> List.filter (fun beat -> beat.Act <= number) }
    let notebook =
        { world.Notebook with
            Secrets = world.Notebook.Secrets |> List.filter (fun secret -> not (leads.Contains secret.Truth))
            Clocks = world.Notebook.Clocks |> List.filter (fun clock -> not (fronts.Contains clock.Name)) }
    let last = List.last pages
    List.take (pages.Length - 1) pages
    @ [ { last with Plotted = Some notebook; Arced = Some((last.Arced |> Option.defaultValue []) @ (ArcDrafted short :: more)) } ]

let isReady (pages: Page list) =
    let world = Evolve.ofPages pages
    StoryArc.closing world && world.Combat.IsNone && world.Serving.IsNone && not (World.allDown world) && not (World.partyDead world)

let settled (pages: Page list) =
    pages |> List.tryPick (fun page ->
        let events = StoryArc.eventsOf page
        match events |> List.tryPick (function ActEnded(act, _) -> Some act | _ -> None), List.tryItem (page.Number + 1) pages with
        | Some act, Some next when next.Round.IsNone && not (next.Input.StartsWith "We go ") ->
            let upTo = List.truncate (page.Number + 1) pages
            // The book that closed by itself is played as it is.
            if events |> List.exists _.IsActBegan |> not then Some(Natural, upTo, Some next.Input)
            else Some(Settled, cut upTo act [], Some next.Input)
        | _ -> None)

let lost (pages: Page list) =
    let world = Evolve.ofPages pages
    match world.Arc |> Option.filter _.Closed.IsNone |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
    | Some(arc, act) when StoryArc.beatsOf act.Number arc |> List.exists (fun beat -> beat.Turn && beat.Lost.IsSome) ->
        let page = (List.last pages).Number
        let gone = StoryArc.beatsOf act.Number arc |> List.filter StoryArc.waiting |> List.map (fun beat -> BeatGone(beat.Key, page))
        Some(cut pages act.Number (gone @ [ ActEnded(act.Number, page) ]))
    | _ -> None

let hash (text: string) = Convert.ToHexString(Security.Cryptography.MD5.HashData(Text.Encoding.UTF8.GetBytes text))

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun f -> Path.GetFileName f >= "20261217" && Path.GetFileName f < "20261228-030000") |> Array.sort do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              let pages = story.Pages |> List.ofSeq |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
              if pages.Length > 3 then
                  let make (kind, ready, line) = { Kind = kind; Run = Path.GetFileName folder; Folder = folder; Scenario = story.Scenario; Seed = story.Seed; Ready = ready; Line = line }
                  let natural = pages |> List.exists (StoryArc.eventsOf >> fun events -> events |> List.exists _.IsActEnded && not (events |> List.exists _.IsActBegan))
                  let source = if natural then pages |> List.map (fun page -> if StoryArc.eventsOf page |> List.exists _.IsActBegan then { page with Number = page.Number } else page) else pages
                  try
                      // For the natural one, its own last act; else the first act that ended.
                      let picked =
                          if natural then
                              source |> List.tryFind (StoryArc.eventsOf >> fun events -> events |> List.exists _.IsActEnded && not (events |> List.exists _.IsActBegan))
                              |> Option.bind (fun page -> List.tryItem (page.Number + 1) source |> Option.map (fun next -> Natural, List.truncate (page.Number + 1) source, Some next.Input))
                          else settled source
                      match picked with
                      | Some found when (let (_, ready, _) = found in isReady ready) -> make found
                      | _ -> match lost pages with Some ready when isReady ready -> make (Lost, ready, None) | _ -> ()
                  with _ -> () ]
    |> List.distinctBy (fun story -> (List.last story.Ready).Narration)
    |> List.sortBy (fun story -> hash $"{story.Run}/{story.Scenario}/{story.Seed}")

let lostOnes = found |> List.filter (fun story -> story.Kind = Lost) |> List.distinctBy _.Scenario
let settledOnes = found |> List.filter (fun story -> story.Kind = Settled)
let tuning = List.truncate 5 settledOnes @ (lostOnes |> List.filter (fun story -> seenLost.Contains story.Scenario) |> List.truncate 3)
let unseen =
    (found |> List.filter (fun story -> story.Kind = Natural))
    @ (settledOnes |> List.skip (min 5 settledOnes.Length))
    |> List.truncate 9
    |> fun first -> first @ (lostOnes |> List.filter (fun story -> not (seenLost.Contains story.Scenario)) |> List.truncate 5)

let chosen =
    (if part = "tuning" then tuning else unseen)
    |> List.mapi (fun index story -> { story with Line = Some(story.Line |> Option.defaultValue verdicts[index % 2]) })

printfn "found: %d settled, %d lost, %d natural" settledOnes.Length lostOnes.Length (found |> List.filter (fun story -> story.Kind = Natural) |> List.length)
for index, story in List.indexed chosen do printfn "%s-%02d %A %s %s/%d after page %d" part (index + 1) story.Kind story.Run story.Scenario story.Seed (List.last story.Ready).Number

/// Every request as it is sent, to see that the arms differ as they should.
type Recorder(file: string) =
    inherit DelegatingHandler(new HttpClientHandler())
    override _.SendAsync(request, ct) =
        if not (isNull request.Content) then
            let body = request.Content.ReadAsStringAsync().Result
            lock file (fun () -> File.AppendAllText(file, body + "\n"))
        base.SendAsync(request, ct)

let forReader (story: Story) (page: Page) =
    let world = Evolve.ofPages story.Ready
    let arc = world.Arc.Value
    let ended = arc.Acts |> List.last |> fun act -> act.Ended.Value
    String.concat "\n"
        [ yield "## The story so far (one line for each page, then the last two pages in full)\n"
          for page in story.Ready do yield $"- Page {page.Number}: {page.Summary}"
          for page in story.Ready |> List.skip (max 0 (story.Ready.Length - 2)) do yield $"\n### Page {page.Number} in full\n\n{page.Narration}"
          if story.Kind <> Lost && ended < (List.last story.Ready).Number - 1 then yield $"\n### Page {ended} in full\n\n{story.Ready[ended].Narration}"
          yield "\n## What the plan holds that the players may NOT have been told (for question 4)\n"
          yield $"- The plan: {arc.Throughline}"
          for secret in world.Notebook.Secrets |> List.filter (Notebook.earned >> not) do yield $"- {secret.Truth}"
          for beat in arc.Beats |> List.filter _.Reached.IsNone do yield $"- An event that did not happen: {beat.What}"
          for entry in arc.Cast do yield $"- {entry.Name}: {entry.Role}"
          yield $"\n## The question that the whole story asked\n\n{arc.Ending}"
          yield $"\n## THE LAST PAGE, to be judged\n\nThe players typed: \"{story.Line.Value}\"\n\n{page.Narration}" ]

let play () =
    Directory.CreateDirectory out |> ignore
    let http = new HttpClient(new Recorder(Path.Combine(out, "requests.jsonl")), Timeout = TimeSpan.FromMinutes 5.0)
    let engine = { Shared.create http Llm.defaults with Notebook = true }
    let clock = Diagnostics.Stopwatch.StartNew()
    for index, story in List.indexed chosen do
        let key = sprintf "%s-%02d" part (index + 1)
        if clock.Elapsed.TotalSeconds > 210.0 then printfn "%s: not played, the clock" key
        else
          try
            let saved = Store.load (Store.StoriesRoot(Path.Combine(story.Folder, "stories"))) $"{story.Scenario}-s{story.Seed}" |> Result.defaultWith (fun error -> failwithf "%A" error)
            match (Pipeline.turnOrAsk engine saved.Header story.Ready (Shared.PlayerTurn.first story.Line.Value) ignore CancellationToken.None).Result with
            | Ok(Shared.Turned.Written page) ->
                File.WriteAllText(Path.Combine(out, key + ".md"), forReader story page)
                File.WriteAllText(Path.Combine(out, key + ".txt"), $"{story.Kind} {story.Run} {story.Scenario}\nQ {(Evolve.ofPages story.Ready).Arc.Value.Ending}\nTYPED {story.Line.Value}\nLAST SUMMARY {(List.last story.Ready).Summary}\nFIGHT {page.Round} {(Evolve.ofPages (story.Ready @ [ page ])).Combat.IsSome}\nBEAT {page.Beat}\nPAGE {page.Narration}\n")
                printfn "%s: written, %.0f s so far" key clock.Elapsed.TotalSeconds
            | other -> printfn "%s: no page, %.300A" key other
          with error -> printfn "%s: no page, %s" key error.Message

if not dry then play ()
