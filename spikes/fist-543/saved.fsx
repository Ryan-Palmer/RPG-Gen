// The saved blows that lost a held weapon, put again through the strike, attack and fist questions from their own worlds (#543).
// Needs Gemma (about 90 s). Planned after the gate: information, not a mark. Prints counts, and each page's answers.
// dotnet fsi spikes/fist-543/saved.fsx [from run]
#load "../story-bugs/saved.fsx"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261222"

let labels =
    File.ReadLines(Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv"))
    |> Seq.filter (fun line -> line <> "" && line[0] <> '#')
    |> Seq.map _.Split('\t')
    |> Seq.map (fun row -> (row[1], row[2]), row[0])
    |> Map.ofSeq

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let blows =
    [ for turn in
          Saved.stories "I:/Repos/RPGGen/evals/runs"
          |> Seq.filter (fun (run, _) -> run >= from)
          |> Seq.collect Saved.turns
          |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration) do
          match turn.Page.Interpreted with
          | Some trace when turn.Page.Round.IsSome ->
              for final in turn.Page.Actions do
                  match final.Kind, labels.TryFind(Id.character final.Actor, turn.Page.Input) with
                  | Attack(_, None), Some label ->
                      let plan =
                          trace.Answer
                          |> List.tryFind (fun plan ->
                              plan.Actor = final.Actor
                              && (AttackChoice.weaponTaken turn.Before plan AttackChoice.Unarmed).IsSome)

                      match plan with
                      | Some plan -> turn, plan, label
                      | None -> ()
                  | _ -> ()
          | _ -> () ]
    // One of each: the same act of the same line.
    |> List.distinctBy (fun (turn, plan, _) -> turn.Page.Input, plan)

let outcomes =
    [ for turn, plan, label in blows do
          let world = (Interpret.view turn.Before turn.Earlier).Seen.World
          let input = turn.Page.Input
          let struck, _ = (SideQuestions.askStrike engine world input plan CancellationToken.None).Result

          let final, calls =
              if struck.Kind.IsAttack then
                  (SideQuestions.askAttack engine world input struck CancellationToken.None).Result
              else
                  struck, []

          let isAsked = calls |> List.contains (Shared.marker "fistasked")

          let made =
              match final.Kind with
              | Attack(_, None) -> if isAsked then "fist, asked" else "fist, not asked"
              | Attack _ -> if isAsked then "weapon, given back" else "weapon, not taken"
              | _ -> "no blow"

          printfn $"{label}\t{made}\t{Id.character plan.Actor}\t{plan.Intent}"
          label, made ]

printfn ""

for (label, made), group in outcomes |> List.groupBy id |> List.sortBy fst do
    printfn $"{label}: {made}: {group.Length}"
