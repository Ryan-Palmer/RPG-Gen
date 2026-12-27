/// #540: who wins, before and after. Each fight page on which a hero throws a weapon is played to its end by Core from many seeds,
/// with code's default orders for everybody else. Before: the same order with its throwing word changed, so that it is a blow in
/// reach. No model. dotnet fsi spikes/thrown-as-melee-540/fights.fsx [seeds]
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let seeds = match fsi.CommandLineArgs with [| _; count |] -> int count | _ -> 100
let runs = "I:/Repos/RPGGen/evals/runs"

let asBlow (order: PlannedAction) =
    { order with
        Intent = Regex.Replace(order.Intent, @"\b(?:throws?|hurl(?:s|ed)?|flings?|toss(?:es|ed)?|lob(?:s|bed)?|chuck(?:s|ed)?)\b", "strikes with", RegexOptions.IgnoreCase) }

let flies (world: World) (order: PlannedAction) =
    match order.Kind with
    | Attack(_, weapon) -> List.contains order.Actor world.Party && (Throws.blowOf world order weapon).IsThrown
    | _ -> false

let pages =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "") with
              | Error _ -> ()
              | Ok stories ->
                  for _, _, pages in stories do
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for world, page in List.zip (List.truncate pages.Length worlds) pages do
                          if page.Round.IsSome && page.Actions |> List.exists (flies world) then
                              page.Narration, (world, page.Actions |> List.filter (fun order -> List.contains order.Actor world.Party)) ]
    |> List.distinctBy fst
    |> List.map snd

type Tally = { Ending: string; Rounds: int; Down: int; Throws: int; Hits: int; Closed: int; Bad: int; Damage: int }

/// The hero's throw again, at the first foe still standing.
let again (world: World) (orders: PlannedAction list) =
    let foe =
        world.Combat
        |> Option.bind (fun combat ->
            combat.Order |> List.tryFind (fun other -> other.Side = FoeSide && world.Characters[other.Id].Life = Alive && world.Characters[other.Id].Attitude = Hostile))

    match foe with
    | None -> []
    | Some foe ->
        orders
        |> List.choose (fun order ->
            match order.Kind with
            | Attack(_, weapon) -> Some { order with Kind = Attack(foe.Id, weapon) }
            | _ -> None)

let play isEveryRound isBefore seed (world: World, orders: PlannedAction list) =
    let word order = if isBefore then asBlow order else order
    let throwers = orders |> List.filter (flies world)
    let isThrower id = throwers |> List.exists (fun order -> order.Actor = id)

    let rec go number (world: World) lastRound (orders: PlannedAction list) tally =
        let foes = if world.Combat.IsSome then [] else Combat.startingFoes world (Combat.partyAttacks seed number world orders)

        match Combat.playRoundWith None seed number world foes lastRound orders with
        | None -> { tally with Ending = "no fight" }
        | Some page ->
            let outcome = page.Outcome
            let ended = Evolve.fold outcome.World (Combat.close outcome.World)

            let tally =
                outcome.Rolls
                |> List.fold
                    (fun tally roll ->
                        match roll with
                        | Attacked(who, _, _, d20, _, hit, _, damage) when isThrower who ->
                            { tally with
                                Throws = tally.Throws + 1
                                Hits = tally.Hits + (if hit then 1 else 0)
                                Bad = tally.Bad + (if d20.Advantage = Disadvantage then 1 else 0)
                                Damage = tally.Damage + damage }
                        | Closed(who, _, _) when isThrower who -> { tally with Closed = tally.Closed + 1 }
                        | _ -> tally)
                    { tally with Rounds = tally.Rounds + 1 }

            let isDone = ended.Combat.IsNone

            if isDone || tally.Rounds >= 12 then
                let standing = ended.Party |> List.filter (fun id -> ended.Characters[id].Life = Alive)
                let foesLeft =
                    page.Fight.Order
                    |> List.exists (fun other -> other.Side = FoeSide && ended.Characters[other.Id].Life = Alive && ended.Characters[other.Id].Attitude = Hostile)

                { tally with
                    Down = ended.Party.Length - standing.Length
                    Ending = (if standing.IsEmpty then "party fell" elif isDone then "held" elif foesLeft then "no end" else "held") }
            else
                go (number + 1) ended page.Orders (if isEveryRound then again ended throwers |> List.map word else []) tally

    go 1000 world [] (orders |> List.map word) { Ending = ""; Rounds = 0; Down = 0; Throws = 0; Hits = 0; Closed = 0; Bad = 0; Damage = 0 }

printfn "%d pages with a throw at a foe, %d with a fight on already; %d seeds each" pages.Length (pages |> List.filter (fun (world, _) -> world.Combat.IsSome) |> List.length) seeds

for isEveryRound in [ false; true ] do
    printfn "\n%s" (if isEveryRound then "The hero throws in every round" else "One throw, then code's default orders")

    let opening (world: World, _) = world.Combat.IsNone

    let made (world: World, orders: PlannedAction list) =
        orders
        |> List.filter (flies world)
        |> List.forall (fun order ->
            match order.Kind with
            | Attack(_, weapon) ->
                match (Throws.blowOf world order weapon).Weapon |> Option.map (fun id -> world.Items[id].Kind) with
                | Some(Weapon key) -> Srd.tryWeapon key |> Option.exists (fun data -> data.Properties |> List.contains "thrown")
                | _ -> false
            | _ -> false)

    for name, chosen in
        [ "opens the fight, made to be thrown", (fun page -> opening page && made page)
          "opens the fight, not made for it", (fun page -> opening page && not (made page))
          "fight on, made to be thrown", (fun page -> not (opening page) && made page)
          "fight on, not made for it", (fun page -> not (opening page) && not (made page)) ]
        |> List.filter (fun (_, chosen) -> List.exists chosen pages) do
        printfn "%d pages:" (List.filter chosen pages).Length
        for isBefore in [ true; false ] do
            let all = [ for page in List.filter chosen pages do for seed in 1 .. seeds -> play isEveryRound isBefore (uint64 seed) page ]
            let share test = 100.0 * float (all |> List.filter test |> List.length) / float all.Length
            let mean (value: Tally -> int) = all |> List.averageBy (value >> float)
            let per value = float (all |> List.sumBy value) / float (all |> List.sumBy _.Throws)
            printfn "%s, %s: held %.1f%%, party fell %.1f%%, no end %.1f%%, no fight %.1f%%; rounds %.2f, heroes down %.2f; thrower: hit %.1f%%, Disadvantage %.1f%%, damage a blow %.2f, closed in %.2f a fight"
                name (if isBefore then "before" else "after ") (share (fun tally -> tally.Ending = "held")) (share (fun tally -> tally.Ending = "party fell")) (share (fun tally -> tally.Ending = "no end")) (share (fun tally -> tally.Ending = "no fight"))
                (mean _.Rounds) (mean _.Down) (100.0 * per _.Hits) (100.0 * per _.Bad) (per _.Damage) (mean _.Closed)
