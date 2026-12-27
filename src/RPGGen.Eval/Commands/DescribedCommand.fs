/// The `described` command: the described-target sets (DescribedSet, #478), the question alone and whole lines.
module RPGGen.Eval.DescribedCommand

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let setName =
    function
    | None -> Ok "described-tune"
    | Some "blind" -> Ok "described-blind"
    | Some other -> Error $"unknown described set '{other}' (use blind, or no --set for the tuning set)"

let private viewOf (scene: DescribedSet.Scene) =
    let pages = [ scene.Fixture.Page ]
    let world = Evolve.ofPages pages
    world, Interpret.view world pages

/// The question about one person of a line's scene, in both orders whatever the first says, so that a failed call shows.
let private alone (engine: Shared.Engine) (_: int) (item: DescribedSet.Item, scene, person: string, id: CharacterId) =
    task {
        let _, view = viewOf scene
        let world = view.Seen.World

        let! answers =
            SideQuestions.askDescribed
                engine
                world
                view.Before
                item.Input
                world.Characters[item.Actor]
                world.Characters[id]
                Shared.everyOrder
                CancellationToken.None

        let odds = answers |> List.map fst
        let isTheOne = item.Who = Some person

        let answer: DescribedSet.Alone =
            { Id = item.Id
              Kind = item.Kind
              Shape = item.Shape
              Person = person
              Meant = isTheOne && item.Kind = "struck"
              Minded = isTheOne && item.Kind <> "struck"
              Yes = odds |> List.map (Option.map (Map.tryFind "YES" >> Option.defaultValue 0.0))
              Sure = AttackChoice.isDescribed odds }

        let shown = answer.Yes |> List.map (Option.map (fun yes -> $"{yes:F2}") >> Option.defaultValue "-")

        let role =
            if answer.Meant then "the one struck"
            elif answer.Minded then "guarded or spoken to"
            else ""

        let isWrong = answer.Sure <> answer.Meant

        printfn
            $"""  {item.Id} {item.Kind}/{item.Shape} {person} {String.concat " " shown} {role}{if isWrong then " WRONG" else ""}"""

        return answer
    }

/// The party's attacks of the played line at people of the scene, and what settled each.
let private blows
    (scene: DescribedSet.Scene)
    (item: DescribedSet.Item)
    (world: World)
    actions
    (rolls: RollResult list)
    =
    let people = scene.People |> Map.toList |> List.map (fun (name, id) -> id, name) |> Map.ofList

    [ for action: PlannedAction in actions do
          match action.Kind with
          | Attack(target, _) when people.ContainsKey target ->
              let name = people[target]

              let refusals =
                  rolls
                  |> List.choose (function
                      | Refused(who, reason) when who = action.Actor -> Some reason
                      | _ -> None)

              let isRefused = refusals |> List.exists _.Contains("is not hostile)")

              // The name in brackets is given by code: by the question, unless the line itself has it (#477).
              let isGiven = action.Intent.EndsWith $"(at {name})"

              let blow: DescribedSet.Blow =
                  { ByItsHero = action.Actor = item.Actor
                    At = name
                    Meant = item.Kind = "struck" && item.Who = Some name && action.Actor = item.Actor
                    Settled =
                      if isRefused then
                          DescribedSet.NotSure
                      elif isGiven && not (DescribedSet.named world { item with Actor = action.Actor } target) then
                          DescribedSet.ByQuestion
                      else
                          DescribedSet.ByRules }

              // Refused for another cause (a weapon not held): no blow, and the question had no part in it.
              if refusals.IsEmpty || isRefused then
                  blow
          | _ -> () ]

let private play (engine: Shared.Engine) (repeat: int) (item: DescribedSet.Item, scene: DescribedSet.Scene) =
    task {
        let started = Diagnostics.Stopwatch.StartNew()
        let world, view = viewOf scene

        let played blows nobody failed error : DescribedSet.Played =
            { Id = item.Id
              Kind = item.Kind
              Shape = item.Shape
              Repeat = repeat
              Blows = blows
              Nobody = nobody
              Failed = failed
              Error = error
              Seconds = started.Elapsed.TotalSeconds }

        let! outcome =
            task {
                try
                    let! result, _, calls = Interpret.interpret engine world view item.Input CancellationToken.None
                    let count name = calls |> List.filter (fun call -> call = Shared.marker name) |> List.length

                    match result with
                    | Error error -> return played [] false 0 (Some error)
                    | Ok(actions, _) ->
                        let rolls = (Mechanics.run (Rng.seeded 11UL) world actions).Rolls
                        let found = blows scene item view.Seen.World actions rolls
                        let letThrough = found |> List.filter _.Settled.IsByQuestion |> List.length

                        // The step's own count beside what is read from the acts.
                        if letThrough <> count "describedstruck" then
                            return
                                played
                                    found
                                    false
                                    0
                                    (Some $"""{count "describedstruck"} let through, {letThrough} found""")
                        else
                            let isNobody (action: PlannedAction) =
                                match action.Kind with
                                | Impossible reason ->
                                    action.Actor = item.Actor && reason = AttackChoice.nobodyReason action.Intent
                                | _ -> false

                            return played found (actions |> List.exists isNobody) (count "describedfailed") None
                with error ->
                    return played [] false 0 (Some error.Message)
            }

        let told =
            outcome.Blows
            |> List.map (fun blow -> $"""{blow.At} {blow.Settled}{if blow.Meant then "" else " NOT MEANT"}""")
            |> String.concat ", "

        printfn
            $"""  r{repeat} {item.Id} {item.Kind}/{item.Shape} -> {if told = "" then "no blow" else told}{if outcome.Nobody then " NOBODY" else ""}{outcome.Error |> Option.map (fun error -> " ERROR " + error) |> Option.defaultValue ""}"""

        return outcome
    }

/// `described [--set blind] [--alone] [--repeats N] --label L`: the question about everybody in each line's scene, once,
/// then (without `--alone`) each line from the Interpreter on, `repeats` times. Prints and saves ids, names and odds,
/// never a line's text.
let run (set: string) (isAlone: bool) (repeats: int) (label: string) =
    let scenes, items = DescribedSet.load (SetRun.labelled set)
    let sceneOf (item: DescribedSet.Item) = scenes |> List.find (fun scene -> scene.Id = item.Scene)

    SetRun.whenSound (DescribedSet.problems (scenes, items)) (fun () ->
        task {
            let! run = SetRun.start "described" set $"{items.Length} lines" repeats label

            let! answers =
                [ for item in items do
                      for person in (sceneOf item).People do
                          item, sceneOf item, person.Key, person.Value ]
                |> SetRun.ask { run with Repeats = 1 } (alone run.Engine)

            let! played =
                [ for item in (if isAlone then [] else items) -> item, sceneOf item ]
                |> SetRun.ask run (play run.Engine)

            let marks = DescribedSet.marks answers played

            return
                SetRun.finish
                    run
                    marks
                    {| A_WrongByQuestion = marks.WrongByQuestion
                       B_SureOfTheMinded = marks.SureOfTheMinded
                       C_SureOfTheStruck = Stats.format marks.SureOfTheStruck
                       D_Landed = Stats.format marks.Landed
                       E_FailedCalls = marks.FailedCalls
                       F_SureOfASameWord = marks.SureOfASameWord
                       Errors = marks.Errors
                       SureOfAnother = marks.SureOfAnother
                       WrongByRules = marks.WrongByRules
                       SureOfOneOfAGroup = Stats.format marks.SureOfOneOfAGroup
                       StruckButNobody = marks.StruckButNobody
                       LandedByRules = marks.LandedByRules
                       PlaySecondsP50 = (if played.IsEmpty then 0.0 else Stats.median (played |> List.map _.Seconds)) |}
        })
