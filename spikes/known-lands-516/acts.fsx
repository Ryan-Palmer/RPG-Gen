// #516: acts 2 and 3 of stories that begin in a known land (docs/design/known-lands.md, section 15). No pages are written.
// dotnet build src/RPGGen.Eval, then:
// dotnet fsi spikes/known-lands-516/acts.fsx draws <region files> <seeds>                 no model: which lands each story gets
// dotnet fsi spikes/known-lands-516/acts.fsx write <region files> <out> <seeds> <land ids...>   Gemma, through gpu.sh
// `write` adds a JSON line for each story to <out>.jsonl and its text to <out>.md. The files and what comes out are private.
#load "../refs.fsx"

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let private args = fsi.CommandLineArgs |> Array.skip 1
let private folder = args[1]
let private orFail result = result |> Result.defaultWith (fun error -> failwith $"%A{error}")
let private openings = RegionStore.openings folder |> fst
let private known = openings |> List.map _.Land
let private published = CampaignStore.published folder

/// As a new story begins, with its trouble picked by `seed`.
let private setup (land: RegionStore.KnownOpening) (seed: uint64) =
    let trouble, _ = Sequel.pickTrouble seed []
    (Setup.opening land.Spec |> orFail) @ [ TroublePicked(trouble, []) ]

let private drawn (land: RegionStore.KnownOpening) seed =
    let world = Evolve.fold Evolve.empty (setup land seed)
    NextLand.drawn known world world.PartyLocation

let private days (one: string) (other: string) =
    known
    |> List.find (fun land -> land.Name = one)
    |> _.Beside
    |> List.find (fst >> (=) other)
    |> snd

let private blank number : Page =
    let empty =
        """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Beat":"","Events":[],"Narration":"","Summary":"","Timings":{}}"""
        |> Json.deserialize<Page>
        |> orFail

    { empty with Number = number }

let private engine =
    lazy
        { Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults with
            Published = published
            KnownLands = known }

let private write (land: RegionStore.KnownOpening) (seed: uint64) =
    let notes = ConcurrentQueue<string>()
    let requests = ConcurrentQueue<string>()
    let real = ArcStep.writer engine.Value

    let kept call prompt ct =
        requests.Enqueue prompt
        call prompt ct

    let writer =
        { real with
            Noted =
                fun note ->
                    notes.Enqueue note
                    real.Noted note
            Spine = kept real.Spine
            Detail = fun nodes -> kept (real.Detail nodes)
            Act = fun count places -> kept (real.Act count places)
            Routes = fun beats sites -> kept (real.Routes beats sites) }

    let events = setup land seed
    let world = Evolve.fold Evolve.empty events

    let drafted, problem =
        (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None).Result
        |> orFail

    let there = Evolve.fold world drafted
    let people = ArcStep.openingPeople there

    let opening =
        { blank 0 with
            Events = events @ drafted @ people
            Arced = Some(ArcStep.siteRoutes (Evolve.fold there people) 0)
            Summary = there.Arc.Value.Opening.Situation }

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> Task.FromResult false
          Sure = fun _ _ _ -> Task.FromResult false
          Writer = writer }

    // The act before is taken as happened as it was planned, a page for each event; the act is written by the step of play.
    let next (pages: Page list, problems: string list) number =
        let happened =
            StoryArc.beatsOf (number - 1) (Evolve.ofPages pages).Arc.Value
            |> List.filter StoryArc.waiting
            |> List.sortBy _.Turn

        let first = (List.last pages).Number + 1

        let pages =
            pages
            @ (happened
               |> List.mapi (fun index beat ->
                   { blank (first + index) with
                       Summary = beat.What
                       Events =
                           [ BeatReached(beat.Key, first + index)
                             if index = happened.Length - 1 then
                                 ActEnded(number - 1, first + index)
                                 ActBegan(number, first + index) ] }))

        let events, problem = (ArcStep.before calls pages CancellationToken.None).Result
        let last = List.last pages
        List.truncate (pages.Length - 1) pages @ [ { last with Arced = Some events } ], problems @ problem

    let pages, problems = [ 2; 3 ] |> List.fold next ([ opening ], Option.toList problem)
    let world = Evolve.ofPages pages
    let arc = world.Arc.Value
    let lands = land.Land.Name :: (arc.Acts |> List.choose _.Land)

    // By code: a known land's name in a request, and whoever is of a published story and lives in none of these lands.
    let told =
        requests
        |> Seq.collect (fun request -> known |> List.map _.Name |> List.filter (fun name -> request.Contains(StoryArc.bareName name)))
        |> Seq.countBy id
        |> Seq.toList

    let copied =
        arc.Cast
        |> List.filter (fun entry ->
            (entry.Kind.IsCastPerson || entry.Kind.IsCastCreature)
            && published |> List.exists (Residents.isSame entry.Name)
            && not (world.Residents |> List.exists (fun resident -> Residents.isSame entry.Name resident.Name)))
        |> List.map _.Name

    let tellsOfNext =
        List.pairwise lands
        |> List.mapi (fun index (_, next) ->
            StoryArc.turnOf (index + 1) arc
            |> Option.exists (fun beat -> StoryArc.repeats (StoryArc.bareName next) beat.What))

    let text =
        [ $"## {land.Id} {seed}"
          ""
          $"Trouble: {world.Trouble}"
          $"Aim: {arc.Throughline}"
          for act in arc.Acts do
              let here = lands |> List.tryItem (act.Number - 1) |> Option.defaultValue "?"
              let far = if act.Number = 1 then 0 else days lands[act.Number - 2] here
              ""
              $"### Act {act.Number}, {here} ({far} days): {act.Question}"

              for beat in StoryArc.beatsOf act.Number arc |> List.sortBy _.Turn do
                  let needs =
                      beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.map _.Name |> String.concat ", "

                  let kind = if beat.Turn then "TURN" else "-"
                  $"{kind} {beat.What} [{needs}]"
          ""
          "Cast: " + (arc.Cast |> List.map (fun entry -> $"{entry.Name} ({entry.Role})") |> String.concat "; ")
          $"By code: names told %A{told}; copied %A{copied}; turns tell of the next land %A{tellsOfNext}; notes %A{notes |> Seq.countBy id |> Seq.toList}; problems %A{problems}"
          "" ]

    File.AppendAllText(args[2] + ".md", String.concat "\n" text + "\n")

    File.AppendAllText(
        args[2] + ".jsonl",
        Json.serialize
            {| Land = land.Id
               Seed = seed
               Lands = lands
               Told = told
               Copied = copied
               TellsOfNext = tellsOfNext
               Problems = problems
               Requests = List.ofSeq requests |}
        + "\n"
    )

    printfn "%s" (List.last (List.truncate (text.Length - 1) text))

match args[0] with
| "draws" ->
    for land in openings do
        for seed in 1UL .. uint64 args[2] do
            let chain = land.Land.Name :: drawn land seed
            let marches = List.pairwise chain |> List.map (fun (one, other) -> days one other)
            printfn "%s %d: %s %A" land.Id seed (String.concat " > " chain) marches
| "write" ->
    for seed in 1UL .. uint64 args[3] do
        for land in openings |> List.filter (fun land -> Array.contains land.Id args[4..]) do
            printfn "%s %d" land.Id seed

            try
                write land seed
            with error ->
                printfn "BROKE: %s" error.Message
| other -> failwith $"no '{other}'"
