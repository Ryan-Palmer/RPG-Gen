/// #288, docs/design/act-holds.md: saved pages where the new rule may give an event, played once from their page and
/// line by this build. LM Studio with Gemma. From the repository root, after `dotnet build src/RPGGen.Eval`:
/// dotnet fsi spikes/act-end-288/played.fsx <out.jsonl>
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private wanted =
    [ "way-new3-"; "again-head-"; "campaign-file-"; "campaign-made-"; "campaign-truth-" ]

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

let private engine =
    { Shared.create http Llm.defaults with
        Notebook = true }

let private ct = CancellationToken.None

let private odds (agent: string) (rule: string) (question: string list -> string) =
    (Shared.yesNoOdds engine agent rule question ct).Result

let private calls: ArcStep.Calls =
    { Ask = fun agent rule question -> Threading.Tasks.Task.FromResult(Notebook.yes (odds agent rule question))
      Sure =
        fun agent rule question ->
            Threading.Tasks.Task.FromResult(Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" (odds agent rule question))
      SureNot =
        fun agent rule question ->
            Threading.Tasks.Task.FromResult(Odds.allAtLeast 0.9 [ "YES"; "NO" ] "NO" (odds agent rule question))
      Writer = ArcStep.writer engine }

type Candidate =
    {
        Story: string
        Folder: string
        Scenario: string
        Seed: int
        /// The pages before the one to be played.
        Before: Page list
        Line: string
        /// A press: the place it takes the party to.
        Toward: LocationId option
    }

/// The saved pages where the limit or a press could give an event that the story did not tell there.
let private candidates =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let stamped = Path.GetFileName folder
          let name = if stamped.Length > 16 then stamped.Substring 16 else stamped

          if stamped >= "20261227" && wanted |> List.exists (fun prefix -> name.StartsWith prefix) then
              for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                  let pages = List.ofSeq story.Pages

                  if pages.Length > 20 then
                      for number in 2 .. pages.Length - 1 do
                          let before = List.take number pages
                          let world = Evolve.ofPages before
                          let page = pages[number]
                          let after = Evolve.ofPages (List.take (number + 1) pages)

                          if
                              world.Arc.IsSome
                              && not (Arrival.busy world)
                              && not (page.Events |> List.exists _.IsBeatGiven)
                          then
                              let previous = Evolve.ofPages (List.take (number - 1) pages)

                              let candidate (toward: LocationId option) =
                                  { Story = $"{name}/{story.Seed}"
                                    Folder = folder
                                    Scenario = story.Scenario
                                    Seed = story.Seed
                                    Before = before
                                    Line = page.Input
                                    Toward = toward }

                              if page.Input.StartsWith "We go " then
                                  if
                                      after.PartyLocation <> world.PartyLocation
                                      && Resolve.coming world before (PartyMove.Goes after.PartyLocation) false
                                         |> Option.isSome
                                  then
                                      yield candidate (Some after.PartyLocation)
                              elif
                                  StoryArc.atParty world |> List.exists (Arrival.held previous world)
                                  && not (
                                      before
                                      |> List.last
                                      |> _.Events
                                      |> List.exists (function
                                          | BeatDue _ -> true
                                          | _ -> false)
                                  )
                              then
                                  yield candidate None ]

/// One page from each story in turn, the first of each first, up to `count`.
let private spread (count: int) (found: Candidate list) =
    found
    |> List.groupBy _.Story
    |> List.collect (fun (_, own) -> own |> List.mapi (fun index candidate -> index, candidate))
    |> List.sortBy (fun (index, candidate) -> index, candidate.Story)
    |> List.map snd
    |> List.truncate count

let private play (candidate: Candidate) =
    let story =
        Store.load
            (Store.StoriesRoot(Path.Combine(candidate.Folder, "stories")))
            $"{candidate.Scenario}-s{candidate.Seed}"
        |> Result.defaultWith (fun error -> failwithf "%A" error)

    let last = List.last candidate.Before
    let world = Evolve.ofPages candidate.Before

    let due = (ArcStep.arrival calls world candidate.Before).Result

    let ready =
        List.take (candidate.Before.Length - 1) candidate.Before
        @ [ { last with
                Arced = Some((last.Arced |> Option.defaultValue []) @ due) } ]

    let limit =
        due
        |> List.exists (function
            | BeatDue _ -> true
            | _ -> false)

    if candidate.Toward.IsNone && not limit then
        None
    else
        let sent =
            { Shared.PlayerTurn.first candidate.Line with
                Toward = candidate.Toward }

        match (Pipeline.turnOrAsk engine story.Header ready sent ignore ct).Result with
        | Ok(Shared.Turned.Written page) -> Some page
        | _ -> None

let private out = fsi.CommandLineArgs[1]

let private presses, limits = candidates |> List.partition (fun candidate -> candidate.Toward.IsSome)

printfn $"candidates: {presses.Length} presses, {limits.Length} held"

File.WriteAllText(out, "")

for candidate in spread 12 presses @ spread 24 limits do
    match play candidate with
    | None -> printfn $"{candidate.Story} p{candidate.Before.Length}: no page to read"
    | Some page ->
        let given = page.Events |> List.exists _.IsBeatGiven

        let offered = page.Timings.TryFind "eventoffered" |> Option.exists (fun value -> value > 0.0)

        // A candidate that names a destination is a press; the others are held ones.
        let path = if candidate.Toward.IsSome then "eventpress" else "eventlimit"

        let told =
            if given then path
            elif offered then $"{path}, offered and not taken up"
            else "no event"

        printfn $"{candidate.Story} p{page.Number}: {told}"

        if offered then
            let world = Evolve.ofPages candidate.Before

            let beat =
                match candidate.Toward with
                | Some toward ->
                    Resolve.coming world candidate.Before (PartyMove.Goes toward) false
                    |> Option.map (fun (beat, _, _) -> beat)
                | None ->
                    StoryArc.atParty world
                    |> List.filter (StoryArc.awaited world candidate.Before >> List.isEmpty)
                    |> List.tryHead

            let line =
                JsonSerializer.Serialize(
                    {| Story = candidate.Story
                       Path = path
                       Given = given
                       Event = beat |> Option.map _.What |> Option.defaultValue ""
                       Before = (List.last candidate.Before).Narration
                       Place =
                        beat
                        |> Option.bind (StoryArc.placeOf world.Arc.Value)
                        |> Option.map (World.placeName world)
                        |> Option.defaultValue ""
                       Turn = beat |> Option.exists _.Turn
                       Away =
                        (beat |> Option.bind (StoryArc.placeOf world.Arc.Value))
                        <> Some (Evolve.fold world (Evolve.pageEvents page)).PartyLocation
                       Busy = Arrival.busy world
                       Page = page |},
                    Json.options
                )

            File.AppendAllText(out, line + "\n")
