// Saved fights under the two rules of claude/foes-read-2. No model. dotnet fsi spikes/foes-read/apart.fsx <runs folder>
// 1. The pages on which a band gathered: who strikes whom. 2. Every page of any run on which a hero struck one of a band that had
// given up: who takes up the fight. 3. Every other page with two blows at one foe, as if that foe were a band's leader: which
// blows would the words send elsewhere? Those are to be read: a line that means one foe should not be in the list.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]

let stories =
    [ for run in Directory.GetDirectories root do
          let name = Path.GetFileName run
          let file = Path.Combine(run, "pages.jsonl")

          if File.Exists file && not (name.Contains "mechanics" || name.Contains "sheet") then
              yield!
                  File.ReadLines file
                  |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
                  |> Seq.toList
                  |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
                  |> List.map (fun (key, saved) ->
                      $"{name} {fst key}", saved |> List.map _.Page |> List.sortBy _.Number) ]

let blowsAt (party: CharacterId list) (actions: PlannedAction list) =
    actions
    |> List.choose (fun one ->
        match one.Kind with
        | Attack(target, _) when List.contains one.Actor party -> Some(target, one)
        | _ -> None)

let mutable gathered, rousing, pairs = 0, 0, 0
let seen = System.Collections.Generic.HashSet<string>()

for name, pages in stories do
    try
        ((Evolve.empty, pages)
         ||> List.fold (fun before page ->
             let events = Evolve.pageEvents page
             let after = Evolve.fold before events
             let bands = events |> List.filter _.IsBandGathered

             if page.Number > 0 then
                 let show title (was: PlannedAction list) (now: PlannedAction list) =
                     printfn "%s | %s p%d | %s" title name page.Number page.Input

                     for a, b in List.zip was now do
                         if a.Kind <> b.Kind || title = "BAND" && List.contains a.Actor after.Party then
                             printfn
                                 "      %s: %s -> %A"
                                 (Id.character a.Actor)
                                 a.Intent
                                 (Combat.struckAt b |> List.map Id.character)

                 if not bands.IsEmpty then
                     gathered <- gathered + 1
                     show "BAND" page.Actions (Bands.spread after page.Input bands page.Actions)

                 let up = Bands.roused before events

                 if not up.IsEmpty then
                     rousing <- rousing + 1
                     printfn "UP | %s p%d | %s | %A" name page.Number page.Input (up |> List.map Id.character)

                 if bands.IsEmpty then
                     for target, blows in blowsAt after.Party page.Actions |> List.groupBy fst do
                         if blows.Length > 1 && seen.Add(page.Input + Id.character target) then
                             pairs <- pairs + 1

                             let band =
                                 BandGathered
                                     { Called = ""
                                       Leader = target
                                       LeaderCalled = World.characterName after target
                                       Others = [ CharacterId "x-2"; CharacterId "x-3" ]
                                       HungBack = false }

                             let now = Bands.spread after page.Input [ band ] page.Actions

                             if now <> page.Actions then
                                 show "APART" page.Actions now

             after))
        |> ignore
    with problem ->
        printfn "skipped %s: %s" name (problem.GetType().Name)

printfn "%d stories, %d bands gathered, %d roused, %d pairs of blows at one foe" stories.Length gathered rousing pairs
