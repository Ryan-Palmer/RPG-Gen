// #506: 8 people of the road table, each met by the real road code, then the lines of held.txt played on through the real turn.
// Behind each page only the clue check and Notebook.advance run, in both arms: the plotter is left out (docs/design/held-back.md).
//   dotnet fsi spikes/held-back/play.fsx dry|play new|head <first or second> <out.jsonl>   (play: Gemma, through gpu.sh)
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
open RPGGen.Eval

let live, holds, nth, out =
    fsi.CommandLineArgs[1] = "play",
    fsi.CommandLineArgs[2] = "new",
    (if fsi.CommandLineArgs[3] = "second" then 1 else 0),
    fsi.CommandLineArgs[4]

type Held =
    { Id: string
      Slip: string
      Truth: string
      Lines: (string * string) list }

let held =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "held.txt")).ReplaceLineEndings("\n").Split("\n== ")
    |> Array.toList
    |> List.tail
    |> List.map (fun block ->
        let lines =
            block.Trim().Split('\n')
            |> Array.toList
            |> List.tail
            |> List.map (fun line -> let cut = line.IndexOf ' ' in line[.. cut - 1], line[cut + 1 ..].Trim())

        let name = (block.Trim().Split(char 10) |> Array.head).Trim()

        let the key = lines |> List.find (fst >> (=) key) |> snd

        { Id = name
          Slip = the "SLIP"
          Truth = the "TRUTH"
          Lines = lines |> List.filter (fun (key, _) -> key <> "SLIP" && key <> "TRUTH") })

/// The map each person is met on: its land must be the row's.
let maps =
    Map
        [ "toothless-bear", "c5"
          "three-buyers", "b6"
          "giant-nose", "g4"
          "toll-keeper-pots", "b8"
          "toll-wedding", "c6"
          "nine-clean-shirts", "b2"
          "quarrymans-nose", "g5"
          "bogged-verdicts", "c4" ]

let items = JourneySet.items "pages"

/// The arrival, for the first or second seed that brings the party to this row.
let arrival (person: Held) =
    let item = items |> List.find (fun item -> item.Id.StartsWith(maps[person.Id] + "-"))

    let journey =
        match Pipeline.journeyOf item.Pages item.Turn with
        | Ok(Some journey) -> journey
        | other -> failwith $"%A{other}"

    Seq.initInfinite (fun seed -> { item.Header with Seed = uint64 seed + 1UL; Id = person.Id })
    |> Seq.truncate 200000
    |> Seq.choose (fun header ->
        let page, note = JourneyStep.draft header item.Pages item.Turn.Input journey

        let isThis =
            page.Events
            |> List.exists (function
                | RoadStopped stop -> stop.Row = Some person.Id
                | _ -> false)

        if isThis && note.IsNone then Some(header, item.Pages, page) else None)
    |> Seq.item nth

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let plotter = PlotStep.plotter engine
let ct = CancellationToken.None

/// The notebook after the last page, as the plot step's first half leaves it.
let behind (key: string) (pages: Page list) =
    let last = List.last pages
    let shown = Evolve.ofPages (List.truncate (pages.Length - 1) pages)

    let found =
        Notebook.cluesOnOffer shown last.Number
        |> List.filter (fun (_, clue) ->
            if live then
                (plotter.Odds
                    "cluecheck"
                    NotebookPrompts.clueRule
                    (NotebookPrompts.clueQuestion clue last.Input last.Beat last.Narration)
                    ct)
                    .Result
                |> Notebook.yes
            else
                key = "EARN")
        |> List.map fst

    found, Notebook.advance pages { Notebook.noAnswers with Found = found }

let clock = Diagnostics.Stopwatch.StartNew()

for person in held do
    let header, earlier, arrived = arrival person
    let row = OnTheRoad.met |> List.find (fun row -> row.Id = person.Id)
    let there = Evolve.ofPages (earlier @ [ arrived ])

    let who =
        World.present there |> List.find (fun someone -> someone.Concept = row.People.Head.Look)

    let notebook =
        if holds then
            { DmNotebook.Empty with
                Secrets =
                    [ { Truth = person.Truth
                        Clues =
                          [ { Text = person.Slip
                              Site = WithPerson who.Id
                              FoundOn = None } ]
                        EarnedOn = None } ] }
        else
            DmNotebook.Empty

    let save (page: Page) key note found failed broken =
        File.AppendAllText(
            out,
            Json.serialize
                {| Person = person.Id
                   Arm = (if holds then "new" else "head")
                   Seed = nth
                   Key = key
                   Note = note
                   Found = found
                   Failed = failed
                   Broken = broken
                   Page = page |}
            + "\n"
        )

    let start = { arrived with Plotted = Some notebook }
    save start "ARRIVAL" "" false "" []
    // Head does not play the last line: it speaks of the slip.
    let lines = person.Lines |> List.filter (fun (key, _) -> holds || key <> "THEN")

    lines
    |> List.fold
        (fun (pages: Page list) (key, input) ->
            let world = Evolve.ofPages pages
            let note = NotebookPrompts.notebookNote world pages false false

            let turned =
                if live then
                    try
                        (Pipeline.turn engine header pages input ignore ct).Result
                    with error -> Error(string error)
                else
                    Ok
                        { earlier.Head with
                            Number = pages.Length
                            Input = input
                            Events = [ TimeAdvanced 5 ]
                            Narration = "A page." }

            match turned with
            | Ok page ->
                let found, after = behind key (pages @ [ page ])
                let page = { page with Plotted = Some after }
                save page key note (not found.IsEmpty) "" (Invariants.checkPage world page)
                pages @ [ page ]
            | Error error ->
                save { earlier.Head with Input = input } key note false error []
                pages)
        (earlier @ [ start ])
    |> ignore

    printfn $"{person.Id}: {clock.Elapsed.TotalMinutes:F1} minutes"
