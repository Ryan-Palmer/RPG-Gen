// #444: a person pressed again on a later page after a lost asking roll: which signs of "something has changed" lie between?
//   dotnet fsi spikes/won-over-444/again-count.fsx <runs folder> <first day>
#load "../story-bugs/saved.fsx"
open System
open RPGGen.Core
open RPGGen.Engine
let turns = [ for run, story in Saved.stories fsi.CommandLineArgs[1] do if String.CompareOrdinal(run, fsi.CommandLineArgs[2]) >= 0 then yield! Saved.turns (run, story) ] |> List.distinctBy _.Page.Narration
let rank = function Hostile -> 0 | Indifferent -> 1 | Friendly -> 2
let rows =
    [ for turn in turns do
        if turn.Page.Round.IsNone && turn.Before.Combat.IsNone then
          let company = Asked.company (PlayersView.world turn.Earlier turn.Before)
          for person in Truths.pressed turn.Before company turn.Page.Actions do
              let earlier = turn.Earlier |> List.filter (fun page -> page.Round.IsNone && not (Truths.pressed turn.Before [ person ] page.Actions).IsEmpty)
              match List.tryLast earlier with
              | Some page when (Truths.wonOver turn.Before [] [ person ] page.Actions page.Rolls).IsEmpty ->
                  let then' = Evolve.ofPages (turn.Earlier |> List.filter (fun other -> other.Number <= page.Number))
                  let warmer = then'.Characters.TryFind person.Id |> Option.exists (fun before -> rank person.Attitude > rank before.Attitude)
                  let earnedOf (world: World) = world.Notebook.Secrets |> List.filter _.EarnedOn.IsSome |> List.length
                  let day (world: World) = World.minutes world.Clock / 1440
                  yield day turn.Before > day then', warmer, earnedOf turn.Before > earnedOf then'
              | _ -> () ]
let n f = rows |> List.filter f |> List.length
printfn $"pressed again after a lost roll: {rows.Length}; a new day {n (fun (d,_,_) -> d)}; warmer {n (fun (_,w,_) -> w)}; a truth earned since {n (fun (_,_,e) -> e)}; none {n (fun (d,w,e) -> not (d || w || e))}"
