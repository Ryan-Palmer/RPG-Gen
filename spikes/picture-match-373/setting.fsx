// The setting questions (#373, #374) as play asks them, by Gemma. LM Studio only.
// `setting.fsx check`: texts.json and more.json against their two readers' labels, twelve openings, the frozen pages (sky.json).
// `setting.fsx freeze <out pages.jsonl>`: evals/images/dev.jsonl with each page's `Setting` and `Cast` as play gives them.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)

let odds rule (question: string list -> string) (ct: CancellationToken) =
    task {
        let ask order =
            Llm.firstWordOdds http Llm.defaults "settingcheck" rule (question order) [ "YES"; "NO" ] ct

        let! first, _ = ask [ "YES"; "NO" ]
        let! second, _ = ask [ "NO"; "YES" ]
        return [ first; second ]
    }

/// The mean share of YES, for the report.
let share question =
    Odds.sharesInEveryOrder [ "YES"; "NO" ] (odds QuestionPrompts.settingRule question CancellationToken.None).Result
    |> Option.map (List.averageBy (fun order -> order "YES"))

let frozen =
    Images.readSet (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/images/dev.jsonl"))
    |> Result.defaultWith failwith

let read (name: string) =
    JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name))).RootElement

let place name description : Location =
    { Id = LocationId "place"
      Name = name
      Description = description
      Visual = ""
      Exits = []
      Tags = Set.empty }

/// Prints how often the answer is the label, on items both labellers give the same O or C.
let score title (rows: (string * string * float option) list) =
    let clear = rows |> List.filter (fun (_, label, _) -> label = "O" || label = "C")
    let says yes = Option.map (fun share -> if share >= 0.5 then "O" else "C") yes
    let wrong = clear |> List.filter (fun (_, label, yes) -> says yes <> Some label)
    let covered = clear |> List.filter (fun (_, label, _) -> label = "C")
    let rain = wrong |> List.filter (fun (_, label, _) -> label = "C") |> List.length
    printfn "%s: right %d/%d; open air given to a covered one %d/%d" title (clear.Length - wrong.Length) clear.Length rain covered.Length

    for name, label, yes in wrong do
        printfn "  %s: label %s, YES %s" name label (yes |> Option.map (sprintf "%.2f") |> Option.defaultValue "none")

match fsi.CommandLineArgs |> List.ofArray with
| [ _; "check" ] ->
    let label (one: JsonElement) (two: JsonElement) (kind: string) (id: string) =
        let of' (labels: JsonElement) = labels.GetProperty(kind).GetProperty(id).GetString()
        if of' one = of' two then of' one else "E"

    let items (kind: string) (ask: JsonElement -> float option) =
        [ for name in [ "texts"; "more" ] do
              let labels = label (read $"{name}-1.json") (read $"{name}-2.json")

              for item in (read $"{name}.json").GetProperty(kind).EnumerateArray() do
                  let id = string (item.GetProperty("Id").GetInt32())
                  $"{name} {kind} {id}", labels kind id, ask item ]

    let clock = Diagnostics.Stopwatch.StartNew()

    items "Shots" (fun item ->
        let text (name: string) = item.GetProperty(name).GetString()
        share (QuestionPrompts.settingQuestion (Some(place (text "Place") (text "Description"))) (text "Shot")))
    |> score "shots"

    items "Looks" (fun item -> share (QuestionPrompts.lookQuestion (item.GetProperty("Look").GetString())))
    |> score "looks"

    printfn "%.0f s" clock.Elapsed.TotalSeconds

    [ "O", "The Salt Quay", "A long stone quay lined with fishing boats, gulls wheeling over the nets."
      "O", "Harrow Green", "A village green with a crooked maypole, thatched cottages on every side."
      "O", "The Old Toll Road", "A rutted road between hedges, a broken toll gate lying across it."
      "O", "Thornwick Market", "Crowded stalls under striped awnings fill the square before the guildhall."
      "O", "Raven Tor", "A bare hilltop crowned with standing stones, wind tearing at the heather."
      "O", "The Abbey Gate", "A tall gate in a weathered wall; beyond it, the abbey's towers."
      "C", "The Gilded Eel", "A low-beamed taproom, thick with pipe smoke, where a fire roars in the hearth."
      "C", "The Drowned Archive", "Shelves of swollen books stand ankle-deep in water beneath a vaulted ceiling."
      "C", "Captain's Cabin", "A cramped cabin with charts pinned to every wall and a swinging lantern."
      "C", "The Undercroft", "Squat pillars hold up a cellar of stacked coffins and dripping stone."
      "C", "Maren's Forge", "Hot, dim and loud: an anvil, a glowing furnace, tools hung from the rafters."
      "C", "The Glass Mine", "A tunnel propped with black timber, its walls glittering in the lamplight." ]
    |> List.map (fun (label, name, description) ->
        let shot = $"A wide shot: Mira and Bram arrive at {name}."
        name, label, share (QuestionPrompts.settingQuestion (Some(place name description)) shot))
    |> score "openings"

    let sky = read "sky.json"

    [ for scenario, _, pages in frozen do
          for page in pages do
              let world = Illustrate.worldAt pages page.Number
              let shot = (Illustrate.shotOf page world).Shot

              $"{scenario} {page.Number}",
              string (sky.GetProperty(scenario).GetString()[page.Number]),
              share (QuestionPrompts.settingQuestion (World.tryLocation world.PartyLocation world) shot) ]
    |> score "frozen pages"
| [ _; "freeze"; out ] ->
    [ for scenario, seed, pages in frozen do
          for page in pages do
              let world = Illustrate.worldAt pages page.Number

              let setting =
                  (SideQuestions.askSetting odds world (Illustrate.shotOf page world).Shot CancellationToken.None).Result

              // The set is from before the cast question (#183); play has asked it since.
              let cast =
                  page.Shot
                  |> Option.bind (fun shot ->
                      (SideQuestions.castChoice odds world shot.Shot CancellationToken.None).Result |> fst)

              let line: Scorecard.SavedPage =
                  { Scenario = scenario
                    Seed = seed
                    Page =
                      { page with
                          Setting = setting
                          Cast = cast } }

              Json.serialize line ]
    |> fun lines -> File.WriteAllText(out, String.concat "\n" lines + "\n")
| _ -> failwith "setting.fsx check | freeze <out>"
