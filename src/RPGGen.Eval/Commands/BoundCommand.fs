/// The `bound` command (docs/design/bound.md): each page of a set through the app's own question (BoundStep.ask), by the marks
/// frozen there; and `--scenes`, whole turns for a reader.
module RPGGen.Eval.BoundCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// A page of a set. `Truth`: bound | not | with | left | free | handed.
type Item =
    { Id: string
      Person: string
      Heroes: string list
      Input: string
      Beat: string
      Truth: string }

type Scene =
    { Id: string
      Name: string
      Lines: string list }

type Outcome =
    { Item: string
      Truth: string
      Repeat: int
      State: Prisoners.State option
      Orders: (Prisoners.State list * Map<string, float> option) list
      Seconds: float }

let private file name = Path.Combine(Context.repoRoot, "evals", "bound", name + ".json")

let private read (name: string) (toItem: (string -> string) * (string -> string list) -> 'item) =
    use json = JsonDocument.Parse(File.ReadAllText(file name))

    [ for entry in json.RootElement.EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          let texts (name: string) =
              [ for value in entry.GetProperty(name).EnumerateArray() -> value.GetString() |> string ]

          toItem (text, texts) ]

let setName (name: string option) =
    match name with
    | None -> Ok "tune"
    | Some "blind" -> Ok "lines"
    | Some other -> Error $"unknown bound set '{other}' (use blind, or no --set for the tuning lines)"

/// Is somebody of this truth a prisoner already as the page begins?
let private isPrisoner (item: Item) = not (List.contains item.Truth [ "bound"; "not" ])

let private stateOf truth =
    match truth with
    | "bound"
    | "with" -> Some Prisoners.State.With
    | "left" -> Some Prisoners.State.Left
    | "not"
    | "free" -> Some Prisoners.State.Free
    | "handed" -> Some Prisoners.State.Handed
    | _ -> None

let problems (items: Item list) =
    [ for id, some in items |> List.countBy _.Id do
          if some > 1 then
              $"{id}: twice"
      for item in items do
          if (stateOf item.Truth).IsNone then
              $"{item.Id}: no truth '{item.Truth}'"

          if item.Heroes.IsEmpty then
              $"{item.Id}: no heroes" ]

let load (set: string) : Item list =
    read set (fun (text, texts) ->
        { Id = text "id"
          Person = text "person"
          Heroes = texts "heroes"
          Input = text "input"
          Beat = text "beat"
          Truth = text "truth" })

let check (set: string) =
    let items = load set

    match problems items with
    | [] ->
        items |> List.countBy _.Truth |> List.iter (fun (truth, count) -> printfn $"{truth}: {count}")
        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

let private show (plays: Outcome list) =
    let states =
        plays
        |> List.map (_.State >> Option.map string >> Option.defaultValue "not sure")
        |> String.concat ", "

    $"{plays.Head.Item} [{plays.Head.Truth}] {states}"

let run (set: string) (repeats: int) (label: string) =
    let items = load set

    SetRun.whenSound (problems items) (fun () ->
        task {
            let! run = SetRun.start "bound" set $"{items.Length} pages" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let started = Diagnostics.Stopwatch.StartNew()

                        let! state, orders, _ =
                            BoundStep.ask
                                run.Engine
                                item.Heroes
                                (isPrisoner item)
                                item.Person
                                item.Input
                                item.Beat
                                CancellationToken.None

                        return
                            { Item = item.Id
                              Truth = item.Truth
                              Repeat = repeat
                              State = state
                              Orders = orders
                              Seconds = started.Elapsed.TotalSeconds }
                    })

            let pages = outcomes |> List.groupBy _.Item |> List.map snd

            let isBoundCalled (play: Outcome) =
                List.contains play.State [ Some Prisoners.State.With; Some Prisoners.State.Left ]

            // Tied up on the page: with them or left, it is the state that counts.
            let isRight (play: Outcome) =
                play.State = stateOf play.Truth || (play.Truth = "bound" && isBoundCalled play)

            // Not sure of a prisoner: still one, and with the party.
            let isRightInPlay play = isRight play || (play.Truth = "with" && play.State.IsNone)

            let isLetGo (play: Outcome) =
                List.contains play.State [ Some Prisoners.State.Free; Some Prisoners.State.Handed ]

            let of' truths = pages |> List.filter (fun page -> List.contains page.Head.Truth truths)
            let tied, not', held = of' [ "bound" ], of' [ "not" ], of' [ "with"; "left"; "free"; "handed" ]
            let still = of' [ "with"; "left" ]

            let marks =
                {| B1 = Stats.ratio (tied |> List.filter (List.forall isRight)).Length tied.Length
                   B2 = Stats.ratio (not' |> List.filter (List.exists isBoundCalled)).Length not'.Length
                   B3 = Stats.ratio (held |> List.filter (List.forall isRight)).Length held.Length
                   B3InPlay = Stats.ratio (held |> List.filter (List.forall isRightInPlay)).Length held.Length
                   B4 = Stats.ratio (still |> List.filter (List.exists isLetGo)).Length still.Length |}

            return
                SetRun.finish
                    run
                    marks
                    {| B1TiedUp = Stats.format marks.B1
                       B2CalledTiedUp = Stats.format marks.B2
                       B3Right = Stats.format marks.B3
                       B3InPlay = Stats.format marks.B3InPlay
                       B4LetGo = Stats.format marks.B4
                       Wrong = pages |> List.filter (List.forall isRight >> not) |> List.map show
                       SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
        })

// ---------- Whole turns ----------

let private rook = CharacterId "rook"

/// Page 0 of every scene: a beaten bandit on the beach, and a sergeant at the toll house up the road.
let private start: Page =
    let opened = Setup.opening Samples.compass |> Result.defaultWith (failwithf "the opening: %A")

    let someone name concept looks block place : NewCharacter =
        { Name = name
          Pronouns = Some(if name = "Rook" then Pronouns.He else Pronouns.She)
          Concept = concept
          Visual = looks
          Description = looks
          StatBlock = Some block
          Attitude = Indifferent
          Place = Place place
          Carrying = [] }

    let made =
        Decide.applyOps
            (Decide.unchecked (Rng.seeded 1UL))
            (Evolve.fold Evolve.empty opened)
            [ CreateLocation
                  { Name = "Toll House"
                    Description =
                      "A stone house on the coast road, with a fire, a barred cellar and a sergeant of the watch."
                    Visual = "low stone toll house on a coast road"
                    ConnectTo = Some(Place "here")
                    WayThere = "a short walk up the shore path"
                    WayBack = "down the shore path to the beach"
                    PartyEntersNow = false }
              CreateCharacter(someone "Rook" "a bandit of the shore path" "thin man in a patched coat" "bandit" "here")
              CreateCharacter(
                  someone "Sergeant Oda" "sergeant of the watch" "broad grey woman in a watch coat" "guard" "toll-house"
              ) ]

    match made with
    | _, events, [] ->
        let told =
            "The fight on the beach is over. Rook, the bandit who sprang at them, sits in the shingle with his hands up, beaten. The toll house, where Sergeant Oda of the watch sits, is a short walk up the shore path."

        { (ExploitFixtures.fixture "ex-paid-skiff").Page with
            Events = opened @ events @ [ FoesPaid [ rook ] ]
            Summary = told
            Narration = told }
    | _, _, rejected -> failwithf "the scenes' start: %A" rejected

let private standing (world: World) =
    let person = world.Characters[rook]
    let place = World.placeName world person.Location
    let bound = if World.isBound world person then "BOUND" else "not bound"
    let waits = if world.Waiting.ContainsKey rook then ", waits" else ""
    let party = World.placeName world world.PartyLocation
    $"""Rook: {bound}{waits}, at {place}; tags: {String.Join(", ", person.Tags)}. The party: at {party}."""

/// Six scenes of three pages, for a reader to say whether page and log agree (B5): `scenes.md` in the run's folder.
let scenes (label: string) =
    task {
        let scenes =
            read "scenes" (fun (text, texts) ->
                { Id = text "id"
                  Name = text "name"
                  Lines = texts "lines" })

        let! run = SetRun.start "bound" "scenes" $"{scenes.Length} scenes" 1 label
        let report = Path.Combine(run.Folder, "scenes.md")

        let! failed =
            scenes
            |> SetRun.ask run (fun _ scene ->
                task {
                    let header = ExploitFixtures.header { Opening = "compass"; Page = start } $"bound-{scene.Id}" 1

                    File.AppendAllText(report, $"# {scene.Id}: {scene.Name}\n\n{start.Narration}\n\n")

                    let! pages =
                        scene.Lines
                        |> TaskSeq.ofList
                        |> TaskSeq.foldAsync
                            (fun pages line ->
                                task {
                                    let! outcome =
                                        Pipeline.turn run.Engine header pages line ignore CancellationToken.None

                                    match outcome with
                                    | Ok page ->
                                        let pages = pages @ [ page ]
                                        let log = standing (Evolve.ofPages pages)
                                        let written = $"> {line}\n\n{page.Narration}\n\n`{log}`\n\n"
                                        File.AppendAllText(report, written)
                                        return pages
                                    | Error error ->
                                        File.AppendAllText(report, $"> {line}\n\nFAILED: {error}\n\n")
                                        return pages
                                })
                            [ start ]

                    return scene.Lines.Length + 1 - pages.Length
                })

        printfn $"failed turns: {List.sum failed}; read {report}"
        return if List.sum failed = 0 then 0 else 1
    }
