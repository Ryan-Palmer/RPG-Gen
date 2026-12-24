// #362: the Resolver sets' saved answers, as the model gave them, applied by a build's rules (`Resolve.attempt`): what is
// paid, dropped and refused where the answer holds an AwardXp. Run by run.sh (SCRIPT=awards), one line an outcome.
#load "../../.run/s362/refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let argument name =
    let args = fsi.CommandLineArgs
    args[Array.findIndex ((=) name) args + 1]

let shard, shards = (argument "--shard").Split '/' |> fun parts -> int parts[0], int parts[1]
let writer = new StreamWriter(Path.Combine(argument "--out", $"shard-{shard}.txt"))

let answered (outcome: ResolverSet.Outcome) =
    let item = outcome.Item
    let world = Fixtures.world item.Fixture
    let rng = Rng.fixedRolls item.Dice
    let mechanics, round, said, _ = ResolverSet.playedItem rng world item

    let context: Decide.Context =
        { Rng = rng
          AttackedThisPage = mechanics.Attacked
          Denials = Some(Denials.ofPage world mechanics.Played)
          MayStopFighting = Set.empty
          RoundPage = round.IsSome
          Budget = Decide.Budget.OneOver Encounter.defaultTier }

    let answer: Resolution =
        { Beat = outcome.Beat
          Time = Moments 6
          Ops = outcome.Ops
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let applied = Resolve.attempt context world mechanics [] said answer
    Json.serialize (applied.Events, applied.Rejected, applied.Dropped, applied.Resolution.Ops)

for index, run in File.ReadAllLines(argument "--runs") |> Array.indexed do
    if index % shards = shard then
        for at, line in File.ReadAllLines(Path.Combine(run, "outcomes.jsonl")) |> Array.indexed do
            match Json.deserialize<ResolverSet.Outcome> line with
            | Ok outcome when outcome.Ops |> List.exists _.IsAwardXp ->
                let result =
                    try
                        answered outcome
                    with error ->
                        "RAISED " + error.Message

                writer.WriteLine $"{Path.GetFileName run}/{at}\t{result}"
            | _ -> ()

writer.Close()
