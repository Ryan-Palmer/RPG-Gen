/// #32: two faults about fallen heroes, over saved stories.
///   untold: a party member dies, and neither that page nor the next three say so (words only: death words in Summary or Narration).
///   acting: a party member who was Down or Dead when the page began, and got no hit points on it, still rolled a check, outside a fight or in one.
///   dotnet fsi spikes/soak-32/fallen.fsx [name part ...]
#r "../../.run/eval-soak-32/RPGGen.Core.dll"
#r "../../.run/eval-soak-32/RPGGen.Engine.dll"
#r "../../.run/eval-soak-32/RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let parts = fsi.CommandLineArgs |> Array.skip 1
let deathWord = Regex(@"\b(dead|dies|died|dying breath|death|killed?|kills|slain|corpse|lifeless|last breath|final breath|breath(es|ed)? (his|her|their) last|no pulse|stopped breathing|life (left|leaves|fades|faded|drained))\b", RegexOptions.IgnoreCase)
let life (world: World) id = World.tryCharacter id world |> Option.map _.Life
let told (page: Page) = deathWord.IsMatch $"{page.Summary} {page.Narration}"

let stories =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && (parts.Length = 0 || parts |> Array.exists (Path.GetFileName(folder).Contains)))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun ((scenario, seed), lines) ->
            let pages = lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList

            let steps =
                ((Evolve.empty, []), pages)
                ||> List.fold (fun (world, steps) page ->
                    let after = Evolve.fold world (Evolve.pageEvents page)
                    after, (page, world, after) :: steps)
                |> snd
                |> List.rev

            let deaths =
                steps
                |> List.collect (fun (page, before, after) ->
                    before.Party |> List.filter (fun id -> life before id <> Some Dead && life after id = Some Dead) |> List.map (fun id -> page.Number, id))

            let untold =
                deaths |> List.filter (fun (number, _) -> pages |> List.exists (fun page -> page.Number >= number && page.Number <= number + 3 && told page) |> not)

            let acting =
                steps
                |> List.collect (fun (page, before, _) ->
                    before.Party
                    |> List.choose (fun id ->
                        let fallen = match life before id with Some Down | Some Dead -> true | _ -> false
                        let raised = page.Events |> List.exists (function Healed(who, _, _) -> who = id | LifeChanged(who, Alive) -> who = id | _ -> false)
                        let rolled = page.Rolls |> List.exists (function Checked(actor, _, _, _, _) -> actor = id | _ -> false)
                        if fallen && rolled && not raised then Some(page.Number, id, before.Combat.IsSome) else None))

            let fallenPages =
                steps |> List.sumBy (fun (_, before, _) -> before.Party |> List.filter (fun id -> match life before id with Some Down | Some Dead -> true | _ -> false) |> List.length)

            Path.GetFileName folder, $"{scenario}-s{seed}", deaths, untold, acting, fallenPages))
    |> Array.toList

let count pick = stories |> List.sumBy (pick >> List.length)
let withAny pick = stories |> List.filter (pick >> List.isEmpty >> not) |> List.length
let deathsOf (_, _, deaths, _, _, _) = deaths
let untoldOf (_, _, _, untold, _, _) = untold
let actingOf (_, _, _, _, acting, _) = acting
printfn "%d stories; party deaths %d in %d stories, untold %d in %d" stories.Length (count deathsOf) (withAny deathsOf) (count untoldOf) (withAny untoldOf)
printfn "fallen hero-pages %d; a fallen hero rolled a check on %d (%d in a fight) in %d stories" (stories |> List.sumBy (fun (_, _, _, _, _, fallen) -> fallen)) (count actingOf) (stories |> List.sumBy (actingOf >> List.filter (fun (_, _, fight) -> fight) >> List.length)) (withAny actingOf)
let recent = stories |> List.sortByDescending (fun (run, _, _, _, _, _) -> run)
for run, story, _, untold, _, _ in recent |> List.filter (untoldOf >> List.isEmpty >> not) |> List.truncate 15 do
    printfn "  untold %s/%s: %s" run story (untold |> List.map (fun (page, id) -> $"p{page} {id}") |> String.concat ", ")
for run, story, _, _, acting, _ in recent |> List.filter (actingOf >> List.isEmpty >> not) |> List.truncate 15 do
    printfn "  acting %s/%s: %s" run story (acting |> List.map (fun (page, id, fight) -> $"p{page} {id}" + (if fight then " (fight)" else "")) |> String.concat ", ")
