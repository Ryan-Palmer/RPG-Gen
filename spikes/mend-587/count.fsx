// What the mends of #587 would change in saved play. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, $"{story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, _, pages) -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, _, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, _, pages) -> pages |> List.truncate 3 |> List.map _.Narration)

/// Each turn page with the world before it.
let turns =
    stories
    |> Array.Parallel.collect (fun (run, key, pages) ->
        try
            pages
            |> List.pairwise
            |> List.mapFold (fun world (before, page) ->
                let world = match world with None -> Evolve.ofPages [ before ] | Some world -> world
                (run, key, world, page, before), Some(Evolve.fold world (Evolve.pageEvents page))) None
            |> fst
            |> Array.ofList
        with _ -> [||])

printfn "stories %d, turn pages %d" stories.Length turns.Length

let isRest (page: Page) = page.Actions |> List.exists _.Kind.IsTakeRest && page.Rolls |> List.exists _.IsUnrolled
let shown (foe: Character) (page: Page) =
    Cues.namingWords foe.Name
    |> List.exists (fun word -> System.Text.RegularExpressions.Regex.IsMatch(page.Narration, Cues.boundedPattern "A-Za-z0-9" word, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
let foes (world: World) = Road.enemiesAt world world.PartyLocation

let rests = turns |> Array.filter (fun (_, _, _, page, _) -> isRest page)
let beside = rests |> Array.filter (fun (_, _, world, _, _) -> world.Combat.IsNone && not (foes world).IsEmpty)
printfn "\nrests %d, beside a foe who can attack %d" rests.Length beside.Length
let seen = beside |> Array.filter (fun (_, _, world, _, before) -> foes world |> List.exists (fun foe -> shown foe before))
printfn "and that foe is on the page just read: %d" seen.Length
for run, key, world, (page: Page), before in seen do
    let foe = foes world |> List.find (fun foe -> shown foe before)
    let at = before.Narration.IndexOf((Cues.namingWords foe.Name |> List.last), System.StringComparison.OrdinalIgnoreCase) |> max 0
    printfn "   %s | %s: ...%s" page.Input foe.Name (before.Narration.Substring(max 0 (at - 130), min 260 (before.Narration.Length - max 0 (at - 130))).Replace('\n', ' '))
for run, key, world, (page: Page), _ in Array.empty<string * string * World * Page * Page> do
    let who = foes world |> List.map (fun foe -> $"{foe.Name} ({foe.Concept})") |> String.concat "; "
    printfn "%s %s p%d | %s | %s" run key page.Number page.Input who

let unsaid = rests |> Array.filter (fun (_, _, _, page, _) -> not (Mechanics.mayRest page.Input))
printfn "\nrests whose words hold no word of rest: %d" unsaid.Length
for run, key, _, (page: Page), _ in unsaid do printfn "%s %s p%d | %s" run key page.Number page.Input

// Fault 24: each `Heal` that stood outside a fight, by what the page has for it.
let heals =
    [ for run, key, world, (page: Page), _ in turns do
          if page.Round.IsNone then
              let refused = page.Rejected |> List.map _.Op
              for op in page.Requested do
                  match op with
                  | Heal(who, reason, size) when not (List.contains op refused) ->
                      let medicine = page.Rolls |> List.exists (function Checked(_, SkillCheck Medicine, _, _, won) -> won | _ -> false)
                      let cast = page.Actions |> List.exists (fun action -> action.Kind.IsCast || action.Kind.IsUseFeature)
                      let rest = page.Actions |> List.exists _.Kind.IsTakeRest
                      let life = world.Characters.TryFind who |> Option.map (fun one -> $"{one.Life} {one.Hp.Current}/{one.Hp.Max}") |> Option.defaultValue "new"
                      let kind = if medicine then "MEDICINE" elif rest then "REST" elif cast then "CAST" else "OTHER"
                      kind, $"{life} | {size} | {reason} | {page.Input}"
                  | _ -> () ]
printfn "\nheals %d %A" heals.Length (heals |> List.countBy fst)
for kind, line in heals |> List.sort do printfn "%s | %s" kind line
