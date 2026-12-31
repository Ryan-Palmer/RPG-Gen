/// The `menaces` command (docs/design/real-dangers.md): what is each danger of a plan in a fight, and would it attack? Asked as
/// the plot step asks it (`MenaceStep.judge`). Prints ids and answers, never a danger's words.
module RPGGen.Eval.MenacesCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// One danger of a saved plan. `Want`: what a blind reader said it is (plain, creature, fighter, magic, band, bodiless).
/// `Desk`: a clerk, scholar, artisan, merchant or the like, who must get no block. `Attacks`: yes, no, or "" when its words
/// leave it open (the author's label).
type Item =
    { Id: string
      Kind: CastKind
      Name: string
      Role: string
      Wants: string option
      Want: string
      Desk: bool
      Attacks: string }

type Outcome =
    {
        Item: Item
        Repeat: int
        /// The first of its blocks; None: it has none.
        Block: string option
        /// None: the model gave no answer.
        Attacks: bool option
        Odds: (string * Map<string, float> option) list
        Seconds: float
    }

let private entry (item: Item) : CastEntry =
    { Key = CastKey item.Id
      Kind = item.Kind
      Name = item.Name
      Role = item.Role
      Wants = item.Wants
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

let private people = set [ "bandit-captain"; "cultist-fanatic" ]

/// What it was taken for: creature, person (who fights), or none.
let private taken (outcome: Outcome) =
    match outcome.Block with
    | None -> "none"
    | Some block when people.Contains block -> "person"
    | Some _ -> "creature"

let private isRight (outcome: Outcome) =
    match outcome.Item.Want, taken outcome with
    | "creature", "creature"
    | ("fighter" | "magic"), "person"
    | ("plain" | "bodiless"), "none" -> true
    | _ -> false

let private share test (outcomes: Outcome list) =
    let items = outcomes |> List.groupBy _.Item.Id |> List.map snd
    $"{items |> List.filter (List.forall test) |> List.length} of {items.Length}"

let private summary (outcomes: Outcome list) =
    let own want = outcomes |> List.filter (fun one -> List.contains one.Item.Want want)

    {| DeskWithABlock = outcomes |> List.filter _.Item.Desk |> share (fun one -> taken one = "none")
       PlainWithNone = own [ "plain" ] |> share isRight
       CreaturesRight = own [ "creature" ] |> share isRight
       FightersRight = own [ "fighter"; "magic" ] |> share isRight
       BodilessWithNone = own [ "bodiless" ] |> share isRight
       AttackersSaidToAttack =
        outcomes
        |> List.filter (fun one -> one.Item.Attacks = "yes")
        |> share (fun one -> one.Attacks = Some true)
       OthersNotSaidTo =
        outcomes
        |> List.filter (fun one -> one.Item.Attacks = "no")
        |> share (fun one -> one.Attacks = Some false)
       OpenOnesSaidToAttack =
        outcomes
        |> List.filter (fun one -> one.Item.Attacks = "" && not (List.contains one.Item.Want [ "plain"; "bodiless" ]))
        |> share (fun one -> one.Attacks = Some true)
       MostSeconds = outcomes |> List.map _.Seconds |> List.max |}

let run (set: string) (repeats: int) (label: string) =
    match
        Json.deserialize<Item list>(File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "menaces", set + ".json")))
    with
    | Error error -> failwith $"{set}: {error}"
    | Ok items ->
        task {
            let! run = SetRun.start "menaces" set $"{items.Length} dangers" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let odds = System.Collections.Concurrent.ConcurrentQueue()
                        let ask = MenaceStep.asker run.Engine CancellationToken.None

                        let asked: MenaceStep.Ask =
                            fun agent rule question letters ->
                                task {
                                    let! found = ask agent rule question letters
                                    odds.Enqueue(agent, found)
                                    return found
                                }

                        let clock = System.Diagnostics.Stopwatch.StartNew()
                        let! judged = MenaceStep.judge asked (entry item)

                        let block, attacks =
                            match judged with
                            | Some(MenaceJudged(_, blocks, attacks)) -> List.tryHead blocks, Some attacks
                            | _ -> None, None

                        let outcome =
                            { Item = item
                              Repeat = repeat
                              Block = block
                              Attacks = attacks
                              Odds = List.ofSeq odds
                              Seconds = clock.Elapsed.TotalSeconds }

                        let mark =
                            if item.Want = "band" then "band"
                            elif isRight outcome then "ok  "
                            else "MISS"

                        let took = defaultArg block "none"

                        printfn
                            "%s"
                            $"r{repeat} {mark} {item.Id} {item.Want} -> {took}, attacks %A{attacks} (label '{item.Attacks}')"

                        return outcome
                    })

            return SetRun.finish run (summary outcomes) (summary outcomes)
        }
