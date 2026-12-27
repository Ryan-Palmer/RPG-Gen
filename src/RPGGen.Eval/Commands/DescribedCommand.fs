/// The `described` command: the described-target sets (DescribedSet, #478), played line by line.
module RPGGen.Eval.DescribedCommand

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let setName =
    function
    | None -> Ok "described-tune"
    | Some "blind" -> Ok "described-blind"
    | Some "nobody" -> Ok "described-nobody"
    | Some other -> Error $"unknown described set '{other}' (use blind or nobody, or no --set for the tuning set)"

let private viewOf (scene: DescribedSet.Scene) =
    let pages = [ scene.Fixture.Page ]
    let world = Evolve.ofPages pages
    world, Interpret.view world pages

/// The party's attacks of the played line that reach a person of the scene. The name in brackets is given by code: by the
/// question, unless the line itself has it (#477).
let private blows (scene: DescribedSet.Scene) (item: DescribedSet.Item) (world: World) actions refused =
    let people = scene.People |> Map.toList |> List.map (fun (name, id) -> id, name) |> Map.ofList

    [ for action: PlannedAction in actions do
          match action.Kind with
          | Attack(target, _) when people.ContainsKey target && not (List.contains action.Actor refused) ->
              let name = people[target]

              let blow: DescribedSet.Blow =
                  { ByItsHero = action.Actor = item.Actor
                    At = name
                    Meant = item.Kind = "struck" && item.Who = Some name
                    ByQuestion =
                      action.Intent.EndsWith $"(at {name})"
                      && not (DescribedSet.named world { item with Actor = action.Actor } target) }

              blow
          | _ -> () ]

let private play (engine: Shared.Engine) (repeat: int) (item: DescribedSet.Item, scene: DescribedSet.Scene) =
    task {
        let started = Diagnostics.Stopwatch.StartNew()
        let world, view = viewOf scene

        let played acts blows asked failed error : DescribedSet.Played =
            { Id = item.Id
              Kind = item.Kind
              Shape = item.Shape
              Repeat = repeat
              Blows = blows
              Asked = asked
              Failed = failed
              Acts = acts
              Error = error
              Seconds = started.Elapsed.TotalSeconds }

        let! outcome =
            task {
                try
                    let! result, _, calls = Interpret.interpret engine world view item.Input CancellationToken.None
                    let count name = calls |> List.filter (fun call -> call = Shared.marker name) |> List.length

                    match result with
                    | Error error -> return played [] [] false 0 (Some error)
                    | Ok(actions, _) ->
                        let refused =
                            (Mechanics.run (Rng.seeded 11UL) world actions).Rolls
                            |> List.choose (function
                                | Refused(who, _) -> Some who
                                | _ -> None)

                        let found = blows scene item view.Seen.World actions refused
                        let letThrough = found |> List.filter _.ByQuestion |> List.length

                        // Kinds and counts only: an act's words come from the player's line.
                        let acts =
                            [ for action in actions do
                                  if action.Actor = item.Actor then
                                      let kind = (sprintf "%A" action.Kind).Split([| ' '; '\n'; '(' |])[0]

                                      if List.contains action.Actor refused then $"{kind} (refused)" else kind
                              for step in [ "attackchanged"; "strikenone"; "blowplayed"; "describedasked" ] do
                                  if count step > 0 then
                                      step ]

                        // The step's own count beside what is read from the acts.
                        let error =
                            if letThrough = count "describedstruck" then
                                None
                            else
                                Some $"""{count "describedstruck"} let through, {letThrough} found"""

                        return played acts found (count "describedasked" > 0) (count "describedfailed") error
                with error ->
                    return played [] [] false 0 (Some error.Message)
            }

        let told =
            [ for blow in outcome.Blows do
                  let by = if blow.ByQuestion then "by the question" else "by today's rules"
                  let hero = if blow.ByItsHero then "" else ", the other hero"
                  $"""{blow.At} {by}{hero}{if blow.Meant then "" else " NOT MEANT"}"""
              yield! outcome.Error |> Option.map (fun error -> $"ERROR {error}") |> Option.toList ]
            |> String.concat "; "

        printfn
            $"""  r{repeat} {item.Id} {item.Kind}/{item.Shape} -> {if told = "" then "no blow" else told} [{String.concat ", " outcome.Acts}]"""

        return outcome
    }

/// `described [--set blind|nobody] [--repeats N] --label L`: each line from the Interpreter on. Struck lines, two alike and
/// the lines that mean nobody are played `repeats` times, the others once (docs/design/described-targets.md). Prints and
/// saves ids and names, never a line's text.
let run (set: string) (repeats: int) (label: string) =
    let scenes, items = DescribedSet.load (SetRun.labelled set)
    let sceneOf (item: DescribedSet.Item) = scenes |> List.find (fun scene -> scene.Id = item.Scene)

    let repeated, once =
        items
        |> List.map (fun item -> item, sceneOf item)
        |> List.partition (fun (item, _) -> List.contains item.Kind [ "struck"; "two"; "nobody" ])

    SetRun.whenSound (DescribedSet.problems (scenes, items)) (fun () ->
        task {
            let! run = SetRun.start "described" set $"{items.Length} lines" repeats label
            let! often = repeated |> SetRun.ask run (play run.Engine)
            let! single = once |> SetRun.ask { run with Repeats = 1 } (play run.Engine)
            let played = often @ single
            let marks = DescribedSet.marks played

            return
                SetRun.finish
                    run
                    marks
                    {| N1toN4_WrongByQuestion = marks.WrongByQuestion
                       N5_Landed = Stats.format marks.Landed
                       N6_FailedCalls = marks.FailedCalls
                       Errors = marks.Errors
                       HarmlessAsked = Stats.format marks.HarmlessAsked
                       ByTheOtherHero = marks.ByTheOtherHero
                       WrongByRules = marks.WrongByRules
                       LandedByRules = marks.LandedByRules
                       PlaySecondsP50 = Stats.median (played |> List.map _.Seconds) |}
        })
