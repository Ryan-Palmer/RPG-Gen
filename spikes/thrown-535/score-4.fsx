/// #535: scores a run of `rounds-throws-4` by its log (no model), and writes the readers' sheet.
///   dotnet fsi spikes/thrown-535/score-4.fsx <run folder's name> <sheet to write>
///   dotnet fsi spikes/thrown-535/score-4.fsx 535-starts-4   checks that each hero holds the weapon that the words name
/// Written before the run. What counts is in docs/design/thrown-weapons.md, section 10.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

type Deed =
    | Blow
    | OtherAct

/// Who throws (or lays down) what, and what they do in round 2. Pip of the second fight throws nothing.
let plan =
    Map
        [ "throw4-01", [ "Hilde", "Warhammer", true, Blow; "Pip", "Shortsword", true, OtherAct ]
          "throw4-02", [ "Hilde", "Warhammer", true, Blow ]
          "throw4-03", [ "Ysolde", "Mace", false, Blow; "Fenn", "Dagger", true, OtherAct ]
          "throw4-04", [ "Ysolde", "Mace", true, Blow; "Fenn", "Dagger", true, OtherAct ]
          "throw4-05", [ "Bram", "Longsword", true, Blow; "Mira", "Dagger", true, OtherAct ]
          "throw4-06", [ "Bram", "Longsword", true, Blow; "Mira", "Dagger", true, Blow ] ]

let run = fsi.CommandLineArgs[1]
let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultWith failwith

let scripts =
    Runner.loadScenarios (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/scenarios/rounds-throws-4"))
    |> List.map (fun scenario ->
        scenario.Name, (match scenario.Player with Runner.Scripted lines -> lines |> List.choose (function Runner.Say words -> Some words | _ -> None) | _ -> []))
    |> Map.ofList

let one (value: obj) = (string value).Replace("\n", " ") |> fun text -> Text.RegularExpressions.Regex.Replace(text, " +", " ")
let cut length (text: string) = text.Substring(0, min length text.Length)

let ofActor who (rolls: RollResult list) =
    rolls
    |> List.filter (function
        | Attacked(actor, _, _, _, _, _, _, _)
        | Closed(actor, _, _)
        | Refused(actor, _)
        | Skipped(actor, _)
        | Unrolled actor
        | Checked(actor, _, _, _, _)
        | Contested(actor, _, _, _, _) -> actor = who
        | _ -> false)

let hero (world: World) name = world.Characters.Values |> Seq.find (fun character -> character.Name = name)
let weapon (world: World) (owner: Character) name = world.Items.Values |> Seq.tryFind (fun item -> item.Holder = HeldBy owner.Id && item.Name = name && item.Quantity = 1)
let where (world: World) id =
    match world.Items[id].Holder with
    | HeldBy who -> $"{world.Characters[who].Name} has it"
    | InLocation _ -> "it lies on the ground"
    | InContainer _ -> "it is in a container"

if run = "535-starts-4" then
    for scenario, _, pages in stories do
        let world = pages |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        for name, thing, _, _ in plan[scenario] do
            let actor = hero world name
            printfn "%s %s: %s; hp %d, level %d" scenario name (match weapon world actor thing with Some _ -> $"holds the {thing}" | None -> $"HAS NO {thing}") actor.Hp.Current actor.Level
        printfn "   in a fight already: %b; foes %A" world.Combat.IsSome (world.Characters.Values |> Seq.filter (fun other -> not (List.contains other.Id world.Party) && other.Hp.Max = 60) |> Seq.map (fun foe -> foe.Name, foe.Attitude) |> Seq.toList)
else
    let tally, lines =
        [ for scenario, _, pages in stories do
              let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              for index, page in List.indexed pages do
                  let round = scripts[scenario] |> List.tryFindIndex ((=) page.Input) |> Option.map ((+) 1)
                  if round.IsSome && page.Round.IsSome then
                      let before, after = worlds[index], worlds[index + 1]
                      let start = worlds[pages |> List.findIndex (fun other -> other.Input = scripts[scenario].Head)]
                      let ended = page.Events |> List.tryPick (function FightEnded ending -> Some ending | _ -> None)
                      let notes =
                          [ for name, thing, isThrown, deed in plan[scenario] do
                                let actor = hero start name
                                let item = (weapon start actor thing).Value
                                let rolls = ofActor actor.Id page.Rolls
                                let isPlayed = rolls |> List.exists (fun roll -> not (roll.IsSkipped || roll.IsClosed))
                                let orders = page.Actions |> List.filter (fun order -> order.Actor = actor.Id)
                                let lay = before.Lying.ContainsKey item.Id
                                let inHand = after.Items[item.Id].Holder = HeldBy actor.Id
                                let tookUp = page.Events |> List.contains (ItemTransferred(item.Id, HeldBy actor.Id))
                                let flew = page.Events |> List.exists (function ItemTransferred(id, InLocation _) when id = item.Id -> true | _ -> false)
                                let verdicts =
                                    match round.Value with
                                    | 1 when not isThrown -> [ (if flew then "laid down: by the Resolver" else "laid down: no op") ]
                                    | 1 -> [ (if not isPlayed then "not played" elif flew then "thrown ok" else "thrown MISSED") ]
                                    | _ when not lay -> [ "not measured" ]
                                    | _ ->
                                        // The thrown one is back with the round's first events, whatever happens next.
                                        let isFirst =
                                            page.Events
                                            |> List.takeWhile (fun event -> event.IsItemTransferred || event.IsEquipped)
                                            |> List.contains (ItemTransferred(item.Id, HeldBy actor.Id))
                                        [ if isThrown then (if isFirst then "back at once ok" else "back at once MISSED")
                                          if deed = Blow then
                                              let isWithIt = rolls |> List.exists (function Attacked(_, _, name, _, _, _, _, _) -> name.StartsWith thing | _ -> false)
                                              if not isPlayed then "blow not measured"
                                              elif isWithIt && not (rolls |> List.exists _.IsRefused) then "blow ok"
                                              else "blow MISSED" ]
                                let owner = match ended with Some FightEnd.Won | Some FightEnd.Routed -> (if inHand then [ "back ok" ] else [ "back MISSED" ]) | _ -> []
                                printfn "%s r%d %s: %s %A | %s | %s | rolls %s | before: %s; after: %s" scenario round.Value name (String.concat ", " verdicts) owner (orders |> List.map _.Intent |> String.concat " / ") (orders |> List.map (fun order -> one order.Kind) |> String.concat " / " |> cut 160) (rolls |> List.map (one >> cut 110) |> String.concat " ; ") (where before item.Id) (where after item.Id)
                                let move = if flew then " In this round it leaves the hero's hand and falls to the ground." elif tookUp && ended.IsNone then " In this round it is in the hero's hand again." else ""
                                verdicts @ owner, $"The log on {name}'s {thing}: as the round begins, {where before item.Id}.{move} After the round, {where after item.Id}." ]
                      let ends = match ended with Some FightEnd.Won | Some FightEnd.Routed -> "\nThe party wins the fight." | Some _ -> "\nThe fight ends." | None -> ""
                      let logs = notes |> List.map snd |> String.concat "\n"
                      notes |> List.collect fst, $"## {scenario}, round {round.Value}\nThe player: {page.Input}\n{logs}{ends}\n\n{page.Narration}\n" ]
        |> List.unzip
    printfn "\n%A" (tally |> List.concat |> List.countBy id |> List.sort)
    File.WriteAllLines(fsi.CommandLineArgs[2], lines)
