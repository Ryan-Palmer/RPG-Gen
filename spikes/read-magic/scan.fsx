// How casts outside a fight went in the saved story runs. No model. Prints counts, and a line for each odd one.
//   dotnet fsi spikes/read-magic/scan.fsx [first run stamp]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
type Line = { Scenario: string; Seed: int; Page: Page }
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261220"
let minutes events = events |> List.sumBy (function TimeAdvanced count -> count | _ -> 0)
let tallies = Collections.Generic.Dictionary<string, int>()
let count key = tallies[key] <- (match tallies.TryGetValue key with | true, had -> had + 1 | _ -> 1)
let short (text: string) = text.Replace('\n', ' ').Substring(0, min 240 text.Length)
for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun run -> String.Compare(Path.GetFileName run, from) > 0 && File.Exists(Path.Combine(run, "pages.jsonl"))) do
    let lines = File.ReadAllLines(Path.Combine(run, "pages.jsonl")) |> Array.filter ((<>) "") |> Array.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)
    for story, lines in lines |> Array.groupBy (fun line -> $"{line.Scenario}-{line.Seed}") do
        let mutable world = Evolve.empty
        for line in lines do
            let page = line.Page
            let events = Evolve.pageEvents page
            let after = try Evolve.fold world events with _ -> world
            if world.Combat.IsNone && page.Round.IsNone && not world.Characters.IsEmpty then
                for action in page.Actions do
                    match action.Kind with
                    | Cast(SpellId key, targets) when List.contains action.Actor world.Party ->
                        match Spells.tryFind key with
                        | None -> ()
                        | Some spell ->
                        let refused = page.Rolls |> List.tryPick (function Refused(who, why) when who = action.Actor -> Some why | _ -> None)
                        count "casts"
                        count $"cast {key}"
                        let say what = printfn "%s | %s %s p%d | %s | %s -> %s" what (Path.GetFileName run) story page.Number key (short page.Input) (short $"{targets}")
                        match refused with
                        | Some why -> count "refused"; say ("REFUSED " + short why)
                        | None ->
                            if targets.IsEmpty && Spells.harms spell then count "harm at nothing"; say "HARM-AT-NOTHING"
                            if spell.Concentration then
                                count "concentration"
                                let ends = events |> List.tryPick (function ConcentrationEnded(who, was, why) when who = action.Actor && was = key -> Some why | _ -> None)
                                match ends with
                                | Some why -> count $"concentration gone on its own page: {spell.Duration}"; say $"GONE after {minutes events} min ({why})"
                                | None -> count $"concentration stands after the page: {spell.Duration}"
                            if spell.Effect.IsHealing then
                                let heals = page.Requested |> List.filter _.IsHeal
                                let kept = heals |> List.filter (fun op -> page.Rejected |> List.forall (fun no -> no.Op <> op))
                                count "healing"
                                if not kept.IsEmpty then count "healing with a Heal kept"; say (short $"HEAL-TOO {kept}")
                    | _ -> ()
            world <- after
for pair in tallies |> Seq.sortBy (fun pair -> -pair.Value) do printfn "%6d %s" pair.Value pair.Key
